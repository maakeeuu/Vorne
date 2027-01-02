#if !UNITY_SERVER
using System;
using System.IO;
using System.Net.Sockets;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Vorne.Domain;
using Vorne.Networking;
using Vorne.Visual;
using static Vorne.Runtime.CanvasTools;
using Body=Vorne.Domain.Motion;
using N3=System.Numerics.Vector3;

namespace Vorne.Runtime
{
    public sealed partial class VorneApp
    {
        enum View { Home, Worlds, Host, EditWorld, EditRules, Servers, Verify, Options, Wait, Play, Pause, Bag, Death, ConfirmExit, Failure }
        [Serializable]
        sealed class Preferences
        {
            public string Player="Матрос";
            public int Quality=1, Limit=90;
            public float Sensitivity=.105f,Fov=76,Volume=.72f;
            public bool Vsync, Invert, Bob=true, Stats;
            public string LastWorld="";
        }
        Preferences prefs;
        string LocalSettings=>Path.Combine(paths.Root,"options.json");
        CanvasTools ui;
        HarborAssets art;
        View screen,backTo;
        RectTransform backdrop,panel;
        Text banner;
        float expires;
        CoastWorld scenery;
        bool atSea;
        Discovery lookup;
        Listing candidate;
        int knownCount;
        bool localSearch;
        string address="127.0.0.1",remotePort="27930",joinSecret="";
        string currentSlot;
        Action delayed;
        int delayedFrame;
        float heading,look,pace,tiltAt,lastRender;
        double inputTime;
        N3 eyePrev;
        Vector3 actualEye;
        float focusFov;
        static Vector3 Game(N3 v)=>new Vector3(v.X,v.Y,v.Z);
        static Color Tint(Color c,float alpha)=>new Color(c.r,c.g,c.b,alpha);
        static float Seconds=>Time.unscaledTime;
        bool InGame=>client!=null&&client.Active&&atSea;
        void SavePrefs()
        {
            var file=LocalSettings;
            File.WriteAllText(file+".new",JsonUtility.ToJson(prefs,true),Protocol.Utf8);
            if(File.Exists(file))File.Replace(file+".new",file,null,true);
            else File.Move(file+".new",file);
        }
        void ApplyPrefs()
        {
            if(!Protocol.IsLabel(prefs.Player))prefs.Player="Матрос";
            prefs.Quality=Mathf.Clamp(prefs.Quality,0,2);
            prefs.Sensitivity=Mathf.Clamp(prefs.Sensitivity,.018f,.42f);
            prefs.Fov=Mathf.Clamp(prefs.Fov,58,98);
            prefs.Volume=Mathf.Clamp01(prefs.Volume);
            prefs.Limit=Mathf.Clamp(prefs.Limit,30,240);
            if(QualitySettings.GetQualityLevel()!=prefs.Quality) QualitySettings.SetQualityLevel(prefs.Quality,true);
            Application.targetFrameRate=prefs.Limit;
            QualitySettings.vSyncCount=prefs.Vsync?1:0;
            AudioListener.volume=prefs.Volume;
        }
        partial void StartView()
        {
            art=Camera.main.GetComponent<HarborAssets>();
            if(!art)throw new InvalidOperationException("Не собрана сцена берега.");
            prefs=new Preferences();
            if(File.Exists(LocalSettings))
            {
                try
                {
                    if(new FileInfo(LocalSettings).Length<=4096)
                        JsonUtility.FromJsonOverwrite(File.ReadAllText(LocalSettings,Protocol.Utf8),prefs);
                }
                catch(ArgumentException){prefs=new Preferences();}
            }
            ApplyPrefs();
            ui=new CanvasTools();
            backdrop=Area(ui.Screen,"Curtain",0,0,1,1);
            Fill(backdrop);backdrop.SetAsFirstSibling();
            panel=Area(ui.Frame,"Menu",0,0,1920,1080);
            banner=ui.Type(ui.Frame,"",360,934,1200,86,24,Paper,true,TextAnchor.MiddleCenter);
            banner.gameObject.AddComponent<Shadow>().effectDistance=new Vector2(1.3f,-1.3f);
            HarborView();
            Open(View.Home);
            OnViewStarted();
        }

