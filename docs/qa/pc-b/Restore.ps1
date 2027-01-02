#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Build,
    [Parameter(Mandatory)][string]$Session,
    [Parameter(Mandatory)][string]$Out,
    [ValidateSet('Restart','Backup','Temporary','Damaged')][string]$Case='Restart',
    [ValidateRange(1024,65534)][int]$Port=27944
)
# Use a stopped, disposable Soak.ps1 session only. Run in a new PowerShell process.
# Saves, server identity, test profiles and logs are private and stay under Build.
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath("$PSScriptRoot/../../..")
$Build=[IO.Path]::GetFullPath($Build)
$Session=[IO.Path]::GetFullPath($Session)
$Out=[IO.Path]::GetFullPath($Out)
$base="$Session/large/Worlds/Laguna"
$copy="$Out/large/Worlds/Laguna"
$save='islands.sav'
if(Test-Path -LiteralPath $Out){throw 'Use a fresh output directory.'}
if($env:VORNE_SET_PASSWORD -or $env:VORNE_PROBE_PASSWORD){throw 'Expected an isolated QA environment.'}
if(Get-NetUDPEndpoint|Where-Object LocalPort -in $Port,($Port+1)){throw 'Loopback ports in use.'}
$cfg=Get-Content -Raw -LiteralPath "$base/server.json"|ConvertFrom-Json
if($cfg.Bind -cne '127.0.0.1' -or $cfg.Listed -or $cfg.PasswordVerifier -or
   $cfg.World.Seed -ne 731 -or $cfg.World.Size -ne 3000 -or $cfg.MaxPlayers -lt 2){
    throw 'Expected a private loopback capacity test on seed 731.'
}
$assembly="$root/VORNE/Library/ScriptAssemblies/Vorne.Domain.dll"
foreach($file in $assembly,"$Build/Server/VorneServer.exe","$Build/Client/Vorne.exe",
        "$base/$save","$base/$save.bak","$base/authority.key","$Session/load.log"){
    if(!(Test-Path -LiteralPath $file -PathType Leaf)){throw "Missing $([IO.Path]::GetFileName($file))"}
}
$domain=[Reflection.Assembly]::LoadFrom($assembly)
if($domain.Location -ne [IO.Path]::GetFullPath($assembly) -or [Vorne.Domain.Protocol]::Version -ne 2){
    throw 'Use protocol 2 and a fresh PowerShell process.'
}

function Read-VorneSnapshot([string]$Path) {
    $source=[IO.File]::ReadAllBytes($Path)
    if($source.Length -lt 192 -or $source.Length -gt (16MB+64)){throw 'Unexpected snapshot size.'}
    $blob=[byte[]]::new($source.Length - 64)
    [Array]::Copy($source,64,$blob,0,$blob.Length)
    $hash=[Text.Encoding]::ASCII.GetString($source,0,64)
    if([Vorne.Domain.Digest]::Of($blob) -cne $hash){throw 'Save integrity failure.'}
    $rules=[Vorne.Domain.Rules]::new()
    $rules.World=[Vorne.Domain.WorldSpec]::Default(731,3000)
    $sim=[Vorne.Domain.Simulation]::Deserialize($rules,$blob)
    if(![Linq.Enumerable]::SequenceEqual($sim.Serialize(),$blob)){throw 'Save round trip changed the payload.'}
    return $sim
}
function Read-VornePack($Player) {
    $stream=[IO.MemoryStream]::new()
    $writer=[IO.BinaryWriter]::new($stream)
    try{
        $Player.Pack.Write($writer)
        $writer.Flush()
        return ,$stream.ToArray()
    }finally{$writer.Dispose();$stream.Dispose()}
}
function Test-VornePlayers($Before,$After){
    if($After.Tick -le $Before.Tick -or $Before.Id -ne $After.Id -or $Before.Map.Hash -cne $After.Map.Hash -or
       $After.Players.Count -ne $Before.Players.Count -or $After.Players.Count -lt 2){throw 'Changed session.'}
    foreach($p in $Before.Players){
        $q=@($After.Players|Where-Object Id -eq $p.Id)
        if($q.Count -ne 1){throw 'Missing player or duplicate.'}
        $q=$q[0]
        if($q.Identity -cne $p.Identity -or !$p.Body.Feet.Equals($q.Body.Feet) -or
           $q.Selected -ne $p.Selected -or $q.Knowledge -ne $p.Knowledge -or
           ![Linq.Enumerable]::SequenceEqual((Read-VornePack $p),(Read-VornePack $q))){
            throw 'Different player state after restart.'
        }
    }
}

