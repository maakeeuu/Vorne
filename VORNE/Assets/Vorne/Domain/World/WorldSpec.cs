using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;

namespace Vorne.Domain
{
    [Serializable]
    public struct WorldSpec
    {
        public const int Generation = 2;
        internal const int StreamVersion = 1;
        public int Seed, Size, IslandCount, MinDiameter, MaxDiameter;
        public int WaterPercent, Channel, Depth, Vegetation, Districts, MinorSites;

        public static WorldSpec Default(int seed, int size = 1000)
        {
            return new WorldSpec
            {
                Seed = seed, Size = size, IslandCount = size < 1500 ? 6 : size < 2500 ? 12 : 20,
                MinDiameter = 40, MaxDiameter = Math.Min(1200, size - 40), WaterPercent = 77,
                Channel = 28, Depth = 38, Vegetation = 100, Districts = size < 1900 ? 1 : 2,
                MinorSites = size < 1500 ? 3 : 6
            };
        }

        public void Validate()
        {
            if (Size < 1000 || Size > 3000 || Size % 2 != 0)
                throw new ArgumentException("Размер карты должен быть чётным, от 1000 до 3000 м.");
            if (IslandCount < 4 || IslandCount > 25) throw new ArgumentException("Допустимо от 4 до 25 островов.");
            if (MinDiameter < 40 || MaxDiameter > Math.Min(1200, Size - 32) || MinDiameter > MaxDiameter)
                throw new ArgumentException("Диаметр островов от 40 до 1200 м с отступом от края карты.");
            if (WaterPercent < 65 || WaterPercent > 82 || Depth < 20 || Depth > 60 || Channel < 25 || Channel > 60)
                throw new ArgumentException("Проверьте воду (65–82 %), глубину (20–60 м) и фарватер (25–60 м).");
            if (Vegetation < 25 || Vegetation > 180 || Districts < 1 || Districts > 3 || MinorSites < 2 || MinorSites > 10)
                throw new ArgumentException("Растительность 25–180 %, районы 1–3, малые объекты 2–10.");
            if (IslandCount * Math.PI * Math.Pow(MinDiameter*.5 + Channel*.5,2) > Size*(double)Size ||
                IslandCount * Math.PI * Math.Pow(MaxDiameter*.5,2) < Size*(double)Size * (100-WaterPercent)/100)
                throw new ArgumentException("При заданных диаметрах не остаётся места для суши или проливов.");
        }

        public void Write(BinaryWriter w)
        {
            w.Write(Generation);
            w.Write(Seed); w.Write(Size); w.Write(IslandCount); w.Write(MinDiameter); w.Write(MaxDiameter);
            w.Write(WaterPercent); w.Write(Channel); w.Write(Depth); w.Write(Vegetation); w.Write(Districts); w.Write(MinorSites);
        }

        public static WorldSpec Read(BinaryReader r,bool legacy=false)
        {
            if (r.ReadInt32() != (legacy?1:Generation)) throw new InvalidDataException("Версия генератора отличается.");
            var value = new WorldSpec {
                Seed = r.ReadInt32(), Size = r.ReadInt32(), IslandCount = r.ReadInt32(),
                MinDiameter = r.ReadInt32(), MaxDiameter = r.ReadInt32(), WaterPercent = r.ReadInt32(),
                Channel = r.ReadInt32(), Depth = r.ReadInt32(), Vegetation = r.ReadInt32(),
                Districts = r.ReadInt32(), MinorSites = r.ReadInt32()
            };
            value.Validate();
            return value;
        }
    }

    [Serializable]
    public readonly struct Point
    {
        public readonly float X, Z;
        public Point(float x, float z) { X = x; Z = z; }
        public float Distance2(float x, float z) { float dx=x-X, dz=z-Z; return dx*dx+dz*dz; }
        public float Distance(float x, float z) => (float)Math.Sqrt(Distance2(x,z));
        public Point Shift(float dx, float dz) => new Point(X+dx, Z+dz);
        public Point Offset(float radians, float distance) => new Point((float)(X+Math.Sin(radians)*distance),(float)(Z+Math.Cos(radians)*distance));
        public Point Rounded() => new Point((float)Math.Round(X,2),(float)Math.Round(Z,2));
        public void Write(BinaryWriter w) { w.Write(X); w.Write(Z); }
        public override string ToString() => $"({X:F1},{Z:F1})";
    }

    // Independent named streams keep artistic changes out of the economy.
    public struct SeedStream
    {
        uint state;
        public SeedStream(int seed, string channel, int index = 0)
        {
            unchecked
            {
                uint h = (uint)seed ^ (uint)(index*741103597) ^ (uint)(WorldSpec.StreamVersion*329417);
                foreach(char c in channel) h = (h ^ c)*16777619u;
                state = Mix(h);
            }
        }
        public static uint Mix(uint x)
        {
            unchecked
            {
                x ^= x >> 16; x *= 0x7feb352du; x ^= x >> 15;
                x *= 0x846ca68bu; return x ^ (x >> 16);
            }
        }
        public uint Next() => Mix(unchecked(state += 0x9e3779b9u));
        public float Unit() => (Next() >> 8) * (1f/16777216);
        public float Range(float min,float max) => (float)(min + ((double)max-min)*Unit());
        public int Index(int count) => (int)(((ulong)Next()*(uint)count)>>32);
    }

    public enum Source : byte { Tree=1, Stone=2, Iron=3, Sulfur=4, Fruit=5, Spring=6,
        Supplies=7, Technology=8, Marine=9, DeepCache=10, Trader=11, Signal=12, Medical=13, Tools=14 }
    public enum SiteKind : byte { Exchange=1, Freighter=2, Observatory=3, PumpStation=4, Clinic=5,
        DiveBell=6, Jetty=7, Workshop=8, Depot=9, Beacon=10, Buoy=11, Skiff=12, Archive=13 }

    public readonly struct Site
    {
        public readonly SiteKind Kind;
        public readonly Point Center;
        public readonly float Surface, Radius;
        public readonly int Turn;
        public Site(SiteKind kind, Point center, float surface, float radius, int turn=0)
        { Kind=kind; Center=center; Surface=surface; Radius=radius; Turn=turn & 3; }
        public Point Local(float x, float z) => Turn==0 ? Center.Shift(x,z) : Turn==1 ? Center.Shift(z,-x) :
            Turn==2 ? Center.Shift(-x,-z) : Center.Shift(-z,x);
    }

    public readonly struct Node
    {
        public readonly int Id;
        public readonly Point At;
        public readonly float Y;
        public readonly Source Kind;
        public float X => At.X;
        public float Z => At.Z;
        public Node(int id, Source kind, Point point, float y) { Id=id; Kind=kind; At=point; Y=y; }
    }

    public static class Digest
    {
        public static string Of(byte[] data)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "");
        }
        public static string Of(string text) => Of(Encoding.UTF8.GetBytes(text));
    }
}
