using System.Collections;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using WebsiteAnalytics.Models;

namespace WebsiteAnalytics.Views;

public sealed class ReportWindow : HtmlDialog
{
    public ReportWindow(ActivityRow row) : base("Html.ActivityTitle",ActivityMarkup(row),width:800,height:600) { }
    public ReportWindow(string title,string text) : base(title,DetailsMarkup(text),width:720,height:400) { }
    public ReportWindow(string title,DataGrid source) : base(title,TableMarkup(source),TableScript,width:1300,height:720,fitContent:false)
    { WindowState=WindowState.Maximized; }
    public static string DetailsMarkup(string text)
    {
        var html=new StringBuilder("<dl>");
        foreach(var line in text.Split('\n',StringSplitOptions.RemoveEmptyEntries))
        {
            var field=line.Split(':',2);
            if(field.Length==2 && !string.IsNullOrWhiteSpace(field[1])) html.Append("<div><dt>").Append(Encode(field[0])).Append("</dt><dd>").Append(Encode(field[1].Trim())).Append("</dd></div>");
            else if(field.Length==1) html.Append("<p>").Append(Encode(line)).Append("</p>");
        }
        return html.Append("</dl>").ToString();
    }
    private static string ActivityMarkup(ActivityRow row)
    {
        var fields=new (string Key,string Value)[]
        {
            ("Column.Application",row.Application),("Properties.Website",row.Website),("Column.Action",row.Action),
            ("Details.Event",row.EventName),("Column.Users",row.Users.ToString("N0",CultureInfo.GetCultureInfo(App.Translations.ActiveLanguage))),
            ("Column.Count",row.Count.ToString("N0",CultureInfo.GetCultureInfo(App.Translations.ActiveLanguage))),
            ("Column.Page",row.Page),("Column.Path",row.Path),("Column.File",row.File),("Column.Destination",row.Destination)
        };
        string? actionKey=row.ActionKey;
        return "<dl>"+string.Concat(fields.Select(field=>"<div><dt data-l10n='"+field.Key+"'>"+Encode(App.Translations[field.Key])+"</dt><dd "+(field.Key=="Column.Action" && actionKey is not null?"data-l10n='"+actionKey+"' data-value='"+Encode(field.Value)+"'":"translate='no' dir='ltr'")+">"+Encode(field.Key=="Column.Action" && actionKey is not null?App.Translations[actionKey]:field.Value)+"</dd></div>"))+"</dl>";
    }
    private static string TableMarkup(DataGrid source)
    {
        var columns=source.Columns.OfType<DataGridTextColumn>().OrderBy(column=>column.DisplayIndex).ToArray();
        var html=new StringBuilder("<div class='toolbar'><input id='search' type='search' placeholder='Search this table' aria-label='Search this table' data-l10n-placeholder='Report.Search' data-l10n-aria-label='Report.Search'><span class='muted' data-l10n='Report.SortHint'>Click a heading to sort.</span></div><div class='scroll-table'><table id='report'><thead><tr>");
        foreach(var column in columns)
        {
            string? key=BindingOperations.GetBinding(column,DataGridColumn.HeaderProperty)?.Path.Path;
            html.Append("<th data-column-id=\"").Append(Encode(column.SortMemberPath)).Append("\"");
            if(key is not null && key.StartsWith('[') && key.EndsWith(']'))
                html.Append(" data-l10n='").Append(Encode(key[1..^1])).Append("'");
            html.Append('>').Append(Encode(column.Header.ToString())).Append("</th>");
        }
        html.Append("</tr></thead><tbody>");
        foreach(var item in (source.ItemsSource as IEnumerable??Array.Empty<object>()))
        {
            html.Append("<tr>");
            foreach(var column in columns)
            {
                var binding=column.Binding as Binding;
                var value=item.GetType().GetProperty(binding?.Path.Path??"")?.GetValue(item);
                var numeric=value is double or int or long;
                var formatted=value is IFormattable formattable?formattable.ToString(binding?.StringFormat,CultureInfo.CurrentCulture):value?.ToString()??"";
                var sortValue=value is IFormattable raw?raw.ToString(null,CultureInfo.InvariantCulture):formatted;
                string? actionKey=column.SortMemberPath=="Action" && item is ActivityRow activity
                    ?activity.ActionKey:null;
                html.Append("<td class='").Append(numeric?"number":"").Append("' data-value='").Append(Encode(sortValue)).Append('\'');
                if(actionKey is not null) html.Append(" data-l10n='").Append(actionKey).Append('\'');
                html.Append('>').Append(Encode(actionKey is null?formatted:App.Translations[actionKey])).Append("</td>");
            }
            html.Append("</tr>");
        }
        return html.Append("</tbody></table></div>").ToString();
    }
    private const string TableScript="""
        document.getElementById('search').addEventListener('input',event=>{for(const row of document.querySelectorAll('tbody tr'))row.hidden=!row.textContent.toLowerCase().includes(event.target.value.toLowerCase());});
        document.querySelectorAll('th').forEach((heading,index)=>heading.addEventListener('click',()=>{if(heading.dataset.suppressClick==='yes'){delete heading.dataset.suppressClick;return;}const body=document.querySelector('tbody');const direction=heading.dataset.direction==='asc'?-1:1;heading.dataset.direction=direction===1?'asc':'desc';const rows=[...body.rows];rows.sort((a,b)=>{const x=a.cells[heading.cellIndex],y=b.cells[heading.cellIndex];return direction*(x.classList.contains('number')?Number(x.dataset.value)-Number(y.dataset.value):x.textContent.localeCompare(y.textContent));});body.append(...rows);}));
        """;
}
