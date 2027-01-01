using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Numerics;
using Unity.Networking.Transport;
using Vorne.Domain;

namespace Vorne.Networking
{
    public enum JoinState { Connecting, Checking, Map, Waiting, Playing, Failed, Closed }

    public struct Answer
    {
        public uint Number;
        public Verb Verb;
        public Denial Reason;
        public int Target;
    }

    public struct Companion
    {
        public int Id;
        public Motion Last, Body;
        public Item Held, Chest, Head;
        public bool Ally;
        public double Received;
        public Motion Sample(double now)
        {
            float t=Protocol.Clamp((float)(now-Received)*Protocol.TickRate*.5f,0,1);
            Motion m=Body;
            m.Feet=Vector3.Lerp(Last.Feet,Body.Feet,t);
            m.Yaw=Protocol.Angle(Last.Yaw+((Body.Yaw-Last.Yaw+540)%360-180)*t);
            m.Pitch=Last.Pitch+(Body.Pitch-Last.Pitch)*t;
            return m;
        }
    }

    public sealed partial class GameClient:IDisposable
    {
        readonly Wire wire;
        readonly NetworkConnection server;
        readonly Stopwatch elapsed=Stopwatch.StartNew();
        readonly byte[] key;
        string password;
        readonly int version;
        byte[] manifest;
        string check;
        int offset;
        bool firstState,inventory,disposed;
        double lastPing,lastState;
        uint order,serial;
        readonly InputFrame[] pending=new InputFrame[128];
        Companion[] moving=new Companion[Protocol.MaxPlayers];
        Companion[] next=new Companion[Protocol.MaxPlayers];
        public readonly Survivor Me=new Survivor();
        public Motion Prediction {get;private set;}
        public JoinState Status { get; private set; }
        public Denial Failure { get; private set; }
        public Guid WorldId {get;private set;}
        public string Name {get;private set;}
        public float CraftSpeed {get;private set;}
        public WorldMap Map {get;private set;}
        public Obstacles Geometry {get;private set;}
        public int Changed {get;private set;}
        public long Tick { get; private set; }
        public uint Processed {get;private set;}
        public bool Active=>Status==JoinState.Playing && firstState && inventory;
        public int Count {get; private set;}
        public int Ping {get;private set;}
        public long BytesSent=>wire.BytesSent;
        public long BytesReceived=>wire.BytesReceived;
        public double Age=>elapsed.Elapsed.TotalSeconds;
        public float Progress=>Map!=null?1:manifest==null?0:(float)offset/manifest.Length;
        public Companion Nearby(int i)=>moving[i];
        public event Action<Answer> Result;

