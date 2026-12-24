using System.Collections;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// Rock round: standing rock keeps out of play. Groups inside the map stay low, off the lanes, out of the towns and
    /// on open ground, and a map's rock stays within its triangle budget. Prints what each map draws.
    /// </summary>
    public class RockScapeTest
    {
        // Every new game draws a seed, and it changes a map's rock by up to half. These two cost the most of the eight loaded on
        // Ashfall Caldera, the heaviest map the setup offers.
        static readonly int[] WorstSeeds = { 11, 12386 };

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator RockKeepsOutOfPlay()
        {
            LogAssert.ignoreFailingMessages = true;
            foreach (var layout in MapCatalog.Picker(DefsLoader.Load()).Union(new[] { MapLayout.IronhorseCut, MapLayout.CrownMesa, MapLayout.HoarfrostPass }))
            foreach (int seed in WorstSeeds)
            {
                MatchRunner.StartSeed = seed;
                yield return MatchScene.Load(layout);
                yield return SimWait.SceneStarted();
                for (int i = 0; i < 5; i++) yield return null;
                var match = Object.FindAnyObjectByType<MatchRunner>().Match;
                var rock = Object.FindAnyObjectByType<DesertScape>().Rock;
                Assert.IsNotNull(rock, layout + " has its rock");
                Debug.Log("[rock] " + layout + " seed " + seed + ": " + rock.Triangles + " triangles in " + rock.Chunks.Count + " chunks, " + rock.Groups + " groups, "
                    + rock.Inside.Count + " inside, " + rock.Buttresses + " buttresses");
                Assert.Greater(rock.Groups, 10, layout + " has rock in groups");
                Assert.Less(rock.Triangles, 700000, layout + " seed " + seed + ": the rock stays in budget");
                var map = match.State.Map;
                if (map.Tiles.Count(t => t == Sim.Terrain.Mesa) > 500) Assert.Greater(rock.Buttresses, 10, layout + "'s mesas have buttresses");
                foreach (var g in rock.Inside)
                {
                    Assert.LessOrEqual(g.w, RockScape.LowRock, layout + ": a rock at " + g + " could hide a soldier");
                    var t = map.At(Mathf.FloorToInt(g.x), Mathf.FloorToInt(g.y));
                    Assert.IsTrue(t == Sim.Terrain.Dirt || t == Sim.Terrain.Grass, layout + ": a rock at " + g + " stands on " + t);
                    for (int p = 0; p < map.TownHalls.Length; p++)
                        Assert.IsFalse(Placement.InZone(match.State, match.Defs, p, new TilePos(Mathf.FloorToInt(g.x), Mathf.FloorToInt(g.y))), layout + ": a rock at " + g + " stands in a town");
                }
            }
        }
    }
}
