using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Unity.Networking.Transport;
using Vorne.Domain;

namespace Vorne.Networking
{
    public sealed partial class AuthorityServer:IDisposable
    {
        sealed class Peer
        {
            public NetworkConnection Connection;
            public string Identity, Name;
            public Task<bool> Authentication;
            public bool Sending;
            public Survivor Player;
            public double Connected;
            public int Offset, Ack, Rejects, Messages;
            public int PackVersion=-1;
            public bool Live, Closing;
            public double Expire;
            public long LastStatic=-1;
            public int LastCellX=int.MaxValue,LastCellZ=int.MaxValue;
            public long MessagePeriod;
        }
        readonly List<Peer> clients=new List<Peer>();
        readonly Wire wire;
        readonly SaveStore disk;
        readonly Discovery.Responder discovery;
        readonly byte[] manifest;
        readonly Stopwatch uptime=Stopwatch.StartNew();
        readonly int[] removalBuffer=new int[3500];
        readonly Queue<int> credentialChecks=new Queue<int>();
        public readonly Simulation Sim;
        public readonly string Fingerprint;
        public int Rejected {get;private set;}
        public double LastSaveMs=>disk.LastSaveMs;
        public bool Recovered=>disk.Recovered;
        public double MaxTickMs { get; private set; }
        public long BytesSent=>wire.BytesSent;
        public long BytesReceived=>wire.BytesReceived;
        public long PacketsSent=>wire.PacketsSent;
        public long PacketsReceived=>wire.PacketsReceived;
        public double Age=>uptime.Elapsed.TotalSeconds;
        public int Connections=>clients.Count;
        public long SaveCount {get;private set;}
        public long TickOverruns {get;private set;}
        double accumulator;
        bool disposed;
        long savedRevision;
        long lastSave;

        public AuthorityServer(Rules settings,string directory,string helper)
        {
            settings.Validate();
            disk=new SaveStore(directory);
            try
            {
                Sim=disk.Open(settings);
                var identity=new HostIdentity(directory,helper);
                Fingerprint=identity.Thumbprint;
                manifest=Sim.Map.Encode();
                wire=new Wire(identity.Certificate,identity.Secret);
                if(wire.Driver.Bind(NetworkEndpoint.Parse(settings.Bind,(ushort)settings.Port))!=0 || wire.Driver.Listen()!=0)
                    throw new IOException("Не удалось открыть игровой порт.");
                discovery=new Discovery.Responder(settings,identity.Certificate);
                if(!File.Exists(disk.PathName)||Recovered) SaveNow();
                lastSave=Sim.Tick;
                uptime.Restart();
            }
            catch {wire?.Dispose();discovery?.Dispose();disk.Dispose();throw;}
        }

