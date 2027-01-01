using System;
using System.IO;
using System.Collections.Generic;

namespace Vorne.Domain
{
    // IDs are part of both saves and packets. Append without reordering.
    public enum Item:byte
    {
        None=0, Wood=1, Stone=2, Ore=3, Sulfur=4, Scrap=5, Circuit=6, Meal=7, Water=8, Bandage=9, Kit=10,
        Knife=11, Axe=12, Pick=13, Plan=14, Pistol=15, Rifle=16, Compact=17, Shotgun=18, Harpoon=19,
        LightAmmo=20, HeavyAmmo=21, Shell=22, Bolt=23, Vest=24, Helmet=25, Suit=26, Mask=27, Fins=28,
        Tank=29, Lamp=30, Raft=31, Launch=32, Fuel=33, Charge=34, Coin=35, Optic=36, Brace=37, Grip=38,
        Magazine=39, Stock=40, Damping=41, Concrete=42, Steel=43, Composite=44, Cell=45, Chart=46,
        Fabric=47, Plating=48, Tooling=49, Beacon=50
    }

    public readonly struct Definition
    {
        public readonly string Name;
        public readonly int Limit;
        public readonly int Wear;
        public readonly int Equipment;
        public Definition(string name,int limit,int wear,int equip)
        {Name=name;Limit=limit;Wear=wear;Equipment=equip;}
    }

    public static class Catalog
    {
        static readonly Definition[] data=Populate();
        public static int Count=>data.Length-1;
        public static bool Valid(Item id)=>id>0&&(int)id<data.Length;
        public static Definition Get(Item id)=>data[(int)id];
        public static bool Gun(Item id)=>id>=Item.Pistol&&id<=Item.Shotgun;
        public static bool Weapon(Item id)=>Gun(id)||id==Item.Harpoon;
        public static bool Attachment(Item id)=>id>=Item.Optic&&id<=Item.Damping;
        public static bool Durable(Item id)=>Get(id).Wear>0;

        static Definition[] Populate()
        {
            var a=new Definition[51];
            void Def(Item id,string name,int limit=100,int wear=0,int equip=-1) => a[(int)id]=new Definition(name,limit,wear,equip);
            Def(Item.None,"",0);
            Def(Item.Wood,"Древесина",500);Def(Item.Stone,"Камень",500);Def(Item.Ore,"Руда",250);Def(Item.Sulfur,"Сера",250);
            Def(Item.Scrap,"Морской лом",250);Def(Item.Circuit,"Контроллер",20);
            Def(Item.Meal,"Провизия",10);Def(Item.Water,"Пресная вода",10);
            Def(Item.Bandage,"Бинт",10);Def(Item.Kit,"Аптечка",4);
            Def(Item.Knife,"Нож «Риф»",1,110);Def(Item.Axe,"Топор",1,85);Def(Item.Pick,"Кирка",1,85);Def(Item.Plan,"Строительный план",1);
            Def(Item.Pistol,"Пистолет «Скат»",1,180);Def(Item.Rifle,"Карабин «Волна»",1,240);
            Def(Item.Compact,"ПП «Шквал»",1,310);Def(Item.Shotgun,"Ружьё «Бакен»",1,135);
            Def(Item.Harpoon,"Гарпун «Игла»",1,90);
            Def(Item.LightAmmo,"Лёгкие патроны",90);Def(Item.HeavyAmmo,"Винтовочные патроны",60);
            Def(Item.Shell,"Дробь",30);Def(Item.Bolt,"Стрела гарпуна",16);
            Def(Item.Vest,"Бронежилет",1,100,24);Def(Item.Helmet,"Шлем",1,85,25);
            Def(Item.Suit,"Гидрокостюм",1,120,24);Def(Item.Mask,"Маска",1,100,25);
            Def(Item.Fins,"Ласты",1,110,26);Def(Item.Tank,"Баллон",1,180,27);Def(Item.Lamp,"Фонарь",1,95,28);
            Def(Item.Raft,"Плот",1);Def(Item.Launch,"Моторная лодка",1);Def(Item.Fuel,"Топливо",100);
            Def(Item.Charge,"Рейдовый заряд",4);Def(Item.Coin,"Марки",999);
            Def(Item.Optic,"Линза",4);Def(Item.Brace,"Компенсатор",4);Def(Item.Grip,"Рукоять",4);
            Def(Item.Magazine,"Увеличенный магазин",4);Def(Item.Stock,"Приклад",4);Def(Item.Damping,"Глушитель",4);
            Def(Item.Concrete,"Железобетон",100);Def(Item.Steel,"Корабельная сталь",100);
            Def(Item.Composite,"Композитная броня",60);Def(Item.Cell,"Герметичная ячейка",20);
            Def(Item.Chart,"Глубинный чертёж",1);Def(Item.Fabric,"Ткань",100);Def(Item.Plating,"Бронеплиты",1,175,24);
            Def(Item.Tooling,"Оснастка",40);Def(Item.Beacon,"Сигнальный модуль",4);
            for (int i=1;i<a.Length;i++) if(string.IsNullOrEmpty(a[i].Name)||a[i].Limit<1) throw new InvalidDataException("Definition "+i);
            return a;
        }
    }

