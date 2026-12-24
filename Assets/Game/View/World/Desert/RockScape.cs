using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Rock round: the standing rock of a map (view only; nothing here blocks, and the tiles the rules block stay the
    /// same). Three jobs. The mesas' sides: a worn, bedded face over the plain cliff of <see cref="MapRelief"/>, rounded
    /// buttresses grown out of it with creases between them, fallen blocks and rubble at the foot, plants on the rim.
    /// The wilds: rocks in groups (a big body, two or three grown against it, stones spilling off one side), low inside
    /// the map so no figure is lost behind them, and only where <see cref="DesertZones.Free"/> leaves room. The country
    /// beyond the edge: tall bodies to the north, low ones to the south. Everything goes into chunked meshes drawn with
    /// one material (<see cref="RockLook"/>).
    /// </summary>
    public sealed class RockScape
    {
        const int Chunk = 32;

        /// <summary>The chunks' meshes in plain numbers; the caller makes, draws and destroys them.</summary>
        public readonly Dictionary<int, RockMesh> Chunks = new Dictionary<int, RockMesh>();
        /// <summary>What was placed: groups in the wilds, buttresses on the mesas (tests).</summary>
        public int Groups, Buttresses;
        /// <summary>Where each group inside the map stands and how wide and high it is (map x, z, radius, height): for the
        /// keep-clear test.</summary>
        public readonly List<Vector4> Inside = new List<Vector4>();

        /// <summary>No rock on open ground inside the map stands higher than this (a soldier is about 1).</summary>
        public const float LowRock = 0.72f;

        readonly DesertZones z;
        readonly MapLook look;
        readonly int seed;
        readonly bool low;
        readonly Func<Vector2, MeshKit> plants;
        readonly float density;

        /// <summary>plants: the kit a plant at a point is written to (null: none).</summary>
        public RockScape(DesertZones zones, int seed, bool low, float density, Func<Vector2, MeshKit> plants)
        {
            z = zones; look = zones.Look; this.seed = seed; this.low = low; this.plants = plants; this.density = density;
        }

        public int Triangles { get { int n = 0; foreach (var c in Chunks.Values) n += c.Tris.Count / 3; return n; } }

        RockMesh At(Vector2 p)
        {
            int cx = Mathf.FloorToInt((p.x - z.MinX) / Chunk), cz = Mathf.FloorToInt((p.y - z.MinX) / Chunk), key = (cz + 8) * 64 + cx + 8;
            if (!Chunks.TryGetValue(key, out var m)) { m = new RockMesh { Far = low ? null : new RockMesh() }; Chunks[key] = m; }
            return m;
        }

        static Vector3 On(Vector2 p, float sink = 0f) { return new Vector3(p.x, WorldGround.Height(p.x, p.y) - sink, p.y); }
        static Vector2 Dir(float a) { return new Vector2(Mathf.Cos(a), Mathf.Sin(a)); }
        float H(int a, int b, int salt) { return Noise.Hash(a, b, seed + salt); }

        /// <summary>
        /// Where loose stones lie: in drifts, with bare ground between. The scattered props of the map view and the desert
        /// dressing ask this, so no pebble lies alone in the open.
        /// </summary>
        public static bool Stony(float x, float z)
        {
            return Noise.Value(x * 0.11f + 4.3f, z * 0.11f + 8.9f, 8841) * 0.65f + Noise.Value(x * 0.31f, z * 0.31f, 8842) * 0.35f > 0.6f;
        }

        public void Build()
        {
            Mesas();
            Wilds();
            Cliffs();
            for (int i = 0; i < RockLook.FarStands.Count; i++) { var b = RockLook.FarStands[i]; Stand(new Vector2(b.x, b.y), b.z * 0.62f, b.w, 9000 + i * 17); }
            for (int i = 0; i < Asked.Count; i++) Loose(Asked[i]);
            for (int i = 0; i < RockLook.OnMap.Count; i++) Loose(RockLook.OnMap[i]);
        }

        /// <summary>Rocks the desert's dressing asks for (its kits note them here).</summary>
        public readonly List<LooseRock> Asked = new List<LooseRock>();

        // A rock the map or the dressing asked for, in this map's stone.
        void Loose(LooseRock r)
        {
            var p = new Vector2(r.At.x, r.At.z);
            var m = At(p);
            float f = Noise.Hash(r.Seed, 1, 8931);
            switch (r.Kind)
            {
                case RockKind.Stone:
                    m.Stone(r.At, r.Scale * (0.17f + 0.13f * f), r.Seed, f > 0.6f);
                    break;
                case RockKind.Boulder:
                    if (r.Scale < 0.9f) m.Stone(r.At, r.Scale * (0.3f + 0.12f * f), r.Seed, f > 0.7f, 9);
                    else m.Body(r.At, f * 6.28f, Shape(r.Scale * (0.36f + 0.14f * f), r.Scale * (0.3f + 0.14f * f), r.Seed), r.Seed);
                    Crumbs(m, r, 0.45f, 3);
                    break;
                case RockKind.Big:
                    m.Body(r.At, f * 6.28f, Shape(r.Scale * (0.5f + 0.2f * f), r.Scale * (0.42f + 0.14f * f), r.Seed), r.Seed);
                    Crumbs(m, r, 0.75f, 4);
                    break;
                case RockKind.Pile:
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 2.3f + f * 6f, d = i == 0 ? 0f : 0.28f;
                        m.Stone(r.At + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d) * r.Scale, r.Scale * (i == 0 ? 0.34f : 0.16f + 0.1f * Noise.Hash(r.Seed, i, 8932)), r.Seed + i, i == 2, 8);
                    }
                    Crumbs(m, r, 0.5f, 3);
                    break;
                case RockKind.Hoodoo:
                    // A thin column under a hard cap.
                    float h = r.Scale * (1.25f + 0.4f * f), w = r.Scale * 0.3f;
                    var stem = Shape(w, h, r.Seed);
                    stem.Square = 7f; stem.Block = 0.2f; stem.Sides = low ? 9 : 16; stem.Layers = low ? 2 : 5; stem.Ledge = 0.12f; stem.Lean = Vector2.zero;
                    m.Body(r.At, f * 6.28f, stem, r.Seed);
                    var cap = Shape(w * 1.45f, r.Scale * 0.34f, r.Seed + 1);
                    cap.Sides = low ? 9 : 14; cap.Layers = 1; cap.Lean = Vector2.zero;
                    m.Body(r.At + Vector3.up * (h * 0.93f), f * 9f, cap, r.Seed + 1);
                    Crumbs(m, r, 0.4f, 3);
                    break;
            }
        }

        void Crumbs(RockMesh m, LooseRock r, float reach, int n)
        {
            if (low || z.Outside(new Vector2(r.At.x, r.At.z)) > FarOut) return;
            float side = Noise.Hash(r.Seed, 2, 8933) * 6.28f;
            for (int i = 0; i < n; i++)
            {
                float a = side + (Noise.Hash(r.Seed, i, 8934) - 0.5f) * 2.6f, u = Noise.Hash(r.Seed, i, 8935);
                m.Stone(r.At + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (r.Scale * (reach + u * u * 0.7f)), r.Scale * (0.04f + 0.08f * Noise.Hash(r.Seed, i, 8936)), r.Seed + 20 + i, i % 3 == 0, 5);
            }
        }

        // ---------------------------------------------------------------- One group

        /// <summary>
        /// A group: one big body, two to four smaller ones grown against it, and stones spilling off one side. radius and
        /// height are the big body's. All of it lies within about twice the radius.
        /// </summary>
        void Group(Vector2 p, float radius, float height, int id, Func<Vector2, bool> free)
        {
            var m = At(p);
            bool far = z.Outside(p) > FarOut;
            m.Body(On(p), Noise.Hash(id, 1, 8851) * 6.28f, Shape(radius, height, id, far), id);
            int more = 2 + (int)(Noise.Hash(id, 2, 8851) * 2.6f);
            float side = Noise.Hash(id, 3, 8851) * 6.28f;
            for (int i = 0; i < more; i++)
            {
                // The smaller ones crowd one side and lean on the big one.
                float a = side + (i - (more - 1) * 0.5f) * (1.1f + 0.5f * Noise.Hash(id, 10 + i, 8851));
                float r = radius * (0.42f + 0.34f * Noise.Hash(id, 20 + i, 8851));
                var q = p + Dir(a) * (radius * 0.72f + r * 0.6f);
                if (!free(q)) continue;
                m.Body(On(q), a, Shape(r, height * (0.36f + 0.4f * Noise.Hash(id, 30 + i, 8851)), id + 7 + i, far), id + 7 + i);
            }
            // Rubble: thick at the foot, thinning outwards, on the side the small ones stand.
            int stones = (int)((low || far ? 5 : 13) * Mathf.Clamp(radius, 0.6f, 1.8f));
            for (int i = 0; i < stones; i++)
            {
                float u = Noise.Hash(id, 40 + i, 8852);
                // In two or three spills, not a ring.
                int spill = (int)(Noise.Hash(id, 40 + i, 8850) * 2.9f);
                float a = side + 0.4f + spill * 1.5f + (Noise.Hash(id, 40 + i, 8853) - 0.5f) * 0.9f;
                var q = p + Dir(a) * (radius * (1.02f + u * u * 1.25f) + 0.1f);
                if (!free(q)) continue;
                float big = Noise.Hash(id, 40 + i, 8854);
                float r = Mathf.Min(0.36f, radius * 0.34f) * (0.2f + 0.85f * big * big) * (1f - 0.45f * u);
                m.Stone(On(q), Mathf.Max(0.05f, r), id * 3 + i, Noise.Hash(id, 40 + i, 8855) > 0.7f, r > 0.16f ? 7 : 5);
            }
            Plants(p, radius, side, id, free);
            Groups++;
        }

        // Rock this many tiles beyond the map's edge is only ever seen small, at the top or the sides of the picture.
        const float FarOut = 8f;

        RockShape Shape(float radius, float height, int id, bool far = false)
        {
            float f = Noise.Hash(id, 5, 8856), g = Noise.Hash(id, 6, 8856);
            bool ash = look.Biome == MapBiome.Ash;
            bool big = height > 1.5f || radius > 1.2f, tiny = radius < 0.4f, plain = low || far;
            // The sides are what a map's rock costs: 16 and 13 keep the heaviest seeds under the budget (RockScapeTest), and from the play camera look like 22 and 17.
            return new RockShape
            {
                Radius = radius, Depth = 0.72f + 0.26f * f, Height = height,
                Sides = plain ? (big ? 14 : 10) : tiny ? 10 : big ? 16 : 13,
                Layers = plain ? (big ? 3 : 1) : Mathf.Clamp(Mathf.RoundToInt(height / 0.75f), 1, 4),
                Crease = (ash ? 0.28f : 0.21f) + 0.09f * g, Ledge = ash ? 0.06f : 0.045f + 0.05f * f, Square = 2.7f + 2.2f * g,
                Lean = Dir(g * 20f) * height * 0.05f,
                Block = look.Biome == MapBiome.Snow || ash ? 0.8f : 0.45f + 0.4f * f,
            };
        }

        // What grows in the cracks and at the foot of rock in this country.
        void Plants(Vector2 p, float radius, float side, int id, Func<Vector2, bool> free)
        {
            if (plants == null) return;
            int n = low ? 1 : 2 + (int)(Noise.Hash(id, 4, 8857) * 2.5f);
            for (int i = 0; i < n; i++)
            {
                var q = p + Dir(side + 2.2f + i * 1.3f + Noise.Hash(id, i, 8858)) * (radius * (1.0f + 0.15f * Noise.Hash(id, i, 8859)) + 0.12f);
                if (free(q)) Plant(q, On(q), 0.8f + 0.5f * Noise.Hash(id, i, 8860), id + i * 5);
            }
        }

        void Plant(Vector2 p, Vector3 at, float s, int id)
        {
            if (plants == null) return;
            var k = plants(p);
            float yaw = Noise.Hash(id, 1, 8861) * 360f, pick = Noise.Hash(id, 2, 8861);
            switch (look.Biome)
            {
                case MapBiome.Snow:
                    if (pick < 0.6f) PlaceholderModels.SnowPine(k, at, yaw, s * 0.55f, id); else PlaceholderModels.TuftOf(k, at, yaw, s, id, Swatch.Weathered, Swatch.Snow);
                    break;
                case MapBiome.Ash:
                    if (pick < 0.3f) PlaceholderModels.CharredTrunk(k, at, yaw, s * 0.6f, id); else PlaceholderModels.TuftOf(k, at, yaw, s, id, Swatch.Weathered, Swatch.RockDark);
                    break;
                case MapBiome.Prairie: case MapBiome.River: case MapBiome.Mission: case MapBiome.Shore:
                    if (pick < 0.5f) PlaceholderModels.Sagebrush(k, at, yaw, s, id); else PlaceholderModels.TuftOf(k, at, yaw, s * 1.3f, id, Swatch.Juniper, Swatch.Tuft);
                    break;
                default:
                    if (pick < 0.34f) PlaceholderModels.Sagebrush(k, at, yaw, s, id);
                    else if (pick < 0.6f) PlaceholderModels.Agave(k, at, yaw, s * 0.9f, id);
                    else if (pick < 0.78f) PlaceholderModels.PricklyPear(k, at, yaw, s * 0.9f, id);
                    else PlaceholderModels.TuftOf(k, at, yaw, s * 1.3f, id, Swatch.Juniper, Swatch.Tuft);
                    break;
            }
        }

        // ---------------------------------------------------------------- The wilds

        void Wilds()
        {
            // One chance a cell; where it lands and how big depends on the country there.
            const int cell = 7;
            int x0 = -z.Border, x1 = z.Map.Width + z.Border;
            float country = look.Biome == MapBiome.Canyon || look.Biome == MapBiome.Mesa ? 1.35f : look.Biome == MapBiome.Prairie || look.Biome == MapBiome.Salt ? 0.4f
                : look.Biome == MapBiome.River ? 0.5f : 1f;
            for (int cy = x0; cy < x1; cy += cell)
                for (int cx = x0; cx < x1; cx += cell)
                {
                    var p = new Vector2(cx + 1f + H(cx, cy, 8871) * (cell - 2f), cy + 1f + H(cx, cy, 8872) * (cell - 2f));
                    var t = z.TerrainAt(p, out bool inside);
                    var mix = z.Mix(p, t, inside);
                    float want = (0.12f + mix.z * 1.1f + mix.w * 0.16f - mix.x * 0.1f - mix.y * 0.1f) * country * density;
                    if (H(cx, cy, 8873) > want) continue;
                    int id = cx * 733 + cy * 9176 + seed * 37;
                    float size = H(cx, cy, 8874);
                    if (inside)
                    {
                        float r = 0.45f + 0.42f * size;
                        if (!z.Free(p, 1.1f) || z.RoadDistance(p) < 4.6f || !z.OpenAround(p, 1) || MapLandmarks.Covers(z.Map, p.x, p.y)) continue;
                        float h = 0.42f + 0.26f * size;
                        Group(p, r, h, id, q => z.Free(q, 0.15f));
                        Inside.Add(new Vector4(p.x, p.y, r * 2.4f, h));
                        continue;
                    }
                    // Beyond the edge: tall ones only to the north, where nothing is played behind them.
                    float beyond = z.Outside(p);
                    if (beyond < 2f || !z.Free(p, 1.5f)) continue;
                    bool north = p.y > z.Map.Height, south = p.y < 0f;
                    float big = 0.7f + 1.1f * size * size + (beyond > 8f ? 0.6f * size : 0f);
                    float tall = big * (south ? 0.8f : north ? 1.5f + size : 1.1f);
                    if (!north) tall = Mathf.Min(tall, beyond * 0.5f);
                    Group(p, big, tall, id, q => z.Outside(q) > 0.6f && z.Free(q, 0.2f));
                }
        }

        // ---------------------------------------------------------------- Cliffs round the map

        /// <summary>Bodies standing in the cliffs outside the map's edge (tests).</summary>
        public int CliffBodies;

        // Runs of layered cliff just outside the map's edge, broken by gaps, sure to stand beside each town: a front row of
        // blocks, a higher one behind it, rubble and shrubs at the foot. All of it is off the map; to the south it stays
        // so low that it hides only ground beyond the edge.
        void Cliffs()
        {
            float country = look.Biome == MapBiome.Prairie || look.Biome == MapBiome.Salt || look.Biome == MapBiome.Shore || look.Biome == MapBiome.River ? 0.66f : 0.5f;
            float w = z.Map.Width, h = z.Map.Height;
            for (int side = 0; side < 4; side++)
            {
                float length = side % 2 == 0 ? w : h;
                for (float s = -8f; s < length + 8f;)
                {
                    int id = side * 100003 + Mathf.RoundToInt(s * 7f) * 31 + seed * 13;
                    float r = 1.15f + 0.95f * Noise.Hash(id, 1, 8901), step = r * (low ? 1.45f : 1.15f);
                    float run = Noise.Value(s * 0.055f + side * 17.3f, 3.1f, seed + 8902);
                    var edge = Edge(side, s, 0f, w, h);
                    float town = float.MaxValue;
                    for (int i = 0; i < z.Map.TownHalls.Length; i++)
                        town = Mathf.Min(town, (new Vector2(z.Map.TownHalls[i].X + 1.5f, z.Map.TownHalls[i].Y + 1.5f) - edge).magnitude);
                    run += 0.28f * Mathf.Clamp01((30f - town) / 14f);
                    float strong = Mathf.Clamp01((run - country) * 7f);
                    if (strong > 0.05f)
                    {
                        float back = 3.1f + r * 0.6f + 2.6f * Noise.Value(s * 0.17f + side * 9.1f, 7.7f, seed + 8903);
                        float tall = (1.5f + 2.1f * Noise.Value(s * 0.21f + side * 5.3f, 1.3f, seed + 8904)) * (0.45f + 0.55f * strong) * (side == 0 ? 1.35f : 1f);
                        Cliff(Edge(side, s, back, w, h), side, r, tall, id, true);
                        // A broken lower step before it here and there.
                        if (Noise.Hash(id, 9, 8901) < 0.45f) Cliff(Edge(side, s + r * 0.4f, back - r * 0.75f, w, h), side, r * 0.62f, tall * (0.3f + 0.25f * Noise.Hash(id, 10, 8901)), id + 2, true);
                        if (strong > 0.4f) Cliff(Edge(side, s + r * 0.5f, back + r * 1.15f, w, h), side, r * 1.1f, tall * (1.3f + 0.35f * Noise.Hash(id, 2, 8901)), id + 1, false);
                    }
                    s += step;
                }
            }
        }

        // A point beside the map: side 0 north, 1 east, 2 south, 3 west; s along it, out so many tiles beyond the edge.
        static Vector2 Edge(int side, float s, float away, float w, float h)
        {
            return side == 0 ? new Vector2(s, h + away) : side == 1 ? new Vector2(w + away, s) : side == 2 ? new Vector2(s, -away) : new Vector2(-away, s);
        }

        void Cliff(Vector2 p, int side, float r, float tall, int id, bool front)
        {
            float beyond = z.Outside(p);
            // Its foot stays off the map, the roads' ends stay open, and it never reaches over the edge as the camera sees it.
            if (beyond < r * 1.15f + 0.4f || z.RoadDistance(p) < r + 2.4f) return;
            if (side == 2) tall = Mathf.Min(tall, (beyond - r * 0.5f) * 0.9f);
            var m = At(p);
            var shape = Shape(r, tall, id, !front); // of the back row little more than the top shows
            shape.Square = 5f + 3f * Noise.Hash(id, 3, 8905);
            shape.Crease *= 1.15f;
            shape.Depth = 0.85f + 0.15f * Noise.Hash(id, 4, 8905);
            shape.Block = Mathf.Max(shape.Block, 0.75f);
            // Its blocks line up with the cliff, a little askew.
            m.Body(On(p, 0.1f), (Noise.Hash(id, 5, 8905) - 0.5f) * 0.7f + (side % 2) * Mathf.PI * 0.5f, shape, id);
            CliffBodies++;
            if (!front) { if (Noise.Hash(id, 6, 8905) < 0.3f && !low) Plant(p, On(p, -(tall * 0.93f)), 1.1f, id); return; }
            var toMap = side == 0 ? new Vector2(0f, -1f) : side == 1 ? new Vector2(-1f, 0f) : side == 2 ? new Vector2(0f, 1f) : new Vector2(1f, 0f);
            var along = new Vector2(-toMap.y, toMap.x);
            int stones = side == 2 ? 0 : low ? 3 : 7 + (int)(7f * Noise.Hash(id, 7, 8905)); // south of the map they would lie behind it
            for (int i = 0; i < stones; i++)
            {
                float u = Noise.Hash(id, 20 + i, 8906), big = Noise.Hash(id, 20 + i, 8907);
                var q = p + toMap * (r * 0.95f + u * u * 1.9f) + along * ((Noise.Hash(id, 20 + i, 8908) - 0.5f) * 2.4f * r);
                if (z.Outside(q) < 0.4f) continue;
                float size = (0.1f + 0.42f * big * big) * (1f - 0.5f * u);
                At(q).Stone(On(q), size, id + i * 3, Noise.Hash(id, 20 + i, 8909) > 0.5f, size > 0.16f ? 7 : 5);
            }
            int shrubs = low ? 0 : (int)(Noise.Hash(id, 8, 8905) * 2.6f);
            for (int i = 0; i < shrubs; i++)
            {
                var q = p + toMap * (r * 1.1f + 0.7f * Noise.Hash(id, i, 8910)) + along * ((Noise.Hash(id, i, 8911) - 0.5f) * 2f * r);
                if (z.Outside(q) > 0.3f) Plant(q, On(q), 0.9f + 0.6f * Noise.Hash(id, i, 8912), id + i);
            }
        }

        /// <summary>A far outcrop just outside the map: a stand of columns grown together, talus round it (where the desert
        /// had a round table). tall: the highest of them.</summary>
        public void Stand(Vector2 p, float radius, float tall, int id)
        {
            var m = At(p);
            int n = 4 + (int)(Noise.Hash(id, 1, 8881) * 3f);
            for (int i = 0; i < n; i++)
            {
                float a = i * 2.4f + Noise.Hash(id, 2, 8881) * 6f, d = i == 0 ? 0f : radius * (0.75f + 0.25f * i / n);
                float r = radius * (i == 0 ? 0.95f : 0.5f + 0.3f * Noise.Hash(id, 10 + i, 8881));
                float h = tall * (i == 0 ? 1f : 0.3f + 0.55f * Noise.Hash(id, 20 + i, 8881));
                var s = Shape(r, h, id + i, true);
                s.Square = 3.2f + 1.5f * Noise.Hash(id, 30 + i, 8881);
                s.Block = Mathf.Max(s.Block, 0.7f);
                m.Body(On(p + Dir(a) * d, 0.2f), a, s, id + i);
            }
            int stones = low ? 8 : 16;
            for (int i = 0; i < stones; i++)
            {
                float u = Noise.Hash(id, 50 + i, 8882), a = Noise.Hash(id, 50 + i, 8883) * 6.28f;
                var q = p + Dir(a) * radius * (1.45f + u * 1.1f);
                if (z.Outside(q) < 0.5f) continue;
                m.Stone(On(q), (0.5f - 0.32f * u) * (0.4f + 0.8f * Noise.Hash(id, 50 + i, 8884)), id * 5 + i, Noise.Hash(id, 50 + i, 8885) > 0.6f);
            }
            Groups++;
        }

        // ---------------------------------------------------------------- The mesas

        struct Rim { public Vector3 A, B; public Vector2 Na, Nb; }

        void Mesas()
        {
            var map = z.Map;
            if (map.Features == null) return;
            var f = new ReliefField(map, t => t == Sim.Terrain.Mesa, low ? 2 : 3, MapRelief.Margin);
            if (!f.Any) return;
            var rim = new List<Rim>();
            f.March(MapRelief.RimLevel, null, null, null, (a, b) =>
            {
                var na = f.Outward(a.x, a.z); var nb = f.Outward(b.x, b.z);
                if (na == Vector2.zero || nb == Vector2.zero)
                {
                    var along = new Vector2(b.x - a.x, b.z - a.z).normalized;
                    na = nb = new Vector2(along.y, -along.x);
                }
                rim.Add(new Rim { A = a, B = b, Na = na, Nb = nb });
            });
            Face(rim);
            Buttress(f, rim);
            Crags();
        }

        // The rows of the worn face: share of the rim's height, how far out it stands, how open, how far it leans back.
        static readonly float[] RowAt = { 1f, 1.02f, 0.93f, 0.74f, 0.7f, 0.46f, 0.42f, 0.16f, 0f };
        static readonly float[] RowOut = { -0.3f, 0.03f, 0.16f, 0.2f, 0.11f, 0.24f, 0.15f, 0.26f, 0.36f };
        static readonly float[] RowOpen = { 1f, 1f, 0.98f, 0.8f, 0.62f, 0.86f, 0.6f, 0.75f, 0.6f };
        static readonly float[] RowUp = { 1.6f, 1.1f, 0.35f, -0.1f, 0.5f, 0.05f, 0.5f, 0.3f, 0.6f };
        static readonly int[] LowRows = { 0, 1, 2, 5, 8 };

        static float Top(float x, float z) { return MapRelief.TopAt(x, z); }

        // The rim's height at an outline point, read a little inside it.
        static float RimHeight(Vector3 p, Vector2 n)
        {
            float h = Top(p.x - n.x * 0.14f, p.z - n.y * 0.14f);
            return h > 0f ? h : Top(p.x - n.x * 0.35f, p.z - n.y * 0.35f);
        }

        void Face(List<Rim> rim)
        {
            for (int i = 0; i < rim.Count; i++)
            {
                var r = rim[i];
                float ha = RimHeight(r.A, r.Na), hb = RimHeight(r.B, r.Nb);
                if (ha <= 0f || hb <= 0f) continue;
                var m = At(new Vector2(r.A.x, r.A.z));
                int rows = low ? LowRows.Length : RowAt.Length, la = 0, lb = 0;
                for (int k = 0; k < rows; k++)
                {
                    int row = low ? LowRows[k] : k;
                    int va = FacePoint(m, r.A, r.Na, ha, row), vb = FacePoint(m, r.B, r.Nb, hb, row);
                    if (k > 0)
                    {
                        // Wound to face out, whichever way the outline piece runs.
                        var n = Vector3.Cross(m.Verts[vb] - m.Verts[la], m.Verts[va] - m.Verts[la]);
                        bool ok = Vector3.Dot(n, m.Normals[la] + m.Normals[vb]) > 0f;
                        if (ok) { m.Tris.Add(la); m.Tris.Add(vb); m.Tris.Add(va); m.Tris.Add(la); m.Tris.Add(lb); m.Tris.Add(vb); }
                        else { m.Tris.Add(la); m.Tris.Add(va); m.Tris.Add(vb); m.Tris.Add(la); m.Tris.Add(vb); m.Tris.Add(lb); }
                    }
                    la = va; lb = vb;
                }
            }
        }

        // How deep a crease runs down the face at a point of the outline: thin dark lines a few tiles apart.
        static float Cleft(float x, float z)
        {
            float v = 1f - Mathf.Abs(2f * Noise.Value(x * 0.83f + 2.1f, z * 0.83f + 6.7f, 8891) - 1f);
            return Mathf.Pow(v, 7f);
        }

        int FacePoint(RockMesh m, Vector3 p, Vector2 n, float h, int row)
        {
            float cleft = Cleft(p.x, p.z), swell = Noise.Value(p.x * 0.6f, p.z * 0.6f + row * 0.21f, 8892);
            float reach = RowOut[row];
            // Never so far in that the plain cliff behind shows, never over a third of a tile out.
            if (row > 0) reach = Mathf.Clamp(reach * (0.75f + 0.6f * swell) - 0.1f * cleft * (row < 7 ? 1f : 0f), 0.03f, 0.34f);
            float y = row == RowAt.Length - 1 ? -0.1f : h * RowAt[row] + (row == 0 ? 0.015f : row < 3 ? 0.03f - 0.12f * cleft : (swell - 0.5f) * 0.14f);
            var at = new Vector3(p.x + n.x * reach, y + WorldGround.Height(p.x, p.z), p.z + n.y * reach);
            var normal = new Vector3(n.x, RowUp[row], n.y).normalized;
            return m.Vertex(at, normal, RockMesh.Shade(RowOpen[row] * (1f - 0.6f * cleft), 0.5f + (swell - 0.5f) * 0.4f, Mathf.Max(0f, y)));
        }

        void Buttress(ReliefField f, List<Rim> rim)
        {
            var taken = new Dictionary<long, List<Vector3>>();
            Func<Vector3, bool> buried = v => { float t = Top(v.x, v.z); return t > 0f && v.y < t - 0.06f; };
            for (int i = 0; i < rim.Count; i++)
            {
                var mid = (rim[i].A + rim[i].B) * 0.5f;
                var n = (rim[i].Na + rim[i].Nb).normalized;
                int id = Mathf.RoundToInt(mid.x * 13f) * 7919 + Mathf.RoundToInt(mid.z * 13f) * 104729;
                // They crowd in some stretches and leave the plain face in others.
                float crowd = Noise.Value(mid.x * 0.13f + 1.9f, mid.z * 0.13f + 5.3f, 8893);
                if (crowd < 0.36f || n.y > 0.35f) continue;
                float r = 0.85f + 1.15f * Noise.Hash(id, 1, 8894) * Mathf.Clamp01(crowd * 1.6f);
                Vector2 c = default;
                bool fits = false;
                for (int tries = 0; tries < 3; tries++, r *= 0.72f)
                {
                    c = new Vector2(mid.x, mid.z) - n * (r * 0.9f - 0.24f);
                    fits = r >= 0.42f && Clear(taken, c, r * (low ? 1.1f : 0.62f)) && Within(f, c, r);
                    if (fits) break;
                }
                if (!fits) continue;
                float top = Top(c.x, c.y);
                if (top <= 0f) top = RimHeight(mid, n);
                if (top <= 0f) continue;
                // They stand over the rim as broken blocks; never on a far side, where they would hide the ground behind.
                float rise = 1.04f + 0.2f * Noise.Hash(id, 2, 8894);
                var s = Shape(r, top * rise, id);
                s.Square = 6f + 3f * Noise.Hash(id, 3, 8894);
                s.Block = 0.85f;
                s.Depth = 0.85f + 0.13f * Noise.Hash(id, 4, 8894);
                s.Lean = -n * r * 0.12f;
                var m = At(new Vector2(mid.x, mid.z));
                m.Buried = buried;
                m.Body(On(c), -Mathf.Atan2(n.y, n.x) + (Noise.Hash(id, 5, 8894) - 0.5f) * 0.5f, s, id);
                m.Buried = null;
                if (m.Far != null) m.Far.Buried = null;
                Put(taken, c, r);
                Buttresses++;
                Foot(mid, n, r, id);
                if (Noise.Hash(id, 6, 8894) < (low ? 0.15f : 0.34f))
                {
                    // In the crack beside it, up on the rim.
                    var q = new Vector2(mid.x, mid.z) - n * 0.5f + new Vector2(-n.y, n.x) * r * 0.9f;
                    float t = Top(q.x, q.y);
                    if (t > 0f) Plant(q, new Vector3(q.x, WorldGround.Height(q.x, q.y) + t - 0.02f, q.y), 0.9f, id);
                }
            }
        }

        bool NearLandmark(Vector2 p, float within)
        {
            var spots = MapLandmarks.Plan(z.Map);
            for (int i = 0; i < spots.Count; i++)
                if ((spots[i].At - p).magnitude < Mathf.Max(within, spots[i].Radius)) return true;
            return false;
        }

        // Broken rock standing out of the mesas' tops, in stretches: most where the top is steep (the mountain maps), and
        // only where more of the same top lies behind, so it hides no ground.
        void Crags()
        {
            const int cell = 4;
            Func<Vector3, bool> buried = v => v.y < Top(v.x, v.z) - 0.08f;
            for (int cy = 0; cy < z.Map.Height; cy += cell)
                for (int cx = 0; cx < z.Map.Width; cx += cell)
                {
                    var p = new Vector2(cx + H(cx, cy, 8941) * cell, cy + H(cx, cy, 8942) * cell);
                    float top = Top(p.x, p.y), r = 0.7f + 0.9f * H(cx, cy, 8943);
                    if (top <= 0f || Top(p.x, p.y + r + 1.8f) <= 0f || Top(p.x - r, p.y) <= 0f || Top(p.x + r, p.y) <= 0f || Top(p.x, p.y - r) <= 0f) continue;
                    float slope = Mathf.Abs(Top(p.x + r, p.y) - Top(p.x - r, p.y)) + Mathf.Abs(Top(p.x, p.y + r) - Top(p.x, p.y - r));
                    float want = 0.5f * Noise.Value(p.x * 0.11f + 2.7f, p.y * 0.11f, 8944) - 0.12f + slope / r * 0.28f;
                    if (H(cx, cy, 8945) > want || NearLandmark(p, 4.5f)) continue;
                    int id = cx * 911 + cy * 5003 + 77;
                    float rise = r * (0.35f + 0.4f * H(cx, cy, 8946)), deep = 0.5f + slope * 0.5f;
                    var s = Shape(r, deep + rise, id);
                    s.Square = 5f;
                    var m = At(p);
                    m.Buried = buried;
                    m.Body(On(p, -(top - deep)), H(cx, cy, 8947) * 6.28f, s, id);
                    m.Buried = null;
                    if (m.Far != null) m.Far.Buried = null;
                    for (int i = 0; i < (low ? 0 : 6); i++)
                    {
                        float a = Noise.Hash(id, i, 8948) * 6.28f;
                        var q = p + Dir(a) * r * (1.05f + 0.6f * Noise.Hash(id, i, 8949));
                        float t = Top(q.x, q.y);
                        if (t > 0f) m.Stone(On(q, -t), 0.06f + 0.16f * Noise.Hash(id, i, 8950), id + i, i % 2 == 0, 6);
                    }
                }
        }

        // Fallen blocks and rubble under a buttress: the bigger ones tight against the rock, the rest thinning out.
        void Foot(Vector3 mid, Vector2 n, float r, int id)
        {
            int count = low ? 2 : 5 + (int)(Noise.Hash(id, 7, 8895) * 5f);
            var along = new Vector2(-n.y, n.x);
            for (int i = 0; i < count; i++)
            {
                float u = Noise.Hash(id, 10 + i, 8896);
                var q = new Vector2(mid.x, mid.z) + n * (0.24f + u * u * 0.95f) + along * ((Noise.Hash(id, 10 + i, 8897) - 0.5f) * 2.6f * r);
                z.TerrainAt(q, out bool inside);
                if ((inside && !z.Free(q, 0f)) || Top(q.x, q.y) > 0f) continue;
                At(q).Stone(On(q), (0.3f - 0.2f * u) * (0.4f + 0.8f * Noise.Hash(id, 10 + i, 8898)), id + i * 3, Noise.Hash(id, 10 + i, 8899) > 0.65f, u < 0.4f ? 7 : 5);
            }
        }

        // The body keeps inside the rock's own ground, but for its brow over the rim (about a quarter of a tile).
        static bool Within(ReliefField f, Vector2 c, float r)
        {
            for (int i = 0; i < 10; i++)
            {
                var d = Dir(i * 0.6283f) * r;
                if (f.At(c.x + d.x, c.y + d.y) < 0.16f) return false;
            }
            return true;
        }

        static long Cell(Vector2 c) { return ((long)Mathf.FloorToInt(c.x / 3f) << 32) | (uint)Mathf.FloorToInt(c.y / 3f); }

        static void Put(Dictionary<long, List<Vector3>> taken, Vector2 c, float r)
        {
            long k = Cell(c);
            if (!taken.TryGetValue(k, out var l)) taken[k] = l = new List<Vector3>();
            l.Add(new Vector3(c.x, c.y, r));
        }

        static bool Clear(Dictionary<long, List<Vector3>> taken, Vector2 c, float r)
        {
            for (int oy = -1; oy <= 1; oy++)
                for (int ox = -1; ox <= 1; ox++)
                {
                    if (!taken.TryGetValue(Cell(c + new Vector2(ox * 3f, oy * 3f)), out var l)) continue;
                    for (int i = 0; i < l.Count; i++)
                    {
                        float d = (r + l[i].z * 0.86f) * 0.82f;
                        if ((new Vector2(l[i].x, l[i].y) - c).sqrMagnitude < d * d) return false;
                    }
                }
            return true;
        }
    }
}
