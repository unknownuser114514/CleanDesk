[CmdletBinding()]
param([switch]$IncludePackage,[string]$PackageDir)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$seen=0
if(!$PackageDir){$PackageDir=Join-Path $root 'dist'}
$manifest=@(Get-Content -LiteralPath (Join-Path $root 'scripts\PublicFiles.txt'))
$approved=@()
foreach($rel in $manifest){
    if($rel -cnotmatch '^(?:[a-zA-Z0-9_.-]+/)*[a-zA-Z0-9_.-]+$' -or $rel -match '(^|/)(\.{1,2}|\.git|dist)(/|$)' -or $rel -in $approved){throw 'Invalid source manifest'}
    $approved+=$rel
    $path=Join-Path $root $rel
    if(!(Test-Path -LiteralPath $path -PathType Leaf)){throw "Missing source $rel"}
    while($path -ne $root){
        if(!$path -or ((Get-Item -Force -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Unexpected source link'}
        $path=Split-Path $path -Parent
    }
}
$pattern='(?i)(?:[a-z]:[\\/]+Users[\\/]+[^<%*\\/]+[\\/]|[a-z]:[\\/]+(?:stuff|study|download|document)(?:[\\/]|$)|S-1-5-21-[0-9-]{20,}|(?:AKIA|ASIA)[A-Z0-9]{16}|GameLiftSecretKey\s*=|gh[pousr]_[a-z0-9]{35,}|github_pat_[a-z0-9_]{40,}|sk-(?:proj-)?[a-z0-9_-]{32,}|-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----)'
foreach($item in Get-ChildItem -LiteralPath $root -File -Recurse -Force){
    $rel=$item.FullName.Substring($root.Length+1)
    if($rel -match '^(\.git|dist)\\'){continue}
    if($rel -match '(?i)(^|\\)(CleanDesk\.(local|settings)\.txt|cleandesk_private|_verification|Engines|\.env[^\\]*)(\\|$)|\.(tsv|csv|db|log|yaml|dmp|bak|pfx|key|zip|exe|dll|pdb)$'){throw "Unexpected private or binary file $rel"}
    if($rel.Replace('\','/') -cnotin $approved){throw "Unlisted source file $rel"}
    if($item.Extension -in '.png','.ico'){continue}
    if([IO.File]::ReadAllText($item.FullName) -match $pattern){throw "Review potentially sensitive text in $rel"}
    $seen++
}
"Checked $seen source files"
if($IncludePackage){
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $file=Join-Path $PackageDir 'CleanDesk-1.8.2-beta.1-win-x64.zip'
    $source=Join-Path $PackageDir 'CleanDesk-1.8.2-beta.1-source.zip'
    foreach($zip in $file,$source){
        $expected=(Get-FileHash -LiteralPath $zip).Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($zip)
        if([IO.File]::ReadAllText("$zip.sha256").TrimEnd() -cne $expected){throw 'ZIP digest mismatch'}
    }
    function Test-ArchiveFile($entry,$path){
        $stream=$entry.Open()
        try{
            if((Get-FileHash -InputStream $stream -Algorithm SHA256).Hash -ne (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash){throw "Archive content mismatch $($entry.FullName)"}
        }finally{$stream.Dispose()}
    }
    $z=[IO.Compression.ZipFile]::OpenRead($source)
    try{
        $found=@()
        foreach($entry in $z.Entries){
            $name=$entry.FullName
            if(!$name.StartsWith('CleanDesk/') -or $name.Substring(10) -cnotin $approved -or $name -in $found){throw 'Unexpected source member'}
            $found+=$name
            Test-ArchiveFile $entry (Join-Path $root $name.Substring(10))
        }
        if($found.Count -ne $approved.Count){throw 'Incomplete source archive'}
        "Source ZIP checked, $($found.Count) files"
    }finally{$z.Dispose()}
    $exe=Join-Path $PackageDir 'CleanDesk\CleanDesk.exe'
    if((Get-Item -LiteralPath $exe).VersionInfo.ProductVersion -cne '1.8.2-beta.1'){throw 'Release version mismatch'}
    $z=[IO.Compression.ZipFile]::OpenRead($file)
    try{
        $allowed=@('CleanDesk.exe','Winapp2.ini','LICENSE','licenses/Winapp2-License.md','README.md','README.zh-CN.md','PRIVACY.md','SECURITY.md','THIRD_PARTY_NOTICES.md') | ForEach-Object {'CleanDesk/'+$_}
        $found=@()
        foreach($entry in $z.Entries){
            $name=$entry.FullName.Replace('\','/')
            if($name -cnotin $allowed -or $name -in $found -or $entry.Length -gt 12MB){throw 'Unexpected ZIP member'}
            $found+=$name
            $rel=$name.Substring(10)
            if($rel -eq 'CleanDesk.exe'){Test-ArchiveFile $entry $exe}
            elseif($rel -eq 'Winapp2.ini'){Test-ArchiveFile $entry (Join-Path $root 'assets\Winapp2.ini')}
            else{Test-ArchiveFile $entry (Join-Path $root $rel)}
            $stream=$entry.Open()
            $tmp=New-Object IO.MemoryStream
            try{$stream.CopyTo($tmp);$bytes=$tmp.ToArray()}finally{$stream.Dispose();$tmp.Dispose()}
            if([Text.Encoding]::UTF8.GetString($bytes) -match $pattern){throw "Review strings in $name"}
            if($name.EndsWith('.exe')){
                foreach($offset in 0,1){
                    if([Text.Encoding]::Unicode.GetString($bytes,$offset,$bytes.Length-$offset) -match $pattern){throw "Review UTF16 in $name"}
                }
            }
        }
        if($found.Count -ne $allowed.Count){throw 'Missing package file'}
        "ZIP checked, $($found.Count) allowed files"
    }finally{$z.Dispose()}
}
