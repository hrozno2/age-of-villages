#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using AgeOfVillages.Sim;
using AgeOfVillages.View.Cine;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Button = UnityEngine.UIElements.Button;
using Key = UnityEngine.InputSystem.Key;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;
using Object = UnityEngine.Object;

namespace AgeOfVillages.View.Tests
{
    /// <summary>The round i beside the small map (<see cref="AskButton"/>), with the real mouse in the real match: press it,
    /// click a thing, its own page opens, and nothing in the match has changed. Pictures: ~/.cache/age-of-villages/wiki-shots.</summary>
    public class AskButtonTest
    {
        static readonly BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        static EditorWindow GameView { get { return EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")); } }
        int keptSize;
        InputSettings.BackgroundBehavior keptBackground;
        InputSettings.EditorInputBehaviorInPlayMode keptEditor;
        Mouse mouse;
        Keyboard keys;

        MatchRunner runner;
        MatchState s;
        GameDefs d;
        int me;
        HudController hud;
        PlacementController placement;
        EndScreen end;
        RtsCamera rig;
        readonly List<string> wrong = new List<string>();

        [OneTimeSetUp]
        public void TakeTheScreen()
        {
            keptSize = (int)GameView.GetType().GetProperty("selectedSizeIndex", Any).GetValue(GameView);
            NewPlayerSeat.SetScreenSize();
            var set = InputSystem.settings;
            keptBackground = set.backgroundBehavior; keptEditor = set.editorInputBehaviorInPlayMode;
            set.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            set.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            mouse = Mouse.current ?? InputSystem.AddDevice<Mouse>();
            if (!mouse.enabled) InputSystem.EnableDevice(mouse);
            keys = InputSystem.AddDevice<Keyboard>("Test keyboard");
        }

        [OneTimeTearDown]
        public void GiveTheScreenBack()
        {
            InputSystem.RemoveDevice(keys);
            InputSystem.settings.backgroundBehavior = keptBackground; InputSystem.settings.editorInputBehaviorInPlayMode = keptEditor;
            GameView.GetType().GetMethod("SizeSelectionCallback", Any).Invoke(GameView, new object[] { keptSize, null });
        }

        [TearDown]
        public void PutThingsBack()
        {
            FogOfWar.Force = false;
            CineSettings.ForceAuto = null;
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
            StreamBoard.SetOpen(false);
            BuildBoardHud.SetOpen(false);
        }

        IEnumerator CoreGame(string people = null)
        {
            CineSettings.ForceAuto = false; // no opening scene
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, new SkirmishSetup { HouseRules = "stream", PlayerRace = people ?? "" });
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            s = runner.Match.State; d = runner.Match.Defs; me = runner.HumanPlayer;
            hud = Object.FindAnyObjectByType<HudController>();
            placement = Object.FindAnyObjectByType<PlacementController>();
            end = Object.FindAnyObjectByType<EndScreen>();
            rig = Object.FindAnyObjectByType<RtsCamera>();
            wrong.Clear();
            yield return Frames(3);
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        VisualElement Root { get { return hud.Root; } }

        // at: on the panel, from the top left.
        IEnumerator MouseAt(Vector2 at, MouseButton? down = null)
        {
            var size = Root.panel.visualTree.layout.size;
            var state = new MouseState { position = new Vector2(at.x / size.x * Screen.width, (1f - at.y / size.y) * Screen.height) };
            InputSystem.QueueStateEvent(mouse, down.HasValue ? state.WithButton(down.Value) : state);
            yield return Frames(2);
        }

        IEnumerator Click(Vector2 at, MouseButton button = MouseButton.Left) { yield return MouseAt(at); yield return MouseAt(at, button); yield return MouseAt(at); }

        IEnumerator Escape()
        {
            keys.MakeCurrent();
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Escape));
            yield return Frames(2);
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return Frames(2);
        }

        Vector2 I { get { return Root.Q(AskButton.ButtonName).worldBound.center; } }

        Vector2 OnPanel(Vector3 world)
        {
            var v = Camera.main.WorldToViewportPoint(world);
            var size = Root.panel.visualTree.layout.size;
            return new Vector2(v.x * size.x, (1f - v.y) * size.y);
        }

