param([string]$Cache)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$target="$root/VORNE/Assets/Vorne/Art/Surfaces"
New-Item $target -ItemType Directory -Force | Out-Null
$assets=Import-Csv "$root/docs/qa/surfaces.csv"
foreach($entry in $assets){
    $name=$entry.file
    if($name -notmatch '^[a-zA-Z0-9_]+\.(jpg|hdr)$' -or $entry.download -notlike 'https://dl.polyhaven.org/file/ph-assets/*' -or
       $entry.original_sha256 -notmatch '^[a-fA-F0-9]{64}$'){throw "Invalid surface entry $name"}
    $file=Join-Path $target $name
    if(Test-Path -LiteralPath $file){
        if((Get-FileHash -LiteralPath $file).Hash -ne $entry.original_sha256){throw "Existing asset changed. Check $name."}
        continue
    }
    $temp="$file.download~"
    if($Cache -and (Test-Path -LiteralPath "$Cache/$name")){
        Copy-Item -LiteralPath "$Cache/$name" -Destination $temp
    }else{
        Invoke-WebRequest $entry.download -OutFile $temp -UserAgent 'VorneDev/0.1' -TimeoutSec 60 -MaximumRetryCount 2
    }
    if((Get-FileHash -LiteralPath $temp).Hash -ne $entry.original_sha256){throw "Checksum mismatch $name"}
    Move-Item -LiteralPath $temp -Destination $file
}
Write-Output "Verified $($assets.Count) surface sources."
