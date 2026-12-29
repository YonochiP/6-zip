using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SixZip.Core.Archives;
using SixZip.Services;

namespace SixZip.Dialogs;

public sealed partial class AdvancedExtractDialog : ContentDialog
{
    private readonly Window _owner;

    public AdvancedExtractDialog(Window owner, string defaultTarget, string defaultSubfolder, string? knownPassword)
    {
        _owner = owner;
        InitializeComponent();
        TargetBox.Text = defaultTarget;
        SubfolderBox.Text = defaultSubfolder;
        SubfolderCheck.IsChecked = true;
        SubfolderBox.IsEnabled = true;
        if (!string.IsNullOrEmpty(knownPassword))
        {
            PasswordInput.Password = knownPassword;
        }
    }

    public string Destination { get; private set; } = string.Empty;

    public OverwriteMode Overwrite { get; private set; } = OverwriteMode.Overwrite;

    public string? Password { get; private set; }

    public bool OpenAfter { get; private set; }

    private void OnSubfolderToggled(object sender, RoutedEventArgs e)
    {
        if (SubfolderBox is not null)
        {
            SubfolderBox.IsEnabled = SubfolderCheck.IsChecked == true;
        }
    }

    private async void OnBrowseClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var folder = await FilePickerService.PickFolderAsync(_owner);
            if (!string.IsNullOrEmpty(folder))
            {
                TargetBox.Text = folder;
                HideError();
            }
        }
        catch (Exception)
        {
            ShowError("无法打开文件夹选择器，请直接输入路径。");
        }
    }

    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var target = TargetBox.Text.Trim();
        if (target.Length == 0)
        {
            args.Cancel = true;
            ShowError("请选择或输入目标文件夹。");
            return;
        }

        string fullTarget;
        try
        {
            if (target.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            {
                throw new ArgumentException("invalid path characters");
            }

            fullTarget = Path.GetFullPath(target);
        }
        catch (Exception)
        {
            args.Cancel = true;
            ShowError("目标文件夹路径无效，请检查后重试。");
            return;
        }

        var destination = fullTarget;
        if (SubfolderCheck.IsChecked == true)
        {
            var subfolder = SubfolderBox.Text.Trim();
            if (!IsValidFolderName(subfolder))
            {
                args.Cancel = true;
                ShowError("子文件夹名称无效：不能为空，不能包含 \\ / : * ? \" < > | 等字符，也不能以点或空格结尾。");
                return;
            }

            destination = Path.Combine(fullTarget, subfolder);
        }

        Destination = destination;
        Overwrite = OverwriteOptions.SelectedIndex switch
        {
            1 => OverwriteMode.Skip,
            2 => OverwriteMode.Rename,
            _ => OverwriteMode.Overwrite,
        };
        Password = string.IsNullOrEmpty(PasswordInput.Password) ? null : PasswordInput.Password;
        OpenAfter = OpenAfterCheck.IsChecked == true;
    }

    private static bool IsValidFolderName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name is "." or "..")
        {
            return false;
        }

        if (name.EndsWith('.') || name.EndsWith(' '))
        {
            return false;
        }

        return name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
            && name.IndexOf('/') < 0
            && name.IndexOf('\\') < 0;
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    private void HideError()
    {
        ErrorText.Visibility = Visibility.Collapsed;
    }
}
