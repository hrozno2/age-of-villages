using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>What the core game left out (owner, 24 Dec: "cut bonds, cut elites"): no bonds, no elite soldiers.</summary>
    public class StreamCutsTests
    {
        static Match New(bool stream)
        {
            var defs = TestWorld.LoadDefs();
            foreach (var u in defs.units) u.speed = 0;
            foreach (var h in defs.heroes) h.unit.speed = 0;
            return new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5, HouseRules = stream ? "stream" : null }, defs);
        }

        // A hero of town 0 and a soldier of the kind it is bonded to beside it on its trail: the extra damage that soldier gets.
        static int BondBonus(bool stream)
        {
            var m = New(stream);
            var s = m.State;
            var d = m.Defs;
            var h = s.Heroes.First(x => x.Owner == 0 && d.heroes[x.Def].bond != null && d.heroes[x.Def].bond.kind != "Row");
            h.Lane = 1;
            var hu = HeroSystem.HeroUnit(s, h);
            var at = Geo.TileCenter(s.Map.Lanes[1].Waypoints[s.Map.Lanes[1].Waypoints.Length / 2]);
            hu.Pos = at;
            var bonded = d.units.First(u => Bonds.IsBonded(d, d.heroes[h.Def], TestWorld.SpawnUnit(m, 0, u.id, new TilePos(1, 1))));
            s.Units.RemoveAll(u => !u.IsHero);
            var soldier = TestWorld.SpawnUnit(m, 0, bonded.id, new TilePos(0, 0));
            soldier.Pos = new Vec2i(at.X + 300, at.Y);
            soldier.Lane = 1;
            return TeamSystem.AttackBonusPercent(s, d, soldier) + 1000 * Bonds.CountNear(s, d, h, hu, 99);
        }

        [Test]
        public void HeroesAndTheirKindOfSoldierGainNothingTogetherInTheCoreGame()
        {
            Assert.Greater(BondBonus(false), 0, "the old game keeps its bonds");
            Assert.AreEqual(0, BondBonus(true), "no bond damage and no bonded soldiers counted for abilities");
        }

        [Test]
        public void NoSoldierIsAnEliteInTheCoreGame()
        {
            var m = New(true);
            var s = m.State;
            foreach (var p in s.Players) p.Wood = p.Gold = p.Food = 5000000;
            m.Defs.houseRules.stream.column.everyTicks = 100000; // no wagons from the full stores
            int def = DefIndex.Building(m.Defs, "sheriff");
            var hall = s.Map.TownHalls[0];
            Building b = null;
            for (int r = 4; r < 14 && b == null; r++)
                for (int y = -r; y <= r && b == null; y++)
                    for (int x = -r; x <= r && b == null; x++)
                    {
                        var at = new TilePos(hall.X + x, hall.Y + y);
                        if (Placement.Validate(s, m.Defs, 0, def, at) != PlacementResult.Ok) continue;
                        m.Enqueue(new PlaceBuilding { Player = 0, Def = def, Origin = at });
                        m.Tick();
                        b = s.Buildings.Last(z => z.Owner == 0 && z.Def == def);
                        b.BuildProgress = m.Defs.buildings[def].buildTicks;
                    }
            Assert.IsNotNull(b, "room for a sheriff");
            // At its top level, where elites used to come from.
            var e = TownTech.Entry(s, b.Id);
            if (e == null) s.Tech.Buildings.Add(e = new BuildingTech { BuildingId = b.Id });
            e.Level = m.Defs.tech.maxLevel;
            var seen = new System.Collections.Generic.Dictionary<int, Unit>();
            for (int i = 0; i < 4000 && seen.Count < 12; i++)
            {
                m.Tick();
                foreach (var u in s.Units) if (u.Owner == 0 && !u.IsHero && !seen.ContainsKey(u.Id)) seen[u.Id] = u;
            }
            Assert.GreaterOrEqual(seen.Count, 12, "a dozen soldiers out");
            Assert.IsTrue(seen.Values.All(u => u.Star == 1), "no soldier sent as an elite");
            Assert.AreEqual(1, seen.Values.Select(u => u.MaxHp).Distinct().Count(), "every one as strong as the next");
        }
    }
}
