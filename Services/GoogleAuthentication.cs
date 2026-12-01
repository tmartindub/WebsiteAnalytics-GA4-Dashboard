using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace WebsiteAnalytics.Services;

public sealed class GoogleAuthorizationRequiredException(string message) : Exception(message);

public sealed class GoogleAuthentication(SettingsStore settings, HttpClient? client = null) : IDisposable
{
    private readonly HttpClient http = client ?? new HttpClient { Timeout = TimeSpan.FromSeconds(45) };
    private readonly SemaphoreSlim tokenGate = new(1,1);
    private string accessToken = "";
    private DateTimeOffset expires = DateTimeOffset.MinValue;
    public bool IsConnected => accessToken.Length > 0;
    public bool HasSavedAuthorization => settings.Read("ga4_oauth_refresh_token_dpapi").Length > 0;
    public bool RequiresUserAuthorization { get; private set; }
    public bool CanRefreshAutomatically => !RequiresUserAuthorization && (IsConnected || HasSavedAuthorization);

    public static string Protect(string token) => Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(token), null, DataProtectionScope.CurrentUser));
    public static string Unprotect(string token) => Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(token), null, DataProtectionScope.CurrentUser));

    public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken, bool force = false)
    {
        await tokenGate.WaitAsync(cancellationToken);
        try
        {
            if (!force && accessToken.Length > 0 && expires > DateTimeOffset.UtcNow.AddMinutes(1)) return accessToken;
            var encrypted = settings.Read("ga4_oauth_refresh_token_dpapi");
            if (encrypted.Length == 0) throw new GoogleAuthorizationRequiredException("Connect Google in Settings to retrieve your analytics.");
            string refreshToken;
            try { refreshToken = Unprotect(encrypted); }
            catch (Exception error) when (error is CryptographicException or FormatException)
            { throw new GoogleAuthorizationRequiredException("The saved Google authorization cannot be opened under this Windows profile. Connect Google in Settings."); }
            var fields = ClientFields(); fields["refresh_token"] = refreshToken; fields["grant_type"] = "refresh_token";
            await ExchangeAsync(fields,cancellationToken);
            return accessToken;
        }
        catch(GoogleAuthorizationRequiredException) { RequiresUserAuthorization=true; throw; }
        finally { tokenGate.Release(); }
    }

    private Dictionary<string,string> ClientFields()
    {
        var id = settings.Read("ga4_oauth_client_id").Trim();
        if (id.Length == 0) throw new GoogleAuthorizationRequiredException("Enter your Google OAuth desktop client ID in Settings.");
        var fields = new Dictionary<string,string> { ["client_id"] = id };
        var secret = settings.Read("ga4_oauth_client_secret").Trim();
        if (secret.Length > 0) fields["client_secret"] = secret;
        return fields;
    }

    private async Task ExchangeAsync(Dictionary<string,string> fields, CancellationToken cancellationToken)
    {
        using var content = new FormUrlEncodedContent(fields);
        using var response = await http.PostAsync("https://oauth2.googleapis.com/token", content,cancellationToken);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        if (!response.IsSuccessStatusCode)
        {
            var code = json.RootElement.TryGetProperty("error",out var error) ? error.GetString() : "token_error";
            if (code == "invalid_grant")
            {
                accessToken = "";
                throw new GoogleAuthorizationRequiredException("Google requires you to approve access again. Open Settings and choose Connect Google. Automatic renewal can resume after sign-in.");
            }
            throw new HttpRequestException($"Google authorization request failed (HTTP {(int)response.StatusCode}, {code}). Your saved authorization has been retained.");
        }
        var token = json.RootElement.GetProperty("access_token").GetString();
        if (string.IsNullOrWhiteSpace(token)) throw new InvalidDataException("Google returned no access token.");
        accessToken = token;
        RequiresUserAuthorization = false;
        expires = DateTimeOffset.UtcNow.AddSeconds(json.RootElement.TryGetProperty("expires_in",out var lifetime) ? lifetime.GetInt32() : 3600);
        if (json.RootElement.TryGetProperty("refresh_token",out var refresh) && !string.IsNullOrEmpty(refresh.GetString()))
            settings.Write("ga4_oauth_refresh_token_dpapi",Protect(refresh.GetString()!));
    }

    public async Task ConnectAsync(CancellationToken cancellationToken)
    {
        var fields = ClientFields();
        var port = settings.ReadInt("ga4_oauth_redirect_port",53682);
        if (port is < 1 or > 65535) throw new InvalidOperationException("The Google redirect port must be between 1 and 65535.");
        var verifier = Base64Url(RandomNumberGenerator.GetBytes(64));
        var state = Base64Url(RandomNumberGenerator.GetBytes(32));
        var redirect = $"http://127.0.0.1:{port}/oauth2redirect";
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));
        using var listener = new TcpListener(IPAddress.Loopback,port);
        listener.Start();
        var parameters = new Dictionary<string,string>
        {
            ["response_type"]="code",["access_type"]="offline",["prompt"]="consent",["client_id"]=fields["client_id"],
            ["redirect_uri"]=redirect,["scope"]=settings.Read("ga4_oauth_scope","https://www.googleapis.com/auth/analytics.readonly"),
            ["code_challenge"]=Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))),["code_challenge_method"]="S256",["state"]=state
        };
        var url="https://accounts.google.com/o/oauth2/v2/auth?"+string.Join("&",parameters.Select(pair=>$"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));
        Process.Start(new ProcessStartInfo(url) { UseShellExecute=true });
        while (true)
        {
            using var client = await listener.AcceptTcpClientAsync(timeout.Token);
            using var stream = client.GetStream();
            using var reader = new StreamReader(stream,Encoding.ASCII,false,1024,true);
            using var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
            requestTimeout.CancelAfter(TimeSpan.FromSeconds(10));
            var request = await reader.ReadLineAsync(requestTimeout.Token) ?? "";
            var headerBytes=request.Length;
            while(true)
            {
                var header=await reader.ReadLineAsync(requestTimeout.Token);
                if(string.IsNullOrEmpty(header)) break;
                headerBytes+=header.Length;
                if(headerBytes>16384) throw new InvalidDataException("The local sign-in callback headers exceeded the allowed size.");
            }
            var parts = request.Split(' ');
            Uri? callback = null;
            var valid = parts.Length >= 2 && parts[0] == "GET" && parts[1].StartsWith('/') && Uri.TryCreate("http://127.0.0.1"+parts[1],UriKind.Absolute,out callback) && callback.AbsolutePath == "/oauth2redirect";
            if (!valid)
            {
                await ReplyAsync(stream,"404 Not Found","Unknown request.",timeout.Token);
                continue;
            }
            var query = callback!.Query.TrimStart('?').Split('&',StringSplitOptions.RemoveEmptyEntries).Select(part=>part.Split('=',2))
                .GroupBy(part=>Uri.UnescapeDataString(part[0])).ToDictionary(group=>group.Key,group=>Uri.UnescapeDataString(group.First().ElementAtOrDefault(1)??""));
            if (!query.TryGetValue("state",out var returnedState) || returnedState != state)
            {
                await ReplyAsync(stream,"400 Bad Request","Invalid sign-in state. Return to the original Google sign-in tab.",timeout.Token);
                continue;
            }
            await ReplyAsync(stream,"200 OK","You can close this tab and return to Website Analytics.",timeout.Token);
            if (query.ContainsKey("error")) throw new GoogleAuthorizationRequiredException("Google sign-in was cancelled or denied.");
            if (!query.TryGetValue("code",out var code)) throw new GoogleAuthorizationRequiredException("Google sign-in returned no authorization code.");
            fields["grant_type"]="authorization_code"; fields["code"]=code; fields["redirect_uri"]=redirect; fields["code_verifier"]=verifier;
            await tokenGate.WaitAsync(timeout.Token);
            try { await ExchangeAsync(fields,timeout.Token); }
            finally { tokenGate.Release(); }
            return;
        }
    }
    private static async Task ReplyAsync(NetworkStream stream,string status,string message,CancellationToken cancellationToken)
    {
        var body=Encoding.UTF8.GetBytes($"<!doctype html><html><meta charset='utf-8'><title>Website Analytics</title><body style='font-family:Segoe UI;padding:40px;color:#123353'><h1>Website Analytics</h1><p>{message}</p></body></html>");
        var headers=Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
        await stream.WriteAsync(headers,cancellationToken); await stream.WriteAsync(body,cancellationToken);
    }
    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+','-').Replace('/','_');
    public void Disconnect() { accessToken=""; expires=DateTimeOffset.MinValue; RequiresUserAuthorization=true; settings.Write("ga4_oauth_refresh_token_dpapi",""); }
    public void ResetSession() { accessToken=""; expires=DateTimeOffset.MinValue; RequiresUserAuthorization=false; }
    public void Dispose() { if(client==null) http.Dispose(); tokenGate.Dispose(); }
}
