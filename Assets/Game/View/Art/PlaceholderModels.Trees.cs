using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Art round, plants: the trees. Each is a bent trunk and real branches (rounded, with bark) under clumps of leaf
    /// cards from <see cref="Flora"/>'s sheet: dark inside and below, light on the sunny top, gaps between the clumps.
    /// Cards lean towards the game's one camera heading, so few of them cover much. Written into the caller's kit at
    /// one tile's place, so a map still merges its woods into a few meshes and each tree stays its tile's own.
    /// </summary>
    public static partial class PlaceholderModels
    {
        /// <summary>The colours a crown runs through, from its inside to its sunlit top.</summary>
        public struct Leafage
        {
            public Color Dark, Mid, Light;
            public Leafage(int dark, int mid, int light) { Dark = Hue(dark); Mid = Hue(mid); Light = Hue(light); }

            /// <summary>From a swatch for the shade to one for the light (the older plants name their colours so).</summary>
            public static Leafage Of(Swatch shade, Swatch light)
            {
                var a = Swatches.ColorOf(shade); var b = Swatches.ColorOf(light);
                return new Leafage { Dark = a * 0.55f, Mid = Color.Lerp(a, b, 0.4f), Light = b * 1.08f };
            }

            public Color At(float t)
            {
                t = Mathf.Clamp01(t);
                return t < 0.5f ? Color.Lerp(Dark, Mid, t * 2f) : Color.Lerp(Mid, Light, t * 2f - 1f);
            }

            /// <summary>The same crown pulled towards another colour: no two trees of a kind are one green.</summary>
            public Leafage Toward(Color c, float share)
            {
                var l = this;
                l.Dark = Color.Lerp(Dark, c * 0.5f, share); l.Mid = Color.Lerp(Mid, c, share); l.Light = Color.Lerp(Light, c * 1.12f, share);
                return l;
            }
        }

        public static readonly Leafage
            SpruceGreen = new Leafage(0x252F22, 0x4B5A39, 0x858E57),
            SpruceBlue = new Leafage(0x242F2A, 0x4A5C4F, 0x82927A),
            PinyonGreen = new Leafage(0x2F3829, 0x5E6A49, 0x979A6C),
            PineDull = new Leafage(0x2B3426, 0x55613F, 0x8B9061),
            JuniperGrey = new Leafage(0x39422F, 0x6E7A5C, 0xA6AA86),
            MesquiteLeaf = new Leafage(0x46532B, 0x869049, 0xC2C274),
            OakLeaf = new Leafage(0x2E3823, 0x5B673A, 0x949758),
            CottonGreen = new Leafage(0x39432A, 0x6F7A42, 0xA8A862),
            Gold = new Leafage(0x6E481C, 0xBF8A34, 0xE3BF60),
            Burning = new Leafage(0x75280F, 0xCF5A1B, 0xF59A3C),
            Rust = new Leafage(0x511D12, 0x98381C, 0xCC6A34),
            SwampLeaf = new Leafage(0x27321F, 0x4E6038, 0x838F55),
            SeaPine = new Leafage(0x26382B, 0x506A48, 0x8FA06A),
            CypressGreen = new Leafage(0x1F3021, 0x44603A, 0x7F9355),
            SageGrey = new Leafage(0x585C44, 0x8E9070, 0xBFBC98),
            Straw = new Leafage(0x75653A, 0xB59F5E, 0xE0CB8A),
            FernGreen = new Leafage(0x323F22, 0x62743A, 0x98A05C),
            GreenGrass = new Leafage(0x4B5A2A, 0x8E9A4C, 0xC9CB7E),
            SwampGrass = new Leafage(0x2F3F24, 0x667A41, 0xA3AD62),
            SeaGrass = new Leafage(0x55623E, 0x98A267, 0xD6D39B),
            FrostGrass = new Leafage(0x7C7560, 0xBDB59B, 0xEDEBE2),
            FrostFern = new Leafage(0x4A5A40, 0x8E9C78, 0xE4E9DE),
            AshGrass = new Leafage(0x4A443E, 0x80776C, 0xB5AB9C),
            Magenta = new Leafage(0x7E1F4B, 0xCE4380, 0xF391B8),
            DryLitter = new Leafage(0x66502F, 0x927650, 0xB89C70),
            GoldLitter = new Leafage(0x7A5220, 0xB98432, 0xE6B651),
            SpruceLitter = new Leafage(0x4A3A2A, 0x6F5A41, 0x9A8468),
            SwampLitter = new Leafage(0x2E2A1B, 0x574B2C, 0x857243),
            CinderLitter = new Leafage(0x2A2522, 0x4A423C, 0x7A6E64);

        static readonly Color
            BarkBrown = Hue(0x7A5B42), BarkGrey = Hue(0x9C8E7C), BarkRed = Hue(0x94603F), BarkPale = Hue(0xC9BBA2), BarkDark = Hue(0x56412F),
            BarkChar = Hue(0x3A3330), White = Hue(0xF1F5FA);

        static Color Hue(int v) { return new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f, 1f); }

        static float Th(int seed, int i) { return Noise.Hash(seed, i, 7900); }
        static float Ts(int seed, int i) { return Noise.Hash(seed, i, 7900) * 2f - 1f; }

        // A card's corner: its colour, and in a how far the wind moves it.
        static Color32 Tint(Color c, float sway) { c.a = sway; return c; }

        // ---------------------------------------------------------------- Parts

        /// <summary>A rounded, tapering length of wood from a to b.</summary>
        static void Stave(MeshKit k, Vector3 a, Vector3 b, float ra, float rb, int sides, Color foot, Color head)
        {
            var axis = b - a;
            if (axis.sqrMagnitude < 1e-8f) return;
            axis.Normalize();
            var u = Vector3.Cross(axis, Mathf.Abs(axis.z) < 0.9f ? Vector3.forward : Vector3.right).normalized;
            var w = Vector3.Cross(axis, u);
            var cell = Flora.CellRect(Leaf.Bark);
            for (int i = 0; i < sides; i++)
            {
                float a0 = Mathf.PI * 2f * i / sides, a1 = Mathf.PI * 2f * (i + 1) / sides;
                var n0 = u * Mathf.Cos(a0) + w * Mathf.Sin(a0);
                var n1 = u * Mathf.Cos(a1) + w * Mathf.Sin(a1);
                var strip = new Rect(cell.x + cell.width * i / sides, cell.y, cell.width / sides, cell.height);
                k.Card(a + n0 * ra, b + n0 * rb, b + n1 * rb, a + n1 * ra, n0, n0, n1, n1, strip, Tint(foot, 0f), Tint(head, 0f));
            }
        }

        /// <summary>A trunk through its points, each with its own thickness (w), darker at the foot.</summary>
        static void Bole(MeshKit k, Color bark, int sides, params Vector4[] at)
        {
            for (int i = 0; i + 1 < at.Length; i++)
            {
                float u = i / (float)(at.Length - 1), v = (i + 1) / (float)(at.Length - 1);
                Stave(k, at[i], at[i + 1], at[i].w, at[i + 1].w, sides, bark * Mathf.Lerp(0.62f, 1f, u), bark * Mathf.Lerp(0.62f, 1f, v));
            }
        }

        static Vector4 P(float x, float y, float z, float r) { return new Vector4(x, y, z, r); }
        static Vector4 P(Vector3 p, float r) { return new Vector4(p.x, p.y, p.z, r); }

        static int Ring(int high) { return Flora.Detail == 0 ? 3 : high; }

        /// <summary>
        /// A clump of a crown: cards set over an ellipsoid, each facing out and up. light0 to light1 is where the clump
        /// lies between the crown's dark inside and its sunlit top.
        /// </summary>
        static void Puff(MeshKit k, Vector3 c, Vector3 radii, int cards, float size, Leaf one, Leaf two, in Leafage leaves, float light0, float light1, int seed, float sway = 0.5f)
        {
            int detail = Flora.Detail;
            if (detail == 0) { cards = Mathf.Max(2, Mathf.RoundToInt(cards * 0.4f)); size *= 1.42f; }
            else if (detail == 1) { cards = Mathf.Max(3, Mathf.RoundToInt(cards * 0.72f)); size *= 1.14f; }
            var eye = k.Inward(new Vector3(0f, 0.82f, -0.57f));
            var sun = k.Inward(new Vector3(-0.73f, 0.52f, -0.45f));
            for (int i = 0; i < cards; i++)
            {
                // Round the clump by the golden angle, from its underside to its top.
                float y = Mathf.Lerp(-0.55f, 1f, (i + 0.5f) / cards), a = i * 2.39996f + seed * 1.7f + Ts(seed, i) * 0.5f;
                float flat = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                var dir = new Vector3(Mathf.Cos(a) * flat, y, Mathf.Sin(a) * flat);
                float deep = 0.62f + 0.42f * Th(seed, 40 + i);
                var p = c + new Vector3(dir.x * radii.x, dir.y * radii.y, dir.z * radii.z) * deep;
                var face = (dir * 0.55f + eye * 0.75f + new Vector3(Ts(seed, 80 + i), Ts(seed, 120 + i) * 0.5f, Ts(seed, 160 + i)) * 0.4f).normalized;
                float roll = Th(seed, 200 + i) * Mathf.PI * 2f;
                var u = Vector3.Cross(face, Mathf.Abs(face.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
                var v = Vector3.Cross(u, face);
                float s = size * (0.75f + 0.5f * Th(seed, 240 + i)) * 0.5f;
                var right = (u * Mathf.Cos(roll) + v * Mathf.Sin(roll)) * s;
                var up = (v * Mathf.Cos(roll) - u * Mathf.Sin(roll)) * s;
                // In the light: high up, on the sun's side, on the outside.
                float lit = Mathf.Lerp(light0, light1, 0.5f + 0.5f * (dir.y * 0.62f + Vector3.Dot(dir, sun) * 0.38f)) + (deep - 0.85f) * 0.5f + Ts(seed, 280 + i) * 0.1f;
                var col = leaves.At(lit);
                var bulge = dir * 0.8f + Vector3.up * 0.35f;
                Vector3 r1 = right / s * 0.3f, u1 = up / s * 0.3f;
                k.Card(p - right - up, p - right + up, p + right + up, p + right - up,
                    bulge - r1 - u1, bulge - r1 + u1, bulge + r1 + u1, bulge + r1 - u1,
                    Flora.CellRect(i % 3 == 2 ? two : one), Tint(col * 0.93f, sway), Tint(col, sway));
            }
        }

        // ---------------------------------------------------------------- Broad crowns

        /// <summary>
        /// A broadleaf: a bent trunk that forks into limbs, each carrying a clump, and one on top. tall and wide are its
        /// shape at scale 1, airy (0 to 1) how much sky shows between the clumps, blow pushes the crown downwind.
        /// </summary>
        public static void Broadleaf(MeshKit k, Vector3 at, float yaw, float scale, int seed, in Leafage leaves, Color bark, float tall, float wide, float airy, Leaf one, Leaf two, float blow = 0f, float thick = 1f)
        {
            k.Push(at, yaw, scale);
            float lean = Ts(seed, 1) * 0.13f + blow * 0.3f, bend = Ts(seed, 2) * 0.09f;
            float fork = tall * (0.36f + 0.1f * Th(seed, 3));
            float r = 0.085f * thick * (0.85f + 0.3f * Th(seed, 4));
            var knee = new Vector3(bend, fork * 0.5f, Ts(seed, 5) * 0.05f);
            var top = new Vector3(lean, fork, Ts(seed, 6) * 0.05f);
            Bole(k, bark, Ring(6), P(0f, -0.03f, 0f, r * 1.75f), P(bend * 0.3f, 0.12f, 0f, r * 1.05f), P(knee, r * 0.9f), P(top, r * 0.78f));
            int limbs = Flora.Detail == 0 ? 3 : 4 + (Th(seed, 7) > 0.5f ? 1 : 0);
            float start = Th(seed, 8) * 6.28f;
            for (int i = 0; i <= limbs; i++)
            {
                bool crown = i == limbs;
                float a = start + (i + Ts(seed, 10 + i) * 0.28f) * Mathf.PI * 2f / limbs;
                float reach = crown ? 0.06f : wide * (0.42f + 0.22f * Th(seed, 20 + i));
                float h = crown ? tall * 0.86f : tall * (0.56f + 0.2f * Th(seed, 30 + i));
                var c = new Vector3(lean + Mathf.Cos(a) * reach + blow * h * 0.35f, h, Mathf.Sin(a) * reach);
                var root = Vector3.Lerp(knee, top, crown ? 1f : 0.55f + 0.45f * Th(seed, 35 + i));
                var mid = Vector3.Lerp(root, c, 0.55f) + new Vector3(0f, -0.04f * tall, 0f);
                Stave(k, root, mid, r * 0.55f, r * 0.36f, 3, bark * 0.95f, bark);
                if (Flora.Detail > 0) Stave(k, mid, c + Vector3.up * 0.03f, r * 0.36f, r * 0.16f, 3, bark, bark * 0.85f);
                float pr = wide * (crown ? 0.42f : 0.36f) * (0.8f + 0.42f * Th(seed, 45 + i)) * (1f - airy * 0.18f);
                int cards = Mathf.RoundToInt((crown ? 19f : 16f) * (1f - airy * 0.4f));
                Puff(k, c, new Vector3(pr, pr * 0.74f, pr), cards, pr * 1.12f, one, two, leaves, crown ? 0.12f : -0.06f, crown ? 1.12f : 0.94f, seed + i * 31);
            }
            k.Pop();
        }

        /// <summary>The same cottonwood with its leaves named by swatch.</summary>
        public static void Cottonwood(MeshKit k, Vector3 at, float yaw, float scale, int seed, Swatch leaf, Swatch leafTop, float lean = 0f)
        {
            var leaves = leafTop == Swatch.Hay || leaf == Swatch.Crop ? Gold : CottonGreen.Toward(Swatches.ColorOf(leafTop), 0.35f);
            Cottonwood(k, at, yaw, scale, seed, leaves, lean);
        }

        /// <summary>A cottonwood: a pale forked trunk under big loose crowns. lean pushes it downwind.</summary>
        public static void Cottonwood(MeshKit k, Vector3 at, float yaw, float scale, int seed, in Leafage leaves, float lean = 0f)
        {
            if (Planted(k, leaves.Mid.r > leaves.Mid.g * 1.2f ? (lean > 0f ? TreeKind.WindGold : TreeKind.GoldCottonwood) : lean > 0f ? TreeKind.WindCottonwood : TreeKind.Cottonwood, at, yaw, scale, seed)) return;
            Broadleaf(k, at, yaw, scale, seed, leaves, BarkPale, 1.62f, 0.66f, 0.35f, Leaf.Broad, Leaf.BroadThin, lean);
        }

        /// <summary>A great maple in autumn: a straight strong trunk, wide tiers of burning leaves.</summary>
        public static void Maple(MeshKit k, Vector3 at, float yaw, float scale, int seed, in Leafage leaves)
        {
            if (Planted(k, TreeKind.Maple, at, yaw, scale, seed)) return;
            Broadleaf(k, at, yaw, scale, seed, leaves, BarkBrown, 1.78f, 0.76f, 0.2f, Leaf.Broad, Leaf.BroadThin, 0f, 1.15f);
        }

        /// <summary>A live oak: a thick low trunk, long limbs, a wide dark spread.</summary>
        public static void LiveOak(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            if (Planted(k, TreeKind.LiveOak, at, yaw, scale, seed)) return;
            Broadleaf(k, at, yaw, scale, seed, OakLeaf.Toward(Hue(0x7F8A4A), Th(seed, 90) * 0.5f), BarkDark, 1.22f, 0.84f, 0.1f, Leaf.Oak, Leaf.Oak, 0f, 1.5f);
        }

        /// <summary>A mesquite: several thin crooked stems and a feathery crown you can see through; dead: the bare grey bush.</summary>
        public static void Mesquite(MeshKit k, Vector3 at, float yaw, float scale, int seed, bool dead)
        {
            if (!dead && Planted(k, TreeKind.Mesquite, at, yaw, scale, seed)) return;
            if (dead) { Bare(k, at, yaw, scale * 0.8f, seed, BarkGrey, 1f, 0.5f, 0f); return; }
            k.Push(at, yaw, scale);
            var leaves = MesquiteLeaf.Toward(Hue(0xA9A060), Th(seed, 90) * 0.5f);
            int stems = Flora.Detail == 0 ? 2 : 3;
            float start = Th(seed, 8) * 6.28f;
            for (int i = 0; i < stems; i++)
            {
                float a = start + (i + Ts(seed, 10 + i) * 0.25f) * Mathf.PI * 2f / stems, h = 0.82f + 0.35f * Th(seed, 14 + i), d = 0.34f + 0.14f * Th(seed, 18 + i);
                var knee = new Vector3(Mathf.Cos(a) * d * 0.35f, h * 0.42f, Mathf.Sin(a) * d * 0.35f);
                var c = new Vector3(Mathf.Cos(a) * d, h, Mathf.Sin(a) * d);
                Bole(k, BarkDark, Ring(4), P(Mathf.Cos(a) * 0.03f, -0.02f, Mathf.Sin(a) * 0.03f, 0.06f), P(knee, 0.042f), P(c.x * 0.8f, h * 0.84f, c.z * 0.8f, 0.018f));
                if (Flora.Detail > 0) Stave(k, knee, new Vector3(Mathf.Cos(a + 1.1f) * d * 0.9f, h * 0.78f, Mathf.Sin(a + 1.1f) * d * 0.9f), 0.03f, 0.012f, 3, BarkDark, BarkDark);
                Puff(k, c, new Vector3(0.36f, 0.17f, 0.36f), 13, 0.36f, Leaf.Fine, Leaf.Fine, leaves, 0.02f, 1.05f, seed + i * 31, 0.7f);
            }
            Puff(k, new Vector3(Ts(seed, 30) * 0.1f, 1.06f, Ts(seed, 31) * 0.1f), new Vector3(0.34f, 0.16f, 0.34f), 11, 0.36f, Leaf.Fine, Leaf.Fine, leaves, 0.2f, 1.15f, seed + 97, 0.7f);
            k.Pop();
        }

        // ---------------------------------------------------------------- Needles

        /// <summary>
        /// A spruce: a straight stem with whorls of drooping boughs, long below and short above, each whorl turned from
        /// the last, so its edge is a ragged saw. snow (0 to 1) loads the boughs' upper sides.
        /// </summary>
        public static void Spruce(MeshKit k, Vector3 at, float yaw, float scale, int seed, in Leafage leaves, float snow = 0f)
        {
            if (snow <= 0f && Planted(k, TreeKind.Spruce, at, yaw, scale, seed)) return;
            k.Push(at, yaw, scale);
            int detail = Flora.Detail;
            float tall = 1.75f + 0.5f * Th(seed, 1), wide = 0.5f + 0.13f * Th(seed, 2), lean = Ts(seed, 3) * 0.05f;
            float clear = 0.16f + 0.14f * Th(seed, 4);
            Bole(k, BarkBrown, Ring(5), P(0f, -0.03f, 0f, 0.1f), P(lean * 0.2f, 0.3f, 0f, 0.062f), P(lean, tall * 0.93f, 0f, 0.015f));
            int whorls = detail == 0 ? 6 : detail == 1 ? 8 : 9, around = detail == 0 ? 5 : 6;
            var cell = Flora.CellRect(Leaf.Bough);
            for (int i = 0; i < whorls; i++)
            {
                float u = i / (float)(whorls - 1);
                float y = Mathf.Lerp(clear + 0.18f, tall * 0.93f, Mathf.Pow(u, 0.92f));
                float len = wide * Mathf.Lerp(1f, 0.17f, Mathf.Pow(u, 0.85f)) * (i % 2 == 0 ? 1.12f : 0.82f) * (0.88f + 0.24f * Th(seed, 10 + i));
                float droop = Mathf.Lerp(0.5f, 0.12f, u);
                int n = u > 0.85f ? 4 : around;
                for (int j = 0; j < n; j++)
                {
                    int id = i * 7 + j;
                    float a = (j + Ts(seed, 30 + id) * 0.22f) * Mathf.PI * 2f / n + i * 0.9f + seed;
                    float l = len * (0.8f + 0.4f * Th(seed, 110 + id));
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    var side = new Vector3(-dir.z, 0f, dir.x);
                    var s = side * (l * 0.52f);
                    var root = new Vector3(lean * u, y + 0.03f, 0f) - dir * 0.02f;
                    var tip = root + dir * l - Vector3.up * (l * droop);
                    var up = Vector3.up * 0.8f + dir * 0.6f;
                    float lit = (i % 2 == 0 ? 0.3f : 0.08f) + 0.45f * u + Ts(seed, 190 + id) * 0.12f;
                    Color foot = leaves.At(lit - 0.3f), head = leaves.At(lit + 0.3f);
                    if (snow > 0f) head = Color.Lerp(head, White, snow * (0.12f + 0.3f * Th(seed, 270 + id)));
                    k.Card(root - s, tip - s, tip + s, root + s, up - side * 0.4f, up - side * 0.4f, up + side * 0.4f, up + side * 0.4f, cell, Tint(foot, 0.1f), Tint(head, 0.45f));
                    if (snow > 0f && Th(seed, 350 + id) < snow * (detail == 0 ? 0.3f : 0.6f))
                    {
                        // What lies on the bough: its own shape in white, a little above it and not out to the tips.
                        var lift = Vector3.up * 0.025f;
                        var p0 = Vector3.Lerp(root, tip, 0.12f) + lift; var p1 = Vector3.Lerp(root, tip, 0.9f) + lift;
                        k.Card(p0 - s * 0.8f, p1 - s * 0.8f, p1 + s * 0.8f, p0 + s * 0.8f, up, up, up, up, cell, Tint(White * 0.95f, 0.1f), Tint(White, 0.45f));
                    }
                }
            }
            for (int i = 0; i < 2; i++) // the leader
            {
                float a = seed + i * 1.6f;
                var side = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.075f;
                var foot = new Vector3(lean, tall * 0.86f, 0f); var head = foot + Vector3.up * 0.28f;
                var col = snow > 0.3f ? Color.Lerp(leaves.Light, White, 0.6f) : leaves.At(0.85f);
                k.Card(foot - side, head - side, head + side, foot + side, Vector3.up, Vector3.up, Vector3.up, Vector3.up, cell, Tint(col * 0.8f, 0.4f), Tint(col, 0.5f));
            }
            k.Pop();
        }

        /// <summary>
        /// A tall pine of the dry hills: a long straight trunk, bare below, and short ragged boughs in loose tiers with the
        /// sky between them.
        /// </summary>
        public static void TallPine(MeshKit k, Vector3 at, float yaw, float scale, int seed, in Leafage leaves)
        {
            if (Planted(k, TreeKind.TallPine, at, yaw, scale, seed)) return;
            k.Push(at, yaw, scale);
            int detail = Flora.Detail;
            float tall = 2.05f + 0.55f * Th(seed, 1), wide = 0.44f + 0.14f * Th(seed, 2), lean = Ts(seed, 3) * 0.1f, bow = Ts(seed, 5) * 0.06f;
            float clear = tall * (0.2f + 0.16f * Th(seed, 4));
            Bole(k, BarkBrown, Ring(5), P(0f, -0.03f, 0f, 0.095f), P(bow, tall * 0.3f, 0f, 0.055f), P(lean * 0.6f + bow, tall * 0.65f, 0f, 0.036f), P(lean, tall * 0.97f, 0f, 0.01f));
            int tiers = detail == 0 ? 6 : detail == 1 ? 8 : 10, around = detail == 0 ? 4 : 5;
            Rect bough = Flora.CellRect(Leaf.Bough);
            for (int i = 0; i < tiers; i++)
            {
                float u = i / (float)(tiers - 1);
                float y = Mathf.Lerp(clear, tall * 0.95f, u) + Ts(seed, 10 + i) * 0.04f;
                // Widest a third of the way up, uneven from tier to tier.
                float len = wide * (u < 0.3f ? Mathf.Lerp(0.72f, 1f, u / 0.3f) : Mathf.Lerp(1f, 0.2f, (u - 0.3f) / 0.7f)) * (0.72f + 0.5f * Th(seed, 24 + i));
                var stem = new Vector3(Mathf.Lerp(bow, lean, u), y, 0f);
                for (int j = 0; j < around; j++)
                {
                    int id = i * 7 + j;
                    if (u < 0.85f && Th(seed, 300 + id) < 0.2f) continue; // a bough the wind took
                    float a = (j + Ts(seed, 40 + id) * 0.35f) * Mathf.PI * 2f / around + i * 1.1f + seed;
                    float l = len * (0.75f + 0.5f * Th(seed, 120 + id)), rise = Mathf.Lerp(-0.22f, 0.5f, u * u) + Ts(seed, 200 + id) * 0.12f;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    var side = new Vector3(-dir.z, 0f, dir.x);
                    var tip = stem + dir * l + Vector3.up * (l * rise);
                    var s = side * (l * 0.37f);
                    var up = Vector3.up * 0.85f + dir * 0.5f;
                    float lit = 0.2f + 0.42f * u + Ts(seed, 260 + id) * 0.16f;
                    k.Card(stem - s, tip - s, tip + s, stem + s, up - side * 0.4f, up - side * 0.4f, up + side * 0.4f, up + side * 0.4f, bough, Tint(leaves.At(lit - 0.22f), 0.08f), Tint(leaves.At(lit + 0.3f), 0.5f));
                }
            }
            for (int i = 0; i < 2; i++) // the leader
            {
                float a = seed + i * 1.6f;
                var side = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.07f;
                var foot = new Vector3(lean, tall * 0.88f, 0f); var head = foot + Vector3.up * 0.27f;
                k.Card(foot - side, head - side, head + side, foot + side, Vector3.up, Vector3.up, Vector3.up, Vector3.up, bough, Tint(leaves.At(0.5f), 0.3f), Tint(leaves.At(0.85f), 0.5f));
            }
            k.Pop();
        }

        /// <summary>A spruce under snow.</summary>
        public static void SnowPine(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            if (Planted(k, TreeKind.SnowPine, at, yaw, scale, seed)) return;
            Spruce(k, at, yaw, scale, seed, Th(seed, 91) > 0.5f ? SpruceGreen : SpruceBlue, 0.45f + 0.55f * Th(seed, 92));
        }

        /// <summary>
        /// A dry-country pine: a twisted red-brown trunk, thrown to one side, whose few limbs end in flat pads of needles
        /// with sky between them.
        /// </summary>
        public static void Pine(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            if (Planted(k, TreeKind.Pinyon, at, yaw, scale, seed)) return;
            Padded(k, at, yaw, scale, seed, PinyonGreen.Toward(Hue(0x8B8A50), Th(seed, 90) * 0.45f), BarkRed, 1.32f + 0.4f * Th(seed, 1), 0.52f, 0.28f, 0f);
        }

        /// <summary>A juniper: a thick, split, silver trunk twisting up into tight grey-green clumps, with a dead limb.</summary>
        public static void Juniper(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            if (Planted(k, TreeKind.Juniper, at, yaw, scale, seed)) return;
            Padded(k, at, yaw, scale, seed, JuniperGrey.Toward(Hue(0x8FA06A), Th(seed, 90) * 0.5f), BarkGrey, 1.02f + 0.3f * Th(seed, 1), 0.46f, 0.2f, 0f, true);
        }

        /// <summary>A shore pine: bent over by the sea wind, its flat crown streaming away from it (local +x).</summary>
        public static void ShorePine(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            if (Planted(k, TreeKind.ShorePine, at, yaw, scale, seed)) return;
            Padded(k, at, yaw, scale, seed, SeaPine.Toward(Hue(0x7E8A5A), Th(seed, 90) * 0.4f), BarkGrey, 1.25f + 0.35f * Th(seed, 1), 0.56f, 0.2f, 0.75f);
        }

        // The twisted kind: a bent trunk in three lengths, limbs, flat pads; blow: how far the wind has thrown it along +x.
        static void Padded(MeshKit k, Vector3 at, float yaw, float scale, int seed, in Leafage leaves, Color bark, float tall, float wide, float twist, float blow, bool thick = false)
        {
            k.Push(at, yaw, scale);
            float a0 = Th(seed, 2) * 6.28f, r = thick ? 0.115f : 0.085f;
            var p1 = new Vector3(Mathf.Cos(a0) * twist * 0.6f + blow * 0.1f, tall * 0.28f, Mathf.Sin(a0) * twist * 0.4f);
            var p2 = new Vector3(Mathf.Cos(a0 + 2.4f) * twist * 0.5f + blow * 0.28f, tall * 0.56f, Mathf.Sin(a0 + 2.4f) * twist * 0.4f);
            var p3 = new Vector3(Mathf.Cos(a0 + 4f) * twist * 0.5f + blow * 0.55f, tall * 0.86f, Mathf.Sin(a0 + 4f) * twist * 0.35f);
            Bole(k, bark, Ring(5), P(0f, -0.03f, 0f, r * 1.6f), P(p1, r), P(p2, r * 0.72f), P(p3, r * 0.36f));
            int pads = Flora.Detail == 0 ? 4 : 5 + (Th(seed, 3) > 0.5f ? 1 : 0);
            for (int i = 0; i < pads; i++)
            {
                float u = i / (float)(pads - 1);
                float a = a0 + i * 2.4f + Ts(seed, 10 + i) * 0.4f;
                var from = u < 0.5f ? Vector3.Lerp(p1, p2, 0.35f + u) : Vector3.Lerp(p2, p3, u * 1.1f - 0.1f);
                float reach = wide * Mathf.Lerp(1f, 0.12f, u * u) * (0.75f + 0.4f * Th(seed, 20 + i));
                var c = from + new Vector3(Mathf.Cos(a) * reach + blow * reach * 0.5f, 0.1f + 0.14f * Th(seed, 30 + i), Mathf.Sin(a) * reach);
                if (i == pads - 1) c = p3 + Vector3.up * 0.05f;
                else Stave(k, from, c, r * 0.5f, r * 0.2f, 3, bark * 0.9f, bark);
                float pr = wide * (0.46f + 0.2f * Th(seed, 40 + i)) * Mathf.Lerp(1f, 0.82f, u);
                Puff(k, c + Vector3.up * 0.04f, new Vector3(pr * (1f + blow * 0.3f), pr * (thick ? 0.62f : 0.42f), pr * 0.92f), thick ? 15 : 14, pr * 1.06f,
                    thick ? Leaf.Fine : Leaf.Pads, Leaf.Pads, leaves, -0.02f + u * 0.12f, 0.9f + u * 0.22f, seed + i * 31, 0.35f);
            }
            if (thick || Th(seed, 5) > 0.6f)
            {
                float a = a0 + 3.6f;
                Stave(k, p2, p2 + new Vector3(Mathf.Cos(a) * wide * 0.95f, 0.3f, Mathf.Sin(a) * wide * 0.95f), r * 0.42f, 0.008f, 3, BarkGrey, BarkPale);
            }
            k.Pop();
        }

        /// <summary>A Mediterranean cypress: a tall dark flame of a tree.</summary>
        public static void Cypress(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            if (Planted(k, TreeKind.Cypress, at, yaw, scale, seed)) return;
            k.Push(at, yaw, scale);
            float tall = 1.75f + 0.45f * Th(seed, 1), lean = Ts(seed, 2) * 0.05f;
            Bole(k, BarkDark, Ring(4), P(0f, -0.02f, 0f, 0.07f), P(lean, tall * 0.5f, 0f, 0.04f));
            for (int i = 0; i < 5; i++)
            {
                float u = i / 4f, r = Mathf.Lerp(0.21f, 0.07f, Mathf.Pow(u, 1.4f)) * (i == 0 ? 0.85f : 1f);
                Puff(k, new Vector3(lean * u + Ts(seed, 10 + i) * 0.02f, Mathf.Lerp(0.36f, tall * 0.92f, u), 0f), new Vector3(r, tall * 0.15f, r), i == 4 ? 9 : 15, 0.3f - 0.06f * u, Leaf.Fine, Leaf.Fine,
                    CypressGreen, u * 0.15f - 0.05f, 0.8f + u * 0.3f, seed + i * 31, 0.4f * u);
            }
            k.Pop();
        }

        // ---------------------------------------------------------------- Swamp

        /// <summary>A swamp cypress: a trunk flared into buttresses with knees round it, flat feathery tiers high up, and
        /// grey moss hanging from them.</summary>
        public static void SwampCypress(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            if (Planted(k, TreeKind.SwampCypress, at, yaw, scale, seed)) return;
            k.Push(at, yaw, scale);
            float tall = 1.55f + 0.5f * Th(seed, 1), lean = Ts(seed, 2) * 0.1f;
            var leaves = SwampLeaf.Toward(Th(seed, 89) > 0.75f ? Hue(0x9A7A3E) : Th(seed, 89) < 0.3f ? Hue(0x4C6A50) : Hue(0x8C9A4E), 0.15f + Th(seed, 90) * 0.5f);
            Bole(k, BarkGrey, Ring(6), P(0f, -0.04f, 0f, 0.25f), P(lean * 0.15f, 0.2f, 0f, 0.125f), P(lean * 0.4f, 0.5f, 0f, 0.08f), P(lean, tall * 0.94f, 0f, 0.032f));
            int tiers = Flora.Detail == 0 ? 3 : 5;
            var moss = Flora.CellRect(Leaf.Moss);
            var mossy = Hue(0xA9B093);
            for (int i = 0; i < tiers; i++)
            {
                float u = i / (float)(tiers - 1), a = i * 2.4f + seed;
                float reach = Mathf.Lerp(0.5f, 0f, u * u) * (0.8f + 0.4f * Th(seed, 10 + i));
                float h = tall * Mathf.Lerp(0.6f, 0.99f, u) + Ts(seed, 20 + i) * 0.04f;
                var stem = new Vector3(lean * h / tall, h - 0.1f, 0f);
                var c = new Vector3(stem.x + Mathf.Cos(a) * reach, h, Mathf.Sin(a) * reach);
                if (i < tiers - 1) Stave(k, stem, c, 0.035f, 0.012f, 3, BarkGrey, BarkGrey);
                float pr = 0.38f * (0.85f + 0.35f * Th(seed, 30 + i)) * Mathf.Lerp(1f, 0.85f, u);
                Puff(k, c, new Vector3(pr, pr * 0.36f, pr), 14, pr * 1.1f, Leaf.Fine, Leaf.BroadThin, leaves, 0f, 0.95f + 0.15f * u, seed + i * 31, 0.4f);
                int strips = Flora.Detail == 0 ? 1 : 2;
                for (int m = 0; m < strips && i < tiers - 1; m++)
                {
                    float b = -1.5f + Ts(seed, 50 + i * 3 + m) * 1.6f, drop = 0.36f + 0.34f * Th(seed, 60 + i * 3 + m);
                    var top = c + k.Inward(new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b))) * (pr * 0.8f) + Vector3.up * 0.02f;
                    var side = k.Inward(Vector3.right) * (0.13f + 0.07f * Th(seed, 70 + i * 3 + m));
                    var n = k.Inward(new Vector3(-0.3f, 0.6f, -0.7f));
                    var foot = top + Vector3.down * drop;
                    k.Card(foot - side, top - side, top + side, foot + side, n, n, n, n, moss, Tint(mossy * 0.95f, 0.9f), Tint(mossy * 0.6f, 0.2f));
                }
            }
            for (int i = 0; i < 2; i++)
                if (Th(seed, 80 + i) > 0.35f)
                {
                    float a = Th(seed, 82 + i) * 6.28f, d = 0.3f + 0.12f * Th(seed, 84 + i);
                    var foot = new Vector3(Mathf.Cos(a) * d, -0.02f, Mathf.Sin(a) * d);
                    Stave(k, foot, foot + Vector3.up * (0.12f + 0.1f * Th(seed, 86 + i)), 0.045f, 0.012f, 3, BarkGrey * 0.6f, BarkGrey);
                }
            k.Pop();
        }

        // ---------------------------------------------------------------- Bare and dead

        // A bare tree: trunk, forked limbs and fans of fine twigs at their ends; snow lies along the limbs.
        static void Bare(MeshKit k, Vector3 at, float yaw, float scale, int seed, Color bark, float tall, float wide, float snow)
        {
            k.Push(at, yaw, scale);
            tall *= 0.9f + 0.3f * Th(seed, 1);
            float a0 = Th(seed, 2) * 6.28f, bend = 0.1f;
            var p1 = new Vector3(Mathf.Cos(a0) * bend, tall * 0.3f, Mathf.Sin(a0) * bend);
            var p2 = new Vector3(-Mathf.Cos(a0) * bend * 0.6f, tall * 0.62f, -Mathf.Sin(a0) * bend * 0.6f);
            Bole(k, bark, Ring(5), P(0f, -0.03f, 0f, 0.115f), P(p1, 0.066f), P(p2, 0.036f));
            int limbs = Flora.Detail == 0 ? 5 : 8;
            var twigs = Flora.CellRect(Leaf.Twigs);
            var eye = k.Inward(new Vector3(0f, 0.7f, -0.7f));
            for (int i = 0; i < limbs; i++)
            {
                float u = i / (float)(limbs - 1), a = a0 + i * 2.2f + Ts(seed, 10 + i) * 0.3f;
                var from = Vector3.Lerp(p1, p2, 0.1f + 0.9f * u);
                float reach = wide * Mathf.Lerp(0.8f, 0.35f, u);
                var dir = new Vector3(Mathf.Cos(a) * reach, tall * (0.18f + 0.16f * Th(seed, 20 + i)), Mathf.Sin(a) * reach);
                var to = from + dir;
                Stave(k, from, to, 0.034f, 0.012f, 3, bark, bark);
                // The twig fan: one card along the limb, turned to be seen.
                var along = (dir.normalized + Vector3.up * 0.35f).normalized;
                var side = Vector3.Cross(along, eye).normalized * 0.3f;
                var root = Vector3.Lerp(from, to, 0.5f); var tip = root + along * 0.62f;
                var col = snow > 0f ? Color.Lerp(bark, White, 0.5f * snow) : bark * 1.05f;
                k.Card(root - side, tip - side, tip + side, root + side, eye, eye, eye, eye, twigs, Tint(bark * 0.8f, 0.1f), Tint(col, 0.6f));
                if (snow > 0f && i % 2 == 0)
                {
                    var s = Vector3.Cross(dir.normalized, Vector3.up).normalized * 0.045f;
                    k.Card(from - s + Vector3.up * 0.035f, to - s + Vector3.up * 0.02f, to + s + Vector3.up * 0.02f, from + s + Vector3.up * 0.035f, Vector3.up, Vector3.up, Vector3.up, Vector3.up,
                        Flora.CellRect(Leaf.SnowPad), Tint(White, 0f), Tint(White, 0f));
                }
            }
            k.Pop();
        }

        /// <summary>A bare tree in one of the swatches' woods. cap: snow lies on it, or the wood again for none.</summary>
        public static void BareTree(MeshKit k, Vector3 at, float yaw, float scale, int seed, Swatch wood, Swatch wood2, Swatch cap)
        {
            var bark = wood == Swatch.FeltBlack ? BarkChar : wood == Swatch.Bark ? BarkBrown : BarkGrey;
            Bare(k, at, yaw, scale, seed, bark, 1.3f, 0.62f, cap == Swatch.Snow ? 1f : 0f);
        }

        /// <summary>A burnt tree: a black split trunk, stub limbs, a snapped top, and at its foot a little ember still.</summary>
        public static void CharredTrunk(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            float h = 0.95f + 0.65f * Th(seed, 1), a0 = Th(seed, 2) * 6.28f;
            var p1 = new Vector3(Mathf.Cos(a0) * 0.07f, h * 0.45f, Mathf.Sin(a0) * 0.07f);
            var p2 = new Vector3(-Mathf.Cos(a0) * 0.05f, h, -Mathf.Sin(a0) * 0.05f);
            Bole(k, BarkChar, Ring(5), P(0f, -0.03f, 0f, 0.125f), P(p1, 0.066f), P(p2, 0.04f));
            // The snapped top: two splinters, pale where the wood broke.
            for (int i = 0; i < 2; i++) Stave(k, p2, p2 + new Vector3(Ts(seed, 4 + i) * 0.06f, 0.16f + 0.1f * i, Ts(seed, 6 + i) * 0.06f), 0.035f, 0.003f, 3, BarkChar, Hue(0x7A6450));
            int limbs = 4 + (Th(seed, 3) > 0.5f ? 1 : 0);
            var eye = k.Inward(new Vector3(0f, 0.7f, -0.7f));
            for (int i = 0; i < limbs; i++)
            {
                float a = a0 + i * 2.3f;
                var from = Vector3.Lerp(p1, p2, i / (float)limbs);
                var to = from + new Vector3(Mathf.Cos(a) * 0.32f, 0.1f + 0.24f * Th(seed, 10 + i), Mathf.Sin(a) * 0.32f);
                Stave(k, from, to, 0.036f, 0.014f, 3, BarkChar, BarkChar * 1.3f);
                if (i % 3 == 2) continue;
                var along = (to - from).normalized; var side = Vector3.Cross(along, eye).normalized * 0.2f;
                Vector3 c0 = to - along * 0.16f, c1 = to + along * 0.3f;
                k.Card(c0 - side, c1 - side, c1 + side, c0 + side, eye, eye, eye, eye, Flora.CellRect(Leaf.Twigs), Tint(BarkChar, 0f), Tint(BarkChar * 1.2f, 0.4f));
            }
            if (Th(seed, 9) > 0.45f) k.Blob(new Vector3(0.12f, 0.02f, -0.06f), new Vector3(0.06f, 0.035f, 0.05f), 5, 2, Swatch.Copper);
            k.Pop();
        }

        /// <summary>A stump with its pale cut face.</summary>
        public static void Stump(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            float h = 0.13f + 0.1f * Th(seed, 1), r = 0.1f + 0.04f * Th(seed, 2);
            Bole(k, BarkBrown, Ring(6), P(0f, -0.02f, 0f, r * 1.6f), P(0f, h * 0.45f, 0f, r * 1.08f), P(0f, h, 0f, r));
            k.Cylinder(new Vector3(0f, h - 0.012f, 0f), r * 0.99f, r * 0.96f, 0.014f, 6, Swatch.Plank, Swatch.Plank);
            k.Pop();
        }

        /// <summary>A fallen trunk, its roots up at one end and the broken limbs still on it.</summary>
        public static void FallenTrunk(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            float len = 1f + 0.5f * Th(seed, 1);
            var bark = Th(seed, 2) > 0.5f ? BarkGrey : BarkBrown;
            var a = new Vector3(-len * 0.5f, 0.08f, 0f); var b = new Vector3(len * 0.5f, 0.045f, 0.06f);
            var mid = Vector3.Lerp(a, b, 0.5f) + Vector3.up * 0.015f;
            Stave(k, a, mid, 0.095f, 0.075f, Ring(6), bark * 0.8f, bark);
            Stave(k, mid, b, 0.075f, 0.035f, Ring(6), bark, bark);
            for (int i = 0; i < 4; i++)
            {
                float an = i * 1.6f + seed;
                Stave(k, a, a + new Vector3(-0.1f, 0.12f * Mathf.Sin(an) + 0.05f, 0.17f * Mathf.Cos(an)), 0.06f, 0.008f, 3, bark * 0.6f, bark * 0.8f);
            }
            Stave(k, Vector3.Lerp(a, b, 0.6f), Vector3.Lerp(a, b, 0.85f) + new Vector3(0f, 0.24f, -0.14f), 0.028f, 0.008f, 3, bark, bark);
            k.Pop();
        }

        // ---------------------------------------------------------------- Under and beside them

        /// <summary>A leafy bush: low clumps from the ground up.</summary>
        public static void Bush(MeshKit k, Vector3 at, float yaw, float scale, int seed, in Leafage leaves, Leaf leaf = Leaf.Broad)
        {
            k.Push(at, yaw, scale);
            int n = 2 + (Th(seed, 1) > 0.5f ? 1 : 0);
            for (int i = 0; i < n; i++)
            {
                float a = i * 2.3f + seed, d = i == 0 ? 0f : 0.16f, r = 0.2f * (0.8f + 0.5f * Th(seed, 10 + i));
                Puff(k, new Vector3(Mathf.Cos(a) * d, r * 0.72f, Mathf.Sin(a) * d), new Vector3(r, r * 0.78f, r), 11, r * 1.25f, leaf, leaf, leaves, -0.05f, 1.02f, seed + i * 31, 0.35f);
            }
            k.Pop();
        }

        /// <summary>A tuft of grass: two cards of fine blades, one behind the other.</summary>
        public static void GrassTuft(MeshKit k, Vector3 at, float yaw, float scale, int seed, in Leafage leaves, bool tall = false)
        {
            k.Push(at, yaw, scale);
            float h = (tall ? 0.46f : 0.26f) * (0.8f + 0.45f * Th(seed, 1)), w = tall ? 0.22f : 0.2f;
            var cell = Flora.CellRect(tall ? Leaf.TallGrass : Leaf.Grass);
            float lit = 0.45f + 0.4f * Th(seed, 2);
            for (int i = 0; i < (Flora.Detail == 0 ? 1 : 2); i++)
            {
                var side = k.Inward(new Vector3(1f, 0f, i == 0 ? 0.35f : -0.55f)) * (w * (1f - i * 0.2f));
                var foot = k.Inward(Vector3.back) * (i * 0.07f);
                // Leant back a little: the camera looks down on it.
                var head = foot + Vector3.up * h * (1f - i * 0.25f) + k.Inward(Vector3.forward) * h * 0.3f;
                var n = Vector3.up;
                k.Card(foot - side, head - side, head + side, foot + side, n, n, n, n, cell, Tint(leaves.At(lit - 0.4f), 0f), Tint(leaves.At(lit + 0.2f), 0.8f));
            }
            k.Pop();
        }

        /// <summary>A fern: fronds arching out from one root.</summary>
        public static void FernPlant(MeshKit k, Vector3 at, float yaw, float scale, int seed, in Leafage leaves)
        {
            k.Push(at, yaw, scale);
            int n = Flora.Detail == 0 ? 4 : 7;
            for (int i = 0; i < n; i++)
            {
                float a = (i + Ts(seed, i) * 0.3f) * Mathf.PI * 2f / n, l = 0.34f * (0.8f + 0.4f * Th(seed, 10 + i));
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); var side = new Vector3(-dir.z, 0f, dir.x) * (l * 0.34f);
                var tip = dir * l + Vector3.up * l * 0.42f;
                var up = Vector3.up + dir * 0.3f;
                float lit = 0.45f + 0.35f * Th(seed, 20 + i);
                k.Card(-side, tip - side, tip + side, side, up, up, up, up, Flora.CellRect(Leaf.Fern), Tint(leaves.At(lit - 0.35f), 0f), Tint(leaves.At(lit + 0.2f), 0.5f));
            }
            k.Pop();
        }

        /// <summary>Fallen leaves or needles on the ground round a tree: one flat, ragged card.</summary>
        public static void LeafLitter(MeshKit k, Vector3 at, float yaw, float size, in Leafage leaves, float lit = 0.45f)
        {
            k.Push(at + Vector3.up * 0.018f, yaw, size);
            var n = Vector3.up;
            k.Card(new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f), n, n, n, n,
                Flora.CellRect(Leaf.Litter), Tint(leaves.At(lit), 0f), Tint(leaves.At(lit + 0.15f), 0f));
            k.Pop();
        }

        /// <summary>A creeper on a wall or a cliff: a ragged green curtain. at is its foot, yaw the way it faces (local
        /// -z), slope how far the wall leans back for each unit up.</summary>
        public static void Creeper(MeshKit k, Vector3 at, float yaw, float width, float height, float slope, int seed, in Leafage leaves)
        {
            k.Push(at, yaw, 1f);
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * width * 0.42f + Ts(seed, i) * 0.06f, h = height * (0.65f + 0.35f * Th(seed, 10 + i));
                float lit = 0.5f + 0.3f * Th(seed, 20 + i), z = -0.02f - 0.02f * i;
                var foot = new Vector3(x, height - h, z - 0.03f + slope * (height - h)); var head = new Vector3(x, height, z + slope * height);
                var side = new Vector3(width * 0.36f, 0f, 0f); var n = new Vector3(0f, 0.6f, -0.8f);
                k.Card(foot - side, head - side, head + side, foot + side, n, n, n, n, Flora.CellRect(Leaf.Ivy), Tint(leaves.At(lit - 0.25f), 0.2f), Tint(leaves.At(lit + 0.25f), 0.05f));
            }
            k.Pop();
        }
    }
}