        // The i, a click there, and the page it should be; the wiki is shut again.
        IEnumerator Ask(Vector2 at, string page, string what)
        {
            yield return Click(I);
            if (!AskButton.Lit) { wrong.Add(what + ": the i did not light"); yield break; }
            yield return Click(at);
            string got = end.Wiki != null ? end.Wiki.Showing : "nothing";
            if (got != page) wrong.Add(what + ": " + got + " instead of " + page);
            if (AskButton.Lit) yield return Escape();
            end.CloseWiki();
        }

        void NothingWrong() { Assert.IsEmpty(wrong, string.Join("\n", wrong)); }

        static bool Shown(VisualElement e)
        {
            for (var p = e; p != null; p = p.hierarchy.parent) if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden) return false;
            return e != null && e.worldBound.width > 2f && e.worldBound.height > 2f;
        }

        // Everybody far away in a corner, so that a thing stands alone.
        void ClearTheField()
        {
            foreach (var u in s.Units) u.Pos = Geo.TileCenter(new TilePos(1, 1));
        }

        // ---------------- The clock, and what it must not do ----------------

        [UnityTest, Timeout(300000)]
        public IEnumerator TheMatchStandsStillAndNothingInItChanges()
        {
            yield return CoreGame();
            int hall = s.Occupancy.BuildingAt(s.Map.TownHalls[me]), house = DefIndex.Building(d, "house");
            var hallAt = WorldSpace.FootprintCenter(s.Map.TownHalls[me], 3, 3);
            rig.LookAt(hallAt, 24f);
            yield return Frames(3);

            yield return Click(I);
            Assert.IsTrue(AskButton.Lit && runner.Paused, "lit, and the match stands still");
            int tick = s.Tick; ulong sum = runner.Match.Checksum(); int orders = runner.Session.Recorded.Count;
            var line = Root.Q<Label>("ask-line");
            StringAssert.Contains("Click anything to read about it. Right-click to stop.", line.text);
            StringAssert.Contains("Paused", line.text);

            // Every button of the screen, and the ground: not one of these clicks does what it does without the i.
            foreach (var b in Root.Query<Button>().ToList().Where(Shown).Where(b => b.name != AskButton.ButtonName).ToList())
            {
                if (!AskButton.Lit) yield return Click(I);
                yield return Click(b.worldBound.center);
                end.CloseWiki();
            }
            if (!AskButton.Lit) yield return Click(I);
            var bare = Vector2.zero;
            for (float x = 500f; x < 1200f && bare == Vector2.zero; x += 40f)
                for (float y = 200f; y < 500f && bare == Vector2.zero; y += 40f) if (AskButton.Current.At(new Vector2(x, y)).Page == null) bare = new Vector2(x, y);
            Assert.AreNotEqual(Vector2.zero, bare, "bare ground in view");
            yield return Click(bare);
            Assert.IsTrue(AskButton.Lit && end.Wiki == null, "bare ground opens nothing and leaves it lit");
            StringAssert.Contains("Nothing here. Try a building, a soldier or a hero.", line.panel == null ? Root.Q<Label>("ask-line").text : line.text);
            yield return Click(bare, MouseButton.Right);
            Assert.IsFalse(AskButton.Lit || runner.Paused, "a right click ends it");

            for (int i = 0; i < 10; i++) yield return Click(I);
            Assert.IsFalse(AskButton.Lit || runner.Paused, "ten presses in a row: off again");
            yield return Click(I);
            int now = s.Tick;
            yield return Frames(60);
            Assert.AreEqual(now, s.Tick, "not one tick while it is lit");
            yield return Click(OnPanel(hallAt + Vector3.up));
            Assert.AreEqual("building:townhall", end.Wiki?.Showing);
            yield return Frames(60);
            Assert.AreEqual(now, s.Tick, "nor while the page is open");
            var eye = Camera.main.transform.position;
            yield return Escape();
            Assert.IsTrue(end.Wiki == null && !end.MenuOpen && !runner.Paused, "Esc closes the page and only that, and the match goes on");
            Assert.AreEqual(eye, Camera.main.transform.position, "the view as it was");
            Assert.AreEqual(orders, runner.Session.Recorded.Count, "no order was given");
            Assert.AreEqual(0, placement.SelectedBuildingId, "nothing was selected");

            // The same match without all that has the same sum.
            runner.Paused = true;
            yield return null;
            tick = s.Tick; sum = runner.Match.Checksum();
            yield return Click(I);
            yield return Click(OnPanel(hallAt + Vector3.up));
            yield return Escape();
            Assert.IsTrue(runner.Paused, "it was paused before: it stays paused");
            Assert.AreEqual(tick, s.Tick);
            Assert.AreEqual(sum, runner.Match.Checksum(), "the rules' sum is the same");
            runner.Paused = false;

            // A building in the hand stays there; so does the selection.
            CoreHudTest.Click(Root.Q<Button>("build-house"));
            yield return null;
            Assert.IsTrue(placement.Active && placement.Def == house);
            yield return Click(I);
            Assert.IsTrue(AskButton.Lit, "with a building in the hand");
            yield return Click(OnPanel(hallAt + Vector3.up));
            Assert.AreEqual("building:townhall", end.Wiki?.Showing);
            yield return Escape();
            Assert.IsTrue(placement.Active && placement.Def == house, "the house is still in the hand");
            Assert.AreEqual(orders, runner.Session.Recorded.Count, "and was not built");
            yield return Click(I);
            yield return Click(OnPanel(hallAt), MouseButton.Right);
            Assert.IsTrue(!AskButton.Lit && placement.Active, "nor does the right click that ends it put it away");
            placement.Cancel();
            placement.Select(hall);
            yield return Frames(2);
            yield return Click(I);
            yield return Click(I);
            Assert.AreEqual(hall, placement.SelectedBuildingId, "still selected");
            placement.Select(0);

            // With a window open: its own lines have pages, and it stays open.
            StreamBoard.SetOpen(true);
            yield return Frames(4);
            var row = Root.Query(className: "tb-line").ToList().First(Shown);
            var l = TownLines.List(d)[int.Parse(LineOf(row))];
            yield return Ask(row.worldBound.min + new Vector2(60f, 14f), "building:" + l.buildings[0], "the town board's line " + l.id);
            Assert.IsTrue(StreamBoard.Open, "the town board stays open");
            StreamBoard.SetOpen(false);

            // Over the network nothing can stop.
            typeof(MatchRunner).GetProperty("Lan").SetValue(runner, true);
            yield return Click(I);
            StringAssert.Contains("The match goes on", Root.Q<Label>("ask-line").text);
            Assert.IsTrue(AskButton.Lit && !runner.Paused, "lit, and the match is not held");
            yield return Click(I);
            typeof(MatchRunner).GetProperty("Lan").SetValue(runner, false);
            NothingWrong();
        }

