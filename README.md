# Website Analytics 2.0

Experimental C# / WPF desktop dashboard for Google Analytics 4. Uses the established orange and blue palette and preserves the v1.0 settings and application/property definitions.

The public website is [website-analytics.github.io](https://website-analytics.github.io/). The [Downloads page](https://website-analytics.github.io/downloads.html) provides both self-contained Windows editions and the illustrated guides. Build 2 executable downloads are hosted as [GitHub Release assets](https://github.com/website-analytics/website-analytics.github.io/releases/tag/v2.0-build2).

## Run

For distribution, run `bin/Standalone/win-x86/WebsiteAnalytics.exe` for 32-bit Windows or `bin/Standalone/win-x64/WebsiteAnalytics.exe` for 64-bit Windows. Both executables include matching .NET, native SQLite, HTML/help assets and fixed WebView2 runtimes; users do not install these prerequisites separately. The first HTML window automatically prepares its included browser components in an architecture-specific Local AppData cache. Google authorization and internet access are still needed for analytics.

`tools/publish-standalone.ps1 -Architecture x86` or `-Architecture x64` downloads Microsoft's matching fixed WebView2 runtime and publishes the single-file application. `tools/build-package.ps1` accepts the same architecture argument and creates complete Package Studio Pro setups under `export/PackageStudioPro-2.0-win-x86` and `export/PackageStudioPro-2.0-win-x64`, with matching authoring projects under `source distributions`. Each installer includes the illustrated User Guide, Quick Start Guide and Engineering Guide in DOCX and PDF, license notices and edition-specific shortcuts. It contains no user settings or credentials. The editions have distinct installation folders and share the existing configuration for the Windows account. Omitting the argument defaults to x64.

`Launch Website Analytics.cmd` selects the standalone edition for the Windows architecture. `bin/Release/net9.0-windows/WebsiteAnalytics.exe` remains the developer-build entry point. An ordinary developer build can use the installed .NET and WebView2 runtimes; the standalone publish profile bundles them for users.

On first launch, v2.0 imports the neighboring `Website Analytics v 1.0/databases/WebsiteAnalytics.sqlite3` using SQLite's backup API with a read-only source connection. All tables, settings, property keys, names, addresses, IDs, colors, enabled states, and order are retained. The destination is `databases/WebsiteAnalytics.sqlite3` in this project. Subsequent changes affect v2.0 only. Keep this database private; it contains OAuth setup values and a Windows-DPAPI-protected refresh token.

## Dashboard

The header displays Version 2.0 with Build 2 beneath it in an enlarged badge. Summary-card headings and notes use the main UI size of 13, with larger 20-size totals. The shared release counter is `BuildNumber` in `WebsiteAnalytics.csproj`; increment it once per approved release before publishing both architectures. It supplies assembly metadata, Windows file version and the installer version. The package script rejects an executable whose build does not match the project.

Saved Google authorization normally renews access tokens automatically, including one forced renewal after a rejected GA4 access token. When automatic updates are enabled, a temporary initial connection failure remains eligible for retry at the next interval. Authorization-required errors pause that retry until the connection is restored; Google sign-in and consent remain user actions when Google expires or revokes permission. A project still in Google's external Testing mode can require renewed consent after seven days.

- Six compact summary cards and a small users chart sit beside the larger location grid, leaving more vertical space for both grids. Country, region/state and city receive the majority of the location grid width.
- Application identity is retained in geography, activity, source, device, language, and realtime rows. Identical paths on different websites remain distinct.
- Daily users graph remains with whole-number user-axis ticks; the top pages/downloads graph is removed. The update button rotates and reads “Getting data…” throughout retrieval, stopping on success, error or cancellation.
- Activity has exact page-view, file-download and outbound-click reports plus other collected events, filename, originating page, and destination. Search, filters, sortable/resizable columns, a separate Row details window and a maximized expanded table support long values. Drag the dividers to adjust the reporting areas.
- Existing date ranges, previous-period comparison, automatic update setting and interval are preserved. Realtime follows the interval; historical reports refresh every five minutes or longer, or immediately using Update.
- Live report data is memory-only. Settings are persisted in SQLite. Credentials and databases are excluded from Git.
- All application dialogs use local HTML in WebView2, including activity details, expanded reports, Data status, Properties, Settings and error messages. Click an activity row to open its compact details; the footer hint, hand cursor, tooltip and Row details button make this discoverable. Details fit their content and include HTML Close buttons. Expanded tables support search and heading-based sorting.
- Settings provides the original orange/blue theme plus thirteen palettes from Carillon Bells v9, with a live HTML preview and persisted selection. Cancel leaves the stored selection unchanged. Properties retains application colors and includes a color picker.
- HTML dialogs run in an InPrivate WebView2 profile with local encoded content, blocked external navigation, disabled password saving and no external scripts. The generated WebView2 profile folder is ignored by Git. Help opens the local HTML reference; its GTranslate widget requires an internet connection.

## Interpretation

Users are GA4 `activeUsers`, consistent with v1.0. Combined users are a sum across properties and can count the same person more than once. Users in daily or detail rows are not additive. Download clicks are not confirmed transfers or installations; archives are not assumed to be application installers. The Application column identifies the configured application/site associated with a property. A cross-product link remains attributed to its originating property, with the destination shown explicitly; no guessed product attribution is performed.

Realtime uses the rolling 30-minute API window. Historical data can be delayed. Property timezones come from GA4 response metadata. A zero is distinct from an unavailable total (shown as an em dash). Data status lists failures, incomplete data notices and property timezones. No exact last-visitor timestamp or inferred historical “last location” is displayed.

## Build and validate

Use `tools/build.ps1` with the installed .NET 9 SDK. The project uses `Microsoft.Data.Sqlite` 9.0.8 and `Microsoft.Web.WebView2` 1.0.4370.26. Example:

```powershell
dotnet build WebsiteAnalytics.csproj -c Release -p:MSBuildEnableWorkloadResolver=false
```

The built executable accepts `--no-startup-auth` for offline visual inspection and `--self-test` for migration, token-format, date and request validation. Add `--live-test` to verify all enabled v1.0 properties using existing authorization; this does not initiate browser sign-in. Output defaults to ignored `tools/validation-output/results.json`. Scratch databases are deleted after testing. Validation never writes the v1.0 database. See `docs/guides/Validation.md` for the review record.

Source is backed up on the `v2.0-csharp-wpf` branch of the existing private and public repositories. Main branches and the Delphi checkout are not replaced. Never commit local settings, credentials, private screenshots or analytics results.
