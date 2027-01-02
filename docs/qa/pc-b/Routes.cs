using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using Vorne.Domain;

// Run the identical route script against the domain sources or the Unity-built assembly.
internal static class Routes
{
    static WorldSpec Case(int i)
    {
        int[] edge = { 731, 0, 1, -1, int.MinValue, int.MaxValue, 662005515, 404, 9031 };
        int[] size = { 1000, 1002, 1498, 1500, 1898, 1900, 2498, 2500, 3000 };
        int seed = i < edge.Length ? edge[i] : unchecked((int)(0x79420151u + 2654435761u * (uint)i));
        var s = WorldSpec.Default(seed, size[i % size.Length]);
        if (i == 0) return s;
        var rng = new SeedStream(seed, "W02-R");
        s.Depth = i == 1 ? 20 : i == 2 ? 60 : 20 + rng.Index(41);
        s.Vegetation = i == 1 ? 25 : i == 2 ? 180 : 25 + rng.Index(156);
        s.Channel = 25 + rng.Index(13);
        s.WaterPercent = 75 + rng.Index(7);
        s.MinorSites = 2 + rng.Index(9);
        if (s.Size >= 1900) s.Districts = 1 + rng.Index(3);
        return s;
    }

    static int Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (args.Length == 5 && args[0] == "--exchange")
        {
            Exchange.Run(args[1], args[2], args[3], args[4] == "terrain", Case);
            return 0;
        }
        bool water = args.Length == 4 && args[3] == "--water";
        int first = 0;
        if (args.Length < 2 || (args.Length > 3 && !water) || !int.TryParse(args[1], out int count) ||
            count < 9 || count > 10000 || (args.Length >= 3 && !int.TryParse(args[2], out first)) ||
            first < 0 || first > 10000 - count)
            throw new ArgumentException("Expected output, count (9..10000) and optional first index within 0..9999.");
        string folder = args[0];
        if (Directory.Exists(folder)) throw new IOException("Output directory already exists.");
        Directory.CreateDirectory(folder);
        if (water) return Waterways.Run(folder, first, count, Case);
        using var rows = new StreamWriter(Path.Combine(folder, "routes.csv"));
        using var errors = new StreamWriter(Path.Combine(folder, "issues.csv"));
        using var trace = new StreamWriter(Path.Combine(folder, "dive.csv"));
        rows.WriteLine("case,seed,size,islands,depth,density,water,channel,minor,districts,hash,starts,supplies,launches,ladders,dives,max_under_ticks,result,create_ms,allocated_bytes");
        errors.WriteLine("case,seed,stage,detail");
        trace.WriteLine("site,tick,x,y,z,head_y,under");
        int failed = 0;
        var clock = new Stopwatch();
        for (int i = first; i < first + count; ++i)
        {
            WorldSpec s = Case(i);
            int issues = 0;
            void Issue(string step, string detail)
            {
                issues++;
                errors.WriteLine($"{i},{s.Seed},{step},{detail.Replace(',', ' ').Replace('\r', ' ').Replace('\n', ' ')}");
            }
            rows.Write($"{i},{s.Seed},{s.Size},{s.IslandCount},{s.Depth},{s.Vegetation},{s.WaterPercent},{s.Channel},{s.MinorSites},{s.Districts},");
            string hash = "";
            long bytes = 0;
            var test = new Crossing(Issue, i == 0 ? trace : null);
            try
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                clock.Restart();
                WorldMap map = WorldMap.Create(s);
                clock.Stop();
                bytes = GC.GetAllocatedBytesForCurrentThread() - before;
                hash = map.Hash;
                var loaded = WorldMap.Decode(map.Encode(), hash);
                if (!map.Encode().SequenceEqual(loaded.Encode())) Issue("load", "round trip");
                if (WorldMap.Create(s).Hash != hash) Issue("rerun", "manifest changed");
                test.Run(loaded);
            }
            catch (Exception ex)
            {
                clock.Stop();
                Issue("exception", ex.GetType().Name + " " + ex.Message);
            }
            if (issues > 0) failed++;
            rows.WriteLine($"{hash},{test.Summary},{(issues == 0 ? "pass" : "FAIL")},{clock.Elapsed.TotalMilliseconds:F3},{bytes}");
        }
        Console.WriteLine($"W02-R cases={count} failed={failed} first={first}");
        return failed == 0 ? 0 : 1;
    }
}

