using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The five moments a town's buildings open in (houseRules.stream.opens), and the words every building has.</summary>
    public class StreamOpensTests
    {
        static readonly string[] Races = { "human", "orc", "elf", "glacian", "ancient_elf", "hag" };
        static readonly string[] Start = { "homestead", "lumbercamp", "mine", "house", "sheriff" };
        static readonly string[] Basics = { "saloon", "depot" };
        static readonly string[] Gates = { "smithy", "range", "watchtower" };
        static readonly string[] Town = { "market", "stable", "bathhouse" };
        static readonly string[] Boomtown = { "livery", "powderhouse", "teslaworkshop" };

        static Match New(string race = "human", string mission = null, MapLayout layout = MapLayout.Badlands)
        {
            return new Match(new MatchSetup { Map = MapGenerator.Create(layout, 1), Seed = 1, TeamSize = 5, HouseRules = Stream.Id, Mission = mission, Races = new[] { race, race } }, TestWorld.LoadDefs(true));
        }

        static List<string> Open(Match m, int player = 0)
        {
            return m.Defs.buildings.Where((b, i) => Stream.MayBuild(m.State, m.Defs, i, player)).Select(b => b.id).ToList();
        }

        static void Run(Match m, int ticks) { for (int i = 0; i < ticks; i++) m.Tick(); }

        // The five first buildings, standing somewhere in the town.
        static List<Building> First(Match m, params string[] ids)
        {
            var hall = m.State.Map.TownHalls[0];
            return (ids.Length > 0 ? ids : Start).Select((id, i) => TestWorld.CompleteBuilding(m, 0, id, hall.X - 6 + 3 * i, hall.Y + 5)).ToList();
        }

        static void Pick(Match m, string style) { m.Enqueue(new PickBuild { Player = 0, Build = BuildBoard.Rules(m.Defs).builds.FindIndex(b => b.id == style) }); m.Tick(); }

        static void OpenGates(Match m) { m.State.Tick = m.Defs.houseRules.stream.pace.openingTicks; }

        // What this people has of these: the Glacians have no Stable.
        static IEnumerable<string> Has(string race, IEnumerable<string> ids) { return ids.Where(id => race != "glacian" || id != "stable"); }

        [Test]
        public void TheBuildingsOpenInFiveMoments([ValueSource(nameof(Races))] string race)
        {
            var m = New(race);
            var now = new List<string>(Start);
            CollectionAssert.AreEquivalent(now, Open(m), "at the start");
            Assert.AreNotEqual(FortResult.Ok, FortSystem.CheckBuy(m.State, m.Defs, 0), "no wall yet");
            First(m); Run(m, 11);
            now.AddRange(Basics); if (race == "elf") now.Add("grove");
            CollectionAssert.AreEquivalent(now, Open(m), "the first five stand");
            CollectionAssert.AreEquivalent(Start, Open(m, 1), "their town has its own mark");
            OpenGates(m);
            now.AddRange(Gates);
            CollectionAssert.AreEquivalent(now, Open(m), "the gates are open");
            m.State.Players[0].Wood = m.State.Players[0].Gold = 5000000;
            Assert.AreEqual(FortResult.NeedsTier, FortSystem.CheckBuy(m.State, m.Defs, 0));
            m.State.Tech.Players[0].HallTier = 2;
            now.AddRange(Has(race, Town));
            CollectionAssert.AreEquivalent(now, Open(m), "Town Hall 2");
            Assert.AreEqual(FortResult.Ok, FortSystem.CheckBuy(m.State, m.Defs, 0));
            m.State.Tech.Players[0].HallTier = 3;
            now.AddRange(Boomtown);
            CollectionAssert.AreEquivalent(now, Open(m), "Town Hall 3");
        }

        [Test]
        public void TheFirstFiveWaitForNoStyleAndHaveToStandFinished()
        {
            var m = New();
            var five = First(m);
            five[2].Complete = false; five[2].BuildProgress = 0;
            Run(m, 11);
            CollectionAssert.DoesNotContain(Open(m), "saloon", "the Mine is still going up");
            five[2].Complete = true;
            Run(m, 11);
            CollectionAssert.IsSubsetOf(Basics, Open(m));
            Assert.AreEqual(-1, BuildBoard.BuildOf(m.State, 0), "no play style is chosen");
        }

        [Test]
        public void ABurntCampClosesNothing()
        {
            var m = New();
            var five = First(m); Run(m, 11);
            five[1].Hp = 0; Run(m, 21);
            Assert.IsFalse(m.State.Buildings.Contains(five[1]), "the camp is gone");
            CollectionAssert.IsSubsetOf(Basics, Open(m));
        }

        [Test]
        public void EveryStyleHasSomethingOfItsOwnWhenTheGatesOpen()
        {
            var styles = TestWorld.LoadDefs().houseRules.stream.board.builds;
            Assert.AreEqual(18, styles.Count);
            foreach (var style in styles)
            {
                var m = New(string.IsNullOrEmpty(style.race) ? "human" : style.race);
                First(m); Run(m, 11);
                var before = Open(m);
                Pick(m, style.id);
                CollectionAssert.AreEquivalent(before, Open(m), style.id + " opens nothing in the quiet start");
                OpenGates(m);
                var own = Open(m).Except(before).Except(Gates).ToList();
                TestContext.WriteLine(style.id + ": " + string.Join(" ", own));
                Assert.IsNotEmpty(own, style.id);
                m.State.Tech.Players[0].HallTier = 3;
                CollectionAssert.IsSubsetOf(style.buildings, Open(m), style.id + ": all of its own at Town Hall 3");
            }
        }

        [Test]
        public void RailRaidersHaveTheirStationAtTownHallTwo()
        {
            var m = New();
            OpenGates(m); Pick(m, "ironhorse");
            m.State.Tech.Players[0].HallTier = 2;
            CollectionAssert.DoesNotContain(Open(m), "railstation");
            int side = BuildBoard.Rules(m.Defs).builds.Find(b => b.id == "ironhorse").town.FindIndex(o => o.stationTier == 2);
            m.Enqueue(new PickBranch { Player = 0, Step = 0, Option = side }); m.Tick();
            CollectionAssert.Contains(Open(m), "railstation");
        }

        [Test]
        public void ABattleWithoutAQuietStartHasTheThirdGroupAtOnce()
        {
            var m = New("human", "goal:hall;side:0");
            Assert.IsFalse(StreamPace.Opening(m.State, m.Defs));
            CollectionAssert.AreEquivalent(Start.Concat(Gates), Open(m));
        }

        [Test]
        public void ALessonCanOpenABuildingByName()
        {
            var m = New();
            BuildBoard.OpenNow(m.State, m.Defs, 0, "bathhouse");
            CollectionAssert.AreEquivalent(Start.Append("bathhouse"), Open(m));
            int def = DefIndex.Building(m.Defs, "bathhouse");
            Assert.AreEqual(1, BuildBoard.HallTierFor(m.State, m.Defs, 0, def));
            CollectionAssert.AreEquivalent(Start, Open(m, 1));
        }

        [Test]
        public void WhatIsOpenIsSavedAndAnOlderSaveOpensItAgain()
        {
            var q = new MatchSession(MapLayout.Badlands, 1, 5, 0, TestWorld.LoadDefs(true), houseRules: Stream.Id);
            var five = First(q.Match);
            for (int i = 0; i < 11; i++) q.Step();
            five[0].Hp = 0;
            for (int i = 0; i < 21; i++) q.Step();
            var file = SaveFile.From(q).Write();
            var back = SaveFile.Load(SaveFile.Parse(file), TestWorld.LoadDefs(true), null, out string error, null);
            Assert.IsNotNull(back, error);
            Assert.AreEqual(q.Match.Checksum(), back.Match.Checksum());
            CollectionAssert.IsSubsetOf(Basics, Open(back.Match));
            for (int i = 0; i < 200; i++) { q.Step(); back.Step(); }
            Assert.AreEqual(q.Match.Checksum(), back.Match.Checksum(), "plays on the same");

            var older = SaveFile.Parse(file);
            older.Snapshot = older.Snapshot.Replace("OpenTo=", "OpenOnce=");
            back = SaveFile.Load(older, TestWorld.LoadDefs(true), null, out error, new List<string>());
            Assert.IsNotNull(back, error);
            First(back.Match, "homestead");
            for (int i = 0; i < 11; i++) back.Step();
            CollectionAssert.IsSubsetOf(Basics, Open(back.Match), "the five stand: marked again");
        }

        [TestCase(MapLayout.Badlands)]
        [TestCase(MapLayout.Splitwater)]
        [TestCase(MapLayout.LongwinterHollow)]
        [TestCase(MapLayout.BitterFlats)]
        [TestCase(MapLayout.AshfallCaldera)]
        public void TheHeroStopsStandAndServeOnEveryOfferedMap(MapLayout layout)
        {
            var m = New("human", null, layout);
            OpenGates(m);
            m.State.Tech.Players[0].HallTier = 3;
            m.State.Players[0].Wood = m.State.Players[0].Gold = 5000000;
            foreach (var id in new[] { "bathhouse", "livery", "powderhouse" })
            {
                int def = DefIndex.Building(m.Defs, id);
                Assert.IsTrue(TownForeman.FirstSite(m.State, m.Defs, 0, def, m.State.Map.TownHalls[0], 2, 30, out var at), id + " has room");
                m.Enqueue(new PlaceBuilding { Player = 0, Def = def, Origin = at }); m.Tick(); m.Tick();
                var b = m.State.Buildings.Last(x => x.Owner == 0 && x.Def == def);
                b.BuildProgress = m.Defs.buildings[def].buildTicks;
                b.Workers = b.Assigned = m.Defs.buildings[def].workers;
                foreach (var h in m.State.Heroes.Where(h => h.Owner == 0)) // whichever of them comes first
                {
                    h.Mode = HeroMode.Lane;
                    var hero = HeroSystem.HeroUnit(m.State, h);
                    hero.Hp = id == "bathhouse" ? hero.MaxHp / 4 : hero.MaxHp; // a badly hurt hero looks for healing only
                    hero.Pos = Geo.TileCenter(at);
                }
                int used = Used(m);
                Run(m, 30);
                Assert.Greater(Used(m), used, id + " serves a hero on " + layout);
            }
        }

        static int Used(Match m) { return m.State.Heroes.Where(h => h.Owner == 0).Sum(h => m.State.Frontier.Wells.Heroes[h.Index].Used); }

        [Test]
        public void AnotherGameOpensItsBuildingsAsBefore()
        {
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5 }, TestWorld.LoadDefs(true));
            for (int i = 0; i < m.Defs.buildings.Count; i++) Assert.AreEqual(m.Defs.buildings[i].hallTier, BuildBoard.HallTierFor(m.State, m.Defs, 0, i), m.Defs.buildings[i].id);
        }

        // The computer follows the same list: it places nothing before its moment, and still builds every kind it builds without the list (a Livery it never did).
        [Test]
        public void TheComputerBuildsEveryKindInItsMoment([Values(1, 2)] int seed)
        {
            var q = new MatchSession(MapLayout.Badlands, seed, 5, 0, TestWorld.LoadDefs(true), houseRules: Stream.Id) { BotPlaysHuman = true };
            var s = q.Match.State; var d = q.Match.Defs;
            var when = new[] { new Dictionary<string, int>(), new Dictionary<string, int>() };
            while (s.Winner == Winner.None && s.Tick < 24000)
            {
                q.Step();
                foreach (var b in s.Buildings)
                    if (b.Owner >= 0 && b.Owner < 2 && b.PaidWood + b.PaidGold > 0 && !when[b.Owner].ContainsKey(d.buildings[b.Def].id)) when[b.Owner][d.buildings[b.Def].id] = s.Tick;
            }
            for (int p = 0; p < 2; p++)
            {
                TestContext.WriteLine("town " + p + ", " + s.Winner + " at " + s.Tick + ": " + string.Join(", ", when[p].Select(k => k.Key + " " + k.Value / 600 + ":" + (k.Value % 600 / 10).ToString("00"))));
                foreach (var id in Gates) if (when[p].TryGetValue(id, out int t)) Assert.GreaterOrEqual(t, d.houseRules.stream.pace.openingTicks, id);
                CollectionAssert.IsSubsetOf(Start.Concat(new[] { "saloon", "smithy", "range", "market", "stable" }), when[p].Keys);
            }
            var both = when[0].Keys.Union(when[1].Keys).ToList();
            CollectionAssert.IsSubsetOf(Start.Concat(Basics).Concat(Gates).Concat(Town).Concat(Boomtown).Except(new[] { "livery" }), both, "every shared kind stands in one of the two towns");
        }

        [Test]
        public void EveryBuildingOfTheCoreGameSaysWhatItDoesAndHowToUseIt()
        {
            var m = New("elf");
            var d = m.Defs; var r = d.houseRules.stream;
            var all = r.buildings.Concat(r.board.builds.SelectMany(b => b.buildings)).Concat(new[] { "grove", "gatlingtower", "sharpshootertower" }).Distinct().ToList();
            CollectionAssert.AreEquivalent(all, r.about.Select(a => a.id), "one entry for each");
            foreach (var a in r.about)
            {
                Assert.GreaterOrEqual(DefIndex.Building(d, a.id), 0, a.id);
                CollectionAssert.Contains(new[] { "makes", "helps", "defends" }, a.tab, a.id);
                foreach (var text in new[] { a.does, a.use })
                {
                    Assert.IsTrue(text.EndsWith("."), a.id + ": " + text);
                    Assert.LessOrEqual(text.Length, 100, a.id + ": " + text);
                    Assert.IsFalse(text.Any(char.IsDigit), a.id + " types a number: " + text);
                }
            }
            foreach (var id in r.opens.start.Concat(r.opens.basics).Concat(r.opens.town).Concat(r.opens.boomtown)) CollectionAssert.Contains(all, id);
        }
    }
}
