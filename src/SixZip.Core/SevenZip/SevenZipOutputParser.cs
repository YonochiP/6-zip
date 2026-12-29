using System.Globalization;
using SixZip.Core.Archives;

namespace SixZip.Core.SevenZip;

/// <summary>Parses the output of <c>7z l -slt -ba</c> into archive entries.</summary>
public static class SevenZipOutputParser
{
    public static IReadOnlyList<ArchiveEntry> ParseListing(string output)
    {
        var entries = new List<ArchiveEntry>();
        Dictionary<string, string>? fields = null;

        void Flush()
        {
            if (fields is null)
            {
                return;
            }

            var entry = BuildEntry(fields);
            if (entry is not null)
            {
                entries.Add(entry);
            }

            fields = null;
        }

        foreach (var rawLine in output.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            if (line.Length == 0)
            {
                Flush();
                continue;
            }

            var separator = line.IndexOf(" = ", StringComparison.Ordinal);
            if (separator <= 0)
            {
                continue;
            }

            var key = line[..separator].Trim();
            var value = line[(separator + 3)..];
            if (key.Length == 0)
            {
                continue;
            }

            fields ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (key.Equals("Path", StringComparison.OrdinalIgnoreCase) && fields.ContainsKey("Path"))
            {
                Flush();
                fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }

            fields[key] = value;
        }

        Flush();
        return entries;
    }

    private static ArchiveEntry? BuildEntry(Dictionary<string, string> fields)
    {
        if (!fields.TryGetValue("Path", out var rawPath) || string.IsNullOrEmpty(rawPath) || rawPath == "-")
        {
            return null;
        }

        var attributes = Get(fields, "Attributes");
        var folderFlag = Get(fields, "Folder");
        var modifiedRaw = Get(fields, "Modified");
        var trailingSlash = rawPath.EndsWith('/') || rawPath.EndsWith('\\');

        var isDirectory = trailingSlash
            || folderFlag == "+"
            || HasDirectoryAttribute(attributes);

        var path = PathSafety.NormalizeEntryPath(rawPath);
        if (path.Length == 0 || path == ".")
        {
            return null;
        }

        long size = 0;
        if (TryParseLong(Get(fields, "Size"), out var parsedSize))
        {
            size = parsedSize;
        }

        long? packedSize = null;
        if (TryParseLong(Get(fields, "Packed Size"), out var parsedPacked))
        {
            packedSize = parsedPacked;
        }

        DateTimeOffset? modified = null;
        if (!string.IsNullOrWhiteSpace(modifiedRaw) &&
            DateTime.TryParse(modifiedRaw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal | DateTimeStyles.AllowWhiteSpaces, out var dt))
        {
            modified = new DateTimeOffset(dt);
        }

        var crc = Get(fields, "CRC");
        if (string.IsNullOrWhiteSpace(crc))
        {
            crc = null;
        }

        var method = Get(fields, "Method");
        if (string.IsNullOrWhiteSpace(method))
        {
            method = null;
        }

        var linkTarget = Get(fields, "Symbolic Link");
        if (string.IsNullOrWhiteSpace(linkTarget))
        {
            linkTarget = null;
        }

        return new ArchiveEntry
        {
            Path = path,
            IsDirectory = isDirectory,
            Size = isDirectory ? 0 : size,
            PackedSize = packedSize,
            Modified = modified,
            Crc = crc,
            IsEncrypted = Get(fields, "Encrypted") == "+",
            Method = method,
            Attributes = attributes,
            LinkTarget = linkTarget,
        };
    }

    private static string? Get(Dictionary<string, string> fields, string key) =>
        fields.TryGetValue(key, out var value) ? value.Trim() : null;

    private static bool HasDirectoryAttribute(string? attributes)
    {
        if (string.IsNullOrWhiteSpace(attributes))
        {
            return false;
        }

        // 7-Zip prints directory attributes as compact flag tokens such as "D", "D....",
        // "DC" (directory + compressed) or "D.RA". A non-directory token is "A", "AC", etc.
        return attributes
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Any(token => token.StartsWith('D'));
    }

    private static bool TryParseLong(string? text, out long value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        return long.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }
}
