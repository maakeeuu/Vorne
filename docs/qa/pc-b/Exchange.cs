using System;
using System.IO;
using System.Linq;
using Vorne.Domain;

// Run one Unity-built domain DLL and one probe binary on both runtimes.
// Exchange the actual manifests before comparing terrain on the same input.
internal static class Exchange
{
    static string Diff<T>(string label, T[] a, T[] b, Func<T, string> format) where T : struct
    {
        for (int i = 0; i < Math.Min(a.Length, b.Length); i++)
            if (!a[i].Equals(b[i])) return $"{label}[{i}],{format(a[i])},{format(b[i])}";
        return a.Length == b.Length ? null : $"{label}.Length,{a.Length},{b.Length}";
    }

    static string First(WorldMap a, WorldMap b)
    {
        if (a.Hash == b.Hash) return "same,,";
        string F(float v) => ((double)v).ToString("G10");
        string P(Point p) => F(p.X) + " " + F(p.Z);
        string IslandInfo(Island i) => $"{P(i.Center)} r{F(i.Radius)} {i.Style} {i.Key}";
        string SiteInfo(Site s) => $"{s.Kind} {P(s.Center)} {F(s.Surface)} r{F(s.Radius)} t{s.Turn}";
        string NodeInfo(Node n) => $"{n.Id} {n.Kind} {P(n.At)} y{F(n.Y)}";
        return Diff("Islands", a.Islands, b.Islands, IslandInfo)
            ?? Diff("Starts", a.Starts, b.Starts, P)
            ?? Diff("Launches", a.Launches, b.Launches, P)
            ?? Diff("Sites", a.Sites, b.Sites, SiteInfo)
            ?? Diff("Approaches", a.Approaches, b.Approaches, P)
            ?? Diff("Nodes", a.Nodes, b.Nodes, NodeInfo)
            ?? "other_bytes,,";
    }

    static WorldMap Load(string folder, int number, WorldSpec spec)
    {
        string path = Path.Combine(folder, $"{number:D4}.bin");
        byte[] bytes = File.ReadAllBytes(path);
        string hash = File.ReadAllText(path + ".sha256");
        var map = WorldMap.Decode(bytes, hash);
        if (!map.Spec.Equals(spec) || !bytes.SequenceEqual(map.Encode()) || map.Hash != hash)
            throw new InvalidDataException($"Changed manifest for case {number} in {folder}");
        return map;
    }

    static void Write(string folder, int number, WorldSpec spec)
    {
        var map = WorldMap.Create(spec);
        string path = Path.Combine(folder, $"{number:D4}.bin");
        File.WriteAllBytes(path, map.Encode());
        File.WriteAllText(path + ".sha256", map.Hash);
        Load(folder, number, spec);
    }

    // Sample is quantized to cm. Compare only actual vertices on the two-metre
    // lattice inside the map, including the origin for odd half-extents.
    internal static short[] Grid(WorldMap map)
    {
        int step = WorldMap.Grid;
        int n = map.Half / step;
        int side = 2 * n + 1;
        var values = new short[side * side];
        int i = 0;
        for (int z = -n; z <= n; z++)
        for (int x = -n; x <= n; x++)
        {
            double h = map.Sample(x * step, z * step) * 100d;
            short cm = checked((short)Math.Round(h));
            if (Math.Abs(cm - h) > .001) throw new InvalidDataException("Review terrain quantization.");
            values[i++] = cm;
        }
        return values;
    }

    static string Terrain(string root, int number, WorldMap monoMap, bool onMono, TextWriter details)
    {
        var grid = Grid(monoMap);
        string path = Path.Combine(root, "mono", $"{number:D4}.cm");
        if (onMono)
        {
            using var writer = new BinaryWriter(File.Open(path, FileMode.CreateNew));
            writer.Write(monoMap.Hash);
            foreach (short h in grid) writer.Write(h);
            return $"{grid.Length},,,";
        }

        using var reader = new BinaryReader(File.OpenRead(path));
        if (reader.ReadString() != monoMap.Hash) throw new InvalidDataException("Different reference map.");
        int n = monoMap.Half / WorldMap.Grid, side = 2 * n + 1;
        int changed = 0, maximum = 0, wet = 0;
        for (int i = 0; i < grid.Length; i++)
        {
            short a = grid[i], b = reader.ReadInt16();
            if (a == b) continue;
            changed++;
            maximum = Math.Max(maximum, Math.Abs(a - b));
            if ((a > 0) != (b > 0)) wet++;
            int x = (i % side - n) * WorldMap.Grid, z = (i / side - n) * WorldMap.Grid;
            details.WriteLine($"{number},{x},{z},{a},{b}");
        }
        if (reader.BaseStream.Position != reader.BaseStream.Length)
            throw new InvalidDataException("Extra grid values.");
        return $"{grid.Length},{changed},{maximum},{wet}";
    }

    public static void Run(string root, string phase, string cases, bool terrain, Func<int, WorldSpec> make)
    {
        bool onMono = phase == "mono";
        bool first = phase == "export";
        if (!first && !onMono && phase != "compare") throw new ArgumentException("Unexpected phase.");
        if (onMono != (Type.GetType("Mono.Runtime") != null))
            throw new InvalidOperationException("Unexpected runtime.");
        int[] numbers = cases.Split(',').Select(int.Parse).ToArray();
        if (numbers.Length < 1 || numbers.Length > 100 || numbers.Any(id => id < 0 || id >= 10000)
            || numbers.Distinct().Count() != numbers.Length)
            throw new ArgumentException("Expected 1..100 unique case numbers.");
        string core = Path.Combine(root, "core"), mono = Path.Combine(root, "mono");
        string folder = onMono ? mono : core;
        if (first || onMono)
        {
            if (Directory.Exists(folder)) throw new IOException("Expected a fresh directory.");
            Directory.CreateDirectory(folder);
        }
        using var rows = new StreamWriter(Path.Combine(folder, first ? "export.csv" : "exchange.csv"));
        using var vertices = terrain && phase == "compare" ? new StreamWriter(Path.Combine(root, "terrain.csv")) : null;
        rows.WriteLine(first ? "case,seed" :
            "case,seed,core,mono,core_nodes,mono_nodes,first,core_value,mono_value,vertices,different_vertices,max_delta_cm,wet_dry");
        vertices?.WriteLine("case,x,z,core_cm,mono_cm");
        foreach (int i in numbers)
        {
            var spec = make(i);
            if (first || onMono) Write(folder, i, spec);
            if (first) { rows.WriteLine($"{i},{spec.Seed}"); continue; }
            var a = Load(core, i, spec);
            var b = Load(mono, i, spec);
            var measurements = terrain ? Terrain(root, i, b, onMono, vertices) : ",,,";
            rows.WriteLine($"{i},{spec.Seed},{a.Hash},{b.Hash},{a.Nodes.Length},{b.Nodes.Length},{First(a, b)},{measurements}");
        }
        Console.WriteLine($"W02-R exchange {phase} cases={numbers.Length}");
    }
}
