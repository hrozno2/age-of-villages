using System.Threading.Tasks;
using AgeOfVillages.Sim;
using UnityEngine;
using Terrain = AgeOfVillages.Sim.Terrain;

namespace AgeOfVillages.View
{
    /// <summary>Textures generated in code from the <see cref="Palette"/>: the model swatch atlas, the ground, and soft sprites.</summary>
    public static class PlaceholderTextures
    {
        public const int AtlasColumns = 8;
        public const int AtlasRows = (Swatches.Count + AtlasColumns - 1) / AtlasColumns;
        const int Cell = 128;
        // Each face samples only the inner part of a cell, so mip levels never bleed a neighbour's colour in.
        const int Inset = 16;
        // The simple patterns are drawn on a coarse grid of this many texels.
        const int Coarse = 4;

        /// <summary>One shaded cell per <see cref="Swatch"/>: a bottom-to-top gradient, grain, and the swatch's pattern.</summary>
        public static Texture2D Atlas()
        {
            int w = AtlasColumns * Cell, h = AtlasRows * Cell;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, 5, false)
            {
                name = "SwatchAtlas",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
            };
            var px = new Color32[w * h];
            Parallel.For(0, Swatches.Count, s =>
            {
                var swatch = (Swatch)s;
                var baseColor = Swatches.ColorOf(swatch);
                var coat = Palette.Coat(swatch);
                var pattern = Swatches.Pattern(swatch);
                bool scaled = SurfacePaint.ToScale(pattern);
                bool accent = swatch == Swatch.TeamRed || swatch == Swatch.TeamBlue || swatch == Swatch.Electric
                              || swatch == Swatch.GoldFleck || swatch == Swatch.Neutral || swatch == Swatch.AllyGreen || swatch == Swatch.AllyPlum || swatch == Swatch.AllyBone;
                int ox = (s % AtlasColumns) * Cell, oy = (s / AtlasColumns) * Cell;
                for (int y = 0; y < Cell; y++)
                    for (int x = 0; x < Cell; x++)
                    {
                        float t = (y + 0.5f - Inset) / (Cell - 2 * Inset);
                        Color c;
                        if (scaled)
                        {
                            var m = SurfacePaint.Shade(pattern, (x + 0.5f - Inset) / (Cell - 2 * Inset) * SurfacePaint.Wide, t * SurfacePaint.Tall, s);
                            var under = !Swatches.Painted(swatch) ? baseColor : Color.Lerp(baseColor, Palette.Weathered,
                                SurfacePaint.Bare((x + 0.5f - Inset) / (Cell - 2 * Inset) * SurfacePaint.Wide, t * SurfacePaint.Tall, s));
                            c = new Color(Mathf.Clamp01(under.r * m.x), Mathf.Clamp01(under.g * m.y), Mathf.Clamp01(under.b * m.z));
                        }
                        else if (pattern == SwatchPattern.Sign) c = SignPaint.Pixel(SignPaint.CellOf(swatch), (x + 0.5f - Inset) / (Cell - 2 * Inset), t);
                        else
                        {
                            int cx = x / Coarse, cy = y / Coarse;
                            float shade = accent ? 0.9f + 0.14f * Mathf.Clamp01(t) : 0.78f + 0.3f * Mathf.Clamp01(t);
                            shade += (Noise.Hash(cx, cy, s * 31 + 7) - 0.5f) * (accent ? 0.03f : 0.07f);
                            shade *= PatternShade(pattern, cx - Inset / Coarse, cy - Inset / Coarse, s);
                            if (swatch == Swatch.Dirt) shade *= Gravel(x, y, s);
                            c = coat != null ? Palette.Along(coat, t) * (1f + (shade - 0.93f) * 0.3f) : baseColor * shade;
                        }
                        c.a = 1f;
                        px[(oy + y) * w + ox + x] = c;
                    }
            });
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        /// <summary>The UV rectangle a face on this swatch maps across.</summary>
        public static Rect AtlasRect(Swatch s)
        {
            int i = (int)s;
            float w = AtlasColumns * Cell, h = AtlasRows * Cell;
            float x = (i % AtlasColumns) * Cell + Inset, y = (i / AtlasColumns) * Cell + Inset;
            return new Rect(x / w, y / h, (Cell - 2 * Inset) / w, (Cell - 2 * Inset) / h);
        }

        // Trodden earth: grit, and the dark of damp and dung in it.
        static float Gravel(int x, int y, int seed)
        {
            float grit = Noise.Hash(x / 2, y / 2, seed + 40);
            float stain = Noise.Value(x / 17f, y / 13f, seed + 41);
            return (grit > 0.95f ? 1.22f : grit < 0.06f ? 0.74f : 1f) * (0.82f + 0.3f * stain);
        }

