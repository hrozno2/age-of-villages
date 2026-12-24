using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// What the end page tells (see <see cref="MatchRecap"/>) and the HUD warns of early: a few facts per side and hero.
    /// It only watches the match: nothing reads it back into play, so it is left out of the checksum (the pinned
    /// checksums stay), but it is saved and loaded with the state like everything else.
    /// </summary>
    public sealed class StatsState
    {
        public SideStats[] Sides = new SideStats[0];
        /// <summary>Ticks watched: fewer than the match has when it was loaded from a save older than these counts.</summary>
        public int Watched;
        /// <summary>Health each hero, by its index, has taken off enemy heroes and off enemy buildings (the core game).</summary>
        public int[] ToHeroes = new int[0], ToBuildings = new int[0];
        public List<Moment> Moments = new List<Moment>();
        /// <summary>Every soldier with a lower id has been counted.</summary>
        public int NextSoldier;
    }

    public enum MomentKind : byte { TowerFell, MonsterBeaten, HallGrown, HeroFell }

    /// <summary>What happened when, for the end page's line of time.</summary>
    public sealed class Moment
    {
        public int Tick;
        public MomentKind Kind;
        /// <summary>Who lost the tower or the hero; who beat the monster; whose Town Hall grew.</summary>
        public int Side;
        /// <summary>The tower's trail.</summary>
        public int Lane;
        /// <summary>The tower's tier (2: the last one before the Town Hall), the hall's new level, the monster's kind.</summary>
        [SaveDef(DefList.CampKind, When = nameof(Kind), Is = (int)MomentKind.MonsterBeaten)] public int What;
    }

    public sealed class SideStats
    {
        /// <summary>The tick of the first wave that marched with soldiers on the field (-1: none yet).</summary>
        public int FirstSoldiersTick = -1;
        /// <summary>Waves that marched with no soldier on the field.</summary>
        public int EmptyWaves;
        /// <summary>Soldiers that have come onto the field for this side.</summary>
        public int SoldiersSent;
        /// <summary>Gold that has come in, and the town's gold a tick ago; both in thousandths, as the town's own.</summary>
        public int GoldEarned, GoldBefore;
        /// <summary>Ticks the town had summary.idleGold or more gold lying unspent.</summary>
        public int IdleGoldTicks;
        /// <summary>Ticks any of the town's food, wood or gold was at its storage limit (haulers waiting).</summary>
        public int FullStoreTicks;
        /// <summary>For each trail, ticks the enemy had soldiers on it and this side none.</summary>
        public int[] EmptyTrail = new int[0];
    }

    /// <summary>The "summary" block of defs.json: what is worth telling on the end page (see <see cref="MatchRecap"/>).</summary>
    [Serializable]
    public class SummaryRules
    {
        /// <summary>Gold that counts as lying unspent, and for how long before it is worth telling.</summary>
        public int idleGold, idleSeconds;
        /// <summary>Full stores worth telling, in seconds.</summary>
        public int fullSeconds;
        /// <summary>How much later than the enemy's the first soldiers marched, worth telling, in seconds.</summary>
        public int lateSeconds;
        /// <summary>A trail without soldiers worth telling when a tower fell there, in seconds.</summary>
        public int emptyTrailSeconds;
        /// <summary>So many percent more soldiers of theirs, or so many more of our heroes fallen, are worth telling.</summary>
        public int moreSoldiersPercent, moreFallen;
        /// <summary>A big fight: at least this many heroes fell within so many ticks.</summary>
        public int fightHeroes, fightTicks;
    }

    public static class MatchStats
    {
        const int TrailTicks = 10;

        internal static void Init(MatchState s, GameDefs d)
        {
            var st = s.Stats;
            st.Sides = new SideStats[s.Players.Length];
            for (int i = 0; i < st.Sides.Length; i++) st.Sides[i] = new SideStats { EmptyTrail = new int[Lanes.Count(s.Map)] };
            st.ToHeroes = new int[s.Heroes.Length];
            st.ToBuildings = new int[s.Heroes.Length];
        }

        public static SideStats Of(MatchState s, int player)
        {
            var sides = s.Stats != null ? s.Stats.Sides : null;
            return sides != null && player >= 0 && player < sides.Length ? sides[player] : null;
        }

        internal static void Note(MatchState s, MomentKind kind, int side, int what, int lane = 0)
        {
            s.Stats.Moments.Add(new Moment { Tick = s.Tick + 1, Kind = kind, Side = side, What = what, Lane = lane });
        }

        /// <summary>A hero of the side has just died.</summary>
        internal static void HeroDied(MatchState s, HeroState h) { if (h != null) Note(s, MomentKind.HeroFell, h.Owner, 0); }

        /// <summary>A hit on a unit that takes this much health off it.</summary>
        internal static void HitUnit(MatchState s, Unit by, Unit target, int damage)
        {
            if (by != null && by.IsHero && target.IsHero) s.Stats.ToHeroes[by.HeroIndex] += Math.Min(damage, Math.Max(0, target.Hp));
        }

        /// <summary>A hit on a building: what gets through its shields and its kind's share.</summary>
        internal static void HitBuilding(MatchState s, GameDefs d, Unit by, Building b, int damage)
        {
            if (by == null || !by.IsHero) return;
            if (LaneShield.Shielded(s, d, b)) damage = LaneShield.ShieldedDamage(s, d, damage);
            damage = CombatSystem.StructureTakes(s, d, b, DefIndex.Building(d, Placement.TownHallId), damage);
            s.Stats.ToBuildings[by.HeroIndex] += Math.Min(damage, Math.Max(0, b.Hp));
        }

        /// <summary>Whether the building def trains soldiers (Sheriff's Office, Shooting Range, Stable, ...).</summary>
        public static bool TrainsSoldiers(GameDefs d, int def)
        {
            return def >= 0 && def < d.buildings.Count && !string.IsNullOrEmpty(d.buildings[def].unlocksUnit);
        }

        /// <summary>Soldiers of the side on the field now: units fielded from its board.</summary>
        public static int Soldiers(MatchState s, int player)
        {
            var p = s.Players[player];
            if (p.SlotUnitId == null) return 0;
            int n = 0;
            if (Stream.On(s)) { foreach (var u in s.Units) if (u.Owner == player && !u.IsHero && u.Hp > 0) n++; return n; } // the core game has no waves
            foreach (var u in s.Units)
                if (u.Owner == player && !u.IsHero && u.Hp > 0 && u.Slot >= 0 && u.Slot < p.SlotUnitId.Length && p.SlotUnitId[u.Slot] == u.Id) n++;
            return n;
        }

        /// <summary>Items the side's heroes own now.</summary>
        public static int Items(MatchState s, int player)
        {
            int n = 0;
            foreach (var h in s.Heroes) if (h.Owner == player) n += h.Items.Count;
            return n;
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            var st = s.Stats;
            bool first = st.Watched++ == 0;
            if (st.NextSoldier < s.NextEntityId) // somebody or something new
            {
                foreach (var u in s.Units) if (u.Id >= st.NextSoldier && !u.IsHero && Of(s, u.Owner) is SideStats side) side.SoldiersSent++;
                st.NextSoldier = s.NextEntityId;
            }
            for (int p = 0; p < st.Sides.Length; p++) Watch(s, d, p, st.Sides[p], first);
        }

        static void Watch(MatchState s, GameDefs d, int p, SideStats st, bool first)
        {
            var pl = s.Players[p];
            int now = s.Tick + 1; // ticks run once this one ends, as the match log counts them
            if (Stream.On(s)) { if (st.FirstSoldiersTick < 0 && Soldiers(s, p) > 0) st.FirstSoldiersTick = now; }
            // The wave fired this tick: WaveSystem set the countdown back to the full interval.
            else if (d.rules.waveIntervalTicks > 1 && pl.WaveCountdown == d.rules.waveIntervalTicks)
            {
                if (Soldiers(s, p) > 0) { if (st.FirstSoldiersTick < 0) st.FirstSoldiersTick = now; }
                else st.EmptyWaves++;
            }
            // What comes in on the very tick of a purchase is missed: a purse that shrinks tells nothing else.
            if (!first && pl.Gold > st.GoldBefore) st.GoldEarned += pl.Gold - st.GoldBefore;
            st.GoldBefore = pl.Gold;
            if (d.summary != null && pl.Gold >= d.summary.idleGold * 1000L) st.IdleGoldTicks++;
            if (EconSystem.AnyFull(s, d, p)) st.FullStoreTicks++;
            if (s.Tick % TrailTicks != 0) return;
            for (int l = 0; l < st.EmptyTrail.Length; l++)
                if (OnTrail(s, p, l, true) && !OnTrail(s, p, l, false)) st.EmptyTrail[l] += TrailTicks;
        }

        // Whether soldiers of the side, or of its enemies, are on the trail.
        static bool OnTrail(MatchState s, int player, int lane, bool enemies)
        {
            foreach (var u in s.Units)
                if (u.Lane == lane && !u.IsHero && u.Hp > 0 && u.Owner != Camps.Neutral && (enemies ? Sides.Hostile(s, u.Owner, player) : u.Owner == player)) return true;
            return false;
        }
    }
}
