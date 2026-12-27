namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The keepers' tunnels: every few minutes they dig a hole beside one of the other side's trails, half way between its
    /// foremost tower and its town, in plain sight. The moment it opens a few of their soldiers come out, and more now and then, until
    /// it is broken.
    /// </summary>
    public static class BattleTunnels
    {
        /// <summary>Whether the building is such a hole.</summary>
        public static bool IsHole(MatchState s, Building b) { return s.Mission != null && s.Mission.Twist.Holes.Contains(b.Id); }

        internal static void Step(MatchState s, GameDefs d)
        {
            if (!BattleTwists.Has(s, BattleTwist.Tunnels)) return;
            var r = BattleTwists.Rules(d);
            var t = s.Mission.Twist;
            int foe = BattleTwists.Foe(s);
            for (int i = t.Holes.Count - 1; i >= 0; i--)
            {
                var b = TownTech.Find(s, t.Holes[i]);
                if (b == null || b.Hp <= 0) { t.Holes.RemoveAt(i); continue; }
                if (!b.Complete && !BuilderSystem.Grow(s, d, b, d.buildings[b.Def])) continue;
                if (b.Cooldown > 0) b.Cooldown--;
                if (b.Cooldown > 0) continue;
                b.Cooldown = r.tunnelGroupTicks; // the first group the moment it opens, the next after this long
                BattleTwists.Send(s, d, foe, b.Lane, b.Origin, r.tunnelSoldiers, s.Tick / r.tunnelGroupTicks);
            }
            if (s.Tick < t.NextHole || t.Holes.Count >= r.tunnelMost) return;
            t.NextHole = s.Tick + r.tunnelTicks;
            int lane = t.Dug++ % Lanes.Count(s.Map), other = Sides.Rival(s, foe);
            var walk = BattleTwists.Walk(s, other, lane);
            int half = System.Math.Max(8, BattleTwists.FrontAt(s, d, other, lane, walk) / 2);
            if (half >= walk.Count || !BattleTwists.Site(s, walk[half], 1, out var at)) return;
            int def = Galleries.MouthDef(d);
            var hole = BattleTwists.Raise(s, d, foe, def, at, d.buildings[def].hp); // whole from the start: a single passing shot must not end it
            hole.Lane = lane;
            t.Holes.Add(hole.Id);
            BattleTwists.Note(s, BattleTwist.Tunnels, foe, lane, Geo.TileCenter(at));
        }
    }
}
