using System.IO;
using UnityEngine;

namespace AgeOfVillages.Sim.Tests
{
    public static class TestWorld
    {
        const string DefsPath = "Assets/Game/Data/Resources/defs.json";

        /// <summary>
        /// Reads the shipped defs.json, with the pace block off: everything open from the start, as the tests of single
        /// systems were written. Returns a fresh copy each call, so tests may mutate it.
        /// </summary>
        public static GameDefs LoadDefs()
        {
            var d = PacedDefs();
            if (d.pace != null) d.pace.on = false;
            return d;
        }

        /// <summary>The defs exactly as shipped: on the Badlands maps the acts, the openings and the late things are on.</summary>
        /// <summary>The shipped defs with the pace rules switched on (the shipped file may have them off while their tests are red).</summary>
        public static GameDefs PacedDefs()
        {
            var d = JsonUtility.FromJson<GameDefs>(File.ReadAllText(DefsPath));
            if (d.pace != null) d.pace.on = true;
            return d;
        }

        /// <summary>
        /// A new match with the shipped defs, on the three-lane map unless another layout is named, with teams of one
        /// hero unless another team size is named.
        /// </summary>
        public static Match NewMatch(int seed = 1, MapLayout layout = MapLayout.ThreeLanes, int teamSize = 1)
        {
            return NewMatch(LoadDefs(), layout, teamSize, seed);
        }

        /// <summary>A new match with these defs on this layout, with teamSize heroes per player.</summary>
        public static Match NewMatch(GameDefs defs, MapLayout layout, int teamSize, int seed = 1)
        {
            return NewMatch(defs, layout, teamSize, seed, TeamComps.Classic, TeamComps.Classic);
        }

        /// <summary>As NewMatch, with each side's comp pinned (null: drawn from the seed; TeamComps.Classic: today's five).</summary>
        public static Match NewMatch(GameDefs defs, MapLayout layout, int teamSize, int seed, string comp0, string comp1)
        {
            return new Match(new MatchSetup { Map = MapGenerator.Create(layout, seed), Seed = seed, TeamSize = teamSize,
                Comps = new[] { comp0, comp1 } }, defs);
        }

        /// <summary>
        /// Test-only: removes every hero of both teams for good, for tests about units, waves or buildings that would otherwise meet
        /// a hero marching in from the other town. Each HeroState is left dead (no unit, Mode Dead) with a respawn
        /// wait far beyond any test's length, so HeroSystem never brings the hero back.
        /// </summary>
        public static void NoHeroes(Match m)
        {
            m.State.Units.RemoveAll(u => u.IsHero);
            foreach (var h in m.State.Heroes) { h.UnitId = 0; h.Mode = HeroMode.Dead; h.RespawnTicks = 1000000000; }
        }

        public static void Run(Match m, int ticks)
        {
            for (int i = 0; i < ticks; i++) m.Tick();
        }

        /// <summary>Test-only: sets the player's stock of each resource to the given whole units.</summary>
        public static void Give(Match m, int player, int food, int wood, int gold)
        {
            var p = m.State.Players[player];
            p.Food = food * 1000;
            p.Wood = wood * 1000;
            p.Gold = gold * 1000;
        }

        /// <summary>
        /// First origin, in row-major order, where a 2x2 lies wholly on this terrain, wholly inside the
        /// player's build zone and on tiles no building covers. Throws if there is none.
        /// </summary>
        public static TilePos Spot(Match m, int player, Terrain terrain)
        {
            var s = m.State;
            for (int y = 0; y < s.Map.Height - 1; y++)
                for (int x = 0; x < s.Map.Width - 1; x++)
                {
                    bool fits = true;
                    for (int dy = 0; dy < 2 && fits; dy++)
                        for (int dx = 0; dx < 2 && fits; dx++)
                        {
                            var t = new TilePos(x + dx, y + dy);
                            fits = s.Map.At(t.X, t.Y) == terrain && s.Occupancy.BuildingAt(t) == 0
                                && Placement.InZone(s, m.Defs, player, t);
                        }
                    if (fits) return new TilePos(x, y);
                }
            throw new System.InvalidOperationException("no free 2x2 of " + terrain + " in player " + player + "'s zone");
        }

        public static int Def(Match m, string id)
        {
            return DefIndex.Building(m.Defs, id);
        }

        /// <summary>
        /// Test-only: adds a unit at the centre of the tile with the stats WaveSystem gives it when no board trait or
        /// building bonus applies, linked to no board slot (Slot -1).
        /// </summary>
        public static Unit SpawnUnit(Match m, int player, string unitId, TilePos at)
        {
            var s = m.State;
            int defIndex = DefIndex.Unit(m.Defs, unitId);
            if (defIndex < 0) throw new System.ArgumentException("unknown unit id '" + unitId + "'");
            var def = m.Defs.units[defIndex];
            var u = new Unit
            {
                Id = s.NextEntityId++,
                Owner = player,
                Def = defIndex,
                Slot = -1,
                Pos = Geo.TileCenter(at),
                Hp = def.hp,
                MaxHp = def.hp,
                Damage = def.damage,
                CooldownTicks = def.cooldownTicks > 1 ? def.cooldownTicks : 1,
            };
            s.Units.Add(u);
            return u;
        }

        /// <summary>Test-only: adds a finished building at (x, y), bypassing cost, placement rules and the builder.</summary>
        public static Building CompleteBuilding(Match m, int player, string id, int x, int y)
        {
            var s = m.State;
            int defIndex = DefIndex.Building(m.Defs, id);
            if (defIndex < 0) throw new System.ArgumentException("unknown building id '" + id + "'");
            var def = m.Defs.buildings[defIndex];
            var b = new Building
            {
                Id = s.NextEntityId++,
                Owner = player,
                Def = defIndex,
                Origin = new TilePos(x, y),
                Hp = def.hp,
                BuildProgress = def.buildTicks,
                Complete = true,
            };
            s.Buildings.Add(b);
            s.Occupancy.Set(b, def);
            return b;
        }
    }
}
