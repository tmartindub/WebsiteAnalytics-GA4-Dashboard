using System.Collections.Frozen;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CSharpTranslationComponent.Core;

/// <summary>A validated, immutable WPF pack. This is not a Delphi pack reader.</summary>
public sealed class LanguagePack
{
    public const int MaximumBytes = 4 * 1024 * 1024;
    public string ApplicationId { get; }
    public string CatalogId { get; }
    public string SourceCatalogChecksum { get; }
    public string SourceLanguage { get; }
    public string LanguageCode { get; }
    public string NativeName { get; }
    public bool IsRightToLeft { get; }
    public FrozenDictionary<string, string> Strings { get; }
    public FrozenDictionary<string, string> Templates { get; }

    private LanguagePack(JsonElement root)
    {
        if (root.GetProperty("schemaVersion").GetInt32() != 1)
            throw new FormatException("Unsupported WPF pack version.");
        if (RequiredText(root, "framework") != "WPF")
            throw new FormatException("Expected a WPF pack.");
        ApplicationId = RequiredText(root, "applicationId");
        CatalogId = RequiredText(root, "catalogId");
        SourceCatalogChecksum = RequiredText(root, "sourceCatalogChecksum");
        if (SourceCatalogChecksum.Length != 64 || !SourceCatalogChecksum.All(char.IsAsciiHexDigit))
            throw new FormatException("Source catalog checksum must be SHA-256 hex.");
        SourceLanguage = Locale(RequiredText(root, "sourceLanguage"));
        LanguageCode = Locale(RequiredText(root, "languageCode"));
        NativeName = RequiredText(root, "nativeName");
        string direction = RequiredText(root, "direction");
        if (direction is not ("ltr" or "rtl"))
            throw new FormatException("Direction must be ltr or rtl.");
        IsRightToLeft = direction == "rtl";
        if (IsRightToLeft != CultureInfo.GetCultureInfo(LanguageCode).TextInfo.IsRightToLeft)
            throw new FormatException("Direction does not match the pack culture.");
        Strings = ReadEntries(root.GetProperty("strings"));
        Templates = ReadEntries(root.GetProperty("templates"));
        if (Strings.Keys.Intersect(Templates.Keys, StringComparer.Ordinal).Any())
            throw new FormatException("A key cannot be both text and a template.");
        foreach (string template in Templates.Values)
            TemplateArguments(template);
    }

    public static LanguagePack Load(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length > MaximumBytes)
            throw new FormatException("Language pack exceeds the size limit.");
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int count;
        while ((count = stream.Read(chunk)) != 0)
        {
            if (buffer.Length + count > MaximumBytes)
                throw new FormatException("Language pack exceeds the size limit.");
            buffer.Write(chunk, 0, count);
        }
        var bytes = buffer.ToArray();
        int offset = bytes.Length >= 3 && bytes[0] == 0xef && bytes[1] == 0xbb && bytes[2] == 0xbf ? 3 : 0;
        try { return Parse(new UTF8Encoding(false, true).GetString(bytes, offset, bytes.Length - offset)); }
        catch (DecoderFallbackException error) { throw new FormatException("Language pack is not valid UTF-8.", error); }
    }

    public static LanguagePack Parse(string json)
    {
        if (Encoding.UTF8.GetByteCount(json) > MaximumBytes)
            throw new FormatException("Language pack exceeds the size limit.");
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8 });
            RejectDuplicates(document.RootElement);
            var allowed = new HashSet<string>(StringComparer.Ordinal)
            {
                "schemaVersion", "framework", "applicationId", "catalogId", "sourceCatalogChecksum", "sourceLanguage",
                "languageCode", "nativeName", "direction", "strings", "templates"
            };
            foreach (var property in document.RootElement.EnumerateObject())
                if (!allowed.Remove(property.Name))
                    throw new FormatException($"Unsupported pack field: {property.Name}.");
            if (allowed.Count != 0)
                throw new FormatException("Language pack is missing required fields.");
            return new LanguagePack(document.RootElement);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException
                                     or KeyNotFoundException or ArgumentException or OverflowException)
        {
            throw new FormatException("Invalid language pack structure or value.", error);
        }
    }

    internal static string Locale(string code)
    {
        // Reject synthetic ICU locale names and invariant culture; accept installed .NET cultures.
        var culture = CultureInfo.GetCultures(CultureTypes.NeutralCultures | CultureTypes.SpecificCultures)
            .FirstOrDefault(candidate => candidate.Name.Equals(code, StringComparison.OrdinalIgnoreCase));
        if (culture is null || culture.Name.Length == 0)
            throw new FormatException("Unsupported language code.");
        return culture.Name;
    }

    /// <summary>SHA-256 of length-prefixed, ordinally sorted source entries. Call on the source pack.</summary>
    public string ComputeSourceChecksum()
    {
        using var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer, Encoding.UTF8, leaveOpen: true))
        {
            foreach (var section in new[] { Strings, Templates })
            {
                writer.Write(section.Count);
                foreach (var entry in section.OrderBy(entry => entry.Key, StringComparer.Ordinal))
                {
                    writer.Write(entry.Key);
                    writer.Write(entry.Value);
                }
            }
        }
        return Convert.ToHexStringLower(SHA256.HashData(buffer.ToArray()));
    }

    internal static HashSet<int> TemplateArguments(string template)
    {
        var parsed = System.Text.CompositeFormat.Parse(template);
        if (parsed.MinimumArgumentCount > 32)
            throw new FormatException("Templates support argument indexes 0 through 31.");
        var indexes = new HashSet<int>();
        for (int position = 0; position < template.Length; position++)
        {
            if (template[position] != '{') continue;
            if (position + 1 < template.Length && template[position + 1] == '{')
            {
                position++;
                continue;
            }
            int start = ++position;
            while (position < template.Length && char.IsAsciiDigit(template[position])) position++;
            indexes.Add(int.Parse(template.AsSpan(start, position - start), CultureInfo.InvariantCulture));
            while (position < template.Length && template[position] != '}') position++;
        }
        return indexes;
    }

    private static string RequiredText(JsonElement element, string name)
    {
        string? value = element.GetProperty(name).GetString();
        if (string.IsNullOrWhiteSpace(value) || value.Length > 256)
            throw new FormatException($"Invalid {name}.");
        return value;
    }

    private static FrozenDictionary<string, string> ReadEntries(JsonElement element)
    {
        var entries = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            string? value = property.Value.GetString();
            if (entries.Count >= 10000 || string.IsNullOrWhiteSpace(property.Name)
                || property.Name.Length > 256 || value is null || value.Length > 16384)
                throw new FormatException("Invalid translation entry or entry limit exceeded.");
            entries.Add(property.Name, value);
        }
        return entries.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static void RejectDuplicates(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                if (!names.Add(property.Name)) throw new FormatException("Duplicate JSON property.");
                RejectDuplicates(property.Value);
            }
        }
    }
}
