using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>What the tests of the three deep races share: a core match with the race on seat 0, its picks, buildings and soldiers.</summary>
    static class DeepTestWorld
    {
        public static Match New(string race, int seed = 1, MapLayout map = MapLayout.Badlands)
        {
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(map, seed), Seed = seed, TeamSize = 5, HouseRules = "stream", Races = new[] { race, "human" } }, TestWorld.LoadDefs());
            foreach (var p in m.State.Players) p.Wood = p.Stone = p.Gold = p.Food = 9000000;
            return m;
        }

        public static void Run(Match m, int ticks) { for (int i = 0; i < ticks; i++) m.Tick(); }

        public static void Send(Match m, Command c) { m.Enqueue(c); m.Tick(); }

        /// <summary>The build, and the options named of its two pairs.</summary>
        public static void Pick(Match m, string build, string town = null, string boom = null)
        {
            var builds = BuildBoard.Rules(m.Defs).builds;
            int b = builds.FindIndex(x => x.id == build);
            Send(m, new PickBuild { Player = 0, Build = b });
            Assert.AreEqual(b, BuildBoard.BuildOf(m.State, 0), build);
            m.State.Tech.Players[0].HallTier = 3;
            if (town != null) Send(m, new PickBranch { Player = 0, Step = 0, Option = builds[b].town.FindIndex(x => x.id == town) });
            if (boom != null) Send(m, new PickBranch { Player = 0, Step = 1, Option = builds[b].boomtown.FindIndex(x => x.id == boom) });
            if (town != null) Assert.GreaterOrEqual(BuildBoard.BranchOf(m.State, 0, 0), 0, town);
            if (boom != null) Assert.GreaterOrEqual(BuildBoard.BranchOf(m.State, 0, 1), 0, boom);
        }

        /// <summary>A finished, staffed building of seat 0's at the first place that takes it, all its soldiers to this trail.</summary>
        public static Building Put(Match m, string id, int lane = 0)
        {
            var s = m.State;
            int def = DefIndex.Building(m.Defs, id);
            var hall = s.Map.TownHalls[0];
            for (int r = 4; r < 20; r++)
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x++)
                    {
                        var at = new TilePos(hall.X + x, hall.Y + y);
                        if (Placement.Validate(s, m.Defs, 0, def, at) != PlacementResult.Ok) continue;
                        Send(m, new PlaceBuilding { Player = 0, Def = def, Origin = at });
                        var b = s.Buildings.Last(o => o.Owner == 0 && o.Def == def);
                        b.Complete = true; b.Hp = TownTech.MaxHp(s, m.Defs, b);
                        s.Builders[0].Queue.Clear();
                        if (Stream.LaneOf(s, b.Id) >= 0) Send(m, new SetBuildingLane { Player = 0, BuildingId = b.Id, Lane = lane });
                        return b;
                    }
            Assert.Fail("no room for " + id);
            return null;
        }

        /// <summary>A soldier of this side standing still here, tough enough to last the test.</summary>
        public static Unit Soldier(Match m, int owner, Vec2i at, string unit = "deputy", int lane = 0)
        {
            var u = new Unit { Id = m.State.NextEntityId++, Owner = owner, Def = DefIndex.Unit(m.Defs, unit), Slot = -1, Lane = lane, Pos = at, Hp = 5000, MaxHp = 5000, PlainMaxHp = 5000, Damage = 100, PlainDamage = 100, CooldownTicks = 10 };
            m.State.Units.Add(u);
            return u;
        }

        /// <summary>The middle of the trail.</summary>
        public static Vec2i Mid(Match m, int lane = 0)
        {
            var w = m.State.Map.Lanes[lane].Waypoints;
            return Geo.TileCenter(w[w.Length / 2]);
        }

        public static Vec2i Beside(Vec2i at, int x, int y = 0) { return new Vec2i(at.X + x, at.Y + y); }

        /// <summary>Bots on both seats for this long.</summary>
        public static void Play(Match m, int ticks)
        {
            var bots = new[] { new BotController(1, 5), new BotController(0, 6) };
            var commands = new List<Command>();
            for (int i = 0; i < ticks && m.State.Winner == Winner.None; i++)
            {
                if (m.State.Tick % MatchSession.BotThinkInterval == 0) foreach (var b in bots) { commands.Clear(); b.Think(m, commands); foreach (var c in commands) m.Enqueue(c); }
                m.Tick();
            }
        }

        /// <summary>A match with this race, saved in the middle, loads and goes on exactly the same.</summary>
        public static void SavesAndGoesOn(string race, System.Func<DeepSide, bool> busy)
        {
            var d = TestWorld.LoadDefs();
            var a = new MatchSession(MapLayout.Badlands, 3, 5, 0, d, races: new[] { race, "human" }, houseRules: "stream") { BotPlaysHuman = true };
            for (int i = 0; i < 9000 && !busy(a.Match.State.HouseRules.Deep.Sides[0]); i++) a.Step();
            Assert.IsTrue(busy(a.Match.State.HouseRules.Deep.Sides[0]), "the mechanic is under way at the save");
            var b = SaveFile.Load(SaveFile.Parse(SaveFile.From(a).Write()), TestWorld.LoadDefs(), out string error);
            Assert.IsNotNull(b, error);
            Assert.AreEqual(a.Match.Checksum(), b.Match.Checksum(), "at the load");
            for (int i = 0; i < 600; i++) { a.Step(); b.Step(); }
            Assert.AreEqual(a.Match.Checksum(), b.Match.Checksum(), "a minute later");
        }
    }
}
