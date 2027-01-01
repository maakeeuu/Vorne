using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace Vorne.Domain
{
    public sealed partial class Simulation
    {
        const int Signature=0x564f524e;
        public byte[] Serialize()
        {
            using var stream=new MemoryStream();
            using var w=new BinaryWriter(stream,Protocol.Utf8,true);
            w.Write(Signature);
            w.Write(Protocol.SaveVersion);
            w.Put(Protocol.Content);
            w.Write(Id.ToByteArray());
            w.Write(Tick); w.Write(serial); w.Write(spawnSerial);
            byte[] manifest=Map.Encode();
            w.Write(manifest.Length);w.Put(Map.Hash);w.Write(manifest);
            w.Write(Players.Count);
            foreach(var p in Players)
            {
                w.Write(p.Id);w.Put(p.Identity);w.Put(p.Name);
                p.Body.Write(w);p.WriteVitals(w);p.WritePersonal(w);
            }
            w.Write(Depleted.Count);
            foreach(var d in Depleted) {w.Write(d.Key);w.Write(d.Value);}
            w.Flush();
            return stream.ToArray();
        }

        public static Simulation Deserialize(Rules settings,byte[] bytes)
        {
            using var data=new MemoryStream(bytes,false);
            using var r=new BinaryReader(data,Protocol.Utf8);
            if(r.ReadInt32()!=Signature) throw new InvalidDataException("Сигнатура мира повреждена.");
            int schema=r.ReadInt32();
            string content=r.Text();
            if(schema!=Protocol.SaveVersion||(content!=Protocol.Content&&content!=Protocol.OldLayout))
                throw new IncompatibleWorld("Версия сохранения или набора предметов отличается. Откройте копию соответствующей сборкой.");
            Guid id=new Guid(r.ReadBytes(16));
            long tick=r.ReadInt64();int serial=r.ReadInt32(),spawns=r.ReadInt32();
            if(tick<0||tick>=long.MaxValue/2||serial<200000||serial>int.MaxValue-100000||id==Guid.Empty||spawns<0)
                throw new InvalidDataException("World header");
            int size=r.Count(WorldMap.ManifestLimit);string hash=r.Text(64);
            WorldMap map=WorldMap.Decode(r.ReadBytes(size),hash,content==Protocol.OldLayout);
            if(!settings.World.Equals(map.Spec)) throw new IncompatibleWorld("Существующий мир создан с другими настройками генерации. Выберите другой слот.");
            Simulation sim=new Simulation(settings,map){Id=id,Tick=tick,serial=serial,spawnSerial=spawns};
            var ids=new HashSet<int>();
            var identities=new HashSet<string>();
            int players=r.Count(ProfileLimit);
            for(int i=0;i<players;i++)
            {
                var p=new Survivor{Id=r.ReadInt32(),Identity=r.Text(64),Name=r.Text(80),Body=Motion.Read(r)};
                if(p.Id<=200000||p.Identity.Length!=64||!identities.Add(p.Identity)||!ids.Add(p.Id)||!Protocol.IsLabel(p.Name)
                    ||!map.Inside(p.Body.Feet.X,p.Body.Feet.Z)) throw new InvalidDataException("Profile bounds");
                p.ReadVitals(r);p.ReadPersonal(r,ids);
                sim.Players.Add(p);
            }
            int absent=r.Count(map.Nodes.Length);
            for(int i=0;i<absent;i++)
            {
                int key=r.ReadInt32();
                long time=r.ReadInt64();
                if(!map.FindNode(key,out _)||time<0||!sim.Geometry.Hidden.Add(key))throw new InvalidDataException("Resource timer");
                sim.Depleted.Add(key,time);
            }
            foreach(int n in ids) if(n>serial || n<=200000) throw new InvalidDataException("ID out of bounds");
            r.End();
            return sim;
        }
    }

    public sealed class IncompatibleWorld:Exception
    {
        public IncompatibleWorld(string message):base(message){}
    }

    // One writer per directory. The old snapshot remains valid until after
    // the new complete payload has been flushed on the same filesystem.
    public sealed class SaveStore:IDisposable
    {
        const int Limit=16*1024*1024;
        readonly FileStream lease;
        public string PathName {get;}
        public bool Recovered {get; private set;}
        public double LastSaveMs {get; private set;}
        public long LastBytes {get; private set;}
        bool preserve;
        Guid openedId;
        public SaveStore(string folder)
        {
            folder=Path.GetFullPath(folder);
            Directory.CreateDirectory(folder);
            lease=new FileStream(Path.Combine(folder,"session.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
            PathName=Path.Combine(folder,"islands.sav");
        }
        public void Dispose()=>lease.Dispose();
        static Simulation LoadOne(string path,Rules settings)
        {
            using var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(f.Length<192||f.Length>Limit+64)throw new InvalidDataException("Save size");
            using var r=new BinaryReader(f,Encoding.ASCII);
            string expected=Encoding.ASCII.GetString(r.ReadBytes(64));
            byte[] bytes=r.ReadBytes((int)f.Length-64);
            if(Digest.Of(bytes)!=expected) throw new InvalidDataException("Save integrity");
            return Simulation.Deserialize(settings,bytes);
        }
        public Simulation Open(Rules rules)
        {
            if(openedId!=Guid.Empty) throw new InvalidOperationException("Already open");
            rules.Validate();
            bool present=false;
            foreach(string path in new[]{PathName,PathName+".bak",PathName+".tmp"})
            {
                if(!File.Exists(path))continue;
                present=true;
                try
                {
                    var world=LoadOne(path,rules);
                    openedId=world.Id;
                    Recovered=preserve=path!=PathName;
                    if(path==PathName+".tmp") File.Copy(path,PathName+".recovered",true);
                    return world;
                }
                catch(Exception e) when (e is InvalidDataException || e is EndOfStreamException || e is ArgumentException)
                {
                    // IO permission and schema errors propagate. Never treat them as an empty map.
                }
            }
            if(present||File.Exists(PathName+".bad")||File.Exists(PathName+".recovered"))
                throw new InvalidDataException("Загрузить мир и резервные копии не удалось. Файлы сохранены, автоматический сброс запрещён.");
            var fresh=new Simulation(rules,WorldMap.Create(rules.World));
            openedId=fresh.Id;
            return fresh;
        }
        public void Save(Simulation sim)
        {
            if(!lease.CanWrite||openedId!=sim.Id)throw new InvalidOperationException("Wrong save owner");
            var sw=Stopwatch.StartNew();
            byte[] body=sim.Serialize();
            if(body.Length>Limit)throw new InvalidDataException("Превышен размер сохранения.");
            byte[] hash=Encoding.ASCII.GetBytes(Digest.Of(body));
            string temp=PathName+".tmp";
            using(var f=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None,32768,FileOptions.WriteThrough))
            {
                f.Write(hash,0,hash.Length);
                f.Write(body,0,body.Length);
                f.Flush(true);
            }
            if(File.Exists(PathName))
            {
                string backup=PathName+(preserve?".bad":".bak");
                File.Replace(temp,PathName,backup,true);
            }
            else File.Move(temp,PathName);
            preserve=false;
            LastBytes=body.Length+hash.Length;
            LastSaveMs=sw.Elapsed.TotalMilliseconds;
        }
    }
}
