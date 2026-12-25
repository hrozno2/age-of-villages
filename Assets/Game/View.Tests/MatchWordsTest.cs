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
using Stream = AgeOfVillages.Sim.Stream;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// What two players of a whole first match could not read on 24 December: what a trail button does, who steers whom, what
    /// a building or a level needs first, what a feast gives, how fast the match runs and how it is won. Laid out at 1366x768;
    /// pictures "match-*" beside CoreHudTest's.
    /// </summary>
    public class MatchWordsTest
    {
        readonly CoreHudTest core = new CoreHudTest();
        readonly List<string> problems = new List<string>();
        InputSettings.BackgroundBehavior background;
        InputSettings.EditorInputBehaviorInPlayMode editor;
        PanelSettings settings;
        RenderTexture small;

        [SetUp]
        public void Prepare()
        {
            core.ForgetSetupPicks();
            problems.Clear();
            var st = InputSystem.settings;
            background = st.backgroundBehavior; editor = st.editorInputBehaviorInPlayMode;
            st.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            st.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        }

        [TearDown]
        public void PutThingsBack()
        {
            if (settings != null) settings.targetTexture = null;
            if (small != null) { small.Release(); Object.Destroy(small); }
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = editor;
            StreamBoard.SetOpen(false);
            BuildBoardHud.SetOpen(false);
            core.PutThingsBack();
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        static int Said(string part) { return Enumerable.Range(0, EventFeed.Current.Count).Count(i => EventFeed.Current.TextOf(i).Contains(part)); }

        static IEnumerator Mouse(Vector2 at, params int[] buttons)
        {
            var mouse = UnityEngine.InputSystem.Mouse.current ?? InputSystem.AddDevice<Mouse>();
            if (!mouse.enabled) InputSystem.EnableDevice(mouse);
            foreach (int b in buttons)
            {
                InputSystem.QueueStateEvent(mouse, new MouseState { position = at, buttons = (ushort)b });
                yield return null; yield return null;
            }
        }

        // A picture, then the small screen again: every width below is measured on it.
        IEnumerator Shot(UIDocument doc, string name)
        {
            yield return CoreHudTest.Shot(doc, "match-" + name, 1366, 768);
            settings.targetTexture = small;
            yield return Frames(3);
        }

        // Kept to the end of the test, and in Unity's log in case the test stops before.
        void Problem(string text) { problems.Add(text); Debug.Log("problem: " + text); }

        // Every word shown in here can be read: 13 px or more, nothing cut off, and inside its button.
        void Reads(VisualElement part, string className = null)
        {
            var words = part.Query<TextElement>(className: className).ToList().Where(l => !string.IsNullOrEmpty(l.text) && HudOverlapTest.Shown(l)).ToList();
            if (words.Count == 0) Problem("no words in " + part.name + " " + className);
            foreach (var l in words)
            {
                if (l.resolvedStyle.fontSize < 12.9f) Problem(l.text + " is " + l.resolvedStyle.fontSize + " px");
                bool wraps = l.resolvedStyle.whiteSpace == WhiteSpace.Normal;
                var need = l.MeasureTextSize(l.text, wraps ? l.contentRect.width : 0f, wraps ? VisualElement.MeasureMode.AtMost : VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
                if (need.x > l.contentRect.width + 1f || (wraps && need.y > l.contentRect.height + 1f)) Problem(l.text + " needs " + need + " and has " + l.contentRect.size);
                var round = l.GetFirstAncestorOfType<Button>();
                if (round != null && l.worldBound.xMax > round.worldBound.xMax + 0.5f) Problem(l.text + " sticks out of " + round.name);
            }
        }

        [Test]
        public void TheMenuSpeaksOfTrails() { StringAssert.DoesNotContain(" lane", Resources.Load<TextAsset>("menu").text); }

        [UnityTest, Timeout(500000)]
        public IEnumerator EveryClickIsAnsweredAndEveryCardSaysWhatItNeeds()
        {
            yield return CoreHudTest.StartCoreGame();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var m = runner.Match; var s = m.State; var d = m.Defs; int me = runner.HumanPlayer;
            var p = s.Players[me];
            var hud = Object.FindAnyObjectByType<HudController>();
            var root = hud.Root;
            var doc = hud.GetComponent<UIDocument>();
            var place = Object.FindAnyObjectByType<PlacementController>();
            var rig = Object.FindAnyObjectByType<RtsCamera>();
            settings = doc.panelSettings;
            small = new RenderTexture(1366, 768, 24, RenderTextureFormat.ARGB32);
            rig.LookAt(WorldSpace.FromMilli(Geo.TileCenter(s.Map.TownHalls[me])), 26f);
            yield return SimWait.Ticks(runner, 10);
            yield return Frames(30);

            // Nobody is steered: a right-click on the land or the small map says so, once; one that drops the building in hand does not.
            var land = new Vector2(Screen.width * 0.5f, Screen.height * 0.6f);
            place.Begin(DefIndex.Building(d, "house"));
            yield return Mouse(land, 0, 2, 0);
            Assert.IsFalse(place.Active);
            Assert.AreEqual(0, Said("You do not steer"));
            yield return Mouse(land, 2, 0);
            Assert.AreEqual(1, Said("You do not steer soldiers or heroes: pick the soldiers' trail at the bottom right"));
            yield return Mouse(land, 2, 0);
            var map = root.Q("minimap-map");
            using (var e = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, button = 1, mousePosition = map.worldBound.center })) { e.target = map; map.SendEvent(e); }
            yield return null;
            Assert.AreEqual(1, Said("You do not steer"), "once a match");
            settings.targetTexture = small;
            yield return Frames(6);

            // The stocks stand furthest right at the start: the window under the food, with the Feast in it, still ends on the screen.
            var window = root.Q("bar-trade-food");
            CoreHudTest.PointAt(root, window.parent.worldBound.center);
            yield return Frames(4);
            Reads(window);
            if (window.worldBound.xMax > root.panel.visualTree.layout.width) Problem("the food window leaves the screen");
            Assert.AreEqual("Buy", root.Q("bar-buy-food").Q<Label>().text, "greyed without a Marketplace, but not without a word");
            yield return Shot(doc, "food-start");
            CoreHudTest.PointAt(root, Vector2.zero);

            // No hero's sidequest: the card that says "on the board" is left out where the town's plan is not counted.
            Assert.IsNull(TownPlanLines.QuestCard(s, d, Teams.At(s, me, 0)));

            // One first soldier building is free, so its four cards say "First one free" until it is used.
            string Price(int def) { return root.Q("build-" + d.buildings[def].id).Q<Label>(className: "cost__amount").text; }
            var free = hud.BuildBar.ButtonDefs.Where(x => Stream.NextIsFree(s, d, me, x)).ToList();
            Assert.GreaterOrEqual(free.Count, 4);
            foreach (int def in free) Assert.AreEqual("First one free", Price(def));
            hud.BuildBar.SelectTab(2);
            yield return Frames(6);
            Reads(root.Q("build-buttons"));
            yield return Shot(doc, "military");
            int sheriff = DefIndex.Building(d, "sheriff");
            Assert.IsTrue(TownForeman.FirstSite(s, d, me, sheriff, s.Map.TownHalls[me], 3, 30, out TilePos at));
            runner.Enqueue(new PlaceBuilding { Player = me, Def = sheriff, Origin = at });
            yield return SimWait.Ticks(runner, 3);
            foreach (int def in free)
            {
                FactionSystem.BuildingCost(s, d, me, def, out int wood, out _);
                Assert.Greater(wood, 0);
                Assert.AreEqual(wood.ToString(), Price(def), d.buildings[def].id);
            }

            // The shop waits for people: Houses only while there is no room for them. The later warning says the same, with its button.
            string Warning()
            {
                int tick = s.Tick, wood = p.Wood, gold = p.Gold;
                var theirs = Teams.At(s, Sides.Rival(s, me), 0).Items;
                s.Tick = 36000; p.Wood = p.Gold = 0; theirs.Add(0); // direct test writes, taken back before the next tick
                HeroPrompt.Current.Refresh();
                string words = HeroPrompt.Text + "|" + HeroPrompt.FixText;
                s.Tick = tick; p.Wood = wood; p.Gold = gold; theirs.RemoveAt(theirs.Count - 1);
                HeroPrompt.Current.Refresh();
                return words;
            }
            place.Select(ShopSystem.BuildingOf(s, me).Id);
            yield return Frames(8);
            StringAssert.EndsWith(" Build Houses.", root.Q<Label>("shop-status").text);
            Assert.AreEqual("Your heroes have no items yet; theirs have 1. The Hero Shop opens when your town has 12 people (now " + p.Population + "). Build Houses.|House", Warning());
            HudOverlapTest.Put(m, "house"); // direct test write
            yield return SimWait.Ticks(runner, 12);
            StringAssert.StartsWith("Opens when your town has 12 people (now ", root.Q<Label>("shop-status").text);
            StringAssert.DoesNotContain("Houses", root.Q<Label>("shop-status").text);
            StringAssert.EndsWith(" people (now " + p.Population + ").|", Warning());
            place.Select(0);

            // The play style's name fits its button, whichever it is; the small bonuses say what does not count.
            BuildBoardHud.SetOpen(true);
            yield return Frames(8);
            StringAssert.Contains("(Houses and walls do not count)", root.Q<Label>("build-board-points").text);
            Reads(root.Q("build-board"));
            yield return Shot(doc, "play-style");
            BuildBoardHud.SetOpen(false);
            runner.Paused = true;
            yield return Frames(3);
            var button = root.Q<Button>("build-board-button");
            var style = root.Q<Label>("build-board-button-sub");
            string was = style.text;
            foreach (var b in BuildBoard.Rules(d).builds.OrderBy(b => b.name == "Wagons That Blow Up"))
            {
                style.text = b.name;
                yield return Frames(2);
                Reads(button);
                if (style.worldBound.yMax > button.worldBound.yMax - 2f || button.Q<Label>(className: "bb-button__title").worldBound.yMin < button.worldBound.yMin) Problem(b.name + " spills over the Play Style button");
            }
            yield return Shot(doc, "play-style-button");
            style.text = was;
            runner.Paused = false;
            runner.Enqueue(new PickBuild { Player = me, Build = 0 });

            // "Put to work" says who works where now.
            var shop = ShopSystem.BuildingOf(s, me);
            ShopSystem.Of(s, me).AutoStaffed = true; // direct test writes: the shop has opened once, and its people were sent away
            shop.HandSet = true; shop.Assigned = 0;
            VisualElement idle = null;
            for (int i = 0; i < 40 && idle == null; i++)
            {
                runner.DebugFastForward(50);
                yield return Frames(3);
                idle = root.Query(className: "news").ToList().LastOrDefault(r => HudOverlapTest.Shown(r) && r.Q<Label>(className: "news__text").text.Contains("nothing to do"));
            }
            Assert.IsNotNull(idle, "people without work and a shop that waits for them");
            CoreHudTest.Click(idle.Q<Button>(className: "news__do"));
            yield return SimWait.Ticks(runner, 5);
            Assert.Greater(shop.Workers, 1);
            Assert.AreEqual(1, Said(shop.Workers + " people now work in the Hero Shop"));

            // The board: beside each lock what it waits for, and the University's rows only once one stands.
            p.Wood = p.Gold = 1000000; // direct test write: Put looks for a spot the purse can pay for
            HudOverlapTest.Put(m, "sheriff");
            p.Wood = p.Gold = 0;
            StreamBoard.ShowBuildings();
            yield return SimWait.Ticks(runner, 12);
            Assert.AreEqual("Town Hall level 1", root.Q<Label>("board-hall-name").text);
            StringAssert.StartsWith("Needs ", root.Q<Label>("board-hall-why").text);
            Assert.AreEqual("Town Hall level 2 (Town) first", root.Q<Label>("board-level-why").text);
            Assert.AreEqual("Needs Town Hall level 2 (Town)", GameCards.ForBuilding(s, d, me, DefIndex.Building(d, "university")).Blocked, "the level is said before the price");
            Reads(root.Q("town-board"));
            yield return Shot(doc, "board");
            CoreHudTest.Click(root.Q<Button>("board-tab-upgrades"));
            yield return SimWait.Ticks(runner, 12);
            Assert.IsFalse(HudOverlapTest.Shown(root.Q("board-university")));
            Assert.AreEqual("Build a University for more upgrades", root.Q<Label>("board-university-head").text);
            Reads(root.Q("town-board"));
            yield return Shot(doc, "upgrades");
            s.Tech.Players[me].HallTier = 2; // direct test write
            p.Wood = p.Gold = 3000000;
            var university = HudOverlapTest.Put(m, "university");
            yield return SimWait.Ticks(runner, 12);
            Assert.IsTrue(HudOverlapTest.Shown(root.Q("board-university")));
            Assert.AreEqual("University upgrades", root.Q<Label>("board-university-head").text);
            Reads(root.Q("town-board"));
            yield return Shot(doc, "upgrades-university");
            // The Buildings page with its longest words: the longest name, and the University's last upgrade behind a lock.
            var guns = HudOverlapTest.Put(m, "gunworks"); // direct test writes
            Stream.Placed(s, d, guns);
            for (int i = 0; i < d.houseRules.stream.upgrades.Count - 1; i++) s.HouseRules.Upgraded.Add(me * 1000 + i);
            p.Wood = p.Gold = 0;
            StreamBoard.ShowBuildings();
            yield return SimWait.Ticks(runner, 12);
            Reads(root.Q("town-board"));
            yield return Shot(doc, "board-university");
            // The University sends nobody: its upgrade stands where the others have their trail. The row it leaves has the next building's trail.
            bool On(string part, Building b) { return HudOverlapTest.Shown(root.Q("board-" + part + "-" + b.Id + (part == "trail" ? "-0" : ""))); }
            Assert.IsTrue(On("upgrade", university) && !On("trail", university), "the University's row");
            university.Hp = 0; // direct test write
            yield return SimWait.Ticks(runner, 12);
            Assert.IsTrue(On("trail", guns) && !On("upgrade", guns), "the row after it");
            StreamBoard.SetOpen(false);
            p.Wood = p.Gold = 3000000;

            // The Town Hall's buttons have names.
            place.Select(s.Buildings.Find(b => b.Id == s.Occupancy.BuildingAt(s.Map.TownHalls[me])).Id);
            yield return Frames(12);
            var names = root.Q("info-card").Query<Label>(className: "action-button__word").ToList().Where(HudOverlapTest.Shown).Select(l => l.text).ToList();
            CollectionAssert.IsSupersetOf(names, new[] { "Grow", "Wall" });
            Reads(root.Q("info-card"), "action-button__word");
            yield return Shot(doc, "hall");

            // The hall's level stands in full on its card while it grows, and among the stats.
            runner.Enqueue(new BuyHallTier { Player = me });
            yield return SimWait.Ticks(runner, 12);
            Reads(root.Q("info-card").Query<Label>().Where(l => l.text.StartsWith("Growing to Town Hall level 3 (Boomtown)")).First().parent);
            yield return Shot(doc, "hall-grows");
            place.Select(0);
            CoreHudTest.Click(root.Q<Button>(AdvancedStats.OpenButton));
            yield return Frames(8);
            Assert.AreEqual("Town Hall level 2 (Town)", root.Q<Label>("stats-hall").text);
            Reads(root.Q("stats-hall").parent);
            CoreHudTest.Click(root.Q<Button>(AdvancedStats.CloseButton));
            yield return Frames(3);

            // What a card needs is on it and under the pointer before it is placed.
            int electric = Enumerable.Range(0, d.buildings.Count).First(i => d.buildings[i].requiresPower && Stream.Offered(s, d, i, me));
            hud.BuildBar.SelectTab(2);
            yield return Frames(4);
            var card = root.Q("build-" + d.buildings[electric].id);
            HoverCard.Show(card, () => GameCards.ForBuilding(s, d, me, electric));
            yield return Frames(3);
            StringAssert.Contains("Electric: it works only with a Generator within 6 tiles (Economy)", HoverCard.Shown.AllText());
            yield return Shot(doc, "electric-card");
            HoverCard.Hide();
            p.Wood = p.Gold = 3000000;
            Assert.IsTrue(TownForeman.FirstSite(s, d, me, electric, s.Map.TownHalls[me], 3, 30, out TilePos spot));
            var middle = WorldSpace.FootprintCenter(spot, d.buildings[electric].width, d.buildings[electric].height);
            rig.LookAt(middle, 26f);
            yield return Frames(40);
            place.Begin(electric);
            settings.targetTexture = null;
            yield return Mouse(Camera.main.WorldToScreenPoint(middle), 0, 0, 0);
            Assert.AreEqual(PlacementResult.Ok, place.Result, "a free spot");
            StringAssert.Contains("No power here", place.Note);
            yield return Shot(doc, "no-power");
            settings.targetTexture = null;
            HudOverlapTest.Put(m, "generator").Origin = new TilePos(spot.X + 3, spot.Y); // direct test write: one beside it
            yield return Mouse(Camera.main.WorldToScreenPoint(middle), 0, 0);
            yield return SimWait.Ticks(runner, 12);
            StringAssert.DoesNotContain("No power here", place.Note);
            place.Cancel();
            settings.targetTexture = small;
            yield return Frames(6);

            // The food window's Feast says what the hall's own button says; a line when it starts, and one when it is over.
            p.Food = 1400000;
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual("Feast — 800 food: heroes +15% damage for 90 s", FeastButton.Text);
            CoreHudTest.PointAt(root, window.parent.worldBound.center);
            yield return Frames(4);
            Reads(window);
            yield return Shot(doc, "food");
            CoreHudTest.Click(root.Q<Button>(FeastButton.ButtonName));
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(1, Said("The feast is on: your heroes hit 15% harder and heal for 90 s"));
            StringAssert.StartsWith("Feasting ", FeastButton.Text);
            CoreHudTest.PointAt(root, Vector2.zero);
            runner.DebugFastForward(d.econ.helps.feastTicks);
            yield return SimWait.Ticks(runner, 2);
            Assert.AreEqual(1, Said("The feast is over"));

            // Double speed is said beside the clock and on the pause card.
            var clock = root.Q<Label>("score-clock");
            StringAssert.DoesNotContain("x", clock.text);
            CoreHudTest.Click(root.Q<Button>(MatchScreen.SpeedButton));
            yield return SimWait.Ticks(runner, 3);
            StringAssert.EndsWith(" 2x", clock.text);
            Reads(clock.parent);
            var end = Object.FindAnyObjectByType<EndScreen>();
            end.OpenMenu();
            yield return Frames(3);
            Assert.AreEqual("Paused (2x speed)", root.Q<Label>(className: "pause-card__title").text);
            Reads(root.Q(className: "pause-card"));
            yield return Shot(doc, "paused");
            clock.text = "23:55 2x"; // the longest it gets
            yield return Frames(3);
            Reads(clock.parent);
            end.Resume();
            runner.Fast = false;
            yield return SimWait.Ticks(runner, 3);
            StringAssert.DoesNotContain("x", clock.text);

            // Late in a match the tabs are full, whatever the play style of whatever people opened: the names still fit.
            s.Tech.Players[me].HallTier = TownTech.MaxTier(d); // direct test writes
            var builds = BuildBoard.Rules(d).builds;
            var mine = Enumerable.Range(0, builds.Count).Where(i => BuildBoard.Offers(s, d, me, i)).ToList();
            foreach (int i in Enumerable.Range(0, builds.Count).OrderBy(mine.Contains))
            {
                s.HouseRules.BoardPick[me] = i;
                yield return SimWait.Ticks(runner, 3);
                for (int t = 0; t < 5; t++)
                {
                    hud.BuildBar.SelectTab(t);
                    yield return Frames(3);
                    var row = root.Q("build-buttons").Query<Button>().ToList().Where(HudOverlapTest.Shown).ToList();
                    if (row.Count == 0) continue;
                    Reads(root.Q("build-buttons"));
                    if (row.Max(b => b.layout.width) > row.Min(b => b.layout.width) + 1.5f) Problem("tab " + t + " of " + builds[i].id + ": not every building has the same width");
                    float drawn = row.Min(b => b.Q<DrawnIcon>().layout.height);
                    if (drawn < 14f) Problem("tab " + t + " of " + builds[i].id + ": a drawing is only " + drawn + " high");
                }
                if (!mine.Contains(i)) continue;
                yield return Shot(doc, "late-support-" + builds[i].id);
                hud.BuildBar.SelectTab(2);
                yield return Shot(doc, "late-military-" + builds[i].id);
            }

            // The texts of every people's play styles stand on the board without scrolling.
            BuildBoardHud.SetOpen(true);
            yield return Frames(4);
            Reads(root.Q("build-board"));
            var scroll = root.Q<ScrollView>(className: "build-board__scroll");
            void Write(string box, BoardOption o) { root.Q(box).Q<Label>(className: "bb-option__name").text = o.name; root.Q(box).Q<Label>(className: "bb-option__text").text = o.text; }
            foreach (var people in builds.GroupBy(b => b.race ?? ""))
            {
                int column = 0;
                foreach (var b in people.Take(mine.Count))
                {
                    int i = mine[column++];
                    Write("build-board-build-" + i, b);
                    for (int k = 0; k < 2; k++) { Write("build-board-town-" + i + "-" + k, b.town[k]); Write("build-board-boom-" + i + "-" + k, b.boomtown[k]); }
                }
                yield return Frames(4);
                float needs = scroll.contentContainer.layout.height, has = scroll.contentViewport.layout.height;
                Debug.Log("play styles of '" + people.Key + "' need " + needs + " and have " + has);
                if (needs > has + 1f) Problem("the play styles of '" + people.Key + "' need " + needs + " and have " + has);
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [UnityTest, Timeout(500000)]
        public IEnumerator ATrailButtonSaysWhoGoesAndTheLastStepIsTheGoal()
        {
            yield return CoreHudTest.StartCoreGame();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var m = runner.Match; var s = m.State; var d = m.Defs; int me = runner.HumanPlayer;
            var p = s.Players[me];
            var hud = Object.FindAnyObjectByType<HudController>();
            var root = hud.Root;
            var doc = hud.GetComponent<UIDocument>();
            settings = doc.panelSettings;
            small = new RenderTexture(1366, 768, 24, RenderTextureFormat.ARGB32);
            Object.FindAnyObjectByType<RtsCamera>().LookAt(WorldSpace.FromMilli(Geo.TileCenter(s.Map.TownHalls[me])), 26f);
            runner.Enqueue(new PickBuild { Player = me, Build = 0 });
            runner.DebugBotPlaysHuman = true;
            runner.DebugFastForward(4500);
            runner.DebugBotPlaysHuman = false;
            settings.targetTexture = small;
            yield return SimWait.Ticks(runner, 12);

            // The trail: the new soldiers, not those on the road.
            var posts = StreamOrders.SoldierBuildings(s, me);
            Assert.GreaterOrEqual(posts.Count, 2);
            string Road()
            {
                int n = s.Units.Count(u => u.Owner == me && !u.IsHero && u.Hp > 0);
                Assert.Greater(n, 1);
                return "The " + n + " on the road walk on.";
            }
            CoreHudTest.Click(root.Q<Button>("trail-all-0"));
            Assert.AreEqual(1, Said("New soldiers go North. " + Road()));
            yield return SimWait.Ticks(runner, 12);
            yield return Shot(doc, "trail");
            CoreHudTest.Click(root.Q<Button>("trail-all-3"));
            Assert.AreEqual(1, Said("New soldiers share all 3 trails. " + Road()));
            StreamBoard.ShowBuildings();
            yield return SimWait.Ticks(runner, 12);
            CoreHudTest.Click(root.Q<Button>("board-trail-" + posts[0] + "-1"));
            Assert.AreEqual(1, Said("This building's new soldiers go down the middle. " + Road()));
            yield return SimWait.Ticks(runner, 12);
            Reads(root.Q("town-board"));
            yield return Shot(doc, "board-late");

            // The deputy's "All here" is not for soldiers who all go there already.
            var next = Lanes.NextEnemyStructure(s, d, me, 1);
            void Push()
            {
                foreach (var u in s.Units) // direct test write: twelve of ours at their next building in the middle, the others at home, theirs gone
                    if (!u.IsHero && Sides.Hostile(s, u.Owner, me)) u.Hp = 0;
                int n = 0;
                foreach (var u in s.Units.Where(u => u.Owner == me && !u.IsHero && u.Hp > 0)) u.Pos = Geo.TileCenter(n++ < 12 ? next.Origin : s.Map.TownHalls[me]);
            }
            Push();
            Assert.IsTrue(new GuideHud().Pushed(s, d, me, 8), "their buildings send elsewhere too");
            CoreHudTest.Click(root.Q<Button>("board-all-trail-1"));
            yield return SimWait.Ticks(runner, 2);
            Push();
            Assert.AreEqual(1, StreamOrders.SharedLane(s, StreamOrders.SoldierBuildings(s, me)), "every building sends down the middle");
            Assert.IsFalse(new GuideHud().Pushed(s, d, me, 8), "all go down the middle already");
            StreamBoard.SetOpen(false);

            // Nothing left to do: the next step says how the match is won.
            s.Tech.Players[me].HallTier = TownTech.MaxTier(d); // direct test writes: a grown town without gold, with wood for its Generator and room for people and soldiers
            p.Population = p.PopulationCap - 5;
            s.HouseRules.AllWait[me] = 600;
            foreach (var u in s.Units.Where(u => u.Owner == me && !u.IsHero).Skip(2)) u.Hp = 0;
            for (int i = 0; i < 24; i++) { p.Wood = 150000; p.Gold = 0; yield return SimWait.Ticks(runner, 1); } // at every tick: a rich town earns a level's price in eight
            runner.Paused = true;
            p.Gold = 0;
            Assert.AreEqual(StepKind.None, StreamStep.For(s, d, me).Kind, StreamStep.For(s, d, me).Text);
            var step = root.Q<Label>("next-step-text");
            Assert.AreEqual("Burn their Town Hall to win.", step.text);
            Assert.IsTrue(HudOverlapTest.Shown(step));
            var press = root.Q<Button>("next-step-do");
            Assert.IsFalse(HudOverlapTest.Shown(press), "nothing to press");
            yield return Shot(doc, "goal");

            // The next step's longest lines (StreamStep), each with its own button: the box keeps its height.
            foreach (var (line, label) in new[]
            {
                ("Your Town Hall can grow: more ground, higher levels, one more choice.", "Grow"),
                ("Your Town Hall can grow. Town Hall level 3 (Boomtown): 400 wood and 500 gold to go.", "Put in line"),
                ("In line, the shop waits. Town Hall level 3 (Boomtown): 400 wood and 500 gold to go.", "Take out"),
                ("No gold yet: soldiers' buildings and gear need it. Gun Carriage Works: 170 wood and 200 gold to go.", ""),
                ("Your first soldier building is free. A Sheriff's Office sends defenders.", "Sheriff's Office"),
                ("Your Generator stopped to leave you 100 wood. One more Lumber Camp feeds it.", "Lumber camp"),
                ("Town Hall level 3 (Boomtown): 400 wood to go. A Marketplace sells it for gold.", "Marketplace"),
                ("Town Hall level 3 (Boomtown): 400 wood to go. Your gold buys it.", "Buy wood"),
                ("Gun Carriage Works has no power and sends nobody: put a Generator within 6 tiles.", "Generator"),
                ("Spare gold: a Railroad Station sends trains of soldiers to the front.", "Railroad Station"),
                ("Soldiers 143 of 160: another soldier building sends more.", "Gun Carriage Works"),
            })
            {
                step.text = line; press.text = label;
                press.EnableInClassList("hidden", label.Length == 0);
                yield return Frames(3);
                Reads(step.parent);
                if (root.Q("event-feed").layout.height > 180f) Problem("the box is " + root.Q("event-feed").layout.height + " high: " + line);
            }
            yield return Shot(doc, "longest-step");
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }
    }
}
