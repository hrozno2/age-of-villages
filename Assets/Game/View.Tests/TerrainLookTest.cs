using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;

namespace AgeOfVillages.View.Tests
{
    // The terrain lane's look and cost on Badlands: shots of the world at several camera spots at the start and late
    // in the match, and the frame time (CPU and GPU, synced each frame) at a late-match unit count. With
    // AOV_TERRAIN_SHOTS=<folder> the shots and a frametime.txt are written there; AOV_TERRAIN_LABEL names the round.
    public class TerrainLookTest
    {
        const int ShotWidth = 1600, ShotHeight = 900;
        const int LateTick = 12000;

        [TearDown]
        public void Unforce() { TerrainDetail.Force = null; }

        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_TERRAIN_SHOTS"); } }

        static string Label
        {
            get { var l = System.Environment.GetEnvironmentVariable("AOV_TERRAIN_LABEL"); return string.IsNullOrEmpty(l) ? "shot" : l; }
        }

        [UnityTest]
        public IEnumerator BadlandsLooksAndFrameTime()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            var cam = Camera.main;
            var rt = new RenderTexture(ShotWidth, ShotHeight, 24);
            var map = runner.Match.State.Map;
            var report = new System.Text.StringBuilder();

            var hall0 = new Vector3(map.TownHalls[0].X + 1.5f, 0, map.TownHalls[0].Y + 1.5f);
            var middle = new Vector3(map.Width * 0.5f, 0, map.Height * 0.5f);
            var lane = LaneMiddle(map, 0);
            var camp = map.Camps != null && map.Camps.Length > 0 ? new Vector3(map.Camps[0].Pos.X + 0.5f, 0, map.Camps[0].Pos.Y + 0.5f) : middle;

            yield return Spot(rts, cam, rt, hall0 + new Vector3(4, 0, 4), 24f, "a-town");
            yield return Spot(rts, cam, rt, middle, 26f, "b-middle");
            yield return Spot(rts, cam, rt, lane, 22f, "c-lane");
            yield return Spot(rts, cam, rt, camp, 20f, "d-camp");
            yield return Spot(rts, cam, rt, new Vector3(map.Width * 0.3f, 0, map.Height), 45f, "e-north-edge");
            yield return Spot(rts, cam, rt, new Vector3(0, 0, map.Height * 0.4f), 45f, "f-west-edge");
            yield return Spot(rts, cam, rt, middle, 45f, "g-wide");
            yield return Spot(rts, cam, rt, new Vector3(map.Width * 0.5f, 0, map.Height * 0.25f), 14f, "h-close");
            // A vista off the north edge with the camera tipped up past its playing pitch: buttes, hills, far
            // mountains and the sky.
            float pitch = rts.Pitch;
            rts.Pitch = 16f;
            yield return Spot(rts, cam, rt, new Vector3(map.Width * 0.5f, 0, map.Height), 30f, "n-vista");
            rts.Pitch = pitch;

