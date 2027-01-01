using System;
using System.Threading;

namespace Vorne.Domain
{
    public sealed partial class WorldMap
    {
        public Point[] Approaches {get; private set;}
        public Point[] Launches {get; private set;}

        // A connected set of deep-water grid centres. The extra half cell keeps
        // four-neighbour steps outside both static obstacles and boat clearance.
        bool PlanRoutes(CancellationToken stop)
        {
            const int step=6;
            int side=Spec.Size/step-1;
            float origin=-.5f*(side-1)*step;
            int length=side*side;
            var flags=new byte[length];
            var queue=new int[length];
            int head=0,tail=0;
            void Reserve(Point p,float radius)
            {
                int left=Math.Max(0,(int)((p.X-radius-origin)/step)),right=Math.Min(side-1,(int)((p.X+radius-origin)/step)+1);
                int low=Math.Max(0,(int)((p.Z-radius-origin)/step)),high=Math.Min(side-1,(int)((p.Z+radius-origin)/step)+1);
                for(int z=low;z<=high;z++)
                for(int x=left;x<=right;x++)
                    if(p.Distance2(origin+x*step,origin+z*step)<=radius*radius) flags[x+z*side]=1;
            }
            void Enqueue(int i)
            {
                if(flags[i]!=0) return;
                flags[i]=2;queue[tail++]=i;
            }
            foreach(var land in Islands) Reserve(land.Center,land.Radius+8);
            foreach(var site in Sites) if(site.Surface>=0) Reserve(site.Center,site.Radius+5);
            Enqueue(0);
            while(head<tail)
            {
                if((head&8191)==0) stop.ThrowIfCancellationRequested();
                int at=queue[head++], col=at%side;
                if(col>0) Enqueue(at-1);
                if(col+1<side) Enqueue(at+1);
                if(at>=side) Enqueue(at-side);
                if(at<length-side) Enqueue(at+side);
            }
            bool Connected(Point center,float from,float to,out Point free)
            {
                for (float distance=from;distance<=to;distance+=step)
                for(int angle=0;angle<32;angle++)
                {
                    var p=center.Offset(angle*.19634954f,distance);
                    int x=(int)Math.Round((p.X-origin)/step), z=(int)Math.Round((p.Z-origin)/step);
                    if(x<0||x>=side||z<0||z>=side||flags[x+z*side]!=2) continue;
                    free=new Point(origin+x*step,origin+z*step);
                    if(Height(free.X,free.Z)<-1) return true;
                }
                free=default;return false;
            }
            Approaches=new Point[Sites.Length];
            Launches=new Point[Starts.Length];
            for(int i=0;i<Sites.Length;i++)
            {
                Site s=Sites[i];
                if(!Connected(s.Center,s.Surface>=0?s.Radius+7:0,s.Radius+25,out Approaches[i])) return false;
                if(s.Surface<0 && (s.Surface < -30 || Height(s.Center.X,s.Center.Z)>s.Surface)) return false;
            }
            for(int i=0;i<Starts.Length;i++)
            {
                Point s=Starts[i];
                if(!Connected(s,12,Math.Max(Spec.Size*.06f,100),out Launches[i])) return false;
            }
            return true;
        }
    }
}
