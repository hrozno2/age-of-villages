using System.Collections;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// What four new players could not read on 24 December: the goal, the next step that must stay, why the shop is shut, what
    /// a play style is, and signs without words. Pictures "words-*" at 1366x768, beside CoreHudTest's.
    /// </summary>
    public class NewPlayerWordsTest
    {
        readonly CoreHudTest core = new CoreHudTest();
        [SetUp] public void ForgetSetupPicks() { core.ForgetSetupPicks(); }
        [TearDown] public void PutThingsBack() { core.PutThingsBack(); }

        static string Said(string part) { return Enumerable.Range(0, EventFeed.Current.Count).Select(i => EventFeed.Current.TextOf(i)).FirstOrDefault(t => t.Contains(part)); }

        static void NewestShows(VisualElement root)
        {
            var list = root.Q<ScrollView>(EventFeed.LogName);
            var newest = list.contentContainer.Children().Last().worldBound;
            Assert.LessOrEqual(newest.yMax, list.contentViewport.worldBound.yMax + 1f);
            Assert.GreaterOrEqual(newest.yMin, list.contentViewport.worldBound.yMin - 1f);
        }

        [UnityTest, Timeout(500000)]
        public IEnumerator AFirstMatchSaysWhatToDoAndWhatThingsAre()
        {
            yield return CoreHudTest.StartCoreGame();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var hud = Object.FindAnyObjectByType<HudController>();
            var root = hud.Root;
            var doc = hud.GetComponent<UIDocument>();
            var place = Object.FindAnyObjectByType<PlacementController>();
            var rig = Object.FindAnyObjectByType<RtsCamera>();
            var hall = WorldSpace.FromMilli(Geo.TileCenter(s.Map.TownHalls[me]));
            IEnumerator Shot(string name) { return CoreHudTest.Shot(doc, "words-" + name, 1366, 768); }
            rig.LookAt(hall, 26f);
            yield return SimWait.Ticks(runner, 10);
            yield return Shot("start");
            Assert.IsNotNull(Said("Destroy their Town Hall to win"));

            // The next step stays under the log, with its button, however much news there is.
            EventFeed.Current.SetOpen(true);
            for (int i = 0; i < 40; i++) EventFeed.Post(NewsKind.Grey, i + ":test", "News number " + i + " that pushes the older lines up");
            for (int f = 0; f < 10; f++) yield return null;
            var row = root.Q("event-feed").Q(StreamHud.RowName);
            Assert.IsTrue(HudOverlapTest.Shown(row));
            StringAssert.Contains("Sheriff's Office", root.Q<Label>("next-step-text").text);
            Assert.LessOrEqual(row.worldBound.yMax, root.Q("event-feed").worldBound.yMax + 1f, "inside the box");
            Assert.GreaterOrEqual(row.worldBound.yMin, root.Q(EventFeed.LogName).worldBound.yMax - 1f, "under the news, not over it");
            NewestShows(root);
            yield return Shot("news");
            CoreHudTest.Click(root.Q<Button>("next-step-do"));
            Assert.IsTrue(place.Active, "its button starts the building");
            place.Cancel();

            // The shop says why it is shut, with no switch that does nothing; one order shows what is being made and for whom.
            place.Select(ShopSystem.BuildingOf(s, me).Id);
            for (int f = 0; f < 8; f++) yield return null;
            StringAssert.StartsWith("Opens when your town has 12 people (now ", root.Q<Label>("shop-status").text);
            Assert.IsFalse(HudOverlapTest.Shown(root.Q("shop-staff")));
            yield return Shot("shop-waits");
            place.Select(0);
            hud.State.SetHero(true);
            for (int f = 0; f < 8; f++) yield return null;
            yield return Shot("hero-before");
            hud.State.SetHero(false);

            BuildBoardHud.SetOpen(true);
            for (int f = 0; f < 8; f++) yield return null;
            StringAssert.Contains("one path for this match", root.Q<Label>("build-board-title").text);
            Assert.AreEqual(1, root.Query<Label>().ToList().Count(l => l.text == "Easiest: fine for a first match" && HudOverlapTest.Shown(l)));
            yield return Shot("play-style");
            BuildBoardHud.SetOpen(false);
            runner.Enqueue(new PickBuild { Player = me, Build = 0 });

            // Minute five: a full town, a building with nobody in it and one without power, and the monster is awake.
            runner.DebugBotPlaysHuman = true;
            runner.DebugFastForward(2980);
            runner.DebugBotPlaysHuman = false;
            foreach (var b in s.Buildings.Where(b => b.Owner == me && b.Complete && !string.IsNullOrEmpty(d.buildings[b.Def].unlocksUnit)).Take(2)) { b.HandSet = true; b.Assigned = b.Workers = 0; }
            s.Players[me].Population = s.Players[me].PopulationCap;
            HeroSystem.HeroUnit(s, Teams.At(s, Sides.Rival(s, me), 0)).Hp = 0;
            yield return SimWait.Ticks(runner, 25);
            for (int f = 0; f < 30; f++) yield return null;
            s.Players[me].Population = s.Players[me].PopulationCap; // a house may have been finished meanwhile
            yield return null; yield return null;
            StringAssert.EndsWith("full", root.Q<Label>("population-value").text);
            Assert.IsNotNull(Said("Enemy hero down: "));
            yield return Shot("minute-5");
            var camp = s.Lane.Camps.First(c => d.lane.campKinds[c.Kind].boss);
            if (!camp.Up) camp.RespawnTicks = 5;
            yield return SimWait.Ticks(runner, 10);
            Assert.AreEqual(1, Said("A big monster is awake: the ").Count(c => c == ':'), Said("A big monster is awake: the "));
            NewestShows(root);
            var list = root.Q<ScrollView>(EventFeed.LogName);
            var awake = list.contentContainer.Children().First(x => x.Query<Label>().ToList().Any(l => l.text.Contains("A big monster is awake")));
            Assert.IsTrue(HudOverlapTest.Shown(awake.Query<Button>().ToList().First(b => b.text == "Look")), "with the way there");
            yield return Shot("monster");

            // The Town Hall is the board's first row, with its price; the shop open, and the hero's card, both with a play style.
            StreamBoard.SetOpen(true);
            for (int f = 0; f < 12; f++) yield return null;
            Assert.IsTrue(HudOverlapTest.Shown(root.Q("board-hall-up")));
            yield return Shot("board");
            StreamBoard.SetOpen(false);
            place.Select(ShopSystem.BuildingOf(s, me).Id);
            for (int f = 0; f < 8; f++) yield return null;
            CoreHudTest.Click(root.Q<Button>("shop-item-snakeoil"));
            for (int f = 0; f < 4; f++) yield return null;
            Assert.AreEqual("Ability Power", root.Q<Label>("shop-page-job").text);
            yield return Shot("shop");
            place.Select(0);
            hud.State.SetHero(true);
            for (int f = 0; f < 8; f++) yield return null;
            yield return Shot("hero");
            hud.State.SetHero(false);

            runner.Enqueue(new Resign { Player = me });
            yield return SimWait.Ticks(runner, 2);
            for (int f = 0; f < 10; f++) yield return null;
            Assert.IsFalse(HudOverlapTest.Shown(root.Q(StreamHud.RowName)), "no next step once it is over");
            yield return Shot("end");
        }
    }
}
