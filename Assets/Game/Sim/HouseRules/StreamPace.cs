using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// How fast an open match of the core game goes: numbers that take the place of the ones beside it, for this match only.
    /// The campaign's battles and the tutorial's missions, with their own limits and clocks, keep those.
    /// </summary>
    [Serializable]
    public class StreamPace
    {
        /// <summary>Until this tick no soldier leaves its town and no hero crosses the middle.</summary>
        public int openingTicks;
        /// <summary>The stream's numbers of the same names; kindPercent: percent on the ticks of the kinds with a clock of their own.</summary>
        public int everyTicks, perBuilding, kindPercent, structurePercent, botAllFromTick, botAllEveryTicks, botAllTicks;
        /// <summary>The end: High noon, its steps, Sundown, and what the hall takes.</summary>
        public int noonTicks, noonStepTicks, sundownTicks, hallDamagePercent;
        public int startPopulation, trainFirstTicks, trainEveryTicks;
        /// <summary>Hero levels, and by hall tier its price and the tick from which the computer saves for it.</summary>
        public List<int> heroLevelXp, hallWood, hallGold, botSaveTierTicks;

        internal static void Extend(GameDefs d)
        {
            var r = d.houseRules.stream;
            var p = r.pace;
            if (p == null || p.everyTicks < 1 || r.paced) return;
            r.paced = true;
            r.everyTicks = p.everyTicks; r.perBuilding = p.perBuilding; r.structurePercent = p.structurePercent; r.botAllFromTick = p.botAllFromTick; r.botAllEveryTicks = p.botAllEveryTicks; r.botAllTicks = p.botAllTicks; r.noonTicks = p.noonTicks;
            foreach (var k in r.kinds) k.everyTicks = k.everyTicks * p.kindPercent / 100;
            r.deep.covens.firstTick = Math.Max(r.deep.covens.firstTick, p.openingTicks);
            d.lane.highNoonStepTicks = p.noonStepTicks; d.lane.sundownTicks = p.sundownTicks; d.lane.hallDamagePercent = p.hallDamagePercent;
            d.rules.startPopulation = p.startPopulation; d.rules.heroLevelXp = p.heroLevelXp;
            d.train.firstRunTicks = p.trainFirstTicks; d.train.intervalTicks = p.trainEveryTicks;
            d.gather.botSaveTierTicks = p.botSaveTierTicks;
            for (int i = 0; i < d.tech.hallTiers.Count; i++) { d.tech.hallTiers[i].costWood = p.hallWood[i]; d.tech.hallTiers[i].costGold = p.hallGold[i]; }
        }

        /// <summary>Whether an open match of the core game plays: not a battle, a mission or the older game.</summary>
        public static bool On(MatchState s, GameDefs d) { return Stream.On(s) && d.houseRules.stream.paced; }

        /// <summary>Ticks until the first soldiers march and heroes may cross the middle; 0 from then on and in a battle.</summary>
        public static int TicksToOpen(MatchState s, GameDefs d)
        {
            return On(s, d) ? Math.Max(0, d.houseRules.stream.pace.openingTicks - s.Tick) : 0;
        }

        public static bool Opening(MatchState s, GameDefs d) { return TicksToOpen(s, d) > 0; }

        /// <summary>In the opening a hero turns back at the middle, whatever took it there.</summary>
        internal static void Hold(MatchState s, GameDefs d, Unit u, Vec2i was)
        {
            if (!u.IsHero || u.Hp <= 0 || !Opening(s, d) || !Beyond(s, d, u.Owner, u.Pos)) return;
            var home = Defence.HallCentre(s, d, u.Owner);
            if (Geo.DistSq(u.Pos, home) > Geo.DistSq(was, home)) u.Pos = was;
        }

        /// <summary>Whether this point is past the middle, seen from the player's town.</summary>
        internal static bool Beyond(MatchState s, GameDefs d, int player, Vec2i at)
        {
            return Geo.DistSq(at, Defence.HallCentre(s, d, player)) > Geo.DistSq(at, Defence.HallCentre(s, d, Sides.Rival(s, player)));
        }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            var p = d.houseRules.stream.pace;
            if (p == null || p.everyTicks == 0) return;
            int tiers = d.tech.hallTiers.Count;
            if (p.openingTicks < 0 || p.everyTicks < 1 || p.perBuilding < 1 || p.kindPercent < 1 || p.structurePercent < 1 || p.noonStepTicks < 1 || p.noonTicks <= p.openingTicks || p.sundownTicks <= p.noonTicks || p.hallDamagePercent < 1 || p.startPopulation < 1 || p.trainEveryTicks < 1
                || p.heroLevelXp == null || p.heroLevelXp.Count != d.rules.heroLevelXp.Count || p.hallWood == null || p.hallWood.Count != tiers || p.hallGold == null || p.hallGold.Count != tiers || p.botSaveTierTicks == null)
                errors.Add("houseRules.stream.pace: opening before High noon before Sundown, every number at least 1, a hero xp for every level and a price for every hall tier");
        }
    }
}
