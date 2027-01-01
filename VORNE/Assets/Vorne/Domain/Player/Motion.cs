using System;
using System.IO;
using System.Numerics;

namespace Vorne.Domain
{
    [Flags]
    public enum Posture:byte
    {
        Ground=1, Swim=2, Under=4, Crouch=8, Climbing=16, Sprint=32, Aim=64, Moving=128
    }

    public struct Motion
    {
        public Vector3 Feet;
        public float Yaw,Pitch,Vy;
        public Posture Mode;
        public int Seat;
        public bool Is(Posture flag)=>(Mode & flag)!=0;
        public float EyeHeight=>Seat!=0?1.12f:Is(Posture.Crouch)?1.05f:1.62f;
        public Vector3 Eye=>Feet+Vector3.UnitY*EyeHeight;
        public Vector3 Direction=>Protocol.Forward(Yaw,Pitch);

        public void Write(BinaryWriter w)
        {
            w.Vector(Feet);w.Write(Yaw);w.Write(Pitch);w.Write(Vy);
            w.Write((byte)Mode);w.Write(Seat);
        }
        public static Motion Read(BinaryReader r)
        {
            var m=new Motion{Feet=r.Vector(),Yaw=r.ReadSingle(),Pitch=r.ReadSingle(),Vy=r.ReadSingle(),Mode=(Posture)r.ReadByte(),Seat=r.ReadInt32()};
            if(!Protocol.Range(m.Yaw,0,360)||!Protocol.Range(m.Pitch,-89,89)||!Protocol.Range(m.Vy,-70,15)||m.Seat<0)
                throw new InvalidDataException("Invalid motion");
            return m;
        }
    }

    public interface IObstacleMap
    {
        bool Clip(float x,float z,float bottom,float top,float radius,out float floor,out float ceiling);
        bool Ladder(Vector3 feet,out float rim);
    }

    public static class Travel
    {
        public const float Radius=.32f, Stand=1.79f, Duck=1.22f, Step=.39f;
        public static void Move(WorldMap world,IObstacleMap solids,ref Motion m,InputFrame input,float mobility=1,float swim=1)
        {
            const float dt=Protocol.Delta;
            m.Yaw=input.Yaw; m.Pitch=input.Pitch;
            if(m.Seat!=0) return;
            Vector3 p=m.Feet;
            bool grounded=m.Is(Posture.Ground);
            bool water=p.Y < (m.Is(Posture.Swim)?-1.10f:-1.30f);
            bool dive=input.Held(Key.Crouch);
            bool crouching=!water && (dive || (m.Is(Posture.Crouch) && solids.Clip(p.X,p.Z,p.Y+.05f,p.Y+Stand,Radius,out _,out _)));
            bool sprint=!crouching && !input.Held(Key.Aim) && input.Held(Key.Sprint) && input.Z>.1f;
            float body=crouching ? Duck:Stand;
            Vector3 dir=Protocol.Forward(m.Yaw,water?m.Pitch:0)*input.Z+Protocol.Forward(m.Yaw+90)*input.X;
            if(dir.LengthSquared()>1) dir=Vector3.Normalize(dir);
            float speed=(water?(sprint?4.6f:3.3f)*swim:crouching?2.45f:sprint?7.1f:4.65f)*mobility;
            if(input.Held(Key.Aim)) speed*=.58f;
            bool ladder=solids.Ladder(p,out float rim) && p.Y<=rim+.02f &&
                        (input.Z>.1f||input.Held(Key.Jump)||m.Is(Posture.Climbing));
            if(ladder)
            {
                m.Vy=dive ? -3.2f : Math.Max(input.Z,input.Held(Key.Jump)?1:0)*3.25f;
                if(p.Y<rim-.34f) dir*=.08f;
                if(p.Y>=rim-.02f && m.Vy>=0) {ladder=false;m.Vy=0;}
            }
            else if(water)
            {
                float vertical=dive?-1:input.Held(Key.Jump)?1:dir.Y;
                float target=vertical*speed;
                if(!dive && Math.Abs(vertical)<.15f)
                    target=p.Y< -1.6f?.32f:Protocol.Clamp((-1.37f-p.Y)*7,-1.7f,1.7f);
                if(p.Y>=-1.37f && target>0) target=0;
                m.Vy+=(target-m.Vy)*.38f;
            }
            else if(input.Held(Key.Jump) && grounded && !crouching) m.Vy=6.9f;
            else m.Vy=Math.Max(-42,m.Vy-20*dt);

            float limit=world.Half-2;
            float oldFloor=world.Height(p.X,p.Z);
            for(int axis=0;axis<2;axis++)
            {
                float nx=axis==0 ? Protocol.Clamp(p.X+dir.X*speed*dt,-limit,limit):p.X;
                float nz=axis==1 ? Protocol.Clamp(p.Z+dir.Z*speed*dt,-limit,limit):p.Z;
                if(nx==p.X && nz==p.Z) continue;
                float h=world.Height(nx,nz);
                if(h>p.Y+Step && h>oldFloor+.01f) continue;
                if(solids.Clip(nx,nz,p.Y+Step,p.Y+body-.01f,Radius,out _,out _)) continue;
                p.X=nx; p.Z=nz;
            }

            solids.Clip(p.X,p.Z,p.Y+Step,p.Y+body-.01f,Radius,out float ground,out float ceiling);
            ground=Math.Max(ground,world.Height(p.X,p.Z));
            p.Y+=m.Vy*dt;
            if(ladder&&p.Y>=rim) {p.Y=rim; m.Vy=0;}
            if(p.Y+body>ceiling && m.Vy>0){p.Y=ceiling-body; m.Vy=0;}
            grounded = p.Y<=ground+.012f && m.Vy<=0;
            if(p.Y<ground || grounded){p.Y=ground;if(m.Vy<0)m.Vy=0;}
            bool under=p.Y+1.62f<(m.Is(Posture.Under)?.065f:-.065f);
            m.Feet=p;
            m.Mode=(grounded?Posture.Ground:0)|(water?Posture.Swim:0)|(under?Posture.Under:0)|
                   (crouching?Posture.Crouch:0)|(ladder?Posture.Climbing:0)|(sprint?Posture.Sprint:0)|
                   (input.Held(Key.Aim)?Posture.Aim:0)|(dir.LengthSquared()>.005f?Posture.Moving:0);
        }
    }
}
