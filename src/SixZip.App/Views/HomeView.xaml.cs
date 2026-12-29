using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using SixZip.Models;
using SixZip.Services;

namespace SixZip.Views;

public sealed partial class HomeView : UserControl
{
    private readonly AppearanceService _appearance;
    private readonly SettingsService _settings;
    private readonly List<ColorSwatch> _swatches;
    private bool _initialized;
    private bool _syncing;

    public HomeView(AppearanceService appearance, SettingsService settings)
    {
        _appearance = appearance;
        _settings = settings;
        InitializeComponent();

        _swatches = BuildSwatches();
        ColorGrid.ItemsSource = _swatches;
        SyncAppearanceControls();
        _initialized = true;
    }

    private static List<ColorSwatch> BuildSwatches()
    {
        (string Hex, string Name)[] presets =
        [
            ("#1F2937", "石墨灰"),
            ("#0F172A", "午夜蓝"),
            ("#0B2545", "深海蓝"),
            ("#14532D", "森林绿"),
            ("#3B0764", "暗夜紫"),
            ("#4C0519", "酒红"),
            ("#3F3F46", "锌灰"),
            ("#0E7490", "天青"),
            ("#92400E", "琥珀"),
            ("#831843", "樱粉"),
            ("#E5E7EB", "雾白"),
            ("#F8FAFC", "瓷白"),
        ];

        return presets
            .Select(preset => new ColorSwatch
            {
                Hex = preset.Hex,
                Name = preset.Name,
                Brush = new SolidColorBrush(AppearanceService.ParseColor(preset.Hex)),
            })
            .ToList();
    }

    private void SyncAppearanceControls()
    {
        _syncing = true;
        try
        {
            var settings = _settings.Current;
            ThemeOptions.SelectedIndex = (int)settings.Theme;
            BackdropBox.SelectedIndex = (int)settings.Backdrop;
            ColorGrid.SelectedItem = _swatches.FirstOrDefault(
                swatch => string.Equals(swatch.Hex, settings.SolidColor, StringComparison.OrdinalIgnoreCase));
            UpdateWallpaperInfo();
        }
        finally
        {
            _syncing = false;
        }
    }

    private void UpdateWallpaperInfo()
    {
        var wallpaperPath = _settings.GetWallpaperPath();
        WallpaperNameText.Text = wallpaperPath is null
            ? "未选择壁纸"
            : "当前壁纸：" + Path.GetFileName(wallpaperPath) + "（保存在应用数据中）";
        RemoveWallpaperButton.IsEnabled = wallpaperPath is not null;
    }

    private void AppearanceFlyout_Opening(object sender, object e)
    {
        SyncAppearanceControls();
    }

    private async void ThemeOptions_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || !_initialized || ThemeOptions is null || ThemeOptions.SelectedIndex < 0)
        {
            return;
        }

        _settings.Current.Theme = (ThemePreference)ThemeOptions.SelectedIndex;
        _appearance.ApplyTheme();
        await _settings.SaveAsync();
    }

    private async void BackdropBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || !_initialized || BackdropBox is null || BackdropBox.SelectedIndex < 0)
        {
            return;
        }

        var selected = (BackdropPreference)BackdropBox.SelectedIndex;
        if (selected == BackdropPreference.Wallpaper && _settings.GetWallpaperPath() is null)
        {
            var path = await FilePickerService.PickWallpaperAsync(App.Shell);
            if (string.IsNullOrEmpty(path))
            {
                SyncAppearanceControls();
                return;
            }

            var applied = await _appearance.SetWallpaperAsync(path);
            if (!applied)
            {
                await DialogHelper.ShowMessageAsync(
                    XamlRoot,
                    "无法设置壁纸",
                    "所选图片无法读取或格式不受支持，请尝试 JPG、PNG、BMP、GIF 或 WebP 图片。");
            }

            SyncAppearanceControls();
            return;
        }

        _settings.Current.Backdrop = selected;
        _appearance.ApplyBackdrop();
        await _settings.SaveAsync();
        UpdateWallpaperInfo();
    }

    private async void PickWallpaperButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_initialized)
        {
            return;
        }

        var path = await FilePickerService.PickWallpaperAsync(App.Shell);
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        var applied = await _appearance.SetWallpaperAsync(path);
        if (!applied)
        {
            await DialogHelper.ShowMessageAsync(
                XamlRoot,
                "无法设置壁纸",
                "所选图片无法读取或格式不受支持，请尝试 JPG、PNG、BMP、GIF 或 WebP 图片。");
        }

        SyncAppearanceControls();
    }

    private async void RemoveWallpaperButton_Click(object sender, RoutedEventArgs e)
    {
        await _appearance.RemoveWallpaperAsync();
        SyncAppearanceControls();
    }

    private async void ColorGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || !_initialized || ColorGrid is null)
        {
            return;
        }

        if (ColorGrid.SelectedItem is not ColorSwatch swatch)
        {
            return;
        }

        _settings.Current.SolidColor = swatch.Hex;
        _settings.Current.Backdrop = BackdropPreference.Solid;
        _appearance.ApplyBackdrop();

        _syncing = true;
        BackdropBox.SelectedIndex = (int)BackdropPreference.Solid;
        _syncing = false;

        await _settings.SaveAsync();
        UpdateWallpaperInfo();
    }

    private async void ResetAppearance_Click(object sender, RoutedEventArgs e)
    {
        var settings = _settings.Current;
        settings.Theme = ThemePreference.System;
        settings.Backdrop = BackdropPreference.Auto;
        settings.SolidColor = "#1F2937";
        _appearance.Apply();
        await _settings.SaveAsync();
        SyncAppearanceControls();
    }

    private async void CreateArchiveButton_Click(object sender, RoutedEventArgs e)
    {
        await DialogHelper.ShowComingSoonAsync(XamlRoot, "创建压缩包");
    }

    private async void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        await App.Shell.BeginBrowseAsync();
    }

    private async void VersionLink_Click(object sender, RoutedEventArgs e)
    {
        await App.Shell.ShowAboutAsync();
    }
}
