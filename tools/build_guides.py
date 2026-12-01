"""Build the source-based v2 guides. Use the project owner's Python 3.13 runtime.

Requires python-docx and Pillow. Update the live TOC in LibreOffice before PDF export.
Screenshots under docs/guides/screenshots are captured from the application.
"""
from pathlib import Path
import json
import re
from docx import Document
from docx.shared import Inches, Pt, RGBColor
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.enum.text import WD_TAB_ALIGNMENT, WD_TAB_LEADER
from docx.enum.style import WD_STYLE_TYPE
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from PIL import Image

ROOT=Path(__file__).resolve().parent.parent
OUT=ROOT/'docs'/'guides'
SHOTS=OUT/'screenshots'
DATE='November 30, 2026'

USER=r'''
# Using Website Analytics 2.0
Website Analytics 2.0 brings the Google Analytics 4 reports for your configured applications and websites into one Windows dashboard. It helps you see which products attract attention, where activity originates, which pages people view, and which download or outbound links they click. The application reads reports from Google; it does not install tracking on your websites or reconstruct information that was never collected.

This guide describes the C# and Windows Presentation Foundation version as reviewed on November 30, 2026. It includes the lighter grid highlights, remembered sorting for every report tab, and location-linked activity. Clicking an already highlighted location now clears that selection and returns the lower Activity grid to its normal, all-location view. The separate All locations button remains available for the same purpose.

Read the next two chapters when starting the application for the first time. The reporting chapters explain what each number means and how the different controls affect the view. The troubleshooting chapter is organized around visible symptoms so that you can find a useful next step without needing to understand the implementation.

## What the numbers represent
The reports contain grouped analytics, rather than a list of identifiable people or a chronological record of individual visits. A location row combines activity for one configured application and one country, region and city. An Activity row combines an application, action and related page or link information. The same person can contribute to several rows, which means that adding row-level user counts does not reliably produce a distinct visitor total.

Screenshots in this guide were taken from the running application using the Warm Parchment palette. The reporting examples use Carillon Bells and a seven-day period so that the different controls can be illustrated with readable data. Your current totals, palette, selected application and reporting dates may differ. Connection fields are deliberately excluded from the Settings illustration.

!figure dashboard.png|The main dashboard places location information on the left, compact summary cards and a users chart on the right, and the report tabs below.

# Starting and selecting a report
## Opening the application
For the standalone distribution, run WebsiteAnalytics.exe from the supplied portable output or use the application shortcut after running the Package Studio Pro setup. The standalone executable includes the .NET desktop runtime, SQLite library, dialog and help files, and a fixed Microsoft WebView2 runtime. You do not need to install .NET or WebView2 separately. Windows 10 or later on a 64-bit Windows system is required.

The first HTML window automatically prepares its included browser components under Local AppData and displays a preparation message while it works. Later launches reuse those versioned files. The Package Studio Pro installer includes the application, both guides in Word and PDF formats, license information and shortcuts. Launch Website Analytics.cmd in the project folder starts the standalone executable.

When startup retrieval is enabled, the application attempts to reuse its saved Google authorization and load the selected report automatically. A saved authorization can work without opening a browser, provided that the encrypted token is available under the same Windows profile. If the connection cannot be established, the dashboard displays a status message and keeps your saved application definitions.

The first launch of a new v2 settings database can import the neighboring v1.0 database. Existing v2 settings take precedence once that database has been created. This prevents ordinary startup from replacing later v2 choices with the older configuration. The original v1.0 database is opened read-only during import and is not used as the destination for v2 changes.

## Choosing the application and period
The Application / website selector lists enabled application definitions, along with All applications. Choose a single product when you need to understand its audience in detail. Choose All applications when comparing overall activity across the configured properties. Each grid retains the originating application name so that identical page paths from different products remain distinguishable.

The Reporting period selector offers Today, Last 7 days, Last 28 days, Last 90 days and This year. The multi-day rolling periods include today: Last 7 days covers today and the preceding six dates. This year begins on January 1. Historical reporting follows the property's timezone when Google supplies it, so properties in different timezones can have different local dates near midnight.

Changing the application or reporting period requests a new set of reports and saves those selector choices. It also invalidates the previous report selection so that old results are not presented as if they belonged to the newly chosen scope. If a previous update is still finishing, the application cancels it and checks that its results are still relevant before displaying them.

## Updating, waiting and cancelling
Choose Update to request fresh data immediately. The button displays Getting data with a rotating icon while retrieval is in progress. The Cancel button becomes available during the main update and allows you to stop that request sequence. A cancelled or failed update can leave previously loaded results on screen, so read the status message and report timestamps before treating the view as newly refreshed.

Auto-update uses the saved interval, shown beside its checkbox. The timer can refresh the rolling realtime window more frequently than the historical reports. Historical retrieval is limited to at least five minutes between automatic full updates, or longer when your chosen interval exceeds five minutes. Clicking Update explicitly requests a full retrieval rather than waiting for that schedule.

# Reading the dashboard cards and chart
## Understanding the summary cards
The six cards summarize the selected application scope. The historical cards follow the Reporting period selector, while the realtime card always describes the last 30 minutes. Users today is a separate measure for the property's local date. It can differ from Users - selected period whenever the selected period covers more than today.

!table Measure~Meaning in the application~How to interpret it
Users today~Active users for today, taken from the daily trend~Use this to monitor today's recorded audience; it may be incomplete while Google processes data.
Users - selected period~Active users returned for the selected historical range~Treat this as the period measure, rather than adding daily chart values.
Sessions~Sessions returned for the selected historical range~One person may start more than one session.
Page views~screenPageViews returned by GA4~Repeated page views can contribute more than once.
Download clicks~Count of file_download events~A click does not prove that a transfer completed or software was installed.
Active users - last 30 min~Active users from the realtime report~This is independent of the historical period selector.
!endtable

An em dash indicates that the application does not have a successful value for that measure. A zero indicates that a successful report returned no counted activity. These are different situations: replacing an unavailable value with zero would imply a result that Google did not provide. When some configured applications are unavailable, an all-applications total may therefore be shown as unavailable rather than silently omitting a property.

When comparison is enabled, the historical cards compare their totals with the immediately preceding period of equal length. Today compares with yesterday. A positive percentage indicates an increase from the earlier period, while a negative percentage indicates a decrease. When the earlier total is zero, the application uses explanatory wording such as New vs prior instead of dividing by zero.

## Reading the users chart
The chart shows daily active users over the selected period. Shorter series use bars, while series containing more than 60 daily points use a line to keep the longer history readable. Hover over a point or bar to see its date and active-user count. Axis labels use whole numbers because a fraction of a user is not a meaningful displayed count.

Daily users should not be added together to estimate unique users over a multi-day period. Someone who returns on several days can appear in several daily values but only once in a distinct-user calculation for the full reporting range. Similarly, All applications adds the counts returned for separate properties; it does not deduplicate a person who uses more than one product.

!figure summary-cards.png|The summary area separates historical totals from the rolling realtime measure and shows the users-over-time chart beneath the cards.

# Exploring locations and related activity
## Reading and filtering the location grid
The upper grid lists Application, Country, Region / state, City, Users and Sessions. Country, region and city have flexible widths so that location names receive more room than the smaller numeric fields. If a name still needs additional space, resize a column boundary or adjust the divider between the locations and the cards. The selected row's footer also supplies its complete location and engagement rate.

The country filter offers All countries, United States and Outside USA. It changes the visible location rows rather than changing the overall summary cards. A row whose location was not supplied by Google is displayed as Not supplied. That wording describes unavailable geographic detail and should not be interpreted as a known physical place.

## Showing activity for one location
Click a location row once to highlight it. The application changes the lower section to the Activity tab and asks Google for the selected application's activity from that country, region and city. A loading message appears while the request is running. Once results arrive, the first row in the currently selected Activity sort is highlighted and brought into view.

The label above the lower grid identifies both the application and the selected location. This label is the clearest indication that you are looking at a location-specific Activity view. Existing Activity filters and search text still apply, so a location can have recorded activity even when no rows match your current filter. Clear the search or choose All activity when you want to see every returned activity category for that location.

!figure location-detail.png|Selecting Flint Hill loads that application's activity for the selected country, state and city. The label and All locations button identify the narrower scope.

The location detail remains grouped event information. It does not reveal an individual visitor's identity, an exact address, or a complete sequence of actions by a particular person. Google can also restrict detailed reporting through thresholds, sampling or other limitations. Read any notice shown with the location results rather than assuming that a short list necessarily contains every recorded event.

## Turning the location view off
Click the highlighted upper location row again when you are finished. The highlight clears, the location label disappears, and the lower Activity grid returns to its full, all-location report. You can also choose All locations beside the label. Both actions cancel a pending location request so that a late response cannot reopen a location view that you have already cleared.

Clicking a different location loads that new location instead. If a normal report update finishes while a location is selected, the application attempts to retain the matching application and geographic combination and reload its activity. If that location disappears from the visible location list, including after a country-filter change, the location context is cleared. Location selection itself is not saved as a preference for the next application session.

# Understanding the Activity report
## Interpreting the columns
The Activity tab combines page views, download clicks, outbound clicks and other recorded events. Application identifies the configured product or website whose GA4 property returned the row. Action is a readable label derived from the event name. Page title describes the originating page, while Path / originating page provides its path within the site.

File / link text and Destination are especially useful for investigating downloads. A file_download row uses its filename when one is available and otherwise falls back to the recorded link text. Destination shows the reported link URL. An outbound click uses its link text and URL. Page and other-event rows can legitimately leave those fields empty because those events do not necessarily describe a file or outbound destination.

Users and Count measure different things. Users reflects the active-user metric for that grouped row, while Count reflects eventCount. Several clicks by the same person can increase Count without producing the same increase in Users. Long titles, filenames and URLs wrap within their cells, and the Destination column fills the remaining space at the right edge of the grid.

## Filtering and searching activity
The Activity filter offers All activity, Page views, Download clicks, Outbound clicks, Software files, Archives, Documents / other and Other events. The file categories are based on the extension of the recorded filename or fallback text. Installers such as EXE or MSI are classified as software, while ZIP and similar containers are classified as archives. A container may hold software or source code; the application does not inspect its contents.

Search applies to the selected report and is not case-sensitive. In Activity it searches the assembled details, including application, website, action, page, path, file and destination. Search and the category filter work together. Neither control changes the summary-card totals, so it is normal for the visible subset to be smaller than the historical totals above it.

## Opening full details and expanded tables
Click an Activity row to open its HTML details window. The compact layout wraps long values and provides a Close button; Escape also closes the dialog. Row details provides another way to open the selected row. Opening a location-specific Activity view selects its first row automatically, but that selection alone does not open a popup.

Choose Expand table when the dashboard is too narrow for a detailed comparison. The selected lower report opens as a larger HTML table with its own search box and clickable column headings. Search and sorting in that expanded window are local to the window. They do not replace the remembered sort preference of the dashboard grid.

!figure activity-details.png|The Activity details window presents the recorded page, event, counts and related links in a wrapping HTML layout.

# Sorting, search and layout preferences
## Remembered sorting
Every underlined column header can be clicked to sort. A small upward arrow indicates ascending order and a downward arrow indicates descending order. Clicking the same header again reverses the direction. Text columns use alphabetical ordering, while numeric columns sort by their numeric values rather than the formatted text displayed in the cell.

The upper locations grid and each of the five lower report tabs have their own saved sort column and direction. A choice on Traffic sources therefore does not alter Devices or Languages, even though those tabs use a similar grid layout. The preference is saved when you click the header and is reapplied after data updates, after filtering and when the application reopens.

!table Report~Default before a different sort is chosen
Locations~Users descending, then Application ascending for ties.
Activity~Count descending, then Application ascending for ties.
Traffic sources~Sessions descending, then Application ascending for ties.
Devices~Sessions descending, then Application ascending for ties.
Languages~Sessions descending, then Application ascending for ties.
Realtime~Minutes ago ascending, then Active users descending, then Application ascending for ties.
!endtable

Choosing another column normally starts that column in ascending order. Choosing the currently sorted column reverses its displayed direction, so clicking a default descending Users or Count column changes it to ascending. If a saved column is no longer available in a future build, the current implementation falls back to the corresponding default rather than attempting to sort by a missing field.

## Adjusting the available space
Drag column boundaries to resize individual fields. Drag the divider between the locations and the cards to rebalance the upper section. A second divider between the upper and lower reporting areas lets you allocate more height to the grid you are studying. The main window starts maximized and enforces a minimum size so that the reporting controls retain usable space.

The application restores saved Activity column widths where supported, while keeping Destination flexible. The revised location layout intentionally uses its newer flexible geographic widths rather than reapplying the older narrow layout from v1. Location and Activity widths are recorded at closing, but not every drag operation or pane size is restored in the current version. Search text, tab choice and location selection should be treated as session controls rather than saved startup preferences.

# Traffic sources, devices and languages
## Traffic sources
Traffic sources groups sessions by session source, medium and campaign. Source / medium identifies how the session was attributed, while Campaign shows the associated campaign value. Values such as direct, organic and referral come from Google's reporting. They can help you distinguish search traffic, known referring sites and traffic without an identifiable referring source.

Use the Sessions column to compare traffic volume and Engagement to compare the engagement rate returned for each group. A high percentage based on one session has a different practical significance from the same percentage based on a large audience. Read the counts alongside the rate, and avoid interpreting a small sample as a stable pattern.

!figure sources-detail.png|Traffic sources separates source and medium from campaign and keeps users, sessions and engagement visible.

## Devices
Devices combines device category and browser in one column and shows the operating system in the next. This view helps you decide which combinations deserve attention when reviewing site usability or planning compatibility checks. It describes the environment that produced the reported website activity; it is not a list of operating systems on which a downloaded application was installed.

For example, a mobile browser can visit a Windows application's download page without installing the application. Compare device and browser groups with the relevant page or download information before drawing a product-support conclusion. The grid's search and remembered sort work independently of the other report tabs.

!figure devices-detail.png|The Devices view combines device category and browser and separates the operating system for comparison.

## Languages
Languages reports the browser-language dimension supplied by GA4. It can help you understand the language environment of the audience and decide where translated instructions or website content might be useful. It does not identify a translation selected from a website widget, prove a person's nationality, or show that the desktop application itself has a language-selection feature.

The Description column deliberately says Browser language to make that distinction visible. The current source does not convert this report into a log of website translation choices. Any such requirement would need a suitable event or custom dimension collected on the website before it could be reported reliably.

!figure languages-detail.png|The Languages tab describes the browser language and explicitly labels the interpretation.

# Working with Realtime
Realtime shows activity within Google's rolling 30-minute reporting window. Its columns are Application, Country, City, Minutes ago and Active users. This is a separate report from the historical Activity tab, and it remains a rolling 30-minute view even when the Reporting period selector is set to a week, 90 days or the current year.

Minutes ago is approximate and the default order places the more recent groups first. A person can contribute to more than one minute or geographic group, so adding the visible row-level user counts can overstate a distinct-user total. The realtime card is queried separately and should not be replaced by a manual sum of the detail grid.

An empty Realtime grid can be a normal result when there has been no counted activity in the current window. Check the status message to distinguish an empty successful report from an unavailable report. Sorting, searching and expanding work in the same way as on the other lower tabs, and Realtime has its own saved sort preference.

!figure realtime-detail.png|The Realtime report can legitimately contain no rows while the historical location and Activity reports still contain data.

# Settings, appearance and Google connection
## Dashboard preferences and color palettes
Open Settings to change the default application, reporting period, update interval and appearance. The checkboxes control startup retrieval, previous-period comparison and automatic updates. The current interval is constrained to 30 through 3,600 seconds. The live dashboard's Auto-update checkbox also saves its enabled state when you change it.

The palette selector offers Orange & Blue and thirteen Carillon Bells v9 palettes. The palette preview changes the appearance of the Settings dialog so that you can judge the colors before saving. Save and close applies the chosen palette to the dashboard and later dialogs. Cancel closes the dialog without saving an ordinary appearance preview.

!figure settings-appearance.png|The appearance section contains the application and period defaults, palette selector, update interval and three behavior options. Connection fields are excluded from this illustration.

The lighter row highlight follows the selected palette, rather than imposing one fixed highlight color on every theme. Some native Windows controls can still differ slightly from the surrounding HTML controls. If a palette is unfamiliar, compare text readability and selected-row visibility before choosing it for everyday use.

## Connecting and disconnecting Google
The Google connection section accepts an OAuth desktop client ID, an optional client secret when required by that client, and a local redirect port. The default redirect port is 53682. These values belong to the Google authorization setup; a GA4 property ID is entered in Properties instead. A measurement ID beginning with G- is not a substitute for a numeric GA4 property ID.

Choose Connect Google when authorization is needed, complete the Google sign-in and consent in your browser, and return to the application. The default scope is read-only analytics access. Google sign-in has a timeout and can be cancelled from Settings. The browser callback uses the local computer and is checked against a generated state value before the application exchanges the returned code.

Connect Google saves the form values before starting sign-in. Disconnect also takes effect immediately by removing the saved refresh token. Consequently, Cancel is not a general undo for a connection or disconnection action already taken. After a successful connection, use Save and close and then Update if reports have not yet loaded.

# Managing application properties
Open Properties to review the configured applications and their GA4 properties. Each row contains an enabled flag, application name, website address, numeric property ID, display color and order value. The enabled definitions populate the application selector and determine which properties are included when All applications is selected.

To add a product, choose Add application and enter its name, complete HTTP or HTTPS website address and numeric GA4 property ID. Keep the enabled flag selected only when you want the product to appear in reporting. Use Order to control its position in the application list. The color is stored as an eight-digit ARGB value, and the color picker provides a convenient way to choose an opaque color.

Enabled applications must use different GA4 property IDs. This prevents the same property's totals from being counted twice under different application names. A disabled definition may retain an incomplete property ID while it is being prepared, but its name and website address still need to be valid. Save properties validates the complete list and reports any problem before committing it.

Removing a row requires a second confirmation click within the editor. The change becomes permanent only when the edited list is saved. Cancel closes the property editor without saving ordinary row edits. Property changes affect v2.0's local database and do not modify the original v1.0 database or change Google's tracking configuration on your websites.

!figure properties.png|The Properties editor manages local application definitions. Its save action validates the complete list before updating the settings database.

# Troubleshooting and careful interpretation
## When data is missing or unexpected
Start with the selected application and reporting period. A successful Today report may be empty even when a seven-day report contains activity. Google can still be processing historical data, and a realtime report describes a different window. Check the Reports and Live timestamps before comparing screenshots taken at different times.

Next, clear search text and check the Activity category filter. If a location label is visible, click the highlighted location again or choose All locations to return to the broad Activity report. A filter can hide relevant rows without changing the cards, which is why card totals and a filtered table do not always appear to agree.

Open Data status when the dashboard reports data notices or an unavailable section. The status window records the settings location, property timezones, report times and the notices collected during report retrieval. It can distinguish a missing authorization, rejected request, delayed section or Google reporting limitation from a simple lack of recorded events.

!table Symptom~What to check~Useful next action
Getting data continues~Several properties or retries may still be running~Read the status line, wait for completion, or use Cancel during the main update.
Google connection needed~Authorization may be missing, expired or inaccessible under this Windows profile~Reconnect through Settings using the correct Google account.
One application is absent~Its local definition may be disabled or invalid~Review Properties and verify the enabled flag and numeric property ID.
No download details~The website may not have collected file_download or the relevant filename~Check the recorded event configuration; a page visit alone does not establish a download.
An em dash appears~The requested measure is unavailable~Inspect Data status instead of treating the value as zero.
No activity after selecting a city~The location request or current filters may return no rows~Read the location message and clear search or category filters.
The HTML dialog cannot start~Preparation of the included browser may have failed~Close the dialog and retry; if it persists, check disk space and access to the user runtime cache.
!endtable

## What the application cannot establish
The dashboard does not prove that a download completed, an installer ran, or a person used the downloaded desktop product. Its application identity comes from the configured property that recorded the event. A cross-product link can therefore originate on one application's site and point to another product; inspect Destination before treating the originating application as the download's target.

The application does not supply a chronological visitor journey or join grouped rows into a particular individual's session. Location activity narrows the report by geography and application, but it remains an aggregate view. Browser language, approximate geography and device category should be used as reporting dimensions rather than personal identification.

# Storage, backups and further help
Settings and application definitions are kept in databases\WebsiteAnalytics.sqlite3 beneath the project root when the executable is launched from the normal project layout. A standalone copy preserves an existing executable-adjacent database or reuses the settings location previously registered for your Windows account. A fresh account uses Local AppData\WebsiteAnalytics. The included browser runtime uses a separate versioned cache beneath Local AppData. Report results are held in memory and discarded when the application closes, so reopening requires another retrieval to display reports.

The saved Google refresh token is encrypted for the current Windows user with Windows Data Protection API. Moving the database to a different Windows profile or computer may preserve ordinary settings while making the authorization unreadable. Reconnecting Google is the expected recovery in that situation. Treat the settings database and its backups as private because OAuth configuration and encrypted authorization material are present even though report results are not stored there.

Git and both configured GitHub repositories preserve the committed application source and documentation. The live settings database and WebView2 working files are excluded from those commits. A complete pre-change ZIP on the designated H: drive serves a different purpose because it can include local project data that Git excludes. Allow the USB drive time to wake before interpreting a slow backup as a failure.

Use Help to open the local HTML help in your browser. The English help remains readable offline, while its GTranslate selector requires an internet connection. This User Guide and the companion Engineering Guide are supplied as editable Word documents with corresponding PDFs. Their tables of contents use document fields and should be updated after edits that change headings or pagination.

## Reference terms
!table Term~Meaning in this application
GA4 property~The Google Analytics reporting property identified by a numeric property ID.
Active users~The activeUsers metric returned by Google for the requested range and dimensions.
Event count~The number of recorded events in a grouped report row.
Engagement~The engagementRate metric returned for the relevant group.
Source / medium~The session attribution dimensions used by the Traffic sources report.
DPAPI~Windows encryption tied here to the current user profile for the saved refresh token.
Location activity~An application-specific report filtered to a selected country, region and city.
Saved sort~The column and ascending or descending direction remembered separately for each dashboard report.
!endtable
'''