        static float PatternShade(SwatchPattern p, int x, int y, int seed)
        {
            switch (p)
            {
                case SwatchPattern.Blotchy:
                    return 0.92f + Noise.Value(x / 5f, y / 5f, seed) * 0.16f;
                case SwatchPattern.Stalks:
                    return 0.9f + Noise.Hash(x, 1, seed) * 0.2f * (Mod(x, 3) == 0 ? 0.6f : 1f);
                default:
                    return 1f;
            }
        }

        /// <summary>
        /// What the ground texture marks beyond the tiles themselves: lane trails (pairs of points), each tile's town
        /// zone owner (-1 for none), the arroyo, and the monster camps (x, z, radius).
        /// </summary>
        public sealed class GroundMarks
        {
            public Vector2[] Trails = new Vector2[0];
            public sbyte[] ZoneOwner;
            public bool Arroyo;
            public Vector3[] Camps = new Vector3[0];
        }

        /// <summary>
        /// The whole ground as one texture: the map's tiles plus a border of open desert on every side. Each terrain
        /// gets its own grain (dusty dirt, dry grass, furrowed soil, flecked gold veins, needle-strewn forest floor);
        /// edges between terrains are warped by noise so the grid never shows. On top: wagon-rut lane trails, the two
        /// towns' packed ground with a team-coloured edge, the arroyo's dark bed and red banks, and trampled camps.
        /// </summary>
        public static Texture2D Ground(MapDef map, int border, int size, GroundMarks marks)
        {
            look = MapLook.Of(map); // weather maps round: the layout's own ground colours (read-only while the rows are drawn)
            var px = new Color32[size * size];
            float span = map.Width + 2f * border;
            roads = new RoadPaint(marks.Trails, map.Width, border, look);
            streets = new RoadPaint(GhostTown.Streets(map), map.Width, border, look);
            Parallel.For(0, size, row =>
            {
                for (int col = 0; col < size; col++)
                {
                    float fx = -border + (col + 0.5f) / size * span;
                    float fy = -border + (row + 0.5f) / size * span;
                    px[row * size + col] = GroundPixel(map, fx, fy, col, row, marks);
                }
            });
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
            {
                name = "Ground",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
            };
            tex.SetPixels32(px);
            tex.Apply(true, false);
            tex.Compress(false);
            return tex;
        }

        /// <summary>
        /// The arroyo's signed offset across its line, in x + y units (0 on the centre line); the generator's band is
        /// |x + y - 127| on tile indices, which is fx + fy - 128 on continuous coordinates.
        /// </summary>
        public static float ArroyoAcross(float fx, float fy) { return fx + fy - 128f; }

        /// <summary>Where the trickle of water wanders, as an offset in the same units, along u = fx - fy.</summary>
        public static float ArroyoMeander(float u)
        {
            return Mathf.Sin(u * 0.13f) * 0.75f + Mathf.Sin(u * 0.37f + 1.3f) * 0.3f + (Noise.Value(u * 0.2f, 3.7f, 4501) - 0.5f) * 0.6f;
        }

        /// <summary>1 along the arroyo's length, fading out past its two ends at x = 8 and x = 119.</summary>
        public static float ArroyoAlong(float fx)
        {
            return Mathf.Clamp01((fx - 6f) / 3f) * Mathf.Clamp01((122f - fx) / 3f);
        }

        // The look the ground being drawn uses; set by Ground before its rows are drawn.
        static MapLook look = MapLook.Default;
        static RoadPaint roads, streets;

        // How far a point is from the edge of its salt plate, in tiles. The plates are the cells round scattered points.
        static float PlateEdge(float x, float y)
        {
            const float size = 1.8f;
            x /= size; y /= size;
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
            float near = 9f, next = 9f;
            for (int j = cy - 1; j <= cy + 1; j++)
                for (int i = cx - 1; i <= cx + 1; i++)
                {
                    float dx = i + 0.1f + 0.8f * Noise.Hash(i, j, 41) - x, dy = j + 0.1f + 0.8f * Noise.Hash(i, j, 42) - y, d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < near) { next = near; near = d; }
                    else if (d < next) next = d;
                }
            return (next - near) * 0.5f * size;
        }

        static Color Washed(Color c, float share) { return share <= 0f ? c : Color.Lerp(c, look.Wash, share); }

