using UnityEngine;

namespace AgeOfVillages.View
{
    // What marks a place on the ground: dark rock with gold running through it at a gold site and bushes full of berries at
    // a food site (LandView places them).
    public static partial class PlaceholderModels
    {
        static readonly Leafage BerryLeaf = new Leafage(0x1E2E1A, 0x3A5429, 0x6E8745), Berry = new Leafage(0x8C1230, 0xE23650, 0xFF9A9C);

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

        // A body of rock with seams of gold: up at one of its corners, a little to and fro, over the crown and down the far side.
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
                for (int r = 0; r < rows * 2; r++)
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
    }
}
