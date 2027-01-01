using System;
using System.IO;
using System.Numerics;
using Vorne.Domain;

internal static partial class Checks
{
    static void CheckHosting(string folder)
    {
        int serial=0;
        var bag=new Bag();
        Require(bag.Give(Item.Wood,650,ref serial),"add stack");
        Require(bag.Amount(Item.Wood)==650&&bag.Slots[0].Count==500,"stack limit");
        Require(bag.Move(0,bag,2,23,ref serial)==Denial.None,"split");
        Require(bag.Slots[0].Id!=bag.Slots[2].Id&&bag.Amount(Item.Wood)==650,"unique split");
        Require(bag.Move(2,bag,0,23,ref serial)==Denial.None,"merge");
        Require(bag.Move(1,bag,0,1,ref serial)==Denial.NoSpace&&bag.Amount(Item.Wood)==650,"overflow");
        Require(bag.Move(0,bag,24,500,ref serial)==Denial.Invalid,"wood cannot equip");
        var store=new Bag(1);
        Require(store.Give(Item.Chart,1,ref serial),"single slot");
        Require(bag.Move(0,store,-1,2,ref serial)==Denial.NoSpace && bag.Amount(Item.Wood)==650,"full store");
        Require(!bag.Debit(Item.Wood,651)&&bag.Amount(Item.Wood)==650,"atomic debit");
        var settings=new Rules();
        string data=Path.Combine(folder,"saves-"+Guid.NewGuid().ToString("N"));
        string token=Digest.Of("integration-one"),other=Digest.Of("integration-two");
        Guid world;
        Vector3 home;
        int player;
        using(var disk=new SaveStore(data))
        {
            var sim=disk.Open(settings);
            world=sim.Id;
            Require(sim.Attach(token,"Lena",out var a)==Denial.None,"first session");
            Require(sim.Attach(token,"Lena",out _)==Denial.Duplicate,"duplicate session");
            Require(sim.Attach(other,"Pavel",out var b)==Denial.None,"second session");
            Require(a.Id!=b.Id,"unique players");
            player=a.Id;
            Vector3 start=a.Body.Feet;
            var input=new InputFrame{Number=1,X=1};
            Require(sim.Input(a,input)==Denial.None,"first input");
            Require(sim.Input(a,input)==Denial.Stale,"replay");
            input.Number++;input.X=float.NaN;
            Require(sim.Input(a,input)==Denial.Invalid,"malformed motion");
            for(int i=0;i<30;i++)sim.Advance();
            home=a.Body.Feet;
            float distance=Vector3.Distance(home,start);
            Require(distance>.6f&&distance<2.1f,"input timeout "+distance);
            var far=new Command{Number=1,Verb=Verb.Take,Target=100001};
            Require(sim.Act(a,far)==Denial.TooFar,"distant trade");
            Require(sim.Act(a,far)==Denial.Stale,"command replay");
            sim.Detach(a);
            Require(sim.Input(a,new InputFrame{Number=3})==Denial.NoAccess,"unauthenticated");
            Require(sim.Attach(token,"Lena",out var again)==Denial.None && again.Id==player && again.Body.Feet==home,"reconnect continuity");
            disk.Save(sim);
            sim.Advance();disk.Save(sim);
            bool excluded=false;
            try {using var otherOpen=new SaveStore(data);} catch (IOException){excluded=true;}
            Require(excluded,"parallel writer allowed");
        }
        using(var disk=new SaveStore(data))
        {
            var sim=disk.Open(settings);
            Require(sim.Id==world && sim.Online==0 && sim.Tick==31,"clock/state restart");
            Require(sim.Attach(token,"Lena",out var a)==Denial.None&&a.Id==player&&a.Body.Feet==home,"restart continuity");
            var bad=File.ReadAllBytes(disk.PathName);bad[42]^=1;File.WriteAllBytes(disk.PathName,bad);
        }
        using(var disk=new SaveStore(data))
        {
            var restore=disk.Open(settings);
            Require(disk.Recovered&&restore.Id==world&&restore.Tick==30,"rolling backup");
            disk.Save(restore);
            Require(File.Exists(disk.PathName+".bad"),"damaged file not retained");
            File.WriteAllBytes(disk.PathName,new byte[]{1,2});
            File.WriteAllBytes(disk.PathName+".bak",new byte[]{3,4});
        }
        bool refused=false;
        try {using var disk=new SaveStore(data);disk.Open(settings);}catch(InvalidDataException){refused=true;}
        Require(refused,"both invalid files must stop startup");
        Console.WriteLine("PASS server authority, stack moves, double-login, replay, restart, backup and corruption refusal");
    }
}
