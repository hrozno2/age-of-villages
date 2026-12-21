using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>Trees and scenery written straight into a caller's kit, so the map can combine thousands into a few meshes.</summary>
    public static partial class PlaceholderModels
    {
        /// <summary>A lumpy, half-buried boulder.</summary>
        public static void Rock(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            if (k.TakeRock(RockKind.Stone, at, scale, seed)) return;
            k.Push(at, yaw, scale);
            float w = 0.22f + Noise.Hash(seed, 2, 7) * 0.14f;
            k.Blob(new Vector3(0, -0.04f, 0), new Vector3(w, 0.17f, w * 0.8f), 6, 3, Noise.Hash(seed, 3, 7) > 0.5f ? Swatch.Rock : Swatch.RockDark, 0.2f, seed);
            if (Noise.Hash(seed, 4, 7) > 0.55f)
                k.Blob(new Vector3(w * 0.9f, -0.03f, 0.05f), new Vector3(w * 0.5f, 0.1f, w * 0.45f), 5, 3, Swatch.Rock, 0.2f, seed + 3);
            k.Pop();
        }

        /// <summary>A saguaro: a deep-ribbed trunk with upturned arms, some with a crown of white flowers.</summary>
        public static void Cactus(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            float r = 0.095f, tall = 0.85f + Noise.Hash(seed, 4, 9) * 0.4f;
            int ribs = GameSettings.Quality <= 0 ? 4 : 6;
            Ribbed(k, Vector3.zero, new Vector3(0f, tall, 0f), r, ribs);
            int arms = Noise.Hash(seed, 5, 9) > 0.75f ? 3 : Noise.Hash(seed, 5, 9) > 0.3f ? 2 : 1;
            for (int i = 0; i < arms; i++)
            {
                float a = i * 2.6f + Noise.Hash(seed, 10 + i, 9) * 0.6f, y = tall * (0.32f + 0.2f * Noise.Hash(seed, 6 + i, 9)), reach = 0.2f + 0.05f * i;
                var out1 = new Vector3(Mathf.Cos(a) * reach, y + 0.07f, Mathf.Sin(a) * reach);
                k.Beam(new Vector3(0f, y, 0f), out1 + Vector3.up * 0.02f, r * 1.1f, Swatch.Cactus);
                Ribbed(k, out1 - Vector3.up * 0.03f, out1 + Vector3.up * (0.24f + 0.24f * Noise.Hash(seed, 13 + i, 9)), r * 0.72f, ribs - 1);
            }
            if (Noise.Hash(seed, 17, 9) > 0.5f)
                for (int i = 0; i < 3; i++) k.Blob(new Vector3(Mathf.Cos(i * 2.1f) * r * 0.6f, tall + r * 0.5f, Mathf.Sin(i * 2.1f) * r * 0.6f), Vector3.one * 0.03f, 4, 2, Swatch.Snow);
            k.Pop();
        }

        // A fluted column, standing, with a rounded head: every second edge is a rib.
        static void Ribbed(MeshKit k, Vector3 foot, Vector3 head, float r, int ribs)
        {
            int n = ribs * 2;
            var tip = head + Vector3.up * (r * 0.75f);
            for (int i = 0; i < n; i++)
            {
                float a0 = Mathf.PI * 2f * i / n, a1 = Mathf.PI * 2f * (i + 1) / n, r0 = i % 2 == 0 ? r * 1.12f : r * 0.78f, r1 = i % 2 == 0 ? r * 0.78f : r * 1.12f;
                var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * r0; var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * r1;
                k.Quad(foot + d0 * 0.9f, head + d0, head + d1, foot + d1 * 0.9f, Swatch.Cactus);
                k.Tri(head + d0, tip, head + d1, Swatch.Cactus, 0.8f, 1f);
            }
        }

        /// <summary>A tuft of dry grass blades.</summary>
        public static void Tuft(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f + Noise.Hash(seed, i, 11) * 30f;
                var dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
                var tip = dir * 0.12f + Vector3.up * (0.16f + Noise.Hash(seed, i, 12) * 0.1f);
                var side = Quaternion.Euler(0, a + 90f, 0) * Vector3.forward * 0.035f;
                k.Tri(-side, tip, side, i % 2 == 0 ? Swatch.Tuft : Swatch.Hay, 0f, 1f);
                k.Tri(side, tip, -side, i % 2 == 0 ? Swatch.Tuft : Swatch.Hay, 0f, 1f);
            }
            k.Pop();
        }

        /// <summary>A dry tumbleweed-like bush.</summary>
        public static void DryBush(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            k.Blob(new Vector3(0, 0.12f, 0), new Vector3(0.2f, 0.15f, 0.2f), 6, 3, Swatch.Tuft, 0.25f, seed);
            k.Blob(new Vector3(0.1f, 0.08f, -0.06f), new Vector3(0.12f, 0.1f, 0.12f), 5, 3, Swatch.Bark, 0.25f, seed + 2);
            k.Pop();
        }

        /// <summary>
        /// A red-rock mesa for the far horizon: an irregular, lobed table of banded cliffs with narrow ledges between
        /// the bands, a darker cap rock, a talus apron and fallen blocks round its foot.
        /// </summary>
        public static void Mesa(MeshKit k, Vector3 at, float yaw, float radius, float height, int seed)
        {
            k.Push(at, yaw, 1f);
            RockTable(k, radius, height, 3 + (int)(Noise.Hash(seed, 1, 13) * 2f), 0.22f, 0.12f, seed);
            int blocks = 4 + (int)(Noise.Hash(seed, 2, 13) * 5f);
            for (int i = 0; i < blocks; i++)
            {
                float a = (i + Noise.Hash(seed, i, 18) * 0.6f) * Mathf.PI * 2f / blocks;
                float d = radius * (1.25f + Noise.Hash(seed, i, 19) * 0.35f);
                RedBoulder(k, new Vector3(Mathf.Cos(a) * d, -0.1f, Mathf.Sin(a) * d), a * 57f, 1.4f + Noise.Hash(seed, i, 20) * 2.2f, seed * 7 + i);
            }
            k.Pop();
        }

        /// <summary>A trail marker: a weathered post with a small plank sign, set beside a lane.</summary>
        public static void TrailPost(MeshKit k, Vector3 at, float yaw, int seed)
        {
            k.Push(at, yaw, 1f);
            k.Beam(Vector3.zero, new Vector3(0, 0.62f, 0), 0.07f, Swatch.TimberDark);
            k.Block(new Vector3(0.1f, 0.42f, 0), new Vector3(0.3f, 0.12f, 0.03f), Swatch.Weathered);
            k.Blob(new Vector3(0, 0.02f, 0), new Vector3(0.12f, 0.06f, 0.12f), 5, 2, Swatch.RockDark, 0.2f, seed);
            k.Pop();
        }

        /// <summary>A sun-bleached cattle skull on a stake: the sign of a monster camp.</summary>
        public static void SkullPost(MeshKit k, Vector3 at, float yaw, float scale)
        {
            k.Push(at, yaw, scale);
            k.Beam(Vector3.zero, new Vector3(0, 0.75f, 0), 0.06f, Swatch.Bark);
            k.Blob(new Vector3(0, 0.78f, 0.03f), new Vector3(0.1f, 0.08f, 0.12f), 6, 3, Swatch.Canvas);
            k.Beam(new Vector3(-0.08f, 0.82f, 0.02f), new Vector3(-0.26f, 0.95f, 0.0f), 0.035f, Swatch.Canvas);
            k.Beam(new Vector3(0.08f, 0.82f, 0.02f), new Vector3(0.26f, 0.95f, 0.0f), 0.035f, Swatch.Canvas);
            k.Pop();
        }

        /// <summary>A lightning-struck dead tree: a bare split trunk with two crooked limbs.</summary>
        public static void DeadTree(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            k.Cylinder(Vector3.zero, 0.12f, 0.07f, 1.3f, 6, Swatch.FeltBlack, Swatch.Bark);
            k.Beam(new Vector3(0, 0.9f, 0), new Vector3(0.45f, 1.45f, 0.1f), 0.05f, Swatch.Bark);
            k.Beam(new Vector3(0, 1.05f, 0), new Vector3(-0.35f, 1.6f, -0.12f), 0.04f, Swatch.FeltBlack);
            k.Beam(new Vector3(0.3f, 1.25f, 0.06f), new Vector3(0.5f, 1.2f, 0.32f), 0.03f, Swatch.Bark);
            k.Pop();
        }

        /// <summary>A red-rock boulder from the arroyo's banks.</summary>
        public static void RedBoulder(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            if (k.TakeRock(RockKind.Boulder, at, scale, seed)) return;
            k.Push(at, yaw, scale);
            float w = 0.3f + Noise.Hash(seed, 2, 17) * 0.2f;
            k.Blob(new Vector3(0, -0.05f, 0), new Vector3(w, 0.24f, w * 0.75f), 6, 3, Noise.Hash(seed, 3, 17) > 0.5f ? Swatch.Mesa : Swatch.MesaLight, 0.22f, seed);
            k.Pop();
        }
    }
}