        string LineOf(VisualElement row) { for (int i = 0; i < TownLines.List(d).Count; i++) if (row.name == "board-line-" + TownLines.List(d)[i].id) return i.ToString(); return "0"; }

        // ---------------- The ground ----------------

        [UnityTest, Timeout(600000)]
        public IEnumerator EveryBuildingSoldierAndHeroOpensItsOwnPage()
        {
            yield return CoreGame();
            var r = d.houseRules.stream;
            var options = r.board.builds.SelectMany(b => new BoardOption[] { b }.Concat(b.town).Concat(b.boomtown)).ToList();
            var kinds = r.buildings.Concat(options.Where(o => o.buildings != null).SelectMany(o => o.buildings)).Append(r.groves.building).Append("townhall").Append("outertower").Append("innertower")
                .Concat(d.buildings.Where(b => b.upgradeOf == "watchtower").Select(b => b.id)).Distinct().ToList();
            var soldiers = kinds.Select(id => d.buildings.Find(b => b.id == id)?.unlocksUnit).Concat(options.SelectMany(o => new[] { o.escort, o.stampedeUnit, o.roarUnit, o.faster })).Where(u => !string.IsNullOrEmpty(u)).Distinct().ToList();
            runner.Paused = true;

            // Heroes, on the ground, of both sides. Their own kinds in turn; then the crowd round one.
            foreach (int side in new[] { me, 1 - me })
            {
                var h = s.Heroes.First(x => x.Owner == side && s.Units.Exists(u => u.IsHero && u.HeroIndex == Array.IndexOf(s.Heroes, x) && u.Hp > 0));
                var unit = s.Units.Find(u => u.IsHero && u.HeroIndex == Array.IndexOf(s.Heroes, h));
                ClearTheField();
                unit.Pos = Geo.TileCenter(new TilePos(s.Map.Width / 2, s.Map.Height / 2));
                var at = WorldGround.On(WorldSpace.FromMilli(unit.Pos));
                rig.LookAt(at, 24f);
                yield return Frames(3);
                int was = h.Def;
                for (int k = 0; k < d.heroes.Count; k++) { h.Def = k; yield return Ask(OnPanel(at + Vector3.up * 0.7f), "hero:" + d.heroes[k].id, "hero on the ground, side " + side); }
                h.Def = was;
            }

            // Buildings: a trail tower of each side becomes every kind in turn.
            ClearTheField();
            foreach (int side in new[] { me, 1 - me })
            {
                var b = s.Buildings.First(x => x.Owner == side && d.buildings[x.Def].id == "outertower");
                int was = b.Def;
                foreach (var id in kinds)
                {
                    b.Def = DefIndex.Building(d, id);
                    var bd = d.buildings[b.Def];
                    var at = WorldSpace.FootprintCenter(b.Origin, bd.width, bd.height);
                    rig.LookAt(at, 24f);
                    yield return Frames(3);
                    yield return Ask(OnPanel(at + Vector3.up * 0.3f), "building:" + id, "building, side " + side);
                }
                b.Def = was;
                yield return Frames(3);
            }

            // The land: trees, a field, gold, a wild camp.
            foreach (var (terrain, page) in new[] { (Sim.Terrain.Forest, "wood"), (Sim.Terrain.Fertile, "food"), (Sim.Terrain.GoldVein, "gold") })
            {
                var t = Enumerable.Range(0, s.Map.Width * s.Map.Height).Select(i => new TilePos(i % s.Map.Width, i / s.Map.Width)).FirstOrDefault(p => p.X > 8 && p.Y > 8 && s.Map.At(p.X, p.Y) == terrain);
                rig.LookAt(WorldSpace.TileCenter(t), 24f);
                yield return Frames(3);
                yield return Ask(OnPanel(WorldSpace.TileCenter(t)), page, "land " + t.X + "," + t.Y);
            }
            var camp = WorldSpace.TileCenter(s.Lane.Camps[0].Pos);
            rig.LookAt(camp, 24f);
            yield return Frames(3);
            yield return Ask(OnPanel(camp), "camps", "a camp's place");
            Debug.Log("ask: " + kinds.Count + " kinds of building, " + d.heroes.Count + " heroes, wrong so far: " + string.Join("; ", wrong));

            // Soldiers: a real crowd on the trail, one of another kind in the middle of it, both sides.
            yield return CoreGame();
            runner.DebugBotPlaysHuman = true;
            for (int i = 0; i < 40 && s.Units.Count(u => !u.IsHero && u.Owner == 1 - me) < 12; i++) { runner.DebugFastForward(200); yield return null; }
            runner.DebugBotPlaysHuman = false;
            foreach (int side in new[] { me, 1 - me })
            {
                var crowd = s.Units.Where(u => !u.IsHero && u.Owner == side && u.Hp > 0).Take(12).ToList();
                Assert.GreaterOrEqual(crowd.Count, 6, "a crowd of side " + side);
                runner.Paused = true;
                var stood = s.Units.ToDictionary(u => u, u => u.Pos);
                ClearTheField();
                var mid = Geo.TileCenter(new TilePos(s.Map.Width / 2, s.Map.Height / 2));
                for (int i = 0; i < crowd.Count; i++) crowd[i].Pos = new Vec2i(mid.X + (i % 4 - 1) * 900, mid.Y + (i / 4 - 1) * 900);
                var one = crowd[5]; // where the crowd is thickest
                var was = crowd.Select(u => u.Def).ToList();
                rig.LookAt(WorldSpace.FromMilli(mid), 24f);
                yield return Frames(3);
                foreach (var kind in soldiers)
                {
                    foreach (var u in crowd) u.Def = DefIndex.Unit(d, kind == "deputy" ? "gunslinger" : "deputy");
                    one.Def = DefIndex.Unit(d, kind);
                    yield return Ask(OnPanel(WorldGround.On(WorldSpace.FromMilli(one.Pos)) + Vector3.up * 0.6f), "soldier:" + kind, "soldier in a crowd, side " + side);
                }
                for (int i = 0; i < crowd.Count; i++) crowd[i].Def = was[i];

                // A hero among them comes first. Walking, and at the height the match opens with.
                var hero = s.Units.Find(u => u.IsHero && u.Owner == side && u.Hp > 0);
                if (hero != null)
                {
                    hero.Pos = new Vec2i(one.Pos.X + 300, one.Pos.Y);
                    yield return Frames(2);
                    yield return Ask(OnPanel(WorldGround.On(WorldSpace.FromMilli(one.Pos)) + Vector3.up * 0.6f), "hero:" + d.heroes[s.Heroes[hero.HeroIndex].Def].id, "a hero beside a soldier");
                }
                foreach (var u in stood) if (u.Key != one) u.Key.Pos = u.Value;
                runner.Paused = false;
                yield return SimWait.Ticks(runner, 5);
                if (one.Hp > 0) yield return Ask(OnPanel(WorldGround.On(WorldSpace.FromMilli(one.Pos)) + Vector3.up * 0.6f), "soldier:" + d.units[one.Def].id, "a walking soldier");
            }

            // Workers in the town, and what the fog hides.
            runner.Paused = true;
            var builder = WorldGround.On(WorldSpace.FromMilli(s.Builders[me].Pos));
            rig.LookAt(builder, 24f);
            yield return Frames(3);
            yield return Ask(OnPanel(builder + Vector3.up * 0.5f), "workers", "the builder");
            FogOfWar.Force = true;
            runner.Paused = false;
            yield return SimWait.Ticks(runner, 5);
            runner.Paused = true;
            var hidden = s.Units.Find(u => u.Owner == 1 - me && u.Hp > 0 && FogOfWar.Hides(u.Owner, u.Pos));
            if (hidden != null)
            {
                var at = WorldSpace.FromMilli(hidden.Pos);
                rig.LookAt(at, 24f);
                yield return Frames(3);
                string page = AskButton.Current.At(OnPanel(at + Vector3.up * 0.5f)).Page;
                Assert.IsFalse(page != null && (page.StartsWith("soldier:") || page.StartsWith("hero:")), "what the fog hides is not told: " + page);
            }
            else Debug.Log("ask: nobody was hidden in the fog");
            NothingWrong();
        }

