using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Terrain = AgeOfVillages.Sim.Terrain;

namespace AgeOfVillages.View.Tests
{
    public class LavaTest
    {
        /// <summary>What burns is what is drawn: the melt lies over the middle of every lava tile and of no other tile.</summary>
        [UnityTest]
        public IEnumerator TheMeltLiesOnTheTilesThatBurn()
        {
            yield return MatchScene.Load(MapLayout.AshfallCaldera);
            yield return SimWait.SceneStarted();
            var map = Object.FindAnyObjectByType<MatchRunner>().Match.State.Map;
            var lava = GameObject.Find("Lava");
            Assert.IsNotNull(lava, "the lava is drawn");
            Assert.AreEqual("AgeOfVillages/Lava", lava.GetComponent<MeshRenderer>().sharedMaterial.shader.name);
            Assert.IsTrue(lava.GetComponent<MeshRenderer>().sharedMaterial.shader.isSupported);
            var mesh = lava.GetComponent<MeshFilter>().sharedMesh;
            var v = mesh.vertices;
            var t = mesh.triangles;
            int dry = 0, wrong = 0, tiles = 0;
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    bool drawn = false;
                    for (int i = 0; i < t.Length && !drawn; i += 3) drawn = Inside(new Vector2(x + 0.5f, y + 0.5f), v[t[i]], v[t[i + 1]], v[t[i + 2]]);
                    bool burns = map.At(x, y) == Terrain.Lava;
                    if (burns) tiles++;
                    if (burns && !drawn) dry++;
                    if (!burns && drawn) wrong++;
                }
            Assert.Greater(tiles, 0);
            Assert.AreEqual(0, dry, "of " + tiles + " lava tiles so many look safe");
            Assert.AreEqual(0, wrong, "so many safe tiles look like lava");
        }

        static bool Inside(Vector2 p, Vector3 a, Vector3 b, Vector3 c)
        {
            float x = Cross(p, a, b), y = Cross(p, b, c), z = Cross(p, c, a);
            return x + y + z != 0f && ((x >= 0f && y >= 0f && z >= 0f) || (x <= 0f && y <= 0f && z <= 0f)); // no sliver of no size
        }

        static float Cross(Vector2 p, Vector3 a, Vector3 b) { return (b.x - a.x) * (p.y - a.z) - (b.z - a.z) * (p.x - a.x); }
    }
}
