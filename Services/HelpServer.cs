using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace WebsiteAnalytics.Services;

/// <summary>Serves only the bundled public manual and current display-language code on loopback.</summary>
public sealed class HelpServer : IDisposable
{
    private readonly TcpListener listener=new(IPAddress.Loopback,0);
    private readonly CancellationTokenSource stopping=new();
    private readonly Dictionary<string,(string Resource,string Type)> resources=new(StringComparer.Ordinal)
    {
        ["/"]=("WebsiteAnalytics.help.index.html","text/html; charset=utf-8"),
        ["/index.html"]=("WebsiteAnalytics.help.index.html","text/html; charset=utf-8"),
        ["/assets/translation-selector.js"]=("WebsiteAnalytics.help.assets.translation-selector.js","text/javascript; charset=utf-8"),
        ["/ThirdPartyNotices.txt"]=("WebsiteAnalytics.help.ThirdPartyNotices.txt","text/plain; charset=utf-8")
    };
    private string language;
    public string Language { get=>Volatile.Read(ref language); set=>Volatile.Write(ref language,value); }
    public int Port { get; }
    public string Url => $"http://127.0.0.1:{Port}/index.html?lang={Uri.EscapeDataString(Language)}";

    public HelpServer(string language)
    {
        this.language=language;
        listener.Start();
        Port=((IPEndPoint)listener.LocalEndpoint).Port;
        _=ListenAsync();
    }
    private async Task ListenAsync()
    {
        try
        {
            while(!stopping.IsCancellationRequested)
            {
                var client=await listener.AcceptTcpClientAsync(stopping.Token);
                _=ServeAsync(client);
            }
        }
        catch(OperationCanceledException) { }
        catch(SocketException) when(stopping.IsCancellationRequested) { }
    }
    private async Task ServeAsync(TcpClient client)
    {
        using(client)
        using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(stopping.Token))
        {
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            try
            {
                using var stream=client.GetStream();
                // A short bounded header is enough for GET/HEAD; no request bodies or disk paths are accepted.
                using var header=new MemoryStream();
                var single=new byte[1];
                while(header.Length<8192)
                {
                    if(await stream.ReadAsync(single,timeout.Token)==0)return;
                    header.WriteByte(single[0]);
                    if(header.Length>=4)
                    {
                        var bytes=header.GetBuffer();int end=(int)header.Length;
                        if(bytes[end-4]==13 && bytes[end-3]==10 && bytes[end-2]==13 && bytes[end-1]==10)break;
                    }
                }
                var lines=Encoding.ASCII.GetString(header.ToArray()).Split("\r\n");
                var request=lines[0].Split(' ');
                var host=lines.Skip(1).FirstOrDefault(line=>line.StartsWith("Host:",StringComparison.OrdinalIgnoreCase))?[5..].Trim();
                int status=200;string type="text/plain; charset=utf-8";byte[] content=[];
                if(header.Length>=8192 || request.Length!=3)status=400;
                else if(host!=$"127.0.0.1:{Port}")status=403;
                else if(request[0] is not ("GET" or "HEAD"))status=405;
                else
                {
                    string path=request[1].Split('?',2)[0];
                    if(path=="/language.json")
                    {
                        type="application/json; charset=utf-8";
                        content=JsonSerializer.SerializeToUtf8Bytes(new { language=Language });
                    }
                    else if(resources.TryGetValue(path,out var resource))
                    {
                        type=resource.Type;
                        using var input=typeof(App).Assembly.GetManifestResourceStream(resource.Resource)!;
                        using var output=new MemoryStream();await input.CopyToAsync(output,timeout.Token);content=output.ToArray();
                    }
                    else status=404;
                }
                if(status!=200)content=Encoding.UTF8.GetBytes("Help resource unavailable.");
                string reason=status switch { 200=>"OK",400=>"Bad Request",403=>"Forbidden",404=>"Not Found",_=>"Method Not Allowed" };
                var response=Encoding.ASCII.GetBytes($"HTTP/1.1 {status} {reason}\r\nContent-Type: {type}\r\nContent-Length: {content.Length}\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(response,timeout.Token);
                if(request.Length<1 || request[0]!="HEAD")await stream.WriteAsync(content,timeout.Token);
            }
            catch(OperationCanceledException) { }
            catch(IOException) { }
            catch(SocketException) { }
        }
    }
    public void Dispose()
    {
        stopping.Cancel();listener.Stop();
    }
}
