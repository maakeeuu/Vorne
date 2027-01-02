using System;
using System.Collections.Generic;
using System.Numerics;

namespace Vorne.Domain
{
    // Bounds are in metres relative to the deck. Exported for Blender from Tools/Checks.
    public enum Part : byte { Deck, Wall, Glass, Beam, Stair, Cargo, Tank, Rail, Ladder, Slab, Roof, Tower, Hull, Counter, Timber, Crate, Panel, Girder }
    public readonly struct Block
    {
        public readonly Vector3 Center, Size;
        public readonly Part Part;
        public readonly int Owner;
        public Block(Part part,Vector3 center,Vector3 size,int owner=0)
        {Part=part; Center=center; Size=size; Owner=owner;}
        public Vector3 Min=>Center-Size*.5f;
        public Vector3 Max=>Center+Size*.5f;
        public bool Overlaps(Block other,float inset=.01f)
        {
            Vector3 a=Vector3.Abs(Center-other.Center),b=(Size+other.Size)*.5f;
            return a.X+inset<b.X && a.Y+inset<b.Y && a.Z+inset<b.Z;
        }
        public Block In(Site site)
        {
            Point pt=site.Local(Center.X,Center.Z);
            var extent=site.Turn%2==1 ? new Vector3(Size.Z,Size.Y,Size.X):Size;
            return new Block(Part,new Vector3(pt.X,site.Surface+Center.Y,pt.Z),extent,Owner);
        }
        public float Intersect(Vector3 origin,Vector3 dir,float limit,float pad=0)
        {
            float a=0,b=limit;
            var p=Center-origin;
            var e=Size*.5f+new Vector3(pad);
            if(!Axis(p.X,e.X,dir.X,ref a,ref b)||!Axis(p.Y,e.Y,dir.Y,ref a,ref b)||
               !Axis(p.Z,e.Z,dir.Z,ref a,ref b))return limit;
            return a;
        }
        static bool Axis(float p,float e,float d,ref float near,ref float far)
        {
            if(Math.Abs(d)<.00001f) return Math.Abs(p)<=e;
            float a=(p-e)/d,b=(p+e)/d;
            near=Math.Max(near,Math.Min(a,b));far=Math.Min(far,Math.Max(a,b));
            return near<=far;
        }
    }