function Wait-VorneLine($Task,[string]$Pattern) {
    $limit=[datetime]::UtcNow.AddSeconds(60)
    do{
        if(Test-Path -LiteralPath $Task.Log){
            $line=Select-String -LiteralPath $Task.Log -Pattern $Pattern -CaseSensitive|Select-Object -Last 1
            if($line){return $line.Line}
        }
        if($Task.Process.HasExited){break}
        Start-Sleep -Milliseconds 250
    }while([datetime]::UtcNow -lt $limit)
    throw "Timeout or early exit for $($Task.Name)."
}
$tasks=@()
function Start-VorneProbe([string]$Name,[string]$Profile){
    $log="$Out/$Name.log"
    $options=@('-batchmode','-nographics','-job-worker-count','2','-logFile',('"{0}"' -f $log),
        '-vorneData',('"{0}"' -f "$Out/$Profile"))
    if($Name -eq 'load'){
        $binary="$Build/Server/VorneServer.exe"
    }else{
        $binary="$Build/Client/Vorne.exe"
        $options+=@('-probe','stay','-nick',$Profile,'-gamePort',$Port,'-hold','20','-pinned',$pin)
    }
    $p=Start-Process -FilePath $binary -ArgumentList $options -WindowStyle Hidden -PassThru
    $task=[pscustomobject]@{Process=$p;Log=$log;Name=$Name}
    $script:tasks+=$task
    return $task
}
function Complete-VorneProbe($Task,[string]$Expected){
    if(!$Task.Process.WaitForExit(70000) -or $Task.Process.ExitCode -ne 0){throw "Probe failed for $($Task.Name)."}
    $null=Wait-VorneLine $Task $Expected
    if(Select-String -LiteralPath $Task.Log -Pattern '^VORNE STOP|^[^ ]*Exception:|^VORNE CLOSE|^Crash!!!|^Fatal Error'){
        throw "Check errors for $($Task.Name)."
    }
}

# Check the lock and copy only the known test data. Never modify the source session.
$lease=[IO.File]::Open("$base/session.lock",'Open','Read','None')
try{
    $original=Read-VorneSnapshot "$base/$save"
    $backup=Read-VorneSnapshot "$base/$save.bak"
    if($backup.Id -ne $original.Id -or $backup.Tick -gt $original.Tick -or $backup.Players.Count -lt 2){throw 'Unrelated backup.'}
    if(!($original.Tick -gt 0 -and $original.Players.Count -eq $cfg.MaxPlayers)){throw 'Incomplete capacity session.'}
    $cert=Select-String -LiteralPath "$Session/load.log" -Pattern '^VORNE SERVER CERT SHA256 ([a-fA-F0-9]{64})$'
    if(@($cert).Count -ne 1){throw 'Missing host identity.'}
    $pin=$cert.Matches[0].Groups[1].Value
    [IO.Directory]::CreateDirectory($copy)|Out-Null
    $cfg.Port=$Port
    $cfg|ConvertTo-Json -Depth 6|Set-Content -LiteralPath "$copy/server.json" -Encoding utf8
    foreach($file in $save,"$save.bak",'authority.key'){
        Copy-Item -LiteralPath "$base/$file" -Destination $copy
    }
    foreach($i in 1,2){
        $destination="$Out/Pilot$i/Profiles"
        [IO.Directory]::CreateDirectory($destination)|Out-Null
        Copy-Item -LiteralPath "$Session/Pilot$i/Profiles/$pin.token" -Destination $destination
    }
}finally{$lease.Dispose()}

