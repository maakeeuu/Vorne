using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Vorne.EditorTools.Diving
{
    public static partial class DiveKit
    {
        [MenuItem("VORNE/Art/DiveKit/Verify")]
        public static void Verify()
        {
            var rows = new List<string> {"model,item,lod,screen_height,triangles,vertices,mesh_bytes,dimensions_mm_x,y,z,sockets,fit_boxes"};
            CheckAssets(rows);
            string folder = Environment.GetEnvironmentVariable("VORNE_DIVE_REPORTS");
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
                File.WriteAllLines(Path.Combine(folder, "Import.csv"), rows);
            }
            Debug.Log("A01-D VERIFIED 5 prefabs, 15 LOD meshes, 21 sockets, 11 disabled fit boxes, 4 icons, 1 HDRP/Lit atlas");
        }

        internal static void CheckAssets(List<string> rows = null)
        {
            var surface = Load<Material>(Surface + ".mat");
            CheckSurface(surface);
            foreach (var def in Parts) CheckPrefab(Read(def.Key), surface, rows);
            foreach (string key in new[] {"Mask", "Fins", "Tank", "Lamp"}) CheckTexture("ICN_" + key);
        }

        static Texture2D CheckTexture(string name)
        {
            string file = name + ".png";
            var map = Load<Texture2D>(file);
            var imp = AssetImporter.GetAtPath(Root + file) as TextureImporter;
            bool icon = name.StartsWith("ICN_", StringComparison.Ordinal);
            bool normal = name == "Dive_Normal", mask = name == "Dive_Mask";
            int size = icon ? 512 : 2048;
            var expected = icon ? TextureImporterType.Sprite :
                normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            Require(imp && imp.textureType == expected && !imp.isReadable && imp.sRGBTexture == (!mask && !normal)
                && imp.mipmapEnabled && imp.maxTextureSize == size && imp.wrapMode == TextureWrapMode.Clamp
                && map.width == size && map.height == size && map.mipmapCount > 1, name + " texture settings");
            var platform = imp.GetPlatformTextureSettings("Standalone");
            Require(platform.overridden && platform.format == (normal ? TextureImporterFormat.BC5 : TextureImporterFormat.BC7)
                && platform.maxTextureSize == size, name + " Standalone encoding");
            if (mask || icon)
                Require(imp.DoesSourceTextureHaveAlpha() && imp.alphaSource == TextureImporterAlphaSource.FromInput
                    && imp.alphaIsTransparency == icon, name + " alpha");
            if (icon)
                Require(Load<Sprite>(file).texture == map && imp.spriteImportMode == SpriteImportMode.Single, name + " sprite");
            if (normal)
                Require(!imp.convertToNormalmap && !imp.flipGreenChannel, name + " tangent space");
            return map;
        }

        static void CheckSurface(Material surface)
        {
            Require(surface.shader && surface.shader.name == "HDRP/Lit" && surface.GetFloat("_MaterialID") == 1
                && surface.enableInstancing
                && surface.GetFloat("_SurfaceType") == 0 && surface.GetFloat("_AlphaCutoffEnable") == 0
                && surface.GetFloat("_NormalMapSpace") == 0 && surface.GetFloat("_NormalScale") == 1
                && surface.GetColor("_BaseColor") == Color.white && surface.GetTextureScale("_BaseColorMap") == Vector2.one
                && surface.GetTextureOffset("_BaseColorMap") == Vector2.zero, "HDRP/Lit surface");
            Require(surface.GetTexture("_BaseColorMap") == CheckTexture("Dive_Base")
                && surface.GetTexture("_MaskMap") == CheckTexture("Dive_Mask")
                && surface.GetTexture("_NormalMap") == CheckTexture("Dive_Normal"), "atlas bindings");
            foreach (string key in new[] {"Metallic", "AO", "Smoothness"})
                Require(surface.GetFloat("_" + key + "RemapMin") == 0 && surface.GetFloat("_" + key + "RemapMax") == 1,
                    key + " remap clips the authored range");
            foreach (string keyword in new[] {"_MASKMAP", "_NORMALMAP", "_NORMALMAP_TANGENT_SPACE"})
                Require(surface.IsKeywordEnabled(keyword), keyword + " disabled");
        }

        static void Pose(Transform node, Vector3 position)
        {
            Require(Vector3.Distance(node.localPosition, position) <= Tolerance && node.localScale == Vector3.one &&
                Quaternion.Angle(node.localRotation, Quaternion.identity) < .01f, node.name + " pose");
        }

        static void CheckPrefab(Part part, Material surface, List<string> rows)
        {
            string name = part.Name;
            var prefab = Load<GameObject>(name + ".prefab");
            var model = Load<GameObject>(name + ".fbx");
            var importer = (ModelImporter)AssetImporter.GetAtPath(Root + name + ".fbx");
            Require(!importer.isReadable && !importer.importAnimation && !importer.addCollider &&
                importer.importNormals == ModelImporterNormals.Import &&
                importer.importTangents == ModelImporterTangents.CalculateMikk, name + " FBX settings");
            Pose(prefab.transform, Vector3.zero);
            Pose(model.transform, Vector3.zero);
            Require(prefab.name == name && prefab.activeSelf &&
                PrefabUtility.GetPrefabAssetType(prefab) == PrefabAssetType.Regular, name + " prefab");
            foreach (var node in prefab.GetComponentsInChildren<Transform>(true))
                Require(node.gameObject.activeSelf && GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject) == 0,
                    name + " inactive object or missing script");
            if (part.asset == "Mask")
                Require(SourceNode(prefab, "SOCK_EyeL").localPosition.x < 0 &&
                    SourceNode(prefab, "SOCK_EyeR").localPosition.x > 0, name + " eye order");
            if (part.asset == "Lamp") Require(SourceNode(prefab, "SOCK_Beam").localPosition.z > 0, name + " beam");
            if (part.asset.StartsWith("Fin", StringComparison.Ordinal))
                Require(SourceNode(prefab, "SOCK_Tip").localPosition.z > .5f &&
                    SourceNode(prefab, "SOCK_Heel").localPosition.z < 0, name + " foot axis");
            var group = prefab.GetComponent<LODGroup>();
            Require(group && group.enabled && group.lodCount == 3 && group.size > 0 &&
                prefab.transform.childCount == 3 + part.markers.Length + part.volumes.Length &&
                prefab.GetComponentsInChildren<Renderer>(true).Length == 3 &&
                prefab.GetComponentsInChildren<Collider>(true).Length == part.volumes.Length &&
                prefab.GetComponentsInChildren<Component>(true).All(c => c && !(c is MonoBehaviour)), name + " hierarchy");
            var levels = group.GetLODs();
            for (int i = 0; i < levels.Length; ++i)
            {
                string key = name + "_LOD" + i;
                var source = SourceNode(model, key);
                var node = SourceNode(prefab, key);
                Pose(source, Vector3.zero);
                Pose(node, Vector3.zero);
                var renderer = node.GetComponent<MeshRenderer>();
                var level = levels[i];
                Require(node.parent == prefab.transform && renderer && renderer.enabled && renderer.sharedMaterials.Length == 1 &&
                    renderer.sharedMaterial == surface && level.renderers.Length == 1 && level.renderers[0] == renderer
                    && Mathf.Approximately(level.screenRelativeTransitionHeight, Threshold(i)), key + " renderer");
                var mesh = node.GetComponent<MeshFilter>().sharedMesh;
                var spec = part.models[i];
                Require(mesh && mesh == source.GetComponent<MeshFilter>().sharedMesh && !mesh.isReadable &&
                    mesh.subMeshCount == 1 && mesh.GetTopology(0) == MeshTopology.Triangles &&
                    mesh.GetIndexCount(0) == 3 * spec.triangles && mesh.vertexCount >= spec.vertices, key + " topology");
                Vector3 a = Position(spec.min), b = Position(spec.max);
                var bounds = mesh.bounds;
                Require(Vector3.Distance(bounds.min, Vector3.Min(a, b)) <= Tolerance &&
                    Vector3.Distance(bounds.max, Vector3.Max(a, b)) <= Tolerance, key + " extents");
                long bytes = CheckVertexData(mesh, part.asset);
                var size = bounds.size * 1000;
                rows?.Add(string.Format(CultureInfo.InvariantCulture,
                    "{0},{1},{2},{3},{4},{5},{6},{7:F3},{8:F3},{9:F3},{10},{11}",
                    name, part.item, i, Threshold(i), spec.triangles, mesh.vertexCount, bytes,
                    size.x, size.y, size.z, part.markers.Length, part.volumes.Length));
            }

            foreach (var marker in part.markers)
            {
                var point = Position(marker.position);
                Pose(SourceNode(model, marker.name), point);
                var socket = SourceNode(prefab, marker.name);
                Require(socket.parent == prefab.transform, name + " nested socket");
                Pose(socket, point);
            }
            foreach (var volume in part.volumes)
            {
                var node = SourceNode(prefab, volume.name);
                Pose(node, Position(volume.position));
                var fit = node.GetComponent<BoxCollider>();
                Require(node.parent == prefab.transform && fit && !fit.enabled && fit.isTrigger &&
                    node.gameObject.layer == Physics.IgnoreRaycastLayer && fit.center == Vector3.zero &&
                    Vector3.Distance(fit.size, Size(volume.size)) <= Tolerance, name + " " + volume.name);
            }
        }

        // The two blades share one atlas, with an independent 384 x 1024 trim per foot.
        // Require the full padded span on every LOD and reject a stale or swapped FBX.
        static void CheckBladeUVs(NativeArray<Vector2> uv, bool left, string key)
        {
            const float size = 2048, width = 384, pad = 12;
            float start = left ? width : 0;
            Vector2 min = new Vector2(size, size), max = Vector2.zero;
            for (int i = 0; i < uv.Length; ++i)
            {
                Vector2 p = uv[i] * size;
                if (p.y < size / 2 || p.x >= width * 2) continue;
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            Require(Vector2.Distance(min, new Vector2(start + pad, size / 2 + pad)) < 1f &&
                Vector2.Distance(max, new Vector2(start + width - pad, size - pad)) < 1f, key + " blade UVs");
        }

        // Editor-only readback. The imported meshes keep Read/Write disabled in the player.
        static long CheckVertexData(Mesh mesh, string asset)
        {
            using var data = MeshUtility.AcquireReadOnlyMeshData(mesh);
            var source = data[0];
            int count = source.vertexCount;
            using var normals = new NativeArray<Vector3>(count, Allocator.Temp);
            using var tangents = new NativeArray<Vector4>(count, Allocator.Temp);
            using var uv = new NativeArray<Vector2>(count, Allocator.Temp);
            source.GetNormals(normals);
            source.GetTangents(tangents);
            for (int j = 0; j < 2; ++j)
            {
                Require(source.HasVertexAttribute(j == 0 ? VertexAttribute.TexCoord0 : VertexAttribute.TexCoord1),
                    mesh.name + " missing UV" + j);
                source.GetUVs(j, uv);
                if (j == 0 && (asset == "FinL" || asset == "FinR"))
                    CheckBladeUVs(uv, asset == "FinL", mesh.name);
                for (int i = 0; i < count; ++i)
                {
                    if (!(uv[i].x >= -.001f && uv[i].x <= 1.001f && uv[i].y >= -.001f && uv[i].y <= 1.001f))
                        Require(false, mesh.name + " UV" + j + " outside atlas at " + i);
                }
            }
            for (int i = 0; i < count; ++i)
            {
                Vector3 n = normals[i], t = tangents[i];
                if (!(Mathf.Abs(n.sqrMagnitude - 1) < .01f && Mathf.Abs(t.sqrMagnitude - 1) < .01f &&
                      Mathf.Abs(Vector3.Dot(n, t)) < .01f && Mathf.Abs(tangents[i].w) == 1))
                    Require(false, mesh.name + " tangent frame at " + i + " n=" + n + " t=" + tangents[i]);
            }
            long bytes = mesh.GetIndexCount(0) * (mesh.indexFormat == IndexFormat.UInt16 ? 2L : 4L);
            for (int i = 0; i < mesh.vertexBufferCount; ++i) bytes += mesh.GetVertexBufferStride(i) * count;
            return bytes;
        }
    }
}
