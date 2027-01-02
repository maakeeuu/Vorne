#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Build,
    [Parameter(Mandatory)][string]$Source,
    [Parameter(Mandatory)][string]$Out
)
# Compare two QA players with each other and a completed Run.ps1 -Compare ... -Terrain.
# No inputs are supplied by a live server. All sessions are disposable and loopback only.
$ErrorActionPreference='Stop'
$Out=[IO.Path]::GetFullPath($Out)
$Build=[IO.Path]::GetFullPath($Build)
$Source=[IO.Path]::GetFullPath($Source)
if(Test-Path -LiteralPath $Out){throw 'Use a fresh output directory.'}
if($env:VORNE_SET_PASSWORD -or $env:VORNE_PROBE_PASSWORD){throw 'Use an isolated QA environment.'}
if(Get-NetUDPEndpoint|Where-Object LocalPort -in (27974..27977)){throw 'QA ports in use.'}
$cases=@(Import-Csv -LiteralPath "$Source/core/exchange.csv")
if(!$cases.Count -or $cases.Count -gt 100 -or @($cases.case|Sort-Object -Unique).Count -ne $cases.Count){
    throw 'Expected 1..100 unique cases.'
}
foreach($c in $cases){
    if($c.case -cnotmatch '^\d{1,4}$' -or [int]$c.vertices -le 0){throw 'Missing terrain results.'}
    $name='{0:D4}' -f [int]$c.case
    if((Get-FileHash -LiteralPath "$Source/mono/$name.bin").Hash -cne $c.mono -or
       (Get-Item -LiteralPath "$Source/mono/$name.cm").Length -ne 65+2*[long]$c.vertices){
        throw "Unexpected reference $name."
    }
}
foreach($role in 'Server','Client'){
    $data="$Out/$role"
    $log="$data/session.log"
    $world="$data/Worlds/Laguna"
    $compare="$data/compare"
    $port=if($role -eq 'Server'){27974}else{27976}
    [IO.Directory]::CreateDirectory($world)|Out-Null
    [IO.Directory]::CreateDirectory($compare)|Out-Null
    foreach($c in $cases){
        $name='{0:D4}' -f [int]$c.case
        foreach($ext in 'bin','bin.sha256'){
            Copy-Item -LiteralPath "$Source/mono/$name.$ext" -Destination $compare
        }
    }
    @{Name='MapQA';Bind='127.0.0.1';Port=$port;Listed=$false;MaxPlayers=2;TeamLimit=2;SaveInterval=15
      World=@{Seed=731;Size=1000;IslandCount=6;MinDiameter=40;MaxDiameter=960
        WaterPercent=77;Channel=28;Depth=38;Vegetation=100;Districts=1;MinorSites=3}
    }|ConvertTo-Json -Depth 4|Set-Content -LiteralPath "$world/server.json" -Encoding utf8
    $argsList=@('-batchmode','-nographics','-job-worker-count','2','-verifyLocalMaps',
        '-logFile',('"{0}"' -f $log),'-vorneData',('"{0}"' -f $data))
    if($role -eq 'Server'){$exe="$Build/Server/VorneServer.exe"}else{
        $exe="$Build/Client/Vorne.exe"
        $argsList+=@('-probe','listen','-gamePort',$port,'-nick','Rowan','-hold','3')
    }
    $p=Start-Process -FilePath $exe -ArgumentList $argsList -PassThru -WindowStyle Hidden
    try{
        $clock=[Diagnostics.Stopwatch]::StartNew()
        $ready=$false
        do{
            if((Test-Path -LiteralPath $log) -and (Select-String -LiteralPath $log -Pattern "^VORNE READY protocol=2 port=$port listed=False .*seed=731 ")){
                $ready=$true
                break
            }
            if($p.HasExited){break}
            Start-Sleep -Milliseconds 500
        }while($clock.Elapsed.TotalSeconds -lt 900)
        if(!$ready){throw "Check $role startup."}
        if($role -eq 'Server'){New-Item -ItemType File -Path "$world/stop.request" -Force|Out-Null}
        if(!$p.WaitForExit(80000) -or $p.ExitCode -ne 0){throw "Check $role exit."}
        $lines=Get-Content -LiteralPath $log
        if(!($lines -match "^W02-R maps $role $($cases.Count)$") -or !($lines -cmatch '^VORNE SAVED tick=') -or
           ($lines -cmatch '^VORNE STOP|^[^ ]*Exception:|^VORNE CLOSE|^Crash!!!|^Fatal Error') -or
           ($role -eq 'Client' -and !($lines -cmatch '^VORNE PASS listen active$'))){
            throw "Check $role map log."
        }
        "$role verified $($cases.Count) maps in process, session saved."
    }finally{
        if(!$p.HasExited){
            New-Item -ItemType File -Path "$world/stop.request" -Force|Out-Null
            if(!$p.WaitForExit(30000)){Write-Warning "Check QA PID $($p.Id)"}
        }
        $p.Dispose()
    }
}
$server=@(Import-Csv -LiteralPath "$Out/Server/compare/player.csv")
$client=@(Import-Csv -LiteralPath "$Out/Client/compare/player.csv")
if($server.Count -ne $cases.Count -or $client.Count -ne $cases.Count){throw 'Missing maps.'}
$report=foreach($c in $cases){
    $s=@($server|Where-Object case -eq $c.case)
    $u=@($client|Where-Object case -eq $c.case)
    foreach($side in $s,$u){
        if($side.Count -ne 1 -or $side[0].seed -cne $c.seed -or $side[0].loaded -cne $c.mono -or
           $side[0].vertices -cne $c.vertices -or $side[0].manifest -cnotmatch '^[A-F0-9]{64}$'){
            throw "Missing or inconsistent records for case $($c.case)."
        }
    }
    $name='{0:D4}.cm' -f [int]$c.case
    $a=(Get-FileHash -LiteralPath "$Out/Server/compare/$name").Hash
    $b=(Get-FileHash -LiteralPath "$Out/Client/compare/$name").Hash
    $m=(Get-FileHash -LiteralPath "$Source/mono/$name").Hash
    [pscustomobject]@{
        case=$c.case;seed=$c.seed;server=$s[0].manifest;client=$u[0].manifest
        same_players=($s[0].manifest -ceq $u[0].manifest)
        matches_core=($s[0].manifest -ceq $c.core -and $u[0].manifest -ceq $c.core)
        matches_mono=($s[0].manifest -ceq $c.mono -and $u[0].manifest -ceq $c.mono)
        vertices=$c.vertices;same_grid=($a -ceq $b);grid_matches_mono=($a -ceq $m -and $b -ceq $m)
        server_grid=$a;client_grid=$b
    }
}
$report|Export-Csv "$Out/pair.csv" -UseQuotes AsNeeded -Encoding utf8
$bad=@($report|Where-Object {!$_.same_players -or !$_.same_grid})
if($bad.Count){throw "Player mismatch on $($bad.Count) maps. See pair.csv."}
$mono=@($report|Where-Object matches_mono).Count
$core=@($report|Where-Object matches_core).Count
$grid=@($report|Where-Object grid_matches_mono).Count
"PASS $($cases.Count) matching pairs. Matching references: Mono maps $mono, CoreCLR maps $core, Mono grids $grid."
