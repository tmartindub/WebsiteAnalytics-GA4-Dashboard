using System.Globalization;

namespace WebsiteAnalytics.Models;

public sealed class WebsiteProperty
{
    public long Key { get; set; }
    public string Application { get; set; } = "";
    public string Website { get; set; } = "";
    public string PropertyId { get; set; } = "";
    public long Color { get; set; } = unchecked((int)0xFF1974DF);
    public bool Enabled { get; set; } = true;
    public int Order { get; set; }
    public string ColorHex
    {
        get => unchecked((uint)Color).ToString("X8", CultureInfo.InvariantCulture);
        set
        {
            if (!uint.TryParse(value?.Trim().TrimStart('#'), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var color))
                throw new ArgumentException("Enter an eight-digit ARGB color, for example FF1974DF.");
            Color = unchecked((int)color);
        }
    }
    public WebsiteProperty Clone() => (WebsiteProperty)MemberwiseClone();
}

public record WebsiteChoice(long Key, string Name)
{
    public override string ToString() => Name;
}

public sealed record DateRange(string Name, string Start, string End)
{
    public static readonly string[] Names = ["Today", "Last 7 days", "Last 28 days", "Last 90 days", "This year"];
    public static DateRange Selected(int index, DateOnly today) => index switch
    {
        0 => new(Names[0], "today", "today"),
        1 => new(Names[1], "6daysAgo", "today"),
        3 => new(Names[3], "89daysAgo", "today"),
        4 => new(Names[4], new DateOnly(today.Year, 1, 1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "today"),
        _ => new(Names[2], "27daysAgo", "today")
    };
    public DateRange Previous(DateOnly today)
    {
        var start = Resolve(Start, today);
        var end = Resolve(End, today);
        var previousEnd = start.AddDays(-1);
        var previousStart = previousEnd.AddDays(-(end.DayNumber - start.DayNumber));
        return new("Previous period", previousStart.ToString("yyyy-MM-dd"), previousEnd.ToString("yyyy-MM-dd"));
    }
    public static DateOnly Resolve(string value, DateOnly today) => value == "today" ? today :
        value.EndsWith("daysAgo", StringComparison.Ordinal) ? today.AddDays(-int.Parse(value[..^7], CultureInfo.InvariantCulture)) :
        DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}

public record Summary(double Users, double Sessions, double Views, double EngagementRate, double EventsPerSession, double ScrolledUsers)
{
    public static Summary Empty => new(0, 0, 0, 0, 0, 0);
}
public record TrendPoint(DateOnly Date, double Users, double Views);
public record GeographyRow(string Application, string Country, string Region, string City, double Users, double Sessions, double Engagement)
{
    public string Details => $"Application: {Application}\nLocation: {City}, {Region}, {Country}\nActive users: {Users:N0}   Sessions: {Sessions:N0}   Engagement rate: {Engagement:P1}";
}
public record ActivityRow(string Application, string Website, string Action, string Page, string Path, string File, string Destination, double Users, double Count, string EventName)
{
    // Localize known event labels while keeping raw GA4 identifiers and values unchanged.
    public string ActionKey => EventName switch
    {
        "page_view"=>"Activity.PageView",
        "file_download"=>"Activity.Download",
        "click"=>"Activity.Outbound",
        "session_start"=>"Activity.SessionStart",
        "first_visit"=>"Activity.FirstVisit",
        "user_engagement"=>"Activity.Engagement",
        "scroll"=>"Activity.Scroll",
        "form_start"=>"Activity.FormStart",
        "form_submit"=>"Activity.FormSubmit",
        "video_start"=>"Activity.VideoStart",
        "video_progress"=>"Activity.VideoProgress",
        "video_complete"=>"Activity.VideoComplete",
        "view_search_results"=>"Activity.SearchResults",
        "first_open"=>"Activity.FirstOpen",
        "screen_view"=>"Activity.ScreenView",
        _=>"Activity.Other"
    };
    public bool IsDownload => EventName == "file_download";
    public string Category => !IsDownload ? "Page / action" : SoftwareExtensions.Contains(System.IO.Path.GetExtension(File).TrimStart('.').ToLowerInvariant()) ? "Software" :
        ArchiveExtensions.Contains(System.IO.Path.GetExtension(File).TrimStart('.').ToLowerInvariant()) ? "Archive" : "Document / other";
    private static readonly string[] SoftwareExtensions = ["exe", "msi", "msix", "pkg", "dmg", "apk"];
    private static readonly string[] ArchiveExtensions = ["zip", "7z", "rar", "gz", "tar"];
    public string Details => $"Application: {Application}   |   Website: {Website}\nAction: {Action}   |   GA4 event: {EventName}   |   Users: {Users:N0}   |   Count: {Count:N0}\nPage: {Page}\nPath: {Path}\nFile: {File}\nDestination: {Destination}";
}
public record InsightRow(string Application, string Dimension, string Detail, double Users, double Sessions, double Engagement);
public record RealtimeRow(string Application, string Country, string City, int MinutesAgo, double Users);

public sealed class PropertyReport
{
    public required WebsiteProperty Property { get; init; }
    public Summary Summary { get; set; } = Summary.Empty;
    public Summary? Previous { get; set; }
    public double TodayUsers { get; set; }
    public double DownloadClicks { get; set; }
    public double RealtimeUsers { get; set; }
    public double RealtimeViews { get; set; }
    public bool HasSummary { get; set; }
    public bool HasTrend { get; set; }
    public bool HasDownloads { get; set; }
    public bool HasRealtime { get; set; }
    public DateTimeOffset? Refreshed { get; set; }
    public string TimeZone { get; set; } = "";
    public List<TrendPoint> Trend { get; } = [];
    public List<GeographyRow> Geography { get; } = [];
    public List<ActivityRow> Activity { get; } = [];
    public List<InsightRow> Sources { get; } = [];
    public List<InsightRow> Devices { get; } = [];
    public List<InsightRow> Languages { get; } = [];
    public List<RealtimeRow> Realtime { get; } = [];
    public List<string> Notices { get; } = [];
}
