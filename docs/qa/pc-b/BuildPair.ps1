#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Out,
    [string]$Editor=$env:UNITY_EDITOR
)
# Stage only in a closed QA checkout. Never write into a player's normal build.
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath("$PSScriptRoot/../../..")
$Out=[IO.Path]::GetFullPath($Out)
if(Test-Path -LiteralPath $Out){throw 'Use a fresh build directory.'}
if(Test-Path -LiteralPath "$root/VORNE/Temp/UnityLockfile"){throw 'Close the QA editor first.'}
if(!(Test-Path -LiteralPath "$root/Tools/Unity.ps1" -PathType Leaf)){throw 'Use a Harbor checkout.'}
$files=@{}
try{
    foreach($name in 'Exchange','PlayerMapCheck'){
        $src=Join-Path $PSScriptRoot "$name.cs"
        $dest=Join-Path $root "VORNE/Assets/W02R$name.cs"
        if((Test-Path -LiteralPath $dest) -or (Test-Path -LiteralPath "$dest.meta")){throw "Staging path occupied for $name."}
        $hash=(Get-FileHash -LiteralPath $src).Hash
        [IO.File]::Copy($src,$dest,$false)
        $files[$dest]=$hash
        $meta="fileFormatVersion: 2`nguid: $([guid]::NewGuid().ToString('N'))`n"
        [IO.File]::WriteAllText("$dest.meta",$meta,[Text.UTF8Encoding]::new($false))
        $files["$dest.meta"]=(Get-FileHash -LiteralPath "$dest.meta").Hash
    }
    foreach($task in 'Server','Client'){
        & "$root/Tools/Unity.ps1" -Editor $Editor -Out $Out -Task $task -QA
        if(!(Select-String -LiteralPath "$Out/Reports/$task.log" -Pattern '^VORNE Succeeded .* errors=0 ')){
            throw "Check $task BuildReport."
        }
    }
}finally{
    foreach($file in $files.Keys){
        if(!(Test-Path -LiteralPath $file)){continue}
        if((Get-FileHash -LiteralPath $file).Hash -cne $files[$file]){
            Write-Warning "Retaining changed staging file $file"
        }else{Remove-Item -LiteralPath $file}
    }
}
'Built W02-R comparison players.'
