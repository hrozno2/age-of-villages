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
        /// <summary>The heroes' rounds until then: the longest stop at their own front tower, and how long before the end they are back there.</summary>
        public int roundStopTicks, roundReadyTicks;
        /// <summary>The stream's numbers of the same names; kindPercent: percent on the ticks of the kinds with a clock of their own.</summary>
        public int everyTicks, perBuilding, kindPercent, structurePercent, botAllFromTick, allTicks, allWaitTicks, campPercent;
        /// <summary>The end: High noon, its steps, Sundown, and what the hall takes.</summary>
        public int noonTicks, noonStepTicks, sundownTicks, hallDamagePercent;
        /// <summary>From High noon: percent more damage the soldiers do for each trail tower their town has more than the enemy.</summary>
        public int leadPercent;
        /// <summary>Heroes' splash over soldiers, and how much faster soldiers march each High noon step, in this pace.</summary>
        public int heroSplashPercent, heroSplashPerLevel, noonSpeedPercent;
        /// <summary>Percent of their damage that all towers keep: half the soldiers come at them.</summary>
        public int towerDamagePercent;
        /// <summary>However many attack, a trail tower stands at least this many ticks from full health, a Town Hall this many.</summary>
        public int towerFallTicks, hallFallTicks;
        /// <summary>Each High noon step lets them fall this many percent faster, but never sooner than these.</summary>
        public int noonFallPercent, towerFallLeast, hallFallLeast;
        /// <summary>From this tick nobody repairs a trail tower, so what an attack takes stays taken and the match ends.</summary>
        public int repairUntilTick;
        public int startPopulation, startWood, hallHousing;
        /// <summary>The first and every next train, and the same for the map's own big event.</summary>
        public int trainFirstTicks, trainEveryTicks, eventFirstTicks, eventEveryTicks;
        /// <summary>The computer picks its play style no sooner.</summary>
        public int botStyleTicks;
        /// <summary>Hero levels, and by hall tier its price and the tick from which the computer saves for it.</summary>
        public List<int> heroLevelXp, hallWood, hallGold, botSaveTierTicks;

        internal static void Extend(GameDefs d)
        {
            var r = d.houseRules.stream;
            var p = r.pace;
            if (p == null || p.everyTicks < 1 || r.paced) return;
            r.paced = true;
            r.everyTicks = p.everyTicks; r.perBuilding = p.perBuilding; r.structurePercent = p.structurePercent; r.noonTicks = p.noonTicks; r.noonSpeedPercent = p.noonSpeedPercent; r.heroSplashPercent = p.heroSplashPercent; r.heroSplashPerLevel = p.heroSplashPerLevel;
            r.botAllFromTick = p.botAllFromTick; r.allTicks = p.allTicks; r.allWaitTicks = p.allWaitTicks; r.campPercent = p.campPercent;
            foreach (var k in r.kinds) k.everyTicks = k.everyTicks * p.kindPercent / 100;
            r.deep.covens.firstTick = Math.Max(r.deep.covens.firstTick, p.openingTicks);
            d.lane.highNoonStepTicks = p.noonStepTicks; d.lane.sundownTicks = p.sundownTicks; d.lane.hallDamagePercent = p.hallDamagePercent;
            d.rules.startPopulation = p.startPopulation; d.rules.startWood = p.startWood; d.buildings[DefIndex.Building(d, Placement.TownHallId)].housing = p.hallHousing; d.rules.heroLevelXp = p.heroLevelXp;
            d.train.firstRunTicks = p.trainFirstTicks; d.train.intervalTicks = p.trainEveryTicks;
            foreach (var b in d.buildings) b.towerDamage = b.towerDamage * p.towerDamagePercent / 100;
            foreach (var e in d.mapEvents.events) { e.firstTicks = p.eventFirstTicks; e.intervalTicks = p.eventEveryTicks; }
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

        /// <summary>
        /// Where a hero's round leads in the opening: from its own front tower, where the soldiers will wait, to the town, on to a
        /// neighbouring trail's front tower and back to its own, in time for the gates. The place it walked to last says which is next.
        /// </summary>
        internal static Vec2i Round(MatchState s, GameDefs d, HeroState h, Unit hero, Vec2i last)
        {
            var p = d.houseRules.stream.pace;
            int next = h.Lane + Stream.Turn(s, d, h.Owner); // the map is turned half round: the same neighbour for both towns
            if (next < 0 || next >= s.Map.Lanes.Length) next = Math.Max(0, 2 * h.Lane - next);
            Vec2i own = AtFront(s, d, h.Owner, h.Lane), other = AtFront(s, d, h.Owner, next);
            long back = Geo.ISqrt(Geo.DistSq(hero.Pos, own)) * 5 / 4 / Math.Max(1, UnitStats.Of(s, d, hero).speed);
            if (TicksToOpen(s, d) <= p.roundReadyTicks + back) return own;
            bool there = Geo.DistSq(hero.Pos, last) <= 4L * Geo.Tile * Geo.Tile;
            if (Same(last, own)) return there && (s.Tick + h.Slot * p.roundStopTicks / s.TeamSize) % p.roundStopTicks == 0 ? HeroRoute.ArrivalPoint(s, d, h) : own;
            if (HeroRoute.OnPlaza(s, d, h.Owner, last)) return there ? other : HeroRoute.ArrivalPoint(s, d, h);
            return Same(last, other) && !there ? other : own;
        }

        static bool Same(Vec2i a, Vec2i b) { return a.X == b.X && a.Y == b.Y; }

        static Vec2i AtFront(MatchState s, GameDefs d, int owner, int lane)
        {
            var b = Lanes.Front(s, d, owner, lane);
            return HeroRoute.OnTrail(s, lane, owner, b == null ? Defence.HallCentre(s, d, owner) : Geo.TileCenter(b.Origin));
        }

        /// <summary>In the opening a hero does not go after what stands past the middle; what it can hit from where it is, it hits.</summary>
        internal static void LetGo(MatchState s, GameDefs d, Unit hero)
        {
            if (hero.TargetEntityId == 0 || !Opening(s, d) || !MovementSystem.LiveTargetPoint(s, d, hero.TargetEntityId, hero.Pos, out var at)) return;
            long range = UnitStats.Of(s, d, hero).range;
            if (Beyond(s, d, hero.Owner, at) && Geo.DistSq(at, hero.Pos) > range * range) hero.TargetEntityId = 0;
        }

        /// <summary>The safety net: in the opening a hero turns back at the middle, whatever took it there.</summary>
        public static void Hold(MatchState s, GameDefs d, Unit u, Vec2i was)
        {
            if (!u.IsHero || u.Hp <= 0 || !Opening(s, d) || !Beyond(s, d, u.Owner, u.Pos)) return;
            if (Past(s, d, u.Owner, u.Pos) > Past(s, d, u.Owner, was)) u.Pos = was;
        }

        internal static int Lead(MatchState s, GameDefs d, int player, int damage)
        {
            if (LaneSystem.HighNoonSteps(s, d) == 0) return damage;
            int more = LaneSystem.Towers(s, d, player) - LaneSystem.Towers(s, d, Sides.Rival(s, player));
            return more <= 0 ? damage : (int)((long)damage * (100 + more * d.houseRules.stream.pace.leadPercent) / 100);
        }

        internal static bool PastRepair(MatchState s, GameDefs d, Building b)
        {
            return On(s, d) && s.Tick >= d.houseRules.stream.pace.repairUntilTick && EconSystem.IsLaneTower(d, b);
        }

        /// <summary>What a trail tower or hall may take now of this damage: in one second no more than its share of the shortest fall.</summary>
        internal static int Slowly(MatchState s, GameDefs d, Building b, int damage)
        {
            int tier = d.buildings[b.Def].laneTier;
            if (tier <= 0 || damage <= 0 || !On(s, d)) return damage;
            var p = d.houseRules.stream.pace;
            if (b.FallSecond != s.Tick / 10) { b.FallSecond = s.Tick / 10; b.FallTaken = 0; }
            int most = (int)(TownTech.MaxHp(s, d, b) * 10L / FallTicks(s, d, tier));
            damage = Math.Min(damage, Math.Max(0, most - b.FallTaken));
            b.FallTaken += damage;
            return damage;
        }

        /// <summary>The shortest time in which a trail tower or hall (tier 3) can fall from full health now.</summary>
        public static int FallTicks(MatchState s, GameDefs d, int tier)
        {
            var p = d.houseRules.stream.pace;
            int ticks = tier >= 3 ? p.hallFallTicks : p.towerFallTicks, least = tier >= 3 ? p.hallFallLeast : p.towerFallLeast;
            for (int i = LaneSystem.HighNoonSteps(s, d); i > 0 && ticks > least; i--) ticks = ticks * 100 / (100 + p.noonFallPercent);
            return Math.Max(least, ticks);
        }

        /// <summary>Whether this point is past the middle, seen from the player's town.</summary>
        internal static bool Beyond(MatchState s, GameDefs d, int player, Vec2i at)
        {
            return Past(s, d, player, at) > 0;
        }

        /// <summary>The map's tiles on the player's own half.</summary>
        internal static bool[] OwnHalf(MatchState s, GameDefs d, int player)
        {
            var own = new bool[s.Map.Width * s.Map.Height];
            Vec2i home = Defence.HallCentre(s, d, player), theirs = Defence.HallCentre(s, d, Sides.Rival(s, player));
            for (int i = 0; i < own.Length; i++)
            {
                var at = Geo.TileCenter(new TilePos(i % s.Map.Width, i / s.Map.Width));
                own[i] = Geo.DistSq(at, home) <= Geo.DistSq(at, theirs);
            }
            return own;
        }

        // How far past the middle, as the two squared distances apart: it grows straight across, also for one who walks sideways.
        static long Past(MatchState s, GameDefs d, int player, Vec2i at)
        {
            return Geo.DistSq(at, Defence.HallCentre(s, d, player)) - Geo.DistSq(at, Defence.HallCentre(s, d, Sides.Rival(s, player)));
        }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            var p = d.houseRules.stream.pace;
            int tiers = d.tech == null || d.tech.hallTiers == null ? 0 : d.tech.hallTiers.Count;
            if (p == null || p.everyTicks == 0 || tiers == 0) return; // without a hall tier the tech block says so itself
            if (p.openingTicks < 0 || p.roundStopTicks < 1 || p.roundReadyTicks < 0 || p.everyTicks < 1 || p.perBuilding < 1 || p.kindPercent < 1 || p.structurePercent < 1 || p.noonStepTicks < 1 || p.noonTicks <= p.openingTicks || p.sundownTicks <= p.noonTicks || p.hallDamagePercent < 1 || p.startPopulation < 1 || p.hallHousing < p.startPopulation || p.towerDamagePercent < 1 || p.leadPercent < 0 || p.towerFallLeast < 10 || p.hallFallLeast < 10 || p.towerFallTicks < p.towerFallLeast || p.hallFallTicks < p.hallFallLeast || p.noonFallPercent < 0 || p.allTicks < 1 || p.allWaitTicks < p.allTicks || p.trainEveryTicks < 1 || p.eventEveryTicks < 1
                || p.heroLevelXp == null || p.heroLevelXp.Count != d.rules.heroLevelXp.Count || p.hallWood == null || p.hallWood.Count != tiers || p.hallGold == null || p.hallGold.Count != tiers || p.botSaveTierTicks == null)
                errors.Add("houseRules.stream.pace: opening before High noon before Sundown, every number at least 1, a hero xp for every level and a price for every hall tier");
        }
    }
}
