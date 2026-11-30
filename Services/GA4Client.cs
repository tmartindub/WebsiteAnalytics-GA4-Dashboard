using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using WebsiteAnalytics.Models;

namespace WebsiteAnalytics.Services;

public sealed class GA4Client(GoogleAuthentication authentication, HttpClient? client = null) : IDisposable
{
    private readonly HttpClient http = client ?? new HttpClient { Timeout=TimeSpan.FromSeconds(45) };
    public sealed record ReportRow(string[] Dimensions, double[] Metrics);
    public sealed record ReportData(List<ReportRow> Rows, string TimeZone);

    public static Dictionary<string,object> BuildRequest(DateRange range,string[] dimensions,string[] metrics,string? eventName=null,int offset=0,bool realtime=false,GeographyRow? location=null)
    {
        var request=new Dictionary<string,object> { ["metrics"]=metrics.Select(name=>new { name }).ToArray(), ["limit"]=10000, ["returnPropertyQuota"]=true };
        if (dimensions.Length>0) request["dimensions"]=dimensions.Select(name=>new { name }).ToArray();
        if (dimensions.Length>0) request["orderBys"]=dimensions.Select(name=>new { dimension=new { dimensionName=name },desc=false }).ToArray();
        if (!realtime) { request["dateRanges"]=new[]{new { startDate=range.Start,endDate=range.End }}; request["offset"]=offset; }
        if (eventName!=null) request["dimensionFilter"]=new { filter=new { fieldName="eventName",stringFilter=new { matchType="EXACT",value=eventName,caseSensitive=true } } };
        if(location!=null)
        {
            var filters=new List<object>();
            if(request.TryGetValue("dimensionFilter",out var eventFilter)) filters.Add(eventFilter);
            foreach(var (field,value) in new[]{("country",location.Country),("region",location.Region),("city",location.City)})
            {
                var values=value=="Not supplied"?new[]{"(not set)",""}:new[]{value};
                var expressions=values.Select(text=>new { filter=new { fieldName=field,stringFilter=new { matchType="EXACT",value=text,caseSensitive=true } } }).ToArray();
                filters.Add(values.Length==1?(object)expressions[0]:new { orGroup=new { expressions } });
            }
            request["dimensionFilter"]=new { andGroup=new { expressions=filters } };
        }
        return request;
    }

    public async Task<ReportData> QueryAsync(WebsiteProperty property,DateRange range,string[] dimensions,string[] metrics,List<string> notices,CancellationToken cancellationToken,string? eventName=null,bool realtime=false,GeographyRow? location=null)
    {
        if (!property.PropertyId.All(char.IsAsciiDigit) || property.PropertyId.Length==0) throw new InvalidOperationException("A numeric GA4 property ID is required.");
        var rows=new List<ReportRow>(); var offset=0; var zone="";
        do
        {
            var request=BuildRequest(range,dimensions,metrics,eventName,offset,realtime,location);
            using var response=await PostAsync(property.PropertyId,realtime?"runRealtimeReport":"runReport",request,cancellationToken);
            var root=response.RootElement;
            if (root.TryGetProperty("metadata",out var metadata))
            {
                if (metadata.TryGetProperty("timeZone",out var timezone)) zone=timezone.GetString()??"";
                foreach (var flag in new[]{"subjectToThresholding","dataLossFromOtherRow"})
                    if (metadata.TryGetProperty(flag,out var value) && value.ValueKind==JsonValueKind.True) notices.Add($"{property.Application}: GA4 reports {flag}; some detail may be limited.");
                if (metadata.TryGetProperty("samplingMetadatas",out _) || metadata.TryGetProperty("dataTruncationReasons",out _)) notices.Add($"{property.Application}: GA4 returned sampled or truncated data.");
                if (metadata.TryGetProperty("emptyReason",out var reason) && !string.IsNullOrWhiteSpace(reason.GetString())) notices.Add($"{property.Application}: {reason.GetString()}");
            }
            if (!root.TryGetProperty("rows",out var returned)) break;
            foreach (var row in returned.EnumerateArray())
                rows.Add(new(row.TryGetProperty("dimensionValues",out var dims)?dims.EnumerateArray().Select(value=>value.GetProperty("value").GetString()??"").ToArray():[],
                    row.GetProperty("metricValues").EnumerateArray().Select(value=>double.TryParse(value.GetProperty("value").GetString(),NumberStyles.Float,CultureInfo.InvariantCulture,out var number)?number:0).ToArray()));
            offset+=returned.GetArrayLength();
            if(realtime && root.TryGetProperty("rowCount",out var realtimeCount) && realtimeCount.GetInt32()>offset) notices.Add($"{property.Application}: realtime detail exceeds the 10,000-row display limit.");
            if (realtime || returned.GetArrayLength()==0 || !root.TryGetProperty("rowCount",out var count) || offset>=count.GetInt32()) break;
        } while (true);
        return new(rows,zone);
    }

