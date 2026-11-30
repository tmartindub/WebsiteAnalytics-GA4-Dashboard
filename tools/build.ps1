$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
& dotnet build (Join-Path $projectRoot 'WebsiteAnalytics.csproj') -c Release --disable-build-servers -p:MSBuildEnableWorkloadResolver=false
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
