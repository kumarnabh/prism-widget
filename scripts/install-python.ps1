# Private Python runtime, used by Setup when Windows has no compatible Python.
# Source: the Python Software Foundation's own x64 package on nuget.org. No installer, registry, PATH or administrator changes.
param([string]$ArchivePath)
$ErrorActionPreference='Stop'
if($PSVersionTable.PSEdition -eq 'Desktop'){$env:PSModulePath=[IO.Path]::Combine($PSHOME,'Modules')}
$prismRoot=Split-Path $PSScriptRoot -Parent
$version='3.14.11'
$checksum='8a4fa1ea5416120d30b6488ac4757cd0ccca3f132e3b7da22d696ccad30090ae'
$binaryChecksum='fc50e7da042c5afdf66de615ddeb8aeea12bbfe098edd81b82340dbd9d8d0da6'
$toolRoot=Join-Path $prismRoot "data\tools\python\$version"
$binary=Join-Path $toolRoot 'python.exe'
$archive=if($ArchivePath){[IO.Path]::GetFullPath($ArchivePath)}else{Join-Path $prismRoot "build\python-$version-windows-x64.zip"}
if(Test-Path -LiteralPath $toolRoot){
    if(-not (Test-Path -LiteralPath $binary) -or (Get-FileHash -LiteralPath $binary -Algorithm SHA256).Hash.ToLowerInvariant() -ne $binaryChecksum){throw "The existing private Python differs from the pinned runtime. It has been preserved; move this folder away and run Setup again: $toolRoot"}
    Write-Host "Verified private Python $version is already installed."
    return
}
if(-not (Test-Path -LiteralPath $archive)){
    if($ArchivePath){throw 'The supplied Python archive does not exist.'}
    New-Item -ItemType Directory -Force -Path (Split-Path $archive -Parent) | Out-Null
    $download=$archive+'.'+[guid]::NewGuid().ToString('N')+'.tmp'
    try{
        Write-Host "Downloading Python $version for this Prism folder (about 16 MB)..."
        [Net.ServicePointManager]::SecurityProtocol=[Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
        # Windows PowerShell's progress bar slows large downloads severely.
        $ProgressPreference='SilentlyContinue'
        try{Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/python/$version/python.$version.nupkg" -OutFile $download -UseBasicParsing -TimeoutSec 300}
        catch{throw "Python could not be downloaded from api.nuget.org ($($_.Exception.Message)). Check your network and run Setup again, or install 64-bit Python 3.14 yourself with the Python launcher. Python 3.15 and later are not supported yet."}
        if((Get-FileHash -LiteralPath $download -Algorithm SHA256).Hash.ToLowerInvariant() -ne $checksum){throw 'Python download checksum mismatch. Installation stopped.'}
        [IO.File]::Move($download,$archive)
    }finally{if(Test-Path -LiteralPath $download){Remove-Item -LiteralPath $download}}
}
if((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant() -ne $checksum){throw 'Python archive checksum mismatch. Installation stopped.'}
# Extract beside the destination, then rename, so an interrupted Setup never leaves a partial runtime in place.
$stage=$toolRoot+'.'+[guid]::NewGuid().ToString('N').Substring(0,8)
New-Item -ItemType Directory -Force -Path $stage | Out-Null
try{
    Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
    $zip=[IO.Compression.ZipFile]::OpenRead($archive)
    try{
        foreach($entry in $zip.Entries){
            # venv installs its own pip; skipping the bundled copy also avoids the package's longest paths.
            if($entry.FullName -notlike 'tools/*' -or $entry.FullName -like 'tools/Lib/site-packages/*' -or -not $entry.Name){continue}
            $target=Join-Path $stage $entry.FullName.Substring(6)
            [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$target)
        }
    }finally{$zip.Dispose()}
    if((Get-FileHash -LiteralPath (Join-Path $stage 'python.exe') -Algorithm SHA256).Hash.ToLowerInvariant() -ne $binaryChecksum){throw 'Extracted Python binary checksum mismatch. Do not run it.'}
    # Antivirus scanning can briefly hold newly extracted files.
    for($attempt=1;;$attempt++){
        try{[IO.Directory]::Move($stage,$toolRoot);break}catch{if($attempt -ge 10){throw};Start-Sleep -Milliseconds 500}
    }
}finally{if(Test-Path -LiteralPath $stage){Remove-Item -LiteralPath $stage -Recurse -Force}}
Write-Host "Installed checksum-verified Python $version for Prism. System Python and PATH unchanged."