        public void SaveNow()
        {
            disk.Save(Sim);lastSave=Sim.Tick;savedRevision=Sim.Revision;SaveCount++;
        }
        public void Pump(double elapsed)
        {
            if(disposed)return;
            discovery.Tick(Sim.Online);
            wire.Update();
            double now=Age;
            NetworkConnection link;
            while((link=wire.Driver.Accept()).IsCreated)
            {
                if(clients.Count>=Sim.Rules.MaxPlayers+6){wire.Driver.Disconnect(link);continue;}
                clients.Add(new Peer{Connection=link,Connected=now});
            }
            for(int i=clients.Count-1;i>=0;i--)
            {
                Peer peer=clients[i];
                if(!Read(peer,now))
                {
                    if(peer.Connection.IsCreated)wire.Driver.Disconnect(peer.Connection);
                    Sim.Detach(peer.Player);clients.RemoveAt(i);continue;
                }
                if(peer.Authentication!=null && peer.Authentication.IsCompleted && !peer.Closing)
                {
                    if(peer.Authentication.Status!=TaskStatus.RanToCompletion||!peer.Authentication.Result)
                        Refuse(peer,Denial.InvalidPassword);
                    else BeginMap(peer);
                    peer.Authentication=null;
                }
                if(peer.Sending && !peer.Live && !peer.Closing && peer.Offset<manifest.Length && peer.Offset-peer.Ack<4*4096)
                    SendPart(peer);
            }
            accumulator=Math.Min(.33,accumulator+Math.Max(0,elapsed));
            bool publish=false;
            while(accumulator>=Protocol.Delta)
            {
                accumulator-=Protocol.Delta;
                long start=Stopwatch.GetTimestamp();
                Sim.Advance();
                double cost=(Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency;
                MaxTickMs=Math.Max(MaxTickMs,cost);
                if(cost>1000.0/Protocol.TickRate)TickOverruns++;
                if((Sim.Tick&1)==0)publish=true;
            }
            if(Sim.Tick-lastSave>=Sim.Rules.SaveInterval*Protocol.TickRate||
               (Sim.Revision!=savedRevision&&Sim.Tick-lastSave>=Protocol.TickRate*2)) SaveNow();
            if(publish)
            {
                foreach(var peer in clients)
                {
                    if(!peer.Live||peer.Closing)continue;
                    SendState(peer);
                    if(peer.PackVersion!=peer.Player.Pack.Revision)
                        Inventory(peer);
                    UpdateStatics(peer);
                }
            }
            wire.Flush();
        }
        bool Read(Peer peer,double now)
        {
            if(peer.Closing && now>=peer.Expire || !peer.Live&&now-peer.Connected>35)return false;
            var connection=peer.Connection;
            if(Sim.Tick-peer.MessagePeriod>=Protocol.TickRate){peer.MessagePeriod=Sim.Tick;peer.Messages=0;}
            for(int i=0;i<64;i++)
            {
                var e=wire.Driver.PopEventForConnection(connection,out var packet,out var pipeline);
                if(e==NetworkEvent.Type.Empty)break;
                if(e==NetworkEvent.Type.Disconnect)return false;
                if(e!=NetworkEvent.Type.Data||peer.Closing)continue;
                if(++peer.Messages>130){Refuse(peer,Denial.Rate);break;}
                try
                {
                    var r=wire.Read(packet,out var kind);
                    if(!pipeline.Equals(wire.Reliable)&&kind!=Message.Input) {Refuse(peer,Denial.Invalid);break;}
                    if(kind==Message.Leave){r.End();return false;}
                    if(kind==Message.Join&&peer.Identity==null){Join(peer,r);continue;}
                    if(!peer.Sending){Refuse(peer,Denial.NoAccess);break;}
                    if(kind==Message.Credit&&!peer.Live)
                    {
                        int ack=r.ReadInt32();r.End();
                        if(ack>peer.Offset||ack<=peer.Ack){Refuse(peer,Denial.Invalid);break;}
                        peer.Ack=ack;continue;
                    }
                    if(kind==Message.Ready&&!peer.Live&&peer.Offset==manifest.Length)
                    {
                        string hash=r.Text(64);r.End();
                        if(hash!=Sim.Map.Hash){Refuse(peer,Denial.Incompatible);break;}
                        var status=Sim.Attach(peer.Identity,peer.Name,out var joined);
                        if(status!=Denial.None){Refuse(peer,status);break;}
                        peer.Player=joined;
                        peer.Live=true;
                        var hello=wire.Start(Message.Welcome);
                        hello.Write(peer.Player.Id);hello.Write(Sim.Tick);
                        hello.Write(Sim.Id.ToByteArray());
                        hello.Put(Sim.Rules.Name);
                        hello.Write(Sim.Rules.CraftSpeed);
                        if(!wire.Send(connection))return false;
                        Inventory(peer);
                        UpdateStatics(peer);
                        continue;
                    }
                    if(!peer.Live){Refuse(peer,Denial.NotReady);break;}
                    switch(kind)
                    {
                        case Message.Input:
                            var input=InputFrame.Read(r);r.End();
                            var reason=Sim.Input(peer.Player,input);
                            if(reason!=Denial.None&&reason!=Denial.Stale)Strike(peer);
                            break;
                        case Message.Command:
                            var command=Command.Read(r);r.End();
                            Denial result=Sim.Act(peer.Player,command);
                            if(result!=Denial.None) Rejected++;
                            if(result==Denial.Invalid||result==Denial.Rate)Strike(peer);
                            var w=wire.Start(Message.Result);
                            w.Write(command.Number); w.Write((byte)command.Verb); w.Write((byte)result);w.Write(command.Target);
                            if(!wire.Send(connection))return false;
                            if(result==Denial.None)Inventory(peer);
                            break;
                        case Message.Ping:
                            long t=r.ReadInt64();r.End();
                            wire.Start(Message.Pong).Write(t);wire.Send(connection);
                            break;
                        default:Strike(peer);break;
                    }
                }
                catch(Exception err) when(err is EndOfStreamException||err is InvalidDataException||err is ArgumentException)
                {
                    Refuse(peer,Denial.Invalid);
                }
            }
            return wire.Driver.GetConnectionState(connection)!=NetworkConnection.State.Disconnected;
        }
        void Strike(Peer peer)
        {
            if(++peer.Rejects>=12) Refuse(peer,Denial.Invalid);
        }
        void Refuse(Peer peer,Denial denial)
        {
            Rejected++;
            var w=wire.Start(Message.Refused);w.Write((byte)denial);wire.Send(peer.Connection);
            peer.Closing=true; peer.Expire=Age+1;
        }
        void Join(Peer peer,BinaryReader r)
        {
            int version=r.ReadInt32();string data=r.Text(64);
            string name=r.Text(80);byte[] key=r.ReadBytes(32);
            string password=r.Text(96);r.End();
            if(version!=Protocol.Version || data!=Protocol.Content){Refuse(peer,Denial.Incompatible);return;}
            if(key.Length!=32 || !Protocol.IsLabel(name)){Refuse(peer,Denial.Invalid);return;}
            peer.Identity=Digest.Of(key);peer.Name=name;Array.Clear(key,0,key.Length);
            if(!string.IsNullOrEmpty(Sim.Rules.PasswordVerifier))
            {
                int t=(int)Age;
                while(credentialChecks.Count>0&&t-credentialChecks.Peek()>=10)credentialChecks.Dequeue();
                if(credentialChecks.Count>=12){Refuse(peer,Denial.Busy);return;}
                credentialChecks.Enqueue(t);
                string verifier=Sim.Rules.PasswordVerifier;
                peer.Authentication=Task.Run(()=>Credentials.Verify(password,verifier));
                return;
            }
            BeginMap(peer);
        }
        void BeginMap(Peer peer)
        {
            peer.Sending=true;
            var w=wire.Start(Message.Header);w.Write(manifest.Length);w.Put(Sim.Map.Hash);
            if(!wire.Send(peer.Connection))Refuse(peer,Denial.Busy);
        }
        void SendPart(Peer peer)
        {
            int n=Math.Min(4096,manifest.Length-peer.Offset);
            var w=wire.Start(Message.Chunk);
            w.Write(peer.Offset);w.Write((ushort)n);w.Write(manifest,peer.Offset,n);
            if(wire.Send(peer.Connection))peer.Offset+=n;
        }
        void Inventory(Peer peer)
        {
            var w=wire.Start(Message.Inventory);
            peer.Player.WritePersonal(w);
            if(wire.Send(peer.Connection))peer.PackVersion=peer.Player.Pack.Revision;
            else peer.PackVersion=-1;
        }
        void SendState(Peer peer)
        {
            var p=peer.Player;
            var w=wire.Start(Message.State);
            w.Write(Sim.Tick);w.Write(p.LastInput);p.Body.Write(w);p.WriteVitals(w);
            long countAt=w.BaseStream.Position;w.Write((byte)0);
            byte count=0;
            foreach(var other in Sim.Players)
            {
                if(other==p||!other.Online||other.Dead)continue;
                bool ally=p.Team!=0&&p.Team==other.Team;
                if(!ally&&Vector3.DistanceSquared(other.Body.Feet,p.Body.Feet)>180*180)continue;
                w.Write(other.Id);other.Body.Write(w);
                w.Write((byte)other.Hand.Kind);w.Write((byte)other.Pack.Slots[24].Kind);w.Write((byte)other.Pack.Slots[25].Kind);
                w.Write(ally);count++;
            }
            long end=w.BaseStream.Position;
            w.BaseStream.Position=countAt;w.Write(count);w.BaseStream.Position=end;
            wire.Send(peer.Connection,false);
        }
        void UpdateStatics(Peer peer)
        {
            var pos=peer.Player.Body.Feet;
            int x=WorldMap.CellOf(pos.X),z=WorldMap.CellOf(pos.Z);
            if(peer.LastStatic==Sim.Revision&&peer.LastCellX==x&&peer.LastCellZ==z)return;
            int count=0;
            foreach(var e in Sim.Depleted)
            {
                if(!Sim.Map.FindNode(e.Key,out var n)||Math.Abs(WorldMap.CellOf(n.X)-x)>6||Math.Abs(WorldMap.CellOf(n.Z)-z)>6)continue;
                if(count>=removalBuffer.Length){Refuse(peer,Denial.Capacity);return;}
                removalBuffer[count++]=n.Id;
            }
            var w=wire.Start(Message.Removed);
            w.Write((ushort)count);
            for(int i=0;i<count;i++)w.Write(removalBuffer[i]);
            if(!wire.Send(peer.Connection))return;
            peer.LastStatic=Sim.Revision;peer.LastCellX=x;peer.LastCellZ=z;
        }

        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            try
            {
                foreach(var peer in clients)
                {
                    Sim.Detach(peer.Player);
                    wire.Driver.Disconnect(peer.Connection);
                }
                wire.Flush();SaveNow();
            }
            finally {discovery.Dispose();wire.Dispose();disk.Dispose();}
        }
    }
}
