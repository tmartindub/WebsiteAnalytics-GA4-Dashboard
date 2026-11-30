using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using WebsiteAnalytics.Models;

namespace WebsiteAnalytics.Views;

public partial class PropertiesWindow : Window
{
    private readonly ObservableCollection<WebsiteProperty> properties;
    public PropertiesWindow()
    {
        InitializeComponent(); properties=new(App.Settings.LoadProperties().Select(property=>property.Clone())); PropertiesGrid.ItemsSource=properties;
    }
    private void AddClick(object sender,RoutedEventArgs e)
    {
        var property=new WebsiteProperty { Application="New application",Website="https://",Order=properties.Count };
        properties.Add(property); PropertiesGrid.SelectedItem=property; PropertiesGrid.ScrollIntoView(property);
    }
    private void RemoveClick(object sender,RoutedEventArgs e)
    {
        if(PropertiesGrid.SelectedItem is WebsiteProperty property && MessageBox.Show(this,$"Remove {property.Application} from v2.0?","Remove application",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes) properties.Remove(property);
    }
    private void SaveClick(object sender,RoutedEventArgs e)
    {
        if(!PropertiesGrid.CommitEdit(DataGridEditingUnit.Cell,true) || !PropertiesGrid.CommitEdit(DataGridEditingUnit.Row,true)) return;
        foreach(var property in properties)
        {
            if(string.IsNullOrWhiteSpace(property.Application) || !Uri.TryCreate(property.Website,UriKind.Absolute,out var website) || website.Scheme is not("https" or "http") || (property.Enabled && (property.PropertyId.Length==0 || !property.PropertyId.All(char.IsAsciiDigit))))
            { MessageBox.Show(this,"Each application needs a name and valid website URL. Enabled applications also need a numeric GA4 property ID.","Check properties"); return; }
        }
        if(properties.Where(property=>property.Enabled).GroupBy(property=>property.PropertyId).Any(group=>group.Count()>1))
        { MessageBox.Show(this,"Enabled applications must use distinct GA4 property IDs to avoid counting the same data twice.","Check properties"); return; }
        App.Settings.SaveProperties(properties); DialogResult=true;
    }
}
