using System;
using System.IO;
using System.Collections.Generic;
using System.Numerics;

namespace Vorne.Domain
{
    public enum Verb : byte
    {
        Take=1, Select=2, Transfer=3, Drop=4, Equip=5, Use=6, Craft=7, Service=8,
        Shoot=9, Reload=10, Place=11, Interact=12, Upgrade=13, Respawn=14, Sail=15,
        LeaveSeat=16, Trade=17, Learn=18, Attach=19, Invite=20, Accept=21, LeaveTeam=22,
        Chat=23, Repair=24, Refill=25, Lock=26, Detach=27, Authorize=28, Study=29
    }

    public struct Command
    {
        public uint Number;
        public Verb Verb;
        public int Target, Slot, Other, Amount;
        public float Yaw,Pitch;
        public string Message;
        public void Write(BinaryWriter w)
        {
            w.Write(Number);w.Write((byte)Verb);
            w.Write(Target);w.Write(Slot);w.Write(Other);w.Write(Amount);
            w.Write(Yaw);w.Write(Pitch);
            if(Verb==Verb.Chat)w.Put(Message,200);
        }
        public static Command Read(BinaryReader r)
        {
            var c=new Command{Number=r.ReadUInt32(),Verb=(Verb)r.ReadByte(),Target=r.ReadInt32(),
                Slot=r.ReadInt32(),Other=r.ReadInt32(),Amount=r.ReadInt32(),Yaw=r.ReadSingle(),Pitch=r.ReadSingle()};
            if(c.Verb==Verb.Chat)c.Message=r.Text(200);
            return c;
        }
    }

    public sealed class Survivor
    {
        public int Id;
        internal string Identity;
        public string Name;
        public Motion Body;
        public bool Online;
        public int Selected;
        public readonly Bag Pack=new Bag();
        public ref Slot Hand => ref Pack.Slots[Selected];
        public float Health=100,Food=92,Drink=93,Air=100,Warmth=37,Bleeding,Poison;
        public bool Dead=>Health<=0;
        public ulong Knowledge;
        public int Team, SpawnPoint;
        public long Ready, Trigger, Reload, CraftEnd, Died, InviteEnd;
        public int Pending, InviteFrom;
        internal InputFrame Current;
        internal uint LastRequest;
        internal long LastFrame, BudgetTick;
        internal int Budget;
        public uint LastInput=>Current.Number;

        public void WritePersonal(BinaryWriter w)
        {
            w.Write((byte)Selected);w.Write(Knowledge);w.Write(Team);w.Write(SpawnPoint);
            w.Write(Ready);w.Write(Trigger);w.Write(Reload);w.Write(CraftEnd);w.Write(Pending);w.Write(Died);
            w.Write(InviteFrom);w.Write(InviteEnd);
            Pack.Write(w);
        }
        public void ReadPersonal(BinaryReader r,HashSet<int> ids=null)
        {
            Selected=r.ReadByte(); Knowledge=r.ReadUInt64(); Team=r.ReadInt32(); SpawnPoint=r.ReadInt32();
            Ready=r.ReadInt64();Trigger=r.ReadInt64();Reload=r.ReadInt64();CraftEnd=r.ReadInt64();Pending=r.ReadInt32();Died=r.ReadInt64();
            InviteFrom=r.ReadInt32(); InviteEnd=r.ReadInt64();
            if(Selected>=Bag.Hot||Team<0||SpawnPoint<0||Pending<0||Pending>1000)throw new InvalidDataException("Profile");
            Pack.Load(r,ids);
        }
        public void WriteVitals(BinaryWriter w)
        {
            w.Write(Health);w.Write(Food);w.Write(Drink);w.Write(Air);w.Write(Warmth);w.Write(Bleeding);w.Write(Poison);
        }
        public void ReadVitals(BinaryReader r)
        {
            Health=r.ReadSingle();Food=r.ReadSingle();Drink=r.ReadSingle();Air=r.ReadSingle();Warmth=r.ReadSingle();
            Bleeding=r.ReadSingle();Poison=r.ReadSingle();
            if(!Protocol.Range(Health,0,100)||!Protocol.Range(Food,0,100)||!Protocol.Range(Drink,0,100)||
                !Protocol.Range(Air,0,100)||!Protocol.Range(Warmth,0,55)||!Protocol.Range(Bleeding,0,100)||!Protocol.Range(Poison,0,100))
                throw new InvalidDataException("Vitals");
        }
    }

