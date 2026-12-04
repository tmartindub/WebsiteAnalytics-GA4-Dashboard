param([ValidateSet('x86','x64')][string]$Architecture='x64')
$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
$projectRoot=Split-Path -Parent $PSScriptRoot
$cabinet=Join-Path $PSScriptRoot $(if ($Architecture -eq 'x86') { 'vendor\WebView2Runtime.x86.cab' } else { 'vendor\WebView2Runtime.cab' })
$downloadUrl=if ($Architecture -eq 'x86') { 'https://msedge.sf.dl.delivery.mp.microsoft.com/filestreamingservice/files/7bf8ee1e-f135-489c-81a6-d1f540583f17/Microsoft.WebView2.FixedVersionRuntime.158.0.4370.45.x86.cab' } else { 'https://msedge.sf.dl.delivery.mp.microsoft.com/filestreamingservice/files/4fe269a2-de5a-488b-b6a0-9d9a42d641b8/Microsoft.WebView2.FixedVersionRuntime.158.0.4370.45.x64.cab' }
$expectedSize=if ($Architecture -eq 'x86') { 364223904 } else { 438192275 }
if (-not (Test-Path -LiteralPath $cabinet)) {
    New-Item -ItemType Directory -Path (Split-Path -Parent $cabinet) -Force | Out-Null
    Invoke-WebRequest -Uri $downloadUrl -OutFile ($cabinet+'.download')
    Move-Item -LiteralPath ($cabinet+'.download') -Destination $cabinet
}
if ((Get-Item -LiteralPath $cabinet).Length -ne $expectedSize) { throw 'The included Microsoft WebView2 CAB is incomplete or differs from the pinned release.' }
& dotnet publish (Join-Path $projectRoot 'WebsiteAnalytics.csproj') -r "win-$Architecture" "-p:PlatformTarget=$Architecture" -p:PublishProfile=Standalone --disable-build-servers -p:MSBuildEnableWorkloadResolver=false
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$publishDirectory=Join-Path $projectRoot "bin\Development\win-$Architecture"
Get-ChildItem -LiteralPath $publishDirectory -Filter 'Microsoft.Web.WebView2.*.xml' -File | ForEach-Object { Remove-Item -LiteralPath $_.FullName -Force }