ENGINEERING=r'''
# Scope, baseline and design intent
Website Analytics 2.0 is a Windows desktop application written in C# with Windows Presentation Foundation. Its Windows x64 distribution is self-contained and includes the .NET desktop runtime, SQLite native library, embedded HTML/help assets and a fixed WebView2 runtime. Its purpose is to retrieve Google Analytics 4 reports for locally configured application properties and present them in a compact dashboard. The implementation preserves v1.0 settings through a database-level import while providing a revised layout, HTML dialogs, configurable color palettes, saved grid sorting and location-specific activity.

This guide describes the source as reviewed on November 30, 2026, including the second-click location-selection toggle. It is an implementation guide rather than a proposed architecture. Statements about behavior are tied to the current source files and observed application operation. Potential improvements are explicitly identified as maintenance considerations so that they are not confused with capabilities already present.

The application deliberately keeps analytics results in memory and uses SQLite for configuration. It queries separate totals where summing detail rows would be misleading, retains application identity in each record, and surfaces unavailable measures rather than silently substituting zero. The removed top-pages/downloads graph is not part of the current dashboard; the users-over-time chart remains alongside compact summary cards.

The accompanying User Guide explains the reporting controls without requiring C# knowledge. This Engineering Guide is intended for the developer who maintains the code, builds the executable, diagnoses a reporting failure or changes a field without damaging the inherited configuration. Screenshots show the actual application; their values illustrate a captured reporting state and are not test assertions about future analytics totals.

!figure dashboard.png|The implemented dashboard uses a WPF main window, compact cards, a custom users chart and multiple data grids.

## Project and dependency baseline
The project targets net9.0-windows with UseWPF enabled, nullable reference types and implicit usings. WebsiteAnalytics.csproj declares Microsoft.Data.Sqlite 9.0.8 and Microsoft.Web.WebView2 1.0.4370.26. Its Version remains 2.0.0 and its assembly name is WebsiteAnalytics. These are source declarations, not a guarantee that a future restored package set or runtime environment will remain identical without review.

The solution's ordinary developer build uses bin\Release\net9.0-windows. Properties\PublishProfiles\Standalone.pubxml instead publishes a self-contained, single-file win-x64 executable under bin\Standalone\win-x64. It includes native libraries for extraction, embeds debug information and leaves trimming disabled for WPF compatibility. The reviewed development environment uses the .NET 9 SDK; the source does not depend on the Delphi compiler for a normal C# build.

# Source organization and responsibilities
## Application layers
App.xaml merges Views/Theme.xaml into the WPF resource dictionary. App.xaml.cs establishes global exception handling, creates the settings store, applies the saved appearance, creates GoogleAuthentication and shows MainWindow. MainWindow.xaml defines the dashboard layout, bindings and event wiring, while MainWindow.xaml.cs coordinates selectors, retrieval, rendering, sorting and location interaction.

The service classes separate persistence, authentication, analytics requests and appearance. The model records carry report values without a separate database mapping layer for analytics. Views contains the custom chart and HTML dialog classes. The common HTML stylesheet, message script and local help files are embedded in the application so the standalone executable needs no asset sidecars.

!table File or area~Primary responsibility~Important maintenance boundary
App.xaml and App.xaml.cs~Resource initialization, startup and top-level failure handling~Preserve startup ordering because window initialization reads global services.
MainWindow.xaml and MainWindow.xaml.cs~Dashboard controls, refresh lifecycle, view selection and saved sorting~Keep selector changes, cancellation and displayed report scope consistent.
Models/AnalyticsModels.cs~Property definitions, date ranges and report records~Retain numeric types and application identity when extending rows.
Services/SettingsStore.cs~SQLite persistence and read-only v1 migration~Do not replace complete import with a selected-setting copy.
Services/GoogleAuthentication.cs~OAuth, token refresh and user-bound token protection~Keep tokens out of logs and shared artifacts.
Services/GA4Client.cs~Request construction, pagination, retries and row mapping~Separate total measures from overlapping detail groups.
Services/Appearance.cs and Views/Theme.xaml~Named palettes and WPF styles~Maintain readable foregrounds and palette-relative highlights.
Views/HtmlDialog.cs and Views/Html~Local WebView2 host and dialog assets~Preserve navigation restrictions, encoding and message validation.
Views/SettingsWindow.cs and Views/PropertiesWindow.cs~HTML forms and validated persistence~Document immediate connection actions separately from ordinary Cancel behavior.
Views/ReportWindow.cs and Views/TrendChart.cs~Details, expanded tables and users chart~Avoid presenting a formatted string as the underlying numeric sort value.
Services/Validation.cs~Existing offline and optional live validation entry point~Use isolated settings and never publish credentials in results.
help/index.html and help/assets~Local help and translation selector~Retain the established GTranslate approach for the help page.
!endtable

## Folder conventions
The project follows the established bin, dcu, docs\guides, docs\pdf, export, help, images and icons, samples, source distributions and tools structure. C# intermediate build output also uses obj. The dcu directory remains a project convention rather than an output requirement of the C# compiler. Documentation screenshots live under docs\guides\screenshots so that the guide sources can reuse the captured figures.

The Git ignore rules exclude bin, obj, dcu, settings databases, the WebView2 data directory, local validation output, ZIP archives and ordinary transient development files. The documentation and the source that describes it belong in Git, whereas credentials, live settings and working browser profiles do not. A ZIP backup and a Git commit therefore preserve different sets of information.

# Startup and configuration discovery
## Normal startup sequence
App.OnStartup registers DispatcherUnhandledException before initializing the main services. The handler attempts to display an HTML notification and marks a dispatcher exception as handled. SettingsStore is constructed first because both appearance and authentication read from it. Appearance.Apply resolves the saved theme name, GoogleAuthentication receives the store, and MainWindow is then constructed and shown.

MainWindow.WindowLoaded populates the date-range names and enabled application choices, sets the local report controls to their initial tabs and filters, restores the supported column widths, and restores the upper and Activity sorts. It marks initialization complete before configuring the timer. If refresh_at_startup is enabled and startup authentication was not deliberately skipped, it awaits a normal refresh.

FindRoot walks upward from AppContext.BaseDirectory until it finds WebsiteAnalytics.csproj. Outside a checkout, an existing database next to the executable is preserved; otherwise an existing SettingsRoot recorded under HKCU\Software\WebsiteAnalytics\Configuration is reused. The normal settings constructor records the active root there, while explicitly supplied test roots do not. A fresh account falls back to Local AppData\WebsiteAnalytics. The registry stores only the location, not credentials or analytics; the database remains authoritative for settings. The bundled browser cache is separate and contains no Google credentials.

## Special startup arguments
The --no-startup-auth argument creates a dashboard without automatically authenticating or enabling timer-driven retrieval. It is useful for controlled UI inspection, but it does not inject sample data or replace a properly configured settings database. The --self-test argument enters Services/Validation.cs and uses an explicit application shutdown path instead of showing the normal dashboard.

Validation accepts --result followed by an output path. The optional --live-test flag permits the existing validator to retrieve actual reports after its offline checks. A maintainer should inspect that validation source before running it because it locates the neighboring v1.0 database and can perform live authenticated requests when requested. It is not a generic test runner that should be invoked blindly in an arbitrary environment.

# SQLite schema and preservation of v1.0
## Import procedure
When the v2 database does not exist, SettingsStore searches the neighboring Website Analytics v 1.0 tree for the configured database candidates. These include the root databases folder and the historical Win64 and Win32 Debug database locations. The source connection is opened in read-only mode and SQLite's BackupDatabase API writes to a uniquely named import file in the destination area.

The completed import file is moved into the v2 database path only after the backup succeeds. The temporary import is removed in a finally block if it remains. Using the database backup API preserves committed database content, including tables or settings not explicitly known to the new application. Once a v2 database exists, startup opens it instead of importing again, which protects subsequent v2 edits from being overwritten.

CREATE TABLE IF NOT EXISTS and INSERT OR IGNORE establish any required v2 tables and defaults without replacing existing setting values. If there is no legacy source, a new store seeds the initial example properties. An intentionally empty imported property list remains empty because seeding is tied to a genuinely new database, not to a zero-row check on every startup.

## Settings and property tables
!table Table~Principal columns~Behavior
app_settings~setting_name primary key; setting_value; setting_group; description; updated_utc~Read accepts a fallback; Write inserts or updates one named value and records it in group v2.
website_properties~property_key primary key; display_name; website_address; ga4_property_id; display_color; enabled; display_order; updated_utc~Load orders by display_order and display_name; SaveProperties replaces the full list within a transaction.
!endtable

WebsiteProperty retains the stable property key, application name, address, GA4 ID, signed color value, enabled flag and display order. ColorHex converts between the signed stored integer and an eight-digit ARGB representation. The property editor rejects unknown nonzero keys and duplicate existing keys before saving, which reduces the chance of applying a stale or malformed editor payload to the current list.

SaveProperties deletes and reinserts the supplied list inside one SQLite transaction. Existing positive keys are explicitly reinserted, while new entries use the database-generated key. The transaction prevents readers from observing a partially replaced list through the normal completed operation, but the editor is still a whole-list save. A future concurrent multi-window property editor would need additional conflict handling rather than assuming row-level merging.

## Important saved settings
!table Setting or group~Purpose~Compatibility behavior
default_website_index and v2_selected_property_key~Application selection~The stable v2 key is preferred; legacy index remains available as a fallback.
default_date_range_index~Today, seven, 28, 90 days or year-to-date~The UI clamps the loaded value to its valid range.
refresh_at_startup and compare_previous_period~Startup retrieval and historical comparison~Existing values are preserved through import.
auto_update_enabled and auto_update_seconds~Timer state and interval~The interval is constrained to 30 through 3600 seconds.
theme_name~Saved palette name~Unknown or legacy names resolve to the default palette.
ga4_oauth_client_id, secret, redirect port and scope~OAuth setup~The refresh token is separately protected with DPAPI.
v2_sort_GeographyGrid and v2_sort_ActivityGrid~Upper and Activity sort preferences~Each stores a property path and direction as one value.
v2_sort_InsightsGrid_1, _2 and _3~Traffic sources, Devices and Languages sorts~Separate keys prevent the shared grid from sharing a report preference.
v2_sort_RealtimeGrid~Realtime sort preference~Kept separate from historical reports.
v2_grid_<grid>_<index> and legacy grid_column_width entries~Column widths~Activity widths are restored where valid; the current geography layout intentionally uses its revised widths.
!endtable

# Google authorization and token lifecycle
## Saved-token reuse
GoogleAuthentication.GetAccessTokenAsync uses tokenGate to serialize access-token refreshes. An unexpired in-memory token is reused when it remains valid for more than one additional minute. Otherwise the saved DPAPI-protected refresh token is read and decrypted under DataProtectionScope.CurrentUser before a refresh-token exchange is sent to Google's token endpoint.

Protect converts the refresh token's UTF-8 bytes into a DPAPI-protected Base64 string, and Unprotect reverses that process. This is compatible with the imported authorization material under the reviewed Windows profile. It is not portable encryption for arbitrary computers or users. A different profile can retain the ordinary configuration while being unable to decrypt the authorization, in which case the application requests a new connection.

The OAuth client ID and optional client secret are read from settings. The secret field is masked in the Settings UI, but its stored value is ordinary configuration text rather than a separately DPAPI-protected field. The database, backups and any diagnostic capture containing those fields should therefore remain private. The repository excludes the database rather than relying on the password-style input to provide storage protection.

## Interactive connection
ConnectAsync constructs a 64-byte random PKCE verifier, an S256 challenge and a separate random state value. It opens the system browser at Google's authorization endpoint, requests offline access and listens on the configured IPv4 loopback port at /oauth2redirect. The overall interactive operation has a three-minute cancellation timeout.

Each incoming callback is checked for a GET request, the expected path and the generated state. The listener limits callback headers and applies a shorter per-request read timeout. An unrelated request receives a local error response rather than being interpreted as a successful authorization. After a valid code arrives, the exchange includes the verifier and uses the token gate before updating in-memory authorization.

The default scope is analytics.readonly, although the stored scope value is preserved and read by the authorization flow. An invalid_grant response clears the in-memory access token and asks the user to reconnect. Other token-exchange failures retain the saved authorization and report a request error. Disconnect explicitly clears both the in-memory token and saved refresh token; ResetSession clears only the in-memory access token and expiry.

## Settings side effects
SettingsWindow.Save validates the selected application, period, interval, palette and redirect port before writing its fields. A change to client ID or secret resets the in-memory session. Connect invokes Save before starting browser sign-in, and Disconnect acts immediately. Consequently, a later Cancel does not reverse authorization side effects that have already occurred. This distinction belongs in user documentation and in any future automated UI tests.

# GA4 request construction and transport
## Historical and realtime requests
BuildRequest creates metric and dimension entries, a 10,000-row limit, property-quota reporting and dimension-based ordering. Historical requests include dateRanges and offset. Realtime requests deliberately omit historical date ranges and offset, and they are sent to runRealtimeReport rather than runReport. Both use the v1beta property endpoint and a bearer access token obtained from GoogleAuthentication.

QueryAsync parses dimensionValues and metricValues into ReportRow records. Numeric parsing uses invariant culture, so an operating-system decimal separator does not change interpretation of Google's numeric text. Historical results are fetched repeatedly until the returned count reaches rowCount or a page is empty. Realtime detail is limited to the returned 10,000 rows, and an explanatory notice is recorded if rowCount indicates more data.

PostAsync retries one authorization failure after forcing an access-token refresh. For rate limiting and server failures it retries while the attempt counter remains below two, using Retry-After when supplied or a short increasing fallback. Delays are capped at 30 seconds and honor cancellation. Other non-success responses extract Google's error message where possible and throw an HttpRequestException containing the status.

## Data-quality metadata
QueryAsync reads the property timezone and adds notices for thresholding, data loss into an other row, sampling or truncation metadata, and an emptyReason. These notices are retained with the property report and surfaced through Data status. Location-specific requests receive their own notice list and present it with the location Activity results.

These safeguards report limitations rather than correcting unavailable data. The client does not estimate suppressed users, reconstruct truncated rows or infer a completed download from a click. A future metric extension should preserve that separation between returned measurements and inferred business conclusions.

## Location filter expression
BuildRequest optionally accepts a GeographyRow for location detail. It constructs an AND group for country, region and city and preserves an existing event filter if one was supplied. The values use exact, case-sensitive matching. A displayed Not supplied value matches either Google's (not set) value or an empty string through an OR expression, because both can map to the same cleaned display value.

The geographic fields do not need to become visible activity columns to narrow the request. FetchLocationActivityAsync requests pageTitle, pagePath, eventName, fileName, linkUrl and linkText with activeUsers and eventCount. Its result is mapped to the existing ActivityRow shape, so the lower grid keeps its established columns and sorting behavior while the label supplies the location context.

# Report definitions and model mapping
## Historical report sections
FetchAsync creates one PropertyReport and executes its sections through a local Section wrapper. An explicitly requested cancellation and a Google authorization requirement are allowed to propagate. Other section failures become notices so that independent sections can still complete. A successful summary marks HasSummary, and the final successful historical report records its refresh time.

!table Section~Dimensions and metrics~Mapping and purpose
Summary~No dimensions; activeUsers, sessions, screenPageViews, engagementRate, eventsPerSession, scrolledUsers~Summary record supplies the principal historical cards.
Users over time~date; activeUsers and screenPageViews~Daily points are expanded across the whole selected range, with missing dates filled as zero.
Previous period~Same summary metrics over the immediately preceding equal-length range~Previous supports card comparisons and zero-baseline wording.
Locations~country, region, city; activeUsers, sessions, engagementRate~GeographyRow adds configured Application identity.
Pages~pageTitle and pagePath; activeUsers and eventCount; exact page_view filter~ActivityRow action becomes Page view.
Downloads~Independent eventCount total; detailed page, file and link fields; file_download filter~DownloadClicks is separate from the overlapping detail list.
Outbound links~pageTitle, pagePath, linkUrl and linkText; click filter~ActivityRow action becomes Outbound click.
Other events~pageTitle, pagePath and eventName~Known page/download/click events are excluded from this added list.
Traffic sources~sessionSource, sessionMedium, sessionCampaignName~InsightRow combines source and medium and separates campaign.
Devices~deviceCategory, browser, operatingSystem~InsightRow combines category and browser and separates operating system.
Languages~language~InsightRow describes browser language rather than selected website translation.
!endtable

The source uses double for report metrics, even though displayed user and event counts are formatted as whole numbers. Preserving the numeric values behind the formatting is important for sorting. Engagement is formatted as a percentage, but the underlying value remains numeric. The models also keep application identity so that matching paths in different properties are not accidentally merged.

ActivityRow.Category classifies a file_download by extension. Software extensions include exe, msi, msix, pkg, dmg and apk; archive extensions include zip, 7z, rar, gz and tar. Other downloads are described as document or other, while non-download events are described as page or action. This is an extension-based presentation rule, not inspection of file contents or proof of installation.

## Date ranges and timezones
DateRange.Selected supports today, inclusive seven-day reporting beginning six days ago, 27 days ago, 89 days ago and January 1 for year-to-date. Previous resolves the current boundaries and constructs the immediately preceding period with the same inclusive day count. For a one-day Today range, the previous period is yesterday.

GA4Client.PropertyToday uses the returned property timezone where available and falls back to the local Windows date when the timezone is absent or not found. The initial year-to-date request is corrected if the property's local year differs from the initially selected year. Location-specific detail also resolves its range using the selected property's timezone.

## Realtime mapping
RefreshRealtimeAsync queries an independent activeUsers and screenPageViews total and then requests country, city and minutesAgo detail. It replaces the report's previous realtime list on success and marks HasRealtime. The realtime detail omits region because that is not part of the current request. Historical location detail remains a separate feature and should not be confused with a person-level join into the rolling realtime rows.

# Refresh orchestration and failure behavior
## Serializing refreshes
MainWindow.RefreshAsync acquires refreshGate so that a second main refresh waits rather than running concurrently through the same state. It captures selectionVersion before waiting and checks it after acquiring the gate. SelectorChanged increments that version, cancels the current request, saves the selector choices, clears the report collection and requests the newly selected scope.

The main update creates a CancellationTokenSource, disables Update, displays Getting data, enables Cancel and changes the connection/status text. Historical requests for multiple properties use a second semaphore with capacity two, which bounds property-level concurrency. Results are installed only after the selection version and closing state are checked again, preventing an older selection's response from replacing a newer view.

If a property's newly retrieved report has no summary and an older report for the same property is available, the old report is retained and an explanatory notice is added. This protects the view from becoming empty because of a temporary summary failure. It also means that retained sections may be older than newly successful sections; status notices and timestamps are part of the interpretation, not optional decoration.

## Timer decisions and cleanup
ConfigureTimer constrains the saved interval to 30 through 3,600 seconds, wires TimerTick and disables timer operation for --no-startup-auth. A timer tick is skipped while initialization is incomplete, the window is closing, another refresh is active, authentication has no connected session or an owned dialog is open. When historical reports are sufficiently recent, the timer requests only realtime updates.

The finally block disposes the main refresh cancellation source, restores the Update label and enabled state, disables Cancel and releases refreshGate. WindowClosing stops the timer, cancels main and location retrieval, saves selectors and records location and Activity column widths. When changing this lifecycle, test success, cancellation and exceptions rather than only the normal completed request.

## Presenting totals
PresentReports requires successful contributing reports before presenting combined summary, download or realtime values. It formats the card values, derives comparison wording, aggregates daily trend points by date and repopulates the visible grids. Combined user counts are sums across properties and should not be described as deduplicated cross-product people.

PopulateLocations applies the geographic filter and retains the selected application/location combination across a refresh where it remains visible. Its populatingLocations guard suppresses selection-side effects while the ItemsSource and selected row are being replaced. If the previous location no longer exists in the filtered rows, ClearLocationClick restores the broad Activity view.

# Dashboard layout and interaction
## Main-window structure
The main WPF window starts maximized and has a minimum size of 1150 by 800 device-independent units. Its upper report area uses a flexible left geography column, an eight-unit splitter area and a right cards/chart column whose initial width is 509. The left column minimum is 500. These are WPF device-independent measurements, so the physical width on a particular display depends on scaling and pixel density.

The lower section contains the report tabs, Activity category filter, shared search box, Row details and Expand table controls. It hosts ActivityGrid, InsightsGrid and RealtimeGrid, with visibility switched according to the selected tab. The location context occupies its own automatic-height row above ActivityGrid only while a location-specific Activity view is active.

Horizontal and vertical GridSplitters let the user adjust the reporting balance during a session. Text columns wrap, numeric columns align their text to the right, and row virtualization is enabled. The Destination column is explicitly restored to a star width after loading Activity widths so that saved pixel widths do not leave a disconnected blank strip at the grid's right edge.

## Activity and location selection
ActivityGrid's preview mouse-up handler resolves the clicked DataGridRow and opens the corresponding HTML details window through a dispatcher callback. SelectionChanged updates the Row details button. Programmatic selection of the first location-result row therefore enables the button but does not automatically open a popup, because the popup trigger is a mouse-up action in an Activity row.

LocationRowClick handles PreviewMouseLeftButtonDown on GeographyGrid. It resolves the DataGridRow under the original event source and compares its item with SelectedItem. When the selected row is clicked again, it calls ClearLocationClick and marks the event handled so that the standard row-selection logic does not immediately select it again. Header and scrollbar clicks do not resolve to a DataGridRow and therefore do not invoke the toggle.

!figure location-detail.png|A selected geographic row supplies the lower Activity scope, while the same row can be clicked again to clear the scope.

# Sorting persistence and report-specific state
## Saved representation and event handling
GridSorting handles sorting for GeographyGrid, ActivityGrid, InsightsGrid and RealtimeGrid. It marks the event handled, determines the next direction from the clicked column's current SortDirection and writes a single value containing SortMemberPath and the enum direction separated by a vertical bar. Using the property path avoids tying a preference to a translated or renamed visible header caption.

Geography, Activity and Realtime each use a key based on their grid name. InsightsGrid is shared by three tabs, so its key also includes the tab index: 1 for Traffic sources, 2 for Devices and 3 for Languages. This is why a Devices sort does not overwrite the Traffic sources preference even though the same WPF grid instance is reused.

RestoreGridSort validates that the saved property path matches an available column and that the direction parses to a defined ListSortDirection. An invalid or missing setting selects the report default. It updates the header arrows, obtains the collection view, and replaces its SortDescriptions inside DeferRefresh so that the view can apply the new ordering as one operation.

## Defaults and tie ordering
Locations defaults to Users descending, Activity to Count descending, and the three Insight reports to Sessions descending. Realtime defaults to MinutesAgo ascending and adds Users descending as a secondary order. Application ascending is added as a tie order whenever Application is not already the primary field. A default is displayed without being written as a user preference until a header is explicitly chosen.

RestoreGridSort is called after every relevant ItemsSource replacement and during initial restoration of the upper and Activity grids. Lower Insight and Realtime sorts are restored when their report is populated. Changes to search or category filters repopulate the source and then restore the preference, which keeps actual row order synchronized with the arrow displayed in the header.

The expanded HTML table maintains its own client-side ordering and search. It does not write these WPF sort keys. A future requirement to preserve multi-column sorts would need a richer setting representation and corresponding UX; the current feature intentionally stores one selected primary column and direction per dashboard report.

# Location-specific activity lifecycle
## Request and display state
LoadLocationActivityAsync locates the PropertyReport containing the selected GeographyRow so that the request uses the originating property's credentials, ID and timezone. It cancels any previous location request, creates a new cancellation source, records activityLocation, clears the old locationActivity list and displays a loading message. A deliberate upper-row selection switches to Activity, while a refresh of an already selected location can leave the user's current lower tab in place.

After FetchLocationActivityAsync completes, the method checks cancellation and closing state before assigning the returned rows. The common Activity filters and search still apply. PopulateActivity labels the location scope, restores the Activity sort, selects the first visible result and calls ScrollIntoView. A zero-row response and a filter that hides existing location results receive different explanatory messages.

The location report is not installed into PropertyReport.Activity, because that collection remains the broad report for the selected application scope. Keeping locationActivity separate allows All locations and the second-click toggle to restore the original report immediately without querying every property again. The geographic row supplies aggregate filter values rather than an individual session or visitor key.

## Cancellation and stale responses
Each location request owns a cancellation source that is disposed when the operation completes. Cancelling a superseded request does not clear a newer request's field reference. The exception path checks that the cancelled request is still current and that the location is still selected before displaying its cancellation message. A completed response also checks its token before assigning data.

ClearLocationClick cancels a pending location request, clears the location context and data, removes the upper selection and repopulates Activity. WindowClosing cancels location retrieval as well as the main refresh. A normal successful refresh reloads the selected location if it is still present, and checks the main cancellation token again before reporting full completion.

!table State~Visible behavior~Exit or transition
No selected location~Activity shows the broad application scope~Click an upper row to start a location request.
Location loading~Location label and loading message are visible~Success shows rows; a newer selection or clear cancels this request.
Location results~First visible sorted row is selected and scrolled into view~Click the selected upper row again or choose All locations.
No matching results~The empty-state message distinguishes missing results from current filters~Change filters, choose another location or clear the scope.
Location request failed~The location label remains and an error message explains the failure~Choose a location again or return to All locations.
!endtable

# HTML dialogs and local presentation security
## WebView2 host
HtmlDialog is a WPF Window hosting WebView2. It awaits BundledBrowser.GetFolderAsync, then creates a shared CoreWebView2Environment using the included fixed runtime and the settings root's databases\WebView2 directory, with an InPrivate controller. The dialog builds its document from encoded data, embedded dialog.css and dialog.js resources, and a per-document script nonce. It does not write the report HTML to a file. Developer builds without the embedded CAB can still use an installed WebView2 runtime.

BundledBrowser serializes first-use preparation with a named mutex, extracts the embedded Microsoft CAB with the Windows expand utility and marks the versioned cache ready only after the browser executable exists. On Windows 10 it grants the documented read/execute permissions to the two application-package SIDs on the runtime directory. The first HTML window displays a preparation label rather than requiring a runtime installer. Future fixed-runtime updates require a new application build; they are not downloaded during ordinary application use.

The document's content security policy disallows default external resources, limits scripts to the nonce, allows the necessary inline styles and data images, and disables base and form navigation. Host objects, default script dialogs, developer tools, password autosave and general autofill are disabled. Frame navigation, extra navigation and new windows are blocked, and permission requests are denied by the host.

WebMessageReceived accepts actions from about:blank and dispatches them to the dialog-specific handler. The shared close action closes the WPF window, and resize messages adjust a fit-content dialog within the work area. Settings and Properties validate incoming form data in C# instead of treating the JavaScript form as the final authority.

## Details, expansion and failure fallback
ReportWindow renders text details as an encoded definition list and expanded reports as HTML tables. Numeric cells carry an invariant data-value attribute so that the client-side sort compares numbers rather than localized display strings. The default details window is compact; expanded reports are maximized and offer their own table search.

!figure activity-details.png|The local HTML details dialog is a separate WPF window and uses encoded report values with a visible close action.

If WebView2 initialization fails, HtmlDialog replaces its content with a readable WPF TextBlock rather than recursively opening another browser dialog. That fallback is intentionally simple and programmatic. The main dashboard layout remains in XAML, while the user has approved programmatic and HTML dialog construction for this version.

# Appearance, chart rendering and help
## Palette application
Appearance declares fourteen palettes: Orange & Blue plus Porcelain Blue, Warm Parchment, Cobalt Harbor, Royal Current, Emerald Glass, Copper Dawn, Indigo Velvet, Cranberry Silk, Atlantic Teal, Midnight Copper, Pine Gold, Graphite Ice and Verdant Slate. A palette includes accent, canvas, text, surface and card-surface colors. Unknown names resolve to the first palette, preserving a practical fallback for legacy theme values.

Apply computes WPF brushes from the selected palette. The Selection brush mixes the surface with 12 percent of the accent, which produces the lighter grid highlight requested for the current version. ContrastInk calculates the foreground for accent buttons from relative luminance. HTML dialogs receive the same palette values through CSS variables, and Settings can preview a choice before the ordinary save action applies it globally.

!figure settings-appearance.png|Settings previews a named palette and shows the saved interval and startup/comparison options without exposing the connection fields in this guide.

## Users chart
TrendChart is a custom FrameworkElement drawn with DrawingContext. It orders points by date, calculates a whole-number tick step using ceiling(maximum / 4) with a minimum of one, and draws four intervals above zero. Series longer than 60 points use connected lines; shorter series use rounded bars for positive counts. Mouse movement maps the horizontal position to a date and supplies the tooltip.

The chart is recalculated when its size changes and invalidated when new points arrive. It uses dynamic application resources for the palette colors and culture-aware formatting for displayed labels. The data preparation fills absent dates, so a blank day is represented consistently rather than compressing the horizontal sequence.

## Help assets
HelpClick uses an available output or settings-root help file. If no file exists, it writes the embedded help resources to the settings root before opening the page. The page includes the GTranslate floating widget, product-name translation protection and the local translation-selector.js helper. That helper provides bilingual labels and alphabetical ordering of the language list. Translation requires network access even though the English help file is included in the executable.

# Building and distributing the application
## Development build
Use a Windows environment with the .NET 9 SDK and the normal project dependencies. The reviewed command is dotnet build WebsiteAnalytics.sln -c Release --disable-build-servers -p:MSBuildEnableWorkloadResolver=false. tools\build.ps1 issues the equivalent project build. The additional workload-resolver switch is part of this project's reviewed build command; it does not turn the executable into a self-contained deployment.

The current build succeeded with no compiler errors. NuGet reported NU1900 because its online vulnerability-data service was unavailable during validation. That warning concerns package vulnerability information, not a compilation failure. Do not claim that the online vulnerability audit passed when that service could not be reached.

If the project's own executable locks a rebuilt file, close that application instance and retry. Do not close an IDE, browser or unrelated editor as a build shortcut. Before replacing a running copy, check that no settings or property edits are waiting to be saved. The existing project instructions require approval for actions outside the authorized scope and a pre-change ZIP before implementation.

## Output and deployment boundaries
tools\publish-standalone.ps1 obtains the pinned Microsoft fixed runtime and publishes using Standalone.pubxml. The resulting bin\Standalone\win-x64\WebsiteAnalytics.exe is the portable deliverable and does not require separate .NET or WebView2 installation. The fixed browser is prepared automatically on first use, while .NET's bundled native components are extracted by the application host. The ordinary Release output remains a developer build and should not be confused with this distribution.

tools\build-package.ps1 stages the portable executable, both guides and license material, then invokes Package Studio Pro's WIPBuild.exe. It writes a ready-to-open .wiproj under source distributions and an embedded-payload setup under export\PackageStudioPro-2.0-win-x64. The package installs per user, creates application and guide shortcuts, and has operating-system/architecture checks rather than .NET or WebView2 prerequisites. It does not include the live settings database or credentials. DPAPI authorization remains specific to the Windows user who created it.

# Validation evidence and review limits
## Tests already exercised for the current feature set
The prior report refinement was validated with 37 isolated checks covering independent sorts for Traffic sources, Devices, Languages and Realtime, restoration after updates and a new window/settings connection, numeric and text ordering, the lighter palette tint, location filter construction, event-filter preservation, missing geographic values, pagination, row mapping, cancellation and restoration of all-location activity.

The location feature was also exercised against the live property: selecting Flint Hill returned six grouped Activity rows with the corresponding location label and first-row selection. For this documentation revision, the rebuilt executable was exercised by selecting that location and clicking the same highlighted row again. The second click cleared the context and restored the broader Activity list without another full report retrieval.

The existing Services/Validation.cs separately covers date boundaries, previous-period lengths, request shape, DPAPI round trips, complete v1 settings/property preservation, stable application identity, empty-list preservation and simulated authorization/quota retries. Its historical test counts in docs\guides\Validation.md describe earlier milestones, not a single newly combined test run. Preserve that distinction when reporting validation evidence.

## Recommended regression procedure
Begin with an isolated settings database or a protected copy of the user's configuration. Confirm default sorting before any preference has been saved, then change each report independently and reopen the window. Replace the data source and apply search/category filters to verify that the arrow and actual order remain synchronized. Test an invalid saved property path to confirm fallback behavior.

For location behavior, select a row, select another row before completion, clear while loading and repeat the selected-row click after results arrive. Verify that no late response revives a cleared location. Confirm that the lower search and Activity category filters remain effective and that All locations restores the broad report. Include an unknown geographic value, an empty result and a request failure.

For configuration changes, verify that Cancel leaves ordinary unsaved edits untouched, while documenting that Connect and Disconnect have immediate effects. Compare v1 database hashes before and after any migration test. When a clean build is required, inspect for a stale zero-byte Git index lock with no Git process running and remove only that stale lock according to the project directive.

## Limits of the review
New browser-consent sign-in was not repeated for these guide screenshots because saved authorization already worked. The current review does not establish behavior across every monitor scale, Windows profile, WebView2 version or prolonged runtime. Google reporting limits, website event collection and credential portability remain external dependencies. Treat these as explicit review boundaries rather than guarantees supplied by the local tests.

# Maintenance, backups and change control
## Safe change sequence
Start an approved change by checking local status and fetching both configured remotes. Preserve unrelated work and compare the branch before pushing. Create the required pre-change ZIP on the current designated backup drive, allowing H: time to wake, then make only the authorized edits. Validate the changed behavior and review the final diff before staging the intended files.

After validation, create a clear commit and push to both origin and public without rewriting history. Git is authoritative for committed source, while the local ZIP can include excluded configuration and other project files. Do not create a post-change ZIP unless requested, and do not describe Git as a backup of the live database that its ignore rules deliberately exclude.

## Keeping these guides current
tools\build_guides.py contains the source-based narrative and the document builder. It uses native Word heading styles, a table-of-contents field, caption paragraphs and page-number fields. Screenshots under docs\guides\screenshots are embedded in the DOCX files, so a reader does not need the PNG folder to view a completed guide. Capture new screenshots when the UI changes enough that the existing figures become misleading.

Regenerate the Word documents, update their tables of contents in LibreOffice, and export companion PDFs after reviewing the changed source. Inspect every rendered page for clipped text, unreadable figures, stranded headings and table wrapping. Confirm that the contents entries and page numbers still match the latest document. Keep editable Word documents and final PDFs, and remove disposable rendering and validation files after completing the work.

## Future changes that need deliberate design
Adding a report dimension requires checking GA4 metric compatibility, preserving pagination, mapping returned values and deciding whether the field belongs in a total or a detail view. Adding user-level journeys would be a different data design because the existing grouped report API responses contain no visitor identity to join. Expanding sorting to several primary keys would likewise require a richer preference format and a clear user interaction.

An MSI-specific deployment, automated long-duration monitoring, structured diagnostic logs and a dedicated test project are possible future improvements. The current installer is built with Package Studio Pro and embeds the standalone payload. Any further change should be evaluated against the owner's preference for simple code, preserved settings and explicit authorization before modifying the application.

# Source reference index
The source references below identify the implementation locations used to prepare this guide. They refer to the current project files and function names, rather than a hosted API description that might differ from the checked-out code. Use them as the starting point for a focused review when a user-visible behavior changes.

!table Subject~Source locations
Startup and global services~App.xaml.cs: OnStartup; App.xaml: merged resources.
Root discovery and migration~Services/SettingsStore.cs: constructor, FindRoot and FindLegacyDatabase.
Schema and persistence~Services/SettingsStore.cs: Read, ReadInt, ReadBool, Write, LoadProperties and SaveProperties.
Authorization~Services/GoogleAuthentication.cs: GetAccessTokenAsync, ConnectAsync, ExchangeAsync, Protect and Unprotect.
Requests and report mapping~Services/GA4Client.cs: BuildRequest, QueryAsync, PostAsync, FetchAsync, FetchLocationActivityAsync and RefreshRealtimeAsync.
Date and record definitions~Models/AnalyticsModels.cs: DateRange, WebsiteProperty, GeographyRow, ActivityRow and PropertyReport.
Refresh state~MainWindow.xaml.cs: SelectorChanged, RefreshAsync, TimerTick and PresentReports.
Sorting~MainWindow.xaml.cs: GridSorting and RestoreGridSort; Views/Theme.xaml: DataGridColumnHeader style.
Location interaction~MainWindow.xaml.cs: PopulateLocations, GeographySelected, LocationRowClick, LoadLocationActivityAsync and ClearLocationClick.
HTML presentation~Views/HtmlDialog.cs; Views/Html/dialog.css and dialog.js; Views/ReportWindow.cs.
Settings and property forms~Views/SettingsWindow.cs and Views/PropertiesWindow.cs.
Palette and chart~Services/Appearance.cs; Views/Theme.xaml; Views/TrendChart.cs.
Build and launch~WebsiteAnalytics.csproj; WebsiteAnalytics.sln; tools/build.ps1; Launch Website Analytics.cmd.
Standalone deployment~Services/BundledBrowser.cs; Properties/PublishProfiles/Standalone.pubxml; tools/publish-standalone.ps1; tools/build-package.ps1.
Validation and help~Services/Validation.cs; docs/guides/Validation.md; help/index.html; help/assets/translation-selector.js.
!endtable
'''

