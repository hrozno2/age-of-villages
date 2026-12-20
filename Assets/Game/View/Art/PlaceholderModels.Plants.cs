using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Art round, plants: what grows on the open ground. Agaves, yuccas, prickly pears in flower, sagebrush, ocotillos
    /// and flower patches, drawn with the same leaf sheet as the trees (<see cref="Flora"/>).
    /// </summary>
    public static partial class PlaceholderModels
    {
        static readonly Leafage
            AgaveBlue = new Leafage(0x3F5A50, 0x789A88, 0xC3D3B4),
            YuccaGreen = new Leafage(0x46552C, 0x8A9A58, 0xCFD08E),
            DeadSkirt = new Leafage(0x6E5737, 0xA88B5C, 0xD0B27C),
            BrushBrown = new Leafage(0x5C4A33, 0x927A54, 0xC2AA7C);

        // A ring of stiff blades from one point: up is how steeply they rise (0 flat, 1 upright).
        static void Blades(MeshKit k, Vector3 c, int count, float length, float width, float up, in Leafage leaves, float lit, int seed)
        {
            var cell = Flora.CellRect(Leaf.Blade);
            for (int i = 0; i < count; i++)
            {
                float a = (i + Ts(seed, i) * 0.22f) * Mathf.PI * 2f / count + seed, e = Mathf.Clamp01(up + Ts(seed, 20 + i) * 0.12f) * Mathf.PI * 0.5f;
                float l = length * (0.82f + 0.3f * Th(seed, 40 + i));
                var dir = new Vector3(Mathf.Cos(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Sin(a) * Mathf.Cos(e));
                var side = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * (width * 0.5f);
                var n = Vector3.Cross(side, dir).normalized;
                if (n.y < 0f) n = -n;
                float t = lit + Ts(seed, 60 + i) * 0.15f;
                k.Card(c - side, c + dir * l - side, c + dir * l + side, c + side, n, n, n, n, cell, Tint(leaves.At(t - 0.35f), 0f), Tint(leaves.At(t + 0.3f), 0.12f));
            }
        }

        /// <summary>An agave: rings of thick pointed blue-green leaves, some with the tall flower stalk.</summary>
        public static void Agave(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            bool full = Flora.Detail > 0;
            var leaves = AgaveBlue.Toward(Hue(0x8FA070), Th(seed, 90) * 0.5f);
            Blades(k, Vector3.up * 0.02f, full ? 9 : 7, 0.36f, 0.13f, 0.24f, leaves, 0.42f, seed);
            if (full) Blades(k, Vector3.up * 0.04f, 7, 0.32f, 0.12f, 0.5f, leaves, 0.6f, seed + 7);
            Blades(k, Vector3.up * 0.05f, full ? 5 : 4, 0.27f, 0.1f, 0.76f, leaves, 0.75f, seed + 13);
            if (Th(seed, 91) > 0.8f)
            {
                var top = new Vector3(Ts(seed, 92) * 0.1f, 1.05f, Ts(seed, 93) * 0.08f);
                Stave(k, Vector3.up * 0.05f, top, 0.022f, 0.012f, 3, Hue(0x7C8A4E), Hue(0xA58E56));
                for (int i = 0; i < 4; i++)
                    Puff(k, Vector3.Lerp(Vector3.zero, top, 0.68f + i * 0.11f) + new Vector3((i % 2 == 0 ? 0.07f : -0.07f) * (1.3f - i * 0.25f), 0f, 0f), new Vector3(0.05f, 0.025f, 0.05f), 3, 0.14f, Leaf.Petals, Leaf.Petals, Gold, 0.4f, 1.1f, seed + i);
            }
            k.Pop();
        }

        /// <summary>A yucca: a shaggy trunk in its skirt of dead leaves, under a burst of stiff green blades.</summary>
        public static void Yucca(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            int heads = Th(seed, 1) > 0.65f && Flora.Detail > 0 ? 2 : 1;
            for (int h = 0; h < heads; h++)
            {
                float tall = (0.28f + 0.42f * Th(seed, 2 + h)) * (h == 0 ? 1f : 0.72f);
                var top = new Vector3(Ts(seed, 4 + h) * 0.08f + h * 0.2f, tall, Ts(seed, 6 + h) * 0.06f);
                Stave(k, new Vector3(h * 0.05f, -0.02f, 0f), top, 0.065f, 0.05f, Ring(5), BarkBrown * 0.7f, BarkBrown);
                Blades(k, top, Flora.Detail > 0 ? 7 : 4, 0.2f, 0.07f, -0.5f, DeadSkirt, 0.5f, seed + 5 + h);
                Blades(k, top, Flora.Detail > 0 ? 11 : 6, 0.36f, 0.062f, 0.16f, YuccaGreen, 0.4f, seed + 11 + h);
                Blades(k, top, Flora.Detail > 0 ? 9 : 5, 0.36f, 0.056f, 0.55f, YuccaGreen, 0.7f, seed + 17 + h);
                if (h == 0 && Th(seed, 8) > 0.7f)
                {
                    var tip = top + new Vector3(0.02f, 0.7f, 0f);
                    Stave(k, top, tip, 0.018f, 0.01f, 3, Hue(0x8A8450), Hue(0xB8A878));
                    var cream = new Leafage(0xA89A74, 0xE4D9B6, 0xFFF8E4);
                    Puff(k, Vector3.Lerp(top, tip, 0.8f), new Vector3(0.05f, 0.17f, 0.05f), 7, 0.13f, Leaf.Petals, Leaf.Petals, cream, 0.3f, 1.1f, seed);
                }
            }
            k.Pop();
        }

        /// <summary>A prickly pear: flat oval pads growing from one another, magenta or yellow flowers along their rims.</summary>
        public static void PricklyPear(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            int low = 3 + (int)(Th(seed, 1) * 2.9f);
            var bloom = Th(seed, 2) > 0.5f ? new Leafage(0x8C2148, 0xD8437A, 0xF58AB0) : new Leafage(0xB5761C, 0xEDB93A, 0xFFE27A);
            bool blooms = Th(seed, 3) > 0.3f;
            for (int i = 0; i < low; i++)
            {
                float a = i * 2.4f + seed, d = i == 0 ? 0f : 0.13f + 0.05f * Th(seed, 10 + i);
                var foot = new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                Pad(k, foot, a * 57.3f + 90f, Ts(seed, 20 + i) * 24f, 0.155f, seed + i, out var top);
                if (Flora.Detail > 0)
                    for (int j = 0; j < 2; j++)
                        if (Th(seed, 30 + i * 2 + j) > 0.3f)
                        {
                            Pad(k, top + new Vector3(0f, -0.04f, 0f), a * 57.3f + 90f + Ts(seed, 40 + i * 2 + j) * 50f, (j == 0 ? -34f : 30f) + Ts(seed, 50 + i) * 12f, 0.12f, seed + i * 7 + j, out var tip);
                            if (blooms) Bloom(k, tip, bloom, seed + i * 3 + j);
                        }
                if (blooms) Bloom(k, top, bloom, seed + i);
            }
            k.Pop();
        }

        static void Bloom(MeshKit k, Vector3 at, in Leafage c, int seed)
        {
            Puff(k, at + Vector3.up * 0.015f, new Vector3(0.035f, 0.012f, 0.03f), 2, 0.11f, Leaf.Petals, Leaf.Petals, c, 0.5f, 1.1f, seed, 0f);
        }

        // One pad standing on foot: turned by yaw, leaning by roll.
        static void Pad(MeshKit k, Vector3 foot, float yaw, float roll, float tall, int seed, out Vector3 top)
        {
            var rot = Quaternion.Euler(0f, yaw, roll);
            k.Push(Matrix4x4.TRS(foot, rot, Vector3.one));
            k.Blob(new Vector3(0f, tall * 0.92f, 0f), new Vector3(tall * 0.78f, tall, 0.036f), 6, Flora.Detail > 0 ? 3 : 2, seed % 3 == 2 ? Swatch.Juniper : Swatch.Cactus, 0.05f, seed);
            k.Pop();
            top = foot + rot * new Vector3(0f, tall * 1.88f, 0f);
        }

        /// <summary>Sagebrush: a round silver-green head of fine twigs, often with straw-yellow flower spikes.</summary>
        public static void Sagebrush(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            var leaves = SageGrey.Toward(Th(seed, 90) > 0.6f ? Hue(0xB0A764) : Hue(0x8E9C72), Th(seed, 91) * 0.6f);
            Brush(k, leaves, seed, 0.27f);
            // The round grey head.
            Puff(k, new Vector3(0f, 0.17f, 0f), new Vector3(0.23f, 0.16f, 0.23f), 9, 0.24f, Leaf.Fine, Leaf.Fine, leaves, 0.1f, 1.05f, seed + 3, 0.25f);
            k.Pop();
        }

        /// <summary>A dry bush: the same head, brown and bare.</summary>
        public static void BrownBrush(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            Brush(k, BrushBrown, seed, 0.27f);
            k.Pop();
        }

        static void Brush(MeshKit k, in Leafage leaves, int seed, float r)
        {
            // Sprays standing round the root, the near ones lower, then a clump on top.
            int n = Flora.Detail > 0 ? 7 : 4;
            var cell = Flora.CellRect(Leaf.Sage);
            for (int i = 0; i < n; i++)
            {
                float a = (i + Ts(seed, i) * 0.25f) * Mathf.PI * 2f / n + seed, s = r * (0.85f + 0.35f * Th(seed, 10 + i));
                var dir = k.Inward(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)));
                var side = k.Inward(new Vector3(1f, 0f, Ts(seed, 20 + i) * 0.7f)) * s * 0.8f;
                var foot = dir * (r * 0.28f);
                var head = foot + dir * (s * 0.5f) + Vector3.up * (s * 1.15f);
                var nUp = Vector3.up + dir * 0.7f;
                float lit = 0.5f + 0.3f * Mathf.Sin(a) * -0.6f + Ts(seed, 30 + i) * 0.12f;
                k.Card(foot - side, head - side, head + side, foot + side, nUp, nUp, nUp, nUp, cell, Tint(leaves.At(lit - 0.45f), 0f), Tint(leaves.At(lit + 0.3f), 0.3f));
            }
        }

        /// <summary>An ocotillo: a fan of long thorny whips from one root, each tipped with a scarlet flower.</summary>
        public static void Ocotillo(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            int whips = (Flora.Detail > 0 ? 7 : 5) + (int)(Th(seed, 1) * 3f);
            var cell = Flora.CellRect(Leaf.Whip);
            var eye = k.Inward(new Vector3(0f, 0.6f, -0.8f));
            Color foot = Hue(0x6C5A3E), stem = Hue(0x7F8A4C), tipC = Hue(0xE0482A);
            for (int i = 0; i < whips; i++)
            {
                float a = i * Mathf.PI * 2f / whips + Ts(seed, 10 + i) * 0.3f, lean = 0.22f + 0.28f * Th(seed, 20 + i), len = 0.95f + 0.55f * Th(seed, 30 + i);
                var dir = new Vector3(Mathf.Cos(a) * lean, 1f, Mathf.Sin(a) * lean).normalized;
                var mid = dir * (len * 0.55f); var tip = mid + (dir + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.2f).normalized * (len * 0.45f);
                var side = Vector3.Cross(dir, eye).normalized * 0.05f;
                k.Card(-side, mid - side, mid + side, side, eye, eye, eye, eye, cell, Tint(foot, 0f), Tint(stem, 0.2f));
                k.Card(mid - side, tip - side * 0.7f, tip + side * 0.7f, mid + side, eye, eye, eye, eye, cell, Tint(stem, 0.2f), Tint(Color.Lerp(stem, tipC, 0.5f), 0.7f));
                if (Th(seed, 40 + i) > 0.35f)
                {
                    var s = side * 0.9f; var up = dir * 0.13f;
                    k.Card(tip - s - up * 0.3f, tip - s + up, tip + s + up, tip + s - up * 0.3f, eye, eye, eye, eye, Flora.CellRect(Leaf.Bough), Tint(tipC * 0.8f, 0.7f), Tint(tipC * 1.1f, 0.8f));
                }
            }
            k.Pop();
        }

        /// <summary>A patch of small flowers over short grass, all of one colour.</summary>
        public static void FlowerPatch(MeshKit k, Vector3 at, float yaw, float scale, int seed, in Leafage petals, in Leafage grass)
        {
            GrassTuft(k, at, yaw, scale * 0.9f, seed, grass);
            k.Push(at, yaw, scale);
            for (int i = 0; i < (Flora.Detail > 0 ? 3 : 1); i++)
            {
                var c = new Vector3(Ts(seed, 10 + i) * 0.16f, 0.13f + 0.05f * Th(seed, 20 + i), Ts(seed, 30 + i) * 0.14f);
                var right = k.Inward(Vector3.right) * 0.17f; var up = k.Inward(new Vector3(0f, 0.45f, 0.9f)) * 0.15f;
                k.Card(c - right - up, c - right + up, c + right + up, c + right - up, Vector3.up, Vector3.up, Vector3.up, Vector3.up, Flora.CellRect(Leaf.Petals), Tint(petals.At(0.5f), 0.5f), Tint(petals.At(0.95f), 0.6f));
            }
            k.Pop();
        }

        /// <summary>A tuft of grass in two given swatches (frosted, ashen, sea-green, golden).</summary>
        public static void TuftOf(MeshKit k, Vector3 at, float yaw, float scale, int seed, Swatch a0, Swatch a1, float height = 0.22f)
        {
            var grass = Leafage.Of(a0, a1);
            GrassTuft(k, at, yaw, scale * (0.75f + height * 1.6f), seed, grass);
            if (Flora.Detail > 0) GrassTuft(k, at + new Vector3(Ts(seed, 5) * 0.2f, 0f, 0.1f + Th(seed, 6) * 0.1f), yaw, scale * (0.5f + height * 1.6f), seed + 1, grass, height > 0.3f);
        }

        /// <summary>A stand of tall prairie grass, gold over green.</summary>
        public static void TallGrass(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            int n = Flora.Detail > 0 ? 4 : 2;
            for (int i = 0; i < n; i++)
            {
                float a = i * 2.4f + seed, d = i == 0 ? 0f : 0.14f + 0.12f * Th(seed, 2 + i);
                GrassTuft(k, at + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d) * scale, yaw, scale * (0.95f + 0.4f * Th(seed, 8 + i)), seed + i, i == 1 ? GreenGrass : Straw, i != 1);
            }
        }

        /// <summary>Prairie flowers: grass with bright heads over it, yellow, white or red.</summary>
        public static void Wildflowers(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            float c = Th(seed, 3);
            FlowerPatch(k, at, yaw, scale * 1.15f, seed, c < 0.4f ? Gold : c < 0.7f ? Magenta : new Leafage(0xB8AE94, 0xEDE6D2, 0xFFFFFF), GreenGrass);
        }

        /// <summary>A fallen, bleached trunk with a snapped branch.</summary>
        public static void DeadLog(MeshKit k, Vector3 at, float yaw, float scale, int seed) { FallenTrunk(k, at, yaw, scale * 0.9f, seed); }

        /// <summary>A gnarled dead tree, bare and grey.</summary>
        public static void Snag(MeshKit k, Vector3 at, float yaw, float scale, int seed) { Bare(k, at, yaw, scale, seed, BarkGrey, 1.05f, 0.5f, 0f); }
    }
}
