using System.Text.RegularExpressions;

namespace SixZip.Core.Archives;

public static partial class ArchiveFormats
{
    /// <summary>Extensions offered by the archive file picker (7-Zip can read all of these).</summary>
    public static readonly IReadOnlyList<string> FilePickerExtensions =
    [
        ".zip", ".zipx", ".jar", ".apk", ".7z", ".rar", ".cbr", ".r00",
        ".tar", ".tgz", ".tbz2", ".tbz", ".txz", ".tlz", ".taz",
        ".gz", ".bz2", ".xz", ".lzma", ".lz", ".z", ".zst", ".zstd",
        ".dmg", ".iso", ".img", ".cab", ".pkg", ".xar", ".rpm", ".msi", ".msp",
        ".cpio", ".lzh", ".lha", ".arj", ".swf", ".wim", ".deb", ".chm", ".001",
    ];

    // Longest suffixes first so compound extensions are stripped correctly.
    private static readonly string[] CompoundTarExtensions =
    [
        ".tar.gz", ".tar.bz2", ".tar.xz", ".tar.lzma", ".tar.zst", ".tar.z",
        ".tar.lz",
    ];

    private static readonly string[] KnownArchiveExtensions =
    [
        ".zipx", ".zip", ".jar", ".apk", ".7z", ".rar", ".cbr", ".r00",
        ".tbz2", ".tbz", ".txz", ".tlz", ".taz", ".tgz", ".tar", ".tar",
        ".gz", ".bz2", ".xz", ".lzma", ".lz", ".zst", ".zstd", ".z",
        ".dmg", ".iso", ".img", ".cab", ".pkg", ".xar", ".rpm", ".msi", ".msp",
        ".cpio", ".lzh", ".lha", ".arj", ".swf", ".wim", ".deb", ".chm",
    ];

    private static readonly string[] CompressedStreamExtensions =
    [
        ".gz", ".bz2", ".xz", ".lzma", ".z", ".zst", ".zstd",
    ];

    public static bool IsLzipExtension(string path) =>
        path.EndsWith(".lz", StringComparison.OrdinalIgnoreCase);

    public static bool IsTarCompressedExtension(string path)
    {
        var name = Path.GetFileName(path);
        return name.EndsWith(".tgz", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".tbz2", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".tbz", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".txz", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".tlz", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".taz", StringComparison.OrdinalIgnoreCase)
            || CompoundTarExtensions.Any(ext => name.EndsWith(ext, StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsCompressedStreamExtension(string path)
    {
        var name = Path.GetFileName(path);
        return CompressedStreamExtensions.Any(ext => name.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
            || name.EndsWith(".Z", StringComparison.Ordinal);
    }

    private static readonly string[] StreamExtensions =
    [
        ".zstd", ".lzma", ".bz2", ".zst", ".xz", ".gz", ".bz", ".z",
    ];

    public static bool IsTarFileName(string path) =>
        path.EndsWith(".tar", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Derives the inner file name for single-stream compression formats that do not store a name
    /// (xz, bzip2, lzma, zstd...). For example <c>sample.tar.xz</c> becomes <c>sample.tar</c>.
    /// </summary>
    public static string DeriveStreamInnerName(string archivePath)
    {
        var name = Path.GetFileName(archivePath);
        foreach (var ext in StreamExtensions)
        {
            if (name.Length > ext.Length && name.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
            {
                return name[..^ext.Length];
            }
        }

        return name + ".out";
    }

    /// <summary>Derives the folder name used for extraction (archive file name without archive extensions).</summary>
    public static string GetBaseName(string archivePath)
    {
        var name = Path.GetFileName(archivePath);
        if (string.IsNullOrEmpty(name))
        {
            return "archive";
        }

        var partMatch = PartRarRegex().Match(name);
        if (partMatch.Success)
        {
            return partMatch.Groups["base"].Value;
        }

        foreach (var ext in CompoundTarExtensions)
        {
            if (name.Length > ext.Length && name.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
            {
                return name[..^ext.Length];
            }
        }

        // Split volumes such as archive.zip.001
        var splitMatch = SplitVolumeRegex().Match(name);
        if (splitMatch.Success)
        {
            name = splitMatch.Groups["base"].Value;
        }

        foreach (var ext in KnownArchiveExtensions)
        {
            if (name.Length > ext.Length && name.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
            {
                return name[..^ext.Length];
            }
        }

        return name;
    }

    public static string GetFormatLabel(string archivePath)
    {
        var lower = Path.GetFileName(archivePath).ToLowerInvariant();

        if (lower.EndsWith(".tar.gz") || lower.EndsWith(".tgz") || lower.EndsWith(".taz")) return "TAR.GZ";
        if (lower.EndsWith(".tar.bz2") || lower.EndsWith(".tbz2") || lower.EndsWith(".tbz")) return "TAR.BZ2";
        if (lower.EndsWith(".tar.xz") || lower.EndsWith(".txz")) return "TAR.XZ";
        if (lower.EndsWith(".tar.lzma") || lower.EndsWith(".tlz")) return "TAR.LZMA";
        if (lower.EndsWith(".tar.lz")) return "TAR.LZ";
        if (lower.EndsWith(".tar.zst")) return "TAR.ZST";
        if (lower.EndsWith(".zipx")) return "ZIPX";
        if (lower.EndsWith(".zip")) return "ZIP";
        if (lower.EndsWith(".jar")) return "JAR";
        if (lower.EndsWith(".apk")) return "APK";
        if (lower.EndsWith(".7z")) return "7Z";
        if (lower.EndsWith(".rar") || lower.EndsWith(".cbr") || lower.EndsWith(".r00")) return "RAR";
        if (lower.EndsWith(".tar")) return "TAR";
        if (lower.EndsWith(".gz")) return "GZIP";
        if (lower.EndsWith(".bz2")) return "BZIP2";
        if (lower.EndsWith(".xz")) return "XZ";
        if (lower.EndsWith(".lzma")) return "LZMA";
        if (lower.EndsWith(".lz")) return "LZIP";
        if (lower.EndsWith(".dmg")) return "DMG";
        if (lower.EndsWith(".iso") || lower.EndsWith(".img")) return "ISO";
        if (lower.EndsWith(".cab")) return "CAB";
        if (lower.EndsWith(".pkg")) return "PKG";
        if (lower.EndsWith(".xar")) return "XAR";
        if (lower.EndsWith(".rpm")) return "RPM";
        if (lower.EndsWith(".msi") || lower.EndsWith(".msp")) return "MSI";
        if (lower.EndsWith(".cpio")) return "CPIO";
        if (lower.EndsWith(".lzh") || lower.EndsWith(".lha")) return "LZH";
        if (lower.EndsWith(".arj")) return "ARJ";
        if (lower.EndsWith(".swf")) return "SWF";
        if (lower.EndsWith(".wim")) return "WIM";
        if (lower.EndsWith(".deb")) return "DEB";
        if (lower.EndsWith(".zst") || lower.EndsWith(".zstd")) return "ZSTD";
        return "压缩包";
    }

    [GeneratedRegex(@"^(?<base>.+)\.part\d+\.rar$", RegexOptions.IgnoreCase)]
    private static partial Regex PartRarRegex();

    [GeneratedRegex(@"^(?<base>.+)\.\d{3}$", RegexOptions.IgnoreCase)]
    private static partial Regex SplitVolumeRegex();
}
