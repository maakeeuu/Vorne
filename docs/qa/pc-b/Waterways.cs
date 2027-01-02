using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using Vorne.Domain;
using Cell = System.ValueTuple<int, int>;

// An independent clearance witness. Only the endpoints come from the manifest.
// No access to the generator's route flags and no changes to the game.
internal sealed class Waterways
{
    const int Step = 6;
    static readonly int SampleGrid = WorldMap.Grid;
    const float Radius = 1.5f, Bottom = -1, Top = 1.8f;
    static readonly Cell[] Directions = { (0, Step), (Step, 0), (0, -Step), (-Step, 0) };
    readonly WorldMap map;
    readonly Obstacles obstacles;
    readonly Dictionary<Cell, float> samples = new Dictionary<Cell, float>();
    readonly Dictionary<(Cell, Cell), int> clearance = new Dictionary<(Cell, Cell), int>();
    readonly List<Cell> points = new List<Cell>();
    readonly List<string> labels = new List<string>();

    public Waterways(WorldMap world)
    {
        if (SampleGrid != 2) throw new InvalidDataException("Review the terrain sampling grid.");
        map = world;
        obstacles = new Obstacles(map);
        void Register(Point p, string label)
        {
            if (p.X != (int)p.X || p.Z != (int)p.Z || !map.Inside(p.X, p.Z, Radius))
                throw new InvalidDataException($"Off-grid terminal {label} {p}");
            Cell cell = ((int)p.X, (int)p.Z);
            if (points.Count > 0 && ((cell.Item1 - points[0].Item1) % Step != 0 ||
                                     (cell.Item2 - points[0].Item2) % Step != 0))
                throw new InvalidDataException($"Incompatible lattice at {label}");
            if (Measure(cell, cell) <= 0) throw new InvalidDataException($"Blocked terminal {label} {p}");
            points.Add(cell);
            labels.Add(label);
        }
        for (int i = 0; i < map.Launches.Length; i++) Register(map.Launches[i], $"launch-{i}");
        for (int i = 0; i < map.Approaches.Length; i++) Register(map.Approaches[i], $"{map.Sites[i].Kind}-{i}");
        if (points.Count != map.Starts.Length + map.Sites.Length || map.Starts.Length < 4)
            throw new InvalidDataException("Unpaired route terminals.");
    }

    float Sample(int x, int z)
    {
        if (samples.TryGetValue((x, z), out float h)) return h;
        h = map.Sample(x, z);
        if (float.IsNaN(h) || float.IsInfinity(h)) throw new InvalidDataException("Invalid seabed.");
        samples.Add((x, z), h);
        return h;
    }

