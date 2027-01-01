using System;
using System.IO;
using System.Numerics;
using Vorne.Domain;

internal static partial class Checks
{
    static void Kit(string folder)
    {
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
                Vector3 inward=Vector3.Normalize(new Vector3(site.Center.X-entry.Center.X,0,site.Center.Z-entry.Center.Z));
                var m=new Motion{Feet=new Vector3(entry.Center.X,-1.37f,entry.Center.Z),Mode=Posture.Swim};
                var input=new InputFrame{Z=1,Yaw=Protocol.Face(Vector3.Zero,inward)};
                for(int tick=0;tick<43;tick++) Travel.Move(world,geo,ref m,input);
                Require(m.Feet.Y>site.Surface-.05f,"unusable ladder "+site.Kind+" "+entry.Center+" "+m.Feet);
                ladders++;
            }
            if(site.Surface>=0) Require(ladders>=1,"no entry "+site.Kind);
        }
        Console.WriteLine("PASS site collision, access ladders and loot clearance");
    }
}
