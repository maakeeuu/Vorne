using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Rendering.HighDefinition;
using Vorne.Domain;
using V3=System.Numerics.Vector3;
using Motion=Vorne.Domain.Motion;

namespace Vorne.Tests
{
    public sealed class CoastTests
    {
        [UnityTest]
        public IEnumerator DiveAndSurface()
        {
            var map=WorldMap.Create(WorldSpec.Default(731));
            var geometry=new Obstacles(map);
            var swimmer=new Motion{Feet=new V3(0,-1.37f,-42),Mode=Posture.Swim};
            Assert.That(map.Height(0,-42),Is.LessThan(-5));
            for(int i=0;i<60;i++)
            {
                Travel.Move(map,geometry,ref swimmer,new InputFrame{Buttons=Key.Crouch});
                if(i%10==0)yield return null;
            }
            Assert.IsTrue(swimmer.Is(Posture.Under));
            Assert.Less(swimmer.Feet.Y,-4);
            for(int i=0;i<90;i++)Travel.Move(map,geometry,ref swimmer,new InputFrame{Buttons=Key.Jump});
            Assert.IsFalse(swimmer.Is(Posture.Under));
            Assert.That(swimmer.Eye.Y,Is.InRange(.03f,.65f));
        }

        [UnityTest]
        public IEnumerator BoardCargoShipAtSouthLadder()
        {
            var map=WorldMap.Create(WorldSpec.Default(731));
            var obstacles=new Obstacles(map);
            var ship=map.Sites[0];
            Assert.AreEqual(SiteKind.Freighter,ship.Kind);
            var p=ship.Local(0,-34.53f);
            var m=new Motion{Feet=new V3(p.X,-1.37f,p.Z),Mode=Posture.Swim};
            bool climbed=false;
            for(int i=0;i<74;i++)
            {
                Travel.Move(map,obstacles,ref m,new InputFrame{Z=1});
                climbed|=m.Is(Posture.Climbing);
                if(i%10==0)yield return null;
            }
            Assert.IsTrue(climbed);
            Assert.IsTrue(m.Is(Posture.Ground));
            Assert.AreEqual(ship.Surface,m.Feet.Y,.04f);
            Assert.Greater(m.Feet.Z,p.Z+2);
        }

        [UnityTest]
        public IEnumerator ClearAftLandingAndSwimBack()
        {
            var map=WorldMap.Create(WorldSpec.Default(731));
            var geometry=new Obstacles(map);
            foreach(var kind in new[]{SiteKind.Observatory,SiteKind.Skiff})
            {
                var site=System.Array.Find(map.Sites,item=>item.Kind==kind);
                Assert.AreEqual(kind,site.Kind);
                var step=System.Linq.Enumerable.Single(SiteKit.Template(kind),
                    part=>part.Part==Part.Ladder && part.Center.Z>0 && part.Size.X>part.Size.Z);
                var edge=site.Local(step.Center.X,step.Center.Z);
                var water=site.Local(step.Center.X,step.Center.Z+2);
                var inwards=new V3(edge.X-water.X,0,edge.Z-water.Z)*.5f;
                var m=new Motion{Feet=new V3(water.X,-1.37f,water.Z),Mode=Posture.Swim};
                var frame=new InputFrame{Z=1,Yaw=Protocol.Face(V3.Zero,inwards)};
                bool climbed=false;
                float Progress()=>V3.Dot(m.Feet-step.In(site).Center,inwards);
                for(int t=0;t<150;t++)
                {
                    Travel.Move(map,geometry,ref m,frame);
                    climbed|=m.Is(Posture.Climbing);
                    if(m.Is(Posture.Ground)&&Progress()>.45f)break;
                    if(t%20==0)yield return null;
                }
                Assert.IsTrue(climbed&&m.Is(Posture.Ground),kind.ToString());
                Assert.Greater(Progress(),.45f);
                Assert.AreEqual(site.Surface,m.Feet.Y,.06f);
                frame.Yaw=Protocol.Angle(frame.Yaw+180);
                for(int t=0;t<80&&!m.Is(Posture.Swim);t++) Travel.Move(map,geometry,ref m,frame);
                Assert.IsTrue(m.Is(Posture.Swim));
                Assert.Less(Progress(),-.5f);
            }
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator LoadHdrpOceanAndHeadlessScene()
        {
            var settings=new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single);
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Vorne/Scenes/Coast.unity",settings);
            Assert.IsNotNull(Camera.main);
            var ocean=Object.FindAnyObjectByType<WaterSurface>();
            Assert.IsNotNull(ocean);
            Assert.IsTrue(ocean.underWater);
            Assert.AreEqual(0,ocean.transform.position.y,.01f);
            yield return null;
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Vorne/Scenes/Server.unity",settings);
            Assert.IsNull(Camera.main);
            Assert.IsNull(Object.FindAnyObjectByType<WaterSurface>());
            Assert.IsNull(Object.FindAnyObjectByType<AudioListener>());
        }
#endif
    }
}
