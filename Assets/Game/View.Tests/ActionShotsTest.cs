using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The graphics loop's fixed set of pictures: a real match that bots play on both sides, seen by the play camera. The
    // biggest fight of each stretch of the match is taken three frames running so shots, dust and motion show; then the
    // town as built, the town filled, the streets close up, and the woods, mine and rock round it. The same seed and the
    // same spots every time, so two rounds can be laid side by side. Skipped unless AOV_ACTION_SHOTS=<folder> is set.
    //   AOV_ACTION_LAYOUT (default Badlands), AOV_ACTION_SEED (default 7), AOV_ACTION_UNTIL (last tick, default 12000)
    public class ActionShotsTest
    {
        const int Width = 1920, Height = 1080, FirstFight = 2500, Stretch = 2400, GoodFight = 12;
        const float Near = 7f;

        string folder;
        MatchRunner runner;
        RtsCamera rts;
        Camera cam;
        RenderTexture rt;

        static string Env(string name, string fallback)
        {
            string v = System.Environment.GetEnvironmentVariable(name);
            return string.IsNullOrEmpty(v) ? fallback : v;
        }

        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [UnityTest]
        [Timeout(1500000)]
        public IEnumerator TownAndFightsAsThePlayerSeesThem()
        {
            folder = Env("AOV_ACTION_SHOTS", null);
            if (folder == null) Assert.Ignore("set AOV_ACTION_SHOTS to a folder");
            Directory.CreateDirectory(folder);
            LogAssert.ignoreFailingMessages = true;
            var layout = (MapLayout)System.Enum.Parse(typeof(MapLayout), Env("AOV_ACTION_LAYOUT", "Badlands"));
            int until = int.Parse(Env("AOV_ACTION_UNTIL", "12000"), CultureInfo.InvariantCulture);
            MatchRunner.StartSeed = int.Parse(Env("AOV_ACTION_SEED", "7"), CultureInfo.InvariantCulture);
            yield return MatchScene.Load(layout);
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.DebugBotPlaysHuman = true;
            rts = Object.FindAnyObjectByType<RtsCamera>();
            cam = Camera.main;
            rt = new RenderTexture(Width, Height, 24);
            GraphicsQuality.Apply(GraphicsQuality.Level.High);
            var s = runner.Match.State;

            int fights = 0;
            for (int from = FirstFight; from + Stretch <= until && s.Winner == Winner.None; from += Stretch)
            {
                yield return Play(from);
                int best = 0, score = 0;
                Vector3 at = Vector3.zero;
                while (s.Tick < from + Stretch && s.Winner == Winner.None)
                {
                    score = Biggest(s, out at);
                    if (score > best) best = score;
                    if (score >= GoodFight) break;
                    runner.DebugFastForward(20);
                    yield return null;
                }
                if (score < 4) { Debug.Log("[action] no fight before tick " + s.Tick + ", best " + best); continue; }
                fights++;
                string name = "fight" + fights;
                rts.LookAt(at, 17f);
                yield return SimWait.Ticks(runner, 8);
                for (int i = 0; i < 3; i++) { yield return SimWait.Ticks(runner, 3); Save(name + "-" + (char)('a' + i)); }
                Biggest(s, out at);
                rts.LookAt(at, 24f);
                yield return SimWait.Ticks(runner, 3);
                Save(name + "-play");
                yield return WithHud(name + "-hud");
                Debug.Log("[action] " + name + " at tick " + s.Tick + ", size " + score);
            }

            var hall = TownLookViewTest.HallCentre(runner.Match, 0);
            yield return Look("town-built", hall, 24f);
            TownLookViewTest.FillTown(runner.Match, 0);
            yield return SimWait.Ticks(runner, 4);
            yield return Look("town-full", hall, 24f);
            yield return Look("town-street", hall + new Vector3(2f, 0f, 2f), 13f);
            yield return Look("town-edge", hall + new Vector3(10f, 0f, 4f), 20f);
            foreach (var kind in new[] { Resource.Wood, Resource.Gold, Resource.Food })
                if (Nearest(s.Map, kind, hall, out var site)) yield return Look("country-" + kind.ToString().ToLowerInvariant(), site, 20f);
            yield return Look("country-middle", new Vector3(s.Map.Width * 0.5f, 0f, s.Map.Height * 0.5f), 24f);

            rt.Release();
            Object.Destroy(rt);
            Assert.Greater(fights, 0, "the match had a fight to photograph");
        }

        IEnumerator Play(int tick)
        {
            var s = runner.Match.State;
            while (s.Tick < tick && s.Winner == Winner.None)
            {
                runner.DebugFastForward(Mathf.Min(100, tick - s.Tick));
                yield return null;
            }
        }

        // The spot where most units of both towns stand together: twice the smaller side's count, three more for each hero.
        static int Biggest(MatchState s, out Vector3 at)
        {
            int best = 0;
            at = Vector3.zero;
            foreach (var u in s.Units)
            {
                if (u.Hp <= 0 || u.Owner > 1) continue;
                var here = WorldSpace.FromMilli(u.Pos);
                int own = 0, foe = 0, heroes = 0;
                var sum = Vector3.zero;
                foreach (var v in s.Units)
                {
                    if (v.Hp <= 0 || v.Owner > 1) continue;
                    var there = WorldSpace.FromMilli(v.Pos);
                    if ((there - here).sqrMagnitude > Near * Near) continue;
                    if (v.Owner == u.Owner) own++; else foe++;
                    if (v.IsHero) heroes++;
                    sum += there;
                }
                int score = Mathf.Min(own, foe) == 0 ? 0 : Mathf.Min(own, foe) * 2 + heroes * 3;
                if (score > best) { best = score; at = sum / (own + foe); }
            }
            return best;
        }

        static bool Nearest(MapDef map, Resource kind, Vector3 from, out Vector3 at)
        {
            at = from;
            float best = float.MaxValue;
            if (map.ResourcePoints == null) return false;
            foreach (var p in map.ResourcePoints)
            {
                if (p.Kind != kind) continue;
                var c = WorldSpace.TileCenter(p.Pos);
                if ((c - from).sqrMagnitude < best) { best = (c - from).sqrMagnitude; at = c; }
            }
            return best < float.MaxValue;
        }

        IEnumerator Look(string name, Vector3 at, float height)
        {
            rts.LookAt(at, height);
            for (int i = 0; i < 20; i++) { TownLookViewTest.Render(cam, rt); yield return null; }
            Save(name);
        }

        void Save(string name)
        {
            TownLookViewTest.Render(cam, rt);
            var before = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            RenderTexture.active = before;
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
        }

        IEnumerator WithHud(string name)
        {
            var settings = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>().panelSettings;
            var ui = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = ui;
            settings.clearColor = true;
            settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            for (int i = 0; i < 6; i++) yield return null;
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), HudThemeShotsTest.Compose(cam, ui));
            settings.targetTexture = null;
            settings.clearColor = false;
            ui.Release();
            Object.Destroy(ui);
        }
    }
}
