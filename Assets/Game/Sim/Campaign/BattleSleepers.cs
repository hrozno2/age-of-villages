namespace AgeOfVillages.Sim
{
    /// <summary>Sleepers: frozen warriors in the middle of every trail. The side that stands beside them alone for some seconds wakes them, and they fight for it.</summary>
    public static class BattleSleepers
    {
        internal static void Init(MatchState s, GameDefs d)
        {
            if (!BattleTwists.Has(s, BattleTwist.Sleepers)) return;
            for (int lane = 0; lane < Lanes.Count(s.Map); lane++)
            {
                var walk = BattleTwists.Walk(s, 0, lane);
                s.Mission.Twist.Sleepers.Add(new Sleeper { Lane = lane, At = Geo.TileCenter(walk[walk.Count / 2]) });
            }
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            var r = BattleTwists.Rules(d);
            var t = s.Mission.Twist;
            long reach = (long)r.sleepTiles * Geo.Tile;
            for (int i = t.Sleepers.Count - 1; i >= 0; i--)
            {
                var x = t.Sleepers[i];
                int by = -1;
                bool both = false;
                foreach (var u in s.Units)
                {
                    if (u.Hp <= 0 || u.Owner < 0 || u.Owner > 1 || Geo.DistSq(u.Pos, x.At) > reach * reach) continue;
                    both |= by >= 0 && by != u.Owner;
                    by = u.Owner;
                }
                if (both || by < 0) { x.By = -1; x.Ticks = 0; continue; } // fought over, or left alone
                if (by != x.By) { x.By = by; x.Ticks = 0; }
                if (++x.Ticks < r.sleepTicks) continue;
                t.Sleepers.RemoveAt(i);
                BattleMissions.Spawn(s, d, new MissionTroops { Player = by, Unit = r.sleepUnit, Count = r.sleepSoldiers, Percent = r.sleepPercent }, x.Lane, x.At);
                BattleTwists.Note(s, BattleTwist.Sleepers, by, x.Lane, x.At);
            }
        }
    }
}
