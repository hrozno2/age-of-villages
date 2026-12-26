namespace AgeOfVillages.Sim
{
    /// <summary>How soldiers of the core game go about an enemy town (owner, 26 Dec 2026): in together, against what sends the defenders, the most hurt first.</summary>
    public static class StreamSoldiers
    {
        /// <summary>
        /// Whether the soldier stops before this tile: it is the first of an enemy town's land and fewer than gatherCount
        /// of its own side's soldiers on its trail stand near. When nobody else is still on the way, however few are enough.
        /// </summary>
        internal static bool Waits(MatchState s, GameDefs d, Unit u, TilePos next)
        {
            if (!Stream.On(s) || u.IsHero) return false;
            var r = d.houseRules.stream;
            if (r.gatherCount <= 1) return false;
            int town = -1;
            for (int p = 0; p < s.Players.Length && town < 0; p++)
                if (Sides.Hostile(s, p, u.Owner) && Placement.InZone(s, d, p, next) && !Defence.InZone(s, d, p, u.Pos)) town = p;
            if (town < 0) return false;
            long reachSq = (long)r.gatherReach * r.gatherReach;
            int near = 0, outside = 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var o = s.Units[i];
                if (o.Owner != u.Owner || o.IsHero || o.Hp <= 0 || o.Lane != u.Lane) continue;
                bool isNear = Geo.DistSq(o.Pos, u.Pos) <= reachSq;
                if (isNear && ++near >= r.gatherCount) return false;
                if (!isNear && !Defence.InZone(s, d, town, o.Pos)) outside++;
            }
            return outside > 0;
        }

        /// <summary>Whether this soldier picks the most hurt enemy in range before the nearest.</summary>
        internal static bool FinishesWeak(MatchState s, GameDefs d, Unit u) { return Stream.On(s) && !u.IsHero && d.houseRules.stream.finishWeak > 0; }

        /// <summary>The enemy soldier building nearest to a soldier inside that enemy's town, within reach; -1 for none.</summary>
        internal static int PostTarget(MatchState s, GameDefs d, Unit u, UnitDef def, long reachSq)
        {
            if (!Stream.On(s) || u.IsHero || d.houseRules.stream.hitPosts <= 0) return -1;
            int best = -1;
            long bestDist = reachSq + 1;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Hp <= 0 || !Sides.Hostile(s, b.Owner, u.Owner)) continue;
                var aim = MovementSystem.NearestPoint(d, b, u.Pos);
                long dist = Geo.DistSq(u.Pos, aim);
                if (dist >= bestDist || Stream.Post(s, b.Id) == null || !Defence.InZone(s, d, b.Owner, u.Pos)) continue;
                if (dist > (long)def.range * def.range && !MovementSystem.ClearApproach(s, u.Pos, aim, def.range, b.Id)) continue;
                best = i; bestDist = dist;
            }
            return best;
        }
    }
}
