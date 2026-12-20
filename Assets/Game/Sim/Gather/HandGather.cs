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
            if (point < 0 || point >= s.Map.ResourcePoints.Length || Gathering.InEnemyBase(s, d, player, point)) return false;
            var camp = Gathering.ClaimedBy(s, d, point);
            return camp == null || !Sides.Hostile(s, player, camp.Owner);
        }

        /// <summary>The point whose claim area covers the tile, or -1.</summary>
        public static int PointAt(MatchState s, GameDefs d, TilePos t)
        {
            if (!Gathering.Active(s, d)) return -1;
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
            var p = s.Map.ResourcePoints[point];
            if (!BuilderSystem.GoTo(s, d, b, -2 - point, (x, y) => Gathering.InClaim(d, p, new TilePos(x, y), 1, 1))) return true;
            b.HandTimer += WeatherSystem.WorkSteps(s, d, b.Pos);
            if (b.HandTimer < d.gather.handLoadTicks) return true;
            b.HandTimer = 0;
            b.HandKind = p.Kind;
            b.HandCarry = d.gather.handLoad * 1000;
            return true;
        }

        static void CarryHome(MatchState s, GameDefs d, Builder b)
        {
            var drop = Gathering.Dropoff(s, d, b.Owner, b.Pos);
            if (drop == null) return;
            var def = d.buildings[drop.Def];
            if (!BuilderSystem.GoTo(s, d, b, -1, (x, y) => Placement.Beside(drop.Origin, def, x, y))) return;
            var player = s.Players[b.Owner];
            if (b.HandKind == Resource.Food) player.Food += b.HandCarry;
            else if (b.HandKind == Resource.Wood) player.Wood += b.HandCarry;
            else if (b.HandKind == Resource.Gold) player.Gold += b.HandCarry;
            b.HandCarry = 0;
            b.HandKind = Resource.None;
        }
    }
}
