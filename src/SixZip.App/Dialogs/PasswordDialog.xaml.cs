using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace SixZip.Dialogs;

public sealed partial class PasswordDialog : ContentDialog
{
    public PasswordDialog(bool isWrongPassword)
    {
        InitializeComponent();
        if (isWrongPassword)
        {
            ErrorText.Text = "密码错误，请重新输入。";
            ErrorText.Visibility = Visibility.Visible;
        }
    }

    public string Password => PasswordInput.Password;

    private void OnOpened(ContentDialog sender, ContentDialogOpenedEventArgs args)
    {
        PasswordInput.Focus(FocusState.Programmatic);
    }

    private void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (ErrorText.Visibility == Visibility.Visible)
        {
            ErrorText.Visibility = Visibility.Collapsed;
        }
    }

    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (string.IsNullOrEmpty(PasswordInput.Password))
        {
            args.Cancel = true;
            ErrorText.Text = "请输入密码。";
            ErrorText.Visibility = Visibility.Visible;
            PasswordInput.Focus(FocusState.Programmatic);
        }
    }
}
