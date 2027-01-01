using System;
using System.IO;
using System.Numerics;
using System.Text;

namespace Vorne.Domain
{
    public static class Protocol
    {
        public const int Version=2;
        public const int SaveVersion=1;
        public const int TickRate=30;
        public const float Delta=1f/TickRate;
        public const int MaxPlayers=24;
        public const int MaxFrame=16000;
        public static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
        public static readonly string Content=ContentHash(WorldSpec.Generation);
        internal static readonly string OldLayout=ContentHash(1);
        static string ContentHash(int generation)
        {
            using var buffer=new MemoryStream();
            using var w=new BinaryWriter(buffer,Utf8,true);
            w.Write(SaveVersion);w.Write(generation);w.Write(Bag.PlayerSize);
            for(int i=1;i<=Catalog.Count;i++)
            {
                Definition d=Catalog.Get((Item)i);
                w.Write(i);w.Write(((Item)i).ToString());w.Write(d.Limit);
                w.Write(d.Wear);w.Write(d.Equipment);
            }
            w.Flush();
            return Digest.Of(buffer.ToArray());
        }
        public static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        public static float Clamp(float v,float low,float high) => Math.Max(low,Math.Min(high,v));
        public static bool Range(float v,float low,float high) => v>=low && v<=high;
        public static bool IsLabel(string s,int max=20)
        {
            if(string.IsNullOrWhiteSpace(s)||s.Length>max||s.Trim()!=s) return false;
            foreach(char c in s)
                if(!char.IsLetterOrDigit(c)&&c!='-'&&c!=' '&&c!='_'&&c!='.') return false;
            return true;
        }

        public static void Put(this BinaryWriter w,string s,int maxBytes=128)
        {
            byte[] data=Utf8.GetBytes(s??string.Empty);
            if(data.Length>maxBytes || data.Length>255) throw new InvalidDataException("Text limit");
            w.Write((byte)data.Length); w.Write(data);
        }
        public static string Text(this BinaryReader r,int maxBytes=128)
        {
            int length=r.ReadByte();
            if(length>maxBytes) throw new InvalidDataException("Text limit");
            var bytes=r.ReadBytes(length);
            if(bytes.Length!=length) throw new EndOfStreamException();
            return Utf8.GetString(bytes);
        }
        public static int Count(this BinaryReader r,int max)
        {
            int n=r.ReadInt32();
            if(n<0||n>max) throw new InvalidDataException("Invalid count");
            return n;
        }
        public static void End(this BinaryReader r)
        {
            if (r.BaseStream.Position!=r.BaseStream.Length) throw new InvalidDataException("Extra data");
        }
        public static void Vector(this BinaryWriter w,Vector3 p)
        {w.Write(p.X);w.Write(p.Y);w.Write(p.Z);}
        public static Vector3 Vector(this BinaryReader r)
        {
            Vector3 p=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            if(!Range(p.X,-2000,2000)||!Range(p.Z,-2000,2000)||!Range(p.Y,-200,300))
                throw new InvalidDataException("Invalid coordinate");
            return p;
        }
        public const float Rad=(float)Math.PI/180;
        public static Vector3 Forward(float yaw,float pitch=0)
        {
            float a=yaw*Rad,t=pitch*Rad,c=(float)Math.Cos(t);
            return new Vector3((float)Math.Sin(a)*c,-(float)Math.Sin(t),(float)Math.Cos(a)*c);
        }
        public static float Angle(float a) => (a%360+360)%360;
        public static float Face(Vector3 from,Vector3 to) =>
            Angle((float)Math.Atan2(to.X-from.X,to.Z-from.Z)/Rad);
    }

    [Serializable]
    public sealed class Rules
    {
        public int Schema=1;
        public string Name="Пролив";
        public string Bind="127.0.0.1";
        public int Port=27930;
        public bool Listed;
        public string PasswordVerifier="";
        public int MaxPlayers=8;
        public int TeamLimit=4;
        public int SaveInterval=45;
        public float Gather=1, Loot=1, CraftSpeed=1, Upkeep=1;
        public WorldSpec World=WorldSpec.Default(731);

        public void Validate()
        {
            if(Schema!=1 || !Protocol.IsLabel(Name,36)) throw new ArgumentException("Укажите название мира до 36 символов.");
            if(!System.Net.IPAddress.TryParse(Bind,out var address) || address.AddressFamily!=System.Net.Sockets.AddressFamily.InterNetwork
                || Port<1024 || Port>65534) throw new ArgumentException("Нужны адрес IPv4 и порт от 1024 до 65534.");
            if(MaxPlayers<1||MaxPlayers>Protocol.MaxPlayers||TeamLimit<1||TeamLimit>MaxPlayers)
                throw new ArgumentException("Недопустимый лимит игроков или команды.");
            if(SaveInterval<5||SaveInterval>300) throw new ArgumentException("Интервал сохранения от 5 до 300 секунд.");
            foreach(float v in new[]{Gather,Loot,CraftSpeed,Upkeep})
                if(!Protocol.Range(v,.25f,5)) throw new ArgumentException("Множители от 0,25 до 5.");
            World.Validate();
        }
    }

    [Flags]
    public enum Key : byte { Sprint=1, Jump=2, Crouch=4, Aim=8 }
    public struct InputFrame
    {
        public uint Number;
        public float X,Z,Yaw,Pitch;
        public Key Buttons;
        public bool Held(Key key) => (Buttons & key)!=0;
        public bool Valid =>
            Number>0 && Protocol.Range(X,-1,1) && Protocol.Range(Z,-1,1) &&
            Protocol.Range(Yaw,0,360) && Protocol.Range(Pitch,-89,89) && (byte)Buttons<=15;
        public void Write(BinaryWriter w)
        {
            w.Write(Number);w.Write(X);w.Write(Z);w.Write(Yaw);w.Write(Pitch);w.Write((byte)Buttons);
        }
        public static InputFrame Read(BinaryReader r)=>new InputFrame{
            Number=r.ReadUInt32(),X=r.ReadSingle(),Z=r.ReadSingle(),Yaw=r.ReadSingle(),
            Pitch=r.ReadSingle(),Buttons=(Key)r.ReadByte()};
    }

    public enum Denial : byte
    {
        None, Invalid, Stale, Rate, Dead, TooFar, Occluded, InUse, NoSpace, Empty, NotOwner,
        NeedsMaterial, NeedsTool, Wet, Blocked, Unsafe, TooSoon, Locked, OutOfAmmo, Unsupported,
        NoAccess, UnknownRecipe, Broken, Occupied, Already, Full, Protected, NotReady, NoTarget,
        Missing, Incompatible, Duplicate, InvalidPassword, Timeout, Busy, Capacity, WrongZone
    }
}
