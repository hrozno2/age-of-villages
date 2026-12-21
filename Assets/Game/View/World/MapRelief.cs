using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Landscape round: how one map layout's solid terrain stands up (view only, plain numbers), and the mesh and
    /// texture made from them. The mesa tiles become one smoothed rock mass: a rounded outline, cliff faces with a
    /// scree foot, an uneven top that climbs toward the middle of a big mass (mountains on the snow map, a ridge on
    /// the crater rim, low grassy banks on the prairie). The colours come from the layout's <see cref="MapLook"/>
    /// swatches, baked with strata bands into one small texture that the banks, ford beds and ruin walls share, so all
    /// of it is one mesh and one material. Built once per map; nothing per frame.
    /// </summary>
    public sealed class MapRelief
    {
        // ---- The rock mass ----
        /// <summary>The height of the cliff at the rim of a mass, in world units.</summary>
        public float Cliff = 2.2f;
        /// <summary>How fast the top climbs going in from the rim (units a tile) and how far it climbs at most. Kept
        /// under the camera's slope so a mass hides no more ground behind it than its rim does.</summary>
        public float Slope = 0.25f, MaxRise = 1.4f;
        /// <summary>Crags: how much the top of a deep mass heaves, in world units.</summary>
        public float Rough = 0.25f;
        /// <summary>Benches: the top is cut into steps this high (0: none), by this share.</summary>
        public float Terrace = 0.7f, TerraceMix = 0.7f;
        /// <summary>How far the scree foot reaches out from the rim, in tiles (kept well under a third of a tile).</summary>
        public float Foot = 0.2f;
        /// <summary>A top face tilted more than this (its normal's y below it) is drawn as a rock face, not as cap.</summary>
        public float SteepNy = 0.74f;
        /// <summary>The strata: the bands' height in world units and how dark the darkest band is.</summary>
        public float Band = 0.3f, BandDark = 0.72f;
        /// <summary>Scales the look's side swatch (darker rock under snow, so the faces stand out from it).</summary>
        public float SideShade = 1f;
        /// <summary>How far the rock's colour is drained towards grey.</summary>
        public float Bleach = 0.08f;
        /// <summary>The tops are drawn with the ground's own shader where there is one (Medium and up); snow and the
        /// crater's black ridge keep the painted cap.</summary>
        public bool GroundCaps { get { return SnowLine <= 0f && Slope < 1f; } }

        // ---- Snow and ice ----
        /// <summary>Above this height the faces are dusted with snow (0: no snow).</summary>
        public float SnowLine;
        public Color Snow = Hex(0xF3F6FA);
        /// <summary>The cap's own colour instead of the look's top swatch, by this share (snow lying on every top).</summary>
        public float CapSnow;
        /// <summary>The share of the open ground's colour in the cap (grass growing on the banks).</summary>
        public float CapGround;
        /// <summary>Standing water is frozen: pale cracked ice.</summary>
        public bool Ice;

        public const int Margin = 3;
        /// <summary>Where the rim of the rock is drawn in the smoothed field: a hair outside the tile edge.</summary>
        public const float RimLevel = 0.48f;

        static Color Hex(int rgb) { return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f); }

        static readonly MapRelief Default = new MapRelief { CapGround = 0.45f };
        // Red mesa country: a tall table with benches.
        static readonly MapRelief Crown = new MapRelief { Cliff = 2.5f, Slope = 0.3f, MaxRise = 1.8f, Rough = 0.3f, Terrace = 0.8f, CapGround = 0.4f };
        // Canyon walls: taller, rougher.
        static readonly MapRelief Gorge = new MapRelief { Cliff = 2.8f, Slope = 0.35f, MaxRise = 2.2f, Rough = 0.45f, Terrace = 0.9f, CapGround = 0.3f };
        // Snow mountains: a rock foot, then long climbs to craggy white tops.
        static readonly MapRelief Hoarfrost = new MapRelief
        {
            Cliff = 1.9f, Slope = 0.85f, MaxRise = 5f, Rough = 2.2f, Terrace = 0f, SteepNy = 0.74f,
            Band = 0.36f, BandDark = 0.55f, SideShade = 0.72f, SnowLine = 2.9f, CapSnow = 0.85f, Ice = true,
        };
        // Storm shore: low dark sea rock.
        static readonly MapRelief Strand = new MapRelief { Cliff = 1.3f, Slope = 0.25f, MaxRise = 0.8f, Rough = 0.25f, Terrace = 0.45f, TerraceMix = 0.5f };
        // Prairie bluffs: low banks with grass on top.
        static readonly MapRelief Prairie = new MapRelief { Cliff = 0.8f, Slope = 0.18f, MaxRise = 0.4f, Rough = 0.1f, Terrace = 0f, Foot = 0.16f, Band = 0.2f, CapGround = 0.7f };
        // Crater rim: a sharp black ridge.
        static readonly MapRelief Caldera = new MapRelief { Cliff = 1.3f, Slope = 1.1f, MaxRise = 2.4f, Rough = 0.5f, Terrace = 0f, SteepNy = 0.6f, BandDark = 0.6f };

        // Content wave. The railway cut: sheer slate blasted in benches, its long walls climbing away from the beds.
        static readonly MapRelief Ironhorse = new MapRelief { Cliff = 1.9f, Slope = 0.42f, MaxRise = 3.4f, Rough = 0.55f, Terrace = 1.1f, TerraceMix = 0.85f, Band = 0.28f, BandDark = 0.6f, Bleach = 0.55f };
        // The mill bottoms: low mossy banks.
        static readonly MapRelief Bottoms = new MapRelief { Cliff = 1.1f, Slope = 0.2f, MaxRise = 0.6f, Rough = 0.2f, Terrace = 0f, Foot = 0.15f, CapGround = 0.6f };

        public static MapRelief For(MapLayout layout)
        {
            switch (layout)
            {
                case MapLayout.SawtoothGorge: return Gorge;
                case MapLayout.CrownMesa: return Crown;
                case MapLayout.HoarfrostPass: return Hoarfrost;
                case MapLayout.ThunderheadStrand: return Strand;
                case MapLayout.WindscourPrairie: return Prairie;
                case MapLayout.AshfallCaldera: return Caldera;
                case MapLayout.IronhorseCut: return Ironhorse;
                case MapLayout.Wheelhouse: return Bottoms;
                default: return Default;
            }
        }

        /// <summary>No rock stands higher than this.</summary>
        public float MaxHeight { get { return Cliff * 1.3f + MaxRise + Rough * 1.3f + 0.5f; } }

        // ---- The relief texture: rows of the one small texture every part of the relief mesh reads ----
        const int TexW = 64, TexH = 512;
        const int FaceRows = 300, RuinRow0 = 312, RuinRows = 32, CapRow0 = 456, CapRows = 56;
        const float BankRow = 360f, FordRow = 380f, StoneRow = 400f, DuneRow = 420f, FloorRow = 440f;

        /// <summary>Texture row of a rock face at a height: the strata are level bands across every face.</summary>
        public float FaceV(float height) { return (2f + Mathf.Clamp01(height / MaxHeight) * (FaceRows - 4f)) / TexH; }
        /// <summary>Texture row of the cap, 0 at the rim's height and 1 on the highest tops.</summary>
        public float CapV(float t) { return (CapRow0 + 3f + Mathf.Clamp01(t) * (CapRows - 6f)) / TexH; }
        /// <summary>Texture row of a ruin wall, 0 at its foot and 1 at the top of the tallest.</summary>
        public static float RuinV(float t) { return (RuinRow0 + 2f + Mathf.Clamp01(t) * (RuinRows - 4f)) / TexH; }
        public static readonly float BankV = BankRow / TexH, FordV = FordRow / TexH, StoneV = StoneRow / TexH,
            DuneV = DuneRow / TexH, FloorV = FloorRow / TexH;

        Color Bleached(Color c)
        {
            float grey = c.grayscale;
            return Color.Lerp(c, new Color(grey, grey, grey, 1f), Bleach);
        }

        /// <summary>The relief texture for a layout's look (64 by 512, no mips; the caller owns it).</summary>
        public Texture2D Texture(MapLook look)
        {
            // Sun-bleached: the swatches keep the atlas's strength for small things; a whole cliff takes less.
            var side = Bleached(Swatches.ColorOf(look.MesaSide) * SideShade);
            var top = Color.Lerp(Color.Lerp(Bleached(Swatches.ColorOf(look.MesaTop)), look.Grass, CapGround), Snow, CapSnow);
            var ruin = Swatches.ColorOf(look.RuinsTint);
            var ground = look.Grass;
            var px = new Color32[TexW * TexH];
            float hMax = MaxHeight;
            for (int row = 0; row < TexH; row++)
                for (int x = 0; x < TexW; x++)
                {
                    Color c;
                    float grain = Noise.Hash(x, row, 9201);
                    if (row < FaceRows + 6)
                    {
                        float y = Mathf.Min(row, FaceRows - 1) / (float)FaceRows * hMax;
                        // The beds wander a little along the face, so the bands are not ruled lines.
                        float yy = y + (Noise.Value(x / 8f, row / 48f, 9202, 8) - 0.5f) * Band * 1.1f;
                        float q = yy / Band;
                        int band = Mathf.FloorToInt(q);
                        float fr = q - band;
                        float shade = BandDark + (1.12f - BandDark) * Noise.Hash(band, 3, 9203);
                        c = side * shade;
                        if (Noise.Hash(band, 5, 9204) > 0.7f) c = Color.Lerp(c, top, 0.38f);
                        // Thin leaves inside each bed, so the rock reads as layer on layer.
                        float leaf = yy / (Band * 0.31f) + Noise.Value(x / 4f, row / 20f, 9207, 16) * 0.9f;
                        c *= 0.86f + 0.24f * Noise.Hash(Mathf.FloorToInt(leaf), 7, 9208);
                        if (fr < 0.16f) c *= 0.66f;                    // the shadowed seam under each bed
                        else if (fr > 0.86f) c *= 1.07f;               // its lit lip
                        c *= 0.95f + grain * 0.1f;
                        // Scree at the foot: rock dust over the ground's colour.
                        var scree = Color.Lerp(side, ground, 0.5f) * (0.82f + grain * 0.14f);
                        c = Color.Lerp(scree, c, DesertZones.Step(0.12f, 0.5f, y));
                        if (SnowLine > 0f)
                        {
                            float drift = Noise.Value(x * 10f / TexW, row / 30f, 9205, 10);
                            float s = DesertZones.Step(SnowLine, SnowLine + 4.5f, y + (drift - 0.5f) * 1.6f) * 0.6f;
                            if (fr > 0.8f && y > SnowLine - 0.8f) s = Mathf.Max(s, 0.5f); // snow lying on the ledges
                            c = Color.Lerp(c, Snow * (0.96f + grain * 0.04f), s);
                        }
                    }
                    else if (row < RuinRow0 + RuinRows + 4)
                    {
                        // Laid stone: courses with a dark joint, staggered uprights, darker toward the foot.
                        int r = Mathf.Clamp(row - RuinRow0, 0, RuinRows - 1);
                        int course = r / 6;
                        bool joint = r % 6 == 0 || (x + course * 7) % 14 == 0;
                        c = ruin * (0.66f + 0.38f * r / (RuinRows - 1f)) * (0.88f + Noise.Hash(x / 14 + course * 31, course, 9206) * 0.2f);
                        if (joint) c *= 0.74f;
                        c *= 0.96f + grain * 0.08f;
                    }
                    else if (row < 370) c = Color.Lerp(ground, look.Recolour ? look.Wet : ground * 0.45f, 0.55f);
                    else if (row < 390) c = Color.Lerp(look.Water, Color.Lerp(ground, Color.white, 0.3f), 0.4f);
                    else if (row < 410) c = Color.Lerp(Swatches.ColorOf(Swatch.Rock), look.Water, 0.3f);
                    else if (row < 430) c = Color.Lerp(look.Recolour ? look.Dune : Swatches.ColorOf(look.DuneTint), ground, 0.2f) * (0.95f + grain * 0.08f);
                    else if (row < 448) c = Color.Lerp(ruin, look.Recolour ? look.Earth : ground, 0.7f);
                    else
                    {
                        float t = Mathf.Clamp01((row - CapRow0) / (CapRows - 1f));
                        c = Color.Lerp(Color.Lerp(top, side, 0.45f) * 0.86f, top * 1.1f, t);
                        if (SnowLine > 0f) c = Color.Lerp(c, Snow, DesertZones.Step(0.05f, 0.45f, t));
                    }
                    c.a = 1f;
                    px[row * TexW + x] = c;
                }
            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, false)
            {
                name = "Relief (runtime)", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>A tiling sheet of pale ice split by cracks (128 square; the caller owns it), tinted by the water colour.</summary>
        public static Texture2D IceTexture()
        {
            const int n = 128, cells = 4;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = x * cells / (float)n, fy = y * cells / (float)n;
                    int cx = Mathf.FloorToInt(fx), cy = Mathf.FloorToInt(fy);
                    float d1 = 9f, d2 = 9f;
                    for (int oy = -1; oy <= 1; oy++)
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            int gx = cx + ox, gy = cy + oy;
                            int wx = ((gx % cells) + cells) % cells, wy = ((gy % cells) + cells) % cells;
                            float px0 = gx + Noise.Hash(wx, wy, 9211), py0 = gy + Noise.Hash(wx, wy, 9212);
                            float d = Mathf.Sqrt((px0 - fx) * (px0 - fx) + (py0 - fy) * (py0 - fy));
                            if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                        }
                    // Milky ice with paler frost patches; the cracks are thin white lines, a few of them deep and dark.
                    float frost = Noise.Value(fx * 1.5f, fy * 1.5f, 9213, cells * 3 / 2);
                    float v = 0.84f + frost * 0.1f;
                    float crack = d2 - d1;
                    bool deep = Noise.Hash(Mathf.FloorToInt(fx), Mathf.FloorToInt(fy), 9215) > 0.7f;
                    if (crack < 0.022f) v = deep ? 0.7f : 1f;
                    else if (crack < 0.06f) v = Mathf.Lerp(deep ? 0.8f : 0.97f, v, (crack - 0.022f) / 0.038f);
                    if (Noise.Hash(x, y, 9214) > 0.99f) v = 1f;
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);
                    px[y * n + x] = new Color32(b, b, b, 255);
                }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true)
            {
                name = "Ice (runtime)", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear,
            };
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        // ---- The rock mesh ----

        /// <summary>The top's height above the ground at a point lying depth tiles inside the rim.</summary>
        float HeightAt(float x, float z, float depth)
        {
            float broad = Noise.Value(x * 0.45f + 3.1f, z * 0.45f + 7.7f, 9101);
            float block = Noise.Hash(Mathf.FloorToInt(x * 0.5f + broad), Mathf.FloorToInt(z * 0.5f - broad), 9102) - 0.5f;
            float h = Cliff * (0.84f + 0.3f * broad + 0.14f * block * (1f - 0.7f * Mathf.Clamp01(depth - 0.6f)));
            if (MaxRise > 0f) h += MaxRise * (1f - Mathf.Exp(-depth * Slope / MaxRise));
            // Crags: long ridge lines with peaks along them, growing with the depth inside the mass.
            float deep = Mathf.Clamp01(depth / 3f);
            float ridge = 1f - Mathf.Abs(2f * Noise.Value(x * 0.085f + 11.3f, z * 0.085f + 4.1f, 9103) - 1f);
            float spur = 1f - Mathf.Abs(2f * Noise.Value(x * 0.2f, z * 0.2f, 9106) - 1f);
            h += Rough * deep * (ridge * ridge * 1.25f + spur * spur * 0.45f - 0.5f);
            h += Rough * 0.12f * Mathf.Clamp01(depth) * (Noise.Value(x * 0.9f, z * 0.9f, 9104) - 0.5f);
            if (Terrace > 0f)
            {
                // Benches near the rim; the inside of a table is left smooth.
                float q = h / Terrace, fl = Mathf.Floor(q);
                float mix = TerraceMix * (1f - 0.8f * Mathf.Clamp01(depth - 0.6f));
                // Unity's SmoothStep here returns 0.62 to 1 (not 0 to 1): the cliff heights and landmarks are tuned to that.
                h = Mathf.Lerp(h, Terrace * (fl + Mathf.SmoothStep(0.62f, 1f, q - fl)), mix);
            }
            return Mathf.Max(h, Cliff * 0.55f);
        }

        Vector2 FaceUV(Vector3 p) { return new Vector2((p.x * 0.9f + p.z * 0.6f) / 6f, FaceV(p.y)); }

        Vector2 CapUV(Vector3 p)
        {
            // Snow maps whiten with height; elsewhere the cap's light and dark wander in broad patches.
            float patch = Noise.Value(p.x * 0.12f, p.z * 0.12f, 9105) * 0.5f + Noise.Value(p.x * 0.43f, p.z * 0.43f, 9108) * 0.3f + Noise.Hash(Mathf.RoundToInt(p.x * 3f), Mathf.RoundToInt(p.z * 3f), 9109) * 0.2f;
            float t = SnowLine > 0f
                ? (p.y - Cliff) / Mathf.Max(0.5f, MaxHeight - Cliff - 1f) + (patch - 0.5f) * 0.12f
                : patch;
            return new Vector2(p.x * 0.31f + p.z * 0.23f, CapV(t));
        }

        // ---- The rock as drawn, for what stands or drives on it ----
        static ReliefField top;
        static float[] topHeights;

        /// <summary>Ground and light round: how high the rock drawn on the current map stands over the ground at a point
        /// (0 off the rock): for a coach or a ring that crosses a mesa.</summary>
        public static float TopAt(float x, float z)
        {
            return top == null || top.At(x, z) < RimLevel ? 0f : top.Between(topHeights, x, z);
        }

        /// <summary>Forgets the last map's rock (the map view does this before it builds).</summary>
        public static void ForgetTop() { top = null; topHeights = null; }

        // The worn top's normal: the heights' slope, with a third of each facet's own left in so it still reads as rock.
        Vector3 Worn(ReliefField f, float[] h, Vector3 p, Vector3 flat)
        {
            const float e = 0.6f;
            float at = f.Between(h, p.x, p.z);
            float Near(float x, float z) { return f.At(x, z) < 0.6f ? at : f.Between(h, x, z); }
            var n = new Vector3(Near(p.x - e, p.z) - Near(p.x + e, p.z), 2f * e, Near(p.x, p.z - e) - Near(p.x, p.z + e)).normalized;
            return Vector3.Slerp(n, flat, 0.3f);
        }

        static Vector3 OnGround(Vector3 p) { p.y += WorldGround.Height(p.x, p.z); return p; }

        // One top triangle: cap where it lies flat enough, rock face where it is steep.
        void Top(ReliefMesh mesh, ReliefMesh caps, ReliefField f, float[] h, Vector3 a, Vector3 b, Vector3 c)
        {
            var n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) return;
            bool steep = Mathf.Abs(n.normalized.y) < SteepNy;
            if (steep) mesh.Tri(OnGround(a), OnGround(b), OnGround(c), FaceUV(a), FaceUV(b), FaceUV(c), Vector3.up);
            else
            {
                var flat = n.y < 0f ? -n.normalized : n.normalized;
                caps.Tri(OnGround(a), OnGround(b), OnGround(c), CapUV(a), CapUV(b), CapUV(c), Worn(f, h, a, flat), Worn(f, h, b, flat), Worn(f, h, c, flat), Vector3.up);
            }
        }

        /// <summary>
        /// Adds the map's rock to the mesh: the mesa tiles as one smoothed mass. perTile lattice points a tile along
        /// the rim (2 on low graphics, 3 otherwise); tiles wholly inside a mass are two triangles each either way.
        /// </summary>
        internal void BuildRock(MapDef map, int perTile, bool low, ReliefMesh mesh, ReliefMesh caps)
        {
            var f = new ReliefField(map, t => t == Sim.Terrain.Mesa, perTile, Margin);
            if (!f.Any) return;
            int S = f.S;
            var depth = f.Distance(RimLevel);
            var h = new float[f.V.Length];
            for (int j = 0; j < f.Nz; j++)
                for (int i = 0; i < f.Nx; i++)
                {
                    int k = j * f.Nx + i;
                    if (f.V[k] <= 0f) continue;
                    h[k] = HeightAt(f.X(i), f.X(j), depth[k]) + Noise.Hash(i, j, 9107) * 0.07f;
                }

            // Tiles wholly inside a mass are drawn coarse; the lattice points along their edges are put on the straight
            // line between the tile's corners, so the fine tiles beside them meet them without a crack.
            var coarse = new bool[f.Tw * f.Th];
            for (int ty = 1; ty < f.Th - 1; ty++)
                for (int tx = 1; tx < f.Tw - 1; tx++)
                {
                    bool all = true;
                    for (int oy = -1; oy <= 1 && all; oy++)
                        for (int ox = -1; ox <= 1; ox++)
                            if (!f.On(tx + ox, ty + oy)) { all = false; break; }
                    coarse[ty * f.Tw + tx] = all;
                }
            for (int ty = 0; ty < f.Th; ty++)
                for (int tx = 0; tx < f.Tw; tx++)
                {
                    if (!coarse[ty * f.Tw + tx]) continue;
                    int i0 = tx * S, j0 = ty * S;
                    int a = j0 * f.Nx + i0, b = a + S, c = a + S * f.Nx, d = c + S;
                    for (int k = 1; k < S; k++)
                    {
                        float t = (float)k / S;
                        h[a + k] = Mathf.Lerp(h[a], h[b], t);
                        h[c + k] = Mathf.Lerp(h[c], h[d], t);
                        h[a + k * f.Nx] = Mathf.Lerp(h[a], h[c], t);
                        h[b + k * f.Nx] = Mathf.Lerp(h[b], h[d], t);
                    }
                }

            top = f; topHeights = h;

            // The rim's fine cells: the top out to the rim, and from each piece of the rim the cliff down to its foot.
            float[] rowAt = low ? new[] { 1f, 0.24f, 0f } : new[] { 1f, 0.8f, 0.54f, 0.2f, 0f };
            float[] rowOut = low ? new[] { 0f, 0.4f, 1f } : new[] { 0f, 0.5f, 0.26f, 0.6f, 1f };
            f.March(RimLevel, h, coarse,
                (p, n) => { for (int k = 1; k + 1 < n; k++) Top(mesh, caps, f, h, p[0], p[k], p[k + 1]); },
                (a, b) =>
                {
                    var na = f.Outward(a.x, a.z); var nb = f.Outward(b.x, b.z);
                    if (na == Vector2.zero || nb == Vector2.zero)
                    {
                        var along = new Vector2(b.x - a.x, b.z - a.z).normalized;
                        na = nb = new Vector2(along.y, -along.x);
                    }
                    var toward = new Vector3(na.x + nb.x, 0.35f, na.y + nb.y);
                    Vector3 pa = a, pb = b;
                    for (int r = 1; r < rowAt.Length; r++)
                    {
                        var qa = Row(a, na, rowAt[r], rowOut[r], r);
                        var qb = Row(b, nb, rowAt[r], rowOut[r], r);
                        mesh.Quad(OnGround(pa), OnGround(pb), OnGround(qb), OnGround(qa), FaceUV(pa), FaceUV(pb), FaceUV(qb), FaceUV(qa), toward);
                        pa = qa; pb = qb;
                    }
                });

            // The inside of a big mass: a tile a quad, split one way then the other so no grain shows.
            for (int ty = 0; ty < f.Th; ty++)
                for (int tx = 0; tx < f.Tw; tx++)
                {
                    if (!coarse[ty * f.Tw + tx]) continue;
                    int i0 = tx * S, j0 = ty * S;
                    int a = j0 * f.Nx + i0;
                    float x0 = f.X(i0), z0 = f.X(j0);
                    var p00 = new Vector3(x0, h[a], z0); var p10 = new Vector3(x0 + 1f, h[a + S], z0);
                    var p01 = new Vector3(x0, h[a + S * f.Nx], z0 + 1f); var p11 = new Vector3(x0 + 1f, h[a + S * f.Nx + S], z0 + 1f);
                    if (((tx + ty) & 1) == 0) { Top(mesh, caps, f, h, p00, p01, p11); Top(mesh, caps, f, h, p00, p11, p10); }
                    else { Top(mesh, caps, f, h, p00, p01, p10); Top(mesh, caps, f, h, p10, p01, p11); }
                }
        }

        // A point of the cliff under rim point p: at the share `at` of the rim's height, pushed out by the share
        // `reach` of the foot (unevenly, so the face is not a ruled sheet). The lowest row is sunk into the ground.
        Vector3 Row(Vector3 p, Vector2 outward, float at, float reach, int row)
        {
            float wobble = 0.65f + 0.7f * Noise.Value(p.x * 1.9f + row * 3.3f, p.z * 1.9f - row * 1.7f, 9110);
            float o = Foot * reach * wobble;
            return new Vector3(p.x + outward.x * o, at > 0f ? p.y * at : -0.08f, p.z + outward.y * o);
        }
    }
}
