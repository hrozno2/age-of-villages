using UnityEngine;

namespace AgeOfVillages.View
{
    // What marks a place on the ground: dark rock with gold running through it at a gold site and bushes full of berries at
    // a food site (LandView places them), and the flag where soldiers start (SpotFlags does).
    public static partial class PlaceholderModels
    {
        static readonly Leafage BerryLeaf = new Leafage(0x1E2E1A, 0x3A5429, 0x6E8745), Berry = new Leafage(0x7A0F28, 0xD42A40, 0xF2606A);

        /// <summary>The rich outcrop in the middle of a gold site that nobody mines yet: low enough to walk over.</summary>
        public static void OreOutcrop(RockMesh m, Vector3 at, int seed)
        {
            Ore(m, at, 1.15f, 0.62f, OreSides(24), 3, seed);
            for (int i = 0; i < 3; i++) Ore(m, at + Round(i * 2.1f + seed, 1.2f), 0.42f, 0.32f, OreSides(11), 1, seed + 7 + i);
            Nuggets(m, at, 1.35f, 7, seed);
        }

        /// <summary>One boulder of the ring round it.</summary>
        public static void OreBoulder(RockMesh m, Vector3 at, float size, int seed)
        {
            Ore(m, at, 0.42f * size, 0.42f * size, OreSides(11), 1, seed);
            Nuggets(m, at, 0.5f * size, 2, seed);
        }

        static int OreSides(int most) { return Flora.Detail == 0 ? most * 2 / 3 : most; } // Low graphics

        // A body of rock with seams of gold: the first goes up at a corner, a little to and fro, over the crown and down the far
        // side; the others die out on the way up (all of them through the crown would be a painted star).
        static void Ore(RockMesh m, Vector3 at, float radius, float height, int sides, int seams, int seed)
        {
            int from = m.Verts.Count;
            m.Body(at, Th(seed, 1) * 6.28f, new RockShape { Radius = radius, Depth = 0.78f, Height = height, Sides = sides, Layers = sides > 16 ? 2 : 1, Crease = 0.2f, Ledge = 0.05f, Square = 3.4f, Block = 0.6f }, seed);
            int crown = m.Verts.Count - 1, rows = (crown - from) / sides;
            for (int i = from; i <= crown; i++)
            {
                var c = m.Colors[i];
                m.Colors[i] = new Color32(c.r, c.g, 40, (byte)Mathf.Min(255, c.a * 3)); // the ground's dust lies on its foot only
            }
            for (int s = 0; s < seams; s++)
            {
                int at0 = s * sides / seams + sides;
                for (int r = 0; r < (s == 0 ? rows * 2 : rows - 1); r++)
                {
                    if (r == rows) at0 += sides / 2;
                    at0 += (int)(Th(seed + s, 90 + r) * 3f) - 1;
                    Gild(m, from + (r < rows ? r : rows * 2 - 1 - r) * sides + at0 % sides, 255);
                }
            }
            Gild(m, crown, 255);
        }

        static void Nuggets(RockMesh m, Vector3 at, float reach, int count, int seed)
        {
            for (int i = 0; i < count; i++)
            {
                int from = m.Verts.Count;
                m.Stone(at + Round(i * 2.4f + seed, reach * (0.9f + 0.4f * Th(seed, 20 + i))), 0.08f + 0.06f * Th(seed, 40 + i), seed + i, false, 5);
                for (int v = from; v < m.Verts.Count; v++) Gild(m, v, 255);
            }
        }

        // The corner colour's blue tells the rock shader: a little on rock that carries gold, full where the gold itself is.
        static void Gild(RockMesh m, int corner, byte gold) { var c = m.Colors[corner]; c.b = gold; m.Colors[corner] = c; }

        static Vector3 Round(float a, float r) { return new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r); }

        /// <summary>A bush heavy with berries.</summary>
        public static void BerryBush(MeshKit k, Vector3 at, float scale, int seed)
        {
            Bush(k, at, Th(seed, 1) * 360f, scale, seed, BerryLeaf);
            k.Push(at, Th(seed, 1) * 360f, scale);
            Puff(k, new Vector3(0f, 0.19f, 0f), new Vector3(0.33f, 0.26f, 0.33f), 9, 0.27f, Leaf.Berries, Leaf.Berries, Berry, 0.1f, 1f, seed + 5, 0.35f);
            k.Pop();
        }

        /// <summary>The thicket in the middle of a food site that nobody gathers yet.</summary>
        public static void BerryThicket(MeshKit k, Vector3 at, int seed)
        {
            for (int i = 0; i < 6; i++) BerryBush(k, at + Round(i * 1.26f + seed, i == 5 ? 0f : 0.85f), 1.5f + 0.5f * Th(seed, 60 + i), seed + i * 11);
        }

