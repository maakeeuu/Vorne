#if !UNITY_SERVER
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Vorne.Domain;
using Object=UnityEngine.Object;

namespace Vorne.Visual
{
    // All placement is read from the verified manifest. Geometry.Hidden is
    // authoritative even if a resource entered the interest radius mid-frame.
    public sealed partial class CoastWorld:IDisposable
    {
        sealed class Draw
        {
            public Mesh Mesh;
            public Material[] Materials;
            public Matrix4x4[] Matrices=new Matrix4x4[48];
            public int Count;
            public float Distance;
            public bool Cast;
            public void Push(Matrix4x4 matrix)
            {
                if(Count==Matrices.Length)Array.Resize(ref Matrices,Count*2);
                Matrices[Count++]=matrix;
            }
            public int Submit(Camera camera)
            {
                if(Count==0)return 0;
                int calls=0;
                for(int m=0;m<Materials.Length;m++)
                {
                    var p=new RenderParams(Materials[m]) {
                        camera=camera,receiveShadows=true,shadowCastingMode=Cast?ShadowCastingMode.On:ShadowCastingMode.Off,
                        motionVectorMode=MotionVectorGenerationMode.Camera,lightProbeUsage=LightProbeUsage.Off,
                        reflectionProbeUsage=ReflectionProbeUsage.BlendProbesAndSkybox,
                        renderingLayerMask=1u,
                        worldBounds=new Bounds(camera.transform.position,new Vector3(2200,1400,2200))
                    };
                    for(int i=0;i<Count;i+=500)
                    {
                        Graphics.RenderMeshInstanced(p,Mesh,m,Matrices,Math.Min(500,Count-i),i);
                        calls++;
                    }
                }
                return calls;
            }
        }
        sealed class Model
        {
            public readonly Draw[] Levels=new Draw[3];
            public readonly float Height;
            public Model(GameObject prefab,List<Draw> all)
            {
                var group=prefab.GetComponent<LODGroup>();
                var levels=group.GetLODs();
                Height=group.size;
                for(int i=0;i<3;i++)
                {
                    var r=levels[i].renderers[0];
                    float distance=group.size/Mathf.Max(.001f,levels[i].screenRelativeTransitionHeight)*.69f;
                    var draw=new Draw {Mesh=r.GetComponent<MeshFilter>().sharedMesh,Materials=r.sharedMaterials,
                        Distance=distance*distance,Cast=r.shadowCastingMode!=ShadowCastingMode.Off};
                    Levels[i]=draw;all.Add(draw);
                }
            }
        }
        struct Instance
        {
            public int Id;
            public Model Model;
            public Vector3 Pos;
            public Bounds Bounds;
            public float Scale;
            public Matrix4x4 Matrix;
        }

