using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// What looked wrong to new players answers for itself, where they already look: an army that stands, empty trails, whose
    /// hero it is, the build bar under a building's card, their Town Hall, the Ruckus. Pictures: answers-*.
    /// </summary>
    public class MatchAnswersTest
    {
        readonly CoreHudTest core = new CoreHudTest();
        MatchRunner runner;
        HudController hud;
        VisualElement root;
        UIDocument doc;
        RtsCamera rig;
        MatchState s;
        GameDefs d;
        int me, them;
        InputSettings.BackgroundBehavior keptBackground;
        InputSettings.EditorInputBehaviorInPlayMode keptEditor;

        [SetUp]
        public void Before()
        {
            core.ForgetSetupPicks();
            var i = InputSystem.settings; // a batch run has no focused game view; let the keyboard through anyway
            keptBackground = i.backgroundBehavior; keptEditor = i.editorInputBehaviorInPlayMode;
            i.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            i.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        }

        [TearDown]
        public void PutThingsBack()
        {
            core.PutThingsBack();
            FogOfWar.Force = null;
            StreamHud.FirstMatch = false;
            InputSystem.settings.backgroundBehavior = keptBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = keptEditor;
        }

        // A town with soldier buildings, held: the test passes the time by hand.
        IEnumerator Begin(int ticks = 2100)
        {
            FogOfWar.Force = false;
            yield return CoreHudTest.StartCoreGame();
            Find();
            runner.DebugBotPlaysHuman = true;
            if (ticks > 0) runner.DebugFastForward(ticks);
            runner.DebugBotPlaysHuman = false;
            runner.Paused = true;
            for (int f = 0; f < 4; f++) yield return null;
        }

        void Find()
        {
            runner = Object.FindAnyObjectByType<MatchRunner>(); hud = Object.FindAnyObjectByType<HudController>(); rig = Object.FindAnyObjectByType<RtsCamera>();
            root = hud.Root; doc = hud.GetComponent<UIDocument>();
            s = runner.Match.State; d = runner.Match.Defs; me = runner.HumanPlayer; them = Sides.Rival(s, me);
        }

        string Row { get { return root.Q<Label>("next-step-text").text; } }
        Button RowButton { get { return root.Q<Button>("next-step-do"); } }
        string Press { get { return RowButton.ClassListContains("hidden") ? "" : RowButton.text; } }
        string Line { get { return root.Q<Label>("trail-line").text; } }
        static IEnumerable<string> Log { get { return Enumerable.Range(0, EventFeed.Current.Count).Select(i => EventFeed.Current.TextOf(i)); } }

        IEnumerator Pass(int ticks)
        {
            for (int left = ticks; left > 0; left -= 10) { s.Tick += Mathf.Min(10, left); yield return null; yield return null; }
        }

        // Soldiers put there by hand are drawn once the match has run a moment, and the small map looks a few times a second.
        IEnumerator Drawn()
        {
            runner.Paused = false;
            yield return SimWait.Ticks(runner, 3);
            runner.Paused = true;
            for (float until = Time.realtimeSinceStartup + 0.6f; Time.realtimeSinceStartup < until;) yield return null;
        }

        IEnumerator Both(string name, System.Action look = null)
        {
            yield return CoreHudTest.Shot(doc, name, 1366, 768, look);
            yield return CoreHudTest.Shot(doc, name, 1920, 1080, look);
        }

        static IEnumerator Type(Key key)
        {
            var keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            if (!keyboard.enabled) InputSystem.EnableDevice(keyboard);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null; yield return null;
        }

        List<Sim.Unit> Troop(int n, Vec2i at, int lane)
        {
            var list = new List<Sim.Unit>();
            for (int i = 0; i < n; i++)
            {
                var u = Soldiers.Field(s, d, me, 0, DefIndex.Unit(d, "deputy"), lane, 1, new TilePos(at.X / Geo.Tile, at.Y / Geo.Tile), 0, 0, 0);
                u.Pos = new Vec2i(at.X + i % 6 * 500, at.Y + i / 6 * 500);
                list.Add(u);
            }
            return list;
        }

        // ---- The bar under a building's card ----

        [UnityTest, Timeout(400000)]
        public IEnumerator AKeyForATabClosesTheCardAndShowsTheTab()
        {
            yield return Begin();
            var place = Object.FindAnyObjectByType<PlacementController>();
            var card = root.Q("info-card");
            var house = s.Buildings.First(b => b.Owner == me && d.buildings[b.Def].id == "house");
            rig.LookAt(WorldSpace.TileCenter(s.Map.TownHalls[me]), 26f);
            runner.Paused = false;
            foreach (var key in new[] { Key.F3, Key.F3, Key.F2 }) // another tab, the same again, and one more
            {
                place.Select(house.Id);
                yield return null; yield return null;
                Assert.IsTrue(HudOverlapTest.Shown(card), "the building's card stands over the bar");
                if (key == Key.F2) yield return Both("answers-house");
                int wood = s.Players[me].Wood = s.Players[me].Gold = 2000000;
                yield return Type(Key.Digit1);
                Assert.IsFalse(place.Active, "a digit under the card does nothing");
                Assert.AreEqual(house.Id, place.SelectedBuildingId);
                yield return Type(key);
                Assert.AreEqual(0, place.SelectedBuildingId, key + " closes the card");
                yield return null;
                Assert.IsFalse(HudOverlapTest.Shown(card));
                var tab = root.Query<Button>().ToList().Where(b => b.name != null && b.name.StartsWith("build-tab-")).ElementAt(key - Key.F1);
                Assert.IsTrue(HudOverlapTest.Shown(tab) && tab.ClassListContains("current"), "and shows its tab");
            }
            yield return Type(Key.F3);
            yield return Both("answers-house-f3");
        }

        // ---- Whose hero ----

        [UnityTest, Timeout(400000)]
        public IEnumerator ALineAboutAHeroSaysWhose()
        {
            yield return Begin();
            // The same five heroes on both sides.
            for (int slot = 0; slot < s.TeamSize; slot++) Teams.At(s, them, slot).Def = Teams.At(s, me, slot).Def;
            HeroState mine = Teams.At(s, me, 0), theirs = Teams.At(s, them, 0);
            foreach (var h in new[] { mine, theirs })
            {
                s.Morale.Chat.Add(new ChatEntry { Tick = s.Tick, Player = h.Owner, Hero = 0, Event = ChatEvent.TowerTaken, Item = -1, Building = -1, Unit = -1, Lane = 0, Other = -1, Number = -1 });
                s.Shop.Add(new ShopEvent { Tick = s.Tick, Player = h.Owner, Hero = 0, Kind = ShopEventKind.SignatureFull, Count = 0 });
                s.Shop.Add(new ShopEvent { Tick = s.Tick, Player = h.Owner, Hero = 0, Kind = ShopEventKind.Delivered, Count = 2, HeroMask = 3 });
            }
            mine.Level++; theirs.Level++;
            yield return Pass(1);
            foreach (var h in new[] { mine, theirs }) h.UnitId = 0;
            yield return Pass(1);
            string name = HudArt.ShortName(MatchEvents.HeroName(d, mine.Def));
            var lines = Log.Concat(new[] { SupplyMoment.LastSignature }).ToList();
            Assert.IsTrue(lines.Any(l => l.StartsWith("Your " + name + " is down")), string.Join(" / ", lines));
            Assert.IsTrue(lines.Any(l => l.StartsWith("Their " + name + " is down")));
            Assert.IsTrue(lines.Any(l => l.StartsWith("Their " + name + ": ")), "their signature");
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                string n = Regex.Escape(HudArt.ShortName(MatchEvents.HeroName(d, Teams.At(s, me, slot).Def)));
                foreach (var l in lines) Assert.IsFalse(Regex.IsMatch(l, "(?<!([Yy]our|[Tt]heir|ally's) )\\b" + n + "\\b"), "a bare name: " + l);
            }
        }

        // ---- The trail control ----

        [UnityTest, Timeout(400000)]
        public IEnumerator OneTrailForAllNamesTheTrailsThatGetNobody()
        {
            yield return Begin();
            var strip = root.Q(StreamControls.StripName);
            var label = root.Q<Label>("trail-line");
            var north = root.Q<Button>("trail-all-0");
            yield return CoreHudTest.Shot(doc, "answers-press-before", 1366, 768);
            float up = root.worldBound.yMax - north.worldBound.yMin;
            runner.Paused = false;
            yield return SimWait.Ticks(runner, 12); // the buttons wake with the next look at them
            CoreHudTest.Click(north);
            yield return SimWait.Ticks(runner, 8);
            runner.Paused = true;
            string to = AgeOfVillages.Sim.Stream.StartTower(s, d, me, 0) == null ? "New soldiers go North." : "New soldiers start at your North tower.";
            Assert.AreEqual(to + " None for Middle and South now.", Line);
            yield return Both("answers-press", () =>
            {
                Assert.LessOrEqual(label.MeasureTextSize(label.text, label.contentRect.width, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined).y, label.contentRect.height + 1f, "it fits");
                Assert.AreEqual(up, root.worldBound.yMax - north.worldBound.yMin, 1f, "no button moves");
            });
            // The longest it says.
            label.text = "New soldiers start at your Middle tower. None for North and South now.";
            yield return CoreHudTest.Shot(doc, "answers-press-longest", 1366, 768, () =>
                Assert.LessOrEqual(label.MeasureTextSize(label.text, label.contentRect.width, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined).y, label.contentRect.height + 1f, "the longest fits"));

            // How far they have come: the two numbers are the button's.
            var gate = Lanes.NextEnemyStructure(s, d, me, 0);
            Troop(9, new Vec2i(gate.Origin.X * Geo.Tile, gate.Origin.Y * Geo.Tile), 0);
            yield return Pass(90);
            var far = Regex.Match(Line, "^([0-9]+) on the way to North, ([0-9]+) at the front\\.");
            Assert.IsTrue(far.Success, Line);
            Assert.GreaterOrEqual(int.Parse(far.Groups[2].Value), 9);
            Assert.AreEqual(int.Parse(root.Q<Label>("trail-count-0").text), int.Parse(far.Groups[1].Value) + int.Parse(far.Groups[2].Value));
            StringAssert.StartsWith(far.Value, north.tooltip);
            yield return Both("answers-way");

            runner.Paused = false;
            yield return SimWait.Ticks(runner, 12); // the buttons wake with the next look at them
            CoreHudTest.Click(root.Q<Button>("trail-all-3"));
            yield return SimWait.Ticks(runner, 8);
            runner.Paused = true;
            Assert.AreEqual("New soldiers take every trail in turn.", Line, "all three: none goes without");
        }

        // ---- An army that stands ----

        [UnityTest, Timeout(600000)]
        public IEnumerator AStoppedArmySaysWhyAndWhatHelps()
        {
            yield return Begin();
            s.Units.RemoveAll(u => !u.IsHero);
            s.Weather = null;
            foreach (var h in s.Heroes) if (HeroSystem.HeroUnit(s, h) != null) HeroSystem.HeroUnit(s, h).Pos = Geo.TileCenter(s.Map.TownHalls[h.Owner]);
            var gate = Lanes.NextEnemyStructure(s, d, me, 1);
            var at = Geo.TileCenter(new TilePos(gate.Origin.X, gate.Origin.Y));
            var before = new Vec2i(at.X + (Geo.TileCenter(s.Map.TownHalls[me]).X > at.X ? 3000 : -5000), at.Y + (Geo.TileCenter(s.Map.TownHalls[me]).Y > at.Y ? 3000 : -5000));
            var posts = StreamOrders.SoldierBuildings(s, me);
            Assert.IsNotEmpty(posts, "a soldier building stands");
            void SendAll(int lane) { foreach (var p in s.HouseRules.Posts) if (posts.Contains(p.Building)) p.Lane = lane; }

            // Three heroes hold it, and not everybody goes there: more soldiers help.
            SendAll(0);
            Troop(24, before, 1);
            yield return Drawn();
            s.Weather = null;
            for (int slot = 0; slot < 3; slot++) HeroSystem.HeroUnit(s, Teams.At(s, them, slot)).Pos = new Vec2i(at.X + slot * 900, at.Y);
            yield return Pass(400);
            StringAssert.DoesNotContain("stopped", Row, "not before 45 seconds");
            yield return Pass(120);
            Assert.AreEqual("Your soldiers are stopped at their Middle tower: three heroes hold it.", Row);
            Assert.AreEqual("All to Middle", Press);
            rig.LookAt(WorldSpace.FromMilli(at), 24f);
            for (int f = 0; f < 60; f++) yield return null;
            yield return Both("answers-stopped");

            // The tower loses health: they move on, and nothing is said for three minutes about this trail.
            gate.Hp -= 5;
            yield return Pass(1);
            StringAssert.DoesNotContain("stopped", Row, "moving on: silence");
            yield return Pass(1200);
            StringAssert.DoesNotContain("stopped", Row, "once in three minutes");

            // Everybody goes there already and no hero stands there: the tower shoots farther, a building beats it.
            SendAll(1);
            for (int slot = 0; slot < 3; slot++) HeroSystem.HeroUnit(s, Teams.At(s, them, slot)).Pos = Geo.TileCenter(s.Map.TownHalls[them]);
            for (int i = 0; i < 130 && !Row.Contains("stopped"); i++) yield return Pass(10);
            Assert.AreEqual("Your soldiers are stopped at their Middle tower: it shoots farther than they do.", Row, string.Join(" / ", Log));
            Assert.IsNotEmpty(Press);
            CoreHudTest.Click(RowButton);
            var place = Object.FindAnyObjectByType<PlacementController>();
            Assert.IsTrue(!place.InputBlocked || !place.Active);

            // Nothing outranged, mud: when it dries.
            gate.Hp -= 5;
            yield return Pass(1);
            s.Weather = WeatherSystem.List(d).First(w => w.moveSpeedPercent < 0);
            for (int i = 0; i < s.Units.Count; i++) if (s.Units[i].Owner == me && !s.Units[i].IsHero) s.Units[i].Def = DefIndex.Unit(d, "fieldcannon");
            for (int i = 0; i < 500 && !Row.Contains("mud"); i++) yield return Pass(10);
            StringAssert.IsMatch("^Your soldiers are stopped at their Middle tower: the mud slows them\\. The mud dries at [0-9]+:[0-9][0-9]\\.$", Row);
            Assert.AreEqual("", Press, "nothing to press");

            // The own town first.
            var own = s.Buildings.First(b => b.Owner == me && b.Lane == 1 && d.buildings[b.Def].laneTier == 1);
            own.Hp -= TownTech.MaxHp(s, d, own) / 10;
            yield return Pass(1);
            Assert.AreEqual("Your Middle tower is under attack", Row);
        }

        // ---- Their Town Hall ----

        [UnityTest, Timeout(400000)]
        public IEnumerator TheirTownHallIsMarkedWhileYourSoldiersAreInTheirTown()
        {
            yield return Begin();
            var hall = s.Buildings.First(b => b.Owner == them && d.buildings[b.Def].id == "townhall");
            var mark = root.Q("minimap-hall-" + them);
            GameObject Flag() { return runner.transform.Cast<Transform>().Where(t => t.name == "Spot flag" && t.gameObject.activeSelf && (t.position - WorldSpace.FootprintCenter(hall.Origin, 4, 4)).magnitude < 8f && t.position.y > 2f).Select(t => t.gameObject).FirstOrDefault(); }
            rig.LookAt(WorldSpace.TileCenter(s.Map.TownHalls[them]), 26f);
            yield return Pass(10);
            Assert.AreEqual(0, HouseRulesHud.MarkedHall);
            Assert.IsNull(Flag());
            yield return CoreHudTest.Shot(doc, "answers-hall-before", 1366, 768);
            var troop = Troop(6, new Vec2i(Defence.HallCentre(s, d, them).X + 5000, Defence.HallCentre(s, d, them).Y + 5000), 1);
            yield return Pass(10);
            Assert.AreEqual(hall.Id, HouseRulesHud.MarkedHall);
            yield return Drawn();
            Assert.IsTrue(mark.ClassListContains("minimap__hall--flag"));
            Assert.IsNotNull(Flag(), "a flag over it");
            Assert.AreEqual("Burn their Town Hall to win. Tents do not count.", Row);
            yield return Both("answers-hall");
            s.Units.RemoveAll(troop.Contains);
            yield return Pass(10);
            Assert.AreEqual(0, HouseRulesHud.MarkedHall, "it goes with the soldiers");
            Assert.IsNull(Flag());
            yield return Drawn();
            Assert.IsFalse(mark.ClassListContains("minimap__hall--flag"));
        }

        // ---- The row: a first match, the glow, and how much is said ----

        [UnityTest, Timeout(600000)]
        public IEnumerator AFirstMatchSaysOnceThatHeroesChooseAndNeverMoreThanAMessageAMinute()
        {
            StreamHud.FirstMatch = true;
            yield return Begin(600);
            var others = new List<int>(); var glow = new List<string>();
            string row = "", own = "Your heroes choose for themselves. Help with soldiers and gear.";
            var gate = Lanes.NextEnemyStructure(s, d, me, 1);
            for (int t = 0; t < 600; t++)
            {
                if (s.Tick == 2400) Troop(20, Geo.TileCenter(gate.Origin), 1);
                if (s.Tick == 3600) Troop(4, new Vec2i(Defence.HallCentre(s, d, them).X + 5000, Defence.HallCentre(s, d, them).Y + 5000), 0);
                yield return Pass(10);
                if (RowButton.ClassListContains("next-step__do--glow") && (glow.Count == 0 || glow.Last() != Press)) glow.Add(Press);
                if (Row == row) continue;
                row = Row;
                if (row == own || row.Contains("stopped") || row.StartsWith("Burn") || row.StartsWith("Enemies")) others.Add(s.Tick);
            }
            Assert.AreEqual(1, Log.Count(l => l == own), "said once");
            Assert.IsTrue(Log.Any(l => l.Contains("are stopped at their Middle tower")) && Log.Any(l => l.StartsWith("Burn their Town Hall")), string.Join(" / ", Log));
            foreach (int from in others) Assert.LessOrEqual(others.Count(t => t >= from && t < from + 600), 2, string.Join(", ", others));
            CollectionAssert.AllItemsAreUnique(glow, "a button glows once");
        }

        // ---- The Ruckus ----

        [UnityTest, Timeout(600000)]
        public IEnumerator TheRuckusComesWithTheFirstBlowAndOnlyForOrcs([Values("orc", "human", "elf")] string race)
        {
            MatchLaunch.StartSkirmish(new SkirmishSetup { Layout = MapLayout.Badlands, Seed = 3, PlayerRace = race, RivalRace = "human" });
            yield return null;
            yield return SimWait.SceneStarted();
            Find();
            var row = root.Q(RuckusHud.RowName);
            Assert.IsFalse(HudOverlapTest.Shown(row), "nothing while it is empty");
            if (race != "orc") yield break;
            runner.Paused = true;
            s.Peoples.Ruckus.Meter[me] = d.houseRules.stream.ruckus.gainPerHit;
            yield return Pass(1);
            Assert.IsTrue(HudOverlapTest.Shown(row), "one blow");
            s.Peoples.Ruckus.Meter[me] = 60000;
            yield return Pass(1);
            yield return Both("answers-ruckus");
            var words = row.Q("ruckus-words").worldBound; var fill = row.Q("ruckus-fill").worldBound;
            Assert.LessOrEqual(words.yMax, fill.yMin + 4f, "the heading stands over its bar");
            var r = d.houseRules.stream.ruckus;
            Assert.AreEqual("Every blow your side gives or takes fills it. Full: your buildings send soldiers " + (r.roarWaitPercent == 50 ? "twice" : 100f / r.roarWaitPercent + " times") + " as fast for " + r.roarTicks / 10 + " seconds.", RuckusHud.Hover(r));
            s.Peoples.Ruckus.Meter[me] = 0;
            yield return Pass(120);
            Assert.IsFalse(HudOverlapTest.Shown(row), "empty again: gone");
        }
    }
}
