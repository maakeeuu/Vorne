using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Diagnostics;
using Vorne.Domain;

namespace Vorne.Networking
{
    public sealed class Listing
    {
        public string Address, Name, Fingerprint;
        public int Port,Online,Capacity,ProtocolId,Seed,Size,Ping;
        public bool Listed,Locked;
        internal byte[] Certificate;
        public string Endpoint=>Address+":"+Port;
    }

    // Only responds to addressed or explicitly listed LAN requests. A reply
    // can't be larger than its request. Identity is confirmed by DTLS on join.
    public sealed class Discovery:IDisposable
    {
        const uint Marker=0x314e5256;
        const int Padded=1200;
        readonly UdpClient socket;
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly List<Listing> replies=new List<Listing>();
        readonly ulong nonce;
        readonly IPAddress pinned;
        readonly int port;
        readonly bool broadcast;
        long lastSent=-1000;
        public IReadOnlyList<Listing> Replies=>replies;
        public bool Finished=>clock.ElapsedMilliseconds>3000;
        public Discovery(string address,int port,bool lan)
        {
            if(port<1024||port>65534)throw new ArgumentException("Недопустимый порт.");
            if(!IPAddress.TryParse(lan?"255.255.255.255":address,out pinned)||
                pinned.AddressFamily!=AddressFamily.InterNetwork || (!lan && (pinned.Equals(IPAddress.Any)||pinned.Equals(IPAddress.Broadcast))))
                throw new ArgumentException("Введите IPv4 хоста.");
            this.port=port;broadcast=lan;
            socket=new UdpClient(new IPEndPoint(IPAddress.Any,0));
            socket.EnableBroadcast=lan;
            nonce=BitConverter.ToUInt64(Credentials.RandomBytes(8),0);
            try { Send(); } catch { socket.Dispose(); throw; }
        }
        void Send()
        {
            byte[] query=new byte[Padded];
            using var w=new BinaryWriter(new MemoryStream(query));
            w.Write(Marker);w.Write(nonce);w.Write(broadcast);w.Flush();
            socket.Send(query,query.Length,new IPEndPoint(pinned,port+1));
            if(broadcast)socket.Send(query,query.Length,new IPEndPoint(IPAddress.Loopback,port+1));
            lastSent=clock.ElapsedMilliseconds;
        }
        public void Poll()
        {
            if(Finished)return;
            try
            {
                if(clock.ElapsedMilliseconds-lastSent>=850 && (broadcast||replies.Count==0)) Send();
                for(int i=0;i<24&&socket.Available>0;i++)
                {
                    IPEndPoint from=null;
                    var bytes=socket.Receive(ref from);
                    if(bytes.Length>Padded||bytes.Length<40||from.Port!=port+1||(!broadcast&&!pinned.Equals(from.Address)))continue;
                    try
                    {
                        using var r=new BinaryReader(new MemoryStream(bytes,false),Protocol.Utf8);
                        if(r.ReadUInt32()!=Marker||r.ReadUInt64()!=nonce)continue;
                        var s=new Listing {Address=from.Address.ToString(), Port=port,ProtocolId=r.ReadInt32(), Name=r.Text(120),
                            Online=r.ReadByte(),Capacity=r.ReadByte(),Locked=r.ReadBoolean(),Listed=r.ReadBoolean(),
                            Size=r.ReadInt32(),Seed=r.ReadInt32(),Ping=(int)(clock.ElapsedMilliseconds-lastSent)};
                        int n=r.ReadUInt16();
                        if(!Protocol.IsLabel(s.Name,36)||n<256||n>1000||s.Online>s.Capacity||s.Capacity>Protocol.MaxPlayers||
                           s.Size<1000||s.Size>3000||s.Listed==false&&broadcast)continue;
                        s.Certificate=r.ReadBytes(n);
                        r.End();
                        if(s.Certificate.Length!=n)continue;
                        s.Fingerprint=Digest.Of(s.Certificate);
                        if(replies.Count<64&&!replies.Exists(x=>x.Fingerprint==s.Fingerprint))replies.Add(s);
                    }
                    catch(Exception e) when (e is IOException||e is InvalidDataException||e is ArgumentException){}
                }
            }
            catch(SocketException e) when(e.SocketErrorCode==SocketError.ConnectionReset||e.SocketErrorCode==SocketError.WouldBlock){}
        }
        public void Dispose()=>socket.Dispose();

        internal sealed class Responder:IDisposable
        {
            readonly UdpClient server;
            readonly Stopwatch limit=Stopwatch.StartNew();
            readonly Rules rules;
            readonly byte[] certificate;
            int sent;
            public Responder(Rules rules,byte[] cert)
            {
                this.rules=rules;certificate=cert;
                server=new UdpClient(new IPEndPoint(IPAddress.Parse(rules.Bind),rules.Port+1));
            }
            public void Tick(int online)
            {
                if(limit.ElapsedMilliseconds>1000){sent=0;limit.Restart();}
                try
                {
                    for(int i=0;i<12 && server.Available>0;i++)
                    {
                        IPEndPoint from=null;
                        byte[] query=server.Receive(ref from);
                        if(query.Length!=Padded||sent>=48||from.Port<1024||BitConverter.ToUInt32(query,0)!=Marker||
                            query[12]!=0&&!rules.Listed)continue;
                        using var stream=new MemoryStream(Padded);
                        using var w=new BinaryWriter(stream,Protocol.Utf8);
                        w.Write(Marker);w.Write(BitConverter.ToUInt64(query,4));w.Write(Protocol.Version);w.Put(rules.Name,120);
                        w.Write((byte)online);w.Write((byte)rules.MaxPlayers);w.Write(!string.IsNullOrEmpty(rules.PasswordVerifier));
                        w.Write(rules.Listed);w.Write(rules.World.Size);w.Write(rules.World.Seed);
                        w.Write((ushort)certificate.Length);w.Write(certificate);w.Flush();
                        if(stream.Length<=Padded){server.Send(stream.GetBuffer(),(int)stream.Length,from);sent++;}
                    }
                }
                catch(SocketException) { /* A closed discovery endpoint doesn't stop an active game. */ }
            }
            public void Dispose()=>server.Dispose();
        }
    }
}
