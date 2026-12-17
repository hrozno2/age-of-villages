using System.Collections;
using System.Collections.Generic;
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
        };

        PanelSettings settings;
        RenderTexture into;
        readonly List<string> problems = new List<string>();

        void Check(bool ok, string what) { if (!ok && problems.Count < 1000) problems.Add(what); }

        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [TearDown]
        public void PutThePanelBack()
        {
            if (settings != null) settings.targetTexture = null;
            if (into != null) { into.Release(); Object.Destroy(into); }
            settings = null; into = null;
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
        };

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
                    CheckControls(root, "build-dock", new[] { "selection-slot", "minimap", "team-column", "team-calls", "event-feed" }, tab.name + at);
                    // The build buttons stay off the resource strip above them.
                    CheckApart(root, root.Q("build-bar"), root.Q("resource-strip"), tab.name + at);
                }
                // Loss-feedback round: the hero prompt's buttons, when it shows, stay inside it and off the regions around.
                CheckControls(root, HeroPrompt.RegionName, new[] { "build-dock", "resource-strip", "selection-slot", "minimap", "team-column", "event-feed", "compare-strip" }, "hero prompt" + at);
                foreach (var b in buildings)
                {
                    placement.Select(b.Id);
                    for (int f = 0; f < 4; f++) yield return null;
                    string what = d.buildings[b.Def].id + at;
                    Check(root.Q("action-row") != null && Shown(root.Q("action-row")), what + ": the action row shows");
                    CheckControls(root, "selection-slot", new[] { "build-dock", "minimap", "army-column", "team-column" }, what);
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
