using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using Terrain = AgeOfVillages.Sim.Terrain;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // The desert dressing on Badlands: the ground wears the desert shader, the wilds are dressed with props and set
    // pieces, and none of it lands on a lane, in a town's build zone, or on a point, tower, camp or gathering spot.
    // The Low level draws the plain ground and fewer props.
    public class DesertDressingTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [TearDown]
        public void Unforce() { TerrainDetail.Force = null; }

        [UnityTest]
        public IEnumerator PropsKeepOffLanesTownsAndSpots()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            yield return null;
            var scape = Object.FindAnyObjectByType<DesertScape>();
            Assert.IsNotNull(scape, "the scene has the desert dressing");
            Assert.IsNotNull(Object.FindAnyObjectByType<DesertLife>(), "the scene has desert life");
            Assert.IsTrue(scape.GroundDressed, "the ground wears the desert shader");
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var s = runner.Match.State;
            var d = runner.Match.Defs;
            var zones = scape.Zones;
            Assert.Greater(scape.Placed.Count, 300, "the wilds are dressed");
            int high = scape.Placed.Count;
            foreach (var p in scape.Placed)
            {
                var at = new Vector2(p.x, p.y);
                Assert.Greater(zones.RoadDistance(at), 2.5f, "a prop at " + at + " stands on a lane");
                int tx = Mathf.FloorToInt(at.x), ty = Mathf.FloorToInt(at.y);
                if (s.Map.InBounds(tx, ty))
                {
                    for (int pl = 0; pl < s.Map.TownHalls.Length; pl++)
                        Assert.IsFalse(Placement.InZone(s, d, pl, new TilePos(tx, ty)), "a prop at " + at + " stands in a town's build zone");
                    var t = s.Map.At(tx, ty);
                    Assert.IsTrue(t == Terrain.Dirt || t == Terrain.Grass, "a prop at " + at + " stands on " + t);
                }
                Assert.Greater(zones.ClearDistance(at), 0.3f, "a prop at " + at + " stands on a point, tower, camp or gathering spot");
            }

            TerrainDetail.Force = GraphicsQuality.Level.Low;
            scape.Rebuild();
            Assert.IsFalse(scape.GroundDressed, "Low keeps the plain lit ground");
            Assert.Less(scape.Placed.Count, high, "Low draws fewer props");
            TerrainDetail.Force = null;
            scape.Rebuild();
            Assert.IsTrue(scape.GroundDressed);
        }

        [UnityTest]
        public IEnumerator WaterRegistersWetSandAndBuildsMeshes()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var line = new[] { new Vector2(20f, 60f), new Vector2(30f, 64f), new Vector2(40f, 62f) };
            var mesh = DesertWater.Ribbon(line, 1.2f, 0.04f, 0.2f, 3);
            Assert.Greater(mesh.vertexCount, 5, "the ribbon has both banks along every point");
            var pool = DesertWater.Pool(0.4f);
            Assert.Greater(pool.vertexCount, 8);
            Assert.IsNotNull(DesertWater.Material);
            var kit = new MeshKit();
            DesertWater.Banks(kit, line, 1.2f, 5, 0.8f);
            Assert.Greater(kit.VertexCount, 0, "the banks are dressed");
            int v = DesertWater.Version;
            var key = new object();
            DesertWater.Register(key, line, 1.2f);
            Assert.AreEqual(v + 1, DesertWater.Version);
            yield return null;
            yield return null;
            DesertWater.Unregister(key);
            Object.Destroy(mesh);
            Object.Destroy(pool);
        }
    }
}
