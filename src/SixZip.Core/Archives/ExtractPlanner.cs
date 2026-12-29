namespace SixZip.Core.Archives;

public static class ExtractPlanner
{
    /// <summary>Default extraction folder: a same-name folder next to the archive.</summary>
    public static string GetDefaultDestination(string archivePath)
    {
        var full = Path.GetFullPath(archivePath);
        var parent = Path.GetDirectoryName(full) ?? Environment.CurrentDirectory;
        return Path.Combine(parent, ArchiveFormats.GetBaseName(full));
    }

    /// <summary>Returns the distinct top-level names in the archive.</summary>
    public static IReadOnlyList<string> GetTopLevelItems(IEnumerable<ArchiveEntry> entries)
    {
        var items = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            var path = PathSafety.NormalizeEntryPath(entry.Path).TrimStart('/');
            if (path.Length == 0 || path == ".")
            {
                continue;
            }

            var slash = path.IndexOf('/');
            var top = slash < 0 ? path : path[..slash];
            if (top.Length > 0)
            {
                items.Add(top);
            }
        }

        return items.ToList();
    }

    /// <summary>
    /// Smart extraction: when the archive has a single top-level item (a folder or one file),
    /// extract directly into the archive's folder to avoid a redundant folder level.
    /// </summary>
    public static bool ShouldExtractDirect(IEnumerable<ArchiveEntry> entries) =>
        GetTopLevelItems(entries).Count == 1;

    public static string GetSmartDestination(string archivePath, IEnumerable<ArchiveEntry> entries)
    {
        var full = Path.GetFullPath(archivePath);
        var parent = Path.GetDirectoryName(full) ?? Environment.CurrentDirectory;
        return ShouldExtractDirect(entries) ? parent : Path.Combine(parent, ArchiveFormats.GetBaseName(full));
    }
}
