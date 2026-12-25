using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Wood-burning generators. Rebuilt from scratch every tick: a complete, staffed generator whose owner has wood
    /// burns it and powers every complete building of that owner within powerRadius tiles of its footprint. In the core
    /// game everything else counts as powered, and only the electric buildings (requiresPower) need a generator in reach.
    /// </summary>
    public static class PowerSystem
    {
        const int TicksPerMinute = 600;

        public static void Step(MatchState s, GameDefs d)
        {
            var running = s.Running ?? (s.Running = new List<Building>());
            running.Clear();
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                b.Powered = Stream.On(s) && b.Complete && !d.buildings[b.Def].requiresPower; // the core game: only the electric buildings need a generator
                if (!IsRunning(s, d, b)) continue;
                Burn(s.Players[b.Owner], d.buildings[b.Def], b);
                running.Add(b);
            }
            if (running.Count == 0) return;

            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (!b.Complete) continue;
                var def = d.buildings[b.Def];
                for (int g = 0; g < running.Count && !b.Powered; g++)
                {
                    var gen = running[g];
                    b.Powered = gen.Owner == b.Owner && Reaches(s, d, gen, def, b.Origin);
                }
            }
        }

        // Tiles between the two footprints along each axis; at most the generator's radius on both means in range.
        static bool Reaches(MatchState s, GameDefs d, Building gen, BuildingDef def, TilePos origin)
        {
            var genDef = d.buildings[gen.Def];
            int radius = genDef.powerRadius + EconSystem.GeneratorRadiusPlus(s, d, gen); // economy catch-up round: generator levels
            return Modifiers.Gap(origin.X, def.width, gen.Origin.X, genDef.width) <= radius && Modifiers.Gap(origin.Y, def.height, gen.Origin.Y, genDef.height) <= radius;
        }

        /// <summary>Whether a generator of the player, running or not, reaches a building of this def at this spot: for the one who is about to place it.</summary>
        public static bool InReach(MatchState s, GameDefs d, int player, BuildingDef def, TilePos origin)
        {
            foreach (var g in s.Buildings)
                if (g.Owner == player && g.Hp > 0 && d.buildings[g.Def].powerRadius > 0 && Reaches(s, d, g, def, origin)) return true;
            return false;
        }

        /// <summary>
        /// Whether this building is a generator that runs (burns wood and gives power) at the town's present state:
        /// complete, staffed and its owner has wood (in the core game more than it keeps back). Read-only; this system and the rate query both use it.
        /// </summary>
        public static bool IsRunning(MatchState s, GameDefs d, Building b)
        {
            var def = d.buildings[b.Def];
            if (def.powerRadius <= 0 || !b.Complete || b.Workers <= 0) return false;
            if (b.Owner < 0 || b.Owner >= s.Players.Length) return false;
            return s.Players[b.Owner].Wood > (Stream.On(s) ? d.houseRules.stream.generatorKeepsWood * 1000 : 0);
        }

        public enum Lack : byte { None, NoGenerator, GeneratorIdle, OutOfReach }

        /// <summary>Why a building that needs power has none: no generator of its owner, none of them running (unstaffed,
        /// unfinished or out of wood), or none in reach. None when it is powered or needs no power. Read-only, for its card.</summary>
        public static Lack Why(MatchState s, GameDefs d, Building b)
        {
            if (b.Powered || !d.buildings[b.Def].requiresPower) return Lack.None;
            bool any = false, running = false;
            foreach (var g in s.Buildings)
            {
                if (g.Owner != b.Owner || g.Hp <= 0 || d.buildings[g.Def].powerRadius <= 0) continue;
                any = true;
                running |= IsRunning(s, d, g);
            }
            return !any ? Lack.NoGenerator : !running ? Lack.GeneratorIdle : Lack.OutOfReach;
        }

        /// <summary>Milli-wood a running generator of this def burns a minute; 0 for anything that is no generator.</summary>
        public static long BurnPerMinute(BuildingDef def)
        {
            return def.powerRadius > 0 ? def.woodBurnPerMinute * 1000L : 0;
        }

        // BurnPerMinute / 600 milli-wood per tick, carrying the remainder; wood never goes below 0.
        static void Burn(PlayerState owner, BuildingDef def, Building b)
        {
            long numerator = BurnPerMinute(def) + b.BurnRemainder;
            int whole = (int)(numerator / TicksPerMinute);
            b.BurnRemainder = (int)(numerator % TicksPerMinute);
            owner.Wood = owner.Wood > whole ? owner.Wood - whole : 0;
        }
    }
}
