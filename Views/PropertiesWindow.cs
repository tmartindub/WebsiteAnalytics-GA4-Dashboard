using System.Text.Json;
using WebsiteAnalytics.Models;

namespace WebsiteAnalytics.Views;

public sealed class PropertiesWindow : HtmlDialog
{
    protected override string Footer => "<button data-action='close'>Cancel</button><button class='primary' id='save'>Save properties</button>";
    public PropertiesWindow() : base("Applications & GA4 properties","<p class='muted'>Edit the application definitions for v2.0. Your v1.0 database is unchanged.</p><div class='scroll-table'><table class='editor'><thead><tr><th>Enabled</th><th>Application</th><th>Website</th><th>GA4 property ID</th><th>Color</th><th>Order</th><th></th></tr></thead><tbody id='properties'></tbody></table></div><div class='toolbar'><button id='add'>Add application</button></div>",EditorScript(),width:1180,height:720,fitContent:false) { }
    private static string EditorScript() => "const properties="+JsonSerializer.Serialize(App.Settings.LoadProperties())+";"+"""
        const body=document.getElementById('properties');
        function addRow(p){const row=document.createElement('tr');row.dataset.key=p.Key||0;for(const [name,type,css] of [['Enabled','checkbox',''],['Application','text','name'],['Website','url','website'],['PropertyId','text',''],['ColorHex','text',''],['Order','number','order']]){const td=document.createElement('td'),input=document.createElement('input');input.dataset.field=name;input.type=type;input.className=css;input.setAttribute('aria-label',name);if(type==='checkbox')input.checked=p[name];else input.value=p[name]??'';td.append(input);if(name==='ColorHex'){input.style.width='100px';const picker=document.createElement('input');picker.type='color';picker.setAttribute('aria-label','Choose application color');picker.value='#'+(p.ColorHex||'FF1974DF').slice(-6);picker.addEventListener('input',()=>input.value='FF'+picker.value.slice(1).toUpperCase());td.append(picker);}row.append(td);}const cell=document.createElement('td'),remove=document.createElement('button');remove.textContent='Remove';remove.addEventListener('click',()=>{if(remove.dataset.confirm==='yes')row.remove();else{remove.dataset.confirm='yes';remove.textContent='Confirm remove';}});cell.append(remove);row.append(cell);body.append(row);}
        properties.forEach(addRow);document.getElementById('add').addEventListener('click',()=>addRow({Application:'New application',Website:'https://',PropertyId:'',Enabled:true,ColorHex:'FF1974DF',Order:body.rows.length}));
        document.getElementById('save').addEventListener('click',()=>{const rows=[...body.rows].map(row=>{const item={Key:Number(row.dataset.key)};for(const input of row.querySelectorAll('[data-field]'))item[input.dataset.field]=input.type==='checkbox'?input.checked:input.dataset.field==='Order'?Number(input.value):input.value;return item;});send('save',{properties:rows});});
        """;
    protected override Task HandleMessageAsync(string action,JsonElement message)
    {
        if(action!="save") return Task.CompletedTask;
        var properties=JsonSerializer.Deserialize<List<WebsiteProperty>>(message.GetProperty("values").GetProperty("properties").GetRawText())??[];
        foreach(var property in properties)
            if(string.IsNullOrWhiteSpace(property.Application) || !Uri.TryCreate(property.Website,UriKind.Absolute,out var website) || website.Scheme is not("https" or "http") || (property.Enabled && (property.PropertyId.Length==0 || !property.PropertyId.All(char.IsAsciiDigit))))
                throw new ArgumentException("Each application needs a name and valid website URL. Enabled applications need a numeric GA4 property ID.");
        if(properties.Where(property=>property.Enabled).GroupBy(property=>property.PropertyId).Any(group=>group.Count()>1)) throw new ArgumentException("Enabled applications must use distinct GA4 property IDs to avoid counting the same data twice.");
        var known=App.Settings.LoadProperties().Select(property=>property.Key).ToHashSet();
        if(properties.Any(property=>property.Key!=0 && !known.Contains(property.Key)) || properties.Where(property=>property.Key!=0).GroupBy(property=>property.Key).Any(group=>group.Count()>1)) throw new ArgumentException("The property list has changed. Close and reopen Properties.");
        App.Settings.SaveProperties(properties); DialogResult=true; return Task.CompletedTask;
    }
}
