namespace SixZip.Models;

/// <summary>A preset solid background color shown in the appearance flyout.</summary>
public sealed class ColorSwatch
{
    public required string Hex { get; init; }
    public required string Name { get; init; }
    public required Microsoft.UI.Xaml.Media.SolidColorBrush Brush { get; init; }

    public override string ToString() => Name;
}
