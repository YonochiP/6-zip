using System.Globalization;
using Microsoft.UI.Xaml;
using SixZip.Core.Archives;

namespace SixZip.Models;

/// <summary>Pre-formatted row displayed in the archive file list.</summary>
public sealed class EntryRow
{
    public required string Name { get; init; }
    public required string FullPath { get; init; }
    public bool IsDirectory { get; init; }
    public bool IsEncrypted { get; init; }

    public string Glyph => IsDirectory ? "\uE8B7" : "\uE7C3";
    public Visibility FolderVisibility => IsDirectory ? Visibility.Visible : Visibility.Collapsed;
    public Visibility FileVisibility => IsDirectory ? Visibility.Collapsed : Visibility.Visible;
    public string SizeText { get; init; } = string.Empty;
    public string PackedSizeText { get; init; } = string.Empty;
    public string ModifiedText { get; init; } = string.Empty;
    public string CrcText { get; init; } = string.Empty;
    public string DetailText { get; init; } = string.Empty;
    public Visibility EncryptedVisibility => IsEncrypted ? Visibility.Visible : Visibility.Collapsed;

    // Used by UI Automation as the accessible name of list items.
    public override string ToString() => Name;

    public static EntryRow FromNode(ArchiveNode node, bool searchMode)
    {
        var isDirectory = node.IsDirectory;
        var unknownSize = !isDirectory && node.Size == 0 && node.PackedSize is null && node.Crc is null;
        var sizeText = isDirectory ? string.Empty : unknownSize ? "—" : FormatSize(node.Size);
        var packedText = isDirectory || node.PackedSize is null ? string.Empty : FormatSize(node.PackedSize.Value);
        var modifiedText = node.Modified is null
            ? string.Empty
            : node.Modified.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

        string detail;
        if (isDirectory)
        {
            var count = node.TotalFiles + node.TotalFolders;
            detail = count == 0 ? "空文件夹" : $"{count} 项";
        }
        else
        {
            detail = sizeText;
        }

        return new EntryRow
        {
            Name = searchMode ? node.Path : node.Name,
            FullPath = node.Path,
            IsDirectory = isDirectory,
            IsEncrypted = node.IsEncrypted,
            SizeText = sizeText,
            PackedSizeText = packedText,
            ModifiedText = modifiedText,
            CrcText = node.Crc ?? string.Empty,
            DetailText = detail,
        };
    }

    public static string FormatSize(long bytes)
    {
        if (bytes < 1024)
        {
            return $"{bytes} B";
        }

        string[] units = ["KB", "MB", "GB", "TB", "PB"];
        double value = bytes;
        var unit = -1;
        do
        {
            value /= 1024;
            unit++;
        }
        while (value >= 1024 && unit < units.Length - 1);

        var format = value >= 100 ? "0" : value >= 10 ? "0.0" : "0.00";
        return value.ToString(format, CultureInfo.InvariantCulture) + " " + units[unit];
    }
}
