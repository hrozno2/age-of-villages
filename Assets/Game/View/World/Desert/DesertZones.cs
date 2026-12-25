using System.Collections.Generic;
using System.Threading.Tasks;
using AgeOfVillages.Sim;
using UnityEngine;
using Terrain = AgeOfVillages.Sim.Terrain;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Where the desert's looks go, view only: which ground is played on (lanes, towns, points, towers, camps,
    /// gathering spots: kept calm and clear) and which is wild, and across the wild ground the zones that blend into
    /// one another (packed sand, dune fields, cracked salt flats, red rock and scrub). The ground shader reads it from
    /// two small textures and the prop scatter asks it whether a spot is free. Seeded by the match seed.
    /// </summary>
    public sealed class DesertZones
    {
        /// <summary>Mask texels per tile.</summary>
        public const int PerTile = 2;

        public readonly MapDef Map;
        public readonly int Border, Seed;
        readonly Vector2[] roads;
        readonly Vector2[] halls;
        readonly float zoneR;
        readonly List<Vector3> keepClear = new List<Vector3>();
        readonly bool arroyo;
        readonly HashSet<long> wallLine;
        readonly MapLook look;

        public DesertZones(Match m, int border, int seed, Vector2[] roads, HashSet<long> wallLine)
        {
            var s = m.State;
            Map = s.Map;
            look = MapLook.Of(Map); // weather maps round: the layout's lean toward its own zones
            Border = border;
            Seed = seed;
            this.roads = roads ?? new Vector2[0];
            this.wallLine = wallLine;
            arroyo = Map.Arroyo != null && Map.Arroyo.Length >= 2;
            halls = new Vector2[Map.TownHalls.Length];
            for (int i = 0; i < halls.Length; i++) halls[i] = new Vector2(Map.TownHalls[i].X + 1.5f, Map.TownHalls[i].Y + 1.5f);
            zoneR = TownGrowth.MaxRadius(s, m.Defs) + 1.5f; // land round: kept clear out to the town's last edge
            float pointR = m.Defs.rules.capturePointRadius + 1.5f;
            for (int i = 0; i < Map.Points.Length; i++) keepClear.Add(new Vector3(Map.Points[i].X + 0.5f, Map.Points[i].Y + 0.5f, pointR));
            for (int i = 0; i < Map.LaneTowers.Length; i++) keepClear.Add(new Vector3(Map.LaneTowers[i].Origin.X + 1f, Map.LaneTowers[i].Origin.Y + 1f, 3.2f));
            if (Map.Camps != null)
                for (int i = 0; i < Map.Camps.Length; i++)
                    keepClear.Add(new Vector3(Map.Camps[i].Pos.X + 0.5f, Map.Camps[i].Pos.Y + 0.5f, Map.Camps[i].Kind == "thunderbird" ? 5.5f : 4.2f));
            if (Map.ResourcePoints != null)
                for (int i = 0; i < Map.ResourcePoints.Length; i++)
                    keepClear.Add(new Vector3(Map.ResourcePoints[i].Pos.X + 0.5f, Map.ResourcePoints[i].Pos.Y + 0.5f, Map.ResourcePoints[i].Kind == Resource.Wood || Map.ResourcePoints[i].Kind == Resource.Stone ? 2.6f : 4f)); // out past a site's ring (LandView.Spot)
        }

        public float MinX { get { return -Border; } }
        public float Span { get { return Map.Width + 2f * Border; } }
        /// <summary>The layout's prop density, on top of the graphics level's.</summary>
        public float PropDensity { get { return look.PropDensity; } }
        /// <summary>The layout's look (its country, flora and far scenery).</summary>
        public MapLook Look { get { return look; } }

        /// <summary>Distance to the nearest lane trail centre line.</summary>
        public float RoadDistance(Vector2 p)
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

        /// <summary>Distance past the nearest town's build zone edge (negative inside it).</summary>
        public float TownDistance(Vector2 p)
        {
            float best = 1e4f;
            for (int i = 0; i < halls.Length; i++) best = Mathf.Min(best, (p - halls[i]).magnitude - zoneR);
            return best;
        }

        /// <summary>How far outside every kept-clear circle (points, towers, camps, gathering spots); negative inside one.</summary>
        public float ClearDistance(Vector2 p)
        {
            float best = 1e4f;
            for (int i = 0; i < keepClear.Count; i++)
            {
                var c = keepClear[i];
                best = Mathf.Min(best, (p - new Vector2(c.x, c.y)).magnitude - c.z);
            }
            return best;
        }

        public float ArroyoDistance(Vector2 p)
        {
            if (!arroyo) return 1e4f;
            if (PlaceholderTextures.ArroyoAlong(p.x) <= 0f) return 1e4f;
            return Mathf.Abs(PlaceholderTextures.ArroyoAcross(p.x, p.y)) / Mathf.Sqrt(2f);
        }

        /// <summary>The terrain under a point; open desert (Dirt) beyond the map's edge.</summary>
        public Terrain TerrainAt(Vector2 p, out bool inside)
        {
            int tx = Mathf.FloorToInt(p.x), ty = Mathf.FloorToInt(p.y);
            inside = Map.InBounds(tx, ty);
            return inside ? Map.At(tx, ty) : Terrain.Dirt;
        }

        /// <summary>Distance beyond the map's edge (0 inside).</summary>
        public float Outside(Vector2 p)
        {
            float dx = Mathf.Max(0f, Mathf.Max(-p.x, p.x - Map.Width));
            float dz = Mathf.Max(0f, Mathf.Max(-p.y, p.y - Map.Height));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// How played-on the ground is: 1 on lanes, in towns and at every point, tower, camp and gathering spot, falling
        /// to 0 a couple of tiles away. Wild ground is dressed; played ground stays calm so it reads.
        /// </summary>
        public float Calm(Vector2 p)
        {
            float lane = 1f - DesertZones.Step(2.7f, 4.4f, RoadDistance(p)); // past the road's painted verge
            float town = 1f - DesertZones.Step(-0.5f, 1.8f, TownDistance(p));
            float spot = 1f - DesertZones.Step(-0.6f, 1.4f, ClearDistance(p));
            return Mathf.Max(lane, Mathf.Max(town, spot));
        }

        /// <summary>
        /// The free rule for props: open ground (dirt or grass, or beyond the edge), clear of lanes, towns, points,
        /// towers, camps, gathering spots, wall lines and the arroyo bed, by at least margin tiles.
        /// </summary>
        public bool Free(Vector2 p, float margin)
        {
            var t = TerrainAt(p, out bool inside);
            if (inside)
            {
                if (t != Terrain.Dirt && t != Terrain.Grass) return false;
                int tx = Mathf.FloorToInt(p.x), ty = Mathf.FloorToInt(p.y);
                if (wallLine != null && wallLine.Contains(((long)tx << 32) | (uint)ty)) return false;
            }
            if (RoadDistance(p) < 2.6f + margin) return false;
            if (TownDistance(p) < 0.8f + margin) return false;
            if (ClearDistance(p) < 0.4f + margin) return false;
            if (ArroyoDistance(p) < 3.6f + margin * 0.5f) return false;
            return true;
        }

        /// <summary>Is the tile at p, and a ring of tiles around it, free of forest (big props keep off tree lines)?</summary>
        public bool OpenAround(Vector2 p, int ring)
        {
            int cx = Mathf.FloorToInt(p.x), cy = Mathf.FloorToInt(p.y);
            for (int y = cy - ring; y <= cy + ring; y++)
                for (int x = cx - ring; x <= cx + ring; x++)
                    if (Map.InBounds(x, y) && Map.At(x, y) != Terrain.Dirt && Map.At(x, y) != Terrain.Grass) return false;
            return true;
        }

        /// <summary>The zone mix at a point: dune, salt, red rock, scrub (the rest is packed sand). Wild ground only.</summary>
        public Vector4 Mix(Vector2 p, Terrain t, bool inside)
        {
            float s = Seed * 0.0131f;
            // Broad, domain-warped noise fields, one per zone, so the zones come as patches with ragged shores.
            float wx = (Noise.Value(p.x * 0.025f + s, p.y * 0.025f, 6101) - 0.5f) * 14f;
            float wy = (Noise.Value(p.x * 0.025f, p.y * 0.025f + s, 6102) - 0.5f) * 14f;
            // Finer bends on top, or the noise lattice's straight sides show as square patches.
            wx += (Noise.Value(p.x * 0.11f, p.y * 0.11f, 6103) - 0.5f) * 11f + (Noise.Value(p.x * 0.31f, p.y * 0.31f, 6105) - 0.5f) * 3.5f;
            wy += (Noise.Value(p.x * 0.11f, p.y * 0.11f, 6104) - 0.5f) * 11f + (Noise.Value(p.x * 0.31f, p.y * 0.31f, 6106) - 0.5f) * 3.5f;
            var q = new Vector2(p.x + wx, p.y + wy);
            float dune = DesertZones.Step(0.5f, 0.72f, Noise.Value(q.x * 0.03f, q.y * 0.03f, 6111 + Seed));
            float salt = DesertZones.Step(0.6f, 0.76f, Noise.Value(q.x * 0.04f + 7.1f, q.y * 0.04f, 6112 + Seed));
            float rock = DesertZones.Step(0.58f, 0.74f, Noise.Value(q.x * 0.045f, q.y * 0.045f + 3.3f, 6113 + Seed));
            float scrub = DesertZones.Step(0.4f, 0.62f, Noise.Value(q.x * 0.05f + 1.7f, q.y * 0.05f + 9.1f, 6114 + Seed));
            float outside = Outside(p);
            if (!inside)
            {
                // Beyond the edge the open desert takes over: dunes and salt pans further out, less scrub.
                float far = Mathf.Clamp01(outside / Border);
                dune = Mathf.Max(dune, DesertZones.Step(0.25f, 1f, far) * 0.8f);
                scrub *= 1f - far * 0.6f;
                // The first tiles out are still the map's own dry grass, so no line runs along the edge.
                float near = Near(p, outside);
                scrub = Mathf.Max(scrub, 0.55f * near);
                dune *= 1f - 0.5f * near;
                salt *= 1f - 0.5f * near;
            }
            else if (t == Terrain.Grass)
            {
                // The map's dry grass reads as scrub: tufted sand.
                scrub = Mathf.Max(scrub, 0.55f);
                dune *= 0.5f;
                salt *= 0.5f;
            }
            else if (t == Terrain.Forest)
            {
                // Under the trees: needles and scrub only.
                dune = salt = rock = 0f;
                scrub = 0.8f;
            }
            // The layout's lean (a snow map is mostly salt-white and rock, a prairie mostly scrub); none on Badlands.
            if (!ReferenceEquals(look, MapLook.Default))
            {
                var lean = look.Lean(new Vector4(dune, salt, rock, scrub));
                dune = lean.x; salt = lean.y; rock = lean.z; scrub = lean.w;
            }
            // The arroyo's banks are red rock.
            float a = ArroyoDistance(p);
            if (a < 7f) { rock = Mathf.Max(rock, 1f - DesertZones.Step(4.2f, 7f, a)); salt = 0f; dune *= 0.3f; }
            // Each later zone takes its share from what is left, so they never sum past 1.
            float left = 1f;
            rock = Mathf.Min(rock, left); left -= rock;
            salt = Mathf.Min(salt, left); left -= salt;
            dune = Mathf.Min(dune, left); left -= dune;
            scrub = Mathf.Min(scrub, left);
            return new Vector4(dune, salt, rock, scrub);
        }

        // 1 at the map's edge, gone some ten tiles out, unevenly.
        static float Near(Vector2 p, float outside) { return 1f - Step(1f, 12f, outside + (Noise.Value(p.x * 0.13f, p.y * 0.13f, 6107) - 0.5f) * 7f); }

        /// <summary>How much of the zone look the ground takes (0 keeps the tile's own drawn look).</summary>
        public float Wildness(Vector2 p, Terrain t, bool inside, float calm)
        {
            float w;
            if (!inside) w = Mathf.Lerp(0.9f, 0.82f, Near(p, Outside(p)));
            else if (t == Terrain.Grass) w = 0.82f;
            else if (t == Terrain.Dirt) w = 0.62f;
            else if (t == Terrain.Forest) w = 0.4f;
            else return 0f; // fertile ground and gold veins keep their look: they matter for building
            if (ArroyoDistance(p) < 4.4f) w *= 0.35f;
            return w * (1f - calm * 0.92f);
        }

        /// <summary>
        /// Soft relief for the shader's lighting (no geometry changes, so units, rings and buildings stay put): low
        /// dune ridges across the wind in the dune fields, and gentle swells everywhere wild.
        /// </summary>
        public float Relief(Vector2 p, float dune, float wild, Vector2 wind)
        {
            // Only a real dune field has ridges, low and round: a steep lee side read as a dark stain on the ground.
            float field = DesertZones.Step(0.35f, 0.85f, dune) * wild;
            float swell = Noise.Value(p.x * 0.09f, p.y * 0.09f, 6202 + Seed) * 0.3f * wild;
            if (field <= 0f) return swell;
            float along = Vector2.Dot(p, wind) * 0.11f + (Noise.Value(p.x * 0.06f, p.y * 0.06f, 6201 + Seed) - 0.5f) * 3f;
            float f = along - Mathf.Floor(along);
            float ridge = f < 0.62f ? DesertZones.Step(0f, 1f, f / 0.62f) : 1f - DesertZones.Step(0f, 1f, (f - 0.62f) / 0.38f);
            return Mathf.Clamp01(ridge * field * 0.34f + swell);
        }

        /// <summary>
        /// The two mask textures for the ground shader, PerTile texels a tile over the whole drawn ground (map plus
        /// border), uv-aligned with the ground mesh. zones: dune, salt, red rock, scrub. use: wildness, wetness, track
        /// wear, relief height. Water lines (pairs of points, with a half width in z) add wet sand.
        /// </summary>
        public void Bake(Vector2 wind, List<Vector3> water, out Texture2D zones, out Texture2D use)
        {
            int n = Mathf.RoundToInt(Span * PerTile);
            var zpx = new Color32[n * n];
            var upx = new Color32[n * n];
            float min = MinX, step = 1f / PerTile;
            Parallel.For(0, n, row =>
            {
                for (int col = 0; col < n; col++)
                {
                    var p = new Vector2(min + (col + 0.5f) * step, min + (row + 0.5f) * step);
                    float calm = Calm(p);
                    // Map looks round: the terrain under the texel is read through the ground texture's own noise
                    // warp and a three-by-three bell over the tiles round it, so a lane's edge, a drift or a wood's
                    // floor meets the wild ground in one soft line instead of the tile grid's steps and teeth.
                    float gx = p.x + (Noise.Value(p.x * 1.1f, p.y * 1.1f, 101) - 0.5f) * 0.8f + (Noise.Value(p.x * 3.3f, p.y * 3.3f, 303) - 0.5f) * 0.3f;
                    float gy = p.y + (Noise.Value(p.x * 1.1f, p.y * 1.1f, 202) - 0.5f) * 0.8f + (Noise.Value(p.x * 3.3f, p.y * 3.3f, 404) - 0.5f) * 0.3f;
                    int ix = Mathf.FloorToInt(gx), iy = Mathf.FloorToInt(gy);
                    float ox = gx - ix - 0.5f, oy = gy - iy - 0.5f;
                    float bx0 = 0.5f * (0.5f - ox) * (0.5f - ox), bx1 = 0.75f - ox * ox, bx2 = 0.5f * (0.5f + ox) * (0.5f + ox);
                    float by0 = 0.5f * (0.5f - oy) * (0.5f - oy), by1 = 0.75f - oy * oy, by2 = 0.5f * (0.5f + oy) * (0.5f + oy);
                    System.Span<int> keys = stackalloc int[9];
                    System.Span<float> ws = stackalloc float[9];
                    int kinds = 0;
                    for (int j = 0; j < 3; j++)
                        for (int i = 0; i < 3; i++)
                        {
                            int tx = ix + i - 1, ty = iy + j - 1;
                            int key = Map.InBounds(tx, ty) ? (int)Map.At(tx, ty) : 256 + (int)Terrain.Dirt;
                            float w = (i == 0 ? bx0 : i == 1 ? bx1 : bx2) * (j == 0 ? by0 : j == 1 ? by1 : by2);
                            int at = 0;
                            while (at < kinds && keys[at] != key) at++;
                            if (at == kinds) { keys[kinds] = key; ws[kinds] = 0f; kinds++; }
                            ws[at] += w;
                        }
                    float wild = 0f, total = 0f;
                    var mix = Vector4.zero;
                    for (int i = 0; i < kinds; i++) { ws[i] *= ws[i]; total += ws[i]; }
                    for (int i = 0; i < kinds; i++)
                    {
                        float w = ws[i] / total;
                        if (w < 0.01f) continue;
                        var t = (Terrain)(keys[i] & 255);
                        bool within = keys[i] < 256;
                        float wi = Wildness(p, t, within, calm);
                        wild += wi * w;
                        if (wi > 0f) mix += Mix(p, t, within) * w;
                    }
                    float wet = WetAt(p, water);
                    float road = RoadDistance(p);
                    // Worn tracks: the trampled shoulders of each lane and the beaten ring around each town.
                    float wear = Mathf.Max(1f - DesertZones.Step(0.4f, 1.1f, Mathf.Abs(road - 3f)) * 0.6f, 0f);
                    float town = TownDistance(p);
                    wear = Mathf.Max(wear, (1f - DesertZones.Step(0.2f, 2.2f, Mathf.Abs(town - 0.6f))) * 0.7f);
                    if (!Map.InBounds(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y))) wear *= 0.3f;
                    float relief = Relief(p, mix.x, wild, wind);
                    // Roads lie a little sunk between low banks, and nothing is quite level: the low sun shows it.
                    float sunk = 1f - DesertZones.Step(1.1f, 2.4f, road), bank = 1f - DesertZones.Step(0f, 1.1f, Mathf.Abs(road - 2.7f));
                    float rolls = Noise.Value(p.x * 0.24f, p.y * 0.24f, 6203 + Seed) * 0.6f + Noise.Value(p.x * 0.6f, p.y * 0.6f, 6204 + Seed) * 0.4f;
                    relief = Mathf.Clamp01(relief * 0.8f + 0.1f - 0.055f * sunk + 0.04f * bank * (0.4f + 0.6f * rolls) + 0.12f * rolls);
                    zpx[row * n + col] = new Color32(B(mix.x), B(mix.y), B(mix.z), B(mix.w));
                    upx[row * n + col] = new Color32(B(wild), B(wet), B(wear), B(relief));
                }
            });
            zones = MaskTexture(n, zpx, "Desert zones");
            use = MaskTexture(n, upx, "Desert use");
        }

        static float WetAt(Vector2 p, List<Vector3> water)
        {
            float wet = 0f;
            if (water == null) return 0f;
            for (int i = 0; i + 1 < water.Count; i += 2)
            {
                var a = new Vector2(water[i].x, water[i].y);
                var b = new Vector2(water[i + 1].x, water[i + 1].y);
                float half = water[i].z;
                var ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                float d = (a + ab * t - p).magnitude;
                wet = Mathf.Max(wet, 1f - DesertZones.Step(half * 0.6f, half + 1.6f, d));
            }
            return wet;
        }

        /// <summary>HLSL's smoothstep: 0 at or below edge0, 1 at or above edge1, smooth between (Mathf.SmoothStep is
        /// an interpolation, not this).</summary>
        public static float Step(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static byte B(float v) { return (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255); }

        static Texture2D MaskTexture(int n, Color32[] px, string name)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false, true)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
