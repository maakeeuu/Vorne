#if VORNE_QA && !UNITY_SERVER
using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using Vorne.Domain;
using Vorne.Visual;
using UnityEngine.Profiling;
using UnityEngine.Rendering;

namespace Vorne.Runtime
{
    public sealed partial class VorneApp
    {
        CoastWorld review;
        HarborAssets stage;
        readonly List<(Vector3 pos,Quaternion angle,string key)> views=new List<(Vector3,Quaternion,string)>();
        string pendingShot;
        int viewIndex, viewFrames;
        double viewStart,firstFrame;
        int errors;
        RenderTexture buffer;
        readonly RenderPipeline.StandardRequest request=new RenderPipeline.StandardRequest();
        int rendered;
        void PostFrame(ScriptableRenderContext context,Camera camera)
        {
            if(camera==stage.Camera)rendered++;
        }
        void Observe(string message,string trace,LogType severity)
        {
            if(severity==LogType.Error||severity==LogType.Exception||severity==LogType.Assert)errors++;
        }
        void ReviewCoast(double now)
        {
            var p=client.Me.Body;
            if(review==null)
            {
                Application.logMessageReceived+=Observe;
                stage=Camera.main.GetComponent<HarborAssets>();
                buffer=new RenderTexture(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                buffer.Create();
                stage.Camera.targetTexture=buffer;
                stage.Camera.enabled=false;
                request.destination=buffer;
                RenderPipelineManager.endCameraRendering+=PostFrame;
                var eye=new Vector3(p.Eye.X,p.Eye.Y,p.Eye.Z);
                review=new CoastWorld(stage,client.Map,client.Geometry,eye);
                views.Add((eye,Quaternion.Euler(3,p.Yaw,0),"strait"));
                views.Add((eye,Quaternion.Euler(-5,p.Yaw+170,0),"beach"));
                var ship=client.Map.Sites[0];
                var harbor=new Vector3(ship.Center.X,ship.Surface,ship.Center.Z);
                views.Add((harbor+new Vector3(30,.15f,-51),Quaternion.Euler(-4,-12,0),"cargo"));
                views.Add((harbor+new Vector3(0,1.62f,-30),Quaternion.Euler(-4,0,0),"deck"));
                views.Add((harbor+new Vector3(1.39f,1.62f,4.73f),Quaternion.Euler(-2,1.6f,0),"hatch"));
                views.Add((harbor+new Vector3(2.07f,1.55f,-4.75f),Quaternion.Euler(28,-1.7f,0),"crate"));
                views.Add((harbor+new Vector3(1.462f,.88f,-4.01f),Quaternion.Euler(27,28,0),"bag"));
                views.Add((harbor+new Vector3(-.669f,1.48f,18.001f),Quaternion.Euler(7,-14,0),"bulkhead"));
                views.Add((harbor+new Vector3(13.71f,5.08f,5.244f),Quaternion.Euler(-8,-31,0),"wheel"));
                views.Add((harbor+new Vector3(-25.971f,9.21f,-46.245f),Quaternion.Euler(3,27,0),"hull"));
                views.Add((harbor+new Vector3(-37,1.1f,-59),Quaternion.Euler(-7,45,0),"channel"));
                var dive=client.Map.Sites[6];
                views.Add((new Vector3(dive.Center.X,-4.8f,dive.Center.Z-8),Quaternion.Euler(4,0,0),"under"));
                views.Add((new Vector3(dive.Center.X-2.52f,-5.7f,dive.Center.Z-.87f),Quaternion.Euler(16,11,0),"cache"));
                var hall=client.Map.Sites[7];
                views.Add((new Vector3(hall.Center.X,hall.Surface+2.35f,hall.Center.Z+9.52f),Quaternion.Euler(3,180,0),"deep"));
                var r=client.Map.Sites[1];
                views.Add((new Vector3(r.Center.X-2,r.Surface+1.62f,r.Center.Z-8),Quaternion.Euler(0,6,0),"entry"));
                views.Add((new Vector3(r.Center.X-5,r.Surface+9.62f,r.Center.Z-3),Quaternion.Euler(6,-135,0),"roof"));
                views.Add((new Vector3(r.Center.X+23,2.1f,r.Center.Z-54),Quaternion.Euler(-21,-22,0),"tower"));
                var hub=client.Map.Sites[2];
                views.Add((new Vector3(hub.Center.X+3.64f,hub.Surface+1.62f,hub.Center.Z-9.16f),Quaternion.Euler(-3,-17,0),"market"));
                void Frame(SiteKind kind,Vector3 position,Vector3 focus,string key)
                {
                    foreach(var site in client.Map.Sites)
                    {
                        if(site.Kind!=kind)continue;
                        var center=new Vector3(site.Center.X,site.Surface,site.Center.Z);
                        var rot=Quaternion.Euler(0,site.Turn*90,0);
                        views.Add((center+rot*position,Quaternion.LookRotation(rot*(focus-position),Vector3.up),key));
                        break;
                    }
                }
                Frame(SiteKind.Exchange,new Vector3(-5.3f,1.61f,-16.88f),new Vector3(-.6f,3.1f,0),"quay");
                Frame(SiteKind.Exchange,new Vector3(1.982f,1.68f,-2.926f),new Vector3(.138f,1.477f,.032f),"stock");
                Frame(SiteKind.PumpStation,new Vector3(19,1.72f,-17),new Vector3(0,6,0),"pump");
                Frame(SiteKind.Clinic,new Vector3(6,1.4f,-12),new Vector3(0,2,0),"clinic");
                Frame(SiteKind.DiveBell,new Vector3(6.6f,5.5f,-11.33f),new Vector3(-1,2.7f,0),"bell");
                Frame(SiteKind.Skiff,new Vector3(7,.5f,-10.51f),new Vector3(0,.71f,0),"tender");
                Frame(SiteKind.Skiff,new Vector3(4.41f,1.59f,-7.95f),new Vector3(-.69f,1.04f,.707f),"pilot");
                Frame(SiteKind.Skiff,new Vector3(-1.04f,1.63f,-2.27f),new Vector3(.112f,1.58f,2.48f),"pilotdeck");
                Frame(SiteKind.Skiff,new Vector3(3.43f,.36f,9.89f),new Vector3(0,1.037f,4.07f),"aft");
                Frame(SiteKind.Skiff,new Vector3(-8.08f,2.24f,6.51f),new Vector3(.32f,.951f,.011f),"stern");
                Frame(SiteKind.Skiff,new Vector3(-6.43f,2.48f,-8.25f),new Vector3(.69f,1.328f,1.044f),"launch");
                Frame(SiteKind.Skiff,new Vector3(-2.063f,1.393f,-2.661f),new Vector3(-.311f,1.05f,2.278f),"foresail");
                Frame(SiteKind.Observatory,new Vector3(11.614f,.71f,16.186f),new Vector3(8.44f,.98f,9.117f),"landing");
                Frame(SiteKind.Beacon,new Vector3(7,.931f,-18.54f),new Vector3(0,5.21f,0),"light");
                Frame(SiteKind.Freighter,new Vector3(-3.17f,1.64f,-22.54f),new Vector3(2.94f,1.44f,-21.32f),"tank");
                firstFrame=now;
                string subset=SessionPaths.Argument("views");
                if(subset!=null)
                {
                    var requested=new HashSet<string>(subset.Split(','));
                    views.RemoveAll(x=>!requested.Contains(x.key));
                }
                Check(views.Count>0,"empty camera list");
            }
            if(viewIndex>=views.Count)
            {
                Application.logMessageReceived-=Observe;
                RenderPipelineManager.endCameraRendering-=PostFrame;
                stage.Camera.targetTexture=null;
                buffer.Release();
                Destroy(buffer);
                review.Dispose();review=null;
                Check(errors==0,"renderer errors "+errors);
                Passed("rendered "+views.Count+" views");return;
            }
            var view=views[viewIndex];
            var cam=stage.Camera;
            cam.transform.SetPositionAndRotation(view.pos,view.angle);
            review.Update(view.pos);
            if(!review.Ready||review.Pending>2)return;
            if(viewFrames==0)viewStart=now;
            viewFrames++;
            if(viewFrames<70 || now-viewStart<2.1)return;
            if(pendingShot==null)
            {
                pendingShot=Path.Combine(paths.Root,view.key+".png");
                Debug.Log(FormattableString.Invariant($"VORNE SHOT view={view.key} preset={QualitySettings.names[QualitySettings.GetQualityLevel()]} screen={Screen.width}x{Screen.height} tick={client.Tick} elapsed={now-firstFrame:F2} frames={viewFrames} ms={(now-viewStart)*1000/viewFrames:F2} tiles={review.TileCount} objects={review.Instances} calls={review.Batches} ramMiB={Profiler.GetTotalAllocatedMemoryLong()/1048576}"));
                Check(rendered>1,"camera was not rendered");
                var previousTarget=RenderTexture.active;
                RenderTexture.active=buffer;
                var pixels=new Texture2D(buffer.width,buffer.height,TextureFormat.RGB24,false,false);
                pixels.ReadPixels(new Rect(0,0,buffer.width,buffer.height),0,0,false);
                RenderTexture.active=previousTarget;
                pixels.Apply(false);
                File.WriteAllBytes(pendingShot,pixels.EncodeToPNG());
                Debug.Log($"VORNE READBACK rendered={rendered} size={pixels.width}x{pixels.height}");
                rendered=0;
                Destroy(pixels);
                return;
            }
            if(File.Exists(pendingShot)&&new FileInfo(pendingShot).Length>4096)
            {
                viewIndex++;viewFrames=0;pendingShot=null;
            }
        }
        void DisplayReview()
        {
            if(review==null)return;
            review.DrawFrame();
            RenderPipeline.SubmitRenderRequest(stage.Camera,request);
        }
    }
}
#endif
