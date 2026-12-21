using System;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// What a blind side makes of what it does not see. Every question takes a view (<see cref="Blind.For"/>) and answers
    /// "nothing to say" for the match itself, so the code that asks plays as before in a match without fog.
    /// </summary>
    public static class BlindGuess
    {
        /// <summary>An enemy hero's probable weight in a fight: its health as last seen, healed since, by its level (on the scoreboard).</summary>
        static long Weight(MatchState v, GameDefs d, int index)
        {
            var k = v.Known.Heroes[index];
            var h = v.Heroes[index];
            int up = h.Level - 1;
            long max = (long)d.heroes[h.Def].unit.hp * (100 + d.rules.heroHpPerLevelPercent * up) / 100;
            if (k.Items.Count > 0) max += ShopSystem.HpBonus(d, h);
            long hp = max;
            if (k.Where != HeroWhere.Home && k.MaxHp > 0 && v.Tick - k.Tick < d.blind.homeTicks) hp = Math.Min(max, (long)k.Hp * max / k.MaxHp);
            return hp * (d.team.dangerLevelWeight + h.Level);
        }

        static long OwnWeight(MatchState v, GameDefs d, Unit u, HeroState h) { return (long)u.Hp * (d.team.dangerLevelWeight + h.Level); }

        /// <summary>Percent chance that an enemy hero out of sight is near this spot: it must have had the time to walk there,
        /// the further it can have got the less likely it is just here, and its own lane is likelier than another.</summary>
        public static int Chance(MatchState v, GameDefs d, int index, Vec2i at, int lane)
        {
            var k = v.Known.Heroes[index];
            if (k.Where != HeroWhere.Missing && k.Where != HeroWhere.Near && k.Where != HeroWhere.Home) return 0;
            long walked = (long)d.heroes[v.Heroes[index].Def].unit.speed * Math.Max(0, v.Tick - k.Tick);
            long far = walked + d.team.dangerRange;
            if (Geo.DistSq(k.Pos, at) > far * far) return 0;
            long chance = 100L * d.blind.guessSpread / (d.blind.guessSpread + walked);
            if (k.Lane != lane && !v.Team.Heroes[index].Roams) chance /= 2;
            return (int)chance;
        }

        /// <summary>How many living enemy heroes the side cannot place.</summary>
        internal static int Missing(MatchState v)
        {
            int n = 0;
            for (int i = 0; i < v.Heroes.Length; i++)
                if (Sides.Hostile(v, v.Heroes[i].Owner, v.Known.Seat) && v.Known.Heroes[i].Where == HeroWhere.Missing) n++;
            return n;
        }

        /// <summary>
        /// Whether a hero walking up its lane should think twice: it is well past its own front, heroes are missing, and
        /// those that may be about outweigh its own side's heroes by it. A side that does not think of it just now
        /// (BlindSide.Thinks, by its level) walks on.
        /// </summary>
        public static bool Ambush(MatchState v, GameDefs d, HeroState h, Unit hero, int lane)
        {
            var side = v.Known;
            var r = d.blind;
            if (side == null || !side.Thinks || v.Tick < r.waryFromTicks || Missing(v) < r.waryMissing) return false;
            var front = Lanes.Front(v, d, h.Owner, lane);
            if (front == null) return false;
            long past = Geo.DistSq(MovementSystem.NearestPoint(d, front, hero.Pos), hero.Pos);
            if (past <= (long)r.waryPastFront * r.waryPastFront) return false;
            long near = (long)d.team.dangerRange * d.team.dangerRange, ours = 0, theirs = 0;
            for (int i = 0; i < v.Heroes.Length; i++)
            {
                var o = v.Heroes[i];
                var u = HeroSystem.HeroUnit(v, o);
                bool close = u != null && Geo.DistSq(u.Pos, hero.Pos) <= near;
                if (!Sides.Hostile(v, o.Owner, h.Owner)) { if (close) ours += OwnWeight(v, d, u, o); }
                else if (close) theirs += Weight(v, d, i);
                else theirs += Weight(v, d, i) * Chance(v, d, i, hero.Pos, lane) / 100;
            }
            return theirs * 100 > ours * r.waryPercent;
        }

        /// <summary>A lane nobody of the side has looked at for too long, for a hero with nothing better to do: the longest unseen, and its middle.</summary>
        public static bool Scout(MatchState v, GameDefs d, HeroState h, Unit hero, out Vec2i to, out int lane)
        {
            to = default(Vec2i);
            lane = -1;
            var side = v.Known;
            if (side == null) return false;
            int after = d.blind.levels[side.Level].scoutAfterTicks;
            if (after <= 0 || (long)hero.Hp * 100 < (long)d.rules.heroReadyPercent * hero.MaxHp) return false;
            int oldest = v.Tick - after;
            for (int l = 0; l < side.Lanes.Length; l++)
                if (Lanes.Ends(v, l, h.Owner) && side.Lanes[l].Tick < oldest) { oldest = side.Lanes[l].Tick; lane = l; }
            if (lane < 0) return false;
            to = Blind.Middles(v)[lane];
            return !Ambush(v, d, h, hero, lane);
        }

        /// <summary>The enemy heroes believed to stand by this building, for choosing where to push: 0 for a lane likely empty.</summary>
        public static int Defenders(MatchState v, GameDefs d, Building at)
        {
            if (v.Known == null) return 0;
            long r = d.team.threatRange;
            int n = 0;
            for (int i = 0; i < v.Heroes.Length; i++)
            {
                if (!Sides.Hostile(v, v.Heroes[i].Owner, v.Known.Seat)) continue;
                var u = HeroSystem.HeroUnit(v, v.Heroes[i]);
                if (u != null && Geo.DistSq(MovementSystem.NearestPoint(d, at, u.Pos), u.Pos) <= r * r) n++;
            }
            return n;
        }

        /// <summary>Whether the enemy's living heroes, as far as the side can tell, are clearly too many for its own.</summary>
        public static bool TooStrong(MatchState v, GameDefs d)
        {
            if (v.Known == null) return false;
            long ours = 0, theirs = 0;
            for (int i = 0; i < v.Heroes.Length; i++)
            {
                var o = v.Heroes[i];
                if (Sides.Hostile(v, o.Owner, v.Known.Seat)) { if (o.Mode != HeroMode.Dead) theirs += Weight(v, d, i); continue; }
                var u = HeroSystem.HeroUnit(v, o);
                if (u != null) ours += OwnWeight(v, d, u, o);
            }
            return theirs * 100 > ours * d.blind.holdPercent;
        }
    }
}