    // The swept rectangle contains the whole moving cylinder, including both end caps.
    // Return a conservative lower bound on under-keel clearance in mm. Zero means no witness.
    int Measure((int x, int z) a, (int x, int z) b)
    {
        if (!map.Inside(b.x, b.z, Radius) || !map.Inside(a.x, a.z, Radius)) return 0;
        int x0 = Math.Min(a.x, b.x), x1 = Math.Max(a.x, b.x);
        int z0 = Math.Min(a.z, b.z), z1 = Math.Max(a.z, b.z);
        if (x1 - x0 + z1 - z0 != 0 && (x1 - x0 + z1 - z0 != Step || (x0 != x1 && z0 != z1)))
            throw new InvalidOperationException("Expected a single axis-aligned step.");
        var center = new Vector3((x0 + x1) * .5f, (Top + Bottom) * .5f, (z0 + z1) * .5f);
        // Block.Overlaps discounts 1 cm on each axis. Add 11 mm per side.
        var size = new Vector3(x1 - x0 + Radius * 2, Top - Bottom, z1 - z0 + Radius * 2);
        if (obstacles.Overlaps(new Block(Part.Hull, center, size + new Vector3(.022f)))) return 0;

        // Height is linear on each half of a 2 m quad. First enclose the rectangle
        // in full grid cells. A shallow vertex inside the rectangle is a hard stop.
        float high = float.NegativeInfinity, inside = high;
        for (int x = (x0 - 2) & ~1; x <= ((x1 + 3) & ~1); x += 2)
        for (int z = (z0 - 2) & ~1; z <= ((z1 + 3) & ~1); z += 2)
        {
            float y = Sample(x, z);
            high = Math.Max(high, y);
            if (x < x0 - Radius || x > x1 + Radius || z < z0 - Radius || z > z1 + Radius) continue;
            if (y >= Bottom) return 0;
            inside = Math.Max(inside, y);
        }
        if (high >= Bottom)
        {
            // A shallow vertex outside the box may not affect it. Check the clipped
            // triangles instead. All intersections with sides lie on a half-metre
            // lattice, including the diagonals x + z = 2k. Maxima occur at vertices.
            high = inside;
            for (float x = x0 - Radius; x <= x1 + Radius; x += .5f)
            {
                high = Math.Max(high, map.Height(x, z0 - Radius));
                high = Math.Max(high, map.Height(x, z1 + Radius));
            }
            for (float z = z0 - Radius; z <= z1 + Radius; z += .5f)
            {
                high = Math.Max(high, map.Height(x0 - Radius, z));
                high = Math.Max(high, map.Height(x1 + Radius, z));
            }
        }
        // Sample() is quantized to centimetres. The barycentric weights at these
        // intersections are multiples of 1/4. Recover exact quarter-centimetres
        // before taking the millimetre floor to avoid a 1 mm JIT rounding difference.
        int quarters = (int)Math.Round((Bottom - (double)high) * 400);
        return Math.Max(0, quarters * 5 / 2);
    }

    int Gap(Cell a, Cell b)
    {
        var key = a.CompareTo(b) < 0 ? (a, b) : (b, a);
        if (clearance.TryGetValue(key, out int mm)) return mm;
        mm = Measure(a, b);
        clearance.Add(key, mm);
        return mm;
    }

    static int Distance((int x, int z) a, (int x, int z) b) => Math.Abs(a.x - b.x) + Math.Abs(a.z - b.z);

    // A* over the measured free space. Tie breaks are stable across runtimes.
    List<Cell> FindPath(Cell start, Cell goal)
    {
        var best = new Dictionary<Cell, (int cost, Cell prev)> { [start] = (0, start) };
        int distance = Distance(start, goal);
        var open = new SortedSet<(int total, int remaining, Cell at)> { (distance, distance, start) };
        while (open.Count != 0)
        {
            var next = open.Min;
            open.Remove(next);
            var (x, z) = next.at;
            int cost = next.total - next.remaining;
            if (best[next.at].cost != cost) continue;
            if (next.at == goal)
            {
                var path = new List<Cell> { goal };
                while (path[path.Count - 1] != start) path.Add(best[path[path.Count - 1]].prev);
                path.Reverse();
                return path;
            }
            foreach (var (dx, dz) in Directions)
            {
                Cell neighbor = (x + dx, z + dz);
                if (best.TryGetValue(neighbor, out var seen) && seen.cost <= cost + Step) continue;
                if (Gap(next.at, neighbor) <= 0) continue;
                int left = Distance(neighbor, goal);
                best[neighbor] = (cost + Step, next.at);
                open.Add((cost + Step + left, left, neighbor));
            }
        }
        throw new InvalidDataException($"No clear passage {start} to {goal}");
    }

