$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
$projectRoot=Split-Path -Parent $PSScriptRoot
$cabinet=Join-Path $PSScriptRoot 'vendor\WebView2Runtime.cab'
$downloadUrl='https://msedge.sf.dl.delivery.mp.microsoft.com/filestreamingservice/files/4fe269a2-de5a-488b-b6a0-9d9a42d641b8/Microsoft.WebView2.FixedVersionRuntime.158.0.4370.45.x64.cab'
if (-not (Test-Path -LiteralPath $cabinet)) {
    New-Item -ItemType Directory -Path (Split-Path -Parent $cabinet) -Force | Out-Null
    Invoke-WebRequest -Uri $downloadUrl -OutFile ($cabinet+'.download')
    Move-Item -LiteralPath ($cabinet+'.download') -Destination $cabinet
}
if ((Get-Item -LiteralPath $cabinet).Length -ne 438192275) { throw 'The included Microsoft WebView2 CAB is incomplete or differs from the pinned release.' }
& dotnet publish (Join-Path $projectRoot 'WebsiteAnalytics.csproj') -p:PublishProfile=Standalone --disable-build-servers -p:MSBuildEnableWorkloadResolver=false
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$publishDirectory=Join-Path $projectRoot 'bin\Standalone\win-x64'
Get-ChildItem -LiteralPath $publishDirectory -Filter 'Microsoft.Web.WebView2.*.xml' -File | ForEach-Object { Remove-Item -LiteralPath $_.FullName -Force }
