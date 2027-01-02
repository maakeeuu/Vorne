using System;
using System.IO;
using System.Numerics;
using Vorne.Domain;

internal static partial class Checks
{
    static void Kit(string folder)
    {
        var steep=WorldSpec.Default(-1351457848,1900);
        steep.Depth=34;steep.Vegetation=91;steep.WaterPercent=76;
        steep.Channel=30;steep.MinorSites=8;steep.Districts=2;
        Require(WorldMap.Create(steep).Hash=="A0033428FA34AB3CF49786BA8DCFB4F5E4426E578463A8E37BD3811F91A968B4",
            "W02-R gradient threshold regression");
        using(var parts=new StreamWriter(Path.Combine(folder,"kit.csv")))
        {
            parts.WriteLine("site,part,x,y,z,width,height,depth");
            foreach(SiteKind k in Enum.GetValues(typeof(SiteKind)))
                foreach(var part in SiteKit.Template(k))
                {
                    var p=part.Center;var s=part.Size;
                    Require(s.X>0 && s.Y>0 && s.Z>0,"invalid extent");
                    parts.WriteLine($"{k},{part.Part},{p.X},{p.Y},{p.Z},{s.X},{s.Y},{s.Z}");
                }
        }
        var world=WorldMap.Create(WorldSpec.Default(731));
        var geo=new Obstacles(world);
        foreach(var n in world.Nodes)
            if(n.Kind>Source.Spring)
                Require(!geo.Clip(n.X,n.Z,n.Y+.1f,n.Y+1.4f,.22f,out _,out _),"loot obstructed "+n.Id);
        foreach(var site in world.Sites)
        {
            int ladders=0;
            foreach(var b in SiteKit.Template(site.Kind))
            {
                if(b.Part!=Part.Ladder) continue;
                var entry=b.In(site);
                var axis=entry.Size.X>entry.Size.Z
                    ? Vector3.UnitZ*Math.Sign(entry.Center.Z-site.Center.Z)
                    : Vector3.UnitX*Math.Sign(entry.Center.X-site.Center.X);
                var m=new Motion{Feet=new Vector3(entry.Center.X,-1.37f,entry.Center.Z)+axis*2,Mode=Posture.Swim};
                var input=new InputFrame{Z=1,Yaw=Protocol.Face(Vector3.Zero,-axis)};
                bool climbing=false,ashore=false;
                for(int tick=0;tick<150&&!ashore;tick++)
                {
                    Travel.Move(world,geo,ref m,input);
                    climbing|=m.Is(Posture.Climbing);
                    ashore=climbing&&m.Is(Posture.Ground)&&Math.Abs(m.Feet.Y-site.Surface)<.06f&&
                        Vector3.Dot(m.Feet-entry.Center,axis)<-.45f;
                }
                Require(ashore,"unusable landing "+site.Kind+" "+entry.Center+" "+m.Feet);
                input.Yaw=Protocol.Angle(input.Yaw+180);
                for(int tick=0;tick<80&&!m.Is(Posture.Swim);tick++) Travel.Move(world,geo,ref m,input);
                Require(m.Is(Posture.Swim)&&Vector3.Dot(m.Feet-entry.Center,axis)>.5f,
                    "unusable exit "+site.Kind+" "+entry.Center+" "+m.Feet);
                ladders++;
            }
            if(site.Surface>=0) Require(ladders>=1,"no entry "+site.Kind);
        }
        Console.WriteLine("PASS site collision, access ladders and loot clearance");
    }
}
