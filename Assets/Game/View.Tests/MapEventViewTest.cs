using System.Collections;
using System.IO;
using AgeOfVillages.Sim;
using AgeOfVillages.View.Cine;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Map events on screen: on every layout that has one the event is forced (MapEventSystem.StartIn), its first
    // warning takes the camera to the place under a title card, the marks show, the thing itself shows, and the
    // second warning is a Watch card and no scene. With cinematics off there is no scene at all. The railway gets
    // the same. Each writes its pictures into ~/.cache/age-of-villages/events/.
    public class MapEventViewTest
    {
        static readonly MapLayout[] WithEvent =
        {
            MapLayout.Splitwater, MapLayout.SawtoothGorge, MapLayout.CrownMesa, MapLayout.HoarfrostPass, MapLayout.ThunderheadStrand,
            MapLayout.WindscourPrairie, MapLayout.AshfallCaldera, MapLayout.LongwinterHollow, MapLayout.HangmossBayou,
        };

        static string Folder
        {
            get { return Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), ".cache", "age-of-villages", "events"); }
        }

        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
            CineSettings.ForceAuto = false; // no opening scene; each test turns scenes on once the match runs
        }

        [TearDown]
        public void PutThingsBack()
        {
            CineSettings.ForceAuto = null;
            Time.timeScale = 1f;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            if (runner != null) runner.DebugSpeed = 1;
        }

        static IEnumerator Until(System.Func<bool> done, float seconds, string what)
        {
            float giveUp = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < giveUp) yield return null;
            Assert.IsTrue(done(), what);
        }

        // World and HUD (the scene's card with it) in one picture.
        // (Not WaitForEndOfFrame: in batch mode there is no end-of-frame render and it never resumes.)
        static IEnumerator Shot(string name)
        {
            const int W = 1280, H = 720;
            var cam = Camera.main;
            if (cam == null) yield break;
            var world = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var ui = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var hud = Object.FindAnyObjectByType<HudController>();
            var panel = hud != null ? hud.GetComponent<UIDocument>().panelSettings : null;
            if (panel != null) { panel.targetTexture = ui; panel.clearColor = true; panel.colorClearValue = new Color(0f, 0f, 0f, 0f); }
            yield return null;
            yield return null;
            var old = cam.targetTexture;
            cam.targetTexture = world;
            cam.Render();
            cam.targetTexture = old;
            var a = new Texture2D(W, H, TextureFormat.RGBA32, false);
            var b = new Texture2D(W, H, TextureFormat.RGBA32, false);
            var prev = RenderTexture.active;
            RenderTexture.active = world; a.ReadPixels(new Rect(0, 0, W, H), 0, 0); a.Apply();
            RenderTexture.active = ui; b.ReadPixels(new Rect(0, 0, W, H), 0, 0); b.Apply();
            RenderTexture.active = prev;
            if (panel != null) { panel.targetTexture = null; panel.clearColor = false; }
            var pw = a.GetPixels32();
            var pu = b.GetPixels32();
            for (int i = 0; i < pw.Length; i++)
            {
                int inv = 255 - pu[i].a;
                pw[i].r = (byte)Mathf.Min(255, pu[i].r + pw[i].r * inv / 255);
                pw[i].g = (byte)Mathf.Min(255, pu[i].g + pw[i].g * inv / 255);
                pw[i].b = (byte)Mathf.Min(255, pu[i].b + pw[i].b * inv / 255);
                pw[i].a = 255;
            }
            a.SetPixels32(pw);
            a.Apply();
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), a.EncodeToPNG());
            Object.Destroy(a); Object.Destroy(b);
            world.Release(); ui.Release();
            Object.Destroy(world); Object.Destroy(ui);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheEventWarnsWithASceneThenShowsThenIsACard([ValueSource(nameof(WithEvent))] MapLayout layout)
        {
            yield return MatchScene.Load(layout);
            yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            Assert.IsNotNull(runner);
            yield return Until(() => runner.Match != null && runner.Match.State.Tick >= 3, 120f, "the match runs");
            var view = runner.GetComponent<MapEventView>();
            var d = runner.GetComponent<CineDirector>();
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            Assert.IsNotNull(view, "the runner has a map event view");
            Assert.IsNotNull(d, "and a director");
            var s = runner.Match.State;
            var defs = runner.Match.Defs;
            Assert.IsTrue(MapEventSystem.Active(s, defs), layout + " has an event");
            var site = s.Map.Features.Events[0];
            var def = MapEventSystem.Def(defs, site);
            var st = s.Lane.Events.Sites[0];
            var focus = new Vector3(site.Focus.X + 0.5f, 0f, site.Focus.Y + 0.5f);
            yield return Until(() => !d.Playing, 30f, "no scene plays before the event");

            // The first warning: the camera goes there under the title card; the match is not held.
            CineSettings.ForceAuto = true;
            MapEventSystem.StartIn(s, 0, def.warningTicks);
            yield return Until(() => st.Phase == MapEventPhase.Warning, 60f, "the warning starts");
            yield return Until(() => view.ScenesStarted == 1, 20f, "the first warning starts the scene");
            Assert.IsTrue(d.Playing, "the scene plays");
            Assert.IsFalse(runner.Paused, "the match goes on under it");
            Assert.IsNotEmpty(view.LastAnnounced, "and it is announced");
            int tickAtScene = s.Tick;
            yield return new WaitForSecondsRealtime(1.4f);
            if (d.Playing) yield return Shot(layout + "-1-scene");
            yield return Until(() => !d.Playing, 30f, "the scene ends by itself");
            Assert.AreEqual("mapEvent", d.LastFinished);
            Assert.Greater(s.Tick, tickAtScene, "ticks ran during the scene");
            Assert.IsTrue(rts.enabled, "the camera is the player's again");

            // The marks during the warning, then the thing itself.
            rts.LookAt(focus, 34f);
            yield return null; yield return null;
            if (st.Phase == MapEventPhase.Warning)
            {
                Assert.IsTrue(view.TelegraphOn, "the marks show while it warns");
                Assert.Greater(view.QuadsDrawn, 0, "something is drawn on the ground");
                yield return Shot(layout + "-2-warning");
            }
            runner.DebugSpeed = 4;
            yield return Until(() => st.Phase == MapEventPhase.Active, 90f, "the event starts");
            runner.DebugSpeed = 1;
            int wait = def.kind == MapEventSystem.Sweep ? Mathf.Max(8, (int)(MapEventSystem.LineLength(site, st.Runs % site.Lines.Length) / (2L * Mathf.Max(1, def.speed))))
                : def.kind == MapEventSystem.Prize ? 200 : 12;
            int target = s.Tick + wait;
            runner.DebugSpeed = 4;
            yield return Until(() => s.Tick >= target || st.Phase != MapEventPhase.Active, 90f, "it runs a while");
            runner.DebugSpeed = 1;
            if (def.kind == MapEventSystem.Prize)
            {
                var front = MapEventSystem.FrontPoint(site, st, st.Runs % site.Lines.Length);
                rts.LookAt(new Vector3(front.X / 1000f, 0f, front.Y / 1000f), 26f);
                yield return null;
            }
            yield return null;
            if (st.Phase == MapEventPhase.Active) Assert.IsTrue(view.HazardOn, "the event shows while it acts");
            yield return Shot(layout + "-3-active");

            // The second time: a Watch card, no scene.
            runner.DebugSpeed = 8;
            yield return Until(() => st.Phase == MapEventPhase.Idle, 180f, "the event ends");
            runner.DebugSpeed = 1;
            int cards = view.CardsOffered;
            MapEventSystem.StartIn(s, 0, def.warningTicks);
            yield return Until(() => st.Phase == MapEventPhase.Warning, 60f, "it warns again");
            yield return null; yield return null;
            Assert.AreEqual(1, view.ScenesStarted, "no second scene");
            Assert.AreEqual(cards + 1, view.CardsOffered, "a Watch card instead");
            Assert.IsFalse(d.Playing);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator WithCinematicsOffTheWarningIsOnlyACardAndASkippedSceneGivesTheCameraBack()
        {
            yield return MatchScene.Load(MapLayout.WindscourPrairie);
            yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            yield return Until(() => runner.Match != null && runner.Match.State.Tick >= 3, 120f, "the match runs");
            var view = runner.GetComponent<MapEventView>();
            var d = runner.GetComponent<CineDirector>();
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            var cam = rts.GetComponent<Camera>();
            var s = runner.Match.State;
            var def = MapEventSystem.Def(runner.Match.Defs, s.Map.Features.Events[0]);
            var st = s.Lane.Events.Sites[0];
            MapEventSystem.StartIn(s, 0, def.warningTicks);
            yield return Until(() => st.Phase == MapEventPhase.Warning, 60f, "the warning starts");
            yield return null; yield return null;
            Assert.AreEqual(0, view.ScenesStarted, "cinematics off: no scene");
            Assert.AreEqual(1, view.CardsOffered, "a Watch card");
            Assert.IsFalse(d.Playing);

            // The card's scene, skipped half way: the camera comes back exactly.
            rts.LookAt(new Vector3(40f, 0f, 44f), 28f);
            yield return null; yield return null;
            var pos = cam.transform.position; var rot = cam.transform.rotation;
            Assert.IsTrue(d.PlayMapEvent("Across the roads", "Buffalo stampede", "", new Vector3(63f, 0f, 63f)), "the scene plays when asked");
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.IsTrue(d.Playing);
            d.Skip();
            yield return null;
            Assert.IsFalse(d.Playing, "skipped");
            Assert.IsTrue(d.LastSkipped);
            Assert.Less(Vector3.Distance(cam.transform.position, pos), 1e-3f, "the camera is back where it was");
            Assert.Less(Quaternion.Angle(cam.transform.rotation, rot), 0.05f);
            Assert.IsTrue(rts.enabled);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheRailwayGetsTheSameScene()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            yield return Until(() => runner.Match != null && runner.Match.State.Tick >= 3, 120f, "the match runs");
            var view = runner.GetComponent<MapEventView>();
            var d = runner.GetComponent<CineDirector>();
            var s = runner.Match.State;
            yield return Until(() => !d.Playing, 30f, "no scene plays before the train");
            CineSettings.ForceAuto = true;
            s.Lane.Train.NextRun = s.Tick + runner.Match.Defs.train.warningTicks;
            yield return Until(() => s.Lane.Train.Phase == TrainPhase.Warning, 60f, "the train warns");
            yield return Until(() => view.ScenesStarted == 1, 20f, "its first warning starts the scene");
            Assert.IsTrue(d.Playing);
            yield return new WaitForSecondsRealtime(1.4f);
            if (d.Playing) yield return Shot("Badlands-1-scene");
            yield return Until(() => !d.Playing, 30f, "the scene ends by itself");
            Assert.AreEqual("mapEvent", d.LastFinished);
        }
    }
}
