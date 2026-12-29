using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace SixZip.Services;

/// <summary>Small helpers for consistent ContentDialogs.</summary>
public static class DialogHelper
{
    public static async Task ShowMessageAsync(
        XamlRoot xamlRoot,
        string title,
        string message,
        string closeText = "确定")
    {
        var dialog = new ContentDialog
        {
            XamlRoot = xamlRoot,
            RequestedTheme = ResolveTheme(xamlRoot),
            Title = title,
            Content = new TextBlock
            {
                Text = message,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 420,
            },
            CloseButtonText = closeText,
            DefaultButton = ContentDialogButton.Close,
        };

        await dialog.ShowAsync();
    }

    public static Task ShowComingSoonAsync(XamlRoot xamlRoot, string feature)
    {
        return ShowMessageAsync(
            xamlRoot,
            "正在开发中",
            $"“{feature}”功能正在开发中，将在后续版本中提供，敬请期待。",
            "知道了");
    }

    public static async Task<bool> ConfirmAsync(
        XamlRoot xamlRoot,
        string title,
        string message,
        string primaryText,
        string closeText = "取消")
    {
        var dialog = new ContentDialog
        {
            XamlRoot = xamlRoot,
            RequestedTheme = ResolveTheme(xamlRoot),
            Title = title,
            Content = new TextBlock
            {
                Text = message,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 420,
            },
            PrimaryButtonText = primaryText,
            CloseButtonText = closeText,
            DefaultButton = ContentDialogButton.Close,
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    public static ElementTheme ResolveTheme(XamlRoot xamlRoot) =>
        xamlRoot.Content is FrameworkElement element ? element.ActualTheme : ElementTheme.Default;
}
