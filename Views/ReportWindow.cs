using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace WebsiteAnalytics.Views;

public sealed class ReportWindow : Window
{
    public ReportWindow(string title,string text)
    {
        Configure(title);
        Content=new TextBox { Text=text,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalContentAlignment=VerticalAlignment.Top,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(20),Padding=new Thickness(12) };
    }
    public ReportWindow(string title,DataGrid source)
    {
        Configure(title); Width=1300; Height=760; WindowState=WindowState.Maximized;
        var grid=new DataGrid { ItemsSource=source.ItemsSource,Margin=new Thickness(20),FrozenColumnCount=Math.Min(2,source.Columns.Count) };
        foreach(var column in source.Columns.OfType<DataGridTextColumn>().OrderBy(column=>column.DisplayIndex))
            grid.Columns.Add(new DataGridTextColumn { Header=column.Header,Binding=column.Binding,Width=Math.Max(column.ActualWidth,60),ElementStyle=column.ElementStyle,MinWidth=Math.Max(column.MinWidth,60) });
        Content=grid;
    }
    private void Configure(string title) { Style=(Style)FindResource(typeof(Window)); Title=title+" — Website Analytics"; Width=820; Height=580; MinWidth=600; MinHeight=400; WindowStartupLocation=WindowStartupLocation.CenterOwner; }
}
