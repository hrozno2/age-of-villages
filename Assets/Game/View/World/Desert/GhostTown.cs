using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// What stands on a map's ruin tiles: the shells of wooden shops, cabins and barns, a chapel, and what was left behind
    /// between them. Ruins give cover and stop nobody, so every ruin tile carries something and nothing solid stands on any
    /// other tile; a tile that is missing under a house is a hole in its floor. The fronts face south, to the camera, and are
    /// open above a man's belt, the side walls stand edge-on and the backs are broken down, so whoever stands inside can be
    /// seen. All of it is one mesh, made once per map; the map's own ruins are the seed.
    /// </summary>
    public static class GhostTown
    {
        public enum Kind : byte { Shop, Cabin, Barn, Chapel }

        public struct House
        {
            /// <summary>The tiles it stands on, holes in its floor included.</summary>
            public RectInt At;
            public Kind Kind;
            public string Word;
            public int Seed;
        }

        // The sizes a house may have, the roomiest first.
        static readonly Vector2Int[] sizes =
        {
            new Vector2Int(4, 3), new Vector2Int(3, 4), new Vector2Int(3, 3), new Vector2Int(4, 2), new Vector2Int(3, 2), new Vector2Int(2, 3), new Vector2Int(2, 2),
        };
        // The first seven are what one meets alone on the road, the others need a town round them.
        static readonly string[] words = { "TRADE", "MILL", "STAGE", "FREIGHT", "TELEGRAPH", "SMITHY", "STABLE", "SALOON", "BANK", "SHERIFF", "DOCTOR", "BATHS" };
        // Fewer houses than this are a toll house or a farm, no town: no chapel, no well, no water tower, no bank.
        const int Town = 12;

        static Vector3 P(float x, float y, float z) { return new Vector3(x, y, z); }
        static bool Ruin(MapDef map, int x, int y) { return map.InBounds(x, y) && map.At(x, y) == Sim.Terrain.Ruins; }

        /// <summary>The houses on a map's ruin tiles, and the ruin tiles no house stands on.</summary>
        public static List<House> Plan(MapDef map, out List<Vector2Int> loose)
        {
            var houses = new List<House>();
            loose = new List<Vector2Int>();
            var free = new bool[map.Width * map.Height];
            int seed = 17;
            for (int i = 0; i < free.Length; i++)
                if (map.Tiles[i] == Sim.Terrain.Ruins) { free[i] = true; seed = seed * 31 + i; }
            foreach (var size in sizes)
                for (int holes = 0; holes <= size.x * size.y / 4; holes++)
                    for (int y = 0; y + size.y <= map.Height; y++)
                        for (int x = 0; x + size.x <= map.Width; x++)
                        {
                            var at = new RectInt(x, y, size.x, size.y);
                            if (!Fits(free, map.Width, at, holes)) continue;
                            foreach (var p in at.allPositionsWithin) free[p.y * map.Width + p.x] = false;
                            houses.Add(new House { At = at, Seed = seed + x * 131 + y * 7919 });
                        }
            for (int i = 0; i < free.Length; i++) if (free[i]) loose.Add(new Vector2Int(i % map.Width, i / map.Width));

            // The chapel is the deepest house near the middle; the other fronts take the signs in turn.
            int chapel = -1, next = (seed & 0xFFFF) % words.Length, trades = houses.Count >= Town ? words.Length : 7;
            float best = float.MaxValue;
            for (int i = 0; i < houses.Count && houses.Count >= Town; i++)
            {
                float off = (houses[i].At.center - new Vector2(map.Width, map.Height) * 0.5f).magnitude - houses[i].At.height * 6f - (houses[i].At.width == 3 ? 5f : 0f);
                if (off < best) { best = off; chapel = i; }
            }
            for (int i = 0; i < houses.Count; i++)
            {
                var h = houses[i];
                float roll = Noise.Hash(h.Seed, 1, 7810);
                h.Kind = i == chapel ? Kind.Chapel : roll < 0.62f && h.At.height < 4 ? Kind.Shop : roll < 0.86f ? Kind.Cabin : Kind.Barn;
                if (h.Kind == Kind.Shop) h.Word = words[next++ % trades];
                houses[i] = h;
            }
            return houses;
        }

        // Whether a house fits here with exactly this many holes: ruin tiles nobody has built on, at least half of every side.
        static bool Fits(bool[] free, int width, RectInt at, int holes)
        {
            int missing = 0;
            foreach (var p in at.allPositionsWithin) if (!free[p.y * width + p.x] && ++missing > holes) return false;
            if (missing != holes) return false;
            int south = 0, north = 0, west = 0, east = 0;
            for (int x = at.xMin; x < at.xMax; x++) { if (free[at.yMin * width + x]) south++; if (free[(at.yMax - 1) * width + x]) north++; }
            for (int y = at.yMin; y < at.yMax; y++) { if (free[y * width + at.xMin]) west++; if (free[y * width + at.xMax - 1]) east++; }
            return south * 2 >= at.width && north * 2 >= at.width && west * 2 >= at.height && east * 2 >= at.height;
        }

        /// <summary>The streets of the town on Bitter Flats as pairs of points, for the ground's paint: the main street and two that cross it.</summary>
        public static Vector2[] Streets(MapDef map)
        {
            if (MapTerrainView.LayoutOf(map) != MapLayout.BitterFlats) return new Vector2[0];
            float w = map.Width, h = map.Height, mid = h * 0.5f;
            return new[]
            {
                new Vector2(43f, mid), new Vector2(w - 43f, mid),
                new Vector2(55f, 45f), new Vector2(55f, mid), new Vector2(w - 55f, h - 45f), new Vector2(w - 55f, mid),
            };
        }

        /// <summary>How much of those streets still shows at a point: blown over in patches, and lost out on the pan.</summary>
        public static float Worn(MapDef map, float x, float y)
        {
            float off = (new Vector2(x, y) - new Vector2(map.Width, map.Height) * 0.5f).magnitude;
            return (0.25f + 0.6f * DesertZones.Step(0.35f, 0.62f, Noise.Value(x * 0.42f, y * 0.42f, 523))) * (1f - DesertZones.Step(13f, 21f, off));
        }

        /// <summary>Everything on the map's ruin tiles, written into one empty kit. It is made on level ground and then laid on
        /// the real one, so a house at the edge of a wash has settled into it.</summary>
        public static void Build(MeshKit k, MapDef map)
        {
            var houses = Plan(map, out var loose);
            foreach (var h in houses) Shell(k, map, h);
            // A town has a well and a water tower; the tower is tall, so it stands where there is no cover behind it to hide in.
            bool town = houses.Count >= Town;
            var tower = town ? loose.FindLast(p => !Ruin(map, p.x, p.y + 1) && !Ruin(map, p.x, p.y + 2)) : Vector2Int.zero;
            var used = new HashSet<Vector2Int>();
            int turn = 0;
            foreach (var p in loose)
            {
                if (used.Contains(p)) continue;
                int seed = p.x * 131 + p.y * 7919;
                var at = new Vector3(p.x + 0.5f, 0f, p.y + 0.5f);
                float yaw = Noise.Hash(seed, 2, 7810) * 360f;
                var east = new Vector2Int(p.x + 1, p.y);
                if (p == tower) { PlaceholderModels.ThreeLegTower(k, at, yaw, seed); continue; }
                if (loose.Contains(east) && east != tower && !used.Contains(east) && Noise.Hash(seed, 3, 7810) < 0.5f)
                {
                    PlaceholderModels.WheellessWagon(k, at + Vector3.right * 0.5f, (Noise.Hash(seed, 4, 7810) - 0.5f) * 24f, seed);
                    used.Add(east);
                    continue;
                }
                // One of each kind in turn, so no two neighbours are alike; the well only once, and no chimney before a tile somebody hides on.
                int kind = town && turn == 0 ? 0 : 1 + (turn + (int)(Noise.Hash(seed, 5, 7810) * 2f)) % 6;
                switch (kind == 1 && Ruin(map, p.x, p.y + 1) ? 2 : kind)
                {
                    case 0: PlaceholderModels.DryWell(k, at, seed); break;
                    case 1: PlaceholderModels.LoneChimney(k, at, 0.95f + 0.25f * Noise.Hash(seed, 6, 7810), seed); break;
                    case 2: PlaceholderModels.SunkBarrels(k, at, yaw, seed); break;
                    case 3: PlaceholderModels.PlankHeap(k, at, seed); break;
                    case 4: PlaceholderModels.DryTrough(k, at, (Noise.Hash(seed, 7, 7810) - 0.5f) * 40f, seed); break;
                    case 5: PlaceholderModels.ColdHearth(k, at, (Noise.Hash(seed, 7, 7810) - 0.5f) * 60f, seed); break;
                    default:
                        PlaceholderModels.BoardWall(k, at + new Vector3(-0.46f, 0f, 0.1f), at + new Vector3(0.46f, 0f, 0.16f), 0.9f, 0.5f, 0.85f, seed);
                        PlaceholderModels.PlankHeap(k, at + Vector3.back * 0.1f, seed);
                        break;
                }
                turn++;
            }
            k.Settle();
        }

        // One house: its floor, whatever is left of its walls and roof, and its front.
        static void Shell(MeshKit k, MapDef map, House h)
        {
            int x0 = h.At.xMin, x1 = h.At.xMax, z0 = h.At.yMin, z1 = h.At.yMax, seed = h.Seed;
            var paint = h.Kind == Kind.Chapel ? Swatch.Whitewash : PlaceholderModels.OldPaint(seed);
            var post = h.Kind == Kind.Chapel ? Swatch.Whitewash : PlaceholderModels.OldPost(seed);
            var roof = seed % 3 == 0 ? Swatch.Tin : seed % 3 == 1 ? Swatch.Shingle : Swatch.Cedar;
            bool Has(int x, int y) { return h.At.Contains(new Vector2Int(x, y)) && Ruin(map, x, y); }
            float R(int i) { return Noise.Hash(seed, i, 7820); }

            // Shops fall off to the back; a gable carries its rafters level.
            float front = 1.25f + 0.22f * R(1), back = h.Kind == Kind.Shop ? 0.8f + 0.2f * R(2) : front - 0.1f;
            float Eaves(float z) { return Mathf.Lerp(front, back, (z - z0) / h.At.height); }

            // The floor lies where the cover is, broken off at the holes; a barn has little more than one row of boards.
            int rows = GraphicsQuality.Low ? 3 : 4;
            for (int y = z0; y < z1; y++)
                for (int x = x0; x < x1; x++)
                {
                    if (!Has(x, y)) continue;
                    int end = x + 1;
                    while (Has(end, y)) end++;
                    for (int r = 0; r < rows; r++)
                    {
                        int own = (x * 7 + y * 31) * 11 + r;
                        if (r > 0 && R(own) > (h.Kind == Kind.Barn ? 0.3f : 0.9f)) continue;
                        float a = x + (x == x0 ? 0.04f : (R(own + 1000) - 0.4f) * 0.4f), b = end - (end == x1 ? 0.04f : (R(own + 2000) - 0.4f) * 0.4f), z = y + (r + 0.5f) / rows;
                        float lift = R(own + 3000) > 0.9f ? 0.1f : 0f;
                        PlaceholderModels.OldBoard(k, P(a, 0.04f, z), P(b, 0.04f + lift, z), new Vector3(0f, 0f, 0.47f / rows), R(own + 4000) < 0.2f ? Swatch.Plank : Swatch.Weathered);
                    }
                    x = end - 1;
                }

            // The side walls stand on the outer edges of its ruin tiles, a strip of the roof still hanging on some of them.
            for (int y = z0; y < z1; y++)
                for (int side = 0; side < 2; side++)
                {
                    if (!Has(side == 0 ? x0 : x1 - 1, y)) continue;
                    float x = side == 0 ? x0 + 0.05f : x1 - 0.05f, dir = side == 0 ? 1f : -1f;
                    int own = seed + y * 17 + side;
                    float Q(int i) { return Noise.Hash(own, i, 7821); }
                    // Here and there a length of it leans out, its foot still in the ground; every other length can be stepped through.
                    float lean = h.Kind != Kind.Chapel && Q(5) < 0.22f ? dir * (7f + 5f * Q(6)) : 0f;
                    k.Push(Matrix4x4.Translate(P(x, 0f, y)) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, lean)) * Matrix4x4.Translate(-P(x, 0f, y)));
                    PlaceholderModels.BoardWall(k, P(x, 0f, y), P(x, 0f, y + 1f), Eaves(y), Eaves(y + 1f), Q(1) < 0.25f ? 0.45f : 0.9f, own, paint, (y + side) % 2 == 0);
                    k.Beam(P(x, Eaves(y) - 0.1f, y), P(x, Eaves(y + 1f) - 0.1f, y + 1f), 0.05f, Swatch.Weathered);
                    k.Pop();
                    if (lean != 0f) continue;
                    if (h.Kind == Kind.Chapel || Q(2) > 0.5f) continue;
                    float deep = 0.08f + 0.06f * Q(3), cut = 0.5f + 0.4f * Q(4), over = 0.14f;
                    PlaceholderModels.RoofStrip(k, P(x + dir * deep, Eaves(y) + deep * 0.6f, y + 0.02f), P(x + dir * deep * 0.6f, Eaves(y + cut) + deep * 0.36f, y + cut),
                        P(x - dir * over, Eaves(y) - over * 0.6f, y + 0.02f), P(x - dir * over, Eaves(y + cut) - over * 0.6f, y + cut), roof);
                }
            // The back is broken down to the belt, so whoever stands behind it shows.
            for (int x = x0; x < x1; x++)
                if (Has(x, z1 - 1)) PlaceholderModels.BoardWall(k, P(x, 0f, z1 - 0.05f), P(x + 1f, 0f, z1 - 0.05f), 0.55f + 0.4f * R(x + 50), 0.55f + 0.4f * R(x + 51), 0.92f, seed + x * 13, paint, x % 2 == 0);
            for (int c = 0; c < 4; c++)
            {
                bool west = c % 2 == 0, south = c < 2;
                if (!Has(west ? x0 : x1 - 1, south ? z0 : z1 - 1)) continue;
                var foot = P(west ? x0 + 0.05f : x1 - 0.05f, 0f, south ? z0 + 0.05f : z1 - 0.05f);
                k.Beam(foot, foot + Vector3.up * ((south ? front : back) + 0.08f), 0.09f, post);
            }
            // The roof over the east side came down in slabs: they lie on the floor, the upper edge still against the wall, and hide nobody.
            float reach = h.At.width > 2 ? 1.15f : 0.7f;
            for (int y = z1 - 1; y > z0 && Has(x1 - 1, y) && Has(x1 - 2, y); y--)
            {
                PlaceholderModels.RoofStrip(k, P(x1 - 0.12f, 0.5f, y + 0.04f), P(x1 - 0.12f, 0.46f, y + 0.94f), P(x1 - reach * (1f + 0.5f * R(y + 70)), 0.09f, y + 0.12f), P(x1 - reach * (1f + 0.5f * R(y + 90)), 0.09f, y + 0.86f), roof);
                k.Beam(P(x1 - 0.12f, 0.42f, y + 0.4f), P(x1 - reach * 1.6f, 0.05f, y + 0.46f), 0.05f, Swatch.Weathered);
            }

            // What they left behind, in the corner the roof did not come down on.
            for (int x = x0; x < x1; x++)
            {
                if (!Has(x, z1 - 1)) continue;
                var spot = P(x + 0.5f, 0f, z1 - 0.5f);
                if (h.Kind == Kind.Cabin) PlaceholderModels.ColdHearth(k, spot, (R(6) - 0.5f) * 30f, seed);
                else PlaceholderModels.LeftBehind(k, spot, h.Kind == Kind.Shop ? h.Word : h.Kind == Kind.Barn ? "BARN" : "CHAPEL", seed);
                break;
            }

            // The front, over the longest run of ruin tiles along the street.
            int from = x0, to = x0;
            for (int x = x0; x < x1; x++)
            {
                int end = x;
                while (Has(end, z0)) end++;
                if (end - x > to - from) { from = x; to = end; }
            }
            // What the wind has blown up in the doorway and against the wall.
            var biome = MapLook.Of(map).Biome;
            var dust = biome == MapBiome.Salt ? Swatch.AllyBone : biome == MapBiome.Snow ? Swatch.Snow : biome == MapBiome.Ash ? Swatch.RockDark : Swatch.Dirt;
            PlaceholderModels.DustDrift(k, P((from + to) * 0.5f, 0f, z0 + 0.1f), R(5) * 40f - 20f, 0.9f, 0.6f, dust, seed);
            PlaceholderModels.DustDrift(k, P(x1 + 0.05f, 0f, z1 - 0.7f), 90f, 1.3f, 0.5f, dust, seed + 1);
            bool inTheWay = false;
            for (int x = from; x < to; x++) inTheWay |= Ruin(map, x, z0 - 1);
            if (h.Kind == Kind.Shop) PlaceholderModels.FalseFront(k, from, to, P(0f, 0f, z0 + 0.05f), h.Word, inTheWay, paint, seed);
            else Gable(k, h, from, to, front, back, paint, post, R);
            for (int x = x0; x < x1; x++)
                if (Has(x, z0) && (x < from || x >= to)) PlaceholderModels.BoardWall(k, P(x, 0f, z0 + 0.05f), P(x + 1f, 0f, z0 + 0.05f), 0.9f, 0.6f, 0.8f, seed + x, paint, true);
        }

        // A gabled front with its doorway, and the bare rafters behind it as far as they still stand; the chapel's steeple before it.
        static void Gable(MeshKit k, House h, float a, float b, float front, float back, Swatch paint, Swatch post, System.Func<int, float> R)
        {
            float mid = (a + b) * 0.5f, rise = Mathf.Min(0.85f, (b - a) * 0.3f), z = h.At.yMin + 0.05f, door = h.Kind == Kind.Barn ? 0.55f : 0.32f;
            var wood = h.Kind == Kind.Chapel ? Swatch.Whitewash : Swatch.Weathered;
            float top = front + rise * (1f - door / (mid - a));
            // The boards of the gable are gone above a man's belt; its frame still shows where it reached.
            PlaceholderModels.BoardWall(k, P(a, 0f, z), P(mid - door, 0f, z), 0.5f, 0.75f, 0.85f, h.Seed + 3, paint);
            PlaceholderModels.BoardWall(k, P(mid + door, 0f, z), P(b, 0f, z), 0.75f, 0.4f, 0.75f, h.Seed + 4, paint);
            foreach (float x in new[] { mid - door, mid + door }) k.Beam(P(x, 0f, z), P(x, top, z), 0.07f, post);
            // Its windows, where there is room for them; one door hangs open on its post, seen edge-on; a barn's other one lies in the way.
            float side = mid - door - a;
            if (side > 0.62f) foreach (float x in new[] { a + side * 0.5f, b - side * 0.5f }) PlaceholderModels.OldWindow(k, P(x, 0.5f, z - 0.02f), Mathf.Min(0.24f, side * 0.26f), h.Seed + (int)(x * 8f));
            PlaceholderModels.OldDoor(k, P(mid + door - 0.02f, 0.05f, z + 0.3f), P(mid + door - 0.12f, 1.08f, z + 0.33f), new Vector3(0.02f, 0f, 0.26f), h.Seed);
            if (h.Kind == Kind.Barn) PlaceholderModels.OldDoor(k, P(mid - 0.2f, 0.07f, z + 0.15f), P(mid - 0.05f, 0.1f, z + 1.2f), Vector3.right * 0.27f, h.Seed);
            k.Beam(P(mid - door, 1.24f, z), P(mid + door, 1.24f, z), 0.06f, wood);
            int pairs = h.At.height, stand = h.Kind == Kind.Chapel ? pairs : 1 + (int)(R(20) * pairs);
            float step = (h.At.height - 0.1f) / pairs;
            bool fine = k.Fine;
            k.Fine = false; // thin and high up: plain edges
            float Low(float into) { return Mathf.Lerp(front, back, into / h.At.height) - 0.08f; }
            for (int i = 0; i <= stand; i++)
            {
                float into = i * step, low = Low(into);
                k.Beam(P(a + 0.05f, low, z + into), P(mid, low + rise, z + into), 0.055f, wood);
                var foot = P(b - 0.05f, low, z + into);
                k.Beam(foot, Vector3.Lerp(foot, P(mid, low + rise, z + into), R(30 + i) < 0.3f && i > 0 ? 0.45f : 1f), 0.055f, wood); // some broken off half way
            }
            k.Beam(P(mid, Low(0f) + rise, z - 0.1f), P(mid, Low(stand * step) + rise, z + stand * step), 0.06f, wood);
            // Half a roof: the battens on the west side, every third one gone, none of them whole; the sky shows between them.
            int battens = h.Kind == Kind.Barn ? 0 : Mathf.RoundToInt((mid - a) * 3f);
            for (int i = 1; i < battens; i++)
            {
                float t = (i + 0.4f) / battens, x = Mathf.Lerp(a, mid, t), from = stand * step * 0.5f * R(50 + i) * R(56 + i), to = stand * step * (0.6f + 0.45f * R(62 + i));
                if (R(68 + i) < (h.Kind == Kind.Chapel ? 0.6f : 0.35f)) continue;
                PlaceholderModels.OldBoard(k, P(x, Low(from) + rise * t + 0.045f, z + from), P(x, Low(to) + rise * t + 0.045f, z + to), new Vector3(mid - a, rise, 0f).normalized * 0.05f, i % 2 == 0 ? wood : Swatch.Weathered);
            }
            k.Fine = fine;
            if (h.Kind == Kind.Chapel) PlaceholderModels.CrookedSteeple(k, P(mid, 0f, h.At.yMin + 0.45f), h.Seed);
        }
    }
}
