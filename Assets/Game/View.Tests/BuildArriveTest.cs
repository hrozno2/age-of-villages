#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The buildings come in five moments: the bar at minutes 0, 5, 7, 13 and 23, six cards, and the words and the ground
    // while one is placed. Pictures as CoreHudTest's (AOV_HOUSERULES_SHOTS), named arrive-*.
    public class BuildArriveTest
    {
        MatchRunner runner;
        HudController hud;
        UIDocument doc;
        PlacementController placement;
        MatchState s;
        GameDefs d;
        int me;
        InputSettings.BackgroundBehavior keptBackground;
        InputSettings.EditorInputBehaviorInPlayMode keptEditor;

        [SetUp]
        public void InputWithoutFocus()
        {
            var st = InputSystem.settings;
            keptBackground = st.backgroundBehavior; keptEditor = st.editorInputBehaviorInPlayMode;
            st.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            st.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        }

        [TearDown]
        public void PutThingsBack()
        {
            InputSystem.settings.backgroundBehavior = keptBackground; InputSystem.settings.editorInputBehaviorInPlayMode = keptEditor;
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
        }

        IEnumerator Start(string race)
        {
            MatchLaunch.StartSkirmish(new SkirmishSetup { Layout = MapLayout.Badlands, Seed = 3, PlayerRace = race, RivalRace = "human", HouseRules = "stream" });
            yield return null;
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>(); hud = Object.FindAnyObjectByType<HudController>(); placement = Object.FindAnyObjectByType<PlacementController>();
            doc = hud.GetComponent<UIDocument>();
            s = runner.Match.State; d = runner.Match.Defs; me = runner.HumanPlayer;
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1366, 768, "arrive"); // the words stand where the screen has them
            Object.FindAnyObjectByType<RtsCamera>().LookAt(WorldSpace.TileCenter(s.Map.TownHalls[me]), 30f);
            yield return PointAt(new Vector2(850f, 20f));
            yield return Frames(30);
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        IEnumerator PointAt(Vector2 at)
        {
            var mouse = Mouse.current ?? InputSystem.AddDevice<Mouse>();
            if (!mouse.enabled) InputSystem.EnableDevice(mouse);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
            yield return Frames(5);
        }

        IEnumerator Both(string name) { yield return CoreHudTest.Shot(doc, name, 1366, 768); yield return CoreHudTest.Shot(doc, name, 1920, 1080); }

        List<string> Shown() { return d.buildings.Select(b => b.id).Where(id => hud.Root.Q("build-" + id) != null && HudOverlapTest.Shown(hud.Root.Q("build-" + id))).ToList(); }

        [UnityTest, Timeout(500000)]
        public IEnumerator TheBarGrowsWithTheTown()
        {
            yield return Start("human");
            var words = new[] { "", "More when your first five buildings stand", "More when the gates open", "More at Town Hall 2", "More at Town Hall 3" };
            var minutes = new[] { 0, 5, 7, 13, 23 };
            for (int k = 0; k < minutes.Length; k++)
            {
                runner.DebugBotPlaysHuman = true;
                runner.DebugFastForward(minutes[k] * 600 - s.Tick);
                runner.DebugBotPlaysHuman = false;
                Assert.AreEqual(Winner.None, s.Winner);
                s.Tech.Players[me].HallTier = Mathf.Max(1, k - 1); // the plan's town, whatever the computer bought
                BuildBoardHud.SetOpen(false);
                yield return SimWait.Ticks(runner, 3);
                var all = new List<string>();
                for (int t = 0; t < 3; t++)
                {
                    hud.BuildBar.SelectTab(t);
                    yield return Frames(20);
                    var here = Shown();
                    all.AddRange(here);
                    var wide = here.Select(id => Mathf.Round(hud.Root.Q("build-" + id).worldBound.width)).Distinct().ToList();
                    Debug.Log("arrive minute " + minutes[k] + " tab " + t + ": " + string.Join(" ", here) + " width " + string.Join("/", wide) + " | " + hud.Root.Q<Label>("build-more").text);
                    if (here.Count > 0) Assert.LessOrEqual(wide.Max() - wide.Min(), 2f, "one width, but for the pixel a full tab rounds to");
                    CollectionAssert.Contains(words, hud.Root.Q<Label>("build-more").text);
                    if (t == 0) yield return Both("arrive-bar-minute-" + minutes[k]);
                    else yield return CoreHudTest.Shot(doc, "arrive-bar-minute-" + minutes[k] + "-tab-" + t, 1366, 768);
                }
                CollectionAssert.AreEquivalent(d.buildings.Where((b, i) => Stream.MayBuild(s, d, i, me) && !StreamPlaces.AtCap(s, d, me, i)).Select(b => b.id), all, "minute " + minutes[k]);
                bool news = Enumerable.Range(0, EventFeed.Current.Count).Any(i => EventFeed.Current.TextOf(i).StartsWith("You can now build: "));
                Assert.AreEqual(k > 0, news, "said in the list when something opens");
                if (k == 0) CollectionAssert.AreEquivalent(d.houseRules.stream.opens.start, all);
            }
            hud.BuildBar.SelectTab(0);
            yield return Frames(3);
            Assert.IsTrue(HudOverlapTest.Shown(hud.Root.Q("build-teslaworkshop").Q(className: "build-button__new")), "a fresh card says New");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheCardsSayWhatABuildingDoesInFiveLines()
        {
            yield return Start("human");
            foreach (var id in d.houseRules.stream.buildings) BuildBoard.OpenNow(s, d, me, id);
            s.Players[me].Wood = s.Players[me].Gold = 5000000;
            yield return SimWait.Ticks(runner, 3);
            foreach (var id in new[] { "homestead", "sheriff", "market", "saloon", "bathhouse", "watchtower" })
            {
                var about = BuildBoard.About(d, id);
                hud.BuildBar.SelectTab(about.tab == "makes" ? 0 : about.tab == "helps" ? 1 : 2);
                yield return Frames(5);
                var card = GameCards.ForBuilding(s, d, me, DefIndex.Building(d, id));
                HoverCard.Show(hud.Root.Q("build-" + id), () => card);
                yield return Frames(10);
                StringAssert.Contains(about.does, card.AllText()); StringAssert.Contains(about.use, card.AllText());
                Assert.LessOrEqual(card.AllText().Split('\n').Length, 5, card.AllText());
                Assert.LessOrEqual(card.BesideIcons.Count, 2);
                yield return Both("arrive-card-" + id);
                HoverCard.Hide();
            }
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator PlacingSaysHowAndWhyNotAndDarkensTheGroundOutside()
        {
            yield return Start("human");
            s.Players[me].Wood = s.Players[me].Gold = 5000000;
            yield return PointAt(new Vector2(700f, 400f));
            yield return Frames(40);
            yield return CoreHudTest.Shot(doc, "arrive-placing-0-before", 1366, 768);
            int house = DefIndex.Building(d, "house");
            placement.Begin(house);
            var over = hud.Root.Q("build-house").worldBound.center * (768f / hud.Root.worldBound.height);
            yield return PointAt(new Vector2(over.x, 768f - over.y));
            var words = hud.Root.Q<Label>("placement-reason");
            Assert.IsTrue(HudOverlapTest.Shown(words), "at once, still over the bar");
            Assert.AreEqual(PlacingText.Hint, words.text);
            yield return CoreHudTest.Shot(doc, "arrive-placing-1-taken", 1366, 768);

            var hall = s.Map.TownHalls[me];
            TilePos Find(System.Func<PlacementResult, TilePos, bool> ok)
            {
                for (int r = 3; r < 40; r++)
                    for (int y = -r; y <= r; y++)
                        for (int x = -r; x <= r; x++)
                        {
                            var at = new TilePos(hall.X + x, hall.Y + y);
                            var p = Camera.main.WorldToScreenPoint(new Vector3(at.X + 1f, 0f, at.Y + 1f));
                            if (p.x < 300f || p.x > 1000f || p.y < 200f || p.y > 640f) continue;
                            if (ok(Placement.Validate(s, d, me, house, at), at)) return at;
                        }
                Assert.Fail("no such spot on the screen");
                return hall;
            }
            IEnumerator At(TilePos at) { yield return PointAt(Camera.main.WorldToScreenPoint(new Vector3(at.X + 1f, 0f, at.Y + 1f))); }
            yield return At(Find((r, at) => r == PlacementResult.Ok));
            StringAssert.Contains(PlacingText.Hint, words.text);
            yield return CoreHudTest.Shot(doc, "arrive-placing-2-good", 1366, 768);
            yield return At(Find((r, at) => r == PlacementResult.WrongTerrain && s.Map.At(at.X, at.Y) == Sim.Terrain.Forest));
            Assert.AreEqual("Too close to the trees. Put it beside them.", words.text);
            yield return CoreHudTest.Shot(doc, "arrive-placing-3-trees", 1366, 768);
            Object.FindAnyObjectByType<RtsCamera>().LookAt(WorldSpace.TileCenter(new TilePos(hall.X, hall.Y + 14)), 40f);
            yield return Frames(40);
            yield return At(Find((r, at) => r == PlacementResult.OutOfZone));
            StringAssert.StartsWith("Too far out", words.text);
            yield return CoreHudTest.Shot(doc, "arrive-placing-4-outside", 1366, 768);
            placement.Cancel();
            yield return Frames(40);
            Assert.IsFalse(HudOverlapTest.Shown(words));
        }
    }
}
#endif