        public GameClient(Listing target,string pin,string profiles,string nickname,string password,int version=Protocol.Version)
        {
            if(pin!=target.Fingerprint||pin!=Digest.Of(target.Certificate))
                throw new InvalidDataException("Сертификат сервера изменился.");
            if(!Protocol.IsLabel(nickname))throw new ArgumentException("Длина имени от 1 до 20 знаков.");
            if(Protocol.Utf8.GetByteCount(password??"")>96)throw new ArgumentException("Пароль слишком длинный.");
            this.version=version;
            this.password=password;
            Me.Name=nickname;
            key=Credentials.Profile(profiles,pin);
            wire=new Wire(target.Certificate);
            try
            {
                server=wire.Driver.Connect(NetworkEndpoint.Parse(target.Address,(ushort)target.Port));
                if(!server.IsCreated) throw new IOException("Соединение недоступно.");
            }
            catch {wire.Dispose();throw;}
        }
        void Fail(Denial d)
        {
            Failure=d;Status=JoinState.Failed;
            password=null;Array.Clear(key,0,key.Length);
        }
        public void Pump()
        {
            if(disposed||Status==JoinState.Failed)return;
            wire.Update();
            for(int i=0;i<256;i++)
            {
                var e=wire.Driver.PopEventForConnection(server,out var data,out var pipeline);
                if(e==NetworkEvent.Type.Empty)break;
                if(e==NetworkEvent.Type.Disconnect){Fail(Denial.Timeout);return;}
                if(e==NetworkEvent.Type.Connect&&Status==JoinState.Connecting)
                {
                    var w=wire.Start(Message.Join);
                    w.Write(version);w.Put(Protocol.Content);w.Put(Me.Name);
                    w.Write(key);w.Put(password,96);password=null;Array.Clear(key,0,key.Length);
                    Status=JoinState.Checking;
                    if(!wire.Send(server)){Fail(Denial.Busy);return;}
                }
                if(e!=NetworkEvent.Type.Data)continue;
                try
                {
                    var r=wire.Read(data,out var kind);
                    if(kind!=Message.State && kind!=Message.Effect&&!pipeline.Equals(wire.Reliable))
                        throw new InvalidDataException("Order");
                    Parse(kind,r);
                }
                catch(Exception ex) when(ex is IOException||ex is InvalidDataException||ex is ArgumentException||ex is OverflowException)
                {
                    Fail(Denial.Invalid);
                }
                if(Status==JoinState.Failed)return;
            }
            double now=Age;
            if(Status!=JoinState.Playing&&now>40 ||Status==JoinState.Playing&&now-lastState>18)
                Fail(Denial.Timeout);
            if(Active && now-lastPing>2)
            {
                wire.Start(Message.Ping).Write(elapsed.ElapsedMilliseconds);
                wire.Send(server);lastPing=now;
            }
            wire.Flush();
        }
        void Parse(Message kind,BinaryReader r)
        {
            if(kind==Message.Refused){var d=(Denial)r.ReadByte();r.End();Fail(d);return;}
            if(kind==Message.Header&&Status==JoinState.Checking)
            {
                int n=r.Count(WorldMap.ManifestLimit);check=r.Text(64);r.End();
                if(check.Length!=64||n<128)throw new InvalidDataException();
                manifest=new byte[n];Status=JoinState.Map;return;
            }
            if(kind==Message.Chunk && Status==JoinState.Map)
            {
                int start=r.ReadInt32(),n=r.ReadUInt16();
                if(start!=offset||n<=0||n>4096||n>manifest.Length-offset||r.Read(manifest,offset,n)!=n)
                    throw new InvalidDataException();
                r.End();
                offset+=n;
                if(offset<manifest.Length)
                {
                    if(offset%8192==0)
                    {
                        wire.Start(Message.Credit).Write(offset);
                        if(!wire.Send(server))Fail(Denial.Busy);
                    }
                    return;
                }
                Map=WorldMap.Decode(manifest,check);
                Geometry=new Obstacles(Map);
                manifest=null;
                Status=JoinState.Waiting;
                wire.Start(Message.Ready).Put(check);
                if(!wire.Send(server))Fail(Denial.Busy);
                return;
            }
            if(kind==Message.Welcome&&Status==JoinState.Waiting)
            {
                Me.Id=r.ReadInt32();Tick=r.ReadInt64();WorldId=new Guid(r.ReadBytes(16));
                Name=r.Text(120);CraftSpeed=r.ReadSingle();r.End();
                if(!Protocol.IsLabel(Name,36)||Me.Id<=0||Tick<0||WorldId==Guid.Empty||!Protocol.Range(CraftSpeed,.25f,5))
                    throw new InvalidDataException("Welcome");
                Me.Online=true;
                lastState=Age;Status=JoinState.Playing;return;
            }
            // An unordered snapshot can arrive before the welcome packet.
            if(Status!=JoinState.Playing)return;
            switch(kind)
            {
                case Message.State:ReadState(r);break;
                case Message.Inventory:Me.ReadPersonal(r);r.End();inventory=true;break;
                case Message.Removed:
                    int count=r.ReadUInt16();
                    if(count>3500)throw new InvalidDataException();
                    Geometry.Hidden.Clear();
                    for(int i=0;i<count;i++)
                    {
                        int id=r.ReadInt32();
                        if(!Map.FindNode(id,out _))throw new InvalidDataException();
                        Geometry.Hidden.Add(id);
                    }
                    r.End();Changed++;break;
                case Message.Result:
                    var result=new Answer{Number=r.ReadUInt32(),Verb=(Verb)r.ReadByte(),Reason=(Denial)r.ReadByte(),Target=r.ReadInt32()};
                    r.End();Result?.Invoke(result);break;
                case Message.Pong:
                    long sent=r.ReadInt64();r.End();
                    Ping=(int)Math.Min(60000,Math.Max(0,elapsed.ElapsedMilliseconds-sent));break;
                default:throw new InvalidDataException("Unexpected packet");
            }
        }
        static Item ReadItem(BinaryReader r)
        {
            var id=(Item)r.ReadByte();
            if(id!=0&&!Catalog.Valid(id))throw new InvalidDataException("Item");
            return id;
        }
        void ReadState(BinaryReader r)
        {
            long tick=r.ReadInt64();
            if(tick<Tick||firstState&&tick==Tick)return;
            uint ack=r.ReadUInt32();
            if(ack>serial||ack<Processed)throw new InvalidDataException("Input");
            Tick=tick;Processed=ack;
            Me.Body=Motion.Read(r);Me.ReadVitals(r);
            int n=r.ReadByte();
            if(n>=next.Length)throw new InvalidDataException("Peer count");
            double now=Age;
            for(int i=0;i<n;i++)
            {
                var c=new Companion{Id=r.ReadInt32(),Body=Motion.Read(r),Held=ReadItem(r),Chest=ReadItem(r),Head=ReadItem(r),Ally=r.ReadBoolean(),Received=now};
                c.Last=c.Body;
                for(int j=0;j<Count;j++)
                    if(moving[j].Id==c.Id && Vector3.DistanceSquared(moving[j].Body.Feet,c.Body.Feet)<25)
                    {c.Last=moving[j].Sample(now);break;}
                next[i]=c;
            }
            r.End();
            var swap=moving;moving=next;next=swap;Count=n;
            var predicted=Me.Body;
            if(!Me.Dead&&serial-ack<32)
                for(uint i=ack+1;i<=serial;i++)Predict(ref predicted,pending[i%128]);
            Prediction=predicted;
            firstState=true;lastState=now;
        }
        void Predict(ref Motion body,InputFrame input)=>
            Travel.Move(Map,Geometry,ref body,input,1,Me.Pack.Equipped(Item.Fins)?1.45f:1);
        public void Move(InputFrame input)
        {
            if(!Active||Me.Dead)return;
            input.Number=serial+1;
            if(!input.Valid)return;
            input.Write(wire.Start(Message.Input));
            if(!wire.Send(server,false))return;
            serial++;
            pending[serial%128]=input;
            var m=Prediction;Predict(ref m,input);
            Prediction=m;
        }
        public uint Request(Command command)
        {
            if(!Active)return 0;
            command.Number=++order;
            command.Write(wire.Start(Message.Command));
            return wire.Send(server)?order:0;
        }
#if VORNE_QA
        public void Replay(Command command)
        {
            command.Write(wire.Start(Message.Command));
            wire.Send(server);
        }
#endif
        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            password=null;Array.Clear(key,0,key.Length);
            if(server.IsCreated&&wire.Driver.GetConnectionState(server)==NetworkConnection.State.Connected)
            {
                wire.Start(Message.Leave);
                wire.Send(server);wire.Flush();
                wire.Driver.Disconnect(server);wire.Flush();
            }
            wire.Dispose();Status=JoinState.Closed;Me.Online=false;
        }
    }
}
