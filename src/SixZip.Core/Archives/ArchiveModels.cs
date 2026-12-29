namespace SixZip.Core.Archives;

/// <summary>An entry as reported by the 7-Zip listing.</summary>
public sealed record ArchiveEntry
{
    /// <summary>Path relative to the archive root, using forward slashes.</summary>
    public required string Path { get; init; }

    public bool IsDirectory { get; init; }
    public long Size { get; init; }
    public long? PackedSize { get; init; }
    public DateTimeOffset? Modified { get; init; }
    public string? Crc { get; init; }
    public bool IsEncrypted { get; init; }
    public string? Method { get; init; }
    public string? Attributes { get; init; }
    public string? LinkTarget { get; init; }
}

public enum OverwriteMode
{
    Overwrite,
    Skip,
    Rename,
}

public readonly record struct ExtractProgress(int Percent, string? CurrentFile = null);

public sealed record ExtractOptions
{
    public required string DestinationRoot { get; init; }
    public OverwriteMode Overwrite { get; init; } = OverwriteMode.Overwrite;
    public string? Password { get; init; }
}

public sealed record ExtractResult
{
    public bool HasWarnings { get; init; }
    public string? WarningText { get; init; }
}

public sealed record TestResult
{
    public bool Success { get; init; }
    public string? Message { get; init; }
}

public sealed record PathIssue(string EntryPath, string Reason);
