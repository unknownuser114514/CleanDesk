# Shared compiler. Set the source and output roots in the calling build script.
$fx = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fx 'csc.exe'
if (!(Test-Path -LiteralPath $csc)) {throw 'Windows x64 with .NET Framework 4.8 is required.'}
if (Test-Path -LiteralPath $OutputDir) {throw 'Output already exists. Choose a new -OutputDir.'}
$rules = Join-Path $CoreRoot 'assets\Winapp2.ini'
if ((Get-FileHash -LiteralPath $rules).Hash -ne 'BF106CA3B4205E6B1B18F802CBAAE430B67A5CD6591CF64DC293757EC78F60E9') {throw 'Rule hash mismatch'}
$out = (New-Item -ItemType Directory -Path $OutputDir).FullName
$stage = (New-Item -ItemType Directory -Path (Join-Path $out 'CleanDesk')).FullName
$obj = (New-Item -ItemType Directory -Path (Join-Path $out 'obj')).FullName
$app = Join-Path $stage 'CleanDesk.exe'
$flags = @('/nologo','/codepage:65001','/optimize+','/platform:x64','/target:winexe')
Push-Location -LiteralPath $root
try {
    $refs = @("/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll","/r:$fx\System.Xaml.dll",'/r:System.IO.Compression.dll','/r:System.Management.dll')
    $sources = @('App','Advice','LocalProfile','GameData','TempArea','Coverage','Engines','Folders','Hub','Past','Removal','Rules','Scan','Scope','Source','Version','CachePolicy','StorageReport','Packages','BlockCache','DirectoryReader','ReviewWindow') | ForEach-Object {
        if($_ -in 'Version','LocalProfile'){Join-Path $root "src\$_.cs"}
        else{Join-Path $CoreRoot "src\$_.cs"}
    }
    # Reuse the 256 px PNG frame already in the project icon, without resampling.
    $logo = Join-Path $obj 'Logo.png'
    $icons = [IO.File]::ReadAllBytes((Join-Path $CoreRoot 'assets\Qingyu.ico'))
    for($i=0;$i -lt [BitConverter]::ToUInt16($icons,4);$i++){
        $entry=6+16*$i
        if($icons[$entry] -ne 0 -or $icons[$entry+1] -ne 0){continue}
        $length=[BitConverter]::ToUInt32($icons,$entry+8)
        $offset=[BitConverter]::ToUInt32($icons,$entry+12)
        if([BitConverter]::ToUInt32($icons,$offset) -ne 0x474E5089){continue}
        $output=[IO.File]::Open($logo,[IO.FileMode]::CreateNew)
        try{$output.Write($icons,$offset,$length)}finally{$output.Dispose()}
        break
    }
    if(!(Test-Path -LiteralPath $logo)){throw 'No 256 px PNG frame in application icon'}
    $packed = Join-Path $obj 'Winapp2.ini.gz'
    $stream = [IO.File]::Open($packed,[IO.FileMode]::CreateNew)
    try {
        $gzip = [IO.Compression.GZipStream]::new($stream,[IO.Compression.CompressionLevel]::Optimal)
        try{$inputRules=[IO.File]::ReadAllBytes($rules);$gzip.Write($inputRules,0,$inputRules.Length)}finally{$gzip.Dispose()}
    } finally {$stream.Dispose()}
    $resources = @("/win32icon:$CoreRoot\assets\Qingyu.ico",'/resource:assets\Main.xaml,Main.xaml',"/resource:$logo,Qingyu.png","/resource:$packed,Winapp2.ini.gz")
    & $csc @flags @refs @resources "/out:$app" @sources
    if ($LASTEXITCODE -or !(Test-Path -LiteralPath $app)) {throw 'Application compilation failed'}
    if ($Test) {
        $probe=Join-Path $obj 'Verification.exe'
        & $csc /nologo /codepage:65001 /platform:x64 /target:exe /main:Verification "/out:$probe" @refs @resources @sources tests\Verification.cs
        if ($LASTEXITCODE) {throw 'Test build failed'}
        if (!(Test-Path -LiteralPath $probe)) {throw 'Test executable unavailable'}
        & $probe
        if ($LASTEXITCODE) {throw 'Tests failed'}
    }
} finally { Pop-Location }
