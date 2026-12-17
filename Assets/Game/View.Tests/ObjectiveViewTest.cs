using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Objectives lane: the objective readout. A Badlands match with Water Rights, fast-forwarded into the warning and
    // then into the round: the readout shows the name, the timer, the bars and a status line, sits on screen clear of
    // the score header and the team column, and puts a marker on the minimap for each well. A match without an
    // objective shows none of it. With AOV_TEXT_SHOTS=<folder> each moment is written there as a PNG (HUD over a flat
    // ground colour) at 1366 x 768 and 1920 x 1080.
    public class ObjectiveViewTest
    {
        static readonly Vector2Int[] Sizes = { new Vector2Int(1366, 768), new Vector2Int(1920, 1080) };

        PanelSettings settings;

        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [TearDown]
        public void PutBack()
        {
            ObjectiveChoice.Override = null;
            if (settings != null) { settings.targetTexture = null; settings.clearColor = false; }
            settings = null;
        }

        static bool Shown(VisualElement e) { return e != null && e.panel != null && HudOverlapTest.Shown(e); }

        static bool Overlaps(Rect a, Rect b) { return a.xMin < b.xMax - 1f && b.xMin < a.xMax - 1f && a.yMin < b.yMax - 1f && b.yMin < a.yMax - 1f; }

        IEnumerator AtSize(HudController hud, Vector2Int size, string shot, System.Action<VisualElement, Rect, string> check)
        {
            settings = hud.GetComponent<UIDocument>().panelSettings;
            var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt;
            settings.clearColor = true;
            settings.colorClearValue = new Color(0.42f, 0.33f, 0.22f, 1f);
            for (int f = 0; f < 5; f++) yield return null;
            check(hud.Root, hud.Root.panel.visualTree.layout, " at " + size.x + "x" + size.y);
            var folder = System.Environment.GetEnvironmentVariable("AOV_TEXT_SHOTS");
            if (!string.IsNullOrEmpty(folder))
            {
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                t.Apply();
                RenderTexture.active = prev;
                System.IO.Directory.CreateDirectory(folder);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, shot + "-" + size.x + "x" + size.y + ".png"), t.EncodeToPNG());
                Object.Destroy(t);
            }
            settings.targetTexture = null;
            settings.clearColor = false;
            yield return null;
            rt.Release(); Object.Destroy(rt);
        }

        void CheckReadout(VisualElement root, Rect screen, string at)
        {
            var panel = root.Q("objective-readout");
            Assert.IsTrue(Shown(panel), "the readout is shown" + at);
            var r = panel.worldBound;
            Assert.IsTrue(r.xMin >= 0f && r.yMin >= 0f && r.xMax <= screen.width && r.yMax <= screen.height, "the readout is on screen" + at + ": " + r);
            foreach (var other in new[] { "score-header", "team-column", "army-column", "minimap" })
            {
                var e = root.Q(other);
                if (Shown(e)) Assert.IsFalse(Overlaps(r, e.worldBound), "the readout clears " + other + at + ": " + r + " / " + e.worldBound);
            }
            var title = panel.Q<Label>(className: "objective-readout__title");
            Assert.IsTrue(title.text.StartsWith("Water Rights"), "it names the objective: " + title.text);
            Assert.IsFalse(string.IsNullOrEmpty(panel.Q<Label>(className: "objective-readout__timer").text), "a timer" + at);
            Assert.IsFalse(string.IsNullOrEmpty(panel.Q<Label>(className: "objective-readout__status").text), "a status line" + at);
        }

        [UnityTest]
        public IEnumerator TheReadoutShowsTheWarningThenTheRoundWithMarkersOnTheMap()
        {
            ObjectiveChoice.Override = "water_rights";
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var s = runner.Match.State;
            Assert.IsTrue(s.Objective.On, "the match names Water Rights");
            var defs = ObjectiveDefs.Shipped;
            Assert.IsNotNull(defs);

            runner.Paused = true;
            runner.DebugFastForward(defs.timing.firstStartTicks - defs.timing.warningTicks + 60 - s.Tick);
            yield return null; yield return null;
            Assert.AreEqual(ObjectivePhase.Warning, s.Objective.Phase);
            StringAssert.Contains("Water Rights", ObjectiveHud.LastBanner, "the round was announced");
            foreach (var size in Sizes) yield return AtSize(hud, size, "objective-warning", CheckReadout);

            runner.DebugFastForward(defs.timing.firstStartTicks + 400 - s.Tick);
            yield return null; yield return null;
            Assert.AreEqual(ObjectivePhase.Active, s.Objective.Phase, "the round is on");
            foreach (var size in Sizes) yield return AtSize(hud, size, "objective-round", (root, screen, at) =>
            {
                CheckReadout(root, screen, at);
                var map = hud.Minimap.Map;
                for (int i = 0; i < 2; i++)
                {
                    var mark = root.Q("objective-mark-" + i);
                    Assert.IsTrue(Shown(mark), "well " + i + " has a marker" + at);
                    Assert.IsTrue(map.worldBound.Contains(mark.worldBound.center), "the marker sits on the minimap" + at);
                }
            });
            yield return TextPixels.AssertDrawsOnScreen("with the objective readout");
            runner.Paused = false;
        }

        [UnityTest]
        public IEnumerator AMatchWithoutAnObjectiveShowsNoReadout()
        {
            ObjectiveChoice.Override = ObjectiveChoice.Off;
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var hud = Object.FindAnyObjectByType<HudController>();
            yield return null;
            Assert.IsFalse(Shown(hud.Root.Q("objective-readout")), "no readout");
            Assert.IsFalse(Shown(hud.Root.Q("objective-mark-0")), "no marker");
        }
    }
}
