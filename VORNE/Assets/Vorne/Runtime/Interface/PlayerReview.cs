#if VORNE_QA && !UNITY_SERVER
using System;
using System.IO;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.EventSystems;
using Vorne.Domain;
using N3=System.Numerics.Vector3;
using K=UnityEngine.InputSystem.Key;

namespace Vorne.Runtime
{
    // Private QA build only. Drives the normal menu, local DTLS host and
    // input devices without reading or synthesizing input on the desktop.
    public sealed partial class VorneApp
    {
        bool runReview,reviewDone;
        string runRoute;
        int uxStep,uxFrame,reviewErrors;
        float uxEntered,uxBegan;
        N3 uxLocation;
        int profileId;
        Guid uxWorldId;
        RenderTexture cameraImage;
        RenderPipeline.StandardRequest playerRequest;
        Keyboard virtualKeys;
        Mouse virtualMouse;
        bool recordingScreen;
        partial void OnViewStarted()
        {
            runRoute=SessionPaths.Argument("review");
            if(string.IsNullOrEmpty(runRoute))return;
            runReview=true;
            Check(!string.IsNullOrEmpty(SessionPaths.Argument("vorneData")),"Use an isolated QA directory.");
            QualitySettings.vSyncCount=0;Application.targetFrameRate=60;
            Application.logMessageReceived+=CountErrors;
            virtualKeys=InputSystem.AddDevice<Keyboard>();
            virtualMouse=InputSystem.AddDevice<Mouse>();
            cameraImage=new RenderTexture(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            cameraImage.Create();
            playerRequest=new RenderPipeline.StandardRequest{destination=cameraImage};
            art.Camera.enabled=false;art.Camera.targetTexture=cameraImage;
            uxBegan=uxEntered=Seconds;uxFrame=Time.frameCount;
            Debug.Log("VORNE UI start "+runRoute);
        }
        void CountErrors(string message,string trace,LogType kind)
        {
            if(kind==LogType.Exception||kind==LogType.Error||kind==LogType.Assert)reviewErrors++;
        }
        partial void EndReview()
        {
            if(!runReview)return;
            Application.logMessageReceived-=CountErrors;
            if(virtualKeys!=null&&virtualKeys.added)InputSystem.RemoveDevice(virtualKeys);
            if(virtualMouse!=null&&virtualMouse.added)InputSystem.RemoveDevice(virtualMouse);
            if(art&&art.Camera)art.Camera.targetTexture=null;
            if(cameraImage){cameraImage.Release();Destroy(cameraImage);}
        }
        void UiNext()
        {
            Debug.Log($"VORNE UI stage {uxStep} view={screen} errors={reviewErrors} t={Seconds-uxBegan:F2}");
            uxStep++;uxFrame=Time.frameCount;uxEntered=Seconds;
        }
        bool UiReady(View view,float seconds=.35f,int frames=7)=>
            screen==view&&Seconds>=uxEntered+seconds&&Time.frameCount>=uxFrame+frames;
        void UiPress(string name)
        {
            foreach(var b in panel.GetComponentsInChildren<Button>(false))
            {
                if(b.name!=name)continue;
                Check(b.IsInteractable(),"disabled "+name);
                var p=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left};
                ExecuteEvents.Execute(b.gameObject,p,ExecuteEvents.pointerClickHandler);
                Debug.Log("VORNE UI press "+name);return;
            }
            throw new InvalidDataException("missing button "+name);
        }
        void Keys(params K[] keys)=>InputSystem.QueueStateEvent(virtualKeys,new KeyboardState(keys));
        void PointAt(N3 p)
        {
            var diff=p-client.Prediction.Eye;
            heading=Protocol.Face(client.Prediction.Eye,p);
            look=Mathf.Clamp((float)(-Math.Asin(diff.Y/diff.Length())/Protocol.Rad),-88,88);
        }
        void UiFinish()
        {
            Check(reviewErrors==0,"errors during "+runRoute+" "+reviewErrors);
            reviewDone=true;Debug.Log($"VORNE PASS interactive {runRoute} steps={uxStep}");Exit(0);
        }
        Node qaTarget;
        partial void OnViewTick()
        {
            if(!runReview||reviewDone)return;
            if(Seconds-uxEntered>52||screen==View.Failure||reviewErrors>3)
                throw new InvalidOperationException($"UI blocked at {uxStep} view {screen} {problem} {banner.text} errors={reviewErrors}");
            if(recordingScreen)return;
            bool other=false;ContinueRoute(ref other);
            if(other)return;
            switch(uxStep)
            {
                case 0:
                    if(!UiReady(View.Home,1,25)||!scenery.Ready||scenery.Pending>4)return;
                    CaptureView("menu");
                    UiNext();break;
                case 1:
                    if(!UiReady(View.Home))return;
                    UiPress("Настройки");UiNext();break;
                case 2:
                    if(!UiReady(View.Options))return;
                    CaptureView("settings");UiNext();break;
                case 3:
                    if(!UiReady(View.Options))return;
                    UiPress("Применить");UiNext();break;
                case 4:
                    if(!UiReady(View.Home))return;
                    UiPress("Серверы");UiNext();break;
                case 5:
                    if(!UiReady(View.Servers))return;
                    CaptureView("servers");UiNext();break;
                case 6:
                    if(!UiReady(View.Servers))return;
                    UiPress("Назад");UiNext();break;
                case 7:
                    if(!UiReady(View.Home))return;
                    UiPress("Создать мир");UiNext();break;
                case 8:
                    if(!UiReady(View.Host)||chart==null)return;
                    CaptureView("create");
                    UiNext();break;
                case 9:
                    if(!UiReady(View.Host))return;
                    UiPress("Рельеф и острова");UiNext();break;
                case 10:
                    if(!UiReady(View.EditWorld)||chart==null)return;
                    CaptureView("terrain");UiNext();break;
                case 11:
                    if(!UiReady(View.EditWorld))return;
                    UiPress("Применить");UiNext();break;
                case 12:
                    if(!UiReady(View.Host)||chart==null)return;
                    UiPress("Правила сервера");UiNext();break;
                case 13:
                    if(!UiReady(View.EditRules))return;
                    CaptureView("rules");UiNext();break;
                case 14:
                    if(!UiReady(View.EditRules))return;
                    UiPress("Применить");UiNext();break;
                case 15:
                    if(!UiReady(View.Host)||chart==null)return;
                    if(runRoute=="screens"){UiFinish();return;}
                    worldRules.Port=int.Parse(SessionPaths.Argument("gamePort","27960"));
                    UiPress("Создать и войти");UiNext();break;
                case 16:
                    if(!UiReady(View.Play,1,35)||scenery.Pending>5)return;
                    Check(client.Map.Hash==host.Sim.Map.Hash,"client map");
                    profileId=client.Me.Id;uxWorldId=client.WorldId;
                    uxLocation=client.Prediction.Feet;
                    CaptureView("shore");UiNext();break;
                case 17:
                    if(!UiReady(View.Play))return;
                    float gap=float.MaxValue;
                    foreach(var node in client.Map.Nodes)
                    {
                        if(node.Kind!=Source.Tree)continue;
                        float dist=node.At.Distance2(uxLocation.X,uxLocation.Z);
                        if(dist>=gap)continue;
                        gap=dist;qaTarget=node;
                    }
                    Check(gap<625,"starter tree");
                    PointAt(Simulation.Target(qaTarget));Keys(K.W);UiNext();break;
                case 18:
                    if(!UiReady(View.Play,.2f,3))return;
                    PointAt(Simulation.Target(qaTarget));
                    if(N3.Distance(client.Prediction.Eye,Simulation.Target(qaTarget))>2.65f)return;
                    Keys();UiNext();break;
                case 19:
                    if(!UiReady(View.Play,.46f))return;
                    Check(N3.Distance(uxLocation,client.Prediction.Feet)>.3f,"movement key");
                    PointAt(Simulation.Target(qaTarget));
                    if(targetId!=qaTarget.Id)return;
                    CaptureView("tree");UiNext();break;
                case 20:
                    if(!UiReady(View.Play))return;
                    Keys(K.E);UiNext();break;
                case 21:
                    Keys();
                    if(client.Me.Pack.Amount(Item.Wood)==0||!client.Geometry.Hidden.Contains(qaTarget.Id))return;
                    Check(client.Me.Pack.Slots[2].Kind==Item.Wood,"gather");
                    Keys(K.Tab);UiNext();break;
                case 22:
                    Keys();
                    if(!UiReady(View.Bag))return;
                    UiPress("Slot 2");UiNext();break;
                case 23:
                    if(!UiReady(View.Bag))return;
                    CaptureView("pack");UiNext();break;
                case 24:
                    if(!UiReady(View.Bag))return;
                    UiPress("Slot 8");UiNext();break;
                case 25:
                    if(client.Me.Pack.Slots[8].Kind!=Item.Wood||!client.Me.Pack.Slots[2].Empty)return;
                    UiPress("Закрыть");UiNext();break;
                case 26:
                    if(!UiReady(View.Play))return;
                    uxLocation=client.Me.Body.Feet;
                    Keys(K.Escape);UiNext();break;
                case 27:
                    Keys();
                    if(!UiReady(View.Pause))return;
                    CaptureView("pause");UiNext();break;
                case 28:
                    if(!UiReady(View.Pause))return;
                    UiPress("Выйти в меню");UiNext();break;
                case 29:
                    if(!UiReady(View.ConfirmExit))return;
                    UiPress("Выйти в меню");UiNext();break;
                case 30:
                    if(!UiReady(View.Home,.6f,12))return;
                    UiPress("Мои миры");UiNext();break;
                case 31:
                    if(!UiReady(View.Worlds))return;
                    CaptureView("worlds");UiNext();break;
                case 32:
                    if(!UiReady(View.Worlds))return;
                    UiPress("Назад");UiNext();break;
                case 33:
                    if(!UiReady(View.Home))return;
                    UiPress("Продолжить");UiNext();break;
                case 34:
                    if(!UiReady(View.Play,1f,30))return;
                    Check(uxWorldId==client.WorldId&&client.Me.Id==profileId,"persistent world and player");
                    Check(client.Me.Pack.Slots[8].Kind==Item.Wood&&client.Geometry.Hidden.Contains(qaTarget.Id),"persistent inventory and resource");
                    Check(N3.Distance(uxLocation,client.Me.Body.Feet)<.31f,"persistent position");
                    CaptureView("return");UiNext();break;
                case 35:UiFinish();break;
            }
        }
        partial void ContinueRoute(ref bool other);
        partial void AfterViewDraw()
        {
            if(runReview&&!reviewDone)RenderPipeline.SubmitRenderRequest(art.Camera,playerRequest);
        }

