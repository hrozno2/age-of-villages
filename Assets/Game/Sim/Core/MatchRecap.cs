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

    public enum TipKind : byte
    {
        ArmyAway, PlayStyle, LateSoldiers, EmptyTrail, NoItems, IdleGold, SmallHall, FullStores, FewSoldiers, HeroesFell, TowersFell, GaveUp, WellPlayed, // next time
        CameBack, MoreTowers, HeroesStood, MoreGear, MoreGold, MoreSoldiers // what won it
    }

    /// <summary>One line of advice or praise. Mine and Theirs are the two numbers it is about (see <see cref="MatchRecap"/>).</summary>
    public struct Tip
    {
        public TipKind Kind;
        public int Lane, Mine, Theirs;
    }

    /// <summary>
    /// The end page's picks from a finished match: the moments that turned it, what won it, and what to do differently. It
    /// only reads. The words are the view's (EndPage); the limits are the "summary" block of defs.json.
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

        // ---- The line of time ----

        /// <summary>
        /// At most six moments that turned the match, in the order they happened. The big fight comes first, then the first
        /// tower each side lost and the last inner one the loser lost, then each side's first Town Hall upgrade; other towers
        /// fill the places left.
        /// </summary>
        public static List<TurningPoint> TurningPoints(MatchState s, GameDefs d, int me)
        {
            var found = new List<TurningPoint>();
            if (BigFight(s, d, me, out var fight)) found.Add(fight);
            bool won = Sides.Won(s, me);
            var towers = s.Stats.Moments.FindAll(m => m.Kind == MomentKind.TowerFell);
            var ourTower = towers.Find(m => !Sides.Hostile(s, m.Side, me));
            var theirTower = towers.Find(m => Sides.Hostile(s, m.Side, me));
            var lastTower = towers.FindLast(m => m.What > 1 && Sides.Hostile(s, m.Side, me) == won);
            foreach (var m in s.Stats.Moments)
            {
                bool hall = m.Kind == MomentKind.HallGrown;
                if (m.Kind == MomentKind.HeroFell || (hall && (m.What != 2 || (m.Side != me && m.Side != Sides.Rival(s, me))))) continue;
                int rank = m == ourTower || m == theirTower || m == lastTower ? 1 : hall ? 2 : 3;
                found.Add(new TurningPoint { At = m, Rank = rank, Good = Sides.Hostile(s, m.Side, me) != hall });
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

        // ---- What won it ----

        /// <summary>
        /// After a win over one town, at most two things this side did better: first that it came back from two or more towers
        /// behind (Mine: when, Theirs: how many), then what it was the furthest ahead in.
        /// </summary>
        public static List<Tip> WhatWonIt(MatchState s, GameDefs d, int me)
        {
            var good = new List<Tip>();
            if (s.Players.Length != 2 || !Sides.Won(s, me)) return good;
            int them = Sides.Rival(s, me);
            void Add(TipKind kind, int mine, int theirs) { if (Clearly(d, mine, theirs)) good.Add(new Tip { Kind = kind, Mine = mine, Theirs = theirs }); }
            Add(TipKind.MoreTowers, TowersTaken(s, d, me), TowersTaken(s, d, them));
            Add(TipKind.HeroesStood, Fallen(s, them), Fallen(s, me));
            Add(TipKind.MoreGear, MatchStats.Items(s, me), MatchStats.Items(s, them));
            bool whole = Whole(s);
            if (whole) Add(TipKind.MoreGold, MatchStats.Of(s, me).GoldEarned / 1000, MatchStats.Of(s, them).GoldEarned / 1000);
            if (whole) Add(TipKind.MoreSoldiers, MatchStats.Of(s, me).SoldiersSent, MatchStats.Of(s, them).SoldiersSent);
            long Ahead(Tip t) { return (t.Mine + 1) * 1000L / (t.Theirs + 1); }
            good.Sort((x, y) => Ahead(x) != Ahead(y) ? Ahead(y).CompareTo(Ahead(x)) : x.Kind.CompareTo(y.Kind));

            int behind = 0, most = 0, when = 0;
            foreach (var m in s.Stats.Moments)
            {
                if (m.Kind != MomentKind.TowerFell) continue;
                behind += m.Side == me ? 1 : -1;
                if (behind > most) { most = behind; when = m.Tick; }
            }
            if (whole && most >= 2) good.Insert(0, new Tip { Kind = TipKind.CameBack, Mine = when, Theirs = most });
            if (good.Count > MostTips) good.RemoveRange(MostTips, good.Count - MostTips);
            return good;
        }

        // ---- What to do differently ----

        /// <summary>
        /// One or two things to do differently next time: first the army that was away when the town fell, then the most
        /// basic; each is true of this match. The winner gets one. What compares the two towns is left out of the final
        /// battle, where the city is no town like the others.
        /// </summary>
        public static List<Tip> Tips(MatchState s, GameDefs d, int me)
        {
            var r = d.summary;
            var tips = new List<Tip>();
            int them = Sides.Rival(s, me);
            bool won = Sides.Won(s, me);
            int most = won ? 1 : MostTips, taken = TowersTaken(s, d, me), lost = TowersTaken(s, d, them);
            void Add(bool so, TipKind kind, int mine = 0, int theirs = 0, int lane = 0) { if (so && tips.Count < most) tips.Add(new Tip { Kind = kind, Mine = mine, Theirs = theirs, Lane = lane }); }

            bool two = s.Players.Length == 2, whole = Whole(s); // an older save knows no soldiers and called less gold idle
            int fell = Fallen(s, me), theyFell = Fallen(s, them), hall = TownTech.HallTier(s, them);
            SideStats a = MatchStats.Of(s, me), b = MatchStats.Of(s, them);
            int late = (a.FirstSoldiersTick < 0 ? s.Tick : a.FirstSoldiersTick) - b.FirstSoldiersTick;
            bool Long(int ticks) { return ticks * 100L > s.Tick * (long)r.longPercent; }
            var alone = s.Stats.Moments.Find(m => m.Alone && m.Side == me); // the first tower that fell with no soldier of ours on its trail

            int away = two ? Away(s, d, me) : 0, soldiers = MatchStats.Soldiers(s, me);
            Add(HallFell(s, d, me) && away >= r.awaySoldiers && away * 2 > soldiers, TipKind.ArmyAway, away, soldiers);
            Add(BuildBoard.CanPickBuild(s, d, me), TipKind.PlayStyle);
            Add(two && b.FirstSoldiersTick >= 0 && late >= r.lateSeconds * 10, TipKind.LateSoldiers, a.FirstSoldiersTick, b.FirstSoldiersTick);
            if (two && alone != null) Add(true, TipKind.EmptyTrail, alone.Tick, 0, alone.Lane);
            Add(MatchStats.Items(s, me) == 0 && MatchStats.Items(s, them) > 0, TipKind.NoItems, s.Players[me].Population, ShopSystem.OpensAt(s, d, me));
            Add(whole && Long(a.IdleGoldTicks) && Clearly(d, a.IdleGoldTicks, b.IdleGoldTicks), TipKind.IdleGold, a.IdleGoldTicks, b.IdleGoldTicks);
            Add(two && TownTech.HallTier(s, me) == 1 && hall > 1, TipKind.SmallHall, 1, hall);
            Add(Long(a.FullStoreTicks) && Clearly(d, a.FullStoreTicks, b.FullStoreTicks), TipKind.FullStores, a.FullStoreTicks, b.FullStoreTicks);
            Add(two && whole && Clearly(d, b.SoldiersSent, a.SoldiersSent), TipKind.FewSoldiers, a.SoldiersSent, b.SoldiersSent);
            Add(two && fell - theyFell >= r.moreFallen, TipKind.HeroesFell, fell, theyFell);
            Add(two && !won && Clearly(d, lost, taken), TipKind.TowersFell, lost, taken);
            Add(s.Players[me].Resigned && lost == 0, TipKind.GaveUp);
            Add(tips.Count == 0, TipKind.WellPlayed);
            return tips;
        }

        /// <summary>So much more than the other side's that it is worth telling.</summary>
        static bool Clearly(GameDefs d, int more, int less) { return more * 100L > less * (100L + d.summary.morePercent); }

        static bool HallFell(MatchState s, GameDefs d, int player)
        {
            int hall = DefIndex.Building(d, Placement.TownHallId);
            return !s.Buildings.Exists(b => b.Owner == player && b.Def == hall && b.Hp > 0);
        }

        // Soldiers of this side now nearer to the enemy's Town Hall than to their own.
        static int Away(MatchState s, GameDefs d, int me)
        {
            Vec2i home = Defence.HallCentre(s, d, me), there = Defence.HallCentre(s, d, Sides.Rival(s, me));
            int n = 0;
            foreach (var u in s.Units) if (u.Owner == me && !u.IsHero && u.Hp > 0 && Geo.DistSq(u.Pos, there) < Geo.DistSq(u.Pos, home)) n++;
            return n;
        }

        /// <summary>How often this side's heroes have fallen.</summary>
        public static int Fallen(MatchState s, int player)
        {
            int n = 0;
            foreach (var h in s.Heroes) if (h.Owner == player) n += KillCredit.Deaths(s, h);
            return n;
        }
    }
}
