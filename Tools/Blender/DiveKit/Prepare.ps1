#requires -Version 7.2
[CmdletBinding()]
param(
    [string]$Blender=$env:BLENDER_EXE,
    [string]$Editor=$env:UNITY_EDITOR,
    [switch]$Verify,
    [switch]$Rebuild
)

# A01-D is optional. This command never rewrites the scene, shared palette, contracts or project settings.
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath("$PSScriptRoot/../../..")
$project="$root/VORNE"
$art="$project/Assets/Vorne/Art/DiveKit"
$target="$art/Generated"
$deploy="$PSScriptRoot/Deployment"
$source="$root/SourceArt/Local/DiveKit"
$report="$root/Build/Reports/DiveKit"
$built="$source/Built"
$manifest="$source/inputs.sha256"
$checks="$source/outputs.sha256"
$receipt="$source/install.json"
$items=@('Mask','FinL','FinR','Tank','Lamp')
$icons=@('Mask','Fins','Tank','Lamp')

if(Test-Path "$project/Temp/UnityLockfile"){throw 'Close the Unity editor for this checkout first.'}
if(!$Blender){$Blender="$env:ProgramFiles/Blender Foundation/Blender 5.3/blender.exe"}
if(!(Test-Path -LiteralPath $Blender -PathType Leaf) -or (Get-Item -LiteralPath $Blender).VersionInfo.ProductVersion -notlike '5.3*'){
    throw 'Set BLENDER_EXE to Blender 5.3.1.'
}
if($Verify){
    if(!$Editor){$Editor="$env:ProgramFiles/Unity/Hub/Editor/6000.7.1f1/Editor/Unity.exe"}
    if(!(Test-Path "$project/Assets/Vorne/Art/Models/POI_Freighter.vmesh")){
        throw 'Restore the base artwork first with Tools/PrepareArt.ps1 -Verify.'
    }
    if(!$Editor -or !(Test-Path -LiteralPath $Editor) -or (Get-Item -LiteralPath $Editor).VersionInfo.ProductVersion -notlike '6000.7.1f1*'){
        throw 'Set UNITY_EDITOR to Unity 6000.7.1f1.'
    }
}
foreach($folder in $report,$built,"$built/Icons","$source/Textures"){
    [IO.Directory]::CreateDirectory($folder)|Out-Null
}

function Invoke-DiveBlender([string]$Step,[string]$Script,[string[]]$Arguments){
    $log=Join-Path $report "$Step.log"
    & $Blender -b --factory-startup --python-exit-code 1 -t 4 -P "$PSScriptRoot/$Script.py" -- @Arguments *> $log
    if($LASTEXITCODE){throw "Blender failed at $Step. Read $log"}
    Write-Output "A01-D Blender $Step OK"
}

function Copy-DiveFile([string]$From,[string]$To){
    if((Test-Path -LiteralPath $To) -and (Get-FileHash -LiteralPath $To).Hash -eq (Get-FileHash -LiteralPath $From).Hash){return}
    Copy-Item -LiteralPath $From -Destination $To -Force
}

$payload=[ordered]@{}
foreach($key in $items){
    foreach($ext in 'fbx','json'){$payload["DIVE_$key.$ext"]="$built/$key/DIVE_$key.$ext"}
}
foreach($key in $icons){$payload["ICN_$key.png"]="$built/Icons/ICN_$key.png"}
foreach($key in 'Base','Mask','Normal'){$payload["Dive_$key.png"]="$source/Textures/Dive_$key.png"}
# All Unity-authored companions must be present. Validate before changing the local installation.
$templates=@('Generated.meta')
$unityFiles=@('M_DiveKit.mat') + @($items|ForEach-Object {"DIVE_$_.prefab"})
foreach($file in $unityFiles){$templates+="Generated/$file"}
foreach($file in (@($payload.Keys) + $unityFiles)){$templates+="Generated/$file.meta"}
$guids=@{}
foreach($relative in $templates){
    $file=Join-Path $deploy $relative
    if(!(Test-Path -LiteralPath $file -PathType Leaf)){throw "Missing template $relative."}
    if(!$relative.EndsWith('.meta')){continue}
    $guid=(Select-String -LiteralPath $file -Pattern '^guid: [0-9a-f]{32}$' -CaseSensitive).Line
    if(!$guid -or $guids.ContainsKey($guid)){throw "Invalid or duplicate GUID in $relative."}
    $guids[$guid]=$relative
    $dst=Join-Path $art $relative
    if((Test-Path -LiteralPath $dst) -and $guid -cne (Select-String -LiteralPath $dst -Pattern '^guid: ' -CaseSensitive).Line){
        throw "Unexpected local Unity GUID for $relative. Resolve this before preparing the kit."
    }
}

# Do not install on top of a different project's asset with the same GUID.
Get-ChildItem -LiteralPath "$project/Assets" -Recurse -Filter '*.meta' -File | ForEach-Object {
    $id=(Select-String -LiteralPath $_.FullName -Pattern '^guid: ' -CaseSensitive).Line
    if($id -and $guids.ContainsKey($id)){
        $expected=[IO.Path]::GetFullPath("$art/$($guids[$id])")
        if($_.FullName -ne $expected){throw "Unity GUID already in use at $($_.Name)."}
    }
}

