using System;
using System.Collections.Generic;
using System.Numerics;

namespace Vorne.Domain
{
    // Static geometry is indexed once. Keep construction and current harvest state separate.
    public sealed class Obstacles:IObstacleMap
    {
        readonly Dictionary<(int,int),List<Block>> cells=new Dictionary<(int,int),List<Block>>();
        readonly Dictionary<int,List<Block>> built=new Dictionary<int,List<Block>>();
        readonly WorldMap map;
        public readonly HashSet<int> Hidden=new HashSet<int>();

        public Obstacles(WorldMap map)
        {
            this.map=map;
            foreach(var site in map.Sites)
                foreach(var local in SiteKit.Template(site.Kind)) Add(local.In(site));
            foreach(var n in map.Nodes)
            {
                if(n.Kind>Source.Sulfur) continue;
                float r=n.Kind==Source.Tree?.24f:.61f,h=n.Kind==Source.Tree?4:1.04f;
                Add(new Block(Part.Timber,new Vector3(n.X,n.Y+h*.5f,n.Z),new Vector3(r*2,h,r*2),-n.Id));
            }
        }

        public void Add(Block b)
        {
            if(b.Owner>0)
            {
                if(!built.TryGetValue(b.Owner,out var items)) built.Add(b.Owner,items=new List<Block>(4));
                items.Add(b);
            }
            Vector3 min=b.Min,max=b.Max;
            for(int i=WorldMap.CellOf(min.X-1.6f);i<=WorldMap.CellOf(max.X+1.6f);i++)
            for(int j=WorldMap.CellOf(min.Z-1.6f);j<=WorldMap.CellOf(max.Z+1.6f);j++)
            {
                if(!cells.TryGetValue((i,j),out var list)) cells.Add((i,j),list=new List<Block>());
                list.Add(b);
            }
        }

        public void Remove(int owner)
        {
            if(owner<=0||!built.TryGetValue(owner,out var blocks)) return;
            foreach(var b in blocks)
            {
                Vector3 min=b.Min,max=b.Max;
                for(int i=WorldMap.CellOf(min.X-1.6f);i<=WorldMap.CellOf(max.X+1.6f);i++)
                for(int j=WorldMap.CellOf(min.Z-1.6f);j<=WorldMap.CellOf(max.Z+1.6f);j++)
                    if(cells.TryGetValue((i,j),out var list)) list.Remove(b);
            }
            built.Remove(owner);
        }
        bool Absent(Block b)=>b.Owner<0&&Hidden.Contains(-b.Owner);

        public bool Clip(float x,float z,float bottom,float top,float radius,out float floor,out float ceiling)
        {
            floor=-1000;ceiling=1000;
            if(!cells.TryGetValue((WorldMap.CellOf(x),WorldMap.CellOf(z)),out var list))return false;
            bool blocked=false;
            foreach(var b in list)
            {
                if(b.Part==Part.Ladder||Absent(b)) continue;
                Vector3 min=b.Min,max=b.Max;
                float dx=Math.Max(0,Math.Max(min.X-x,x-max.X)),dz=Math.Max(0,Math.Max(min.Z-z,z-max.Z));
                if(dx*dx+dz*dz>=radius*radius) continue;
                if(max.Y<=bottom+.001f) floor=Math.Max(max.Y,floor);
                else if(min.Y>=top-.001f) ceiling=Math.Min(min.Y,ceiling);
                else blocked=true;
            }
            return blocked;
        }

        public bool Overlaps(Block probe,int except=0)
        {
            Vector3 min=probe.Min,max=probe.Max;
            for(int i=WorldMap.CellOf(min.X);i<=WorldMap.CellOf(max.X);i++)
            for(int j=WorldMap.CellOf(min.Z);j<=WorldMap.CellOf(max.Z);j++)
            {
                if(!cells.TryGetValue((i,j),out var list)) continue;
                foreach(var b in list)
                    if((except==0||b.Owner!=except)&&!Absent(b)&&probe.Overlaps(b)) return true;
            }
            return false;
        }
        public bool Ladder(Vector3 feet,out float rim)
        {
            rim=0;
            if(!cells.TryGetValue((WorldMap.CellOf(feet.X),WorldMap.CellOf(feet.Z)),out var list))return false;
            foreach(var b in list)
            {
                if(b.Part!=Part.Ladder) continue;
                Vector3 m=b.Min,M=b.Max;
                if(feet.X>=m.X-.15f&&feet.X<=M.X+.15f&&feet.Z>=m.Z-.15f&&feet.Z<=M.Z+.15f&&
                   feet.Y>=m.Y-1f&&feet.Y<=M.Y+.04f) {rim=M.Y;return true;}
            }
            return false;
        }

        public float Ray(Vector3 p,Vector3 dir,float max,out int owner,int ignore=0)
        {
            owner=0;
            var end=p+dir*max;
            int x0=WorldMap.CellOf(Math.Min(p.X,end.X)),x1=WorldMap.CellOf(Math.Max(p.X,end.X));
            int z0=WorldMap.CellOf(Math.Min(p.Z,end.Z)),z1=WorldMap.CellOf(Math.Max(p.Z,end.Z));
            for(int x=x0;x<=x1;x++)
            for(int z=z0;z<=z1;z++)
            {
                if(!cells.TryGetValue((x,z),out var list)) continue;
                foreach(var b in list)
                {
                    if(b.Part==Part.Ladder||(ignore!=0&&b.Owner==ignore)||Absent(b)) continue;
                    float t=b.Intersect(p,dir,max);
                    if(t<max) {owner=b.Owner;max=t;}
                }
            }
            for(float d=.2f;d<max;d+=.65f)
            {
                var a=p+dir*d;
                if(a.Y<map.Height(a.X,a.Z)-.03f) {owner=0;return d;}
            }
            return max;
        }

        public bool Visible(Vector3 from,Vector3 to,int ignore=0)
        {
            Vector3 delta=to-from;float dist=delta.Length();
            return dist<.1f || Ray(from,delta/dist,dist,out _,ignore)>=dist-.075f;
        }
    }
}
