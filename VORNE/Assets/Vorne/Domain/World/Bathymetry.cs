using System;
using System.Runtime.CompilerServices;

namespace Vorne.Domain
{
    public readonly struct Island
    {
        public readonly Point Center;
        public readonly float Radius;
        public readonly int Style;
        public readonly uint Key;
        public Island(Point center, float radius, int style, uint key)
        {
            Center=center; Radius=radius; Style=style; Key=key;
        }

        // The entire coast lies inside the reserved disk even at the largest warp.
        public float Inland(float x, float z)
        {
            float a = x-Center.X, b = z-Center.Z;
            float d = (float)Math.Sqrt(a*a + b*b);
            if (d > Radius + 55) return Radius - d;
            float u = a/Radius, v = b/Radius;
            float large = Coast.Noise(u*2.35f,v*2.35f,Key);
            float small = Coast.Noise(u*6.6f,v*6.6f,Key+3);
            float detail = Coast.Noise(a*.081f,b*.081f,Key+7);
            float radial = .888f + .135f*large + .066f*small + .034f*detail;
            return Radius*Math.Min(.999f,radial) - d;
        }

        public float Land(float x,float z,float inland)
        {
            float shore = inland*.175f + .34f*Coast.Noise(x*.068f,z*.068f,Key+8)*Coast.Saturate(inland*.2f);
            float s = Coast.Saturate((inland-12)/Math.Max(12f,Radius*.47f));
            float ridges = Coast.Noise(x*.023f,z*.023f,Key+12) + .34f*Coast.Noise(x*.08f,z*.08f,Key+6)
                         + .12f*Coast.Noise(x*.17f,z*.17f,Key+15);
            float cap = Style == 0 ? 8 : Style == 1 ? 18 : 32;
            return Math.Min(shore, 4.2f) + s*s*(3-2*s)*Math.Min(Radius*.22f,cap)*(.64f+.52f*ridges);
        }
    }

    public static class Coast
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Saturate(float a) => a < 0 ? 0 : a > 1 ? 1 : a;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static float N(int x,int y,uint seed)
        {
            unchecked { return ((SeedStream.Mix((uint)x*974173u ^ (uint)y*21133331u ^ seed) >> 8) * (1f/8388608)) - 1f; }
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Noise(float x,float z,uint seed)
        {
            int i=(int)Math.Floor(x), j=(int)Math.Floor(z);
            float u=x-i,v=z-j;
            u*=u*(3-2*u); v*=v*(3-2*v);
            return (N(i,j,seed)*(1-u)+N(i+1,j,seed)*u)*(1-v)+(N(i,j+1,seed)*(1-u)+N(i+1,j+1,seed)*u)*v;
        }
    }

    public sealed partial class WorldMap
    {
        public const int Grid = 2;
        public const int ChunkSize = 64;
        public WorldSpec Spec {get; private set;}
        public Island[] Islands {get; private set;}
        public Site[] Sites {get; private set;}
        public Point[] Starts {get; private set;}
        public Node[] Nodes {get; private set;}
        public float WaterRatio {get; private set;}
        public string Hash {get; private set;}
        public int Half => Spec.Size/2;
        public bool Inside(float x,float z,float margin=0) => Math.Abs(x)<=Half-margin && Math.Abs(z)<=Half-margin;

        // Both client mesh and simulation use the same diagonal inside each grid quad.
        public float Height(float x,float z)
        {
            int ax=(int)Math.Floor(x/Grid)*Grid, az=(int)Math.Floor(z/Grid)*Grid;
            float u=(x-ax)/Grid, v=(z-az)/Grid;
            float b=Sample(ax+Grid,az), c=Sample(ax,az+Grid);
            if (u+v<=1) return Sample(ax,az)*(1-u-v)+u*b+v*c;
            return Sample(ax+Grid,az+Grid)*(u+v-1)+(1-u)*c+(1-v)*b;
        }

        public float Sample(float x,float z)
        {
            float highest = -10000;
            int owner = -1;
            for(int i=0;i<Islands.Length;i++)
            {
                ref readonly var island=ref Islands[i];
                float r=island.Radius+100;
                if(island.Center.Distance2(x,z)>r*r) continue;
                float inland=island.Inland(x,z);
                if (inland>highest) {highest=inland; owner=i;}
            }
            float y;
            if(highest>0) y=Islands[owner].Land(x,z,highest);
            else
            {
                float deep = Spec.Depth*(.83f+.13f*Coast.Noise(x*.012f,z*.012f,(uint)Spec.Seed+41)+
                                        .04f*Coast.Noise(x*.084f,z*.084f,(uint)Spec.Seed+55));
                float a=Coast.Saturate((-highest-7)/88f);
                y= -Math.Min(deep, -highest*.19f + a*a*(3-2*a)*(deep-14));
                if (Sites!=null)
                {
                    for(int i=0;i<Sites.Length;i++)
                    {
                        ref readonly Site site=ref Sites[i];
                        if(site.Surface>=0 || site.Center.Distance2(x,z)>(site.Radius+9)*(site.Radius+9)) continue;
                        float t=Coast.Saturate((site.Center.Distance(x,z)-site.Radius)/9);
                        y=site.Surface-.15f+(y-site.Surface+.15f)*t*t*(3-2*t);
                    }
                }
            }
            return (float)Math.Round(y*100)*.01f;
        }

        public float Slope(float x,float z)
        {
            float dx=Height(x+1,z)-Height(x-1,z), dz=Height(x,z+1)-Height(x,z-1);
            return (float)Math.Sqrt(dx*dx+dz*dz)*.5f;
        }

        public bool Protected(float x,float z,float padding=0)
        {
            foreach(var s in Starts) if (s.Distance2(x,z)<(14+padding)*(14+padding)) return true;
            foreach(var p in Sites) if (p.Center.Distance2(x,z)<(p.Radius+padding+3)*(p.Radius+padding+3)) return true;
            return false;
        }
        public bool Safe(float x,float z)
        {
            foreach(var p in Sites) if(p.Kind==SiteKind.Exchange && p.Center.Distance2(x,z) <= 23*23) return true;
            return false;
        }
    }
}
