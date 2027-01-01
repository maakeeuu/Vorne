param(
    [Parameter(Mandatory=$true)][string]$Build,
    [Parameter(Mandatory=$true)][string]$Run,
    [ValidateRange(3,60000)][int]$Hold=17,
    [ValidateRange(0,8)][int]$Load=0
)
$ErrorActionPreference='Stop'
$Build=[IO.Path]::GetFullPath($Build)
$Run=[IO.Path]::GetFullPath($Run)
if(Test-Path -LiteralPath $Run){throw "Use an unused test directory. $Run already exists."}
New-Item $Run -ItemType Directory | Out-Null
$started=@()
$secret=[guid]::NewGuid().ToString()
$port=27930
$pin=''
function Wait-VorneEvent($task,$text,[int]$timeout=50){
    $end=[datetime]::UtcNow.AddSeconds($timeout)
    while([datetime]::UtcNow -lt $end){
        if(Test-Path -LiteralPath $task.Log){
            $line=Get-Content -LiteralPath $task.Log | Select-String -Pattern $text |Select-Object -Last 1
            if($line){return $line.Line}
        }
        if($task.Process.HasExited){break}
        Start-Sleep -Milliseconds 250
    }
    throw "Timeout or early exit. Expected $text in $($task.Log)"
}
function Start-VorneTask([string]$Name,[string]$Profile,[string]$Mode,[int]$Seconds=3,[int]$PortNumber=27930){
    $target="$Run/$Name.log"
    $server=$Mode -eq 'host'
    $binary=if($server){"$Build/Server/VorneServer.exe"}else{"$Build/Client/Vorne.exe"}
    $parameters=@('-batchmode','-nographics','-job-worker-count','2','-logFile',('"{0}"' -f $target),'-vorneData',('"{0}"' -f "$Run/$Profile"))
    if($server){
        if($Name -eq 'dedicated'){$env:VORNE_SET_PASSWORD=$secret}
    }else{
        $parameters+=@('-probe',$Mode,'-nick',$Profile,'-gamePort',$PortNumber,'-hold',$Seconds)
        if($Mode -ne 'listen'){$parameters+=@('-pinned',$pin)}
        if($Mode -eq 'reject'){$env:VORNE_PROBE_PASSWORD=[guid]::NewGuid().ToString()}
        elseif($PortNumber -eq 27930){$env:VORNE_PROBE_PASSWORD=$secret}
    }
    try {
        $p=Start-Process -FilePath $binary -ArgumentList $parameters -WindowStyle Hidden -PassThru
    }
    finally{
        $env:VORNE_SET_PASSWORD=$null
        $env:VORNE_PROBE_PASSWORD=$null
    }
    $entry=[pscustomobject]@{Process=$p;Log=$target;Mode=$Mode;Name=$Name;Data="$Run/$Profile"}
    $script:started+=$entry
    Write-Host "Started $Name PID $($p.Id)"
    return $entry
}
function Complete-VorneTask($task,[int]$seconds=80){
    if(!$task.Process.WaitForExit($seconds*1000)){throw "Timeout $($task.Name)"}
    $match=if($task.Mode -eq 'host'){'^VORNE SAVED '}else{"^VORNE PASS $($task.Mode) "}
    $line=Wait-VorneEvent $task $match
    if($task.Process.ExitCode -ne 0){throw "$($task.Name) returned $($task.Process.ExitCode)"}
    $issues=Select-String -LiteralPath $task.Log -Pattern '^VORNE STOP|^[^ ]*Exception:|^VORNE CLOSE|^Crash!!!|^Fatal Error'
    if($issues){throw "Runtime errors in $($task.Log)"}
    Write-Host "$($task.Name) $line"
}
function Get-VornePin($task){
    $x=Wait-VorneEvent $task '^VORNE SERVER CERT SHA256 [a-fA-F0-9]{64}'
    return ($x -split ' ')[-1].Trim()
}
function Stop-VorneServer($task){
    New-Item -ItemType File -Path "$($task.Data)/Worlds/Laguna/stop.request" -Force | Out-Null
    Complete-VorneTask $task 25
}
try{
    if($Load){
        $staging="$Run/large/Worlds/Laguna"
        New-Item $staging -ItemType Directory -Force | Out-Null
        $config=@{
            Name="Archipelago"; Bind="127.0.0.1"; Port=27936; Listed=$false
            MaxPlayers=$Load; TeamLimit=[Math]::Min(4,$Load); SaveInterval=15
            World=@{Seed=731; Size=3000; IslandCount=20; MinDiameter=40; MaxDiameter=1200
                WaterPercent=77; Channel=28; Depth=38; Vegetation=100; Districts=2; MinorSites=6}
        }
        $config|ConvertTo-Json -Depth 4|Set-Content "$staging/server.json" -Encoding UTF8
        $large=Start-VorneTask load large host
        $pin=Get-VornePin $large
        $entries=@()
        for($i=1;$i -le $Load;$i++){
            $entries+=Start-VorneTask "player$i" "Pilot$i" stay $Hold 27936
        }
        $null=Wait-VorneEvent $large "^VORNE HOST .*online=$Load "
        $extra=Start-VorneTask extra Observer full 3 27936
        Complete-VorneTask $extra
        foreach($task in $entries){Complete-VorneTask $task ($Hold+60)}
        Stop-VorneServer $large
        Write-Host "PASS $Load players, 3 km, capacity refusal."
        return
    }
    $host1=Start-VorneTask dedicated dedicated host
    $pin=Get-VornePin $host1
    $second=Start-VorneTask peer Yuri stay $Hold
    $first=Start-VorneTask move Nina move 4
    $null=Wait-VorneEvent $host1 '^VORNE HOST .*online=2 '
    $dup=Start-VorneTask duplicate Yuri duplicate
    $version=Start-VorneTask version Irina version
    $refused=Start-VorneTask reject Pavel reject
    Complete-VorneTask $first
    Complete-VorneTask $dup
    Complete-VorneTask $version
    Complete-VorneTask $refused
    Complete-VorneTask $second ($Hold+60)
    Stop-VorneServer $host1
    $host2=Start-VorneTask restart dedicated host
    if((Get-VornePin $host2) -ne $pin){throw 'Host identity changed on restart'}
    $resume=Start-VorneTask restore Nina resume
    Complete-VorneTask $resume
    Stop-VorneServer $host2
    $local=Start-VorneTask listen Boris listen 14 27934
    $pin=Get-VornePin $local
    $guest=Start-VorneTask guest Arina stay 3 27934
    $null=Wait-VorneEvent $local '^VORNE HOST .*online=2 '
    Complete-VorneTask $guest
    Complete-VorneTask $local
    Write-Host 'PASS Dedicated session, two independent players, rejoin, restart, policy, transaction and listen host.'
}finally{
    foreach($task in $started){
        if($task.Process.HasExited){continue}
        if($task.Mode -in @('host','listen') -and (Test-Path -LiteralPath "$($task.Data)/Worlds/Laguna")){
            New-Item -ItemType File -Path "$($task.Data)/Worlds/Laguna/stop.request" -Force|Out-Null
        }
        if(!$task.Process.WaitForExit(6000)){$task.Process.Kill()}
    }
}
