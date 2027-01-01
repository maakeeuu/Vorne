using System;
using System.IO;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.TLS;
using Unity.Networking.Transport.Utilities;
using Vorne.Domain;

namespace Vorne.Networking
{
    internal enum Message:byte
    {
        Join=1, Header=2, Chunk=3, Ready=4, Welcome=5, Input=6, Command=7, Result=8,
        State=9, Inventory=10, Removed=11, Refused=12, Leave=13, Ping=14, Pong=15,
        Changed=16, Effect=17, Chat=18, Credit=19
    }
    internal sealed class Wire:IDisposable
    {
        public NetworkDriver Driver;
        public readonly NetworkPipeline Reliable;
        readonly byte[] send=new byte[Protocol.MaxFrame], receive=new byte[Protocol.MaxFrame];
        readonly MemoryStream incoming, outgoing;
        readonly BinaryReader reader;
        readonly BinaryWriter writer;
        public long BytesSent,BytesReceived,PacketsSent,PacketsReceived;
        public Wire(byte[] cert,string secret=null)
        {
            var settings=new NetworkSettings(Allocator.Temp);
            try
            {
                settings.WithNetworkConfigParameters(connectTimeoutMS:600,maxConnectAttempts:18,disconnectTimeoutMS:18000,
                    heartbeatTimeoutMS:750,receiveQueueCapacity:512,sendQueueCapacity:512);
                settings.WithFragmentationStageParameters(payloadCapacity:Protocol.MaxFrame);
                string pem=HostIdentity.Pem("CERTIFICATE",cert);
                if(secret!=null)settings.WithSecureServerParameters(pem,secret);
                else settings.WithSecureClientParameters(pem,"vorne.local");
                Driver=NetworkDriver.Create(settings);
            }
            finally {settings.Dispose();}
            Reliable=Driver.CreatePipeline(typeof(FragmentationPipelineStage),typeof(ReliableSequencedPipelineStage));
            incoming=new MemoryStream(receive,0,receive.Length,true,true);
            outgoing=new MemoryStream(send,0,send.Length,true,true);
            reader=new BinaryReader(incoming,Protocol.Utf8);
            writer=new BinaryWriter(outgoing,Protocol.Utf8);
        }
        public BinaryReader Read(DataStreamReader packet,out Message kind)
        {
            int length=packet.Length;
            if(length<1||length>receive.Length)throw new InvalidDataException("Packet length");
            incoming.Position=0;incoming.SetLength(length);
            packet.ReadBytes(new Span<byte>(receive,0,length));
            BytesReceived+=length;PacketsReceived++;
            kind=(Message)reader.ReadByte();
            return reader;
        }
        public BinaryWriter Start(Message kind)
        {
            outgoing.Position=0;outgoing.SetLength(0);
            writer.Write((byte)kind);return writer;
        }
        public bool Send(NetworkConnection target,bool ordered=true)
        {
            int size=(int)outgoing.Position;
            int code=Driver.BeginSend(ordered?Reliable:NetworkPipeline.Null,target,out var data,size);
            if(code!=0)return false;
            data.WriteBytes(new Span<byte>(send,0,size));
            int result=Driver.EndSend(data);
            if(result<0)return false;
            BytesSent+=size;PacketsSent++;
            return true;
        }
        public void Flush()=>Driver.ScheduleFlushSend().Complete();
        public void Update()=>Driver.ScheduleUpdate().Complete();
        public void Dispose()
        {
            if(Driver.IsCreated)Driver.Dispose();
            writer.Dispose();reader.Dispose();
            Array.Clear(send,0,send.Length);Array.Clear(receive,0,receive.Length);
        }
    }
}
