using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using Vorne.Domain;
using Object = UnityEngine.Object;

namespace Vorne.EditorTools.Diving
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static partial class DiveKit
    {
        internal const string Root = "Assets/Vorne/Art/DiveKit/Generated/";
        const string Surface = "M_DiveKit";
        const float Tolerance = .0001f; // 0.1 mm, in project metres.

        // The wearable pair is a single catalog item. There is deliberately no runtime registration.
        static readonly (string Key, Item Item, string[] Sockets)[] Parts =
        {
            ("Mask", Item.Mask, new[] {"Bridge", "Face", "EyeL", "EyeR"}),
            ("FinL", Item.Fins, new[] {"AnkleL", "Heel", "Toe", "Tip"}),
            ("FinR", Item.Fins, new[] {"AnkleR", "Heel", "Toe", "Tip"}),
            ("Tank", Item.Tank, new[] {"Back", "Valve", "Regulator", "Carry", "Base"}),
            ("Lamp", Item.Lamp, new[] {"Grip", "Beam", "Switch", "Loop"})
        };

        // Authored JSON sidecars use Blender coordinates in metres.
#pragma warning disable 0649
        [Serializable] sealed class Part
        {
            public int schema, item;
            public string asset;
            public Geometry[] models;
            public Marker[] markers;
            public Volume[] volumes;
            public string Name => "DIVE_" + asset;
        }

        [Serializable] sealed class Geometry
        {
            public int triangles, vertices;
            public float[] min, max;
        }

        [Serializable] sealed class Marker
        {
            public string name;
            public float[] position;
        }

        [Serializable] sealed class Volume
        {
            public string name;
            public float[] position, size;
        }
#pragma warning restore 0649

        static T Load<T>(string file) where T : Object
        {
            T item = AssetDatabase.LoadAssetAtPath<T>(Root + file);
            if (!item) throw new BuildFailedException("Missing DiveKit asset " + file);
            return item;
        }

        static void Require(bool ok, string detail)
        {
            if (!ok) throw new BuildFailedException("A01-D | " + detail);
        }

        // In Unity, FBX -Z forward / Y up converts Blender (x,y,z) to (-x,z,-y).
        // Keep a positive scale and the original face winding. All side names refer to the wearer.
        static Vector3 Position(float[] p) => new Vector3(-p[0], p[2], -p[1]);
        static Vector3 Size(float[] p) => new Vector3(p[0], p[2], p[1]);

        static Part Read(string key)
        {
            var definition = Parts.Single(x => x.Key == key);
            var part = JsonUtility.FromJson<Part>(Load<TextAsset>("DIVE_" + key + ".json").text);
            Require(part != null && part.asset == key && part.schema == 1, key + " schema");
            Require(part.item == (int)definition.Item, key + " catalog ID");
            Require(part.models?.Length == 3 && part.volumes?.Length == (key == "Tank" ? 3 : 2)
                && part.volumes.Select(v => v.name).Distinct().Count() == part.volumes.Length, key + " parts");
            Require(part.markers != null && part.markers.Select(x => x.name)
                .SequenceEqual(definition.Sockets.Select(s => "SOCK_" + s)), key + " attachment list");
            foreach (var marker in part.markers)
                Require(marker.position?.Length == 3 && Position(marker.position).sqrMagnitude < 1, key + " marker");
            foreach (var volume in part.volumes)
                Require(volume.position?.Length == 3 && volume.size?.Length == 3 &&
                    volume.size.All(x => x > 0 && x < 1) && volume.name.StartsWith("COL_", StringComparison.Ordinal),
                    key + " fit volume");
            for (int i = 0; i < 3; ++i)
            {
                var lod = part.models[i];
                Require(lod.triangles > 0 && lod.vertices > 0 && lod.min.Length == 3 && lod.max.Length == 3 &&
                    (i == 0 || lod.triangles < part.models[i - 1].triangles), key + " invalid LOD" + i);
            }
            return part;
        }

        static Transform SourceNode(GameObject model, string name)
        {
            var matches = model.GetComponentsInChildren<Transform>(true).Where(t => t.name == name).ToArray();
            Require(matches.Length == 1, model.name + " missing or duplicate " + name);
            return matches[0];
        }
    }
}
