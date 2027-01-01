using System;
using System.IO;
using UnityEngine;
using Vorne.Domain;
using Vorne.Networking;

namespace Vorne.Runtime
{
    public sealed class SessionPaths
    {
        public readonly string Root,Profiles,Worlds,Helper;
        public static string Argument(string name,string fallback=null)
        {
            var args=Environment.GetCommandLineArgs();
            for(int i=1;i<args.Length;i++)
                if(string.Equals(args[i],"-"+name,StringComparison.OrdinalIgnoreCase))
                    return i+1<args.Length?args[i+1]:string.Empty;
            return fallback;
        }
        public SessionPaths()
        {
            Root=Path.GetFullPath(Argument("vorneData",Application.persistentDataPath));
            Profiles=Path.Combine(Root,"Profiles");
            Worlds=Path.Combine(Root,"Worlds");
            Directory.CreateDirectory(Worlds);
            Helper=Path.GetFullPath(Path.Combine(Application.dataPath,"../VorneIdentity.exe"));
#if UNITY_EDITOR
            Helper=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Build/Client/VorneIdentity.exe"));
#endif
        }
        public static bool IsSlot(string slot)
        {
            if(string.IsNullOrEmpty(slot)||slot.Length>32||slot[0]=='-')return false;
            foreach(char ch in slot)if(!char.IsLetterOrDigit(ch)&&ch!='_'&&ch!='-')return false;
            return true;
        }
        public string Folder(string slot)
        {
            if(!IsSlot(slot))throw new ArgumentException("Для имени слота нужны буквы или цифры, до 32 знаков.");
            return Path.Combine(Worlds,slot);
        }
        public string Config(string slot)=>Path.Combine(Folder(slot),"server.json");
        public Rules Read(string slot)
        {
            string path=Config(slot);
            if(!File.Exists(path))return null;
            if(new FileInfo(path).Length>32768)throw new InvalidDataException("Слишком большой конфиг.");
            var value=new Rules();
            JsonUtility.FromJsonOverwrite(File.ReadAllText(path,Protocol.Utf8),value);
            value.Validate();return value;
        }
        public void Store(string slot,Rules rules)
        {
            rules.Validate();
            Directory.CreateDirectory(Folder(slot));
            string path=Config(slot);
            using(var f=new FileStream(path+".new",FileMode.Create,FileAccess.Write,FileShare.None))
            {
                var data=Protocol.Utf8.GetBytes(JsonUtility.ToJson(rules,true));
                f.Write(data,0,data.Length);f.Flush(true);
            }
            if(File.Exists(path))File.Replace(path+".new",path,path+".old",true);
            else File.Move(path+".new",path);
        }
        public AuthorityServer Host(string slot,Rules rules)
        {
            var host=new AuthorityServer(rules,Folder(slot),Helper);
            try
            {
                Store(slot,rules);
                return host;
            }
            catch {host.Dispose();throw;}
        }
    }
}
