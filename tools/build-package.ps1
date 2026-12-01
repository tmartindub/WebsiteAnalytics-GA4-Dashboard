param([ValidateSet('x86','x64')][string]$Architecture='x64',[switch]$SkipPublish)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path -Parent $PSScriptRoot
if (-not $SkipPublish) {
    & (Join-Path $PSScriptRoot 'publish-standalone.ps1') -Architecture $Architecture
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
$executable=Join-Path $projectRoot "bin\Standalone\win-$Architecture\WebsiteAnalytics.exe"
if (-not (Test-Path -LiteralPath $executable)) { throw 'Publish the standalone executable first.' }
$payload=Join-Path $projectRoot "bin\PackagePayload\win-$Architecture"
New-Item -ItemType Directory -Path $payload -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $payload 'Documentation') -Force | Out-Null
Copy-Item -LiteralPath $executable -Destination (Join-Path $payload 'WebsiteAnalytics.exe') -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'LICENSE') -Destination (Join-Path $payload 'LICENSE.txt') -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'help\ThirdPartyNotices.txt') -Destination (Join-Path $payload 'Third-party notices.txt') -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'docs\guides\Website_Analytics_2_0_User_Guide.docx'),(Join-Path $projectRoot 'docs\guides\Website_Analytics_2_0_Engineering_Guide.docx'),(Join-Path $projectRoot 'docs\guides\Website_Analytics_2_0_Quick_Start_Guide.docx'),(Join-Path $projectRoot 'docs\pdf\Website_Analytics_2_0_User_Guide.pdf'),(Join-Path $projectRoot 'docs\pdf\Website_Analytics_2_0_Engineering_Guide.pdf'),(Join-Path $projectRoot 'docs\pdf\Website_Analytics_2_0_Quick_Start_Guide.pdf') -Destination (Join-Path $payload 'Documentation') -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'docs\guides\Standalone_Distribution.txt') -Destination (Join-Path $payload 'Read me.txt') -Force
$projectFile=Join-Path $projectRoot "source distributions\WebsiteAnalytics-2.0-win-$Architecture.wiproj"
$edition=if ($Architecture -eq 'x86') { '32-bit' } else { '64-bit' }
[xml]$projectMetadata=Get-Content -LiteralPath (Join-Path $projectRoot 'WebsiteAnalytics.csproj') -Raw
$buildNumber=[int]$projectMetadata.Project.PropertyGroup.BuildNumber
if ($buildNumber -lt 1 -or $buildNumber -gt 65535) { throw 'BuildNumber must be between 1 and 65535.' }
$fileVersion=[Diagnostics.FileVersionInfo]::GetVersionInfo($executable).FileVersion
if ($fileVersion -ne "2.0.0.$buildNumber") { throw 'Republish the executable so its build number matches the project.' }
$prerequisites=@('Windows 10 or later|Windows10|https://www.microsoft.com/windows')
if ($Architecture -eq 'x64') { $prerequisites+='64-bit Windows|Windows-x64|https://www.microsoft.com/windows' }
$package=[ordered]@{
    schema='PackageStudioPro.Project.v1';productName="Website Analytics 2.0 $edition";publisher='Tommy Martin';version="2.0.0.$buildNumber";installFolder="{localappdata}\Programs\Website Analytics 2.0 $edition"
    licenseText=[System.IO.File]::ReadAllText((Join-Path $projectRoot 'LICENSE'))
    signingEnabled=$false;signToolPath='signtool.exe';signingCertificatePath='';timestampUrl='http://timestamp.digicert.com'
    files=@(Get-ChildItem -LiteralPath $payload -Recurse -File | Sort-Object FullName | ForEach-Object FullName)
    shortcuts=@("StartMenu|Website Analytics 2.0 $edition|WebsiteAnalytics.exe","Desktop|Website Analytics 2.0 $edition|WebsiteAnalytics.exe","StartMenu|Website Analytics User Guide $edition|Documentation\Website_Analytics_2_0_User_Guide.pdf","StartMenu|Website Analytics Quick Start $edition|Documentation\Website_Analytics_2_0_Quick_Start_Guide.pdf")
    registry=@();environment=@();pathEntries=@();fileAssociations=@()
    prerequisites=$prerequisites
    features=@('Core|Required|Standalone application with included .NET and WebView2 runtimes','Documentation|Required|Illustrated User, Quick Start and Engineering Guides')
}
$package | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $projectFile -Encoding UTF8
$output=Join-Path $projectRoot "export\PackageStudioPro-2.0-win-$Architecture"
& 'C:\New Delphi Projects\Package Studio Pro\bin\WIPBuild.exe' $projectFile $output
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Get-ChildItem -LiteralPath $output -Filter '*Setup.exe' | Select-Object FullName,Length
