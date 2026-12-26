using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The lane stream's mutable state (stream A); every field is in <see cref="LaneSystem.Checksum"/>.</summary>
    public sealed class LaneState
    {
        /// <summary>True once a match ended at Sundown (minute 40) on structure health, not on a fallen hall.</summary>
        public bool Sundown;
        /// <summary>The neutral camps and the boss (see <see cref="Camps"/>); empty without lanes. Never null after Init.</summary>
        public Camp[] Camps = new Camp[0];
        /// <summary>Per player: ticks of Thunderbird buff left, camps cleared (the boss included) and Thunderbirds killed.</summary>
        public int[] BuffTicks = new int[2], CampsCleared = new int[2], BossKills = new int[2];
        /// <summary>The Badlands railway (see <see cref="TrainSystem"/>); never null.</summary>
        public TrainState Train = new TrainState();
        /// <summary>Map events round: the layout's events (see <see cref="MapEventSystem"/>); never null.</summary>
        public MapEventsState Events = new MapEventsState();
    }

    /// <summary>The lane stream's numbers, read from the "lane" block of defs.json (stream A). A missing block loads as an empty object.</summary>
    [Serializable]
    public class LaneRules
    {
        /// <summary>A tile is in a lane's corridor when it lies within this many tiles of the lane's waypoint line.</summary>
        public int corridorHalfWidth;
        /// <summary>A lane's flow field multiplies the terrain cost of every tile outside that lane's corridor by this.</summary>
        public int offLanePathFactor;
        /// <summary>The tick of High noon, step 1 (minute 20).</summary>
        public int highNoonStartTicks;
        /// <summary>Ticks between High noon steps (one minute).</summary>
        public int highNoonStepTicks;
        /// <summary>Percent points the shielded-damage percent gains per High noon step.</summary>
        public int highNoonShieldStepPercent;
        /// <summary>Percent points of creep damage gained per High noon step.</summary>
        public int highNoonCreepDamageStepPercent;
        /// <summary>The tick the match ends on structure health (minute 40).</summary>
        public int sundownTicks;
        /// <summary>Integration pass: percent of the damage a lane tower (tier 1, 2) and the hall (tier 3) take on a map with lanes; 0 means 100.</summary>
        public int structureDamagePercent, hallDamagePercent;
        /// <summary>On a map with one road, where all five heroes meet every tower together: the percent of a hero's damage
        /// a tower or hall takes while none of the hero's soldiers stands within loneHeroRange (milli-tiles); 0 means 100.</summary>
        public int loneHeroStructurePercent, loneHeroRange;
        /// <summary>Neutral camps (see <see cref="Camps"/>): the monsters, the camp kinds (the boss is one), how far a camp
        /// chases (milli-tiles) and in what radius (tiles) heroes share a clear.</summary>
        public List<UnitDef> campUnits;
        public List<CampKind> campKinds;
        public int campLeash, campRewardRadius;
        /// <summary>A hero starts a camp at jungleHpPercent hp or more; the boss at bossHpPercent, within bossCallRange
        /// (milli-tiles), once bossMinHeroes of its side are fit for it. bossScore is the hero scorer's score for it.</summary>
        public int jungleHpPercent, bossHpPercent, bossCallRange, bossMinHeroes, bossScore;
        /// <summary>The Thunderbird's buff: how long, and the extra damage percent (and more against buildings).</summary>
        public int bossBuffTicks, bossBuffDamagePercent, bossBuffStructurePercent;
    }

    /// <summary>
    /// The lane stream's system (stream A), already wired into the tick, the command switch, the checksum and the defs
    /// validation. Empty in round 0: edit this file instead of the shared ones.
    /// </summary>
    public static class LaneSystem
    {
        /// <summary>Called at the end of <c>CreateState</c>, once the rest of the match exists.</summary>
        internal static void Init(MatchState s, GameDefs d)
        {
            Camps.Init(s, d);
            TrainSystem.Init(s, d);
            MapEventSystem.Init(s, d);
        }

        /// <summary>Runs once per tick at this system's place in the tick order (see Match.Tick).</summary>
        internal static void Step(MatchState s, GameDefs d)
        {
            if (s.Lane.Camps.Length > 0) Camps.Step(s, d);
            TrainSystem.Step(s, d);
            MapEventSystem.Step(s, d);
        }

        /// <summary>Applies the command if it is this stream's and returns true; returns false for any other. An invalid command of its own is ignored, never thrown on.</summary>
        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            return false;
        }

        /// <summary>Adds all of this stream's mutable state to the match checksum.</summary>
        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            h.Add(s.Lane.Sundown);
            Camps.Checksum(s, ref h);
            if (s.Map.Arroyo != null && s.Map.Arroyo.Length >= 2) TrainSystem.Checksum(s, ref h);
            MapEventSystem.Checksum(s, ref h); // nothing on a map without events
        }

        /// <summary>High noon and Sundown apply only on a map with lanes, so OneLane and ThreeLanes do not move.</summary>
        public static bool EndingRulesApply(MatchState s)
        {
            return LaneRoutes.Active(s) && !TrainingSystem.On(s); // a tutorial mission has no sundown
        }

        /// <summary>Only the old game ends by the clock; the core game has no time limit.</summary>
        public static bool SundownApplies(MatchState s) { return EndingRulesApply(s) && !Stream.On(s); }

        /// <summary>Death March, the core game's last phase (owner, 26 Dec 2026): no shield, armor, resist, cover or ward counts any more and all damage is deathMarchPercent of itself.</summary>
        public static bool DeathMarch(MatchState s, GameDefs d) { return Stream.On(s) && EndingRulesApply(s) && s.Tick >= d.houseRules.stream.deathMarchTicks; }

        /// <summary>What Death March makes of all damage now, in percent: a step more every minute, so a match cannot go on for ever.</summary>
        public static int DeathMarchPercent(MatchState s, GameDefs d)
        {
            var r = d.houseRules.stream;
            return !DeathMarch(s, d) ? 100 : r.deathMarchPercent + (s.Tick - r.deathMarchTicks) / 600 * r.deathMarchGrowPercent;
        }

        /// <summary>The tick High noon begins.</summary>
        public static int HighNoonStart(MatchState s, GameDefs d) { return Stream.On(s) ? d.houseRules.stream.noonTicks : d.lane.highNoonStartTicks; }

        /// <summary>0 before High noon (or without lanes); 1 from its first tick, one more every highNoonStepTicks; in the core game no more than noonSteps.</summary>
        public static int HighNoonSteps(MatchState s, GameDefs d)
        {
            var r = d.lane;
            int start = HighNoonStart(s, d);
            if (!EndingRulesApply(s) || s.Tick < start) return 0;
            int steps = (s.Tick - start) / r.highNoonStepTicks + 1;
            return Stream.On(s) ? System.Math.Min(d.houseRules.stream.noonSteps, steps) : steps;
        }

        /// <summary>Percent High noon adds to a soldier's damage now.</summary>
        public static int NoonDamagePercent(MatchState s, GameDefs d)
        {
            return HighNoonSteps(s, d) * (Stream.On(s) ? d.houseRules.stream.noonDamagePercent : d.lane.highNoonCreepDamageStepPercent);
        }

        /// <summary>Percent points High noon takes off the protection of towers, halls and walls now.</summary>
        public static int NoonShieldPercent(MatchState s, GameDefs d)
        {
            return HighNoonSteps(s, d) * (Stream.On(s) ? d.houseRules.stream.noonShieldPercent : d.lane.highNoonShieldStepPercent);
        }

        /// <summary>The share of damage a shielded lane structure takes, weakening each High noon step, at most 100.</summary>
        public static int ShieldedDamagePercent(MatchState s, GameDefs d)
        {
            long p = d.rules.shieldedDamagePercent + (long)NoonShieldPercent(s, d);
            return (int)System.Math.Min(100L, p);
        }

        /// <summary>Damage a building takes after lane.structureDamagePercent / hallDamagePercent (lane structures on maps with lanes only).</summary>
        public static int StructureDamage(MatchState s, GameDefs d, Building b, int damage)
        {
            int tier = d.buildings[b.Def].laneTier;
            int p = d.lane == null ? 0
                : Stream.On(s) ? (tier >= 3 ? d.houseRules.stream.hallPercent : d.houseRules.stream.structurePercent) // the core game has its own two
                : tier >= 3 ? d.lane.hallDamagePercent : d.lane.structureDamagePercent;
            if (p <= 0 || damage <= 0 || tier <= 0 || !EndingRulesApply(s)) return damage;
            return (int)((long)damage * p / 100);
        }

        /// <summary>A hero's damage to a tower or hall with no soldiers of its own beside it, on a map with one road.</summary>
        public static int LoneHeroDamage(MatchState s, GameDefs d, Unit u, Building b, int damage)
        {
            int p = d.lane == null ? 0 : d.lane.loneHeroStructurePercent;
            if (p <= 0 || damage <= 0 || !u.IsHero || d.buildings[b.Def].laneTier <= 0 || DeathMarch(s, d)) return damage;
            if (s.Map.Lanes == null || s.Map.Lanes.Length != 1 || !EndingRulesApply(s)) return damage;
            long reach = (long)d.lane.loneHeroRange * d.lane.loneHeroRange;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var v = s.Units[i];
                if (v.Owner == u.Owner && !v.IsHero && v.Hp > 0 && Geo.DistSq(v.Pos, u.Pos) <= reach) return damage;
            }
            return (int)System.Math.Max(1L, (long)damage * p / 100);
        }

        /// <summary>A creep's damage after High noon; heroes are not scaled. At least 1 when the damage was.</summary>
        public static int CreepDamage(MatchState s, GameDefs d, Unit u, int damage)
        {
            if (u.IsHero) return damage;
            int more = NoonDamagePercent(s, d);
            if (more == 0) return damage;
            int scaled = (int)((long)damage * (100L + more) / 100);
            return damage >= 1 && scaled < 1 ? 1 : scaled;
        }

        /// <summary>Hit points left on the owner's towers and hall (buildings with a laneTier above 0).</summary>
        public static int StructureHealth(MatchState s, int owner, GameDefs d)
        {
            int sum = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner == owner && b.Hp > 0 && d.buildings[b.Def].laneTier > 0) sum += b.Hp;
            }
            return sum;
        }

        /// <summary>Ticks until High noon starts, never below 0 (for the HUD).</summary>
        public static int TicksToHighNoon(MatchState s, GameDefs d)
        {
            return System.Math.Max(0, HighNoonStart(s, d) - s.Tick);
        }

        /// <summary>Ticks until Sundown, never below 0 (for the HUD).</summary>
        public static int TicksToSundown(MatchState s, GameDefs d)
        {
            return System.Math.Max(0, d.lane.sundownTicks - s.Tick);
        }

        /// <summary>Adds one message per fault in <c>d.lane</c>. Errors must start with <c>lane.</c> so a missing block can be told from a real fault.</summary>
        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = d.lane;
            if (r.corridorHalfWidth < 3)
                errors.Add("lane.corridorHalfWidth must be at least 3 (the lane's dirt is 2 tiles either side)");
            if (r.offLanePathFactor < 1)
                errors.Add("lane.offLanePathFactor must be at least 1");
            if (r.highNoonStepTicks < 1)
                errors.Add("lane.highNoonStepTicks must be at least 1");
            if (r.highNoonStartTicks < 0)
                errors.Add("lane.highNoonStartTicks must not be negative");
            if (r.sundownTicks <= r.highNoonStartTicks)
                errors.Add("lane.sundownTicks must be after lane.highNoonStartTicks");
            if (r.highNoonShieldStepPercent < 0)
                errors.Add("lane.highNoonShieldStepPercent must not be negative");
            if (r.highNoonCreepDamageStepPercent < 0)
                errors.Add("lane.highNoonCreepDamageStepPercent must not be negative");
            Camps.Validate(d, errors);
        }
    }
}
