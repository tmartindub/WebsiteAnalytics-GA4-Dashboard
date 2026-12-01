using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using WebsiteAnalytics.Models;
using WebsiteAnalytics.Services;
using WebsiteAnalytics.Views;

namespace WebsiteAnalytics;

public partial class MainWindow : Window
{
    private readonly bool skipStartup;
    private readonly GA4Client ga4;
    private readonly DispatcherTimer timer=new();
    private readonly SemaphoreSlim refreshGate=new(1,1);
    private CancellationTokenSource? refreshCancellation;
    private List<WebsiteProperty> properties=[];
    private List<PropertyReport> reports=[];
    private readonly List<string> refreshNotices=[];
    private bool initialized;
    private bool closing;
    private bool populatingLocations;
    private GeographyRow? activityLocation;
    private List<ActivityRow>? locationActivity;
    private string locationActivityMessage="";
    private CancellationTokenSource? locationCancellation;
    private int selectionVersion;
    private DateTimeOffset lastHistorical=DateTimeOffset.MinValue;
    private DateTimeOffset lastRealtime=DateTimeOffset.MinValue;

    public MainWindow(bool skipStartupAuthentication=false)
    {
        skipStartup=skipStartupAuthentication;
        ga4=new GA4Client(App.Authentication);
        InitializeComponent();
        BuildLabel.Text="BUILD "+typeof(App).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(attribute=>attribute.Key=="BuildNumber").Value;
    }

    private async void WindowLoaded(object sender,RoutedEventArgs e)
    {
        RangeSelector.ItemsSource=DateRange.Names;
        RangeSelector.SelectedIndex=Math.Clamp(App.Settings.ReadInt("default_date_range_index",2),0,4);
        ReloadProperties();
        LocationFilter.SelectedIndex=0; ActivityFilter.SelectedIndex=0; ReportTabs.SelectedIndex=0;
        AutoUpdate.IsChecked=App.Settings.ReadBool("auto_update_enabled");
        RestoreGridWidths();
        RestoreGridSort(GeographyGrid); RestoreGridSort(ActivityGrid);
        initialized=true;
        ConfigureTimer();
        StatusText.Text=App.Settings.ImportDescription+". No analytics are stored on disk.";
        ConnectionText.Text=App.Authentication.HasSavedAuthorization?"Saved Google authorization":"Google setup needed";
        TrendTitle.Text=TrendCaption();
        if(!skipStartup && App.Settings.ReadBool("refresh_at_startup"))
            await RefreshAsync();
    }

    private void ReloadProperties()
    {
        properties=App.Settings.LoadProperties();
        var choices=new List<WebsiteChoice> { new(0,"All applications") };
        choices.AddRange(properties.Where(property=>property.Enabled).Select(property=>new WebsiteChoice(property.Key,property.Application)));
        WebsiteSelector.ItemsSource=choices;
        var savedKey=App.Settings.Read("v2_selected_property_key");
        if(long.TryParse(savedKey,out var key)) WebsiteSelector.SelectedItem=choices.FirstOrDefault(choice=>choice.Key==key)??choices[0];
        else WebsiteSelector.SelectedIndex=Math.Clamp(App.Settings.ReadInt("default_website_index",0),0,choices.Count-1);
    }

    private List<WebsiteProperty> SelectedProperties() => properties.Where(property=>property.Enabled && ((WebsiteSelector.SelectedItem as WebsiteChoice)?.Key is null or 0 || property.Key==((WebsiteChoice)WebsiteSelector.SelectedItem).Key)).ToList();

    private async void SelectorChanged(object sender,SelectionChangedEventArgs e)
    {
        if(!initialized || closing) return;
        selectionVersion++;
        refreshCancellation?.Cancel();
        SaveSelections(); reports=[]; lastHistorical=DateTimeOffset.MinValue; lastRealtime=DateTimeOffset.MinValue;
        PresentReports();
        await RefreshAsync();
    }

    private void SaveSelections()
    {
        App.Settings.Write("default_website_index",Math.Max(0,WebsiteSelector.SelectedIndex).ToString(CultureInfo.InvariantCulture));
        App.Settings.Write("v2_selected_property_key",((WebsiteSelector.SelectedItem as WebsiteChoice)?.Key??0).ToString(CultureInfo.InvariantCulture));
        App.Settings.Write("default_date_range_index",Math.Max(0,RangeSelector.SelectedIndex).ToString(CultureInfo.InvariantCulture));
    }

