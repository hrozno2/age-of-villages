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
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        static Mesh Chunk(MapView map, TilePos t)
        {
            foreach (var f in map.GetComponentsInChildren<MeshFilter>())
                if (f.name.StartsWith("Trees ") && f.sharedMesh != null && f.sharedMesh.bounds.Contains(new Vector3(t.X + 0.5f, f.sharedMesh.bounds.center.y, t.Y + 0.5f))) return f.sharedMesh;
            return null;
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
            for (int i = 0; i < 60 && s.Land.Felled < felled + 12; i++) { runner.DebugFastForward(50); yield return null; }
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
            var line = Object.FindAnyObjectByType<UIDocument>().rootVisualElement.Q<Label>("info-gather");
            StringAssert.Contains("wood left", line.text);

            runner.Restart();
            yield return SimWait.Ticks(runner);
            yield return null; yield return null;
            Assert.AreEqual(0, runner.Match.State.Land.Felled - runner.Match.State.Land.Cut.Count, "only the wall lines are open in a new match");
        }
    }
}