    public sealed partial class Simulation
    {
        public const int ProfileLimit=2048;
        public Guid Id {get; private set;}
        public long Tick {get; private set;}
        public readonly Rules Rules;
        public readonly WorldMap Map;
        public readonly Obstacles Geometry;
        public readonly List<Survivor> Players=new List<Survivor>();
        public readonly Dictionary<int,long> Depleted=new Dictionary<int,long>();
        public int Online {get; private set;}
        public long Revision {get; private set;}
        public int Serial=>serial;
        int serial=200000;
        int spawnSerial;
        readonly List<int> returns=new List<int>();
        public int Next()=>checked(++serial);
        public Simulation(Rules rules,WorldMap map)
        {
            rules.Validate();Rules=rules;Map=map;Geometry=new Obstacles(map);Id=Guid.NewGuid();
        }

        public Survivor Player(int id)
        {
            foreach(var p in Players) if(p.Id==id)return p;
            return null;
        }
        void Spawn(Survivor p)
        {
            var stream=new SeedStream(Map.Spec.Seed,"arrivals",spawnSerial++);
            int index=stream.Index(Map.Starts.Length);
            for(int i=0;i<32;i++)
            {
                var s=Map.Starts[(index+i/4)%Map.Starts.Length].Offset(stream.Unit()*6.283185f,stream.Range(.12f,2.4f));
                float h=Map.Height(s.X,s.Z);
                if(h<.28f||Geometry.Clip(s.X,s.Z,h+.05f,h+Travel.Stand,.4f,out _,out _)) continue;
                bool free=true;
                foreach(var other in Players)
                    if(other!=p&&other.Online&&s.Distance2(other.Body.Feet.X,other.Body.Feet.Z)<1.8f) {free=false;break;}
                if(!free)continue;
                Vector3 f=new Vector3(s.X,h,s.Z);
                p.Body=new Motion{Feet=f,Yaw=Protocol.Face(f,Vector3.Zero),Mode=Posture.Ground};
                return;
            }
            var home=Map.Starts[index];var fallback=new Vector3(home.X,Map.Height(home.X,home.Z),home.Z);
            p.Body=new Motion{Feet=fallback,Yaw=Protocol.Face(fallback,Vector3.Zero),Mode=Posture.Ground};
        }

        public Denial Attach(string identity,string name,out Survivor player)
        {
            player=null;
            if(identity==null||identity.Length!=64||!Protocol.IsLabel(name))return Denial.Invalid;
            foreach(char c in identity)if(!Uri.IsHexDigit(c))return Denial.Invalid;
            foreach(var candidate in Players)
            {
                if(candidate.Identity!=identity)continue;
                if(candidate.Online)return Denial.Duplicate;
                player=candidate;break;
            }
            if(Online>=Rules.MaxPlayers){player=null;return Denial.Full;}
            if(player==null)
            {
                if(Players.Count>=ProfileLimit)return Denial.Capacity;
                player=new Survivor{Id=Next(),Identity=identity};
                Spawn(player);
                player.Pack.Give(Item.Knife,1,ref serial);
                player.Pack.Give(Item.Bandage,1,ref serial);
                Players.Add(player);
            }
            player.Name=name;
            player.Current=new InputFrame{Yaw=player.Body.Yaw,Pitch=player.Body.Pitch};
            player.LastRequest=0;player.LastFrame=Tick;player.BudgetTick=Tick;player.Budget=0;
            player.Online=true;Online++;Revision++;
            return Denial.None;
        }
        public void Detach(Survivor p)
        {
            if(p==null||!p.Online||Player(p.Id)!=p)return;
            p.Online=false;Online--;Revision++;
        }
        public Denial Input(Survivor player,InputFrame input)
        {
            if(player==null || !player.Online)return Denial.NoAccess;
            if(!input.Valid)return Denial.Invalid;
            if(input.Number<=player.LastInput)return Denial.Stale;
            if(input.Number-player.LastInput>4096)return Denial.Invalid;
            player.Current=input;
            player.LastFrame=Tick;
            return Denial.None;
        }

        public Denial Act(Survivor player,Command c)
        {
            if(player==null||!player.Online||Player(player.Id)!=player)return Denial.NoAccess;
            if(c.Number==0||c.Number<=player.LastRequest)return Denial.Stale;
            if(c.Number-player.LastRequest>1024)return Denial.Invalid;
            player.LastRequest=c.Number;
            if(Tick-player.BudgetTick>=Protocol.TickRate){player.Budget=0;player.BudgetTick=Tick;}
            if(++player.Budget>35)return Denial.Rate;
            if(!Protocol.Range(c.Yaw,0,360)||!Protocol.Range(c.Pitch,-89,89)||c.Target<0||
               c.Slot < -1 || c.Slot>4096 || c.Other < -1 || c.Other>4096 || c.Amount < 0 || c.Amount>10000)
                return Denial.Invalid;
            if(player.Dead&&c.Verb!=Verb.Respawn)return Denial.Dead;
            Denial result=Dispatch(player,c);
            if(result==Denial.None) Revision++;
            return result;
        }

