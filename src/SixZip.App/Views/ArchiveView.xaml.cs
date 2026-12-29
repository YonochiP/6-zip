using System.Collections.ObjectModel;
using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using SixZip.Core.Archives;
using SixZip.Dialogs;
using SixZip.Models;
using SixZip.Services;
using Microsoft.UI.Text;
using Windows.System;

namespace SixZip.Views;

public sealed partial class ArchiveView : UserControl
{
    private readonly ArchiveService _service = new();
    private readonly SettingsService _settings;
    private readonly ObservableCollection<EntryRow> _rows = new();

    private ArchiveSession? _session;
    private ArchiveTree? _tree;
    private string _currentFolder = string.Empty;
    private string _searchQuery = string.Empty;
    private string _viewMode = "LargeIcons";
    private string _lastDestination = string.Empty;
    private string? _knownPassword;
    private CancellationTokenSource? _operationCts;
    private bool _busy;
    private bool _suppressSearch;
    private bool _initialized;

    public event EventHandler<bool>? TopMostChanged;

    public ArchiveView(SettingsService settings)
    {
        _settings = settings;
        InitializeComponent();

        ListView.ItemsSource = _rows;
        LargeGridView.ItemsSource = _rows;
        TileGridView.ItemsSource = _rows;
        _viewMode = settings.Current.ViewMode;
        ApplyViewModeToUi();
        _initialized = true;
    }

    public bool IsBusy => _busy;

    public bool HasArchive => _session is not null;

    // ---------------------------------------------------------------------
    // Opening / closing archives
    // ---------------------------------------------------------------------

    public async Task OpenArchiveAsync(string path)
    {
        if (_busy || string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        if (XamlRoot is null)
        {
            await App.Shell.WaitForContentLoadedAsync();
        }

        _busy = true;
        _operationCts = new CancellationTokenSource();
        var token = _operationCts.Token;
        App.Shell.ShowIndeterminateProgress("正在打开压缩包…", Path.GetFileName(path));

        try
        {
            ArchiveSession? newSession = null;
            string? password = null;

            while (newSession is null)
            {
                try
                {
                    newSession = await _service.OpenAsync(path, password, token);
                }
                catch (ArchivePasswordException ex)
                {
                    App.Shell.HideProgress();
                    if (token.IsCancellationRequested)
                    {
                        throw new OperationCanceledException(token);
                    }

                    var dialog = new PasswordDialog(ex.IsWrongPassword)
                    {
                        XamlRoot = XamlRoot,
                        RequestedTheme = ActualTheme,
                    };

                    if (await dialog.ShowAsync() != ContentDialogResult.Primary)
                    {
                        ShowNotice("已取消打开", "未输入密码，已取消打开压缩包。", InfoBarSeverity.Informational);
                        return;
                    }

                    password = dialog.Password;
                    App.Shell.ShowIndeterminateProgress("正在打开压缩包…", Path.GetFileName(path));
                }
            }

            await ReplaceSessionAsync(newSession, password);
        }
        catch (OperationCanceledException)
        {
            ShowNotice("已取消打开", "已取消打开压缩包。", InfoBarSeverity.Informational);
        }
        catch (ArchiveException ex)
        {
            ShowNotice("无法打开压缩包", ex.Message, InfoBarSeverity.Error);
        }
        catch (Exception ex)
        {
            ShowNotice("无法打开压缩包", "打开时发生意外错误：" + ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            App.Shell.HideProgress();
            _operationCts?.Dispose();
            _operationCts = null;
            _busy = false;
        }
    }

    private async Task ReplaceSessionAsync(ArchiveSession newSession, string? password)
    {
        var oldSession = _session;
        _session = newSession;
        _knownPassword = password ?? newSession.Password;
        _tree = new ArchiveTree(newSession.Entries);

        if (oldSession is not null)
        {
            try
            {
                await oldSession.DisposeAsync();
            }
            catch (Exception)
            {
                // Ignore cleanup failures for the previous archive.
            }
        }

        ArchiveNameText.Text = Path.GetFileName(newSession.OriginalPath);
        ToolTipService.SetToolTip(ArchiveNameText, newSession.OriginalPath);
        FormatBadgeText.Text = newSession.FormatLabel;

        try
        {
            StatusRightText.Text = "压缩包大小 " + EntryRow.FormatSize(new FileInfo(newSession.OriginalPath).Length);
        }
        catch (Exception)
        {
            StatusRightText.Text = string.Empty;
        }

        EmptyStatePanel.Visibility = Visibility.Collapsed;
        ToolbarCard.Visibility = Visibility.Visible;
        BrowserHost.Visibility = Visibility.Visible;
        StatusBar.Visibility = Visibility.Visible;

        _currentFolder = string.Empty;
        _searchQuery = string.Empty;
        _suppressSearch = true;
        SearchBox.Text = string.Empty;
        _suppressSearch = false;

        RefreshRows();
        ClearNotice();
    }

    private async void CloseArchiveButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy)
        {
            return;
        }

        await CloseSessionAsync();
    }