# Simulate torn writes exclusively on the new copies. Keep another intact copy for comparison.
if($Case -eq 'Temporary'){Copy-Item -LiteralPath "$copy/$save" -Destination "$copy/$save.tmp"}
$broken=[Text.Encoding]::ASCII.GetBytes('VORNE QA incomplete snapshot')
if($Case -ne 'Restart'){[IO.File]::WriteAllBytes("$copy/$save",$broken)}
if($Case -in 'Damaged','Temporary'){[IO.File]::WriteAllBytes("$copy/$save.bak",$broken)}
$expected=if($Case -eq 'Backup'){$backup}else{$original}
try{
    $server=Start-VorneProbe 'load' 'large'
    if($Case -eq 'Damaged'){
        if(!$server.Process.WaitForExit(60000) -or $server.Process.ExitCode -ne 2){throw 'Expected refusal.'}
        $null=Wait-VorneLine $server '^VORNE STOP InvalidDataException '
        if(Select-String -LiteralPath $server.Log -Pattern '^VORNE READY |^VORNE SAVED '){throw 'Unexpected empty world.'}
        foreach($file in $save,"$save.bak"){
            if(![Linq.Enumerable]::SequenceEqual($broken,[IO.File]::ReadAllBytes("$copy/$file"))){throw 'Data overwritten.'}
        }
        Write-Output 'PASS Damaged, refused startup and retained both files.'
        return
    }

    $null=Wait-VorneLine $server "^VORNE SERVER CERT SHA256 $pin$"
    $line=Wait-VorneLine $server '^VORNE READY '
    $recover=($Case -ne 'Restart')
    if($line -cnotmatch "^VORNE READY protocol=2 port=$Port .*seed=731 .*tick=$($expected.Tick) recovered=$recover$"){
        throw 'Unexpected restored tick, fallback or settings.'
    }
    $a=Start-VorneProbe 'player1' 'Pilot1'
    $b=Start-VorneProbe 'player2' 'Pilot2'
    $null=Wait-VorneLine $server '^VORNE HOST .*online=2 '
    foreach($task in $a,$b){
        $old=Select-String -LiteralPath "$Session/$($task.Name).log" -Pattern '^VORNE JOIN '|Select-Object -First 1
        $joined=Wait-VorneLine $task '^VORNE JOIN '
        foreach($field in 'id','world','manifest','pos'){
            $value=@($old.Line.Split(' ')|Where-Object { $_.StartsWith("$field=") })
            if($value.Count -ne 1 -or $value[0] -cnotin $joined.Split(' ')){throw "Mismatch in $field."}
        }
        Complete-VorneProbe $task '^VORNE PASS stay active'
    }
    New-Item -Path "$copy/stop.request" -ItemType File -Force|Out-Null
    Complete-VorneProbe $server '^VORNE SAVED '
    if($recover -and ![Linq.Enumerable]::SequenceEqual($broken,[IO.File]::ReadAllBytes("$copy/$save.bad"))){
        throw 'Damaged primary was not retained.'
    }
    if($Case -eq 'Temporary' -and (Get-FileHash "$base/$save").Hash -cne (Get-FileHash "$copy/$save.recovered").Hash){
        throw 'Complete temporary snapshot not retained.'
    }
    $after=Read-VorneSnapshot "$copy/$save"
    Test-VornePlayers $expected $after
    Write-Output "PASS $Case tick $($expected.Tick) -> $($after.Tick), recovered=$recover, two rejoins and $($after.Players.Count) profiles verified."
}finally{
    foreach($t in $tasks){
        if($t.Process.HasExited){continue}
        if($t.Name -eq 'load'){New-Item -Path "$copy/stop.request" -ItemType File -Force|Out-Null}
        if(!$t.Process.WaitForExit(35000)){Write-Warning "Check QA process $($t.Process.Id)"}
    }
}
