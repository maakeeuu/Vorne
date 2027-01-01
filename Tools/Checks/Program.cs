using System;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using Vorne.Domain;

internal static partial class Checks
{
    static int checks;
    public static void Require(bool expected, string message)
    {
        checks++;
        if (!expected) throw new InvalidOperationException(message);
    }

    static int Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        string folder = args.Length == 0 ? Path.Combine(Path.GetTempPath(), "VorneChecks", Guid.NewGuid().ToString("N")) : args[0];
        Directory.CreateDirectory(folder);
        try
        {
            Kit(folder);
            CheckHosting(folder);
            Seeds(folder, args.Length > 1 ? int.Parse(args[1]) : 110);
            Console.WriteLine($"PASS {checks} assertions");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }

    static void Seeds(string folder, int count)
    {
        var clock = new Stopwatch();
        int failures = 0;
        int[] edges = { 0, 1, -1, int.MaxValue, int.MinValue, 731, 404, 9031 };
        using var report = new StreamWriter(Path.Combine(folder, "seeds.csv"));
        report.WriteLine("seed,size,islands,hash,water,resources,elapsed_ms,allocated_bytes,result,depth,density,requested_water,channel,minor,districts");
        var random = new Random(703);
        for (int i = 0; i < edges.Length + count; ++i)
        {
            int seed = i < edges.Length ? edges[i] : random.Next(int.MinValue, int.MaxValue);
            var spec = WorldSpec.Default(seed, i == 5 ? 1000 : 1000 * (1 + i % 3));
            if(i>=edges.Length)
            {
                var tuning=new SeedStream(seed,"checks");
                spec.Depth=20+tuning.Index(41);
                spec.Vegetation=50+tuning.Index(101);
                spec.MinorSites=2+tuning.Index(6);
                spec.WaterPercent=75+tuning.Index(6);
                spec.Channel=25+tuning.Index(9);
                if(spec.Size>1500) spec.Districts=1+tuning.Index(3);
            }
            string settings=$"{spec.Depth},{spec.Vegetation},{spec.WaterPercent},{spec.Channel},{spec.MinorSites},{spec.Districts}";
            long initial = GC.GetAllocatedBytesForCurrentThread();
            clock.Restart();
            try
            {
                var world = WorldMap.Create(spec);
                clock.Stop();
                long bytes = GC.GetAllocatedBytesForCurrentThread() - initial;
                Require(WorldMap.Create(spec).Hash == world.Hash, "nondeterministic manifest");
                Require(WorldMap.Decode(world.Encode(),world.Hash).Nodes.Length==world.Nodes.Length,"manifest loss");
                Require(world.Islands.Length == spec.IslandCount, "lost island");
                Require(Math.Abs(world.WaterRatio - spec.WaterPercent * .01f) < .036f, "land/water mismatch");
                Require(world.Starts.Length >= 4, "insufficient beaches");
                foreach (var p in world.Approaches) Require(world.Height(p.X,p.Z)<-1,"shoal on approach");
                foreach (var p in world.Launches) Require(world.Height(p.X,p.Z)<-1,"beached launch");
                var ids = new HashSet<int>();
                foreach (var n in world.Nodes)
                {
                    Require(ids.Add(n.Id), "duplicate spawn id");
                    Require(world.Inside(n.X,n.Z,1), "bounds");
                    if (n.Kind <= Source.Spring) Require(world.Height(n.X,n.Z) > 0, "submerged starting supplies");
                }
                foreach (var s in world.Starts)
                {
                    Require(world.Height(s.X,s.Z) > .3f && world.Height(s.X,s.Z) < 3, "invalid spawn height");
                    Require(world.Protected(s.X,s.Z), "can wall spawn");
                    foreach (Source k in new[]{ Source.Tree, Source.Stone, Source.Fruit, Source.Spring })
                        Require(Array.Exists(world.Nodes, n => n.Kind == k && s.Distance2(n.X,n.Z) < 25*25), "no "+k);
                }
                report.WriteLine($"{seed},{spec.Size},{spec.IslandCount},{world.Hash},{world.WaterRatio:F4},{world.Nodes.Length},{clock.Elapsed.TotalMilliseconds:F2},{bytes},pass,{settings}");
            }
            catch(Exception e)
            {
                ++failures;
                report.WriteLine($"{seed},{spec.Size},{spec.IslandCount},,,,,,FAIL {e.Message.Replace(',', ' ')},{settings}");
                if (failures <= 5) Console.Error.WriteLine($"Seed={seed} size={spec.Size}\n{e}");
            }
        }
        foreach (var bad in new [] { 0, 200, 999, 3001, int.MaxValue })
        {
            WorldSpec spec = WorldSpec.Default(1);
            spec.Size = bad;
            bool rejected = false;
            try { WorldMap.Create(spec); } catch (ArgumentException) { rejected=true; }
            Require(rejected, "unsafe map size "+bad);
        }
        var impossible = WorldSpec.Default(143);
        impossible.MinDiameter = 900;
        bool refused = false;
        try { WorldMap.Create(impossible); } catch (ArgumentException) { refused = true; }
        Require(refused,"impossible islands accepted");
        Console.WriteLine($"World batch {count + edges.Length}, rejected {failures}");
        Require(failures == 0,"generation failures");
    }
}
