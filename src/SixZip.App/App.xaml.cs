using Microsoft.UI.Xaml;

namespace SixZip;

public partial class App : Application
{
    public static MainWindow Shell { get; private set; } = null!;

    public App()
    {
        try
        {
            InitializeComponent();
        }
        catch (Exception ex)
        {
            Log("App.InitializeComponent: " + ex);
            throw;
        }

        UnhandledException += OnUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log("AppDomain: " + e.ExceptionObject);
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            Shell = new MainWindow();
            await Shell.InitializeAsync();
            Shell.Activate();

            var openPath = FindOpenArgument(args.Arguments);
            if (openPath is not null)
            {
                await Shell.OpenFromCommandLineAsync(openPath);
            }
        }
        catch (Exception ex)
        {
            Log("OnLaunched: " + ex);
            throw;
        }
    }

    private static string? FindOpenArgument(string? activationArguments)
    {
        var candidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(activationArguments))
        {
            candidates.Add(activationArguments.Trim().Trim('"'));
        }

        candidates.AddRange(Environment.GetCommandLineArgs().Skip(1));
        foreach (var candidate in candidates)
        {
            var path = candidate.Trim().Trim('"');
            if (path.Length > 0 && File.Exists(path))
            {
                return Path.GetFullPath(path);
            }
        }

        return null;
    }

    private static void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        Log("XamlUnhandled: " + e.Exception);
    }

    private static void Log(string text)
    {
        try
        {
            var directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "6Zip",
                "logs");
            Directory.CreateDirectory(directory);
            var line = $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}] {text}\n\n";
            File.AppendAllText(Path.Combine(directory, "crash.log"), line);
        }
        catch (Exception)
        {
            // Never let logging mask the original failure.
        }
    }
}
