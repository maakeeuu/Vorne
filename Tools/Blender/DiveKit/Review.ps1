#requires -Version 7.2
[CmdletBinding(DefaultParameterSetName='Capture')]
param(
    [string]$Editor=$env:UNITY_EDITOR,
    [Parameter(ParameterSetName='Capture')][ValidateRange(0,2)][int[]]$Preset=@(1),
    [Parameter(Mandatory,ParameterSetName='Surfaces')][switch]$SurfacesOnly
)

# Capture uses a private copy of Coast. Surface checks run in the editor without a player build.
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath("$PSScriptRoot/../../..")
$project="$root/VORNE"
$plan="$PSScriptRoot/Review.json"
$spec=Get-Content -Raw -LiteralPath $plan|ConvertFrom-Json
$folder="$root/Build/DiveKitReview"
$reports="$root/Build/Reports/DiveKit"
$run=Join-Path $reports ([datetime]::UtcNow.ToString('yyyyMMdd-HHmmss'))
if(!$Editor){$Editor="$env:ProgramFiles/Unity/Hub/Editor/6000.7.1f1/Editor/Unity.exe"}
if(!(Test-Path -LiteralPath $Editor) -or (Get-Item -LiteralPath $Editor).VersionInfo.ProductVersion -notlike '6000.7.1f1*'){
    throw 'Set UNITY_EDITOR to Unity 6000.7.1f1.'
}
if(Test-Path "$project/Temp/UnityLockfile"){throw 'Close Unity for this project first.'}
if(!(Test-Path "$project/Assets/Vorne/Art/DiveKit/Generated/DIVE_Tank.fbx") -or
   !(Test-Path "$project/Assets/Vorne/Art/Models/POI_Freighter.vmesh")){
    throw 'Run PrepareArt.ps1 and DiveKit/Prepare.ps1 first.'
}
if((Test-Path -LiteralPath $run) -or !$Preset.Count -or ($Preset|Sort-Object -Unique).Count -ne $Preset.Count){
    throw 'Provide unique presets and a fresh output directory.'
}
# Even an excluded MonoBehaviour can leave an empty MonoScript in a normal player.
# Only stage the review scripts during this one build. Never replace a local folder.
$art=[IO.Path]::GetFullPath("$project/Assets/Vorne/Art/DiveKit")
$stage=Join-Path $art 'Review'
if((Test-Path -LiteralPath $stage) -or (Test-Path -LiteralPath "$stage.meta")){
    throw 'The review script folder already exists. Preserve it outside Assets before retrying.'
}
$source=Join-Path $PSScriptRoot 'ReviewSource'
$scriptFiles=@('Review.meta','Review/Editor.meta','Review/DiveCapture.cs','Review/DiveCapture.cs.meta',
    'Review/Editor/DiveReviewBuilder.cs','Review/Editor/DiveReviewBuilder.cs.meta')
$method='Vorne.EditorTools.Diving.DiveReviewBuilder.Build'
if($SurfacesOnly){
    $scriptFiles=@('Review.meta','Review/Editor.meta','Review/Editor/DiveReadback.cs','Review/Editor/DiveReadback.cs.meta')
    $method='Vorne.EditorTools.Diving.DiveReadback.Measure'
}
$staged=@{}
[IO.Directory]::CreateDirectory($run)|Out-Null
$buildLog=Join-Path $run 'Build.log'
$oldOutput=$env:VORNE_A01D_OUTPUT
$oldReport=$env:VORNE_DIVE_REPORTS
try{
    # File.Copy without overwrite protects files created between preflight and staging.
    [IO.Directory]::CreateDirectory("$stage/Editor")|Out-Null
    foreach($name in $scriptFiles){
        $src=Join-Path $source $name
        $dst=Join-Path $art $name
        $hash=(Get-FileHash -LiteralPath $src).Hash
        [IO.File]::Copy($src,$dst,$false)
        $staged[$dst]=$hash
    }
    $env:VORNE_A01D_OUTPUT=$folder
    $env:VORNE_DIVE_REPORTS=$run
    $options=@('-batchmode','-quit','-projectPath',('"{0}"' -f $project),
        '-standaloneBuildSubtarget','Player','-job-worker-count','4','-logFile',('"{0}"' -f $buildLog),
        '-executeMethod',$method)
    if($SurfacesOnly){$options+='-force-d3d11'}
    $build=Start-Process -FilePath $Editor -ArgumentList $options -WindowStyle Hidden -Wait -PassThru
}finally{
    $env:VORNE_A01D_OUTPUT=$oldOutput
    $env:VORNE_DIVE_REPORTS=$oldReport
    foreach($file in $staged.Keys){
        if((Test-Path -LiteralPath $file -PathType Leaf) -and (Get-FileHash -LiteralPath $file).Hash -ceq $staged[$file]){
            Remove-Item -LiteralPath $file
        }
    }
    # Non-recursive. An unexpected file or user edit stays put.
    foreach($dir in "$stage/Editor",$stage){
        if((Test-Path -LiteralPath $dir) -and !(Get-ChildItem -LiteralPath $dir -Force)){
            [IO.Directory]::Delete($dir,$false)
        }
    }
    if((Test-Path -LiteralPath $stage) -or (Test-Path -LiteralPath "$stage.meta")){
        throw 'Review files changed during the build. Check the preserved files in Art/DiveKit/Review.'
    }
}
if($SurfacesOnly){
    if($build.ExitCode -or !(Select-String -LiteralPath $buildLog -Pattern '^A01-D READBACK 60 trims, 24 sprite mips, Direct3D11$' -CaseSensitive)){
        throw "Read $buildLog"
    }
    foreach($key in 'Mask','Fins','Tank','Lamp'){
        foreach($size in 512,256,128,64,32,16){
            if(!(Test-Path -LiteralPath "$run/ICN_${key}_$size.png" -PathType Leaf)){throw "Missing sprite mip for $key"}
        }
    }
    Write-Output "A01-D verified GPU surfaces and icons in $run"
    return
}
if($build.ExitCode -or !(Select-String -LiteralPath $buildLog -Pattern '^A01-D REVIEW built \d+ bytes errors=0 ' -CaseSensitive)){
    throw "Read $buildLog"
}