    private async void UpdateClick(object sender,RoutedEventArgs e) => await RefreshAsync();
    private void CancelClick(object sender,RoutedEventArgs e) { refreshCancellation?.Cancel(); locationCancellation?.Cancel(); }

    private async Task RefreshAsync(bool realtimeOnly=false)
    {
        var version=selectionVersion;
        await refreshGate.WaitAsync();
        try
        {
            if(closing || version!=selectionVersion) return;
            var selected=SelectedProperties();
            if(selected.Count==0) { StatusText.Text="Enable an application in Properties before updating."; return; }
            if(selected.Any(property=>property.PropertyId.Length==0 || !property.PropertyId.All(char.IsAsciiDigit)))
            { StatusText.Text="Enter a numeric GA4 property ID for each selected application in Properties."; return; }
            refreshCancellation=new CancellationTokenSource();
            var cancellationToken=refreshCancellation.Token;
            UpdateButton.IsEnabled=false; UpdateLabel.Text="Getting data…"; CancelButton.IsEnabled=true;
            ConnectionText.Text="Updating…";
            StatusText.Text=realtimeOnly?"Refreshing the last 30 minutes…":"Retrieving your GA4 reports…";
            refreshNotices.Clear();
            await App.Authentication.GetAccessTokenAsync(cancellationToken);
            if(realtimeOnly && reports.Count>0)
            {
                foreach(var report in reports)
                {
                    try { await ga4.RefreshRealtimeAsync(report,cancellationToken); }
                    catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested) { throw; }
                    catch(GoogleAuthorizationRequiredException) { throw; }
                    catch(Exception error) { report.HasRealtime=false; refreshNotices.Add($"{report.Property.Application} / realtime: {error.Message}"); }
                }
            }
            else
            {
                var range=DateRange.Selected(RangeSelector.SelectedIndex,DateOnly.FromDateTime(DateTime.Now));
                using var propertyGate=new SemaphoreSlim(2,2);
                var tasks=selected.Select(async property=>
                {
                    await propertyGate.WaitAsync(cancellationToken);
                    try { return await ga4.FetchAsync(property,range,App.Settings.ReadBool("compare_previous_period"),cancellationToken); }
                    finally { propertyGate.Release(); }
                });
                var retrieved=await Task.WhenAll(tasks);
                cancellationToken.ThrowIfCancellationRequested();
                if(version!=selectionVersion || closing) return;
                reports=retrieved.Select(report=>
                {
                    var previous=reports.FirstOrDefault(old=>old.Property.Key==report.Property.Key);
                    if(!report.HasSummary && previous!=null)
                    { refreshNotices.AddRange(report.Notices); refreshNotices.Add($"{report.Property.Application}: retained the last successful report."); return previous; }
                    return report;
                }).ToList();
                lastHistorical=reports.Where(report=>report.Refreshed!=null).Select(report=>report.Refreshed!.Value).DefaultIfEmpty(DateTimeOffset.MinValue).Min();
            }
            if(version!=selectionVersion || closing) return;
            lastRealtime=DateTimeOffset.Now;
            PresentReports();
            if(GeographyGrid.SelectedItem is GeographyRow location) await LoadLocationActivityAsync(location,false);
            cancellationToken.ThrowIfCancellationRequested();
            var notices=AllNotices();
            ConnectionText.Text=notices.Count>0?"Connected · check data status":"Connected to Google";
            StatusText.Text=notices.Count>0?$"Reports loaded with {notices.Count} data notice(s). Open Data status for details.":$"Updated {selected.Count} application(s). GA4 data can be delayed; analytics remain in memory.";
        }
        catch(OperationCanceledException)
        {
            if(!closing && version==selectionVersion) { ConnectionText.Text="Update cancelled"; StatusText.Text="Update cancelled. Previously loaded reports have been retained."; }
        }
        catch(GoogleAuthorizationRequiredException error)
        {
            if(!closing && version==selectionVersion) { ConnectionText.Text="Google connection needed"; StatusText.Text=error.Message; }
        }
        catch(Exception error)
        {
            if(!closing && version==selectionVersion) { ConnectionText.Text="Unable to update"; StatusText.Text=error.Message; refreshNotices.Add(error.Message); }
        }
        finally
        {
            refreshCancellation?.Dispose(); refreshCancellation=null;
            if(!closing) { UpdateButton.IsEnabled=true; UpdateLabel.Text="Update"; CancelButton.IsEnabled=false; }
            refreshGate.Release();
        }
    }

    private void PresentReports()
    {
        var allSummary=reports.Count>0 && reports.All(report=>report.HasSummary);
        var allDownloads=reports.Count>0 && reports.All(report=>report.HasDownloads);
        var allRealtime=reports.Count>0 && reports.All(report=>report.HasRealtime);
        TodayValue.Text=allSummary && reports.All(report=>report.HasTrend)?reports.Sum(report=>report.TodayUsers).ToString("N0"):"—";
        UsersValue.Text=allSummary?reports.Sum(report=>report.Summary.Users).ToString("N0"):"—";
        SessionsValue.Text=allSummary?reports.Sum(report=>report.Summary.Sessions).ToString("N0"):"—";
        ViewsValue.Text=allSummary?reports.Sum(report=>report.Summary.Views).ToString("N0"):"—";
        DownloadsValue.Text=allDownloads?reports.Sum(report=>report.DownloadClicks).ToString("N0"):"—";
        RealtimeValue.Text=allRealtime?reports.Sum(report=>report.RealtimeUsers).ToString("N0"):"—";
        TodayNote.Text=reports.Count>1?"Across applications":"Property local date";
        UsersNote.Text=Comparison(report=>report.Summary.Users,report=>report.Previous!.Users,reports.Count>1?"Sum across applications":"Active users");
        SessionsNote.Text=Comparison(report=>report.Summary.Sessions,report=>report.Previous!.Sessions,"Selected period");
        ViewsNote.Text=Comparison(report=>report.Summary.Views,report=>report.Previous!.Views,"Selected period");
        RealtimeNote.Text=allRealtime?$"{reports.Sum(report=>report.RealtimeViews):N0} views in this window":"GA4 realtime window";
        RefreshText.Text=lastHistorical==DateTimeOffset.MinValue?"No historical report loaded":$"Reports {lastHistorical:t}"+(lastRealtime!=DateTimeOffset.MinValue?$" · Live {lastRealtime:t}":"");
        TrendTitle.Text=TrendCaption();
        UsersChart.SetPoints(reports.SelectMany(report=>report.Trend).GroupBy(point=>point.Date).Select(group=>new TrendPoint(group.Key,group.Sum(point=>point.Users),group.Sum(point=>point.Views))));
        PopulateLocations(); PopulateActivity();
    }
    private string TrendCaption() => RangeSelector.SelectedIndex==0?"Users today":"Users over the "+DateRange.Names[Math.Clamp(RangeSelector.SelectedIndex,0,4)].ToLowerInvariant();
    private string Comparison(Func<PropertyReport,double> current,Func<PropertyReport,double> previous,string fallback)
    {
        if(reports.Count==0 || reports.Any(report=>report.Previous==null)) return fallback;
        var value=reports.Sum(current); var baseline=reports.Sum(previous);
        return baseline==0?(value>0?"New vs prior":"No change vs prior"):$"{(value-baseline)/baseline:+0.0%;-0.0%;0.0%} vs prior";
    }
    private void PopulateLocations()
    {
        if(GeographyGrid==null) return;
        var rows=reports.SelectMany(report=>report.Geography).Where(row=>LocationFilter.SelectedIndex switch { 1=>row.Country=="United States",2=>row.Country!="United States",_=>true }).OrderByDescending(row=>row.Users).ThenBy(row=>row.Application).ToList();
        populatingLocations=true;
        try
        {
            GeographyGrid.ItemsSource=rows;
            RestoreGridSort(GeographyGrid);
            if(activityLocation is { } location)
                GeographyGrid.SelectedItem=rows.FirstOrDefault(row=>row.Application==location.Application && row.Country==location.Country && row.Region==location.Region && row.City==location.City);
        }
        finally { populatingLocations=false; }
        if(activityLocation!=null && GeographyGrid.SelectedItem==null) ClearLocationClick(this,new RoutedEventArgs());
        LocationCaption.Text=$"{rows.Count:N0} locations · users and sessions by application";
    }
    private void PopulateActivity()
    {
        if(ActivityGrid==null || InsightsGrid==null || RealtimeGrid==null || ReportTabs==null) return;
        var tab=ReportTabs.SelectedIndex;
        ActivityGrid.Visibility=tab==0?Visibility.Visible:Visibility.Collapsed;
        InsightsGrid.Visibility=tab is >=1 and <=3?Visibility.Visible:Visibility.Collapsed;
        RealtimeGrid.Visibility=tab==4?Visibility.Visible:Visibility.Collapsed;
        ActivityFilter.Visibility=tab==0?Visibility.Visible:Visibility.Collapsed;
        LocationActivityContext.Visibility=tab==0 && activityLocation!=null?Visibility.Visible:Visibility.Collapsed;
        var search=SearchBox?.Text.Trim()??"";
        bool Match(string value) => search.Length==0 || value.Contains(search,StringComparison.CurrentCultureIgnoreCase);
        int count;
        if(tab==0)
        {
            var source=activityLocation==null?reports.SelectMany(report=>report.Activity):locationActivity??Enumerable.Empty<ActivityRow>();
            var rows=source.Where(row=>(ActivityFilter.SelectedIndex switch
            { 1=>row.EventName=="page_view",2=>row.IsDownload,3=>row.EventName=="click",4=>row.IsDownload && row.Category=="Software",5=>row.IsDownload && row.Category=="Archive",6=>row.IsDownload && row.Category=="Document / other",7=>row.EventName is not ("page_view" or "file_download" or "click"),_=>true }) && Match(row.Details)).OrderByDescending(row=>row.Count).ThenBy(row=>row.Application).ToList();
            ActivityGrid.ItemsSource=rows; count=rows.Count;
            RestoreGridSort(ActivityGrid);
            ActivityCaption.Text=$"{count:N0} rows · Click an activity row to view its full details. Download counts are link clicks; users can overlap between rows.";
            if(activityLocation is { } location)
            {
                LocationActivityLabel.Text=$"{location.Application} · {location.City}, {location.Region}, {location.Country}";
                ActivityCaption.Text=$"{count:N0} rows · Activity for the selected location, not individual visits. "+locationActivityMessage;
                if(ActivityGrid.Items.Count>0)
                {
                    ActivityGrid.SelectedIndex=0;
                    ActivityGrid.ScrollIntoView(ActivityGrid.SelectedItem);
                }
            }
        }
        else if(tab==4)
        {
            var rows=reports.SelectMany(report=>report.Realtime).Where(row=>Match($"{row.Application} {row.Country} {row.City}")).OrderBy(row=>row.MinutesAgo).ThenByDescending(row=>row.Users).ToList();
            RealtimeGrid.ItemsSource=rows; count=rows.Count;
            RestoreGridSort(RealtimeGrid);
            ActivityCaption.Text=$"{count:N0} rows · rolling 30-minute window. Minutes ago is approximate; users overlap between rows.";
        }
        else
        {
            var rows=reports.SelectMany(report=>tab switch { 1=>report.Sources,2=>report.Devices,_=>report.Languages }).Where(row=>Match($"{row.Application} {row.Dimension} {row.Detail}")).OrderByDescending(row=>row.Sessions).ToList();
            InsightDimension.Header=tab switch { 1=>"Source / medium",2=>"Device / browser",_=>"Language" };
            InsightDetail.Header=tab switch { 1=>"Campaign",2=>"Operating system",_=>"Description" };
            InsightsGrid.ItemsSource=rows; count=rows.Count;
            RestoreGridSort(InsightsGrid);
            ActivityCaption.Text=$"{count:N0} rows · Click a column header to sort. Language reflects the browser setting; it does not identify a selected website translation.";
        }
        DetailsButton.IsEnabled=tab==0 && ActivityGrid.SelectedItem is ActivityRow;
    }
    private void GridSorting(object sender,DataGridSortingEventArgs e)
    {
        e.Handled=true;
        var grid=(DataGrid)sender;
        var direction=e.Column.SortDirection==ListSortDirection.Ascending?ListSortDirection.Descending:ListSortDirection.Ascending;
        var key=grid==InsightsGrid?$"v2_sort_{grid.Name}_{ReportTabs.SelectedIndex}":$"v2_sort_{grid.Name}";
        App.Settings.Write(key,$"{e.Column.SortMemberPath}|{direction}");
        RestoreGridSort(grid);
    }
    private void RestoreGridSort(DataGrid grid)
    {
        var key=grid==InsightsGrid?$"v2_sort_{grid.Name}_{ReportTabs.SelectedIndex}":$"v2_sort_{grid.Name}";
        var saved=App.Settings.Read(key).Split('|');
        var column=grid.Columns.FirstOrDefault(candidate=>candidate.SortMemberPath==saved[0]);
        var direction=ListSortDirection.Descending;
        if(column==null || saved.Length!=2 || !Enum.TryParse(saved[1],out direction) || !Enum.IsDefined(direction))
        {
            var member=grid==GeographyGrid?"Users":grid==ActivityGrid?"Count":grid==RealtimeGrid?"MinutesAgo":"Sessions";
            column=grid.Columns.First(candidate=>candidate.SortMemberPath==member);
            direction=grid==RealtimeGrid?ListSortDirection.Ascending:ListSortDirection.Descending;
        }
        foreach(var candidate in grid.Columns) candidate.SortDirection=candidate==column?direction:null;
        if(grid.ItemsSource==null) return;
        var view=CollectionViewSource.GetDefaultView(grid.ItemsSource);
        using(view.DeferRefresh())
        {
            view.SortDescriptions.Clear();
            view.SortDescriptions.Add(new SortDescription(column.SortMemberPath,direction));
            if(grid==RealtimeGrid && column.SortMemberPath=="MinutesAgo") view.SortDescriptions.Add(new SortDescription("Users",ListSortDirection.Descending));
            if(column.SortMemberPath!="Application") view.SortDescriptions.Add(new SortDescription("Application",ListSortDirection.Ascending));
        }
    }
    private void LocationFilterChanged(object sender,SelectionChangedEventArgs e) { if(initialized) PopulateLocations(); }
    private void ActivityFilterChanged(object sender,SelectionChangedEventArgs e) { if(initialized) PopulateActivity(); }
    private void ReportTabChanged(object sender,SelectionChangedEventArgs e) { if(initialized && e.Source==ReportTabs) PopulateActivity(); }
    private void SearchChanged(object sender,TextChangedEventArgs e) { if(initialized) PopulateActivity(); }
    private void ActivitySelected(object sender,SelectionChangedEventArgs e)
    {
        DetailsButton.IsEnabled=ActivityGrid.SelectedItem is ActivityRow && ReportTabs.SelectedIndex==0;
    }
    private void DetailsClick(object sender,RoutedEventArgs e)
    { if(ActivityGrid.SelectedItem is ActivityRow row) new ReportWindow("Activity details",row.Details) { Owner=this }.ShowDialog(); }
    private void ActivityRowClick(object sender,System.Windows.Input.MouseButtonEventArgs e)
    {
        if(e.ChangedButton!=System.Windows.Input.MouseButton.Left || OwnedWindows.Count>0) return;
        if(ItemsControl.ContainerFromElement(ActivityGrid,e.OriginalSource as DependencyObject) is DataGridRow container && container.Item is ActivityRow row)
        {
            ActivityGrid.SelectedItem=row;
            Dispatcher.BeginInvoke(()=>{if(!closing && OwnedWindows.Count==0) new ReportWindow("Activity details",row.Details) { Owner=this }.ShowDialog();});
        }
    }
    private async void GeographySelected(object sender,SelectionChangedEventArgs e)
    {
        if(populatingLocations) return;
        LocationFootnote.Text=GeographyGrid.SelectedItem is GeographyRow row?$"{row.Application} · {row.City}, {row.Region}, {row.Country} · engagement {row.Engagement:P1} · Click this location again to show all activity.":"Select a location to show its activity below; click it again to show all locations.";
        if(initialized && GeographyGrid.SelectedItem is GeographyRow location) await LoadLocationActivityAsync(location,true);
        else if(initialized && activityLocation!=null) ClearLocationClick(this,new RoutedEventArgs());
    }
    private void LocationRowClick(object sender,System.Windows.Input.MouseButtonEventArgs e)
    {
        if(ItemsControl.ContainerFromElement(GeographyGrid,e.OriginalSource as DependencyObject) is DataGridRow row && row.Item==GeographyGrid.SelectedItem)
        {
            ClearLocationClick(sender,e);
            e.Handled=true;
        }
    }
    private async Task LoadLocationActivityAsync(GeographyRow location,bool showActivity)
    {
        var report=reports.FirstOrDefault(candidate=>candidate.Geography.Contains(location));
        if(report==null) return;
        locationCancellation?.Cancel();
        using var cancellation=new CancellationTokenSource();
        locationCancellation=cancellation;
        activityLocation=location; locationActivity=null; locationActivityMessage="Loading activity for this location…";
        if(showActivity) ReportTabs.SelectedIndex=0;
        PopulateActivity();
        try
        {
            var range=DateRange.Selected(RangeSelector.SelectedIndex,GA4Client.PropertyToday(report.TimeZone));
            var notices=new List<string>();
            var rows=await ga4.FetchLocationActivityAsync(report.Property,range,location,notices,cancellation.Token);
            if(cancellation.IsCancellationRequested || closing) return;
            locationActivity=rows;
            locationActivityMessage=(rows.Count==0?"No activity was returned for this location. ":"Click a row for full details. ")+string.Join(" ",notices);
        }
        catch(OperationCanceledException) when(cancellation.IsCancellationRequested)
        {
            if(locationCancellation!=cancellation || closing || activityLocation!=location) return;
            locationActivity=[]; locationActivityMessage="Location activity update cancelled. Select a location to try again.";
        }
        catch(GoogleAuthorizationRequiredException error)
        {
            if(cancellation.IsCancellationRequested || closing) return;
            locationActivity=[]; locationActivityMessage=error.Message;
            ConnectionText.Text="Google connection needed"; StatusText.Text=error.Message;
            if(!showActivity) { PopulateActivity(); throw; }
        }
        catch(Exception error)
        {
            if(cancellation.IsCancellationRequested || closing) return;
            locationActivity=[]; locationActivityMessage="Unable to load location activity: "+error.Message;
        }
        finally { if(locationCancellation==cancellation) locationCancellation=null; }
        if(!closing) PopulateActivity();
    }
    private void ClearLocationClick(object sender,RoutedEventArgs e)
    {
        locationCancellation?.Cancel();
        activityLocation=null; locationActivity=null; locationActivityMessage="";
        GeographyGrid.SelectedItem=null;
        PopulateActivity();
    }
    private void AutoUpdateChanged(object sender,RoutedEventArgs e)
    {
        if(!initialized) return;
        App.Settings.Write("auto_update_enabled",AutoUpdate.IsChecked==true?"1":"0"); ConfigureTimer();
    }
    private void ConfigureTimer()
    {
        timer.Stop(); timer.Tick-=TimerTick;
        timer.Interval=TimeSpan.FromSeconds(Math.Clamp(App.Settings.ReadInt("auto_update_seconds",60),30,3600));
        timer.Tick+=TimerTick; timer.IsEnabled=AutoUpdate.IsChecked==true && !skipStartup;
        AutoUpdate.Content=$"Auto-update · {timer.Interval.TotalSeconds:N0}s";
        AutoUpdate.ToolTip="Realtime follows this interval. Historical reports refresh at least every five minutes, or when you click Update.";
    }
    private async void TimerTick(object? sender,EventArgs e)
    {
        if(!initialized || closing || refreshGate.CurrentCount==0 || !App.Authentication.CanRefreshAutomatically || OwnedWindows.Count>0) return;
        await RefreshAsync(reports.Count>0 && DateTimeOffset.Now-lastHistorical<TimeSpan.FromSeconds(Math.Max(300,timer.Interval.TotalSeconds)));
    }
    private async void SettingsClick(object sender,RoutedEventArgs e)
    {
        if(refreshGate.CurrentCount==0) { StatusText.Text="Cancel or finish the current update before opening Settings."; return; }
        var previousKey=(WebsiteSelector.SelectedItem as WebsiteChoice)?.Key??0;
        var previousRange=RangeSelector.SelectedIndex;
        var previousComparison=App.Settings.ReadBool("compare_previous_period");
        var wasConnected=App.Authentication.IsConnected;
        var dialog=new SettingsWindow { Owner=this };
        if(dialog.ShowDialog()==true)
        {
            initialized=false; ReloadProperties(); RangeSelector.SelectedIndex=Math.Clamp(App.Settings.ReadInt("default_date_range_index",2),0,4);
            AutoUpdate.IsChecked=App.Settings.ReadBool("auto_update_enabled"); initialized=true; ConfigureTimer();
            var reportSettingsChanged=previousKey!=((WebsiteSelector.SelectedItem as WebsiteChoice)?.Key??0) || previousRange!=RangeSelector.SelectedIndex || previousComparison!=App.Settings.ReadBool("compare_previous_period") || wasConnected!=App.Authentication.IsConnected;
            if(reportSettingsChanged)
            {
                reports=[]; PresentReports();
                if(App.Authentication.IsConnected || App.Authentication.HasSavedAuthorization) await RefreshAsync();
            }
            else {PresentReports();StatusText.Text="Settings and appearance saved. Loaded reports retained.";}
        }
    }
    private async void PropertiesClick(object sender,RoutedEventArgs e)
    {
        if(refreshGate.CurrentCount==0) { StatusText.Text="Cancel or finish the current update before editing properties."; return; }
        if(new PropertiesWindow { Owner=this }.ShowDialog()==true)
        {
            initialized=false; ReloadProperties(); initialized=true; reports=[]; lastHistorical=DateTimeOffset.MinValue; PresentReports();
            if(App.Authentication.IsConnected) await RefreshAsync();
        }
    }
    private void HelpClick(object sender,RoutedEventArgs e)
    {
        var path=Path.Combine(AppContext.BaseDirectory,"help","index.html");
        if(!File.Exists(path)) path=Path.Combine(App.Settings.Root,"help","index.html");
        if(!File.Exists(path))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(path)!,"assets"));
            foreach(var (resource,target) in new[]{("WebsiteAnalytics.help.index.html",path),("WebsiteAnalytics.help.assets.translation-selector.js",Path.Combine(Path.GetDirectoryName(path)!,"assets","translation-selector.js")),("WebsiteAnalytics.help.ThirdPartyNotices.txt",Path.Combine(Path.GetDirectoryName(path)!,"ThirdPartyNotices.txt"))})
            {
                using var source=typeof(App).Assembly.GetManifestResourceStream(resource)!;
                using var destination=File.Create(target); source.CopyTo(destination);
            }
        }
        Process.Start(new ProcessStartInfo(path) { UseShellExecute=true });
    }
    private List<string> AllNotices() => reports.SelectMany(report=>report.Notices).Concat(refreshNotices).Distinct().ToList();
    private void DataStatusClick(object sender,RoutedEventArgs e)
    {
        var lines=new List<string> { App.Settings.ImportDescription,"Settings: "+App.Settings.DatabasePath,"Analytics results are held in memory only.","" };
        lines.AddRange(reports.Select(report=>$"{report.Property.Application} · timezone: {report.TimeZone}\nHistorical report: {(report.Refreshed?.ToString("g")??"Unavailable")}"));
        lines.Add("\n"+(AllNotices().Count==0?"No request limitations reported.":string.Join("\n\n",AllNotices())));
        new ReportWindow("Data status",string.Join("\n\n",lines)) { Owner=this }.ShowDialog();
    }
    private void ExpandClick(object sender,RoutedEventArgs e)
    {
        var grid=ReportTabs.SelectedIndex==0?ActivityGrid:ReportTabs.SelectedIndex==4?RealtimeGrid:InsightsGrid;
        new ReportWindow(((TabItem)ReportTabs.SelectedItem).Header.ToString()!,grid) { Owner=this }.ShowDialog();
    }
    private void RestoreGridWidths()
    {
        var legacyActivity=new[]{"","colContentAction","colContentTitle","","colContentViews","colContentUsers","colContentPath",""};
        // The location layout now reserves space for country, region and city. Keep legacy widths
        // in the database, but do not reapply the old narrow layout to this revised grid.
        foreach(var entry in new[]{(ActivityGrid,legacyActivity)})
            for(var index=0;index<entry.Item1.Columns.Count;index++)
            {
                var width=App.Settings.ReadInt($"v2_grid_{entry.Item1.Name}_{index}",-1);
                if(width<36 && entry.Item2[index].Length>0) width=App.Settings.ReadInt("grid_column_width_"+entry.Item2[index],-1);
                if(width>=36) entry.Item1.Columns[index].Width=Math.Clamp(width,Math.Max(60,entry.Item1.Columns[index].MinWidth),700);
            }
        // Let Destination fill the remaining viewport instead of leaving an empty trailing column.
        ActivityGrid.Columns[^1].Width=new DataGridLength(1.2,DataGridLengthUnitType.Star);
    }
    private void WindowClosing(object? sender,CancelEventArgs e)
    {
        closing=true; timer.Stop(); refreshCancellation?.Cancel(); locationCancellation?.Cancel();
        if(!initialized) return;
        SaveSelections();
        foreach(var grid in new[]{GeographyGrid,ActivityGrid})
            for(var index=0;index<grid.Columns.Count;index++) App.Settings.Write($"v2_grid_{grid.Name}_{index}",Math.Round(grid.Columns[index].ActualWidth).ToString(CultureInfo.InvariantCulture));
    }
}
