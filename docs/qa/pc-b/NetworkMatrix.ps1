#requires -Version 7.2
[CmdletBinding(DefaultParameterSetName='Run')]
param(
    [Parameter(Mandatory,ParameterSetName='Run')][string]$Build,
    [Parameter(Mandatory,ParameterSetName='Run')][string]$Out,
    [Parameter(Mandatory,ParameterSetName='Read')][string]$Read,
    [Parameter(Mandatory,ParameterSetName='Read')][string]$Report,
    [ValidateSet(1000,3000)][int]$WorldSize=1000,
    [ValidateCount(1,32)][ValidateRange(0,31)][int[]]$Cases=(0..31),
    [Parameter(ParameterSetName='Run')][string]$ClientBuild
)
# Reproduce the two-player loopback trials, or recheck previously written summaries.
# A retry does not erase the first failure. The matrix stops on invalid or incomplete data.
$ErrorActionPreference='Stop'
if(@($Cases | Sort-Object -Unique).Count -ne $Cases.Count){throw 'Duplicate case.'}
$profiles=@(
    @(200,0,0,'Pilot',737,0), @(200,0,0,'Diver',737,0),
    @(200,15,5,'None',737,0), @(200,0,0,'None',731,1),
    @(0,0,0,'None',731,0), @(50,0,0,'None',731,0), @(100,0,0,'None',731,0), @(200,0,0,'None',731,0),
    @(50,5,1,'None',731,0), @(100,10,3,'None',731,0), @(200,15,5,'None',731,0),
    @(0,0,0,'None',731,1), @(100,0,0,'None',731,1)
)
foreach($seed in 732..739){$profiles+=,@(200,15,5,'None',$seed,0)}
foreach($delay in 0,50,100,200){
    $profiles+=,@($delay,0,0,'Pilot',737,0)
    $profiles+=,@($delay,0,0,'Diver',737,0)
}
foreach($repeat in 1..3){$profiles+=,@(200,15,5,'None',737,0)}
if($PSCmdlet.ParameterSetName -eq 'Run'){
    if($env:VORNE_SET_PASSWORD -or $env:VORNE_PROBE_PASSWORD){throw 'Use an isolated QA environment.'}
    $Out=[IO.Path]::GetFullPath($Out)
    $Build=[IO.Path]::GetFullPath($Build)
    if(Test-Path -LiteralPath $Out){throw 'Use a fresh output directory.'}
    $test=Join-Path $PSScriptRoot 'Latency.ps1'
    $hash=(Get-FileHash -LiteralPath $test).Hash
    [IO.Directory]::CreateDirectory($Out)|Out-Null
    $Report=Join-Path $Out 'matrix.csv'
}else{
    $Out=[IO.Path]::GetFullPath($Read)
    if(Test-Path -LiteralPath $Report){throw 'Use a fresh CSV path.'}
}
$failed=0
foreach($i in $Cases){
    $rtt,$jitter,$loss,$single,$seed,$gap=$profiles[$i]
    $dir=Join-Path $Out "LinkG$i"
    $caught=$false
    if($PSCmdlet.ParameterSetName -eq 'Run'){
        if((Get-FileHash -LiteralPath $test).Hash -cne $hash){throw 'Test script changed.'}
        try{
            & $test -Build $Build -ClientBuild $ClientBuild -Out $dir -RoundTrip $rtt -Jitter $jitter -Loss $loss -Seed $seed `
                -SingleLoss $single -ExitGap:([bool]$gap) -WorldSize $WorldSize
        }catch{
            $caught=$true
            Write-Warning "Case $i failed. $($_.Exception.Message)"
        }
    }
    $item=Get-Content -Raw -LiteralPath "$dir/summary.json"|ConvertFrom-Json
    foreach($key in 'seen','delivered','dropped','pending','gap_drops','seed','size_m','added_rtt_ms',
                    'jitter_each_way_ms','loss_percent','first_loss_downlink'){
        if($item.$key -isnot [long] -or $item.$key -lt 0){throw "Missing or invalid $key for case $i."}
    }
    if($item.passed -isnot [bool] -or $item.exit_gap -isnot [bool] -or $item.seed -ne $seed -or $item.size_m -ne $WorldSize -or
       $item.added_rtt_ms -ne $rtt -or $item.jitter_each_way_ms -ne $jitter -or $item.loss_percent -ne $loss -or
       $item.single_loss -cne $single -or $item.exit_gap -ne [bool]$gap -or
       $item.seen -le 0 -or $item.seen -ne $item.delivered+$item.dropped+$item.pending+$item.gap_drops){
        throw "Unexpected profile or counters for case $i."
    }
    if(($single -ne 'None' -and ($item.dropped -ne 1 -or $item.first_loss_client -cne $single -or
          $item.first_loss_downlink -ne 6)) -or (!$loss -and $single -eq 'None' -and $item.dropped) -or
          (!$gap -and $item.gap_drops)){
        throw "Loss injection mismatch for case $i."
    }
    if($item.passed){
        if($caught -or $item.stage -cne 'complete' -or $item.timeouts -isnot [array] -or $item.timeouts.Count -or
           $null -ne $item.retry_after_timeout -or !$item.delivered -or $item.pending -or
           ($gap -and !$item.gap_drops) -or ($loss -and !$item.dropped) -or
           $item.mean_one_way_ms -lt ($rtt/2-$jitter) -or $item.move.ack -le 20 -or $item.peer.ack -le 20 -or
           $item.shutdown_tick -isnot [long] -or $item.shutdown_tick -le 0 -or
           $item.shutdown_tick -ne $item.reloaded_tick -or
           $item.immediate_rejoin -isnot [bool] -or $item.later_rejoin -isnot [bool] -or
           $item.immediate_rejoin -eq $item.later_rejoin -or (!$gap -and !$item.immediate_rejoin)){
            throw "Inconsistent pass for case $i."
        }
    }
    if(!$item.passed){$failed++}
    [pscustomobject]@{
        case=$i;size_m=$WorldSize;rtt_ms=$rtt;jitter_ms=$jitter;loss_pct=$loss;single=$single;seed=$seed
        gap=[bool]$gap;passed=$item.passed;stage=$item.stage;timeouts=$item.timeouts -join '+'
        retry_after_timeout=$item.retry_after_timeout;immediate_rejoin=$item.immediate_rejoin
        later_rejoin=$item.later_rejoin;move_join_s=$item.move_join_s;peer_join_s=$item.peer_join_s
        seen=$item.seen;dropped=$item.dropped;gap_drops=$item.gap_drops;pending=$item.pending
        first_loss_ms=$item.first_loss_ms;first_loss_client=$item.first_loss_client
        first_loss_downlink=$item.first_loss_downlink;mean_one_way_ms=$item.mean_one_way_ms
        move_ack=$item.move.ack;peer_ack=$item.peer.ack;release_ticks=$item.join_to_release_ticks
        saved_tick=$item.shutdown_tick;reloaded_tick=$item.reloaded_tick
    }|Export-Csv -LiteralPath $Report -UseQuotes AsNeeded -Encoding utf8 -Append
}
"Trials $($Cases.Count), passed $($Cases.Count-$failed), failed $failed."
if($failed){throw "Review $failed failed trials in the matrix."}
