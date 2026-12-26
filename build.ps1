[CmdletBinding()]
param([string]$OutputDir = (Join-Path $PSScriptRoot 'dist'), [switch]$Test)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
& (Join-Path $root 'scripts\Check-Public.ps1')
$fx = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fx 'csc.exe'
if (!(Test-Path -LiteralPath $csc)) {throw 'Windows x64 with .NET Framework 4.8 is required.'}
if (Test-Path -LiteralPath $OutputDir) {throw 'Output already exists. Choose a new -OutputDir.'}
$rules = Join-Path $root 'assets\Winapp2.ini'
if ((Get-FileHash -LiteralPath $rules).Hash -ne 'BF106CA3B4205E6B1B18F802CBAAE430B67A5CD6591CF64DC293757EC78F60E9') {throw 'Rule hash mismatch'}
$out = (New-Item -ItemType Directory -Path $OutputDir).FullName
$stage = (New-Item -ItemType Directory -Path (Join-Path $out 'CleanDesk')).FullName
$obj = (New-Item -ItemType Directory -Path (Join-Path $out 'obj')).FullName
$app = Join-Path $stage 'CleanDesk.exe'
$flags = @('/nologo','/codepage:65001','/optimize+','/platform:x64','/target:winexe')
Push-Location -LiteralPath $root
try {
    $refs = @("/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll","/r:$fx\System.Xaml.dll",'/r:System.IO.Compression.dll','/r:System.Management.dll')
    $sources = @('App','Advice','LocalProfile','GameData','TempArea','Coverage','Engines','Folders','Hub','Past','Removal','Rules','Scan','Scope','Source','Version','CachePolicy','StorageReport','Packages','BlockCache') | ForEach-Object { "src\$_.cs" }
    $resources = @('/win32icon:assets\Qingyu.ico','/resource:assets\Main.xaml,Main.xaml','/resource:assets\Qingyu.png,Qingyu.png')
    & $csc @flags @refs @resources "/out:$app" @sources
    if ($LASTEXITCODE -or !(Test-Path -LiteralPath $app)) {throw 'Application compilation failed'}
    Copy-Item -LiteralPath $rules -Destination $stage
    if ($Test) {
        $probe=Join-Path $obj 'Verification.exe'
        & $csc /nologo /codepage:65001 /platform:x64 /target:exe /main:Verification "/out:$probe" @refs @resources @sources tests\Verification.cs
        if ($LASTEXITCODE) {throw 'Test build failed'}
        if (!(Test-Path -LiteralPath $probe)) {throw 'Test executable unavailable'}
        Copy-Item -LiteralPath $rules -Destination $obj
        & $probe
        if ($LASTEXITCODE) {throw 'Tests failed'}
    }
    foreach($name in @('README.md','README.zh-CN.md','PRIVACY.md','SECURITY.md','THIRD_PARTY_NOTICES.md','LICENSE')){
        Copy-Item -LiteralPath $name -Destination $stage
    }
    $licenses=New-Item -ItemType Directory -Path (Join-Path $stage 'licenses')
    Copy-Item -LiteralPath 'licenses\Winapp2-License.md' -Destination $licenses.FullName
    foreach($file in @($app,(Join-Path $stage 'Winapp2.ini'))){
        if(!(Test-Path -LiteralPath $file)){throw 'Runtime file unavailable, stop packaging.'}
    }
    $zip = Join-Path $out 'CleanDesk-1.8.2-beta.1-win-x64.zip'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($stage,$zip,[IO.Compression.CompressionLevel]::Optimal,$true)
    $line = (Get-FileHash -LiteralPath $zip).Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($zip)
    [IO.File]::WriteAllText("$zip.sha256",$line+[Environment]::NewLine,[Text.Encoding]::ASCII)
    Write-Output $line
    $source = Join-Path $out 'CleanDesk-1.8.2-beta.1-source.zip'
    $archive = [IO.Compression.ZipFile]::Open($source,[IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach($rel in Get-Content -LiteralPath (Join-Path $root 'scripts\PublicFiles.txt')){
            $path = Join-Path $root $rel
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$path,"CleanDesk/$rel",[IO.Compression.CompressionLevel]::Optimal)
        }
    } finally { $archive.Dispose() }
    $line = (Get-FileHash -LiteralPath $source).Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($source)
    [IO.File]::WriteAllText("$source.sha256",$line+[Environment]::NewLine,[Text.Encoding]::ASCII)
    Write-Output $line
    & (Join-Path $root 'scripts\Check-Public.ps1') -IncludePackage -PackageDir $out
} finally { Pop-Location }
