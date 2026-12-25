using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>The core game's words at the pointer while a building is placed: how it is done, and what to do about a spot that is refused.</summary>
    public static class PlacingText
    {
        public const string Hint = "Click the ground to build. Right-click to put it away.";

        /// <summary>Why the building cannot stand here and what to do; null where the general words do.</summary>
        public static string Why(MatchState s, GameDefs d, PlacementResult r, int def, TilePos origin)
        {
            switch (r)
            {
                case PlacementResult.OutOfMap:
                case PlacementResult.OutOfZone: return "Too far out. Build on the bright ground of your town.";
                case PlacementResult.Occupied: return "Something stands here. Take free ground.";
                case PlacementResult.WrongTerrain: return OnTrees(s, d.buildings[def], origin) ? "Too close to the trees. Put it beside them." : "No firm ground here. Put it on flat land.";
                case PlacementResult.NeedsTrees: return "Too far from the trees. Put it beside them.";
                case PlacementResult.NeedsPoint: return d.buildings[def].id == "mine" ? "No gold here. Put it on one of the marked places." : "No food here. Put it on one of the marked places.";
                case PlacementResult.PointTaken: return "Another camp works here. Find another place.";
                case PlacementResult.PointFull: return "This place has all the camps it can feed. Find another one.";
                case PlacementResult.EnemyBase: return "This is their town. Build in yours.";
                case PlacementResult.UnitInTheWay: return "Somebody stands here. Wait a moment.";
                case PlacementResult.BlocksTownHall: return "This would shut in your Town Hall. Leave a way out.";
                case PlacementResult.Unreachable: return "Your builder cannot get here. Leave a way in.";
                case PlacementResult.OnWallLine: return "Your town wall runs here. Build inside it.";
                case PlacementResult.StreetFull: return "No room for another hero stop. A bigger Town Hall gives one more.";
                case PlacementResult.KindCap: return StreamPlaces.Of(d, d.buildings[def].id) is StreamPlace p && p.single ? "A town has only one of these." : null;
                default: return null;
            }
        }

        static bool OnTrees(MatchState s, BuildingDef b, TilePos at)
        {
            for (int y = at.Y; y < at.Y + b.height; y++)
                for (int x = at.X; x < at.X + b.width; x++)
                    if (s.Map.InBounds(x, y) && s.Map.At(x, y) == Sim.Terrain.Forest) return true;
            return false;
        }
    }
}
