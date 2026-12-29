using System.Text.Json;
using System.Text.Json.Serialization;
using SixZip.Models;
using Windows.Storage;

namespace SixZip.Services;

/// <summary>Loads and saves app settings under the package's local folder.</summary>
public sealed class SettingsService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly SemaphoreSlim _saveLock = new(1, 1);
    private readonly string _dataDirectory;
    private readonly string _filePath;

    public SettingsService()
    {
        try
        {
            _dataDirectory = ApplicationData.Current.LocalFolder.Path;
        }
        catch (Exception)
        {
            _dataDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "6Zip");
        }

        _filePath = Path.Combine(_dataDirectory, "settings.json");
    }

    public AppSettings Current { get; private set; } = new();

    public string DataDirectory => _dataDirectory;

    public string WallpaperDirectory => Path.Combine(_dataDirectory, "wallpaper");

    public async Task LoadAsync()
    {
        try
        {
            if (File.Exists(_filePath))
            {
                var json = await File.ReadAllTextAsync(_filePath).ConfigureAwait(false);
                Current = JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions) ?? new AppSettings();
            }
        }
        catch (Exception)
        {
            Current = new AppSettings();
        }

        Current.Normalize();
    }

    public async Task SaveAsync()
    {
        await _saveLock.WaitAsync().ConfigureAwait(false);
        try
        {
            Directory.CreateDirectory(_dataDirectory);
            var json = JsonSerializer.Serialize(Current, SerializerOptions);
            var temporaryPath = _filePath + ".tmp";
            await File.WriteAllTextAsync(temporaryPath, json).ConfigureAwait(false);
            File.Move(temporaryPath, _filePath, overwrite: true);
        }
        catch (Exception)
        {
            // Persisting settings is best-effort and must never crash the UI.
        }
        finally
        {
            _saveLock.Release();
        }
    }

    public string? GetWallpaperPath()
    {
        if (string.IsNullOrWhiteSpace(Current.WallpaperFile))
        {
            return null;
        }

        var path = Path.Combine(WallpaperDirectory, Current.WallpaperFile);
        return File.Exists(path) ? path : null;
    }

    /// <summary>Synchronous save used while the window is closing.</summary>
    public void SaveSync()
    {
        _saveLock.Wait();
        try
        {
            Directory.CreateDirectory(_dataDirectory);
            var json = JsonSerializer.Serialize(Current, SerializerOptions);
            var temporaryPath = _filePath + ".tmp";
            File.WriteAllText(temporaryPath, json);
            File.Move(temporaryPath, _filePath, overwrite: true);
        }
        catch (Exception)
        {
            // Best-effort save during shutdown.
        }
        finally
        {
            _saveLock.Release();
        }
    }
}
