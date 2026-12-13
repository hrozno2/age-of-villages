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
    // The 3D world on screen: a Badlands match renders with all its effects for 600 ticks without errors, the effect
    // pools stay within their fixed sizes, and a mid-game frame is timed. With AOV_SHOTS=<label> set it also saves
    // three screenshots (town at the start, a mid-lane fight, a tower under attack) and the frame time under
    // docs/superpowers/mockups/visuals/.
    public class VisualsSmokeTest
    {
        const int ShotWidth = 1600, ShotHeight = 900;

        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        static string Label { get { return System.Environment.GetEnvironmentVariable("AOV_SHOTS"); } }

        static string ShotFolder
        {
            get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "superpowers", "mockups", "visuals")); }
        }

        [UnityTest]
        public IEnumerator BadlandsRendersSixHundredTicksWithEffects()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var cam = Camera.main;
            var rt = new RenderTexture(ShotWidth / 2, ShotHeight / 2, 24);
            var effects = Object.FindAnyObjectByType<CombatEffects>();
            var heroFx = Object.FindAnyObjectByType<HeroEffects>();
            Assert.IsNotNull(effects);
            Assert.IsNotNull(heroFx, "the scene has hero effects");
            Assert.IsNotNull(Object.FindAnyObjectByType<Atmosphere>(), "the scene has the time-of-day light");
            Assert.IsNotNull(Object.FindAnyObjectByType<AmbientLife>(), "the scene has ambient life");
            // Lane fights start near minute 1; run on to there first, then render 600 ticks of it.
            while (runner.Match.State.Tick < 600 && runner.Match.State.Winner == Winner.None)
            {
                runner.DebugFastForward(30);
                yield return null;
            }
            int start = runner.Match.State.Tick;
            int effectChildren = effects.transform.childCount;
            int maxLive = 0;
            // Ten ticks a frame, rendering every frame, so every view and effect runs on a real camera.
            float giveUp = Time.realtimeSinceStartup + 240f;
            while (runner.Match.State.Tick < start + 600 && runner.Match.State.Winner == Winner.None)
            {
                Assert.Less(Time.realtimeSinceStartup, giveUp, "600 rendered ticks took over four minutes; at tick " + runner.Match.State.Tick);
                runner.DebugFastForward(10);
                Render(cam, rt);
                yield return null;
                maxLive = Mathf.Max(maxLive, effects.Live);
                Assert.LessOrEqual(effects.PoolSize, CombatEffects.Capacity, "the effect pool never grows past its size");
                Assert.LessOrEqual(effects.ParticlesAlive, effects.ParticleBudget);
                Assert.LessOrEqual(heroFx.NumberPoolSize, HeroEffects.NumberPoolCapacity);
            }
            Assert.GreaterOrEqual(runner.Match.State.Tick, start + 600);
            Assert.Greater(effects.PoolSize, 0, "fights drew effects");
            Assert.AreEqual(effectChildren, effects.transform.childCount, "effects make no new objects as they play");
            Debug.Log("effects: pool " + effects.PoolSize + " of " + CombatEffects.Capacity + ", most live at once " + maxLive);
            rt.Release();
            Object.Destroy(rt);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator MidGameFrameTimeAndScreenshots()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            var cam = Camera.main;
            var rt = new RenderTexture(ShotWidth, ShotHeight, 24);

            if (Label != null)
            {
                for (int i = 0; i < 30; i++) { Render(cam, rt); yield return null; }
                yield return Shot(cam, rt, "1-town");
            }

            // Minute 5: waves and heroes meet in every lane.
            var clock = Stopwatch.StartNew();
            while (runner.Match.State.Tick < 3000 && runner.Match.State.Winner == Winner.None)
            {
                if (runner.Match.State.Tick % 500 < 25) Debug.Log("visuals test at tick " + runner.Match.State.Tick + " after " + clock.ElapsedMilliseconds + " ms");
                runner.DebugFastForward(25);
                yield return null;
            }
            var fight = FightSpot(runner.Match);
            rts.LookAt(fight, 20f);
            // Time sixty real frames at normal speed, the camera rendering each one.
            var times = new List<double>();
            var watch = new Stopwatch();
            for (int i = 0; i < 90; i++)
            {
                watch.Restart();
                Render(cam, rt);
                yield return null;
                if (i >= 30) times.Add(watch.Elapsed.TotalMilliseconds);
            }
            times.Sort();
            double sum = 0;
            foreach (var t in times) sum += t;
            string report = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "frame ms at tick {0}: mean {1:0.00}, p95 {2:0.00}, units {3}, buildings {4}",
                runner.Match.State.Tick, sum / times.Count, times[(int)(times.Count * 0.95f)], runner.Match.State.Units.Count,
                runner.Match.State.Buildings.Count);
            Debug.Log(report);
            if (Label != null)
            {
                rts.LookAt(FightSpot(runner.Match), 20f);
                for (int i = 0; i < 12; i++) { Render(cam, rt); yield return null; }
                yield return Shot(cam, rt, "2-fight");
            }

            // A tower under attack: run on until a lane tower is hurt with enemies at its foot.
            Vector3 tower = Vector3.zero;
            while (runner.Match.State.Tick < 9000 && runner.Match.State.Winner == Winner.None && !TowerUnderAttack(runner.Match, out tower))
            {
                runner.DebugFastForward(25);
                yield return null;
            }
            if (Label != null && tower != Vector3.zero)
            {
                rts.LookAt(tower, 19f);
                for (int i = 0; i < 12; i++) { Render(cam, rt); yield return null; }
                yield return Shot(cam, rt, "3-tower");
                Directory.CreateDirectory(ShotFolder);
                File.WriteAllText(Path.Combine(ShotFolder, Label + "-frametime.txt"), report + "\n");
            }
            rt.Release();
            Object.Destroy(rt);
            LogAssert.NoUnexpectedReceived();
        }

        static void Render(Camera cam, RenderTexture rt)
        {
            var old = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = old;
        }

        static IEnumerator Shot(Camera cam, RenderTexture rt, string name)
        {
            if (Label == null) yield break;
            yield return new WaitForEndOfFrame();
            Render(cam, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            Directory.CreateDirectory(ShotFolder);
            File.WriteAllBytes(Path.Combine(ShotFolder, Label + "-" + name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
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
                    if ((WorldSpace.FromMilli(b.Pos) - pa).sqrMagnitude > 36f) continue;
                    score += b.IsHero ? 4 : 1;
                    if (b.Owner == 1 - a.Owner) enemy = true;
                }
                if (enemy && score > bestScore) { bestScore = score; best = pa; }
            }
            return best;
        }

        static bool TowerUnderAttack(Match m, out Vector3 at)
        {
            var s = m.State;
            at = Vector3.zero;
            foreach (var b in s.Buildings)
            {
                var def = m.Defs.buildings[b.Def];
                if (def.laneTier != 1 && def.laneTier != 2) continue;
                if (b.Hp >= TownTech.MaxHp(s, m.Defs, b)) continue;
                var c = WorldSpace.FootprintCenter(b.Origin, def.width, def.height);
                int near = 0;
                foreach (var u in s.Units)
                    if (u.Owner == 1 - b.Owner && (WorldSpace.FromMilli(u.Pos) - c).sqrMagnitude < 49f) near++;
                if (near >= 3) { at = c; return true; }
            }
            return false;
        }
    }
}