    // Connect one new terminal at a time to an already verified one. Any start can
    // then reach every site by concatenating and reversing these static paths.
    public string Verify(TextWriter trace)
    {
        var reached = new bool[points.Count];
        reached[0] = true;
        int steps = 0, tightest = int.MaxValue;
        var witness = new StringBuilder();
        var depths = new StringBuilder();
        var edges = new HashSet<(Cell, Cell)>();
        for (int link = 1; link < points.Count; link++)
        {
            int from = -1, to = -1, best = int.MaxValue;
            for (int i = 0; i < points.Count; i++)
            for (int j = 0; j < points.Count; j++)
            {
                if (!reached[i] || reached[j]) continue;
                int distance = Distance(points[i], points[j]);
                if (distance < best) { best = distance; from = i; to = j; }
            }
            var path = FindPath(points[from], points[to]);
            reached[to] = true;
            steps += path.Count - 1;
            for (int k = 0; k < path.Count; k++)
            {
                var at = path[k];
                var before = path[Math.Max(0, k - 1)];
                int mm = Gap(before, at);
                if (mm <= 0) throw new InvalidDataException("Invalid path reconstruction.");
                if (k > 0) edges.Add(at.CompareTo(before) < 0 ? (at, before) : (before, at));
                tightest = Math.Min(tightest, mm);
                string row = $"{link},{labels[from]},{labels[to]},{k},{at.Item1},{at.Item2}";
                witness.Append(row).Append('\n');
                depths.Append(mm).Append('\n');
                trace.WriteLine($"{row},{mm}");
            }
        }
        if (steps == 0 || !reached.All(p => p)) throw new InvalidDataException("Empty route tree.");
        return $"{map.Hash},{map.Launches.Length},{map.Approaches.Length},{points.Count - 1}," +
               $"{steps},{edges.Count},{tightest},{Digest.Of(witness.ToString())},{Digest.Of(depths.ToString())}";
    }

    public static int Run(string folder, int first, int count, Func<int, WorldSpec> make)
    {
        using var rows = new StreamWriter(Path.Combine(folder, "water.csv"));
        using var issues = new StreamWriter(Path.Combine(folder, "issues.csv"));
        var paths = Directory.CreateDirectory(Path.Combine(folder, "passages"));
        rows.WriteLine("case,seed,size,hash,launches,approaches,links,steps,distinct_edges,min_clearance_mm,trace_hash,clearance_hash,result");
        issues.WriteLine("case,seed,detail");
        int failed = 0;
        for (int i = first; i < first + count; i++)
        {
            WorldSpec spec = make(i);
            string prefix = $"{i},{spec.Seed},{spec.Size}";
            try
            {
                var generated = WorldMap.Create(spec);
                var world = WorldMap.Decode(generated.Encode(), generated.Hash);
                if (i == first) CheckBarrier(world);
                var probe = new Waterways(world);
                using var trace = new StreamWriter(Path.Combine(paths.FullName, $"{i:D4}.csv"));
                trace.WriteLine("link,from,to,step,x,z,clearance_mm");
                string report = probe.Verify(trace);
                rows.WriteLine($"{prefix},{report},pass");
            }
            catch (Exception ex)
            {
                issues.WriteLine($"{i},{spec.Seed},{ex.GetType().Name} {ex.Message.Replace(',', ' ').Replace('\n', ' ').Replace('\r', ' ')}");
                rows.WriteLine($"{prefix},,,,,,,,,,FAIL");
                failed++;
            }
        }
        Console.WriteLine($"W02-R water cases={count} failed={failed} first={first}");
        return failed == 0 ? 0 : 1;
    }

    static void CheckBarrier(WorldMap world)
    {
        var probe = new Waterways(world);
        var start = probe.points[0];
        foreach (var (dx, dz) in Directions)
        {
            Cell end = (start.Item1 + dx, start.Item2 + dz);
            if (probe.Measure(start, end) <= 0) continue;
            var center = new Vector3(start.Item1 + dx / 2, 0, start.Item2 + dz / 2);
            probe.obstacles.Add(new Block(Part.Hull, center, new Vector3(.2f)));
            if (probe.Measure(start, start) <= 0 || probe.Measure(end, end) <= 0 || probe.Measure(start, end) != 0)
                throw new InvalidDataException("Mid-segment obstacle not distinguished from endpoints.");
            return;
        }
        throw new InvalidDataException("No clear edge for the barrier control.");
    }
}