            // Late in the match: waves, heroes and both towns grown.
            var clock = Stopwatch.StartNew();
            while (runner.Match.State.Tick < LateTick && runner.Match.State.Winner == Winner.None)
            {
                runner.DebugFastForward(40);
                yield return null;
            }
            Debug.Log("terrain test: fast-forwarded to tick " + runner.Match.State.Tick + " in " + clock.ElapsedMilliseconds + " ms");
            var fight = FightSpot(runner.Match);
            report.Append(Header("late fight", runner, rts, cam, fight, 22f));
            yield return TimeFrames(runner, rts, cam, fight, 22f, report, "late fight");
            yield return TimeFrames(runner, rts, cam, middle, 45f, report, "late wide");
            // The same late frames on the Low and Medium dressing, then back to High.
            var scape = Object.FindAnyObjectByType<DesertScape>();
            var life = Object.FindAnyObjectByType<DesertLife>();
            if (scape != null && life != null)
            {
                foreach (var level in new[] { GraphicsQuality.Level.Medium, GraphicsQuality.Level.Low })
                {
                    TerrainDetail.Force = level;
                    scape.Rebuild();
                    life.Build();
                    yield return TimeFrames(runner, rts, cam, fight, 22f, report, "late fight " + level + " dressing");
                    yield return Spot(rts, cam, rt, fight, 22f, "m-late-fight-" + level);
                }
                TerrainDetail.Force = null;
                scape.Rebuild();
                life.Build();
                report.AppendFormat("props {0}, set pieces {1}, fires {2}, ground dressed {3}\n", scape.PropCount, scape.SetPieceCount, scape.Fires.Count, scape.GroundDressed);
                Assert.IsTrue(scape.GroundDressed, "the High ground wears the desert shader");
                Assert.Greater(scape.PropCount, 200, "the desert is dressed");
                Assert.Greater(scape.SetPieceCount, 4, "set pieces stand in the wilds");
            }
            yield return Spot(rts, cam, rt, fight, 22f, "i-late-fight");
            yield return Spot(rts, cam, rt, hall0 + new Vector3(4, 0, 4), 26f, "j-late-town");
            yield return Spot(rts, cam, rt, fight, 14f, "k-late-close");
            var atmosphere = Object.FindAnyObjectByType<Atmosphere>();
            if (atmosphere != null)
            {
                yield return Spot(rts, cam, rt, fight, 24f, "l-sundown", () => atmosphere.Apply(1f, 1f));
                atmosphere.Apply(0f, 0f);
            }
            if (!string.IsNullOrEmpty(Folder))
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(Path.Combine(Folder, Label + "-frametime.txt"), report.ToString());
            }
            Debug.Log("terrain test report:\n" + report);
            rt.Release();
            Object.Destroy(rt);
        }

        static string Header(string what, MatchRunner runner, RtsCamera rts, Camera cam, Vector3 at, float h)
        {
            var s = runner.Match.State;
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}: tick {1}, units {2}, buildings {3}\n", what, s.Tick, s.Units.Count, s.Buildings.Count);
        }

        // Times 120 frames at 1920 x 1080 with the match running at normal speed, each synced to the GPU by a 1-pixel
        // read so the time is CPU and GPU together.
        static IEnumerator TimeFrames(MatchRunner runner, RtsCamera rts, Camera cam, Vector3 at, float h, System.Text.StringBuilder report, string what)
        {
            rts.LookAt(at, h);
            var rt = new RenderTexture(1920, 1080, 24);
            var probe = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            var times = new List<double>();
            var watch = new Stopwatch();
            for (int i = 0; i < 150; i++)
            {
                watch.Restart();
                Render(cam, rt);
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                probe.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false);
                RenderTexture.active = prev;
                yield return null;
                if (i >= 30) times.Add(watch.Elapsed.TotalMilliseconds);
            }
            times.Sort();
            double sum = 0;
            foreach (var t in times) sum += t;
            report.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "{0} 1920x1080: mean {1:0.00} ms, median {2:0.00}, p95 {3:0.00}, units {4}\n",
                what, sum / times.Count, times[times.Count / 2], times[(int)(times.Count * 0.95f)], runner.Match.State.Units.Count);
            rt.Release();
            Object.Destroy(rt);
            Object.Destroy(probe);
        }

        static IEnumerator Spot(RtsCamera rts, Camera cam, RenderTexture rt, Vector3 at, float h, string name, System.Action before = null)
        {
            rts.LookAt(at, h);
            for (int i = 0; i < 20; i++) { Render(cam, rt); yield return null; }
            if (string.IsNullOrEmpty(Folder)) yield break;
            if (before != null) before();
            Render(cam, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, Label + "-" + name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
        }

        static void Render(Camera cam, RenderTexture rt)
        {
            var old = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = old;
        }

        static Vector3 LaneMiddle(MapDef map, int lane)
        {
            if (map.Lanes == null || map.Lanes.Length <= lane) return new Vector3(map.Width * 0.5f, 0, map.Height * 0.5f);
            var w = map.Lanes[lane].Waypoints;
            var p = w[w.Length / 2];
            return new Vector3(p.X + 0.5f, 0, p.Y + 0.5f);
        }

        // Where the most units of both teams stand close together, heroes counting extra.
        static Vector3 FightSpot(Match m)
        {
            var s = m.State;
            Vector3 best = new Vector3(64, 0, 64);
            int bestScore = -1;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var a = s.Units[i];
                if (a.Owner != 0 && a.Owner != 1) continue;
                var pa = WorldSpace.FromMilli(a.Pos);
                int score = 0;
                bool enemy = false;
                for (int j = 0; j < s.Units.Count; j++)
                {
                    var b = s.Units[j];
                    if ((WorldSpace.FromMilli(b.Pos) - pa).sqrMagnitude > 64f) continue;
                    score += b.IsHero ? 4 : 1;
                    if (b.Owner == 1 - a.Owner) enemy = true;
                }
                if (enemy && score > bestScore) { bestScore = score; best = pa; }
            }
            return best;
        }
    }
}
