# Website Analytics 2.0 validation

Last changed: December 2, 2026

## Public website and Build 2 release

On December 2, 2026, website-analytics.github.io was published from the website-analytics/website-analytics.github.io repository, main branch and root folder, with HTTPS enforced. The public v2.0-build2 release contains the validated 32-bit and 64-bit installers, both standalone executables and checksums. Portable download filenames now identify x86 or x64; their file content and hashes are unchanged. No application or guide rebuild was performed for publication.

All 19 published page, image, script, stylesheet, guide, license, checksum and sitemap/robots files were retrieved anonymously and matched against the prepared files. Both page navigation paths and fragment targets resolve. All six guide downloads match the reviewed Build 2 documents. Each of the four executable links was checked anonymously for success, matching byte length, Windows executable header and GitHub server SHA256 digest. The release and website checksum copies match.

Live browser review covered both pages, the FAQ and Engineering Guide disclosures, navigation and the floating bilingual language selector. A Hebrew native-name defect was corrected in the existing website selector and verified live. The third-party translation CDN rejects the Python checker with HTTP 403, while the actual live browser loads and opens its language menu correctly. No browser translation selection or application settings were changed. The successful Pages build and complete verification details are recorded in Publication_Validation.json.

The v2.0-csharp-wpf branch was pushed to both the private and public source repositories and selected as their default branch, retaining the historical main branches. The required pre-change ZIP was verified on H: before changes. Its name is WebsiteAnalytics_PrePublication_20261202_142937.zip, with 11,046,642,973 bytes and 1,633 entries. No post-change ZIP was created.

## Build 2 guide and distribution refresh

All three guides now carry the December 1, 2026 date and Build 2 baseline. Fresh live screenshots cover the dashboard, audience cards, location selection and clearing, every report tab, activity details, Properties and the appearance section of Settings. The capture service recovered after the user restored its connection. The original report selection and Activity sorting were restored after capture, and Settings and Properties were closed without saving changes.

Every final PDF page was visually reviewed: 18 User Guide pages, 24 Engineering Guide pages and 24 Quick Start pages. All 142 editable contents entries match the PDF headings and page numbers. The guides embed 17 figures in total. User-facing guides retain the complete setup and operation instructions without programming internals. The current source illustrations, embedded figures and document text were checked for the account identifiers supplied by the owner; neither identifier is present. The Settings illustration excludes all Google connection fields, and the temporary full Settings capture was deleted.

Both Package Studio Pro editions were rebuilt with the six final guide files. Their export archive guide hashes and application payload hashes were verified. The validated Build 2 application binaries remain unchanged, so prior application and installation evidence is retained rather than reported as newly rerun. Both local website installers, all six website guide copies, three website images, download sizes and checksums were refreshed. Nothing was pushed or published.

The required pre-change ZIP is H:\Website Analytics v 2.0 Backups\WebsiteAnalytics_PreBuild2GuideRefresh_20261201_121051.zip. Its verified size is 10,948,718,345 bytes with 1,585 entries.

## Build 2: readable summary cards and version badge

The six audience cards now use size 13 for their headings and supporting notes, matching the main UI text, while totals increase from 18 to 20. Line heights and the three-row card area were adjusted to display all text. The card area is 210 high, the right pane has a minimum width of 380, and the users chart retains its original minimum height of 132. The upper report minimum is 348 and the window minimum height is 824, so the larger cards and chart have enough room. All presentation values remain editable in XAML; no runtime UI construction or new helper code was added.

The version badge is wider and taller and uses size 13 for both VERSION 2.0 and BUILD 2. The existing metadata binding still supplies the build line. The shared counter is now 2, giving Windows and Package Studio Pro version 2.0.0.2. The previously running developer executable was older than the source and showed no build line, so the developer output was rebuilt alongside both standalone editions.

The final 32-bit and 64-bit executables each passed all 30 existing offline checks. Host traces confirm single-file bundle startup, and both normal UI launches silently connected and loaded all six configured applications. The larger card text and version/build badge were reviewed in both editions, with the chart axes and bar visible. The card typography also fit at a 380-wide pane. Final visual evidence is screenshots/dashboard-build2.png. Both self-contained installers were rebuilt, their application and six guide payloads were hash-checked in the export archives, and local website downloads and release labels were refreshed. Prior Build 1 install/uninstall evidence is retained separately rather than claimed as a new Build 2 installation test.