internal sealed class Crossing
{
    readonly Action<string, string> issue;
    readonly TextWriter trace;
    WorldMap map;
    Obstacles geometry;
    Motion body;
    int starts, supplies, launches, ladders, dives, maxUnder;
    public string Summary => $"{starts},{supplies},{launches},{ladders},{dives},{maxUnder}";

    public Crossing(Action<string, string> issue, TextWriter trace)
    {
        this.issue = issue;
        this.trace = trace;
    }

    public void Run(WorldMap world)
    {
        map = world;
        geometry = new Obstacles(map);
        for (int i = 0; i < map.Starts.Length; ++i) Beach(i);
        for (int i = 0; i < map.Sites.Length; ++i)
        {
            Site site = map.Sites[i];
            Point approach = map.Approaches[i];
            if (map.Height(approach.X, approach.Z) >= -1 ||
                geometry.Clip(approach.X, approach.Z, -1, 1.8f, 1.5f, out _, out _))
                issue("approach", $"{i} {site.Kind} {approach}");
            if (site.Surface < 0) Dive(site);
            else Board(site);
        }
        if (dives != 2) issue("dives", $"expected two return trips, got {dives}");
    }

    void Tick(InputFrame frame) => Travel.Move(map, geometry, ref body, frame);
    float Distance(Point at) => at.Distance(body.Feet.X, body.Feet.Z);
    static Vector3 Position(Point p, float y) => new Vector3(p.X, y, p.Z);
    void Steer(Point at, Key keys = 0)
    {
        Tick(new InputFrame { Z = 1, Yaw = Protocol.Face(body.Feet, Position(at, 0)), Buttons = keys });
    }

    // Try a straight line and then a short dogleg on either side of a resource or rock.
    // These are reproducible witness paths. An unsuccessful route needs manual review.
    bool Walk(Point start, Point end, Func<bool> reached, bool dry = false)
    {
        float bearing = Protocol.Face(Position(start, 0), Position(end, 0)) * Protocol.Rad;
        float length = start.Distance(end.X, end.Z);
        foreach (float offset in new[] { 0f, 3f, -3f, 6f, -6f })
        {
            body = new Motion { Feet = Position(start, map.Height(start.X, start.Z)), Mode = Posture.Ground };
            Point turn = start.Offset(bearing, Math.Min(8, length * .5f)).Offset(bearing + 1.57079633f, offset);
            bool bending = offset != 0;
            Vector3 last = body.Feet;
            for (int t = 0; t < 120 + 10 * length; ++t)
            {
                if (dry && body.Is(Posture.Swim)) break;
                if (reached()) return true;
                if (Distance(turn) < .25f) bending = false;
                Steer(bending ? turn : end);
                if (t % 25 != 24) continue;
                if (Vector3.Distance(last, body.Feet) < .2f) break;
                last = body.Feet;
            }
        }
        return false;
    }

    void Beach(int i)
    {
        Point spawn = map.Starts[i], launch = map.Launches[i];
        float h = map.Height(spawn.X, spawn.Z);
        if (h <= 0 || !map.Protected(spawn.X, spawn.Z) ||
            geometry.Clip(spawn.X, spawn.Z, h + .05f, h + Travel.Stand, Travel.Radius, out _, out _))
            issue("start", $"{i} {spawn}");
        else starts++;

        foreach (var kind in new[] { Source.Tree, Source.Stone, Source.Fruit, Source.Spring })
        {
            bool found = false;
            foreach (Node n in map.Nodes)
            {
                if (n.Kind != kind || spawn.Distance2(n.X, n.Z) >= 625) continue;
                Vector3 target = Simulation.Target(n);
                if (!Walk(spawn, n.At, () => !body.Is(Posture.Swim) && body.Is(Posture.Ground) &&
                        Vector3.Distance(body.Eye, target) < 3.4f && geometry.Visible(body.Eye, target, -n.Id), dry: true))
                    continue;
                found = true;
                supplies++;
                break;
            }
            if (!found) issue("supply", $"{i} {kind} {spawn} stopped {body.Feet}");
        }
        if (map.Height(launch.X, launch.Z) < -1 &&
            Walk(spawn, launch, () => Distance(launch) < .45f && body.Is(Posture.Swim)))
            launches++;
        else issue("launch", $"{i} {spawn} to {launch} stopped {body.Feet}");
    }

