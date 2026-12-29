using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SixZip.Core.Archives;
using SixZip.Dialogs;
using SixZip.Services;
using SixZip.Views;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.Storage;
using WinRT.Interop;

namespace SixZip;

public sealed partial class MainWindow : Window
{
    private readonly SettingsService _settings = new();
    private readonly AppearanceService _appearance;
    private readonly HomeView _homeView;
    private readonly ArchiveView _archiveView;
    private readonly ToolsView _toolsView;

    private readonly IntPtr _hwnd;
    private bool _customTitleBar;
    private bool _closedHandled;
    private double _titleBarHeight = 48;

    public MainWindow()
    {
        InitializeComponent();
        _hwnd = WindowNative.GetWindowHandle(this);

        _appearance = new AppearanceService(this, RootGrid, WallpaperImage, SolidLayer, _settings);
        _archiveView = new ArchiveView(_settings);
        _homeView = new HomeView(_appearance, _settings);
        _toolsView = new ToolsView();

        PageHost.Children.Add(_archiveView);
        PageHost.Children.Add(_homeView);
        PageHost.Children.Add(_toolsView);

        _archiveView.TopMostChanged += (_, topMost) => NativeWindow.SetTopMost(_hwnd, topMost);

        ConfigureWindow();
        Closed += OnWindowClosed;
    }

    public async Task InitializeAsync()
    {
        await _settings.LoadAsync();
        ApplyWindowGeometry();

        if (_customTitleBar)
        {
            UpdateTitleBarInsets();
        }

        _appearance.Apply();
        SelectPage(HomeNavItem);
    }

    // ---------------------------------------------------------------------
    // Window / title bar
    // ---------------------------------------------------------------------

    private void ConfigureWindow()
    {
        Title = "6Zip";

        try
        {
            var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
            if (File.Exists(iconPath))
            {
                AppWindow.SetIcon(iconPath);
            }
        }
        catch (Exception)
        {
            // The window icon is cosmetic.
        }

        try
        {
            _customTitleBar = AppWindowTitleBar.IsCustomizationSupported();
            if (!_customTitleBar)
            {
                HideCustomTitleBar();
                return;
            }

            ExtendsContentIntoTitleBar = true;
            SetTitleBar(TitleBarDragRegion);

            var titleBar = AppWindow.TitleBar;
            titleBar.ButtonBackgroundColor = Colors.Transparent;
            titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;

            try
            {
                titleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
            }
            catch (Exception)
            {
                // Older Windows 11 builds only support the standard caption height.
            }

            try
            {
                if (titleBar.Height > 0)
                {
                    _titleBarHeight = titleBar.Height;
                }
                else
                {
                    _titleBarHeight = AppearanceService.IsWindows11 ? 48 : 32;
                }
            }
            catch (Exception)
            {
                _titleBarHeight = AppearanceService.IsWindows11 ? 48 : 32;
            }

            TitleBarRow.Height = new GridLength(_titleBarHeight);
            TitleBarDragRegion.Height = _titleBarHeight;
            TitleBarContent.Height = _titleBarHeight;

            UpdateTitleBarInsets();
            AppWindow.Changed += OnAppWindowChanged;
        }
        catch (Exception)
        {
            _customTitleBar = false;
            HideCustomTitleBar();
        }
    }

