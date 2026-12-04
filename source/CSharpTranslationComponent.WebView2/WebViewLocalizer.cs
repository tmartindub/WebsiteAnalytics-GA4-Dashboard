using System.Text.Json;
using CSharpTranslationComponent.Core;
using Microsoft.Web.WebView2.Core;

namespace CSharpTranslationComponent.WebView2;

/// <summary>Updates explicitly keyed local HTML without replacing forms, data or documents.</summary>
public sealed class WebViewLocalizer : IDisposable
{
    private readonly Microsoft.Web.WebView2.Wpf.WebView2 view;
    private readonly TranslationManager manager;
    private readonly string[] keys;
    private readonly SemaphoreSlim updateGate = new(1, 1);
    private bool disposed;

    public event EventHandler<string>? Diagnostic;

    public WebViewLocalizer(Microsoft.Web.WebView2.Wpf.WebView2 view, TranslationManager manager, IEnumerable<string> textKeys)
    {
        view.Dispatcher.VerifyAccess();
        if (!manager.IsInitialized || view.CoreWebView2 is null)
            throw new InvalidOperationException("Initialize the manager and browser before attaching localization.");
        this.view = view;
        this.manager = manager;
        keys = textKeys.Distinct(StringComparer.Ordinal).ToArray();
        manager.LanguageChanged += OnLanguageChanged;
        view.NavigationCompleted += OnNavigationCompleted;
    }

    /// <summary>The host includes this script in its existing nonce-authorized local document.</summary>
    public static string BootstrapScript => """
        (() => {
          let current = null, queued = false;
          const own = (object, key) => Object.prototype.hasOwnProperty.call(object, key);
          function refresh() {
            if (!current) return;
            document.documentElement.lang = current.language;
            document.documentElement.dir = current.direction;
            for (const node of document.querySelectorAll('[data-l10n],[data-l10n-title],[data-l10n-placeholder],[data-l10n-aria-label]')) {
              if (node.closest('[translate="no"],.notranslate,script,style,[contenteditable]:not([contenteditable="false"])')) continue;
              const key = node.getAttribute('data-l10n');
              if (key && own(current.text, key) && !node.matches('input,textarea,select') && node.children.length === 0 && node.textContent !== current.text[key])
                node.textContent = current.text[key];
              for (const attribute of ['title', 'placeholder', 'aria-label']) {
                const attributeKey = node.getAttribute('data-l10n-' + attribute);
                if (attributeKey && own(current.text, attributeKey) && node.getAttribute(attribute) !== current.text[attributeKey])
                  node.setAttribute(attribute, current.text[attributeKey]);
              }
            }
          }
          window.csharpLocalization = {
            apply(snapshot) { current = snapshot; refresh(); return true; },
            refresh
          };
          new MutationObserver(() => {
            if (queued) return;
            queued = true;
            queueMicrotask(() => { queued = false; refresh(); });
          }).observe(document.documentElement, {childList:true, subtree:true});
        })();
        """;

    public async Task RefreshAsync()
    {
        view.Dispatcher.VerifyAccess();
        if (disposed) return;
        await updateGate.WaitAsync();
        try
        {
            if (disposed || view.CoreWebView2 is null) return;
            // Local documents only. Hosts must retain their navigation and CSP restrictions.
            if (view.CoreWebView2.Source != "about:blank")
                throw new InvalidOperationException("Localization is restricted to the host's local about:blank document.");
            var snapshot = new
            {
                language = manager.ActiveLanguage,
                direction = manager.IsRightToLeft ? "rtl" : "ltr",
                text = keys.ToDictionary(key => key, key => manager[key], StringComparer.Ordinal)
            };
            string result = await view.ExecuteScriptAsync(
                "Boolean(window.csharpLocalization && window.csharpLocalization.apply(JSON.parse(" + JsonSerializer.Serialize(JsonSerializer.Serialize(snapshot)) + ")))");
            if (!disposed && result != "true")
                throw new InvalidOperationException("The local document has not installed the localization bootstrap script.");
        }
        finally { updateGate.Release(); }
    }

    private async void OnLanguageChanged(object? sender, EventArgs e) => await RefreshAndReportAsync();
    private async void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (e.IsSuccess) await RefreshAndReportAsync();
    }

    private async Task RefreshAndReportAsync()
    {
        try { await RefreshAsync(); }
        catch (Exception error) when (error is InvalidOperationException or System.Runtime.InteropServices.COMException)
        { if (!disposed) Diagnostic?.Invoke(this, "HTML localization failed: " + error.GetType().Name); }
    }

    public void Dispose()
    {
        view.Dispatcher.VerifyAccess();
        if (disposed) return;
        disposed = true;
        manager.LanguageChanged -= OnLanguageChanged;
        view.NavigationCompleted -= OnNavigationCompleted;
        // A queued/in-flight update may still release this gate; do not dispose it prematurely.
    }
}
