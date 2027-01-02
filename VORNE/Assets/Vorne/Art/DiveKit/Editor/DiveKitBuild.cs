using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object = UnityEngine.Object;

namespace Vorne.EditorTools.Diving
{
    public static partial class DiveKit
    {
        // At LOD bias 1 and 1080p the transitions are near 205, 69 and 10 pixels.
        static float Threshold(int level) => level == 0 ? .19f : level == 1 ? .064f : .009f;

        [MenuItem("VORNE/Art/DiveKit/Rebuild prefabs from FBX")]
        public static void Build()
        {
            var surface = MakeSurface();
            foreach (var def in Parts) Assemble(Read(def.Key), surface);
            Verify();
        }

        static Material MakeSurface()
        {
            string path = Root + Surface + ".mat";
            var shader = Shader.Find("HDRP/Lit");
            Require(shader, "HDRP/Lit is unavailable");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(shader) {name = Surface};
                AssetDatabase.CreateAsset(mat, path);
            }

            mat.shader = shader;
            mat.SetFloat("_SurfaceType", 0);
            mat.SetFloat("_MaterialID", 1);
            mat.SetFloat("_AlphaCutoffEnable", 0);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseColorMap", Load<Texture2D>("Dive_Base.png"));
            mat.SetTextureScale("_BaseColorMap", Vector2.one);
            mat.SetTextureOffset("_BaseColorMap", Vector2.zero);
            mat.SetTexture("_NormalMap", Load<Texture2D>("Dive_Normal.png"));
            mat.SetFloat("_NormalMapSpace", 0);
            mat.SetFloat("_NormalScale", 1);
            mat.SetTexture("_MaskMap", Load<Texture2D>("Dive_Mask.png"));
            foreach (string key in new[] {"Metallic", "AO", "Smoothness"})
            {
                mat.SetFloat("_" + key + "RemapMin", 0);
                mat.SetFloat("_" + key + "RemapMax", 1);
            }
            mat.enableInstancing = true;
            Require(HDMaterial.ValidateMaterial(mat), "HDRP/Lit validation failed");
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssetIfDirty(mat);
            return mat;
        }

        static GameObject Child(GameObject root, string name, Vector3 position)
        {
            var child = new GameObject(name);
            child.transform.SetParent(root.transform, false);
            child.transform.localPosition = position;
            return child;
        }

        static void Assemble(Part part, Material surface)
        {
            var source = Load<GameObject>(part.Name + ".fbx");
            string path = Root + part.Name + ".prefab";
            // Unique child names let Unity retain local file IDs when saving over an existing prefab.
            var root = new GameObject(part.Name);
            try
            {
                var levels = new LOD[3];
                for (int i = 0; i < levels.Length; ++i)
                {
                    var node = SourceNode(source, part.Name + "_LOD" + i);
                    var child = Child(root, node.name, Vector3.zero);
                    child.AddComponent<MeshFilter>().sharedMesh = node.GetComponent<MeshFilter>().sharedMesh;
                    var renderer = child.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = surface;
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                    renderer.receiveShadows = true;
                    renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
                    renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
                    levels[i] = new LOD(Threshold(i), new Renderer[] {renderer});
                }
                var group = root.AddComponent<LODGroup>();
                group.SetLODs(levels);
                group.RecalculateBounds();
                foreach (var marker in part.markers)
                {
                    var node = SourceNode(source, marker.name);
                    Child(root, marker.name, node.localPosition);
                }
                // Inert fit references for the integrator. Only server data determines collision.
                foreach (var volume in part.volumes)
                {
                    var child = Child(root, volume.name, Position(volume.position));
                    child.layer = Physics.IgnoreRaycastLayer;
                    var fit = child.AddComponent<BoxCollider>();
                    fit.enabled = false;
                    fit.isTrigger = true;
                    fit.size = Size(volume.size);
                }
                PrefabUtility.SaveAsPrefabAsset(root, path, out bool ok);
                Require(ok, "could not save " + part.Name);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