The required full pre-change ZIP is H:\Website Analytics v 2.0 Backups\WebsiteAnalytics_PreReadableCardsAndBuildBadge_20261201_113655.zip (9,183,628,876 bytes; 1,416 entries). Both remotes were fetched before editing; local history was two intentional unpublished commits ahead with no remote-only changes. Nothing was pushed or published. The November 30 guides retain their previously reviewed content; the operating workflow is unchanged by this typography revision.

## Complete first-time setup tutorial

The Quick Start was rewritten again to cover the entire setup from the installer through the first report. Its 15 numbered chapters explain downloading and locating the correct installer, each installation control, choosing or creating a Google account, creating the Analytics account and GA4 property, adding a web data stream, recording the measurement ID and numeric property ID, installing the tag through a website builder or directly in page files, enabling download measurement, and checking collection in Realtime and Tag Assistant.

The Google connection chapters distinguish Personal mode from External/Internal projects, explain enabling Google Analytics Data API, walk through branding, test users, read-only permission and Desktop app credentials, and explain saving the complete client secret at creation. The application chapters identify each Settings and Properties field, browser approval, saving the website, loading a first report, additional sites and common setup failures. Application implementation details are excluded. The final document has 24 pages, three real application screenshots and 52 native contents entries; every rendered page was reviewed, and all cached contents titles and page numbers were compared with PDF heading destinations.

Google steps were checked against current official help and documentation, linked at the relevant procedure. This was documentation work: no Analytics account, Cloud project, OAuth client, consent setting or website tracking installation was changed. Google setup was not reproduced with a new live account. Application controls were checked against the current source, while the application binaries remain the previously validated Build 1 files.

Both Package Studio Pro editions were rebuilt. Each export archive's six guide files and application payload were hash-checked; the website contains matching installer and Quick Start copies, with refreshed download checksums. Prior application/install/uninstall checks remain prior evidence and were not repeated for this document revision. Website appearance and copy were left for the owner's ongoing review; installer size labels were refreshed where needed.

The required complete pre-change ZIP is H:\Website Analytics v 2.0 Backups\WebsiteAnalytics_PreCompleteSetupTutorial_20261130_211950.zip (9,181,703,632 bytes; 1,395 entries). A failed incomplete ZIP from this attempt was identified as disposable and removed. Nothing was pushed, uploaded, deployed or published.

## Quick Start rewrite and local website review

The Quick Start now introduces obtaining the program before installation. It explains Windows edition selection, exact download filenames, the Downloads folder, the actual Package Studio Pro controls, Google access preparation, adding a property, the first report and everyday operation. Its optional final chapter walks through obtaining Google connection details. The narrative is written for first-time users and contains no application implementation details. All 13 rendered pages, three screenshots and 21 editable contents entries were reviewed; cached contents page numbers match PDF heading destinations.

Both architecture packages were rebuilt with the six current guide files. Their export archive payloads match the guide hashes, and the portable application hashes remain unchanged from the prior validated Build 1 release. Previous application regression and isolated install/uninstall evidence is retained as prior evidence; those checks were not rerun for this documentation-only revision.

The local website/index.html and website/downloads.html follow the existing Carillon Bells v9 / GPS Synch v2 navy, orange and white presentation. They include real screenshots, both installer editions, both portable programs, all guides, local file checksums, product-name translation protection and the shared GTranslate selector. Local links and section targets were checked. The pages were reviewed in the default browser viewport and at a 390-pixel viewport without horizontal overflow, and the FAQ disclosure was exercised. Lazy-loaded screenshots load as they enter view. The temporary viewport override was reset.

Nothing was uploaded, deployed, published or pushed to GitHub. The site has noindex metadata and remains a local review folder. Large binaries remain in that folder but are ignored by Git. The required pre-change ZIP is H:\Website Analytics v 2.0 Backups\WebsiteAnalytics_PreQuickStartAndWebsite_20261130_204020.zip. website/review-manifest.json records the download hashes and local checks.

## Version 2.0 Build 1 and automatic Google renewal

Build numbering begins at 1 rather than estimating previously unnumbered builds. The header shows BUILD 1 directly below VERSION 2.0. WebsiteAnalytics.csproj owns the shared release number; generated assembly metadata supplies the badge, both Windows executables have file version 2.0.0.1, and the Package Studio Pro script verifies that version before assigning it to each installer. The x86 and x64 editions use the same release number.

