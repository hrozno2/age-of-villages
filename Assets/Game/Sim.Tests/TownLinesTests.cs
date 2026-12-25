using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game's town board: a town raises whole lines of buildings, at one price, those built later too.</summary>
    public class TownLinesTests
    {
        static Match New(int seed = 1)
        {
            return new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5, HouseRules = "stream" }, TestWorld.LoadDefs());
        }

        static void Run(Match m, int ticks) { for (int i = 0; i < ticks; i++) m.Tick(); }

        static void Rich(Match m) { foreach (var p in m.State.Players) p.Wood = p.Gold = p.Food = 5000000; }

        static void Send(Match m, Command c) { m.Enqueue(c); m.Tick(); }

        /// <summary>Every building of this kind's line is at this level from now on, without the price and the wait.</summary>
        public static void Raise(Match m, int player, string kind, int level) { m.State.Tech.Players[player].Raised[TownLines.LineOf(m.State, DefIndex.Building(m.Defs, kind))] = level - 1; }

        static int Line(Match m, string id) { int i = TownLines.Index(m.Defs, id); Assert.GreaterOrEqual(i, 0, id); return i; }

        static LineNow Now(Match m, string line, int player = 0) { return TownLines.Of(m.State, m.Defs, player, Line(m, line)); }

        // Places the building at the first tile round the hall that takes it, and finishes it.
        static Building Put(Match m, int player, string id)
        {
            int def = DefIndex.Building(m.Defs, id);
            var hall = m.State.Map.TownHalls[player];
            for (int r = 4; r < 16; r++)
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x++)
                    {
                        var at = new TilePos(hall.X + x, hall.Y + y);
                        if (Placement.Validate(m.State, m.Defs, player, def, at) != PlacementResult.Ok) continue;
                        Send(m, new PlaceBuilding { Player = player, Def = def, Origin = at });
                        var b = m.State.Buildings.Last(k => k.Owner == player && k.Def == def);
                        for (int i = 0; i < 3000 && !b.Complete; i++) m.Tick();
                        Assert.IsTrue(b.Complete, id + " stands");
                        return b;
                    }
            Assert.Fail("no room for " + id);
            return null;
        }

        [Test]
        public void OnePressRaisesEveryBuildingOfItsKindAndThoseBuiltLater()
        {
            var m = New();
            Rich(m);
            Building a = Put(m, 0, "sheriff"), b = Put(m, 0, "sheriff"), other = Put(m, 0, "range"), theirs = Put(m, 1, "sheriff");
            m.State.Tech.Players[0].HallTier = 2;
            int hp = b.Hp;
            Send(m, new BuyLevel { Player = 0, BuildingId = a.Id });
            Run(m, 400);
            Assert.AreEqual(2, TownTech.Level(m.State, a));
            Assert.AreEqual(2, TownTech.Level(m.State, b), "one press for both");
            Assert.Greater(b.Hp, hp, "and its walls are stronger at once");
            Assert.AreEqual(1, TownTech.Level(m.State, other), "another kind waits for its own press");
            Assert.AreEqual(1, TownTech.Level(m.State, theirs));
            var late = Put(m, 0, "sheriff");
            Assert.AreEqual(2, TownTech.Level(m.State, late), "built later: raised already");
            Assert.AreEqual(TownTech.MaxHp(m.State, m.Defs, late), late.Hp);
        }

        [Test]
        public void EveryKindOfBuildingIsInExactlyOneLine()
        {
            var d = StreamPeoplesKit.New("elf").Defs; var r = d.houseRules.stream;
            var kinds = r.buildings.Concat(r.board.builds.SelectMany(b => b.buildings)).Concat(new[] { "grove", "townhall", "gatlingtower", "sharpshootertower", "wall", "gate" }).Distinct().ToList();
            CollectionAssert.AreEquivalent(kinds, TownLines.List(d).SelectMany(l => l.buildings), "each once, and no other");
        }

        [Test]
        public void ALineCostsTheSameHoweverManyBuildingsStand()
        {
            var m = New();
            Rich(m);
            Put(m, 0, "sheriff"); Put(m, 0, "watchtower"); Put(m, 0, "house"); Put(m, 0, "lumbercamp"); Put(m, 0, "smithy");
            m.State.Tech.Players[0].HallTier = 3;
            var one = Now(m, "deputies").Price;
            Put(m, 0, "sheriff"); Put(m, 0, "watchtower");
            Assert.AreEqual(one.Gold, Now(m, "deputies").Price.Gold);
            void Costs(string line, int wood, int gold) { var p = Now(m, line).Price; Assert.AreEqual((wood, gold), (p.Wood, p.Gold), line); }
            Costs("towers", 180, 360); Costs("homes", 250, 60); Costs("camps", 200, 60);
            Raise(m, 0, "watchtower", 2); Raise(m, 0, "house", 2); Raise(m, 0, "mine", 2);
            Costs("towers", 360, 720); Costs("homes", 450, 120); Costs("camps", 400, 120);
            int gold = m.State.Players[0].Gold;
            Send(m, Now(m, "towers").Buy);
            Assert.LessOrEqual(m.State.Players[0].Gold, gold - 720000 + 5000, "paid once");
            Assert.AreEqual(TechResult.Busy, Now(m, "towers").Check);
            Assert.Greater(Now(m, "towers").Left, 0, "the board shows it growing");
        }

        // What a player sees: a line only with a building of it, a price only for a level the Town Hall allows.
        [Test]
        public void NothingUnbuiltIsEverListed([Values("ironhorse", "openrange", "medicineshow", "brawlpit", "scrapyard", "wildhunt", "heartwood", "longshot", "windriders", "deeproad", "frozenwall", "longwinter", "stormspire", "brightgrid", "walkinglight", "blackkettle", "crookedcourt", "nightmarket")] string style)
        {
            var defs = TestWorld.LoadDefs();
            int pick = defs.houseRules.stream.board.builds.FindIndex(b => b.id == style);
            string race = defs.houseRules.stream.board.builds[pick].race;
            if (string.IsNullOrEmpty(race)) race = "human";
            var q = new MatchSession(MapLayout.Badlands, 5, 5, 0, defs, houseRules: Stream.Id, races: new[] { race, race }) { BotPlaysHuman = true };
            q.Match.Enqueue(new PickBuild { Player = 0, Build = pick });
            var m = q.Match; var s = m.State; var d = m.Defs;
            while (s.Winner == Winner.None && s.Tick < 9000)
            {
                q.Step();
                if (s.Tick % 200 != 0) continue;
                var stands = s.Buildings.Where(b => b.Owner == 0 && b.Complete && b.Hp > 0).Select(b => d.buildings[b.Def].id).ToHashSet();
                int hall = TownTech.HallTier(s, 0);
                for (int i = 0; i < TownLines.List(d).Count; i++)
                {
                    var l = TownLines.List(d)[i]; var now = TownLines.Of(s, d, 0, i);
                    if (now.At != null) Assert.IsTrue(l.buildings.Any(stands.Contains), l.name + " at " + s.Tick);
                    if (now.Next && l.id != TownLines.Hall) Assert.LessOrEqual(now.Level + 1, hall, l.name + " needs no higher Town Hall");
                    if (now.Next) Assert.IsTrue(now.At != null && now.Level < 3 && now.Price.Wood + now.Price.Gold > 0, l.name);
                }
            }
        }

        [Test]
        public void ABurntBuildingTakesNeitherLevelNorJobWithIt()
        {
            var m = New();
            Rich(m);
            var a = Put(m, 0, "sheriff");
            m.State.Tech.Players[0].HallTier = 2;
            Send(m, Now(m, "deputies").Buy);
            a.Hp = 0;
            Run(m, 5);
            Assert.IsNull(Now(m, "deputies").At, "nothing of it stands: not listed");
            Run(m, 600);
            var next = Put(m, 0, "sheriff");
            Assert.AreEqual(2, TownTech.Level(m.State, next), "the job went on");
        }

        [Test]
        public void AnOlderSaveTakesTheHighestLevelOfEachLine()
        {
            var q = new MatchSession(MapLayout.Badlands, 3, 5, 0, TestWorld.LoadDefs(), houseRules: Stream.Id) { BotPlaysHuman = true };
            for (int i = 0; i < 6000; i++) q.Step();
            var s = q.Match.State; var d = q.Match.Defs;
            // As such a save has it: levels and jobs with the buildings, none with the town.
            foreach (var p in s.Tech.Players) { System.Array.Clear(p.Raised, 0, p.Raised.Length); System.Array.Clear(p.RaiseTicks, 0, p.RaiseTicks.Length); }
            s.Tech.Buildings.Clear();
            var houses = s.Buildings.Where(b => b.Owner == 0 && b.Complete && (d.buildings[b.Def].id == "house" || d.buildings[b.Def].id == "saloon")).ToList();
            var deputy = s.Buildings.First(b => b.Owner == 0 && b.Complete && d.buildings[b.Def].id == "sheriff");
            Assert.GreaterOrEqual(houses.Count, 2);
            s.Tech.Buildings.Add(new BuildingTech { BuildingId = houses[0].Id, Level = 2 });
            s.Tech.Buildings.Add(new BuildingTech { BuildingId = houses[1].Id, Level = 3 });
            s.Tech.Buildings.Add(new BuildingTech { BuildingId = deputy.Id, Level = 1, Job = TechJob.Level, JobWhat = 2, JobTicks = 10, JobTotal = 200 });
            var today = TestWorld.LoadDefs(); today.houseRules.stream.levelPercent++; // such a save is from other data than today's
            var load = SaveFile.Load(SaveFile.Parse(SaveFile.From(q).Write()), today, out string error);
            Assert.IsNotNull(load, error);
            var m = load.Match;
            Assert.AreEqual(3, Now(m, "homes").Level, "the highest");
            foreach (var h in houses) Assert.AreEqual(3, TownTech.Level(m.State, TownTech.Find(m.State, h.Id)));
            Assert.AreEqual(190, Now(m, "deputies").Left, "and the job goes on");
        }

        [Test]
        public void LevelsAndJobsComeBackFromASave()
        {
            var q = new MatchSession(MapLayout.Badlands, 3, 5, 0, TestWorld.LoadDefs(), houseRules: Stream.Id) { BotPlaysHuman = true };
            for (int i = 0; i < 6000; i++) q.Step();
            Raise(q.Match, 0, "house", 2);
            q.Match.State.Tech.Players[1].RaiseTicks[Line(q.Match, "towers")] = 77;
            var load = SaveFile.Load(SaveFile.Parse(SaveFile.From(q).Write()), TestWorld.LoadDefs(), out string error);
            Assert.IsNotNull(load, error);
            Assert.AreEqual(q.Match.Checksum(), load.Match.Checksum());
            Assert.AreEqual(77, load.Match.State.Tech.Players[1].RaiseTicks[Line(q.Match, "towers")]);
            for (int i = 0; i < 300; i++) { q.Step(); load.Step(); }
            Assert.AreEqual(q.Match.Checksum(), load.Match.Checksum());
        }

        [Test]
        public void TheTowersThatWaitForAChoiceAreListedUntilItIsMade()
        {
            var m = New();
            Rich(m);
            Building a = Put(m, 0, "watchtower"), b = Put(m, 0, "watchtower");
            Put(m, 1, "watchtower");
            var wait = new List<Building>();
            TownLines.OpenChoices(m.State, m.Defs, 0, wait);
            Assert.IsEmpty(wait, "the Town Hall does not allow it yet");
            m.State.Tech.Players[0].HallTier = 3;
            TownLines.OpenChoices(m.State, m.Defs, 0, wait);
            CollectionAssert.AreEqual(new[] { a, b }, wait);
            m.State.Players[0].Gold = 0;
            TownLines.OpenChoices(m.State, m.Defs, 0, wait);
            Assert.AreEqual(2, wait.Count, "short of gold: they wait all the same");
            Rich(m);
            Send(m, new UpgradeTower { Player = 0, BuildingId = a.Id, Into = DefIndex.Building(m.Defs, "gatlingtower") });
            TownLines.OpenChoices(m.State, m.Defs, 0, wait);
            CollectionAssert.AreEqual(new[] { b }, wait, "chosen");
            Assert.AreEqual(1, Now(m, "towers").Level);
            Run(m, 900);
            Raise(m, 0, "watchtower", 2);
            Assert.AreEqual(2, TownTech.Level(m.State, TownTech.Find(m.State, a.Id)), "a Gatling tower stays in its line");
        }

        [Test]
        public void BuyAllTakesWhatTheStockPaysForCheapestFirst()
        {
            var m = New();
            Rich(m);
            Put(m, 0, "sheriff"); Put(m, 0, "house"); Put(m, 0, "watchtower");
            m.State.Tech.Players[0].HallTier = 2;
            var p = m.State.Players[0];
            var cheap = new[] { "deputies", "homes", "camps", "towers" }.Select(l => Now(m, l)).Where(n => n.Next).OrderBy(n => n.Price.Wood + n.Price.Gold).Take(2).ToList();
            p.Wood = cheap.Sum(n => n.Price.Wood) * 1000; p.Gold = cheap.Sum(n => n.Price.Gold) * 1000;
            var orders = TownLines.BuyAll(m.State, m.Defs, 0);
            CollectionAssert.AreEqual(cheap.Select(n => ((BuyLevel)n.Buy).BuildingId), orders.Cast<BuyLevel>().Select(o => o.BuildingId));
            foreach (var o in orders) m.Enqueue(o);
            m.Tick();
            Assert.IsEmpty(TownLines.BuyAll(m.State, m.Defs, 0), "broke");
            Assert.AreEqual(2, m.State.Tech.Players[0].RaiseTicks.Count(x => x > 0), "both grow at once");
        }

        // One press a level of a line, the Town Hall's and the wall's too: what a whole match asks of a player on the board.
        [Test]
        public void AMatchOfFortyFiveMinutesNeedsAtMostTwentyFourPresses([Values(1, 2, 3, 4)] int seed)
        {
            var q = new MatchSession(MapLayout.Badlands, seed, 5, 1, TestWorld.LoadDefs(true), houseRules: Stream.Id) { BotPlaysHuman = true };
            var s = q.Match.State;
            while (s.Winner == Winner.None && s.Tick < 27000) q.Step();
            for (int p = 0; p < 2; p++)
            {
                var t = s.Tech.Players[p]; var f = FortSystem.Side(s, p);
                int presses = t.Raised.Sum() + t.RaiseTicks.Count(x => x > 0) + t.HallTier - 1 + (f == null ? 0 : System.Math.Max(0, f.Level - 1));
                TestContext.WriteLine("seed " + seed + ", town " + p + ": " + presses + " presses by minute " + s.Tick / 600 + ", hall " + t.HallTier + ", " + s.Winner);
                Assert.LessOrEqual(presses, 24);
                Assert.Greater(presses, 4, "the computer uses the board's lines");
            }
        }
    }
}
