using System.Text.RegularExpressions;
using SixZip.Core.SevenZip;

namespace SixZip.Core.Archives;

/// <summary>High-level archive operations backed by the bundled 7-Zip 26.06 engine.</summary>
public sealed partial class ArchiveService
{
    private readonly SevenZipRunner _runner;

    public ArchiveService(SevenZipRunner? runner = null)
    {
        _runner = runner ?? new SevenZipRunner();
    }

    public SevenZipRunner Runner => _runner;

    public async Task<ArchiveSession> OpenAsync(string archivePath, string? password = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(archivePath))
        {
            throw new ArchiveException("未指定压缩包路径。");
        }

        var originalPath = Path.GetFullPath(archivePath);
        if (!File.Exists(originalPath))
        {
            throw new ArchiveException("找不到压缩包文件。");
        }

        var resolvedPath = VolumeResolver.ResolveFirstVolume(originalPath);
        var tempRoot = Path.Combine(Path.GetTempPath(), "6Zip", Guid.NewGuid().ToString("N"));

        try
        {
            if (IsLzipFile(resolvedPath))
            {
                return await OpenLzipAsync(originalPath, resolvedPath, tempRoot, cancellationToken).ConfigureAwait(false);
            }

            var outerEntries = await ListWith7ZipAsync(resolvedPath, password, cancellationToken).ConfigureAwait(false);

            if (IsNestedTar(resolvedPath, outerEntries))
            {
                var tarDirectory = Path.Combine(tempRoot, "tar");
                var innerTar = await ExtractInnerTarAsync(resolvedPath, outerEntries[0], tarDirectory, password, cancellationToken).ConfigureAwait(false);

                IReadOnlyList<ArchiveEntry> innerEntries;
                try
                {
                    innerEntries = await ListWith7ZipAsync(innerTar, null, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    throw new ArchiveException("已解开外层压缩数据，但内层 TAR 无法读取。", ex);
                }

                return new ArchiveSession(originalPath, innerTar, ArchiveFormats.GetFormatLabel(resolvedPath), innerEntries, password, tempRoot)
                {
                    IsNestedTar = true,
                };
            }

            return new ArchiveSession(originalPath, resolvedPath, ArchiveFormats.GetFormatLabel(resolvedPath), outerEntries, password, null);
        }
        catch
        {
            CleanupDirectory(tempRoot);
            throw;
        }
    }

    public async Task<ExtractResult> ExtractAsync(
        ArchiveSession session,
        ExtractOptions options,
        IProgress<ExtractProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(options);

        string destination;
        try
        {
            destination = Path.GetFullPath(options.DestinationRoot);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new ArchiveOperationException("目标文件夹路径无效。", 0, ex);
        }

        var issues = PathSafety.FindUnsafeEntries(session.Entries, destination);
        if (issues.Count > 0)
        {
            throw new UnsafeArchiveException(issues);
        }

        if (session.LzipPayloadPath is not null)
        {
            return await ExtractLzipPayloadAsync(session, destination, options.Overwrite, progress, cancellationToken).ConfigureAwait(false);
        }

        Directory.CreateDirectory(destination);

        var effectivePassword = options.Password ?? session.Password;
        var arguments = new List<string>
        {
            "x",
            "-y",
            "-o" + destination,
            OverwriteArgument(options.Overwrite),
            "-bsp1",
            "-bso0",
            "-bse2",
            "-sccUTF-8",
            PasswordArgument(effectivePassword),
            "--",
            session.EffectivePath,
        };

        progress?.Report(new ExtractProgress(0));
        var result = await RunWithProgressAsync(arguments, progress, cancellationToken).ConfigureAwait(false);
        var combined = result.StandardError + "\n" + result.StandardOutput;

        if (ArchiveErrorMapper.IsPasswordError(combined))
        {
            throw new ArchivePasswordException(!string.IsNullOrEmpty(effectivePassword));
        }

        switch (result.ExitCode)
        {
            case 0:
                progress?.Report(new ExtractProgress(100));
                return new ExtractResult();
            case 1:
                progress?.Report(new ExtractProgress(100));
                return new ExtractResult
                {
                    HasWarnings = true,
                    WarningText = ArchiveErrorMapper.CleanWarningText(result.StandardError),
                };
            default:
                throw new ArchiveOperationException(ArchiveErrorMapper.Describe(result.StandardError, result.ExitCode), result.ExitCode);
        }
    }