def field(paragraph,instruction,result=''):
    for kind,text in [('begin',None),(None,instruction),('separate',None),(None,result),('end',None)]:
        r=OxmlElement('w:r')
        if kind:
            e=OxmlElement('w:fldChar');e.set(qn('w:fldCharType'),kind)
        else:
            e=OxmlElement('w:instrText' if text==instruction else 'w:t');e.text=text;e.set(qn('xml:space'),'preserve')
        r.append(e);paragraph._p.append(r)

def setup(kind,headings):
    doc=Document();sec=doc.sections[0]
    sec.page_width=Inches(8.5);sec.page_height=Inches(11)
    sec.top_margin=sec.bottom_margin=sec.left_margin=sec.right_margin=Inches(1)
    sec.header_distance=sec.footer_distance=Inches(.45)
    sec.different_first_page_header_footer=True
    for name in ['Normal','Title','Subtitle','Heading 1','Heading 2','Heading 3','Caption','Header','Footer','TOC Heading','TOC 1','TOC 2']:
        if name not in doc.styles: continue
        st=doc.styles[name];st.font.name='Times New Roman';st.font.color.rgb=RGBColor.from_string('000000')
        fonts=st.element.get_or_add_rPr().get_or_add_rFonts()
        for k in ['asciiTheme','hAnsiTheme','eastAsiaTheme','cstheme']:
            fonts.attrib.pop(qn('w:'+k),None)
    normal=doc.styles['Normal'];normal.font.size=Pt(12)
    normal.paragraph_format.line_spacing=1.1;normal.paragraph_format.space_after=Pt(6)
    for name,size in [('Title',19),('Heading 1',15),('Heading 2',13)]:
        st=doc.styles[name];st.font.size=Pt(size);st.font.bold=True
        st.paragraph_format.space_before=Pt(12);st.paragraph_format.space_after=Pt(6);st.paragraph_format.keep_with_next=True
    doc.styles['Heading 1'].paragraph_format.page_break_before=False
    for border in doc.styles['Title'].element.xpath('./w:pPr/w:pBdr/w:bottom'):border.set(qn('w:val'),'nil')
    doc.styles['Caption'].font.size=Pt(10.5);doc.styles['Caption'].font.italic=True
    doc.styles['Caption'].paragraph_format.space_after=Pt(9)
    for name in ['TOC 1','TOC 2']:
        if name not in doc.styles:doc.styles.add_style(name,WD_STYLE_TYPE.PARAGRAPH)
        st=doc.styles[name];st.font.name='Times New Roman';st.font.size=Pt(11)
        st.paragraph_format.space_after=Pt(3);st.paragraph_format.line_spacing=1.0
        st.paragraph_format.tab_stops.add_tab_stop(Inches(6.5),WD_TAB_ALIGNMENT.RIGHT,WD_TAB_LEADER.DOTS)
    doc.styles['TOC 2'].paragraph_format.left_indent=Inches(.2)
    header=sec.header.paragraphs[0];header.text='Website Analytics 2.0';header.style='Header';header.runs[0].font.size=Pt(10)
    footer=sec.footer.paragraphs[0];footer.alignment=WD_ALIGN_PARAGRAPH.CENTER
    footer.add_run(kind+', page ');field(footer,'PAGE','1')
    for r in footer.runs:r.font.size=Pt(10)
    doc.core_properties.title='Website Analytics 2.0 '+kind
    doc.core_properties.subject='C# and WPF application documentation'
    doc.core_properties.author='Website Analytics project'
    doc.core_properties.keywords='Website Analytics, GA4, C#, WPF, '+kind
    p=doc.add_paragraph();p.paragraph_format.space_before=Pt(96)
    r=p.add_run('WEBSITE ANALYTICS 2.0');r.bold=True;r.font.size=Pt(13);r.font.color.rgb=RGBColor.from_string('123353')
    doc.add_paragraph(kind,'Title')
    doc.add_paragraph('C# and Windows Presentation Foundation','Subtitle')
    doc.add_paragraph('Last changed: '+DATE)
    doc.add_paragraph('Current application behavior, configuration and operation' if kind=='User Guide' else 'Architecture, implementation, persistence and maintenance')
    doc.add_paragraph('Includes remembered sorting for all report tabs, location-specific activity, lighter selection colors and the second-click location toggle.')
    doc.add_paragraph('Prepared from the current project source and the running application. Screenshots are illustrative reporting snapshots, rather than fixed expected totals.')
    doc.add_page_break()
    p=doc.add_paragraph('Contents','Title')
    cachePath=OUT/'guide-pagination.json'
    cache=json.loads(cachePath.read_text(encoding='utf-8')) if cachePath.exists() else {}
    pages={title:page for level,title,page in cache.get('Website_Analytics_2_0_'+kind.replace(' ','_'),[])}
    p=doc.add_paragraph();p.paragraph_format.space_after=Pt(0)
    for typ,text in [('begin',None),(None,'TOC \\o "1-2" \\h \\z \\u'),('separate',None)]:
        r=OxmlElement('w:r')
        if typ:e=OxmlElement('w:fldChar');e.set(qn('w:fldCharType'),typ)
        else:e=OxmlElement('w:instrText');e.text=text;e.set(qn('xml:space'),'preserve')
        r.append(e);p._p.append(r)
    for index,(level,title) in enumerate(headings,1):
        p=doc.add_paragraph(style='TOC '+str(level))
        link=OxmlElement('w:hyperlink');link.set(qn('w:anchor'),'guide_heading_'+str(index))
        r=OxmlElement('w:r');t=OxmlElement('w:t');t.text=title;r.append(t);link.append(r);p._p.append(link)
        p.add_run('\t');field(p,'PAGEREF guide_heading_'+str(index)+' \\h',str(pages.get(title,1)))
    p=doc.add_paragraph();p.paragraph_format.space_after=Pt(0)
    r=OxmlElement('w:r');e=OxmlElement('w:fldChar');e.set(qn('w:fldCharType'),'end');r.append(e);p._p.append(r)
    doc.add_page_break()
    return doc