    private void HideCustomTitleBar()
    {
        TitleBarRow.Height = new GridLength(0);
        TitleBarDragRegion.Visibility = Visibility.Collapsed;
        TitleBarContent.Visibility = Visibility.Collapsed;
    }

    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (args.DidSizeChange || args.DidPositionChange || args.DidVisibilityChange)
        {
            UpdateTitleBarInsets();
        }
    }

    private void UpdateTitleBarInsets()
    {
        if (!_customTitleBar)
        {
            return;
        }

        try
        {
            var scale = NativeWindow.GetDpiScale(_hwnd);
            var inset = AppWindow.TitleBar.RightInset;
            var padding = inset > 0 ? inset / scale : 140;
            TitleBarContent.Margin = new Thickness(0, 0, Math.Max(0, padding), 0);
        }
        catch (Exception)
        {
            TitleBarContent.Margin = new Thickness(0, 0, 140, 0);
        }
    }

    private void ApplyWindowGeometry()
    {
        try
        {
            var scale = NativeWindow.GetDpiScale(_hwnd);
            if (scale <= 0)
            {
                scale = 1;
            }

            var width = (int)Math.Round(Math.Clamp(_settings.Current.WindowWidth, 900, 5000) * scale);
            var height = (int)Math.Round(Math.Clamp(_settings.Current.WindowHeight, 600, 4000) * scale);
            AppWindow.ResizeClient(new SizeInt32(width, height));

            var display = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
            if (display is not null)
            {
                var workArea = display.WorkArea;
                var size = AppWindow.Size;
                var x = workArea.X + Math.Max(0, (workArea.Width - size.Width) / 2);
                var y = workArea.Y + Math.Max(0, (workArea.Height - size.Height) / 2);
                AppWindow.Move(new PointInt32(x, y));
            }
        }
        catch (Exception)
        {
            // Keep the system-provided default window position and size.
        }
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        if (_closedHandled)
        {
            return;
        }

        _closedHandled = true;

        try
        {
            var scale = NativeWindow.GetDpiScale(_hwnd);
            if (scale > 0)
            {
                var size = AppWindow.ClientSize;
                if (size.Width > 0 && size.Height > 0)
                {
                    _settings.Current.WindowWidth = (int)Math.Round(size.Width / scale);
                    _settings.Current.WindowHeight = (int)Math.Round(size.Height / scale);
                }
            }
        }
        catch (Exception)
        {
            // Ignore geometry read failures while closing.
        }

        _archiveView.Shutdown();
        _settings.SaveSync();
    }

    // ---------------------------------------------------------------------
    // Navigation
    // ---------------------------------------------------------------------

    private void SelectPage(SelectorBarItem item)
    {
        if (!ReferenceEquals(NavBar.SelectedItem, item))
        {
            NavBar.SelectedItem = item;
        }
        else
        {
            ShowPage(item);
        }
    }

    private void SelectArchivePage() => SelectPage(ArchiveNavItem);

    private void NavBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (sender.SelectedItem is SelectorBarItem item)
        {
            ShowPage(item);
        }
    }

    private void ShowPage(SelectorBarItem item)
    {
        var page = ReferenceEquals(item, ArchiveNavItem) ? 0
            : ReferenceEquals(item, ToolsNavItem) ? 2
            : 1;

        _archiveView.Visibility = page == 0 ? Visibility.Visible : Visibility.Collapsed;
        _homeView.Visibility = page == 1 ? Visibility.Visible : Visibility.Collapsed;
        _toolsView.Visibility = page == 2 ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---------------------------------------------------------------------
    // Public actions used by the pages
    // ---------------------------------------------------------------------

    public async Task BeginBrowseAsync()
    {
        if (_archiveView.IsBusy)
        {
            return;
        }

        string? path;
        try
        {
            path = await FilePickerService.PickArchiveAsync(this);
        }
        catch (Exception ex)
        {
            await DialogHelper.ShowMessageAsync(RootGrid.XamlRoot, "无法打开文件选择器", ex.Message);
            return;
        }

        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        SelectArchivePage();
        await _archiveView.OpenArchiveAsync(path);
    }

    public async Task OpenFromCommandLineAsync(string path)
    {
        // The window content is not necessarily loaded right after Activate(); wait so that
        // XamlRoot is available for any dialog (e.g. the password prompt) that the open needs.
        await WaitForContentLoadedAsync();
        if (_archiveView.IsBusy)
        {
            return;
        }

        SelectArchivePage();
        await _archiveView.OpenArchiveAsync(path);
    }

    public Task WaitForContentLoadedAsync()
    {
        if (RootGrid.IsLoaded)
        {
            return Task.CompletedTask;
        }

        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnLoaded(object sender, RoutedEventArgs e)
        {
            RootGrid.Loaded -= OnLoaded;
            tcs.TrySetResult();
        }

        RootGrid.Loaded += OnLoaded;
        return tcs.Task;
    }

    public async Task ShowAboutAsync()
    {
        var dialog = new AboutDialog
        {
            XamlRoot = RootGrid.XamlRoot,
            RequestedTheme = RootGrid.ActualTheme,
        };
        await dialog.ShowAsync();
    }

    // ---------------------------------------------------------------------
    // Drag & drop
    // ---------------------------------------------------------------------

    private void RootGrid_DragOver(object sender, DragEventArgs e)
    {
        if (_archiveView.IsBusy || !e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            e.AcceptedOperation = DataPackageOperation.None;
            return;
        }

        e.AcceptedOperation = DataPackageOperation.Copy;
        e.DragUIOverride.Caption = "打开压缩包";
        e.DragUIOverride.IsCaptionVisible = true;
        e.DragUIOverride.IsGlyphVisible = true;
    }

    private async void RootGrid_Drop(object sender, DragEventArgs e)
    {
        if (_archiveView.IsBusy || !e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            return;
        }

        try
        {
            var items = await e.DataView.GetStorageItemsAsync();
            foreach (var item in items)
            {
                if (item is StorageFile file && !string.IsNullOrEmpty(file.Path))
                {
                    SelectArchivePage();
                    await _archiveView.OpenArchiveAsync(file.Path);
                    return;
                }
            }
        }
        catch (Exception)
        {
            // Ignore drops that do not expose a usable file path.
        }
    }

    // ---------------------------------------------------------------------
    // Progress overlay
    // ---------------------------------------------------------------------

    public void ShowIndeterminateProgress(string title, string detail = "")
    {
        ProgressTitle.Text = title;
        ProgressFileText.Text = detail;
        ProgressBar.IsIndeterminate = true;
        ProgressBar.Value = 0;
        ProgressPercentText.Text = string.Empty;
        ProgressCancelButton.IsEnabled = true;
        ProgressCancelButton.Content = "取消";
        ProgressOverlay.Visibility = Visibility.Visible;
    }

    public void ShowProgress(string title, string detail = "")
    {
        ProgressTitle.Text = title;
        ProgressFileText.Text = detail;
        ProgressBar.IsIndeterminate = false;
        ProgressBar.Value = 0;
        ProgressPercentText.Text = "0%";
        ProgressCancelButton.IsEnabled = true;
        ProgressCancelButton.Content = "取消";
        ProgressOverlay.Visibility = Visibility.Visible;
    }

    public void UpdateProgress(ExtractProgress progress)
    {
        if (ProgressOverlay.Visibility != Visibility.Visible)
        {
            return;
        }

        ProgressBar.IsIndeterminate = false;
        ProgressBar.Value = Math.Clamp(progress.Percent, 0, 100);
        ProgressPercentText.Text = $"{Math.Clamp(progress.Percent, 0, 100)}%";

        if (!string.IsNullOrEmpty(progress.CurrentFile))
        {
            ProgressFileText.Text = progress.CurrentFile;
        }
    }

    public void HideProgress()
    {
        ProgressOverlay.Visibility = Visibility.Collapsed;
        ProgressBar.IsIndeterminate = false;
    }

    private void ProgressCancelButton_Click(object sender, RoutedEventArgs e)
    {
        ProgressCancelButton.IsEnabled = false;
        ProgressCancelButton.Content = "正在取消…";
        _archiveView.CancelCurrentOperation();
    }
}