        // ---------------- The screen ----------------

        [UnityTest, Timeout(600000)]
        public IEnumerator EveryPartOfTheScreenAndEverySignOfTheSmallMapHasItsPage()
        {
            yield return CoreGame();
            var general = new HashSet<string>(WikiBook.For(runner.Match).Categories.Select(c => c.id)) { "start" };
            void Buttons(string when)
            {
                var none = Root.Query<Button>().ToList().Where(Shown).Where(b => b.name != AskButton.ButtonName && !(b.worldBound.center.x < 0f)).Where(b => AskButton.Current.At(b.worldBound.center).Page == null).Select(b => when + ": button " + b.name + " has no page");
                wrong.AddRange(none);
            }
            Vector2 In(string name) { var e = Root.Q(name); if (!Shown(e)) { wrong.Add(name + " is not on the screen"); return I; } return e.worldBound.center; }

            foreach (var (name, page) in new[] { ("stock-food", "food"), ("stock-wood", "wood"), ("stock-gold", "gold"), ("stock-people", "people"), ("score-towers", "towersleft"), ("score-kills", "beaten"), ("score-clock", "noon"),
                ("roster-hp", "bars"), ("roster-grit", "bars"), ("trail-all-0", "allsoldiers"), ("board-open", "townboard"), ("build-board-button", "playstyle"), ("next-step", "nextstep"),
                ("build-tab-makes", "tab-makes"), ("build-tab-helps", "tab-helps"), ("build-tab-defends", "tab-defends") })
                if (Root.Q(name) != null || name != "next-step") yield return Ask(In(name), page, "screen " + name);
            var face = Root.Q("roster-mount").Query(className: "roster-tile").First();
            yield return Ask(new Vector2(face.worldBound.x + 20f, face.worldBound.y + 20f), "hero:" + d.heroes[s.Heroes.First(h => h.Owner == me).Def].id, "the first face");
            for (int tab = 0; tab < 3; tab++)
            {
                hud.BuildBar.SelectTab(tab);
                yield return Frames(3);
                for (int i = 0; i < hud.BuildBar.Buttons.Count; i++)
                    if (Shown(hud.BuildBar.Buttons[i])) yield return Ask(hud.BuildBar.Buttons[i].worldBound.center, "building:" + d.buildings[hud.BuildBar.ButtonDefs[i]].id, "the build bar");
                Buttons("tab " + tab);
            }

            // The small map, sign by sign: the layers' marks, then what is only painted.
            runner.DebugBotPlaysHuman = true;
            runner.DebugFastForward(4500);
            runner.DebugBotPlaysHuman = false;
            yield return SimWait.Ticks(runner, 3);
            runner.Paused = true;
            var map = hud.Minimap;
            Vector2 OnMap(Vector3 w) { return map.Map.LocalToWorld(map.ToMinimap(w)); }
            yield return Ask(OnMap(new Vector3(1.5f, 0f, 1.5f)), "smallmap", "bare land on the small map");
            foreach (var (cls, page) in new[] { ("minimap__hall", "building:townhall"), ("minimap__tower", "towers"), ("minimap__camp", "camps") })
            {
                var sign = map.Map.Query(className: cls).ToList().Where(Shown).FirstOrDefault(e => AskButton.Current.At(e.worldBound.center).Page == page);
                if (sign == null) wrong.Add("no sign " + cls + " opens " + page);
                else yield return Ask(sign.worldBound.center, page, "small map " + cls);
            }
            ClearTheField();
            var hero = s.Units.Find(u => u.IsHero && u.Owner == me && u.Hp > 0);
            hero.Pos = Geo.TileCenter(new TilePos(s.Map.Width / 2, s.Map.Height / 2));
            var soldier = s.Units.Find(u => !u.IsHero && u.Owner == 1 - me && u.Hp > 0) ?? s.Units.Find(u => !u.IsHero && !Camps.IsNeutral(u) && u.Hp > 0);
            soldier.Pos = Geo.TileCenter(new TilePos(s.Map.Width / 2 + 12, s.Map.Height / 2 + 12));
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Ask(OnMap(WorldSpace.FromMilli(hero.Pos)), "hero:" + d.heroes[s.Heroes[hero.HeroIndex].Def].id, "small map, a face");
            yield return Ask(OnMap(WorldSpace.FromMilli(soldier.Pos)), "soldier:" + d.units[soldier.Def].id, "small map, a soldier");
            var mine = s.Buildings.First(b => b.Owner == me && b.Complete && d.buildings[b.Def].id == "homestead");
            yield return Ask(OnMap(WorldSpace.FootprintCenter(mine.Origin, 2, 2)), "building:homestead", "small map, a building");
            var alert = Root.Q("minimap-alert-0");
            alert.RemoveFromClassList("hidden");
            alert.style.left = 100f; alert.style.top = 60f;
            yield return Frames(2);
            if (AskButton.Current.At(alert.worldBound.center).Page != "attackmark") wrong.Add("small map, a mark of an attack: " + AskButton.Current.At(alert.worldBound.center).Page);
            runner.Paused = false;

            // The windows: every button and every item in them.
            var shop = ShopSystem.BuildingOf(s, me);
            if (shop != null)
            {
                placement.Select(shop.Id);
                yield return Frames(6);
                foreach (var b in Root.Query<Button>().ToList().Where(b => b.name != null && b.name.StartsWith("shop-item-") && Shown(b)).Take(3))
                    if (AskButton.Current.At(b.worldBound.center).Page?.StartsWith("item:") != true) wrong.Add("shop " + b.name + ": " + AskButton.Current.At(b.worldBound.center).Page);
                Buttons("shop");
            }
            else wrong.Add("no Hero Shop by minute 7");
            placement.Select(mine.Id);
            yield return Frames(4);
            Buttons("selected building");
            yield return Ask(In("info-name"), "building:homestead", "the selected building's card");
            placement.Select(0);
            hud.State.SetHero(true);
            yield return Frames(4);
            Buttons("hero panel");
            yield return Ask(In("hero-statblock"), "herostats", "a hero's numbers");
            hud.State.SetHero(false);
            StreamBoard.SetOpen(true);
            yield return Frames(4);
            Buttons("town board");
            StreamBoard.SetOpen(false);
            AdvancedStats.Current.SetOpen(true);
            yield return Frames(4);
            Buttons("statistics");
            yield return Ask(In("stats-head"), "statistics", "statistics");
            AdvancedStats.Current.SetOpen(false);
            foreach (var e in WikiBook.For(runner.Match).Entries) if (e.on.Count > 0 && general.Contains(e.id)) wrong.Add(e.id + " is a general page");

            // The six peoples: their three play styles, and what only they have on the screen.
            var seen = new List<string>();
            foreach (var people in d.races.races.Select(x => x.id))
            {
                yield return CoreGame(people);
                BuildBoardHud.SetOpen(true);
                yield return Frames(5);
                var cards = Root.Query<Button>().ToList().Where(b => b.name != null && b.name.StartsWith("build-board-build-") && Shown(b)).ToList();
                foreach (var c in cards)
                {
                    var at = AskButton.Current.At(c.worldBound.center);
                    if (at.Page?.StartsWith("style:") == true) seen.Add(at.Page); else wrong.Add(people + ", " + c.name + ": " + at.Page);
                }
                if (cards.Count > 0) yield return Ask(cards[0].worldBound.center, seen.LastOrDefault(p => p == AskButton.Current.At(cards[0].worldBound.center).Page), people + ", a play style's card");
                BuildBoardHud.SetOpen(false);
                yield return Frames(2);
                foreach (var part in new[] { "ruckus-row", "gallery-block", "bargain-block" })
                    if (Shown(Root.Q(part))) yield return Ask(Root.Q(part).worldBound.center, "people:" + people, people + ", " + part);
            }
            Assert.AreEqual(18, seen.Distinct().Count(), string.Join(" ", seen));
            NothingWrong();
        }

