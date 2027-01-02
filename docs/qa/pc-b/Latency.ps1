#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Build,
    [Parameter(Mandatory)][string]$Out,
    [ValidateSet(0,50,100,200)][int]$RoundTrip=100,
    [ValidateRange(0,20)][int]$Jitter=5,
    [ValidateRange(0,5)][int]$Loss=1,
    [ValidateRange(1,1000000)][int]$Seed=731,
    [ValidateSet(1000,3000)][int]$WorldSize=1000,
    [ValidateSet('None','Pilot','Diver')][string]$SingleLoss='None',
    [switch]$ExitGap,
    [string]$ClientBuild
)
# Private QA clients only. Neither socket addresses nor host network settings are configurable.
# No DTLS payload parsing, mutation or logging. Counters include discovery and handshake traffic.
$ErrorActionPreference='Stop'
$Build=[IO.Path]::GetFullPath($Build)
if(!$ClientBuild){$ClientBuild=$Build}
$ClientBuild=[IO.Path]::GetFullPath($ClientBuild)
$Out=[IO.Path]::GetFullPath($Out)
if(Test-Path -LiteralPath $Out){throw 'Use a fresh output directory.'}
if(2*$Jitter -gt $RoundTrip){throw 'Jitter exceeds the one-way delay.'}
if($SingleLoss -ne 'None' -and ($Loss -or $ExitGap)){throw 'Use -Loss 0 and no gap for a single loss.'}
if($env:VORNE_SET_PASSWORD -or $env:VORNE_PROBE_PASSWORD){throw 'Use an isolated QA environment.'}
if(Get-NetUDPEndpoint | Where-Object LocalPort -in (27960..27965)){throw 'QA ports in use.'}
foreach($file in "$Build/Server/VorneServer.exe","$ClientBuild/Client/Vorne.exe"){
    if(!(Test-Path -LiteralPath $file -PathType Leaf)){throw "Missing $file"}
}
if(!('HarborTestLine' -as [type])){
    Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Threading;

public sealed class HarborTestLine : IDisposable
{
    // One fixed loopback port pair per QA player, one game server at 27960/61.
    sealed class Route
    {
        public readonly UdpClient Front;
        public readonly Dictionary<int,UdpClient> Back = new Dictionary<int,UdpClient>();
        public readonly int HostPort;
        public int Downlinks;
        public Route(int i) { Front = Open(27962+i); HostPort = 27960+(i%2); }
        public void Close() { Front.Dispose(); foreach (var s in Back.Values) s.Dispose(); }
    }
    readonly List<Route> routes = new List<Route>();
    // Preserve FIFO ties. PriorityQueue alone may reorder traffic even at zero jitter.
    readonly PriorityQueue<(UdpClient socket, IPEndPoint target, byte[] bytes, long sent),(long due, long order)> pending =
        new PriorityQueue<(UdpClient, IPEndPoint, byte[], long),(long, long)>();
    readonly Random random;
    readonly Thread worker;
    readonly int delay, jitter, loss, single;
    public long FirstLossAt = -1;
    public int FirstDownlinkLossNumber;
    public string FirstDownlinkLossClient;
    long firstSeen = -1;
    readonly Stopwatch clock = Stopwatch.StartNew();
    volatile bool stop;
    public long Seen, Dropped, Delivered, DelayTotal, DelayMax;
    public int HighWater, ClosedPortSignals, GapDrops;
    long silenceUntil;
    public void BeginExitGap() => Interlocked.Exchange(ref silenceUntil,clock.ElapsedMilliseconds+1600);
    public Exception Fault;

    static UdpClient Open(int port)
    {
        var udp = new UdpClient(AddressFamily.InterNetwork);
        try {
            udp.ExclusiveAddressUse = true;
            udp.Client.Bind(new IPEndPoint(IPAddress.Loopback,port));
            return udp;
        } catch { udp.Dispose(); throw; }
    }

    public HarborTestLine(int rtt, int jitterMs, int dropPercent, int seed, int singleLoss)
    {
        delay = rtt/2; jitter = jitterMs; loss = dropPercent;
        random = new Random(seed); single = singleLoss;
        try {
            for (int i=0;i<4;i++) routes.Add(new Route(i));
            worker = new Thread(Pump) { IsBackground = true, Name = "Vorne loopback QA" };
            worker.Start();
        } catch { foreach (var r in routes) r.Close(); throw; }
    }

    void Queue(UdpClient socket, IPEndPoint target, byte[] data, Route downlink = null)
    {
        if (data.Length > 2048 || pending.Count >= 4096)
            throw new InvalidOperationException("Unexpected QA datagram or delay queue capacity");
        Seen++;
        long now = clock.ElapsedMilliseconds;
        if (firstSeen < 0) firstSeen = now;
        if (downlink != null) downlink.Downlinks++;
        // The two game ports are distinct from discovery. Count only server-to-player traffic.
        bool one = single >= 0 && downlink == routes[single] && downlink.Downlinks == 6;
        if (random.Next(100) < loss || one)
        {
            if (++Dropped == 1)
            {
                FirstLossAt = now - firstSeen;
                if (downlink == routes[0] || downlink == routes[2])
                {
                    FirstDownlinkLossNumber = downlink.Downlinks;
                    FirstDownlinkLossClient = downlink == routes[0] ? "Diver" : "Pilot";
                }
            }
            return;
        }
        pending.Enqueue((socket,target,data,now), (now + delay + random.Next(-jitter,jitter+1), Seen));
        HighWater = Math.Max(HighWater,pending.Count);
    }

    // Windows may report ICMP port-unreachable on the next UDP operation after
    // a test client closes its ephemeral port. Count that separately from injected loss.
    byte[] Receive(UdpClient socket, out IPEndPoint source)
    {
        source = null;
        try { return socket.Available>0 ? socket.Receive(ref source) : null; }
        catch (SocketException e) when (e.SocketErrorCode == SocketError.ConnectionReset)
        {
            ClosedPortSignals++;
            return null;
        }
    }

    void Pump()
    {
        try {
            while (!stop)
            {
                foreach (var r in routes)
                {
                    IPEndPoint source = null;
                    for (int i=0;i<128;i++)
                    {
                        byte[] bytes = Receive(r.Front,out source);
                        if (bytes==null) break;
                        if (!source.Address.Equals(IPAddress.Loopback)) continue;
                        if (!r.Back.TryGetValue(source.Port,out UdpClient host))
                        {
                            if (r.Back.Count>=6) throw new InvalidOperationException("Too many test endpoints");
                            host=Open(0);
                            r.Back.Add(source.Port,host);
                        }
                        // Optional 1.6 s uplink outage for the QA mover at the end of its first run.
                        // Discovery and the second player remain connected throughout.
                        if (r==routes[0] && clock.ElapsedMilliseconds<Interlocked.Read(ref silenceUntil))
                        {
                            Seen++; GapDrops++;
                            continue;
                        }
                        Queue(host,new IPEndPoint(IPAddress.Loopback,r.HostPort),bytes);
                    }
                    foreach (var pair in r.Back)
                    {
                        for (int i=0;i<128;i++)
                        {
                            byte[] bytes = Receive(pair.Value,out source);
                            if (bytes==null) break;
                            if (source.Port==r.HostPort && source.Address.Equals(IPAddress.Loopback))
                                Queue(r.Front,new IPEndPoint(IPAddress.Loopback,pair.Key),bytes,r);
                        }
                    }
                }
                while (pending.TryPeek(out var packet,out var priority) && priority.due<=clock.ElapsedMilliseconds)
                {
                    pending.Dequeue();
                    packet.socket.Send(packet.bytes,packet.bytes.Length,packet.target);
                    long elapsed = clock.ElapsedMilliseconds-packet.sent;
                    DelayTotal += elapsed;
                    DelayMax = Math.Max(DelayMax,elapsed);
                    Delivered++;
                }
                Thread.Sleep(1);
            }
        } catch (Exception ex) { Fault=ex; }
    }

    public void Dispose()
    {
        stop=true;
        worker.Join();
        foreach (var r in routes) r.Close();
        pending.Clear();
    }
}
'@
}

