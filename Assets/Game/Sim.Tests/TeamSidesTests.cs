using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// The newer systems (house rules, the frontier's posts, wells, hand gathering, morale, objectives) with five towns on
    /// two teams: an ally is never treated as the enemy, the city's enemies are all four, and nothing counts only to two.
    /// </summary>
    public class TeamSidesTests
    {
        const int City = BlackSpire.City;
        const string Rules = "gold_rush+bounty_board+eclipse";

        static Match Quiet(string rules = null, string weather = null, string objective = null)
        {
            var d = TestWorld.LoadDefs();
            d.rules.waveIntervalTicks = 1000000;
            return new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.BlackSpire, 1), Seed = 1, TeamSize = 5, HouseRules = rules, Weather = weather, Objective = objective }, d);
        }

        static Unit UnitOf(Match m, HeroState h) { return HeroSystem.HeroUnit(m.State, h); }

        static void Kill(Match m, HeroState dead, HeroState killer)
        {
            var t = TeamSystem.Of(m.State, dead);
            t.HitTick = Enumerable.Repeat(-1, m.State.Heroes.Length).ToArray();
            if (killer != null) t.HitTick[killer.Index] = m.State.Tick;
            UnitOf(m, dead).Hp = 0;
            m.Tick();
            Assert.AreEqual(0, dead.UnitId, "the hero is down");
        }

        static int MarksUp(MatchState s, int team) { int n = 0; for (int p = 0; p < 5; p++) if (Sides.TeamOf(s, p) == team && BountyBoard.Marked(s, p) >= 0) n++; return n; }

        [Test]
        public void OneBountyASideAndTheKillersTownIsPaid()
        {
            var m = Quiet("bounty_board");
            var s = m.State;
            var rich = Teams.At(s, 3, 2);
            rich.Purse = 900000;
            s.HouseRules.NextPosting = s.Tick;
            m.Tick();
            Assert.AreEqual(1, MarksUp(s, 0), "four allied towns are one side: one mark");
            Assert.AreEqual(1, MarksUp(s, 1));
            Assert.AreEqual(rich.Index, BountyBoard.Marked(s, 3), "the richest of all twenty");
            Assert.AreEqual(rich.Index, BountyBoard.Quarry(s, City), "the city hunts it, whichever town it turns on");
            Assert.AreEqual(rich.Index, BountyBoard.Guarded(s, 0), "and every ally guards it");
            foreach (int p in new[] { 0, 2, 3, 4 }) Assert.AreEqual(BountyBoard.Marked(s, City), BountyBoard.Quarry(s, p));
            Kill(m, s.Heroes[BountyBoard.Marked(s, City)], Teams.At(s, 4, 0));
            Assert.AreEqual(1, BountyBoard.FreeSteps(s, 4), "the fifth seat's town is paid");
            Assert.AreEqual(0, BountyBoard.FreeSteps(s, 0));
            Kill(m, rich, Teams.At(s, City, 0));
            Assert.AreEqual(1, BountyBoard.FreeSteps(s, City));
        }

        // Bots in every seat with all the house rules: a sack is banked by a town past the second, and a save goes on alike.
        [Test]
        public void EveryTownBanksSacksAndASaveKeepsItAll()
        {
            var d = TestWorld.LoadDefs();
            var live = new MatchSession(MapLayout.BlackSpire, 3, 5, 0, d, houseRules: Rules) { BotPlaysHuman = true };
            var s = live.Match.State;
            while (s.Tick < 900) live.Step();
            for (int p = 2; p < 5; p++)
            {
                var h = s.Gather.Haulers.First(x => x.Owner == p);
                s.HouseRules.Sacks.Add(new GoldSack { Id = s.HouseRules.NextSackId++, Gold = 50000, Ticks = 1200, Hero = 0, Pos = h.Pos });
            }
            while (s.Tick < 2000) live.Step();
            TestContext.Out.WriteLine("banked " + string.Join(" ", s.HouseRules.Banked));
            for (int p = 2; p < 5; p++) Assert.Greater(s.HouseRules.Banked[p], 0, "town " + p + " banked its sack");
            var loaded = SaveFile.Load(SaveFile.Parse(SaveFile.From(live).Write()), TestWorld.LoadDefs(), out string error);
            Assert.IsNull(error, error);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
            for (int i = 0; i < 400; i++) { live.Step(); loaded.Step(); }
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
        }

        [Test]
        public void AnAllyByTheSackIsNoDangerAnEnemyIs()
        {
            foreach (int by in new[] { 0, City })
            {
                var d = TestWorld.LoadDefs();
                var live = new MatchSession(MapLayout.BlackSpire, 3, 5, 0, d, houseRules: "gold_rush") { BotPlaysHuman = true };
                var m = live.Match; var s = m.State;
                while (s.Tick < 900) live.Step();
                var h = s.Gather.Haulers.First(x => x.Owner == 3);
                var tile = new TilePos(h.Pos.X / Geo.Tile, h.Pos.Y / Geo.Tile);
                var sack = new GoldSack { Id = s.HouseRules.NextSackId++, Gold = 50000, Ticks = 1200, Hero = 0, Pos = h.Pos };
                s.HouseRules.Sacks.Add(sack);
                s.Units.RemoveAll(u => u.Owner == City || u.Owner == Camps.Neutral);
                var beside = TestWorld.SpawnUnit(m, by, d.units[0].id, tile);
                bool sent = false;
                for (int i = 0; i < 100 && !sent; i++)
                {
                    beside.Pos = sack.Pos; beside.Hp = beside.MaxHp;
                    m.Tick();
                    foreach (var e in s.HouseRules.Errands) sent |= e.Owner == 3 && (e.Sack == sack.Id || e.Carry > 0);
                }
                Assert.AreEqual(by != City, sent, "beside it: player " + by);
            }
        }

        [Test]
        public void ARodChargesItsOwnTownsLane()
        {
            var m = Quiet(null, "thunder");
            var s = m.State; var d = m.Defs;
            Assert.IsNotNull(s.Weather);
            for (int i = 0; i < 2; i++)
            {
                // A rod of the fifth seat's beside the player's own hall, where the player's road is the nearest.
                var at = TestWorld.Spot(m, 0, Terrain.Dirt);
                if (i == 0) TestWorld.CompleteBuilding(m, 4, "lightningrod", at.X, at.Y);
                var under = TestWorld.SpawnUnit(m, City, d.units[0].id, new TilePos(at.X + 1, at.Y + 1));
                s.Tick = s.Weather.startTick + s.Weather.lightningEveryTicks * (i + 1) - 1;
                s.Units.RemoveAll(u => u != under);
                m.Tick();
                if (s.Frontier.Storm.RodStrikes > 0) break;
            }
            Assert.Greater(s.Frontier.Storm.RodStrikes, 0, "the rod took it");
            for (int l = 0; l < s.Map.Lanes.Length; l++)
                Assert.AreEqual(Lanes.Ends(s, l, 4), StormAnswers.WaveCharge(s, 4, l) > 0, "lane " + l);
        }

        [Test]
        public void AWellServesItsOwnTownsHeroesOnly()
        {
            foreach (int who in new[] { 2, 0, City })
            {
                var m = Quiet();
                var s = m.State;
                var at = TestWorld.Spot(m, 2, Terrain.Dirt);
                var b = TestWorld.CompleteBuilding(m, 2, "bathhouse", at.X, at.Y);
                if (m.Defs.buildings[b.Def].workers > 0) { b.Assigned = 1; b.HandSet = true; b.Opened = true; b.Workers = 1; }
                foreach (var h in s.Heroes) UnitOf(m, h).Pos = Geo.TileCenter(new TilePos(63, 63));
                var u = UnitOf(m, Teams.At(s, who, 0));
                u.Pos = new Vec2i((at.X + 1) * Geo.Tile, (at.Y - 1) * Geo.Tile);
                u.Hp = u.MaxHp * 30 / 100;
                int hurt = u.Hp;
                WellSystem.Step(s, m.Defs);
                Assert.AreEqual(who == 2, u.Hp > hurt, "a hero of player " + who);
                Assert.AreEqual(who == 2, b.Cooldown > 0);
            }
        }

        [Test]
        public void ABuilderGathersByHandOnNobodyElsesLand()
        {
            var m = Quiet();
            var s = m.State; var d = m.Defs;
            foreach (int p in new[] { 0, City, 3 })
            {
                int may = 0;
                for (int i = 0; i < s.Map.ResourcePoints.Length; i++)
                {
                    bool others = false;
                    for (int q = 0; q < 5; q++) others |= q != p && Placement.InZone(s, d, q, s.Map.ResourcePoints[i].Pos);
                    if (HandGather.May(s, d, p, i)) { may++; Assert.IsFalse(others, "player " + p + " point " + i); }
                }
                Assert.Greater(may, 0, "player " + p + " has somewhere to gather");
            }
        }

        [Test]
        public void EveryAllyCheersWhenACityHeroFalls()
        {
            var m = Quiet();
            var s = m.State;
            foreach (var h in s.Morale.Heroes) h.Morale = 0;
            Kill(m, Teams.At(s, City, 1), Teams.At(s, 3, 0));
            for (int i = 0; i < 3 && Teams.At(s, 0, 0).UnitId != 0; i++) m.Tick();
            foreach (int p in new[] { 0, 2, 3, 4 }) Assert.Greater(s.Morale.Heroes[Teams.At(s, p, 0).Index].Morale, 0, "town " + p);
        }

        [Test]
        public void TheTwoTownObjectivesStayOffWithFive()
        {
            var m = Quiet(null, null, "random");
            Assert.IsFalse(m.State.Objective.On);
            TestWorld.Run(m, 50);
        }

        // Four, three and two towns left of the five: the fight goes on until one team is left, and it is the team that wins.
        [Test]
        public void TheLastTeamStandingWinsWithThreeAndFourTowns()
        {
            var m = Quiet();
            var s = m.State;
            var gone = new List<int>();
            foreach (int p in new[] { 4, 2, 0 })
            {
                m.Enqueue(new Resign { Player = p });
                gone.Add(p);
                TestWorld.Run(m, 150);
                Assert.AreEqual(Winner.None, s.Winner, "towns gone: " + gone.Count);
                foreach (int q in gone) Assert.IsFalse(s.Units.Any(u => u.Owner == q));
                Assert.AreNotEqual(p, Sides.Rival(s, City), "the city turns on a town that stands");
            }
            m.Enqueue(new Resign { Player = City });
            TestWorld.Run(m, 2);
            Assert.AreEqual(Winner.Player0, s.Winner);
            foreach (int p in new[] { 0, 2, 3, 4 }) Assert.IsTrue(Sides.Won(s, p), "also for a town that fell before");
        }

        // One road on each side of the city: each of its fighters sets out on the side its own road leaves by.
        [Test]
        public void TheCitysWaveLeavesByTheGateOfItsOwnRoad()
        {
            var m = Quiet();
            var s = m.State; var d = m.Defs;
            var hall = s.Map.TownHalls[City];
            int w = d.buildings[DefIndex.Building(d, Placement.TownHallId)].width;
            var sides = new HashSet<string>();
            for (int slot = 0; slot < s.Players[City].BoardSlots.Length; slot++)
            {
                var at = WaveSystem.SpawnTile(s, d, City, slot);
                var road = s.Map.Lanes[Lanes.OfSlot(s, d, City, slot)].Waypoints;
                var gate = road[road.Length - 1];
                int x = at.X * 2 + 1 - hall.X * 2 - w, y = at.Y * 2 + 1 - hall.Y * 2 - w, gx = gate.X * 2 + 1 - hall.X * 2 - w, gy = gate.Y * 2 + 1 - hall.Y * 2 - w;
                Assert.Greater(x * gx + y * gy, 0, "slot " + slot + " at " + at.X + "," + at.Y + " for the gate " + gate.X + "," + gate.Y);
                sides.Add((gx > 0) + "/" + (gy > 0));
            }
            Assert.AreEqual(4, sides.Count, "all four roads are used");
            var each = Enumerable.Range(0, s.Players[City].BoardSlots.Length).GroupBy(slot => Lanes.OfSlot(s, d, City, slot)).Select(g => g.Count()).ToList();
            Assert.LessOrEqual(each.Max() - each.Min(), d.rules.boardCols % 4, "and no road carries twice another's: " + string.Join(", ", each));
        }

        [Test]
        public void TheBannerSparesTheAlliesHallsForTheFirstMinutes()
        {
            var m = Quiet();
            var s = m.State; var d = m.Defs;
            foreach (int p in new[] { 0, 2, 3, 4 }) Assert.AreEqual(d.siege.bannerPercent, Siege.BannerPercent(s, d, p), "town " + p);
            Assert.AreEqual(100, Siege.BannerPercent(s, d, City), "the city has its ward instead");
            s.Tick = d.siege.bannerTicks;
            Assert.AreEqual(100, Siege.BannerPercent(s, d, 0));
        }

        [Test]
        public void TheCitysHeroesTakeEveryRoadAndTheFifthIsNotThePlayers()
        {
            var m = Quiet();
            var s = m.State;
            var on = new int[4];
            foreach (var h in s.Heroes) if (h.Owner == City) on[h.Lane]++;
            foreach (int n in on) Assert.GreaterOrEqual(n, 1, string.Join(", ", on));
            Assert.AreEqual(1, on[0], "the player's road has no more than its share");
        }
    }
}
