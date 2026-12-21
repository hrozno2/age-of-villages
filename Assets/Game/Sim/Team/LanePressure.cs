namespace AgeOfVillages.Sim
{
    /// <summary>
    /// How badly each lane of each owner needs help (stream B), measured once a tick before the scorer runs. Derived
    /// from the units and buildings, so left out of the checksum. On a map with one lane every need is 0.
    /// </summary>
    public static class LanePressure
    {
        internal sealed class Table
        {
            public int Lanes;
            public int[] Need = new int[0];
            public Vec2i[] FightAt = new Vec2i[0];
        }

        internal static void Measure(MatchState s, GameDefs d)
        {
            int lanes = s.Map.Lanes.Length;
            var t = s.Team.Pressure;
            int seats = s.Players.Length;
            if (t == null || t.Lanes != lanes) t = s.Team.Pressure = new Table { Lanes = lanes, Need = new int[seats * lanes], FightAt = new Vec2i[seats * lanes] };
            System.Array.Clear(t.Need, 0, t.Need.Length);
            if (Lanes.Count(s.Map) <= 1 || d.team == null) return;
            long rangeSq = (long)d.team.threatRange * d.team.threatRange;
            for (int owner = 0; owner < seats; owner++)
                for (int lane = 0; lane < lanes; lane++)
                {
                    int k = owner * lanes + lane;
                    var front = Lanes.Front(s, d, owner, lane);
                    if (front == null) continue;
                    int need = 0, nearest = -1;
                    long nearestDist = 0;
                    for (int i = 0; i < s.Units.Count; i++)
                    {
                        var u = s.Units[i];
                        if (u.Hp <= 0 || u.Owner == Camps.Neutral) continue;
                        long dist = Geo.DistSq(MovementSystem.NearestPoint(d, front, u.Pos), u.Pos);
                        if (dist > rangeSq) continue;
                        if (!Sides.Hostile(s, u.Owner, owner)) { if (u.IsHero) need -= 3; continue; }
                        var h = Teams.Of(s, u);
                        int unitLane = h != null ? h.Lane : u.Lane;
                        // On Badlands an enemy hero counts where it stands: a roamer's lane setting changes every tick.
                        if (unitLane != lane && !(h != null && s.Map.Layout == MapLayout.Badlands)) continue;
                        need += u.IsHero ? 3 : SiegeTrain.Weight(s, d, u);
                        if (nearest >= 0 && (dist > nearestDist || (dist == nearestDist && u.Id > s.Units[nearest].Id))) continue;
                        nearest = i; nearestDist = dist;
                    }
                    t.Need[k] = need;
                    t.FightAt[k] = nearest >= 0 ? s.Units[nearest].Pos : Geo.TileCenter(front.Origin);
                }
        }

        /// <summary>Blind bots: takes over from a side's view the rows of the seats on that side.</summary>
        internal static void Take(MatchState s, MatchState view, int seat)
        {
            var from = view.Team.Pressure;
            var t = s.Team.Pressure;
            if (t == null || t.Need.Length != from.Need.Length) t = s.Team.Pressure = new Table { Lanes = from.Lanes, Need = new int[from.Need.Length], FightAt = new Vec2i[from.FightAt.Length] };
            for (int k = 0; k < from.Need.Length; k++)
                if (!Sides.Hostile(s, k / from.Lanes, seat)) { t.Need[k] = from.Need[k]; t.FightAt[k] = from.FightAt[k]; }
        }

        internal static int Need(MatchState s, int owner, int lane)
        {
            var t = s.Team.Pressure;
            if (t == null || owner < 0 || owner >= s.Players.Length || lane < 0 || lane >= t.Lanes) return 0;
            return t.Need[owner * t.Lanes + lane];
        }

        internal static Vec2i FightAt(MatchState s, int owner, int lane)
        {
            var t = s.Team.Pressure;
            if (t == null || owner < 0 || owner >= s.Players.Length || lane < 0 || lane >= t.Lanes) return default(Vec2i);
            return t.FightAt[owner * t.Lanes + lane];
        }
    }
}
