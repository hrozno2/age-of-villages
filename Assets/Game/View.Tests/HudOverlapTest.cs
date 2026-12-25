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
    // UI declutter round (owner's playtest: "some build buttons overlap on the right"): late in a match, with every
    // building unlocked and a full purse, at every common laptop and desktop size (16:9 and the 16:10 Mac sizes), no
    // two controls of the bottom bar (resource strip, build tabs, build buttons) or of the selected building's action
    // row overlap, none leaves the screen or its own region, and none covers the resource strip, the selection panel,
    // the minimap or the team column. Checked on every build tab and for the buildings with the most actions: the town
    // hall (tier, research, Town Wall, repair, escorts), a Smithy (level and six research), a watchtower (level and its
    // upgrades) and the Meeting House (level and its boons).
    public class HudOverlapTest
    {
        public static readonly Vector2Int[] Sizes =
        {
            new Vector2Int(1280, 720), new Vector2Int(1280, 800), new Vector2Int(1366, 768), new Vector2Int(1440, 900),
            new Vector2Int(1512, 982), new Vector2Int(1728, 1117), new Vector2Int(1920, 1080), new Vector2Int(1920, 1200),
            new Vector2Int(2560, 1440), new Vector2Int(2560, 1600),
            new Vector2Int(1600, 900), new Vector2Int(3456, 2234), // scaling round: the reference itself and a Retina laptop
        };

        PanelSettings settings;
        RenderTexture into;
        readonly List<string> problems = new List<string>();

        void Check(bool ok, string what) { if (!ok && problems.Count < 1000) problems.Add(what); }

        [UnitySetUp]
        public IEnumerator WaitForStartup()
        {
            yield return null;
        }

        [TearDown]
        public void PutThePanelBack()
        {
            if (settings != null) settings.targetTexture = null;
            if (into != null) { into.Release(); Object.Destroy(into); }
            settings = null; into = null;
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null); // the other tests open the scene without one
        }

        // A finished, staffed building of this def for player 0 (direct test write).
        public static Building Put(Match m, string id)
        {
            var s = m.State;
            int def = DefIndex.Building(m.Defs, id);
            Assert.GreaterOrEqual(def, 0, id + " is in the defs");
            var spot = MatchSceneSmokeTest.FindValidSpot(m, 0, def);
            var bd = m.Defs.buildings[def];
            var b = new Building { Id = s.NextEntityId++, Owner = 0, Def = def, Origin = spot, Hp = bd.hp, BuildProgress = bd.buildTicks, Complete = true, Assigned = bd.workers, Workers = bd.workers, HandSet = true, Opened = true };
            s.Buildings.Add(b);
            s.Occupancy.Set(b, bd);
            return b;
        }

        /// <summary>Late in a Badlands match: every hall tier bought, a full purse, and the buildings with the most actions.</summary>
        public static List<Building> LateMatch(MatchRunner runner)
        {
            var m = runner.Match;
            var s = m.State;
            s.Tech.Players[0].HallTier = TownTech.MaxTier(m.Defs); // direct test write: every building and research unlocked
            s.Players[0].Wood = s.Players[0].Gold = s.Players[0].Food = 100000 * 1000; // direct test write: a full purse
            var list = new List<Building> { s.Buildings.Find(b => b.Id == s.Occupancy.BuildingAt(s.Map.TownHalls[0])) };
            list.Add(Put(m, "smithy"));
            list.Add(Put(m, "watchtower"));
            list.Add(Put(m, SupportSystem.HouseDef(m.Defs) >= 0 ? m.Defs.buildings[SupportSystem.HouseDef(m.Defs)].id : "house"));
            return list;
        }

        /// <summary>View hunt: ultrawide screens and a small 4:3 window, beyond the common sizes.</summary>
        public static readonly Vector2Int[] OddSizes =
        {
            new Vector2Int(1024, 768), new Vector2Int(2560, 1080), new Vector2Int(3440, 1440), new Vector2Int(3840, 2160),
            new Vector2Int(5120, 1440), // scaling round: 32:9
        };

        // Scaling round (the owner: "scale well to different monitors and wide screen monitors and small screens
        // too"). The panel scales by the tighter of width and height from 1600 x 900, so it is never smaller than
        // that; the corner regions stay in their corners; on an ultrawide screen the centre regions keep their 16:9
        // width around the screen's centre and stay clear of the side columns.
        [UnityTest]
        public IEnumerator TheHudKeepsItsCornersAndItsCentreWidthAtEverySize()
        {
            problems.Clear();
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var hud = Object.FindAnyObjectByType<HudController>();
            settings = hud.GetComponent<UIDocument>().panelSettings;
            var root = hud.Root;
            var sizes = new List<Vector2Int>(Sizes);
            sizes.AddRange(OddSizes);
            string[] centre = { "score-header", "announce", "stats-board" };
            string[] sides = { "team-column", "event-feed", "minimap", "build-dock", "resource-dock", "tools-row" };
            hud.State.SetHero(false);
            foreach (var size in sizes)
            {
                into = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                settings.targetTexture = into;
                string at = " at " + size.x + "x" + size.y;
                for (int f = 0; f < 4; f++) yield return null;
                var screen = root.panel.visualTree.layout;
                float scale = Mathf.Min(size.x / 1600f, size.y / 900f);
                Check(Mathf.Abs(screen.width - size.x / scale) < 1.5f && Mathf.Abs(screen.height - size.y / scale) < 1.5f,
                    "the panel is " + screen.size + ", not " + (size.x / scale) + " x " + (size.y / scale) + at);
                Check(screen.width >= 1599f && screen.height >= 899f, "the panel " + screen.size + " is smaller than 1600 x 900" + at);
                bool wide = screen.width >= HudController.WideFrom;
                Check(root.Q("hud").ClassListContains(HudController.WideClass) == wide, "hud--wide is " + !wide + " on a panel " + screen.width + " wide" + at);

                // Corners (match screen redesign): the faces top left, the minimap flush in the bottom left, the console
                // beside it along the bottom, the stocks top right.
                Check(Mathf.Abs(root.Q("team-column").worldBound.xMin - 8f) < 1f, "the faces left their corner" + at);
                Check(Mathf.Abs(root.Q("minimap").worldBound.xMin) < 1f && Mathf.Abs(root.Q("minimap").worldBound.yMax - screen.height) < 1f, "the minimap left its corner" + at);
                Check(Mathf.Abs(root.Q("resource-dock").worldBound.xMax - (screen.width - 4f)) < 1f, "the stocks left their corner" + at);
                var dock = root.Q("build-dock").worldBound;
                Check(Mathf.Abs(dock.xMin - root.Q("minimap").worldBound.xMax) < 1f && Mathf.Abs(dock.yMax - screen.height) < 1f, "the console " + dock + " left the minimap's side" + at);
                Check(Mathf.Abs(dock.width - 1336f) < 2f, "the console is " + dock.width + " wide, not its 16:9 width" + at);
                Check(Mathf.Abs(root.Q("score-header").worldBound.center.x - screen.width * 0.5f) < 1f, "the score header is not in the middle" + at);

                foreach (var name in centre)
                {
                    var e = root.Q(name);
                    if (e == null || e.resolvedStyle.display == DisplayStyle.None) continue;
                    var r = e.worldBound;
                    Check(r.width <= 938f, name + " is " + r.width + " wide, over its 16:9 width (936)" + at);
                    Check(Mathf.Abs(r.center.x - screen.width * 0.5f) < 1f, name + " " + r + " is not in the middle" + at);
                    foreach (var o in sides)
                    {
                        var side = root.Q(o);
                        if (side == null || !Shown(side)) continue;
                        Check(!Shrink(r).Overlaps(Shrink(side.worldBound)), name + " " + r + " covers " + o + " " + side.worldBound + at);
                    }
                }
                settings.targetTexture = null;
                yield return null;
                into.Release(); Object.Destroy(into); into = null;
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [UnityTest]
        public IEnumerator NoControlOverlapsOrLeavesItsPlaceAtAnySize() { return Run(Sizes); }

        [UnityTest]
        public IEnumerator NoControlOverlapsOrLeavesItsPlaceOnUltrawideOrSmallScreens() { return Run(OddSizes); }

        IEnumerator Run(Vector2Int[] sizes)
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            settings = hud.GetComponent<UIDocument>().panelSettings;
            var root = hud.Root;
            runner.DebugFastForward(1500);
            yield return SimWait.Ticks(runner, 2);
            var buildings = LateMatch(runner);
            yield return SimWait.Ticks(runner, 2);
            var d = runner.Match.Defs;

            foreach (var size in sizes)
            {
                into = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                settings.targetTexture = into;
                string at = " at " + size.x + "x" + size.y;
                placement.Select(0);
                hud.State.SetCollapsed(false);
                for (int f = 0; f < 3; f++) yield return null;
                var tabs = root.Query<Button>(className: "build-tab").ToList();
                Assert.IsNotEmpty(tabs);
                foreach (var tab in tabs)
                {
                    InfoCardControlsTest.Submit(tab);
                    for (int f = 0; f < 3; f++) yield return null;
                    CheckControls(root, "build-dock", new[] { "minimap", "team-column", "event-feed" }, tab.name + at);
                    // The build buttons stay off the resource strip above them.
                    CheckApart(root, root.Q("build-bar"), root.Q("resource-strip"), tab.name + at);
                }
                foreach (var b in buildings)
                {
                    placement.Select(b.Id);
                    for (int f = 0; f < 4; f++) yield return null;
                    string what = d.buildings[b.Def].id + at;
                    Check(root.Q("action-row") != null && Shown(root.Q("action-row")), what + ": the action row shows");
                    CheckControls(root, "build-dock", new[] { "minimap", "team-column", "event-feed" }, what);
                }
                placement.Select(0);
                settings.targetTexture = null;
                yield return null;
                into.Release(); Object.Destroy(into); into = null;
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
            yield return TextPixels.AssertDrawsOnScreen("at the end of Run");
            LogAssert.NoUnexpectedReceived();
        }

        // The screen players have, the core game's, late in a match, for the two peoples with a block of their own in the bottom
        // bar: the bar on every tab and for every kind of building the town has, then each window with its buttons, clear of the
        // minimap and the bar. With AOV_HOUSERULES_SHOTS=<folder> a picture of each window: core-overlap-<people>-<window>-<size>.png.
        static readonly Vector2Int[] CoreSizes = { new Vector2Int(1366, 768), new Vector2Int(1920, 1080), new Vector2Int(2560, 1440), new Vector2Int(3440, 1440), new Vector2Int(1024, 768) };
        static readonly string[] CorePeoples = { "hag", "glacian" };

        [UnityTest, Timeout(600000)]
        public IEnumerator NothingOverlapsOnTheCoreScreenAtFiveSizes([ValueSource(nameof(CorePeoples))] string people)
        {
            problems.Clear();
            MatchLaunch.StartSkirmish(new SkirmishSetup { PlayerRace = people, RivalRace = "human", Difficulty = Difficulty.Tenderfoot });
            yield return null;
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var end = Object.FindAnyObjectByType<EndScreen>();
            var doc = hud.GetComponent<UIDocument>();
            runner.DebugBotPlaysHuman = true; // to the end, or the town falls while it is looked at
            runner.DebugFastForward(6000); // a bargain of the hags runs, with its longest line
            yield return SimWait.Ticks(runner, 5);
            Assert.AreEqual(Winner.None, runner.Match.State.Winner, "the match still runs; else the end page covers what is looked at");
            var root = hud.Root; var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var town = s.Buildings.Where(b => b.Owner == me && b.Hp > 0).GroupBy(b => b.Def).Select(g => g.First()).ToList();
            var shop = ShopSystem.BuildingOf(s, me);
            Assert.IsNotNull(shop, "the town has its Hero Shop by now");
            var windows = new List<(string name, System.Action<bool> open)>
            {
                ("build-board", BuildBoardHud.SetOpen), ("town-board", StreamBoard.SetOpen), ("shop-panel", on => placement.Select(on ? shop.Id : 0)),
                ("hero-panel", hud.State.SetHero), ("stats-board", AdvancedStats.Current.SetOpen), ("pause-menu", on => { if (on) end.OpenMenu(); else end.Resume(); }),
            };
            if (people == "hag") windows.Add(("bargain-window", on => { if (DeepRacesHud.Open != on) DeepRacesHud.Toggle(); }));
            bool shots = !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("AOV_HOUSERULES_SHOTS"));
            settings = doc.panelSettings;
            foreach (var size in CoreSizes)
            {
                into = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                settings.targetTexture = into;
                string at = " at " + size.x + "x" + size.y;
                string[] others = { "minimap", "team-column", "event-feed", "resource-dock" };
                for (int f = 0; f < 4; f++) yield return null;
                foreach (var tab in root.Query<Button>(className: "build-tab").Where(Shown).ToList())
                {
                    InfoCardControlsTest.Submit(tab);
                    for (int f = 0; f < 3; f++) yield return null;
                    CheckControls(root, "build-dock", others, tab.name + at);
                }
                foreach (var b in town)
                {
                    if (b == shop) continue;
                    placement.Select(b.Id);
                    for (int f = 0; f < 4; f++) yield return null;
                    CheckControls(root, "build-dock", others, d.buildings[b.Def].id + at);
                }
                placement.Select(0);
                foreach (var w in windows)
                {
                    w.open(true);
                    yield return new WaitForSecondsRealtime(0.5f); // it comes in with a small move
                    Check(Shown(root.Q(w.name)), w.name + " opens" + at);
                    CheckControls(root, w.name, w.name == "pause-menu" ? new string[0] : new[] { "minimap", "build-dock" }, w.name + at);
                    if (shots) { yield return CoreHudTest.Shot(doc, "core-overlap-" + people + "-" + w.name, size.x, size.y); settings.targetTexture = into; }
                    w.open(false);
                    for (int f = 0; f < 3; f++) yield return null;
                }
                settings.targetTexture = null;
                yield return null;
                into.Release(); Object.Destroy(into); into = null;
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
            LogAssert.NoUnexpectedReceived();
        }

        // Every shown button in the region: on the screen, inside the region, apart from every other one, and off the
        // other regions named.
        void CheckControls(VisualElement root, string regionName, string[] others, string where)
        {
            var screen = root.panel.visualTree.layout;
            var region = root.Q(regionName);
            Assert.IsNotNull(region, regionName);
            var reg = region.worldBound;
            var controls = new List<Button>();
            var rects = new List<Rect>();
            foreach (var b in region.Query<Button>().ToList())
            {
                if (!Shown(b)) continue;
                var r = Visible(b);
                if (r.width < 1f || r.height < 1f) continue; // scrolled out of its view
                controls.Add(b); rects.Add(r);
                Check(r.xMin >= -0.5f && r.yMin >= -0.5f && r.xMax <= screen.width + 0.5f && r.yMax <= screen.height + 0.5f,
                    where + ": " + Describe(b) + " " + r + " leaves the screen " + screen.size);
                Check(r.xMin >= reg.xMin - 1f && r.yMin >= reg.yMin - 1f && r.xMax <= reg.xMax + 1f && r.yMax <= reg.yMax + 1f,
                    where + ": " + Describe(b) + " " + r + " leaves " + regionName + " " + reg);
                foreach (var o in others)
                {
                    var e = root.Q(o);
                    if (e == null || !Shown(e)) continue;
                    Check(!Shrink(r).Overlaps(Shrink(e.worldBound)), where + ": " + Describe(b) + " " + r + " covers " + o + " " + e.worldBound);
                }
            }
            for (int i = 0; i < controls.Count; i++)
                for (int j = i + 1; j < controls.Count; j++)
                {
                    if (Contains(controls[i], controls[j]) || Contains(controls[j], controls[i])) continue;
                    Check(!Shrink(rects[i]).Overlaps(Shrink(rects[j])),
                        where + ": " + Describe(controls[i]) + " " + rects[i] + " overlaps " + Describe(controls[j]) + " " + rects[j]);
                }
        }

        void CheckApart(VisualElement root, VisualElement a, VisualElement b, string where)
        {
            if (a == null || b == null || !Shown(a) || !Shown(b)) return;
            foreach (var c in a.Query<Button>().ToList())
            {
                if (!Shown(c)) continue;
                var r = Visible(c);
                if (r.width < 1f || r.height < 1f) continue;
                Check(!Shrink(r).Overlaps(Shrink(b.worldBound)), where + ": " + Describe(c) + " " + r + " covers " + b.name + " " + b.worldBound);
            }
        }

        static bool Contains(VisualElement outer, VisualElement inner)
        {
            for (var p = inner.parent; p != null; p = p.parent) if (p == outer) return true;
            return false;
        }

        // The part of the element its scroll views show.
        static Rect Visible(VisualElement e)
        {
            var r = e.worldBound;
            for (var p = e.parent; p != null; p = p.parent)
            {
                if (!(p is ScrollView sv)) continue;
                var v = sv.contentViewport.worldBound;
                float x0 = Mathf.Max(r.xMin, v.xMin), y0 = Mathf.Max(r.yMin, v.yMin);
                float x1 = Mathf.Min(r.xMax, v.xMax), y1 = Mathf.Min(r.yMax, v.yMax);
                r = x1 > x0 && y1 > y0 ? Rect.MinMaxRect(x0, y0, x1, y1) : new Rect(0, 0, 0, 0);
            }
            return r;
        }

        public static bool Shown(VisualElement e)
        {
            for (var p = e; p != null; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden) return false;
            return e.worldBound.width >= 1f && e.worldBound.height >= 1f;
        }

        static Rect Shrink(Rect r) { return new Rect(r.x + 0.5f, r.y + 0.5f, r.width - 1f, r.height - 1f); }

        static string Describe(VisualElement e)
        {
            string text = e is Button b && !string.IsNullOrEmpty(b.text) ? " \"" + b.text + "\"" : "";
            var l = e.Q<Label>();
            if (text.Length == 0 && l != null) text = " \"" + l.text + "\"";
            return (string.IsNullOrEmpty(e.name) ? e.GetType().Name + "." + string.Join(".", e.GetClasses()) : e.name) + text;
        }
    }
}
