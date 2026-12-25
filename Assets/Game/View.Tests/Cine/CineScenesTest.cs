using System.Collections;
using System.IO;
using AgeOfVillages.Sim;
using AgeOfVillages.View.Cine;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Cine lane: every scene plays to its end, gives the camera back exactly, and can be skipped; only the intro
    // starts by itself; everything else is offered (a Watch card for a moment, the end screen's button for the
    // ending) and plays only when clicked, the match going on meanwhile; the director allocates nothing per frame. With AOV_CINE_SHOTS=<folder> each scene is also written
    // there as a frame sequence, one frame every half second of the scene (world and overlay together).
    public class CineScenesTest
    {
        const float GiveUp = 60f;
        KeptPrefs kept;
        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_CINE_SHOTS"); } }

        [UnitySetUp]
        public IEnumerator WaitForStartup()
        {
            Debug.Log("[cine-test] start " + TestContext.CurrentContext.Test.Name);
            yield return null;
            kept = new KeptPrefs(CineSettings.OffersKey, CineSettings.Key);
            CineSettings.ForceAuto = false;
            CineData.File.settings.cardGapSeconds = 0f; // these tests offer several cards at once (their distance: CineCardsTest)
        }

        [TearDown]
        public void PutThingsBack()
        {
            CineSettings.ForceAuto = null;
            CineDirector.SharedMatch = null;
            kept?.Dispose();
            kept = null;
            Time.timeScale = 1f;
            Time.captureDeltaTime = 0f;
            CineData.Reload();
            MatchRunner.PinComps = null;
        }

        struct CamPose { public Vector3 Pos; public Quaternion Rot; public float Fov; }

        static CamPose PoseOf(Camera c) { return new CamPose { Pos = c.transform.position, Rot = c.transform.rotation, Fov = c.fieldOfView }; }

        // An outer tower of the side falls (a direct write): a moment worth a Watch card.
        static IEnumerator FellTower(MatchRunner runner, int side)
        {
            var defs = runner.Match.Defs;
            var tower = runner.Match.State.Buildings.Find(b => b.Owner == side && defs.buildings[b.Def].laneTier == 1 && b.Hp > 0);
            Assert.IsNotNull(tower, "side " + side + " has an outer tower");
            tower.Hp = 0;
            yield return SimWait.Ticks(runner, 8);
        }

        // The camera somewhere the player might leave it (not the home view), then its pose.
        static IEnumerator ParkCamera(RtsCamera rts)
        {
            rts.LookAt(new Vector3(52f, 0f, 61f), 31f);
            yield return null;
            yield return null;
        }

        static void AssertGivenBack(CineDirector d, RtsCamera rts, Camera cam, CamPose before, MatchRunner runner, bool paused, string what)
        {
            Assert.IsFalse(d.Playing, what + ": the scene is over");
            Assert.IsTrue(rts.enabled, what + ": the RTS camera is the player's again");
            Assert.Less(Vector3.Distance(cam.transform.position, before.Pos), 1e-3f, what + ": the camera is back where it was");
            Assert.Less(Quaternion.Angle(cam.transform.rotation, before.Rot), 0.05f, what + ": and looks the same way");
            Assert.AreEqual(before.Fov, cam.fieldOfView, 1e-3f, what + ": with the same field of view");
            Assert.AreEqual(1f, Time.timeScale, 1e-4f, what + ": time runs at its speed");
            Assert.AreNotEqual(0, cam.cullingMask & 1 << MarkNeeds.Layer, what + ": bars and rings show again");
            if (runner != null) Assert.AreEqual(paused, runner.Paused, what + ": the match is held or running as before");
            Assert.IsFalse(d.Overlay != null && d.Overlay.Visible, what + ": the overlay is gone");
            var hud = Object.FindAnyObjectByType<HudController>();
            if (hud != null) Assert.AreNotEqual(Visibility.Hidden, hud.Root.resolvedStyle.visibility, what + ": the HUD shows again");
        }

        // The home view worked out from the match alone: just in front of the viewer's own hall, at the default height.
        static CamPose HomePose(MatchRunner runner, RtsCamera rts, Camera cam, out Vector3 focus)
        {
            var map = runner.Match.State.Map;
            var hall = map.TownHalls[runner.HumanPlayer];
            var centre = new Vector3(hall.X + 1.5f, 0f, hall.Y + 1.5f);
            focus = centre + (new Vector3(map.Width * 0.5f, 0f, map.Height * 0.5f) - centre).normalized * 3f;
            var rot = Quaternion.Euler(rts.Pitch, 0f, 0f);
            return new CamPose { Pos = focus - rot * Vector3.forward * (RtsCamera.HomeHeight / Mathf.Sin(rts.Pitch * Mathf.Deg2Rad)), Rot = rot, Fov = cam.fieldOfView };
        }

        static void AssertAtHome(CineDirector d, RtsCamera rts, Camera cam, MatchRunner runner, string what)
        {
            var home = HomePose(runner, rts, cam, out var focus);
            AssertGivenBack(d, rts, cam, home, runner, false, what);
            Assert.Less(Vector3.Distance(rts.Focus, focus), 1e-3f, what + ": the view is centred in front of the viewer's own hall");
            Assert.AreEqual(RtsCamera.HomeHeight, rts.Height, 1e-4f, what + ": at the default height");
            Assert.IsFalse(rts.Watching, what + ": not following a hero");
            var hall = runner.Match.State.Map.TownHalls[runner.HumanPlayer];
            Assert.Less(Vector3.Distance(rts.Focus, new Vector3(hall.X + 1.5f, 0f, hall.Y + 1.5f)), 3.01f, what + ": that is the viewer's hall, not the other side's");
        }

        static IEnumerator Match(int fastForward = 400)
        {
            MatchRunner.PinComps = new[] { TeamComps.Classic, TeamComps.Classic };
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            if (fastForward > 0) runner.DebugFastForward(fastForward);
            yield return SimWait.Ticks(runner, 2);
        }

        // Plays the scene started by start to its end: quickly, or as a frame sequence when shots are asked for.
        static IEnumerator PlayThrough(CineDirector d, string name, System.Func<bool> start, string orName = null)
        {
            string folder = string.IsNullOrEmpty(Folder) ? null : Path.Combine(Folder, "cine", name);
            Capture cap = folder != null ? new Capture(folder) : null;
            d.StepOverride = folder != null ? 0.5f : 0.1f;
            if (folder != null) Time.captureDeltaTime = 0.5f;
            Assert.IsTrue(start(), name + " starts");
            int frame = 0;
            float giveUp = Time.realtimeSinceStartup + GiveUp;
            while (d.Playing && Time.realtimeSinceStartup < giveUp)
            {
                if (cap != null) cap.Shot(frame++); // not WaitForEndOfFrame: it never comes in batch mode
                yield return null;
            }
            if (cap != null) cap.Dispose();
            Time.captureDeltaTime = 0f;
            d.StepOverride = 0f;
            Assert.IsFalse(d.Playing, name + " played to its end in time");
            if (orName == null || d.LastFinished != orName) Assert.AreEqual(name, d.LastFinished);
            Assert.IsFalse(d.LastSkipped, name + " was not skipped");
        }

        // A frame of world and overlay: the camera into one texture, the panel (HUD and overlay) into another, laid over.
        sealed class Capture : System.IDisposable
        {
            const int W = 1366, H = 768;
            readonly string folder;
            readonly RenderTexture world, ui;
            readonly PanelSettings panel;
            readonly Texture2D a, b;

            public Capture(string folder)
            {
                this.folder = folder;
                Directory.CreateDirectory(folder);
                foreach (var f in Directory.GetFiles(folder, "*.png")) File.Delete(f);
                world = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
                ui = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
                var hud = Object.FindAnyObjectByType<HudController>();
                panel = hud != null ? hud.GetComponent<UIDocument>().panelSettings : null;
                if (panel != null) { panel.targetTexture = ui; panel.clearColor = true; panel.colorClearValue = new Color(0f, 0f, 0f, 0f); }
                a = new Texture2D(W, H, TextureFormat.RGBA32, false);
                b = new Texture2D(W, H, TextureFormat.RGBA32, false);
            }

            public void Shot(int n)
            {
                var cam = Camera.main;
                if (cam == null) return;
                var old = cam.targetTexture;
                cam.targetTexture = world;
                cam.Render();
                cam.targetTexture = old;
                var prev = RenderTexture.active;
                RenderTexture.active = world; a.ReadPixels(new Rect(0, 0, W, H), 0, 0); a.Apply();
                RenderTexture.active = ui; b.ReadPixels(new Rect(0, 0, W, H), 0, 0); b.Apply();
                RenderTexture.active = prev;
                var pw = a.GetPixels32();
                var pu = b.GetPixels32();
                for (int i = 0; i < pw.Length; i++)
                {
                    int al = pu[i].a, inv = 255 - al;
                    pw[i].r = (byte)Mathf.Min(255, pu[i].r + pw[i].r * inv / 255);
                    pw[i].g = (byte)Mathf.Min(255, pu[i].g + pw[i].g * inv / 255);
                    pw[i].b = (byte)Mathf.Min(255, pu[i].b + pw[i].b * inv / 255);
                    pw[i].a = 255;
                }
                a.SetPixels32(pw);
                a.Apply();
                File.WriteAllBytes(Path.Combine(folder, n.ToString("000") + ".png"), a.EncodeToPNG());
            }

            public void Dispose()
            {
                if (panel != null) { panel.targetTexture = null; panel.clearColor = false; }
                world.Release(); ui.Release();
                Object.Destroy(world); Object.Destroy(ui); Object.Destroy(a); Object.Destroy(b);
            }
        }

        static void Parts(out MatchRunner runner, out CineDirector d, out RtsCamera rts, out Camera cam)
        {
            runner = Object.FindAnyObjectByType<MatchRunner>();
            d = runner.GetComponent<CineDirector>();
            rts = Object.FindAnyObjectByType<RtsCamera>();
            cam = rts.GetComponent<Camera>();
            Assert.IsNotNull(d, "the match scene's runner has a director (attached by itself)");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TheIntroPlaysToItsEndAndLandsOnTheTown()
        {
            yield return Match(0);
            Parts(out var runner, out var d, out var rts, out var cam);
            // Wherever the camera was before the scene (here: parked far off), the intro ends on the home view.
            yield return ParkCamera(rts);
            var fov = cam.fieldOfView;
            yield return PlayThrough(d, "intro", d.PlayIntro);
            Assert.AreEqual(fov, cam.fieldOfView, 1e-3f);
            AssertAtHome(d, rts, cam, runner, "intro");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TheIntroLandsOnTheViewersTownForEitherSideAndWhenSkipped()
        {
            yield return Match(0);
            Parts(out var runner, out var d, out var rts, out var cam);
            for (int side = 0; side < 2; side++)
            {
                // The viewer's side (a LAN guest and some campaign battles are side 1): a new match on that side.
                runner.HumanPlayer = side;
                runner.Restart();
                yield return null;
                yield return null;
                Assert.AreEqual(side, runner.HumanPlayer, "the match is viewed from side " + side);
                string who = "side " + side;

                // Played to its end.
                yield return ParkCamera(rts);
                rts.SetWatching(true);
                yield return PlayThrough(d, "intro", d.PlayIntro);
                AssertAtHome(d, rts, cam, runner, who + ", played out");

                // Skipped in the middle of a shot.
                yield return ParkCamera(rts);
                Assert.IsTrue(d.PlayIntro());
                for (int f = 0; f < 20; f++) yield return null;
                Assert.IsTrue(d.Playing && !d.Returning, who + ": still in its shots after 20 frames");
                d.Skip();
                yield return null;
                Assert.IsTrue(d.LastSkipped);
                AssertAtHome(d, rts, cam, runner, who + ", skipped mid-shot");

                // Skipped in the middle of the glide back (the camera is between two places then).
                yield return ParkCamera(rts);
                d.StepOverride = 0.1f;
                Assert.IsTrue(d.PlayIntro());
                float giveUp = Time.realtimeSinceStartup + GiveUp;
                while (d.Playing && !d.Returning && Time.realtimeSinceStartup < giveUp) yield return null;
                d.StepOverride = 0f;
                Assert.IsTrue(d.Playing && d.Returning, who + ": the glide back began");
                yield return null;
                d.Skip();
                yield return null;
                AssertAtHome(d, rts, cam, runner, who + ", skipped during the glide back");

                // The camera moved while the scene plays (a hero jump key, a minimap click): still home at the end.
                Assert.IsTrue(d.PlayIntro());
                for (int f = 0; f < 5; f++) yield return null;
                rts.LookAt(new Vector3(40f, 0f, 70f), 40f);
                d.Skip();
                yield return null;
                AssertAtHome(d, rts, cam, runner, who + ", camera moved under the scene");
            }
        }

        static readonly MapLayout[] Offered = { MapLayout.Badlands, MapLayout.Splitwater, MapLayout.LongwinterHollow, MapLayout.BitterFlats, MapLayout.AshfallCaldera };

        // The mouse was moved before the scene and rests while it plays: the view stays where the scene left it. It used
        // to run off to a corner, because a pointer that has not moved since the camera came back reports (0,0), an edge.
        [UnityTest, Timeout(240000)]
        public IEnumerator AfterASceneTheViewStaysWithAMouseAtRest([ValueSource(nameof(Offered))] MapLayout layout)
        {
            var input = InputSystem.settings;
            var background = input.backgroundBehavior; var editor = input.editorInputBehaviorInPlayMode;
            input.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            input.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            try
            {
                yield return MatchScene.Load(layout);
                yield return SimWait.SceneStarted();
                Parts(out var runner, out var d, out var rts, out var cam);
                rts.EdgePan = rts.EdgePanUnfocused = true;
                var mouse = Mouse.current ?? InputSystem.AddDevice<Mouse>();
                if (!mouse.enabled) InputSystem.EnableDevice(mouse);
                CineAlert alert = null;
                d.Moments.Raised += x => alert = x;
                yield return FellTower(runner, runner.HumanPlayer);
                for (int side = 0; side < 2; side++)
                {
                    runner.HumanPlayer = side;
                    foreach (bool skip in new[] { false, true })
                        foreach (var name in new[] { "intro", "alert" })
                        {
                            yield return ParkCamera(rts);
                            for (int i = 0; i < 3; i++)
                            {
                                InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(Screen.width * 0.5f + i, Screen.height * 0.5f) });
                                yield return null;
                            }
                            var before = PoseOf(cam);
                            Assert.IsTrue(name == "intro" ? d.PlayIntro() : d.PlayAlert(alert), name + " starts");
                            d.StepOverride = 0.25f;
                            for (int f = 0; f < (skip ? 5 : 400) && d.Playing; f++) yield return null;
                            if (skip) d.Skip();
                            d.StepOverride = 0f;
                            for (int f = 0; f < 30; f++) yield return null;
                            string what = layout + ", side " + side + ", " + name + (skip ? " skipped" : " played out");
                            if (!string.IsNullOrEmpty(Folder))
                                using (var cap = new Capture(Path.Combine(Folder, what))) { yield return null; yield return null; cap.Shot(0); }
                            if (name == "intro") AssertAtHome(d, rts, cam, runner, what);
                            else AssertGivenBack(d, rts, cam, before, runner, false, what);
                        }
                }
            }
            finally { input.backgroundBehavior = background; input.editorInputBehaviorInPlayMode = editor; }
        }

        // A save opened while a scene plays: the view is on the loaded match, at the save's own view or else at home.
        [UnityTest, Timeout(240000)]
        public IEnumerator AMatchLoadedDuringASceneIsSeenFromTheSavesViewOrFromHome()
        {
            foreach (bool withView in new[] { false, true })
            {
                yield return MatchScene.Load(MapLayout.OneLane);
                yield return SimWait.SceneStarted();
                Parts(out var runner, out var d, out var rts, out var cam);
                var other = new MatchSession(MapLayout.Badlands, 7, 5, 1, DefsLoader.Load());
                for (int i = 0; i < 5; i++) other.Step();
                var map = other.Match.State.Map;
                Assert.Greater(map.Width, runner.Match.State.Map.Width + 4, "the saved match has the wider map");
                var save = SaveFile.From(other);
                if (withView) save.Extras["camera"] = (map.Width - 2) + "," + (map.Height - 2) + ",30";
                SaveSlots.Write(SaveSlots.Quick, save);
                Assert.IsTrue(d.PlayMapEvent("", "Buffalo stampede", "", new Vector3(20f, 0f, 20f)));
                yield return null;
                runner.Load(SaveSlots.Quick);
                for (int f = 0; f < 60 && runner.IsLoading; f++) yield return null;
                Assert.AreEqual(MapLayout.Badlands, runner.Layout, "the save was loaded");
                yield return null;
                if (!withView) { AssertAtHome(d, rts, cam, runner, "loaded without a view"); continue; }
                Assert.IsFalse(d.Playing);
                Assert.Less(Vector3.Distance(rts.Focus, new Vector3(map.Width - 2, 0f, map.Height - 2)), 1e-3f, "loaded with a view in the far corner");
                Assert.AreEqual(30f, rts.Height, 1e-3f);
            }
        }

        // Space skips a scene; it must not also pick the next hero, whom a following view would then run to.
        [UnityTest, Timeout(240000)]
        public IEnumerator SkippingWithSpaceKeepsTheSelectedHero()
        {
            var input = InputSystem.settings;
            var background = input.backgroundBehavior; var editor = input.editorInputBehaviorInPlayMode;
            input.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            input.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            if (!keyboard.enabled) InputSystem.EnableDevice(keyboard);
            try
            {
                yield return Match();
                Parts(out var runner, out var d, out var rts, out var cam);
                var heroes = Object.FindAnyObjectByType<HeroPanel>();
                int slot = heroes.Slot;
                yield return ParkCamera(rts);
                var before = PoseOf(cam);
                Assert.IsTrue(d.PlayMapEvent("", "Buffalo stampede", "", new Vector3(63f, 0f, 63f)));
                d.StepOverride = 0.1f;
                while (d.SceneTime < 0.6f) yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); // let go here: a key left down spoils the next test
                yield return null; yield return null;
                Assert.IsTrue(d.LastSkipped, "Space skipped the scene");
                Assert.AreEqual(slot, heroes.Slot, "and did not change the hero");
                AssertGivenBack(d, rts, cam, before, runner, false, "skipped with Space");
            }
            finally { input.backgroundBehavior = background; input.editorInputBehaviorInPlayMode = editor; }
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TheIntroStartsByItselfOnANewMatch()
        {
            CineSettings.ForceAuto = true;
            MatchRunner.PinComps = new[] { TeamComps.Classic, TeamComps.Classic };
            yield return MatchScene.Load(MapLayout.Badlands);
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var d = runner.GetComponent<CineDirector>();
            Assert.IsNotNull(d);
            float began = Time.realtimeSinceStartup, giveUp = began + 20f;
            int frames = 0;
            while (!d.Playing && Time.realtimeSinceStartup < giveUp) { frames++; yield return null; }
            Assert.AreEqual("intro", d.PlayingId, "the intro plays on a new match (waited " + (Time.realtimeSinceStartup - began).ToString("0.0") + " s, " + frames + " frames; tick " + runner.Match.State.Tick + ", loading " + runner.IsLoading + ", pending load " + (MatchLaunch.PendingLoad != null) + ", tutorial " + MatchLaunch.Tutorial + ", auto " + CineSettings.Auto + ")");
            Assert.IsTrue(runner.Paused, "and holds the match meanwhile");
            Assert.AreEqual(Visibility.Hidden, Object.FindAnyObjectByType<HudController>().Root.resolvedStyle.visibility, "with the HUD out of the picture");
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            Assert.IsFalse(rts.enabled, "the player's camera keys rest");
            yield return null;
            d.Skip();
            yield return null;
            Assert.IsFalse(d.Playing);
            Assert.IsTrue(d.LastSkipped);
            Assert.IsFalse(runner.Paused, "the match runs after the intro");
            // The camera is at home: in front of the viewer's hall at the default height.
            AssertAtHome(d, rts, rts.GetComponent<Camera>(), runner, "the intro that started by itself, skipped");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator EveryCameraSceneCanBeSkippedAndGivesTheCameraBack()
        {
            yield return Match();
            Parts(out var runner, out var d, out var rts, out var cam);
            var s = runner.Match.State;
            Assert.IsTrue(d.NearestPair(s, out int a, out int b, out _));
            CineAlert alert = null;
            d.Moments.Raised += x => alert = x;
            yield return FellTower(runner, runner.HumanPlayer);
            Assert.IsNotNull(alert, "the moment was recorded");
            string[] names = { "intro", "duel", "alert", "leader", "territory" };
            foreach (var name in names)
            {
                yield return ParkCamera(rts);
                var before = PoseOf(cam);
                bool started = name == "intro" ? d.PlayIntro() : name == "duel" ? d.PlayDuel(a, b) : name == "alert" ? d.PlayAlert(alert)
                    : name == "leader" ? CineCampaign.LeaderCard("kin", "war") : CineCampaign.TerritoryTaken("t07", "saints");
                Assert.IsTrue(started, name + " starts");
                for (int f = 0; f < 20; f++) yield return null;
                Assert.IsTrue(d.Playing, name + " is still playing after 20 frames");
                d.Skip();
                yield return null;
                Assert.IsTrue(d.LastSkipped, name + " was skipped");
                // The opening scene lands on the viewer's town; every other scene gives back the pose it took.
                if (name == "intro") AssertAtHome(d, rts, cam, runner, name + " skipped");
                else AssertGivenBack(d, rts, cam, before, runner, false, name + " skipped");
            }
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TheStandOffEndsWithTheShotAndChangesNothingInTheMatch()
        {
            yield return Match();
            Parts(out var runner, out var d, out var rts, out var cam);
            var s = runner.Match.State;
            Assert.IsTrue(d.NearestPair(s, out int a, out int b, out _), "there is a pair to duel");
            Assert.AreEqual(runner.HumanPlayer, s.Heroes[a].Owner, "hero A is yours");
            Assert.AreNotEqual(runner.HumanPlayer, s.Heroes[b].Owner, "hero B is theirs");
            yield return ParkCamera(rts);
            var before = PoseOf(cam);
            int steady = 0, clean = 0;
            bool sawSlow = false, sawHold = false, sawFall = false;
            ulong sum = runner.Match.Checksum();
            d.StepOverride = 0.05f;
            Assert.IsTrue(d.PlayDuel(a, b));
            int shot = d.ShotNow, frames = 0;
            float giveUp = Time.realtimeSinceStartup + GiveUp;
            while (d.Playing && Time.realtimeSinceStartup < giveUp)
            {
                yield return null;
                if (!d.Playing) break;
                if (Time.timeScale < 0.5f) sawSlow = true;
                if (d.Replay.Playing && d.Replay.FrameNow > d.Replay.MomentFrame) sawFall = true;
                if (runner.Paused && !d.Returning) { sawHold = true; Assert.AreEqual(sum, runner.Match.Checksum(), "the stand-off is only a picture: nothing in the match changes"); }
                if (d.ShotNow == shot && ++frames > 3) { steady++; if (d.AllocatedLastFrame == 0) clean++; }
                else if (d.ShotNow != shot) { shot = d.ShotNow; frames = 0; }
            }
            d.StepOverride = 0f;
            Assert.IsFalse(d.Playing);
            Assert.AreEqual("duel", d.LastFinished);
            Assert.IsTrue(sawSlow, "the duel slows time");
            Assert.IsTrue(sawHold, "and holds the match, as a replay does");
            Assert.IsTrue(sawFall, "it goes on past the shot");
            Assert.IsTrue(HeroSystem.HeroUnit(s, s.Heroes[a]) != null && HeroSystem.HeroUnit(s, s.Heroes[b]) != null, "both heroes live on in the match");
            StringAssert.Contains("both still stand", CineData.File.text.duelEnd, "and the last words say so");
            Assert.IsFalse(runner.GetComponent<UnitViews>().Hidden, "the live figures show again");
            Assert.Greater(steady, 0, "steady frames were measured");
            Assert.GreaterOrEqual(clean * 10, steady * 9, "the director allocates nothing in a steady frame");
            AssertGivenBack(d, rts, cam, before, runner, false, "duel");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator HighNoonOffersTheStandOffAndPlaysItOnlyWhenClicked()
        {
            yield return Match(0);
            Parts(out var runner, out var d, out var rts, out var cam);
            var chips = CineAlertChips.Current;
            var lane = runner.Match.Defs.lane;
            // Playtest 4: an idle town now falls before High noon (the rival's heroes no longer stick on buildings),
            // so its hall is made too tough to fall (a direct write) and the match is still on at noon.
            var st = runner.Match.State;
            foreach (var bld in st.Buildings)
                if (bld.Id == st.Occupancy.BuildingAt(st.Map.TownHalls[runner.HumanPlayer])) bld.Hp = 100000000;
            runner.DebugFastForward(lane.highNoonStartTicks - 3 - runner.Match.State.Tick);
            Assert.AreEqual(Winner.None, runner.Match.State.Winner, "the match is still on at High noon");
            CineData.File.settings.cardGapSeconds = 0f; // else it waits up to two minutes for the last kill's card
            yield return null;
            // Even with scenes allowed to start by themselves, High noon cuts to nothing: it offers a card.
            CineSettings.ForceAuto = true;
            float giveUp = Time.realtimeSinceStartup + 10f;
            while (!chips.NewestText.Contains("HIGH NOON") && Time.realtimeSinceStartup < giveUp)
            {
                Assert.IsFalse(d.Playing, "no scene starts by itself at High noon");
                Assert.IsFalse(runner.Paused, "and the match is not held");
                yield return null;
            }
            StringAssert.Contains("HIGH NOON", chips.NewestText, "High noon brings a Watch card");
            // And it is declared: the banner is up (or was, in a slow run), over a match that runs on.
            yield return null; // the card is raised on the tick; the HUD draws its parts later in the frame
            yield return null;
            var banner = CineNoonBanner.Current;
            Assert.IsNotNull(banner, "the HUD has the High noon banner");
            Assert.AreEqual(1, banner.Declared, "High noon is declared once");
            Assert.AreEqual("HIGH NOON", banner.Title);
            var poster = Object.FindAnyObjectByType<HudController>().Root.Q<Label>("poster-title");
            Assert.IsFalse(poster != null && poster.text.Contains("NOON"), "the small poster leaves High noon to the banner");
            Assert.GreaterOrEqual(LaneSystem.HighNoonSteps(runner.Match.State, runner.Match.Defs), 1);
            int tick = runner.Match.State.Tick;
            yield return SimWait.Ticks(runner, 5);
            Assert.Greater(runner.Match.State.Tick, tick, "the match goes on under the card");
            Assert.IsFalse(d.Playing);
            // Clicked: the stand-off (the staged duel) plays, when there is a pair to stand off.
            bool pair = d.NearestPair(runner.Match.State, out _, out _, out _);
            Assert.IsTrue(chips.ClickNewest(), "the card can be clicked");
            Assert.IsTrue(d.Playing, "clicking plays a scene");
            Assert.AreEqual(pair ? "duel" : "alert", d.PlayingId);
            d.Skip();
            yield return null;
            Assert.IsFalse(d.Playing);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator AHeroKillOffersACardAndASharedMatchIsNeverHeld()
        {
            yield return Match();
            Parts(out var runner, out var d, out var rts, out var cam);
            var chips = CineAlertChips.Current;
            var s = runner.Match.State;
            // Offer replays off: a hero falls (a direct write) and no card comes.
            CineSettings.SetOfferReplays(false);
            int me = CineCardsTest.Side(s, runner.HumanPlayer)[0];
            var them = CineCardsTest.Side(s, 1 - runner.HumanPlayer);
            CineCardsTest.Kill(s, me, them[0]);
            yield return SimWait.Ticks(runner, 4);
            Assert.AreEqual(0, chips.Showing, "Offer replays off: no card");
            Assert.IsFalse(d.Playing);
            // On: the same hero's third kill in a row is offered.
            CineSettings.SetOfferReplays(true);
            CineCardsTest.Kill(s, me, them[1]);
            CineCardsTest.Kill(s, me, them[2]);
            yield return SimWait.Ticks(runner, 4);
            Assert.GreaterOrEqual(chips.Showing, 1, "a card for the kill");
            StringAssert.Contains("3 KILLS IN A ROW", chips.NewestText);
            Assert.IsFalse(d.Playing, "nothing plays by itself");
            Assert.IsFalse(runner.Paused, "and the match is not held");
            // A match shared with another machine: the clicked scene plays over the live match and holds nothing.
            CineDirector.SharedMatch = () => true;
            Assert.IsTrue(chips.ClickNewest());
            Assert.IsTrue(d.Playing);
            int tick = runner.Match.State.Tick;
            d.StepOverride = 0.05f;
            float giveUp = Time.realtimeSinceStartup + GiveUp;
            while (d.Playing && Time.realtimeSinceStartup < giveUp)
            {
                Assert.IsFalse(runner.Paused, "a shared match is never held by a scene");
                Assert.AreEqual(1f, Time.timeScale, 1e-4f, "nor slowed");
                yield return null;
            }
            d.StepOverride = 0f;
            Assert.IsFalse(d.Playing);
            Assert.Greater(runner.Match.State.Tick, tick, "the match went on under the scene");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator AReplayShowsAKillAgainWithStandInsAndLeavesTheMatchAsItWas()
        {
            yield return Match();
            Parts(out var runner, out var d, out var rts, out var cam);
            var chips = CineAlertChips.Current;
            var units = runner.GetComponent<UnitViews>();
            var replay = d.Replay;
            Assert.IsNotNull(replay, "the director records replays");
            // A few seconds of the match go into the ring.
            yield return SimWait.Ticks(runner, 40);
            Assert.GreaterOrEqual(replay.Recorded, 40, "every tick is recorded");
            Assert.LessOrEqual(replay.Recorded, CineReplay.RingTicks, "into a ring of the last 8 seconds");
            Assert.AreEqual(8f, CineReplay.RingTicks * MatchRunner.TickSeconds, 1e-4f);
            // An enemy hero falls (a direct write): a card comes, the match goes on.
            var s = runner.Match.State;
            CineCardsTest.Kill(s, CineCardsTest.Side(s, runner.HumanPlayer)[0], CineCardsTest.Side(s, 1 - runner.HumanPlayer)[0]);
            yield return SimWait.Ticks(runner, 6);
            Assert.GreaterOrEqual(chips.Showing, 1, "a card for the kill");
            Assert.IsFalse(d.Playing);
            yield return ParkCamera(rts);
            var before = PoseOf(cam);
            int tick = runner.Match.State.Tick;
            ulong sum = runner.Match.Checksum();
            // Clicked: the replay plays, the match held, the live figures out of sight, stand-ins in their place.
            d.StepOverride = 0.05f;
            Assert.IsTrue(chips.ClickNewest());
            Assert.AreEqual("replay", d.PlayingId, "the kill is played again from its clip");
            Assert.IsTrue(replay.Playing);
            Assert.Greater(replay.FramesPlaying, 40, "the clip holds the seconds before the kill");
            bool sawSlow = false, sawStandIns = false, sawFall = false;
            int steady = 0, clean = 0, frames = 0, shot = d.ShotNow, held = 0;
            long worst = 0;
            int pool = replay.PoolSize;
            float giveUp = Time.realtimeSinceStartup + GiveUp;
            while (d.Playing && Time.realtimeSinceStartup < giveUp)
            {
                yield return null;
                if (!d.Playing) break;
                if (!d.Returning)
                {
                    Assert.IsTrue(units.Hidden, "the live figures are out of sight while the replay plays");
                    // Until the glide back the match is held, and nothing of it has changed: the same tick, the same checksum.
                    Assert.IsTrue(runner.Paused, "a single player match is held meanwhile");
                    Assert.AreEqual(tick, runner.Match.State.Tick, "the match waits on its tick");
                    if (held++ % 10 == 0) Assert.AreEqual(sum, runner.Match.Checksum(), "the replay changes nothing in the match");
                }
                Assert.AreEqual(pool, replay.PoolSize, "no figure is made while the replay plays");
                if (Time.timeScale < 0.5f) sawSlow = true;
                if (replay.GhostsShown > 0) sawStandIns = true;
                if (replay.FrameNow >= replay.MomentFrame) sawFall = true;
                if (d.ShotNow == shot && ++frames > 3) { steady++; worst = System.Math.Max(worst, d.AllocatedLastFrame); if (d.AllocatedLastFrame == 0) clean++; }
                else if (d.ShotNow != shot) { shot = d.ShotNow; frames = 0; }
            }
            d.StepOverride = 0f;
            Assert.IsFalse(d.Playing, "the replay ended in time");
            Assert.AreEqual("replay", d.LastFinished);
            Assert.IsTrue(sawStandIns, "stand-in figures played the clip");
            Assert.IsTrue(sawSlow, "the blow came in slow motion");
            Assert.IsTrue(sawFall, "the clip reached the moment itself");
            Assert.Greater(steady, 0, "steady frames were measured");
            Debug.Log("[cine-test] replay: " + steady + " steady frames, " + clean + " without allocation, worst " + worst + " bytes");
            Assert.GreaterOrEqual(clean * 10, steady * 9, "the replay allocates nothing in a steady frame (worst " + worst + " bytes)");
            // Afterwards everything is as it was: the camera, the live figures, and the match itself.
            AssertGivenBack(d, rts, cam, before, runner, false, "replay");
            Assert.IsFalse(units.Hidden, "the live figures show again");
            Assert.IsFalse(replay.Playing);
            Assert.AreEqual(0, replay.GhostsShown, "the stand-ins are back in their pool");
            Assert.Greater(held, 0, "the held frames were checked");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator AnAlertChipPlaysItsSceneWhenClickedAndExpiresWhenNot()
        {
            yield return Match();
            Parts(out var runner, out var d, out var rts, out var cam);
            var chips = CineAlertChips.Current;
            Assert.IsNotNull(chips, "the HUD part is built");
            Assert.AreEqual(0, chips.Showing);
            // An enemy lane tower falls: the moment is seen and a chip comes up.
            yield return FellTower(runner, 1 - runner.HumanPlayer);
            Assert.AreEqual(1, chips.Showing, "one chip for the tower");
            StringAssert.Contains("TOWER", chips.NewestText);
            Assert.IsFalse(d.Playing, "the moment is offered, not played");
            Assert.IsFalse(runner.Paused, "and the match goes on");
            yield return ParkCamera(rts);
            var before = PoseOf(cam);
            // The replay of the last seconds at the tower when anybody was there to see again; else the staged scene.
            yield return PlayThrough(d, "replay", chips.ClickNewest, "alert");
            AssertGivenBack(d, rts, cam, before, runner, false, "alert");
            Assert.IsFalse(runner.GetComponent<UnitViews>().Hidden, "the live figures show again");
            Assert.AreEqual(0, chips.Showing, "the clicked chip is gone");

            // Unclicked, a chip goes by itself.
            yield return FellTower(runner, runner.HumanPlayer);
            Assert.AreEqual(1, chips.Showing, "a chip for the other tower");
            CineData.File.settings.alertSeconds = 1f;
            float giveUp = Time.realtimeSinceStartup + 4f;
            while (chips.Showing > 0 && Time.realtimeSinceStartup < giveUp) yield return null;
            Assert.AreEqual(0, chips.Showing, "it expired quietly");
            Assert.IsFalse(d.Playing, "and played nothing");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TheEndScreenComesWhenTheHallIsDownAndOffersTheShowdown()
        {
            yield return Match();
            Parts(out var runner, out var d, out var rts, out var cam);
            yield return ParkCamera(rts);
            CineSettings.ForceAuto = true;
            // The enemy hall falls (a direct write).
            var s = runner.Match.State;
            int hall = s.Occupancy.BuildingAt(s.Map.TownHalls[1 - runner.HumanPlayer]);
            Building h = null;
            foreach (var bld in s.Buildings) if (bld.Id == hall) h = bld;
            Assert.IsNotNull(h);
            h.Hp = 0;
            var hud = Object.FindAnyObjectByType<HudController>();
            float giveUp = Time.realtimeSinceStartup + 10f;
            VisualElement end = null;
            while (Time.realtimeSinceStartup < giveUp)
            {
                Assert.IsFalse(d.Playing, "no end scene starts by itself");
                end = hud.Root.Q("end-screen");
                if (s.Winner != Winner.None && end != null && !end.ClassListContains("hidden")) break;
                yield return null;
            }
            Assert.AreNotEqual(Winner.None, s.Winner, "the match is over");
            Assert.IsNotNull(end);
            Assert.IsFalse(end.ClassListContains("hidden"), "the end screen shows");
            var before = PoseOf(cam); // over the fallen hall
            var watch = end.Q<Button>("end-watch");
            Assert.IsNotNull(watch, "with a Watch the showdown button");
            CineSettings.ForceAuto = false;
            // Clicked: the ending plays over a hidden end screen, then the end screen is back. It is the showdown
            // replay when somebody was at the hall to be seen again, else the staged ending.
            string ending = d.HasShowdown ? "showdown" : "outro";
            System.Func<bool> click = () => d.PlayShowdown();
            if (!string.IsNullOrEmpty(Folder)) yield return PlayThrough(d, "showdown", click, "outro");
            else
            {
                Assert.IsTrue(click(), "the button plays the ending");
                if (d.PlayingId != "outro") Assert.AreEqual(ending, d.PlayingId);
                yield return null;
                Assert.AreEqual(Visibility.Hidden, hud.Root.resolvedStyle.visibility, "the end screen waits behind it");
                d.StepOverride = 0.1f;
                giveUp = Time.realtimeSinceStartup + GiveUp;
                while (d.Playing && Time.realtimeSinceStartup < giveUp) yield return null;
                d.StepOverride = 0f;
                Assert.IsFalse(d.LastSkipped);
            }
            Assert.IsTrue(d.LastFinished == "outro" || d.LastFinished == "showdown", "the ending played: " + d.LastFinished);
            AssertGivenBack(d, rts, cam, before, null, false, "the ending");
            yield return null;
            Assert.IsFalse(end.ClassListContains("hidden"), "then the end screen shows again");
            Assert.IsTrue(runner.Paused, "over a held match");
        }

        /// <summary>Pictures of every scene the core game shows, from one match at minute eight; only with AOV_CINE_SHOTS.</summary>
        [UnityTest, Timeout(480000)]
        public IEnumerator EverySceneOfTheCoreGameInPictures()
        {
            if (string.IsNullOrEmpty(Folder)) Assert.Ignore("set AOV_CINE_SHOTS to a folder");
            var last = typeof(SkirmishSetup).GetProperty("Last");
            last.SetValue(null, new SkirmishSetup { HouseRules = "stream" });
            yield return Match();
            last.SetValue(null, null);
            Parts(out var runner, out var d, out var rts, out var cam);
            runner.DebugBotPlaysHuman = true;
            for (int i = 0; i < 44; i++) { runner.DebugFastForward(100); yield return null; }
            for (int i = 0; i < 200; i++) yield return null; // what fell while time ran fast has sunk away
            var s = runner.Match.State;
            CineAlert alert = null;
            d.Moments.Raised += x => alert = x;
            runner.Paused = true;
            Assert.IsTrue(d.NearestPair(s, out int a, out int b, out _));
            yield return PlayThrough(d, "duel", () => d.PlayDuel(a, b));
            var line = CineData.File.MapEvent("train");
            yield return PlayThrough(d, "mapEvent", () => d.PlayMapEvent(line.kicker, line.title, line.line, new Vector3(64f, 0f, 64f)));
            runner.Paused = false;
            alert = null;
            foreach (int hero in CineCardsTest.Side(s, s.Heroes[b].Owner)) CineCardsTest.Kill(s, a, hero);
            for (int i = 0; i < 200 && alert == null; i++) yield return null;
            Assert.IsNotNull(alert, "a streak is news");
            yield return null; yield return null;
            using (var cap = new Capture(Path.Combine(Folder, "cine", "card"))) { yield return null; yield return null; cap.Shot(0); }
            yield return PlayThrough(d, "replay", () => d.PlayAlert(alert), "alert");
            // The same moment with nothing recorded: the staged scene.
            alert.Clip = -1; alert.ClipSerial = 0;
            yield return PlayThrough(d, "alert", () => d.PlayAlert(alert));
            // The attackers stand at the hall, on the trail's side, and fight there for three seconds (direct writes).
            var gate = WorldSpace.TileCenter(s.Map.TownHalls[1 - runner.HumanPlayer]) + new Vector3(-2f, 0f, -2f);
            int placed = 0;
            foreach (var u in s.Units)
                if (u.Owner == runner.HumanPlayer && placed < 14) { u.Pos = new Vec2i((int)((gate.x - placed % 4) * Geo.Tile), (int)((gate.z - placed / 4) * Geo.Tile)); placed++; }
            yield return SimWait.Ticks(runner, 30);
            int hall = s.Occupancy.BuildingAt(s.Map.TownHalls[1 - runner.HumanPlayer]);
            foreach (var bld in s.Buildings) if (bld.Id == hall) bld.Hp = 0;
            for (int i = 0; i < 300 && !d.HasShowdown; i++) yield return null;
            yield return PlayThrough(d, "showdown", d.PlayShowdown, "outro");
            yield return PlayThrough(d, "outro", d.PlayOutro);
            // Another map: its own name on the opening card (it said The Badlands everywhere).
            yield return MatchScene.Load(MapLayout.Splitwater);
            yield return SimWait.SceneStarted();
            Parts(out runner, out d, out rts, out cam);
            yield return PlayThrough(d, "intro", d.PlayIntro);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TheShowdownReplaysTheDecidingBlowWithABeatAndSlowMotion()
        {
            // The match is three seconds old: the viewer's heroes still stand by their own hall.
            yield return Match(0);
            Parts(out var runner, out var d, out var rts, out var cam);
            yield return SimWait.Ticks(runner, 30);
            var units = runner.GetComponent<UnitViews>();
            var s = runner.Match.State;
            var hallAt = WorldSpace.TileCenter(s.Map.TownHalls[runner.HumanPlayer]) + new Vector3(1f, 0f, 1f);
            int HallsUp()
            {
                int n = 0;
                foreach (var v in Object.FindObjectsByType<BuildingView>()) if (!v.Fallen && (v.transform.position - hallAt).magnitude < 1.5f) n++;
                return n;
            }
            Assert.IsFalse(d.HasShowdown, "nothing is kept before the end");
            // The viewer's own hall falls (a direct write): a defeat, with the viewer's heroes at the falling hall.
            int hall = s.Occupancy.BuildingAt(s.Map.TownHalls[runner.HumanPlayer]);
            foreach (var bld in s.Buildings) if (bld.Id == hall) bld.Hp = 0;
            var hud = Object.FindAnyObjectByType<HudController>();
            float giveUp = Time.realtimeSinceStartup + 10f;
            VisualElement end = null;
            while (Time.realtimeSinceStartup < giveUp)
            {
                Assert.IsFalse(d.Playing, "nothing plays by itself at the end");
                end = hud.Root.Q("end-screen");
                if (s.Winner != Winner.None && end != null && !end.ClassListContains("hidden")) break;
                yield return null;
            }
            Assert.AreNotEqual(Winner.None, s.Winner, "the match is over");
            Assert.IsTrue(d.HasShowdown, "the last seconds at the hall were kept");
            ulong sum = runner.Match.Checksum();
            yield return ParkCamera(rts);
            var before = PoseOf(cam);
            d.StepOverride = 0.05f;
            Assert.IsTrue(d.PlayShowdown(), "the button plays the showdown");
            Assert.AreEqual("showdown", d.PlayingId);
            bool sawBeat = false, sawSlow = false, sawBlow = false, sawStandIns = false;
            Assert.AreEqual(1, HallsUp(), "the fallen hall stands again for the scene");
            int heldFrame = -1, heldFor = 0;
            giveUp = Time.realtimeSinceStartup + GiveUp;
            while (d.Playing && Time.realtimeSinceStartup < giveUp)
            {
                yield return null;
                if (!d.Playing) break;
                if (!d.Returning) Assert.IsTrue(units.Hidden, "the live figures are out of sight");
                if (d.Replay.GhostsShown > 0) sawStandIns = true;
                // The beat of stillness: the clip stands on one frame for a while before the blow.
                if (d.Replay.FrameNow == heldFrame && d.Replay.FrameNow < d.Replay.MomentFrame) { if (++heldFor > 8) sawBeat = true; }
                else { heldFrame = d.Replay.FrameNow; heldFor = 0; }
                if (Time.timeScale < 0.5f && sawBeat) sawSlow = true;
                if (!d.Returning && d.Replay.FrameNow >= d.Replay.MomentFrame) { sawBlow = true; Assert.AreEqual(0, HallsUp(), "and falls with the blow"); }
            }
            d.StepOverride = 0f;
            Assert.IsFalse(d.Playing, "the showdown ended in time");
            Assert.AreEqual("showdown", d.LastFinished);
            Assert.IsTrue(sawStandIns, "stand-in figures played the end");
            Assert.IsTrue(sawBeat, "there is a beat of stillness");
            Assert.IsTrue(sawSlow, "then slow motion");
            Assert.IsTrue(sawBlow, "and the deciding blow");
            AssertGivenBack(d, rts, cam, before, null, false, "showdown");
            Assert.IsFalse(units.Hidden, "the live figures show again");
            Assert.AreEqual(sum, runner.Match.Checksum(), "the showdown changed nothing in the match");
            yield return null;
            Assert.IsFalse(end.ClassListContains("hidden"), "then the end screen shows again");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TheCampaignScenesPlayToTheirEndAndSayDone()
        {
            yield return Match(0);
            Parts(out var runner, out var d, out var rts, out var cam);
            yield return ParkCamera(rts);
            var before = PoseOf(cam);
            bool done = false;
            yield return PlayThrough(d, "leader", () => CineCampaign.LeaderCard("dominion", "war", 2, () => done = true));
            Assert.IsTrue(done, "the leader card says when it is done");
            AssertGivenBack(d, rts, cam, before, runner, false, "leader");
            done = false;
            yield return PlayThrough(d, "territory", () => CineCampaign.TerritoryTaken("t11", "kin", () => done = true));
            Assert.IsTrue(done, "so does the territory card");
            AssertGivenBack(d, rts, cam, before, runner, false, "territory");
            // Built-in lines when campaign-text.json has none.
            Assert.IsNotEmpty(CineText.FactionOf("nobody").Leader);
            Assert.IsNotEmpty(CineText.Quote("saints", "betray", 5));
            Assert.IsNotEmpty(CineText.TerritoryName("t24"));
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator ShortDropsTheLongShotsAndTheSettingsRowShowsTheChoice()
        {
            yield return Match(0);
            Parts(out var runner, out var d, out var rts, out var cam);
            var was = CineSettings.Current;
            try
            {
                CineSettings.Set(CineSettings.Mode.Full);
                Assert.IsTrue(d.PlayIntro());
                int full = d.PlanLength;
                d.Skip();
                CineSettings.Set(CineSettings.Mode.Short);
                Assert.IsTrue(d.PlayIntro());
                int shorter = d.PlanLength;
                d.Skip();
                Assert.Less(shorter, full, "Short drops the long shots");
                var rows = new VisualElement();
                SettingsPanel.Build(rows, () => { }, null);
                var toggle = rows.Q<Button>("settings-cine-toggle");
                Assert.IsNotNull(toggle, "the settings have a Cinematics row");
                Assert.AreEqual("Short", toggle.text);
                var offers = rows.Q<Button>("settings-cine-offers-toggle");
                Assert.IsNotNull(offers, "and an Offer replays row beside it");
                Assert.AreEqual("On", offers.text);
                CineSettings.Set(CineSettings.Mode.Off);
                CineSettings.ForceAuto = null;
                Assert.IsFalse(CineSettings.Auto, "Off: no scene starts by itself");
            }
            finally { CineSettings.Set(was); }
            yield return null;
        }

    }
}
