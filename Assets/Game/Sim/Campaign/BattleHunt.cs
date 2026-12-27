namespace AgeOfVillages.Sim
{
    /// <summary>The hunt: every minute or two some of the keepers' soldiers step out of the forest beside enemy soldiers that pass close to it.</summary>
    public static class BattleHunt
    {
        internal static void Step(MatchState s, GameDefs d)
        {
            var t = s.Mission.Twist;
            if (!BattleTwists.Has(s, BattleTwist.Hunt) || s.Tick < t.NextHunt || s.Tick % 10 != 0 || s.Units.Count == 0) return;
            var r = BattleTwists.Rules(d);
            int foe = BattleTwists.Foe(s);
            for (int k = 0; k < s.Units.Count; k++)
            {
                var u = s.Units[(k + s.Tick / 10) % s.Units.Count]; // not always the same trail first
                if (u.IsHero || u.Hp <= 0 || u.Owner == Camps.Neutral || !Sides.Hostile(s, u.Owner, foe) || Defence.InZone(s, d, u.Owner, u.Pos)) continue;
                if (!Forest(s, u.Pos, r.huntTiles, out var tree) || !BattleTwists.Send(s, d, foe, u.Lane, tree, r.huntSoldiers, t.Hunts)) continue;
                t.Hunts++;
                t.NextHunt = s.Tick + r.huntTicks;
                BattleTwists.Note(s, BattleTwist.Hunt, foe, u.Lane, Geo.TileCenter(tree));
                return;
            }
        }

        // The nearest forest tile, but not one right beside the soldier.
        static bool Forest(MatchState s, Vec2i from, int tiles, out TilePos tree)
        {
            int cx = from.X / Geo.Tile, cy = from.Y / Geo.Tile;
            for (int ring = 2; ring <= tiles; ring++)
                for (int y = -ring; y <= ring; y++)
                    for (int x = -ring; x <= ring; x++)
                    {
                        if (System.Math.Abs(x) != ring && System.Math.Abs(y) != ring) continue;
                        tree = new TilePos(cx + x, cy + y);
                        if (s.Map.InBounds(tree.X, tree.Y) && s.Map.At(tree.X, tree.Y) == Terrain.Forest) return true;
                    }
            tree = default(TilePos);
            return false;
        }
    }
}
