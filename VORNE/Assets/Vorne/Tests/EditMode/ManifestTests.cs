using System;
using System.IO;
using NUnit.Framework;
using Vorne.Domain;

namespace Vorne.Tests
{
    public class ManifestTests
    {
        [Test]
        public void RoundTripAndIntegrity()
        {
            var a=WorldMap.Create(WorldSpec.Default(-1,2000));
            byte[] data=a.Encode();
            var b=WorldMap.Decode(data,a.Hash);
            CollectionAssert.AreEqual(data,b.Encode());
            Assert.AreEqual(a.Nodes.Length,b.Nodes.Length);
            Assert.AreEqual(a.WaterRatio,b.WaterRatio);
            data[data.Length-1]^=1;
            Assert.Throws<InvalidDataException>(()=>WorldMap.Decode(data,a.Hash));
            Assert.Throws<InvalidDataException>(()=>WorldMap.Decode(new byte[WorldMap.ManifestLimit+1],a.Hash));
        }

        [Test]
        public void CompareWithRecordedCoreClrManifestBatch()
        {
            int compared=0, mismatches=0;
            var path=Path.Combine(UnityEngine.Application.dataPath,"../../docs/qa/seed-batch.csv");
            foreach(string line in File.ReadLines(path))
            {
                if(line.StartsWith("seed,")) continue;
                string[] c=line.Split(',');
                WorldSpec s=WorldSpec.Default(int.Parse(c[0]),int.Parse(c[1]));
                s.IslandCount=int.Parse(c[2]);s.Depth=int.Parse(c[9]);s.Vegetation=int.Parse(c[10]);
                s.WaterPercent=int.Parse(c[11]);s.Channel=int.Parse(c[12]);s.MinorSites=int.Parse(c[13]);s.Districts=int.Parse(c[14]);
                var m=WorldMap.Create(s);
                if(c[3]!=m.Hash)
                {
                    if(mismatches<10) TestContext.WriteLine($"seed={s.Seed} size={s.Size} Mono={m.Hash}");
                    mismatches++;
                }
                compared++;
            }
            TestContext.WriteLine($"Compared {compared}, mismatched {mismatches}");
            Assert.GreaterOrEqual(compared,100);
            Assert.AreEqual(0,mismatches);
        }
    }
}
