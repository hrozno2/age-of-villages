using System;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Loss-feedback round: a few facts per side for the end screen's "How it went" and the HUD's early warnings.
    /// It only watches the match: nothing reads it back into play, so it is left out of the checksum (the pinned
    /// checksums stay), but it is saved and loaded with the state like everything else.
    /// </summary>
    public sealed class StatsState
    {
        public SideStats[] Sides = new SideStats[0];
    }

    public sealed class SideStats
    {
        /// <summary>The tick of the first wave that marched with soldiers on the field (-1: none yet).</summary>
        public int FirstSoldiersTick = -1;
        /// <summary>The tick the first building that trains soldiers was finished (-1: none yet).</summary>
        public int FirstUnitBuildingTick = -1;
        /// <summary>The tick the first of the side's heroes owned an item (-1: none yet).</summary>
        public int FirstItemTick = -1;
        /// <summary>Items the side's heroes owned at minute 10 (-1: the match has not got there).</summary>
        public int ItemsAtTen = -1;
        /// <summary>Waves that marched with no soldier on the field, and the tick of the last one (-1: none).</summary>
        public int EmptyWaves, LastEmptyWaveTick = -1;
        public int HeroDeaths;
        /// <summary>Ticks the town sat on summary.idleGold or more gold while one of its heroes had an open ask.</summary>
        public int IdleAskTicks;
        /// <summary>Ticks any of the town's food, wood or gold was at its storage limit (haulers waiting).</summary>
        public int FullStoreTicks;
    }

    /// <summary>The "summary" block of defs.json: the end screen's "How it went" rules (see the view's MatchSummary).</summary>
    [Serializable]
    public class SummaryRules
    {
        /// <summary>Town gold that counts as idle while a hero asks for something.</summary>
        public int idleGold;
        /// <summary>A gap in when soldiers first marched (or the first soldier building) worth naming, in seconds.</summary>
        public int soldiersGapSeconds;
        /// <summary>A gap in hero items at minute 10 worth naming.</summary>
        public int itemsGap;
        /// <summary>A gap in hero deaths worth naming.</summary>
        public int deathsGap;
        /// <summary>Idle gold time worth naming, in seconds.</summary>
        public int idleSeconds;
        /// <summary>Full store time worth naming, in seconds.</summary>
        public int fullSeconds;
        /// <summary>At most this many sentences above the table.</summary>
        public int maxLines;
    }

    public static class MatchStats
    {
        public const int TenMinutes = 6000;

        internal static void Init(MatchState s, GameDefs d)
        {
            var st = s.Stats;
            st.Sides = new SideStats[s.Players.Length];
            for (int i = 0; i < st.Sides.Length; i++) st.Sides[i] = new SideStats();
        }

        public static SideStats Of(MatchState s, int player)
        {
            var sides = s.Stats != null ? s.Stats.Sides : null;
            return sides != null && player >= 0 && player < sides.Length ? sides[player] : null;
        }

        /// <summary>A hero of the side has just died.</summary>
        internal static void HeroDied(MatchState s, HeroState h)
        {
            var st = h != null ? Of(s, h.Owner) : null;
            if (st != null) st.HeroDeaths++;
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
            var sides = s.Stats.Sides;
            int idle = d.summary != null && d.summary.idleGold > 0 ? d.summary.idleGold : 400;
            int now = s.Tick + 1; // ticks run once this one ends, as the match log counts them
            for (int p = 0; p < sides.Length && p < s.Players.Length; p++)
            {
                var st = sides[p];
                var pl = s.Players[p];
                if (Stream.On(s)) { if (st.FirstSoldiersTick < 0 && Soldiers(s, p) > 0) st.FirstSoldiersTick = now; }
                // The wave fired this tick: WaveSystem set the countdown back to the full interval.
                else if (d.rules.waveIntervalTicks > 1 && pl.WaveCountdown == d.rules.waveIntervalTicks)
                {
                    if (Soldiers(s, p) > 0) { if (st.FirstSoldiersTick < 0) st.FirstSoldiersTick = now; }
                    else { st.EmptyWaves++; st.LastEmptyWaveTick = now; }
                }
                if (st.FirstUnitBuildingTick < 0)
                    foreach (var b in s.Buildings)
                        if (b.Owner == p && b.Complete && b.Hp > 0 && TrainsSoldiers(d, b.Def)) { st.FirstUnitBuildingTick = now; break; }
                int items = -1;
                if (st.FirstItemTick < 0 && (items = Items(s, p)) > 0) st.FirstItemTick = now;
                if (now == TenMinutes) st.ItemsAtTen = items >= 0 ? items : Items(s, p);
                if (pl.Gold >= idle * 1000L && AnyAsk(s, p)) st.IdleAskTicks++;
                if (EconSystem.AnyFull(s, d, p)) st.FullStoreTicks++;
            }
        }

        static bool AnyAsk(MatchState s, int player)
        {
            if (s.Morale == null || s.Morale.Heroes == null) return false;
            foreach (var h in s.Heroes)
            {
                if (h.Owner != player) continue;
                var m = MoraleSystem.Of(s, h);
                if (m != null && m.Ask != AskKind.None) return true;
            }
            return false;
        }
    }
}
