using System.ComponentModel;
using System.Windows;
using WebsiteAnalytics.Models;

namespace WebsiteAnalytics.Views;

public partial class SettingsWindow : Window
{
    private CancellationTokenSource? signInCancellation;
    public SettingsWindow()
    {
        InitializeComponent();
        var choices=new List<WebsiteChoice>{new(0,"All applications")};
        choices.AddRange(App.Settings.LoadProperties().Where(property=>property.Enabled).Select(property=>new WebsiteChoice(property.Key,property.Application)));
        DefaultWebsite.ItemsSource=choices;
        var key=App.Settings.ReadInt("v2_selected_property_key",-1);
        DefaultWebsite.SelectedItem=choices.FirstOrDefault(choice=>choice.Key==key);
        if(DefaultWebsite.SelectedIndex<0) DefaultWebsite.SelectedIndex=Math.Clamp(App.Settings.ReadInt("default_website_index",0),0,choices.Count-1);
        DefaultRange.ItemsSource=DateRange.Names; DefaultRange.SelectedIndex=Math.Clamp(App.Settings.ReadInt("default_date_range_index",2),0,4);
        RefreshAtStartup.IsChecked=App.Settings.ReadBool("refresh_at_startup"); PreviousPeriod.IsChecked=App.Settings.ReadBool("compare_previous_period");
        EnableAutoUpdate.IsChecked=App.Settings.ReadBool("auto_update_enabled");
        var intervals=new[]{30,60,120,300,600,1800,3600,App.Settings.ReadInt("auto_update_seconds",60)}.Distinct().Where(value=>value>=30 && value<=3600).OrderBy(value=>value).ToArray();
        RefreshInterval.ItemsSource=intervals; RefreshInterval.SelectedItem=App.Settings.ReadInt("auto_update_seconds",60);
        ClientId.Text=App.Settings.Read("ga4_oauth_client_id"); ClientSecret.Password=App.Settings.Read("ga4_oauth_client_secret"); RedirectPort.Text=App.Settings.Read("ga4_oauth_redirect_port","53682");
        GoogleStatus.Text=App.Authentication.IsConnected?"Connected to Google":App.Authentication.HasSavedAuthorization?"Saved Google authorization available":"Connect Google to retrieve your reports.";
    }
    private bool Save()
    {
        if(!int.TryParse(RedirectPort.Text,out var port) || port is <1 or >65535)
        { MessageBox.Show(this,"Enter a redirect port between 1 and 65535.","Settings"); return false; }
        App.Settings.Write("default_website_index",DefaultWebsite.SelectedIndex.ToString());
        App.Settings.Write("v2_selected_property_key",((WebsiteChoice)DefaultWebsite.SelectedItem).Key.ToString());
        App.Settings.Write("default_date_range_index",DefaultRange.SelectedIndex.ToString());
        App.Settings.Write("refresh_at_startup",RefreshAtStartup.IsChecked==true?"1":"0");
        App.Settings.Write("compare_previous_period",PreviousPeriod.IsChecked==true?"1":"0");
        App.Settings.Write("auto_update_enabled",EnableAutoUpdate.IsChecked==true?"1":"0");
        App.Settings.Write("auto_update_seconds",RefreshInterval.SelectedItem?.ToString()??"60");
        if(ClientId.Text.Trim()!=App.Settings.Read("ga4_oauth_client_id") || ClientSecret.Password.Trim()!=App.Settings.Read("ga4_oauth_client_secret")) App.Authentication.ResetSession();
        App.Settings.Write("ga4_oauth_client_id",ClientId.Text.Trim()); App.Settings.Write("ga4_oauth_client_secret",ClientSecret.Password.Trim());
        App.Settings.Write("ga4_oauth_redirect_port",port.ToString()); return true;
    }
    private void SaveClick(object sender,RoutedEventArgs e)
    {
        if(signInCancellation!=null) { GoogleStatus.Text="Finish or cancel Google sign-in before closing Settings."; return; }
        if(Save()) DialogResult=true;
    }
    private async void ConnectClick(object sender,RoutedEventArgs e)
    {
        if(string.IsNullOrWhiteSpace(ClientId.Text)) { GoogleStatus.Text="Enter your OAuth desktop client ID first."; return; }
        if(!Save()) return;
        signInCancellation=new CancellationTokenSource(); ConnectButton.IsEnabled=false; DisconnectButton.IsEnabled=false; CancelSignInButton.Visibility=Visibility.Visible;
        GoogleStatus.Text="Complete Google sign-in in your browser, then return here.";
        try { await App.Authentication.ConnectAsync(signInCancellation.Token); GoogleStatus.Text="Connected. Choose Save and close to load your analytics."; }
        catch(OperationCanceledException) { GoogleStatus.Text="Sign-in cancelled or timed out. Your existing settings have been retained."; }
        catch(Exception error) { GoogleStatus.Text=error.Message; }
        finally { signInCancellation.Dispose(); signInCancellation=null; ConnectButton.IsEnabled=true; DisconnectButton.IsEnabled=true; CancelSignInButton.Visibility=Visibility.Collapsed; }
    }
    private void DisconnectClick(object sender,RoutedEventArgs e)
    { App.Authentication.Disconnect(); GoogleStatus.Text="Disconnected. The v1.0 authorization has not been changed."; }
    private void CancelSignInClick(object sender,RoutedEventArgs e) => signInCancellation?.Cancel();
    private void WindowClosing(object? sender,CancelEventArgs e)
    { if(signInCancellation!=null) { signInCancellation.Cancel(); e.Cancel=true; GoogleStatus.Text="Cancelling sign-in…"; } }
}
