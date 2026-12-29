using System.Diagnostics;
using System.Text;
using SixZip.Core.Archives;

namespace SixZip.Core.SevenZip;

public sealed record ProcessResult(int ExitCode, string StandardOutput, string StandardError);

/// <summary>Runs the bundled 7-Zip console executable with hidden console, UTF-8 output, and cancellation support.</summary>
public sealed class SevenZipRunner
{
    public SevenZipRunner(string? executablePath = null)
    {
        ExecutablePath = executablePath ?? LocateExecutable();
        if (!File.Exists(ExecutablePath))
        {
            throw new FileNotFoundException("找不到 7-Zip 引擎 (7z.exe)。", ExecutablePath);
        }
    }

    public string ExecutablePath { get; }

    public static string LocateExecutable()
    {
        var baseDirectory = AppContext.BaseDirectory;
        var candidates = new[]
        {
            Path.Combine(baseDirectory, "ThirdParty", "7zip", "7z.exe"),
            Path.Combine(baseDirectory, "third_party", "7zip", "7z.exe"),
            Environment.GetEnvironmentVariable("SIXZIP_7Z") ?? string.Empty,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "7-Zip", "7z.exe"),
        };

        foreach (var candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
            {
                return candidate;
            }
        }

        return candidates[0];
    }

    public async Task<ProcessResult> RunAsync(
        IReadOnlyList<string> arguments,
        Action<string>? onStdoutLine = null,
        Action<string>? onStderrLine = null,
        CancellationToken cancellationToken = default)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = ExecutablePath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = Path.GetDirectoryName(ExecutablePath) ?? AppContext.BaseDirectory,
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = startInfo };
        if (!process.Start())
        {
            throw new ArchiveOperationException("无法启动 7-Zip 引擎。");
        }

        try
        {
            // Closing stdin guarantees 7-Zip can never block on an interactive password prompt.
            process.StandardInput.Close();
        }
        catch (IOException)
        {
            // Ignore: the process may already have exited.
        }

        var stdout = new StringBuilder();
        var stderr = new StringBuilder();
        var stdoutTask = ReadAllAsync(process.StandardOutput, stdout, onStdoutLine);
        var stderrTask = ReadAllAsync(process.StandardError, stderr, onStderrLine);

        using var registration = cancellationToken.Register(() =>
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch
            {
                // The process exited between the check and the kill.
            }
        });

        await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
        await Task.WhenAll(stdoutTask, stderrTask).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        return new ProcessResult(process.ExitCode, stdout.ToString(), stderr.ToString());
    }

    private static async Task ReadAllAsync(StreamReader reader, StringBuilder builder, Action<string>? onLine)
    {
        try
        {
            while (true)
            {
                var line = await reader.ReadLineAsync().ConfigureAwait(false);
                if (line is null)
                {
                    break;
                }

                builder.AppendLine(line);
                if (onLine is not null)
                {
                    try
                    {
                        onLine(line);
                    }
                    catch
                    {
                        // Callbacks must never break the process pump.
                    }
                }
            }
        }
        catch (IOException)
        {
            // Stream closed after the process was killed.
        }
        catch (ObjectDisposedException)
        {
        }
    }
}
