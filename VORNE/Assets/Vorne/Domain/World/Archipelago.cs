using System;
using System.IO;
using System.Collections.Generic;
using System.Threading;

namespace Vorne.Domain
{
    public sealed partial class WorldMap
    {
        public static WorldMap Create(WorldSpec spec, CancellationToken stop=default)
        {
            spec.Validate();
            var map=new WorldMap { Spec=spec };
            for(int attempt=0;attempt<28;attempt++)
            {
                stop.ThrowIfCancellationRequested();
                map.Sites=null;
                if(!map.PlaceIslands(attempt,stop) || !map.PlaceDistricts(attempt,stop)) continue;
                if(!map.PlaceStarts() || !map.PlanRoutes(stop) || !map.PlaceResources(stop)) continue;
                map.Hash=map.Fingerprint();
                return map;
            }
            throw new ArgumentException("Карта не прошла проверку причалов, берегов и проливов. Снизьте плотность, увеличьте долю воды или смените seed.");
        }

        bool PlaceIslands(int attempt,CancellationToken stop)
        {
            var rng=new SeedStream(Spec.Seed,"islands",attempt);
            int count=Spec.IslandCount;
            double[] sizes=new double[count];
            double sum=0;
            for(int i=0;i<count;i++)
            {
                double weight = 1.36 - .8*i/(count-1)+rng.Range(-.075f,.075f);
                sizes[i]=weight;
                sum+=weight*weight;
            }
            double unit=Math.Sqrt((1-Spec.WaterPercent*.01)*Spec.Size*Spec.Size/(.79*Math.PI*sum));
            Islands = new Island[count];
            for(int i=0;i<count;i++)
            {
                stop.ThrowIfCancellationRequested();
                float r=(float)Math.Round(sizes[i]*unit,1);
                r=Math.Max(Spec.MinDiameter*.5f,Math.Min(Spec.MaxDiameter*.5f,r));
                int style=i<count/3 ? 2 : i<count*2/3 ? 1 : 0;
                float lim=Half-r-16;
                bool placed=false;
                for(int trial=0;trial<800;trial++)
                {
                    Point p;
                    if(i==0 && trial==0)
                        p=new Point(rng.Range(-.19f,.19f)*r,-r-120);
                    else
                        p=new Point(rng.Range(-lim,lim),rng.Range(-lim,lim));
                    p=p.Rounded();
                    if(!Inside(p.X,p.Z,r+15) || p.Distance2(0,0)<(r+116)*(r+116)) continue;
                    bool clear=true;
                    for(int j=0;j<i;j++)
                    {
                        float required=r+Islands[j].Radius+Spec.Channel;
                        if(Islands[j].Center.Distance2(p.X,p.Z)<required*required) {clear=false;break;}
                    }
                    if(!clear) continue;
                    Islands[i]=new Island(p,r,style,rng.Next()); placed=true; break;
                }
                if (!placed) return false;
            }
            WaterRatio=ComputeWaterRatio();
            return Math.Abs(WaterRatio-Spec.WaterPercent*.01f)<.032f;
        }

        float ComputeWaterRatio()
        {
            // Count dry samples on a local lattice. Disks do not overlap.
            float dry=0;
            foreach(var island in Islands)
            {
                float step=Math.Max(3,island.Radius/18);
                for(float dx=-island.Radius;dx<island.Radius;dx+=step)
                for(float dz=-island.Radius;dz<island.Radius;dz+=step)
                    if(island.Inland(island.Center.X+dx,island.Center.Z+dz)>0) dry+=step*step;
            }
            return 1-dry/(Spec.Size*Spec.Size);
        }

        bool PlaceDistricts(int attempt,CancellationToken stop)
        {
            var sites=new List<Site>();
            var rng=new SeedStream(Spec.Seed,"districts",attempt);
            float offset = rng.Range(-6,6);
            sites.Add(new Site(SiteKind.Freighter,new Point(-56+offset,8),1.7f,44));
            sites.Add(new Site(SiteKind.Observatory,new Point(9+offset,22),1.2f,19));
            sites.Add(new Site(SiteKind.Exchange,new Point(70,-24),1.1f,19));
            sites.Add(new Site(SiteKind.PumpStation,new Point(58,72),1.4f,17,1));
            sites.Add(new Site(SiteKind.Clinic,new Point(48+offset,27),1.1f,14,1));
            sites.Add(new Site(SiteKind.Depot,new Point(-6,78),1.3f,17));
            sites.Add(new Site(SiteKind.DiveBell,new Point(-13,-64),-7,12));
            sites.Add(new Site(SiteKind.Archive,new Point(12,-21),-Math.Min(24,Spec.Depth*.55f),13,2));
            bool TryAnchor(int radius,out Point anchor)
            {
                for(int k=0;k<700;k++)
                {
                    if((k&63)==0) stop.ThrowIfCancellationRequested();
                    float limit=Half-radius-24;
                    var at=new Point(rng.Range(-limit,limit),rng.Range(-limit,limit)).Rounded();
                    bool ok=true;
                    foreach(var island in Islands)
                        if(island.Center.Distance(at.X,at.Z)<island.Radius+radius+14){ok=false;break;}
                    if(!ok) continue;
                    foreach(var site in sites)
                        if(site.Center.Distance(at.X,at.Z)<site.Radius+radius+25){ok=false;break;}
                    if(!ok) continue;
                    anchor=at;return true;
                }
                anchor=default;return false;
            }
            for(int i=1;i<Spec.Districts;i++)
            {
                if(!TryAnchor(60,out var p)) return false;
                sites.Add(new Site(SiteKind.Workshop,p.Shift(-25,0),1.3f,14,3));
                sites.Add(new Site(SiteKind.PumpStation,p.Shift(17,12),1.4f,17,2));
                sites.Add(new Site(SiteKind.Beacon,p.Shift(5,-30),1.2f,8));
            }
            var options=new [] {SiteKind.Jetty,SiteKind.Beacon,SiteKind.Skiff,SiteKind.Workshop,SiteKind.Buoy};
            for(int i=0;i<Spec.MinorSites;i++)
            {
                int radius=(i%5==3) ? 14 : 9;
                if(!TryAnchor(radius,out var p)) return false;
                sites.Add(new Site(options[i%5],p,1.05f,radius,rng.Index(4)));
            }
            for(int i=0;i<sites.Count;i++)
            for(int j=i+1;j<sites.Count;j++)
                if(sites[i].Center.Distance(sites[j].Center.X,sites[j].Center.Z)<sites[i].Radius+sites[j].Radius+3) return false;
            Sites=sites.ToArray();
            return true;
        }

