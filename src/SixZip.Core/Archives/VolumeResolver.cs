using System.Text.RegularExpressions;

namespace SixZip.Core.Archives;

/// <summary>Resolves any volume of a multi-volume archive to the first volume, which 7-Zip needs.</summary>
public static partial class VolumeResolver
{
    public static string ResolveFirstVolume(string archivePath)
    {
        var full = Path.GetFullPath(archivePath);
        var directory = Path.GetDirectoryName(full);
        var name = Path.GetFileName(full);

        if (directory is null || string.IsNullOrEmpty(name))
        {
            return full;
        }

        var partMatch = PartRarRegex().Match(name);
        if (partMatch.Success)
        {
            var baseName = partMatch.Groups["base"].Value;
            try
            {
                var bestNumber = int.MaxValue;
                string? bestFile = null;
                foreach (var candidate in Directory.EnumerateFiles(directory, baseName + ".part*.rar"))
                {
                    var candidateName = Path.GetFileName(candidate);
                    var match = Regex.Match(candidateName, "^" + Regex.Escape(baseName) + @"\.part(\d+)\.rar$", RegexOptions.IgnoreCase);
                    if (match.Success && int.TryParse(match.Groups[1].Value, out var number) && number < bestNumber)
                    {
                        bestNumber = number;
                        bestFile = candidate;
                    }
                }

                if (bestFile is not null)
                {
                    return bestFile;
                }
            }
            catch (IOException)
            {
                // Fall through to the given path.
            }
        }

        if (name.EndsWith(".r00", StringComparison.OrdinalIgnoreCase))
        {
            var rar = Path.Combine(directory, name[..^4] + ".rar");
            if (File.Exists(rar))
            {
                return rar;
            }
        }

        var splitMatch = SplitVolumeRegex().Match(name);
        if (splitMatch.Success && splitMatch.Groups["num"].Value != "001")
        {
            var first = Path.Combine(directory, splitMatch.Groups["base"].Value + ".001");
            if (File.Exists(first))
            {
                return first;
            }
        }

        return full;
    }

    [GeneratedRegex(@"^(?<base>.+)\.part(?<num>\d+)\.rar$", RegexOptions.IgnoreCase)]
    private static partial Regex PartRarRegex();

    [GeneratedRegex(@"^(?<base>.+\.(?:zip|zipx|7z|rar|tar|gz|bz2|xz))\.(?<num>\d{3})$", RegexOptions.IgnoreCase)]
    private static partial Regex SplitVolumeRegex();
}
