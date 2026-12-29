namespace SixZip.Core.Archives;

/// <summary>Represents an opened archive, possibly unwrapped from a nested TAR or lzip layer.</summary>
public sealed class ArchiveSession : IAsyncDisposable
{
    private readonly string? _temporaryDirectory;

    internal ArchiveSession(
        string originalPath,
        string effectivePath,
        string formatLabel,
        IReadOnlyList<ArchiveEntry> entries,
        string? password,
        string? temporaryDirectory)
    {
        OriginalPath = originalPath;
        EffectivePath = effectivePath;
        FormatLabel = formatLabel;
        Entries = entries;
        Password = password;
        _temporaryDirectory = temporaryDirectory;
    }

    /// <summary>Full path of the archive the user opened.</summary>
    public string OriginalPath { get; }

    /// <summary>The archive that 7-Zip should actually operate on (inner tar for nested archives).</summary>
    public string EffectivePath { get; }

    public string FormatLabel { get; }
    public IReadOnlyList<ArchiveEntry> Entries { get; }

    /// <summary>Password known to be valid (for header-encrypted archives or a previous retry).</summary>
    public string? Password { get; internal set; }

    public bool HasEncryptedEntries => Entries.Any(entry => entry.IsEncrypted);
    public bool IsNestedTar { get; internal set; }
    public bool IsLzipSingle { get; internal set; }

    internal string? LzipPayloadPath { get; set; }

    public ValueTask DisposeAsync()
    {
        if (_temporaryDirectory is not null)
        {
            try
            {
                if (Directory.Exists(_temporaryDirectory))
                {
                    Directory.Delete(_temporaryDirectory, recursive: true);
                }
            }
            catch
            {
                // Best effort cleanup of temp files.
            }
        }

        return ValueTask.CompletedTask;
    }
}
