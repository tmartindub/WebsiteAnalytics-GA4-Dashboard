using System.Collections;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace WebsiteAnalytics.Views;

public sealed class ReportWindow : HtmlDialog
{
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
    private static string TableMarkup(DataGrid source)
    {
        var columns=source.Columns.OfType<DataGridTextColumn>().OrderBy(column=>column.DisplayIndex).ToArray();
        var html=new StringBuilder("<div class='toolbar'><input id='search' type='search' placeholder='Search this table' aria-label='Search this table'><span class='muted'>Click a heading to sort.</span></div><table id='report'><thead><tr>");
        foreach(var column in columns) html.Append("<th>").Append(Encode(column.Header.ToString())).Append("</th>");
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
                html.Append("<td class='").Append(numeric?"number":"").Append("' data-value='").Append(Encode(sortValue)).Append("'>").Append(Encode(formatted)).Append("</td>");
            }
            html.Append("</tr>");
        }
        return html.Append("</tbody></table>").ToString();
    }
    private const string TableScript="""
        document.getElementById('search').addEventListener('input',event=>{for(const row of document.querySelectorAll('tbody tr'))row.hidden=!row.textContent.toLowerCase().includes(event.target.value.toLowerCase());});
        document.querySelectorAll('th').forEach((heading,index)=>heading.addEventListener('click',()=>{const body=document.querySelector('tbody');const direction=heading.dataset.direction==='asc'?-1:1;heading.dataset.direction=direction===1?'asc':'desc';const rows=[...body.rows];rows.sort((a,b)=>{const x=a.cells[index],y=b.cells[index];return direction*(x.classList.contains('number')?Number(x.dataset.value)-Number(y.dataset.value):x.textContent.localeCompare(y.textContent));});body.append(...rows);}));
        """;
}
