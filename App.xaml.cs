using Microsoft.UI.Xaml;

namespace CbrEditor;

public partial class App : Application
{
    private Window? _window;
    private static readonly string ErrorLogPath = Path.Combine(AppContext.BaseDirectory, "cbr-editor-error.log");

    public App()
    {
        InitializeComponent();
        UnhandledException += App_UnhandledException;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        _window.Activate();

        if (_window is MainWindow mainWindow)
        {
            mainWindow.ProcessCommandLineArgs(Environment.GetCommandLineArgs().Skip(1).ToArray());
        }
    }

    private static void App_UnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        File.AppendAllText(ErrorLogPath, $"{DateTimeOffset.Now:O} {e.Exception}\n\n");
        e.Handled = true;
    }
}
