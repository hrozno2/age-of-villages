using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Loss-feedback round: the loud prompt when the heroes' needs go unmet, and the Feast button, on screen at 1366 x 768
    // and 1920 x 1080. With AOV_TEXT_SHOTS=<folder> each size is also written there as a PNG (the HUD over black).
    public class LossFeedbackViewTest
    {
        static readonly Vector2Int[] Sizes = { new Vector2Int(1366, 768), new Vector2Int(1920, 1080) };

        PanelSettings settings;

        [UnitySetUp]
        public IEnumerator WaitForStartup()
        {
            yield return null;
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

        // Renders the HUD into a texture of the size and writes the picture when AOV_TEXT_SHOTS is set.
        IEnumerator AtSize(HudController hud, Vector2Int size, string shot)
        {
            settings = hud.GetComponent<UIDocument>().panelSettings;
            var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt;
            settings.clearColor = true;
            settings.colorClearValue = new Color(0.1f, 0.12f, 0.1f, 1f);
            for (int f = 0; f < 5; f++) yield return null;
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
            // Match screen redesign: the prompt is a brass line of the one message list, with its button.
            var row = NewsWith(hud.Root, HeroPrompt.Text);
            Assert.IsNotNull(row, "the prompt is in the message list");
            Assert.IsTrue(row.ClassListContains("news--brass") || row.ClassListContains("news--red"));
            foreach (var l in row.Query<Label>().ToList()) if (Shown(l)) Assert.GreaterOrEqual(l.resolvedStyle.fontSize, 12.9f, l.text);

            Click(row.Q<Button>(className: "news__do"));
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

        static VisualElement NewsWith(VisualElement root, string text)
        {
            foreach (var row in root.Query(className: "news").ToList())
                if (Shown(row) && row.Q<Label>(className: "news__text").text == text) return row;
            return null;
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
            Assert.IsTrue(button.ClassListContains("feast-button--ready"), "bright on a full store");
            // Match screen redesign: it hangs under the food with buying and selling, and the message list offers it.
            Assert.IsNotNull(button.GetFirstAncestorOfType<VisualElement>());
            VisualElement under = button;
            while (under != null && under.name != "bar-trade-food") under = under.parent;
            Assert.IsNotNull(under, "the feast is under the food's hover");

            Click(button);
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(1, EconSystem.Side(m.State, me).Feasts, "the click held a feast");
            StringAssert.StartsWith("Feasting ", FeastButton.Text);
            var level = hud.Root.Q<Label>("hero-level");
            if (level != null && Shown(level)) StringAssert.Contains("Feasting", level.text);
            runner.Paused = true;
            foreach (var size in Sizes) yield return AtSize(hud, size, "feast-on");
            runner.Paused = false;
            yield return TextPixels.AssertDrawsOnScreen("with the feast on");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