# Check cached inputs and every output, including original .blend files and QA reports.
$products=@($payload.Values)+@("$source/Textures/SurfaceChecks.json")
foreach($key in $items){
    $products+=@("$built/$key/DIVE_$key.blend","$built/$key/geometry.json","$built/$key/import.json")
}
function Get-DiveProducts {
    foreach($file in $products){
        if(!(Test-Path -LiteralPath $file -PathType Leaf) -or (Get-Item -LiteralPath $file).Length -lt 100){
            throw "Incomplete Blender output $file"
        }
        "$((Get-FileHash -LiteralPath $file).Hash)  $([IO.Path]::GetRelativePath($source,$file).Replace('\','/'))"
    }
}

$inputs=Get-ChildItem -LiteralPath $PSScriptRoot -File -Filter '*.py'|Sort-Object Name
$version=(& $Blender --version)[0]
if($LASTEXITCODE -or $version -notmatch '^Blender 5\.3\.1\b'){throw "Expected Blender 5.3.1, got $version"}
$signature=@($version)
$signature+=@($inputs|ForEach-Object {"$($_.Name) $((Get-FileHash -LiteralPath $_.FullName).Hash)"})
$signature+='export-v1; build+export; cycles-512-40'
$previous=if(Test-Path -LiteralPath $manifest){Get-Content -LiteralPath $manifest}
$needed=$Rebuild -or !$previous -or (($previous -join '|') -cne ($signature -join '|')) -or !(Test-Path -LiteralPath $checks)
$known=@{}
if(!$Rebuild -and (Test-Path -LiteralPath $checks)){
    foreach($line in (Get-Content -LiteralPath $checks)){
        if($line -cnotmatch '^([A-F0-9]{64})  (.+)$'){throw 'Invalid local checksum record.'}
        $known[$Matches[2]]=$Matches[1]
    }
}
foreach($p in $products){
    if(!(Test-Path -LiteralPath $p -PathType Leaf)){$needed=$true;continue}
    if($Rebuild){continue}
    $name=[IO.Path]::GetRelativePath($source,$p).Replace('\','/')
    if($known[$name] -cne (Get-FileHash -LiteralPath $p).Hash){
        throw "Local output $name has changed or is untracked. Back it up before using -Rebuild."
    }
}
# Preserve user edits in the Unity copy as well as the original Blender files.
$install=[ordered]@{}
foreach($p in $payload.GetEnumerator()){$install["Generated/$($p.Key)"]=$p.Value}
foreach($file in $templates){$install[$file]=Join-Path $deploy $file}
if(!$Rebuild){
    $previousInstall=if(Test-Path -LiteralPath $receipt){Get-Content -Raw -LiteralPath $receipt|ConvertFrom-Json -AsHashtable}else{@{}}
    foreach($p in $install.GetEnumerator()){
        $dst=Join-Path $art $p.Key
        if(!(Test-Path -LiteralPath $dst)){continue}
        $hash=(Get-FileHash -LiteralPath $dst).Hash
        if($previousInstall[$p.Key] -ceq $hash){continue}
        if((Test-Path -LiteralPath $p.Value) -and (Get-FileHash -LiteralPath $p.Value).Hash -ceq $hash){continue}
        throw "Local Unity file $($p.Key) differs. Back it up before using -Rebuild."
    }
}
if($needed){
    Invoke-DiveBlender 'Surfaces' 'MakeAtlas' @("$source/Textures")
    foreach($key in $items){
        Invoke-DiveBlender $key 'Build' @($key,'--export','--out',$built)
    }
    $models=@($items|ForEach-Object {$payload["DIVE_$_.fbx"]})
    Invoke-DiveBlender 'RoundTrip' 'Reimport' $models
    foreach($key in $icons){
        Invoke-DiveBlender "Icon$key" 'Render' @($key,'--source',$built,'--icon','--size','512','512',
            '--samples','40','--to',$payload["ICN_$key.png"])
    }
    $validated=Get-DiveProducts
    $validated|Set-Content -LiteralPath $checks -Encoding ascii
    $signature|Set-Content -LiteralPath $manifest -Encoding ascii
}

# The base art check inspects every .meta. Keep this optional set together and install the
# Unity-authored companions only with their complete matching sources, before launching Unity.
[IO.Directory]::CreateDirectory($target) |Out-Null
$installed=[ordered]@{}
foreach($p in $install.GetEnumerator()){
    $dst=Join-Path $art $p.Key
    Copy-DiveFile $p.Value $dst
    $installed[$p.Key]=(Get-FileHash -LiteralPath $dst).Hash
}
$installed|ConvertTo-Json|Set-Content -LiteralPath $receipt -Encoding ascii
Write-Output 'A01-D prepared 5 FBX models, 5 sidecars, 4 icons and 3 PBR maps.'
if($Verify){
    $log="$report/Verify.log"
    $previousReport=$env:VORNE_DIVE_REPORTS
    $argsList=@('-batchmode','-quit','-nographics','-projectPath',('"{0}"' -f $project),
        '-standaloneBuildSubtarget','Player','-job-worker-count','4','-logFile',('"{0}"' -f $log),
        '-executeMethod','Vorne.EditorTools.Diving.DiveKit.Verify')
    try{
        $env:VORNE_DIVE_REPORTS=$report
        $p=Start-Process -FilePath $Editor -ArgumentList $argsList -WindowStyle Hidden -Wait -PassThru
    }finally{$env:VORNE_DIVE_REPORTS=$previousReport}
    if($p.ExitCode -or !(Select-String -LiteralPath $log -Pattern '^A01-D VERIFIED ' -CaseSensitive)){
        throw "DiveKit verification failed. See $log"
    }
    Select-String -LiteralPath $log -Pattern '^A01-D VERIFIED ' -CaseSensitive |Select-Object -ExpandProperty Line
}