    private async Task<JsonDocument> PostAsync(string propertyId,string method,Dictionary<string,object> body,CancellationToken cancellationToken)
    {
        for (var attempt=0; ; attempt++)
        {
            var token=await authentication.GetAccessTokenAsync(cancellationToken);
            using var request=new HttpRequestMessage(HttpMethod.Post,$"https://analyticsdata.googleapis.com/v1beta/properties/{propertyId}:{method}");
            request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
            request.Content=new StringContent(JsonSerializer.Serialize(body),Encoding.UTF8,"application/json");
            using var response=await http.SendAsync(request,cancellationToken);
            if (response.StatusCode==HttpStatusCode.Unauthorized && attempt==0)
            { await authentication.GetAccessTokenAsync(cancellationToken,true); continue; }
            if ((response.StatusCode==HttpStatusCode.TooManyRequests || (int)response.StatusCode>=500) && attempt<2)
            {
                var delay=response.Headers.RetryAfter?.Delta??TimeSpan.FromSeconds(2*(attempt+1));
                await Task.Delay(delay>TimeSpan.FromSeconds(30)?TimeSpan.FromSeconds(30):delay,cancellationToken); continue;
            }
            var text=await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                string message=$"GA4 request failed (HTTP {(int)response.StatusCode}).";
                try { using var error=JsonDocument.Parse(text); message=error.RootElement.GetProperty("error").GetProperty("message").GetString()??message; }
                catch (JsonException) { }
                throw new HttpRequestException(message,null,response.StatusCode);
            }
            return JsonDocument.Parse(text);
        }
    }

    public async Task<PropertyReport> FetchAsync(WebsiteProperty property,DateRange range,bool compare,CancellationToken cancellationToken)
    {
        var result=new PropertyReport { Property=property };
        async Task Section(string name,Func<Task> fetch)
        {
            try { await fetch(); }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (GoogleAuthorizationRequiredException) { throw; }
            catch (Exception error) { result.Notices.Add($"{property.Application} / {name}: {error.Message}"); }
        }
        await Section("summary",async()=>
        {
            var report=await QueryAsync(property,range,[],["activeUsers","sessions","screenPageViews","engagementRate","eventsPerSession","scrolledUsers"],result.Notices,cancellationToken);
            result.Summary=ToSummary(report); result.TimeZone=report.TimeZone; result.HasSummary=true;
        });
        var today=PropertyToday(result.TimeZone);
        if(range.Name==DateRange.Names[4] && range.Start!=$"{today.Year}-01-01")
        {
            range=DateRange.Selected(4,today);
            await Section("property-local year",async()=>
            {
                result.Summary=ToSummary(await QueryAsync(property,range,[],["activeUsers","sessions","screenPageViews","engagementRate","eventsPerSession","scrolledUsers"],result.Notices,cancellationToken));
            });
        }
        await Section("users over time",async()=>
        {
            var report=await QueryAsync(property,range,["date"],["activeUsers","screenPageViews"],result.Notices,cancellationToken);
            var points=report.Rows.ToDictionary(row=>DateOnly.ParseExact(row.Dimensions[0],"yyyyMMdd",CultureInfo.InvariantCulture),row=>(row.Metrics[0],row.Metrics[1]));
            for(var day=DateRange.Resolve(range.Start,today);day<=DateRange.Resolve(range.End,today);day=day.AddDays(1))
            { var point=points.GetValueOrDefault(day); result.Trend.Add(new(day,point.Item1,point.Item2)); }
            result.TodayUsers=result.Trend.FirstOrDefault(point=>point.Date==today)?.Users??0;
            result.HasTrend=true;
        });
        if(compare) await Section("previous period",async()=> result.Previous=ToSummary(await QueryAsync(property,range.Previous(today),[],["activeUsers","sessions","screenPageViews","engagementRate","eventsPerSession","scrolledUsers"],result.Notices,cancellationToken)));
        await Section("locations",async()=>
        {
            var report=await QueryAsync(property,range,["country","region","city"],["activeUsers","sessions","engagementRate"],result.Notices,cancellationToken);
            result.Geography.AddRange(report.Rows.Select(row=>new GeographyRow(property.Application,Clean(row.Dimensions[0]),Clean(row.Dimensions[1]),Clean(row.Dimensions[2]),row.Metrics[0],row.Metrics[1],row.Metrics[2])));
        });
        await Section("pages",async()=>
        {
            var report=await QueryAsync(property,range,["pageTitle","pagePath"],["activeUsers","eventCount"],result.Notices,cancellationToken,"page_view");
            result.Activity.AddRange(report.Rows.Select(row=>new ActivityRow(property.Application,property.Website,"Page view",Clean(row.Dimensions[0]),Clean(row.Dimensions[1]),"","",row.Metrics[0],row.Metrics[1],"page_view")));
        });
        await Section("downloads",async()=>
        {
            // Independent total avoids summing overlapping detail groups or a partial list.
            var totals=await QueryAsync(property,range,[],["eventCount"],result.Notices,cancellationToken,"file_download");
            result.DownloadClicks=totals.Rows.FirstOrDefault()?.Metrics[0]??0; result.HasDownloads=true;
            var report=await QueryAsync(property,range,["pageTitle","pagePath","fileName","linkUrl","linkText"],["activeUsers","eventCount"],result.Notices,cancellationToken,"file_download");
            result.Activity.AddRange(report.Rows.Select(row=>new ActivityRow(property.Application,property.Website,"Download click",Clean(row.Dimensions[0]),Clean(row.Dimensions[1]),Clean(string.IsNullOrWhiteSpace(row.Dimensions[2]) || row.Dimensions[2]=="(not set)"?row.Dimensions[4]:row.Dimensions[2]),Clean(row.Dimensions[3]),row.Metrics[0],row.Metrics[1],"file_download")));
        });
        await Section("outbound links",async()=>
        {
            var report=await QueryAsync(property,range,["pageTitle","pagePath","linkUrl","linkText"],["activeUsers","eventCount"],result.Notices,cancellationToken,"click");
            result.Activity.AddRange(report.Rows.Select(row=>new ActivityRow(property.Application,property.Website,"Outbound click",Clean(row.Dimensions[0]),Clean(row.Dimensions[1]),Clean(row.Dimensions[3]),Clean(row.Dimensions[2]),row.Metrics[0],row.Metrics[1],"click")));
        });
        await Section("other events",async()=>
        {
            var report=await QueryAsync(property,range,["pageTitle","pagePath","eventName"],["activeUsers","eventCount"],result.Notices,cancellationToken);
            result.Activity.AddRange(report.Rows.Where(row=>row.Dimensions[2] is not ("page_view" or "file_download" or "click")).Select(row=>new ActivityRow(property.Application,property.Website,CultureInfo.CurrentCulture.TextInfo.ToTitleCase(row.Dimensions[2].Replace('_',' ')),Clean(row.Dimensions[0]),Clean(row.Dimensions[1]),"","",row.Metrics[0],row.Metrics[1],row.Dimensions[2])));
        });
        await Section("traffic sources",async()=>
        {
            var report=await QueryAsync(property,range,["sessionSource","sessionMedium","sessionCampaignName"],["activeUsers","sessions","engagementRate"],result.Notices,cancellationToken);
            result.Sources.AddRange(report.Rows.Select(row=>new InsightRow(property.Application,$"{Clean(row.Dimensions[0])} / {Clean(row.Dimensions[1])}",Clean(row.Dimensions[2]),row.Metrics[0],row.Metrics[1],row.Metrics[2])));
        });
        await Section("devices",async()=>
        {
            var report=await QueryAsync(property,range,["deviceCategory","browser","operatingSystem"],["activeUsers","sessions","engagementRate"],result.Notices,cancellationToken);
            result.Devices.AddRange(report.Rows.Select(row=>new InsightRow(property.Application,$"{Clean(row.Dimensions[0])} · {Clean(row.Dimensions[1])}",Clean(row.Dimensions[2]),row.Metrics[0],row.Metrics[1],row.Metrics[2])));
        });
        await Section("languages",async()=>
        {
            var report=await QueryAsync(property,range,["language"],["activeUsers","sessions","engagementRate"],result.Notices,cancellationToken);
            result.Languages.AddRange(report.Rows.Select(row=>new InsightRow(property.Application,Clean(row.Dimensions[0]),"Browser language",row.Metrics[0],row.Metrics[1],row.Metrics[2])));
        });
        await Section("realtime",()=>RefreshRealtimeAsync(result,cancellationToken));
        if(result.HasSummary) result.Refreshed=DateTimeOffset.Now;
        return result;
    }

    public async Task<List<ActivityRow>> FetchLocationActivityAsync(WebsiteProperty property,DateRange range,GeographyRow location,List<string> notices,CancellationToken cancellationToken)
    {
        var report=await QueryAsync(property,range,["pageTitle","pagePath","eventName","fileName","linkUrl","linkText"],["activeUsers","eventCount"],notices,cancellationToken,location:location);
        return report.Rows.Select(row=>
        {
            var eventName=row.Dimensions[2];
            var action=eventName switch { "page_view"=>"Page view","file_download"=>"Download click","click"=>"Outbound click",_=>CultureInfo.CurrentCulture.TextInfo.ToTitleCase(eventName.Replace('_',' ')) };
            var file=eventName=="file_download"?Clean(string.IsNullOrWhiteSpace(row.Dimensions[3]) || row.Dimensions[3]=="(not set)"?row.Dimensions[5]:row.Dimensions[3]):eventName=="click"?Clean(row.Dimensions[5]):"";
            return new ActivityRow(property.Application,property.Website,action,Clean(row.Dimensions[0]),Clean(row.Dimensions[1]),file,eventName is "file_download" or "click"?Clean(row.Dimensions[4]):"",row.Metrics[0],row.Metrics[1],eventName);
        }).ToList();
    }

    public async Task RefreshRealtimeAsync(PropertyReport result,CancellationToken cancellationToken)
    {
        var range=new DateRange("Realtime","today","today");
        var totals=await QueryAsync(result.Property,range,[],["activeUsers","screenPageViews"],result.Notices,cancellationToken,realtime:true);
        var details=await QueryAsync(result.Property,range,["country","city","minutesAgo"],["activeUsers"],result.Notices,cancellationToken,realtime:true);
        result.RealtimeUsers=totals.Rows.FirstOrDefault()?.Metrics[0]??0; result.RealtimeViews=totals.Rows.FirstOrDefault()?.Metrics[1]??0;
        result.Realtime.Clear(); result.Realtime.AddRange(details.Rows.Select(row=>new RealtimeRow(result.Property.Application,Clean(row.Dimensions[0]),Clean(row.Dimensions[1]),int.Parse(row.Dimensions[2],CultureInfo.InvariantCulture),row.Metrics[0])));
        result.HasRealtime=true;
    }
    public static DateOnly PropertyToday(string timezone)
    {
        if(timezone.Length>0)
            try { return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,TimeZoneInfo.FindSystemTimeZoneById(timezone)).DateTime); }
            catch (TimeZoneNotFoundException) { }
        return DateOnly.FromDateTime(DateTime.Now);
    }
    private static Summary ToSummary(ReportData report) => report.Rows.Count==0?Summary.Empty:new(report.Rows[0].Metrics[0],report.Rows[0].Metrics[1],report.Rows[0].Metrics[2],report.Rows[0].Metrics[3],report.Rows[0].Metrics[4],report.Rows[0].Metrics[5]);
    private static string Clean(string text) => string.IsNullOrWhiteSpace(text)||text=="(not set)"?"Not supplied":text;
    public void Dispose() { if(client==null) http.Dispose(); }
}
