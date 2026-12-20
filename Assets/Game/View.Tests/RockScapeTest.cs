using System.Collections;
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
        [UnityTest]
        [Timeout(900000)]
        public IEnumerator RockKeepsOutOfPlay()
        {
            LogAssert.ignoreFailingMessages = true;
            foreach (var layout in new[] { MapLayout.Badlands, MapLayout.CrownMesa, MapLayout.HoarfrostPass, MapLayout.AshfallCaldera })
            {
                yield return MatchScene.Load(layout);
                yield return SimWait.SceneStarted();
                for (int i = 0; i < 5; i++) yield return null;
                var match = Object.FindAnyObjectByType<MatchRunner>().Match;
                var rock = Object.FindAnyObjectByType<DesertScape>().Rock;
                Assert.IsNotNull(rock, layout + " has its rock");
                Debug.Log("[rock] " + layout + ": " + rock.Triangles + " triangles in " + rock.Chunks.Count + " chunks, " + rock.Groups + " groups, "
                    + rock.Inside.Count + " inside, " + rock.Buttresses + " buttresses");
                Assert.Greater(rock.Groups, 10, layout + " has rock in groups");
                Assert.Less(rock.Triangles, 700000, layout + ": the rock stays in budget");
                if (layout != MapLayout.Badlands) Assert.Greater(rock.Buttresses, 10, layout + "'s mesas have buttresses");
                var map = match.State.Map;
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
