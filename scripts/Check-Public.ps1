[CmdletBinding()]
param([switch]$IncludePackage)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$seen=0
$pattern='(?i)(?:[a-z]:[\\/]+Users[\\/]+[^<%*\\/]+[\\/]|[a-z]:[\\/]+(?:stuff|study|download|document)(?:[\\/]|$)|S-1-5-21-[0-9-]{20,}|(?:AKIA|ASIA)[A-Z0-9]{16}|GameLiftSecretKey\s*=|gh[pousr]_[a-z0-9]{35,}|github_pat_[a-z0-9_]{40,}|sk-(?:proj-)?[a-z0-9_-]{32,}|-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----)'
foreach($item in Get-ChildItem -LiteralPath $root -File -Recurse -Force){
    $rel=$item.FullName.Substring($root.Length+1)
    if($rel -match '^(\.git|dist)\\'){continue}
    if($rel -match '(?i)(^|\\)(CleanDesk\.local\.txt|cleandesk_private|_verification|Engines|\.env[^\\]*)(\\|$)|\.(tsv|csv|db|log|yaml|dmp|bak|pfx|key|zip|exe|dll|pdb)$'){throw "Unexpected private or binary file $rel"}
    if($item.Extension -in '.png','.ico'){continue}
    if([IO.File]::ReadAllText($item.FullName) -match $pattern){throw "Review potentially sensitive text in $rel"}
    $seen++
}
"Checked $seen source files"
if($IncludePackage){
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $file=Join-Path $root 'dist\CleanDesk-1.7.1-beta.1-win-x64.zip'
    if((Get-FileHash -LiteralPath $file).Hash -ne (Get-Content -LiteralPath "$file.sha256").Split(' ')[0]){throw 'ZIP digest mismatch'}
    $z=[IO.Compression.ZipFile]::OpenRead($file)
    try{
        $allowed=@('CleanDesk.exe','Winapp2.ini','LICENSE','licenses/Winapp2-License.md','README.md','README.zh-CN.md','PRIVACY.md','SECURITY.md','THIRD_PARTY_NOTICES.md') | ForEach-Object {'CleanDesk/'+$_}
        $found=@()
        foreach($entry in $z.Entries){
            $name=$entry.FullName.Replace('\','/')
            if($name -cnotin $allowed -or $name -in $found -or $entry.Length -gt 12MB){throw 'Unexpected ZIP member'}
            $found+=$name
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
