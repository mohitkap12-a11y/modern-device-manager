using Microsoft.UI.Xaml;
using ModernDeviceManager.UI;

namespace ModernDeviceManager;

public partial class App : Application
{
    MainWindow? _window;

    public App()
    {
        InitializeComponent();
        // A failure in one page should be shown, not close the app with nothing said.
        UnhandledException += (_, e) => { e.Handled = true; Log(e.Exception); _ = _window?.TellAsync("Something went wrong", e.Exception.Message); };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args) { _window = new MainWindow(); _window.Activate(); }

    static void Log(Exception e)
    {
        try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "ModernDeviceManager.log"), $"{DateTime.Now:s} {e}\r\n"); } catch (IOException) { }
    }
}
