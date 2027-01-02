#if UNITY_6000_0_OR_NEWER && VORNE_QA && !UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using Vorne.Domain;

// Staged only in a disposable QA checkout. Run before VorneApp starts its clock.
// The unmodified client and server scenes still boot and exercise their usual probes.
internal static class PlayerMapCheck
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Check()
    {
        string[] args = Environment.GetCommandLineArgs();
        if (!args.Contains("-verifyLocalMaps")) return;
        int n = Array.IndexOf(args, "-vorneData");
        if (n < 0 || n + 1 >= args.Length || !Path.IsPathRooted(args[n + 1]))
            throw new InvalidDataException("Expected private QA data path.");
        string folder = Path.Combine(args[n + 1], "compare");
        string[] maps = Directory.GetFiles(folder, "*.bin").OrderBy(p => p, StringComparer.Ordinal).ToArray();
        if (maps.Length == 0 || maps.Length > 100) throw new InvalidDataException("Expected 1..100 maps.");
        using var rows = new StreamWriter(File.Open(Path.Combine(folder, "player.csv"), FileMode.CreateNew));
        rows.WriteLine("case,seed,manifest,loaded,vertices");
        foreach (string path in maps)
        {
            string key = Path.GetFileNameWithoutExtension(path);
            int i = int.Parse(key, CultureInfo.InvariantCulture);
            if (i < 0 || i > 9999 || key != i.ToString("D4") || new FileInfo(path).Length > WorldMap.ManifestLimit)
                throw new InvalidDataException("Unexpected case or size.");
            var bytes = File.ReadAllBytes(path);
            var fixedMap = WorldMap.Decode(bytes, File.ReadAllText(path + ".sha256"));
            if (!bytes.SequenceEqual(fixedMap.Encode())) throw new InvalidDataException("Changed map data.");
            var generated = WorldMap.Create(fixedMap.Spec);
            var grid = Exchange.Grid(fixedMap);
            using (var writer = new BinaryWriter(File.Open(Path.Combine(folder, key + ".cm"), FileMode.CreateNew)))
            {
                writer.Write(fixedMap.Hash);
                foreach (short h in grid) writer.Write(h);
            }
            rows.WriteLine(FormattableString.Invariant($"{i},{fixedMap.Spec.Seed},{generated.Hash},{fixedMap.Hash},{grid.Length}"));
            rows.Flush();
        }
#if UNITY_SERVER
        const string role = "server";
#else
        const string role = "client";
#endif
        Debug.Log($"W02-R maps {role} {maps.Length}");
    }
}
#endif
