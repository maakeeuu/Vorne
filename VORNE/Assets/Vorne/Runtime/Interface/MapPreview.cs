#if !UNITY_SERVER
using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Vorne.Domain;

namespace Vorne.Runtime
{
    internal sealed class MapPreview
    {
        public const int Pixels=448;
        public readonly Color32[] Data;
        public readonly float Water;
        public readonly int Sites;
        public readonly string Hash;
        public readonly WorldSpec Spec;
        public MapPreview(WorldMap map,CancellationToken cancel)
        {
            Hash=map.Hash;Water=map.WaterRatio;Sites=map.Sites.Length;Spec=map.Spec;
            const int n=Pixels;
            Data=new Color32[n*n];
            var prior=new float[n];
            float unit=(float)Spec.Size/n;
            for(int j=0;j<n;j++)
            {
                cancel.ThrowIfCancellationRequested();
                float last=0,z=(j+.5f)*unit-map.Half;
                for(int i=0;i<n;i++)
                {
                    float x=(i+.5f)*unit-map.Half;
                    float h=map.Sample(x,z);
                    float height=h/Spec.Depth;
                    Color c;
                    if(h<0)
                    {
                        float depth=-height;
                        c=Color.Lerp(new Color(.29f,.575f,.601f),new Color(.074f,.203f,.253f),(float)Math.Sqrt(depth));
                        if(i>0&&j>0&&((int)(h/10)!=(int)(last/10)||(int)(h/10)!=(int)(prior[i]/10)))
                            c=Color.Lerp(c,new Color(.607f,.798f,.777f),.18f);
                    }
                    else
                    {
                        c=Color.Lerp(new Color(.884f,.832f,.68f),new Color(.436f,.564f,.347f),h*.398f);
                        c=Color.Lerp(c,new Color(.28f,.359f,.282f),h/18);
                        if(i>0&&j>0)c*=Math.Max(.64f,Math.Min(1.34f,1+(h-last+h-prior[i])*.274f/unit));
                        if(last<0||prior[i]<0)c=new Color(.97f,.92f,.794f);
                    }
                    if(i%56==0||j%56==0)c=Color.Lerp(c,Color.white,.091f);
                    c.a=1;Data[j*n+i]=c;last=h;prior[i]=h;
                }
            }
            foreach(var site in map.Sites)
            {
                int x=(int)((site.Center.X+map.Half)/unit),y=(int)((site.Center.Z+map.Half)/unit);
                int r=site.Radius>16?6:4;
                for(int dy=-r;dy<=r;dy++)for(int dx=-r;dx<=r;dx++)
                {
                    if(x+dx<0||x+dx>=n||y+dy<0||y+dy>=n)continue;
                    int d=Math.Abs(dx)+Math.Abs(dy);
                    if(d>r)continue;
                    Data[(y+dy)*n+x+dx]=d==r?new Color32(24,38,38,255):
                        site.Surface<0?new Color32(145,220,221,255):
                        site.Kind==SiteKind.Exchange?new Color32(243,182,108,255):new Color32(240,239,213,255);
                }
            }
        }
        public static Task<MapPreview> Bake(WorldSpec spec,CancellationToken stop)=>Task.Run(()=>
            new MapPreview(WorldMap.Create(spec,stop),stop),stop);
    }
}
#endif
