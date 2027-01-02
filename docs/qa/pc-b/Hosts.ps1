#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Build,
    [Parameter(Mandatory)][string]$Rows,
    [Parameter(Mandatory)][string]$Out
)
# Private, empty worlds only. Each Unity executable independently builds the same spec.
$ErrorActionPreference='Stop'
$Out=[IO.Path]::GetFullPath($Out)
$Build=[IO.Path]::GetFullPath($Build)
if(Test-Path -LiteralPath $Out){throw 'Use a fresh output directory.'}
if($env:VORNE_SET_PASSWORD -or $env:VORNE_PROBE_PASSWORD){throw 'Use an isolated QA environment.'}
if(Get-NetUDPEndpoint|Where-Object LocalPort -in (27970..27973)){throw 'QA ports in use.'}
$cases=@(Import-Csv -LiteralPath $Rows)
if(!$cases.Count -or $cases.Count -gt 100 -or @($cases.case|Sort-Object -Unique).Count -ne $cases.Count){
    throw 'Use 1..100 unique rows from routes.csv.'
}
foreach($file in "$Build/Server/VorneServer.exe","$Build/Client/Vorne.exe"){
    if(!(Test-Path -LiteralPath $file -PathType Leaf)){throw "Missing $file"}
}
[IO.Directory]::CreateDirectory($Out)|Out-Null
function Get-HarborWorld($c,[bool]$Listen){
    $label=if($Listen){'listen'}else{'dedicated'}
    $port=if($Listen){27972}else{27970}
    $dir=Join-Path $Out "$([int]$c.case)-$label"
    if(Test-Path -LiteralPath $dir){throw 'Repeated case.'}
    $folder=Join-Path $dir 'Worlds/Laguna'
    [IO.Directory]::CreateDirectory($folder)|Out-Null
    $world=@{Seed=[int]$c.seed;Size=[int]$c.size;IslandCount=[int]$c.islands;MinDiameter=40
        MaxDiameter=[math]::Min(1200,[int]$c.size-40);Depth=[int]$c.depth;Vegetation=[int]$c.density
        Channel=[int]$c.channel;WaterPercent=[int]$c.water;Districts=[int]$c.districts;MinorSites=[int]$c.minor}
    @{Name='WorldQA'; Bind='127.0.0.1'; Port=$port; Listed=$false; MaxPlayers=2; TeamLimit=2
      SaveInterval=15; World=$world}|ConvertTo-Json -Depth 4|Set-Content -LiteralPath "$folder/server.json" -Encoding utf8
    $log="$dir/session.log"
    $options=@('-batchmode','-nographics','-job-worker-count','2','-logFile',('"{0}"' -f $log),
        '-vorneData',('"{0}"' -f $dir))
    if($Listen){
        $exe="$Build/Client/Vorne.exe"
        $options+=@('-probe','listen','-nick','Pilot','-gamePort',$port,'-hold','3')
    }else{
        $exe="$Build/Server/VorneServer.exe"
    }
    $p=Start-Process -FilePath $exe -WindowStyle Hidden -PassThru -ArgumentList $options
    try{
        $timer=[Diagnostics.Stopwatch]::StartNew()
        do{
            if(Test-Path -LiteralPath $log){
                $ready=Select-String -LiteralPath $log -Pattern '^VORNE READY ' -CaseSensitive
                if($ready){break}
            }
            if($p.HasExited){break}
            Start-Sleep -Milliseconds 200
        }while($timer.Elapsed.TotalSeconds -lt 80)
        if(!$ready -or $ready.Line -cnotmatch "^VORNE READY protocol=2 port=$port listed=False locked=False seed=$($world.Seed) manifest=([0-9A-F]{64}) .*tick=0 recovered=False$"){
            throw "Check $label startup for case $($c.case)."
        }
        $digest=$Matches[1]
        if(!$Listen){New-Item -Path "$folder/stop.request" -ItemType File -Force|Out-Null}
        if(!$p.WaitForExit(85000) -or $p.ExitCode -ne 0){throw "Check $label exit for case $($c.case)."}
        $lines=Get-Content -LiteralPath $log
        if(!($lines -cmatch '^VORNE SAVED tick=') -or
           ($lines -cmatch '^VORNE STOP|^[^ ]*Exception:|^VORNE CLOSE|^Crash!!!|^Fatal Error') -or
           ($Listen -and !($lines -cmatch '^VORNE PASS listen active$'))){
            throw "Check $label log for case $($c.case)."
        }
        return $digest
    }finally{
        if(!$p.HasExited){
            New-Item -Path "$folder/stop.request" -ItemType File -Force|Out-Null
            if(!$p.WaitForExit(35000)){Write-Warning "Check QA process $($p.Id)"}
        }
        $p.Dispose()
    }
}
$bad=0
foreach($c in $cases){
    if($c.case -cnotmatch '^\d{1,4}$' -or $c.hash -cnotmatch '^[0-9A-F]{64}$' -or $c.result -cne 'pass'){
        throw 'Expected a completed map row.'
    }
    $dedicated=Get-HarborWorld $c $false
    $listen=Get-HarborWorld $c $true
    $same=$dedicated -ceq $listen
    $match=$same -and ($listen -ceq $c.hash)
    [pscustomobject]@{case=$c.case;seed=$c.seed;reference=$c.hash;dedicated=$dedicated;listen=$listen;
        same_hosts=$same;match_reference=$match}|Export-Csv "$Out/hosts.csv" -UseQuotes AsNeeded -Append -Encoding utf8
    "case=$($c.case) same_hosts=$same match_reference=$match"
    if(!$match){$bad++}
}
if($bad){throw "Review $bad references in hosts.csv."}
"PASS $($cases.Count) pairs. Both Unity executables reproduced every reference."