$folder=Join-Path $Out 'private/Worlds/Laguna'
[IO.Directory]::CreateDirectory($folder)|Out-Null
$world=@{Seed=731; Size=$WorldSize; IslandCount=6; MinDiameter=40; MaxDiameter=960
    WaterPercent=77; Channel=28; Depth=38; Vegetation=100; Districts=1; MinorSites=3}
if($WorldSize -eq 3000){
    $world.IslandCount=20; $world.MaxDiameter=1200; $world.Districts=2; $world.MinorSites=6
}
@{
    Name='HarborQA'; Bind='127.0.0.1'; Port=27960; Listed=$false
    MaxPlayers=2; TeamLimit=2; SaveInterval=15; World=$world
}|ConvertTo-Json -Depth 4|Set-Content -LiteralPath "$folder/server.json" -Encoding utf8
$tasks=@()
$route=@{None=-1;Diver=0;Pilot=2}[$SingleLoss]
$line=[HarborTestLine]::new($RoundTrip,$Jitter,$Loss,$Seed,$route)
function Start-HarborTest([string]$Name,[string]$Profile,[int]$Port=0,[int]$Seconds=3,[string]$LogName=$Name){
    $log=Join-Path $Out "$LogName.log"
    if(Test-Path -LiteralPath $log){throw 'Duplicate test log name.'}
    $options=@('-batchmode','-nographics','-job-worker-count','2','-logFile',('"{0}"' -f $log),
        '-vorneData',('"{0}"' -f "$Out/$Profile"))
    if($Port){
        $binary="$ClientBuild/Client/Vorne.exe"
        $options+=@('-probe',$Name,'-nick',$Profile,'-gamePort',$Port,'-hold',$Seconds,'-pinned',$pin)
    }else{
        $binary="$Build/Server/VorneServer.exe"
    }
    $p=Start-Process -FilePath $binary -ArgumentList $options -WindowStyle Hidden -PassThru
    $t=[pscustomobject]@{Process=$p;Name=$Name;Log=$log;Server=(!$Port)}
    $script:tasks+=$t
    return $t
}
function Wait-HarborTest($Task,[string]$Pattern){
    $waitClock=[Diagnostics.Stopwatch]::StartNew()
    do{
        if($line.Fault){throw $line.Fault}
        if(Test-Path -LiteralPath $Task.Log){
            $found=Select-String -LiteralPath $Task.Log -Pattern $Pattern -CaseSensitive | Select-Object -Last 1
            if($found){return $found.Line}
        }
        if($stage -eq 'join' -and $null -eq $timeoutRetry){
            foreach($test in $peer,$mover){
                if($null -ne $test -and (Test-Path -LiteralPath $test.Log) -and
                   (Select-String -LiteralPath $test.Log -Pattern '^VORNE STOP IOException Session rejected Timeout$')){
                    throw "$($test.Name) timed out before both clients joined."
                }
            }
        }
        if($Task.Process.HasExited){break}
        Start-Sleep -Milliseconds 200
    }while($waitClock.Elapsed.TotalSeconds -lt 80)
    throw "Timeout or early exit. Check $($Task.Name).log."
}
function Complete-HarborTest($Task,[string]$Event){
    $null=Wait-HarborTest $Task $Event
    if(!$Task.Process.WaitForExit(20000) -or $Task.Process.ExitCode -ne 0 -or
       (Select-String -LiteralPath $Task.Log -Pattern '^VORNE STOP|^[^ ]*Exception:|^VORNE CLOSE|^Crash!!!|^Fatal Error')){
        throw "Unexpected exit. Check $($Task.Name).log."
    }
}
function Stop-HarborHost($Task){
    New-Item -Path "$folder/stop.request" -ItemType File -Force|Out-Null
    Complete-HarborTest $Task '^VORNE SAVED '
}
function Get-HarborTraffic($Task){
    $sample=Wait-HarborTest $Task '^VORNE TRAFFIC '
    if($sample -cnotmatch '^VORNE TRAFFIC rttMs=(\d+) ack=(\d+) rx=(\d+) tx=(\d+)' -or
       [int]$Matches[2] -le 20 -or ![int]$Matches[3] -or ![int]$Matches[4]){throw 'Missing acknowledgements.'}
    [pscustomobject]@{rtt_ms=[int]$Matches[1];ack=[int]$Matches[2]}
}
function Get-HarborJoin($Task){
    $event=Wait-HarborTest $Task '^VORNE JOIN '
    if($event -cnotmatch '^VORNE JOIN id=(\d+) world=([a-f0-9]+) tick=(\d+) manifest=([0-9A-F]{64}) .* age=(\d+\.\d+)$'){
        throw 'Missing player, world or time at join.'
    }
    $id=[int]$Matches[1]; $worldId=$Matches[2]; $manifest=$Matches[4]
    $age=[double]$Matches[5]
    if(!$id -or $initial -cnotlike "* manifest=$manifest world=$worldId *" -or
       !(Select-String -LiteralPath $Task.Log -Pattern "^VORNE FOUND listed=False locked=False players=\d+ size=$WorldSize$")){
        throw 'World identity, map or discovery mismatch.'
    }
    [pscustomobject]@{Id=$id;Seconds=$age}
}
function Get-HarborTick([string]$Event){
    if($Event -cnotmatch ' tick=(\d+) '){throw 'Missing simulation tick.'}
    return [long]$Matches[1]
}
function Wait-HarborDeparture($Task,[long]$After,[int]$Online){
    $clock=[Diagnostics.Stopwatch]::StartNew()
    do{
        if($line.Fault){throw $line.Fault}
        $events=Select-String -LiteralPath $Task.Log -Pattern "^VORNE HOST tick=\d+ online=$Online " -CaseSensitive
        foreach($event in $events){
            $tick=Get-HarborTick $event.Line
            if($tick -gt $After){return $tick}
        }
        if($Task.Process.HasExited){break}
        Start-Sleep -Milliseconds 200
    }while($clock.Elapsed.TotalSeconds -lt 35)
    throw 'The old session remained attached.'
}
$stage='start'
$fastJoin=$null
$secondTry=$false
$releaseTicks=$null
$savedTick=$null
$restoredTick=$null
$moveResult=$null
$peerResult=$null
$moveJoin=$peerJoin=$timeoutRetry=$null
$passed=$false
try{
    $host1=Start-HarborTest 'first' 'private'
    $initial=Wait-HarborTest $host1 '^VORNE READY protocol=2 port=27960 .*seed=731 .*tick=0 recovered=False$'
    $pin=(Wait-HarborTest $host1 '^VORNE SERVER CERT SHA256 [a-fA-F0-9]{64}$').Split(' ')[-1]
    $stage='join'
    $hold=if($ExitGap){45}else{23}
    $peer=Start-HarborTest 'stay' 'Pilot' 27964 $hold
    $mover=Start-HarborTest 'move' 'Diver' 27962 14
    $started=Wait-HarborTest $mover '^VORNE JOIN '
    $clock=[Diagnostics.Stopwatch]::StartNew()
    $full=Wait-HarborTest $host1 '^VORNE HOST .*online=2 '
    $moveJoin=Get-HarborJoin $mover
    $peerJoin=Get-HarborJoin $peer
    if($moveJoin.Id -eq $peerJoin.Id){throw 'Duplicate player ID.'}
    $stage='move'
    if($ExitGap){
        # The QA client holds for 14 s and retries 1 s after leaving.
        $remaining=13000-[int]$clock.ElapsedMilliseconds
        if($remaining -lt 0){throw 'Too late to schedule exit gap.'}
        Start-Sleep -Milliseconds $remaining
        if(Select-String -LiteralPath $mover.Log -Pattern '^VORNE TRAFFIC '){throw 'Missed the exit window.'}
        $line.BeginExitGap()
    }
    $moveResult=Get-HarborTraffic $mover
    $outcomes=@(Select-String -Path $mover.Log -Pattern '^VORNE RESULT ' | Select-Object -ExpandProperty Line)
    $expected=@('VORNE RESULT number=1 action=Transfer reason=None','VORNE RESULT number=1 action=Transfer reason=Stale',
        'VORNE RESULT number=2 action=Take reason=TooFar')
    if(($outcomes -join '|') -cne ($expected -join '|')){throw 'Transaction/replay mismatch.'}
    $stage='rejoin'
    $result=Wait-HarborTest $mover '^VORNE PASS move continuity 1$|^VORNE STOP '
    if($result -ceq 'VORNE STOP IOException Session rejected Duplicate'){
        $fastJoin=$false
        if(!$mover.Process.WaitForExit(20000) -or $mover.Process.ExitCode -ne 2 -or
           (Select-String -LiteralPath $mover.Log -Pattern '^[^ ]*Exception:|^VORNE CLOSE|^Crash!!!|^Fatal Error')){
            throw 'Unexpected failure during duplicate refusal.'
        }
        $stage='detach'
        # With a deliberate gap the peer still has 45 s of input, so this is the mover's release.
        if($ExitGap){
            $released=Wait-HarborDeparture $host1 (Get-HarborTick $full) 1
            if($peer.Process.HasExited){throw 'The observer left before the session expired.'}
            $releaseTicks=$released-(Get-HarborTick $started)
        }else{
            # The observer may have disconnected earlier. Wait for both sessions to close.
            $null=Wait-HarborDeparture $host1 (Get-HarborTick $full) 0
        }
        $stage='retry'
        $retry=Start-HarborTest 'resume' 'Diver' 27962 -LogName 'retry'
        Complete-HarborTest $retry '^VORNE PASS resume continuity 1$'
        $secondTry=$true
    }else{
        Complete-HarborTest $mover '^VORNE PASS move continuity 1$'
        $fastJoin=$true
    }
    $stage='peer'
    Complete-HarborTest $peer '^VORNE PASS stay active$'
    $peerResult=Get-HarborTraffic $peer
    $stage='restart'
    Stop-HarborHost $host1
    $savedTick=Get-HarborTick (Wait-HarborTest $host1 '^VORNE SAVED ')
    $host2=Start-HarborTest 'second' 'private'
    $null=Wait-HarborTest $host2 "^VORNE SERVER CERT SHA256 $pin$"
    $ready=Wait-HarborTest $host2 '^VORNE READY protocol=2 port=27960 .*seed=731 .*tick=[1-9]\d* recovered=False$'
    $restoredTick=Get-HarborTick $ready
    if($restoredTick -ne $savedTick -or $ready -cne $initial.Replace(' tick=0 '," tick=$savedTick ")){
        throw 'Restored world, settings or shutdown tick changed.'
    }
    $stage='resume'
    $restored=Start-HarborTest 'resume' 'Diver' 27962
    Complete-HarborTest $restored '^VORNE PASS resume continuity 1$'
    Stop-HarborHost $host2
    $stage='delivery'
    if($line.Fault){throw $line.Fault}
    if(!$line.Delivered -or ($Loss -gt 0 -and !$line.Dropped) -or
       ($Loss -eq 0 -and $line.Dropped -ne [int]($route -ge 0)) -or $line.DelayTotal/$line.Delivered -lt $RoundTrip/2-$Jitter){
        throw 'Unexpected transport counters.'
    }
    if($ExitGap -and !$line.GapDrops){throw 'The expected uplink interruption did not occur.'}
    if($line.Seen -ne $line.Delivered+$line.Dropped+$line.GapDrops){throw 'Undelivered traffic.'}
    if(!$fastJoin -and !$ExitGap){
        $stage='rejoin'
        throw 'Immediate rejoin was rejected as Duplicate. Later retry and restart succeeded.'
    }
    $stage='complete'
    $passed=$true
}catch{
    # Preserve the initial failure even when a fresh process subsequently joins.
    $failure=$_
    if($stage -eq 'join' -and !$line.Fault){
        try{
            foreach($test in $mover,$peer){
                if(!$test.Process.WaitForExit(85000)){throw 'Unfinished client.'}
            }
            foreach($test in $mover,$peer){
                if(!(Select-String -LiteralPath $test.Log -Pattern '^VORNE STOP IOException Session rejected Timeout$') -or
                    (Select-String -LiteralPath $test.Log -Pattern '^VORNE JOIN ')){continue}
                $profile,$port=if($test.Name -eq 'move'){'Diver',27962}else{'Pilot',27964}
                $timeoutRetry=$false
                $recovery=Start-HarborTest 'stay' $profile $port 4 -LogName "recover-$profile"
                $recovery.Name="recover-$profile"
                Complete-HarborTest $recovery '^VORNE PASS stay active$'
                $null=Get-HarborJoin $recovery
                $null=Get-HarborTraffic $recovery
                $timeoutRetry=$true
                break
            }
        }catch{Write-Warning "Separate recovery attempt failed. $($_.Exception.Message)"}
    }
    throw $failure
}finally{
    try{
        # Keep the host alive while a surviving test client finishes, including on failure.
        foreach($task in ($tasks | Sort-Object Server)){
            if($task.Process.HasExited){continue}
            if($task.Server){New-Item -Path "$folder/stop.request" -ItemType File -Force|Out-Null}
            if(!$task.Process.WaitForExit(85000)){Write-Warning "Check QA process $($task.Process.Id)"}
        }
    }finally{
        $line.Dispose()
        $delivered=$line.Delivered
        $timeouts=@(foreach($task in $tasks){
            if((Test-Path -LiteralPath $task.Log) -and
               (Select-String -LiteralPath $task.Log -Pattern '^VORNE STOP IOException Session rejected Timeout$')){
                $task.Name
            }
            $task.Process.Dispose()
        })
        [ordered]@{
            passed=($passed -and !$line.Fault);stage=$stage;seed=$Seed;timeouts=$timeouts
            size_m=$WorldSize;single_loss=$SingleLoss;retry_after_timeout=$timeoutRetry
            move_join_s=$moveJoin.Seconds;peer_join_s=$peerJoin.Seconds
            first_loss_ms=$line.FirstLossAt;first_loss_client=$line.FirstDownlinkLossClient
            first_loss_downlink=$line.FirstDownlinkLossNumber
            added_rtt_ms=$RoundTrip;jitter_each_way_ms=$Jitter;loss_percent=$Loss
            seen=$line.Seen;dropped=$line.Dropped;delivered=$delivered
            pending=($line.Seen-$line.Dropped-$line.GapDrops-$delivered);peak_queue=$line.HighWater
            exit_gap=[bool]$ExitGap;gap_drops=$line.GapDrops;immediate_rejoin=$fastJoin
            later_rejoin=$secondTry;join_to_release_ticks=$releaseTicks
            shutdown_tick=$savedTick;reloaded_tick=$restoredTick
            closed_port_signals=$line.ClosedPortSignals
            mean_one_way_ms=[math]::Round($line.DelayTotal/[math]::Max(1L,$delivered),2)
            max_one_way_ms=$line.DelayMax;move=$moveResult;peer=$peerResult
        }|ConvertTo-Json -Depth 4|Set-Content -LiteralPath "$Out/summary.json" -Encoding utf8
    }
}
if($line.Fault){throw $line.Fault}
"PASS RTT $RoundTrip ms, jitter +/-$Jitter ms, loss $Loss%, exit gap $ExitGap, fast rejoin $fastJoin, later retry $secondTry, restart tick $restoredTick."