        bool PlaceStarts()
        {
            var starts=new List<Point>(Islands.Length);
            for (int i=0;i<Islands.Length;i++)
            {
                var island=Islands[i];
                float front=(float)Math.Atan2(-island.Center.X,-island.Center.Z);
                for(int j=0;j<36;j++)
                {
                    float angle=front+(j%2==0?1:-1)*.067f*((j+1)/2);
                    bool found=false;
                    Point at=default;
                    for(float a=island.Radius;a>8;a-=1.5f)
                    {
                        at=island.Center.Offset(angle,a).Rounded();
                        float h=Height(at.X,at.Z);
                        if(h<1.1f) continue;
                        if(h>2.3f || Slope(at.X,at.Z)>.32f) break;
                        var exit=at.Offset(angle,17);
                        if(Height(exit.X,exit.Z)>-.6f) break;
                        found=true;break;
                    }
                    if(found) {starts.Add(at);break;}
                }
            }
            Starts=starts.ToArray();
            return Starts.Length>=4;
        }

        bool PlaceResources(CancellationToken stop)
        {
            var points=new List<Node>();
            var cells=new Dictionary<(int,int),List<Point>>();
            static bool TooClose(Point a,Point b,int cm)
            {
                long x=(long)Math.Round(a.X*100d)-(long)Math.Round(b.X*100d);
                long z=(long)Math.Round(a.Z*100d)-(long)Math.Round(b.Z*100d);
                return x*x+z*z<cm*cm;
            }
            bool TryAdd(Point pt,Source kind, float clearance, int id)
            {
                pt=pt.Rounded();
                float h=SocketHeight(pt);
                if(h<.52f || Slope(pt.X,pt.Z)>.56f) return false;
                foreach(var start in Starts)
                    if(TooClose(start,pt,380)) return false;
                int cm=(int)Math.Round(clearance*100d);
                int x=(int)Math.Floor(pt.X/6),z=(int)Math.Floor(pt.Z/6);
                for(int u=x-1;u<=x+1;u++)for(int v=z-1;v<=z+1;v++)
                    if(cells.TryGetValue((u,v),out var local))
                        foreach (var q in local)
                            if(TooClose(q,pt,cm)) return false;
                if(!cells.TryGetValue((x,z),out var group)) cells.Add((x,z),group=new List<Point>(3));
                group.Add(pt);
                points.Add(new Node(id,kind,pt,h));return true;
            }
            Source[] starter = {Source.Tree,Source.Stone,Source.Fruit,Source.Spring,Source.Tree,Source.Stone,Source.Iron,Source.Sulfur};
            for(int i=0;i<Starts.Length;i++)
            {
                var start=Starts[i];
                var rng=new SeedStream(Spec.Seed,"beach",i);
                for(int j=0;j<starter.Length;j++)
                {
                    bool ok=false;
                    for(int k=0;k<180;k++)
                    {
                        Point at=start.Offset(rng.Unit()*6.283185f,rng.Range(4.5f, j<2 ? 8f:18f));
                        if(TryAdd(at,starter[j],2.65f,1+i*100+j)) {ok=true;break;}
                    }
                    if(!ok) return false;
                }
            }
            for(int i=0;i<Islands.Length;i++)
            {
                stop.ThrowIfCancellationRequested();
                Island land=Islands[i];
                var rng=new SeedStream(Spec.Seed,"resources",i);
                int candidates=(int)Math.Min(1600,land.Radius*land.Radius*.012*Spec.Vegetation/100);
                for(int j=0;j<candidates;j++)
                {
                    var p=land.Center.Offset(rng.Range(0,6.283185f),land.Radius*(float)Math.Sqrt(rng.Unit()));
                    float wet=Coast.Noise(p.X*.025f,p.Z*.025f,land.Key+74);
                    int n=rng.Index(100);
                    var k=n<48+wet*21 ? Source.Tree:n<68 ? Source.Stone:n<80 ? Source.Iron:n<88 ? Source.Sulfur:Source.Fruit;
                    if(k==Source.Tree && land.Inland(p.X,p.Z)<10) continue;
                    TryAdd(p,k,3.8f,10000+i*2000+j);
                }
            }

            // Salt-tolerant groups around sheltered valleys. Maintain the same
            // collision and harvesting rules as a lone tree. No visual-only cover.
            int grove=60000;
            for(int i=0;i<Islands.Length;i++)
            {
                var land=Islands[i];
                var rng=new SeedStream(Spec.Seed,"grove",i);
                int attempts=(int)Math.Round((double)land.Radius*land.Radius*.077*Spec.Vegetation/100);
                for(int trial=0;trial<attempts&&grove<100000&&points.Count<41000;trial++)
                {
                    if((trial&1023)==0)stop.ThrowIfCancellationRequested();
                    var p=land.Center.Offset(rng.Unit()*6.283185f,land.Radius*(float)Math.Sqrt(rng.Unit())).Rounded();
                    float cover=Coast.Noise(p.X*.027,p.Z*.027,land.Key+74)+.42f*Coast.Noise(p.X*.1,p.Z*.1,land.Key+12);
                    if(cover<-.24f||land.Inland(p.X,p.Z)<6f)continue;
                    if(TryAdd(p,Source.Tree,4.32f,grove))grove++;
                }
            }

            for(int i=0;i<Sites.Length;i++)
            {
                var site=Sites[i];
                void Add(int slot,Source kind,float dx,float dz,float h=0) =>
                    points.Add(new Node(100000+i*32+slot,kind,site.Local(dx,dz),site.Surface+h));
                switch(site.Kind)
                {
                    case SiteKind.Exchange: Add(1,Source.Trader,0,1);break;
                    case SiteKind.Freighter: Add(1,Source.Marine,2,-3);Add(2,Source.Tools,-3,13);break;
                    case SiteKind.Observatory: Add(1,Source.Supplies,4,0);Add(2,Source.Technology,-3,4,4);Add(3,Source.Signal,0,0,8);break;
                    case SiteKind.Depot: Add(1,Source.Tools,-2,1);break;
                    case SiteKind.PumpStation: Add(1,Source.Technology,2,2);break;
                    case SiteKind.Clinic: Add(1,Source.Medical,2,-2);break;
                    case SiteKind.DiveBell: Add(1,Source.DeepCache,-2,2);break;
                    case SiteKind.Archive: Add(1,Source.DeepCache,2,3);break;
                    case SiteKind.Workshop: Add(1,Source.Tools,-2,0);break;
                    case SiteKind.Skiff: Add(1,Source.Marine,0,1);break;
                    default:Add(1,Source.Supplies,0,0);break;
                }
            }
            Nodes=points.ToArray();
            IndexNodes();
            return true;
        }