        Denial Dispatch(Survivor p,Command cmd)
        {
            switch(cmd.Verb)
            {
                case Verb.Select:
                    if(cmd.Slot<0||cmd.Slot>=Bag.Hot)return Denial.Invalid;
                    if(cmd.Slot!=p.Selected){p.Selected=cmd.Slot;p.Reload=0;}
                    return Denial.None;
                case Verb.Take:return Take(p,cmd.Target);
                case Verb.Transfer:
                    if(cmd.Target!=0)return Denial.NoAccess;
                    return p.Pack.Move(cmd.Slot,p.Pack,cmd.Other,cmd.Amount,ref serial);
                case Verb.Equip:
                    if(!p.Pack.Index(cmd.Slot)||p.Pack.Slots[cmd.Slot].Empty)return Denial.Invalid;
                    int dst=Catalog.Get(p.Pack.Slots[cmd.Slot].Kind).Equipment;
                    if(dst<0)return Denial.Invalid;
                    return p.Pack.Move(cmd.Slot,p.Pack,cmd.Slot==dst?-1:dst,1,ref serial);
                default:return Denial.Invalid;
            }
        }

        public static Vector3 Target(Node node)=>new Vector3(node.X,node.Y+(node.Kind==Source.Tree?1.15f:.52f),node.Z);
        public Denial Reach(Survivor p,Vector3 target,int ignore=0,float range=3.45f)
        {
            if(Vector3.DistanceSquared(p.Body.Eye,target)>range*range)return Denial.TooFar;
            return Geometry.Visible(p.Body.Eye,target,ignore)?Denial.None:Denial.Occluded;
        }
        Denial Take(Survivor p,int id)
        {
            if(!Map.FindNode(id,out var node))return Denial.Missing;
            var access=Reach(p,Target(node),-id);
            if(access!=Denial.None)return access;
            if(Depleted.ContainsKey(id))return Denial.Empty;
            if(Tick<p.Ready)return Denial.TooSoon;
            Item kind;
            int quantity;
            switch(node.Kind)
            {
                case Source.Tree:kind=Item.Wood;quantity=38;break;
                case Source.Stone:kind=Item.Stone;quantity=32;break;
                case Source.Iron:kind=Item.Ore;quantity=18;break;
                case Source.Sulfur:kind=Item.Sulfur;quantity=16;break;
                case Source.Fruit:kind=Item.Meal;quantity=3;break;
                case Source.Spring:
                    p.Drink=100;p.Pack.Give(Item.Water,1,ref serial);
                    p.Ready=Tick+Protocol.TickRate*2;return Denial.None;
                default:return Denial.WrongZone;
            }
            bool tool=p.Hand.Usable && (kind==Item.Wood&&p.Hand.Kind==Item.Axe||
                    node.Kind>=Source.Stone&&node.Kind<=Source.Sulfur&&p.Hand.Kind==Item.Pick);
            quantity=Math.Max(1,(int)(quantity*Rules.Gather*(tool?2:1)));
            if(!p.Pack.Give(kind,quantity,ref serial))return Denial.NoSpace;
            if(tool){p.Hand.Wear(1);p.Pack.Touch();}
            p.Ready=Tick+(tool?9:16);
            MarkDepleted(id,140);
            return Denial.None;
        }
        void MarkDepleted(int id,int seconds)
        {
            Depleted[id]=Tick+seconds*Protocol.TickRate*8/(7+Math.Min(Online,10));
            Geometry.Hidden.Add(id);
        }
        void Replenish()
        {
            returns.Clear();
            foreach(var kv in Depleted)
            {
                if(kv.Value>Tick || !Map.FindNode(kv.Key,out var n)) continue;
                bool clear=true;
                foreach(var p in Players)
                    if(p.Online&&n.At.Distance2(p.Body.Feet.X,p.Body.Feet.Z)<80*80){clear=false;break;}
                if(clear) returns.Add(kv.Key);
            }
            foreach(var id in returns){Depleted.Remove(id);Geometry.Hidden.Remove(id);Revision++;}
        }
        public void Advance()
        {
            Tick++;
            foreach(var p in Players)
            {
                if(!p.Online || p.Dead)continue;
                var frame=p.Current;
                if(Tick-p.LastFrame>9){frame.X=frame.Z=0;frame.Buttons=0;}
                Travel.Move(Map,Geometry,ref p.Body,frame,1,p.Pack.Equipped(Item.Fins)?1.45f:1);
            }
            if(Tick%(Protocol.TickRate*3)==0)Replenish();
        }
    }
}
