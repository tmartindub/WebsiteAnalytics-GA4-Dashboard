using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using WebsiteAnalytics.Models;
using WebsiteAnalytics.Views;

namespace WebsiteAnalytics.Services;

public static class Validation
{
    public static async Task RunAsync(string[] arguments)
    {
        var resultIndex=Array.IndexOf(arguments,"--result");
        var output=resultIndex>=0 && arguments.Length>resultIndex+1?arguments[resultIndex+1]:Path.Combine(SettingsStore.FindRoot(),"tools","validation-output","results.json");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        var scratch=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(output))!,"scratch-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        var results=new List<object>(); var passed=true;
        void Check(bool condition,string name)
        { results.Add(new { test=name,passed=condition }); if(!condition) passed=false; }
        try
        {
            Check(new[]{0d,1,5,7,10,31,1000}.All(maximum=>TrendChart.TickStep(maximum)>=1 && TrendChart.TickStep(maximum)==Math.Truncate(TrendChart.TickStep(maximum))),"Users chart tick marks are whole numbers for small and large counts");
            var encoded=ReportWindow.DetailsMarkup("Page: <script>alert('test')</script>\nURL: https://example.test/?a=1&b=2");
            Check(!encoded.Contains("<script>") && encoded.Contains("&lt;script&gt;") && encoded.Contains("&amp;"),"HTML details encode report data instead of executing markup");
            Check(Appearance.Palettes.Length==14 && Appearance.Palettes.Any(palette=>palette.Name=="Midnight Copper") && Appearance.Resolve("VCL2FMX Blue")==Appearance.Palettes[0],"Carillon palettes and the legacy default theme are available");
            var today=new DateOnly(2026,11,30);
            var week=DateRange.Selected(1,today);
            Check(DateRange.Resolve(week.Start,today)==new DateOnly(2026,11,24),"Seven-day range includes exactly seven dates");
            Check(week.Previous(today).Start=="2026-11-17" && week.Previous(today).End=="2026-11-23","Previous range has equal length and no overlap");
            Check(DateRange.Selected(4,today).Start=="2026-01-01","Year-to-date starts January 1");
            Check(DateRange.Selected(0,today).Previous(today).Start=="2026-11-29","Today compares to yesterday");
            var request=GA4Client.BuildRequest(week,["fileName","linkUrl"],["activeUsers","eventCount"],"file_download",10000);
            var json=JsonSerializer.Serialize(request);
            Check(json.Contains("\"offset\":10000") && json.Contains("file_download") && json.Contains("EXACT"),"Download request uses exact event filter and pagination");
            var realtime=GA4Client.BuildRequest(week,["minutesAgo"],["activeUsers"],realtime:true);
            Check(!realtime.ContainsKey("dateRanges") && !realtime.ContainsKey("offset"),"Realtime request does not contain unsupported historical fields");
            var sample="test-token-"+Guid.NewGuid().ToString("N");
            Check(GoogleAuthentication.Unprotect(GoogleAuthentication.Protect(sample))==sample,"DPAPI round-trip retains UTF-8 token bytes");
            var root=SettingsStore.FindRoot();
            var legacy=Path.Combine(Directory.GetParent(root)!.FullName,"Website Analytics v 1.0","databases","WebsiteAnalytics.sqlite3");
            var sourceHash=System.Security.Cryptography.SHA256.HashData(await File.ReadAllBytesAsync(legacy));
            var migrated=new SettingsStore(scratch,legacy);
            using var source=new SqliteConnection(new SqliteConnectionStringBuilder { DataSource=legacy,Mode=SqliteOpenMode.ReadOnly,Pooling=false }.ToString());
            using var destination=new SqliteConnection(new SqliteConnectionStringBuilder { DataSource=migrated.DatabasePath,Mode=SqliteOpenMode.ReadOnly,Pooling=false }.ToString());
            source.Open(); destination.Open();
            Dictionary<string,string> ReadSettings(SqliteConnection connection)
            {
                using var command=connection.CreateCommand(); command.CommandText="SELECT setting_name,setting_value FROM app_settings";
                using var reader=command.ExecuteReader(); var values=new Dictionary<string,string>();
                while(reader.Read()) values[reader.GetString(0)]=reader.GetString(1); return values;
            }
            var originalSettings=ReadSettings(source); var importedSettings=ReadSettings(destination);
            Check(originalSettings.All(pair=>importedSettings.GetValueOrDefault(pair.Key)==pair.Value),"Every v1.0 setting value is preserved, including opaque credential values");
            string ReadProperties(SqliteConnection connection)
            {
                using var command=connection.CreateCommand(); command.CommandText="SELECT property_key,display_name,website_address,ga4_property_id,display_color,enabled,display_order FROM website_properties ORDER BY property_key";
                using var reader=command.ExecuteReader(); var values=new List<object[]>();
                while(reader.Read()) { var row=new object[7]; reader.GetValues(row); values.Add(row); } return JsonSerializer.Serialize(values);
            }
            Check(ReadProperties(source)==ReadProperties(destination),"Every website property field, key, color and ordering is preserved");
            var properties=migrated.LoadProperties();
            var originalProperties=properties.Select(property=>property.Clone()).ToList();
            migrated.SaveProperties(properties);
            Check(ReadProperties(source)==ReadProperties(destination),"Property save round-trip retains stable keys and original definitions");
            Check(new ActivityRow("A","site","Download click","page","/","installer.exe","url",1,2,"file_download").Category=="Software","Installer downloads are distinguished from archives and documents");
            Check(new ActivityRow("A","site","Download click","page","/","source.zip","url",1,2,"file_download").Category=="Archive","Archives are not labeled as installed software");
            var a=new ActivityRow("Application A","a","Page view","Home","/","","",1,1,"page_view");
            var b=a with { Application="Application B", Website="b" };
            Check(a!=b,"Identical paths retain distinct application identities");
            var emptySource=new SettingsStore(Path.Combine(scratch,"empty-source"));
            emptySource.SaveProperties([]);
            var emptyImport=new SettingsStore(Path.Combine(scratch,"empty-import"),emptySource.DatabasePath);
            Check(emptyImport.LoadProperties().Count==0 && new SettingsStore(emptyImport.Root).LoadProperties().Count==0,"An intentionally empty property list stays empty across migration and restart");
            var fakeSettings=new SettingsStore(Path.Combine(scratch,"http-tests"));
            fakeSettings.Write("ga4_oauth_client_id","validation-client");
            fakeSettings.Write("ga4_oauth_refresh_token_dpapi",GoogleAuthentication.Protect("validation-refresh-token"));
            var tokenRequests=0; var reportRequests=0; var offsets=new List<int>();
            using var handler=new ValidationHttpHandler(async (request,cancellationToken)=>
            {
                if(request.RequestUri!.Host=="oauth2.googleapis.com")
                {
                    tokenRequests++;
                    return JsonResponse(HttpStatusCode.OK,"{\"access_token\":\"validation-access\",\"expires_in\":3600}");
                }
                reportRequests++;
                using var body=JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
                var offset=body.RootElement.GetProperty("offset").GetInt32(); offsets.Add(offset);
                if(reportRequests==1) return JsonResponse(HttpStatusCode.Unauthorized,"{\"error\":{\"message\":\"expired\"}}");
                if(reportRequests==2)
                {
                    var response=JsonResponse(HttpStatusCode.TooManyRequests,"{\"error\":{\"message\":\"retry\"}}");
                    response.Headers.RetryAfter=new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.Zero); return response;
                }
                var rows=offset==0?"{\"dimensionValues\":[{\"value\":\"A\"}],\"metricValues\":[{\"value\":\"2\"}]},{\"dimensionValues\":[{\"value\":\"B\"}],\"metricValues\":[{\"value\":\"3\"}]}":"{\"dimensionValues\":[{\"value\":\"C\"}],\"metricValues\":[{\"value\":\"4\"}]}";
                return JsonResponse(HttpStatusCode.OK,"{\"rowCount\":3,\"metadata\":{\"timeZone\":\"America/New_York\"},\"rows\":["+rows+"]}");
            });
            using var fakeHttp=new HttpClient(handler);
            using var fakeAuthentication=new GoogleAuthentication(fakeSettings,fakeHttp);
            using var fakeClient=new GA4Client(fakeAuthentication,fakeHttp);
            var paginated=await fakeClient.QueryAsync(new WebsiteProperty { Application="Validation",PropertyId="123" },week,["pageTitle"],["eventCount"],[],CancellationToken.None,"file_download");
            Check(paginated.Rows.Count==3 && paginated.Rows.Sum(row=>row.Metrics[0])==9 && offsets.SequenceEqual(new[]{0,0,0,2}),"Pagination retrieves all rows after authorization and quota retries without duplicating rows");
            Check(tokenRequests==2,"Expired access token is refreshed once and reused for remaining pages");
            using var cancelled=new CancellationTokenSource(); cancelled.Cancel();
            var cancelledAsExpected=false;
            try { await fakeClient.QueryAsync(new WebsiteProperty { Application="Validation",PropertyId="123" },week,[],["eventCount"],[],cancelled.Token); }
            catch(OperationCanceledException) { cancelledAsExpected=true; }
            Check(cancelledAsExpected,"Cancellation stops report requests");
            var renewalSettings=new SettingsStore(Path.Combine(scratch,"automatic-renewal"));
            renewalSettings.Write("ga4_oauth_client_id","validation-client");
            renewalSettings.Write("ga4_oauth_refresh_token_dpapi",GoogleAuthentication.Protect("renewal-refresh"));
            var savedRenewal=renewalSettings.Read("ga4_oauth_refresh_token_dpapi");
            var renewalRequests=0;
            using var renewalHttp=new HttpClient(new ValidationHttpHandler((_,_)=>Task.FromResult(++renewalRequests==1
                ?JsonResponse(HttpStatusCode.ServiceUnavailable,"""{"error":"temporarily_unavailable"}""")
                :JsonResponse(HttpStatusCode.OK,"""{"access_token":"renewed-access","expires_in":3600}"""))));
            using var renewalAuthentication=new GoogleAuthentication(renewalSettings,renewalHttp);
            Check(renewalAuthentication.CanRefreshAutomatically && !renewalAuthentication.IsConnected,"Saved authorization enables automatic renewal before the first successful connection");
            try { await renewalAuthentication.GetAccessTokenAsync(CancellationToken.None); }
            catch(HttpRequestException) { }
            Check(renewalRequests==1 && !renewalAuthentication.IsConnected && renewalAuthentication.CanRefreshAutomatically && renewalSettings.Read("ga4_oauth_refresh_token_dpapi")==savedRenewal,"A temporary startup renewal failure preserves authorization and permits an automatic retry");
            var renewed=await renewalAuthentication.GetAccessTokenAsync(CancellationToken.None);
            Check(renewed=="renewed-access" && renewalRequests==2 && renewalAuthentication.IsConnected,"The next automatic renewal attempt recovers without browser sign-in");
            var revokedRequests=0;
            using var revokedHttp=new HttpClient(new ValidationHttpHandler((_,_)=>Task.FromResult(++revokedRequests==1
                ?JsonResponse(HttpStatusCode.BadRequest,"""{"error":"invalid_grant"}""")
                :JsonResponse(HttpStatusCode.OK,"""{"access_token":"approved-access","refresh_token":"replacement-refresh","expires_in":3600}"""))));
            using var revokedAuthentication=new GoogleAuthentication(renewalSettings,revokedHttp);
            var approvalRequired=false;
            try { await revokedAuthentication.GetAccessTokenAsync(CancellationToken.None); }
            catch(GoogleAuthorizationRequiredException) { approvalRequired=true; }
            Check(approvalRequired && revokedAuthentication.RequiresUserAuthorization && !revokedAuthentication.CanRefreshAutomatically && renewalSettings.Read("ga4_oauth_refresh_token_dpapi")==savedRenewal,"Google invalid_grant pauses automatic retries without deleting the saved authorization");
            revokedAuthentication.ResetSession();
            await revokedAuthentication.GetAccessTokenAsync(CancellationToken.None);
            Check(!revokedAuthentication.RequiresUserAuthorization && revokedAuthentication.CanRefreshAutomatically,"Reset connection state and a successful exchange restore automatic renewal");
            Check(GoogleAuthentication.Unprotect(renewalSettings.Read("ga4_oauth_refresh_token_dpapi"))=="replacement-refresh","A replacement refresh token is encrypted and retained for future renewal");
            var concurrentRenewals=0;
            using var concurrentHttp=new HttpClient(new ValidationHttpHandler(async (_,token)=>
            {
                Interlocked.Increment(ref concurrentRenewals); await Task.Delay(15,token);
                return JsonResponse(HttpStatusCode.OK,"""{"access_token":"shared-access","expires_in":3600}""");
            }));
            using var concurrentAuthentication=new GoogleAuthentication(renewalSettings,concurrentHttp);
            var concurrentTokens=await Task.WhenAll(Enumerable.Range(0,8).Select(_=>concurrentAuthentication.GetAccessTokenAsync(CancellationToken.None)));
            Check(concurrentRenewals==1 && concurrentTokens.All(token=>token=="shared-access"),"Concurrent report requests share one automatic token renewal");
            var expiringRequests=0;
            using var expiringHttp=new HttpClient(new ValidationHttpHandler((_,_)=>Task.FromResult(++expiringRequests==1
                ?JsonResponse(HttpStatusCode.OK,"""{"access_token":"expiring-access","expires_in":30}""")
                :JsonResponse(HttpStatusCode.OK,"""{"access_token":"fresh-access","expires_in":3600}"""))));
            using var expiringAuthentication=new GoogleAuthentication(renewalSettings,expiringHttp);
            await expiringAuthentication.GetAccessTokenAsync(CancellationToken.None);
            var refreshedExpiry=await expiringAuthentication.GetAccessTokenAsync(CancellationToken.None);
            Check(expiringRequests==2 && refreshedExpiry=="fresh-access","An access token close to expiry is renewed automatically without user interaction");
            if(migrated.Read("ga4_oauth_refresh_token_dpapi").Length>0)
                Check(GoogleAuthentication.Unprotect(migrated.Read("ga4_oauth_refresh_token_dpapi")).Length>0,"Existing Delphi DPAPI authorization decrypts under this Windows profile");
            if(arguments.Contains("--live-test"))
            {
                using var authentication=new GoogleAuthentication(migrated);
                using var client=new GA4Client(authentication);
                using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(8));
                foreach(var property in originalProperties.Where(property=>property.Enabled))
                {
                    var report=await client.FetchAsync(property,DateRange.Selected(migrated.ReadInt("default_date_range_index",2),today),true,timeout.Token);
                    results.Add(new { test="Live GA4 reports",application=property.Application,passed=report.HasSummary && report.HasDownloads && report.HasRealtime && report.Notices.Count==0,locations=report.Geography.Count,activity=report.Activity.Count,sources=report.Sources.Count,devices=report.Devices.Count,languages=report.Languages.Count,timezone=report.TimeZone,notices=report.Notices });
                    if(!report.HasSummary || !report.HasDownloads || !report.HasRealtime || report.Notices.Count>0) passed=false;
                }
            }
            Check(sourceHash.SequenceEqual(System.Security.Cryptography.SHA256.HashData(await File.ReadAllBytesAsync(legacy))),"Original v1.0 database bytes remain unchanged");
        }
        catch(Exception error) { passed=false; results.Add(new { test="Validation exception",passed=false,error=error.GetType().Name,message=error.Message }); }
        finally
        {
            SqliteConnection.ClearAllPools();
            if(Directory.Exists(scratch)) Directory.Delete(scratch,true);
            await File.WriteAllTextAsync(output,JsonSerializer.Serialize(new { passed,results },new JsonSerializerOptions { WriteIndented=true }));
        }
        if(!passed) Environment.ExitCode=1;
    }
    private static HttpResponseMessage JsonResponse(HttpStatusCode status,string json) => new(status) { Content=new StringContent(json,Encoding.UTF8,"application/json") };
    private sealed class ValidationHttpHandler(Func<HttpRequestMessage,CancellationToken,Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken) => send(request,cancellationToken);
    }
}