Add-Type -AssemblyName System.Drawing
function Test-ReviewImage([string]$File){
    $image=[Drawing.Bitmap]::new($File)
    try{
        if($image.Width -ne 1920 -or $image.Height -ne 1080){throw "Wrong capture size: $File"}
        $min=255; $max=0
        for($y=8;$y -lt $image.Height;$y+=16){
            for($x=8;$x -lt $image.Width;$x+=16){
                $px=$image.GetPixel($x,$y)
                if($px.R -gt 220 -and $px.G -lt 32 -and $px.B -gt 220){throw "Magenta sample: $File"}
                $min=[Math]::Min($min,[int]$px.G)
                $max=[Math]::Max($max,[int]$px.G)
            }
        }
        if($max-$min -lt 3){throw "Blank frame: $File"}
    }finally{$image.Dispose()}
}

$names=@('High Fidelity','Balanced','Performant')
foreach($level in $Preset){
    $dest=Join-Path $run $names[$level]
    [IO.Directory]::CreateDirectory($dest)|Out-Null
    $log=Join-Path $dest 'player.log'
    $options=@('-screen-fullscreen','0','-screen-height','1080','-screen-width','1920',
        '-preset',$level,'-vorneData',('"{0}"' -f $dest),'-plan',('"{0}"' -f $plan),'-logFile',('"{0}"' -f $log))
    $player=Start-Process -FilePath "$folder/DiveReview.exe" -ArgumentList $options -WindowStyle Hidden -PassThru
    if(!$player.WaitForExit(810000)){throw "Timeout. Check the review player PID $($player.Id)"}
    $lines=Get-Content -LiteralPath $log
    if($player.ExitCode -or !($lines -cmatch "^DIVE PASS frames=$($spec.shots.Count)$") -or
       ($lines -cmatch '^DIVE FAILED|^VORNE STOP|^[^ ]*Exception:|^Crash!!!|^Fatal Error')){
        throw "Capture failed. Read $log"
    }
    $rows=Import-Csv -LiteralPath "$dest/measurements.csv"
    if(($rows.shot -join ',') -cne ($spec.shots.key -join ',')){throw 'Capture sequence mismatch.'}
    foreach($row in $rows){
        if($row.preset -cne $names[$level] -or $row.seed -ne '731' -or [int]$row.rendered -ne $spec.frames){
            throw "Unexpected frame data for $($row.shot)."
        }
        Test-ReviewImage "$dest/$($row.shot).png"
    }
    $lods=@($rows|Where-Object shot -in 'LOD0','LOD1','LOD2')
    $hashes=$lods|ForEach-Object {(Get-FileHash -LiteralPath "$dest/$($_.shot).png").Hash}
    if(($hashes|Sort-Object -Unique).Count -ne 3){throw 'Identical or missing LOD images.'}
    $empty=$rows|Where-Object shot -eq 'Empty'
    $previous=[long]::MaxValue
    foreach($row in $lods){
        $count=[long]$row.tris_median
        if($count -gt 0 -and [long]$empty.tris_median -gt 0 -and
           ($count -ge $previous -or $count -le [long]$empty.tris_median)){
            throw 'Unexpected LOD triangle counts. Inspect the player log.'
        }
        if($count -gt 0){$previous=$count}
    }
    Write-Output "A01-D $($rows.Count) verified captures in $dest"
}
