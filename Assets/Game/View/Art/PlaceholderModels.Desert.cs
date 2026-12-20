using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The desert's props, written straight into a caller's kit so the scatter merges thousands into a few meshes:
    /// cactus kinds, brush, dead wood, rock piles and boulders, buttes and hoodoos, mountains for the far ring, bones,
    /// a broken wagon, fence runs, a cold camp, and the rusting wreckage of the First Landing.
    /// </summary>
    public static partial class PlaceholderModels
    {
        // ---- Plants ----

        /// <summary>A squat ribbed barrel cactus with a crown of yellow blooms.</summary>
        public static void BarrelCactus(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            float r = 0.12f + Noise.Hash(seed, 1, 31) * 0.05f, h = 0.16f + Noise.Hash(seed, 2, 31) * 0.1f;
            k.Cylinder(Vector3.zero, r, r * 1.05f, h, 9, Swatch.Cactus, Swatch.Cactus, false);
            k.Blob(new Vector3(0, h, 0), new Vector3(r * 1.02f, r * 0.7f, r * 1.02f), 9, 2, Swatch.Cactus);
            if (Noise.Hash(seed, 3, 31) > 0.35f)
                for (int i = 0; i < 3; i++)
                {
                    float a = i * 2.1f + seed;
                    k.Blob(new Vector3(Mathf.Cos(a) * r * 0.35f, h + r * 0.62f, Mathf.Sin(a) * r * 0.35f), Vector3.one * 0.03f, 5, 2, Swatch.Hay);
                }
            k.Pop();
        }

        /// <summary>A prickly pear: flat oval pads growing from one another.</summary>
        public static void PricklyPear(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            int pads = 3 + (int)(Noise.Hash(seed, 1, 33) * 4f);
            var p = new Vector3(0, 0.1f, 0);
            for (int i = 0; i < pads; i++)
            {
                float a = Noise.Hash(seed, i, 34) * 360f;
                k.Push(Matrix4x4.TRS(p, Quaternion.Euler(0, a, (Noise.Hash(seed, i, 35) - 0.5f) * 50f), Vector3.one));
                k.Blob(Vector3.zero, new Vector3(0.11f, 0.13f, 0.035f), 7, 3, i % 3 == 2 ? Swatch.Juniper : Swatch.Cactus, 0.06f, seed + i);
                k.Pop();
                var dir = Quaternion.Euler(0, a, 0) * Vector3.right;
                p = (i % 2 == 0 ? new Vector3(0, 0.1f, 0) : p) + dir * 0.1f + Vector3.up * 0.1f;
            }
            k.Pop();
        }

        /// <summary>An ocotillo: a fan of long thorny whips from one root, tipped red-brown.</summary>
        public static void Ocotillo(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            int whips = 6 + (int)(Noise.Hash(seed, 1, 37) * 5f);
            for (int i = 0; i < whips; i++)
            {
                float a = i * Mathf.PI * 2f / whips + Noise.Hash(seed, i, 38) * 0.5f;
                float lean = 0.12f + Noise.Hash(seed, i, 39) * 0.22f;
                float len = 1f + Noise.Hash(seed, i, 40) * 0.7f;
                var dir = new Vector3(Mathf.Cos(a) * lean, 1f, Mathf.Sin(a) * lean).normalized;
                var mid = dir * len * 0.55f;
                var tip = mid + (dir + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.15f).normalized * len * 0.45f;
                k.Beam(Vector3.zero, mid, 0.035f, Swatch.Bark);
                k.Beam(mid, tip, 0.025f, Noise.Hash(seed, i, 41) > 0.5f ? Swatch.Cactus : Swatch.Bark);
                if (Noise.Hash(seed, i, 42) > 0.6f) k.Blob(tip, Vector3.one * 0.035f, 4, 2, Swatch.Brick);
            }
            k.Pop();
        }

        /// <summary>A yucca: a shaggy short trunk under a spiky ball of leaves.</summary>
        public static void Yucca(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            float h = 0.35f + Noise.Hash(seed, 1, 43) * 0.45f;
            k.Cylinder(Vector3.zero, 0.07f, 0.06f, h, 6, Swatch.Bark, Swatch.Bark);
            k.Blob(new Vector3(0, h * 0.75f, 0), new Vector3(0.09f, h * 0.2f, 0.09f), 6, 2, Swatch.Hay, 0.2f, seed);
            Rosette(k, new Vector3(0, h, 0), 12, 0.34f, 0.62f, Swatch.Juniper, Swatch.PineLight, seed);
            if (Noise.Hash(seed, 2, 43) > 0.6f)
                k.Beam(new Vector3(0, h, 0), new Vector3(0.02f, h + 0.55f, 0.01f), 0.02f, Swatch.Canvas);
            k.Pop();
        }

        /// <summary>An agave: a low rosette of long pointed blue-green leaves.</summary>
        public static void Agave(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            Rosette(k, Vector3.zero, 9, 0.38f, 0.28f, Swatch.Juniper, Swatch.Cactus, seed);
            k.Pop();
        }

        // Leaves from one point: each a pointed blade, rising at an angle, both faces drawn.
        static void Rosette(MeshKit k, Vector3 c, int leaves, float length, float rise, Swatch a, Swatch b, int seed)
        {
            for (int i = 0; i < leaves; i++)
            {
                float ang = i * Mathf.PI * 2f / leaves + Noise.Hash(seed, i, 44) * 0.4f;
                float up = rise * (0.5f + Noise.Hash(seed, i, 45) * 0.8f);
                var dir = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
                var side = new Vector3(-dir.z, 0, dir.x) * 0.045f;
                var tip = c + dir * length + Vector3.up * up;
                var s = i % 2 == 0 ? a : b;
                k.Tri(c - side, tip, c + side, s, 0f, 1f);
                k.Tri(c + side, tip, c - side, s, 0f, 1f);
            }
        }

        /// <summary>Grey-green sagebrush: a low clump of soft blobs.</summary>
        public static void Sagebrush(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            int n = 3 + (int)(Noise.Hash(seed, 1, 47) * 3f);
            for (int i = 0; i < n; i++)
            {
                float a = i * 2.4f + seed * 0.3f, d = 0.06f + Noise.Hash(seed, i, 48) * 0.12f;
                float s = 0.11f + Noise.Hash(seed, i, 49) * 0.08f;
                k.Blob(new Vector3(Mathf.Cos(a) * d, s * 0.7f, Mathf.Sin(a) * d), new Vector3(s, s * 0.8f, s), 6, 3,
                    i % 2 == 0 ? Swatch.Weathered : Swatch.Juniper, 0.25f, seed + i);
            }
            k.Pop();
        }

        /// <summary>A fallen, bleached log with a snapped branch.</summary>
        public static void DeadLog(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            float len = 0.9f + Noise.Hash(seed, 1, 51) * 0.6f;
            k.Beam(new Vector3(-len * 0.5f, 0.07f, 0), new Vector3(len * 0.5f, 0.06f, 0.05f), 0.13f, Swatch.Weathered);
            k.Beam(new Vector3(len * 0.15f, 0.1f, 0), new Vector3(len * 0.35f, 0.3f, 0.2f), 0.05f, Swatch.Weathered);
            k.Blob(new Vector3(-len * 0.5f, 0.08f, 0), new Vector3(0.1f, 0.12f, 0.12f), 5, 2, Swatch.Bark, 0.3f, seed);
            k.Pop();
        }

        /// <summary>A gnarled dead tree, bare and grey, bent by the wind.</summary>
        public static void Snag(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            float lean = (Noise.Hash(seed, 1, 53) - 0.5f) * 0.3f;
            var top = new Vector3(lean, 1.1f, 0.05f);
            k.Cylinder(Vector3.zero, 0.09f, 0.06f, 0.5f, 6, Swatch.Weathered, Swatch.Weathered);
            k.Beam(new Vector3(0, 0.45f, 0), top, 0.07f, Swatch.Weathered);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 1.7f + seed;
                var from = Vector3.Lerp(new Vector3(0, 0.45f, 0), top, 0.3f + i * 0.2f);
                var to = from + new Vector3(Mathf.Cos(a) * 0.35f, 0.2f + Noise.Hash(seed, i, 54) * 0.25f, Mathf.Sin(a) * 0.35f);
                k.Beam(from, to, 0.03f, i % 2 == 0 ? Swatch.Weathered : Swatch.Bark);
            }
            k.Pop();
        }

        // ---- Rock ----

        /// <summary>A pile of three to six rocks leaning on one another.</summary>
        public static void RockPile(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            if (k.TakeRock(RockKind.Pile, at, scale, seed)) return;
            k.Push(at, yaw, scale);
            int n = 3 + (int)(Noise.Hash(seed, 1, 57) * 4f);
            for (int i = 0; i < n; i++)
            {
                float a = i * 2.3f + seed * 0.7f, d = i == 0 ? 0f : 0.18f + Noise.Hash(seed, i, 58) * 0.2f;
                float s = (i == 0 ? 1.3f : 0.7f) + Noise.Hash(seed, i, 59) * 0.5f;
                var p = new Vector3(Mathf.Cos(a) * d, i == n - 1 && n > 3 ? 0.2f : 0f, Mathf.Sin(a) * d);
                if (Noise.Hash(seed, i, 60) > 0.7f) RedBoulder(k, p, a * 50f, s * 0.75f, seed + i);
                else Rock(k, p, a * 50f, s, seed + i);
            }
            k.Pop();
        }

        /// <summary>A big weathered boulder, cracked, with a few chips at its foot.</summary>
        public static void Boulder(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            if (k.TakeRock(RockKind.Big, at, scale, seed)) return;
            k.Push(at, yaw, scale);
            bool red = Noise.Hash(seed, 1, 61) > 0.5f;
            float w = 0.5f + Noise.Hash(seed, 2, 61) * 0.3f;
            k.Blob(new Vector3(0, -0.06f, 0), new Vector3(w, 0.42f, w * 0.8f), 7, 4, red ? Swatch.Mesa : Swatch.Rock, 0.16f, seed);
            k.Blob(new Vector3(w * 0.3f, 0.26f, -0.05f), new Vector3(w * 0.55f, 0.22f, w * 0.5f), 6, 3, red ? Swatch.MesaLight : Swatch.RockDark, 0.18f, seed + 1);
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.1f + seed;
                Rock(k, new Vector3(Mathf.Cos(a) * w * 1.3f, 0, Mathf.Sin(a) * w * 1.3f), a * 40f, 0.45f, seed + 10 + i);
            }
            k.Pop();
        }

        /// <summary>A hoodoo: a thin column of soft red rock wearing a hard pale cap.</summary>
        public static void Hoodoo(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            if (k.TakeRock(RockKind.Hoodoo, at, scale, seed)) return;
            k.Push(at, yaw, scale);
            float h = 1.4f + Noise.Hash(seed, 1, 63) * 1.4f;
            k.Cylinder(Vector3.zero, 0.42f, 0.3f, h * 0.3f, 7, Swatch.Mesa, Swatch.Mesa, false);
            k.Cylinder(new Vector3(0, h * 0.3f, 0), 0.3f, 0.2f, h * 0.35f, 7, Swatch.MesaLight, Swatch.MesaLight, false, 20f);
            k.Cylinder(new Vector3(0, h * 0.65f, 0), 0.2f, 0.24f, h * 0.3f, 7, Swatch.Mesa, Swatch.Mesa, false, 40f);
            k.Blob(new Vector3(0, h * 0.97f, 0), new Vector3(0.38f, 0.14f, 0.34f), 7, 3, Swatch.Stone, 0.1f, seed);
            k.Pop();
        }

        /// <summary>A butte: a tall narrow table of rock, cliffs on every side, on a wide talus skirt, for the map's edge.</summary>
        public static void Butte(MeshKit k, Vector3 at, float yaw, float radius, float height, int seed)
        {
            k.Push(at, yaw, 1f);
            RockTable(k, radius, height, 3 + (int)(Noise.Hash(seed, 1, 65) * 2f), 0.45f, 0.06f, seed);
            k.Pop();
        }

        /// <summary>
        /// A faceted table of rock centred on the kit's origin: a talus apron, then bands of cliff whose outline is
        /// lobed by noise (so no two are round), each band a little inset on the one below with a pale ledge, the top
        /// band dark cap rock with a flat top. apron: how far the talus spreads (fraction of radius); taper: how much
        /// each band narrows.
        /// </summary>
        public static void RockTable(MeshKit k, float radius, float height, int bands, float apron, float taper, int seed)
        {
            const int sides = 14;
            var ring = new Vector3[sides];
            var next = new Vector3[sides];
            float step = Mathf.PI * 2f / sides;
            // The apron: from wide at ground level up to the cliff foot.
            float footY = height * 0.12f;
            for (int i = 0; i < sides; i++)
            {
                float a = i * step, l = Lobe(i, 0, seed);
                ring[i] = new Vector3(Mathf.Cos(a) * radius * l * (1f + apron), -0.4f, Mathf.Sin(a) * radius * l * (1f + apron));
                next[i] = new Vector3(Mathf.Cos(a) * radius * l, footY, Mathf.Sin(a) * radius * l);
            }
            Band(k, ring, next, Swatch.MesaLight);
            float y = footY;
            float scale = 1f;
            float bandH = (height - footY) / bands;
            for (int b = 0; b < bands; b++)
            {
                bool cap = b == bands - 1;
                float h = bandH * (0.8f + Noise.Hash(seed, b, 6702) * 0.4f);
                float top = scale * (1f - taper * (0.6f + Noise.Hash(seed, b, 6703) * 0.8f));
                for (int i = 0; i < sides; i++)
                {
                    float a = i * step, l = Lobe(i, b, seed);
                    float jitter = 1f + (Noise.Hash(seed + b, i, 6704) - 0.5f) * 0.08f;
                    ring[i] = new Vector3(Mathf.Cos(a) * radius * l * scale, y, Mathf.Sin(a) * radius * l * scale);
                    next[i] = new Vector3(Mathf.Cos(a) * radius * l * top * jitter, y + h, Mathf.Sin(a) * radius * l * top * jitter);
                }
                Band(k, ring, next, cap ? Swatch.Brick : (b % 2 == 0 ? Swatch.Mesa : Swatch.MesaLight));
                y += h;
                if (cap)
                {
                    for (int i = 0; i < sides; i++) k.Tri(next[i], new Vector3(0, y, 0), next[(i + 1) % sides], Swatch.MesaLight, 0.85f, 1f);
                    break;
                }
                // A narrow ledge where the next band steps in.
                scale = top * (0.9f + Noise.Hash(seed, b, 6705) * 0.06f);
                for (int i = 0; i < sides; i++)
                {
                    float a = i * step, l = Lobe(i, b + 1, seed);
                    ring[i] = new Vector3(Mathf.Cos(a) * radius * l * scale, y, Mathf.Sin(a) * radius * l * scale);
                }
                for (int i = 0; i < sides; i++)
                {
                    int j = (i + 1) % sides;
                    k.Quad(next[i], ring[i], ring[j], next[j], Swatch.MesaLight, 0.7f, 1f);
                }
            }
        }

        // How far out a rock table's outline reaches at one of its 14 angles, per band: lobed, never round.
        static float Lobe(int i, int band, int seed)
        {
            // Wrapped on the 14-step circle so the outline closes without a seam.
            return 0.78f + 0.44f * Noise.Value(i * 0.55f, band * 0.4f + 0.3f, seed + 6701, 0);
        }

        // One band of wall between two rings, faces outward.
        static void Band(MeshKit k, Vector3[] bottom, Vector3[] top, Swatch s)
        {
            int n = bottom.Length;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                k.Quad(bottom[i], top[i], top[j], bottom[j], s);
            }
        }

        /// <summary>
        /// A far mountain range: a faceted ridge of several peaks and saddles along local x (length) with slopes falling
        /// away across z, rock-dark low and pale stone high, its edges sunk below ground.
        /// </summary>
        public static void MountainRange(MeshKit k, Vector3 at, float yaw, float length, float width, float height, int seed)
        {
            k.Push(at, yaw, 1f);
            const int nx = 12, nz = 6;
            var p = new Vector3[(nx + 1) * (nz + 1)];
            for (int i = 0; i <= nx; i++)
            {
                float u = i / (float)nx;
                // Peaks and saddles along the crest; both ends fall away.
                float crest = 0.45f + 0.55f * Noise.Value(u * 4.5f, 0.5f, seed + 6801) + 0.25f * Noise.Value(u * 11f, 2.5f, seed + 6802);
                crest *= Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 1.15f - 0.075f));
                float shift = (Noise.Value(u * 3f, 7.5f, seed + 6803) - 0.5f) * width * 0.3f;
                for (int j = 0; j <= nz; j++)
                {
                    float v = j / (float)nz * 2f - 1f;
                    float fall = 1f - Mathf.Pow(Mathf.Abs(v), 1.3f);
                    float y = height * crest * fall + (Noise.Hash(seed + i, j, 6804) - 0.5f) * height * 0.08f;
                    if (j == 0 || j == nz || i == 0 || i == nx) y = -3f;
                    p[i * (nz + 1) + j] = new Vector3((u - 0.5f) * length, y, v * width * 0.5f + shift * fall);
                }
            }
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    var a = p[i * (nz + 1) + j]; var b = p[i * (nz + 1) + j + 1];
                    var c = p[(i + 1) * (nz + 1) + j + 1]; var d = p[(i + 1) * (nz + 1) + j];
                    float mid = (a.y + b.y + c.y + d.y) * 0.25f / height;
                    var s = mid > 0.62f ? Swatch.Stone : mid > 0.4f ? Swatch.Rock : (i + j) % 2 == 0 ? Swatch.Mesa : Swatch.RockDark;
                    // Two triangles, so every facet is flat and the ridge reads faceted.
                    k.Tri(a, b, c, s, 0f, 1f);
                    k.Tri(a, c, d, s, 0f, 1f);
                }
            k.Pop();
        }

        // ---- Bones ----

        /// <summary>A sun-bleached cattle skull lying on the ground, horns up.</summary>
        public static void Skull(MeshKit k, Vector3 at, float yaw, float scale)
        {
            k.Push(at, yaw, scale);
            k.Blob(new Vector3(0, 0.06f, 0), new Vector3(0.1f, 0.07f, 0.14f), 6, 3, Swatch.Canvas);
            k.Blob(new Vector3(0, 0.05f, 0.13f), new Vector3(0.06f, 0.05f, 0.07f), 5, 2, Swatch.Paint);
            k.Beam(new Vector3(-0.08f, 0.09f, -0.04f), new Vector3(-0.26f, 0.2f, -0.08f), 0.03f, Swatch.Canvas);
            k.Beam(new Vector3(0.08f, 0.09f, -0.04f), new Vector3(0.26f, 0.2f, -0.08f), 0.03f, Swatch.Canvas);
            k.Pop();
        }

        /// <summary>A half-buried rib cage with a spine, and a skull nearby.</summary>
        public static void Skeleton(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            k.Beam(new Vector3(0, 0.05f, -0.5f), new Vector3(0, 0.07f, 0.5f), 0.05f, Swatch.Canvas);
            for (int i = 0; i < 6; i++)
            {
                float z = -0.35f + i * 0.14f, h = 0.22f - Mathf.Abs(i - 2.5f) * 0.025f;
                for (int s = -1; s <= 1; s += 2)
                {
                    var a = new Vector3(0, 0.07f, z);
                    var m = new Vector3(s * 0.2f, h, z + 0.02f);
                    var b = new Vector3(s * 0.26f, 0.01f, z + 0.05f);
                    k.Beam(a, m, 0.025f, Swatch.Canvas);
                    if (Noise.Hash(seed, i * 2 + s, 73) > 0.25f) k.Beam(m, b, 0.022f, Swatch.Paint);
                }
            }
            Skull(k, new Vector3(0.25f, 0, 0.75f), 35f + Noise.Hash(seed, 1, 74) * 60f, 1.1f);
            k.Pop();
        }

        /// <summary>A few scattered bones.</summary>
        public static void Bones(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            for (int i = 0; i < 4; i++)
            {
                float a = Noise.Hash(seed, i, 75) * 6.28f, d = Noise.Hash(seed, i, 76) * 0.3f;
                var c = new Vector3(Mathf.Cos(a) * d, 0.025f, Mathf.Sin(a) * d);
                var dir = new Vector3(Mathf.Cos(a * 3f), 0, Mathf.Sin(a * 3f)) * (0.1f + Noise.Hash(seed, i, 77) * 0.1f);
                k.Beam(c - dir, c + dir, 0.03f, Swatch.Canvas);
            }
            k.Pop();
        }

        // ---- Things people left ----

        /// <summary>A broken-down wagon: the bed tipped on a snapped axle, one wheel off and flat on the sand, the
        /// canvas hoops bare, a spilled crate and a barrel.</summary>
        public static void BrokenWagon(MeshKit k, Vector3 at, float yaw, int seed)
        {
            k.Push(at, yaw, 1f);
            k.Push(Matrix4x4.TRS(new Vector3(0, 0.22f, 0), Quaternion.Euler(0, 0, -11f), Vector3.one));
            k.Block(new Vector3(0, 0, 0), new Vector3(1.5f, 0.06f, 0.7f), Swatch.Weathered, Swatch.Plank);
            k.Block(new Vector3(0, 0.06f, 0.33f), new Vector3(1.5f, 0.22f, 0.04f), Swatch.Weathered);
            k.Block(new Vector3(0, 0.06f, -0.33f), new Vector3(1.5f, 0.22f, 0.04f), Swatch.Weathered);
            k.Block(new Vector3(0.73f, 0.06f, 0), new Vector3(0.04f, 0.22f, 0.66f), Swatch.TimberDark);
            for (int i = 0; i < 3; i++)
            {
                if (Noise.Hash(seed, i, 79) < 0.25f) continue;
                float x = -0.55f + i * 0.55f;
                // A bare hoop: a half ring of short beams.
                for (int j = 0; j < 5; j++)
                {
                    float a0 = j * Mathf.PI / 5f, a1 = (j + 1) * Mathf.PI / 5f;
                    k.Beam(new Vector3(x, 0.28f + Mathf.Sin(a0) * 0.42f, Mathf.Cos(a0) * 0.34f),
                        new Vector3(x, 0.28f + Mathf.Sin(a1) * 0.42f, Mathf.Cos(a1) * 0.34f), 0.025f, Swatch.TimberDark);
                }
            }
            k.Pop();
            Wheel(k, new Vector3(0.45f, 0.3f, 0.4f), Quaternion.Euler(0, 0, 0), 0.3f);
            Wheel(k, new Vector3(-0.55f, 0.22f, 0.42f), Quaternion.Euler(0, 0, 4f), 0.28f);
            // The lost wheel, flat on the ground, and a broken tongue.
            Wheel(k, new Vector3(-0.3f, 0.03f, -0.95f), Quaternion.Euler(90f, 20f, 0), 0.3f);
            k.Beam(new Vector3(0.75f, 0.12f, 0), new Vector3(1.45f, 0.02f, 0.2f), 0.05f, Swatch.Timber);
            k.Block(new Vector3(-1.05f, 0, 0.35f), new Vector3(0.26f, 0.22f, 0.26f), Swatch.Plank, Swatch.Weathered);
            k.Cylinder(new Vector3(0.9f, 0, -0.7f), 0.11f, 0.11f, 0.3f, 7, Swatch.Timber, Swatch.TimberDark);
            k.Pop();
        }

        static void Wheel(MeshKit k, Vector3 hub, Quaternion rot, float r)
        {
            k.Push(Matrix4x4.TRS(hub, rot, Vector3.one));
            const int n = 10;
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                k.Beam(new Vector3(Mathf.Cos(a0) * r, Mathf.Sin(a0) * r, 0), new Vector3(Mathf.Cos(a1) * r, Mathf.Sin(a1) * r, 0), 0.04f, Swatch.TimberDark);
                if (i % 2 == 0) k.Beam(Vector3.zero, new Vector3(Mathf.Cos(a0) * r, Mathf.Sin(a0) * r, 0), 0.022f, Swatch.Timber);
            }
            k.Blob(Vector3.zero, Vector3.one * 0.05f, 6, 2, Swatch.Iron);
            k.Pop();
        }

        /// <summary>A run of ranch fence from a to b: posts every metre or so, two rails, some fallen or missing.</summary>
        public static void FenceRun(MeshKit k, Vector3 a, Vector3 b, int seed)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 0.5f) return;
            int posts = Mathf.Max(2, Mathf.RoundToInt(len / 1.1f) + 1);
            var prev = Vector3.zero;
            for (int i = 0; i < posts; i++)
            {
                var p = a + d * (i / (float)(posts - 1));
                float h = 0.5f + Noise.Hash(seed, i, 81) * 0.1f;
                float lean = (Noise.Hash(seed, i, 82) - 0.5f) * 0.15f;
                var top = p + new Vector3(lean, h, lean * 0.5f);
                if (Noise.Hash(seed, i, 83) > 0.12f) k.Beam(p, top, 0.06f, Swatch.TimberDark);
                if (i > 0)
                {
                    float roll = Noise.Hash(seed, i, 84);
                    if (roll > 0.18f) k.Beam(prev + Vector3.up * 0.42f, p + Vector3.up * 0.4f, 0.035f, Swatch.Weathered);
                    if (roll > 0.4f) k.Beam(prev + Vector3.up * 0.22f, p + Vector3.up * 0.2f, 0.035f, Swatch.Weathered);
                    else if (roll < 0.18f)
                    {
                        // A fallen rail in the sand beside the gap.
                        var side = Vector3.Cross(d.normalized, Vector3.up) * 0.25f;
                        k.Beam(prev + side + Vector3.up * 0.02f, p + side * 0.6f + Vector3.up * 0.02f, 0.035f, Swatch.Weathered);
                    }
                }
                prev = p;
            }
        }

        /// <summary>A cold drovers' camp: a ring of stones round charred logs, a bedroll, a crate and a coffee pot.
        /// Smoke rises from <paramref name="at"/> (DesertLife).</summary>
        public static void Campfire(MeshKit k, Vector3 at, float yaw, int seed)
        {
            k.Push(at, yaw, 1f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8f;
                Rock(k, new Vector3(Mathf.Cos(a) * 0.32f, 0, Mathf.Sin(a) * 0.32f), a * 57f, 0.45f, seed + i);
            }
            k.Beam(new Vector3(-0.2f, 0.04f, -0.05f), new Vector3(0.2f, 0.08f, 0.06f), 0.06f, Swatch.FeltBlack);
            k.Beam(new Vector3(-0.05f, 0.04f, -0.2f), new Vector3(0.06f, 0.09f, 0.2f), 0.06f, Swatch.Bark);
            k.Blob(new Vector3(0, 0.02f, 0), new Vector3(0.14f, 0.04f, 0.14f), 6, 2, Swatch.Iron);
            // A bedroll and a crate a step away.
            k.Push(Matrix4x4.TRS(new Vector3(0.75f, 0, 0.2f), Quaternion.Euler(0, 70f, 0), Vector3.one));
            k.Block(Vector3.zero, new Vector3(0.7f, 0.06f, 0.32f), Swatch.Duster, Swatch.Canvas);
            k.Cylinder(new Vector3(-0.35f, 0.06f, 0), 0.09f, 0.09f, 0.04f, 6, Swatch.Canvas, Swatch.Canvas);
            k.Pop();
            k.Block(new Vector3(-0.6f, 0, 0.45f), new Vector3(0.3f, 0.24f, 0.28f), Swatch.Plank, Swatch.Weathered);
            k.Cylinder(new Vector3(0.1f, 0.05f, 0.05f), 0.04f, 0.03f, 0.09f, 6, Swatch.Iron, Swatch.Iron);
            k.Pop();
        }

        // ---- The First Landing ----

        /// <summary>A rusted hull plate from the First Landing: a curved, riveted sheet half sunk in the sand at a tilt.</summary>
        public static void HullPlate(MeshKit k, Vector3 at, float yaw, float size, int seed)
        {
            k.Push(Matrix4x4.TRS(at + Vector3.down * size * 0.12f, Quaternion.Euler((Noise.Hash(seed, 1, 85) - 0.5f) * 40f, yaw, 20f + Noise.Hash(seed, 2, 85) * 45f), Vector3.one * size));
            const int segs = 4;
            for (int i = 0; i < segs; i++)
            {
                float a0 = -0.6f + i * 1.2f / segs, a1 = a0 + 1.2f / segs;
                var p0 = new Vector3(Mathf.Sin(a0), 1f - Mathf.Cos(a0), 0) * 1.1f;
                var p1 = new Vector3(Mathf.Sin(a1), 1f - Mathf.Cos(a1), 0) * 1.1f;
                var s = (i + seed) % 3 == 0 ? Swatch.Iron : Swatch.Copper;
                k.Quad(p0 + Vector3.back * 0.45f, p0 + Vector3.forward * 0.45f, p1 + Vector3.forward * 0.45f, p1 + Vector3.back * 0.45f, s, 0f, 1f, true);
            }
            // A stiffening rib along it.
            k.Beam(new Vector3(-0.62f, 0.2f, 0), new Vector3(0.62f, 0.2f, 0), 0.06f, Swatch.Iron);
            k.Pop();
        }

        /// <summary>The ribs of a great hull sticking out of the sand in a curving row, the keel half buried.</summary>
        public static void WreckRibs(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            int ribs = 6;
            k.Beam(new Vector3(0, 0.05f, -2.2f), new Vector3(0, 0.15f, 2.4f), 0.22f, Swatch.Iron);
            for (int i = 0; i < ribs; i++)
            {
                if (Noise.Hash(seed, i, 87) < 0.15f) continue;
                float z = -1.9f + i * 0.8f;
                float h = 1.3f + Mathf.Sin(i * 0.6f) * 0.5f;
                float broken = Noise.Hash(seed, i, 88);
                for (int s = -1; s <= 1; s += 2)
                {
                    if (s == 1 && broken < 0.35f) continue;
                    var a = new Vector3(0, 0.1f, z);
                    var m = new Vector3(s * 0.9f, h * 0.55f, z);
                    var t = new Vector3(s * 0.75f, h, z + 0.05f);
                    k.Beam(a, m, 0.2f, Swatch.Copper);
                    k.Beam(m, t, 0.16f, i % 2 == 0 ? Swatch.Copper : Swatch.Brick);
                }
            }
            HullPlate(k, new Vector3(1.4f, 0, 0.6f), 30f, 1.5f, seed + 3);
            HullPlate(k, new Vector3(-1.5f, 0, -1.2f), 200f, 1.2f, seed + 4);
            HullPlate(k, new Vector3(0.2f, 0, 2.9f), 95f, 1.3f, seed + 5);
            k.Pop();
        }

        /// <summary>A toppled antenna mast from the First Landing: a lattice tower lying in the sand, its dish torn
        /// half off at the top, the stub of its base still standing.</summary>
        public static void ToppledAntenna(MeshKit k, Vector3 at, float yaw, float length, int seed)
        {
            k.Push(at, yaw, 1f);
            // The stub, still upright.
            k.Block(new Vector3(0, 0, 0), new Vector3(0.7f, 0.12f, 0.7f), Swatch.Stone);
            for (int c = 0; c < 4; c++)
            {
                float x = (c & 1) == 0 ? -0.25f : 0.25f, z = (c & 2) == 0 ? -0.25f : 0.25f;
                k.Beam(new Vector3(x, 0.1f, z), new Vector3(x * 0.8f, 0.6f + Noise.Hash(seed, c, 89) * 0.4f, z * 0.8f), 0.05f, Swatch.Copper);
            }
            // The lying mast: a triangular truss along +x from the stub.
            float w = 0.28f;
            int bays = Mathf.Max(3, Mathf.RoundToInt(length / 0.7f));
            for (int i = 0; i < bays; i++)
            {
                float x0 = 0.5f + i * length / bays, x1 = 0.5f + (i + 1) * length / bays;
                float taper0 = 1f - i * 0.5f / bays, taper1 = 1f - (i + 1) * 0.5f / bays;
                var a0 = new Vector3(x0, 0.05f, -w * taper0); var b0 = new Vector3(x0, 0.05f, w * taper0); var c0 = new Vector3(x0, 0.05f + w * 1.6f * taper0, 0);
                var a1 = new Vector3(x1, 0.05f, -w * taper1); var b1 = new Vector3(x1, 0.05f, w * taper1); var c1 = new Vector3(x1, 0.05f + w * 1.6f * taper1, 0);
                var s = i % 3 == 0 ? Swatch.Iron : Swatch.Copper;
                k.Beam(a0, a1, 0.045f, s); k.Beam(b0, b1, 0.045f, s); k.Beam(c0, c1, 0.045f, s);
                k.Beam(a0, c1, 0.025f, Swatch.Copper); k.Beam(b0, c1, 0.025f, Swatch.Copper); k.Beam(a1, b0, 0.025f, Swatch.Iron);
            }
            // The dish, tipped on its rim at the far end.
            k.Push(Matrix4x4.TRS(new Vector3(0.6f + length, 0.5f, 0.3f), Quaternion.Euler(0, 0, 70f), Vector3.one));
            k.Cylinder(Vector3.zero, 0.75f, 0.15f, 0.3f, 10, Swatch.Weathered, Swatch.Iron, false);
            k.Beam(Vector3.zero, new Vector3(0, -0.5f, 0), 0.04f, Swatch.Iron);
            k.Pop();
            k.Pop();
        }

        // ---- Water ----

        /// <summary>A stone well: a low round wall, a timber frame with a windlass and a little shingle roof, a bucket.
        /// The water disc sits at <c>at + 0.12 up</c>, radius 0.38 (<see cref="DesertWater.Pool"/>).</summary>
        public static void Well(MeshKit k, Vector3 at, float yaw, int seed)
        {
            k.Push(at, yaw, 1f);
            const int stones = 12;
            for (int i = 0; i < stones; i++)
            {
                float a0 = i * Mathf.PI * 2f / stones, a1 = (i + 1) * Mathf.PI * 2f / stones;
                var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)); var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                float h = 0.42f + Noise.Hash(seed, i, 91) * 0.06f;
                var s = i % 3 == 0 ? Swatch.RockDark : Swatch.Stone;
                k.Quad(d0 * 0.6f, d0 * 0.6f + Vector3.up * h, d1 * 0.6f + Vector3.up * h, d1 * 0.6f, s);
                k.Quad(d1 * 0.42f, d1 * 0.42f + Vector3.up * h, d0 * 0.42f + Vector3.up * h, d0 * 0.42f, s);
                k.Quad(d0 * 0.42f + Vector3.up * h, d0 * 0.6f + Vector3.up * h, d1 * 0.6f + Vector3.up * h, d1 * 0.42f + Vector3.up * h, Swatch.Stone, 0.8f, 1f);
            }
            k.Beam(new Vector3(-0.55f, 0.4f, 0), new Vector3(-0.55f, 1.35f, 0), 0.08f, Swatch.Timber);
            k.Beam(new Vector3(0.55f, 0.4f, 0), new Vector3(0.55f, 1.35f, 0), 0.08f, Swatch.Timber);
            k.Beam(new Vector3(-0.62f, 1.0f, 0), new Vector3(0.62f, 1.0f, 0), 0.07f, Swatch.TimberDark);
            k.Gable(new Vector3(0, 1.35f, 0), 1.3f, 0.7f, 0.3f, 0.08f, Swatch.Shingle, Swatch.Timber);
            k.Beam(new Vector3(0.1f, 1.0f, 0), new Vector3(0.1f, 0.62f, 0), 0.015f, Swatch.Canvas);
            k.Cylinder(new Vector3(0.1f, 0.48f, 0), 0.08f, 0.1f, 0.14f, 6, Swatch.Timber, Swatch.TimberDark);
            k.Pop();
        }

        /// <summary>Reeds and rushes for a bank: a clump of thin green-gold blades.</summary>
        public static void Reeds(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            int n = 5 + (int)(Noise.Hash(seed, 1, 93) * 5f);
            for (int i = 0; i < n; i++)
            {
                float a = i * 2.4f + seed, d = Noise.Hash(seed, i, 94) * 0.16f;
                var b = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                var tip = b + new Vector3(Mathf.Cos(a) * 0.08f, 0.45f + Noise.Hash(seed, i, 95) * 0.35f, Mathf.Sin(a) * 0.08f);
                var side = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)) * 0.02f;
                var s = i % 3 == 0 ? Swatch.Hay : Swatch.Crop;
                k.Tri(b - side, tip, b + side, s, 0f, 1f);
                k.Tri(b + side, tip, b - side, s, 0f, 1f);
                if (i % 4 == 0) k.Blob(tip - Vector3.up * 0.07f, new Vector3(0.025f, 0.06f, 0.025f), 4, 2, Swatch.Bark);
            }
            k.Pop();
        }

        /// <summary>A smooth wet stone at the water's edge.</summary>
        public static void WetStone(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            k.Blob(new Vector3(0, -0.03f, 0), new Vector3(0.2f, 0.08f, 0.15f), 6, 2, Swatch.RockDark, 0.1f, seed);
            k.Pop();
        }
    }
}
