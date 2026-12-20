using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using Terrain = AgeOfVillages.Sim.Terrain;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The few things that tell a story out in the wild, drawing only: just past a lane's verge a wagon that left the
    /// road and broke, cattle bones, a sign nobody straightened, the end of a fence, a cold fire, graves, a load that
    /// fell off; and by the monster camps what is left of whoever slept there. Seeded; never two alike in a row.
    /// </summary>
    public static class WildFinds
    {
        static readonly Clutter[] Roadside =
        {
            Clutter.BrokenWagon, Clutter.Signpost, Clutter.Skeleton, Clutter.OldFence, Clutter.Strewn, Clutter.ColdFire, Clutter.LostWheel, Clutter.Grave, Clutter.OldFence,
        };

        static bool Big(Clutter k) { return k == Clutter.BrokenWagon || k == Clutter.OldFence || k == Clutter.TornTent; }

        /// <summary>Fills pieces, and trails with the ruts and trodden spots that go with them (as ClutterPlan.Trails).
        /// taken: where other scenery already stands.</summary>
        public static void Plan(DesertZones zones, int seed, List<Vector2> taken, List<ClutterPiece> pieces, List<Vector4> trails)
        {
            pieces.Clear();
            trails.Clear();
            var map = zones.Map;
            int last = -1;
            if (map.Lanes != null)
                for (int l = 0; l < map.Lanes.Length; l++)
                {
                    var way = map.Lanes[l].Waypoints;
                    float carry = 5f;
                    for (int i = 0; i + 1 < way.Length; i++)
                    {
                        var a = new Vector2(way[i].X + 0.5f, way[i].Y + 0.5f);
                        var b = new Vector2(way[i + 1].X + 0.5f, way[i + 1].Y + 0.5f);
                        float len = (b - a).magnitude;
                        if (len < 0.1f) continue;
                        var dir = (b - a) / len;
                        var side = new Vector2(-dir.y, dir.x);
                        float t = carry;
                        while (t < len)
                        {
                            int key = l * 4096 + i * 256 + (int)t;
                            int pick = (int)(Noise.Hash(key, 1, seed + 8901) * Roadside.Length);
                            if (pick == last) pick = (pick + 3) % Roadside.Length;
                            var kind = Roadside[pick];
                            float s = Noise.Hash(key, 2, seed + 8901) < 0.5f ? -1f : 1f;
                            bool put = false;
                            // Either side of the road, closer in or further out, wherever there is room.
                            for (int go = 0; go < 6 && !put; go++)
                            {
                                float off = (kind == Clutter.Signpost ? 3f : Big(kind) ? 4f : 3.5f) + (go / 2) * 0.6f + Noise.Hash(key, 3 + go, seed + 8901) * 0.7f;
                                var p = a + dir * (t + (go % 3) * 0.8f) + side * (go % 2 == 0 ? s : -s) * off;
                                if (!Room(zones, taken, pieces, p, Big(kind))) continue;
                                float road = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
                                float yaw = kind == Clutter.OldFence ? road - 90f + (Noise.Hash(key, 12, seed) - 0.5f) * 30f
                                    : kind == Clutter.Signpost ? road + (Noise.Hash(key, 12, seed) - 0.5f) * 50f : Noise.Hash(key, 12, seed) * 360f;
                                Add(pieces, kind, p, yaw, key);
                                var foot = p - side * (go % 2 == 0 ? s : -s) * (off - 2f) - dir * 2.5f;
                                if (kind == Clutter.BrokenWagon || kind == Clutter.Strewn) trails.Add(new Vector4(foot.x, foot.y, p.x, p.y)); // it left the road here
                                if (kind == Clutter.ColdFire) trails.Add(new Vector4(p.x - 0.3f, p.y, p.x + 0.3f, p.y));
                                put = true;
                                last = pick;
                            }
                            t += put ? 10f + Noise.Hash(key, 13, seed) * 8f : 3f;
                        }
                        carry = t - len;
                    }
                }
            if (map.Camps == null) return;
            for (int i = 0; i < map.Camps.Length; i++)
            {
                var c = new Vector2(map.Camps[i].Pos.X + 0.5f, map.Camps[i].Pos.Y + 0.5f);
                int want = map.Camps[i].Kind == "thunderbird" ? 3 : 2, put = 0;
                float far = map.Camps[i].Kind == "thunderbird" ? 6.2f : 4.7f, start = Noise.Hash(i, 1, seed + 8920) * 360f;
                for (int go = 0; go < 10 && put < want; go++)
                {
                    float ang = (start + go * 47f) * Mathf.Deg2Rad;
                    var p = c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (far + (go % 3) * 0.35f);
                    var kind = put == 0 ? (Noise.Hash(i, 2, seed + 8920) < 0.5f ? Clutter.TornTent : Clutter.ColdFire) : put == 1 ? Clutter.Skeleton : Clutter.Strewn;
                    if (!Room(zones, taken, pieces, p, Big(kind))) continue;
                    Add(pieces, kind, p, Noise.Hash(i, go, seed + 8921) * 360f, 90000 + i * 16 + put);
                    if (kind != Clutter.Skeleton) trails.Add(new Vector4(p.x - 0.4f, p.y - 0.1f, p.x + 0.4f, p.y + 0.1f));
                    put++;
                }
            }
        }

        static void Add(List<ClutterPiece> pieces, Clutter kind, Vector2 at, float yaw, int key)
        {
            pieces.Add(new ClutterPiece { Kind = kind, At = at, Yaw = yaw, Seed = key, Scale = 1f + (Noise.Hash(key, 14, 8902) - 0.5f) * 0.24f });
        }

        static bool Room(DesertZones zones, List<Vector2> taken, List<ClutterPiece> pieces, Vector2 p, bool big)
        {
            var t = zones.TerrainAt(p, out bool inside);
            if (!inside || (t != Terrain.Dirt && t != Terrain.Grass)) return false;
            if (zones.RoadDistance(p) < (big ? 3.7f : 2.8f) || zones.TownDistance(p) < 1.5f || zones.ClearDistance(p) < 0.3f || zones.ArroyoDistance(p) < 3.9f) return false;
            if (!zones.OpenAround(p, big ? 1 : 0) || MapLandmarks.Covers(zones.Map, p.x, p.y)) return false;
            float apart = big ? 1.9f : 1.2f;
            if (taken != null) for (int i = 0; i < taken.Count; i++) if ((taken[i] - p).sqrMagnitude < apart * apart) return false;
            for (int i = 0; i < pieces.Count; i++) if ((pieces[i].At - p).sqrMagnitude < 36f) return false;
            return true;
        }
    }
}
