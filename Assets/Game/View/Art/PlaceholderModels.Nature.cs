using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>Trees and scenery written straight into a caller's kit, so the map can combine thousands into a few meshes.</summary>
    public static partial class PlaceholderModels
    {
        /// <summary>
        /// A desert pinyon pine: a short, crooked trunk that forks low under a broad, uneven crown of a few dark
        /// clumps, wider than tall, the sunlit top a shade lighter. Reads as dry-country woodland, not alpine forest.
        /// </summary>
        public static void Pine(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            float lean = (Noise.Hash(seed, 1, 5) - 0.5f) * 0.16f;
            var fork = new Vector3(lean, 0.34f, 0f);
            k.Beam(Vector3.zero, fork, 0.13f, Swatch.Bark);
            k.Beam(fork, fork + new Vector3(0.2f, 0.26f, 0.06f), 0.08f, Swatch.Bark);
            k.Beam(fork, fork + new Vector3(-0.18f, 0.24f, -0.08f), 0.08f, Swatch.Bark);
            int clumps = 3 + (Noise.Hash(seed, 2, 5) > 0.5f ? 1 : 0);
            for (int i = 0; i < clumps; i++)
            {
                float a = (i + Noise.Hash(seed, i, 6) * 0.5f) * Mathf.PI * 2f / clumps;
                float d = 0.2f + Noise.Hash(seed, i, 7) * 0.08f;
                float h = 0.62f + Noise.Hash(seed, i, 8) * 0.14f;
                float r = 0.3f + Noise.Hash(seed, i, 9) * 0.08f;
                k.Blob(new Vector3(lean + Mathf.Cos(a) * d, h, Mathf.Sin(a) * d), new Vector3(r, r * 0.68f, r), 7, 3, Swatch.Pine, 0.16f, seed + i * 3);
            }
            k.Blob(new Vector3(lean * 1.2f, 0.86f, 0.02f), new Vector3(0.3f, 0.2f, 0.28f), 6, 3, Swatch.PineLight, 0.14f, seed + 17);
            k.Pop();
        }

        /// <summary>A round juniper or cottonwood crown on a stubby trunk.</summary>
        public static void Juniper(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            k.Cylinder(Vector3.zero, 0.08f, 0.06f, 0.35f, 6, Swatch.Bark, Swatch.Bark);
            k.Blob(new Vector3(0, 0.62f, 0), new Vector3(0.42f, 0.38f, 0.4f), 7, 4, Swatch.Juniper, 0.12f, seed);
            k.Blob(new Vector3(0.18f, 0.8f, 0.08f), new Vector3(0.24f, 0.22f, 0.24f), 6, 3, Swatch.PineLight, 0.1f, seed + 1);
            k.Pop();
        }

        /// <summary>A lumpy, half-buried boulder.</summary>
        public static void Rock(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            float w = 0.22f + Noise.Hash(seed, 2, 7) * 0.14f;
            k.Blob(new Vector3(0, -0.04f, 0), new Vector3(w, 0.17f, w * 0.8f), 6, 3, Noise.Hash(seed, 3, 7) > 0.5f ? Swatch.Rock : Swatch.RockDark, 0.2f, seed);
            if (Noise.Hash(seed, 4, 7) > 0.55f)
                k.Blob(new Vector3(w * 0.9f, -0.03f, 0.05f), new Vector3(w * 0.5f, 0.1f, w * 0.45f), 5, 3, Swatch.Rock, 0.2f, seed + 3);
            k.Pop();
        }

        /// <summary>A saguaro: a ribbed trunk with one or two upturned arms.</summary>
        public static void Cactus(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            const float r = 0.075f;
            k.Cylinder(Vector3.zero, r, r * 0.9f, 0.75f, 7, Swatch.Cactus, Swatch.Cactus);
            k.Blob(new Vector3(0, 0.75f, 0), new Vector3(r * 0.9f, r * 0.7f, r * 0.9f), 7, 2, Swatch.Cactus);
            int arms = Noise.Hash(seed, 5, 9) > 0.4f ? 2 : 1;
            for (int i = 0; i < arms; i++)
            {
                float side = i == 0 ? 1f : -1f, y = 0.3f + Noise.Hash(seed, 6 + i, 9) * 0.2f;
                k.Beam(new Vector3(side * r * 0.6f, y, 0), new Vector3(side * 0.2f, y + 0.04f, 0), r * 1.2f, Swatch.Cactus);
                k.Cylinder(new Vector3(side * 0.2f, y - 0.02f, 0), r * 0.75f, r * 0.7f, 0.25f + Noise.Hash(seed, 8, 9) * 0.1f, 6, Swatch.Cactus, Swatch.Cactus);
            }
            k.Pop();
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
            k.Push(at, yaw, scale);
            float w = 0.3f + Noise.Hash(seed, 2, 17) * 0.2f;
            k.Blob(new Vector3(0, -0.05f, 0), new Vector3(w, 0.24f, w * 0.75f), 6, 3, Noise.Hash(seed, 3, 17) > 0.5f ? Swatch.Mesa : Swatch.MesaLight, 0.22f, seed);
            k.Pop();
        }
    }
}
