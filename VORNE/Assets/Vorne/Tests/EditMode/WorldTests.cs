using System;
using System.Threading;
using NUnit.Framework;
using Vorne.Domain;

namespace Vorne.Tests
{
    public class WorldTests
    {
        [TestCase(0,1000)]
        [TestCase(-1,2000)]
        [TestCase(1,3000)]
        [TestCase(int.MinValue,1000)]
        [TestCase(int.MaxValue,2000)]
        [TestCase(731,1000)]
        public void RegeneratesDryBeachesAndApproaches(int seed,int size)
        {
            var spec=WorldSpec.Default(seed,size);
            WorldMap a=WorldMap.Create(spec), b=WorldMap.Create(spec);
            Assert.AreEqual(a.Hash,b.Hash);
            Assert.That(a.Starts.Length, Is.GreaterThanOrEqualTo(4));
            foreach(var s in a.Starts)
            {
                Assert.Greater(a.Height(s.X,s.Z),.5f);
                Assert.IsTrue(a.Protected(s.X,s.Z));
                Assert.IsTrue(Array.Exists(a.Nodes,n=>n.Kind==Source.Spring && s.Distance2(n.X,n.Z)<625));
            }
            foreach(var p in a.Approaches) Assert.Less(a.Height(p.X,p.Z),-1f);
            for(int i=0;i<a.Islands.Length;i++)
            {
                Island land=a.Islands[i];
                Assert.IsTrue(a.Inside(land.Center.X,land.Center.Z,land.Radius));
                for(int j=0;j<i;j++)
                {
                    Island other=a.Islands[j];
                    Assert.GreaterOrEqual(other.Center.Distance(land.Center.X,land.Center.Z),land.Radius+other.Radius+spec.Channel);
                }
            }
            TestContext.WriteLine($"seed={seed} size={size} hash={a.Hash} water={a.WaterRatio:F4} nodes={a.Nodes.Length}");
        }

        [Test]
        public void GroveAtSlopeCutoffUsesExactGridGradient()
        {
            // W02-R case 167. The centred difference at (160.97, -392.12)
            // has a slope of 0.5600000474. It must not be rounded down to 56%.
            var spec=WorldSpec.Default(-1351457848,1900);
            spec.Depth=34;spec.Vegetation=91;spec.WaterPercent=76;
            spec.Channel=30;spec.MinorSites=8;spec.Districts=2;
            var world=WorldMap.Create(spec);
            Assert.AreEqual("A0033428FA34AB3CF49786BA8DCFB4F5E4426E578463A8E37BD3811F91A968B4",world.Hash);
            Assert.IsFalse(Array.Exists(world.Nodes,n=>n.At.Distance2(160.97f,-392.12f)<.001f));
        }

        [Test]
        public void CancelAndRejectImpossibleMaps()
        {
            var s=WorldSpec.Default(731);
            Assert.Throws<OperationCanceledException>(()=>WorldMap.Create(s,new CancellationToken(true)));
            s.MinDiameter=910;
            Assert.Throws<ArgumentException>(()=>WorldMap.Create(s));
            s=WorldSpec.Default(0);
            s.Channel=-1;
            Assert.Throws<ArgumentException>(()=>WorldMap.Create(s));
        }

        [Test]
        public void ResourceDensityDoesNotMoveDistricts()
        {
            var s=WorldSpec.Default(731);
            var first=WorldMap.Create(s);
            s.Vegetation=50;
            var less=WorldMap.Create(s);
            Assert.Less(less.Nodes.Length,first.Nodes.Length);
            Assert.AreNotEqual(first.Hash,less.Hash);
            for(int i=0;i<less.Sites.Length;i++) Assert.AreEqual(first.Sites[i].Center,less.Sites[i].Center);
        }
    }
}
