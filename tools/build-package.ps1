param([ValidateSet('x86','x64')][string]$Architecture='x64',[switch]$SkipPublish)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
[xml]$project=Get-Content -LiteralPath (Join-Path $root 'WebsiteAnalytics.csproj') -Raw
$build=[int]$project.Project.PropertyGroup.BuildNumber
$version="2.1.0.$build"
$compiled=Join-Path $root "bin\Distribution\win-$Architecture"
if(!$SkipPublish) {
 & dotnet publish (Join-Path $root 'WebsiteAnalytics.csproj') -r "win-$Architecture" "-p:PlatformTarget=$Architecture" -p:PublishProfile=Standalone -p:PublicDistribution=true -p:DebugType=None -p:DebugSymbols=false "-p:PublishDir=$compiled\" --disable-build-servers -p:MSBuildEnableWorkloadResolver=false
 if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
}
$exe=Join-Path $compiled 'WebsiteAnalytics.exe'
if(!(Test-Path -LiteralPath $exe)){throw 'Distribution executable missing'}
if((Get-Item -LiteralPath $exe).VersionInfo.FileVersion -ne $version){throw "Executable must have version $version"}
$payload=Join-Path $root "release\win-$Architecture"
New-Item -ItemType Directory -Path (Join-Path $payload 'Documentation') -Force|Out-Null
$files=[ordered]@{'WebsiteAnalytics.exe'=$exe;'LICENSE.txt'=(Join-Path $root 'LICENSE');'Third-party notices.txt'=(Join-Path $root 'help\ThirdPartyNotices.txt');'Read me.txt'=(Join-Path $root 'docs\guides\Standalone_Distribution.txt')}
foreach($guide in @('User_Guide','Engineering_Guide','Quick_Start_Guide')) {
 foreach($extension in @('docx','pdf')) {
  $folder=if($extension -eq 'docx'){'docs\guides'}else{'docs\pdf'}
  $name="Website_Analytics_2_1_$guide.$extension"
  $files["Documentation/$name"]=Join-Path $root "$folder\$name"
 }
}
foreach($entry in $files.GetEnumerator()){Copy-Item -LiteralPath $entry.Value -Destination (Join-Path $payload $entry.Key) -Force}
$manifest=[ordered]@{product='Website Analytics 2.1';build=$build;fileVersion=$version;architecture=$Architecture;publicDistribution=$true;license='MIT';languages=35;members=@()}
foreach($entry in $files.GetEnumerator()){$file=Join-Path $payload $entry.Key;$manifest.members+=@{name=$entry.Key;bytes=(Get-Item -LiteralPath $file).Length;sha256=(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()}}
$manifest|ConvertTo-Json -Depth 6|Set-Content -LiteralPath (Join-Path $payload 'Package_Manifest.json') -Encoding UTF8
$portable=Join-Path $root 'export\Portable';New-Item -ItemType Directory -Path $portable -Force|Out-Null
$zip=Join-Path $portable "WebsiteAnalytics-2.1-Build$build-win-$Architecture.zip"
Add-Type -AssemblyName System.IO.Compression
if(Test-Path -LiteralPath $zip){Remove-Item -LiteralPath $zip -Force}
$archive=[IO.Compression.ZipFile]::Open($zip,[IO.Compression.ZipArchiveMode]::Create)
try{foreach($name in @($files.Keys)+@('Package_Manifest.json')){[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,(Join-Path $payload $name),$name,[IO.Compression.CompressionLevel]::Fastest)|Out-Null}}finally{$archive.Dispose()}
$bits=if($Architecture -eq 'x64'){'64'}else{'32'}
$package=[ordered]@{schema='PackageStudioPro.Project.v1';productName="Website Analytics 2.1 $bits-bit";publisher='Website Analytics';version=$version;installFolder="{localappdata}\Programs\Website Analytics 2.1 $bits-bit";licenseText=[IO.File]::ReadAllText((Join-Path $root 'LICENSE'));signingEnabled=$false;signToolPath='';signingCertificatePath='';timestampUrl='http://timestamp.digicert.com';files=@();shortcuts=@("StartMenu|Website Analytics 2.1 $bits-bit|WebsiteAnalytics.exe","Desktop|Website Analytics 2.1 $bits-bit|WebsiteAnalytics.exe","StartMenu|Website Analytics User Guide $bits-bit|Documentation\Website_Analytics_2_1_User_Guide.pdf","StartMenu|Website Analytics Quick Start $bits-bit|Documentation\Website_Analytics_2_1_Quick_Start_Guide.pdf");registry=@();environment=@();pathEntries=@();fileAssociations=@();prerequisites=@('Windows 10 or later|Windows10|https://www.microsoft.com/windows');features=@('Core|Required|Application with 35 interface languages and included runtime components','Documentation|Required|User, Quick Start and Engineering Guides')}
if($Architecture -eq 'x64'){$package.prerequisites+=@('64-bit Windows|Windows-x64|https://www.microsoft.com/windows')}
foreach($name in @($files.Keys)+@('Package_Manifest.json')){$package.files+=@(Join-Path $payload $name)}
$authoring=Join-Path $root "source distributions\WebsiteAnalytics-2.1-win-$Architecture.wiproj"
$package|ConvertTo-Json -Depth 8|Set-Content -LiteralPath $authoring -Encoding UTF8
$builder=Join-Path (Split-Path -Parent $root) 'Package Studio Pro\bin\WIPBuild.exe'
if(!(Test-Path -LiteralPath $builder)){throw 'Install Package Studio Pro beside this project to build its installer'}
$out=Join-Path $root "export\PackageStudioPro-2.1-win-$Architecture"
& $builder $authoring $out
if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
# Authoring reports use portable path tokens; the embedded installer already uses relative payload paths.
foreach($report in @('build-report.txt','safety-report.txt')){
 $path=Join-Path $out $report
 $text=[IO.File]::ReadAllText($path).Replace($env:USERPROFILE,'{userprofile}').Replace($root,'{project}')
 [IO.File]::WriteAllText($path,$text,[Text.UTF8Encoding]::new($false))
}
# Refresh the authoring export after scrubbing its reports, without adding any working files.
$exportZip=Join-Path $out "Website Analytics 2.1 $bits-bit Export.zip"
if(Test-Path -LiteralPath $exportZip){Remove-Item -LiteralPath $exportZip -Force}
$archive=[IO.Compression.ZipFile]::Open($exportZip,[IO.Compression.ZipArchiveMode]::Create)
try{foreach($file in Get-ChildItem -LiteralPath $out -Recurse -File){if($file.FullName -eq $exportZip){continue};$relative=[IO.Path]::GetRelativePath($out,$file.FullName).Replace('\','/');[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$file.FullName,$relative,[IO.Compression.CompressionLevel]::Fastest)|Out-Null}}finally{$archive.Dispose()}
Get-Item -LiteralPath $zip,$exportZip,(Join-Path $out "WebsiteAnalytics2.1$bits-bit`Setup.exe")|Select-Object FullName,Length
