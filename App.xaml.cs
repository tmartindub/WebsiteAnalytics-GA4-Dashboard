using System.IO;
using System.Reflection;
using System.Windows;
using WebsiteAnalytics.Services;
using WebsiteAnalytics.Views;
using CSharpTranslationComponent.Core;

namespace WebsiteAnalytics;

public partial class App : Application
{
    public static string BuildNumber => typeof(App).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(attribute => attribute.Key == "BuildNumber").Value!;
    public static SettingsStore Settings { get; internal set; } = null!;
    public static GoogleAuthentication Authentication { get; internal set; } = null!;
    public static TranslationManager Translations => (TranslationManager)Current.Resources["Translations"];
    public static IReadOnlyList<string> HtmlTextKeys { get; private set; } = [];

    private async void OnStartup(object sender, StartupEventArgs e)
    {
        DispatcherUnhandledException += (_, args) =>
        {
            HtmlDialog.Notify(MainWindow, "Website Analytics", args.Exception.Message);
            args.Handled = true;
        };
        try
        {
            var packs=typeof(App).Assembly.GetManifestResourceNames().Where(name=>name.Contains(".Languages.") && name.EndsWith(".json"))
                .Select(name=>{using var reader=new StreamReader(typeof(App).Assembly.GetManifestResourceStream(name)!);return LanguagePack.Parse(reader.ReadToEnd());}).ToArray();
            HtmlTextKeys=packs.Single(pack=>pack.LanguageCode=="en").Strings.Keys.ToArray();
            Translations.Initialize(packs,new FileLanguagePreference(Path.Combine(SettingsStore.FindRoot(),"display-language.txt")));
            Settings = new SettingsStore(SettingsStore.FindRoot());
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
