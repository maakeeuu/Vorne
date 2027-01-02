#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Out,
    [string]$Editor=$env:UNITY_EDITOR
)
# Additional public GameClient counters in one disposable QA client. Stock server required.
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath("$PSScriptRoot/../../../..")
$Out=[IO.Path]::GetFullPath($Out)
if(Test-Path -LiteralPath $Out){throw 'Use a new client build path.'}
if(Test-Path -LiteralPath "$root/VORNE/Temp/UnityLockfile"){throw 'Close the QA editor first.'}
if(!(Test-Path -LiteralPath "$root/VORNE/Assets/Vorne/Runtime/NetworkProbe.cs")){throw 'Use a Harbor checkout.'}
$copies=@{}
try{
    $name='WatchJoin'
    $src=Join-Path $PSScriptRoot "$name.cs"
    $dest="$root/VORNE/Assets/$name.cs"
    if((Test-Path -LiteralPath $dest) -or (Test-Path -LiteralPath "$dest.meta")){throw "Staging path occupied for $name"}
    $hash=(Get-FileHash -LiteralPath $src).Hash
    [IO.File]::Copy($src,$dest,$false)
    $copies[$dest]=$hash
    $meta="fileFormatVersion: 2`nguid: $([guid]::NewGuid().ToString('N'))`n"
    [IO.File]::WriteAllText("$dest.meta",$meta,[Text.UTF8Encoding]::new($false))
    $copies["$dest.meta"]=(Get-FileHash -LiteralPath "$dest.meta").Hash
    & "$root/Tools/Unity.ps1" -Task Client -Out $Out -QA -Editor $Editor
    if(!(Select-String -Quiet -LiteralPath "$Out/Reports/Client.log" -Pattern '^VORNE Succeeded .* errors=0 ')){
        throw 'Check Client.log.'
    }
}finally{
    foreach($file in $copies.Keys){
        if(!(Test-Path -LiteralPath $file)){continue}
        if((Get-FileHash -LiteralPath $file).Hash -cne $copies[$file]){
            Write-Warning "Leaving modified staging file $file"
        }else{Remove-Item -LiteralPath $file}
    }
}
'Built the isolated Harbor join client.'