        // ---------------- Pictures ----------------

        [UnityTest, Timeout(300000)]
        public IEnumerator PicturesOfTheRoundButton()
        {
            yield return CoreGame();
            runner.DebugBotPlaysHuman = true;
            for (int i = 0; i < 40 && s.Units.Count(u => !u.IsHero && u.Owner == 1 - me) < 8; i++) { runner.DebugFastForward(200); yield return null; }
            runner.DebugBotPlaysHuman = false;
            var doc = hud.GetComponent<UIDocument>();
            var one = s.Units.Where(u => !u.IsHero && u.Owner == 1 - me && u.Hp > 0).OrderBy(u => Math.Abs(u.Pos.X - s.Map.Width * 500L) + Math.Abs(u.Pos.Y - s.Map.Height * 500L)).First();
            rig.LookAt(WorldSpace.FromMilli(one.Pos), 24f);
            yield return Frames(20);
            foreach (var (w, h) in new[] { (1366, 768), (1920, 1080) })
            {
                NewPlayerSeat.SetScreenSize(w, h);
                yield return Frames(10);
                yield return Picture(doc, "ask-1-at-rest", w, h);
                yield return Click(I);
                var at = OnPanel(WorldGround.On(WorldSpace.FromMilli(one.Pos)) + Vector3.up * 0.6f);
                yield return MouseAt(at);
                yield return Picture(doc, "ask-2-lit-over-an-enemy", w, h);
                yield return Click(at);
                Assert.IsNotNull(end.Wiki, "a page");
                yield return WikiTest.Photos();
                yield return Picture(doc, "ask-3-its-page", w, h);
                end.CloseWiki();
            }
            NewPlayerSeat.SetScreenSize();
        }

        static IEnumerator Picture(UIDocument doc, string name, int w, int h)
        {
            string was = Environment.GetEnvironmentVariable("AOV_HOUSERULES_SHOTS");
            Environment.SetEnvironmentVariable("AOV_HOUSERULES_SHOTS", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache/age-of-villages/wiki-shots"));
            yield return CoreHudTest.Shot(doc, name, w, h);
            Environment.SetEnvironmentVariable("AOV_HOUSERULES_SHOTS", was);
        }
    }
}
#endif
