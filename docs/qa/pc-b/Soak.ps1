#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Build,
    [Parameter(Mandatory)][string]$Out,
    [ValidateRange(1,8)][int]$Players=2,
    [ValidateRange(60,60000)][int]$Seconds=14460
)

# A local harness around A's unchanged Network.ps1. Output stays outside Git.
$ErrorActionPreference='Stop'
if($env:VORNE_SET_PASSWORD -or $env:VORNE_PROBE_PASSWORD){throw 'Use an isolated QA environment.'}
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../..'))
$test=Join-Path $root 'Tools/QA/Network.ps1'
$Build=[IO.Path]::GetFullPath($Build)
$Out=[IO.Path]::GetFullPath($Out)
if(Test-Path -LiteralPath $Out){throw 'Use a fresh output directory.'}
foreach($file in $test,"$Build/Server/VorneServer.exe","$Build/Client/Vorne.exe"){
    if(!(Test-Path -LiteralPath $file -PathType Leaf)){throw "Missing $file"}
}
if(Get-NetUDPEndpoint|Where-Object LocalPort -in 27936,27937){throw 'Loopback ports in use.'}
[IO.Directory]::CreateDirectory($Out) | Out-Null
$stdout=Join-Path $Out 'run.log'
$stderr=Join-Path $Out 'run.stderr.log'
$session=Join-Path $Out 'session'
$parameters=@('-NoProfile','-File',('"{0}"' -f $test),'-Build',('"{0}"' -f $Build),
    '-Run',('"{0}"' -f $session),'-Load',$Players,'-Hold',$Seconds)
