using System.Collections.Generic;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>The trees that have a detailed model (<see cref="PlaceholderModels.GrandTree"/>).</summary>
    public enum TreeKind : byte
    {
        TallPine, Spruce, SnowPine, Pinyon, Juniper, ShorePine, Cottonwood, WindCottonwood, GoldCottonwood, WindGold,
        Maple, LiveOak, SwampCypress, Mesquite, Cypress,
    }

    /// <summary>
    /// Trees asked for, not yet drawn: a kit with a grove notes where each detailed tree stands instead of writing its
    /// cheap model (<see cref="Forest"/> then draws them all from a few shared meshes).
    /// </summary>
    public sealed class Grove
    {
        public struct Tree { public TreeKind Kind; public byte Variant; public Vector3 At; public float Yaw, Scale; }
        public const int Variants = 5;
        public readonly List<Tree> Trees = new List<Tree>();

        /// <summary>The same trees in squares of so many tiles, each with a number of its own.</summary>
        public Dictionary<int, Grove> Split(float tiles)
        {
            var parts = new Dictionary<int, Grove>();
            foreach (var t in Trees)
            {
                int key = (Mathf.FloorToInt(t.At.z / tiles) + 512) * 1024 + Mathf.FloorToInt(t.At.x / tiles) + 512;
                if (!parts.TryGetValue(key, out var g)) parts[key] = g = new Grove();
                g.Trees.Add(t);
            }
            return parts;
        }

        public void Add(TreeKind kind, Vector3 at, float yaw, float scale, int seed)
        {
            Trees.Add(new Tree { Kind = kind, Variant = (byte)((seed & 0x7fffffff) % Variants), At = at, Yaw = yaw, Scale = scale });
        }
    }

    /// <summary>
    /// Cinematic round: the detailed trees. A smooth trunk with a flared foot, curved limbs, and a crown of bent twig
    /// cards whose normals all point out of the crown, so it is lit as one soft shape. Level 2 is for the play view
    /// (about 1,500 triangles), level 1 the same tree with fewer, larger cards for far views and for shadows.
    /// </summary>
    public static partial class PlaceholderModels
    {
        /// <summary>One detailed tree at the kit's own place, at scale 1.</summary>
        public static void GrandTree(MeshKit k, TreeKind kind, int variant, int level)
        {
            int s = variant * 613 + (int)kind * 7907 + 5;
            float v = Th(s, 900);
            switch (kind)
            {
                case TreeKind.TallPine: Conifer(k, s, level, PineDull.Toward(Hue(0x73704A), v * 0.4f), BarkPine, 2.35f + 0.5f * v, 0.58f, 0.2f + 0.14f * Th(s, 901), 46, 0.1f, 0f, Leaf.PineTwig, 0f); break;
                case TreeKind.Spruce: Conifer(k, s, level, v > 0.5f ? SpruceBlue : SpruceGreen, BarkBrown, 2f + 0.5f * v, 0.6f, 0.1f, 46, 0.42f, 1f, Leaf.Bough, 0f); break;
                case TreeKind.SnowPine: Conifer(k, s, level, v > 0.5f ? SpruceBlue : SpruceGreen, BarkBrown, 2f + 0.5f * v, 0.6f, 0.09f, 42, 0.5f, 1f, Leaf.Bough, 0.62f); break;
                case TreeKind.Pinyon: Spread(k, s, level, PinyonGreen.Toward(Hue(0x77764C), v * 0.5f), BarkPine, 1.45f, 0.66f, 0.6f, 0.11f, 0.16f, Leaf.PineTwig, 5, 0.2f, 0f); break;
                case TreeKind.ShorePine: Spread(k, s, level, SeaPine, BarkBrown, 1.5f, 0.72f, 0.42f, 0.1f, 0.2f, Leaf.PineTwig, 5, 0.1f, 0.45f); break;
                case TreeKind.Juniper: Spread(k, s, level, JuniperGrey.Toward(Hue(0x8A8A62), v * 0.4f), BarkGrey, 1.25f, 0.56f, 0.85f, 0.12f, 0.12f, Leaf.FineTwig, 6, 0f, 0f, 0.22f); break;
                case TreeKind.Cottonwood: Spread(k, s, level, CottonGreen.Toward(Hue(0x8C8A4A), v * 0.4f), BarkPale, 1.85f, 0.72f, 0.8f, 0.1f, 0.08f, Leaf.LeafTwig, 6, 0.35f, 0f); break;
                case TreeKind.WindCottonwood: Spread(k, s, level, CottonGreen.Toward(Hue(0xA89C50), v * 0.5f), BarkPale, 1.8f, 0.72f, 0.75f, 0.1f, 0.08f, Leaf.LeafTwig, 6, 0.35f, 0.35f); break;
                case TreeKind.GoldCottonwood: Spread(k, s, level, Gold, BarkPale, 1.85f, 0.7f, 0.8f, 0.1f, 0.08f, Leaf.LeafTwig, 6, 0.4f, 0f); break;
                case TreeKind.WindGold: Spread(k, s, level, Gold, BarkPale, 1.8f, 0.7f, 0.75f, 0.1f, 0.08f, Leaf.LeafTwig, 6, 0.4f, 0.35f); break;
                case TreeKind.Maple: Spread(k, s, level, Burning, BarkBrown, 2.1f, 0.86f, 0.78f, 0.12f, 0.08f, Leaf.LeafTwig, 7, 0.1f, 0f); break;
                case TreeKind.LiveOak: Spread(k, s, level, OakLeaf.Toward(Hue(0x7A8050), v * 0.5f), BarkDark, 1.45f, 0.95f, 0.6f, 0.15f, 0.16f, Leaf.OakTwig, 7, 0.1f, 0f); break;
                case TreeKind.SwampCypress: Spread(k, s, level, SwampLeaf.Toward(Hue(v > 0.7f ? 0x9A7A36 : 0x5E7048), 0.2f + v * 0.4f), BarkGrey, 2.05f, 0.7f, 0.62f, 0.105f, 0.06f, Leaf.FineTwig, 6, 0.15f, 0f, 0.5f, true); break;
                case TreeKind.Mesquite: Spread(k, s, level, MesquiteLeaf.Toward(Hue(0x9C9660), v * 0.5f), BarkDark, 1.2f, 0.74f, 0.42f, 0.085f, 0.24f, Leaf.FineTwig, 5, 0.5f, 0f, 0.2f); break;
                case TreeKind.Cypress: Column(k, s, level); break;
            }
        }

        // Notes a detailed tree when the kit keeps a grove; false: write the cheap one.
        static bool Planted(MeshKit k, TreeKind kind, Vector3 at, float yaw, float scale, int seed)
        {
            if (!k.Planting) return false;
            k.Grove.Add(kind, at, yaw, scale, seed);
            return true;
        }

        // ---------------------------------------------------------------- Wood

        static readonly Color BarkPine = Hue(0x7C5E49);
        static readonly List<Vector4> curve = new List<Vector4>();

        // A smooth length of wood through its points (w the radius): rounded in steps, the bark running on from ring to ring.
        static void Wood(MeshKit k, Color bark, int sides, int steps, float light0, float light1, params Vector4[] at)
        {
            curve.Clear();
            for (int i = 0; i + 1 < at.Length; i++)
            {
                var p0 = at[Mathf.Max(0, i - 1)]; var p1 = at[i]; var p2 = at[i + 1]; var p3 = at[i + 2 < at.Length ? i + 2 : at.Length - 1];
                for (int j = 0; j < steps; j++)
                {
                    float t = j / (float)steps, t2 = t * t, t3 = t2 * t;
                    float a = -0.5f * t3 + t2 - 0.5f * t, b = 1.5f * t3 - 2.5f * t2 + 1f, c = -1.5f * t3 + 2f * t2 + 0.5f * t, d = 0.5f * t3 - 0.5f * t2;
                    curve.Add(new Vector4(p0.x * a + p1.x * b + p2.x * c + p3.x * d, p0.y * a + p1.y * b + p2.y * c + p3.y * d, p0.z * a + p1.z * b + p2.z * c + p3.z * d, Mathf.Max(0.003f, p0.w * a + p1.w * b + p2.w * c + p3.w * d)));
                }
            }
            curve.Add(at[at.Length - 1]);
            var cell = Flora.CellRect(Leaf.Bark);
            Vector3 u = Vector3.right;
            Vector3 lu = u, lw = Vector3.forward;
            float grain = 0f; bool back = false;
            for (int i = 0; i < curve.Count; i++)
            {
                Vector3 here = curve[i], next = curve[Mathf.Min(curve.Count - 1, i + 1)], last = curve[Mathf.Max(0, i - 1)];
                var along = (next - last).normalized;
                u = (u - along * Vector3.Dot(u, along)).normalized;
                if (u.sqrMagnitude < 0.5f) u = Vector3.Cross(along, Vector3.forward).normalized;
                var w = Vector3.Cross(along, u);
                if (i > 0)
                {
                    float r0 = curve[i - 1].w, r1 = curve[i].w, g0 = (i - 1f) / (curve.Count - 1), g1 = i / (curve.Count - 1f);
                    Color32 c0 = Tint(bark * Mathf.Lerp(light0, light1, g0), 0f), c1 = Tint(bark * Mathf.Lerp(light0, light1, g1), 0f);
                    // The bark runs along by the wood's own length, and turns back at the sheet's edge, so it never shows a seam.
                    float run = Mathf.Min(1f, (here - last).magnitude * 2.2f);
                    if (back ? grain - run < 0f : grain + run > 1f) back = !back;
                    float g = back ? Mathf.Max(0f, grain - run) : Mathf.Min(1f, grain + run);
                    for (int j = 0; j < sides; j++)
                    {
                        float a0 = Mathf.PI * 2f * j / sides, a1 = Mathf.PI * 2f * (j + 1) / sides;
                        Vector3 n00 = lu * Mathf.Cos(a0) + lw * Mathf.Sin(a0), n01 = lu * Mathf.Cos(a1) + lw * Mathf.Sin(a1);
                        Vector3 n10 = u * Mathf.Cos(a0) + w * Mathf.Sin(a0), n11 = u * Mathf.Cos(a1) + w * Mathf.Sin(a1);
                        var strip = new Rect(cell.x + cell.width * j / sides, cell.y + cell.height * grain, cell.width / sides, cell.height * (g - grain));
                        k.Card(last + n00 * r0, here + n10 * r1, here + n11 * r1, last + n01 * r0, n00, n10, n11, n01, strip, c0, c1);
                    }
                    grain = g;
                }
                lu = u; lw = w;
            }
        }

        // ---------------------------------------------------------------- Twigs

        // What a crown is lit as: one soft shape round a middle.
        struct CrownShape
        {
            public Vector3 Mid; public Vector3 Size;
            public Vector3 Normal(Vector3 p, Vector3 dir)
            {
                var d = p - Mid;
                d = new Vector3(d.x / Size.x, d.y / Size.y, d.z / Size.z);
                return (d + dir * 0.35f + Vector3.up * 0.3f).normalized;
            }
            /// <summary>0 in the middle, 1 at the rim.</summary>
            public float Out(Vector3 p)
            {
                var d = p - Mid;
                return Mathf.Clamp01(new Vector3(d.x / Size.x, d.y / Size.y, d.z / Size.z).magnitude);
            }
        }

        // A twig card from its root along dir, bent down (droop) over its length, its flat side towards face.
        static void Twig(MeshKit k, in CrownShape crown, Vector3 root, Vector3 dir, Vector3 face, float len, float wide, float droop, int segs, Rect cell, in Leafage leaves, float lit, float sway)
        {
            var side = Vector3.Cross(dir, face).normalized * (wide * 0.5f);
            var p = root; var d = dir;
            float step = len / segs;
            for (int i = 0; i < segs; i++)
            {
                float v0 = i / (float)segs, v1 = (i + 1f) / segs;
                var q = p + d * step;
                // Dark where the twig leaves the limb, lighter towards the rim and the top of the crown.
                Color32 c0 = Tint(leaves.At(lit + Shade(crown, p)), sway * (0.25f + 0.75f * v0)), c1 = Tint(leaves.At(lit + Shade(crown, q)), sway * (0.25f + 0.75f * v1));
                var n0 = crown.Normal(p, d); var n1 = crown.Normal(q, d);
                k.Card(p - side, q - side, q + side, p + side, (n0 * 2f - side / wide).normalized, (n1 * 2f - side / wide).normalized, (n1 * 2f + side / wide).normalized, (n0 * 2f + side / wide).normalized,
                    new Rect(cell.x, cell.y + cell.height * v0, cell.width, cell.height / segs), c0, c1);
                p = q;
                d = (d - Vector3.up * (droop / segs)).normalized;
            }
        }

        static float Shade(in CrownShape crown, Vector3 p)
        {
            float rim = crown.Out(p), high = Mathf.Clamp((p.y - crown.Mid.y) / crown.Size.y, -1f, 1f);
            return (rim - 0.6f) * 0.75f + high * 0.2f;
        }

        // ---------------------------------------------------------------- Conifers

        /// <summary>
        /// A pine or spruce. cone 0: a ragged pine, widest low in its crown, the sky between its boughs; 1: a full cone.
        /// clear is the bare part of the trunk, droop how far the boughs hang, snow how many carry some.
        /// </summary>
        static void Conifer(MeshKit k, int seed, int level, in Leafage leaves, Color bark, float tall, float wide, float clear, int boughs, float droop, float cone, Leaf leaf, float snow)
        {
            bool near = level >= 2;
            float lean = Ts(seed, 3) * 0.08f, bow = Ts(seed, 5) * 0.07f, r = 0.052f + 0.014f * Th(seed, 6);
            Wood(k, bark, near ? 10 : 5, near ? 2 : 1, 0.55f, 0.9f,
                P(0f, -0.06f, 0f, r * 1.6f), P(0f, 0.1f, 0f, r * 1.08f), P(bow, tall * 0.3f, bow * 0.4f, r * 0.8f), P(lean * 0.6f + bow, tall * 0.65f, 0f, r * 0.4f), P(lean, tall * 0.98f, 0f, 0.008f));
            var cell = Flora.CellRect(leaf);
            float foot = clear * tall;
            var crown = new CrownShape { Mid = new Vector3(lean * 0.5f + bow * 0.5f, foot + (tall - foot) * 0.36f, 0f), Size = new Vector3(wide, (tall - foot) * 0.64f, wide) };
            for (int i = 0; i < boughs; i++)
            {
                float u = (i + 0.5f * Th(seed, 10 + i)) / boughs;
                if (cone < 0.5f && u < 0.8f && Th(seed, 60 + i) < 0.12f) continue; // a bough the wind took
                float y = Mathf.Lerp(foot, tall * 0.95f, cone > 0.5f ? Mathf.Pow(u, 0.88f) : u);
                float shape = cone > 0.5f ? Mathf.Lerp(1f, 0.16f, Mathf.Pow(u, 0.9f)) : u < 0.25f ? Mathf.Lerp(0.6f, 1f, u * 4f) : Mathf.Lerp(1f, 0.2f, (u - 0.25f) / 0.75f);
                float len = wide * shape * Mathf.Lerp(0.62f, 1.22f, Th(seed, 110 + i));
                float a = i * 2.39996f + Ts(seed, 160 + i) * 0.5f + seed;
                float t = y / tall;
                var stem = new Vector3((t < 0.65f ? Mathf.Lerp(0f, lean * 0.6f + bow, t / 0.65f) : Mathf.Lerp(lean * 0.6f + bow, lean, (t - 0.65f) / 0.35f)), y, 0f);
                // Low boughs hang, high ones reach up.
                float rise = Mathf.Lerp(-droop * 0.6f, 0.75f, u * u) + Ts(seed, 210 + i) * 0.14f;
                var dir = new Vector3(Mathf.Cos(a), rise, Mathf.Sin(a)).normalized;
                var side = Vector3.Cross(Vector3.up, dir).normalized;
                var face = Vector3.Cross(dir, side);
                float lit = 0.42f + 0.16f * u + Ts(seed, 260 + i) * 0.1f, sway = 0.14f + 0.4f * u;
                float w = len * (cone > 0.5f ? 0.95f : 0.82f);
                if (!near)
                {
                    Twig(k, crown, stem, dir, face, len * 1.04f, w * 1.12f, droop * 0.4f, 1, cell, leaves, lit, sway);
                    if (i % 2 == 0) Twig(k, crown, stem, dir, side, len, w * 0.7f, droop * 0.4f, 1, cell, leaves, lit - 0.06f, sway);
                    if (Th(seed, 310 + i) < snow) SnowOn(k, crown, stem, dir, face, len, w, droop, 1, cell);
                    continue;
                }
                if (u < 0.75f) Wood(k, bark * 0.8f, 3, 1, 0.75f, 0.9f, P(stem, r * 0.3f * (1.1f - u)), P(stem + dir * (len * 0.6f), 0.004f));
                Twig(k, crown, stem + dir * (len * 0.06f), dir, face, len * 0.95f, w, droop * 0.7f, 3, cell, leaves, lit, sway);
                Twig(k, crown, stem + dir * (len * 0.1f), dir, (side + face * 0.35f).normalized, len * 0.86f, w * 0.62f, droop * 0.6f, 2, cell, leaves, lit - 0.07f, sway);
                for (int j = -1; j <= 1; j += 2)
                {
                    float from = 0.28f + 0.2f * Th(seed, 360 + i * 2 + j), off = 0.75f + 0.3f * Th(seed, 460 + i * 2 + j);
                    var d = (dir + side * (off * j) + Vector3.up * (Ts(seed, 560 + i * 2 + j) * 0.22f)).normalized;
                    Twig(k, crown, stem + dir * (len * from) - Vector3.up * (droop * 0.1f * len), d, (face + dir * (0.3f * j)).normalized, len * 0.6f, w * 0.52f, droop * 0.7f, 2, cell, leaves, lit + 0.03f * j, sway);
                }
                if (Th(seed, 310 + i) < snow) SnowOn(k, crown, stem, dir, face, len, w, droop, 3, cell);
            }
            // The leader.
            var top = new Vector3(lean, tall * 0.88f, 0f);
            for (int i = 0; i < (near ? 4 : 2); i++)
            {
                float a = seed + i * (near ? 0.8f : 1.6f);
                Twig(k, crown, top, (Vector3.up + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.1f).normalized, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), tall * 0.15f, 0.13f, 0f, 1, cell, leaves, 0.55f, 0.55f);
            }
        }

        static readonly Leafage Snowed = new Leafage(0xB9C7DA, 0xE4EBF4, 0xF8FAFD);

        static void SnowOn(MeshKit k, in CrownShape crown, Vector3 stem, Vector3 dir, Vector3 face, float len, float w, float droop, int segs, Rect cell)
        {
            Twig(k, crown, stem + face * 0.022f + dir * (len * 0.1f), dir, face, len * 0.82f, w * 0.78f, droop * 0.7f, segs, cell, Snowed, 0.6f, 0.2f);
        }

        // ---------------------------------------------------------------- Spreading crowns

        /// <summary>
        /// A tree that forks: limbs that part again, every end in a burst of twigs. tall and wide are its shape at scale
        /// 1, deep how tall its crown is for its width, twist how crooked the wood, airy how much sky shows between the
        /// bursts, blow how far the wind has bent it, fork where the first limbs leave (share of the height).
        /// </summary>
        static void Spread(MeshKit k, int seed, int level, in Leafage leaves, Color bark, float tall, float wide, float deep, float thick, float twist, Leaf leaf, int limbs, float airy, float blow, float fork = 0.34f, bool moss = false)
        {
            bool near = level >= 2;
            float start = Th(seed, 8) * 6.28f, lean = Ts(seed, 1) * 0.1f;
            fork *= tall * (0.85f + 0.3f * Th(seed, 3));
            float crownH = wide * deep;
            var crown = new CrownShape { Mid = new Vector3(lean + blow * 0.42f, tall - crownH * 0.95f, 0f), Size = new Vector3(wide, crownH, wide) };
            var knee = new Vector3(Ts(seed, 2) * twist, fork * 0.5f, Ts(seed, 5) * twist);
            var split = new Vector3(lean * 0.6f + blow * 0.12f, fork, Ts(seed, 6) * twist * 0.6f);
            Wood(k, bark, near ? 10 : 5, near ? 3 : 1, 0.6f, 0.95f, P(0f, -0.04f, 0f, thick * (moss ? 1.9f : 1.4f)), P(knee * 0.25f + Vector3.up * 0.12f, thick * (moss ? 1.25f : 1.02f)), P(knee, thick * 0.9f), P(split, thick * 0.78f));
            if (near) // the roots
                for (int i = 0; i < 4; i++)
                {
                    float a = start + i * 1.57f + Ts(seed, 620 + i) * 0.4f;
                    var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Wood(k, bark, 4, 1, 0.75f, 0.55f, P(o * (thick * 0.6f) + Vector3.up * 0.1f, thick * 0.34f), P(o * (thick * 1.5f) + Vector3.up * 0.012f, thick * 0.2f), P(o * (thick * 2.5f) - Vector3.up * 0.03f, 0.008f));
                }
            var cell = Flora.CellRect(leaf);
            for (int i = 0; i <= limbs; i++)
            {
                bool mast = i == limbs;
                float a = start + (i + Ts(seed, 10 + i) * 0.3f) * Mathf.PI * 2f / limbs;
                float reach = mast ? wide * 0.12f : wide * (0.5f + 0.16f * Th(seed, 20 + i)), up = mast ? 0.55f : Mathf.Lerp(-0.5f, 0.35f, Th(seed, 30 + i));
                var end = crown.Mid + new Vector3(Mathf.Cos(a) * reach, crownH * up, Mathf.Sin(a) * reach);
                var root = Vector3.Lerp(knee, split, mast ? 1f : 0.6f + 0.4f * Th(seed, 40 + i));
                var mid = Vector3.Lerp(root, end, 0.5f) + new Vector3(Ts(seed, 50 + i) * twist, -0.05f * tall, Ts(seed, 60 + i) * twist);
                float r = thick * (0.42f + 0.12f * Th(seed, 70 + i));
                Wood(k, bark, near ? 6 : 3, near ? 2 : 1, 0.85f, 0.95f, P(root, r), P(mid, r * 0.66f), P(end, r * 0.26f));
                Burst(k, crown, end, wide * (mast ? 0.56f : 0.4f), near ? (mast ? 34 : 19) : (mast ? 10 : 6), near, cell, leaves, airy, seed + i * 131, deep);
                int forks = near ? 2 : 1;
                for (int j = 0; j < 2; j++)
                {
                    float b = a + (mast ? j * Mathf.PI : j == 0 ? 0.62f : -0.62f) + Ts(seed, 80 + i * 2 + j) * 0.3f, far = mast ? wide * 0.42f : wide * (0.68f + 0.14f * Th(seed, 100 + i * 2 + j));
                    var tip = crown.Mid + new Vector3(Mathf.Cos(b) * far, crownH * (up + Ts(seed, 120 + i * 2 + j) * 0.42f + 0.05f), Mathf.Sin(b) * far);
                    if (j < forks) Wood(k, bark, 3, 1, 0.9f, 0.9f, P(mid, r * 0.5f), P(Vector3.Lerp(mid, tip, 0.55f) + Vector3.up * 0.03f, r * 0.3f), P(tip, 0.005f));
                    Burst(k, crown, tip, wide * 0.36f, near ? 14 : 5, near, cell, leaves, airy, seed + i * 131 + j * 17 + 7, deep);
                    if (moss && Th(seed, 140 + i * 2 + j) < 0.75f)
                    {
                        var face = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b));
                        var hang = Flora.CellRect(Leaf.Moss);
                        for (int m = 0; m < (near ? 2 : 1); m++)
                        {
                            var across = m == 0 ? new Vector3(-face.z, 0f, face.x) : face;
                            var s = across * (wide * 0.2f); var p = tip - face * (wide * 0.1f); var down = Vector3.down * (0.3f + 0.2f * Th(seed, 160 + i));
                            var col = new Leafage(0x565A44, 0x84886A, 0xAEB08E);
                            var n = (face + Vector3.up * 0.4f).normalized;
                            k.Card(p + down - s, p - s, p + s, p + down + s, n, n, n, n, hang, Tint(col.At(0.6f), 0.9f), Tint(col.At(0.35f), 0.2f));
                        }
                    }
                }
            }
        }

        // Twigs all round the end of a limb, longest outwards and upwards.
        static void Burst(MeshKit k, in CrownShape crown, Vector3 c, float size, int twigs, bool near, Rect cell, in Leafage leaves, float airy, int seed, float deep)
        {
            twigs = Mathf.RoundToInt(twigs * (1f - airy * 0.35f));
            var away = c - crown.Mid;
            away = new Vector3(away.x, away.y * 0.6f, away.z).normalized;
            for (int i = 0; i < twigs; i++)
            {
                float y = Mathf.Lerp(-0.5f, 1f, (i + 0.5f) / twigs), a = i * 2.39996f + seed * 1.3f + Ts(seed, 700 + i) * 0.4f, flat = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                var dir = (new Vector3(Mathf.Cos(a) * flat, y * Mathf.Lerp(0.5f, 1f, deep), Mathf.Sin(a) * flat) + away * 0.45f).normalized;
                // Not a rosette: each twig starts somewhere in the clump and goes its own way.
                var from = c + new Vector3(dir.x, dir.y * 0.8f, dir.z) * (size * (0.1f + 0.5f * Th(seed, 920 + i)));
                dir = (dir + new Vector3(Ts(seed, 940 + i), Ts(seed, 960 + i) * 0.6f, Ts(seed, 980 + i)) * 0.8f).normalized;
                // Its face to the light and the sky rather than edge on.
                var face = (Vector3.up * 1.1f + new Vector3(Ts(seed, 740 + i), Ts(seed, 780 + i) * 0.5f, Ts(seed, 820 + i)) * 1.1f + away * 0.4f);
                face = (face - dir * Vector3.Dot(face, dir)).normalized;
                float l = size * 0.82f * (0.75f + 0.5f * Th(seed, 860 + i)) * (near ? 1f : 1.3f);
                Twig(k, crown, from - dir * (l * 0.3f), dir, face, l, l * (near ? 0.86f : 1f), 0.35f, near ? 2 : 1, cell, leaves, 0.46f + Ts(seed, 890 + i) * 0.2f, 0.5f);
            }
        }

        // ---------------------------------------------------------------- A tended cypress

        static void Column(MeshKit k, int seed, int level)
        {
            bool near = level >= 2;
            float tall = 2.1f + 0.35f * Th(seed, 1), wide = 0.27f + 0.05f * Th(seed, 2);
            Wood(k, BarkBrown, near ? 8 : 4, 1, 0.6f, 0.9f, P(0f, -0.04f, 0f, 0.11f), P(0f, 0.12f, 0f, 0.07f), P(0f, tall * 0.8f, 0f, 0.015f));
            var crown = new CrownShape { Mid = new Vector3(0f, tall * 0.48f, 0f), Size = new Vector3(wide, tall * 0.5f, wide) };
            var cell = Flora.CellRect(Leaf.FineTwig);
            int n = near ? 240 : 64;
            for (int i = 0; i < n; i++)
            {
                float u = (i + Th(seed, 10 + i)) / n, a = i * 2.39996f, shape = Mathf.Sin(Mathf.PI * Mathf.Pow(0.1f + 0.86f * u, 0.62f));
                var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var root = o * (wide * shape * 0.55f) + Vector3.up * Mathf.Lerp(0.12f, tall * 0.9f, u);
                var dir = (o * 0.42f + Vector3.up).normalized;
                var face = (o + new Vector3(-o.z, 0f, o.x) * Ts(seed, 300 + i) * 0.7f).normalized;
                float l = (near ? 0.26f : 0.4f) * (0.8f + 0.4f * Th(seed, 600 + i));
                Twig(k, crown, root, dir, face, l, l * 0.8f, 0f, near ? 2 : 1, cell, CypressGreen, 0.45f + Ts(seed, 850 + i) * 0.12f, 0.2f + 0.3f * u);
            }
        }
    }
}