Routine access-token renewal and a forced refresh after an initial GA4 401 were already automatic. The current change permits an enabled automatic-update timer to retry after a temporary initial renewal failure, even before an access token has been obtained. Explicit authorization-required failures pause automatic attempts. A successful token exchange clears that state, and any replacement refresh token is protected and saved. Realtime and location failures now propagate or display the reconnect requirement instead of presenting a misleading connected status.

Google-required sign-in and consent remain user actions. External projects in Google's Testing mode can issue refresh tokens that expire after seven days; this project's Google publishing status was not inspected or changed. The reference is https://developers.google.com/identity/protocols/oauth2. No consent-screen automation was added.

Both self-contained architectures passed 30 offline checks. The eight added cases cover saved authorization before the first successful connection, temporary renewal failure and recovery, invalid_grant retry suppression, recovery after resetting connection state, refresh-token replacement, concurrent callers sharing one renewal, and proactive renewal near expiry. Existing migration, DPAPI, request and report checks remain included. Normal 64-bit startup silently reconnected and loaded all six configured applications without Google browser sign-in.

The Engineering Guide was updated for the authorization state, shared build counter and dual-architecture distribution. Its 24 pages were rendered with LibreOffice and reviewed, and all 56 contents entries were checked against PDF heading pages. The User Guide and Quick Start remain unchanged. Both updated installers are validated with isolated installation, payload verification, file-version and executable-hash checks, and uninstallation; Distribution_Validation.json records final artifact evidence and scope.

The pre-change full-project ZIP is H:\Website Analytics v 2.0 Backups\WebsiteAnalytics_PreAuthorizationAndBuildNumber_20261130_195517.zip. No post-change ZIP was created.

## Windows 32-bit and 64-bit editions

Self-contained editions are published under `bin\Standalone\win-x86` and `bin\Standalone\win-x64`. Each folder contains one `WebsiteAnalytics.exe` with its matching .NET, SQLite and fixed WebView2 components. The publish and Package Studio Pro scripts accept `-Architecture x86` or `-Architecture x64`; omitting the argument retains the x64 default. The launch command selects the edition for the Windows architecture. Browser caches are separated by version and architecture, while existing settings continue to use the same Windows-account configuration location. Both registry views were checked and resolved the existing project root.

Both standalone EXEs passed all 22 offline regression checks with installed .NET lookup disabled, and their host traces identified self-contained execution. EXE-only copies outside the project opened the dashboard and HTML Settings using the respective bundled x86 and x64 browsers. PE headers were checked for each app and browser. The x86 executable was exercised on this Windows 11 x64 computer through Windows compatibility support; a native 32-bit Windows computer or VM was not available.

Matching Package Studio Pro projects are retained under `source distributions`. Their installers and complete export ZIPs are in `export\PackageStudioPro-2.0-win-x86` and `export\PackageStudioPro-2.0-win-x64`. The editions have distinct product names, installation folders and shortcuts. The x86 package does not require 64-bit Windows; the x64 package retains its architecture check. The common Package Studio Pro installer engine is itself 32-bit, so the x86 setup can run on 32-bit Windows. No separate .NET or WebView2 installer is required.

Both packages passed isolated installation, verification of all ten payload files, executable hash comparison and uninstallation. Each contains all six final guide files. Embedded payload and export ZIP integrity checks passed; no live settings database or credentials are included. `Distribution_Validation.json` records both editions' sizes, hashes and review limits. The Quick Start was updated with edition-selection instructions, its seven pages were rendered and reviewed, and the contents page references remained correct.

The pre-change full-project ZIP is `H:\Website Analytics v 2.0 Backups\WebsiteAnalytics_PreDualArchitecture_20261130_193602.zip`. No post-change ZIP was created.

## User Guide redesign and Quick Start

The User Guide was rewritten for everyday operation, with a welcome, guided first session, introductions to each reporting task and practical explanations of results. Programming, framework, storage, authorization internals and developer backup procedures were removed. Necessary setup field labels are retained with plain-language instructions. Application source and the existing Engineering Guide are unchanged.