    public async Task CloseSessionAsync()
    {
        var oldSession = _session;
        _session = null;
        _tree = null;
        _knownPassword = null;
        _currentFolder = string.Empty;
        _searchQuery = string.Empty;
        _lastDestination = string.Empty;
        _rows.Clear();

        if (oldSession is not null)
        {
            try
            {
                await oldSession.DisposeAsync();
            }
            catch (Exception)
            {
                // Ignore cleanup failures.
            }
        }

        ShowEmptyState();
        ClearNotice();
    }

    private void ShowEmptyState()
    {
        EmptyStatePanel.Visibility = Visibility.Visible;
        ToolbarCard.Visibility = Visibility.Collapsed;
        BrowserHost.Visibility = Visibility.Collapsed;
        StatusBar.Visibility = Visibility.Collapsed;
    }

    /// <summary>Requests cancellation of the running extract / test / open operation, if any.</summary>
    public void CancelCurrentOperation()
    {
        try
        {
            _operationCts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // The operation already completed.
        }
    }

    /// <summary>Cancels any running operation and schedules cleanup of temporary files.</summary>
    public void Shutdown()
    {
        try
        {
            _operationCts?.Cancel();
        }
        catch (Exception)
        {
            // Ignore cancellation failures during shutdown.
        }

        var session = _session;
        _session = null;
        if (session is not null)
        {
            _ = session.DisposeAsync();
        }
    }

    // ---------------------------------------------------------------------
    // File list / navigation
    // ---------------------------------------------------------------------

    private ListViewBase ActiveView => _viewMode switch
    {
        "List" => ListView,
        "Tiles" => TileGridView,
        _ => LargeGridView,
    };

    private void ApplyViewModeToUi()
    {
        ListView.Visibility = _viewMode == "List" ? Visibility.Visible : Visibility.Collapsed;
        LargeGridView.Visibility = _viewMode == "LargeIcons" ? Visibility.Visible : Visibility.Collapsed;
        TileGridView.Visibility = _viewMode == "Tiles" ? Visibility.Visible : Visibility.Collapsed;
        ListHeader.Visibility = _viewMode == "List" ? Visibility.Visible : Visibility.Collapsed;

        ListViewMenuItem.IsChecked = _viewMode == "List";
        LargeIconsMenuItem.IsChecked = _viewMode == "LargeIcons";
        TilesMenuItem.IsChecked = _viewMode == "Tiles";
    }