        // Map looks round: what stands at one tile corner of the blend: the terrain (255 beyond the map) and, above
        // bit 8, the town zone's owner plus one.
        static int CornerKey(MapDef map, GroundMarks marks, int tx, int ty)
        {
            if (!map.InBounds(tx, ty)) return 255;
            int key = (int)map.At(tx, ty);
            if (marks.ZoneOwner != null)
            {
                int owner = marks.ZoneOwner[ty * map.Width + tx];
                if (owner >= 0) key |= (owner + 1) << 8;
            }
            return key;
        }

        static bool OpenKey(int key) { int t = key & 255; return t == 255 || t == (int)Terrain.Grass || t == (int)Terrain.Dirt; }

        static Color CornerColor(MapDef map, int key, float fx, float fy, int px, int py)
        {
            int t = key & 255;
            if (t == 255)
            {
                // Outside the map: grass thins into desert over a few tiles.
                float ox = Mathf.Max(0f, Mathf.Max(-fx, fx - map.Width));
                float oy = Mathf.Max(0f, Mathf.Max(-fy, fy - map.Height));
                float out01 = DesertZones.Step(0f, 7f, Mathf.Sqrt(ox * ox + oy * oy) + (Noise.Value(fx * 0.5f, fy * 0.5f, 808) - 0.5f) * 4f);
                return Color.Lerp(TerrainColor(Terrain.Grass, fx, fy, px, py), DesertColor(fx, fy, px, py), out01);
            }
            var c = TerrainColor((Terrain)t, fx, fy, px, py);
            // Inside a town zone open ground is the town's packed caliche.
            if ((key >> 8) != 0 && (t == (int)Terrain.Grass || t == (int)Terrain.Dirt)) c = Color.Lerp(c, TownColor(fx, fy, px, py), 0.78f);
            return c;
        }

        static Color32 GroundPixel(MapDef map, float fx, float fy, int px, int py, GroundMarks marks)
        {
            // Map looks round: every pixel blends the four tiles round it, the lookup warped by two octaves of noise
            // and grained by a per-pixel dither, so roads, forest floors, towns and zone edges meet in ragged, feathered
            // lines instead of the tile grid's steps.
            float wx = (Noise.Value(fx * 1.1f, fy * 1.1f, 101) - 0.5f) * 0.8f + (Noise.Value(fx * 3.3f, fy * 3.3f, 303) - 0.5f) * 0.3f;
            float wy = (Noise.Value(fx * 1.1f, fy * 1.1f, 202) - 0.5f) * 0.8f + (Noise.Value(fx * 3.3f, fy * 3.3f, 404) - 0.5f) * 0.3f;
            // A three-by-three bell over the tiles round the pixel, not just the nearest four: a lane's or a shore's
            // staircase along a diagonal smooths out into one line, which the weights' contrast then draws crisp again.
            float gx = fx + wx + (Noise.Hash(px, py, 515) - 0.5f) * 0.14f, gy = fy + wy + (Noise.Hash(px, py, 516) - 0.5f) * 0.14f;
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
                    int key = CornerKey(map, marks, ix + i - 1, iy + j - 1);
                    float w = (i == 0 ? bx0 : i == 1 ? bx1 : bx2) * (j == 0 ? by0 : j == 1 ? by1 : by2);
                    int at = 0;
                    while (at < kinds && keys[at] != key) at++;
                    if (at == kinds) { keys[kinds] = key; ws[kinds] = 0f; kinds++; }
                    ws[at] += w;
                }
            Color c;
            float openW;
            if (kinds == 1)
            {
                c = CornerColor(map, keys[0], fx, fy, px, py);
                openW = OpenKey(keys[0]) ? 1f : 0f;
            }
            else
            {
                float total = 0f;
                for (int i = 0; i < kinds; i++)
                {
                    float w = ws[i] * ws[i];
                    ws[i] = w * w;
                    total += ws[i];
                }
                c = new Color(0f, 0f, 0f, 0f);
                openW = 0f;
                for (int i = 0; i < kinds; i++)
                {
                    float w = ws[i] / total;
                    if (w < 0.004f) continue;
                    c += CornerColor(map, keys[i], fx, fy, px, py) * w;
                    if (OpenKey(keys[i])) openW += w;
                }
            }

            // A town shows by its packed ground alone; its exact border is OverlayView's rope, drawn while building.
            // The lanes: worn roads (their own file), on every graphics level alike.
            c = roads.Paint(c, fx, fy, px, py, openW);
            // A ghost town's streets: the same wheels long ago.
            var street = streets.Paint(c, fx, fy, px, py, 1f);
            if (street != c) c = Color.Lerp(c, street, GhostTown.Worn(map, fx, fy));

