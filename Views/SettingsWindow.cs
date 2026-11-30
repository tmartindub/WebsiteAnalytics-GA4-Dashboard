using System.Text.Json;
using WebsiteAnalytics.Models;
using WebsiteAnalytics.Services;

namespace WebsiteAnalytics.Views;

public sealed class SettingsWindow : HtmlDialog
{
    private CancellationTokenSource? signIn;
    protected override string Footer => "<button data-action='close'>Cancel</button><button class='primary' data-action='save' data-form='settings'>Save and close</button>";
    public SettingsWindow() : base("Settings & appearance",Markup(),PreviewScript(),width:780,height:730,fitContent:false)
    { Closing+=(_,args)=>{if(signIn!=null){signIn.Cancel();args.Cancel=true;}}; }
    private static string Markup()
    {
        var store=App.Settings;
        var properties=store.LoadProperties().Where(property=>property.Enabled).ToList();
        var key=store.ReadInt("v2_selected_property_key",-1);
        var choices=new List<WebsiteChoice>{new(0,"All applications")}; choices.AddRange(properties.Select(property=>new WebsiteChoice(property.Key,property.Application)));
        if(key<0) key=(int)choices[Math.Clamp(store.ReadInt("default_website_index",0),0,choices.Count-1)].Key;
        string Option(string value,string label,bool selected) => $"<option value='{Encode(value)}' {(selected?"selected":"")}>{Encode(label)}</option>";
        string Check(string name,string label) => $"<label class='check'><input type='checkbox' name='{name}' {(store.ReadBool(name)?"checked":"")}>{label}</label>";
        var websiteOptions=string.Concat(choices.Select(choice=>Option(choice.Key.ToString(),choice.Name,choice.Key==key)));
        var rangeOptions=string.Concat(DateRange.Names.Select((name,index)=>Option(index.ToString(),name,index==store.ReadInt("default_date_range_index",2))));
        var interval=store.ReadInt("auto_update_seconds",60);
        var intervals=new[]{30,60,120,300,600,1800,3600,interval}.Distinct().Where(value=>value is >=30 and <=3600).OrderBy(value=>value);
        var intervalOptions=string.Concat(intervals.Select(value=>Option(value.ToString(),value+" seconds",value==interval)));
        var palette=Appearance.Resolve(store.Read("theme_name"));
        var palettes=string.Concat(Appearance.Palettes.Select(value=>Option(value.Name,value.Name,value==palette)));
        return $"""
            <form id='settings'><section><h2>Dashboard & appearance</h2><div class='fields'>
            <label><span>Application / website</span><select name='property'>{websiteOptions}</select></label>
            <label><span>Date range</span><select name='range'>{rangeOptions}</select></label>
            <label><span>App color palette</span><select name='theme' id='palette'>{palettes}</select><div class='swatches' id='swatches'></div></label>
            <label><span>Update interval</span><select name='interval'>{intervalOptions}</select></label>
            {Check("refresh_at_startup","Connect and retrieve at startup")}{Check("compare_previous_period","Compare previous period")}
            {Check("auto_update_enabled","Automatic updates")}</div></section>
            <section><h2>Google Analytics connection</h2><div class='fields'>
            <label class='full'><span>OAuth desktop client ID</span><input name='clientId' autocomplete='off' value='{Encode(store.Read("ga4_oauth_client_id"))}'></label>
            <label><span>OAuth client secret</span><input name='secret' type='password' autocomplete='off' value='{Encode(store.Read("ga4_oauth_client_secret"))}'></label>
            <label><span>Local redirect port</span><input name='port' type='number' min='1' max='65535' value='{Encode(store.Read("ga4_oauth_redirect_port","53682"))}'></label>
            </div><div class='toolbar'><button type='button' data-action='connect' data-form='settings'>Connect Google</button><button type='button' data-action='disconnect'>Disconnect</button><button type='button' data-action='cancel-sign-in'>Cancel sign-in</button></div>
            <p id='connection' class='muted'>{(App.Authentication.IsConnected?"Connected to Google":"Saved authorization is used when available.")}</p></section></form>
            """;
    }
    private static string PreviewScript() => "const palettes="+JsonSerializer.Serialize(Appearance.Palettes)+";"+"""
        const selector=document.getElementById('palette');function preview(){const p=palettes.find(p=>p.Name===selector.value);if(!p)return;for(const [key,value] of Object.entries({canvas:p.Canvas,ink:p.Ink,surface:p.Surface,soft:p.CardSurface,accent:p.Accent,'accent-ink':p.AccentInk}))document.documentElement.style.setProperty('--'+key,value);const swatches=document.getElementById('swatches');swatches.replaceChildren();for(const color of [p.Accent,p.Canvas,p.Surface,p.Ink]){const swatch=document.createElement('i');swatch.style.background=color;swatches.append(swatch);}}selector.addEventListener('change',preview);preview();document.getElementById('settings').addEventListener('submit',event=>event.preventDefault());
        """;
    private void Save(JsonElement values)
    {
        string Value(string name) => values.GetProperty(name).GetString()?.Trim()??"";
        if(!int.TryParse(Value("port"),out var port) || port is <1 or >65535) throw new ArgumentException("Enter a redirect port between 1 and 65535.");
        var choices=new List<long>{0}; choices.AddRange(App.Settings.LoadProperties().Where(property=>property.Enabled).Select(property=>property.Key));
        if(!long.TryParse(Value("property"),out var key) || !choices.Contains(key)) throw new ArgumentException("Choose an available application.");
        if(!int.TryParse(Value("range"),out var range) || range is <0 or >4) throw new ArgumentException("Choose a date range.");
        if(!int.TryParse(Value("interval"),out var interval) || interval is <30 or >3600) throw new ArgumentException("Choose an update interval from 30 to 3600 seconds.");
        if(!Appearance.Palettes.Any(palette=>palette.Name==Value("theme"))) throw new ArgumentException("Choose a listed color palette.");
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
        if(signIn!=null) {await ShowErrorAsync("Finish or cancel Google sign-in first.");return;}
        if(action=="disconnect") {App.Authentication.Disconnect();await ExecuteAsync("document.getElementById('connection').textContent='Disconnected from Google.'");return;}
        if(action is not("save" or "connect")) return;
        var values=message.GetProperty("values");
        if(action=="connect" && string.IsNullOrWhiteSpace(values.GetProperty("clientId").GetString())) throw new ArgumentException("Enter your OAuth desktop client ID first.");
        Save(values);
        if(action=="save") {DialogResult=true;return;}
        signIn=new CancellationTokenSource();
        await ExecuteAsync("document.getElementById('connection').textContent='Complete Google sign-in in your browser, then return here.'");
        try {await App.Authentication.ConnectAsync(signIn.Token);await ExecuteAsync("document.getElementById('connection').textContent='Connected. Choose Save and close.'");}
        catch(OperationCanceledException) {await ShowErrorAsync("Google sign-in was cancelled or timed out.");}
        finally {signIn.Dispose();signIn=null;}
    }
}