    public async Task<TestResult> TestAsync(
        ArchiveSession session,
        string? password = null,
        IProgress<ExtractProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);

        if (session.LzipPayloadPath is not null)
        {
            // The payload was fully decompressed (including CRC verification) when the archive was opened.
            progress?.Report(new ExtractProgress(100, Path.GetFileName(session.LzipPayloadPath)));
            return new TestResult { Success = true, Message = "LZIP 数据校验通过。" };
        }

        var effectivePassword = password ?? session.Password;
        var arguments = new List<string>
        {
            "t",
            "-y",
            "-bsp1",
            "-bso0",
            "-bse2",
            "-sccUTF-8",
            PasswordArgument(effectivePassword),
            "--",
            session.EffectivePath,
        };

        progress?.Report(new ExtractProgress(0));
        var result = await RunWithProgressAsync(arguments, progress, cancellationToken).ConfigureAwait(false);
        var combined = result.StandardError + "\n" + result.StandardOutput;

        if (ArchiveErrorMapper.IsPasswordError(combined))
        {
            throw new ArchivePasswordException(!string.IsNullOrEmpty(effectivePassword));
        }

        progress?.Report(new ExtractProgress(100));

        return result.ExitCode switch
        {
            0 => new TestResult { Success = true, Message = "压缩包完整无损。" },
            1 => new TestResult { Success = false, Message = ArchiveErrorMapper.CleanWarningText(result.StandardError) },
            _ => throw new ArchiveOperationException(ArchiveErrorMapper.Describe(result.StandardError, result.ExitCode), result.ExitCode),
        };
    }

    private async Task<ArchiveSession> OpenLzipAsync(string originalPath, string resolvedPath, string tempDirectory, CancellationToken cancellationToken)
    {
        var innerName = DeriveLzipInnerName(originalPath);
        string payloadPath;
        try
        {
            payloadPath = await LzipConverter.DecompressAsync(resolvedPath, tempDirectory, innerName, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new ArchiveException("无法解压 LZIP 数据：文件可能已损坏。", ex);
        }

        if (ArchiveFormats.IsTarFileName(innerName))
        {
            IReadOnlyList<ArchiveEntry> innerEntries;
            try
            {
                innerEntries = await ListWith7ZipAsync(payloadPath, null, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                throw new ArchiveException("已解开 LZIP 数据，但内层 TAR 无法读取。", ex);
            }

            return new ArchiveSession(originalPath, payloadPath, "LZIP → TAR", innerEntries, null, tempDirectory)
            {
                IsNestedTar = true,
            };
        }

        var payloadInfo = new FileInfo(payloadPath);
        var packedSize = new FileInfo(resolvedPath).Length;
        var entries = new List<ArchiveEntry>
        {
            new()
            {
                Path = innerName,
                IsDirectory = false,
                Size = payloadInfo.Length,
                PackedSize = packedSize,
                Modified = payloadInfo.LastWriteTime,
                Method = "LZMA",
            },
        };

        return new ArchiveSession(originalPath, payloadPath, "LZIP", entries, null, tempDirectory)
        {
            IsLzipSingle = true,
            LzipPayloadPath = payloadPath,
        };
    }

    private async Task<IReadOnlyList<ArchiveEntry>> ListWith7ZipAsync(string archivePath, string? password, CancellationToken cancellationToken)
    {
        var arguments = new List<string>
        {
            "l",
            "-slt",
            "-ba",
            "-sccUTF-8",
            PasswordArgument(password),
            "--",
            archivePath,
        };

        var result = await _runner.RunAsync(arguments, cancellationToken: cancellationToken).ConfigureAwait(false);
        var combined = result.StandardError + "\n" + result.StandardOutput;

        if (result.ExitCode != 0 && result.ExitCode != 1)
        {
            if (ArchiveErrorMapper.IsPasswordError(combined))
            {
                throw new ArchivePasswordException(!string.IsNullOrEmpty(password));
            }

            throw new ArchiveOperationException(ArchiveErrorMapper.Describe(result.StandardError, result.ExitCode), result.ExitCode);
        }

        var entries = SevenZipOutputParser.ParseListing(result.StandardOutput);
        if (entries.Count == 0 && result.ExitCode == 0 && HasStreamMetadata(result.StandardOutput))
        {
            // xz/bzip2/lzma streams do not store a file name; 7-Zip omits "Path" for them.
            // Synthesize the inner name by stripping the compression extension.
            var derivedName = ArchiveFormats.DeriveStreamInnerName(archivePath);
            entries = SevenZipOutputParser.ParseListing("Path = " + derivedName + "\n" + result.StandardOutput);
        }

        if (result.ExitCode == 1 && entries.Count == 0)
        {
            if (ArchiveErrorMapper.IsPasswordError(combined))
            {
                throw new ArchivePasswordException(!string.IsNullOrEmpty(password));
            }

            throw new ArchiveOperationException(ArchiveErrorMapper.Describe(result.StandardError, result.ExitCode), result.ExitCode);
        }

        return entries;
    }

    private static bool IsNestedTar(string archivePath, IReadOnlyList<ArchiveEntry> entries)
    {
        if (entries.Count != 1 || entries[0].IsDirectory || !ArchiveFormats.IsTarFileName(entries[0].Path))
        {
            return false;
        }

        return ArchiveFormats.IsTarCompressedExtension(archivePath)
            || ArchiveFormats.IsCompressedStreamExtension(archivePath);
    }

    private async Task<string> ExtractInnerTarAsync(
        string archivePath,
        ArchiveEntry entry,
        string destinationDirectory,
        string? password,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(destinationDirectory);
        var arguments = new List<string>
        {
            "e",
            "-y",
            "-o" + destinationDirectory,
            "-aoa",
            "-bsp0",
            "-bso0",
            "-bse2",
            "-sccUTF-8",
            PasswordArgument(password),
            "--",
            archivePath,
        };

        var result = await _runner.RunAsync(arguments, cancellationToken: cancellationToken).ConfigureAwait(false);
        var combined = result.StandardError + "\n" + result.StandardOutput;
        if (result.ExitCode != 0)
        {
            if (ArchiveErrorMapper.IsPasswordError(combined))
            {
                throw new ArchivePasswordException(!string.IsNullOrEmpty(password));
            }

            throw new ArchiveOperationException(ArchiveErrorMapper.Describe(result.StandardError, result.ExitCode), result.ExitCode);
        }

        var expected = Path.Combine(destinationDirectory, Path.GetFileName(entry.Path.Replace('\\', '/')));
        if (File.Exists(expected))
        {
            return expected;
        }

        var found = Directory.EnumerateFiles(destinationDirectory, "*.tar").FirstOrDefault()
            ?? Directory.EnumerateFiles(destinationDirectory).FirstOrDefault();

        return found ?? throw new ArchiveOperationException("无法从外层压缩数据中提取 TAR 文件。");
    }

    private async Task<ExtractResult> ExtractLzipPayloadAsync(
        ArchiveSession session,
        string destination,
        OverwriteMode overwriteMode,
        IProgress<ExtractProgress>? progress,
        CancellationToken cancellationToken)
    {
        var relative = PathSafety.NormalizeEntryPath(session.Entries[0].Path).TrimStart('/');
        var reason = PathSafety.GetUnsafeReason(relative, destination);
        if (reason is not null)
        {
            throw new UnsafeArchiveException([new PathIssue(relative, reason)]);
        }

        var target = Path.Combine(destination, relative.Replace('/', Path.DirectorySeparatorChar));
        var parent = Path.GetDirectoryName(target);
        if (!string.IsNullOrEmpty(parent))
        {
            Directory.CreateDirectory(parent);
        }

        progress?.Report(new ExtractProgress(0, relative));

        if (overwriteMode == OverwriteMode.Skip && File.Exists(target))
        {
            progress?.Report(new ExtractProgress(100, relative));
            return new ExtractResult();
        }

        if (overwriteMode == OverwriteMode.Rename && File.Exists(target))
        {
            target = GetRenamedPath(target);
        }

        await Task.Run(() => File.Copy(session.LzipPayloadPath!, target, overwrite: true), cancellationToken).ConfigureAwait(false);
        progress?.Report(new ExtractProgress(100, relative));
        return new ExtractResult();
    }

    private async Task<ProcessResult> RunWithProgressAsync(List<string> arguments, IProgress<ExtractProgress>? progress, CancellationToken cancellationToken)
    {
        var lastPercent = -1;
        string? lastFile = null;

        return await _runner.RunAsync(
            arguments,
            line =>
            {
                var percentMatch = PercentRegex().Match(line);
                if (!percentMatch.Success || !int.TryParse(percentMatch.Groups[1].Value, out var percent))
                {
                    return;
                }

                percent = Math.Clamp(percent, 0, 100);
                string? file = null;
                var fileMatch = ProgressFileRegex().Match(line);
                if (fileMatch.Success)
                {
                    var candidate = fileMatch.Groups[1].Value.Trim();
                    if (candidate.Length > 0)
                    {
                        file = candidate;
                    }
                }

                if (percent != lastPercent || file != lastFile)
                {
                    lastPercent = percent;
                    if (file is not null)
                    {
                        lastFile = file;
                    }

                    progress?.Report(new ExtractProgress(percent, file ?? lastFile));
                }
            },
            onStderrLine: null,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private static string PasswordArgument(string? password) =>
        string.IsNullOrEmpty(password) ? "-p" : "-p" + password;

    private static string OverwriteArgument(OverwriteMode mode) => mode switch
    {
        OverwriteMode.Skip => "-aos",
        OverwriteMode.Rename => "-aou",
        _ => "-aoa",
    };

    private static bool HasStreamMetadata(string output) =>
        output.Contains("Size =", StringComparison.Ordinal) || output.Contains("Packed Size =", StringComparison.Ordinal);

    private static string DeriveLzipInnerName(string archivePath)
    {
        var name = Path.GetFileName(archivePath);
        if (name.EndsWith(".lz", StringComparison.OrdinalIgnoreCase) && name.Length > 3)
        {
            name = name[..^3];
        }
        else if (name.Length <= 3)
        {
            name = "content";
        }

        return string.IsNullOrWhiteSpace(name) ? "content" : name;
    }

    private static bool IsLzipFile(string path)
    {
        if (ArchiveFormats.IsLzipExtension(path))
        {
            return true;
        }

        try
        {
            Span<byte> magic = stackalloc byte[4];
            using var stream = File.OpenRead(path);
            if (stream.Read(magic) == 4 && magic[0] == (byte)'L' && magic[1] == (byte)'Z' && magic[2] == (byte)'I' && magic[3] == (byte)'P')
            {
                return true;
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }

        return false;
    }

    private static string GetRenamedPath(string path)
    {
        var directory = Path.GetDirectoryName(path) ?? string.Empty;
        var fileName = Path.GetFileNameWithoutExtension(path);
        var extension = Path.GetExtension(path);

        for (var index = 1; index < 10000; index++)
        {
            var candidate = Path.Combine(directory, $"{fileName} ({index}){extension}");
            if (!File.Exists(candidate))
            {
                return candidate;
            }
        }

        return path + "." + Guid.NewGuid().ToString("N");
    }

    private static void CleanupDirectory(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
        catch
        {
            // Best effort.
        }
    }

    [GeneratedRegex(@"(\d{1,3})\s*%")]
    private static partial Regex PercentRegex();

    [GeneratedRegex(@"(\d{1,3})\s*%\s+(?:\d+\s+)?-\s+(.+?)\s*$")]
    private static partial Regex ProgressFileRegex();
}