            // The arroyo: a darker, cooler wash with wet sand along the trickle and red-rock banks.
            if (marks.Arroyo)
            {
                float along = ArroyoAlong(fx);
                float across = ArroyoAcross(fx, fy);
                float off = Mathf.Abs(across);
                if (along > 0f && off < 5.5f)
                {
                    float bed = (1f - DesertZones.Step(2.0f, 3.6f, off + (Noise.Value(fx * 0.7f, fy * 0.7f, 4502) - 0.5f) * 0.8f)) * along;
                    var bedColor = Color.Lerp(Palette.ArroyoBed, Palette.DirtDark, Noise.Value(fx * 1.3f, fy * 1.3f, 4503) * 0.35f);
                    float fine = Noise.Hash(px, py, 4504);
                    if (fine > 0.95f) bedColor = Palette.Rock * 0.9f;
                    else if (fine < 0.04f) bedColor *= 0.8f;
                    float wet = 1f - DesertZones.Step(0.35f, 1.3f, Mathf.Abs(across - ArroyoMeander(fx - fy)));
                    bedColor = Color.Lerp(bedColor, Palette.ArroyoWet, wet * 0.85f);
                    c = Color.Lerp(c, bedColor, bed * 0.9f);
                    float bank = (1f - DesertZones.Step(0f, 0.9f, Mathf.Abs(off - 3.4f))) * along;
                    float streak = Noise.Value(fx * 2.4f + fy * 0.3f, fy * 2.4f, 4505);
                    if (bank > 0f) c = Color.Lerp(c, Palette.ArroyoBank * (0.85f + streak * 0.3f), bank * 0.55f);
                }
            }

            // Monster camps: trampled dark earth with bones, inside a pale scuffed rim.
            var camps = marks.Camps;
            for (int i = 0; i < camps.Length; i++)
            {
                float dx = fx - camps[i].x, dz = fy - camps[i].y, r = camps[i].z;
                float dist = Mathf.Sqrt(dx * dx + dz * dz) + (Noise.Value(fx * 1.4f, fy * 1.4f, 4600 + i) - 0.5f) * 0.6f;
                if (dist > r + 0.8f) continue;
                float inside = 1f - DesertZones.Step(r - 0.6f, r, dist);
                var cc = Palette.CampGround * (0.9f + Noise.Value(fx * 3f, fy * 3f, 4610) * 0.2f);
                float f = Noise.Hash(px, py, 4611);
                if (f > 0.985f) cc = Palette.Bone;
                c = Color.Lerp(c, cc, inside * 0.85f);
                float rim = 1f - DesertZones.Step(0.05f, 0.35f, Mathf.Abs(dist - r - 0.15f));
                c = Color.Lerp(c, Palette.Bone * 0.85f, rim * 0.35f);
            }

