using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using WebsiteAnalytics.Models;

namespace WebsiteAnalytics.Services;

public sealed class SettingsStore
{
    public string Root { get; }
    public string DatabasePath { get; }
    public string ImportDescription { get; private set; } = "Existing v2.0 settings";
    private string ConnectionString => new SqliteConnectionStringBuilder { DataSource = DatabasePath, Pooling = false }.ToString();

    public SettingsStore(string? root = null, string? legacyDatabase = null)
    {
        Root = root ?? FindRoot();
        DatabasePath = Path.Combine(Root, "databases", "WebsiteAnalytics.sqlite3");
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        var seedProperties = false;
        if (!System.IO.File.Exists(DatabasePath))
        {
            var legacy = legacyDatabase ?? FindLegacyDatabase(Root);
            if (legacy is not null)
            {
                // SQLite backup includes committed WAL data; the source is opened read-only.
                using var source = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = legacy, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
                source.Open();
                var importPath = DatabasePath + ".import-" + Guid.NewGuid().ToString("N");
                try
                {
                    using (var destination = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource=importPath,Pooling=false }.ToString()))
                    { destination.Open(); source.BackupDatabase(destination); }
                    System.IO.File.Move(importPath,DatabasePath);
                }
                finally { if(System.IO.File.Exists(importPath)) System.IO.File.Delete(importPath); }
                ImportDescription = "Imported v1.0 settings and website properties";
            }
            else { ImportDescription = "New settings — configure your Google connection"; seedProperties=true; }
        }
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS app_settings(setting_name TEXT PRIMARY KEY,setting_value TEXT NOT NULL,setting_group TEXT NOT NULL DEFAULT 'general',description TEXT NOT NULL DEFAULT '',updated_utc TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);
            CREATE TABLE IF NOT EXISTS website_properties(property_key INTEGER PRIMARY KEY AUTOINCREMENT,display_name TEXT NOT NULL,website_address TEXT NOT NULL,ga4_property_id TEXT NOT NULL DEFAULT '',display_color INTEGER NOT NULL,enabled INTEGER NOT NULL DEFAULT 1,display_order INTEGER NOT NULL DEFAULT 0,updated_utc TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);
            """;
        command.ExecuteNonQuery();
        var defaults = new Dictionary<string, string>
        {
            ["schema_version"] = "1", ["default_website_index"] = "0", ["default_date_range_index"] = "2",
            ["refresh_at_startup"] = "1", ["compare_previous_period"] = "1", ["auto_update_enabled"] = "1", ["auto_update_seconds"] = "60",
            ["theme_name"] = "VCL2FMX Blue", ["ga4_auth_method"] = "desktop_oauth", ["ga4_oauth_client_id"] = "", ["ga4_oauth_client_secret"] = "",
            ["ga4_oauth_redirect_port"] = "53682", ["ga4_oauth_scope"] = "https://www.googleapis.com/auth/analytics.readonly", ["ga4_oauth_refresh_token_dpapi"] = ""
        };
        foreach (var entry in defaults)
        {
            command.CommandText = "INSERT OR IGNORE INTO app_settings(setting_name,setting_value) VALUES($name,$value)";
            command.Parameters.Clear(); command.Parameters.AddWithValue("$name", entry.Key); command.Parameters.AddWithValue("$value", entry.Value); command.ExecuteNonQuery();
        }
        if (seedProperties)
        {
            SaveProperties([
                new() { Application="Carillon Bells", Website="https://carillon-bells.github.io", PropertyId="545535056", Color=unchecked((int)0xFFB7791F), Order=0 },
                new() { Application="VCL2FMX", Website="https://vcl2fmx.github.io", PropertyId="545605082", Color=unchecked((int)0xFF1974DF), Order=1 },
                new() { Application="GPS Sync", Website="https://gpssync.github.io", PropertyId="545990914", Color=unchecked((int)0xFF168C8C), Order=2 }
            ]);
        }
        Write("v2_properties_initialized", "1");
        if(root==null)
        {
            using var location=Registry.CurrentUser.CreateSubKey(@"Software\WebsiteAnalytics\Configuration");
            location.SetValue("SettingsRoot",Root,RegistryValueKind.String);
        }
    }

    private SqliteConnection Open() { var connection = new SqliteConnection(ConnectionString); connection.Open(); return connection; }
    public string Read(string name, string fallback = "")
    {
        using var connection = Open(); using var command = connection.CreateCommand();
        command.CommandText = "SELECT setting_value FROM app_settings WHERE setting_name=$name"; command.Parameters.AddWithValue("$name", name);
        return command.ExecuteScalar() as string ?? fallback;
    }
    public int ReadInt(string name, int fallback) => int.TryParse(Read(name), out var value) ? value : fallback;
    public bool ReadBool(string name, bool fallback = true) => Read(name, fallback ? "1" : "0") == "1";
    public void Write(string name, string value)
    {
        using var connection = Open(); using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO app_settings(setting_name,setting_value,setting_group) VALUES($name,$value,'v2') ON CONFLICT(setting_name) DO UPDATE SET setting_value=excluded.setting_value,updated_utc=CURRENT_TIMESTAMP";
        command.Parameters.AddWithValue("$name", name); command.Parameters.AddWithValue("$value", value); command.ExecuteNonQuery();
    }
    public List<WebsiteProperty> LoadProperties()
    {
        using var connection = Open(); using var command = connection.CreateCommand();
        command.CommandText = "SELECT property_key,display_name,website_address,ga4_property_id,display_color,enabled,display_order FROM website_properties ORDER BY display_order,display_name";
        using var reader = command.ExecuteReader(); var properties = new List<WebsiteProperty>();
        while (reader.Read()) properties.Add(new() { Key=reader.GetInt64(0),Application=reader.GetString(1),Website=reader.GetString(2),PropertyId=reader.GetString(3),Color=reader.GetInt64(4),Enabled=reader.GetInt32(5)!=0,Order=reader.GetInt32(6) });
        return properties;
    }
    public void SaveProperties(IEnumerable<WebsiteProperty> properties)
    {
        using var connection = Open(); using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand(); command.Transaction = transaction;
        command.CommandText="DELETE FROM website_properties"; command.ExecuteNonQuery();
        foreach (var property in properties)
        {
            command.CommandText="INSERT INTO website_properties(property_key,display_name,website_address,ga4_property_id,display_color,enabled,display_order) VALUES($key,$name,$url,$id,$color,$enabled,$order)";
            command.Parameters.Clear(); command.Parameters.AddWithValue("$key",property.Key > 0 ? property.Key : DBNull.Value);
            command.Parameters.AddWithValue("$name",property.Application.Trim()); command.Parameters.AddWithValue("$url",property.Website.Trim());
            command.Parameters.AddWithValue("$id",property.PropertyId.Trim()); command.Parameters.AddWithValue("$color",property.Color);
            command.Parameters.AddWithValue("$enabled",property.Enabled?1:0); command.Parameters.AddWithValue("$order",property.Order); command.ExecuteNonQuery();
        }
        transaction.Commit();
    }
    public static string FindRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
            if (System.IO.File.Exists(Path.Combine(folder.FullName,"WebsiteAnalytics.csproj"))) return folder.FullName;
        if(File.Exists(Path.Combine(AppContext.BaseDirectory,"databases","WebsiteAnalytics.sqlite3"))) return AppContext.BaseDirectory;
        using var configuration=Registry.CurrentUser.OpenSubKey(@"Software\WebsiteAnalytics\Configuration");
        if(configuration?.GetValue("SettingsRoot") is string savedRoot && File.Exists(Path.Combine(savedRoot,"databases","WebsiteAnalytics.sqlite3"))) return savedRoot;
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WebsiteAnalytics");
    }
    private static string? FindLegacyDatabase(string root)
    {
        var parent = Directory.GetParent(root)?.FullName;
        if (parent == null) return null;
        var legacyRoot = Path.Combine(parent,"Website Analytics v 1.0");
        var candidates = new[] { Path.Combine(legacyRoot,"databases","WebsiteAnalytics.sqlite3"), Path.Combine(legacyRoot,"bin","Win64","Debug","databases","WebsiteAnalytics.sqlite3"), Path.Combine(legacyRoot,"bin","Win32","Debug","databases","WebsiteAnalytics.sqlite3") };
        return candidates.FirstOrDefault(System.IO.File.Exists);
    }
}
