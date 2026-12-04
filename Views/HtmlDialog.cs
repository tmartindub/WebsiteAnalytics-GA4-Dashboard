using System.IO;
using System.Net;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using WebsiteAnalytics.Services;
using CSharpTranslationComponent.WebView2;
using System.Windows.Data;

namespace WebsiteAnalytics.Views;

public class HtmlDialog : Window
{
    private readonly WebView2 browser=new();
    private readonly string body;
    private readonly string script;
    private readonly bool fitContent;
    private readonly string titleKey;
    internal WebView2 Browser => browser;
    internal WebViewLocalizer? Localizer { get; private set; }
    internal TaskCompletionSource<bool> DocumentReady { get; }=new();
    private static Task<CoreWebView2Environment>? environment;
    private bool closed;
    private readonly TextBlock preparationLabel=new() { Text="Preparing included display components…",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(24),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center };
    protected virtual string Footer => "<button data-action='close' data-l10n='Action.Close'>Close</button>";
    public static string Encode(string? value) => WebUtility.HtmlEncode(value??"");

    public HtmlDialog(string title,string body,string script="",double width=720,double height=440,bool fitContent=true)
    {
        titleKey=title;
        SetBinding(TitleProperty,new Binding("["+title+"]") { Source=App.Translations,StringFormat="{0} — Website Analytics 2.1" });
        preparationLabel.SetBinding(TextBlock.TextProperty,new Binding("[Html.Preparing]") { Source=App.Translations });
        this.body=body; this.script=script; this.fitContent=fitContent;
        Width=Math.Min(width,SystemParameters.WorkArea.Width-40); Height=Math.Min(height,SystemParameters.WorkArea.Height-40);
        MinWidth=400; MinHeight=180; MaxHeight=SystemParameters.WorkArea.Height-24;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var layout=new Grid();browser.Visibility=Visibility.Hidden;layout.Children.Add(browser);layout.Children.Add(preparationLabel);Content=layout;
        Loaded+=Initialize;
        Closed+=(_,_)=>{ closed=true; Localizer?.Dispose(); browser.Dispose(); DocumentReady.TrySetCanceled(); };
        PreviewKeyDown+=(_,args)=>{ if(args.Key==System.Windows.Input.Key.Escape){Close();args.Handled=true;} };
    }
    private async void Initialize(object sender,RoutedEventArgs args)
    {
        try
        {
            var browserFolder=await BundledBrowser.GetFolderAsync();
            environment??=CoreWebView2Environment.CreateAsync(browserExecutableFolder:browserFolder,userDataFolder:Path.Combine(SettingsStore.FindRoot(),"databases","WebView2"));
            var env=await environment;
            if(closed) return;
            var options=env.CreateCoreWebView2ControllerOptions(); options.IsInPrivateModeEnabled=true;
            await browser.EnsureCoreWebView2Async(env,options);
            if(closed) return;
            var core=browser.CoreWebView2;
            core.Settings.AreDevToolsEnabled=false; core.Settings.AreDefaultContextMenusEnabled=false;
            core.Settings.AreDefaultScriptDialogsEnabled=false; core.Settings.AreHostObjectsAllowed=false;
            core.Settings.IsPasswordAutosaveEnabled=false; core.Settings.IsGeneralAutofillEnabled=false;
            var initialNavigation=true;
            core.NavigationStarting+=(_,eventArgs)=>
            {
                eventArgs.Cancel=!initialNavigation;
                initialNavigation=false;
            };
            core.FrameNavigationStarting+=(_,eventArgs)=>eventArgs.Cancel=true;
            core.NewWindowRequested+=(_,eventArgs)=>eventArgs.Handled=true;
            core.PermissionRequested+=(_,eventArgs)=>eventArgs.State=CoreWebView2PermissionState.Deny;
            Localizer=new WebViewLocalizer(browser,App.Translations,App.HtmlTextKeys);
            core.NavigationCompleted+=async (_,navigation)=>
            {
                try
                {
                    if(!navigation.IsSuccess) throw new InvalidOperationException("Local document navigation failed.");
                    if(Localizer is not null) await Localizer.RefreshAsync();
                    DocumentReady.TrySetResult(true);
                }
                catch(Exception error) { DocumentReady.TrySetException(error); }
            };
            core.WebMessageReceived+=async (_,eventArgs)=>
            {
                if(closed || eventArgs.Source!="about:blank") return;
                try
                {
                    using var message=JsonDocument.Parse(eventArgs.WebMessageAsJson);
                    var action=message.RootElement.GetProperty("action").GetString()??"";
                    if(action=="column-layout")
                    {
                        var values=message.RootElement.GetProperty("values");
                        var language=values.GetProperty("language").GetString();
                        if(App.Translations.AvailableLanguages.Any(candidate=>candidate.Code==language))
                        {
                            var layout=values.GetProperty("layout").GetRawText();
                            if(layout.Length<=16384) App.Settings.Write($"v21_columns_{language}_html_{titleKey}",layout);
                        }
                        return;
                    }
                    if(action=="close") {Close();return;}
                    if(action=="resize")
                    {
                        if(this.fitContent)
                        {
                            Height=Math.Clamp(message.RootElement.GetProperty("height").GetDouble()+Math.Max(32,ActualHeight-browser.ActualHeight)+48,MinHeight,MaxHeight);
                            var area=SystemParameters.WorkArea;
                            Top=Math.Clamp((Owner?.Top??area.Top)+((Owner?.ActualHeight??area.Height)-Height)/2,area.Top+8,Math.Max(area.Top+8,area.Bottom-Height-8));
                        }
                        return;
                    }
                    await HandleMessageAsync(action,message.RootElement);
                }
                catch(Exception error) { await ShowErrorAsync(error.Message); }
            };
            core.NavigateToString(Document());
            preparationLabel.Visibility=Visibility.Collapsed;browser.Visibility=Visibility.Visible;
        }
        catch(Exception error)
        {
            DocumentReady.TrySetException(error);
            // Keep even a browser initialization failure readable without a cascading dialog.
            Content=new TextBlock { Text="The HTML window could not start: "+error.Message+"\nClose this window and retry.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(24) };
        }
    }
    protected virtual Task HandleMessageAsync(string action,JsonElement message) => Task.CompletedTask;
    protected Task ShowErrorAsync(string message) => ExecuteAsync("showError("+JsonSerializer.Serialize(message)+")");
    protected Task ExecuteAsync(string script) => closed || browser.CoreWebView2==null?Task.CompletedTask:browser.ExecuteScriptAsync(script);
    private string Document()
    {
        var palette=Appearance.Current;
        var nonce=Guid.NewGuid().ToString("N");
        using var cssReader=new StreamReader(typeof(App).Assembly.GetManifestResourceStream("WebsiteAnalytics.Views.Html.dialog.css")!);
        using var scriptReader=new StreamReader(typeof(App).Assembly.GetManifestResourceStream("WebsiteAnalytics.Views.Html.dialog.js")!);
        var css=cssReader.ReadToEnd();
        var common=scriptReader.ReadToEnd();
        var layouts=new Dictionary<string,JsonElement>();
        foreach(var language in App.Translations.AvailableLanguages)
        {
            try
            {
                using var saved=JsonDocument.Parse(App.Settings.Read($"v21_columns_{language.Code}_html_{titleKey}","[]"));
                if(saved.RootElement.ValueKind==JsonValueKind.Array) layouts[language.Code]=saved.RootElement.Clone();
            }
            catch(JsonException) { }
        }
        var layoutScript="window.tableLayouts.initialize("+JsonSerializer.Serialize(layouts)+");";
        return $"<!doctype html><html><head><meta charset='utf-8'><meta http-equiv='Content-Security-Policy' content=\"default-src 'none'; style-src 'unsafe-inline'; script-src 'nonce-{nonce}'; img-src data:; base-uri 'none'; form-action 'none'\"><style>:root{{--canvas:{palette.Canvas};--ink:{palette.Ink};--surface:{palette.Surface};--soft:{palette.CardSurface};--accent:{palette.Accent};--accent-ink:{palette.AccentInk};}}{css} input:not([type=checkbox]):not([type=color]),td[data-value],dd{{direction:ltr;unicode-bidi:plaintext;}}</style></head><body class='{(fitContent?"fit":"fixed")}'><header><h1 data-l10n='{Encode(titleKey)}'>{Encode(App.Translations[titleKey])}</h1><button class='icon-close' aria-label='Close window' data-l10n-aria-label='Html.CloseWindow' data-action='close'>&#x2715;</button></header><main>{body}<p id='error' role='alert' hidden></p></main><footer>{Footer}</footer><script nonce='{nonce}'>{WebViewLocalizer.BootstrapScript}\n{common}\n{script}\n{layoutScript}</script></body></html>";
    }
    public static void Notify(Window? owner,string title,string text)
    { new HtmlDialog(title,"<p class='message'>"+Encode(text).Replace("\n","<br>")+"</p>") { Owner=owner }.ShowDialog(); }
}
