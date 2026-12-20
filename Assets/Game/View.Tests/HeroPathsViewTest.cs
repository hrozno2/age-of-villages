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
    // Hero paths round (Badlands): one pick panel for the posse opens when the heroes ask (staggered, one tab each), a
    // card click picks the build and moves to the next hero still asking, the panel closes when none is left, the posse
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
            var r = d.shopLoop.pick;
            runner.DebugFastForward(r.askTicks + 5);
            yield return SimWait.Ticks(runner, 2);
            int askedFirst = sp.AskedAt.Count(t => t >= 0);
            Assert.Less(askedFirst, sp.Path.Length, "the asks are staggered: not all five at 2:00");
            runner.DebugFastForward(r.askTicks + (sp.Path.Length - 1) * r.askStaggerTicks + 5 - m.State.Tick);
            yield return SimWait.Ticks(runner, 2);
            for (int f = 0; f < 3; f++) yield return null;
            var s = m.State;
            var picker = PathPicker.Current;
            Assert.IsNotNull(picker);
            // Match screen redesign: the ask is a message and a mark on the face; the pick opens when asked for.
            Assert.IsFalse(picker.IsOpen, "the pick waits to be asked for");
            Assert.IsFalse(hud.Root.Q("face-mark-0").ClassListContains("hidden"), "the asking hero's face is marked");
            int first = 0;
            for (int k = 1; k < sp.Path.Length; k++) if (sp.AskedAt[k] < sp.AskedAt[first]) first = k;
            picker.Open(first);
            for (int f = 0; f < 3; f++) yield return null;
            Assert.IsTrue(picker.IsOpen);
            int slot = picker.Slot;
            for (int k = 0; k < sp.Path.Length; k++) Assert.GreaterOrEqual(sp.AskedAt[k], 0, "hero " + k + " asked");
            int earliest = 0;
            for (int k = 1; k < sp.Path.Length; k++) if (sp.AskedAt[k] < sp.AskedAt[earliest]) earliest = k;
            Assert.AreEqual(sp.AskedAt[earliest], sp.AskedAt[slot], "the panel starts on the hero asking longest");
            for (int k = 0; k < sp.Path.Length; k++)
            {
                var hk = Teams.At(s, me, k);
                Assert.AreEqual(HudArt.ShortName(MatchEvents.HeroName(d, hk.Def)), hud.Root.Q<Label>("path-tab-name-" + k).text);
                StringAssert.StartsWith("Asks · ", hud.Root.Q<Label>("path-tab-state-" + k).text);
                Assert.IsTrue(hud.Root.Q("path-tab-" + k).ClassListContains("path-tab--asking"));
                Assert.AreEqual(k == slot, hud.Root.Q("path-tab-" + k).ClassListContains("selected"));
            }
            var h = Teams.At(s, me, slot);
            Assert.AreEqual(MatchEvents.HeroName(d, h.Def) + ": pick a build", hud.Root.Q<Label>("path-picker-title").text);
            for (int k = 0; k < 3; k++)
            {
                var p = BuildPaths.Get(d, h.Def, k);
                Assert.AreEqual(p.name, hud.Root.Q<Label>("path-card-name-" + k).text);
                Assert.AreEqual(p.signature.text, hud.Root.Q<Label>("path-card-text-" + k).text);
                StringAssert.StartsWith("Needs a " + d.buildings[Signatures.HomeDef(d, p)].name, hud.Root.Q<Label>("path-card-home-" + k).text);
            }
            Assert.AreEqual("Pick a build", hud.Root.Q<Label>("roster-path-text-" + slot).text);
            var problems = new List<string>();
            runner.Paused = true;
            foreach (var size in Sizes)
                yield return AtSize(hud, size, "path-pick", (root, scr, at) =>
                {
                    Clear(root, scr, at, root.Q(PathPicker.RegionName), "the pick", problems);
                    for (int k = 0; k < sp.Path.Length; k++) Clear(root, scr, at, root.Q("path-tab-" + k), "tab " + k, problems);
                    var poster = root.Q("poster");
                    if (Shown(poster) && Shrink(poster.worldBound).Overlaps(root.Q(PathPicker.RegionName).worldBound)) problems.Add("the pick covers the banner" + at);
                    var column = root.Q("team-column");
                    if (column != null && Shown(column)) Clear(root, scr, at, column, "the posse column", problems);
                });
            runner.Paused = false;
            Assert.IsEmpty(problems, string.Join("\n", problems));

            // A card picks the build and moves on to the next hero still asking; its tab and the row name the path.
            picker.Choose(1);
            yield return SimWait.Ticks(runner, 2);
            for (int f = 0; f < 2; f++) yield return null;
            Assert.AreEqual(1, sp.Path[slot]);
            Assert.AreEqual(1, sp.PickedBy[slot], "picked by the player");
            Assert.IsTrue(picker.IsOpen, "four heroes still ask: the panel stays");
            Assert.AreNotEqual(slot, picker.Slot, "it moved to the next hero");
            Assert.AreEqual(-1, sp.Path[picker.Slot], "the next one still asks");
            var path = BuildPaths.Get(d, h.Def, 1);
            Assert.AreEqual(path.name, hud.Root.Q<Label>("path-tab-state-" + slot).text);
            Assert.AreEqual(path.name, hud.Root.Q<Label>("roster-path-text-" + slot).text);
            runner.Paused = true;
            foreach (var size in Sizes)
                yield return AtSize(hud, size, "path-pick-next", (root, scr, at) =>
                {
                    Clear(root, scr, at, root.Q(PathPicker.RegionName), "the pick", problems);
                    for (int k = 0; k < sp.Path.Length; k++) Clear(root, scr, at, root.Q("path-tab-" + k), "tab " + k, problems);
                });
            runner.Paused = false;
            Assert.IsEmpty(problems, string.Join("\n", problems));
            // The rest pick in turn; the panel closes itself when none is left.
            for (int guard = 0; guard < 8 && picker.IsOpen; guard++)
            {
                picker.Choose(0);
                yield return SimWait.Ticks(runner, 2);
                for (int f = 0; f < 2; f++) yield return null;
            }
            Assert.IsFalse(picker.IsOpen, "all picked: the panel closed");
            for (int k = 0; k < sp.Path.Length; k++) Assert.GreaterOrEqual(sp.Path[k], 0, "hero " + k + " has a build");

            // Three items of the path: the first mark, a banner, the hero panel's signature line lit.
            runner.Paused = true;
            var items = BuildPaths.Items(s, d, h.Def, 1);
            foreach (var it in items.Take(3)) if (!h.Items.Contains(it)) { h.Items.Add(it); sp.Sold++; } // direct test write
            runner.Paused = false;
            yield return SimWait.Ticks(runner, 2);
            var panel = Object.FindAnyObjectByType<HeroPanel>();
            if (panel != null) panel.Select(slot);
            hud.State.SetHero(true); // the full card has the path row and the signature line
            for (int f = 0; f < 4; f++) yield return null;
            Assert.AreEqual(1, sp.Stage[slot], "first mark");
            Assert.AreEqual(MatchEvents.HeroName(d, h.Def) + ": " + path.signature.name, SupplyMoment.LastSignature);
            var announcer = hud.Root.Q("poster");
            var sig = hud.Root.Q<Label>("hero-signature");
            Assert.IsNotNull(sig);
            StringAssert.Contains(path.signature.text, sig.text);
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
