using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using AgeOfVillages.Sim;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;

namespace AgeOfVillages.View.Tests
{
    // Town clutter: what people left between the buildings is the same every time, goes where something is built, keeps
    // off doors, paths, streets and footprints, has nothing to click or bump into, and leaves the match alone. With
    // AOV_CLUTTER_SHOTS=<folder> it also takes close pictures of the town, the wild finds, and the frame time with and
    // without the clutter at each graphics level.
    public class TownClutterTest
    {
        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_CLUTTER_SHOTS"); } }

        MatchRunner runner;
        TownClutter clutter;

        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [TearDown]
        public void Unforce() { TownLife.Forced = null; MatchRunner.StartSeed = null; GraphicsQuality.Apply(GraphicsQuality.Level.High); }

        IEnumerator Town()
        {
            LogAssert.ignoreFailingMessages = true;
            TownLife.Forced = GraphicsQuality.Level.High;
            MatchRunner.StartSeed = 7;
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            for (int p = 0; p < 2; p++) TownLookViewTest.FillTown(runner.Match, p);
            yield return SimWait.Ticks(runner, 3);
            clutter = Object.FindAnyObjectByType<TownClutter>();
            Assert.IsNotNull(clutter, "the town has its clutter");
            clutter.Now();
        }

        static HashSet<string> Keys(List<ClutterPiece> pieces)
        {
            var set = new HashSet<string>();
            foreach (var p in pieces) set.Add(Key(p));
            return set;
        }

