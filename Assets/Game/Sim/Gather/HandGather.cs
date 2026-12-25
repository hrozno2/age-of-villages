namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The builder gathers by hand: sent to a resource point (<see cref="GatherByHand"/>) they fill a load there with no
    /// building, carry it to the nearest drop-off and go back, until told to stop. Slower than a staffed camp. It is the
    /// way out for a town that forgot a camp or cannot pay for one. Building orders come first. Off on maps without
    /// resource points and while gather.handLoad is 0.
    /// </summary>
    public static class HandGather
    {
        /// <summary>Whether this player's builder may gather at this point: any point outside the enemy's base that no enemy camp holds.</summary>
        public static bool May(MatchState s, GameDefs d, int player, int point)
        {
            if (!Gathering.Active(s, d) || d.gather.handLoad <= 0) return false;
            if (point >= TreeBase) return MayCut(s, d, player, point - TreeBase);
            if (point < 0 || point >= s.Map.ResourcePoints.Length || Gathering.InEnemyBase(s, d, player, point)) return false;
            if (Land.On(s) && !Land.Gives(s, d, point)) return false; // land round: worked out
            var camp = Gathering.ClaimedBy(s, d, point);
            return camp == null || !Sides.Hostile(s, player, camp.Owner);
        }

        /// <summary>Land round: from here on a "point" is a map tile with a tree: TreeBase + its index. The builder cuts
        /// that tree, then the nearest ones to where it stood.</summary>
        public const int TreeBase = 1000000;

        // Any tree outside the enemy's base.
        static bool MayCut(MatchState s, GameDefs d, int player, int tile)
        {
            if (!Land.On(s) || tile >= s.Map.Tiles.Length) return false;
            var at = new TilePos(tile % s.Map.Width, tile / s.Map.Width);
            return !Placement.InZone(s, d, Sides.Rival(s, player), at) && TreeFor(s, d, player, at) >= 0;
        }

        static int TreeFor(MatchState s, GameDefs d, int player, TilePos at) { return Land.NearestTree(s, d, player, Geo.TileCenter(at), d.land.siteRadius, 0, null); }

        /// <summary>The centre tile of a point the builder gathers at, a tree's included.</summary>
        public static TilePos PosOf(MatchState s, int point)
        {
            return point >= TreeBase ? new TilePos((point - TreeBase) % s.Map.Width, (point - TreeBase) / s.Map.Width) : s.Map.ResourcePoints[point].Pos;
        }

        /// <summary>The point whose claim area covers the tile, or the tree that stands on it; else -1.</summary>
        public static int PointAt(MatchState s, GameDefs d, TilePos t)
        {
            if (!Gathering.Active(s, d)) return -1;
            if (Land.WoodAt(s, t.X, t.Y) > 0) return TreeBase + t.Y * s.Map.Width + t.X;
            var points = s.Map.ResourcePoints;
            for (int i = 0; i < points.Length; i++) if (Gathering.InClaim(d, points[i], t, 1, 1)) return i;
            return -1;
        }

        /// <summary>Takes the order; a point that is not allowed changes nothing. What is in the builder's arms is still brought home.</summary>
        public static void Order(MatchState s, GameDefs d, int player, int point)
        {
            if (player >= s.Builders.Length) return;
            var b = s.Builders[player];
            if (point != -1 && !May(s, d, player, point)) return;
            if (b.HandPoint == point + 1) return;
            b.HandPoint = point + 1;
            b.HandTimer = 0;
        }

        /// <summary>One tick for a builder with nothing to build; false when there is nothing to gather or carry either.</summary>
        internal static bool Work(MatchState s, GameDefs d, Builder b)
        {
            if (b.HandPoint == 0 && b.HandCarry == 0) return false;
            if (b.HandCarry > 0) { CarryHome(s, d, b); return true; }

            int point = b.HandPoint - 1;
            if (!May(s, d, b.Owner, point)) { b.HandPoint = 0; b.HandTimer = 0; return false; }
            var kind = point >= TreeBase ? Resource.Wood : s.Map.ResourcePoints[point].Kind;
            var pos = PosOf(s, point);
            // Land round: wood is cut at the nearest tree; with none left in a town's wood there is brush at the point.
            int tree = Land.On(s) && kind == Resource.Wood ? TreeFor(s, d, b.Owner, pos) : -1;
            if (tree < 0 && point >= TreeBase) { b.HandPoint = 0; b.HandTimer = 0; return false; }
            int goal = -2 - (tree >= 0 ? TreeBase + tree : point);
            if (BuilderSystem.Lost(s, b, goal)) BuilderSystem.SetOut(s, d, b, goal, tree >= 0 ? NextTo(PosOf(s, TreeBase + tree)) : Near(d, s.Map.ResourcePoints[point]));
            if (!BuilderSystem.Arrived(s, d, b)) return true;
            b.HandTimer += WeatherSystem.WorkSteps(s, d, b.Pos);
            if (b.HandTimer < d.gather.handLoadTicks) return true;
            b.HandTimer = 0;
            b.HandKind = kind;
            b.HandCarry = Land.On(s) ? Land.HandTake(s, d, b.Owner, point, tree, kind, d.gather.handLoad * 1000) : d.gather.handLoad * 1000;
            return true;
        }

        static System.Func<int, int, bool> NextTo(TilePos t) { return (x, y) => System.Math.Abs(x - t.X) <= 1 && System.Math.Abs(y - t.Y) <= 1; }

        static System.Func<int, int, bool> Near(GameDefs d, ResourcePoint p) { return (x, y) => Gathering.InClaim(d, p, new TilePos(x, y), 1, 1); }

        static void CarryHome(MatchState s, GameDefs d, Builder b)
        {
            var drop = Gathering.Dropoff(s, d, b.Owner, b.Pos);
            if (drop == null) return;
            if (BuilderSystem.Lost(s, b, -1)) BuilderSystem.SetOut(s, d, b, -1, BuilderSystem.Beside(drop.Origin, d.buildings[drop.Def]));
            if (!BuilderSystem.Arrived(s, d, b)) return;
            var player = s.Players[b.Owner];
            if (b.HandKind == Resource.Food) player.Food += b.HandCarry;
            else if (b.HandKind == Resource.Wood) player.Wood += b.HandCarry;
            else if (b.HandKind == Resource.Gold) player.Gold += b.HandCarry;
            b.HandCarry = 0;
            b.HandKind = Resource.None;
        }
    }
}
