using System.IO;
using System.Windows;
using WebsiteAnalytics.Services;
using WebsiteAnalytics.Views;

namespace WebsiteAnalytics;

public partial class App : Application
{
    public static SettingsStore Settings { get; private set; } = null!;
    public static GoogleAuthentication Authentication { get; private set; } = null!;

    private async void OnStartup(object sender, StartupEventArgs e)
    {
        DispatcherUnhandledException += (_, args) =>
        {
            HtmlDialog.Notify(MainWindow, "Website Analytics", args.Exception.Message);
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
            Appearance.Apply(Settings.Read("theme_name"));
            Authentication = new GoogleAuthentication(Settings);
            var dashboard = new MainWindow(e.Args.Contains("--no-startup-auth"));
            MainWindow = dashboard;
            dashboard.Show();
        }
        catch (Exception error)
        {
            HtmlDialog.Notify(null, "Website Analytics — startup", error.Message);
            Shutdown(1);
        }
    }
}
