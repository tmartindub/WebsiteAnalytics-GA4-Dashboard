using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.Json;
using CSharpTranslationComponent.Core;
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
    private HelpServer? helpServer;
    private readonly bool skipStartup;
    private readonly GA4Client ga4;
    private readonly DispatcherTimer timer=new();
    private readonly SemaphoreSlim refreshGate=new(1,1);
    private CancellationTokenSource? refreshCancellation;
    private List<WebsiteProperty> properties=[];
    private List<PropertyReport> reports=[];
    private readonly List<string> refreshNotices=[];
    private readonly Dictionary<DataGrid,DataGridLength[]> defaultColumnWidths=new();
    private int insightLayoutTab=1;
    private bool initialized;
    private bool closing;
    private bool populatingLocations;
    private GeographyRow? activityLocation;
    private List<ActivityRow>? locationActivity;
    private string locationActivityMessage="";
    private string? locationActivityKey;
    private string locationActivityTechnicalDetails="";
    private CancellationTokenSource? locationCancellation;
    private int selectionVersion;
    private DateTimeOffset lastHistorical=DateTimeOffset.MinValue;
    private DateTimeOffset lastRealtime=DateTimeOffset.MinValue;
    private string? statusTemplate;
    private object?[] statusArguments=[];

    public MainWindow(bool skipStartupAuthentication=false, System.Net.Http.HttpClient? http=null)
    {
        skipStartup=skipStartupAuthentication;
        ga4=new GA4Client(App.Authentication,http);
        InitializeComponent();
        App.Translations.LanguageChanging+=LanguageChanging;
        App.Translations.LanguageChanged+=LanguageChanged;
        Closed+=(_,_)=>
        {
            App.Translations.LanguageChanging-=LanguageChanging;
            App.Translations.LanguageChanged-=LanguageChanged;
            helpServer?.Dispose();
        };
    }

    private async void WindowLoaded(object sender,RoutedEventArgs e)
    {
        // Period choices remain in XAML so localization cannot reset selection.
        RangeSelector.SelectedIndex=Math.Clamp(App.Settings.ReadInt("default_date_range_index",2),0,4);
        ReloadProperties();
        LocationFilter.SelectedIndex=0; ActivityFilter.SelectedIndex=0; ReportTabs.SelectedIndex=0;
        AutoUpdate.IsChecked=App.Settings.ReadBool("auto_update_enabled");
        foreach(var grid in LayoutGrids()) defaultColumnWidths[grid]=grid.Columns.Select(column=>column.Width).ToArray();
        if(App.Settings.Read("v21_columns_migrated")!="1")
        {
            RestoreGridWidths();
            SaveColumnLayout(ActivityGrid,App.Translations.ActiveLanguage);
            App.Settings.Write("v21_columns_migrated","1");
        }
        RestoreColumnLayouts();
        RestoreGridSort(GeographyGrid); RestoreGridSort(ActivityGrid);
        initialized=true;
        ConfigureTimer();
        StatusText.SetBinding(TextBlock.TextProperty,new Binding("[App.Tagline]") { Source=App.Translations });
        ConnectionText.SetBinding(TextBlock.TextProperty,new Binding(App.Authentication.HasSavedAuthorization?"[Status.SavedAuth]":"[Status.Setup]") { Source=App.Translations });
        TrendTitle.Text=TrendCaption();
        BuildLabel.Text=App.Translations.Format("App.Build",App.BuildNumber);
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
            if(selected.Count==0) { StatusText.SetBinding(TextBlock.TextProperty,new Binding("[Status.EnableApp]") { Source=App.Translations }); return; }
            if(selected.Any(property=>property.PropertyId.Length==0 || !property.PropertyId.All(char.IsAsciiDigit)))
            { StatusText.SetBinding(TextBlock.TextProperty,new Binding("[Status.NumericId]") { Source=App.Translations }); return; }
            refreshCancellation=new CancellationTokenSource();
            statusTemplate=null;
            var cancellationToken=refreshCancellation.Token;
            UpdateButton.IsEnabled=false; UpdateLabel.SetBinding(TextBlock.TextProperty,new Binding("[Status.Getting]") { Source=App.Translations }); CancelButton.IsEnabled=true;
            ConnectionText.SetBinding(TextBlock.TextProperty,new Binding("[Status.Updating]") { Source=App.Translations });
            StatusText.SetBinding(TextBlock.TextProperty,new Binding(realtimeOnly?"[Status.RefreshLive]":"[Status.Retrieve]") { Source=App.Translations });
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
            ConnectionText.SetBinding(TextBlock.TextProperty,new Binding(notices.Count>0?"[Status.Notices]":"[Status.Connected]") { Source=App.Translations });
            statusTemplate=notices.Count>0?"Status.NoticeCount":"Status.Updated";
            statusArguments=[notices.Count>0?notices.Count:selected.Count];
            StatusText.Text=App.Translations.Format(statusTemplate,statusArguments);
        }
        catch(OperationCanceledException)
        {
            if(!closing && version==selectionVersion) { ConnectionText.SetBinding(TextBlock.TextProperty,new Binding("[Status.Cancelled]") { Source=App.Translations }); StatusText.SetBinding(TextBlock.TextProperty,new Binding("[Status.CancelledHint]") { Source=App.Translations }); }
        }
        catch(GoogleAuthorizationRequiredException error)
        {
            if(!closing && version==selectionVersion) { ConnectionText.SetBinding(TextBlock.TextProperty,new Binding("[Status.ConnectionNeeded]") { Source=App.Translations }); StatusText.Text=error.Message; }
        }
        catch(Exception error)
        {
            if(!closing && version==selectionVersion) { ConnectionText.SetBinding(TextBlock.TextProperty,new Binding("[Status.Failed]") { Source=App.Translations }); StatusText.Text=error.Message; refreshNotices.Add(error.Message); }
        }
        finally
        {
            refreshCancellation?.Dispose(); refreshCancellation=null;
            if(!closing) { UpdateButton.IsEnabled=true; UpdateLabel.SetBinding(TextBlock.TextProperty,new Binding("[Action.Update]") { Source=App.Translations }); CancelButton.IsEnabled=false; }
            refreshGate.Release();
        }
    }

    private void PresentReports()
    {
        PresentSummary();
        PopulateLocations(); PopulateActivity();
    }
    private void PresentSummary()
    {
        var allSummary=reports.Count>0 && reports.All(report=>report.HasSummary);
        var allDownloads=reports.Count>0 && reports.All(report=>report.HasDownloads);
        var allRealtime=reports.Count>0 && reports.All(report=>report.HasRealtime);
        TodayValue.Text=allSummary && reports.All(report=>report.HasTrend)?reports.Sum(report=>report.TodayUsers).ToString("N0",CultureInfo.GetCultureInfo(App.Translations.ActiveLanguage)):"—";
        UsersValue.Text=allSummary?reports.Sum(report=>report.Summary.Users).ToString("N0",CultureInfo.GetCultureInfo(App.Translations.ActiveLanguage)):"—";
        SessionsValue.Text=allSummary?reports.Sum(report=>report.Summary.Sessions).ToString("N0",CultureInfo.GetCultureInfo(App.Translations.ActiveLanguage)):"—";
        ViewsValue.Text=allSummary?reports.Sum(report=>report.Summary.Views).ToString("N0",CultureInfo.GetCultureInfo(App.Translations.ActiveLanguage)):"—";
        DownloadsValue.Text=allDownloads?reports.Sum(report=>report.DownloadClicks).ToString("N0",CultureInfo.GetCultureInfo(App.Translations.ActiveLanguage)):"—";
        RealtimeValue.Text=allRealtime?reports.Sum(report=>report.RealtimeUsers).ToString("N0",CultureInfo.GetCultureInfo(App.Translations.ActiveLanguage)):"—";
        TodayNote.Text=reports.Count>1?App.Translations["Kpi.Across"]:App.Translations["Kpi.LocalDate"];
        UsersNote.Text=Comparison(report=>report.Summary.Users,report=>report.Previous!.Users,reports.Count>1?App.Translations["Kpi.Sum"]:App.Translations["Column.ActiveUsers"]);
        SessionsNote.Text=Comparison(report=>report.Summary.Sessions,report=>report.Previous!.Sessions,App.Translations["Kpi.SelectedPeriod"]);
        ViewsNote.Text=Comparison(report=>report.Summary.Views,report=>report.Previous!.Views,App.Translations["Kpi.SelectedPeriod"]);
        RealtimeNote.Text=allRealtime?App.Translations.Format("Summary.Realtime",reports.Sum(report=>report.RealtimeViews)):App.Translations["Kpi.RealtimeHint"];
        RefreshText.Text=lastHistorical==DateTimeOffset.MinValue?App.Translations["Status.NoHistorical"]:App.Translations.Format("Summary.Refresh",lastHistorical)+(lastRealtime!=DateTimeOffset.MinValue?App.Translations.Format("Summary.Live",lastRealtime):"");
        TrendTitle.Text=TrendCaption();
        UsersChart.SetPoints(reports.SelectMany(report=>report.Trend).GroupBy(point=>point.Date).Select(group=>new TrendPoint(group.Key,group.Sum(point=>point.Users),group.Sum(point=>point.Views))));
    }
    private string TrendCaption() => App.Translations.Format("Chart.Period",App.Translations[new[]{"Period.Today","Period.Week","Period.Month","Period.Quarter","Period.Year"}[Math.Clamp(RangeSelector.SelectedIndex,0,4)]]);
    private string Comparison(Func<PropertyReport,double> current,Func<PropertyReport,double> previous,string fallback)
    {
        if(reports.Count==0 || reports.Any(report=>report.Previous==null)) return fallback;
        var value=reports.Sum(current); var baseline=reports.Sum(previous);
        return baseline==0?(value>0?App.Translations["Compare.New"]:App.Translations["Compare.Same"]):App.Translations.Format("Summary.Compare",(value-baseline)/baseline);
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
        LocationCaption.Text=App.Translations.Format("Caption.Locations",rows.Count);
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
            { 1=>row.EventName=="page_view",2=>row.IsDownload,3=>row.EventName=="click",4=>row.IsDownload && row.Category=="Software",5=>row.IsDownload && row.Category=="Archive",6=>row.IsDownload && row.Category=="Document / other",7=>row.EventName is not ("page_view" or "file_download" or "click"),_=>true }) && Match(row.Details+" "+App.Translations[row.ActionKey])).OrderByDescending(row=>row.Count).ThenBy(row=>row.Application).ToList();
            ActivityGrid.ItemsSource=rows; count=rows.Count;
            RestoreGridSort(ActivityGrid);
            ActivityCaption.Text=App.Translations.Format("Caption.Activity",count);
            if(activityLocation is { } location)
            {
                LocationActivityLabel.Text=$"{location.Application} · {location.City}, {location.Region}, {location.Country}";
                ActivityCaption.Text=App.Translations.Format("Caption.LocationActivity",count,locationActivityMessage);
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
            ActivityCaption.Text=App.Translations.Format("Caption.Realtime",count);
        }
        else
        {
            var rows=reports.SelectMany(report=>tab switch { 1=>report.Sources,2=>report.Devices,_=>report.Languages }).Where(row=>Match($"{row.Application} {row.Dimension} {row.Detail}")).OrderByDescending(row=>row.Sessions).ToList();
            BindingOperations.SetBinding(InsightDimension,DataGridColumn.HeaderProperty,new Binding("["+(tab switch { 1=>"Column.Source",2=>"Column.Device",_=>"Column.Language" })+"]") { Source=App.Translations });
            BindingOperations.SetBinding(InsightDetail,DataGridColumn.HeaderProperty,new Binding("["+(tab switch { 1=>"Column.Campaign",2=>"Column.Os",_=>"Column.Description" })+"]") { Source=App.Translations });
            InsightsGrid.ItemsSource=rows; count=rows.Count;
            RestoreGridSort(InsightsGrid);
            ActivityCaption.Text=App.Translations.Format("Caption.Insight",count);
        }
        DetailsButton.IsEnabled=tab==0 && ActivityGrid.SelectedItem is ActivityRow;
    }
    private void LanguageChanging(object? sender,LanguageChangingEventArgs e)
    {
        if(initialized && !closing) SaveColumnLayouts(e.OldLanguage);
    }
    private void LanguageChanged(object? sender,EventArgs e)
    {
        if(!initialized || closing) return;
        BuildLabel.Text=App.Translations.Format("App.Build",App.BuildNumber);
        if(helpServer is not null) helpServer.Language=App.Translations.ActiveLanguage;
        RestoreColumnLayouts();
        PresentSummary();
        AutoUpdate.Content=App.Translations.Format("Update.Interval",timer.Interval.TotalSeconds);
        if(statusTemplate is not null && BindingOperations.GetBinding(StatusText,TextBlock.TextProperty) is null)
            StatusText.Text=App.Translations.Format(statusTemplate,statusArguments);
        LocationCaption.Text=App.Translations.Format("Caption.Locations",GeographyGrid.Items.Count);
        var count=ReportTabs.SelectedIndex==0?ActivityGrid.Items.Count:ReportTabs.SelectedIndex==4?RealtimeGrid.Items.Count:InsightsGrid.Items.Count;
        ActivityCaption.Text=App.Translations.Format(ReportTabs.SelectedIndex==0?"Caption.Activity":ReportTabs.SelectedIndex==4?"Caption.Realtime":"Caption.Insight",count);
        if(activityLocation is { } location)
        {
            if(locationActivityKey is not null) locationActivityMessage=App.Translations[locationActivityKey]+locationActivityTechnicalDetails;
            ActivityCaption.Text=App.Translations.Format("Caption.LocationActivity",count,locationActivityMessage);
            LocationFootnote.Text=App.Translations.Format("Location.Selected",location.Application,location.City,location.Region,location.Country,location.Engagement);
        }
        else LocationFootnote.SetBinding(TextBlock.TextProperty,new Binding("[Location.Footnote]") { Source=App.Translations });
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
    private void ReportTabChanged(object sender,SelectionChangedEventArgs e)
    {
        if(!initialized || e.Source!=ReportTabs) return;
        if(ReportTabs.SelectedIndex is >=1 and <=3 && insightLayoutTab!=ReportTabs.SelectedIndex)
        {
            SaveColumnLayout(InsightsGrid,App.Translations.ActiveLanguage);
            insightLayoutTab=ReportTabs.SelectedIndex;
            RestoreColumnLayout(InsightsGrid);
        }
        PopulateActivity();
    }
    private void SearchChanged(object sender,TextChangedEventArgs e) { if(initialized) PopulateActivity(); }
    private void ActivitySelected(object sender,SelectionChangedEventArgs e)
    {
        DetailsButton.IsEnabled=ActivityGrid.SelectedItem is ActivityRow && ReportTabs.SelectedIndex==0;
    }
    private void DetailsClick(object sender,RoutedEventArgs e)
    { if(ActivityGrid.SelectedItem is ActivityRow row) new ReportWindow(row) { Owner=this }.ShowDialog(); }
    private void ActivityRowClick(object sender,System.Windows.Input.MouseButtonEventArgs e)
    {
        if(e.ChangedButton!=System.Windows.Input.MouseButton.Left || OwnedWindows.Count>0) return;
        if(ItemsControl.ContainerFromElement(ActivityGrid,e.OriginalSource as DependencyObject) is DataGridRow container && container.Item is ActivityRow row)
        {
            ActivityGrid.SelectedItem=row;
            Dispatcher.BeginInvoke(()=>{if(!closing && OwnedWindows.Count==0) new ReportWindow(row) { Owner=this }.ShowDialog();});
        }
    }
    private async void GeographySelected(object sender,SelectionChangedEventArgs e)
    {
        if(populatingLocations) return;
        if(GeographyGrid.SelectedItem is GeographyRow row)
            LocationFootnote.Text=App.Translations.Format("Location.Selected",row.Application,row.City,row.Region,row.Country,row.Engagement);
        else LocationFootnote.SetBinding(TextBlock.TextProperty,new Binding("[Location.Footnote]") { Source=App.Translations });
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
        activityLocation=location; locationActivity=null; locationActivityKey="Location.Loading"; locationActivityTechnicalDetails=""; locationActivityMessage=App.Translations[locationActivityKey];
        if(showActivity) ReportTabs.SelectedIndex=0;
        PopulateActivity();
        try
        {
            var range=DateRange.Selected(RangeSelector.SelectedIndex,GA4Client.PropertyToday(report.TimeZone));
            var notices=new List<string>();
            var rows=await ga4.FetchLocationActivityAsync(report.Property,range,location,notices,cancellation.Token);
            if(cancellation.IsCancellationRequested || closing) return;
            locationActivity=rows;
            locationActivityKey=rows.Count==0?"Location.Empty":"Location.DetailsHint";
            locationActivityTechnicalDetails=string.Join(" ",notices);
            locationActivityMessage=App.Translations[locationActivityKey]+locationActivityTechnicalDetails;
        }
        catch(OperationCanceledException) when(cancellation.IsCancellationRequested)
        {
            if(locationCancellation!=cancellation || closing || activityLocation!=location) return;
            locationActivity=[]; locationActivityKey="Location.Cancelled"; locationActivityTechnicalDetails=""; locationActivityMessage=App.Translations[locationActivityKey];
        }
        catch(GoogleAuthorizationRequiredException error)
        {
            if(cancellation.IsCancellationRequested || closing) return;
            locationActivity=[]; locationActivityKey=null; locationActivityMessage=error.Message;
            ConnectionText.SetBinding(TextBlock.TextProperty,new Binding("[Status.ConnectionNeeded]") { Source=App.Translations }); StatusText.Text=error.Message;
            if(!showActivity) { PopulateActivity(); throw; }
        }
        catch(Exception error)
        {
            if(cancellation.IsCancellationRequested || closing) return;
            locationActivity=[]; locationActivityKey="Location.LoadFailed"; locationActivityTechnicalDetails=error.Message; locationActivityMessage=App.Translations[locationActivityKey]+locationActivityTechnicalDetails;
        }
        finally { if(locationCancellation==cancellation) locationCancellation=null; }
        if(!closing) PopulateActivity();
    }
    private void ClearLocationClick(object sender,RoutedEventArgs e)
    {
        locationCancellation?.Cancel();
        activityLocation=null; locationActivity=null; locationActivityMessage=""; locationActivityKey=null; locationActivityTechnicalDetails="";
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
        AutoUpdate.Content=App.Translations.Format("Update.Interval",timer.Interval.TotalSeconds);
        AutoUpdate.ToolTip="Realtime follows this interval. Historical reports refresh at least every five minutes, or when you click Update.";
    }
    private async void TimerTick(object? sender,EventArgs e)
    {
        if(!initialized || closing || refreshGate.CurrentCount==0 || !App.Authentication.CanRefreshAutomatically || OwnedWindows.Count>0) return;
        await RefreshAsync(reports.Count>0 && DateTimeOffset.Now-lastHistorical<TimeSpan.FromSeconds(Math.Max(300,timer.Interval.TotalSeconds)));
    }
    private async void SettingsClick(object sender,RoutedEventArgs e)
    {
        if(refreshGate.CurrentCount==0) { StatusText.SetBinding(TextBlock.TextProperty,new Binding("[Status.WaitSettings]") { Source=App.Translations }); return; }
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
            else {PresentReports();StatusText.SetBinding(TextBlock.TextProperty,new Binding("[Status.SettingsSaved]") { Source=App.Translations });}
        }
    }
    private async void PropertiesClick(object sender,RoutedEventArgs e)
    {
        if(refreshGate.CurrentCount==0) { StatusText.SetBinding(TextBlock.TextProperty,new Binding("[Status.WaitProperties]") { Source=App.Translations }); return; }
        if(new PropertiesWindow { Owner=this }.ShowDialog()==true)
        {
            initialized=false; ReloadProperties(); initialized=true; reports=[]; lastHistorical=DateTimeOffset.MinValue; PresentReports();
            if(App.Authentication.IsConnected) await RefreshAsync();
        }
    }
    private void HelpClick(object sender,RoutedEventArgs e)
    {
        helpServer??=new HelpServer(App.Translations.ActiveLanguage);
        Process.Start(new ProcessStartInfo(helpServer.Url) { UseShellExecute=true });
    }

    private List<string> AllNotices() => reports.SelectMany(report=>report.Notices).Concat(refreshNotices).Distinct().ToList();
    private void DataStatusClick(object sender,RoutedEventArgs e)
    {
        var lines=new List<string> { App.Settings.ImportDescription,"Settings: "+App.Settings.DatabasePath,"Analytics results are held in memory only.","" };
        lines.AddRange(reports.Select(report=>$"{report.Property.Application} · timezone: {report.TimeZone}\nHistorical report: {(report.Refreshed?.ToString("g")??"Unavailable")}"));
        lines.Add("\n"+(AllNotices().Count==0?"No request limitations reported.":string.Join("\n\n",AllNotices())));
        new ReportWindow("Action.DataStatus",string.Join("\n\n",lines)) { Owner=this }.ShowDialog();
    }
    private void ExpandClick(object sender,RoutedEventArgs e)
    {
        var grid=ReportTabs.SelectedIndex==0?ActivityGrid:ReportTabs.SelectedIndex==4?RealtimeGrid:InsightsGrid;
        new ReportWindow(new[]{"Tab.Activity","Tab.Sources","Tab.Devices","Tab.Languages","Tab.Realtime"}[ReportTabs.SelectedIndex],grid) { Owner=this }.ShowDialog();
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
    private DataGrid[] LayoutGrids() => [GeographyGrid,ActivityGrid,InsightsGrid,RealtimeGrid];
    private string ColumnLayoutKey(DataGrid grid,string language) => $"v21_columns_{language}_{grid.Name}"+(grid==InsightsGrid?$"_{insightLayoutTab}":"");
    private sealed record ColumnLayout(string Id,int Order,double Width,DataGridLengthUnitType Unit);
    private void SaveColumnLayout(DataGrid grid,string language)
    {
        var columns=grid.Columns.Select(column=>new ColumnLayout(column.SortMemberPath,column.DisplayIndex,column.Width.Value,column.Width.UnitType));
        App.Settings.Write(ColumnLayoutKey(grid,language),JsonSerializer.Serialize(columns));
    }
    private void SaveColumnLayouts(string language)
    {
        foreach(var grid in LayoutGrids()) SaveColumnLayout(grid,language);
    }
    private void RestoreColumnLayouts()
    {
        foreach(var grid in LayoutGrids()) RestoreColumnLayout(grid);
    }
    private void RestoreColumnLayout(DataGrid grid)
    {
        ColumnLayout[] saved=[];
        try { saved=JsonSerializer.Deserialize<ColumnLayout[]>(App.Settings.Read(ColumnLayoutKey(grid,App.Translations.ActiveLanguage),"[]"))??[]; }
        catch(JsonException) { } // A damaged preference must not prevent the dashboard opening.
        for(int index=0;index<grid.Columns.Count;index++)
        {
            var column=grid.Columns[index];
            column.DisplayIndex=index;
            column.Width=defaultColumnWidths[grid][index];
        }
        var valid=saved.Where(entry=>entry is not null && entry.Order>=0 && entry.Order<grid.Columns.Count
            && double.IsFinite(entry.Width) && entry.Width>=0 && Enum.IsDefined(entry.Unit))
            .DistinctBy(entry=>entry.Id).OrderBy(entry=>entry.Order).ToArray();
        foreach(var entry in valid)
        {
            var column=grid.Columns.FirstOrDefault(candidate=>candidate.SortMemberPath==entry.Id);
            if(column is null) continue;
            column.DisplayIndex=entry.Order;
            column.Width=entry.Unit==DataGridLengthUnitType.Pixel
                ?new DataGridLength(Math.Clamp(entry.Width,column.MinWidth,column.MaxWidth))
                :entry.Unit==DataGridLengthUnitType.Star
                    ?new DataGridLength(Math.Clamp(entry.Width,.01,100),entry.Unit)
                    :new DataGridLength(1,entry.Unit);
        }
    }
    private void WindowClosing(object? sender,CancelEventArgs e)
    {
        closing=true; timer.Stop(); refreshCancellation?.Cancel(); locationCancellation?.Cancel();
        if(!initialized) return;
        SaveSelections();
        SaveColumnLayouts(App.Translations.ActiveLanguage);
    }
}
