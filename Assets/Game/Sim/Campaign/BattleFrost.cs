using System;

namespace AgeOfVillages.Sim
{
    /// <summary>Lights a Campfire or puts it out.</summary>
    public sealed class SetFire : Command
    {
        public int BuildingId;
        public bool On;
    }

    /// <summary>
    /// The frozen town: both towns' buildings work at a part of their speed and thaw by themselves over some minutes. A
    /// burning Campfire thaws every building of its town in its range at once and has them work faster than usual; it eats
    /// wood while it burns. The trails' own towers are not part of a town and never freeze.
    /// </summary>
    public static class BattleFrost
    {
        const int TicksPerMinute = 600;

        public static bool On(MatchState s) { return BattleTwists.Has(s, BattleTwist.Frozen); }

        public static bool IsFire(GameDefs d, int def) { return BattleTwists.Rules(d) != null && d.buildings[def].id == BattleTwists.Rules(d).fire; }

        /// <summary>Whether the building stands in a burning fire's range.</summary>
        public static bool Warm(MatchState s, GameDefs d, Building b)
        {
            foreach (int id in s.Mission.Twist.Burning)
            {
                var f = TownTech.Find(s, id);
                if (f != null && f.Owner == b.Owner && f != b && InRange(d, f, b)) return true;
            }
            return false;
        }

        static bool InRange(GameDefs d, Building fire, Building b)
        {
            BuildingDef fd = d.buildings[fire.Def], bd = d.buildings[b.Def];
            int r = BattleTwists.Rules(d).fireRadius;
            return Modifiers.Gap(b.Origin.X, bd.width, fire.Origin.X, fd.width) <= r && Modifiers.Gap(b.Origin.Y, bd.height, fire.Origin.Y, fd.height) <= r;
        }

        static bool Town(MatchState s, GameDefs d, Building b)
        {
            return b.Owner >= 0 && b.Owner < s.Players.Length && (d.buildings[b.Def].laneTier == 0 || d.buildings[b.Def].id == Placement.TownHallId) && !Walls.IsPieceDef(s, b.Def) && !IsFire(d, b.Def);
        }

        /// <summary>The percent of its usual speed the building works at now; 100 in every other match.</summary>
        public static int Percent(MatchState s, GameDefs d, Building b)
        {
            if (!On(s) || !Town(s, d, b)) return 100;
            var r = BattleTwists.Rules(d);
            if (Warm(s, d, b)) return r.firePercent;
            if (s.Tick >= r.frozenTicks || s.Mission.Twist.Thawed.Contains(b.Id)) return 100;
            return r.frozenPercent + (int)((100L - r.frozenPercent) * s.Tick / r.frozenTicks);
        }

        /// <summary>How many ticks' work the building does this tick: 1, or now and then 0 or 2 so that it comes to <see cref="Percent"/>.</summary>
        internal static int Steps(MatchState s, GameDefs d, Building b)
        {
            int p = Percent(s, d, b);
            return p == 100 ? 1 : (int)((s.Tick + 1L) * p / 100 - (long)s.Tick * p / 100);
        }

        /// <summary>Whether the fire is switched on (it may still be out of wood).</summary>
        public static bool Lit(MatchState s, int buildingId) { return !s.Mission.Twist.FiresOff.Contains(buildingId); }

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            if (!(c is SetFire f)) return false;
            var b = On(s) ? TownTech.Find(s, f.BuildingId) : null;
            if (b == null || b.Owner != f.Player || !IsFire(d, b.Def)) return true;
            s.Mission.Twist.FiresOff.Remove(b.Id);
            if (!f.On) s.Mission.Twist.FiresOff.Add(b.Id);
            return true;
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            if (!On(s)) return;
            var r = BattleTwists.Rules(d);
            var t = s.Mission.Twist;
            t.Burning.Clear();
            foreach (var b in s.Buildings)
            {
                if (!IsFire(d, b.Def) || !b.Complete || b.Hp <= 0 || !Lit(s, b.Id) || b.Owner < 0 || b.Owner >= s.Players.Length) continue;
                var p = s.Players[b.Owner];
                if (p.Wood <= d.houseRules.stream.generatorKeepsWood * 1000) continue; // like a Generator, it leaves some wood to build with
                long burn = r.fireWoodPerMinute * 1000L + b.BurnRemainder;
                b.BurnRemainder = (int)(burn % TicksPerMinute);
                p.Wood = Math.Max(0, p.Wood - (int)(burn / TicksPerMinute));
                t.Burning.Add(b.Id);
            }
            if (t.Burning.Count == 0 || s.Tick >= r.frozenTicks) return;
            foreach (var b in s.Buildings) if (Town(s, d, b) && !t.Thawed.Contains(b.Id) && Warm(s, d, b)) t.Thawed.Add(b.Id);
        }
    }
}
