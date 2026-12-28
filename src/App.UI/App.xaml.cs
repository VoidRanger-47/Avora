using Microsoft.UI.Xaml;

namespace WinPersonalization.App;

public partial class App : Application
{
    private Window? _mainWindow;

    public App()
    {
        InitializeComponent();
        Services = new AppServices();
        UnhandledException += OnUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            var ex = args.ExceptionObject as Exception;
            Services.Logger.Error(nameof(App), "AppDomain unhandled exception.", ex);
            Console.Error.WriteLine($"[APPDOMAIN_FATAL] {args.ExceptionObject}");
        };
    }

    public static AppServices Services { get; private set; } = null!;
    public static IntPtr MainHwnd { get; private set; }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var cmdArgs = Environment.GetCommandLineArgs();
        var showIslandArg = cmdArgs
            .Any(a => string.Equals(a, "--show-island", StringComparison.OrdinalIgnoreCase) ||
                      string.Equals(a, "--island", StringComparison.OrdinalIgnoreCase));
        if (showIslandArg)
        {
            Services.ForceShowIslandOnLaunch = true;
            if (cmdArgs.Any(a => string.Equals(a, "--island", StringComparison.OrdinalIgnoreCase)))
            {
                _ = Services.DynamicIslandService.SetBuiltInEngineModeAsync(true);
            }
        }

        _mainWindow = new MainWindow(Services);
        MainHwnd = WinRT.Interop.WindowNative.GetWindowHandle(_mainWindow);
        _mainWindow.Activate();
    }

    private void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        Services.Logger.Error(nameof(App), "Unhandled UI exception encountered.", e.Exception);
        Console.Error.WriteLine($"[UI_FATAL] {e.Exception}");
    }
}