        // The Windows batch player can have no swap chain. Render the real
        // overlay meshes on top of its HDRP output and keep the raw screen
        // capture from Unity separately when a swap chain is available.
        void CaptureView(string file)
        {
            Canvas.ForceUpdateCanvases();
            int w=cameraImage.width,h=cameraImage.height;
            var target=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var active=RenderTexture.active;
            var pixels=new Texture2D(w,h,TextureFormat.RGB24,false,false);
            try
            {
                var commands=new CommandBuffer{name="Vorne UI check"};
                var materials=new System.Collections.Generic.List<Material>();
                var meshes=new System.Collections.Generic.List<Mesh>();
                commands.Blit(cameraImage,target);
                commands.SetRenderTarget(target);
                commands.DisableScissorRect();
                commands.SetViewport(new Rect(0,0,w,h));
                commands.SetViewProjectionMatrices(Matrix4x4.identity,Matrix4x4.Ortho(0,w,0,h,-1,1));
                try
                {
                    foreach(var graphic in ui.Screen.GetComponentsInChildren<Graphic>())
                    {
                        if(!graphic.isActiveAndEnabled||graphic.canvasRenderer.cull)continue;
                        var mesh=graphic.canvasRenderer.GetMesh();
                        if(!mesh||mesh.vertexCount==0)continue;
                        var m=new Material(art.Capture);
                        m.mainTexture=graphic.mainTexture;
                        m.SetVector("_Color",graphic.canvasRenderer.GetColor());
                        m.SetFloat("_FontAlpha",graphic is Text?1:0);
                        var clip=Matrix4x4.Ortho(0,w,0,h,-1,1)*graphic.transform.localToWorldMatrix;
                        var vertices=mesh.vertices;
                        for(int i=0;i<vertices.Length;i++)vertices[i]=clip.MultiplyPoint3x4(vertices[i]);
                        var copy=new Mesh{vertices=vertices,uv=mesh.uv,colors32=mesh.colors32,triangles=mesh.triangles};
                        copy.UploadMeshData(true);meshes.Add(copy);
                        commands.DrawMesh(copy,Matrix4x4.identity,m,0,0);
                        materials.Add(m);
                    }
                    Graphics.ExecuteCommandBuffer(commands);
                    Debug.Log($"VORNE canvas {file} graphics={materials.Count} scale={ui.Canvas.scaleFactor} frame={ui.Frame.position}");
                }
                finally
                {
                    commands.Release();
                    foreach(var material in materials)Destroy(material);
                    foreach(var mesh in meshes)Destroy(mesh);
                }
                RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0,0,w,h),0,0,false);pixels.Apply(false);
                File.WriteAllBytes(Path.Combine(paths.Root,file+".png"),pixels.EncodeToPNG());
                Debug.Log($"VORNE UI shot {file} {w}x{h}");
            }
            finally
            {
                RenderTexture.active=active;
                RenderTexture.ReleaseTemporary(target);Destroy(pixels);
            }
            if((file=="menu"||file=="shore")&&SessionPaths.Argument("captureNative")=="1")StartCoroutine(CheckScreen(file));
        }
        IEnumerator CheckScreen(string file)
        {
            recordingScreen=true;
            yield return new WaitForEndOfFrame();
            var pixels=ScreenCapture.CaptureScreenshotAsTexture();
            if(pixels)
            {
                File.WriteAllBytes(Path.Combine(paths.Root,file+"-native.png"),pixels.EncodeToPNG());
                Destroy(pixels);
            }
            recordingScreen=false;
        }
    }
}
#endif
