using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game's build board: one build, two pairs at the hall upgrades, two perks for points.</summary>
    public class StreamBoardTests
    {
        const int IronHorse = 0, OpenRange = 1, MedicineShow = 2;

        static Match New(bool stream = true, int seed = 1)
        {
            return new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5, HouseRules = stream ? "stream" : null }, TestWorld.LoadDefs());
        }

        static void Run(Match m, int ticks) { for (int i = 0; i < ticks; i++) m.Tick(); }

        static void Rich(Match m) { foreach (var p in m.State.Players) { p.Wood = p.Gold = p.Food = 5000000; } }

        static void Send(Match m, Command c) { m.Enqueue(c); m.Tick(); }

        static void Tier(Match m, int player, int tier) { m.State.Tech.Players[player].HallTier = tier; }

        static bool CanPlace(Match m, int player, string id)
        {
            return Placement.Validate(m.State, m.Defs, player, DefIndex.Building(m.Defs, id), m.State.Map.TownHalls[player]) != PlacementResult.UnknownBuilding;
        }

        static ShopResult Sale(Match m, int player, string item) { return ShopSystem.Locked(m.State, m.Defs, player, ShopSystem.ItemIndex(m.Defs, item)); }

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
                        m.Enqueue(new PlaceBuilding { Player = player, Def = def, Origin = at });
                        m.Tick();
                        var b = m.State.Buildings.Last(x => x.Owner == player && x.Def == def);
                        b.BuildProgress = m.Defs.buildings[def].buildTicks;
                        for (int i = 0; i < 600 && !b.Complete; i++) m.Tick();
                        Assert.IsTrue(b.Complete, id + " stands");
                        return b;
                    }
            Assert.Fail("no room for " + id);
            return null;
        }

        [Test]
        public void TheDataHoldsThreeBuildsWithTwoPairsEachAndTheirShopsAreWhole()
        {
            var d = TestWorld.LoadDefs();
            var errors = new List<string>();
            BuildBoard.Validate(d, errors);
            CollectionAssert.IsEmpty(errors);
            var r = BuildBoard.Rules(d);
            foreach (var race in r.builds.GroupBy(b => b.race ?? "")) Assert.AreEqual(3, race.Count(), "builds of '" + race.Key + "'");
            CollectionAssert.AreEqual(new[] { "gunpowder", "fasthorses", "grit" }, r.builds.Where(b => string.IsNullOrEmpty(b.race)).Select(b => b.card).ToArray(), "each build's hero card");
            Assert.AreEqual(5, r.perks.Count);
            foreach (var b in r.builds) Assert.IsFalse(string.IsNullOrEmpty(b.look) || string.IsNullOrEmpty(b.name) || string.IsNullOrEmpty(b.text), b.id);
        }

        [Test]
        public void TheBuildGlowsFromTheStartAndOpensItsSoldiersShopCardAndLook()
        {
            var m = New();
            Run(m, 2);
            Assert.AreEqual(BoardChoice.Build, BuildBoard.Open(m.State, m.Defs, 0), "the big pick waits from the start");
            Assert.IsFalse(CanPlace(m, 0, "wagonworks"), "no build: no Big Guns soldiers");
            Assert.IsFalse(CanPlace(m, 0, "church"), "nor medics");
            Assert.IsTrue(CanPlace(m, 0, "sheriff"), "the plain soldiers are for everyone");
            Assert.AreEqual(ShopResult.NotOnSale, Sale(m, 0, "hangmanrifle"), "no build: tier 1 only");
            Assert.AreNotEqual(ShopResult.NotOnSale, Sale(m, 0, "trailknife"));
            Assert.IsNull(BuildBoard.Look(m.State, m.Defs, 0));

            Send(m, new PickBuild { Player = 0, Build = IronHorse });
            Send(m, new PickBuild { Player = 0, Build = OpenRange });
            Assert.AreEqual(IronHorse, BuildBoard.BuildOf(m.State, 0), "the pick holds for the match");
            Assert.AreEqual(BoardChoice.None, BuildBoard.Open(m.State, m.Defs, 0));
            Assert.IsTrue(CanPlace(m, 0, "wagonworks") && CanPlace(m, 0, "gunworks") && CanPlace(m, 0, "foundry"));
            Assert.IsFalse(CanPlace(m, 0, "hawkhouse") || CanPlace(m, 0, "church") || CanPlace(m, 0, "skydock"), "other builds' soldiers stay shut");
            Assert.IsFalse(CanPlace(m, 1, "wagonworks"), "the other town has not picked");
            Assert.AreNotEqual(ShopResult.NotOnSale, Sale(m, 0, "hangmanrifle"));
            Assert.AreEqual(ShopResult.NotOnSale, Sale(m, 0, "ponyexpress"), "Fast Riders's saddle is not sold");
            Assert.AreEqual("ironroofs", BuildBoard.Look(m.State, m.Defs, 0));
            int card = m.Defs.houseRules.stream.squad.cards.FindIndex(c => c.id == "gunpowder");
            Assert.AreEqual(card, StreamSquadPath.CardOf(m.State, 0), "the heroes ride Gunpowder");
            Send(m, new SetSquadPath { Player = 0, Card = (card + 1) % 3 });
            Assert.AreEqual(card, StreamSquadPath.CardOf(m.State, 0), "the squad's own pick is gone");
        }

        [Test]
        public void TheHeroesAndTheAutoShopBuildOnlyFromTheBuildsItems()
        {
            var m = New();
            Send(m, new PickBuild { Player = 0, Build = MedicineShow });
            Rich(m);
            Tier(m, 0, 3);
            foreach (var h in Enumerable.Range(0, 5).Select(k => Teams.At(m.State, 0, k)))
            {
                var sp = m.State.Shop.Players[0];
                int next = ShopSystem.CraftTarget(m.State, m.Defs, sp, h);
                if (next >= 0) Assert.AreNotEqual(ShopResult.NotOnSale, ShopSystem.Locked(m.State, m.Defs, 0, next), m.Defs.shop.items[next].id);
            }
            var list = BuildBoard.Rules(m.Defs).builds[MedicineShow].items;
            for (int i = 0; i < m.Defs.shop.items.Count; i++)
                Assert.AreEqual(!list.Contains(m.Defs.shop.items[i].id), BuildBoard.OffSale(m.State, m.Defs, 0, i), m.Defs.shop.items[i].id);
        }

        [Test]
        public void APairOpensOnlyAtTownAndTheOtherAtBoomtown()
        {
            var m = New();
            Send(m, new PickBuild { Player = 0, Build = OpenRange });
            Send(m, new PickBranch { Player = 0, Step = 0, Option = 1 });
            Assert.AreEqual(-1, BuildBoard.BranchOf(m.State, 0, 0), "not before Town");
            Tier(m, 0, 2);
            Assert.AreEqual(BoardChoice.Town, BuildBoard.Open(m.State, m.Defs, 0));
            Send(m, new PickBranch { Player = 0, Step = 1, Option = 0 });
            Assert.AreEqual(-1, BuildBoard.BranchOf(m.State, 0, 1), "not before Boomtown");
            Send(m, new PickBranch { Player = 0, Step = 0, Option = 1 });
            Send(m, new PickBranch { Player = 0, Step = 0, Option = 0 });
            Assert.AreEqual(1, BuildBoard.BranchOf(m.State, 0, 0), "Posse, for good");
            Assert.AreEqual(BoardChoice.None, BuildBoard.Open(m.State, m.Defs, 0));
            Tier(m, 0, 3);
            Assert.AreEqual(BoardChoice.Boomtown, BuildBoard.Open(m.State, m.Defs, 0));
            Send(m, new PickBranch { Player = 0, Step = 1, Option = 1 });
            Assert.AreEqual(1, BuildBoard.BranchOf(m.State, 0, 1));
            Assert.AreEqual(BoardChoice.None, BuildBoard.Open(m.State, m.Defs, 0));
        }

        [Test]
        public void APointComesForEveryFourFinishedBuildingsButNotForHouses()
        {
            var m = New();
            Rich(m);
            Assert.AreEqual(0, BuildBoard.Earned(m.State, 0));
            foreach (var id in new[] { "house", "house", "house", "house" }) Put(m, 0, id);
            Run(m, 12);
            Assert.AreEqual(0, BuildBoard.Earned(m.State, 0), "houses do not count");
            foreach (var id in new[] { "sheriff", "lumbercamp", "mine" }) Put(m, 0, id);
            Run(m, 12);
            Assert.AreEqual(0, BuildBoard.Earned(m.State, 0), "three are not four");
            Put(m, 0, "homestead");
            Run(m, 12);
            Assert.AreEqual(1, BuildBoard.Earned(m.State, 0), "the fourth");
            Assert.AreEqual(0, BuildBoard.Earned(m.State, 1));
        }

        // Owner, 24 Dec: "so i get my basic resources and houses, and i place my free military building. thats my basic setup.
        // then i can start thinking maybe about my build". The board asks then; nothing stops a pick before.
        [Test]
        public void TheFirstChoiceIsAskedForOnceSixBuildingsStand()
        {
            var m = New();
            Rich(m);
            foreach (var id in new[] { "homestead", "lumbercamp", "mine", "house", "house" }) Put(m, 0, id);
            Assert.AreEqual(BoardChoice.None, BuildBoard.Due(m.State, m.Defs, 0), "five stand");
            Assert.IsTrue(BuildBoard.CanPickBuild(m.State, m.Defs, 0), "but it may be made");
            Put(m, 0, "sheriff");
            Assert.AreEqual(BoardChoice.Build, BuildBoard.Due(m.State, m.Defs, 0), "the sixth");
            Send(m, new PickBuild { Player = 0, Build = IronHorse });
            Assert.AreEqual(BoardChoice.None, BuildBoard.Due(m.State, m.Defs, 0));
            Tier(m, 0, 2);
            Assert.AreEqual(BoardChoice.Town, BuildBoard.Due(m.State, m.Defs, 0), "the later ones at once");
        }

        [Test]
        public void ADuePerkIsAChoiceOfTwoAndEveryPeopleIsAskedForEachOne()
        {
            var m = New();
            var perks = BuildBoard.Rules(m.Defs).perks;
            Assert.IsEmpty(BuildBoard.PerkPair(m.State, m.Defs, 0), "no play style yet");
            var seen = new HashSet<int>();
            for (int b = 0; b < 3; b++)
            {
                m = New();
                Send(m, new PickBuild { Player = 0, Build = b });
                Assert.IsEmpty(BuildBoard.PerkPair(m.State, m.Defs, 0), "nothing due");
                m.State.HouseRules.BoardEarned[0] = 9;
                var first = BuildBoard.PerkPair(m.State, m.Defs, 0);
                Assert.AreEqual(2, first.Distinct().Count());
                Send(m, new PickPerk { Player = 0, Perk = first[0] });
                var second = BuildBoard.PerkPair(m.State, m.Defs, 0);
                Assert.AreEqual(2, second.Distinct().Count());
                Assert.IsFalse(second.Contains(first[0]), "not one it owns");
                seen.UnionWith(first); seen.UnionWith(second);
                Send(m, new PickPerk { Player = 0, Perk = second[1] });
                Assert.IsEmpty(BuildBoard.PerkPair(m.State, m.Defs, 0), "two at most");
            }
            Assert.AreEqual(perks.Count, seen.Count);
        }

        // What a card tells a beginner to build first must be there to build with that play style and the first Town Hall.
        [Test]
        public void EveryCardNamesThreeFirstBuildingsThatOpenAtOnce()
        {
            foreach (var race in TestWorld.LoadDefs().races.races.Select(r => r.id))
            {
                var m = DeepTestWorld.New(race);
                var d = m.Defs;
                for (int b = 0; b < BuildBoard.Rules(d).builds.Count; b++)
                {
                    if (!BuildBoard.Offers(m.State, d, 0, b)) continue;
                    var build = BuildBoard.Rules(d).builds[b];
                    m.State.HouseRules.BoardPick[0] = b;
                    Assert.AreEqual(build.firstPick, build.forWhom == "Easiest", build.name);
                    foreach (var fact in new[] { build.strong, build.weak }) // a verb first: "towers" alone reads as if my own were meant
                        StringAssert.EndsWith("s", fact.Split(' ')[0].TrimEnd(','), build.name + ": '" + fact + "' says what the style does");
                    foreach (var line in build.firstBuild)
                    {
                        var named = d.buildings.Where(x => line.Contains(x.name)).OrderBy(x => line.IndexOf(x.name)).FirstOrDefault();
                        Assert.IsNotNull(named, build.name + ": '" + line + "' names a building");
                        Assert.IsTrue(CanPlace(m, 0, named.id) && BuildBoard.HallTierFor(m.State, d, 0, d.buildings.IndexOf(named)) <= 1, build.name + ": '" + line + "' cannot be built yet");
                    }
                }
            }
        }

        [Test]
        public void APerkCostsTwoPointsAndATownHasAtMostTwo()
        {
            var m = New();
            Send(m, new PickBuild { Player = 0, Build = IronHorse });
            m.State.HouseRules.BoardEarned[0] = 1;
            Send(m, new PickPerk { Player = 0, Perk = 0 });
            Assert.AreEqual(0, BuildBoard.PerkCount(m.State, 0), "one point is not enough");
            m.State.HouseRules.BoardEarned[0] = 9;
            Assert.AreEqual(BoardChoice.Perk, BuildBoard.Open(m.State, m.Defs, 0));
            Send(m, new PickPerk { Player = 0, Perk = 0 });
            Send(m, new PickPerk { Player = 0, Perk = 0 });
            Assert.AreEqual(1, BuildBoard.PerkCount(m.State, 0), "once each");
            Assert.AreEqual(7, BuildBoard.Points(m.State, m.Defs, 0));
            Send(m, new PickPerk { Player = 0, Perk = 3 });
            Send(m, new PickPerk { Player = 0, Perk = 4 });
            Assert.AreEqual(2, BuildBoard.PerkCount(m.State, 0), "two at most");
            Assert.IsTrue(BuildBoard.HasPerk(m.State, 0, 0) && BuildBoard.HasPerk(m.State, 0, 3) && !BuildBoard.HasPerk(m.State, 0, 4));
            Assert.AreEqual(BoardChoice.None, BuildBoard.Open(m.State, m.Defs, 0));
        }

        [Test]
        public void AnIronWagonRidesWithEverySquadOfArmoredColumn()
        {
            var m = New();
            Rich(m);
            Send(m, new PickBuild { Player = 0, Build = IronHorse });
            Tier(m, 0, 3);
            Send(m, new PickBranch { Player = 0, Step = 1, Option = 1 });
            Put(m, 0, "sheriff");
            int wagon = DefIndex.Unit(m.Defs, "ironwagon");
            int size = BuildBoard.Rules(m.Defs).squadSize;
            for (int i = 0; i < 2000 && m.State.HouseRules.BoardSent[0] < size; i++) m.Tick();
            Assert.AreEqual(size, m.State.HouseRules.BoardSent[0]);
            Assert.AreEqual(1, m.State.Units.Count(u => u.Owner == 0 && u.Def == wagon), "one squad, one wagon, with no Wagon Works");
        }

        [Test]
        public void RidersComeMoreOftenOnTheOpenRangeAndSparkersWithStormCallers()
        {
            var m = New();
            int rider = DefIndex.Unit(m.Defs, "rider"), sparker = DefIndex.Unit(m.Defs, "sparker");
            Assert.AreEqual(100, BuildBoard.Wait(m.State, m.Defs, 0, rider, 100));
            Send(m, new PickBuild { Player = 0, Build = OpenRange });
            Assert.AreEqual(70, BuildBoard.Wait(m.State, m.Defs, 0, rider, 100));
            Send(m, new PickBuild { Player = 1, Build = MedicineShow });
            Tier(m, 1, 2);
            Send(m, new PickBranch { Player = 1, Step = 0, Option = 1 });
            Assert.AreEqual(50, BuildBoard.Wait(m.State, m.Defs, 1, sparker, 100));
            Assert.AreEqual(100, BuildBoard.Wait(m.State, m.Defs, 1, rider, 100));
        }

        [Test]
        public void RailRaidersOpenTheStationAtTownForNothing()
        {
            var m = New();
            int station = DefIndex.Building(m.Defs, "railstation");
            Send(m, new PickBuild { Player = 0, Build = IronHorse });
            Tier(m, 0, 2);
            Assert.AreEqual(3, BuildBoard.HallTierFor(m.State, m.Defs, 0, station));
            Send(m, new PickBranch { Player = 0, Step = 0, Option = 1 });
            Assert.AreEqual(2, BuildBoard.HallTierFor(m.State, m.Defs, 0, station));
            FactionSystem.BuildingCost(m.State, m.Defs, 0, station, out int wood, out int gold);
            Assert.AreEqual(0, wood + gold);
            Put(m, 0, "railstation");
            Assert.Less(BuildBoard.TrainTicks(m.State, m.Defs, 0, 1000), 1000, "trains come sooner");
        }

        [Test]
        public void AFallenSoldierComesBackOnceWithTheRevivalTent()
        {
            var m = New();
            Rich(m);
            Send(m, new PickBuild { Player = 0, Build = MedicineShow });
            Tier(m, 0, 2);
            Send(m, new PickBranch { Player = 0, Step = 0, Option = 0 });
            Put(m, 0, "sheriff");
            for (int i = 0; i < 600 && !m.State.Units.Any(u => u.Owner == 0 && !u.IsHero); i++) m.Tick();
            var first = m.State.Units.First(u => u.Owner == 0 && !u.IsHero);
            first.Hp = 0;
            Run(m, 3);
            Assert.AreEqual(1, m.State.HouseRules.BoardRevived.Count, "it came back");
            var back = m.State.Units.First(u => u.Id == m.State.HouseRules.BoardRevived[0]);
            Assert.AreEqual(first.Def, back.Def);
            back.Hp = 0;
            Run(m, 3);
            Assert.AreEqual(0, m.State.HouseRules.BoardRevived.Count + m.State.HouseRules.BoardRevivals.Count, "not twice");
        }

        [Test]
        public void TheBotPicksABuildAtOnceThenItsPairsAndPerksAndNotAlwaysTheSameBuild()
        {
            var seen = new HashSet<int>();
            for (int seed = 1; seed <= 6; seed++)
            {
                var s = new MatchSession(MapLayout.Badlands, seed, 5, 0, TestWorld.LoadDefs(), houseRules: "stream") { BotPlaysHuman = true };
                for (int i = 0; i < 30; i++) s.Step();
                var st = s.Match.State;
                for (int p = 0; p < 2; p++)
                {
                    Assert.GreaterOrEqual(BuildBoard.BuildOf(st, p), 0, "seed " + seed + " seat " + p);
                    seen.Add(BuildBoard.BuildOf(st, p));
                }
                if (seed > 1) continue;
                st.Tech.Players[1].HallTier = 3;
                st.HouseRules.BoardEarned[1] = 4;
                for (int i = 0; i < 60; i++) s.Step();
                Assert.GreaterOrEqual(BuildBoard.BranchOf(st, 1, 0), 0, "the Town pair");
                Assert.GreaterOrEqual(BuildBoard.BranchOf(st, 1, 1), 0, "the Boomtown pair");
                Assert.AreEqual(2, BuildBoard.PerkCount(st, 1), "both perks");
            }
            Assert.GreaterOrEqual(seen.Count, 2, "the bots spread over the builds");
        }

        static bool Opens(string t) { return t.EndsWith("[") || t.EndsWith("{") || t.Contains(" [table"); }

        // The snapshot with every key that starts so taken out, lists and objects whole: a save from before those keys.
        static string Without(string snapshot, string prefix)
        {
            var kept = new List<string>();
            int skip = 0;
            foreach (var line in snapshot.Split('\n'))
            {
                string t = line.Trim();
                if (skip > 0)
                {
                    if (Opens(t)) skip++;
                    if (t == "]" || t == "}") skip--;
                    continue;
                }
                if (t.StartsWith(prefix))
                {
                    if (Opens(t)) skip = 1;
                    continue;
                }
                kept.Add(line);
            }
            return string.Join("\n", kept);
        }

        [Test]
        public void ASaveKeepsTheChoicesAndOneFromBeforeTheBoardLoadsWithNone()
        {
            var s = new MatchSession(MapLayout.Badlands, 3, 5, 0, TestWorld.LoadDefs(), houseRules: "stream") { BotPlaysHuman = true };
            for (int i = 0; i < 40; i++) s.Step();
            var st = s.Match.State;
            st.Tech.Players[0].HallTier = 3;
            st.HouseRules.BoardEarned[0] = 2;
            for (int i = 0; i < 40; i++) s.Step();
            Assert.AreEqual(1, BuildBoard.PerkCount(st, 0));
            var file = SaveFile.Parse(SaveFile.From(s).Write());
            var notes = new List<string>();
            var back = SaveFile.Load(file, TestWorld.LoadDefs(), null, out string error, notes);
            Assert.IsNotNull(back, error + " NOTES " + string.Join("; ", notes));
            var bt = back.Match.State;
            for (int p = 0; p < 2; p++)
            {
                Assert.AreEqual(BuildBoard.BuildOf(st, p), BuildBoard.BuildOf(bt, p));
                Assert.AreEqual(BuildBoard.BranchOf(st, p, 0), BuildBoard.BranchOf(bt, p, 0));
                Assert.AreEqual(BuildBoard.BranchOf(st, p, 1), BuildBoard.BranchOf(bt, p, 1));
            }
            CollectionAssert.AreEqual(st.HouseRules.BoardPerks, bt.HouseRules.BoardPerks);
            Assert.AreEqual(s.Match.Checksum(), back.Match.Checksum());
            for (int i = 0; i < 200; i++) { s.Step(); back.Step(); }
            Assert.AreEqual(s.Match.Checksum(), back.Match.Checksum(), "plays on the same");

            var old = SaveFile.Parse(SaveFile.From(s).Write());
            old.Snapshot = Without(old.Snapshot, "Board");
            Assert.IsFalse(old.Snapshot.Contains("BoardPick="), "the keys are gone (the events keep their kind's name)");
            notes.Clear();
            var before = SaveFile.Load(old, TestWorld.LoadDefs(), null, out error, notes);
            Assert.IsNotNull(before, error + " NOTES " + string.Join("; ", notes));
            Assert.AreEqual(-1, BuildBoard.BuildOf(before.Match.State, 0), "a save from before the board: no build yet");
            Assert.AreEqual(BoardChoice.Build, BuildBoard.Open(before.Match.State, before.Match.Defs, 0));
            for (int i = 0; i < 30; i++) before.Step();
        }

        [Test]
        public void EveryBuildHasASoldierBuildingOfItsOwnFromTheStart()
        {
            var m = New();
            int works = DefIndex.Building(m.Defs, "gunworks");
            Assert.AreEqual(2, BuildBoard.HallTierFor(m.State, m.Defs, 0, works), "before the pick it waits for Town");
            Send(m, new PickBuild { Player = 0, Build = IronHorse });
            Assert.AreEqual(1, BuildBoard.HallTierFor(m.State, m.Defs, 0, works), "Big Guns builds its Gun Works at once");
            Assert.AreEqual(2, BuildBoard.HallTierFor(m.State, m.Defs, 1, works), "the other town is not helped");
        }

        [Test]
        public void TheOldGameKnowsNoBoard()
        {
            var m = New(false);
            Run(m, 2);
            Assert.IsFalse(BuildBoard.On(m.State, m.Defs));
            Assert.AreEqual(BoardChoice.None, BuildBoard.Open(m.State, m.Defs, 0));
            Send(m, new PickBuild { Player = 0, Build = 0 });
            Assert.AreEqual(-1, BuildBoard.BuildOf(m.State, 0));
            Assert.AreNotEqual(ShopResult.NotOnSale, Sale(m, 0, "dynamite"));
            Assert.AreEqual(m.Defs.buildings[DefIndex.Building(m.Defs, "smithy")].hallTier, BuildBoard.HallTierFor(m.State, m.Defs, 0, DefIndex.Building(m.Defs, "smithy")));
        }

        [Test]
        public void TheUpgradesAreForTheTowersAndTheTownWallOnly()
        {
            var list = TestWorld.LoadDefs().houseRules.stream.upgrades;
            Assert.IsNotEmpty(list);
            Assert.IsTrue(list.All(u => new[] { "towerDamage", "towerRange", "towerHp", "wallHp", "repair" }.Contains(u.stat)), "the soldier research is gone from the core game");
        }
    }
}
