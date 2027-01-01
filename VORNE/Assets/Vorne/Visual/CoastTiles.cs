#if !UNITY_SERVER
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Concurrent;
using UnityEngine;
using UnityEngine.Rendering;
using Vorne.Domain;
using Object=UnityEngine.Object;

namespace Vorne.Visual
{
    // One writer, bounded queue. No Unity objects are touched by the worker.
    public sealed class CoastTiles:IDisposable
    {
        const int M=WorldMap.ChunkSize, Step=WorldMap.Grid, N=M/Step+1, B=N+2;
        const int Ring=12;
        public enum Cover : byte { Tuft, Dune, Bush, Fern, Shoal, Kelp, Strata, Scree, Reed }
        public struct Decoration
        {
            public Cover Kind;
            public Vector3 Pos;
            public float Size,Yaw,Tilt;
        }
        sealed class Data
        {
            public Vector2Int Key;
            public readonly Vector3[] Points=new Vector3[N*N], Normals=new Vector3[N*N];
            public readonly Vector4[] Tangent=new Vector4[N*N];
            public readonly Vector2[] UV=new Vector2[N*N];
            public readonly Color32[] Splat=new Color32[N*N];
            public List<Decoration> Flora;
        }
        sealed class Tile
        {
            public GameObject Object;
            public Mesh Mesh;
            public List<Decoration> Flora;
        }
        static readonly int[] triangles=Indices();
        static int[] Indices()
        {
            int[] t=new int[(N-1)*(N-1)*6];
            int i=0;
            for(int z=0;z<N-1;z++)
            for(int x=0;x<N-1;x++)
            {
                int a=x+z*N;
                t[i++]=a;t[i++]=a+N;t[i++]=a+1;
                t[i++]=a+1;t[i++]=a+N;t[i++]=a+N+1;
            }
            return t;
        }

        readonly Dictionary<Vector2Int,Tile> active=new Dictionary<Vector2Int,Tile>();
        readonly HashSet<Vector2Int> requested=new HashSet<Vector2Int>();
        readonly List<Vector2Int> trim=new List<Vector2Int>();
        readonly ConcurrentQueue<Data> results=new ConcurrentQueue<Data>();
        readonly CancellationTokenSource stop=new CancellationTokenSource();
        readonly WorldMap map;
        readonly Material surface;
        readonly Transform root;
        readonly Task worker;
        Vector2Int current;
        public int Count=>active.Count;
        public int Pending=>requested.Count-active.Count;
        public int Revision {get; private set;}
        public bool Ready { get; private set; }

