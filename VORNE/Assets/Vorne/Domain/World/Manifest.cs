using System;
using System.IO;

namespace Vorne.Domain
{
    public sealed partial class WorldMap
    {
        public const int ManifestLimit=1024*1024;
        public static WorldMap Decode(byte[] encoded,string expected)=>Decode(encoded,expected,false);
        internal static WorldMap Decode(byte[] encoded,string expected,bool legacy)
        {
            if(encoded==null || encoded.Length<128 || encoded.Length>ManifestLimit || Digest.Of(encoded)!=expected)
                throw new InvalidDataException("Контрольная сумма карты не совпала.");
            using var stream=new MemoryStream(encoded,false);
            using var r=new BinaryReader(stream);
            var map=new WorldMap { Spec=WorldSpec.Read(r,legacy), Hash=expected };
            Point Position(float margin=0)
            {
                var point=new Point(r.ReadSingle(),r.ReadSingle());
                if(!map.Inside(point.X,point.Z,margin)) throw new InvalidDataException("Позиция вне границ карты.");
                return point;
            }
            map.Islands=new Island[r.Count(25)];
            if(map.Islands.Length!=map.Spec.IslandCount) throw new InvalidDataException("Island count");
            for(int i=0;i<map.Islands.Length;i++)
            {
                var center=Position();
                float radius=r.ReadSingle();
                int style=r.ReadInt32();
                if(style<0||style>2||!Protocol.Range(radius,map.Spec.MinDiameter/2f,map.Spec.MaxDiameter/2f)||
                   !map.Inside(center.X,center.Z,radius)) throw new InvalidDataException("Island size");
                for(int j=0;j<i;j++)
                    if(map.Islands[j].Center.Distance(center.X,center.Z)<map.Islands[j].Radius+radius+map.Spec.Channel-.01f)
                        throw new InvalidDataException("Island overlap");
                map.Islands[i]=new Island(center,radius,style,r.ReadUInt32());
            }
            map.Starts=new Point[r.Count(map.Islands.Length)];
            if(map.Starts.Length<4) throw new InvalidDataException("Missing beaches");
            for(int i=0;i<map.Starts.Length;i++) map.Starts[i]=Position(2);
            map.Launches=new Point[map.Starts.Length];
            for(int i=0;i<map.Launches.Length;i++) map.Launches[i]=Position(1);
            map.Sites=new Site[r.Count(32)];
            if(map.Sites.Length<8) throw new InvalidDataException("Missing sites");
            for(int i=0;i<map.Sites.Length;i++)
            {
                var kind=(SiteKind)r.ReadByte();
                Point at=Position();
                float level=r.ReadSingle(),radius=r.ReadSingle();
                byte turn=r.ReadByte();
                if(kind<SiteKind.Exchange||kind>SiteKind.Archive||turn>3||!Protocol.Range(level,-60,5)
                    ||!Protocol.Range(radius,3,60)||!map.Inside(at.X,at.Z,radius)) throw new InvalidDataException("Site size");
                map.Sites[i]=new Site(kind,at,level,radius,turn);
            }
            map.Approaches=new Point[map.Sites.Length];
            for(int i=0;i<map.Approaches.Length;i++) map.Approaches[i]=Position(1);
            map.Nodes=new Node[r.Count(42000)];
            if(map.Nodes.Length<map.Starts.Length*8) throw new InvalidDataException("Missing supplies");
            int previous=0;
            for(int i=0;i<map.Nodes.Length;i++)
            {
                int id=r.ReadInt32();
                var kind=(Source)r.ReadByte();
                Point at=Position();
                float h=r.ReadSingle();
                if(id<=previous||id>110000||kind<Source.Tree||kind>Source.Tools||!Protocol.Range(h,-60,80))
                    throw new InvalidDataException("Resource data");
                map.Nodes[i]=new Node(id,kind,at,h);
                previous=id;
            }
            r.End();
            foreach(var p in map.Starts)
                if(map.Height(p.X,p.Z)<.3f) throw new InvalidDataException("Недоступный старт.");
            map.WaterRatio=map.ComputeWaterRatio();
            map.IndexNodes();
            if(legacy)map.Hash=map.Fingerprint();
            return map;
        }
    }
}
