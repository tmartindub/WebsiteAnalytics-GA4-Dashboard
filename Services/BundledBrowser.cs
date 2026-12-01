using System.Diagnostics;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;

namespace WebsiteAnalytics.Services;

public static class BundledBrowser
{
    public const string Version="158.0.4370.45";
    private static readonly Lazy<Task<string?>> preparation=new(()=>Task.Run(Prepare));
    public static Task<string?> GetFolderAsync() => preparation.Value;

    private static string? Prepare()
    {
        using var resource=typeof(App).Assembly.GetManifestResourceStream("WebsiteAnalytics.WebView2Runtime.cab");
        if(resource==null) return null; // Developer builds can use the installed runtime.
        var architecture=Environment.Is64BitProcess?"x64":"x86";
        var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WebsiteAnalytics","Runtime",Version,architecture);
        var browser=Path.Combine(root,"Microsoft.WebView2.FixedVersionRuntime."+Version+"."+architecture);
        var marker=Path.Combine(root,"ready");
        var identity=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(root)))[..16];
        using var gate=new Mutex(false,@"Local\WebsiteAnalytics.WebView2."+identity);
        var acquired=false;
        try
        {
            try { acquired=gate.WaitOne(TimeSpan.FromMinutes(3)); }
            catch(AbandonedMutexException) { acquired=true; }
            if(!acquired) throw new IOException("The included browser components are still being prepared. Please retry.");
            if(File.Exists(marker) && File.Exists(Path.Combine(browser,"msedgewebview2.exe"))) return browser;
            Directory.CreateDirectory(root);
            var cabinet=Path.Combine(root,"runtime.cab");
            try
            {
                using(var destination=File.Create(cabinet)) resource.CopyTo(destination);
                var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"expand.exe")) { UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true };
                start.ArgumentList.Add("-F:*");start.ArgumentList.Add(cabinet);start.ArgumentList.Add(root);
                using var process=Process.Start(start)??throw new IOException("Unable to prepare the included browser components.");
                var output=process.StandardOutput.ReadToEndAsync();var errors=process.StandardError.ReadToEndAsync();
                if(!process.WaitForExit(180000)) {process.Kill(true);throw new IOException("Preparing the included browser components timed out.");}
                Task.WaitAll(output,errors);
                if(process.ExitCode!=0 || !File.Exists(Path.Combine(browser,"msedgewebview2.exe"))) throw new IOException("Unable to unpack the included browser components. "+errors.Result);
                if(!OperatingSystem.IsWindowsVersionAtLeast(10,0,22000))
                {
                    var directory=new DirectoryInfo(browser);var permissions=directory.GetAccessControl();
                    foreach(var sid in new[]{"S-1-15-2-1","S-1-15-2-2"}) permissions.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid),FileSystemRights.ReadAndExecute,InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
                    directory.SetAccessControl(permissions);
                }
                File.WriteAllText(marker,Version);
            }
            finally { if(File.Exists(cabinet)) File.Delete(cabinet); }
            return browser;
        }
        finally { if(acquired) gate.ReleaseMutex(); }
    }
}
