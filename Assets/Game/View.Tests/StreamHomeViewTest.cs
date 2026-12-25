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
    // The Home button beside the trail buttons: quiet in peace, it glows while enemies stand in the town, a press calls the
    // soldiers home and a trail sends them out again. Pictures at 1366x768 of each (see CoreHudTest.Shot).
    public class StreamHomeViewTest
    {
        static readonly string[] SetupKeys = { SkirmishSetup.WeatherKey, SkirmishSetup.WeatherForKey, SkirmishSetup.RaceKey, SkirmishSetup.RivalRaceKey };
        readonly Dictionary<string, string> kept = new Dictionary<string, string>();

        [SetUp]
        public void ForgetSetupPicks()
        {
            kept.Clear();
            foreach (var key in SetupKeys) { if (PlayerPrefs.HasKey(key)) kept[key] = PlayerPrefs.GetString(key); PlayerPrefs.DeleteKey(key); }
        }

        [TearDown]
        public void PutThingsBack()
        {
            foreach (var key in SetupKeys)
                if (kept.TryGetValue(key, out string was)) PlayerPrefs.SetString(key, was); else PlayerPrefs.DeleteKey(key);
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
        }

        static void Inside(VisualElement e, VisualElement box)
        {
            Rect a = e.worldBound, b = box.worldBound;
            Assert.IsTrue(a.xMin >= b.xMin - 0.5f && a.xMax <= b.xMax + 0.5f && a.yMin >= b.yMin - 0.5f && a.yMax <= b.yMax + 0.5f, e.name + " " + a + " in " + box.name + " " + b);
        }

        static void Click(Button b) { using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); } }

        [UnityTest, Timeout(400000)]
        public IEnumerator HomeStandsByTheTrailsAndGlowsWhileTheTownIsAttacked()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.NewGame();
            yield return null;
            menu.PickMap(MapLayout.Badlands);
            yield return null; yield return null;
            menu.StartMatch();
            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var hud = Object.FindAnyObjectByType<HudController>();
            var doc = hud.GetComponent<UIDocument>();
            runner.DebugBotPlaysHuman = true;
            runner.DebugFastForward(3600);
            runner.DebugBotPlaysHuman = false;
            var hall = Defence.HallCentre(s, d, me);
            Object.FindAnyObjectByType<RtsCamera>().LookAt(WorldSpace.FromMilli(hall), 30f);
            runner.Enqueue(new ComeHome { Player = me, On = false });
            hud.BuildBar.SelectTab(1); // the tab with the most buildings beside the block
            yield return SimWait.Ticks(runner, 8);
            var home = hud.Root.Q<Button>("trail-home");
            Assert.IsFalse(home.ClassListContains("current"));
            yield return CoreHudTest.Shot(doc, "home-1-before", 1366, 768);
            var strip = hud.Root.Q(StreamControls.StripName);
            var buttons = strip.Query<Button>().ToList().Where(b => b == home || b.name.StartsWith("trail-all-")).ToList();
            foreach (var b in buttons)
            {
                Inside(b, strip);
                foreach (var l in b.Query<Label>().ToList()) Assert.LessOrEqual(l.MeasureTextSize(l.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x, l.contentRect.width + 1f, "\"" + l.text + "\" is cut");
                foreach (var other in buttons) Assert.IsFalse(other != b && other.worldBound.Overlaps(b.worldBound), b.name + " covers " + other.name);
            }

            // Ten raiders at the edge of the town, on its own land.
            var from = s.Buildings.First(b => b.Owner == 1 - me && Sim.Stream.LaneOf(s, b.Id) >= 0);
            var spots = new List<TilePos>();
            int hx = hall.X / Geo.Tile, hy = hall.Y / Geo.Tile;
            for (int r = 14; r > 5 && spots.Count < 10; r--)
                for (int k = 0; k <= r && spots.Count < 10; k++)
                    foreach (var t in new[] { new TilePos(hx + r, hy + k), new TilePos(hx + k, hy + r) })
                        if (spots.Count < 10 && Placement.Walkable(s, t.X, t.Y) && Defence.InZone(s, d, me, Geo.TileCenter(t))) spots.Add(t);
            Assert.AreEqual(10, spots.Count, "room for the raiders");
            foreach (var t in spots) Sim.Stream.Field(s, d, from, 1, DefIndex.Unit(d, d.buildings[from.Def].unlocksUnit), t).Pos = Geo.TileCenter(t);
            yield return SimWait.Ticks(runner, 8);
            Assert.IsTrue(home.ClassListContains("core-trails__lane--alarm"), "it glows");
            yield return CoreHudTest.Shot(doc, "home-2-attacked", 1366, 768);

            Click(home);
            yield return SimWait.Ticks(runner, 8);
            Assert.IsTrue(Sim.Stream.IsHome(s, me) && home.ClassListContains("current") && !home.ClassListContains("core-trails__lane--alarm"));
            Assert.IsFalse(buttons.Any(b => b != home && b.ClassListContains("current")), "no trail is lit while they are called home");
            yield return SimWait.Ticks(runner, 60);
            yield return CoreHudTest.Shot(doc, "home-3-called", 1366, 768);

            Click(hud.Root.Q<Button>("trail-all-1"));
            yield return SimWait.Ticks(runner, 8);
            Assert.IsFalse(Sim.Stream.IsHome(s, me));
            Assert.IsTrue(hud.Root.Q<Button>("trail-all-1").ClassListContains("current") && !home.ClassListContains("current"));
        }
    }
}