The revised User Guide has 17 pages and ten figures. The separate Quick Start Guide has seven pages, including its cover and contents, and two figures. It follows installation, Google access, sign-in, application setup, the first report and common controls. Initial Google setup instructions were checked against current official Google documentation. Both guides have editable contents fields, heading bookmarks, verified page references and companion PDFs exported with LibreOffice. Every rendered page was visually reviewed. Packaging now includes all three guides in both formats and a Quick Start shortcut.

The refreshed Package Studio Pro setup passed isolated installation, verification of all ten payload files and uninstallation. Its six guide files match the final deliverables, the embedded executable retains its prior hash, and the complete export ZIP contains the matching setup. The package defines four shortcuts, including Quick Start. The pre-change full-project ZIP is `H:\Website Analytics v 2.0 Backups\WebsiteAnalytics_PreUserGuideRewrite_20261130_191437.zip`. Application regression tests were not rerun for this documentation-only revision; the existing executable is unchanged.

## Standalone executable and Package Studio Pro distribution

The current distribution is a Windows x64 self-contained single EXE. The publish profile embeds .NET, native dependencies, local HTML, Help and the fixed WebView2 runtime, with trimming disabled for WPF. No separate .NET or WebView2 installation is required. The launch script now opens `bin\Standalone\win-x64\WebsiteAnalytics.exe`. The earlier framework-dependent build section below records a historical milestone.

The final publish completed without compiler warnings or errors, and all 22 offline regression checks passed. Host tracing confirmed self-contained execution with installed .NET lookup disabled. An EXE-only copy outside the project started successfully, displayed HTML using its included browser and reused the existing project settings database. Configuration discovery preserves project and executable-adjacent databases, then uses the current user's recorded settings path before creating a new LocalAppData database. The registry value stores only that path. The empty Activity overlay was removed and the updated Realtime illustration was reviewed.

Package Studio Pro built an embedded-payload setup containing the executable, four guide files, license, third-party notices and distribution instructions. Its safety report passed. A separate test destination exercised installation, verification of every payload file, comparison of the installed executable hash, and uninstallation. The final setup's embedded executable and the setup inside the complete export ZIP were compared by SHA-256. No user database or authorization token is included in the package. The installer is unsigned.

The User and Engineering Guides were updated, exported with LibreOffice and visually reviewed. Editable contents fields and PDF heading pagination were checked. `Documentation_Validation.json` records the guide checks; `Distribution_Validation.json` records final distribution hashes and validation limits. Testing used this Windows 11 computer, rather than a separate clean Windows virtual machine; the Windows 10 browser permission branch was reviewed against Microsoft's deployment instructions but was not executed here.

The pre-change ZIP is `H:\Website Analytics v 2.0 Backups\WebsiteAnalytics_PreSelfContained_20261130_184004.zip`. No post-change backup was created.

## Location toggle and full documentation

The current revision handles a second left click on the selected geography row before the normal DataGrid selection handler. The click clears the location context, cancels a pending location request and restores the full Activity report. Header and scrollbar interactions do not resolve to a DataGridRow. Live review selected Flint Hill, verified the location-specific results, then clicked the same highlighted row and verified that the broad activity list returned without a new full report request.

The current Release build succeeded. NuGet reported NU1900 because its online package vulnerability-data endpoint was unavailable; the compiler reported no errors. This should not be described as a successful online vulnerability audit.

The source-based User Guide contains 18 pages and ten figures, and the Engineering Guide contains 23 pages and four figures. Both are delivered as DOCX and PDF, with title pages, last-changed dates, native editable TOC fields, heading bookmarks, populated page references and page numbering. The PDF exports were rendered with LibreOffice and reviewed page by page; the final PDF heading pages were compared with the cached DOCX contents entries. Connection fields were excluded from the Settings illustration.

The documentation builder and retained pagination map support later maintenance. Temporary rendering output, package dependencies and the unused LibreOffice automation probe were removed after verification. The pre-change ZIP was saved to H: before editing; no post-change ZIP was requested or created. The sections below retain earlier milestone evidence and should not be read as a description of every current layout detail.

## Dashboard refinement review

The revised layout places compact cards and the smaller users chart in a right-hand rail beside the location grid, leaving both grids more vertical space. Country, region/state and city have wider flexible columns; previously saved narrow location widths are retained in settings but are not reapplied to the new layout. At the current maximized display, eight location rows and seven activity rows were visible during live review, compared with approximately three and five previously; wrapping and window size affect the exact count.

