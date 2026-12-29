namespace SixZip.Core.Archives;

public static class PathSafety
{
    /// <summary>Normalizes an archive entry path for display/tree building (forward slashes, no leading ./).</summary>
    public static string NormalizeEntryPath(string rawPath)
    {
        var path = rawPath.Replace('\\', '/');
        while (path.StartsWith("./", StringComparison.Ordinal))
        {
            path = path[2..];
        }

        while (path.Contains("//", StringComparison.Ordinal))
        {
            path = path.Replace("//", "/", StringComparison.Ordinal);
        }

        if (path.Length > 1)
        {
            path = path.TrimEnd('/');
        }

        return path;
    }

    /// <summary>Returns null when the entry is safe to extract under <paramref name="destinationRoot"/>.</summary>
    public static string? GetUnsafeReason(string entryPath, string destinationRoot)
    {
        if (string.IsNullOrWhiteSpace(entryPath))
        {
            return "路径为空";
        }

        if (entryPath.Contains('\0'))
        {
            return "路径包含非法字符";
        }

        var path = entryPath.Replace('\\', '/');

        if (path.StartsWith('/'))
        {
            return "不允许绝对路径";
        }

        if (path.Length >= 2 && char.IsLetter(path[0]) && path[1] == ':')
        {
            return "不允许包含盘符的路径";
        }

        foreach (var segment in path.Split('/'))
        {
            if (segment == "..")
            {
                return "路径包含上级目录引用 (..)";
            }

            if (segment.Contains(':'))
            {
                return "路径包含冒号";
            }
        }

        try
        {
            var root = Path.GetFullPath(destinationRoot);
            var rootWithSeparator = root.EndsWith(Path.DirectorySeparatorChar)
                ? root
                : root + Path.DirectorySeparatorChar;
            var relative = path.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            var full = Path.GetFullPath(Path.Combine(root, relative));

            if (!full.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(full, root, StringComparison.OrdinalIgnoreCase))
            {
                return "路径超出目标文件夹";
            }
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return "路径无效";
        }

        return null;
    }

    public static IReadOnlyList<PathIssue> FindUnsafeEntries(IEnumerable<ArchiveEntry> entries, string destinationRoot)
    {
        var issues = new List<PathIssue>();
        foreach (var entry in entries)
        {
            var reason = GetUnsafeReason(entry.Path, destinationRoot);
            if (reason is not null)
            {
                issues.Add(new PathIssue(entry.Path, reason));
            }
        }

        return issues;
    }
}