    public static class SiteKit
    {
        static readonly Dictionary<SiteKind,Block[]> templates=MakeKits();
        static Dictionary<SiteKind,Block[]> MakeKits()
        {
            var kits=new Dictionary<SiteKind,Block[]>();
            foreach(SiteKind kind in Enum.GetValues(typeof(SiteKind))) kits.Add(kind,Make(kind));
            return kits;
        }
        public static IReadOnlyList<Block> Template(SiteKind k)=>templates[k];
        static Block[] Make(SiteKind kind)
        {
            var parts=new List<Block>();
            void Add(Part part,float x,float y,float z,float w,float h,float d)
            {
                parts.Add(new Block(part,new Vector3(x,y+h*.5f,z),new Vector3(w,h,d)));
            }
            void Deck(float w,float d,bool dock=true)
            {
                if(kind==SiteKind.Freighter||kind==SiteKind.Skiff)
                {
                    // Stations shared with Blender. Narrow transverse slices at
                    // the bow keep players and boats clear of invisible corners.
                    bool large=kind==SiteKind.Freighter;
                    float[] z={-1,-.98f,-.94f,-.892f,-.817f,-.751f,-.63f,.62f,.83f,.931f,.98f,1};
                    float[] breadth={.117f,.275f,.527f,.726f,.889f,.964f,1,1,.984f,.935f,.85f,.746f};
                    for(int i=1;i<z.Length;i++)
                    {
                        int steps=large&&i<=5?4:large&&i>=9?2:1;
                        for(int j=0;j<steps;j++)
                        {
                            float t=(j+.5f)/steps;
                            float dz=d*.5f*(z[i]-z[i-1])/steps;
                            float center=d*.5f*z[i-1]+dz*(j+.5f);
                            float width=w*(breadth[i-1]+t*(breadth[i]-breadth[i-1]));
                            Add(Part.Deck,0,-.36f,center,width,.36f,dz+.003f);
                            float bottom=large?-6:-2;
                            Add(Part.Hull,0,bottom,center*.974f,width*.964f,-bottom-.36f,dz*.974f+.003f);
                        }
                    }
                }
                else Add(Part.Deck,0,-.52f,0,w,.52f,d);
                if(!dock) return;
                foreach(float sign in new[]{-1f,1f})
                {
                    // The rear of the observatory is backed by the service tower.
                    float landing=kind==SiteKind.Observatory&&sign>0 ? 8.5f:0;
                    Add(Part.Ladder,landing,-2.8f,sign*(d*.5f+.45f),1.2f,2.85f,.9f);
                    Add(Part.Ladder,sign*(w*.5f+.45f),-2.8f,0,.9f,2.85f,1.2f);
                }
            }
            void Shed(float x,float z,float w,float d,float h)
            {
                Add(Part.Panel,x,-.03f,z+d*.5f,w,h,.25f);
                Add(Part.Panel,x-w*.5f,0,z,.24f,h,d);
                Add(Part.Panel,x+w*.5f,0,z+d*.25f,.24f,h,d*.5f);
                Add(Part.Girder,x+w*.5f,0,z-d*.5f,.22f,h,.22f);
                Add(Part.Roof,x,h,z,w+.9f,.23f,d+1.6f);
            }
            void Stairs(float x,float start,float z,int sign)
            {
                for(int i=0;i<16;i++)
                    Add(Part.Stair,x,start+i*.25f,z+sign*(i+.5f)*.42f,2.4f,.25f,.42f);
            }
            switch(kind)
            {
                case SiteKind.Freighter:
                    Deck(14,68);
                    foreach(float side in new[]{-1f,1f})
                    {
                        Add(Part.Rail,side*6.87f,0,-13.75f,.16f,1,21.5f);
                        Add(Part.Rail,side*6.87f,0,15.5f,.16f,1,25);
                        Add(Part.Rail,side*6.48f,0,-26,.34f,1,3);
                        Add(Part.Rail,side*5.61f,0,-28.85f,.46f,1,2.7f);
                        Add(Part.Rail,side*4.44f,0,-31,.49f,1,1.66f);
                        Add(Part.Rail,side*6.62f,0,30,.33f,1,4);
                    }
                    Add(Part.Cargo,3.8f,0,-18,2.45f,2.6f,12);
                    Add(Part.Cargo,-3.6f,0,-12,2.45f,2.6f,6);
                    Add(Part.Cargo,-3.6f,2.6f,-12,2.45f,2.6f,6);
                    Add(Part.Cargo,-2.9f,0,4,2.45f,2.6f,6);
                    Add(Part.Cargo,3.8f,0,12,2.45f,2.6f,12);
                    Add(Part.Tower,0,-.05f,25,11,11,9);
                    Add(Part.Tank,3.7f,0,-6,1.8f,1.8f,1.8f);
                    Add(Part.Girder,-4,0,-24,.68f,19,.68f);
                    Add(Part.Girder,-4,0,17,.68f,16,.68f);
                    break;
                case SiteKind.Observatory:
                    Deck(22,22);
                    Add(Part.Tower,0,-32,8,13,91,5.5f);
                    Add(Part.Slab,-2.6f,3.69f,.5f,16.8f,.31f,16);
                    Add(Part.Slab,8.4f,3.69f,5.9f,5.2f,.31f,5.2f);
                    Add(Part.Slab,8.4f,3.69f,-5.7f,5.2f,.31f,3.6f);
                    Add(Part.Slab,6.45f,3.69f,0,1.3f,.31f,8);
                    Add(Part.Slab,.2f,7.69f,.5f,13.8f,.31f,16);
                    Add(Part.Slab,-8.7f,7.69f,-5.4f,4,.31f,4.2f);
                    Add(Part.Slab,-8.7f,7.69f,6,4,.31f,5);
                    Stairs(8.5f,0,-3.36f,1);
                    Stairs(-8.5f,4,3.36f,-1);
                    for(int i=0;i<2;i++)
                    {
                        Add(Part.Wall,2,4*i,-2,.26f,3.7f,5);
                        Add(Part.Wall,-3.7f,4*i,1.6f,4,3.7f,.28f);
                        Add(Part.Glass,-4.5f,i*4,-6,4.5f,3.7f,.13f);
                        foreach(float x in new[]{-6.65f,6.65f})
                        foreach(float z in new[]{-6f,4.8f}) Add(Part.Beam,x,4*i,z,.46f,3.7f,.46f);
                    }
                    Add(Part.Rail,.15f,8,-7.41f,13.6f,1.1f,.14f);
                    break;
                case SiteKind.Exchange:
                    Deck(23,21);
                    Shed(0,2,14,9,4.4f);
                    Add(Part.Counter,0,0,-.1f,6,1,.75f);
                    Add(Part.Tower,-8,0,6,3.8f,14,4);
                    Add(Part.Crate,8.8f,0,-3,1.6f,1.7f,3);
                    break;
                case SiteKind.PumpStation:
                    Deck(20,19);
                    Add(Part.Tower,-4,-27,4,7,37,8);
                    Add(Part.Tank,5,0,6,4.7f,14,4.7f);
                    Add(Part.Tank,-4,0,-5,4.7f,9,4.7f);
                    Add(Part.Girder,6,0,-5,1.25f,22,1.25f);
                    break;
                case SiteKind.Clinic:
                    Deck(18,16);
                    Shed(0,1,12,10,3.5f);
                    Add(Part.Wall,-2,0,1,.2f,3.5f,6);
                    Add(Part.Tower,4,0,3,3,14,3);
                    break;
                case SiteKind.Depot:
                    Deck(22,19);
                    Shed(0,1,16,12,6);
                    Add(Part.Cargo,5,0,2,2.45f,2.6f,6);
                    Add(Part.Crate,-5,0,-1,2.5f,1.8f,3);
                    break;
                case SiteKind.DiveBell:
                    Deck(12,12,false);
                    Shed(-1,1,8,8,3.65f);
                    Add(Part.Girder,4,0,4,.26f,8,.26f);
                    Add(Part.Tank,3,0,-3,1.6f,2,1.6f);
                    break;
                case SiteKind.Archive:
                    Deck(16,14,false);
                    Shed(0,1,13,10,4.7f);
                    Add(Part.Wall,-2,0,1,.28f,4.7f,6);
                    Add(Part.Crate,3,0,-1,3,2,1.5f);
                    break;
                case SiteKind.Workshop:
                    Deck(16,14);Shed(0,1,12,9,4.6f);
                    Add(Part.Counter,3.5f,0,.5f,2.5f,.9f,2);
                    break;
                case SiteKind.Jetty:
                    Deck(7,15);Add(Part.Crate,-1.7f,0,3,1.6f,1.2f,1.2f);
                    break;
                case SiteKind.Beacon:
                    Deck(9,9);Add(Part.Tower,-1.7f,-3,1.7f,2.6f,21,2.6f);
                    break;
                case SiteKind.Buoy:
                    Deck(5,5);Add(Part.Girder,1.6f,-2,1.6f,.68f,6,.68f);
                    break;
                case SiteKind.Skiff:
                    Deck(5,12);Add(Part.Tower,0,0,3.35f,3.4f,2.35f,3);
                    break;
                default:throw new ArgumentOutOfRangeException(nameof(kind));
            }
            return parts.ToArray();
        }
    }
}
