using System.Collections;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Loss-feedback round: the end screen's "How it went", the loud prompt when the heroes' needs go unmet, and the
    // Feast button. Each is checked at 1366 x 768 and 1920 x 1080: on screen, off the other regions, the end screen's
    // buttons still visible. With AOV_TEXT_SHOTS=<folder> each size is also written there as a PNG (the HUD over black).
    public class LossFeedbackViewTest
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
        public void PutThePanelBack()
        {
            if (settings != null) { settings.targetTexture = null; settings.clearColor = false; }
            settings = null;
        }

        static void Click(Button b)
        {
            Assert.IsNotNull(b, "the button is there");
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
        }

        static bool Shown(VisualElement e) { return e != null && e.panel != null && HudOverlapTest.Shown(e); }

        static bool Inside(Rect r, Rect screen) { return r.xMin >= -0.5f && r.yMin >= -0.5f && r.xMax <= screen.width + 0.5f && r.yMax <= screen.height + 0.5f; }

        static Rect Shrink(Rect r) { return new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f); }

        static bool Contains(VisualElement outer, VisualElement inner)
        {
            for (var p = inner; p != null; p = p.parent) if (p == outer) return true;
            return false;
        }

        // Renders the HUD into a texture of the size, runs check, and writes the picture when AOV_TEXT_SHOTS is set.
        IEnumerator AtSize(HudController hud, Vector2Int size, string shot, System.Action<VisualElement, Rect, string> check)
        {
            settings = hud.GetComponent<UIDocument>().panelSettings;
            var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt;
            settings.clearColor = true;
            settings.colorClearValue = new Color(0.1f, 0.12f, 0.1f, 1f);
            for (int f = 0; f < 5; f++) yield return null;
            string at = " at " + size.x + "x" + size.y;
            check(hud.Root, hud.Root.panel.visualTree.layout, at);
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

        // The playtest that asked for it: soldiers at 11:00 against 2:00, two items at minute 10 against nine, 17 deaths
        // against 8 (direct test writes on the stats).
        [UnityTest]
        public IEnumerator TheEndScreenSaysHowItWentAndKeepsItsButtonsAtBothSizes()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var screen = Object.FindAnyObjectByType<EndScreen>();
            runner.DebugFastForward(MatchStats.TenMinutes + 100);
            var s = runner.Match.State;
            int me = runner.HumanPlayer;
            var a = MatchStats.Of(s, me); var b = MatchStats.Of(s, 1 - me);
            a.FirstSoldiersTick = 6600; b.FirstSoldiersTick = 1200;
            a.FirstUnitBuildingTick = 6240; b.FirstUnitBuildingTick = 1260;
            a.ItemsAtTen = 2; b.ItemsAtTen = 9;
            a.HeroDeaths = 17; b.HeroDeaths = 8;
            a.IdleAskTicks = 1900; b.IdleAskTicks = 100;
            a.FullStoreTicks = 4000; b.FullStoreTicks = 0;
            runner.Enqueue(new Resign { Player = me });
            yield return SimWait.Ticks(runner, 2);
            for (int f = 0; f < 3; f++) yield return null;
            Assert.IsTrue(Shown(hud.Root.Q("end-screen")));
            var sum = screen.Summary;
            Assert.IsNotNull(sum);
            Assert.AreEqual(3, sum.Lines.Count, string.Join("\n", sum.Lines));
            StringAssert.StartsWith("Your waves had no soldiers until 11:00; theirs marched from 2:00. Build a Sheriff's Office early.", sum.Lines[0]);
            StringAssert.Contains("Your heroes had 2 items at 10:00; theirs had 9.", string.Join("\n", sum.Lines));
            Assert.AreEqual(8, sum.Rows.Count, "seven rows and the hero paths round's builds row");
            Assert.AreEqual("Builds picked · marks · full", sum.Rows[7].Name);
            Assert.AreEqual("11:00", sum.Rows[0].Mine); Assert.AreEqual("2:00", sum.Rows[0].Theirs); Assert.AreEqual(-1, sum.Rows[0].Better);
            Assert.AreEqual("17", sum.Rows[3].Mine);
            var problems = new List<string>();
            foreach (var size in Sizes)
                yield return AtSize(hud, size, "end-summary", (root, scr, at) =>
                {
                    foreach (var name in new[] { "end-play-again", "end-menu", "end-quit", "end-summary", "end-title", "end-summary-line-0", "end-summary-line-2" })
                    {
                        var e = root.Q(name);
                        if (!Shown(e)) { problems.Add(name + " is not shown" + at); continue; }
                        if (!Inside(e.worldBound, scr)) problems.Add(name + " " + e.worldBound + " leaves the screen" + at);
                    }
                    var buttons = root.Q("end-play-again");
                    var table = root.Q("end-summary");
                    if (buttons != null && table != null && Shrink(buttons.worldBound).Overlaps(Shrink(table.worldBound))) problems.Add("the summary covers Play again" + at);
                    foreach (var line in root.Query<Label>(className: "end-summary__line").ToList())
                        if (line.worldBound.height > 3 * 22f) problems.Add("a summary line wraps to more than three rows" + at + ": " + line.text);
                });
            Assert.IsEmpty(problems, string.Join("\n", problems));
            yield return TextPixels.AssertDrawsOnScreen("on the end screen with its summary");
            LogAssert.NoUnexpectedReceived();
        }

        // No soldiers marching two minutes in, nothing that trains them: the prompt names it, its button starts placing
        // the Sheriff's Office, it goes once one is built, and it stays on screen and off the other regions.
        [UnityTest]
        public IEnumerator TheNoSoldiersPromptShowsItsButtonPlacesAndAFixMakesItGo()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var m = runner.Match;
            runner.DebugFastForward(m.Defs.hud.promptNoSoldiersSeconds * 10 + 20);
            yield return SimWait.Ticks(runner, 3);
            Assert.Greater(MatchStats.Of(m.State, runner.HumanPlayer).EmptyWaves, 0, "a wave marched empty");
            Assert.AreEqual(PromptKind.NoSoldiers, HeroPrompt.Kind, "prompt: " + HeroPrompt.Text);
            Assert.AreEqual("Your waves have no soldiers. Build a Sheriff's Office.", HeroPrompt.Text);
            Assert.IsTrue(Shown(hud.Root.Q(HeroPrompt.RegionName)));

            var problems = new List<string>();
            runner.Paused = true;
            foreach (var size in Sizes)
                yield return AtSize(hud, size, "hero-prompt", (root, scr, at) =>
                {
                    var prompt = root.Q(HeroPrompt.RegionName);
                    var line = root.Q("hero-prompt-line");
                    if (!Shown(line)) { problems.Add("the prompt is not shown" + at); return; }
                    if (!Inside(line.worldBound, scr)) problems.Add("the prompt " + line.worldBound + " leaves the screen" + at);
                    var text = root.Q<Label>("hero-prompt-text");
                    if (text.worldBound.width < text.MeasureTextSize(text.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x - 1f)
                        problems.Add("the prompt's text is cut" + at);
                    foreach (var other in root.Query(className: "region").ToList())
                    {
                        if (!Shown(other) || other == prompt || Contains(other, prompt) || Contains(prompt, other)) continue;
                        if (Shrink(line.worldBound).Overlaps(other.worldBound)) problems.Add("the prompt " + line.worldBound + " overlaps " + other.name + " " + other.worldBound + at);
                    }
                });
            runner.Paused = false;
            Assert.IsEmpty(problems, string.Join("\n", problems));

            Click(hud.Root.Q<Button>("hero-prompt-fix"));
            yield return null;
            int sheriff = DefIndex.Building(m.Defs, "sheriff");
            Assert.IsTrue(placement.Active, "the button starts placing");
            Assert.AreEqual(sheriff, placement.Def);
            placement.Cancel();

            HudOverlapTest.Put(m, "sheriff"); // direct test write: the fix
            yield return SimWait.Ticks(runner, 2);
            Assert.AreNotEqual(PromptKind.NoSoldiers, HeroPrompt.Kind, "built: the no-soldiers prompt goes at once");

            // Dismissed, a prompt stays away for its wait.
            if (HeroPrompt.Kind != PromptKind.None)
            {
                var was = HeroPrompt.Kind;
                Click(hud.Root.Q<Button>("hero-prompt-close"));
                yield return SimWait.Ticks(runner, 2);
                Assert.AreNotEqual(was, HeroPrompt.Kind, "dismissed");
            }
            LogAssert.NoUnexpectedReceived();
        }

        // A full food store: the Feast button lights up among the strip's chips, a click holds the feast, the button
        // counts it down and the hero panel marks it; the hint line offers it too. Clear of the bar at both sizes.
        [UnityTest]
        public IEnumerator TheFeastButtonHoldsAFeastAndShowsIt()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var m = runner.Match;
            int me = runner.HumanPlayer;
            m.State.Players[me].Food = EconSystem.StorageCap(m.State, m.Defs, me) * 1000; // direct test write: a full store
            yield return SimWait.Ticks(runner, 6);
            StringAssert.StartsWith("Feast " + m.Defs.econ.helps.feastFood + "f", FeastButton.Text);
            var button = hud.Root.Q<Button>(FeastButton.ButtonName);
            Assert.IsTrue(Shown(button));
            Assert.IsTrue(button.ClassListContains("feast-button--ready"), "bright on a full store");

            var problems = new List<string>();
            runner.Paused = true;
            foreach (var size in Sizes)
                yield return AtSize(hud, size, "feast-ready", (root, scr, at) =>
                {
                    var b = root.Q(FeastButton.ButtonName);
                    var strip = root.Q("resource-strip");
                    if (!Shown(b)) { problems.Add("the Feast button is not shown" + at); return; }
                    var r = b.worldBound; var st = strip.worldBound;
                    if (r.xMin < st.xMin - 1 || r.xMax > st.xMax + 1 || r.yMin < st.yMin - 1 || r.yMax > st.yMax + 1) problems.Add("the Feast button " + r + " leaves the strip " + st + at);
                    var bar = root.Q("resource-bar");
                    if (Shrink(r).Overlaps(bar.worldBound)) problems.Add("the Feast button covers the resource numbers" + at);
                    var label = b.Q<Label>();
                    if (label.worldBound.width < label.MeasureTextSize(label.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x - 1f)
                        problems.Add("the Feast button's text is cut" + at);
                });
            runner.Paused = false;
            Assert.IsEmpty(problems, string.Join("\n", problems));

            Click(button);
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(1, EconSystem.Side(m.State, me).Feasts, "the click held a feast");
            StringAssert.StartsWith("Feasting ", FeastButton.Text);
            var level = hud.Root.Q<Label>("hero-level");
            if (level != null && Shown(level)) StringAssert.Contains("Feasting", level.text);
            runner.Paused = true;
            foreach (var size in Sizes) yield return AtSize(hud, size, "feast-on", (root, scr, at) => { });
            runner.Paused = false;
            yield return TextPixels.AssertDrawsOnScreen("with the feast on");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