def table(doc,lines):
    rows=[line.split('~') for line in lines if line.strip() and not line.startswith('!')]
    t=doc.add_table(rows=1,cols=len(rows[0]));t.autofit=False
    widths=[1.65,4.85] if len(rows[0])==2 else [1.35,2.60,2.55]
    for cell,w in zip(t.rows[0].cells,widths):cell.width=Inches(w)
    for i,values in enumerate(rows):
        cells=t.rows[0].cells if i==0 else t.add_row().cells
        for cell,value,w in zip(cells,values,widths):
            cell.width=Inches(w);cell.text=value
            for p in cell.paragraphs:
                p.paragraph_format.space_after=Pt(4);p.paragraph_format.line_spacing=1.05
                for r in p.runs:r.font.size=Pt(10.5);r.bold=i==0
            tcPr=cell._tc.get_or_add_tcPr()
            borders=OxmlElement('w:tcBorders')
            for edge in ['top','left','bottom','right']:
                b=OxmlElement('w:'+edge);b.set(qn('w:val'),'single');b.set(qn('w:sz'),'4');b.set(qn('w:color'),'D9D9D9');borders.append(b)
            tcPr.append(borders)
            if i==0 or i%2==0:
                sh=OxmlElement('w:shd');sh.set(qn('w:fill'),'E8EDF2' if i==0 else 'F7F7F7');tcPr.append(sh)
        if i==0:
            repeat=OxmlElement('w:tblHeader');t.rows[0]._tr.get_or_add_trPr().append(repeat)
        cant=OxmlElement('w:cantSplit');t.rows[i]._tr.get_or_add_trPr().append(cant)
    doc.add_paragraph().paragraph_format.space_after=Pt(0)

