using Microsoft.UI.Xaml;
using SixZip.Core.Archives;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace SixZip.Services;

public static class FilePickerService
{
    public static async Task<string?> PickArchiveAsync(Window window)
    {
        var picker = new FileOpenPicker
        {
            SuggestedStartLocation = PickerLocationId.Downloads,
            ViewMode = PickerViewMode.List,
        };
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(window));
        picker.FileTypeFilter.Add("*");

        foreach (var extension in ArchiveFormats.FilePickerExtensions)
        {
            if (!picker.FileTypeFilter.Contains(extension))
            {
                picker.FileTypeFilter.Add(extension);
            }
        }

        var file = await picker.PickSingleFileAsync();
        return file?.Path;
    }

    public static async Task<string?> PickWallpaperAsync(Window window)
    {
        var picker = new FileOpenPicker
        {
            SuggestedStartLocation = PickerLocationId.PicturesLibrary,
            ViewMode = PickerViewMode.Thumbnail,
        };
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(window));

        foreach (var extension in new[] { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp", ".tif", ".tiff" })
        {
            picker.FileTypeFilter.Add(extension);
        }

        var file = await picker.PickSingleFileAsync();
        return file?.Path;
    }

    public static async Task<string?> PickFolderAsync(Window window)
    {
        var picker = new FolderPicker
        {
            SuggestedStartLocation = PickerLocationId.Downloads,
        };
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(window));
        picker.FileTypeFilter.Add("*");

        var folder = await picker.PickSingleFolderAsync();
        return folder?.Path;
    }
}
