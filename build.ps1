[CmdletBinding()]
param([string]$OutputDir = (Join-Path $PSScriptRoot 'dist'), [switch]$Test)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
& (Join-Path $root 'scripts\Check-Public.ps1')
$CoreRoot=$root
. (Join-Path $root 'scripts\Compile.ps1')
foreach($name in @('README.md','README.zh-CN.md','PRIVACY.md','SECURITY.md','THIRD_PARTY_NOTICES.md','LICENSE')){
    Copy-Item -LiteralPath (Join-Path $root $name) -Destination $stage
}
$licenses=New-Item -ItemType Directory -Path (Join-Path $stage 'licenses')
Copy-Item -LiteralPath (Join-Path $root 'licenses\Winapp2-License.md') -Destination $licenses.FullName
$zip = Join-Path $out 'CleanDesk-1.8.3-beta.1-win-x64.zip'
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($stage,$zip,[IO.Compression.CompressionLevel]::Optimal,$true)
$line = (Get-FileHash -LiteralPath $zip).Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($zip)
[IO.File]::WriteAllText("$zip.sha256",$line+[Environment]::NewLine,[Text.Encoding]::ASCII)
Write-Output $line
$source = Join-Path $out 'CleanDesk-1.8.3-beta.1-source.zip'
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
