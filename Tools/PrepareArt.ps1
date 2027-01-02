#requires -Version 7.2
[CmdletBinding()]
param(
    [string]$Blender=$env:BLENDER_EXE,
    [string]$Cache,
    [string]$Editor=$env:UNITY_EDITOR,
    [switch]$Verify
)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$project=Join-Path $root 'VORNE'
$art=Join-Path $project 'Assets/Vorne/Art'
$local=Join-Path $root 'SourceArt/Local'
$tools=Join-Path $root 'Tools/Blender'
$reports=Join-Path $root 'Build/Reports'
if(Test-Path "$project/Temp/UnityLockfile"){throw 'Close the Unity editor for this checkout before preparing art.'}
if(!$Blender){
    $Blender=(Get-Command blender.exe -ErrorAction SilentlyContinue).Source
    if(!$Blender){$Blender="$env:ProgramFiles/Blender Foundation/Blender 5.3/blender.exe"}
}
if(!(Test-Path -LiteralPath $Blender -PathType Leaf)){throw 'Set BLENDER_EXE to the path to Blender 5.3.1.'}
if(!((Get-Item -LiteralPath $Blender).VersionInfo.ProductVersion -like '5.3*')){throw "Expected Blender 5.3.x at $Blender"}
New-Item $reports -ItemType Directory -Force | Out-Null
& "$PSScriptRoot/RestoreSurfaces.ps1" -Cache $Cache
New-Item "$art/Models" -ItemType Directory -Force | Out-Null
$sets=[ordered]@{
    'leaf_workshop'=''
    'drydock'=''
    'workbench'=''
    'masks'=''
    'thicket'='Littoral'
    'outcrop'='Outcrop'
    'harbor'='Harbor'
}
$total=0
foreach($task in $sets.Keys){
    $script=Join-Path $tools "$task.py"
    $log=Join-Path $reports "$task.log"
    $errors=Join-Path $reports "$task.stderr.log"
    $argsList=@('--background','--factory-startup','--python-exit-code','1','--python',('"{0}"' -f $script))
    $p=Start-Process -FilePath $Blender -ArgumentList $argsList -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput $log -RedirectStandardError $errors
    if($p.ExitCode){throw "Blender $task failed. Check $log and $errors"}
    $set=$sets[$task]
    if(!$set){continue}
    $list=Import-Csv "$local/$set.csv"
    foreach($row in $list){
        if($row.name -notmatch '^[A-Za-z0-9_]+$'){throw 'Invalid model identifier.'}
        $name=$row.name+'.vmesh'
        $source=Join-Path $local "Export/$name"
        $destination=Join-Path $art "Models/$name"
        if((Get-Item $source).Length -ne [long]$row.bytes){throw "Wrong mesh size $name"}
        if(!(Test-Path -LiteralPath $destination) -or ((Get-FileHash $source).Hash -ne (Get-FileHash $destination).Hash)){
            Copy-Item -LiteralPath $source -Destination $destination -Force
        }
        $total++
    }
    Write-Output "Blender $set ready. $($list.Count) meshes."
}
Get-ChildItem -LiteralPath $art -Recurse -Filter '*.meta' | ForEach-Object {
    $target=$_.FullName.Substring(0,$_.FullName.Length-5)
    if(!(Test-Path -LiteralPath $target)){throw "No file for $($_.Name). Do not open Unity until this has been resolved."}
}
Write-Output "Prepared $total models with LODs and surface inputs."
if($Verify){& "$PSScriptRoot/Unity.ps1" -Task Art -Editor $Editor}