    public struct Slot
    {
        public int Id;
        public Item Kind;
        public int Count, Condition, Max, Loaded;
        public byte Mods;
        public bool Empty=>Kind==Item.None;
        public bool Usable=>!Empty && (Max==0||Condition>0);
        public bool Has(Item mod)=>Catalog.Attachment(mod)&&(Mods & (1<<((int)mod-(int)Item.Optic)))!=0;
        public static Slot Create(Item kind,int count,int id)
        {
            int wear=Catalog.Get(kind).Wear;
            return new Slot {Id=id, Kind=kind,Count=count,Condition=wear, Max=wear};
        }
        public void Wear(int amount)
        {
            if(amount>0) Condition=Math.Max(0,Condition-amount);
        }
        public void Write(BinaryWriter w)
        {
            w.Write((byte)Kind);
            if(Empty)return;
            w.Write(Id);w.Write((ushort)Count);w.Write((ushort)Condition);w.Write((ushort)Max);
            w.Write((byte)Loaded);w.Write(Mods);
        }
        public static Slot Read(BinaryReader r)
        {
            Item kind=(Item)r.ReadByte();
            if(kind==Item.None) return default;
            if(!Catalog.Valid(kind))throw new InvalidDataException("Item kind");
            var s=new Slot {Id=r.ReadInt32(),Kind=kind,Count=r.ReadUInt16(),Condition=r.ReadUInt16(),Max=r.ReadUInt16(),Loaded=r.ReadByte(),Mods=r.ReadByte()};
            Definition d=Catalog.Get(kind);
            if(s.Id<=0||s.Count<1||s.Count>d.Limit||s.Condition>s.Max||s.Max>d.Wear||
                (d.Wear>0&&s.Max==0)||s.Mods>63||s.Loaded>80||(!Catalog.Weapon(kind)&&(s.Mods!=0||s.Loaded!=0)))
                throw new InvalidDataException("Item state");
            return s;
        }
    }

