using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using Terrain = AgeOfVillages.Sim.Terrain;

namespace AgeOfVillages.View
{
    public enum LandmarkKind : byte
    {
        WaterTower, Corral, WindPump, GallowsTree, Mission, Arcade, Riverboat, RockArch, HoodooSisters, GreatSkeleton,
        TelegraphPole, SaltWagon, StoneCrown, FrozenFall, IceHut, Lighthouse, ShipWreck, CinderCone, SeaRock,
    }

    public struct LandmarkSpot
    {
        public LandmarkKind Kind;
        /// <summary>Map xz.</summary>
        public Vector2 At;
        /// <summary>The ground it keeps clear of other scenery (0 for pieces on blocked tiles).</summary>
        public float Radius;
        public float Yaw, Size;
    }

    /// <summary>
    /// Map looks round: where each skirmish map's landmark set pieces stand (view only). The plan is worked out from
    /// the map alone, so it is the same every match: tall pieces go on tiles the rules already block (a lighthouse and
    /// a wreck in the sea, a riverboat in the river, a crown of stones and a cinder cone on mesa rock, a frozen fall on
    /// a cliff) or on open ground well off every lane, town, point, tower, camp and gathering spot, and those on open
    /// ground are things one walks under or through (a tower on legs, an arch, a broken ring of fence, ruins with
    /// gaps), never a wall. Nothing here has a collider. Built into the prop meshes by <see cref="DesertProps"/>.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class MapLandmarks
    {
        /// <summary>How high a plinth rises so its head clears a mesa block's top.</summary>
        const float MesaHead = 2.75f;

        static MapDef plannedFor;
        static List<LandmarkSpot> planned;

        /// <summary>The landmark spots of a map (worked out once per map).</summary>
        public static List<LandmarkSpot> Plan(MapDef map)
        {
            if (planned != null && ReferenceEquals(plannedFor, map)) return planned;
            var p = new Planner(map);
            p.Run();
            plannedFor = map;
            planned = p.Spots;
            return planned;
        }

        /// <summary>Is this point on ground a landmark keeps clear (so no tuft or rock pokes through it)?</summary>
        public static bool Covers(MapDef map, float x, float z)
        {
            var spots = Plan(map);
            for (int i = 0; i < spots.Count; i++)
            {
                float r = spots[i].Radius;
                if (r <= 0f) continue;
                float dx = x - spots[i].At.x, dz = z - spots[i].At.y;
                if (dx * dx + dz * dz < r * r) return true;
            }
            return false;
        }

        /// <summary>Writes every landmark into the kit its place asks for; fires gets the spots smoke should rise from.</summary>
        public static void Build(MapDef map, int seed, Func<Vector2, MeshKit> kitAt, List<Vector3> fires)
        {
            var spots = Plan(map);
            Vector3 lastPole = Vector3.zero;
            bool havePole = false;
            for (int i = 0; i < spots.Count; i++)
            {
                var s = spots[i];
                var k = kitAt(s.At);
                var at = new Vector3(s.At.x, WorldGround.Height(s.At.x, s.At.y), s.At.y);
                int id = seed * 31 + i * 977;
                if (s.Kind != LandmarkKind.TelegraphPole) havePole = false;
                switch (s.Kind)
                {
                    case LandmarkKind.WaterTower: PlaceholderModels.WaterTower(k, at, s.Yaw, id); break;
                    case LandmarkKind.Corral: PlaceholderModels.Corral(k, at, s.Yaw, s.Size, id); break;
                    case LandmarkKind.WindPump: PlaceholderModels.WindPump(k, at, s.Yaw, id); break;
                    case LandmarkKind.GallowsTree: PlaceholderModels.GallowsTree(k, at, s.Yaw, id); break;
                    case LandmarkKind.Mission: PlaceholderModels.RuinedMission(k, at, s.Yaw, id); break;
                    case LandmarkKind.Arcade: PlaceholderModels.Arcade(k, at, s.Yaw, id); break;
                    case LandmarkKind.Riverboat: PlaceholderModels.RiverboatWreck(k, at, s.Yaw, id); break;
                    case LandmarkKind.RockArch: PlaceholderModels.RockArch(k, at, s.Yaw, s.Size, id); break;
                    case LandmarkKind.HoodooSisters: PlaceholderModels.HoodooSisters(k, at, s.Yaw, s.Size, id); break;
                    case LandmarkKind.GreatSkeleton: PlaceholderModels.GreatSkeleton(k, at, s.Yaw, s.Size, id); break;
                    case LandmarkKind.SaltWagon:
                        PlaceholderModels.SaltWagon(k, at, s.Yaw, id);
                        PlaceholderModels.Skeleton(k, at + Quaternion.Euler(0, s.Yaw, 0) * new Vector3(1.7f, 0, 0.8f), s.Yaw + 40f, 1f, id);
                        break;
                    case LandmarkKind.TelegraphPole:
                    {
                        float lean = (Noise.Hash(i, 3, 8101) - 0.5f) * 9f;
                        PlaceholderModels.TelegraphPole(k, at, s.Yaw, lean, id);
                        var top = at + Vector3.up * 2.24f;
                        // The wire runs pole to pole, and is down where a pole is missing.
                        if (havePole && (top - lastPole).sqrMagnitude < 9f * 9f)
                        {
                            var across = Quaternion.Euler(0, s.Yaw, 0) * Vector3.right * 0.4f;
                            PlaceholderModels.Wire(k, lastPole - across, top - across, 0.35f);
                            PlaceholderModels.Wire(k, lastPole + across, top + across, 0.42f);
                        }
                        lastPole = top;
                        havePole = true;
                        break;
                    }
                    case LandmarkKind.StoneCrown: PlaceholderModels.StoneCrown(k, at, s.Yaw, s.Size, id); break;
                    case LandmarkKind.FrozenFall: PlaceholderModels.FrozenFall(k, at, s.Yaw, s.Size, id); break;
                    case LandmarkKind.IceHut: PlaceholderModels.IceHut(k, at + Vector3.up * 0.03f, s.Yaw, id); break;
                    case LandmarkKind.Lighthouse: PlaceholderModels.Lighthouse(k, at, s.Yaw, id); break;
                    case LandmarkKind.ShipWreck: PlaceholderModels.ShipWreck(k, at, s.Yaw, id); break;
                    case LandmarkKind.SeaRock: PlaceholderModels.SeaRock(k, at, s.Yaw, s.Size, id, true); break;
                    case LandmarkKind.CinderCone:
                    {
                        float radius = s.Size, height = s.Size * 1.25f;
                        PlaceholderModels.CinderCone(k, at, s.Yaw, radius, height, MesaHead, id);
                        if (fires != null) fires.Add(at + Vector3.up * (MesaHead + height * 0.85f));
                        break;
                    }
                }
            }
        }

        sealed class Planner
        {
            public readonly List<LandmarkSpot> Spots = new List<LandmarkSpot>();
            readonly MapDef map;
            readonly Vector2[] roads;
            readonly Vector2 centre, along, perp;
            readonly int n;

            public Planner(MapDef map)
            {
                this.map = map;
                roads = MapView.RoadLines(map);
                n = map.Width;
                centre = new Vector2(map.Width * 0.5f, map.Height * 0.5f);
                // The towns sit in the south-west and north-east corners: "along" runs hall to hall, "perp" to the
                // north-west of that line.
                along = new Vector2(1f, 1f).normalized;
                perp = new Vector2(-1f, 1f).normalized;
            }

            Vector2 P(float a, float p) { return centre + along * (a * n / 128f) + perp * (p * n / 128f); }

            public void Run()
            {
                switch (MapTerrainView.LayoutOf(map))
                {
                    case MapLayout.OneLane:
                        Ground(LandmarkKind.GallowsTree, P(-2, 11), 2.2f, 35f, 1f);
                        Ground(LandmarkKind.WindPump, P(14, -12), 1.6f, 200f, 1f);
                        break;
                    case MapLayout.ThreeLanes:
                        Ground(LandmarkKind.Mission, P(-10, 12), 4f, 160f, 1f);
                        Ground(LandmarkKind.Arcade, P(12, -12), 2.4f, 20f, 1f);
                        break;
                    case MapLayout.Badlands:
                        Ground(LandmarkKind.WaterTower, P(-14, 12), 1.8f, 135f, 1f);
                        Ground(LandmarkKind.Corral, P(14, -12), 3.3f, 60f, 2.7f);
                        Ground(LandmarkKind.WindPump, P(22, -16), 1.6f, 20f, 1f);
                        break;
                    case MapLayout.Splitwater:
                        if (!Afloat(LandmarkKind.Riverboat, P(0, 20), 3.8f, 1.0f)) Afloat(LandmarkKind.Riverboat, P(0, -20), 3.8f, 1.0f);
                        Ground(LandmarkKind.WindPump, P(-22, -16), 1.6f, 110f, 1f);
                        break;
                    case MapLayout.SawtoothGorge:
                        Ground(LandmarkKind.RockArch, P(-20, 3), 3f, 45f, 1f);
                        if (!OnRock(LandmarkKind.HoodooSisters, P(8, 16), 1, MesaHead)) Ground(LandmarkKind.HoodooSisters, P(20, -4), 2.6f, 30f, 0f);
                        break;
                    case MapLayout.BitterFlats:
                        Pan(LandmarkKind.GreatSkeleton, P(6, 15), 4f, 20f, 1.15f);
                        Pan(LandmarkKind.SaltWagon, P(-12, -12), 2.2f, 70f, 1f);
                        Pan(LandmarkKind.SaltWagon, P(16, 4), 2.2f, 200f, 1f);
                        Telegraph(P(4.4f, -33), P(4.4f, 33)); // along the railway, through the town
                        break;
                    case MapLayout.CrownMesa:
                        if (!OnRock(LandmarkKind.StoneCrown, centre, 2, MesaHead) && !OnRock(LandmarkKind.StoneCrown, centre, 1, MesaHead))
                            Ground(LandmarkKind.RockArch, P(0, 18), 3f, 45f, 1f);
                        Ground(LandmarkKind.RockArch, P(-26, -10), 2.6f, 100f, 0.85f);
                        break;
                    case MapLayout.HoarfrostPass:
                        Cliff(P(-4, 14));
                        OnWater(LandmarkKind.IceHut, centre, 2, 25f, 1f);
                        break;
                    case MapLayout.ThunderheadStrand:
                        if (!OnWater(LandmarkKind.Lighthouse, new Vector2(n * 0.3f, n * 0.74f), 3, 200f, 1f))
                            OnWater(LandmarkKind.Lighthouse, new Vector2(n * 0.3f, n * 0.74f), 2, 200f, 1f);
                        if (!Afloat(LandmarkKind.ShipWreck, new Vector2(n * 0.72f, n * 0.28f), 3.2f, 1.3f))
                            OnWater(LandmarkKind.ShipWreck, new Vector2(n * 0.72f, n * 0.28f), 2, 120f, 1f);
                        SeaRocks();
                        break;
                    case MapLayout.WindscourPrairie:
                        Ground(LandmarkKind.WindPump, P(-14, 12), 1.6f, 70f, 1f);
                        Ground(LandmarkKind.WindPump, P(16, -13), 1.6f, 250f, 1f);
                        Ground(LandmarkKind.Corral, P(6, 20), 3.3f, 110f, 2.7f);
                        break;
                    // Content wave. The freight's water stops and the wire beside the cut.
                    case MapLayout.IronhorseCut:
                        Ground(LandmarkKind.WaterTower, P(-13, 16), 1.8f, 45f, 1f);
                        Ground(LandmarkKind.WaterTower, P(13, -16), 1.8f, 225f, 1f);
                        Ground(LandmarkKind.Corral, P(22, 18), 3.3f, 45f, 2.7f);
                        if (!OnRock(LandmarkKind.HoodooSisters, P(-8, 56), 1, MesaHead)) Ground(LandmarkKind.HoodooSisters, P(-20, 18), 2.6f, 30f, 0f);
                        OnRock(LandmarkKind.HoodooSisters, P(8, -56), 1, MesaHead);
                        Telegraph(P(-44, 8), P(44, 8));
                        break;
                    // The mill pond's old paddle boat and the fairground round it.
                    case MapLayout.Wheelhouse:
                        Afloat(LandmarkKind.Riverboat, P(0, -62), 3.8f, 1.0f);
                        Afloat(LandmarkKind.Riverboat, P(0, 62), 3.8f, 1.0f);
                        Ground(LandmarkKind.GallowsTree, P(-30, 12), 2.2f, 35f, 1f);
                        Ground(LandmarkKind.WindPump, P(30, -12), 1.6f, 200f, 1f);
                        Ground(LandmarkKind.Arcade, P(28, 14), 2.4f, 20f, 1f);
                        break;
                    case MapLayout.BlackSpire:
                        Ground(LandmarkKind.GallowsTree, P(-50, 14), 2.2f, 35f, 1f);
                        Ground(LandmarkKind.GallowsTree, P(50, -14), 2.2f, 200f, 1f);
                        break;
                    case MapLayout.AshfallCaldera:
                    {
                        bool big = OnRock(LandmarkKind.CinderCone, P(0, 28), 2, 2.6f) || OnRock(LandmarkKind.CinderCone, P(0, 28), 1, 2.1f);
                        OnRock(LandmarkKind.CinderCone, P(0, -28), 1, big ? 1.5f : 2.1f);
                        OnRock(LandmarkKind.CinderCone, P(28, 0), 1, 1.3f);
                        OnRock(LandmarkKind.CinderCone, P(-28, 0), 1, 1.3f);
                        break;
                    }
                }
            }

            // ---- Finding room ----

            bool Open(int x, int y)
            {
                if (!map.InBounds(x, y)) return false;
                var t = map.At(x, y);
                return t == Terrain.Grass || t == Terrain.Dirt;
            }

            float RoadDistance(Vector2 p)
            {
                float best = float.MaxValue;
                for (int i = 0; i + 1 < roads.Length; i += 2)
                {
                    var a = roads[i]; var ab = roads[i + 1] - a;
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                    float d = (a + ab * t - p).sqrMagnitude;
                    if (d < best) best = d;
                }
                return best == float.MaxValue ? 1e4f : Mathf.Sqrt(best);
            }

            // Clear of everything played on, by r and a generous margin (the rules' own radii are not read here, so
            // the plan depends on the map alone).
            bool OffPlay(Vector2 c, float r, float roadMargin)
            {
                if (RoadDistance(c) < r + roadMargin) return false;
                for (int i = 0; i < map.TownHalls.Length; i++)
                    if ((c - new Vector2(map.TownHalls[i].X + 1.5f, map.TownHalls[i].Y + 1.5f)).magnitude < 18.5f + r) return false;
                for (int i = 0; i < map.Points.Length; i++)
                    if ((c - new Vector2(map.Points[i].X + 0.5f, map.Points[i].Y + 0.5f)).magnitude < 7f + r) return false;
                for (int i = 0; i < map.LaneTowers.Length; i++)
                    if ((c - new Vector2(map.LaneTowers[i].Origin.X + 1f, map.LaneTowers[i].Origin.Y + 1f)).magnitude < 5f + r) return false;
                if (map.Camps != null)
                    for (int i = 0; i < map.Camps.Length; i++)
                        if ((c - new Vector2(map.Camps[i].Pos.X + 0.5f, map.Camps[i].Pos.Y + 0.5f)).magnitude < (map.Camps[i].Kind == "thunderbird" ? 9f : 6.5f) + r) return false;
                if (map.ResourcePoints != null)
                    for (int i = 0; i < map.ResourcePoints.Length; i++)
                        if ((c - new Vector2(map.ResourcePoints[i].Pos.X + 0.5f, map.ResourcePoints[i].Pos.Y + 0.5f)).magnitude < 4f + r) return false;
                if (map.Arroyo != null && map.Arroyo.Length >= 2 && map.Features == null
                    && Mathf.Abs(PlaceholderTextures.ArroyoAcross(c.x, c.y)) / Mathf.Sqrt(2f) < 5f + r) return false;
                for (int i = 0; i < Spots.Count; i++)
                    if ((c - Spots[i].At).magnitude < r + Mathf.Max(1f, Spots[i].Radius) + 1f) return false;
                return true;
            }

            bool All(Vector2 c, float r, Func<int, int, bool> ok)
            {
                int x0 = Mathf.FloorToInt(c.x - r), x1 = Mathf.FloorToInt(c.x + r), y0 = Mathf.FloorToInt(c.y - r), y1 = Mathf.FloorToInt(c.y + r);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                        if (!ok(x, y)) return false;
                return true;
            }

            // The tile centre nearest to want (within reach tiles) that passes.
            bool Nearest(Vector2 want, int reach, Func<Vector2, bool> ok, out Vector2 found)
            {
                int cx = Mathf.FloorToInt(want.x), cy = Mathf.FloorToInt(want.y);
                float best = float.MaxValue;
                found = want;
                for (int y = cy - reach; y <= cy + reach; y++)
                    for (int x = cx - reach; x <= cx + reach; x++)
                    {
                        var c = new Vector2(x + 0.5f, y + 0.5f);
                        float d = (c - want).sqrMagnitude;
                        if (d >= best || !ok(c)) continue;
                        best = d;
                        found = c;
                    }
                return best < float.MaxValue;
            }

            void Add(LandmarkKind kind, Vector2 at, float radius, float yaw, float size)
            {
                Spots.Add(new LandmarkSpot { Kind = kind, At = at, Radius = radius, Yaw = yaw, Size = size });
            }

            // On open ground, well off the lanes: first with room to spare, then (a wooded map) wherever the piece's
            // own footprint is open, with the lane margin a little tighter.
            bool Ground(LandmarkKind kind, Vector2 want, float r, float yaw, float size)
            {
                if (!Nearest(want, 40, c => OffPlay(c, r, 4f) && Round(c, r + 0.4f), out var at)
                    && !Nearest(want, 46, c => OffPlay(c, r, 3f) && Round(c, r * 0.8f), out at)) return false;
                Add(kind, at, r, yaw, size);
                return true;
            }

            // Every tile whose centre lies within r of c is open ground.
            bool Round(Vector2 c, float r)
            {
                int x0 = Mathf.FloorToInt(c.x - r), x1 = Mathf.FloorToInt(c.x + r), y0 = Mathf.FloorToInt(c.y - r), y1 = Mathf.FloorToInt(c.y + r);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float dx = x + 0.5f - c.x, dy = y + 0.5f - c.y;
                        if (dx * dx + dy * dy <= r * r && !Open(x, y)) return false;
                    }
                return true;
            }

            // On the salt pan: salt, drift or open ground, off the lanes and the ruins.
            bool Pan(LandmarkKind kind, Vector2 want, float r, float yaw, float size)
            {
                Func<int, int, bool> pan = (x, y) =>
                {
                    if (!map.InBounds(x, y)) return false;
                    var t = map.At(x, y);
                    return t == Terrain.Salt || t == Terrain.Dune || t == Terrain.Grass || t == Terrain.Dirt;
                };
                if (!Nearest(want, 30, c => OffPlay(c, r, 5f) && All(c, r + 0.5f, pan), out var at)) return false;
                Add(kind, at, r, yaw, size);
                return true;
            }

            // A line of poles across the pan, one every few tiles where the ground is free.
            void Telegraph(Vector2 from, Vector2 to)
            {
                float len = (to - from).magnitude;
                var dir = (to - from) / len;
                float yaw = -Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + 90f;
                for (float t = 0f; t <= len; t += 6f)
                {
                    var c = from + dir * t;
                    c = new Vector2(Mathf.Floor(c.x) + 0.5f, Mathf.Floor(c.y) + 0.5f);
                    int x = Mathf.FloorToInt(c.x), y = Mathf.FloorToInt(c.y);
                    if (!map.InBounds(x, y)) continue;
                    var tt = map.At(x, y);
                    if (tt != Terrain.Salt && tt != Terrain.Dune && tt != Terrain.Grass && tt != Terrain.Dirt) continue;
                    if (!OffPlay(c, 0.4f, 3f)) continue;
                    Add(LandmarkKind.TelegraphPole, c, 0.6f, yaw, 1f);
                }
            }

            // On blocked rock: every tile within ring of the spot is mesa.
            bool OnRock(LandmarkKind kind, Vector2 want, int ring, float size)
            {
                if (!Nearest(want, 40, c => Far(c, 6f) && All(c, ring, (x, y) => map.InBounds(x, y) && map.At(x, y) == Terrain.Mesa), out var at)) return false;
                Add(kind, at, 0f, Noise.Hash((int)at.x, (int)at.y, 8102) * 360f, size);
                return true;
            }

            // On blocked water: every tile within ring of the spot is water.
            bool OnWater(LandmarkKind kind, Vector2 want, int ring, float yaw, float size)
            {
                if (!Nearest(want, 60, c => Far(c, 6f) && All(c, ring, (x, y) => map.InBounds(x, y) && map.At(x, y) == Terrain.Water), out var at)) return false;
                Add(kind, at, 0f, yaw, size);
                return true;
            }

            bool Far(Vector2 c, float apart)
            {
                for (int i = 0; i < Spots.Count; i++) if ((c - Spots[i].At).magnitude < apart) return false;
                return true;
            }

            // A long hull lying in water: some heading where its whole length and beam are water tiles.
            bool Afloat(LandmarkKind kind, Vector2 want, float halfLength, float halfBeam)
            {
                float bestYaw = 0f;
                Func<Vector2, bool> fits = c =>
                {
                    for (int h = 0; h < 4; h++)
                    {
                        float a = (h * 45f + 135f) * Mathf.Deg2Rad;
                        var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        var side = new Vector2(-dir.y, dir.x);
                        bool ok = true;
                        for (float u = -halfLength; u <= halfLength + 0.01f && ok; u += 0.8f)
                            for (float v = -halfBeam; v <= halfBeam + 0.01f && ok; v += halfBeam)
                            {
                                var q = c + dir * u + side * v;
                                int x = Mathf.FloorToInt(q.x), y = Mathf.FloorToInt(q.y);
                                ok = map.InBounds(x, y) && map.At(x, y) == Terrain.Water;
                            }
                        if (ok) { bestYaw = -a * Mathf.Rad2Deg; return true; }
                    }
                    return false;
                };
                if (!Nearest(want, 60, fits, out var at)) return false;
                fits(at);
                Add(kind, at, 0f, bestYaw, 1f);
                return true;
            }

            // A cliff the camera sees: a mesa tile with open ground just south of it and rock behind and beside.
            void Cliff(Vector2 want)
            {
                Func<int, int, bool> rock = (x, y) => map.InBounds(x, y) && map.At(x, y) == Terrain.Mesa;
                Func<Vector2, bool> face = c =>
                {
                    int x = Mathf.FloorToInt(c.x), y = Mathf.FloorToInt(c.y);
                    if (!rock(x, y) || !rock(x - 1, y) || !rock(x + 1, y) || !rock(x, y + 1) || !rock(x - 1, y + 1) || !rock(x + 1, y + 1)) return false;
                    if (!map.InBounds(x, y - 1) || TerrainRules.IsBlocking(map.At(x, y - 1))) return false;
                    return RoadDistance(c) > 4f;
                };
                if (!Nearest(want, 50, face, out var at)) return;
                // Stand it on the tile's south edge, facing south (the model's face is -z).
                Add(LandmarkKind.FrozenFall, new Vector2(at.x, at.y - 0.45f), 0f, 0f, 3.5f);
            }

            // Rocks awash off the shore: water tiles that touch land, a few of them.
            void SeaRocks()
            {
                for (int y = 1; y < map.Height - 1; y++)
                    for (int x = 1; x < map.Width - 1; x++)
                    {
                        if (map.At(x, y) != Terrain.Water || Noise.Hash(x, y, 8103) > 0.05f) continue;
                        // A tile of water all round it (so it never leans on the beach), land or shallows within three.
                        bool ringed = true, shore = false;
                        for (int dy = -3; dy <= 3; dy++)
                            for (int dx = -3; dx <= 3; dx++)
                            {
                                bool water = map.InBounds(x + dx, y + dy) && map.At(x + dx, y + dy) == Terrain.Water;
                                if (!water && Mathf.Abs(dx) <= 1 && Mathf.Abs(dy) <= 1) ringed = false;
                                if (!water && map.InBounds(x + dx, y + dy)) shore = true;
                            }
                        var c = new Vector2(x + 0.5f, y + 0.5f);
                        if (!ringed || (!shore && Noise.Hash(x, y, 8104) > 0.2f)) continue;
                        if (!Far(c, 4f)) continue;
                        Add(LandmarkKind.SeaRock, c, 0f, Noise.Hash(x, y, 8105) * 360f, 1f + Noise.Hash(x, y, 8106) * 0.8f);
                    }
            }
        }
    }
}