        public CoastTiles(WorldMap world,Material material,Transform parent,Vector3 start)
        {
            map=world;surface=material;root=parent;
            current=Key(start);
            Submit();
            worker=Task.Factory.StartNew(()=>Work(stop.Token),CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
        }
        static Vector2Int Key(Vector3 p)=>new Vector2Int(Mathf.FloorToInt(p.x/M),Mathf.FloorToInt(p.z/M));
        static int Distance(Vector2Int a,Vector2Int b)=>Math.Max(Math.Abs(a.x-b.x),Math.Abs(a.y-b.y));
        readonly object sync=new object();
        readonly Queue<Vector2Int> queue=new Queue<Vector2Int>();
        void Submit()
        {
            lock(sync)
            {
                queue.Clear();
                requested.Clear();
                for(int r=0;r<=Ring;r++)
                for(int j=-r;j<=r;j++)
                for(int i=-r;i<=r;i++)
                {
                    if(Math.Max(Math.Abs(i),Math.Abs(j))!=r)continue;
                    int x=current.x+i,z=current.y+j;
                    if((x+1)*M<=-map.Half||x*M>=map.Half||(z+1)*M<=-map.Half||z*M>=map.Half)continue;
                    var key=new Vector2Int(x,z);
                    requested.Add(key);
                    if(!active.ContainsKey(key))queue.Enqueue(key);
                }
                Monitor.Pulse(sync);
            }
        }
        void Work(CancellationToken token)
        {
            var heights=new float[B*B];
            while(!token.IsCancellationRequested)
            {
                Vector2Int at;
                lock(sync)
                {
                    while((queue.Count==0||results.Count>=18)&&!token.IsCancellationRequested) Monitor.Wait(sync,500);
                    if(token.IsCancellationRequested)return;
                    at=queue.Dequeue();
                }
                results.Enqueue(Build(at,heights));
            }
        }

        static float Curve(float a,float b,float x)
        {
            float t=Coast.Saturate((x-a)/(b-a));
            return t*t*(3-2*t);
        }
        static byte Byte(float x)=>(byte)(255*Coast.Saturate(x)+.5f);
        Data Build(Vector2Int at,float[] sample)
        {
            var d=new Data{Key=at};
            int ox=at.x*M,oz=at.y*M;
            uint seed=(uint)map.Spec.Seed;
            float top=-1000;
            for(int j=0;j<B;j++)
            for(int i=0;i<B;i++)
            {
                float h=map.Sample(ox+(i-1)*Step,oz+(j-1)*Step);
                sample[i+j*B]=h;
                top=Math.Max(top,h);
            }
            for(int j=0;j<N;j++)
            for(int i=0;i<N;i++)
            {
                int a=(i+1)+(j+1)*B,index=i+j*N;
                int x=ox+i*Step,z=oz+j*Step;
                float h=sample[a],dx=(sample[a+1]-sample[a-1])/(Step*2),dz=(sample[a+B]-sample[a-B])/(Step*2);
                float slope=(float)Math.Sqrt(dx*dx+dz*dz);
                d.Points[index]=new Vector3(i*Step,h,j*Step);
                float inv=1/(float)Math.Sqrt(1+dx*dx+dz*dz);
                d.Normals[index]=new Vector3(-dx*inv,inv,-dz*inv);
                float tx=1/(float)Math.Sqrt(1+dx*dx);
                d.Tangent[index]=new Vector4(tx,dx*tx,0,-1);
                d.UV[index]=new Vector2(x,z);
                float a0=Coast.Noise(x*.067,z*.067,seed+22),a1=Coast.Noise(x*.144,z*.144,seed+53);
                float rock=Curve(.28f,.61f,slope+.208f*a0+.131f*a1);
                float grass=Curve(1.05f,2.52f,h+a0*1.1f+a1*.45f);
                float grit=Curve(.015f,.8f,a1*.63f+a0*.52f+.28f+(.2f-Math.Abs(h-1)*.056f));
                if(h<-.16f)grit=Curve(-.8f,.81f,a0+a1*.65f);
                d.Splat[index]=new Color32(Byte(grit),Byte(grass),Byte(rock),255);
            }

            // Marine ground cover stays well away from navigable surface water.
            bool land=top>.18f;
            if(!land&&top<-32)return d;
            d.Flora=new List<Decoration>(land?1152:48);
            var rng=new SeedStream(map.Spec.Seed,"littoral",unchecked(at.x*257+at.y));
            var group=new SeedStream(map.Spec.Seed,"sedge",unchecked(at.x*257+at.y));
            int attempts=land?(int)(3130L*map.Spec.Vegetation/100):72;
            for(int k=0;k<attempts;k++)
            {
                float fx=rng.Unit()*M,fz=rng.Unit()*M;
                int i=(int)fx/Step,j=(int)fz/Step;
                float u=fx/Step-i,v=fz/Step-j;
                int a=(i+1)+(j+1)*B;
                float h=u+v<=1?sample[a]*(1-u-v)+sample[a+1]*u+sample[a+B]*v
                    :sample[a+B+1]*(u+v-1)+sample[a+1]*(1-v)+sample[a+B]*(1-u);
                float x=ox+fx,z=oz+fz;
                if(!map.Inside(x,z,1))continue;
                float moisture=Coast.Noise(x*.164,z*.164,seed+113)+Coast.Noise(x*.43,z*.43,seed+7)*.54f;
                float q=rng.Unit();
                Cover kind;
                float size;
                var normal=d.Normals[i+j*N];
                if(h>.56f&&normal.y<.923f&&q>.48f)
                {
                    // Mineral strata lie flush on the sampled slope. No hidden walkable
                    // platforms or decorative boulders tall enough to substitute for cover.
                    bool seam=normal.y<.847f && q>.59f;
                    float yaw=Mathf.Atan2(normal.x,normal.z)*Mathf.Rad2Deg;
                    float tilt=Mathf.Acos(normal.y)*Mathf.Rad2Deg;
                    float scale=seam?group.Range(.74f,1.59f):group.Range(.41f,1.05f);
                    Vector3 feet=new Vector3(x,h,z)-normal*(scale*.147f);
                    d.Flora.Add(new Decoration{Kind=seam?Cover.Strata:Cover.Scree,Size=scale,
                        Yaw=yaw+group.Range(-7,7),Tilt=tilt,Pos=feet});
                    continue;
                }
                if(h<-2.9f)
                {
                    if(land&&q<.96f||moisture<.17f)continue;
                    kind=Cover.Kelp;size=rng.Range(.38f,1.05f);
                }
                else if(h<.62f||moisture<-.48f)
                {
                    if(q<.91f||h<-1.65f)continue;
                    kind=Cover.Shoal;size=rng.Range(.09f,.48f);
                }
                else if(h<1.6f)
                {
                    if(q<.32f||moisture<.04f)continue;
                    kind=q>.94?Cover.Fern:q>.71?Cover.Reed:Cover.Dune;size=rng.Range(.47f,1.07f);
                }
                else if(q>.964f && moisture>.08f)
                {
                    kind=q>.986f?Cover.Bush:Cover.Fern;size=rng.Range(.48f,1.02f);
                }
                else
                {
                    if(q<.092f||moisture<-.28f)continue;
                    kind=q>.803f?Cover.Reed:moisture>-.12?Cover.Tuft:Cover.Dune;size=rng.Range(.77f,1.3f);
                }
                if(kind!=Cover.Shoal&&d.Normals[i+j*N].y<.88f)continue;
                d.Flora.Add(new Decoration{Kind=kind,Size=size,Yaw=rng.Unit()*360,Pos=new Vector3(x,h-.014f,z)});
                if(kind!=Cover.Tuft&&kind!=Cover.Dune&&kind!=Cover.Shoal)continue;
                int count=kind==Cover.Shoal?group.Index(4):moisture>.1f?6:3;
                for(int l=0;l<count;l++)
                {
                    float px=x+group.Range(-.83f,.83f),pz=z+group.Range(-.83f,.83f);
                    float y=map.Sample(px,pz);
                    if(Math.Abs(y-h)>.33f||y<.47f&&kind!=Cover.Shoal)continue;
                    d.Flora.Add(new Decoration{Kind=kind,Size=size*group.Range(.47f,.97f),
                        Yaw=group.Unit()*360,Pos=new Vector3(px,y-.017f,pz)});
                }
            }
            return d;
        }

        public void Update(Vector3 eye)
        {
            if(worker.IsFaulted)throw worker.Exception.GetBaseException();
            var center=Key(eye);
            if(current!=center)
            {
                current=center;trim.Clear();
                foreach(var e in active)
                    if(Distance(e.Key,current)>Ring)trim.Add(e.Key);
                foreach(var at in trim)
                {
                    var item=active[at];Object.Destroy(item.Object);Object.Destroy(item.Mesh);
                    active.Remove(at);
                }
                Submit();Revision++;
            }
            int budget=Ready?4:9;
            for(int i=0;i<budget&&results.TryDequeue(out var result);i++)
            {
                if(!requested.Contains(result.Key)||active.ContainsKey(result.Key))continue;
                var m=new Mesh{name="Coast",vertices=result.Points,normals=result.Normals,
                    tangents=result.Tangent,uv=result.UV,colors32=result.Splat,triangles=triangles};
                m.UploadMeshData(true);
                var tile=new GameObject("Shore "+result.Key.x+" "+result.Key.y);
                tile.transform.SetParent(root,false);
                tile.transform.position=new Vector3(result.Key.x*M,0,result.Key.y*M);
                tile.AddComponent<MeshFilter>().sharedMesh=m;
                var r=tile.AddComponent<MeshRenderer>();r.sharedMaterial=surface;
                r.lightProbeUsage=LightProbeUsage.Off;
                r.shadowCastingMode=ShadowCastingMode.Off;
                r.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
                active.Add(result.Key,new Tile{Object=tile,Mesh=m,Flora=result.Flora});
                if(Distance(result.Key,center)<=3)Revision++;
            }
            if(results.Count<10)lock(sync)Monitor.Pulse(sync);
            Ready=active.ContainsKey(center);
            for(int j=-1;j<=1&&Ready;j++)
            for(int i=-1;i<=1&&Ready;i++)
            {
                var test=center+new Vector2Int(i,j);
                if(requested.Contains(test)&&!active.ContainsKey(test))Ready=false;
            }
        }

        public void Collect(Vector3 focus,List<Decoration> near)
        {
            near.Clear();
            foreach(var pair in active)
            {
                if(Distance(pair.Key,current)>3||pair.Value.Flora==null)continue;
                foreach(var plant in pair.Value.Flora)
                {
                    float reach=plant.Kind==Cover.Strata?156:plant.Kind==Cover.Bush||plant.Kind==Cover.Fern?94:58;
                    if((plant.Pos-focus).sqrMagnitude<reach*reach)near.Add(plant);
                }
            }
        }
        public void Dispose()
        {
            stop.Cancel();lock(sync)Monitor.PulseAll(sync);
            worker.GetAwaiter().GetResult();
            stop.Dispose();
            foreach(var p in active){Object.Destroy(p.Value.Mesh);Object.Destroy(p.Value.Object);}
            active.Clear();
        }
    }
}
#endif
