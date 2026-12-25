using System.Collections;
using System.Diagnostics;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Land round on screen: a tree that falls leaves its chunk redrawn over a few frames, the sites show what is left,
    // and a new match on the same map has its trees back.
    public class LandViewTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartup()
        {
            yield return null;
        }

        static Mesh Chunk(MapView map, TilePos t)
        {
            foreach (var f in map.GetComponentsInChildren<MeshFilter>())
                if (f.name.StartsWith("Trees ") && f.sharedMesh != null && f.sharedMesh.bounds.Contains(new Vector3(t.X + 0.5f, f.sharedMesh.bounds.center.y, t.Y + 0.5f))) return f.sharedMesh;
            return null;
        }

        // Corners in all the woods of the map.
        static int Drawn(MapView map)
        {
            int n = 0;
            foreach (var f in map.GetComponentsInChildren<MeshFilter>()) if (f.name.StartsWith("Trees ") && f.sharedMesh != null) n += f.sharedMesh.vertexCount;
            return n;
        }

        [UnityTest]
        public IEnumerator NoYoungTreeGrowsThroughABuildingBesideTheWoods()
        {
            yield return MatchScene.Load(MapLayout.Badlands); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var map = Object.FindAnyObjectByType<MapView>();
            var s = runner.Match.State; var d = runner.Match.Defs;
            int house = DefIndex.Building(d, "house"), size = d.buildings[house].width;
            for (int i = 0; i < 600 && map.TreesToRedraw > 0; i++) yield return null;
            int before = Drawn(map), put = 0;
            // Houses on open ground with a wood along their whole side: some of what grows there spills onto it.
            for (int i = 0; i < s.Map.Tiles.Length && put < 12; i++)
            {
                var t = new TilePos(i % s.Map.Width, i / s.Map.Width);
                if (t.X < 8 || t.Y < 8 || t.X > s.Map.Width - 8 || t.Y > s.Map.Height - 8) continue;
                bool fits = true;
                for (int y = 0; y < size; y++)
                {
                    fits &= s.Map.At(t.X - 1, t.Y + y) == Sim.Terrain.Forest;
                    for (int x = 0; x < size; x++) fits &= s.Map.At(t.X + x, t.Y + y) == Sim.Terrain.Grass && s.Occupancy.BuildingAt(new TilePos(t.X + x, t.Y + y)) == 0;
                }
                if (!fits) continue;
                var b = new Building { Id = s.NextEntityId++, Owner = 0, Def = house, Origin = t, Hp = d.buildings[house].hp, BuildProgress = d.buildings[house].buildTicks, Complete = true };
                s.Buildings.Add(b);
                s.Occupancy.Set(b, d.buildings[house]);
                put++;
            }
            Assert.AreEqual(12, put, "woods with open ground beside them");
            yield return SimWait.Ticks(runner, 3);
            for (int i = 0; i < 2000 && map.TreesToRedraw > 0; i++) yield return null;
            Assert.Less(Drawn(map), before, "the woods are drawn again without what spilled there");
        }

        // A hero's figure in the saddle took 9 to 27 ms in the frame it first mounted (24 Dec).
        [UnityTest]
        public IEnumerator EveryHeroInTheSaddleIsMadeAtTheStart()
        {
            yield return MatchScene.Load(MapLayout.Badlands); yield return SimWait.SceneStarted();
            var m = Object.FindAnyObjectByType<MatchRunner>().Match;
            PerfProbe.Named.Clear();
            PerfProbe.On = true;
            foreach (var h in m.State.Heroes) Object.Destroy(PlaceholderModels.Unit(PlaceholderModels.Mounted(m.Defs.heroes[h.Def].unit.id), h.Owner));
            PerfProbe.On = false;
            Assert.IsFalse(PerfProbe.Named.ContainsKey("model made"));
        }

        [UnityTest]
        public IEnumerator PickingABuildCardMakesNoNewModel()
        {
            yield return MatchScene.Load(MapLayout.Badlands); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            for (int i = 0; i < 600 && BuildingPictures.Left > 0; i++) yield return null;
            PerfProbe.Named.Clear();
            PerfProbe.On = true;
            runner.GetComponent<PlacementController>().Begin(DefIndex.Building(runner.Match.Defs, "house"));
            PerfProbe.On = false;
            Assert.IsFalse(PerfProbe.Named.ContainsKey("model made"), "the ghost is the model its card shows");
        }

        [UnityTest]
        public IEnumerator FelledTreesLeaveTheMapAFewRowsAFrame()
        {
            yield return MatchScene.Load(); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Layout = MapLayout.Badlands;
            runner.Restart();
            yield return SimWait.Ticks(runner);
            var m = runner.Match;
            var s = m.State;
            Assert.IsTrue(Land.On(s));
            var map = Object.FindAnyObjectByType<MapView>();
            var view = runner.GetComponent<LandView>();
            Assert.IsNotNull(view, "the HUD adds the land view");
            yield return null;

            int camp = DefIndex.Building(m.Defs, "lumbercamp");
            s.Players[0].Wood += 400000;
            TilePos at = default;
            var wood = s.Map.ResourcePoints[1].Pos;
            for (int r = 0; r < 9 && at.X == 0; r++)
                for (int y = wood.Y - r; y <= wood.Y + r && at.X == 0; y++)
                    for (int x = wood.X - r; x <= wood.X + r; x++)
                        if (Placement.Validate(s, m.Defs, 0, camp, new TilePos(x, y)) == PlacementResult.Ok) { at = new TilePos(x, y); break; }
            Assert.Greater(at.X, 0);
            var before = Chunk(map, at);
            runner.Enqueue(new PlaceBuilding { Player = 0, Def = camp, Origin = at });
            // The Town Walls' lines are cut before the match starts: count from there.
            int felled = s.Land.Felled;
            for (int i = 0; i < 120 && s.Land.Felled < felled + 12; i++) { runner.DebugFastForward(50); yield return null; }
            Assert.GreaterOrEqual(s.Land.Felled, felled + 12);
            yield return null; yield return null;
            Assert.Greater(view.TreesFallen, 0);
            int frames = 0;
            while (map.TreesToRedraw > 0 && frames++ < 400) yield return null;
            Assert.AreEqual(0, map.TreesToRedraw, "the chunks are drawn again within a few seconds");
            Assert.Greater(frames, 2, "and not all in one frame");
            Assert.AreNotSame(before, Chunk(map, at));
            UnityEngine.Debug.Log("LAND felled " + s.Land.Felled + ", redrawn in " + frames + " frames");

            // What one step of the redraw costs on this machine.
            int tile = s.Land.Cut[0];
            map.TreeChanged(tile % s.Map.Width, tile / s.Map.Width);
            var step = typeof(MapView).GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            double worst = 0;
            while (map.TreesToRedraw > 0)
            {
                var watch = Stopwatch.StartNew();
                step.Invoke(map, null);
                worst = System.Math.Max(worst, watch.Elapsed.TotalMilliseconds);
            }
            UnityEngine.Debug.Log("LAND slowest redraw step " + worst.ToString("0.00") + " ms");

            // The camp's card says what is left.
            Building built = null;
            foreach (var b in s.Buildings) if (b.Def == camp && b.Owner == 0) built = b;
            Object.FindAnyObjectByType<PlacementController>().Select(built.Id);
            yield return SimWait.Ticks(runner, 3);
            var line = Object.FindAnyObjectByType<UIDocument>().rootVisualElement.Q<Label>("info-output-detail");
            StringAssert.Contains("wood left", line.text);

            runner.Restart();
            yield return SimWait.Ticks(runner);
            yield return null; yield return null;
            Assert.AreEqual(0, runner.Match.State.Land.Felled - runner.Match.State.Land.Cut.Count, "only the wall lines are open in a new match");
        }
    }
}
