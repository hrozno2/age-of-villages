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
    // The panels that open during a match (Panels.uss), one by one at 1366 x 768 and 1920 x 1080: each is on screen,
    // no shown text under 13, none cut that must not wrap, and no paper behind any of it. With AOV_PANEL_SHOTS=<folder>
    // each is written there as a PNG, the world under it.
    public class PanelShotsTest
    {
        static readonly Vector2Int[] Sizes = { new Vector2Int(1366, 768), new Vector2Int(1920, 1080) };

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

        void Look(VisualElement root, VisualElement e, string what)
        {
            if (!Shown(e)) { problems.Add(what + ": not shown"); return; }
            var r = e.worldBound;
            var screen = root.panel.visualTree.layout;
            if (r.xMin < -0.5f || r.yMin < -0.5f || r.xMax > screen.width + 0.5f || r.yMax > screen.height + 0.5f) problems.Add(what + ": " + r + " leaves the screen");
            if (e.ClassListContains("panel-paper")) problems.Add(what + ": paper");
            foreach (var l in e.Query<Label>().ToList())
            {
                if (!Shown(l) || string.IsNullOrEmpty(l.text)) continue;
                if (l.resolvedStyle.fontSize < 12.9f) problems.Add(what + ": \"" + l.text + "\" is " + l.resolvedStyle.fontSize + " px");
                if (l.resolvedStyle.whiteSpace == WhiteSpace.Normal) continue;
                float need = l.MeasureTextSize(l.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                if (l.worldBound.width < need - 1.5f) problems.Add(what + ": \"" + l.text + "\" is cut (" + l.worldBound.width.ToString("0") + " of " + need.ToString("0") + ")");
            }
        }

        // The panel (and the hover card of `over`, when given) at each size.
        IEnumerator Shot(HudController hud, string name, System.Func<VisualElement, VisualElement> panel, System.Func<VisualElement, VisualElement> over = null)
        {
            settings = hud.GetComponent<UIDocument>().panelSettings;
            foreach (var size in Sizes)
            {
                var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                settings.targetTexture = rt;
                settings.clearColor = true;
                settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
                for (int f = 0; f < 6; f++) yield return null;
                string what = name + " at " + size.x;
                var target = over != null ? over(hud.Root) : null;
                if (over != null && target == null) problems.Add(what + ": nothing to hover");
                if (target != null)
                {
                    using (var enter = PointerEnterEvent.GetPooled()) { enter.target = target; target.SendEvent(enter); }
                    // A match screen that waits a moment before the card gets that moment.
                    float until = Time.realtimeSinceStartup + 0.4f;
                    while (Time.realtimeSinceStartup < until) yield return null;
                    Look(hud.Root, HoverCard.Card, what + " card");
                }
                Look(hud.Root, panel(hud.Root), what);
                var folder = System.Environment.GetEnvironmentVariable("AOV_PANEL_SHOTS");
                if (!string.IsNullOrEmpty(folder))
                {
                    Directory.CreateDirectory(folder);
                    File.WriteAllBytes(Path.Combine(folder, name + "-" + size.x + "x" + size.y + ".png"), HudThemeShotsTest.Compose(Camera.main, rt));
                }
                HoverCard.Hide();
                settings.targetTexture = null;
                settings.clearColor = false;
                yield return null;
                rt.Release(); Object.Destroy(rt);
            }
        }

        IEnumerator Make(MatchRunner runner, string id, System.Action<Building> found)
        {
            var m = runner.Match;
            int def = DefIndex.Building(m.Defs, id);
            m.State.Players[0].Wood = m.State.Players[0].Gold = m.State.Players[0].Food = 900 * 1000; // direct test write
            TilePos spot = default;
            bool any = false;
            for (int y = 0; y < m.State.Map.Height && !any; y++)
                for (int x = 0; x < m.State.Map.Width && !any; x++)
                    if (AgeOfVillages.Sim.Placement.Validate(m.State, m.Defs, 0, def, new TilePos(x, y)) == PlacementResult.Ok) { spot = new TilePos(x, y); any = true; }
            if (!any) { TestContext.WriteLine("[panels] no place for " + id); yield break; } // not on this map: no picture
            runner.Enqueue(new PlaceBuilding { Player = 0, Def = def, Origin = spot });
            Building b = null;
            for (int i = 0; i < 40 && (b == null || !b.Complete); i++)
            {
                runner.DebugFastForward(25);
                yield return null;
                b = InfoCardControlsTest.BuildingAt(m, spot);
            }
            if (b == null || !b.Complete) problems.Add(id + ": could not be built");
            else found(b);
        }

        [UnityTest, Timeout(1200000)]
        public IEnumerator EveryPanelStandsOnWoodAndReads()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var end = Object.FindAnyObjectByType<EndScreen>();
            var m = runner.Match;
            var s = m.State;
            var rts = Camera.main.GetComponent<RtsCamera>();
            if (rts != null) rts.LookAt(new Vector3(s.Map.Width * 0.5f, 0f, s.Map.Height * 0.5f), rts.Height);

            var ask = m.Defs.shopLoop.pick;
            runner.DebugFastForward(ask.askTicks + 4 * ask.askStaggerTicks + 5);
            yield return SimWait.Ticks(runner, 2);
            for (int f = 0; f < 3; f++) yield return null;
            PathPicker.Current.Open(0);
            for (int f = 0; f < 3; f++) yield return null;
            yield return Shot(hud, "01-pick", r => r.Q(PathPicker.RegionName));
            PathPicker.Current.Close();

            hud.State.SetHero(true); // the match screen opens the sheet from a face
            for (int f = 0; f < 3; f++) yield return null;
            // The match screen may fold parts of the sheet away: hover the first part with a card that shows.
            yield return Shot(hud, "02-hero", r => r.Q("hero-panel"), r =>
            {
                var sheet = r.Q("hero-panel");
                if (sheet == null) return null;
                foreach (var e in new[] { sheet.Q("hero-ability"), sheet.Q("hero-next"), sheet.Q("hero-item-0"), sheet.Q("hero-stance-steady") })
                    if (Shown(e)) return e;
                return sheet.Q("hero-ability");
            });

            hud.State.SetHero(false);
            var shop = ShopSystem.BuildingOf(s, 0);
            placement.Select(shop.Id);
            for (int f = 0; f < 3; f++) yield return null;
            yield return Shot(hud, "03-shop-hero", r => r.Q("shop-panel"), r => r.Q("shop-path-0-1").parent);
            InfoCardControlsTest.Submit(hud.Root.Q<Button>("shop-view-item"));
            yield return Shot(hud, "04-shop-item", r => r.Q("shop-panel"), r => r.Q(className: "shop-item"));
            InfoCardControlsTest.Submit(hud.Root.Q<Button>("shop-view-hero"));

            int hallDef = DefIndex.Building(m.Defs, Sim.Placement.TownHallId);
            foreach (var b in s.Buildings) if (b.Owner == 0 && b.Def == hallDef) { placement.Select(b.Id); break; }
            for (int f = 0; f < 3; f++) yield return null;
            yield return Shot(hud, "05-hall", r => r.Q("info-card"), r => r.Q("cell-buy-tier"));

            foreach (var id in new[] { "homestead", "smithy", "market", "docsoffice", "chapel", "house" })
            {
                Building made = null;
                yield return Make(runner, id, b => made = b);
                if (made == null) continue;
                placement.Select(made.Id);
                for (int f = 0; f < 4; f++) yield return null;
                yield return Shot(hud, "06-" + id, r => r.Q("info-card"),
                    id == "smithy" ? r => r.Q("action-row").Q(className: "action-cell") : id == "homestead" ? r => r.Q(className: "info-row--output") : (System.Func<VisualElement, VisualElement>)null);
            }
            placement.Select(0);

            TownPlanPanel.Current.SetOpen(true);
            TownPlanPanel.Current.Expand(1, true);
            for (int f = 0; f < 3; f++) yield return null;
            yield return Shot(hud, "07-town-plan", r => r.Q(TownPlanPanel.PanelName), r => r.Q("town-plan-group-2"));
            TownPlanPanel.Current.SetOpen(false);

            AdvancedStats.Current.SetOpen(true);
            for (int f = 0; f < 3; f++) yield return null;
            yield return Shot(hud, "08-stats", r => r.Q(AdvancedStats.BoardName));
            AdvancedStats.Current.SetOpen(false);

            hud.State.ForceScoreboard = true;
            yield return Shot(hud, "09-scoreboard", r => r.Q("scoreboard"));
            hud.State.ForceScoreboard = false;

            end.OpenMenu();
            yield return Shot(hud, "10-pause", r => r.Q(className: "pause-card"));
            end.Resume();

            var mine = MatchStats.Of(s, 0); var theirs = MatchStats.Of(s, 1);
            mine.FirstSoldiersTick = 6600; theirs.FirstSoldiersTick = 1200;
            mine.ItemsAtTen = 2; theirs.ItemsAtTen = 9;
            mine.HeroDeaths = 17; theirs.HeroDeaths = 8;
            runner.Enqueue(new Resign { Player = 0 });
            yield return SimWait.Ticks(runner, 2);
            for (int f = 0; f < 3; f++) yield return null;
            yield return Shot(hud, "11-end", r => r.Q("end-screen").Q(className: "end-card"));

            Assert.IsEmpty(problems, string.Join("\n", problems));
            LogAssert.NoUnexpectedReceived();
        }
    }
}