        // Real HDRP coast, built from the same manifest and materials as play.
        Vector3 vista;
        void HarborView()
        {
            var map=WorldMap.Create(WorldSpec.Default(731));
            var ship=map.Sites[0];
            vista=new Vector3(ship.Center.X-23.7f,ship.Surface+1.91f,ship.Center.Z-49.2f);
            scenery=new CoastWorld(art,map,new Obstacles(map),vista);
            art.Camera.fieldOfView=55;
            art.Camera.nearClipPlane=.065f;
            ViewFromPort();
        }
        void ViewFromPort()
        {
            float t=Seconds;
            var at=vista+new Vector3(.69f*Mathf.Sin(t*.083f),.095f*Mathf.Sin(t*.64f),.38f*Mathf.Sin(t*.096f));
            art.Camera.transform.SetPositionAndRotation(at,Quaternion.Euler(-6.31f+.22f*Mathf.Sin(t*.274f),14.7f+.91f*Mathf.Cos(t*.042f),0));
        }

        void FocusGame(bool active)
        {
            if(active)EventSystem.current?.SetSelectedGameObject(null);
#if VORNE_QA
            if(runReview)return;
#endif
            Cursor.lockState=active?CursorLockMode.Locked:CursorLockMode.None;
            Cursor.visible=!active;
        }
        void Tell(string message,bool issue=false,float duration=3.8f)
        {
            if(!banner)return;
            banner.text=message;banner.color=issue?Error:Paper;
            banner.rectTransform.anchoredPosition=new Vector2(360,InGame?-795:-934);
            expires=Seconds+duration;
        }
        void Guard(Action job)
        {
            try { job(); }
            catch(Exception e) when (e is IOException||e is ArgumentException||e is InvalidOperationException||
                e is UnauthorizedAccessException||e is SocketException||e is IncompatibleWorld)
            {
                if(client!=null||host!=null||screen==View.Wait)
                {
                    LeaveToPort();
                    FailConnection(e is ArgumentException||e is IncompatibleWorld?e.Message:
                        "Проверьте доступ к сохранению, адрес и оба порта сервера.");
                }
                else Tell(e is ArgumentException?e.Message:"Проверьте доступ к папке мира и сетевые настройки.",true);
                Debug.LogWarning("VORNE session refused "+e.GetType().Name);
            }
        }
        void Delay(string title,Action task)
        {
            busyTitle=title;Open(View.Wait);
            delayed=task;delayedFrame=Time.frameCount+2;
        }
        void LeaveToPort()
        {
            delayed=null;lookup?.Dispose();lookup=null;
            joinSecret="";candidate=null;
            if(client!=null)client.Result-=ReceiveAnswer;
            ReleasePlayer();
            CloseSession();
            if(atSea)
            {
                scenery?.Dispose();scenery=null;
                atSea=false;
                HarborView();
            }
            currentSlot=null;
            Open(View.Home);
        }
        string problem="";
        void FailConnection(string why)
        {
            if(client!=null||host!=null||lookup!=null||atSea)LeaveToPort();
            problem=why;Open(View.Failure);
        }
        void Dial(Listing entry,string pin)
        {
            if(entry.ProtocolId!=Protocol.Version){FailConnection("Версия сервера отличается от версии клиента.");return;}
            if(!Protocol.IsLabel(prefs.Player)){Tell("Укажите имя игрока в настройках.",true);return;}
            lookup?.Dispose();lookup=null;
            client=new GameClient(entry,pin,paths.Profiles,prefs.Player,joinSecret);
            client.Result+=ReceiveAnswer;
            joinSecret="";busyTitle="Подключение";
            Open(View.Wait);
        }
        void StartLocal(string slot,Rules settings,string secret,bool create)
        {
            if(!SessionPaths.IsSlot(slot)){Tell("Идентификатор мира может содержать буквы, цифры и дефис.",true);return;}
            settings.Validate();
            if(create&&Directory.Exists(paths.Folder(slot))){Tell("Такой мир уже существует. Выберите другое имя.",true);return;}
            Delay(create?"Подготовка архипелага":"Чтение сохранения",()=>
            {
                if(create)settings.PasswordVerifier=Credentials.Verifier(secret);
                else if(!string.IsNullOrEmpty(settings.PasswordVerifier)&&!Credentials.Verify(secret,settings.PasswordVerifier))
                {FailConnection("Неверный пароль мира.");return;}
                currentSlot=slot;
                StartHost(slot,settings);
                localSearch=true;
                joinSecret=secret;hostSecret="";
                lookup=new Discovery(settings.Bind=="0.0.0.0"?"127.0.0.1":settings.Bind,settings.Port,false);
                busyTitle="Запуск сервера";
            });
        }
        void LookFor(bool lan)
        {
            if(!int.TryParse(remotePort,out int value)){Tell("Порт должен быть числом.",true);return;}
            lookup?.Dispose();lookup=null;
            localSearch=false;knownCount=0;candidate=null;
            lookup=new Discovery(address.Trim(),value,lan);
            RefreshListings(true);
        }
        void CheckLookup()
        {
            lookup.Poll();
            if(localSearch)
            {
                if(lookup.Replies.Count>0)
                {
                    var found=lookup.Replies[0];
                    if(found.Fingerprint!=host.Fingerprint)FailConnection("Отпечаток хоста не совпадает.");
                    else Dial(found,host.Fingerprint);
                }
                else if(lookup.Finished)FailConnection("Локальный мир не отвечает. Проверьте порты.");
                return;
            }
            if(knownCount!=lookup.Replies.Count||lookup.Finished)
            {
                knownCount=lookup.Replies.Count;RefreshListings(!lookup.Finished);
                if(lookup.Finished){lookup.Dispose();lookup=null;}
            }
        }
        void JoinWorld()
        {
            var p=client.Prediction;
            heading=p.Yaw;look=p.Pitch;focusFov=prefs.Fov;
            eyePrev=p.Eye;actualEye=Game(eyePrev);
            art.Camera.transform.SetPositionAndRotation(actualEye,Quaternion.Euler(look,heading,0));
            art.Camera.fieldOfView=focusFov;
            scenery.Dispose();atSea=true;
            scenery=new CoastWorld(art,client.Map,client.Geometry,actualEye);
            busyTitle="Подготовка берега";
            inputTime=0;
            if(currentSlot!=null){prefs.LastWorld=currentSlot;SavePrefs();}
            else if(candidate!=null)Remember(candidate);
            candidate=null;
            BeginPlayer();
        }
        partial void UpdateView(double elapsed)
        {
            if(banner.text.Length>0&&Seconds>expires)banner.text="";
            if(delayed!=null&&Time.frameCount>=delayedFrame)
            {var task=delayed;delayed=null;Guard(task);}
            if(lookup!=null)Guard(CheckLookup);
            var kb=Keyboard.current;
            if(kb!=null&&kb.escapeKey.wasPressedThisFrame)Back();
            if(client!=null&&client.Status==JoinState.Failed)
                FailConnection(FailureText(client.Failure));
            if(screen==View.Wait)
            {
                if(client!=null&&client.Active)
                {
                    if(!atSea)JoinWorld();
                    else if(scenery.Ready)Open(client.Me.Dead?View.Death:View.Play);
                }
                if(screen==View.Wait)RefreshLoading();
            }
            if(!atSea)ViewFromPort();
            if(InGame)Control((float)elapsed);
            scenery.Update(art.Camera.transform.position);
            UpdateInterface();
            OnViewTick();
        }
        partial void DrawView()
        {
            scenery?.DrawFrame();
            AfterViewDraw();
        }
        partial void DisposeView()
        {
            if(ui==null)return;
            lookup?.Dispose();lookup=null;
            ReleasePlayer();DisposePreview();
            scenery?.Dispose();scenery=null;
            ui.Dispose();ui=null;
            FocusGame(false);
            EndReview();
        }
        partial void OnViewStarted();
        partial void OnViewTick();
        partial void AfterViewDraw();
        partial void EndReview();
        partial void BeginPlayer();
        partial void ReleasePlayer();
    }
}
#endif
