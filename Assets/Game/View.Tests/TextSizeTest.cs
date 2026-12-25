using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// Large and very large texts through a whole match: nothing is cut, off the screen or over something else that is not
    /// so at Normal. The menus are FrontendShotsTest's, with the same eyes (<see cref="Faults"/>). Pictures
    /// "text-*" beside CoreHudTest's.
    /// </summary>
    public class TextSizeTest
    {
        readonly CoreHudTest core = new CoreHudTest();
        readonly List<string> problems = new List<string>();
        KeptPrefs prefs;
        UIDocument doc;

        [SetUp]
        public void Keep()
        {
            core.ForgetSetupPicks();
            prefs = new KeptPrefs(GameSettings.TextSizeKey, Recordings);
            PlayerPrefs.SetInt(Recordings, 0);
            problems.Clear();
        }

        /// <summary>The recordings' strip is going out of the game: it is not looked at.</summary>
        public const string Recordings = "audiolog.on";

        [TearDown]
        public void PutBack() { GameSettings.SetTextSize(0); prefs.Dispose(); core.PutThingsBack(); }

        /// <summary>The looks a screen is seen in, the first one the measure for the others. Both screens have the same room
        /// in the panel's own units, so the larger one is seen once.</summary>
        public static readonly (int text, int w, int h)[] Looks = { (0, 1366, 768), (2, 1366, 768), (1, 1366, 768), (2, 1920, 1080) };

        // The same moment in every look.
        IEnumerator See(string name)
        {
            Dictionary<string, string> normal = null;
            foreach (var (text, w, h) in Looks)
            {
                GameSettings.SetTextSize(text);
                string shot = "text-" + name + "-" + text;
                yield return CoreHudTest.Shot(doc, shot, w, h, () =>
                {
                    var faults = Faults(doc.rootVisualElement);
                    normal ??= faults;
                    foreach (var f in faults) if (!normal.ContainsKey(f.Key)) problems.Add(shot + " at " + w + ": " + f.Value);
                });
            }
            GameSettings.SetTextSize(0);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator AMatchFitsAtEveryTextSize()
        {
            yield return CoreHudTest.StartCoreGame();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var hud = Object.FindAnyObjectByType<HudController>();
            var root = hud.Root;
            doc = hud.GetComponent<UIDocument>();
            var place = Object.FindAnyObjectByType<PlacementController>();
            var end = Object.FindAnyObjectByType<EndScreen>();
            Object.FindAnyObjectByType<RtsCamera>().LookAt(WorldSpace.FromMilli(Geo.TileCenter(s.Map.TownHalls[me])), 26f);
            yield return SimWait.Ticks(runner, 10);
            yield return See("start");
            for (int tab = 1; tab < 5; tab++)
            {
                hud.BuildBar.SelectTab(tab);
                yield return null;
                yield return See("bar-" + tab);
            }
            hud.BuildBar.SelectTab(0);
            BuildBoardHud.SetOpen(true);
            yield return null; yield return null;
            yield return See("play-style");
            BuildBoardHud.SetOpen(false);
            runner.Enqueue(new PickBuild { Player = me, Build = 0 });

            // Minute five, with everything a player can open.
            runner.DebugBotPlaysHuman = true;
            runner.DebugFastForward(2980);
            runner.DebugBotPlaysHuman = false;
            s.Players[me].Wood = s.Players[me].Food = 1234000; // four digits, and little gold
            s.Players[me].Gold = 40000;
            yield return SimWait.Ticks(runner, 25);
            EventFeed.Post(NewsKind.Red, "1:south", "Your south tower is under attack", "Look", () => { }, "icon-i-tower");
            EventFeed.Post(NewsKind.Brass, "2:gen", "Tesla Workshop has no power: a Generator within 6 tiles runs it", "Generator", () => { }, "icon-i-alert");
            yield return See("minute-5");
            var mine = s.Buildings.Where(b => b.Owner == me && b.Complete && b.Hp > 0).ToList();
            place.Select(s.Occupancy.BuildingAt(s.Map.TownHalls[me]));
            yield return null;
            yield return See("hall");
            place.Select(mine.First(b => !string.IsNullOrEmpty(d.buildings[b.Def].unlocksUnit)).Id);
            yield return null;
            yield return See("soldiers");
            hud.State.SetHero(true);
            for (int f = 0; f < 6; f++) yield return null;
            yield return See("soldiers-hero");
            hud.State.SetHero(false);
            place.SelectGroup(mine.Where(b => !string.IsNullOrEmpty(d.buildings[b.Def].unlocksUnit)).Select(b => b.Id).ToList());
            yield return null;
            yield return See("group");
            place.Select(mine.First(b => d.buildings[b.Def].workers > 0 && string.IsNullOrEmpty(d.buildings[b.Def].unlocksUnit)).Id);
            yield return null;
            yield return See("workers");
            place.Select(mine.First(b => d.buildings[b.Def].towerDamage > 0).Id);
            yield return null;
            yield return See("tower");
            place.Select(ShopSystem.BuildingOf(s, me).Id);
            for (int f = 0; f < 6; f++) yield return null;
            yield return See("shop");
            place.Select(0);
            hud.State.SetHero(true);
            for (int f = 0; f < 6; f++) yield return null;
            yield return See("hero");
            hud.State.SetHero(false);
            StreamBoard.SetOpen(true);
            for (int f = 0; f < 6; f++) yield return null;
            yield return See("board");
            CoreHudTest.Click(root.Q<Button>("board-tab-upgrades"));
            yield return SimWait.Ticks(runner, 5);
            yield return See("board-upgrades");
            StreamBoard.SetOpen(false);
            BuildBoardHud.SetOpen(true);
            for (int f = 0; f < 6; f++) yield return null;
            yield return See("play-style-picked");
            BuildBoardHud.SetOpen(false);
            AdvancedStats.Current.SetOpen(true);
            for (int f = 0; f < 6; f++) yield return null;
            yield return See("statistics");
            AdvancedStats.Current.SetOpen(false);
            hud.State.ForceScoreboard = true;
            yield return See("score");
            hud.State.ForceScoreboard = false;
            int first = Enumerable.Range(0, hud.BuildBar.Buttons.Count).First(i => HudOverlapTest.Shown(hud.BuildBar.Buttons[i]));
            HoverCard.Show(hud.BuildBar.Buttons[first], () => GameCards.ForBuilding(s, d, me, hud.BuildBar.ButtonDefs[first]));
            yield return See("card");
            HoverCard.Hide();
            s.Tech.Players[me].HallTier = TownTech.MaxTier(d); // every soldier building of the first play style
            hud.BuildBar.SelectTab(2);
            yield return SimWait.Ticks(runner, 2);
            yield return See("bar-full");

            end.OpenMenu();
            yield return See("pause");
            end.ShowSettings();
            yield return See("pause-settings");
            var button = root.Q<Button>("settings-textsize-toggle");
            CoreHudTest.Click(button);
            Assert.AreEqual("Large", button.text);
            Assert.AreEqual(1, PlayerPrefs.GetInt(GameSettings.TextSizeKey), "remembered");
            Assert.AreEqual(1.12f, doc.panelSettings.scale, 0.001f, "at once");
            foreach (var page in new[] { "buildings", "building:saloon", "style:ironhorse", WikiBook.Keys })
            {
                end.ShowWiki(page);
                yield return WikiTest.Photos();
                yield return See("wiki-" + page.Replace(':', '-'));
                end.CloseWiki();
            }
            end.Resume();
            runner.Enqueue(new Resign { Player = me });
            yield return SimWait.Ticks(runner, 2);
            for (int f = 0; f < 10; f++) yield return null;
            yield return See("end");
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        // What the other peoples bring to the screen: their play styles, the Orcs' Ruckus, the Glacians' galleries, the Hags' bargains.
        [UnityTest, Timeout(900000)]
        public IEnumerator EveryPeopleFitsAtEveryTextSize()
        {
            foreach (var race in new[] { "elf", "orc", "glacian", "ancient_elf", "hag" })
            {
                MatchLaunch.StartSkirmish(new SkirmishSetup { Layout = MapLayout.Badlands, Seed = 3, PlayerRace = race, RivalRace = "human", HouseRules = "stream" });
                yield return null;
                yield return SimWait.SceneStarted();
                var runner = Object.FindAnyObjectByType<MatchRunner>();
                var d = runner.Match.Defs;
                var hud = Object.FindAnyObjectByType<HudController>();
                doc = hud.GetComponent<UIDocument>();
                runner.DebugFastForward(d.houseRules.stream.deep.covens.firstTick); // the first bargain is offered
                yield return SimWait.Ticks(runner, 10);
                hud.BuildBar.SelectTab(1); // the fullest page
                yield return null;
                yield return See(race);
                BuildBoardHud.SetOpen(true);
                yield return null; yield return null;
                yield return See(race + "-play-style");
                BuildBoardHud.SetOpen(false);
                if (race != "hag") continue;
                DeepRacesHud.Toggle();
                yield return null; yield return null;
                yield return See("hag-bargain");
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        // ---------------- The eyes ----------------

        static readonly MethodInfo clips = typeof(VisualElement).GetMethod("ShouldClip", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

        /// <summary>
        /// Every text that is cut or off the screen, and every two texts, buttons or windows that lie over each other. The
        /// key is their place in the tree, which is the same at every text size; the words may change while a match runs.
        /// </summary>
        public static Dictionary<string, string> Faults(VisualElement root)
        {
            var found = new Dictionary<string, string>();
            foreach (var over in new[] { "wiki", "pause-menu", "end-screen", "campaign-card" }) if (root.Q(over) is VisualElement card && HudOverlapTest.Shown(card)) { root = card; break; } // it covers the rest
            var screen = root.panel.visualTree.layout;
            var things = new List<KeyValuePair<VisualElement, Rect>>();
            root.Query<VisualElement>().ForEach(e =>
            {
                var t = e as TextElement;
                bool says = t != null && !string.IsNullOrWhiteSpace(t.text);
                bool window = e.ClassListContains("region") || e.name == BuildBoardHud.WindowName;
                if ((!says && !window && !(e is Button)) || !HudOverlapTest.Shown(e) || Away(e)) return;
                var r = says && !(e is Button) ? Words(t) : e.worldBound;
                for (var p = e; p != null; p = p.hierarchy.parent)
                {
                    if (!(bool)clips.Invoke(p, null)) continue;
                    var box = p.worldBound;
                    bool scrolls = p.name == "unity-content-viewport";
                    if (says && (r.xMin < box.xMin - 1.5f || r.xMax > box.xMax + 1.5f || (!scrolls && (r.yMin < box.yMin - 4f || r.yMax > box.yMax + 4f))))
                        found["cut " + Place(e)] = Say(e, r) + " is cut by " + Place(p) + " " + box;
                    r = Rect.MinMaxRect(Mathf.Max(r.xMin, box.xMin), Mathf.Max(r.yMin, box.yMin), Mathf.Min(r.xMax, box.xMax), Mathf.Min(r.yMax, box.yMax));
                    if (r.width < 1f || r.height < 1f) return; // scrolled away
                }
                if (r.xMin < -1f || r.yMin < -1f || r.xMax > screen.width + 1f || r.yMax > screen.height + 1f) found["off " + Place(e)] = Say(e, r) + " leaves the screen " + screen.size;
                if (!Within(e, "hover-card")) things.Add(new KeyValuePair<VisualElement, Rect>(e, r));
            });
            for (int i = 0; i < things.Count; i++)
                for (int j = i + 1; j < things.Count; j++)
                {
                    Rect a = things[i].Value, b = things[j].Value;
                    if (Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin) < 3f || Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin) < 3f) continue;
                    VisualElement x = things[i].Key, y = things[j].Key;
                    if (x.Contains(y) || y.Contains(x)) continue;
                    found["over " + Place(x) + " | " + Place(y)] = Say(x, a) + " lies over " + Say(y, b);
                }
            return found;
        }

        // Where the words stand: a label's box is often larger than its text.
        static Rect Words(TextElement t)
        {
            var box = t.contentRect;
            bool wraps = t.resolvedStyle.whiteSpace == WhiteSpace.Normal;
            var size = t.MeasureTextSize(t.text, box.width + 1f, wraps ? VisualElement.MeasureMode.AtMost : VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
            int at = (int)t.resolvedStyle.unityTextAlign; // three rows of left, centre, right
            return t.LocalToWorld(new Rect(box.x + (box.width - size.x) * (at % 3) * 0.5f, box.y + (box.height - size.y) * (at / 3) * 0.5f, size.x, size.y));
        }

        // What goes with the camera, the campaign's map or the pointer lies where they are; what is faded out is not there.
        static readonly string[] Moving = { "world-labels", "campaign-map-view", "land-hover" };
        static bool Away(VisualElement e)
        {
            for (var p = e; p != null; p = p.hierarchy.parent) if (Moving.Contains(p.name) || p.resolvedStyle.opacity < 0.05f) return true;
            return false;
        }

        static bool Within(VisualElement e, string name) { for (var p = e; p != null; p = p.hierarchy.parent) if (p.name == name) return true; return false; }

        static string Place(VisualElement e)
        {
            string path = "";
            for (var p = e; p != null && p.hierarchy.parent != null; p = p.hierarchy.parent)
                path = (string.IsNullOrEmpty(p.name) ? p.GetClasses().FirstOrDefault() + "#" + p.hierarchy.parent.hierarchy.IndexOf(p) : p.name) + "/" + path;
            return path;
        }

        static string Say(VisualElement e, Rect r)
        {
            string words = e is TextElement t && t.text != "" ? t.text : e.Query<TextElement>().ToList().Select(x => x.text).FirstOrDefault(x => x != "") ?? "";
            return Place(e) + " \"" + words + "\" " + r;
        }
    }
}
