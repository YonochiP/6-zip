namespace SixZip.Models;

public enum ThemePreference
{
    System,
    Light,
    Dark,
}

public enum BackdropPreference
{
    Auto,
    Mica,
    Acrylic,
    Wallpaper,
    Solid,
}

public sealed class AppSettings
{
    public ThemePreference Theme { get; set; } = ThemePreference.System;
    public BackdropPreference Backdrop { get; set; } = BackdropPreference.Auto;

    /// <summary>File name inside the app's wallpaper folder (empty when none).</summary>
    public string WallpaperFile { get; set; } = string.Empty;

    /// <summary>Solid background color in #RRGGBB format.</summary>
    public string SolidColor { get; set; } = "#1F2937";

    public string ViewMode { get; set; } = "LargeIcons";
    public int WindowWidth { get; set; } = 1180;
    public int WindowHeight { get; set; } = 760;

    public void Normalize()
    {
        if (!Enum.IsDefined(Theme))
        {
            Theme = ThemePreference.System;
        }

        if (!Enum.IsDefined(Backdrop))
        {
            Backdrop = BackdropPreference.Auto;
        }

        if (!IsValidHexColor(SolidColor))
        {
            SolidColor = "#1F2937";
        }

        if (WallpaperFile.Any(ch => ch is '/' or '\\' or ':'))
        {
            WallpaperFile = string.Empty;
        }

        if (ViewMode is not ("List" or "LargeIcons" or "Tiles"))
        {
            ViewMode = "LargeIcons";
        }

        WindowWidth = Math.Clamp(WindowWidth, 900, 5000);
        WindowHeight = Math.Clamp(WindowHeight, 600, 4000);
    }

    public static bool IsValidHexColor(string? value)
    {
        if (value is not { Length: 7 } || value[0] != '#')
        {
            return false;
        }

        foreach (var ch in value.AsSpan(1))
        {
            if (!Uri.IsHexDigit(ch))
            {
                return false;
            }
        }

        return true;
    }
}