        readonly HarborAssets assets;
        readonly GameObject root;
        readonly WorldMap map;
        readonly Obstacles obstacles;
        readonly List<Draw> draws=new List<Draw>();
        readonly Dictionary<string,Model> models=new Dictionary<string,Model>();
        readonly Plane[] frustum=new Plane[6];
        readonly List<Instance> sources=new List<Instance>();
        readonly List<Instance> detail=new List<Instance>(6500);
        readonly List<CoastTiles.Decoration> plants=new List<CoastTiles.Decoration>(6500);
        readonly string[] plantNames={"ENV_Tuft","ENV_Dune","ENV_Bush","ENV_Fern","ENV_Shoal","ENV_Kelp"};
        readonly string[] trees={"ENV_Laurel","ENV_Fig","ENV_Camphor","ENV_Palm","ENV_Coconut"};
        readonly string[] ores={null,null,"ENV_Stone","ENV_Iron","ENV_Sulfur","ENV_Fruit","ENV_Spring"};
        readonly Model[] cover;
        readonly CoastTiles tiles;
        Vector3 lastFocus;
        int lastRevision=-1;
        public int Instances {get;private set;}
        public int Batches {get;private set;}
        public int TileCount=>tiles.Count;
        public int Pending=>tiles.Pending;
        public bool Ready=>tiles.Ready;
        public readonly VolumeProfile Profile;
        public readonly HDRISky Sky;
        public readonly Exposure Exposure;
        public readonly Fog Fog;
        public readonly Light Sun;
        public readonly WaterSurface Ocean;
        public CoastWorld(HarborAssets resources,WorldMap world,Obstacles geo,Vector3 start)
        {
            assets=resources;map=world;obstacles=geo;
            root=new GameObject("Archipelago");
            Profile=assets.Air.profile;
            Profile.TryGet<VisualEnvironment>(out var env);
            if(!Profile.TryGet<HDRISky>(out Sky))Sky=Profile.Add<HDRISky>();
            env.skyType.Override((int)SkyType.HDRI);
            Sky.hdriSky.Override(assets.Sky);
            Sky.skyIntensityMode.Override(SkyIntensityMode.Exposure);
            Sky.exposure.Override(14.81f);
            Sky.rotation.Override(172);
            Profile.TryGet(out Exposure);
            Profile.TryGet(out Fog);
            Sun=assets.Sun;Ocean=assets.Ocean;
            Sun.transform.rotation=Quaternion.Euler(43,-48,0);
            Exposure.fixedExposure.Override(13.22f);
            Ocean.scatteringColor=new Color(.054f,.56f,.59f);
            Ocean.refractionColor=new Color(.19f,.8f,.84f);
            Ocean.maxRefractionDistance=9.6f;
            Ocean.absorptionDistance=13.2f;
            Ocean.ambientScattering=.74f;
            Ocean.directLightBodyScattering=.8f;
            Ocean.directLightTipScattering=.92f;
            Ocean.heightScattering=.44f;
            cover=new Model[plantNames.Length];
            for(int i=0;i<cover.Length;i++)cover[i]=Resolve(plantNames[i]);
            foreach(var site in map.Sites)
            {
                string key="POI_"+site.Kind;
                Object.Instantiate(assets.Get(key),new Vector3(site.Center.X,site.Surface,site.Center.Z),
                    Quaternion.Euler(0,site.Turn*90,0),root.transform);
            }
            foreach(var n in map.Nodes)
            {
                var rng=new SeedStream(map.Spec.Seed,"variation",n.Id);
                float size=1,yaw=rng.Unit()*360;
                string key;
                if(n.Kind==Source.Tree)
                {
                    key=n.Y<2.66||rng.Index(6)==0?trees[3+rng.Index(2)]:trees[rng.Index(3)];
                    size=rng.Range(.81f,1.14f);
                }
                else if(n.Kind<=Source.Spring)key=ores[(int)n.Kind];
                else
                {
                    key="BOX_"+n.Kind;
                    yaw=map.Sites[(n.Id-100000)/32].Turn*90;
                }
                var item=Place(Resolve(key),new Vector3(n.X,n.Y,n.Z),size,yaw);
                item.Id=n.Id;
                sources.Add(item);
            }
            tiles=new CoastTiles(map,assets.Ground,root.transform,start);
        }
        Model Resolve(string key)
        {
            if(models.TryGetValue(key,out var model))return model;
            model=new Model(assets.Get(key),draws);
            models.Add(key,model);
            return model;
        }

        static Instance Place(Model model,Vector3 pos,float scale,float angle)
        {
            float side=model.Height*scale;
            return new Instance {Model=model,Pos=pos,Scale=scale,
                Matrix=Matrix4x4.TRS(pos,Quaternion.Euler(0,angle,0),new Vector3(scale,scale,scale)),
                Bounds=new Bounds(pos+Vector3.up*(side*.31f),Vector3.one*(side*1.35f))};
        }

        public void Update(Vector3 eye)
        {
            tiles.Update(eye);
            if(lastRevision!=tiles.Revision||(eye-lastFocus).sqrMagnitude>16)
            {
                tiles.Collect(eye,plants);lastRevision=tiles.Revision;lastFocus=eye;
                detail.Clear();
                foreach(var e in plants)
                    detail.Add(Place(cover[(int)e.Kind],e.Pos,e.Size,e.Yaw));
            }
        }

        void Queue(List<Instance> pool,Vector3 eye,float density)
        {
            for(int i=0;i<pool.Count;i++)
            {
                var e=pool[i];
                float d=(eye-e.Pos).sqrMagnitude;
                float relative=d/(e.Scale*e.Scale)*density;
                var levels=e.Model.Levels;
                if(relative>levels[2].Distance)continue;
                if(d>24*24&&!GeometryUtility.TestPlanesAABB(frustum,e.Bounds))continue;
                if(e.Id!=0&&obstacles.Hidden.Contains(e.Id))continue;
                int level=relative<levels[0].Distance?0:relative<levels[1].Distance?1:2;
                levels[level].Push(e.Matrix);Instances++;
            }
        }

        public void DrawFrame()
        {
            var cam=assets.Camera;
            GeometryUtility.CalculateFrustumPlanes(cam,frustum);
            var view=cam.transform.position;
            foreach(var draw in draws)draw.Count=0;
            Instances=Batches=0;
            float lod=Mathf.Tan(cam.fieldOfView*(Mathf.Deg2Rad*.5f))/.7373f;
            lod*=lod;
            Queue(sources,view,lod);
            Queue(detail,view,lod);
            foreach(var draw in draws)Batches+=draw.Submit(cam);
        }
        public void Dispose()
        {
            tiles.Dispose();
            Object.Destroy(root);
        }
    }
}
#endif
