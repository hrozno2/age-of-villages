using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Orcs: blows given and taken fill the Ruckus (<see cref="RuckusSystem"/>, with houseRules.stream.ruckus as its numbers);
    /// full, the town roars and every soldier building sends faster until the meter has run out.
    /// </summary>
    public static class StreamOrcs
    {
        /// <summary>The meter is full: every building's running wait is cut at once, and the build's charge sets off.</summary>
        public static void RoarBegins(MatchState s, GameDefs d, int player)
        {
            if (!Stream.On(s)) return;
            foreach (var post in s.HouseRules.Posts)
            {
                var b = PeoplesSystem.Find(s, post.Building);
                if (b != null && b.Owner == player) post.Wait = Wait(s, d, player, post.Wait);
            }
            s.HouseRules.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.Roar, Player = player, Hero = -1, At = Geo.TileCenter(s.Map.TownHalls[player]) });
            StreamNeighbours.Extra(s, d, player, StreamNeighbours.Roar);
            var o = BuildBoard.First(s, d, player, x => x.roarCount > 0);
            if (o != null) BuildBoard.Charge(s, d, player, o.roarUnit, o.roarCount);
        }

        /// <summary>Ticks between two soldiers of a building: roarWaitPercent of them while the town roars.</summary>
        internal static int Wait(MatchState s, GameDefs d, int player, int ticks)
        {
            return RuckusSystem.Roaring(s, player) ? ticks * d.houseRules.stream.ruckus.roarWaitPercent / 100 : ticks;
        }

        /// <summary>Exploding Wagons: a machine that falls goes off and hurts every enemy round it. It leaves them 1 health at least, so nobody dies outside the fight's own step.</summary>
        internal static void UnitDied(MatchState s, GameDefs d, Unit dead)
        {
            BoardOption best = null;
            foreach (var o in BuildBoard.Picks(s, d, dead.Owner))
                if (o.blastDamage > 0 && o.blastUnits.Contains(d.units[dead.Def].id) && (best == null || o.blastDamage > best.blastDamage)) best = o;
            if (best == null) return;
            long reach = (long)best.blastRadius * best.blastRadius;
            foreach (var u in s.Units)
                if (u.Hp > 0 && u.Owner != Camps.Neutral && Sides.Hostile(s, u.Owner, dead.Owner) && Geo.DistSq(u.Pos, dead.Pos) <= reach) u.Hp = System.Math.Max(1, u.Hp - StreamStats.Hit(s, d, dead, u, best.blastDamage, HitFrom.Splash));
            s.HouseRules.Blown[dead.Owner]++;
            s.HouseRules.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.ScrapBlast, Player = dead.Owner, Hero = -1, Gold = best.blastRadius, At = dead.Pos });
        }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = d.houseRules.stream.ruckus;
            if (r == null || r.max < 1 || r.roarAt < 1 || r.roarAt > r.max || r.roarTicks < 1 || r.roarWaitPercent < 1 || r.roarWaitPercent > 100) errors.Add("houseRules.stream.ruckus: max, roarTicks and roarWaitPercent must be at least 1, roarAt no more than max, roarWaitPercent at most 100");
        }
    }
}
