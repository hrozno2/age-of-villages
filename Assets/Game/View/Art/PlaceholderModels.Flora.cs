using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Map looks round: each skirmish map's own trees and small scenery (snow pines, charred trunks, cottonwoods,
    /// mesquite, shore pines, live oaks; snow boulders, cinder vents, prairie grass, hay bales, driftwood, rowboats,
    /// telegraph poles and the rest). Written straight into a caller's kit like the other scenery, so a map still
    /// merges thousands of them into a few meshes. Every colour is a swatch the atlas already has.
    /// </summary>
    public static partial class PlaceholderModels
    {
        static float Fh(int seed, int i) { return Noise.Hash(seed, i, 7700); }

        // ---------------------------------------------------------------- Trees

        /// <summary>A spruce under snow: three dark tiers, each carrying a white load on its upper half.</summary>
        public static void SnowPine(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            float lean = (Fh(seed, 1) - 0.5f) * 0.07f;
            k.Cylinder(Vector3.zero, 0.07f, 0.05f, 0.3f, 5, Swatch.Bark, Swatch.Bark, false);
            float y = 0.2f, r = 0.33f + Fh(seed, 2) * 0.14f, tall = 0.85f + Fh(seed, 3) * 0.4f;
            for (int i = 0; i < 3; i++)
            {
                float h = (0.46f - i * 0.04f) * tall;
                var c = new Vector3(lean * i, y, 0f);
                float spin = seed * 13 + i * 25;
                k.Cylinder(c, r, 0.02f, h, 7, Swatch.Pine, Swatch.Pine, false, spin);
                k.Cylinder(c + Vector3.up * (h * 0.36f), r * 0.7f, 0f, h * 0.68f, 7, Swatch.Snow, Swatch.Snow, false, spin);
                y += h * 0.52f; r *= 0.72f;
            }
            k.Blob(new Vector3(0.05f, 0.02f, 0.03f), new Vector3(0.3f, 0.07f, 0.26f), 6, 2, Swatch.Snow, 0.15f, seed);
            k.Pop();
        }

        /// <summary>A bare tree: a crooked trunk, three or four limbs and their twigs. cap: what lies in the forks
        /// (snow, or the wood again for none).</summary>
        public static void BareTree(MeshKit k, Vector3 at, float yaw, float scale, int seed, Swatch wood, Swatch wood2, Swatch cap)
        {
            k.Push(at, yaw, scale);
            float lean = (Fh(seed, 1) - 0.5f) * 0.22f;
            var top = new Vector3(lean, 0.62f, 0.03f);
            k.Cylinder(Vector3.zero, 0.1f, 0.07f, 0.3f, 6, wood, wood, false);
            k.Beam(new Vector3(0, 0.26f, 0), top, 0.09f, wood);
            int limbs = 3 + (Fh(seed, 2) > 0.5f ? 1 : 0);
            for (int i = 0; i < limbs; i++)
            {
                float a = i * 2.1f + seed * 0.7f;
                var from = Vector3.Lerp(new Vector3(0, 0.3f, 0), top, 0.45f + i * 0.18f);
                var to = from + new Vector3(Mathf.Cos(a) * (0.3f + Fh(seed, 3 + i) * 0.14f), 0.3f + Fh(seed, 7 + i) * 0.22f, Mathf.Sin(a) * 0.3f);
                k.Beam(from, to, 0.05f, i % 2 == 0 ? wood : wood2);
                k.Beam(to, to + new Vector3(Mathf.Cos(a + 0.8f) * 0.16f, 0.2f, Mathf.Sin(a + 0.8f) * 0.16f), 0.025f, wood2);
                k.Beam(Vector3.Lerp(from, to, 0.6f), Vector3.Lerp(from, to, 0.6f) + new Vector3(Mathf.Cos(a - 0.9f) * 0.15f, 0.15f, Mathf.Sin(a - 0.9f) * 0.15f), 0.022f, wood);
                if (cap != wood) k.Blob(to + Vector3.up * 0.02f, new Vector3(0.07f, 0.035f, 0.06f), 5, 2, cap);
            }
            if (cap != wood)
            {
                k.Blob(top + Vector3.up * 0.03f, new Vector3(0.08f, 0.04f, 0.07f), 5, 2, cap);
                k.Blob(new Vector3(0.03f, 0.01f, 0), new Vector3(0.22f, 0.06f, 0.2f), 6, 2, cap, 0.15f, seed);
            }
            k.Pop();
        }

        /// <summary>A burnt tree: a black split trunk with stub limbs, a snapped top and embers still in the root.</summary>
        public static void CharredTrunk(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            float h = 0.75f + Fh(seed, 1) * 0.5f;
            float lean = (Fh(seed, 2) - 0.5f) * 0.2f;
            var top = new Vector3(lean, h, 0f);
            k.Cylinder(Vector3.zero, 0.12f, 0.09f, 0.22f, 6, Swatch.FeltBlack, Swatch.FeltBlack, false);
            k.Beam(new Vector3(0, 0.18f, 0), top, 0.1f, Swatch.FeltBlack);
            // The snapped top: a splinter.
            k.Taper(top, new Vector2(0.09f, 0.09f), new Vector2(0.015f, 0.02f), 0.2f, Swatch.Iron, Swatch.Iron, new Vector2(0.04f, 0.02f));
            int limbs = 2 + (int)(Fh(seed, 3) * 3f);
            for (int i = 0; i < limbs; i++)
            {
                float a = i * 2.3f + seed;
                var from = Vector3.Lerp(new Vector3(0, 0.25f, 0), top, 0.35f + i * 0.2f);
                var to = from + new Vector3(Mathf.Cos(a) * 0.3f, 0.16f + Fh(seed, 5 + i) * 0.2f, Mathf.Sin(a) * 0.3f);
                k.Beam(from, to, 0.045f, i % 2 == 0 ? Swatch.Iron : Swatch.FeltBlack);
                k.Beam(to, to + new Vector3(Mathf.Cos(a + 0.7f) * 0.12f, 0.14f, Mathf.Sin(a + 0.7f) * 0.12f), 0.022f, Swatch.FeltBlack);
            }
            if (Fh(seed, 9) > 0.45f) k.Blob(new Vector3(0.1f, 0.03f, 0.04f), new Vector3(0.06f, 0.035f, 0.05f), 5, 2, Swatch.Copper);
            k.Pop();
        }

        /// <summary>A cottonwood: a pale forked trunk under three or four big round crowns. lean pushes it downwind.</summary>
        public static void Cottonwood(MeshKit k, Vector3 at, float yaw, float scale, int seed, Swatch leaf, Swatch leafTop, float lean = 0f)
        {
            k.Push(at, yaw, scale);
            var fork = new Vector3(lean * 0.25f + (Fh(seed, 1) - 0.5f) * 0.08f, 0.5f, 0f);
            k.Cylinder(Vector3.zero, 0.11f, 0.08f, 0.2f, 6, Swatch.Weathered, Swatch.Weathered, false);
            k.Beam(new Vector3(0, 0.16f, 0), fork, 0.11f, Swatch.Weathered);
            int crowns = 3 + (Fh(seed, 2) > 0.5f ? 1 : 0);
            for (int i = 0; i < crowns; i++)
            {
                float a = (i + Fh(seed, 3 + i) * 0.5f) * Mathf.PI * 2f / crowns;
                float d = 0.2f + Fh(seed, 8 + i) * 0.1f;
                float h = 0.74f + Fh(seed, 12 + i) * 0.38f;
                float r = 0.23f + Fh(seed, 16 + i) * 0.17f;
                var c = new Vector3(lean * 0.6f + Mathf.Cos(a) * d, h, Mathf.Sin(a) * d);
                k.Beam(fork, c - Vector3.up * r * 0.5f, 0.05f, Swatch.Weathered);
                k.Blob(c, new Vector3(r, r * 0.8f, r), 7, 3, leaf, 0.24f, seed + i * 5);
            }
            k.Blob(new Vector3(lean * 0.75f, 1.2f + Fh(seed, 21) * 0.14f, 0.03f), new Vector3(0.26f, 0.2f, 0.24f), 6, 3, leafTop, 0.24f, seed + 31);
            k.Pop();
        }

        /// <summary>A swamp cypress: a flared, buttressed grey stem standing in the wet, flat dark crowns high up, and grey
        /// moss hanging from them in strips.</summary>
        public static void SwampCypress(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            float h = 1.15f + Fh(seed, 1) * 0.45f, lean = (Fh(seed, 2) - 0.5f) * 0.16f;
            k.Cylinder(new Vector3(0, -0.02f, 0), 0.24f, 0.08f, 0.42f, 6, Swatch.Weathered, Swatch.Weathered, false, seed * 11);
            k.Beam(new Vector3(0, 0.36f, 0), new Vector3(lean, h, 0f), 0.11f, Swatch.Weathered);
            int crowns = 3;
            for (int i = 0; i < crowns; i++)
            {
                float a = i * 2.2f + seed, r = 0.24f + Fh(seed, 3 + i) * 0.16f, d = i == 2 ? 0f : 0.26f;
                var c = new Vector3(lean + Mathf.Cos(a) * d, h * (i == 2 ? 1.03f : 0.74f + Fh(seed, 6 + i) * 0.16f), Mathf.Sin(a) * d);
                if (i < 2) k.Beam(new Vector3(lean * 0.7f, c.y - 0.16f, 0), c, 0.04f, Swatch.Weathered);
                k.Blob(c, new Vector3(r, r * 0.42f, r), 7, 3, i == 2 ? Swatch.Juniper : Swatch.Pine, 0.26f, seed + i * 7);
                for (int m = 0; m < 2; m++)
                {
                    float b = a + 1.1f + m * 2.6f, drop = 0.2f + Fh(seed, 10 + i * 2 + m) * 0.26f;
                    var p = c + new Vector3(Mathf.Cos(b) * r * 0.75f, -r * 0.1f, Mathf.Sin(b) * r * 0.75f);
                    var side = new Vector3(-Mathf.Sin(b), 0, Mathf.Cos(b)) * 0.055f;
                    k.Tri(p - side, p + Vector3.down * drop, p + side, Swatch.Weathered, 0.1f, 0.6f);
                    k.Tri(p + side, p + Vector3.down * drop, p - side, Swatch.Weathered, 0.1f, 0.6f);
                }
            }
            if (Fh(seed, 20) > 0.5f) k.Taper(new Vector3(0.3f, -0.02f, 0.1f), new Vector2(0.09f, 0.09f), new Vector2(0.03f, 0.03f), 0.2f, Swatch.Weathered, Swatch.Weathered); // a knee
            k.Pop();
        }

        /// <summary>A mesquite: thin crooked stems fanning out under a low, flat, sparse canopy; dead, only the twigs.</summary>
        public static void Mesquite(MeshKit k, Vector3 at, float yaw, float scale, int seed, bool dead)
        {
            k.Push(at, yaw, scale);
            int stems = 3 + (Fh(seed, 1) > 0.6f ? 1 : 0);
            var wood = dead ? Swatch.Weathered : Swatch.Bark;
            for (int i = 0; i < stems; i++)
            {
                float a = (i + Fh(seed, 2 + i) * 0.6f) * Mathf.PI * 2f / stems;
                var mid = new Vector3(Mathf.Cos(a) * 0.14f, 0.3f, Mathf.Sin(a) * 0.14f);
                var tip = new Vector3(Mathf.Cos(a + 0.5f) * 0.36f, 0.56f + Fh(seed, 6 + i) * 0.16f, Mathf.Sin(a + 0.5f) * 0.36f);
                k.Beam(new Vector3(Mathf.Cos(a) * 0.03f, 0, Mathf.Sin(a) * 0.03f), mid, 0.055f, wood);
                k.Beam(mid, tip, 0.04f, wood);
                if (dead)
                {
                    k.Beam(tip, tip + new Vector3(Mathf.Cos(a - 0.6f) * 0.2f, 0.12f, Mathf.Sin(a - 0.6f) * 0.2f), 0.02f, Swatch.Bark);
                    k.Beam(mid, mid + new Vector3(Mathf.Cos(a + 1.4f) * 0.2f, 0.2f, Mathf.Sin(a + 1.4f) * 0.2f), 0.02f, wood);
                }
                else k.Blob(tip + Vector3.up * 0.06f, new Vector3(0.3f, 0.11f, 0.27f), 6, 2, i % 2 == 0 ? Swatch.Juniper : Swatch.Cactus, 0.2f, seed + i);
            }
            if (!dead) k.Blob(new Vector3(0.02f, 0.8f, 0), new Vector3(0.34f, 0.12f, 0.3f), 6, 2, Swatch.Tuft, 0.2f, seed + 9);
            k.Pop();
        }

        /// <summary>A shore pine bent by the sea wind: a leaning trunk and flat crowns streaming to one side.</summary>
        public static void ShorePine(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            float lean = 0.28f + Fh(seed, 1) * 0.18f;
            var bend = new Vector3(lean * 0.4f, 0.45f, 0f);
            var top = new Vector3(lean, 0.82f, 0.04f);
            k.Cylinder(Vector3.zero, 0.09f, 0.07f, 0.12f, 6, Swatch.Bark, Swatch.Bark, false);
            k.Beam(new Vector3(0, 0.08f, 0), bend, 0.09f, Swatch.Bark);
            k.Beam(bend, top, 0.07f, Swatch.Bark);
            k.Blob(top + new Vector3(0.14f, 0.1f, 0), new Vector3(0.42f, 0.16f, 0.3f), 7, 3, Swatch.Pine, 0.16f, seed);
            k.Blob(bend + new Vector3(0.32f, 0.2f, 0.08f), new Vector3(0.3f, 0.12f, 0.24f), 6, 3, Swatch.Pine, 0.16f, seed + 3);
            k.Blob(top + new Vector3(0.3f, 0.2f, -0.03f), new Vector3(0.26f, 0.1f, 0.2f), 6, 2, Swatch.PineLight, 0.14f, seed + 5);
            k.Pop();
        }

        /// <summary>A live oak: a thick short trunk under a wide, deep-green dome.</summary>
        public static void LiveOak(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            k.Cylinder(Vector3.zero, 0.15f, 0.11f, 0.4f, 6, Swatch.Bark, Swatch.Bark, false);
            k.Beam(new Vector3(0, 0.34f, 0), new Vector3(0.24f, 0.6f, 0.05f), 0.08f, Swatch.Bark);
            k.Beam(new Vector3(0, 0.34f, 0), new Vector3(-0.22f, 0.58f, -0.08f), 0.08f, Swatch.Bark);
            for (int i = 0; i < 4; i++)
            {
                float a = (i + Fh(seed, i) * 0.5f) * Mathf.PI * 0.5f;
                float r = 0.24f + Fh(seed, 4 + i) * 0.16f;
                k.Blob(new Vector3(Mathf.Cos(a) * 0.3f, 0.6f + Fh(seed, 8 + i) * 0.2f, Mathf.Sin(a) * 0.27f), new Vector3(r, r * 0.7f, r), 7, 3, Fh(seed, 14 + i) > 0.6f ? Swatch.Juniper : Swatch.Pine, 0.22f, seed + i * 3);
            }
            k.Blob(new Vector3(0.02f, 0.9f, 0), new Vector3(0.3f, 0.2f, 0.28f), 7, 3, Fh(seed, 15) > 0.5f ? Swatch.PineLight : Swatch.Pine, 0.22f, seed + 21);
            k.Pop();
        }

        /// <summary>A mission cypress: a tall dark spindle.</summary>
        public static void Cypress(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            float h = 1.15f + Fh(seed, 1) * 0.35f;
            k.Cylinder(Vector3.zero, 0.05f, 0.04f, 0.16f, 5, Swatch.Bark, Swatch.Bark, false);
            k.Cylinder(new Vector3(0, 0.1f, 0), 0.13f, 0.19f, h * 0.3f, 6, Swatch.Pine, Swatch.Pine, false, seed);
            k.Cylinder(new Vector3(0, 0.1f + h * 0.3f, 0), 0.19f, 0.02f, h * 0.7f, 6, Swatch.Pine, Swatch.Pine, false, seed);
            k.Pop();
        }

        // ---------------------------------------------------------------- Snow

        /// <summary>A grey boulder wearing a cap of snow.</summary>
        public static void SnowBoulder(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            if (k.TakeRock(RockKind.Boulder, at, scale, seed)) return;
            k.Push(at, yaw, scale);
            float w = 0.3f + Fh(seed, 1) * 0.2f;
            k.Blob(new Vector3(0, 0.02f, 0), new Vector3(w, 0.26f, w * 0.8f), 6, 3, Fh(seed, 2) > 0.5f ? Swatch.IceStone : Swatch.IceDark, 0.2f, seed);
            k.Blob(new Vector3(0, 0.2f, 0), new Vector3(w * 0.86f, 0.12f, w * 0.7f), 6, 2, Swatch.Snow, 0.12f, seed + 2);
            k.Pop();
        }

        /// <summary>Blades of blue ice heaved up out of the ground.</summary>
        public static void IceShards(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            int n = 2 + (int)(Fh(seed, 1) * 3f);
            for (int i = 0; i < n; i++)
            {
                float a = i * 2.2f + seed, d = 0.05f + i * 0.07f;
                float h = 0.3f + Fh(seed, 2 + i) * 0.4f;
                var b = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                k.Taper(b, new Vector2(0.13f, 0.1f), new Vector2(0.01f, 0.01f), h, i % 2 == 0 ? Swatch.SkinGlacian : Swatch.IceStone, Swatch.Snow,
                    new Vector2(Mathf.Cos(a) * 0.08f, Mathf.Sin(a) * 0.08f));
            }
            k.Pop();
        }

        /// <summary>A low mound of drifted snow, or of ash or salt in another swatch.</summary>
        public static void Hummock(MeshKit k, Vector3 at, float yaw, float scale, int seed, Swatch s)
        {
            k.Push(at, yaw, scale);
            k.Blob(new Vector3(0, -0.02f, 0), new Vector3(0.42f, 0.09f + Fh(seed, 1) * 0.05f, 0.28f), 7, 2, s, 0.12f, seed);
            k.Pop();
        }

        /// <summary>A tuft of blades in two given swatches (frosted, ashen, sea-green, golden).</summary>
        public static void TuftOf(MeshKit k, Vector3 at, float yaw, float scale, int seed, Swatch a0, Swatch a1, float height = 0.22f)
        {
            k.Push(at, yaw, scale);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f + Fh(seed, i) * 30f;
                var dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
                var tip = dir * (0.1f + height * 0.25f) + Vector3.up * (height * (0.7f + Fh(seed, 6 + i) * 0.6f));
                var side = Quaternion.Euler(0, a + 90f, 0) * Vector3.forward * 0.035f;
                var s = i % 2 == 0 ? a0 : a1;
                k.Tri(-side, tip, side, s, 0f, 1f);
                k.Tri(side, tip, -side, s, 0f, 1f);
            }
            k.Pop();
        }

        // ---------------------------------------------------------------- Ash

        /// <summary>Jagged black lava rock.</summary>
        public static void BlackRock(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            if (k.TakeRock(RockKind.Boulder, at, scale, seed)) return;
            k.Push(at, yaw, scale);
            float w = 0.26f + Fh(seed, 1) * 0.2f;
            k.Blob(new Vector3(0, 0f, 0), new Vector3(w, 0.24f + Fh(seed, 2) * 0.14f, w * 0.8f), 5, 3, Fh(seed, 3) > 0.5f ? Swatch.Iron : Swatch.FeltBlack, 0.34f, seed);
            if (Fh(seed, 4) > 0.5f)
                k.Taper(new Vector3(w * 0.7f, 0, 0.05f), new Vector2(0.2f, 0.16f), new Vector2(0.03f, 0.03f), 0.3f + Fh(seed, 5) * 0.2f, Swatch.FeltBlack, Swatch.Iron, new Vector2(0.05f, 0f));
            k.Pop();
        }

        /// <summary>A cinder vent: a small black cone whose throat still glows.</summary>
        public static void CinderVent(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            float r = 0.36f + Fh(seed, 1) * 0.12f, h = 0.24f + Fh(seed, 2) * 0.12f;
            k.Cylinder(new Vector3(0, -0.02f, 0), r, r * 0.42f, h, 8, Swatch.Iron, Swatch.FeltBlack, false, seed * 9);
            k.Cylinder(new Vector3(0, h - 0.06f, 0), r * 0.4f, r * 0.4f, 0.01f, 8, Swatch.Copper, Swatch.Copper, true, seed * 9);
            k.Cylinder(new Vector3(0, h - 0.045f, 0), r * 0.2f, r * 0.2f, 0.01f, 6, Swatch.GoldFleck, Swatch.GoldFleck, true, seed * 9);
            // A tongue of cooling lava down one side.
            float a = seed * 1.3f;
            var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            var s = new Vector3(-d.z, 0, d.x) * 0.045f;
            k.Quad(d * r * 0.42f + Vector3.up * (h - 0.015f) - s, d * r * 1.05f + Vector3.up * 0.01f - s * 1.6f,
                d * r * 1.05f + Vector3.up * 0.01f + s * 1.6f, d * r * 0.42f + Vector3.up * (h - 0.015f) + s, Swatch.Copper, 0.3f, 0.9f, true);
            k.Pop();
        }

        /// <summary>A crack in the ground with fire in it: a thin glowing seam between two black lips.</summary>
        public static void CinderCrack(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            var p = new Vector3(-0.5f, 0.012f, 0f);
            for (int i = 0; i < 4; i++)
            {
                var q = p + new Vector3(0.24f + Fh(seed, i) * 0.1f, 0, (Fh(seed, 4 + i) - 0.5f) * 0.3f);
                var n = Vector3.Cross(Vector3.up, (q - p).normalized);
                float w = 0.03f + Fh(seed, 8 + i) * 0.03f;
                k.Quad(p - n * (w + 0.05f), p + n * (w + 0.05f), q + n * (w + 0.05f), q - n * (w + 0.05f), Swatch.FeltBlack, 0.2f, 0.4f);
                k.Quad(p - n * w + Vector3.up * 0.004f, p + n * w + Vector3.up * 0.004f, q + n * w + Vector3.up * 0.004f, q - n * w + Vector3.up * 0.004f,
                    i % 2 == 0 ? Swatch.Copper : Swatch.GoldFleck, 0.6f, 0.9f);
                p = q;
            }
            k.Pop();
        }

        // ---------------------------------------------------------------- Prairie

        /// <summary>A stand of tall prairie grass, bent with the wind (local +x).</summary>
        public static void TallGrass(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            int n = 9 + (int)(Fh(seed, 1) * 5f);
            for (int i = 0; i < n; i++)
            {
                float a = i * 2.4f + seed, d = Fh(seed, 2 + i) * 0.26f;
                var b = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                float h = 0.38f + Fh(seed, 20 + i) * 0.34f;
                var tip = b + new Vector3(0.14f + h * 0.3f, h, (Fh(seed, 40 + i) - 0.5f) * 0.12f);
                var side = new Vector3(0, 0, 0.03f);
                var s = i % 3 == 0 ? Swatch.Tuft : i % 3 == 1 ? Swatch.Hay : Swatch.Crop;
                k.Tri(b - side, tip, b + side, s, 0f, 1f);
                k.Tri(b + side, tip, b - side, s, 0f, 1f);
            }
            k.Pop();
        }

        /// <summary>A round hay bale lying on its side.</summary>
        public static void HayBale(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            k.Push(Matrix4x4.TRS(new Vector3(-0.28f, 0.3f, 0), Quaternion.Euler(0, 0, -90f), Vector3.one));
            k.Cylinder(Vector3.zero, 0.3f, 0.3f, 0.56f, 9, Swatch.Hay, Swatch.Tuft, true);
            k.Pop();
            // The near end cap (the cylinder only caps its top).
            for (int i = 0; i < 9; i++)
            {
                float a0 = i * Mathf.PI * 2f / 9f, a1 = (i + 1) * Mathf.PI * 2f / 9f;
                var e0 = new Vector3(-0.28f, 0.3f + Mathf.Sin(a0) * 0.3f, Mathf.Cos(a0) * 0.3f);
                var e1 = new Vector3(-0.28f, 0.3f + Mathf.Sin(a1) * 0.3f, Mathf.Cos(a1) * 0.3f);
                var mid = new Vector3(-0.28f, 0.3f, 0);
                k.Tri(e1, mid, e0, Swatch.Tuft, 0.85f, 1f);
                k.Tri(e0, mid, e1, Swatch.Tuft, 0.85f, 1f);
            }
            k.Pop();
        }

        /// <summary>Prairie flowers: a tuft with a few bright heads.</summary>
        public static void Wildflowers(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            TuftOf(k, at, yaw, scale, seed, Swatch.Crop, Swatch.Tuft, 0.2f);
            k.Push(at, yaw, scale);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 1.7f + seed;
                var p = new Vector3(Mathf.Cos(a) * 0.12f, 0.2f + Fh(seed, i) * 0.08f, Mathf.Sin(a) * 0.12f);
                k.Blob(p, new Vector3(0.035f, 0.03f, 0.035f), 4, 2, i % 2 == 0 ? Swatch.GoldFleck : Swatch.Paint);
            }
            k.Pop();
        }

        /// <summary>
        /// A prairie wind pump: a splayed lattice tower, a many-bladed wheel with its tail vane, and a stock tank at
        /// the foot. About 3.6 tall.
        /// </summary>
        public static void WindPump(MeshKit k, Vector3 at, float yaw, int seed)
        {
            k.Push(at, yaw, 1f);
            const float h = 3.1f, foot = 0.62f, head = 0.14f;
            for (int i = 0; i < 4; i++)
            {
                float sx = i < 2 ? -1f : 1f, sz = i % 3 == 0 ? -1f : 1f;
                var b = new Vector3(sx * foot, 0, sz * foot); var t = new Vector3(sx * head, h, sz * head);
                k.Beam(b, t, 0.07f, Swatch.Weathered);
                // Girts and one diagonal per face, three storeys.
                int j = (i + 1) % 4;
                float sx2 = j < 2 ? -1f : 1f, sz2 = j % 3 == 0 ? -1f : 1f;
                var b2 = new Vector3(sx2 * foot, 0, sz2 * foot); var t2 = new Vector3(sx2 * head, h, sz2 * head);
                for (int s = 1; s <= 3; s++)
                {
                    float u0 = (s - 1) / 3.2f, u1 = s / 3.2f;
                    k.Beam(Vector3.Lerp(b, t, u1), Vector3.Lerp(b2, t2, u1), 0.04f, Swatch.TimberDark);
                    k.Beam(Vector3.Lerp(b, t, u0), Vector3.Lerp(b2, t2, u1), 0.03f, Swatch.Weathered);
                }
            }
            k.Block(new Vector3(0, h, 0), new Vector3(0.5f, 0.05f, 0.5f), Swatch.TimberDark);
            // The wheel faces -z, the vane trails behind (+z).
            var hub = new Vector3(0, h + 0.28f, -0.3f);
            k.Beam(new Vector3(0, h, 0), new Vector3(0, h + 0.3f, 0), 0.06f, Swatch.Iron);
            k.Beam(hub, new Vector3(0, h + 0.28f, 0.9f), 0.04f, Swatch.Iron);
            k.Quad(new Vector3(0, h + 0.08f, 0.6f), new Vector3(0, h + 0.5f, 0.55f), new Vector3(0, h + 0.56f, 1.15f), new Vector3(0, h + 0.02f, 1.2f), Swatch.Brick, 0f, 1f, true);
            const int blades = 12;
            float spin = Fh(seed, 1) * 30f;
            for (int i = 0; i < blades; i++)
            {
                float a0 = (i * 360f / blades + spin) * Mathf.Deg2Rad, a1 = a0 + 0.36f;
                var r0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0); var r1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0);
                k.Quad(hub + r0 * 0.16f, hub + r0 * 0.78f + new Vector3(0, 0, -0.05f), hub + r1 * 0.78f + new Vector3(0, 0, 0.05f), hub + r1 * 0.16f,
                    i % 2 == 0 ? Swatch.Paint : Swatch.Weathered, 0.2f, 1f, true);
            }
            k.Cylinder(hub + new Vector3(0, -0.06f, 0), 0.07f, 0.07f, 0.12f, 6, Swatch.Iron, Swatch.Iron);
            // The pump rod and the stock tank.
            k.Beam(new Vector3(0, 0.3f, 0), new Vector3(0, h, 0), 0.025f, Swatch.Iron);
            k.Cylinder(new Vector3(1.35f, 0, 0.2f), 0.6f, 0.62f, 0.42f, 10, Swatch.Timber, Swatch.IceDark);
            k.Cylinder(new Vector3(1.35f, 0.3f, 0.2f), 0.64f, 0.64f, 0.05f, 10, Swatch.Iron, Swatch.Iron, false);
            k.Beam(new Vector3(0.1f, 0.34f, 0.02f), new Vector3(0.85f, 0.46f, 0.15f), 0.04f, Swatch.Iron);
            k.Pop();
        }

        // ---------------------------------------------------------------- Shore and river

        /// <summary>A bleached, sea-worn log with a stub of branch.</summary>
        public static void Driftwood(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            float len = 0.8f + Fh(seed, 1) * 0.7f;
            var a = new Vector3(-len * 0.5f, 0.05f, 0); var m = new Vector3(0.05f, 0.09f, 0.06f); var b = new Vector3(len * 0.5f, 0.05f, -0.05f);
            k.Beam(a, m, 0.1f, Swatch.Paint);
            k.Beam(m, b, 0.08f, Swatch.Weathered);
            k.Beam(m, m + new Vector3(0.12f, 0.24f, 0.2f), 0.035f, Swatch.Paint);
            if (Fh(seed, 2) > 0.5f) k.Beam(Vector3.Lerp(a, m, 0.4f), Vector3.Lerp(a, m, 0.4f) + new Vector3(-0.08f, 0.2f, -0.18f), 0.03f, Swatch.Weathered);
            k.Pop();
        }

        /// <summary>A dark, wet sea rock; foam: a ring of white where the water breaks on it.</summary>
        public static void SeaRock(MeshKit k, Vector3 at, float yaw, float scale, int seed, bool foam = false)
        {
            if (!foam && k.TakeRock(RockKind.Boulder, at, scale, seed)) return;
            k.Push(at, yaw, scale);
            float w = 0.34f + Fh(seed, 1) * 0.22f;
            k.Blob(new Vector3(0, 0.02f, 0), new Vector3(w, 0.26f + Fh(seed, 2) * 0.2f, w * 0.78f), 6, 3, Fh(seed, 3) > 0.5f ? Swatch.IceDark : Swatch.RockDark, 0.26f, seed);
            if (Fh(seed, 4) > 0.4f) k.Blob(new Vector3(w * 0.8f, -0.02f, 0.1f), new Vector3(w * 0.5f, 0.14f, w * 0.45f), 5, 3, Swatch.RockDark, 0.24f, seed + 3);
            if (foam) k.Ring(new Vector3(0, 0.05f, 0), w * 0.98f, w * 1.16f, 7, Swatch.Paint);
            k.Pop();
        }

        /// <summary>
        /// A wrecked rowboat: a clinker hull heeled over on the sand, a strake stove in, an oar beside it.
        /// </summary>
        public static void Rowboat(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            k.Push(Matrix4x4.TRS(new Vector3(0, 0.04f, 0), Quaternion.Euler(14f + Fh(seed, 1) * 10f, 0, 0), Vector3.one));
            const int n = 6;
            const float len = 1.7f, beam = 0.36f, depth = 0.3f;
            bool hole = Fh(seed, 2) > 0.3f;
            for (int i = 0; i < n; i++)
            {
                float u0 = i / (float)n, u1 = (i + 1) / (float)n;
                float w0 = HullWidth(u0) * beam, w1 = HullWidth(u1) * beam;
                float x0 = (u0 - 0.5f) * len, x1 = (u1 - 0.5f) * len;
                float k0 = 0.06f * (1f - HullWidth(u0)), k1 = 0.06f * (1f - HullWidth(u1));
                // Bottom boards, then the two sides (outside and inside).
                k.Quad(new Vector3(x0, k0, -w0 * 0.5f), new Vector3(x0, k0, w0 * 0.5f), new Vector3(x1, k1, w1 * 0.5f), new Vector3(x1, k1, -w1 * 0.5f), Swatch.TimberDark, 0f, 1f, true);
                for (int side = -1; side <= 1; side += 2)
                {
                    if (hole && side == 1 && i == 2) continue;
                    var a = new Vector3(x0, k0, side * w0 * 0.5f); var b = new Vector3(x0, depth, side * w0);
                    var c = new Vector3(x1, depth, side * w1); var d = new Vector3(x1, k1, side * w1 * 0.5f);
                    if (side > 0) k.Quad(d, c, b, a, i % 2 == 0 ? Swatch.Weathered : Swatch.Paint, 0f, 1f, true);
                    else k.Quad(a, b, c, d, i % 2 == 0 ? Swatch.Weathered : Swatch.Paint, 0f, 1f, true);
                }
            }
            // Thwarts and the transom.
            k.Beam(new Vector3(-0.2f, depth * 0.7f, -beam * 0.85f), new Vector3(-0.2f, depth * 0.7f, beam * 0.85f), 0.05f, Swatch.Timber);
            k.Beam(new Vector3(0.3f, depth * 0.7f, -beam * 0.8f), new Vector3(0.3f, depth * 0.7f, beam * 0.8f), 0.05f, Swatch.Timber);
            k.Pop();
            k.Beam(new Vector3(-0.5f, 0.03f, 0.75f), new Vector3(0.7f, 0.05f, 0.6f), 0.03f, Swatch.Timber);
            k.Block(new Vector3(0.78f, 0.02f, 0.59f), new Vector3(0.26f, 0.02f, 0.1f), Swatch.Weathered);
            k.Pop();
        }

        // A boat's width along its length: pointed bow (u = 1), a squarer stern (u = 0).
        static float HullWidth(float u) { return Mathf.Clamp01(0.55f + u * 1.4f) * Mathf.Clamp01((1.02f - u) * 2.6f); }

        // ---------------------------------------------------------------- Salt, trail and mission

        /// <summary>A telegraph pole: a tall post, a crossarm with its insulators and a brace.</summary>
        public static void TelegraphPole(MeshKit k, Vector3 at, float yaw, float lean, int seed)
        {
            k.Push(Matrix4x4.TRS(at, Quaternion.Euler(lean, yaw, lean * 0.5f), Vector3.one));
            k.Beam(Vector3.zero, new Vector3(0, 2.5f, 0), 0.09f, Swatch.TimberDark);
            k.Beam(new Vector3(-0.5f, 2.2f, 0), new Vector3(0.5f, 2.2f, 0), 0.06f, Swatch.Timber);
            k.Beam(new Vector3(-0.3f, 2.2f, 0), new Vector3(0, 1.9f, 0), 0.03f, Swatch.Timber);
            k.Beam(new Vector3(0.3f, 2.2f, 0), new Vector3(0, 1.9f, 0), 0.03f, Swatch.Timber);
            for (int i = 0; i < 4; i++)
                k.Cylinder(new Vector3(-0.42f + i * 0.28f, 2.23f, 0), 0.03f, 0.02f, 0.08f, 5, Swatch.SkinGlacian, Swatch.SkinGlacian);
            k.Blob(new Vector3(0, 0.02f, 0), new Vector3(0.16f, 0.06f, 0.16f), 5, 2, Swatch.Paint, 0.2f, seed);
            k.Pop();
        }

        /// <summary>A sagging wire between two points (pole tops).</summary>
        public static void Wire(MeshKit k, Vector3 a, Vector3 b, float sag)
        {
            var p = a;
            for (int i = 1; i <= 4; i++)
            {
                float u = i / 4f;
                var q = Vector3.Lerp(a, b, u) + Vector3.down * (sag * 4f * u * (1f - u));
                k.Beam(p, q, 0.016f, Swatch.Iron);
                p = q;
            }
        }

        /// <summary>A wagon left to the salt: the broken wagon bleached pale, salt crusted round its wheels.</summary>
        public static void SaltWagon(MeshKit k, Vector3 at, float yaw, int seed)
        {
            var old = k.Remap;
            k.Remap = SaltRemap;
            BrokenWagon(k, at, yaw, seed);
            k.Remap = old;
            k.Push(at, yaw, 1f);
            for (int i = 0; i < 4; i++)
                k.Blob(new Vector3((i % 2 == 0 ? -0.7f : 0.7f) + Fh(seed, i) * 0.2f, 0f, i < 2 ? -0.5f : 0.5f), new Vector3(0.3f, 0.07f, 0.24f), 6, 2,
                    i % 2 == 0 ? Swatch.Paint : Swatch.Canvas, 0.15f, seed + i);
            k.Pop();
        }

        static readonly Swatch[] SaltRemap = MapLook.Remap(Swatch.Timber, Swatch.Weathered, Swatch.TimberDark, Swatch.Weathered, Swatch.Plank, Swatch.Paint,
            Swatch.Canvas, Swatch.Paint, Swatch.Iron, Swatch.Stone, Swatch.Shingle, Swatch.Weathered, Swatch.Leather, Swatch.Weathered);

        /// <summary>A grave: a low mound of stones and a leaning wooden cross.</summary>
        public static void GraveCross(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            k.Blob(new Vector3(0, 0, 0.38f), new Vector3(0.24f, 0.09f, 0.42f), 6, 2, Swatch.RockDark, 0.2f, seed);
            k.Push(Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0, 0, (Fh(seed, 1) - 0.5f) * 22f), Vector3.one));
            k.Beam(Vector3.zero, new Vector3(0, 0.62f, 0), 0.06f, Swatch.Weathered);
            k.Beam(new Vector3(-0.2f, 0.44f, 0), new Vector3(0.2f, 0.44f, 0), 0.05f, Swatch.Weathered);
            k.Pop();
            k.Pop();
        }

        /// <summary>A stub of fallen adobe wall with its rubble.</summary>
        public static void AdobeChunk(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            float w = 0.7f + Fh(seed, 1) * 0.6f, h = 0.3f + Fh(seed, 2) * 0.4f;
            k.Taper(Vector3.zero, new Vector2(w, 0.3f), new Vector2(w * 0.55f, 0.24f), h, Swatch.Adobe, Swatch.Paint, new Vector2(-w * 0.2f, 0f));
            k.Blob(new Vector3(w * 0.5f, 0, 0.16f), new Vector3(0.2f, 0.08f, 0.16f), 5, 2, Swatch.Adobe, 0.25f, seed);
            k.Blob(new Vector3(-w * 0.2f, 0, 0.3f), new Vector3(0.13f, 0.06f, 0.11f), 5, 2, Swatch.Brick, 0.25f, seed + 1);
            k.Pop();
        }

        /// <summary>A clay jar, whole or tipped over.</summary>
        public static void ClayPot(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(Matrix4x4.TRS(at + (Fh(seed, 1) > 0.6f ? Vector3.up * 0.1f * scale : Vector3.zero), Quaternion.Euler(Fh(seed, 1) > 0.6f ? 80f : 0f, yaw, 0), Vector3.one * scale));
            k.Cylinder(Vector3.zero, 0.07f, 0.13f, 0.14f, 7, Swatch.Brick, Swatch.Brick, false);
            k.Cylinder(new Vector3(0, 0.14f, 0), 0.13f, 0.06f, 0.12f, 7, Swatch.Adobe, Swatch.Window);
            k.Pop();
        }

        /// <summary>A tumbleweed: a loose ball of dry twigs.</summary>
        public static void Tumbleweed(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            k.Blob(new Vector3(0, 0.16f, 0), new Vector3(0.2f, 0.17f, 0.2f), 6, 3, Swatch.Tuft, 0.3f, seed);
            k.Blob(new Vector3(0.03f, 0.15f, 0.02f), new Vector3(0.13f, 0.11f, 0.13f), 5, 3, Swatch.Bark, 0.3f, seed + 4);
            k.Pop();
        }
    }
}