    void Board(Site site)
    {
        int tested = 0;
        foreach (Block local in SiteKit.Template(site.Kind))
        {
            if (local.Part != Part.Ladder) continue;
            tested++;
            Block ladder = local.In(site);
            Vector3 center = ladder.Center;
            var outward = ladder.Size.Z < ladder.Size.X
                ? Vector3.UnitZ * Math.Sign(center.Z - site.Center.Z)
                : Vector3.UnitX * Math.Sign(center.X - site.Center.X);
            Vector3 entry = new Vector3(center.X, -1.37f, center.Z) + outward * 2;
            body = new Motion { Feet = entry, Mode = Posture.Swim };
            var towards = new InputFrame { Z = 1, Yaw = Protocol.Face(entry, entry - outward) };
            bool climbed = false, landed = false;
            for (int t = 0; t < 150; t++)
            {
                Tick(towards);
                climbed |= body.Is(Posture.Climbing);
                if (climbed && body.Is(Posture.Ground) && Math.Abs(body.Feet.Y - site.Surface) < .06f &&
                    Vector3.Dot(body.Feet - center, outward) < -.45f) { landed = true; break; }
            }
            var back = new InputFrame { Z = 1, Yaw = Protocol.Angle(towards.Yaw + 180) };
            for (int t = 0; landed && t < 80 && !body.Is(Posture.Swim); t++) Tick(back);
            if (landed && body.Is(Posture.Swim) && Vector3.Dot(body.Feet - center, outward) > .5f)
                ladders++;
            else issue("ladder", $"{site.Kind} local={local.Center} turn={site.Turn} climbed={climbed} landed={landed} feet={body.Feet}");
        }
        if (tested == 0) issue("entrance", site.Kind.ToString());
    }

    void Dive(Site site)
    {
        Node cache = map.Nodes.Single(n => n.Kind == Source.DeepCache && n.At.Distance(site.Center.X, site.Center.Z) < site.Radius);
        Vector3 target = Simulation.Target(cache);
        Point entry = site.Local(0, -site.Radius + 1);
        Point inside = site.Local(0, 2.5f);
        body = new Motion { Feet = Position(entry, -1.37f), Mode = Posture.Swim };
        int phase = 0, under = 0;
        for (int tick = 0; tick < 900; ++tick)
        {
            if (phase == 0 && body.Feet.Y < site.Surface + .6f) phase = 1;
            if (phase == 1 && Distance(inside) < .2f) phase = 2;
            if (phase == 2 && Vector3.Distance(body.Eye, target) < 3.4f && geometry.Visible(body.Eye, target)) phase = 3;
            if (phase == 3 && Distance(inside) < .2f) phase = 4;
            if (phase == 4 && Distance(entry) < .2f) phase = 5;
            if (phase == 5 && !body.Is(Posture.Under) && body.Eye.Y > .05f && Distance(entry) < .4f)
            {
                dives++;
                maxUnder = Math.Max(maxUnder, under);
                return;
            }
            if (phase == 0) Tick(new InputFrame { Buttons = Key.Crouch });
            else if (phase == 5) Tick(new InputFrame { Buttons = Key.Jump });
            else Steer(phase == 4 ? entry : phase == 2 ? cache.At : inside,
                       body.Feet.Y > site.Surface + .65f ? Key.Crouch : 0);
            if (body.Is(Posture.Under)) under++;
            if (trace != null)
                trace.WriteLine($"{site.Kind},{tick},{body.Feet.X:F3},{body.Feet.Y:F3},{body.Feet.Z:F3},{body.Eye.Y:F3},{(body.Is(Posture.Under) ? 1 : 0)}");
        }
        issue("dive", $"{site.Kind} phase={phase} stopped {body.Feet}");
    }
}
