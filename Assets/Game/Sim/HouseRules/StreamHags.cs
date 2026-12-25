using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>Strikes the first or the second bargain on offer (Place 0 or 1).</summary>
    public sealed class StrikeBargain : Command
    {
        public int Place;
    }

    /// <summary>One bargain: what the town gets now, and what it pays after laterTicks.</summary>
    [Serializable]
    public class CovenBargain
    {
        public string id, name, now, later;
        /// <summary>What the other side reads when it is struck, for one that works against its soldiers; empty: nothing.</summary>
        public string foe;
        /// <summary>Now: gold; soldiers that charge down the trail with the most enemy soldiers; until laterTicks, percent of the usual wait for soldiers (0: as usual) and percent more damage from them.</summary>
        public int gold, soldiers, waitPercent, damagePercent;
        public string soldier;
        public int laterTicks;
        /// <summary>Later: gold paid back (as much as is there), percent of its health every soldier loses, ticks the soldier buildings send nobody.</summary>
        public int goldBack, hurtPercent, idleTicks;
    }

    /// <summary>The covens' bargains: the first offer comes at firstTick, then one every everyTicks.</summary>
    [Serializable]
    public class CovenNumbers
    {
        /// <summary>The people, the mechanic's name and its words on the setup's card.</summary>
        public string race, name, cardText;
        public int firstTick, everyTicks;
        public List<CovenBargain> bargains;
    }

    /// <summary>
    /// Hag Covens: every few minutes two bargains are offered, each power now for a price later, and the town may take one.
    /// One runs at a time; the offer waits until the next replaces it.
    /// </summary>
    public static class StreamHags
    {
        static CovenNumbers Rules(GameDefs d) { return StreamDeep.Rules(d).covens; }

        /// <summary>The player's bargains, or null for another people.</summary>
        public static DeepSide Of(MatchState s, GameDefs d, int player) { return StreamDeep.Side(s, d, player, StreamRaces.Hag); }

        /// <summary>The bargain on offer in this place, or null.</summary>
        public static CovenBargain Offered(MatchState s, GameDefs d, int player, int place)
        {
            var x = Of(s, d, player);
            int i = x == null ? -1 : place == 0 ? x.OfferA : place == 1 ? x.OfferB : -1;
            return i < 0 ? null : Rules(d).bargains[i];
        }

        /// <summary>The bargain struck and not yet paid off, or null.</summary>
        public static CovenBargain Running(MatchState s, GameDefs d, int player)
        {
            var x = Of(s, d, player);
            return x == null || x.Deal < 0 ? null : Rules(d).bargains[x.Deal];
        }

        /// <summary>Whether an offer waits for an answer that can be given now.</summary>
        public static bool Waits(MatchState s, GameDefs d, int player) { return Offered(s, d, player, 0) != null && Running(s, d, player) == null; }

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            if (!(c is StrikeBargain k)) return false;
            var b = Offered(s, d, k.Player, k.Place);
            if (b == null || !Waits(s, d, k.Player)) return true;
            var x = Of(s, d, k.Player);
            x.Deal = k.Place == 0 ? x.OfferA : x.OfferB;
            x.DealTick = s.Tick + StreamNeighbours.PriceWait(s, d, k.Player);
            x.OfferA = x.OfferB = -1;
            x.Uses++;
            s.Players[k.Player].Gold += b.gold * 1000;
            if (b.soldiers > 0) BuildBoard.Charge(s, d, k.Player, b.soldier, b.soldiers);
            Tell(s, HouseRuleEventKind.BargainStruck, k.Player, x.Deal);
            return true;
        }

        static void Tell(MatchState s, HouseRuleEventKind kind, int player, int bargain)
        {
            s.HouseRules.Add(new HouseRuleEvent { Tick = s.Tick, Kind = kind, Player = player, Hero = -1, Gold = bargain });
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            for (int p = 0; p < s.Players.Length; p++)
            {
                var x = Of(s, d, p);
                if (x == null) continue;
                var r = Rules(d);
                if (s.Tick >= r.firstTick && (s.Tick - r.firstTick) % r.everyTicks == 0)
                {
                    x.OfferA = s.Rng.Next(r.bargains.Count);
                    x.OfferB = (x.OfferA + 1 + s.Rng.Next(r.bargains.Count - 1)) % r.bargains.Count;
                    Tell(s, HouseRuleEventKind.BargainOffered, p, 0);
                }
                var b = Running(s, d, p);
                if (b == null) continue;
                if (s.Tick == x.DealTick + b.laterTicks) Pay(s, p, b, x.Deal);
                if (s.Tick >= x.DealTick + b.laterTicks + b.idleTicks) x.Deal = -1;
            }
        }

        static void Pay(MatchState s, int p, CovenBargain b, int index)
        {
            s.Players[p].Gold = Math.Max(0, s.Players[p].Gold - b.goldBack * 1000);
            if (b.hurtPercent > 0) foreach (var u in s.Units) if (u.Owner == p && !u.IsHero && u.Hp > 0) u.Hp = Math.Max(1, u.Hp - u.Hp * b.hurtPercent / 100);
            Tell(s, HouseRuleEventKind.BargainDue, p, index);
        }

        /// <summary>The running bargain while its good part lasts, or null.</summary>
        public static CovenBargain Good(MatchState s, GameDefs d, int player)
        {
            var b = Running(s, d, player);
            return b != null && s.Tick < Of(s, d, player).DealTick + b.laterTicks ? b : null;
        }

        /// <summary>Whether the soldier buildings stand idle to pay a bargain.</summary>
        public static bool Idle(MatchState s, GameDefs d, int player)
        {
            var b = Running(s, d, player);
            return b != null && b.idleTicks > 0 && Good(s, d, player) == null;
        }

        internal static int Wait(MatchState s, GameDefs d, int player, int ticks)
        {
            var b = Good(s, d, player);
            return b == null || b.waitPercent == 0 ? ticks : Math.Max(1, ticks * b.waitPercent / 100);
        }

        internal static int Damage(MatchState s, GameDefs d, Unit u, int damage)
        {
            var b = u.IsHero ? null : Good(s, d, u.Owner);
            return b == null ? damage : damage * (100 + b.damagePercent) / 100;
        }

        /// <summary>The bot takes soldiers or their damage when it is outnumbered, else whatever comes first.</summary>
        internal static void Bot(MatchState s, GameDefs d, int player, List<Command> output)
        {
            if (!Waits(s, d, player)) return;
            int mine = 0, theirs = 0;
            foreach (var u in s.Units) if (BuildBoard.IsFoe(s, u, player)) theirs++; else if (u.Owner == player) mine++;
            var second = Offered(s, d, player, 1);
            output.Add(new StrikeBargain { Player = player, Place = theirs > mine && (second.soldiers > 0 || second.damagePercent > 0) ? 1 : 0 });
        }
    }
}