$begin=[datetime]::UtcNow
$job=Start-Process -FilePath (Get-Process -Id $PID).Path -WindowStyle Hidden -PassThru -ArgumentList $parameters -RedirectStandardOutput $stdout -RedirectStandardError $stderr
$last=[int]::MinValue
while(!$job.WaitForExit(30000)){
    $now=[datetime]::UtcNow
    # Match the harness-reported PIDs as well as binary paths. Additional QA clients do not count.
    foreach($line in (Get-Content -LiteralPath $stdout)){
        if($line -cnotmatch '^Started (load|player[1-8]) PID (\d+)$'){continue}
        $name=$Matches[1]
        $proc=Get-Process -Id ([int]$Matches[2]) -ErrorAction SilentlyContinue
        if(!$proc){continue}
        $expected=if($name -eq 'load'){"$Build\Server\VorneServer.exe"}else{"$Build\Client\Vorne.exe"}
        if($proc.Path -ne $expected){continue}
        [pscustomobject]@{
            utc=$now.ToString('o')
            role=$name
            working_mib=[math]::Round($proc.WorkingSet64/1MB,2)
            private_mib=[math]::Round($proc.PrivateMemorySize64/1MB,2)
            cpu_seconds=[math]::Round($proc.CPU,2)
            handles=$proc.HandleCount
        }|Export-Csv "$Out/process.csv" -Encoding utf8 -UseQuotes AsNeeded -Append
    }
    $minutes=[int][Math]::Floor(($now-$begin).TotalMinutes)
    if($minutes-$last -ge 30){
        Write-Output "Running $minutes min. Requested $Players clients for $Seconds s."
        $last=$minutes
    }
}
if($job.ExitCode){throw "Network.ps1 exit $($job.ExitCode). Check run.log and run.stderr.log."}
$duration=([datetime]::UtcNow-$begin).TotalSeconds
if($duration -lt $Seconds){throw 'Short run.'}
$log=Get-Content -LiteralPath "$session/load.log"
$events=@(foreach($row in $log){
    if(!$row.StartsWith('VORNE HOST ')){continue}
    $sample=[ordered]@{}
    foreach($kv in $row.Substring(11).Split(' ')){
        $k,$v=$kv.Split('=',2)
        $sample[$k]=$v
    }
    [pscustomobject]$sample
})
$end=$log|Where-Object {$_ -cmatch '^VORNE SAVED tick='}|Select-Object -Last 1
if(!$end -or $end -cnotmatch '^VORNE SAVED tick=(\d+) .* saves=(\d+) rejected=(\d+)$'){throw 'No orderly shutdown.'}
$finalTick=[long]$Matches[1]
$saves=[int]$Matches[2]
$rejected=[int]$Matches[3]
if($events.Count -lt 3 -or $finalTick -le [long]$events[-1].tick){throw 'Short host log.'}
# LastSaveMs repeats on every log sample until the next save. Count a value once
# per observed counter increase. Do not infer the duration of unobserved writes.
$lastCount=0
$lastHostTick=-1
$writes=@(foreach($row in $events){
    if([long]$row.tick -lt $lastHostTick -or [int]$row.saves -lt $lastCount -or
       [int]$row.online -gt $Players -or $null -eq $row.lastSaveMs){throw 'Inconsistent host counters.'}
    if([int]$row.saves -gt $lastCount){
        [pscustomobject]@{observed_tick=[long]$row.tick;save=[int]$row.saves;ms=[double]$row.lastSaveMs}
    }
    $lastCount=[int]$row.saves
    $lastHostTick=[long]$row.tick
})
if(!$writes.Count -or $saves -lt $lastCount){throw 'Missing save samples.'}
$writes|Export-Csv -LiteralPath "$Out/writes.csv" -Encoding utf8 -UseQuotes AsNeeded
$times=@($writes.ms | Sort-Object)
function Get-VorneWriteTime([double]$Quantile){
    $x=($times.Count-1)*$Quantile
    $i=[int][Math]::Floor($x)
    $next=[Math]::Min($i+1,$times.Count-1)
    return [Math]::Round($times[$i]+($times[$next]-$times[$i])*($x-$i),3)
}
$events|Export-Csv -LiteralPath "$Out/host.csv" -Encoding utf8 -UseQuotes AsNeeded
$joined=@($events|Where-Object {[int]$_.online -eq $Players})
if(!$joined.Count){throw 'No full cohort.'}
$startTick=[long]$joined[0].tick
$lastTick=[long]$joined[-1].tick
$drops=@($events|Where-Object {[long]$_.tick -gt $startTick -and [long]$_.tick -lt $lastTick -and [int]$_.online -ne $Players})
if($drops.Count){throw "Missing clients for $($drops.Count) samples."}
if($lastTick-$startTick -lt [math]::Max(1,($Seconds-25)*30)){throw 'Cohort shorter than requested.'}
$clients=@(Get-Content -LiteralPath $stdout|Where-Object {$_ -cmatch '^player\d+ VORNE PASS stay '})
if($clients.Count -ne $Players -or !$rejected){throw 'Client completion or capacity rejection missing.'}
$process=Import-Csv "$Out/process.csv"
$server=@($process|Where-Object role -eq 'load')
if(!$server.Count){throw 'No server samples.'}
$priv=$server|Measure-Object -Property private_mib -Minimum -Maximum
$stats=[ordered]@{
    players=$Players
    hold_seconds=$Seconds
    elapsed_seconds=[math]::Round($duration,1)
    first_full_tick=$startTick
    last_full_tick=$lastTick
    full_samples=$joined.Count
    max_tick_ms=[double]$events[-1].tickMaxMs
    overruns=[int]$events[-1].over
    final_tick=$finalTick
    saves=$saves
    rejected=$rejected
    memory_samples=$server.Count
    min_private_mib=$priv.Minimum
    max_private_mib=$priv.Maximum
    final_private_mib=[double]$server[-1].private_mib
    reported_saves=$times.Count
    save_median_ms=Get-VorneWriteTime .5
    save_p95_ms=Get-VorneWriteTime .95
    save_high_ms=$times[-1]
    host_tx=[long]$events[-1].tx
    host_rx=[long]$events[-1].rx
}
$stats|ConvertTo-Json|Set-Content "$Out/summary.json" -Encoding utf8
$stats
