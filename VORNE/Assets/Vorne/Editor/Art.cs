using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using Vorne.Visual;
using Vorne.Domain;
using Object=UnityEngine.Object;

namespace Vorne.EditorTools
{
    public static partial class Art
    {
        const string Root=ModelImport.Root, Models=ModelImport.Models, Materials=ModelImport.Materials;
        const string Sources=Root+"/Surfaces", Masks=Root+"/Masks";
        const string Local="../SourceArt/Local";
        static readonly string[] Sets={"Littoral","Outcrop","Harbor"};
        static float F(string v)=>float.Parse(v,CultureInfo.InvariantCulture);
        static Color Hex(string v)=>ColorUtility.TryParseHtmlString("#"+v,out var col)
            ? col : throw new InvalidDataException("Color "+v);
        static T Load<T>(string path) where T:Object
        {
            var asset=AssetDatabase.LoadAssetAtPath<T>(path.Replace('\\','/'));
            if(!asset)throw new BuildFailedException("Missing "+path);
            return asset;
        }
        static Material New(string name,string shaderName="HDRP/Lit")
        {
            string path=Materials+name+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat)
            {
                var shader=Shader.Find(shaderName);
                if(!shader)throw new BuildFailedException("Cannot find "+shaderName);
                mat=new Material(shader){name=name};AssetDatabase.CreateAsset(mat,path);
            }
            return mat;
        }

        static void Validate(Material mat)
        {
            if(!HDMaterial.ValidateMaterial(mat))throw new BuildFailedException("HDRP "+mat.name);
            mat.enableInstancing=true;
            EditorUtility.SetDirty(mat);
        }

