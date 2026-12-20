using System.Collections;
using System.Collections.Generic;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // HUD theme round: the screens the theme cares most about, at 1366 x 768, 1920 x 1080 and 3456 x 2234 (a Retina
    // laptop, taller than 16:9): the build-path pick, the Hero Shop by hero and by item, the pause menu and the end
    // screen. Each is checked on screen and off the docked regions it must not cover; the end card stays off the
    // resource strip and the by-hero shop list off the build dock. With AOV_TEXT_SHOTS=<folder> each is also written
    // there as a PNG, the world under the HUD.
    public class HudThemeShotsTest
    {
        static readonly Vector2Int[] Sizes = { new Vector2Int(1366, 768), new Vector2Int(1920, 1080), new Vector2Int(3456, 2234) };

        PanelSettings settings;
        readonly List<string> problems = new List<string>();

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

        static Rect Shrink(Rect r) { return new Rect(r.x + 1f, r.y + 1f, r.width - 2f, r.height - 2f); }

        void OnScreen(VisualElement root, VisualElement e, string what, string at)
        {
            if (!Shown(e)) { problems.Add(what + " is not shown" + at); return; }
            if (!Inside(e.worldBound, root.panel.visualTree.layout)) problems.Add(what + " " + e.worldBound + " leaves the screen" + at);
        }

        void Apart(VisualElement a, VisualElement b, string what, string at)
        {
            if (!Shown(a) || !Shown(b)) return;
            if (Shrink(a.worldBound).Overlaps(Shrink(b.worldBound))) problems.Add(what + ": " + a.worldBound + " overlaps " + b.worldBound + at);
        }

        // Each text label inside e that does not wrap is wide enough for its text.
        void NotCut(VisualElement e, string what, string at)
        {
            foreach (var l in e.Query<Label>().ToList())
            {
                if (!Shown(l) || string.IsNullOrEmpty(l.text) || l.resolvedStyle.whiteSpace == WhiteSpace.Normal) continue;
                float need = l.MeasureTextSize(l.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                if (l.worldBound.width < need - 1.5f) problems.Add(what + ": \"" + l.text + "\" is cut (" + l.worldBound.width + " of " + need + ")" + at);
            }
        }

        IEnumerator Shot(HudController hud, Vector2Int size, string name, System.Action<VisualElement, string> check)
        {
            settings = hud.GetComponent<UIDocument>().panelSettings;
            var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt;
            settings.clearColor = true;
            settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            for (int f = 0; f < 6; f++) yield return null;
            string at = " at " + size.x + "x" + size.y;
            check(hud.Root, at);
            var folder = System.Environment.GetEnvironmentVariable("AOV_TEXT_SHOTS");
            if (!string.IsNullOrEmpty(folder))
            {
                var png = Compose(Camera.main, rt);
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, name + "-" + size.x + "x" + size.y + ".png"), png);
            }
            settings.targetTexture = null;
            settings.clearColor = false;
            yield return null;
            rt.Release(); Object.Destroy(rt);
        }

        [UnityTest]
        public IEnumerator ThePickTheShopThePauseMenuAndTheEndScreenFitAtThreeSizes()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var end = Object.FindAnyObjectByType<EndScreen>();
            var m = runner.Match;
            var d = m.Defs;
            var s = m.State;
            var rts = Camera.main.GetComponent<RtsCamera>();
            if (rts != null) rts.LookAt(new Vector3(s.Map.Width * 0.5f, 0f, s.Map.Height * 0.5f), rts.Height);

            // Every hero asking for a build: the pick opens by itself.
            var r = d.shopLoop.pick;
            runner.DebugFastForward(r.askTicks + 4 * r.askStaggerTicks + 5);
            yield return SimWait.Ticks(runner, 2);
            for (int f = 0; f < 3; f++) yield return null;
            // Match screen redesign: the heroes ask in the message list and with a mark on their faces; nothing opens
            // over the middle of the screen by itself.
            Assert.IsFalse(PathPicker.Current.IsOpen, "the pick waits to be asked for");
            PathPicker.Current.Open(0);
            for (int f = 0; f < 3; f++) yield return null;
            Assert.IsTrue(PathPicker.Current.IsOpen, "the pick opens");
            foreach (var size in Sizes)
                yield return Shot(hud, size, "pick", (root, at) =>
                {
                    var pick = root.Q(PathPicker.RegionName);
                    OnScreen(root, pick, "the pick", at);
                    NotCut(pick, "the pick", at);
                    Apart(pick, root.Q("build-dock"), "the pick and the build dock", at);
                    Apart(pick, root.Q("score-header"), "the pick and the score header", at);
                });
            PathPicker.Current.Close();

            // The Hero Shop, by hero and by item.
            var shop = ShopSystem.BuildingOf(s, runner.HumanPlayer);
            Assert.IsNotNull(shop);
            placement.Select(shop.Id);
            for (int f = 0; f < 3; f++) yield return null;
            var byHero = hud.Root.Q<Button>("shop-view-hero");
            if (byHero != null) InfoCardControlsTest.Submit(byHero);
            foreach (var size in Sizes)
                yield return Shot(hud, size, "shop-hero", (root, at) =>
                {
                    var slot = root.Q("shop-slot");
                    OnScreen(root, slot, "the shop", at);
                    Apart(slot, root.Q("build-dock"), "the by-hero shop and the build dock", at);
                    Apart(slot, root.Q("army-column"), "the by-hero shop and the army column", at);
                });
            var byItem = hud.Root.Q<Button>("shop-view-item");
            if (byItem != null) InfoCardControlsTest.Submit(byItem);
            foreach (var size in Sizes)
                yield return Shot(hud, size, "shop-item", (root, at) =>
                {
                    var slot = root.Q("shop-slot");
                    OnScreen(root, slot, "the shop", at);
                    Apart(slot, root.Q("build-dock"), "the by-item shop and the build dock", at);
                });
            if (byHero != null) InfoCardControlsTest.Submit(byHero);
            placement.Select(0);

            // A hero selected: the hero panel and the posse.
            foreach (var size in Sizes) yield return Shot(hud, size, "hero", (root, at) => OnScreen(root, root.Q("team-column"), "the posse", at));

            // The pause menu.
            end.OpenMenu();
            foreach (var size in Sizes)
                yield return Shot(hud, size, "pause", (root, at) =>
                {
                    var card = root.Q(className: "pause-card");
                    OnScreen(root, card, "the pause card", at);
                    NotCut(card, "the pause card", at);
                });
            end.Resume();

            // The end screen after a loss, with its summary.
            var me = runner.HumanPlayer;
            var a = MatchStats.Of(s, me); var b = MatchStats.Of(s, 1 - me);
            a.FirstSoldiersTick = 6600; b.FirstSoldiersTick = 1200;
            a.ItemsAtTen = 2; b.ItemsAtTen = 9;
            a.HeroDeaths = 17; b.HeroDeaths = 8;
            runner.Enqueue(new Resign { Player = me });
            yield return SimWait.Ticks(runner, 2);
            for (int f = 0; f < 3; f++) yield return null;
            foreach (var size in Sizes)
                yield return Shot(hud, size, "end", (root, at) =>
                {
                    var card = root.Q("end-screen").Q(className: "end-card");
                    OnScreen(root, card, "the end card", at);
                    Apart(card, root.Q("resource-strip"), "the end card and the resource strip", at);
                    foreach (var btn in card.Query<Button>().ToList()) OnScreen(root, btn, "the end button " + btn.name, at);
                });

            Assert.IsEmpty(problems, string.Join("\n", problems));
            LogAssert.NoUnexpectedReceived();
        }

        // The world from the main camera with the HUD texture over it.
        internal static byte[] Compose(Camera cam, RenderTexture ui)
        {
            int w = ui.width, h = ui.height;
            var world = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var before = cam.targetTexture;
            cam.targetTexture = world;
            cam.Render();
            cam.targetTexture = before;
            var ta = Read(world, w, h);
            var tb = Read(ui, w, h);
            var pa = ta.GetPixels32();
            var pb = tb.GetPixels32();
            for (int i = 0; i < pa.Length; i++)
            {
                float k = pb[i].a / 255f;
                pa[i] = new Color32(
                    (byte)Mathf.Clamp(pb[i].r + pa[i].r * (1f - k), 0, 255),
                    (byte)Mathf.Clamp(pb[i].g + pa[i].g * (1f - k), 0, 255),
                    (byte)Mathf.Clamp(pb[i].b + pa[i].b * (1f - k), 0, 255), 255);
            }
            ta.SetPixels32(pa);
            ta.Apply();
            var png = ta.EncodeToPNG();
            Object.Destroy(ta); Object.Destroy(tb);
            world.Release(); Object.Destroy(world);
            return png;
        }

        static Texture2D Read(RenderTexture rt, int w, int h)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            return t;
        }
    }
}