def figure(doc,spec,index):
    name,caption=spec.split('|',1);path=SHOTS/name
    if not path.exists():raise FileNotFoundError(path)
    with Image.open(path) as im:w,h=im.size
    width=min(6.5,6.8*w/h)
    p=doc.add_paragraph();p.alignment=WD_ALIGN_PARAGRAPH.CENTER;p.paragraph_format.keep_with_next=True
    p.add_run().add_picture(str(path),width=Inches(width))
    p=doc.add_paragraph(f'Figure {index}. {caption}','Caption');p.alignment=WD_ALIGN_PARAGRAPH.CENTER

def build(kind,text):
    headings=[(len(m.group(1)),m.group(2)) for m in re.finditer(r'(?m)^(#{1,2}) (.+)$',text)]
    doc=setup(kind,headings);text=re.sub(r'(?m)^(#{1,2} .+)$',r'\n\n\1\n\n',text);blocks=text.strip().split('\n\n');figures=0;headingIndex=0
    for block in blocks:
        block=block.strip()
        if not block:continue
        if block.startswith('# '):p=doc.add_paragraph(block[2:],'Heading 1')
        elif block.startswith('## '):p=doc.add_paragraph(block[3:],'Heading 2')
        elif block.startswith('!figure '):figures+=1;figure(doc,block[8:],figures)
        elif block.startswith('!table '):table(doc,block[7:].splitlines())
        else:doc.add_paragraph(' '.join(block.splitlines()))
        if block.startswith('#'):
            headingIndex+=1
            start=OxmlElement('w:bookmarkStart');start.set(qn('w:id'),str(headingIndex));start.set(qn('w:name'),'guide_heading_'+str(headingIndex))
            end=OxmlElement('w:bookmarkEnd');end.set(qn('w:id'),str(headingIndex));p._p.insert(0,start);p._p.append(end)
    path=OUT/('Website_Analytics_2_0_'+kind.replace(' ','_')+'.docx');doc.save(path)
    print(json.dumps({'file':str(path),'words':len(text.split()),'figures':figures}))

def crops():
    specs={
        'summary-cards.png':('dashboard.png',(1070,147,1588,478)),
        'location-detail.png':('location-activity.png',(15,488,1587,804)),
        'sources-detail.png':('traffic-sources.png',(15,488,1587,804)),
        'devices-detail.png':('devices.png',(15,488,1587,804)),
        'languages-detail.png':('languages.png',(15,488,1587,804)),
        'realtime-detail.png':('realtime.png',(15,488,1587,804)),
    }
    for name,(source,box) in specs.items():Image.open(SHOTS/source).crop(box).save(SHOTS/name)

if __name__=='__main__':
    OUT.mkdir(parents=True,exist_ok=True);crops()
    build('User Guide',USER);build('Engineering Guide',ENGINEERING)