        /// <summary>The flag beside the tower soldiers start from: a tall pole with a brass ball in a heap of stones, and the cloth flying from it. The
        /// cloth sags a little and lies in soft folds, and its lower edge blows towards the player, who looks down on it.
        /// It is made of leaf cards, so the plants' shader waves it (<see cref="Flora"/>): fast at the pole, loose at the fly.</summary>
        public static void SpotFlag(MeshKit k)
        {
            for (int i = 0; i < 6; i++)
                k.Blob(Round(i * 1.26f, i == 5 ? 0.1f : 0.32f) + Vector3.up * (i == 5 ? 0.28f : 0.1f), new Vector3(0.25f, 0.19f + 0.05f * Th(i, 3), 0.22f), 6, 4, i % 3 == 1 ? Swatch.RockDark : Swatch.Stone, 0.3f, i);
            k.Cylinder(Vector3.zero, 0.09f, 0.06f, 5f, 6, Swatch.TimberDark, Swatch.TimberDark);
            k.Blob(new Vector3(0f, 5.08f, 0f), Vector3.one * 0.14f, 6, 4, Swatch.Brass);
            const int Along = 8, Up = 4;
            for (int i = 0; i < Along; i++)
                for (int j = 0; j < Up; j++)
                {
                    float u0 = i / (float)Along, u1 = (i + 1f) / Along, v0 = j / (float)Up, v1 = (j + 1f) / Up;
                    // Each card stands on the pole's side: a card's colour, and how loose it is, goes from its foot to its head.
                    k.Card(FlagAt(u0, v1), FlagAt(u1, v1), FlagAt(u1, v0), FlagAt(u0, v0), FlagOut(u0, v1), FlagOut(u1, v1), FlagOut(u1, v0), FlagOut(u0, v0),
                        new Rect(1f - v1, u0, v1 - v0, u1 - u0), Loose(u0), Loose(u1));
                }
        }

        // The cloth, from the pole (u 0) to the fly (1), and from its lower edge (v 0) to its upper one.
        static Vector3 FlagAt(float u, float v)
        {
            float lean = 0.62f * u, drop = (1f - v) * 1.6f, fold = 0.13f * u * Mathf.Sin(u * 7.5f - v * 1.3f);
            return new Vector3(0.05f + 2.4f * u, 4.85f - 0.24f * u * u - drop * Mathf.Cos(lean), fold - drop * Mathf.Sin(lean));
        }

        static Vector3 FlagOut(float u, float v)
        {
            return Vector3.Cross(FlagAt(u, v + 0.01f) - FlagAt(u, v - 0.01f), FlagAt(u + 0.01f, v) - FlagAt(u - 0.01f, v)).normalized;
        }

        // White under the plants' shader, which draws its leaves brighter than their sheet; at least 2, less is bark there.
        static Color32 Loose(float u) { return new Color32(183, 183, 183, (byte)Mathf.Max(2f, 255f * Mathf.Pow(u, 1.3f))); }

        /// <summary>The size of <see cref="FlagPicture"/>.</summary>
        public const int FlagPictureW = 128, FlagPictureH = 192;

        /// <summary>The cloth of a side's flag: its colour, hemmed and swallow-tailed, and in a round field the logo the side
        /// chose, in the logo's own colours (no logo: plain cloth). It lies on its side: its rows run from the pole to the fly.</summary>
        public static Color32[] FlagPicture(int side, string logo)
        {
            var px = new Color32[FlagPictureW * FlagPictureH];
            Color team = Swatches.ColorOf(Swatches.Team(side)), cream = new Color(0.96f, 0.9f, 0.74f);
            var own = FactionArt.Of(logo);
            var mark = logo == null ? null : WarTowns.Emblem(logo);
            int size = WarTowns.EmblemSize;
            for (int y = 0; y < FlagPictureH; y++)
                for (int x = 0; x < FlagPictureW; x++)
                {
                    int up = FlagPictureW - 1 - x, ex = y - 82 + size / 2, ey = up - FlagPictureW / 2 + size / 2;
                    float off = Mathf.Abs(up + 0.5f - FlagPictureW * 0.5f), r = new Vector2(ex + 0.5f - size * 0.5f, off).magnitude;
                    var c = team * (0.86f + 0.28f * Noise.Value(y * 0.05f, up * 0.07f, 71));
                    if (off > FlagPictureW * 0.5f - 7f || y < 7) c *= 0.7f; // the hem
                    if (mark != null && r < 57f)
                    {
                        c = Color.Lerp(own.Primary, cream, Mathf.Clamp01(r - 50f));
                        if (ex >= 0 && ex < size && ey >= 0 && ey < size) c = Color.Lerp(c, own.Secondary, mark[ey * size + ex].a / 255f);
                    }
                    c.a = y > FlagPictureH - 46 + off * 0.72f ? 0f : 1f;
                    px[y * FlagPictureW + x] = c;
                }
            return px;
        }
    }
}
