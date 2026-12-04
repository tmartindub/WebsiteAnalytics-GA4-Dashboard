using System.ComponentModel;
using System.Globalization;

namespace CSharpTranslationComponent.Core;

public sealed record AvailableLanguage(string Code, string NativeName)
{
    public string DisplayName => $"{NativeName} ({Code})";
}

public sealed class LanguageChangingEventArgs(string oldLanguage, string newLanguage) : CancelEventArgs
{
    public string OldLanguage { get; } = oldLanguage;
    public string NewLanguage { get; } = newLanguage;
}

/// <summary>UI-independent localization service. Configure before Initialize; use on its owning thread.</summary>
public sealed class TranslationManager : INotifyPropertyChanged
{
    private Dictionary<string, LanguagePack> packs = new(StringComparer.OrdinalIgnoreCase);
    private LanguagePack? source;
    private LanguagePack? active;
    private ILanguagePreference? preference;
    private bool changing;
    private int ownerThread;
    private string applicationId = "";
    private string sourceLanguage = "en";
    private bool firstRunUsesSystemLanguage = true;
    private bool autoLoadPreferred = true;

    public string ApplicationId { get => applicationId; set { EnsureConfigurable(); applicationId = value; } }
    public string SourceLanguage { get => sourceLanguage; set { EnsureConfigurable(); sourceLanguage = value; } }
    public bool FirstRunUsesSystemLanguage { get => firstRunUsesSystemLanguage; set { EnsureConfigurable(); firstRunUsesSystemLanguage = value; } }
    public bool AutoLoadPreferred { get => autoLoadPreferred; set { EnsureConfigurable(); autoLoadPreferred = value; } }
    public bool IsInitialized => source is not null;
    public string ActiveLanguage => active?.LanguageCode ?? SourceLanguage;
    public bool IsRightToLeft => active?.IsRightToLeft ?? false;
    public IReadOnlyList<AvailableLanguage> AvailableLanguages { get; private set; } = [];
    public string this[string key] => Translate(key);
    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler<LanguageChangingEventArgs>? LanguageChanging;
    public event EventHandler? LanguageChanged;
    public event EventHandler<string>? Diagnostic;

    public void Initialize(IEnumerable<LanguagePack> languagePacks, ILanguagePreference? preferenceStore = null,
        string? systemLanguage = null)
    {
        EnsureConfigurable();
        string sourceCode = LanguagePack.Locale(SourceLanguage);
        var candidates = new Dictionary<string, LanguagePack>(StringComparer.OrdinalIgnoreCase);
        foreach (var pack in languagePacks)
        {
            if (pack.ApplicationId != ApplicationId || pack.SourceLanguage != sourceCode)
                throw new FormatException("Pack application or source language mismatch.");
            if (!candidates.TryAdd(pack.LanguageCode, pack))
                throw new FormatException("Duplicate pack locale.");
        }
        if (!candidates.TryGetValue(sourceCode, out var baseline))
            throw new FormatException("The source language pack is required.");
        if (!baseline.SourceCatalogChecksum.Equals(baseline.ComputeSourceChecksum(), StringComparison.OrdinalIgnoreCase))
            throw new FormatException("The source catalog checksum does not match its contents.");
        foreach (var candidate in candidates.Values)
        {
            if (candidate.CatalogId != baseline.CatalogId
                || !candidate.SourceCatalogChecksum.Equals(baseline.SourceCatalogChecksum, StringComparison.OrdinalIgnoreCase))
                throw new FormatException("Pack catalog mismatch.");
            foreach (var entry in candidate.Strings)
                if (!baseline.Strings.ContainsKey(entry.Key))
                    throw new FormatException("Unknown translated text key.");
            foreach (var entry in candidate.Templates)
                if (!baseline.Templates.TryGetValue(entry.Key, out string? original)
                    || !LanguagePack.TemplateArguments(original).SetEquals(LanguagePack.TemplateArguments(entry.Value)))
                    throw new FormatException("Template key or argument signature mismatch.");
        }
        string? saved = null;
        if (AutoLoadPreferred && preferenceStore is not null)
        {
            try { saved = preferenceStore.Read(); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or FormatException)
            { Diagnostic?.Invoke(this, "Preference could not be read; using source fallback."); saved = sourceCode; }
        }
        packs = candidates;
        source = baseline;
        preference = preferenceStore;
        ownerThread = Environment.CurrentManagedThreadId;
        string requested = saved ?? (FirstRunUsesSystemLanguage
            ? systemLanguage ?? CultureInfo.CurrentUICulture.Name : sourceCode);
        active = Resolve(requested) ?? baseline;
        AvailableLanguages = candidates.Values.OrderBy(pack => pack.NativeName, StringComparer.Ordinal)
            .Select(pack => new AvailableLanguage(pack.LanguageCode, pack.NativeName)).ToArray();
        Notify();
    }

    public bool SelectLanguage(string languageCode)
    {
        EnsureOwnerThread();
        if (changing) throw new InvalidOperationException("A language change is already in progress.");
        var candidate = Resolve(languageCode) ?? source!;
        changing = true;
        try
        {
            // An explicit selection is remembered even if it matches the first-run language.
            var args = new LanguageChangingEventArgs(ActiveLanguage, candidate.LanguageCode);
            LanguageChanging?.Invoke(this, args);
            if (args.Cancel) return false;
            preference?.Write(candidate.LanguageCode);
            if (ReferenceEquals(active, candidate)) return true;
            active = candidate;
            Notify();
            LanguageChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }
        finally { changing = false; }
    }

    public string Translate(string key)
    {
        if (active?.Strings.TryGetValue(key, out string? translated) == true) return translated;
        if (source?.Strings.TryGetValue(key, out string? original) == true)
        {
            Diagnostic?.Invoke(this, $"Source fallback: {key} ({ActiveLanguage}).");
            return original;
        }
        if (IsInitialized) Diagnostic?.Invoke(this, $"Missing text key: {key} ({ActiveLanguage}).");
        return key;
    }

    public string Format(string key, params object?[] arguments)
    {
        if (!IsInitialized) throw new InvalidOperationException("Initialize the manager first.");
        string template;
        if (!active!.Templates.TryGetValue(key, out template!))
        {
            if (!source!.Templates.TryGetValue(key, out template!)) throw new KeyNotFoundException(key);
            Diagnostic?.Invoke(this, $"Source template fallback: {key} ({ActiveLanguage}).");
        }
        return string.Format(CultureInfo.GetCultureInfo(ActiveLanguage), template, arguments);
    }

    private LanguagePack? Resolve(string code)
    {
        try
        {
            var culture = CultureInfo.GetCultureInfo(LanguagePack.Locale(code));
            while (culture.Name.Length > 0)
            {
                if (packs.TryGetValue(culture.Name, out var pack)) return pack;
                culture = culture.Parent;
            }
        }
        catch (FormatException) { }
        return null;
    }

    private void Notify()
    {
        foreach (string name in new[] { "Item[]", nameof(ActiveLanguage), nameof(IsRightToLeft), nameof(AvailableLanguages) })
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    private void EnsureConfigurable()
    {
        if (IsInitialized) throw new InvalidOperationException("Configuration is fixed after initialization.");
    }

    private void EnsureOwnerThread()
    {
        if (!IsInitialized) throw new InvalidOperationException("Initialize the manager first.");
        if (ownerThread != Environment.CurrentManagedThreadId)
            throw new InvalidOperationException("Select the language on the manager's owning UI thread.");
    }
}