The Update button rotates and displays Getting data throughout asynchronous retrieval. Its state resets in the existing finally path after success, failure or cancellation. Chart tick tests cover small and large counts and require whole-number user ticks.

Application dialogs now use local HTML through WebView2: details, expanded tables, status, Settings, Properties and errors. Activity rows have a single-click action, hand cursor, tooltip and visible footer instruction. The HTML close message was exercised successfully. Dynamic report values are HTML-encoded; embedded scripts use a per-document nonce, external navigation is blocked, and WebView2 runs InPrivate with password saving disabled. No report HTML is written to disk.

The HTML Settings palette picker includes the default orange/blue choice and all thirteen named Carillon v9 palettes. Midnight Copper preview and saving were exercised, and the dashboard adopted the saved colors. Palette-specific text contrast is selected for accent buttons; native checkbox and search text follow the palette. The default appearance is restored after testing.

Twenty-two offline checks passed after the update, including the previous migration checks plus integer chart ticks, HTML escaping and palette catalog compatibility. The original v1.0 database remained byte-for-byte unchanged. A pre-change ZIP was saved to the requested H: backup folder before edits.

## Build

Release solution build completed with zero warnings and zero errors using .NET SDK 9.0.321 and the installed Windows Desktop 9.0.23 runtime. The application is framework-dependent and targets Windows x64/AnyCPU on this computer. The launch script opens the Release executable.

## Settings compatibility

Automated validation passed for every original v1.0 setting value and every website property field, including stable keys, names, addresses, GA4 IDs, signed ARGB colors, enabled flags and display order. Six existing enabled application definitions were imported. Unknown settings are retained because migration uses SQLite's complete database backup API rather than a selected-field export.

The source connection is read-only. A SHA-256 comparison confirmed the original v1.0 database remained byte-for-byte unchanged. Import is completed to a temporary database before the v2.0 database is installed. Existing v2.0 settings are never reimported or overwritten at startup. Intentionally empty property lists remain empty after migration and restart.

The existing Delphi refresh-token format decrypted successfully with .NET DPAPI under the current Windows profile. Saved authorization refreshed successfully against Google without browser sign-in. Credential values were not written to validation output or committed to Git.

## Report handling

Nineteen offline checks passed: date boundaries, equal-length previous periods, exact event filters, historical pagination, realtime request fields, DPAPI compatibility, complete settings/property preservation, empty-list preservation, application identity, file categorization, cancellation, and simulated 401/429 recovery followed by multiple report pages without duplicate rows.

Live checks passed for all six enabled applications. Summary, trend, previous-period, geography, page views, downloads, outbound clicks, other events, sources, devices, languages, and realtime requests returned successfully without GA4 reporting notices. Both America/New_York and America/Los_Angeles property timezones were returned and handled.

The running dashboard was also checked against Today and Last 7 days, including real installer and document download rows with filenames and destination URLs. Totals are queried separately from detail lists. Cross-property results preserve their originating application instead of merging matching paths.

## Desktop review

The actual WPF dashboard was inspected on the current Windows display. Cards fit in one row, location and activity fields have separate spacing, long titles and filenames wrap, and the top pages/downloads graph is absent. The users-over-time chart remains. Traffic-source navigation, activity filters, download row details and expanded report windows were exercised. The final layout uses separate row-detail windows and maximized table expansion so details do not consume the dashboard's grid height. Divider controls allow the reporting areas to be resized.

The original Today reporting default was restored after seven-day testing. Validation scratch databases were deleted automatically. Local validation output is ignored by Git and is disposable; this document retains the validation record without publishing analytics rows or credentials.

## Review limits

New browser-consent sign-in was not exercised because the existing saved authorization worked. The GTranslate help widget requires an internet connection. Multiple monitor/DPI combinations and long-duration operation have not been exhaustively tested. Filename and download detail depend on events collected by the websites; a link click is not confirmation of a completed transfer or installation. Product identity is the configured application/site for a property; cross-product destinations are shown rather than guessed.

## Backup

A full pre-change ZIP of the v1.0 project, including its existing local files and Git history, was created on the requested H: drive before implementation. No post-change ZIP was created. Source changes use a separate v2.0-csharp-wpf branch in the existing private and public repositories; the Delphi checkout and existing remote branches are preserved.
