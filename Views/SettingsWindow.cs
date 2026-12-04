using System.Text.Json;
using WebsiteAnalytics.Models;
using WebsiteAnalytics.Services;

namespace WebsiteAnalytics.Views;

public sealed class SettingsWindow : HtmlDialog
{
    private CancellationTokenSource? signIn;
    protected override string Footer => "<button data-action='close' data-l10n='Action.Cancel'>Cancel</button><button class='primary' data-action='save' data-form='settings' data-l10n='Action.SaveClose'>Save and close</button>";
    public SettingsWindow() : base("Html.SettingsTitle",Markup(),PreviewScript(),width:780,height:730,fitContent:false)
    { Closing+=(_,args)=>{if(signIn!=null){signIn.Cancel();args.Cancel=true;}}; }
    private static string Markup()
    {
        var store=App.Settings;
        var properties=store.LoadProperties().Where(property=>property.Enabled).ToList();
        var key=store.ReadInt("v2_selected_property_key",-1);
        var choices=new List<WebsiteChoice>{new(0,App.Translations["Choice.AllApplications"])}; choices.AddRange(properties.Select(property=>new WebsiteChoice(property.Key,property.Application)));
        if(key<0) key=(int)choices[Math.Clamp(store.ReadInt("default_website_index",0),0,choices.Count-1)].Key;
        string Option(string value,string label,bool selected,string? key=null) => $"<option value='{Encode(value)}' {(key is null?"":"data-l10n='"+key+"'")} {(selected?"selected":"")}>{Encode(label)}</option>";
        string Check(string name,string label,string key) => $"<label class='check'><input type='checkbox' name='{name}' {(store.ReadBool(name)?"checked":"")}><span data-l10n='{key}'>{Encode(label)}</span></label>";
        var websiteOptions=string.Concat(choices.Select(choice=>Option(choice.Key.ToString(),choice.Name,choice.Key==key,choice.Key==0?"Choice.AllApplications":null)));
        var rangeOptions=string.Concat(DateRange.Names.Select((name,index)=>Option(index.ToString(),App.Translations[new[]{"Period.Today","Period.Week","Period.Month","Period.Quarter","Period.Year"}[index]],index==store.ReadInt("default_date_range_index",2),new[]{"Period.Today","Period.Week","Period.Month","Period.Quarter","Period.Year"}[index])));
        var interval=store.ReadInt("auto_update_seconds",60);
        var intervals=new[]{30,60,120,300,600,1800,3600,interval}.Distinct().Where(value=>value is >=30 and <=3600).OrderBy(value=>value);
        var intervalOptions=string.Concat(intervals.Select(value=>Option(value.ToString(),App.Translations.Format("Settings.Seconds",value),value==interval,"Interval."+value)));
        var palette=Appearance.Resolve(store.Read("theme_name"));
        var palettes=string.Concat(Appearance.Palettes.Select(value=>Option(value.Name,value.Name,value==palette)));
        return $"""
            <form id='settings'><section><h2 data-l10n='Settings.Heading'>Dashboard & appearance</h2><div class='fields'>
            <label><span data-l10n='Settings.Application'>Application / website</span><select name='property'>{websiteOptions}</select></label>
            <label><span data-l10n='Settings.Range'>Date range</span><select name='range'>{rangeOptions}</select></label>
            <label><span data-l10n='Settings.Palette'>App color palette</span><select name='theme' id='palette'>{palettes}</select><div class='swatches' id='swatches'></div></label>
            <label><span data-l10n='Settings.Interval'>Update interval</span><select name='interval'>{intervalOptions}</select></label>
            {Check("refresh_at_startup","Connect and retrieve at startup","Settings.Startup")}{Check("compare_previous_period","Compare previous period","Settings.Compare")}
            {Check("auto_update_enabled","Automatic updates","Settings.Auto")}</div></section>
            <section><h2 data-l10n='Settings.Google'>Google Analytics connection</h2><div class='fields'>
            <label class='full'><span data-l10n='Settings.ClientId'>OAuth desktop client ID</span><input name='clientId' autocomplete='off' value='{Encode(store.Read("ga4_oauth_client_id"))}'></label>
            <label><span data-l10n='Settings.Secret'>OAuth client secret</span><input name='secret' type='password' autocomplete='off' value='{Encode(store.Read("ga4_oauth_client_secret"))}'></label>
            <label><span data-l10n='Settings.Port'>Local redirect port</span><input name='port' type='number' min='1' max='65535' value='{Encode(store.Read("ga4_oauth_redirect_port","53682"))}'></label>
            </div><div class='toolbar'><button type='button' data-action='connect' data-form='settings' data-l10n='Settings.Connect'>Connect Google</button><button type='button' data-action='disconnect' data-l10n='Settings.Disconnect'>Disconnect</button><button type='button' data-action='cancel-sign-in' data-l10n='Settings.CancelSignIn'>Cancel sign-in</button></div>
            <p id='connection' class='muted' data-l10n='{(App.Authentication.IsConnected?"Status.Connected":"Settings.SavedAuth")}'>{Encode(App.Translations[App.Authentication.IsConnected?"Status.Connected":"Settings.SavedAuth"])}</p></section></form>
            """;
    }
    private static string PreviewScript() => "const palettes="+JsonSerializer.Serialize(Appearance.Palettes)+";"+"""
        const selector=document.getElementById('palette');function preview(){const p=palettes.find(p=>p.Name===selector.value);if(!p)return;for(const [key,value] of Object.entries({canvas:p.Canvas,ink:p.Ink,surface:p.Surface,soft:p.CardSurface,accent:p.Accent,'accent-ink':p.AccentInk}))document.documentElement.style.setProperty('--'+key,value);const swatches=document.getElementById('swatches');swatches.replaceChildren();for(const color of [p.Accent,p.Canvas,p.Surface,p.Ink]){const swatch=document.createElement('i');swatch.style.background=color;swatches.append(swatch);}}selector.addEventListener('change',preview);preview();document.getElementById('settings').addEventListener('submit',event=>event.preventDefault());
        """;
    private void Save(JsonElement values)
    {
        string Value(string name) => values.GetProperty(name).GetString()?.Trim()??"";
        if(!int.TryParse(Value("port"),out var port) || port is <1 or >65535) throw new ArgumentException(App.Translations["Error.5c48a6892663"]);
        var choices=new List<long>{0}; choices.AddRange(App.Settings.LoadProperties().Where(property=>property.Enabled).Select(property=>property.Key));
        if(!long.TryParse(Value("property"),out var key) || !choices.Contains(key)) throw new ArgumentException(App.Translations["Error.2d4bb94b6462"]);
        if(!int.TryParse(Value("range"),out var range) || range is <0 or >4) throw new ArgumentException(App.Translations["Error.7b1a7e26de74"]);
        if(!int.TryParse(Value("interval"),out var interval) || interval is <30 or >3600) throw new ArgumentException(App.Translations["Error.74d2079259c5"]);
        if(!Appearance.Palettes.Any(palette=>palette.Name==Value("theme"))) throw new ArgumentException(App.Translations["Error.512af94e4870"]);
        App.Settings.Write("v2_selected_property_key",key.ToString()); App.Settings.Write("default_website_index",choices.IndexOf(key).ToString());
        App.Settings.Write("default_date_range_index",range.ToString()); App.Settings.Write("auto_update_seconds",interval.ToString());
        foreach(var flag in new[]{"refresh_at_startup","compare_previous_period","auto_update_enabled"}) App.Settings.Write(flag,values.GetProperty(flag).GetBoolean()?"1":"0");
        if(Value("clientId")!=App.Settings.Read("ga4_oauth_client_id") || Value("secret")!=App.Settings.Read("ga4_oauth_client_secret")) App.Authentication.ResetSession();
        App.Settings.Write("ga4_oauth_client_id",Value("clientId")); App.Settings.Write("ga4_oauth_client_secret",Value("secret")); App.Settings.Write("ga4_oauth_redirect_port",port.ToString());
        App.Settings.Write("theme_name",Value("theme")); Appearance.Apply(Value("theme"));
    }
    protected override async Task HandleMessageAsync(string action,JsonElement message)
    {
        if(action=="cancel-sign-in") {signIn?.Cancel();return;}
        if(signIn!=null) {await ShowErrorAsync(App.Translations["Settings.WaitSignIn"]);return;}
        if(action=="disconnect") {App.Authentication.Disconnect();await ExecuteAsync("document.getElementById('connection').dataset.l10n='Settings.Disconnected';window.csharpLocalization.refresh()");return;}
        if(action is not("save" or "connect")) return;
        var values=message.GetProperty("values");
        if(action=="connect" && string.IsNullOrWhiteSpace(values.GetProperty("clientId").GetString())) throw new ArgumentException(App.Translations["Error.80d244284049"]);
        Save(values);
        if(action=="save") {DialogResult=true;return;}
        signIn=new CancellationTokenSource();
        await ExecuteAsync("document.getElementById('connection').dataset.l10n='Settings.CompleteSignIn';window.csharpLocalization.refresh()");
        try {await App.Authentication.ConnectAsync(signIn.Token);await ExecuteAsync("document.getElementById('connection').dataset.l10n='Settings.ConnectedSave';window.csharpLocalization.refresh()");}
        catch(OperationCanceledException) {await ShowErrorAsync(App.Translations["Settings.SignInCancelled"]);}
        finally {signIn.Dispose();signIn=null;}
    }
}
