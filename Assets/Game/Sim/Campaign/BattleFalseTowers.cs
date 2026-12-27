namespace AgeOfVillages.Sim
{
    /// <summary>
    /// False towers: one beside every trail in the keepers' half, half way between their foremost tower and the middle. It
    /// looks like a tower, never shoots, counts for nothing, and is gone as soon as an enemy comes near.
    /// </summary>
    public static class BattleFalseTowers
    {
        internal static void Init(MatchState s, GameDefs d)
        {
            if (!BattleTwists.Has(s, BattleTwist.FalseTowers)) return;
            int foe = BattleTwists.Foe(s), def = DefIndex.Building(d, BattleTwists.Rules(d).falseTower);
            for (int lane = 0; lane < Lanes.Count(s.Map); lane++)
            {
                var walk = BattleTwists.Walk(s, foe, lane);
                int front = BattleTwists.FrontAt(s, d, foe, lane, walk);
                if (!BattleTwists.Site(s, walk[System.Math.Min(walk.Count - 1, (front + walk.Count / 2) / 2)], d.buildings[def].width, out var at)) continue;
                var b = BattleTwists.Raise(s, d, foe, def, at, d.buildings[def].hp);
                b.Complete = true;
                b.BuildProgress = d.buildings[def].buildTicks;
                s.Mission.Twist.False.Add(b.Id);
            }
        }

        /// <summary>What a card may show of a building: a false tower reads as the outer tower it pretends to be.</summary>
        public static Building Shown(MatchState s, GameDefs d, Building b)
        {
            if (s.Mission == null || !s.Mission.Twist.False.Contains(b.Id)) return b;
            int def = DefIndex.Building(d, "outertower");
            return new Building { Id = b.Id, Owner = b.Owner, Def = def, Origin = b.Origin, Lane = b.Lane, Complete = true, Hp = d.buildings[def].hp };
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            var t = s.Mission.Twist;
            long reach = (long)BattleTwists.Rules(d).falseTiles * Geo.Tile;
            for (int i = t.False.Count - 1; i >= 0; i--)
            {
                var b = TownTech.Find(s, t.False[i]);
                if (b == null) { t.False.RemoveAt(i); continue; }
                Unit seen = null;
                foreach (var u in s.Units)
                    if (u.Hp > 0 && u.Owner != Camps.Neutral && Sides.Hostile(s, u.Owner, b.Owner) && Geo.DistSq(MovementSystem.NearestPoint(d, b, u.Pos), u.Pos) <= reach * reach) { seen = u; break; }
                if (seen == null) continue;
                s.Occupancy.Clear(b, d.buildings[b.Def]);
                s.Buildings.Remove(b);
                t.False.RemoveAt(i);
                BattleTwists.Note(s, BattleTwist.FalseTowers, b.Owner, seen.Lane, Geo.TileCenter(b.Origin));
            }
        }
    }
}