    public sealed class Bag
    {
        public const int Pack=24,Hot=6,Gear=5,PlayerSize=Pack+Gear;
        public readonly Slot[] Slots;
        public int Revision {get; private set;}
        public Bag(int size=PlayerSize)
        {
            if(size<1||size>PlayerSize)throw new ArgumentOutOfRangeException(nameof(size));
            Slots=new Slot[size];
        }
        public bool Index(int i)=>i>=0 && i<Slots.Length;
        public int Capacity=>Slots.Length==PlayerSize ? Pack : Slots.Length;
        public bool Equipped(Item item)
        {
            int idx=Catalog.Get(item).Equipment;
            return Index(idx)&&Slots[idx].Kind==item&&Slots[idx].Usable;
        }
        public void Touch()=>Revision++;
        public int Amount(Item item)
        {
            int total=0;
            for(int i=0;i<Capacity;i++) if(Slots[i].Kind==item) total+=Slots[i].Count;
            return total;
        }
        public int Free(Item item)
        {
            int amount=0,limit=Catalog.Get(item).Limit;
            for(int i=0;i<Capacity;i++)
            {
                ref var s=ref Slots[i];
                if(s.Empty)amount+=limit;
                else if(s.Kind==item)amount+=limit-s.Count;
            }
            return amount;
        }
        public bool Debit(Item item,int count)
        {
            if(!Catalog.Valid(item)||count<1||Amount(item)<count) return false;
            for(int i=0;i<Capacity && count>0;i++)
                if(Slots[i].Kind==item)
                {
                    int take=Math.Min(count,Slots[i].Count);
                    Slots[i].Count-=take;
                    if(Slots[i].Count==0)Slots[i]=default;
                    count-=take;
                }
            Touch(); return true;
        }
        public bool Give(Item item,int count,ref int serial)
        {
            if(!Catalog.Valid(item)||count<=0||Free(item)<count) return false;
            int limit=Catalog.Get(item).Limit;
            for(int pass=0;pass<2&&count>0;pass++)
            for(int i=0;i<Capacity&&count>0;i++)
            {
                ref var s=ref Slots[i];
                if(pass==0 && s.Kind==item && s.Count<limit)
                {
                    int n=Math.Min(limit-s.Count,count);
                    s.Count+=n;count-=n;
                }
                else if(pass==1 && s.Empty)
                {
                    int n=Math.Min(limit,count);
                    s=Slot.Create(item,n,checked(++serial));count-=n;
                }
            }
            Touch();return true;
        }
        bool Accept(int index,Item kind)=>Index(index)&&(index<Capacity||kind==Item.None||Catalog.Get(kind).Equipment==index);
        public Denial Move(int from,Bag destination,int to,int amount,ref int serial)
        {
            if(!Index(from)||destination==null||Slots[from].Empty||amount<1||amount>Slots[from].Count)
                return Denial.Invalid;
            ref var src=ref Slots[from];
            int limit=Catalog.Get(src.Kind).Limit;
            if(to==-1)
            {
                for(int i=0;i<destination.Capacity;i++)
                {
                    ref var target=ref destination.Slots[i];
                    if(target.Kind==src.Kind && target.Count+amount<=limit && (this!=destination||i!=from)) {to=i;break;}
                    if(to<0 && target.Empty) to=i;
                }
                if(to<0) return Denial.NoSpace;
            }
            if(!destination.Accept(to,src.Kind)|| (this==destination&&from==to)) return Denial.Invalid;
            ref var dst=ref destination.Slots[to];
            if(dst.Empty)
            {
                dst=src;dst.Count=amount;
                if(amount<src.Count)dst.Id=checked(++serial);
                src.Count-=amount;if(src.Count==0)src=default;
            }
            else if(dst.Kind==src.Kind && limit>1)
            {
                if(amount+dst.Count>limit)return Denial.NoSpace;
                dst.Count+=amount;src.Count-=amount;if(src.Count==0)src=default;
            }
            else
            {
                if(src.Count!=amount||!Accept(from,dst.Kind))return Denial.Invalid;
                var copy=dst;dst=src;src=copy;
            }
            Touch();if(destination!=this)destination.Touch();
            return Denial.None;
        }
        public bool Empty()
        {
            foreach(var s in Slots) if(!s.Empty)return false;
            return true;
        }
        public Bag Copy()
        {
            var b=new Bag(Slots.Length);
            Array.Copy(Slots,b.Slots,Slots.Length);return b;
        }
        public void Commit(Bag source)
        {
            if(Slots.Length!=source.Slots.Length)throw new InvalidOperationException("Capacity");
            Array.Copy(source.Slots,Slots,Slots.Length);
            Touch();
        }
        public void Write(BinaryWriter w)
        {
            w.Write((byte)Slots.Length);
            foreach(var s in Slots) s.Write(w);
        }
        public void Load(BinaryReader r,HashSet<int> ids=null)
        {
            if(r.ReadByte()!=Slots.Length) throw new InvalidDataException("Bag size");
            for(int i=0;i<Slots.Length;i++)
            {
                var s=Slot.Read(r);
                if(!Accept(i,s.Kind)||(!s.Empty&&ids!=null&&!ids.Add(s.Id)))throw new InvalidDataException("Invalid item assignment");
                Slots[i]=s;
            }
            Touch();
        }
    }
}