        static string Key(ClutterPiece p)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0} {1:0.000} {2:0.000} {3:0.0} {4:0.000}", p.Kind, p.At.x, p.At.y, p.Yaw, p.Scale);
        }

        [UnityTest]
        public IEnumerator ClutterIsStableClearsForBuildingsAndKeepsOffDoorsAndLanes()
        {
            yield return Town();
            var m = runner.Match;
            var s = m.State;
            var pieces = new List<ClutterPiece>(clutter.Plan.Pieces);
            Assert.Greater(pieces.Count, 150, "the two towns have things lying about");
            Assert.Greater(clutter.Wild.Count, 6, "the wild has its finds");
            Assert.AreEqual(0, clutter.GetComponentsInChildren<Collider>().Length, "nothing to bump into or click");

            // Keeps off what people use.
            var roads = Object.FindAnyObjectByType<MapView>().Roads;
            foreach (var p in pieces)
            {
                Assert.AreEqual(0, s.Occupancy.BuildingAt(new TilePos((int)p.At.x, (int)p.At.y)), p.Kind + " stands in a building");
                for (int i = 0; i + 1 < roads.Length; i += 2)
                {
                    var ab = roads[i + 1] - roads[i];
                    float t = Mathf.Clamp01(Vector2.Dot(p.At - roads[i], ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                    Assert.Greater((roads[i] + ab * t - p.At).magnitude, ClutterPlan.Street, p.Kind + " lies on a lane");
                }
                foreach (var site in clutter.Sites)
                    if (!float.IsNaN(site.Door)) Assert.Greater((ClutterPlan.Doorstep(site) - p.At).magnitude, 0.4f, p.Kind + " lies at the door of " + site.Def);
                for (int i = 0; i < clutter.Plan.Trails.Count; i++)
                {
                    var t = clutter.Plan.Trails[i];
                    Vector2 from = new Vector2(t.x, t.y), along = new Vector2(t.z, t.w) - from;
                    float far = (from + along * Mathf.Clamp01(Vector2.Dot(p.At - from, along) / Mathf.Max(1e-4f, along.sqrMagnitude)) - p.At).magnitude;
                    Assert.Greater(far, 0.24f, p.Kind + " lies on a trodden path");
                }
            }

            // The same again, from nothing.
            clutter.Plan.Make(clutter.Sites, s.Occupancy, 1f, 1f);
            Assert.IsTrue(Keys(clutter.Plan.Pieces).SetEquals(Keys(pieces)), "the same town has the same clutter");
            // Lower graphics shows a part of the same picture.
            clutter.Plan.Make(clutter.Sites, s.Occupancy, 0.4f, 0.15f);
            Assert.IsTrue(Keys(clutter.Plan.Pieces).IsSubsetOf(Keys(pieces)), "Low takes things away and adds none");
            Assert.Less(clutter.Plan.Pieces.Count, pieces.Count * 0.6f);
            clutter.Plan.Make(clutter.Sites, s.Occupancy, 1f, 1f);

            // A house goes up where things lie: they are gone, and the rest of the town stays as it was.
            int house = m.Defs.buildings.FindIndex(d => d.id == "house");
            var def = m.Defs.buildings[house];
            var hall = s.Map.TownHalls[0];
            TilePos spot = default;
            int most = 0;
            for (int y = hall.Y - 14; y < hall.Y + 15; y++)
                for (int x = hall.X - 14; x < hall.X + 15; x++)
                {
                    if (!s.Map.InBounds(x, y) || !s.Map.InBounds(x + 1, y + 1)) continue;
                    int lie = 0;
                    bool free = true;
                    for (int k = 0; k < 4; k++) free &= s.Occupancy.BuildingAt(new TilePos(x + k % 2, y + k / 2)) == 0;
                    foreach (var p in pieces) if (p.At.x >= x && p.At.x < x + 2 && p.At.y >= y && p.At.y < y + 2) lie++;
                    if (free && lie > most) { most = lie; spot = new TilePos(x, y); }
                }
            Assert.Greater(most, 2, "there is a cluttered spot to build on");
            var b = new Building { Id = s.NextEntityId++, Owner = 0, Def = house, Origin = spot, Hp = def.hp };
            s.Buildings.Add(b);
            s.Occupancy.Set(b, def);
            yield return SimWait.Ticks(runner, 3);
            for (int i = 0; i < 12; i++) yield return null;
            var after = clutter.Plan.Pieces;
            foreach (var p in after)
                Assert.IsFalse(p.At.x > spot.X && p.At.x < spot.X + 2 && p.At.y > spot.Y && p.At.y < spot.Y + 2, p.Kind + " is still on the plot");
            var now = Keys(after);
            int far0 = 0, kept = 0;
            foreach (var p in pieces)
            {
                if (Mathf.Max(Mathf.Abs(p.At.x - spot.X - 1f), Mathf.Abs(p.At.y - spot.Y - 1f)) < 4f) continue;
                far0++;
                if (now.Contains(Key(p))) kept++;
            }
            Assert.Greater(kept, far0 * 0.9f, "away from the new house the town is as it was");
        }

        // Pictures and what it costs; skipped without a folder.
        [UnityTest]
        [Timeout(900000)]
        public IEnumerator PicturesAndFrameTime()
        {
            if (string.IsNullOrEmpty(Folder)) Assert.Ignore("set AOV_CLUTTER_SHOTS to a folder");
            Directory.CreateDirectory(Folder);
            yield return Town();
            var cam = Camera.main;
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            var rt = new RenderTexture(1920, 1080, 24);
            var hall = TownLookViewTest.HallCentre(runner.Match, 0);
            GraphicsQuality.Apply(GraphicsQuality.Level.High);

            yield return Shot(rts, cam, rt, hall, 24f, "town");
            foreach (var corner in new[] { new Vector3(-6f, 0f, 3f), new Vector3(6f, 0f, 5f), new Vector3(-5f, 0f, -6f), new Vector3(5f, 0f, -5f) })
                yield return Shot(rts, cam, rt, hall + corner, 9.5f, "close" + corner.x.ToString(CultureInfo.InvariantCulture) + "_" + corner.z.ToString(CultureInfo.InvariantCulture));
            yield return Shot(rts, cam, rt, TownLookViewTest.HallCentre(runner.Match, 1), 24f, "town1");
            var seen = new HashSet<Clutter>();
            foreach (var p in clutter.Wild)
                if (seen.Add(p.Kind)) yield return Shot(rts, cam, rt, new Vector3(p.At.x, 0f, p.At.y), 13f, "wild-" + p.Kind);

            var report = new StringBuilder();
            report.AppendLine("pieces " + clutter.Plan.Pieces.Count + ", wild " + clutter.Wild.Count + ", vertices " + clutter.Vertices + ", plan ms " + clutter.PlanMs.ToString("0.00", CultureInfo.InvariantCulture));
            rts.LookAt(hall, 24f);
            foreach (var level in new[] { GraphicsQuality.Level.High, GraphicsQuality.Level.Medium, GraphicsQuality.Level.Low })
            {
                TownLife.Forced = level;
                TerrainDetail.Force = level;
                Object.FindAnyObjectByType<DesertScape>().Rebuild();
                GraphicsQuality.Apply(level);
                yield return null; yield return null;
                clutter.Now();
                string name = level + " (" + clutter.Plan.Pieces.Count + " pieces, " + clutter.Vertices + " vertices, plan " + clutter.PlanMs.ToString("0.0", CultureInfo.InvariantCulture) + " ms)";
                for (int round = 0; round < 2; round++)
                    foreach (bool on in new[] { true, false })
                    {
                        foreach (var r in clutter.GetComponentsInChildren<MeshRenderer>(true)) if (r.name == "Clutter" || r.name == "Small clutter") r.enabled = on;
                        yield return Frames(cam, rt, name + (on ? " with" : " without"), report);
                    }
                foreach (var r in clutter.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = true;
                yield return Shot(rts, cam, rt, hall, 24f, "level-" + level);
            }
            TerrainDetail.Force = null;
            File.WriteAllText(Path.Combine(Folder, "frametime.txt"), report.ToString());
            Debug.Log(report.ToString());
            rt.Release();
            Object.Destroy(rt);
        }

        // Each frame drawn and waited for (a one-pixel read), so the graphics card's work is in the number.
        static IEnumerator Frames(Camera cam, RenderTexture rt, string label, StringBuilder report)
        {
            var times = new List<double>();
            var watch = new System.Diagnostics.Stopwatch();
            var one = new Texture2D(1, 1, TextureFormat.RGB24, false);
            long garbage = 0;
            using (var gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame"))
                for (int i = 0; i < 120; i++)
                {
                    watch.Restart();
                    TownLookViewTest.Render(cam, rt);
                    RenderTexture.active = rt;
                    one.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                    RenderTexture.active = null;
                    double ms = watch.Elapsed.TotalMilliseconds;
                    yield return null;
                    if (i < 20) continue;
                    times.Add(ms);
                    garbage += gc.LastValue;
                }
            Object.Destroy(one);
            times.Sort();
            report.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0}: median {1:0.00} ms, p95 {2:0.00} ms, GC {3} bytes/frame", label, times[times.Count / 2], times[(int)(times.Count * 0.95f)], garbage / times.Count));
        }

        static IEnumerator Shot(RtsCamera rts, Camera cam, RenderTexture rt, Vector3 at, float height, string name)
        {
            rts.LookAt(at, height);
            for (int i = 0; i < 12; i++) { TownLookViewTest.Render(cam, rt); yield return null; }
            TownLookViewTest.Render(cam, rt);
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
        }
    }
}
