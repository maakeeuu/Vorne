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
            double a = (double)x-Center.X, b = (double)z-Center.Z;
            double d = Math.Sqrt(a*a+b*b);
            if (d > Radius + 55) return (float)(Radius-d);
            double u=a/Radius,v=b/Radius;
            double large=Coast.Noise(u*2.35,v*2.35,Key);
            double small=Coast.Noise(u*6.6,v*6.6,Key+3);
            double detail=Coast.Noise(a*.081,b*.081,Key+7);
            double radial=.888+.135*large+.066*small+.034*detail;
            return (float)(Radius*Math.Min(.999,radial)-d);
        }

        public float Land(float x,float z,float inland)
        {
            double shore = inland*.175 + .34*Coast.Noise(x*.068,z*.068,Key+8)*Coast.Saturate(inland*.2f);
            double s = Math.Min(1,Math.Max(0,(inland-12.0)/Math.Max(12.0,Radius*.47)));
            double ridges = Coast.Noise(x*.023,z*.023,Key+12) + .34*Coast.Noise(x*.08,z*.08,Key+6)
                         + .12*Coast.Noise(x*.17,z*.17,Key+15);
            double cap = Style == 0 ? 8 : Style == 1 ? 18 : 32;
            return (float)(Math.Min(shore, 4.2) + s*s*(3-2*s)*Math.Min(Radius*.22,cap)*(.64+.52*ridges));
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
        public static float Noise(double x,double z,uint seed)
        {
            int i=(int)Math.Floor(x), j=(int)Math.Floor(z);
            double u=x-i,v=z-j;
            u*=u*(3-2*u); v*=v*(3-2*v);
            return (float)((N(i,j,seed)*(1-u)+N(i+1,j,seed)*u)*(1-v)+(N(i,j+1,seed)*(1-u)+N(i+1,j+1,seed)*u)*v);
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

        // Generated sockets use centimetre coordinates and integer barycentric
        // weights. Mono and CoreCLR may round intermediate float products differently.
        const int StrideCm=Grid*100;
        // Exact numerator in centimetres times StrideCm. Keep the fractional
        // part for slope tests, even when the displayed height rounds to mm.
        int SocketNumerator(int ix,int iz)
        {
            const int stride=StrideCm;
            int left=(int)Math.Floor((double)ix/stride)*Grid, lower=(int)Math.Floor((double)iz/stride)*Grid;
            int u=ix-left*100,v=iz-lower*100;
            int Cm(int x,int z)=>(int)Math.Round(Sample(x,z)*100d);
            int b=Cm(left+Grid,lower), c=Cm(left,lower+Grid);
            int sum=u+v<=stride ? Cm(left,lower)*(stride-u-v)+b*u+c*v :
                Cm(left+Grid,lower+Grid)*(u+v-stride)+b*(stride-v)+c*(stride-u);
            return sum;
        }

        static int Centimetres(float v)=>(int)Math.Round(v*100d);
        public float SocketHeight(Point at)
        {
            int numerator=SocketNumerator(Centimetres(at.X),Centimetres(at.Z));
            return (float)(Math.Round(numerator*10d/StrideCm)/1000d);
        }

        // The central difference spans two metres. Compare squared slopes on
        // the centimetre grid without sqrt or runtime-dependent float products.
        bool SteeperThan(Point at,int percent)
        {
            int x=Centimetres(at.X),z=Centimetres(at.Z);
            long dx=SocketNumerator(x+100,z)-SocketNumerator(x-100,z);
            long dz=SocketNumerator(x,z+100)-SocketNumerator(x,z-100);
            long limit=2L*percent*StrideCm;
            return dx*dx+dz*dz>limit*limit;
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
            return (float)(Math.Round((double)y*100)/100.0);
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
