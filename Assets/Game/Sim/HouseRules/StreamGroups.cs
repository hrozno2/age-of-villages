namespace AgeOfVillages.Sim
{
    /// <summary>The core game: from now on the town's soldiers set off in groups (On), or each as it leaves its door.</summary>
    public sealed class SetGroups : Command
    {
        public bool On;
    }

    /// <summary>
    /// Groups or Nonstop, one switch for the whole town. In Groups a new soldier walks to the front of its trail on its own
    /// side (<see cref="Front"/>) and waits there; every stream.groupTicks all who have come that far set off together, on
    /// every trail. Who waits fights whatever comes within stream.groupReach of the place, and does not run after it.
    /// </summary>
    public static class StreamGroups
    {
        /// <summary>They stand in a loose square, Side by Side places Apart from each other, each within Hold of its own.</summary>
        const int Side = 6, Apart = 700;
        internal const int Hold = 600;

        public static bool On(MatchState s, int player) { return Stream.On(s) && s.HouseRules.Groups[player]; }

        /// <summary>Seconds until the next groups set off.</summary>
        public static int SecondsLeft(MatchState s, GameDefs d)
        {
            int every = d.houseRules.stream.groupTicks;
            return (every - s.Tick % every + 9) / 10;
        }

        /// <summary>Whether the soldier has come to its place and waits there for its group.</summary>
        public static bool Waits(MatchState s, GameDefs d, Unit u) { return Place(s, u, out var at) && Near(d, u.Pos, at); }

        /// <summary>
        /// Where the player's soldiers for this trail wait: the spot the town has won on it, else the trail's point nearest
        /// to its foremost tower there (to its hall, with none), but never inside the land its wall can close in.
        /// </summary>
        public static Vec2i Front(MatchState s, GameDefs d, int player, int lane)
        {
            if (Stream.WonSpot(s, d, player, lane, out var spot)) return Geo.TileCenter(spot);
            var hall = Defence.HallCentre(s, d, player);
            var own = Lanes.Front(s, d, player, lane);
            var aim = own != null ? MovementSystem.NearestPoint(d, own, hall) : hall;
            var radius = d.houseRules.stream.townRadius;
            int edge = (radius[radius.Count - 1] + 4) * Geo.Tile; // the town is a square
            long bestSq = long.MaxValue;
            var best = aim;
            var w = s.Map.Lanes[lane].Waypoints;
            for (int i = 0; i + 1 < w.Length; i++)
            {
                Vec2i a = Geo.TileCenter(w[i]), b = Geo.TileCenter(w[i + 1]);
                long len = ObjectiveSystem.ISqrt(Geo.DistSq(a, b));
                for (long k = 0; k < len; k += Geo.Tile)
                {
                    var at = new Vec2i((int)(a.X + (b.X - a.X) * k / len), (int)(a.Y + (b.Y - a.Y) * k / len));
                    long sq = Geo.DistSq(at, aim);
                    if (sq < bestSq && System.Math.Max(System.Math.Abs(at.X - hall.X), System.Math.Abs(at.Y - hall.Y)) > edge) { best = at; bestSq = sq; }
                }
            }
            return best;
        }

        internal static bool Apply(MatchState s, Command c)
        {
            if (!(c is SetGroups set)) return false;
            if (!Stream.On(s)) return true;
            s.HouseRules.Groups[set.Player] = set.On;
            if (!set.On) foreach (var u in s.Units) if (u.Owner == set.Player) u.Waits = false;
            return true;
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            var st = s.HouseRules;
            int lanes = s.Map.Lanes.Length;
            if (st.GroupAt == null) st.GroupAt = new Vec2i[s.Players.Length * lanes];
            for (int p = 0; p < s.Players.Length; p++)
                for (int l = 0; l < lanes; l++)
                    st.GroupAt[p * lanes + l] = st.Groups[p] && Lanes.Ends(s, l, p) ? Front(s, d, p, l) : default(Vec2i);
            if (s.Tick % d.houseRules.stream.groupTicks != 0) return;
            foreach (var u in s.Units)
                if (Place(s, u, out var at) && (Near(d, u.Pos, at) || Past(FlowField.GetLane(s, d, u.Owner, u.Lane), u.Pos, at))) u.Waits = false;
        }

        /// <summary>The place this soldier is to wait at; false for everyone else.</summary>
        internal static bool Place(MatchState s, Unit u, out Vec2i at)
        {
            at = default(Vec2i);
            int lanes = s.Map.Lanes.Length;
            if (!u.Waits || u.Lane < 0 || u.Lane >= lanes || s.HouseRules.GroupAt == null) return false;
            at = s.HouseRules.GroupAt[u.Owner * lanes + u.Lane];
            return at.X != 0;
        }

        internal static bool Near(GameDefs d, Vec2i p, Vec2i at)
        {
            long reach = d.houseRules.stream.groupReach;
            return Geo.DistSq(p, at) <= reach * reach;
        }

        /// <summary>Whether the point is farther along the trail than the place: a tower fell, and the place moved back.</summary>
        internal static bool Past(FlowField trail, Vec2i p, Vec2i at)
        {
            return trail != null && trail.Cost(new TilePos(p.X / Geo.Tile, p.Y / Geo.Tile)) <= trail.Cost(new TilePos(at.X / Geo.Tile, at.Y / Geo.Tile));
        }

        /// <summary>Whether going there would take a waiting soldier away from its place.</summary>
        internal static bool Leaves(MatchState s, GameDefs d, Unit u, Vec2i to) { return Place(s, u, out var at) && Near(d, u.Pos, at) && !Near(d, to, at); }

        /// <summary>The soldier's own spot in the square round the place.</summary>
        internal static Vec2i Spot(Unit u, Vec2i at)
        {
            int n = (int)(unchecked((uint)u.Id * 2654435761u) >> 16) % (Side * Side);
            return new Vec2i(at.X + (2 * (n % Side) - Side + 1) * Apart / 2, at.Y + (2 * (n / Side) - Side + 1) * Apart / 2);
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            foreach (bool on in s.HouseRules.Groups) h.Add(on);
            foreach (var u in s.Units) h.Add(u.Waits);
        }
    }
}
