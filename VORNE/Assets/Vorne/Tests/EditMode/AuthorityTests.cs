using System;
using System.IO;
using NUnit.Framework;
using Vorne.Domain;

namespace Vorne.Tests
{
    public sealed class AuthorityTests
    {
        Simulation sim;
        Survivor a;
        readonly string identity=Digest.Of("integration");
        [SetUp]
        public void SetUp()
        {
            var rules=new Rules();
            sim=new Simulation(rules,WorldMap.Create(rules.World));
            Assert.AreEqual(Denial.None,sim.Attach(identity,"Лея",out a));
        }

        [Test]
        public void ReplayCannotMintOrSplitStackTwice()
        {
            int before=a.Pack.Amount(Item.Bandage);
            var order=new Command{Number=1,Verb=Verb.Transfer,Slot=1,Amount=1,Other=3};
            Assert.AreEqual(Denial.None,sim.Act(a,order));
            Assert.AreEqual(Denial.Stale,sim.Act(a,order));
            Assert.AreEqual(before,a.Pack.Amount(Item.Bandage));
            Assert.AreEqual(Item.Bandage,a.Pack.Slots[3].Kind);
            Assert.AreEqual(Denial.Invalid,sim.Input(a,new InputFrame{Number=1,X=float.PositiveInfinity}));
            Assert.AreEqual(0,a.LastInput);
        }

        [Test]
        public void ProfileIdentitySurvivesProcessBoundary()
        {
            Assert.AreEqual(Denial.Duplicate,sim.Attach(identity,"Бета",out var duplicate));
            Assert.IsNull(duplicate);
            for(int i=0;i<60;i++)sim.Advance();
            var restored=Simulation.Deserialize(sim.Rules,sim.Serialize());
            Assert.AreEqual(0,restored.Online);
            Assert.AreEqual(sim.Tick,restored.Tick);
            Assert.AreEqual(Denial.None,restored.Attach(identity,"Бета",out var same));
            Assert.AreEqual(a.Id,same.Id);
            Assert.AreEqual(a.Body.Feet,same.Body.Feet);
            Assert.AreEqual(a.Hand.Id,same.Hand.Id);
            Assert.AreEqual(sim.Map.Hash,restored.Map.Hash);
        }

        [Test]
        public void InvalidSaveAndSettingsFailClosed()
        {
            var bytes=sim.Serialize();
            Array.Resize(ref bytes,bytes.Length-2);
            Assert.Throws<EndOfStreamException>(()=>Simulation.Deserialize(sim.Rules,bytes));
            var changed=new Rules { World=WorldSpec.Default(916) };
            Assert.Throws<IncompatibleWorld>(()=>Simulation.Deserialize(changed,sim.Serialize()));
            Assert.Throws<ArgumentException>(()=>new Rules{Gather=float.NaN}.Validate());
        }

        [Test]
        public void FailedTransferPreservesStackAndIds()
        {
            int serial=123;
            var target=new Bag(1);
            Assert.IsTrue(target.Give(Item.Ore,1,ref serial));
            int item=a.Hand.Id;
            Assert.AreEqual(Denial.NoSpace,a.Pack.Move(0,target,-1,1,ref serial));
            Assert.AreEqual(124,serial);
            Assert.AreEqual(item,a.Hand.Id);
            Assert.AreEqual(Item.Ore,target.Slots[0].Kind);
        }
    }
}