        static Texture2D Surface(string texture,string kind)
        {
            string path=Directory.GetFiles(Sources,texture+"_"+kind+"*_?k.jpg").OrderBy(p=>p,StringComparer.Ordinal).Last();
            return Load<Texture2D>(path);
        }
        static void Pack()
        {
            foreach(var path in Directory.GetFiles(Sources,"*_arm_?k.jpg"))
            {
                string key=Path.GetFileNameWithoutExtension(path);
                string target=Masks+"/"+key.Substring(0,key.LastIndexOf("_arm_",StringComparison.Ordinal))+".png";
                if(File.Exists(target)&&File.GetLastWriteTimeUtc(target)>File.GetLastWriteTimeUtc(path))continue;
                Texture2D arm=Load<Texture2D>(path);
                var pixels=arm.GetPixels32();
                for(int i=0;i<pixels.Length;i++)
                {
                    Color32 c=pixels[i];
                    pixels[i]=new Color32(c.b,c.r,255,(byte)(255-c.g));
                }
                var packed=new Texture2D(arm.width,arm.height,TextureFormat.RGBA32,false,true);
                packed.SetPixels32(pixels);packed.Apply();
                File.WriteAllBytes(target,packed.EncodeToPNG());Object.DestroyImmediate(packed);
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        static void Layer(Material mat,string key,float size,string suffix,float bump=1)
        {
            bool plant=key.StartsWith("@",StringComparison.Ordinal);
            bool own=key.StartsWith("#",StringComparison.Ordinal);
            string id=key.TrimStart('@','#');
            string art=Root+(plant?"/Botany/":"/Coatings/")+id;
            string albedo="_BaseColorMap"+suffix;
            mat.SetTexture(albedo,plant||own?Load<Texture2D>(art+".png"):Surface(key,"diff"));
            mat.SetTextureScale(albedo,new Vector2(1/size,1/size));
            mat.SetTexture("_NormalMap"+suffix,plant||own?Load<Texture2D>(art+"_N.png"):Surface(key,"nor_gl"));
            mat.SetFloat("_NormalScale"+suffix,bump);
            if(plant)
            {
                mat.SetFloat("_AlphaCutoffEnable",1);
                mat.SetFloat("_AlphaCutoff",.42f);
                mat.SetFloat("_AlphaCutoffShadow",.5f);
                mat.SetFloat("_DoubleSidedEnable",1);
                mat.SetFloat("_DoubleSidedNormalMode",1);
            }
            else
            {
                mat.SetTexture("_MaskMap"+suffix,Load<Texture2D>(own?art+"_M.png":Masks+"/"+key+".png"));
                mat.SetFloat("_AORemapMin"+suffix,.21f);
                mat.SetFloat("_SmoothnessRemapMax"+suffix,own?1:.86f);
            }
        }

        static Material Surfaces()
        {
            Pack();
            foreach(string line in File.ReadLines(Local+"/materials.csv"))
            {
                string[] cells=line.Split(',');
                var m=New(cells[0]);
                m.SetColor("_BaseColor",Hex(cells.Length>=7?cells[6]:cells[1]));
                m.SetFloat("_Smoothness",F(cells[2]));
                m.SetFloat("_Metallic",F(cells[3]));
                if(cells.Length>=7)Layer(m,cells[4],F(cells[5]),"",cells[4].StartsWith("@")?.68f:
                    cells[4].Contains("denim")?1.46f:cells[4].StartsWith("#")?1.12f:1f);
                if(cells[0]=="Light"||cells[0]=="Lamp")
                {
                    m.SetColor("_EmissiveColor",Hex(cells[1]).linear*7200f);
                    m.SetColor("_EmissiveColorLDR",Hex(cells[1]));
                    m.SetFloat("_EmissiveIntensity",7200f);
                }
                Validate(m);
            }
            Material shore=New("Intertidal","HDRP/LayeredLit");
            shore.SetFloat("_VertexColorMode",1);
            shore.SetFloat("_LayerCount",4);
            var keys=new[]{"coast_sand_01","coast_sand_rocks_02","leafy_grass","rock_face_03"};
            var size=new[]{2.1f,2.22f,2.02f,2.75f};
            string[] colors={"FFFAE3","FFF4E4","E0F5CE","E9E2D6"};
            for(int i=0;i<4;i++)
            {
                string suffix=i.ToString();
                Layer(shore,keys[i],size[i],suffix,i==0?.72f:1);
                shore.SetColor("_BaseColor"+suffix,Hex(colors[i]));
            }
            Validate(shore);
            if(!shore.IsKeywordEnabled("_LAYEREDLIT_4_LAYERS")||!shore.IsKeywordEnabled("_LAYER_MASK_VERTEX_COLOR_MUL"))
                throw new BuildFailedException("Invalid layer keywords "+string.Join(" ",shore.shaderKeywords));
            AssetDatabase.SaveAssets();
            return shore;
        }

        static void ValidateWorldAssets(List<GameObject> models)
        {
            var lookup=models.ToDictionary(m=>m.name);
            foreach(SiteKind kind in Enum.GetValues(typeof(SiteKind)))
            {
                var model=lookup["POI_"+kind];
                var kit=SiteKit.Template(kind);
                for(int i=0;i<kit.Count;i++)
                {
                    var block=kit[i];
                    if(block.Part!=Part.Ladder) continue;
                    Transform socket=model.transform.Find("SOCK_Climb"+i);
                    Vector3 anchor=new Vector3(block.Center.X,block.Max.Y,block.Center.Z);
                    if(!socket||Vector3.Distance(socket.localPosition,anchor)>.29f)
                        throw new BuildFailedException(kind+" ladder "+i);
                }
            }
            foreach(Source source in Enum.GetValues(typeof(Source)))
                if(source>=Source.Supplies&&!lookup["BOX_"+source].transform.Find("SOCK_Use"))
                    throw new BuildFailedException("Use socket "+source);
            var map=WorldMap.Create(WorldSpec.Default(731));
            foreach(var node in map.Nodes)
            {
                if(node.Kind<Source.Supplies)continue;
                var site=map.Sites[(node.Id-100000)/32];
                var socket=lookup["POI_"+site.Kind].transform.Find("SOCK_"+node.Kind);
                if(!socket)throw new BuildFailedException(site.Kind+" "+node.Kind);
                Vector3 p=socket.localPosition;
                var position=site.Local(p.x,p.z);
                if(position.Distance(node.X,node.Z)>.05f||Math.Abs(node.Y-site.Surface-p.y)>.05f)
                    throw new BuildFailedException("Loot offset "+site.Kind);
            }
        }

        [MenuItem("VORNE/Art/Build and verify")]
        public static void Build()
        {
            foreach(var folder in new[]{Materials,Models,Masks})Directory.CreateDirectory(folder);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Material ground=Surfaces();
            string[] rows=Sets.SelectMany(s=>File.ReadLines(Local+"/"+s+".csv").Skip(1)).Where(x=>x.Length!=0).ToArray();
            foreach(string row in rows)
            {
                string key=row.Split(',')[0];
                string file=key+".vmesh";
                string source=Local+"/Export/"+file,target=Models+file;
                if(!File.Exists(target)||!File.ReadAllBytes(source).SequenceEqual(File.ReadAllBytes(target)))File.Copy(source,target,true);
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var models=new List<GameObject>();
            int total=0;
            foreach(string row in rows)
            {
                string[] data=row.Split(',');string name=data[0];
                var model=Load<GameObject>(Models+name+".vmesh");
                var levels=model.GetComponent<LODGroup>().GetLODs();
                if(levels.Length!=3||model.transform.localScale!=Vector3.one||
                    model.transform.childCount!=3+int.Parse(data[5]))throw new BuildFailedException(name+" invalid root");
                for(int j=0;j<3;j++)
                {
                    var r=levels[j].renderers.Single();
                    var mesh=r.GetComponent<MeshFilter>().sharedMesh;
                    int count=0;
                    for(int i=0;i<mesh.subMeshCount;i++)count+=(int)mesh.GetIndexCount(i)/3;
                    if(j==0)total+=count;
                    if(count!=int.Parse(data[j+1])||mesh.subMeshCount!=r.sharedMaterials.Length||
                        r.sharedMaterials.Any(m=>!m||!m.shader.name.StartsWith("HDRP/"))||
                        mesh.bounds.size.sqrMagnitude<=0||mesh.isReadable)
                            throw new BuildFailedException(name+" invalid mesh "+j);
                }
                if(name=="ENV_Laurel"||name=="ENV_Palm")
                {
                    var box=levels[0].renderers[0].bounds;
                    if(box.min.y>0||box.max.y<6||box.max.y>14||!model.transform.Find("SOCK_Gather"))
                        throw new BuildFailedException(name+" wrong axes");
                }
                models.Add(model);
            }
            ValidateWorldAssets(models);
            var scene=EditorSceneManager.OpenScene(Project.ClientScene);
            var view=Camera.main;
            var assets=view.GetComponent<HarborAssets>();
            if(!assets)assets=view.gameObject.AddComponent<HarborAssets>();
            assets.Ground=ground;
            assets.Sky=Load<Cubemap>(Directory.GetFiles(Sources,"*.hdr").Single());
            assets.Models=models.ToArray();
            assets.Sun=RenderSettings.sun;
            assets.Ocean=Object.FindAnyObjectByType<WaterSurface>();
            assets.Air=Object.FindAnyObjectByType<Volume>();
            assets.Camera=view;
            if(!assets.Sun||!assets.Air||!assets.Camera||!assets.Ocean)throw new BuildFailedException("Weather references");
            EditorUtility.SetDirty(assets);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"VORNE PBR assets validated models={models.Count} LOD0={total} masks={Directory.GetFiles(Masks,"*.png").Length} layers={string.Join(",",ground.shaderKeywords)}");
            Project.Validate();
        }
    }
}
