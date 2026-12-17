using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Hero paths round (Badlands): the three-card pick opens when a hero asks, a card click picks the build, the posse
    // row shows the path and its six pips, the hero panel has the signature line, and the first mark puts up a banner.
    // Checked at 1366 x 768 and 1920 x 1080: on screen, off the other regions, no text cut. With AOV_TEXT_SHOTS=<folder>
    // each size is also written there as a PNG (the HUD over black).
    public class HeroPathsViewTest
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

        static bool Shown(VisualElement e) { return e != null && e.panel != null && HudOverlapTest.Shown(e); }

        static bool Inside(Rect r, Rect screen) { return r.xMin >= -0.5f && r.yMin >= -0.5f && r.xMax <= screen.width + 0.5f && r.yMax <= screen.height + 0.5f; }

        static Rect Shrink(Rect r) { return new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f); }

        static bool Contains(VisualElement outer, VisualElement inner)
        {
            for (var p = inner; p != null; p = p.parent) if (p == outer) return true;
            return false;
        }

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

        // The element stays on screen, off every other shown region (its own excepted), and no label in it is cut.
        static void Clear(VisualElement root, Rect scr, string at, VisualElement e, string what, List<string> problems)
        {
            if (!Shown(e)) { problems.Add(what + " is not shown" + at); return; }
            if (!Inside(e.worldBound, scr)) problems.Add(what + " " + e.worldBound + " leaves the screen" + at);
            VisualElement region = e;
            while (region != null && !region.ClassListContains("region")) region = region.parent;
            foreach (var other in root.Query(className: "region").ToList())
            {
                if (!Shown(other) || other == region || Contains(other, e) || Contains(e, other) || (region != null && Contains(other, region))) continue;
                if (other.name == "announce" && !Shown(other.Q("poster"))) continue;
                if (Shrink(e.worldBound).Overlaps(other.worldBound)) problems.Add(what + " " + e.worldBound + " overlaps " + other.name + " " + other.worldBound + at);
            }
            foreach (var l in e.Query<Label>().ToList())
            {
                if (!Shown(l) || string.IsNullOrEmpty(l.text) || l.resolvedStyle.whiteSpace == WhiteSpace.Normal) continue;
                float need = l.MeasureTextSize(l.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                if (l.worldBound.width < need - 1f) problems.Add(what + ": \"" + l.text + "\" is cut (" + l.worldBound.width + " of " + need + ")" + at);
            }
        }

        [UnityTest]
        public IEnumerator ThePickOpensWhenAHeroAsksAndTheRowPipsPanelAndBannerShowThePath()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var m = runner.Match;
            var d = m.Defs;
            int me = runner.HumanPlayer;
            var sp = ShopSystem.Of(m.State, me);
            Assert.IsTrue(Signatures.Active(d));
            Assert.AreEqual(-1, sp.Path[0], "no build at the start");
            runner.DebugFastForward(d.shopLoop.pick.askTicks + 5);
            yield return SimWait.Ticks(runner, 2);
            for (int f = 0; f < 3; f++) yield return null;
            var s = m.State;
            var picker = PathPicker.Current;
            Assert.IsNotNull(picker);
            Assert.IsTrue(picker.IsOpen, "a hero asked: the pick opens");
            int slot = picker.Slot;
            var h = Teams.At(s, me, slot);
            Assert.AreEqual(MatchEvents.HeroName(d, h.Def) + ": pick a build", hud.Root.Q<Label>("path-picker-title").text);
            for (int k = 0; k < 3; k++)
            {
                var p = BuildPaths.Get(d, h.Def, k);
                Assert.AreEqual(p.name, hud.Root.Q<Label>("path-card-name-" + k).text);
                Assert.AreEqual(PathPicker.Keep(p.signature.text), hud.Root.Q<Label>("path-card-text-" + k).text);
                StringAssert.StartsWith("Needs a " + d.buildings[Signatures.HomeDef(d, p)].name, hud.Root.Q<Label>("path-card-home-" + k).text);
            }
            Assert.AreEqual("Pick a build", hud.Root.Q<Label>("roster-path-text-" + slot).text);
            var problems = new List<string>();
            runner.Paused = true;
            foreach (var size in Sizes)
                yield return AtSize(hud, size, "path-pick", (root, scr, at) =>
                {
                    Clear(root, scr, at, root.Q(PathPicker.RegionName), "the pick", problems);
                    var poster = root.Q("poster");
                    if (Shown(poster) && Shrink(poster.worldBound).Overlaps(root.Q(PathPicker.RegionName).worldBound)) problems.Add("the pick covers the banner" + at);
                    Clear(root, scr, at, root.Q("roster-path-" + slot), "the posse path row", problems);
                    var column = root.Q("team-column");
                    if (column != null && Shown(column)) Clear(root, scr, at, column, "the posse column", problems);
                });
            runner.Paused = false;
            Assert.IsEmpty(problems, string.Join("\n", problems));

            // A card picks the build; the panel closes and the row names the path.
            picker.Choose(1);
            yield return SimWait.Ticks(runner, 2);
            for (int f = 0; f < 2; f++) yield return null;
            Assert.AreEqual(1, sp.Path[slot]);
            Assert.AreEqual(1, sp.PickedBy[slot], "picked by the player");
            Assert.AreNotEqual(slot, picker.Slot, "the pick closed for that hero");
            var path = BuildPaths.Get(d, h.Def, 1);
            Assert.AreEqual(path.name, hud.Root.Q<Label>("roster-path-text-" + slot).text);

            // Three items of the path: the first mark, a banner, the hero panel's signature line lit.
            runner.Paused = true;
            var items = BuildPaths.Items(s, d, h.Def, 1);
            foreach (var it in items.Take(3)) if (!h.Items.Contains(it)) { h.Items.Add(it); sp.Sold++; } // direct test write
            runner.Paused = false;
            yield return SimWait.Ticks(runner, 2);
            var panel = Object.FindAnyObjectByType<HeroPanel>();
            if (panel != null) panel.Select(slot);
            for (int f = 0; f < 4; f++) yield return null;
            Assert.AreEqual(1, sp.Stage[slot], "first mark");
            Assert.AreEqual(MatchEvents.HeroName(d, h.Def) + ": " + path.signature.name, SupplyMoment.LastSignature);
            var announcer = hud.Root.Q("poster");
            var sig = hud.Root.Q<Label>("hero-signature");
            Assert.IsNotNull(sig);
            StringAssert.Contains(PathPicker.Keep(path.signature.text), sig.text);
            Assert.IsFalse(sig.ClassListContains("hero-ability__signature--off"), "earned: not greyed");
            for (int k = 0; k < 6; k++)
                Assert.AreEqual(k < 3, hud.Root.Q("roster-pip-" + slot + "-" + k).ClassListContains("roster-pip--owned"), "pip " + k);
            runner.Paused = true;
            foreach (var size in Sizes)
                yield return AtSize(hud, size, "path-mark", (root, scr, at) =>
                {
                    Clear(root, scr, at, root.Q("roster-path-" + slot), "the posse path row", problems);
                    if (Shown(sig)) Clear(root, scr, at, sig, "the signature line", problems);
                    else problems.Add("the signature line is not shown" + at);
                    if (Shown(announcer)) Clear(root, scr, at, announcer, "the banner", problems);
                });
            runner.Paused = false;
            Assert.IsEmpty(problems, string.Join("\n", problems));
            LogAssert.NoUnexpectedReceived();
        }
    }
}
