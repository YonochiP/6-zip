using Microsoft.UI;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using SixZip.Models;
using Windows.UI.ViewManagement;

namespace SixZip.Services;

/// <summary>
/// Applies the selected theme and window backdrop (Mica, Acrylic, custom wallpaper or solid color).
/// High contrast mode always disables transparency and wallpaper.
/// </summary>
public sealed class AppearanceService
{
    private static readonly string[] AllowedWallpaperExtensions =
    [
        ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp", ".tif", ".tiff",
    ];

    private readonly Window _window;
    private readonly FrameworkElement _root;
    private readonly Image _wallpaperImage;
    private readonly Border _solidLayer;
    private readonly SettingsService _settings;
    private readonly AccessibilitySettings _accessibility = new();
    private readonly UISettings _uiSettings = new();
    private bool _lastHighContrast;

    public AppearanceService(
        Window window,
        FrameworkElement root,
        Image wallpaperImage,
        Border solidLayer,
        SettingsService settings)
    {
        _window = window;
        _root = root;
        _wallpaperImage = wallpaperImage;
        _solidLayer = solidLayer;
        _settings = settings;

        // AccessibilitySettings.HighContrastChanged is unreliable on some Windows builds, so watch
        // UISettings.ColorValuesChanged instead and fall back to re-checking on every apply.
        try
        {
            _uiSettings.ColorValuesChanged += (_, _) =>
            {
                _root.DispatcherQueue.TryEnqueue(() =>
                {
                    if (IsHighContrast != _lastHighContrast)
                    {
                        ApplyBackdrop();
                    }
                });
            };
        }
        catch (Exception)
        {
            // High contrast is still evaluated whenever appearance settings are applied.
        }
    }

    public static bool IsWindows11 => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);

    public bool IsHighContrast
    {
        get
        {
            try
            {
                return _accessibility.HighContrast;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    public AppSettings Settings => _settings.Current;

    public void Apply()
    {
        ApplyTheme();
        ApplyBackdrop();
    }

    public void ApplyTheme()
    {
        _root.RequestedTheme = _settings.Current.Theme switch
        {
            ThemePreference.Light => ElementTheme.Light,
            ThemePreference.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };

        UpdateTitleBarTheme();
    }

    private void UpdateTitleBarTheme()
    {
        try
        {
            _window.AppWindow.TitleBar.PreferredTheme = _settings.Current.Theme switch
            {
                ThemePreference.Light => TitleBarTheme.Light,
                ThemePreference.Dark => TitleBarTheme.Dark,
                _ => TitleBarTheme.UseDefaultAppMode,
            };
        }
        catch (Exception)
        {
            // PreferredTheme is not available on every OS version; caption buttons then follow the system theme.
        }
    }

    public void ApplyBackdrop()
    {
        var settings = _settings.Current;
        var highContrast = IsHighContrast;
        _lastHighContrast = highContrast;

        if (highContrast)
        {
            // High contrast: no transparency, no wallpaper, no backdrop. The fallback layer paints the
            // system window color through the HighContrast theme dictionary.
            _window.SystemBackdrop = null;
            _wallpaperImage.Visibility = Visibility.Collapsed;
            _solidLayer.Visibility = Visibility.Collapsed;
            return;
        }

        var mode = settings.Backdrop;
        if (mode == BackdropPreference.Auto)
        {
            mode = IsWindows11 ? BackdropPreference.Mica : BackdropPreference.Acrylic;
        }

        switch (mode)
        {
            case BackdropPreference.Mica:
                if (TrySetBackdrop(new MicaBackdrop { Kind = MicaKind.Base }))
                {
                    HideWallpaperAndSolid();
                }
                else
                {
                    ApplyFallbackSolid(settings);
                }

                break;

            case BackdropPreference.Acrylic:
                if (TrySetBackdrop(new DesktopAcrylicBackdrop()))
                {
                    HideWallpaperAndSolid();
                }
                else
                {
                    ApplyFallbackSolid(settings);
                }

                break;

            case BackdropPreference.Wallpaper:
                var wallpaperPath = _settings.GetWallpaperPath();
                if (wallpaperPath is not null)
                {
                    _window.SystemBackdrop = null;
                    _solidLayer.Visibility = Visibility.Collapsed;
                    try
                    {
                        _wallpaperImage.Source = new BitmapImage(new Uri(wallpaperPath));
                        _wallpaperImage.Visibility = Visibility.Visible;
                    }
                    catch (Exception)
                    {
                        _wallpaperImage.Visibility = Visibility.Collapsed;
                    }
                }
                else
                {
                    ApplyFallbackSolid(settings);
                }

                break;

            default:
                ApplyFallbackSolid(settings);
                break;
        }
    }

    private bool TrySetBackdrop(SystemBackdrop backdrop)
    {
        try
        {
            _window.SystemBackdrop = backdrop;
            return true;
        }
        catch (Exception)
        {
            _window.SystemBackdrop = null;
            return false;
        }
    }

    private void ApplyFallbackSolid(AppSettings settings)
    {
        _window.SystemBackdrop = null;
        _wallpaperImage.Visibility = Visibility.Collapsed;
        _solidLayer.Background = new SolidColorBrush(ParseColor(settings.SolidColor));
        _solidLayer.Visibility = Visibility.Visible;
    }

    private void HideWallpaperAndSolid()
    {
        _wallpaperImage.Visibility = Visibility.Collapsed;
        _solidLayer.Visibility = Visibility.Collapsed;
    }

    /// <summary>Copies the chosen image into the app's wallpaper folder and applies it.</summary>
    public async Task<bool> SetWallpaperAsync(string sourcePath)
    {
        try
        {
            var extension = Path.GetExtension(sourcePath).ToLowerInvariant();
            if (!AllowedWallpaperExtensions.Contains(extension))
            {
                return false;
            }

            Directory.CreateDirectory(_settings.WallpaperDirectory);
            foreach (var existing in Directory.EnumerateFiles(_settings.WallpaperDirectory))
            {
                File.Delete(existing);
            }

            var fileName = "wallpaper" + extension;
            var destination = Path.Combine(_settings.WallpaperDirectory, fileName);
            await Task.Run(() => File.Copy(sourcePath, destination, overwrite: true)).ConfigureAwait(true);

            _settings.Current.WallpaperFile = fileName;
            _settings.Current.Backdrop = BackdropPreference.Wallpaper;
            await _settings.SaveAsync().ConfigureAwait(true);
            ApplyBackdrop();
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public async Task RemoveWallpaperAsync()
    {
        try
        {
            if (Directory.Exists(_settings.WallpaperDirectory))
            {
                foreach (var existing in Directory.EnumerateFiles(_settings.WallpaperDirectory))
                {
                    File.Delete(existing);
                }
            }
        }
        catch (Exception)
        {
            // Ignore file-system failures while clearing the wallpaper.
        }

        _settings.Current.WallpaperFile = string.Empty;
        if (_settings.Current.Backdrop == BackdropPreference.Wallpaper)
        {
            _settings.Current.Backdrop = BackdropPreference.Auto;
        }

        await _settings.SaveAsync().ConfigureAwait(true);
        ApplyBackdrop();
    }

    public static Windows.UI.Color ParseColor(string hex)
    {
        if (!AppSettings.IsValidHexColor(hex))
        {
            hex = "#1F2937";
        }

        return Windows.UI.Color.FromArgb(
            255,
            Convert.ToByte(hex.Substring(1, 2), 16),
            Convert.ToByte(hex.Substring(3, 2), 16),
            Convert.ToByte(hex.Substring(5, 2), 16));
    }
}
