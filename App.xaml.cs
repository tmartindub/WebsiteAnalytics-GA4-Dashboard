using System.IO;
using System.Windows;
using WebsiteAnalytics.Services;

namespace WebsiteAnalytics;

public partial class App : Application
{
    public static SettingsStore Settings { get; private set; } = null!;
    public static GoogleAuthentication Authentication { get; private set; } = null!;

    private async void OnStartup(object sender, StartupEventArgs e)
    {
        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show(args.Exception.Message, "Website Analytics", MessageBoxButton.OK, MessageBoxImage.Warning);
            args.Handled = true;
        };
        try
        {
            if (e.Args.Contains("--self-test"))
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                await Validation.RunAsync(e.Args);
                Shutdown(Environment.ExitCode);
                return;
            }
            Settings = new SettingsStore();
            Authentication = new GoogleAuthentication(Settings);
            var dashboard = new MainWindow(e.Args.Contains("--no-startup-auth"));
            MainWindow = dashboard;
            dashboard.Show();
        }
        catch (Exception error)
        {
            MessageBox.Show(error.Message, "Website Analytics — startup", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }
}
