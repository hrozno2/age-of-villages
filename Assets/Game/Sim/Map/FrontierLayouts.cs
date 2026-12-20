using System;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Content wave: two more Badlands-family designs (coordinates and terms as in <see cref="FamilyLayouts"/>).
    /// <list type="bullet">
    /// <item>Ironhorse Cut (dust): one wide canyon along the main diagonal. Three straight rail beds are the lanes; a
    /// low bluff either side of the middle bed shuts it off from the outer two but for a gap every twenty tiles; the
    /// outer beds cross a dry wash on trestles; camps stand in gulches cut into the canyon's walls.</item>
    /// <item>The Wheelhouse (clear): two long roads round a mill pond. A gambling hall's floor fills the island in the
    /// middle, four footbridges lead onto it and the Thunderbird roosts at its hub; the mill race runs out from the pond
    /// under both roads. Groves are planted as card suits; the large camps hold the far corners.</item>
    /// </list>
    /// </summary>
    internal static class FrontierLayouts
    {
        const int B = MapCanvas.B, N = MapCanvas.N;

        static TilePos T(int x, int y) { return new TilePos(x, y); }

        // ---------------- Ironhorse Cut ----------------

        /// <summary>The outer beds run this far (|x - y|) from the main diagonal.</summary>
        public const int OuterBed = 44;

        public static LayoutSpec Ironhorse()
        {
            const int CutLo = 20, CutHi = 23, CutStart = 62, Wall = 66, WashFrom = 27, WashTo = 64;
            int wash = 104;
            var gulch = new int[2];
            return new LayoutSpec
            {
                Layout = MapLayout.IronhorseCut,
                Lanes = new[]
                {
                    new[] { T(12, 16), T(16, 60), T(67, 111), T(111, 115) },
                    new[] { T(16, 16), T(111, 111) },
                    new[] { T(16, 12), T(60, 16), T(111, 67), T(115, 111) },
                },
                TowerSide = 1,
                ForestPercent = 22,
                Small = new[] { T(24, 58), T(58, 24), T(41, 52), T(52, 41) },
                Large = new[] { T(9, 83), T(83, 9) },
                CampJitter = 1, PointJitter = 2,
                // The Thunderbird at the end of the deepest gulch, north of the cut; its twin gulch holds a large camp.
                BossULo = -85, BossUHi = -81, BossTwin = true,
                Resources = FamilyLayouts.WithBase(
                    FamilyLayouts.P(24, 36, Resource.Food, 1), FamilyLayouts.P(36, 24, Resource.Wood, 1),
                    FamilyLayouts.P(5, 42, Resource.Gold, 1), FamilyLayouts.P(42, 5, Resource.Food, 1),
                    FamilyLayouts.P(5, 62, Resource.Wood, 2), FamilyLayouts.P(62, 5, Resource.Gold, 2),
                    FamilyLayouts.P(36, 70, Resource.Food, 2), FamilyLayouts.P(70, 36, Resource.Wood, 2),
                    FamilyLayouts.P(53, 65, Resource.Gold, 3), FamilyLayouts.P(65, 53, Resource.Gold, 3)),
                Ground = c =>
                {
                    wash = c.Pick(101, 107);
                    gulch[0] = c.Pick(91, 93); gulch[1] = c.Pick(91, 93);
                    int gapNear = c.Pick(82, 88), gapFar = c.Pick(110, 115);
                    for (int i = 0; i < N * N / 2; i++)
                    {
                        int x = i % N, y = i / N;
                        int a = Math.Abs(x - y), s = x + y, sf = Math.Min(s, 2 * B - s);
                        // Painted on the lower half and mirrored: side 0 is north of the diagonal on player 0's half.
                        int si = (x < y) == (s < B) ? 0 : 1;
                        if (sf < CutStart) continue;
                        // The two low cuttings: a bluff line with a ragged outer edge and a gap every twenty tiles or so.
                        int rough = c.CellRoll(x, y, 4, 3101, 2);
                        if (a >= CutLo && a <= CutHi + rough)
                        {
                            if (Math.Abs(sf - gapNear) > 4 && Math.Abs(sf - gapFar) > 4) c.Set(x, y, Terrain.Mesa);
                            continue;
                        }
                        // The canyon's own walls, stepping in and out, with the gulches cut into them.
                        int wall = Wall + c.CellRoll(x, y, 8, 3102, 3);
                        if (a > wall)
                        {
                            bool side = Math.Abs(sf - gulch[si]) <= 8 - (a - Wall) / 8 && a <= Wall + 16;
                            bool deep = sf >= B - 9 + (a - Wall) / 12 && a <= Wall + 25;
                            if (!side && !deep) c.Set(x, y, Terrain.Mesa);
                        }
                        // The dry wash: soft sand across the outer beds, which cross it on trestles.
                        else if (a >= WashFrom && a <= WashTo + 2 && Math.Abs(sf - wash - Bend(a)) <= 3)
                            c.Set(x, y, Math.Abs(a - OuterBed) <= 5 ? Terrain.Bridge : Terrain.Dune);
                    }
                    c.Point("northCutting", T((gapFar - 22) / 2, gapFar - (gapFar - 22) / 2));
                    c.Point("southCutting", T(gapFar - (gapFar - 22) / 2, (gapFar - 22) / 2));
                    c.Point("northGulch", T(9, 83));
                    c.Point("southGulch", T(83, 9));
                },
                Extras = c =>
                {
                    // A tie yard and a wrecked work train beside the middle bed: the only cover in the cut.
                    c.Blob(51, 60, 3, 2, Terrain.Ruins, 70, 3110, (tx, ty) => c.Get(tx, ty) == Terrain.Grass && !c.OnLane(tx, ty, 3));
                    c.Blob(60, 51, 3, 2, Terrain.Ruins, 70, 3111, (tx, ty) => c.Get(tx, ty) == Terrain.Grass && !c.OnLane(tx, ty, 3));
                    c.Point("workTrain", T(51, 60));
                    // Slides of loose sand at the feet of the canyon walls.
                    FamilyLayouts.Patches(c, 4, Terrain.Dune, 2, 3, 80, 3120, null, (x, y) => Math.Abs(x - y) >= 26);
                },
                NameCrossing = (c, lane, bridge, at) =>
                {
                    if (!bridge) return null;
                    bool near = at.X + at.Y < B;
                    return lane == 0 ? (near ? "northTrestle" : "farNorthTrestle") : lane == 2 ? (near ? "southTrestle" : "farSouthTrestle") : "trestle";
                },
            };
        }

        // The wash wanders a little on its way across the beds.
        static int Bend(int a) { return FamilyLayouts.Tri(a, 34) * 3 / 1000; }

        // ---------------- The Wheelhouse ----------------

        /// <summary>The gambling floor's half width and its octagon's cut, in half tiles from the map's centre; the pond's, outside it.</summary>
        public const int FloorHalf = 23, FloorCut = 35, PondHalf = 35, PondCut = 53;

        /// <summary>True on the gambling hall's floor (an octagon round the map's centre).</summary>
        public static bool Floor(int x, int y) { return Octagon(x, y, FloorHalf, FloorCut); }

        static bool Octagon(int x, int y, int half, int cut)
        {
            int dx = Math.Abs(2 * x - B), dy = Math.Abs(2 * y - B);
            return dx <= half && dy <= half && dx + dy <= cut;
        }

        // Card suits, one row per string from the top; planted as groves. A suit on the far half stands on its head.
        static readonly string[] Spade =
        {
            "......#......", ".....###.....", "....#####....", "...#######...", "..#########..", ".###########.",
            "#############", "#############", ".#####.#####.", "..###..#..###", ".....###.....", "....#####....",
        };
        static readonly string[] Diamond =
        {
            "......#......", ".....###.....", "....#####....", "...#######...", "..#########..", ".###########.",
            "..#########..", "...#######...", "....#####....", ".....###.....", "......#......",
        };
        static readonly string[] Heart =
        {
            "..##...##..", ".####.####.", "###########", "###########", ".#########.", "..#######..", "...#####...", "....###....", ".....#.....",
        };

        static void Suit(MapCanvas c, string[] rows, int left, int top)
        {
            for (int r = 0; r < rows.Length; r++)
                for (int k = 0; k < rows[r].Length; k++)
                {
                    int x = left + k, y = top - r;
                    if (rows[r][k] == '#' && c.Get(x, y) == Terrain.Grass && !c.OnLane(x, y, 4)) c.Set(x, y, Terrain.Forest);
                }
        }

        public static LayoutSpec Wheelhouse()
        {
            return new LayoutSpec
            {
                Layout = MapLayout.Wheelhouse,
                Lanes = new[]
                {
                    new[] { T(12, 16), T(20, 50), T(20, 86), T(41, 107), T(77, 107), T(111, 115) },
                    new[] { T(16, 12), T(50, 20), T(86, 20), T(107, 41), T(107, 77), T(115, 111) },
                },
                TowerSide = -1,
                LaneBridges = new[] { true, true },
                ForestPercent = 13,
                Small = new[] { T(8, 60), T(60, 8), T(31, 44), T(44, 31) },
                Large = new[] { T(10, 107), T(107, 10) },
                CampJitter = 2, PointJitter = 1,
                BossULo = -1, BossUHi = -1,
                Resources = FamilyLayouts.WithBase(
                    FamilyLayouts.P(26, 33, Resource.Food, 1), FamilyLayouts.P(33, 26, Resource.Wood, 1),
                    FamilyLayouts.P(5, 42, Resource.Gold, 1), FamilyLayouts.P(42, 5, Resource.Food, 1),
                    FamilyLayouts.P(8, 84, Resource.Wood, 2), FamilyLayouts.P(84, 8, Resource.Gold, 2),
                    FamilyLayouts.P(30, 84, Resource.Food, 2), FamilyLayouts.P(84, 30, Resource.Wood, 2),
                    FamilyLayouts.P(46, 46, Resource.Gold, 3)),
                RocksLo = 1, RocksHi = 3,
                RockArea = (c, x, y) => x < 14 || y < 14,
                Ground = c =>
                {
                    for (int y = 0; y < N; y++)
                        for (int x = 0; x < N; x++)
                        {
                            int u = Math.Abs(x - y), v = Math.Abs(x + y - B);
                            int dx = Math.Abs(2 * x - B), dy = Math.Abs(2 * y - B);
                            int i = y * N + x;
                            if (Floor(x, y)) c.T[i] = Terrain.Salt;
                            // The pond, with a footbridge onto the floor from each side.
                            else if (Octagon(x, y, PondHalf, PondCut)) c.T[i] = dx <= 3 || dy <= 3 ? Terrain.Bridge : Terrain.Water;
                            // The mill race: from the pond under both roads to a pool short of each far corner.
                            else if (v <= 2 && u < 78) c.T[i] = u >= 46 && u <= 49 ? Terrain.Bridge : Terrain.Water;
                            else if (v <= 5 && u >= 72 && u < 82) c.T[i] = Terrain.Water;
                        }
                    c.Point("wheel", T(63, 63));
                    c.Point("northRace", T(34, 93));
                    c.Point("southRace", T(93, 34));
                },
                Extras = c =>
                {
                    // The suits: a spade west of the pond, a diamond south of it (their mirrors east and north), and a
                    // heart by each far corner's road.
                    Suit(c, Spade, 28, 70);
                    Suit(c, Diamond, 60, 39);
                    Suit(c, Heart, 3, 98);
                    // Broken wagons of people who lost: cover on the way in from each town.
                    c.Blob(53, 40, 3, 2, Terrain.Ruins, 65, 3210, (tx, ty) => c.Get(tx, ty) == Terrain.Grass && !c.OnLane(tx, ty, 3));
                    c.Blob(39, 54, 2, 3, Terrain.Ruins, 65, 3211, (tx, ty) => c.Get(tx, ty) == Terrain.Grass && !c.OnLane(tx, ty, 3));
                    // The dead of the Gravecall rise here (and at the mirror spots).
                    c.Point("grave1", T(53, 40));
                    c.Point("grave2", T(39, 54));
                },
                NameCrossing = (c, lane, bridge, at) =>
                {
                    if (lane == 0) return "northMillBridge";
                    if (lane == 1) return "southMillBridge";
                    int dx = Math.Abs(2 * at.X - B), dy = Math.Abs(2 * at.Y - B);
                    if (dx <= 5) return at.Y > 63 ? "northPlank" : "southPlank";
                    if (dy <= 5) return at.X > 63 ? "eastPlank" : "westPlank";
                    return at.X < at.Y ? "northRacePlank" : "southRacePlank";
                },
            };
        }
    }
}