            // Broad sun-bleached and shaded country, three sizes of patch, each a little warmer or cooler: the ground is
            // never one flat tone, and nothing in it follows the tiles.
            float broad = Noise.Value(fx * 0.045f, fy * 0.045f, 708) * 0.5f + Noise.Value(fx * 0.13f, fy * 0.13f, 709) * 0.3f
                + Noise.Value(fx * 0.4f, fy * 0.4f, 710) * 0.2f;
            float warm = (Noise.Value(fx * 0.07f, fy * 0.07f, 711) - 0.5f) * 0.12f;
            float shade = 0.84f + broad * 0.32f;
            c = new Color(c.r * shade * (1f + warm), c.g * shade, c.b * shade * (1f - warm), 1f);
            c.a = 1f;
            return c;
        }

        // Terrain at a tile coordinate; 255 stands for open desert outside the map.
        static Terrain TerrainAt(MapDef map, float x, float y)
        {
            int tx = Mathf.FloorToInt(x), ty = Mathf.FloorToInt(y);
            if (!map.InBounds(tx, ty)) return (Terrain)255;
            return map.At(tx, ty);
        }

        // Ground round two: what lies about on the ground. One loose thing in a cell of its own size: most are small, a
        // few are big, they lie in heaps and leave bare stretches between, and none of it follows the tiles (an even
        // sprinkle of specks reads as polka dots). Returns how much of the pixel it covers; tone is its shade, lighter
        // on the sun's side. stretch makes splinters and planks of it.
        static float Bit(float fx, float fy, float cell, int seed, float chance, float small, float big, float stretch, out float tone)
        {
            tone = 1f;
            float u = (fx * 0.87f + fy * 0.49f) / cell, v = (fy * 0.87f - fx * 0.49f) / cell;
            int cx = Mathf.FloorToInt(u), cy = Mathf.FloorToInt(v);
            float heap = DesertZones.Step(0.42f, 0.78f, Noise.Value(fx * 0.31f, fy * 0.31f, seed + 1) * 0.6f + Noise.Value(fx * 1.1f, fy * 1.1f, seed + 2) * 0.4f);
            if (Noise.Hash(cx, cy, seed) > chance * (0.12f + 1.6f * heap)) return 0f;
            float size = Noise.Hash(cx, cy, seed + 3);
            float r = Mathf.Lerp(small, big, size * size * size) / cell;
            float room = Mathf.Max(0f, 0.5f - r * stretch);
            float dx = u - cx - 0.5f - (Noise.Hash(cx, cy, seed + 4) - 0.5f) * 2f * room;
            float dy = v - cy - 0.5f - (Noise.Hash(cx, cy, seed + 5) - 0.5f) * 2f * room;
            float a = Noise.Hash(cx, cy, seed + 6) * Mathf.PI, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            float lx = (dx * ca + dy * sa) / stretch, ly = dy * ca - dx * sa;
            float m = Mathf.Sqrt(lx * lx + ly * ly * (1f + 0.8f * Noise.Hash(cx, cy, seed + 7)));
            if (m >= r) return 0f;
            tone = 0.8f + 0.35f * Noise.Hash(cx, cy, seed + 8) - 0.3f * Mathf.Clamp(dx / r, -1f, 1f);
            return 1f - DesertZones.Step(r * 0.7f, r, m);
        }

        // Gravel heaps and dry tufts over a piece of open ground, as soft hints of colour: the ground's materials put the
        // single stones and blades there. share thins them all.
        static Color Litter(Color c, float fx, float fy, float share, Color stone, Color clod, Color tuft)
        {
            float k = Bit(fx, fy, 0.95f, 6100, 0.24f * share, 0.14f, 0.34f, 1.7f, out float t);
            if (k > 0f) c = Color.Lerp(c, Color.Lerp(clod, tuft, 0.6f) * t, k * 0.35f);
            k = Bit(fx, fy, 1.4f, 6140, 0.3f * share, 0.2f, 0.6f, 1.4f, out t);
            if (k > 0f) c = Color.Lerp(c, Color.Lerp(stone, clod, 0.3f), k * 0.4f);
            return c;
        }

        // A town's own ground: trodden earth worn pale in the middle of the yards, thin grass left standing in the
        // corners, dark damp patches, gravel, chips and splinters off the sawhorses.
        static Color TownColor(float fx, float fy, int px, int py)
        {
            float a = Noise.Value(fx * 0.17f, fy * 0.17f, 4701) * 0.5f + Noise.Value(fx * 0.52f, fy * 0.52f, 4702) * 0.3f + Noise.Value(fx * 1.7f, fy * 1.7f, 4704) * 0.2f;
            float b = Noise.Value(fx * 0.13f, fy * 0.13f, 4705) * 0.45f + Noise.Value(fx * 0.6f, fy * 0.6f, 4706) * 0.33f + Noise.Value(fx * 2.3f, fy * 2.3f, 4707) * 0.22f;
            var town = look.Town.a > 0f ? look.Town : Color.Lerp(Palette.TownGround, look.Earth, 0.6f);
            var c = Color.Lerp(town * 0.8f, town, DesertZones.Step(0.3f, 0.62f, a));
            c = Color.Lerp(c, Color.Lerp(look.Trail, town, 0.4f), DesertZones.Step(0.54f, 0.68f, a) * 0.7f);
            c = Color.Lerp(c, Color.Lerp(look.EarthDark, town, 0.35f), DesertZones.Step(0.6f, 0.5f, b + 0.16f) * 0.5f);
            float grass = DesertZones.Step(0.58f, 0.66f, b);
            if (grass > 0f) c = Color.Lerp(c, Color.Lerp(look.Grass, look.GrassDark, Noise.Value(fx * 3.4f, fy * 3.4f, 4708)), grass * look.TownGrass);
            // Puddles drying out, oil, ash: a few dark stains with an edge like spilt water.
            float k = Bit(fx + (Noise.Value(fx * 1.9f, fy * 1.9f, 4711) - 0.5f) * 0.9f, fy + (Noise.Value(fx * 1.9f, fy * 1.9f, 4712) - 0.5f) * 0.9f,
                4.3f, 6160, 0.26f, 0.45f, 1.4f, 1.35f, out float t);
            if (k > 0f) c = Color.Lerp(c, new Color(c.r * 0.6f, c.g * 0.6f, c.b * 0.66f, 1f), k * 0.3f);
            c = Litter(c, fx, fy, 0.75f, look.VergeStone, look.EarthDark * 0.8f, look.GrassDark);
            k = Bit(fx, fy, 1.15f, 6180, 0.2f, 0.03f, 0.065f, 6.5f, out t); // splinters and dropped slats
            if (k > 0f) c = Color.Lerp(c, Palette.Plank * (0.75f + 0.4f * t), k * 0.7f);
            return Washed(c * (0.97f + Noise.Hash(px, py, 4703) * 0.06f), look.WashDirt * 0.6f);
        }

        static Color DesertColor(float fx, float fy, int px, int py)
        {
            float m = Noise.Value(fx * 0.3f, fy * 0.3f, 909);
            var c = Color.Lerp(look.Earth, look.EarthDark, m * 0.45f);
            c = Litter(c, fx, fy, 0.5f, look.VergeStone * 0.85f, look.EarthDark * 0.85f, look.EarthDark) * (0.97f + Noise.Hash(px, py, 910) * 0.06f);
            return Washed(c * (0.94f + Noise.Value(fx * 3f, fy * 3f, 911) * 0.1f), look.WashBorder);
        }

        static Color TerrainColor(Terrain t, float fx, float fy, int px, int py)
        {
            float large = Noise.Value(fx * 0.35f, fy * 0.35f, 11);
            float mid = Noise.Value(fx * 2.2f, fy * 2.2f, 12);
            float fine = Noise.Hash(px, py, 13);
            switch (t)
            {
                case Terrain.Dirt:
                {
                    var c = Color.Lerp(look.EarthDark, look.Earth, 0.35f + large * 0.4f + mid * 0.25f);
                    c = Litter(c, fx, fy, 0.7f, look.VergeStone, look.EarthDark * 0.85f, look.GrassDark) * (0.97f + fine * 0.06f);
                    return Washed(c, look.WashDirt);
                }
                case Terrain.Salt:
                {
                    // A salt pan: pale and mottled, dried into plates. A dark seam between them, its lips pushed up and
                    // paler; here and there blown salt has covered them.
                    var c = look.Salt * (0.93f + large * 0.06f + mid * 0.05f);
                    float seam = PlateEdge(fx + mid * 0.35f, fy + large * 0.35f), open = DesertZones.Step(0.3f, 0.6f, Noise.Value(fx * 0.17f, fy * 0.17f, 43));
                    c *= 1f + 0.06f * open * (1f - DesertZones.Step(0.08f, 0.24f, seam));
                    c = Color.Lerp(c, look.SaltCrack, 0.8f * open * (1f - DesertZones.Step(0.015f, 0.06f, seam)));
                    if (fine > 0.985f) c = look.SaltCrack;
                    return c;
                }
                case Terrain.Ruins:
                {
                    // Yards and floors nobody has swept for years: dark trodden earth, the country coming back over it.
                    var c = Color.Lerp(look.EarthDark, look.Earth, large * 0.4f + mid * 0.3f);
                    c = Color.Lerp(c, look.Biome == MapBiome.Salt ? look.Salt : look.Grass, DesertZones.Step(0.45f, 0.7f, Noise.Value(fx * 1.3f, fy * 1.3f, 23)) * 0.6f);
                    return Litter(c, fx, fy, 0.9f, look.VergeStone, look.EarthDark * 0.8f, look.GrassDark) * (0.97f + fine * 0.06f);
                }
                case Terrain.Dune:
                {
                    if (!look.DriftInGround) goto default;
                    // Drifted sand, snow or ash: soft bands across the wind, a little grain.
                    float band = Mathf.Sin((fx * 0.8f + fy * 0.55f) * 2.2f + (mid - 0.5f) * 2.4f) * 0.5f + 0.5f;
                    var c = Color.Lerp(look.DriftDark, look.Drift, 0.25f + band * 0.5f + large * 0.25f);
                    if (fine > 0.97f) c *= 0.93f;
                    if (look.Biome == MapBiome.Ash) c = Cinders(c, fx, fy, 0.5f);
                    return c;
                }
                case Terrain.Fertile:
                {
                    // Furrows run north-south, three to a tile, with a soft ridge between them.
                    float f = Mathf.Abs(Mathf.Sin(fx * Mathf.PI * 3f + (mid - 0.5f) * 0.6f));
                    var c = Color.Lerp(Palette.FertileFurrow, Palette.FertileSoil, DesertZones.Step(0.15f, 0.85f, f));
                    c *= 0.92f + mid * 0.14f;
                    if (fine > 0.985f) c = Palette.Crop * 0.8f;
                    return c;
                }
                case Terrain.GoldVein:
                {
                    var c = Color.Lerp(Palette.VeinRockDark, Palette.VeinRock, 0.35f + mid * 0.65f);
                    float vein = Mathf.Abs(Noise.Value(fx * 1.6f, fy * 1.6f, 14) - 0.5f);
                    if (vein < 0.045f) c = Color.Lerp(Palette.GoldFleck * 0.8f, c, vein / 0.045f);
                    // Dust and grains of gold washed into heaps, not an even sprinkle of single pixels.
                    float grain = Bit(fx, fy, 0.45f, 6200, 0.5f, 0.05f, 0.13f, 1.4f, out float lit);
                    if (grain > 0f) c = Color.Lerp(c, Palette.GoldFleck * lit, grain * 0.8f);
                    return c;
                }
                case Terrain.Forest:
                {
                    // Shaded litter under the trees, in the layout's own tones (needles, snow, ash, leaf mould).
                    var c = Color.Lerp(look.ForestFloor * 0.8f, look.ForestFloor, large * 0.5f + mid * 0.5f);
                    if (fine > 0.93f) c = look.ForestLitter;
                    else if (fine < 0.08f) c = look.ForestFleck * 0.9f;
                    else if (fine < 0.11f) c = Color.Lerp(c, look.ForestLitter, 0.5f);
                    c.a = 1f;
                    return c;
                }
                default:
                {
                    var c = Color.Lerp(look.GrassDark, look.Grass, 0.35f + large * 0.4f + mid * 0.25f);
                    // Growth lies in ragged islands with the bare earth showing between them, never as one lawn.
                    float bare = Noise.Value(fx * 0.23f, fy * 0.23f, 16) * 0.5f + Noise.Value(fx * 0.9f, fy * 0.9f, 18) * 0.3f + Noise.Value(fx * 3.1f, fy * 3.1f, 19) * 0.2f;
                    c = Color.Lerp(c, Color.Lerp(look.GrassPatch, look.Earth, large), DesertZones.Step(0.5f, 0.6f, bare) * 0.75f);
                    if (look.DetailShare > 0f)
                    {
                        // Combed by the wind: long streaks of the layout's second tone (blown snow, bent grass, cinders).
                        float along = fx * 0.84f + fy * 0.54f, across = fy * 0.84f - fx * 0.54f;
                        float streak = Noise.Value(along * 0.3f, across * 2.3f, 21) * 0.7f + Noise.Value(along * 0.9f, across * 5.5f, 22) * 0.3f;
                        c = Color.Lerp(c, look.Detail, DesertZones.Step(0.5f, 0.78f, streak) * look.DetailShare);
                    }
                    // Blades and seed heads in tufts, not an even sprinkle.
                    float tuft = Bit(fx, fy, 0.42f, 6190, 0.55f, 0.06f, 0.17f, 1.8f, out float lit);
                    if (tuft > 0f) c = Color.Lerp(c, lit > 0.97f ? look.GrassFleck : look.GrassDark * 0.82f, tuft * 0.55f);
                    c = Litter(c, fx, fy, 0.45f, look.VergeStone * 0.9f, look.GrassDark * 0.85f, look.GrassDark) * (0.96f + fine * 0.08f);
                    if (look.Biome == MapBiome.Ash) c = Cinders(c, fx, fy, 0.66f);
                    return c;
                }
            }
        }

        // Ash country: here and there the ground is split by thin seams that still glow, black-lipped.
        static Color Cinders(Color c, float fx, float fy, float rare)
        {
            float field = Noise.Value(fx * 0.11f, fy * 0.11f, 24);
            if (field < rare) return c;
            float seam = Mathf.Abs(Noise.Value(fx * 0.6f, fy * 0.6f, 23) - 0.5f);
            float reach = Mathf.Clamp01((field - rare) * 6f);
            if (seam < 0.05f) c = Color.Lerp(new Color(0.13f, 0.11f, 0.1f, 1f), c, Mathf.Lerp(1f, seam / 0.05f, reach));
            if (seam < 0.013f) c = Color.Lerp(Color.Lerp(new Color(1f, 0.78f, 0.25f, 1f), new Color(0.95f, 0.36f, 0.08f, 1f), seam / 0.013f), c, 1f - reach);
            return c;
        }

        /// <summary>Tiling desert ground for the hills around the map; matches the ground texture's outer border.</summary>
        public static Texture2D Desert(int size)
        {
            var px = new Color32[size * size];
            const int period = 8;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float fx = x * period / (float)size, fy = y * period / (float)size;
                    float m = Noise.Value(fx, fy, 909, period);
                    var c = Color.Lerp(Palette.Desert, Palette.DirtDust, m * 0.7f);
                    c *= 0.94f + Noise.Value(fx * 4f, fy * 4f, 911, period * 4) * 0.1f;
                    float fine = Noise.Hash(x, y, 910);
                    if (fine > 0.97f) c = Palette.RockDark;
                    c.a = 1f;
                    px[y * size + x] = c;
                }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
            {
                name = "DesertTile",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
            };
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        /// <summary>A white disc whose alpha falls off softly to the rim: smoke puffs, flashes, contact shadows.</summary>
        public static Texture2D SoftDisc(int size)
        {
            var px = new Color32[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - r) / r, dy = (y + 0.5f - r) / r;
                    float a = 1f - DesertZones.Step(0.25f, 1f, Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
            {
                name = "SoftDisc",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        /// <summary>
        /// Tiling dark stained planks for the HUD's wooden panels: horizontal boards with stretched grain, darker seams
        /// and the odd knot. Tiles in both directions.
        /// </summary>
        public static Texture2D WoodPanel(int width, int height)
        {
            var px = new Color32[width * height];
            const int boards = 4;
            int board = height / boards;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int row = y / board, inBoard = y % board;
                    float fx = x / (float)width, fy = y / (float)height;
                    // Grain runs along the board: low frequency across, high along y.
                    float grain = Noise.Value(fx * 6f + row * 3.1f, fy * 48f, 3301 + row, 0);
                    float streak = Noise.Value(fx * 2f, fy * 96f, 3311 + row, 0);
                    var c = Color.Lerp(Palette.TimberDark, Palette.Timber, 0.18f + grain * 0.32f + row * 0.04f);
                    c *= 0.82f + streak * 0.22f;
                    // A dark seam between boards and a faint highlight on each board's upper lip.
                    if (inBoard == 0) c *= 0.45f;
                    else if (inBoard == 1) c *= 0.7f;
                    else if (inBoard == board - 1) c *= 1.12f;
                    float knot = Noise.Value(fx * 5f, fy * 9f, 3321, 0);
                    if (knot > 0.86f) c *= 0.78f;
                    c *= 0.62f;
                    c.a = 1f;
                    px[y * width + x] = c;
                }
            return Make(px, width, height, "HudWood", TextureWrapMode.Repeat);
        }

        /// <summary>Weathered parchment for the HUD's cards: mottled, with a darker, foxed edge.</summary>
        public static Texture2D Paper(int size)
        {
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float fx = x / (float)size, fy = y / (float)size;
                    float m = Noise.Value(fx * 6f, fy * 6f, 3401, 0) * 0.6f + Noise.Value(fx * 24f, fy * 24f, 3402, 0) * 0.4f;
                    var c = Color.Lerp(Palette.Canvas, Palette.Plank, m * 0.45f);
                    float ex = Mathf.Min(fx, 1f - fx), ey = Mathf.Min(fy, 1f - fy);
                    float edge = 1f - DesertZones.Step(0f, 0.12f, Mathf.Min(ex, ey));
                    c = Color.Lerp(c, Palette.Timber, edge * 0.45f);
                    c.a = 1f;
                    px[y * size + x] = c;
                }
            return Make(px, size, size, "HudPaper", TextureWrapMode.Clamp);
        }

        static Texture2D Make(Color32[] px, int w, int h, string name, TextureWrapMode wrap)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true, false)
            {
                name = name,
                wrapMode = wrap,
                filterMode = FilterMode.Bilinear,
            };
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        static int Mod(int a, int m) { int r = a % m; return r < 0 ? r + m : r; }
    }

    /// <summary>Deterministic hash and value noise, safe to call from worker threads. Visual use only.</summary>
    public static class Noise
    {
        public static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        /// <summary>Smooth value noise in 0..1. With a period, it tiles every period units.</summary>
        public static float Value(float x, float y, int seed, int period = 0)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float tx = x - x0, ty = y - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            int x1 = x0 + 1, y1 = y0 + 1;
            if (period > 0) { x0 = Wrap(x0, period); x1 = Wrap(x1, period); y0 = Wrap(y0, period); y1 = Wrap(y1, period); }
            float a = Hash(x0, y0, seed), b = Hash(x1, y0, seed), c = Hash(x0, y1, seed), d = Hash(x1, y1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        static int Wrap(int v, int p) { int r = v % p; return r < 0 ? r + p : r; }
    }
}