    private void ViewMode_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string mode } || mode == _viewMode)
        {
            return;
        }

        ClearAllSelections();
        _viewMode = mode;
        ApplyViewModeToUi();
        ClearAllSelections();

        _settings.Current.ViewMode = mode;
        _ = _settings.SaveAsync();
    }

    private void ClearAllSelections()
    {
        ListView.SelectedItems.Clear();
        LargeGridView.SelectedItems.Clear();
        TileGridView.SelectedItems.Clear();
        UpdateSelectionStatus();
    }

    private void RefreshRows()
    {
        if (_tree is null)
        {
            return;
        }

        ClearAllSelections();
        _rows.Clear();

        var searchMode = _searchQuery.Length > 0;
        IEnumerable<ArchiveNode> nodes = searchMode
            ? _tree.Search(_searchQuery)
            : _tree.GetChildren(_currentFolder);

        foreach (var node in nodes)
        {
            _rows.Add(EntryRow.FromNode(node, searchMode));
        }

        if (_rows.Count == 0)
        {
            EmptyListPanel.Visibility = Visibility.Visible;
            if (searchMode)
            {
                EmptyListIcon.Glyph = "\uE721";
                EmptyListText.Text = $"未找到与“{_searchQuery}”匹配的文件";
            }
            else
            {
                EmptyListIcon.Glyph = "\uE8B7";
                EmptyListText.Text = "此文件夹为空";
            }
        }
        else
        {
            EmptyListPanel.Visibility = Visibility.Collapsed;
        }

        UpdateBreadcrumb();
        UpdateStatus();
    }

    private void NavigateTo(string folderPath, ArchiveNode? selectNode = null)
    {
        if (_tree is null)
        {
            return;
        }

        var normalized = folderPath.Trim('/');
        if (normalized.Length > 0)
        {
            if (!_tree.TryGetNode(normalized, out var node) || !node.IsDirectory)
            {
                return;
            }
        }

        _currentFolder = normalized;
        _searchQuery = string.Empty;
        _suppressSearch = true;
        SearchBox.Text = string.Empty;
        _suppressSearch = false;

        RefreshRows();

        if (selectNode is not null)
        {
            var row = _rows.FirstOrDefault(
                candidate => string.Equals(candidate.FullPath, selectNode.Path, StringComparison.OrdinalIgnoreCase));
            if (row is not null)
            {
                ActiveView.SelectedItem = row;
                UpdateSelectionStatus();
            }
        }
    }

    private void UpdateBreadcrumb()
    {
        BreadcrumbPanel.Children.Clear();

        if (_searchQuery.Length > 0)
        {
            BreadcrumbPanel.Children.Add(new TextBlock
            {
                Text = $"搜索结果：“{_searchQuery}”",
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4, 0, 4, 0),
            });
            return;
        }

        AddCrumb("根目录", string.Empty, _currentFolder.Length == 0);
        if (_currentFolder.Length == 0)
        {
            return;
        }

        var parts = _currentFolder.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var accumulator = string.Empty;
        for (var index = 0; index < parts.Length; index++)
        {
            accumulator = index == 0 ? parts[index] : accumulator + "/" + parts[index];
            BreadcrumbPanel.Children.Add(new TextBlock
            {
                Text = "›",
                FontSize = 13,
                Opacity = 0.6,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(1, 0, 1, 2),
            });
            AddCrumb(parts[index], accumulator, index == parts.Length - 1);
        }

        BreadcrumbScroller.UpdateLayout();
        BreadcrumbScroller.ChangeView(BreadcrumbScroller.ScrollableWidth, null, null, disableAnimation: true);
    }

    private void AddCrumb(string label, string path, bool isCurrent)
    {
        var button = new Button
        {
            Content = new TextBlock
            {
                Text = label,
                FontWeight = isCurrent ? FontWeights.SemiBold : FontWeights.Normal,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 180,
            },
            Style = (Style)Application.Current.Resources["BreadcrumbButtonStyle"],
            Tag = path,
            VerticalAlignment = VerticalAlignment.Center,
        };

        if (isCurrent)
        {
            button.IsHitTestVisible = false;
        }
        else
        {
            button.Click += Crumb_Click;
        }

        BreadcrumbPanel.Children.Add(button);
    }

    private void Crumb_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string path })
        {
            NavigateTo(path);
        }
    }

    private void UpdateStatus()
    {
        if (_tree is null)
        {
            return;
        }

        if (_searchQuery.Length > 0)
        {
            StatusCountsText.Text = $"搜索结果 {_rows.Count} 项";
        }
        else
        {
            var folders = 0;
            var files = 0;
            foreach (var row in _rows)
            {
                if (row.IsDirectory)
                {
                    folders++;
                }
                else
                {
                    files++;
                }
            }

            StatusCountsText.Text = $"{folders} 个文件夹，{files} 个文件";
        }

        UpdateSelectionStatus();
    }

    private void UpdateSelectionStatus()
    {
        if (StatusSelectedText is null)
        {
            return;
        }

        var count = _viewMode switch
        {
            "List" => ListView.SelectedItems.Count,
            "Tiles" => TileGridView.SelectedItems.Count,
            _ => LargeGridView.SelectedItems.Count,
        };

        if (count > 0)
        {
            StatusSelectedText.Text = $"已选择 {count} 项";
            StatusSelectedText.Visibility = Visibility.Visible;
        }
        else
        {
            StatusSelectedText.Visibility = Visibility.Collapsed;
        }
    }

    private void ItemsView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initialized)
        {
            UpdateSelectionStatus();
        }
    }

    private void ItemsView_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        var row = ResolveRow(e.OriginalSource);
        if (row is null)
        {
            return;
        }

        e.Handled = true;
        ActivateRow(row);
    }

    private void ItemsView_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter && ActiveView.SelectedItem is EntryRow row)
        {
            e.Handled = true;
            ActivateRow(row);
        }
    }

    private static EntryRow? ResolveRow(object originalSource)
    {
        if (originalSource is not DependencyObject current)
        {
            return null;
        }

        while (current is not null)
        {
            if (current is ListViewItem or GridViewItem)
            {
                if (current is FrameworkElement element)
                {
                    return element.DataContext as EntryRow ?? (element as ContentControl)?.Content as EntryRow;
                }
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }

    private void ActivateRow(EntryRow row)
    {
        if (_tree is null)
        {
            return;
        }

        if (row.IsDirectory)
        {
            NavigateTo(row.FullPath);
            return;
        }

        if (_searchQuery.Length > 0)
        {
            _tree.TryGetNode(row.FullPath, out var node);
            var slash = row.FullPath.LastIndexOf('/');
            var parent = slash > 0 ? row.FullPath[..slash] : string.Empty;
            NavigateTo(parent, node);
        }
    }

    // ---------------------------------------------------------------------
    // Search
    // ---------------------------------------------------------------------

    private void SearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (_suppressSearch || !_initialized)
        {
            return;
        }

        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
        {
            ApplySearch(sender.Text);
        }
    }

    private void SearchBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        if (!_suppressSearch && _initialized)
        {
            ApplySearch(sender.Text);
        }
    }

    private void ApplySearch(string? text)
    {
        if (_tree is null)
        {
            return;
        }

        var query = (text ?? string.Empty).Trim();
        if (string.Equals(query, _searchQuery, StringComparison.Ordinal))
        {
            return;
        }

        _searchQuery = query;
        RefreshRows();
    }

    // ---------------------------------------------------------------------
    // Toolbar actions
    // ---------------------------------------------------------------------

    private async void EmptyOpenButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_busy)
        {
            await App.Shell.BeginBrowseAsync();
        }
    }

    private async void AddFilesButton_Click(object sender, RoutedEventArgs e)
    {
        await DialogHelper.ShowComingSoonAsync(XamlRoot, "添加文件");
    }

    private async void DeleteFilesButton_Click(object sender, RoutedEventArgs e)
    {
        await DialogHelper.ShowComingSoonAsync(XamlRoot, "删除文件");
    }

    private async void ExtractSplitButton_Click(SplitButton sender, SplitButtonClickEventArgs args)
    {
        await ExtractDefaultAsync();
    }

    private async void ExtractDefault_Click(object sender, RoutedEventArgs e)
    {
        await ExtractDefaultAsync();
    }

    private async void ExtractSmart_Click(object sender, RoutedEventArgs e)
    {
        await ExtractSmartAsync();
    }

    private async void ExtractAdvanced_Click(object sender, RoutedEventArgs e)
    {
        await ExtractAdvancedAsync();
    }

    private async void TestArchive_Click(object sender, RoutedEventArgs e)
    {
        await TestArchiveAsync();
    }

    private void TopMostToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_initialized)
        {
            TopMostChanged?.Invoke(this, TopMostToggle.IsChecked == true);
        }
    }

    private void NoticeActionButton_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(_lastDestination))
        {
            OpenFolderInExplorer(_lastDestination);
        }
    }

    // ---------------------------------------------------------------------
    // Extraction flows
    // ---------------------------------------------------------------------

    private async Task ExtractDefaultAsync()
    {
        if (_session is null || _busy)
        {
            return;
        }

        var destination = ExtractPlanner.GetDefaultDestination(_session.OriginalPath);
        if (HasExistingContent(destination))
        {
            var confirmed = await DialogHelper.ConfirmAsync(
                XamlRoot,
                "目标文件夹已存在",
                $"目标文件夹“{Path.GetFileName(destination)}”中已有内容。继续解压可能会覆盖其中的同名文件。",
                "继续解压");
            if (!confirmed)
            {
                return;
            }
        }

        await RunExtractionAsync(new ExtractOptions { DestinationRoot = destination }, "正在解压…", openAfter: false);
    }

    private async Task ExtractSmartAsync()
    {
        if (_session is null || _busy)
        {
            return;
        }

        var entries = _session.Entries;
        var destination = ExtractPlanner.GetSmartDestination(_session.OriginalPath, entries);
        var direct = ExtractPlanner.ShouldExtractDirect(entries);
        var conflict = direct ? HasTopLevelConflict(destination, entries) : HasExistingContent(destination);

        if (conflict)
        {
            var message = direct
                ? $"目标位置“{destination}”中已存在与压缩包内容同名的文件或文件夹。继续智能解压将覆盖同名内容。"
                : $"目标文件夹“{Path.GetFileName(destination)}”中已有内容。继续解压可能会覆盖其中的同名文件。";
            var confirmed = await DialogHelper.ConfirmAsync(XamlRoot, "目标位置已有同名内容", message, "继续解压");
            if (!confirmed)
            {
                return;
            }
        }

        await RunExtractionAsync(new ExtractOptions { DestinationRoot = destination }, "正在智能解压…", openAfter: false);
    }

    private async Task ExtractAdvancedAsync()
    {
        if (_session is null || _busy)
        {
            return;
        }

        var defaultTarget = Path.GetDirectoryName(_session.OriginalPath) ?? ExtractPlanner.GetDefaultDestination(_session.OriginalPath);
        var defaultSubfolder = ArchiveFormats.GetBaseName(_session.OriginalPath);
        var dialog = new AdvancedExtractDialog(
            App.Shell,
            defaultTarget,
            defaultSubfolder,
            _knownPassword ?? _session.Password)
        {
            XamlRoot = XamlRoot,
            RequestedTheme = ActualTheme,
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        var options = new ExtractOptions
        {
            DestinationRoot = dialog.Destination,
            Overwrite = dialog.Overwrite,
            Password = dialog.Password,
        };

        await RunExtractionAsync(options, "正在解压…", dialog.OpenAfter);
    }

    private async Task RunExtractionAsync(ExtractOptions options, string title, bool openAfter)
    {
        var session = _session;
        if (session is null)
        {
            return;
        }

        _busy = true;
        using var cts = new CancellationTokenSource();
        _operationCts = cts;
        var token = cts.Token;
        string? password = options.Password ?? _knownPassword;
        string destination;

        try
        {
            destination = Path.GetFullPath(options.DestinationRoot);
            var destinationExistedBefore = Directory.Exists(destination);
            ExtractResult? result = null;

            while (result is null)
            {
                try
                {
                    App.Shell.ShowProgress(title, string.Empty);
                    var progress = new Progress<ExtractProgress>(App.Shell.UpdateProgress);
                    result = await _service.ExtractAsync(
                        session,
                        options with { Password = password },
                        progress,
                        token);

                    if (!string.IsNullOrEmpty(password))
                    {
                        _knownPassword = password;
                    }
                }
                catch (ArchivePasswordException ex)
                {
                    App.Shell.HideProgress();
                    if (token.IsCancellationRequested)
                    {
                        throw new OperationCanceledException(token);
                    }

                    var dialog = new PasswordDialog(ex.IsWrongPassword)
                    {
                        XamlRoot = XamlRoot,
                        RequestedTheme = ActualTheme,
                    };

                    if (await dialog.ShowAsync() != ContentDialogResult.Primary)
                    {
                        // 7z may create empty placeholder files before it reports that a password
                        // is required. Clean them up when this operation created the destination.
                        if (!destinationExistedBefore)
                        {
                            try
                            {
                                if (Directory.Exists(destination))
                                {
                                    Directory.Delete(destination, recursive: true);
                                }
                            }
                            catch (Exception)
                            {
                                // Best effort only; the cancellation notice below matters more.
                            }
                        }

                        ShowNotice("已取消解压", "未输入密码，已取消解压。", InfoBarSeverity.Informational);
                        return;
                    }

                    password = dialog.Password;
                }
            }

            App.Shell.HideProgress();
            _lastDestination = destination;

            if (result.HasWarnings)
            {
                ShowNotice(
                    "解压完成（有警告）",
                    $"部分文件可能未能正确解压：{result.WarningText}\n目标位置：{destination}",
                    InfoBarSeverity.Warning,
                    showOpenFolder: true);
            }
            else
            {
                ShowNotice("解压完成", $"已解压到：{destination}", InfoBarSeverity.Success, showOpenFolder: true);
            }

            if (openAfter)
            {
                OpenFolderInExplorer(destination);
            }
        }
        catch (OperationCanceledException)
        {
            ShowNotice("已取消解压", "解压操作已取消，可能已有一部分文件被写入目标文件夹。", InfoBarSeverity.Warning);
        }
        catch (UnsafeArchiveException ex)
        {
            var details = string.Join("；", ex.Issues.Take(3).Select(issue => $"{issue.EntryPath}（{issue.Reason}）"));
            ShowNotice("已阻止不安全的解压", $"{ex.Message} {details}", InfoBarSeverity.Error);
        }
        catch (ArchiveException ex)
        {
            ShowNotice("解压失败", ex.Message, InfoBarSeverity.Error);
        }
        catch (Exception ex)
        {
            ShowNotice("解压失败", "解压时发生意外错误：" + ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            App.Shell.HideProgress();
            _operationCts = null;
            _busy = false;
        }
    }

    private async Task TestArchiveAsync()
    {
        var session = _session;
        if (session is null || _busy)
        {
            return;
        }

        _busy = true;
        using var cts = new CancellationTokenSource();
        _operationCts = cts;
        var token = cts.Token;
        string? password = _knownPassword;

        try
        {
            TestResult? result = null;

            while (result is null)
            {
                try
                {
                    App.Shell.ShowProgress("正在测试压缩包…", Path.GetFileName(session.OriginalPath));
                    var progress = new Progress<ExtractProgress>(App.Shell.UpdateProgress);
                    result = await _service.TestAsync(session, password, progress, token);

                    if (!string.IsNullOrEmpty(password))
                    {
                        _knownPassword = password;
                    }
                }
                catch (ArchivePasswordException ex)
                {
                    App.Shell.HideProgress();
                    if (token.IsCancellationRequested)
                    {
                        throw new OperationCanceledException(token);
                    }

                    var dialog = new PasswordDialog(ex.IsWrongPassword)
                    {
                        XamlRoot = XamlRoot,
                        RequestedTheme = ActualTheme,
                    };

                    if (await dialog.ShowAsync() != ContentDialogResult.Primary)
                    {
                        ShowNotice("已取消测试", "未输入密码，已取消测试。", InfoBarSeverity.Informational);
                        return;
                    }

                    password = dialog.Password;
                }
            }

            App.Shell.HideProgress();

            if (result.Success)
            {
                ShowNotice("测试完成", "测试通过：压缩包完整无损。", InfoBarSeverity.Success);
            }
            else
            {
                var message = string.IsNullOrWhiteSpace(result.Message)
                    ? "测试未通过：压缩包可能已损坏。"
                    : result.Message!;
                ShowNotice("测试完成", message, InfoBarSeverity.Warning);
            }
        }
        catch (OperationCanceledException)
        {
            ShowNotice("已取消测试", "测试操作已取消。", InfoBarSeverity.Informational);
        }
        catch (ArchiveException ex)
        {
            ShowNotice("测试失败", ex.Message, InfoBarSeverity.Error);
        }
        catch (Exception ex)
        {
            ShowNotice("测试失败", "测试时发生意外错误：" + ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            App.Shell.HideProgress();
            _operationCts = null;
            _busy = false;
        }
    }

    // ---------------------------------------------------------------------
    // Helpers
    // ---------------------------------------------------------------------

    private static bool HasExistingContent(string directory)
    {
        try
        {
            return Directory.Exists(directory) && Directory.EnumerateFileSystemEntries(directory).Any();
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static bool HasTopLevelConflict(string destination, IReadOnlyList<ArchiveEntry> entries)
    {
        foreach (var item in ExtractPlanner.GetTopLevelItems(entries))
        {
            var candidate = Path.Combine(destination, item);
            if (File.Exists(candidate) || Directory.Exists(candidate))
            {
                return true;
            }
        }

        return false;
    }

    private void ShowNotice(string title, string message, InfoBarSeverity severity, bool showOpenFolder = false)
    {
        NoticeBar.Title = title;
        NoticeBar.Message = message;
        NoticeBar.Severity = severity;
        NoticeActionButton.Visibility = showOpenFolder && !string.IsNullOrEmpty(_lastDestination)
            ? Visibility.Visible
            : Visibility.Collapsed;
        NoticeBar.IsOpen = true;
    }

    private void ClearNotice()
    {
        NoticeBar.IsOpen = false;
        NoticeActionButton.Visibility = Visibility.Collapsed;
    }

    private static void OpenFolderInExplorer(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
            }
        }
        catch (Exception)
        {
            // Opening Explorer is best-effort.
        }
    }
}
