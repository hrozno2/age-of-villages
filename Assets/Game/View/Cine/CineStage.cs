using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View.Cine
{
    /// <summary>Where a scene can be seen: an open stretch of trail for the stand-off, a side without roofs for the falling hall.</summary>
    public static class CineStage
    {
        /// <summary>The middle of the open stretch of trail nearest to a place (fewest trees and buildings within the
        /// camera's reach), and the trail's direction there; the place itself on a map without trails.</summary>
        public static Vector3 OpenTrail(MatchState s, Vector3 near, out Vector3 way)
        {
            way = Vector3.right;
            var best = near;
            float least = float.MaxValue;
            foreach (var lane in s.Map.Lanes)
                for (int i = 1; i < lane.Waypoints.Length; i++)
                {
                    Vector3 a = WorldSpace.TileCenter(lane.Waypoints[i - 1]), b = WorldSpace.TileCenter(lane.Waypoints[i]);
                    float length = Vector3.Distance(a, b);
                    if (length < 1f) continue;
                    for (float along = 0f; along < length; along += 4f)
                    {
                        var at = Vector3.Lerp(a, b, along / length);
                        float cost = Crowd(s, at) + Vector3.Distance(at, near) * 0.5f;
                        if (cost >= least) continue;
                        least = cost; best = at; way = (b - a) / length;
                    }
                }
            return best;
        }

        static float Crowd(MatchState s, Vector3 at)
        {
            const int reach = 9;
            float cost = 0f;
            foreach (var b in s.Buildings) if (b.Hp > 0 && (WorldSpace.TileCenter(b.Origin) - at).sqrMagnitude < (reach + 3) * (reach + 3)) cost += 30f;
            var c = WorldSpace.ToTile(at);
            for (int y = c.Y - reach; y <= c.Y + reach; y++)
                for (int x = c.X - reach; x <= c.X + reach; x++)
                {
                    if (x < 0 || y < 0 || x >= s.Map.Width || y >= s.Map.Height) { cost += 1f; continue; }
                    var t = s.Map.Tiles[y * s.Map.Width + x];
                    if (t == Sim.Terrain.Forest || t == Sim.Terrain.Mesa || t == Sim.Terrain.Water || t == Sim.Terrain.Lava) cost += 1f;
                }
            return cost;
        }

        /// <summary>The camera heading with the fewest roofs between it and a place; of equal ones, the one that looks from
        /// beside from, so whoever stands there is in the picture.</summary>
        public static float ClearYaw(MatchState s, GameDefs d, Vector3 at, Vector3 from)
        {
            const float near = 1.6f, far = 22f;
            var side = from - at;
            float wanted = Mathf.Atan2(-side.x, -side.z) * Mathf.Rad2Deg, best = wanted, least = float.MaxValue;
            for (int k = 0; k < 24; k++)
            {
                float yaw = wanted + k * 15f;
                var back = Quaternion.Euler(0f, yaw, 0f) * Vector3.back;
                float cost = Mathf.Abs(Mathf.DeltaAngle(yaw, wanted)) / 180f;
                foreach (var b in s.Buildings)
                {
                    if (b.Hp <= 0) continue;
                    var def = d.buildings[b.Def];
                    var off = WorldSpace.FootprintCenter(b.Origin, def.width, def.height) - at;
                    float along = Vector3.Dot(off, back), across = Mathf.Abs(Vector3.Cross(off, back).y);
                    if (along > near && along < far && across < 3f + def.width * 0.5f) cost += 1f + 6f / along; // the nearer, the more it hides
                }
                if (cost < least) { least = cost; best = yaw; }
            }
            return best;
        }
    }
}
