using System.Collections;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // UI declutter round: the default HUD starts with the Advanced stats board closed and the moved numbers off the
    // screen; the button and I open and close it, Esc and its x close it (Esc without opening the pause menu); open,
    // it fits every size without covering the build bar, the warning line, the selection, the team column, the army
    // column or the minimap, and at 1366 x 768 it needs no scrolling. Its numbers are filled.
    public class AdvancedStatsTest
    {
        PanelSettings settings;
        RenderTexture into;
        InputSettings.BackgroundBehavior keptBackground;
        InputSettings.EditorInputBehaviorInPlayMode keptEditor;
        bool inputChanged;
        readonly List<string> problems = new List<string>();

        void Check(bool ok, string what) { if (!ok && problems.Count < 200) problems.Add(what); }

        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [TearDown]
        public void PutThePanelBack()
        {
            if (AdvancedStats.Current != null) AdvancedStats.Current.SetOpen(false);
            if (settings != null) settings.targetTexture = null;
            if (into != null) { into.Release(); Object.Destroy(into); }
            settings = null; into = null;
            if (inputChanged)
            {
                InputSystem.settings.backgroundBehavior = keptBackground;
                InputSystem.settings.editorInputBehaviorInPlayMode = keptEditor;
                inputChanged = false;
            }
        }

        IEnumerator Press(Key key)
        {
            if (!inputChanged)
            {
                // A batch-mode run has no focused game view; let the keyboard through anyway.
                var s = InputSystem.settings;
                keptBackground = s.backgroundBehavior; keptEditor = s.editorInputBehaviorInPlayMode;
                s.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                s.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                inputChanged = true;
            }
            var keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            if (!keyboard.enabled) InputSystem.EnableDevice(keyboard);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null; yield return null;
        }

        [UnityTest]
        public IEnumerator TheBoardStartsClosedOpensByButtonAndKeyAndFits()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var end = Object.FindAnyObjectByType<EndScreen>();
            settings = hud.GetComponent<UIDocument>().panelSettings;
            var root = hud.Root;
            runner.DebugFastForward(900);
            yield return SimWait.Ticks(runner, 2);
            HudOverlapTest.LateMatch(runner);
            AdvancedStats.Current.SetOpen(false); // the session's memory from an earlier test
            into = new RenderTexture(1366, 768, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = into;
            for (int f = 0; f < 3; f++) yield return null;

            // The default HUD: the board closed, its button shown, the moved numbers off the screen.
            var board = root.Q(AdvancedStats.BoardName);
            Assert.IsNotNull(board);
            Assert.IsFalse(HudOverlapTest.Shown(board), "the board starts closed");
            Assert.IsFalse(root.Q("hud").ClassListContains("hud--stats"));
            Assert.IsTrue(HudOverlapTest.Shown(root.Q<Button>(AdvancedStats.OpenButton)), "its button shows under the score");
            foreach (var moved in new[] { "food-rate", "wood-rate", "gold-rate", "free-value", "feeds-value", "enlisted-value", "comp-readout", "chat-strip", "compare-row", "hero-stats", "hero-intent" })
            {
                Assert.IsNotNull(root.Q(moved), moved + " is still in the HUD");
                Check(!HudOverlapTest.Shown(root.Q(moved)), moved + " is off the default HUD");
            }
            foreach (var into0 in new[] { "food-rate", "free-value", "enlisted-value", "comp-readout", "chat-strip" })
                Check(IsIn(root.Q(into0), board), into0 + " is on the board");

            // The button opens and closes it.
            InfoCardControlsTest.Submit(root.Q<Button>(AdvancedStats.OpenButton));
            for (int f = 0; f < 3; f++) yield return null;
            Assert.IsTrue(HudOverlapTest.Shown(board), "the button opens the board");
            Assert.IsTrue(AdvancedStats.IsOpen);
            Assert.IsTrue(HudOverlapTest.Shown(root.Q("food-rate")), "the rates show on the board");
            StringAssert.Contains(" v ", root.Q<Label>("stats-tally-0").text, "the board compares levels");
            StringAssert.Contains("damage", root.Q<Label>("stats-hero-stats-0").text, "each hero's numbers");
            Assert.IsNotEmpty(root.Q<Label>("stats-hall").text);
            InfoCardControlsTest.Submit(root.Q<Button>(AdvancedStats.OpenButton));
            for (int f = 0; f < 3; f++) yield return null;
            Assert.IsFalse(HudOverlapTest.Shown(board), "the button closes it again");

            // I opens and closes it; Esc and the x close it, and Esc leaves the pause menu shut.
            yield return Press(Key.I);
            Assert.IsTrue(AdvancedStats.IsOpen, "I opens the board");
            yield return Press(Key.I);
            Assert.IsFalse(AdvancedStats.IsOpen, "I closes the board");
            yield return Press(Key.I);
            Assert.IsTrue(AdvancedStats.IsOpen);
            yield return Press(Key.Escape);
            Assert.IsFalse(AdvancedStats.IsOpen, "Esc closes the board");
            if (end != null) Assert.IsFalse(end.MenuOpen, "that Esc does not open the pause menu");
            AdvancedStats.Current.SetOpen(true);
            yield return null;
            InfoCardControlsTest.Submit(root.Q<Button>(AdvancedStats.CloseButton));
            yield return null;
            Assert.IsFalse(AdvancedStats.IsOpen, "the x closes the board");

            // Open, it fits every size and keeps off the panels a player acts with.
            settings.targetTexture = null;
            into.Release(); Object.Destroy(into); into = null;
            AdvancedStats.Current.SetOpen(true);
            foreach (var size in HudOverlapTest.Sizes)
            {
                into = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                settings.targetTexture = into;
                for (int f = 0; f < 3; f++) yield return null;
                string at = " at " + size.x + "x" + size.y;
                var screen = root.panel.visualTree.layout;
                var r = board.worldBound;
                Check(HudOverlapTest.Shown(board), "the board shows" + at);
                Check(r.xMin >= 0 && r.yMin >= 0 && r.xMax <= screen.width && r.yMax <= screen.height, "the board " + r + " is on the screen" + at);
                foreach (var other in new[] { "build-dock", "resource-warning", "selection-slot", "team-column", "army-column", "minimap", "score-header", "stats-toggle", "event-feed" })
                {
                    var e = root.Q(other);
                    if (e == null || !HudOverlapTest.Shown(e)) continue;
                    Check(!Shrink(r).Overlaps(Shrink(e.worldBound)), "the board " + r + " covers " + other + " " + e.worldBound + at);
                }
                var body = root.Q<ScrollView>("stats-body");
                if (size.x == 1366)
                    Check(body.contentContainer.layout.height <= body.contentViewport.layout.height + 0.5f,
                        "the board fits without scrolling" + at + " (" + body.contentContainer.layout.height + " in " + body.contentViewport.layout.height + ")");
                settings.targetTexture = null;
                yield return null;
                into.Release(); Object.Destroy(into); into = null;
            }
            AdvancedStats.Current.SetOpen(false);
            Assert.IsEmpty(problems, string.Join("\n", problems));
            yield return TextPixels.AssertDrawsOnScreen("at the end of TheBoardStartsClosedOpensByButtonAndKeyAndFits");
            LogAssert.NoUnexpectedReceived();
        }

        static bool IsIn(VisualElement e, VisualElement outer)
        {
            for (var p = e; p != null; p = p.parent) if (p == outer) return true;
            return false;
        }

        static Rect Shrink(Rect r) { return new Rect(r.x + 0.5f, r.y + 0.5f, r.width - 1f, r.height - 1f); }
    }
}
