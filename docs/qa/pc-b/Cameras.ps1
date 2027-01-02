#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Build,
    [Parameter(Mandatory)][string]$Out,
    [ValidateRange(0,2)][int]$Preset=1,
    [string[]]$Views=@(),
    [ValidateRange(1024,65534)][int]$Port=27940
)
# Isolated Windows playback of the existing VORNE_QA coast probe. No changes to scenes.
$ErrorActionPreference='Stop'
if($env:VORNE_SET_PASSWORD -or $env:VORNE_PROBE_PASSWORD){throw 'Use an isolated QA environment.'}
$Out=[IO.Path]::GetFullPath($Out)
$binary=Join-Path ([IO.Path]::GetFullPath($Build)) 'Client/Vorne.exe'
if(!(Test-Path -LiteralPath $binary -PathType Leaf)){throw 'Build the QA client first.'}
if(Test-Path -LiteralPath $Out){throw 'Use a fresh output directory.'}
if(Get-NetUDPEndpoint | Where-Object LocalPort -in $Port,($Port+1)){throw "Port $Port or the adjacent port is busy."}
$keys=@('strait','beach','cargo','deck','hatch','crate','bag','bulkhead','wheel','hull','channel',
    'under','cache','deep','entry','roof','tower','market','quay','stock','pump','clinic','bell',
    'tender','pilot','pilotdeck','aft','stern','launch','foresail','landing','light','tank')
$names=@('High Fidelity','Balanced','Performant')
if(!$Views.Count){$Views=$keys}
if(($Views|Sort-Object -Unique).Count -ne $Views.Count -or ($Views | Where-Object {$_ -cnotin $keys})){
    throw 'Duplicate or unknown view.'
}
[IO.Directory]::CreateDirectory($Out) | Out-Null
$log=Join-Path $Out 'coast.log'
$params=@('-probe','coast','-preset',$Preset,'-screen-fullscreen','0','-screen-width','1920',
    '-screen-height','1080','-gamePort',$Port,'-vorneData',('"{0}"' -f $Out),
    '-logFile',('"{0}"' -f $log),'-views',($Views -join ','))
$client=Start-Process -FilePath $binary -ArgumentList $params -WindowStyle Hidden -PassThru
if(!$client.WaitForExit(480000)){throw "QA client $($client.Id) exceeded timeout. Check its own log."}
if($client.ExitCode -ne 0){throw "Client exit code $($client.ExitCode). Check coast.log."}
$lines=Get-Content -LiteralPath $log
if(!($lines -cmatch "^VORNE PASS coast rendered $($Views.Count) views$") -or
    ($lines -cmatch '^VORNE STOP|^[^ ]*Exception:|^Crash!!!|^Fatal Error')){throw 'Capture failed.'}
if(@($lines -cmatch '^VORNE READY protocol=2 .*seed=731 ').Count -ne 1){throw 'Unexpected world.'}
$shots=@($lines -cmatch '^VORNE SHOT ')
if($shots.Count -ne $Views.Count -or @($lines -cmatch '^VORNE READBACK rendered=\d+ size=1920x1080$').Count -ne $Views.Count){
    throw 'Incomplete readback.'
}
Add-Type -AssemblyName System.Drawing
$rows=foreach($line in $shots){
    if($line -cnotmatch '^VORNE SHOT view=(\w+) preset=(.+?) screen=1920x1080 tick=(\d+) elapsed=[0-9.]+ frames=(\d+) ms=([0-9.]+) tiles=(\d+) objects=(\d+) calls=(\d+) ramMiB=(\d+)$'){
        throw 'Unexpected report format or resolution.'
    }
    $m=$Matches
    $key=$m[1]
    if($key -cnotin $Views -or $m[2] -cne $names[$Preset]){throw 'Unexpected view or preset.'}
    $file=Join-Path $Out "$key.png"
    $bitmap=[Drawing.Bitmap]::new($file)
    try{
        if($bitmap.Width -ne 1920 -or $bitmap.Height -ne 1080){throw "Wrong PNG resolution $key"}
        $sum=0.0; $sum2=0.0; $sampled=0; $pink=0
        for($y=8;$y -lt 1080;$y+=16){
            for($x=8;$x -lt 1920;$x+=16){
                $px=$bitmap.GetPixel($x,$y)
                $v=.2126*$px.R+.7152*$px.G+.0722*$px.B
                $sum+=$v; $sum2+=$v*$v; $sampled++
                if($px.R -gt 220 -and $px.G -lt 32 -and $px.B -gt 220){$pink++}
            }
        }
        $mean=$sum/$sampled
        $sigma=[Math]::Sqrt([Math]::Max(0.0,$sum2/$sampled-$mean*$mean))
    }finally{$bitmap.Dispose()}
    [pscustomobject]@{view=$key;preset=$m[2];seed=731;resolution='1920x1080';tick=$m[3];
        frames=$m[4];probe_interval_ms=$m[5];tiles=$m[6];objects=$m[7];reported_calls=$m[8];
        allocated_mib=$m[9];luma=[math]::Round($mean,2);luma_sd=[math]::Round($sigma,2);
        magenta=$pink;sha256=(Get-FileHash -LiteralPath $file).Hash}
}
$rows|Export-Csv -LiteralPath "$Out/frames.csv" -NoTypeInformation -Encoding utf8 -UseQuotes AsNeeded
if(@($rows.view|Sort-Object -Unique).Count -ne $Views.Count){throw 'Missing or duplicate frame.'}
if(@($rows.sha256|Sort-Object -Unique).Count -ne $Views.Count){throw 'Unexpected duplicate image.'}
if($rows|Where-Object {$_.magenta -gt 0 -or $_.luma_sd -lt 1}){throw 'Inspect suspect frames in frames.csv.'}
"PASS $($rows.Count) 1920x1080 frames, $($names[$Preset]), seed 731. Intervals are not gameplay frame times."