        public const int Cell = 32;
        readonly Dictionary<(int,int),List<Node>> grid=new Dictionary<(int,int),List<Node>>();
        readonly Dictionary<int,Node> byId = new Dictionary<int,Node>();
        public static int CellOf(float x) => (int)Math.Floor(x/Cell);
        void IndexNodes()
        {
            foreach(var n in Nodes)
            {
                byId.Add(n.Id,n);
                var tile=(CellOf(n.X),CellOf(n.Z));
                if(!grid.TryGetValue(tile,out var group)) grid.Add(tile,group=new List<Node>());
                group.Add(n);
            }
        }
        public bool FindNode(int id,out Node node) => byId.TryGetValue(id,out node);
        public IReadOnlyList<Node> InCell(int x,int z) => grid.TryGetValue((x,z),out var list) ? (IReadOnlyList<Node>)list : Array.Empty<Node>();

        public void WriteManifest(BinaryWriter w)
        {
            Spec.Write(w);
            w.Write(Islands.Length);
            foreach(var land in Islands)
            {land.Center.Write(w); w.Write(land.Radius); w.Write(land.Style); w.Write(land.Key);}
            w.Write(Starts.Length);foreach(var s in Starts) s.Write(w);
            foreach(var launch in Launches) launch.Write(w);
            w.Write(Sites.Length);
            foreach(var p in Sites)
            {w.Write((byte)p.Kind); p.Center.Write(w); w.Write(p.Surface);w.Write(p.Radius);w.Write((byte)p.Turn);}
            foreach(var approach in Approaches) approach.Write(w);
            w.Write(Nodes.Length);
            foreach(var n in Nodes) {w.Write(n.Id); w.Write((byte)n.Kind); n.At.Write(w); w.Write(n.Y);}
        }
        public byte[] Encode()
        {
            using var stream=new MemoryStream();
            using var w=new BinaryWriter(stream);
            WriteManifest(w);w.Flush();
            return stream.ToArray();
        }
        string Fingerprint()=>Digest.Of(Encode());
    }
}
