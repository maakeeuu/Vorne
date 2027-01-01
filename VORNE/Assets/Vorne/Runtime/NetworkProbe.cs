#if VORNE_QA && !UNITY_SERVER
using System;
using System.IO;
using UnityEngine;
using Vorne.Domain;
using Vorne.Networking;
using V3=System.Numerics.Vector3;

namespace Vorne.Runtime
{
    // Test clients drive the same DTLS and validation path as interactive players.
    public sealed partial class VorneApp
    {
        Discovery search;
        string scenario, label, testPin, pass;
        int port, phase, resumed, hold;
        long startTick;
        double limit, activeAt, nextInput, retryAt;
        V3 origin, stopped;
        Guid expectedWorld;
        int expectedPlayer;
        bool transfer, duplicate, distant;
        string Checkpoint=>Path.Combine(paths.Root,"probe.txt");
        void BeginProbe()
        {
            QualitySettings.vSyncCount=0;Application.targetFrameRate=60;
            scenario=SessionPaths.Argument("probe");
            port=int.Parse(SessionPaths.Argument("gamePort","27930"));
            label=SessionPaths.Argument("nick","Lena");
            hold=int.Parse(SessionPaths.Argument("hold","2"));
            testPin=SessionPaths.Argument("pinned");
            pass=Environment.GetEnvironmentVariable("VORNE_PROBE_PASSWORD")??"";
            Environment.SetEnvironmentVariable("VORNE_PROBE_PASSWORD",null);
            if(scenario=="listen"||scenario=="coast")
            {
                string slot="Laguna";
                StartHost(slot,paths.Read(slot)??new Rules{Listed=scenario=="listen",Port=port});
                testPin=host.Fingerprint;
            }
            if(scenario=="resume")
            {
                string[] state=File.ReadAllLines(Checkpoint);
                expectedWorld=Guid.Parse(state[0]);expectedPlayer=int.Parse(state[1]);
                stopped=new V3(int.Parse(state[2]),int.Parse(state[3]),int.Parse(state[4]))*.001f;
                startTick=long.Parse(state[5]);
                resumed=1;
            }
            if(scenario=="coast")
            {
                QualitySettings.SetQualityLevel(int.Parse(SessionPaths.Argument("preset","1")),true);
                QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;
            }
            limit=Time.realtimeSinceStartupAsDouble+55+hold+(scenario=="coast"?260:0);
            Debug.Log("VORNE PROBE begin "+scenario);
            retryAt=Time.realtimeSinceStartupAsDouble;
        }
        static void Check(bool success,string detail)
        {
            if(!success)throw new InvalidDataException("Test failed "+detail);
        }
        void Answered(Answer result)
        {
            Debug.Log($"VORNE RESULT number={result.Number} action={result.Verb} reason={result.Reason}");
            if(result.Verb==Verb.Transfer&&result.Number==1)
            {
                if(result.Reason==Denial.None)transfer=true;
                if(result.Reason==Denial.Stale)duplicate=true;
            }
            if(result.Verb==Verb.Take&&result.Reason==Denial.TooFar)distant=true;
        }
        void Passed(string detail)
        {
            Debug.Log("VORNE PASS "+scenario+" "+detail);
            search?.Dispose();search=null;
            Exit(0);
        }
        void Probe(double dt)
        {
            double now=Time.realtimeSinceStartupAsDouble;
            Check(now<=limit,"timeout "+client?.Status+" phase "+phase);
            if(client==null)
            {
                if(now<retryAt)return;
                if(search==null)search=new Discovery("127.0.0.1",port,false);
                search.Poll();
                Check(!search.Finished,"discovery");
                if(search.Replies.Count==0)return;
                var entry=search.Replies[0];search.Dispose();search=null;
                Check(testPin==entry.Fingerprint,"fingerprint mismatch");
                Debug.Log($"VORNE FOUND listed={entry.Listed} locked={entry.Locked} players={entry.Online} size={entry.Size}");
                client=new GameClient(entry,testPin,paths.Profiles,label,pass,Protocol.Version+(scenario=="version"?1:0));
                client.Result+=Answered;return;
            }
            if(client.Status==JoinState.Failed)
            {
                Denial reason=client.Failure;
                if(scenario=="reject"&&reason==Denial.InvalidPassword||scenario=="version"&&reason==Denial.Incompatible||
                   scenario=="duplicate"&&reason==Denial.Duplicate||scenario=="full"&&reason==Denial.Full)
                {Passed("refused "+reason);return;}
                throw new IOException("Session rejected "+reason);
            }
            if(!client.Active)return;
            if(scenario=="coast"){ReviewCoast(now);return;}
            var me=client.Me;
            if(phase==0)
            {
                Check(scenario!="reject"&&scenario!="version"&&scenario!="duplicate"&&scenario!="full","policy");
                Debug.Log(FormattableString.Invariant($"VORNE JOIN id={me.Id} world={client.WorldId:N} tick={client.Tick} manifest={client.Map.Hash} pos={me.Body.Feet.X:F3},{me.Body.Feet.Y:F3},{me.Body.Feet.Z:F3} age={client.Age:F3}"));
                activeAt=now;nextInput=now;
                if(resumed!=0)
                {
                    Check(client.WorldId==expectedWorld&&expectedPlayer==me.Id&&client.Tick>startTick,"bad continuity");
                    Check(V3.Distance(me.Body.Feet,stopped)<.15f,"coordinate continuity");
                    Check(me.Pack.Slots[5].Kind==Item.Bandage&&me.Pack.Slots[1].Empty&&me.Pack.Amount(Item.Bandage)==1,"item continuity");
                    Passed("continuity "+resumed);return;
                }
                if(scenario=="move")
                {
                    expectedWorld=client.WorldId;expectedPlayer=me.Id;
                    origin=me.Body.Feet;
                    var cmd=new Command{Verb=Verb.Transfer,Slot=1,Other=5,Amount=1};
                    cmd.Number=client.Request(cmd);
                    client.Replay(cmd);
                    client.Request(new Command{Verb=Verb.Take,Target=100001});
                }
                phase=1;
            }
            if(now>=nextInput)
            {
                nextInput=Math.Max(nextInput+Protocol.Delta,now-.05);
                client.Move(new InputFrame{Z=scenario=="move"&&now-activeAt<.8?1:0,Yaw=me.Body.Yaw});
            }
            if(now-activeAt<hold || now-activeAt<2.1)return;
            Debug.Log($"VORNE TRAFFIC rttMs={client.Ping} ack={client.Processed} rx={client.BytesReceived} tx={client.BytesSent} remotes={client.Count}");
            Check(client.Processed>20,"acknowledgements");
            if(scenario!="move"){Passed("active");return;}
            Check(duplicate&&distant&&transfer,"command outcomes");
            Check(me.Pack.Slots[5].Kind==Item.Bandage&&me.Pack.Slots[1].Empty&&me.Pack.Amount(Item.Bandage)==1,"transaction");
            stopped=me.Body.Feet;
            Check(V3.Distance(stopped,origin)>.25f,"movement");
            startTick=client.Tick;
            File.WriteAllLines(Checkpoint,new[]{client.WorldId.ToString(),me.Id.ToString(),
                Math.Round(stopped.X*1000).ToString(),Math.Round(stopped.Y*1000).ToString(),Math.Round(stopped.Z*1000).ToString(),startTick.ToString()});
            resumed=1;phase=0;client.Dispose();client=null;retryAt=now+1;
        }
    }
}
#endif
