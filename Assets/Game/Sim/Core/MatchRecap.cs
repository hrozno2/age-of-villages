using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>One mark on the end page's line of time, as one side sees it: a moment, or a big fight that began with it.</summary>
    public struct TurningPoint
    {
        public Moment At;
        public bool Fight;
        /// <summary>A big fight: the heroes that fell, of this side and of the other.</summary>
        public int Ours, Theirs;
        /// <summary>It went this side's way.</summary>
        public bool Good;
        /// <summary>With more points than fit, the lowest ranks stay.</summary>
        internal int Rank;
    }

    public enum TipKind : byte { PlayStyle, LateSoldiers, EmptyTrail, NoItems, IdleGold, SmallHall, FullStores, FewSoldiers, HeroesFell, GaveUp, WellPlayed }

    /// <summary>Something to do differently next time. Mine and Theirs are the two numbers it is about (see <see cref="MatchRecap.Tips"/>).</summary>
    public struct Tip
    {
        public TipKind Kind;
        public int Lane, Mine, Theirs;
    }

    /// <summary>
    /// The end page's picks from a finished match: the moments that turned it, what each town did, and what to do
    /// differently. It only reads. The words are the view's (EndPage); the limits are the "summary" block of defs.json.
    /// </summary>
    public static class MatchRecap
    {
        public const int MostPoints = 6, MostTips = 2;

        /// <summary>Whether the counts hold the whole match; one loaded from a save older than them knows only the rest of it.</summary>
        public static bool Whole(MatchState s) { return s.Stats.Watched >= s.Tick; }

        /// <summary>Soldiers this side sent and has no longer.</summary>
        public static int SoldiersLost(MatchState s, int player) { return Math.Max(0, MatchStats.Of(s, player).SoldiersSent - MatchStats.Soldiers(s, player)); }

        /// <summary>Enemy towers this side has seen fall.</summary>
        public static int TowersTaken(MatchState s, GameDefs d, int player)
        {
            int n = 0;
            for (int l = 0; l < Lanes.Count(s.Map); l++) n += Stream.FallenTowers(s, d, player, l);
            return n;
        }

        /// <summary>Trails on which this side's soldiers start at a tower they took (see <see cref="Stream.WonSpot"/>).</summary>
        public static int SpotsHeld(MatchState s, GameDefs d, int player)
        {
            int n = 0;
            for (int l = 0; l < Lanes.Count(s.Map); l++) if (Stream.WonSpot(s, d, player, l, out _)) n++;
            return n;
        }

        // ---- The line of time ----

        /// <summary>
        /// At most six moments that turned the match, in the order they happened. The big fight comes first, then the first
        /// tower each side lost and the last inner one, the last great monster, and each side's first Town Hall upgrade; other
        /// monsters and towers fill the places left.
        /// </summary>
        public static List<TurningPoint> TurningPoints(MatchState s, GameDefs d, int me)
        {
            var all = s.Stats.Moments;
            var found = new List<TurningPoint>();
            if (BigFight(s, d, me, out var fight)) found.Add(fight);
            var ourTower = all.Find(m => m.Kind == MomentKind.TowerFell && !Sides.Hostile(s, m.Side, me));
            var theirTower = all.Find(m => m.Kind == MomentKind.TowerFell && Sides.Hostile(s, m.Side, me));
            var lastTower = all.FindLast(m => m.Kind == MomentKind.TowerFell && m.What > 1);
            var lastMonster = all.FindLast(m => m.Kind == MomentKind.MonsterBeaten);
            foreach (var m in all)
            {
                bool hall = m.Kind == MomentKind.HallGrown;
                if (m.Kind == MomentKind.HeroFell || (hall && (m.What != 2 || (m.Side != me && m.Side != Sides.Rival(s, me))))) continue;
                int rank = m == ourTower || m == theirTower || m == lastTower ? 1 : m == lastMonster ? 2 : hall ? 3 : m.Kind == MomentKind.MonsterBeaten ? 4 : 5;
                found.Add(new TurningPoint { At = m, Rank = rank, Good = Sides.Hostile(s, m.Side, me) == (m.Kind == MomentKind.TowerFell) });
            }
            found.Sort((a, b) => a.Rank != b.Rank ? a.Rank.CompareTo(b.Rank) : a.At.Tick.CompareTo(b.At.Tick));
            if (found.Count > MostPoints) found.RemoveRange(MostPoints, found.Count - MostPoints);
            found.Sort((a, b) => a.At.Tick.CompareTo(b.At.Tick));
            return found;
        }

        // The short time in which the most heroes fell, if they were enough for a big fight.
        static bool BigFight(MatchState s, GameDefs d, int me, out TurningPoint fight)
        {
            fight = default(TurningPoint);
            var falls = s.Stats.Moments.FindAll(m => m.Kind == MomentKind.HeroFell);
            for (int i = 0; i < falls.Count; i++)
            {
                int ours = 0, theirs = 0;
                for (int k = i; k < falls.Count && falls[k].Tick < falls[i].Tick + d.summary.fightTicks; k++)
                    if (Sides.Hostile(s, falls[k].Side, me)) theirs++; else ours++;
                if (ours + theirs > fight.Ours + fight.Theirs) fight = new TurningPoint { At = falls[i], Fight = true, Ours = ours, Theirs = theirs, Good = theirs > ours };
            }
            return fight.Fight && fight.Ours + fight.Theirs >= d.summary.fightHeroes;
        }

        // ---- What to do differently ----

        /// <summary>
        /// One or two things to do differently next time, the most basic first; each is true of this match. What compares
        /// the two towns is left out of the final battle, where the city is no town like the others.
        /// </summary>
        public static List<Tip> Tips(MatchState s, GameDefs d, int me)
        {
            var r = d.summary;
            var tips = new List<Tip>();
            void Add(bool so, TipKind kind, int mine = 0, int theirs = 0, int lane = 0) { if (so && tips.Count < MostTips) tips.Add(new Tip { Kind = kind, Mine = mine, Theirs = theirs, Lane = lane }); }

            bool two = s.Players.Length == 2, whole = Whole(s); // an older save knows no soldiers and called less gold idle
            int them = Sides.Rival(s, me), fell = Fallen(s, me), theyFell = Fallen(s, them), hall = TownTech.HallTier(s, them);
            SideStats a = MatchStats.Of(s, me), b = MatchStats.Of(s, them);
            int late = (a.FirstSoldiersTick < 0 ? s.Tick : a.FirstSoldiersTick) - b.FirstSoldiersTick;
            int trail = 0; // the one that stood empty the longest
            for (int l = 1; l < a.EmptyTrail.Length; l++) if (a.EmptyTrail[l] > a.EmptyTrail[trail]) trail = l;
            int lost = Stream.FallenTowers(s, d, them, trail);

            Add(BuildBoard.CanPickBuild(s, d, me), TipKind.PlayStyle);
            Add(two && b.FirstSoldiersTick >= 0 && late >= r.lateSeconds * 10, TipKind.LateSoldiers, a.FirstSoldiersTick, b.FirstSoldiersTick);
            Add(two && lost > 0 && a.EmptyTrail[trail] >= r.emptyTrailSeconds * 10, TipKind.EmptyTrail, a.EmptyTrail[trail], lost, trail);
            Add(MatchStats.Items(s, me) == 0 && MatchStats.Items(s, them) > 0, TipKind.NoItems, s.Players[me].Population, ShopSystem.OpensAt(s, d, me));
            Add(whole && a.IdleGoldTicks >= r.idleSeconds * 10, TipKind.IdleGold, a.IdleGoldTicks);
            Add(two && TownTech.HallTier(s, me) == 1 && hall > 1, TipKind.SmallHall, 1, hall);
            Add(a.FullStoreTicks >= r.fullSeconds * 10, TipKind.FullStores, a.FullStoreTicks);
            Add(two && whole && b.SoldiersSent * 100L > a.SoldiersSent * (100L + r.moreSoldiersPercent), TipKind.FewSoldiers, a.SoldiersSent, b.SoldiersSent);
            Add(two && fell - theyFell >= r.moreFallen, TipKind.HeroesFell, fell, theyFell);
            Add(s.Players[me].Resigned && TowersTaken(s, d, them) == 0, TipKind.GaveUp);
            Add(tips.Count == 0, TipKind.WellPlayed);
            return tips;
        }

        static int Fallen(MatchState s, int player)
        {
            int n = 0;
            foreach (var h in s.Heroes) if (h.Owner == player) n += KillCredit.Deaths(s, h);
            return n;
        }
    }
}
