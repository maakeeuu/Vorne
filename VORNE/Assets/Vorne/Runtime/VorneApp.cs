using System;
using System.IO;
using UnityEngine;
using Vorne.Networking;
using Vorne.Domain;

namespace Vorne.Runtime
{
    public sealed partial class VorneApp:MonoBehaviour
    {
        SessionPaths paths;
        AuthorityServer host;
        GameClient client;
        double previous,nextReport;
        string stop;
        bool ending;
        int previousOnline=-1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
#if !UNITY_EDITOR
            new GameObject("VORNE").AddComponent<VorneApp>();
#endif
        }

        void Start()
        {
            try
            {
                Application.runInBackground=true;
                paths=new SessionPaths();
                previous=Time.realtimeSinceStartupAsDouble;
#if UNITY_SERVER
                Application.targetFrameRate=90;
                string slot=SessionPaths.Argument("world","Laguna");
                var settings=paths.Read(slot)??new Rules();
                string password=Environment.GetEnvironmentVariable("VORNE_SET_PASSWORD");
                if(!string.IsNullOrEmpty(password))
                {
                    Environment.SetEnvironmentVariable("VORNE_SET_PASSWORD",null);
                    settings.PasswordVerifier=Credentials.Verifier(password);
                }
                StartHost(slot,settings);
#else
#if VORNE_QA
                if(SessionPaths.Argument("probe")!=null){BeginProbe();return;}
#endif
                StartView();
#endif
            }
            catch(Exception e){Fatal(e);}
        }
        void StartHost(string slot,Rules settings)
        {
            host=paths.Host(slot,settings);
            stop=Path.Combine(paths.Folder(slot),"stop.request");
            if(File.Exists(stop))File.Delete(stop);
            Debug.Log($"VORNE READY protocol={Protocol.Version} port={settings.Port} listed={settings.Listed} locked={!string.IsNullOrEmpty(settings.PasswordVerifier)} seed={settings.World.Seed} manifest={host.Sim.Map.Hash} world={host.Sim.Id:N} tick={host.Sim.Tick} recovered={host.Recovered}");
            Debug.Log("VORNE SERVER CERT SHA256 "+host.Fingerprint);
            previous=Time.realtimeSinceStartupAsDouble;
            previousOnline=-1;nextReport=0;
        }
        void Update()
        {
            if(ending)return;
            try
            {
                double now=Time.realtimeSinceStartupAsDouble;
                double dt=now-previous;previous=now;
                if(host!=null)
                {
                    host.Pump(dt);
                    if(host.Sim.Online!=previousOnline || now>=nextReport)
                    {
                        Debug.Log(FormattableString.Invariant($"VORNE HOST tick={host.Sim.Tick} online={host.Sim.Online} peers={host.Connections} rejected={host.Rejected} saves={host.SaveCount} lastSaveMs={host.LastSaveMs:F2} tickMaxMs={host.MaxTickMs:F3} over={host.TickOverruns} tx={host.BytesSent} rx={host.BytesReceived}"));
                        previousOnline=host.Sim.Online;
                        nextReport=now+10;
                    }
                    if(now>=nextStopCheck)
                    {
                        nextStopCheck=now+.6;
                        if(File.Exists(stop)){File.Delete(stop);Exit(0);return;}
                    }
                }
#if !UNITY_SERVER
                client?.Pump();
#if VORNE_QA
                if(scenario!=null){Probe(dt);return;}
#endif
                UpdateView(Math.Min(.2,dt));
#endif
            }
            catch(Exception e){Fatal(e);}
        }
        double nextStopCheck;
#if !UNITY_SERVER
        void LateUpdate()
        {
            if(ending)return;
#if VORNE_QA
            if(scenario!=null){DisplayReview();return;}
#endif
            DrawView();
        }
#endif
        partial void DrawView();
        void Fatal(Exception e)
        {
            Debug.LogError("VORNE STOP "+e.GetType().Name+" "+e.Message+"\n"+e.StackTrace);
            Exit(2);
        }
        void CloseSession()
        {
            client?.Dispose();client=null;
            if(host!=null)
            {
                var closing=host;host=null;
                closing.Dispose();
                Debug.Log($"VORNE SAVED tick={closing.Sim.Tick} world={closing.Sim.Id:N} saves={closing.SaveCount} rejected={closing.Rejected}");
            }
        }
        void Exit(int code)
        {
            ending=true;
            try {CloseSession();}
            catch(Exception e){Debug.LogError("VORNE CLOSE "+e.GetType().Name+" "+e.Message);code=3;}
            Application.Quit(code);
        }
        void OnApplicationQuit()=>CloseSession();
        void OnDestroy()
        {
            CloseSession();
            DisposeView();
        }
        partial void StartView();
        partial void UpdateView(double elapsed);
        partial void DisposeView();
    }
}
