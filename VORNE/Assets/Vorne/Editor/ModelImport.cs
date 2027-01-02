using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.AssetImporters;
using Vorne.Domain;

namespace Vorne.EditorTools
{
    // Geometry is evaluated in Blender. Source coordinates (x,-z,y) return
    // to (x,y,z) on export. Metres, identity transform, no axis correction.
    [ScriptedImporter(1,"vmesh")]
    public sealed class ModelImport:ScriptedImporter
    {
        public const string Root="Assets/Vorne/Art";
        public const string Materials=Root+"/Materials/";
        public const string Models=Root+"/Models/";

        static string Label(BinaryReader r)
        {
            string s=r.Text(100);
            if(!Protocol.IsLabel(s,100)||s.Contains("."))throw new InvalidDataException("Model key");
            return s;
        }

        static Vector3 Position(BinaryReader r)
        {
            Vector3 p=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            if(!(p.sqrMagnitude<900*900))throw new InvalidDataException("Coordinate");
            return p;
        }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            string name=Path.GetFileNameWithoutExtension(ctx.assetPath);
            using var raw=File.OpenRead(ctx.assetPath);
            using var data=new GZipStream(raw,CompressionMode.Decompress);
            using var r=new BinaryReader(data,Protocol.Utf8);
            if(r.ReadUInt32()!=0x31454D56)throw new InvalidDataException("VME1");
            var root=new GameObject(name);
            var group=root.AddComponent<LODGroup>();
            var levels=new LOD[3];
            var distances=new float[3];
            float last=1;
            for(int i=0;i<3;i++)
            {
                distances[i]=r.ReadSingle();
                if(!(distances[i]>=0 && distances[i]<last))throw new InvalidDataException("LOD levels");
                last=distances[i];
            }
            int previous=int.MaxValue;
            var dependencies=new HashSet<string>();
            for(int level=0;level<3;level++)
            {
                string key=name+"_LOD"+level;
                int n=r.Count(1000000);
                if(n<3)throw new InvalidDataException("Vertex count");
                var positions=new Vector3[n];var normals=new Vector3[n];var uv=new Vector2[n];
                for(int i=0;i<n;i++)
                {
                    positions[i]=Position(r);normals[i]=Position(r);
                    uv[i]=new Vector2(r.ReadSingle(),r.ReadSingle());
                    if(!Protocol.Range(normals[i].sqrMagnitude,.8f,1.2f)||!Protocol.Finite(uv[i].sqrMagnitude))
                        throw new InvalidDataException("Normals / UV");
                }
                var mesh=new Mesh{name=key,indexFormat=n>=65535?IndexFormat.UInt32:IndexFormat.UInt16,
                    vertices=positions,normals=normals,uv=uv};
                int slots=r.Count(140);
                var materials=new Material[slots];mesh.subMeshCount=slots;
                int total=0;
                for(int j=0;j<slots;j++)
                {
                    string mat=Label(r),path=Materials+mat+".mat";
                    if(dependencies.Add(path))ctx.DependsOnSourceAsset(path);
                    materials[j]=AssetDatabase.LoadAssetAtPath<Material>(path);
                    if(!materials[j])throw new InvalidDataException("Missing model material "+mat);
                    int count=r.Count(5000000);
                    if(count%3!=0||count==0)throw new InvalidDataException("Triangles");
                    total+=count;
                    var indices=new int[count];
                    for(int i=0;i<count;i++)indices[i]=r.Count(n-1);
                    mesh.SetTriangles(indices,j,false);
                }
                if(total>previous||total==0)throw new InvalidDataException("Non-monotone LOD");
                previous=total;
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                mesh.Optimize();
                mesh.UploadMeshData(true);
                ctx.AddObjectToAsset("level"+level,mesh);
                var child=new GameObject(key);
                child.transform.SetParent(root.transform,false);
                child.AddComponent<MeshFilter>().sharedMesh=mesh;
                var render=child.AddComponent<MeshRenderer>();
                render.sharedMaterials=materials;
                render.shadowCastingMode=level==2&&name.StartsWith("ENV_")?ShadowCastingMode.Off:ShadowCastingMode.On;
                render.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
                render.lightProbeUsage=LightProbeUsage.Off;
                render.reflectionProbeUsage=ReflectionProbeUsage.BlendProbesAndSkybox;
                levels[level]=new LOD(distances[level],new Renderer[]{render});
            }
            int sockets=r.Count(360);
            for(int i=0;i<sockets;i++)
            {
                string id="SOCK_"+Label(r);
                if(root.transform.Find(id))throw new InvalidDataException("Duplicate "+id);
                var socket=new GameObject(id).transform;socket.SetParent(root.transform,false);
                socket.localPosition=Position(r);
            }
            if(data.ReadByte()!=-1)throw new InvalidDataException("Model trailing data");
            group.SetLODs(levels);group.RecalculateBounds();
            ctx.AddObjectToAsset("main",root);ctx.SetMainObject(root);
        }
    }
}
