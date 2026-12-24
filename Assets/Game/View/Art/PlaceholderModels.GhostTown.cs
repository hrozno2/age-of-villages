using UnityEngine;

namespace AgeOfVillages.View
{
    // The parts a ghost town is put together from (GhostTown says what stands where). A seed breaks each one its own way.
    public static partial class PlaceholderModels
    {
        static readonly Vector3[] plank = new Vector3[8];
        static readonly Swatch[] oldWood = { Swatch.Weathered, Swatch.Weathered, Swatch.Cedar, Swatch.Plank, Swatch.Weathered, Swatch.Timber };

        static float Gh(int seed, int i) { return Noise.Hash(seed, i, 7800); }
        static Swatch OldWood(int seed, int i) { return oldWood[(int)(Gh(seed, i + 500) * 5.99f)]; }

        /// <summary>One board from a to b; half runs from its middle line to one edge.</summary>
        public static void OldBoard(MeshKit k, Vector3 a, Vector3 b, Vector3 half, Swatch s, float thick = 0.03f)
        {
            var n = Vector3.Cross(half, b - a).normalized * (thick * 0.5f);
            plank[0] = a - half - n; plank[1] = a + half - n; plank[2] = a + half + n; plank[3] = a - half + n;
            plank[4] = b - half - n; plank[5] = b + half - n; plank[6] = b + half + n; plank[7] = b - half + n;
            k.Hexa(plank, s, s, true);
        }

        /// <summary>Upright boards from a to b, broken off at uneven heights round ha and hb; keep is the share still there.</summary>
        public static void BoardWall(MeshKit k, Vector3 a, Vector3 b, float ha, float hb, float keep, int seed)
        {
            var d = b - a;
            int n = Mathf.Max(1, Mathf.RoundToInt(d.magnitude / (GraphicsQuality.Low ? 0.33f : 0.17f)));
            var half = d / n * 0.46f;
            for (int i = 0; i < n; i++)
            {
                if (Gh(seed, i) > keep) continue;
                float t = (i + 0.5f) / n, own = Gh(seed, i + 60), h = Mathf.Lerp(ha, hb, t) * (1f - 0.5f * own * own * own);
                var foot = Vector3.Lerp(a, b, t);
                OldBoard(k, foot, foot + Vector3.up * h + half * ((Gh(seed, i + 120) - 0.5f) * 1.1f * h), half, OldWood(seed, i));
            }
        }

        /// <summary>Lapped boards lying one over the other from a to b, between the heights h0 and h1: some gone, some broken short, some hanging by one nail.</summary>
        public static void LapWall(MeshKit k, Vector3 a, Vector3 b, float h0, float h1, float keep, int seed)
        {
            int rows = Mathf.Max(1, Mathf.RoundToInt((h1 - h0) / (GraphicsQuality.Low ? 0.34f : 0.17f)));
            float high = (h1 - h0) / rows;
            for (int r = 0; r < rows; r++)
            {
                float own = Gh(seed, r);
                if (own > keep) continue;
                float u0 = 0f, u1 = 1f, cut = Gh(seed, r + 60);
                if (cut < 0.2f) u1 = 0.35f + cut * 2f; else if (cut > 0.85f) u0 = (cut - 0.85f) * 4f;
                float y = h0 + (r + 0.5f) * high, drop = Gh(seed, r + 120) > 0.88f ? 0.13f : 0f;
                OldBoard(k, Vector3.Lerp(a, b, u0) + Vector3.up * y, Vector3.Lerp(a, b, u1) + Vector3.up * (y - drop), Vector3.up * (high * 0.48f), OldWood(seed, r));
            }
        }

        /// <summary>
        /// A shop's false front from x0 to x1, looking south: corner posts, boards round a doorway and its windows, the faded
        /// sign over them on an open frame, and the props that keep it up from behind.
        /// </summary>
        public static void FalseFront(MeshKit k, float x0, float x1, Vector3 at, float high, string word, int seed)
        {
            float w = x1 - x0, door = Mathf.Lerp(x0, x1, 0.4f + 0.2f * Gh(seed, 1)), half = Mathf.Min(0.32f, w * 0.17f);
            Vector3 P(float x, float y, float z = 0f) { return new Vector3(x, at.y + y, at.z + z); }
            k.Push(Matrix4x4.TRS(P((x0 + x1) * 0.5f, 0f), Quaternion.Euler((Gh(seed, 2) - 0.6f) * 5f, 0f, (Gh(seed, 3) - 0.5f) * 5f), Vector3.one) * Matrix4x4.Translate(-P((x0 + x1) * 0.5f, 0f)));
            foreach (float x in new[] { x0 + 0.05f, x1 - 0.05f }) k.Beam(P(x, 0f), P(x, high), 0.09f, Swatch.TimberDark);
            foreach (float x in new[] { door - half, door + half }) k.Beam(P(x, 0f), P(x, 1.06f), 0.07f, Swatch.TimberDark);
            k.Beam(P(door - half - 0.08f, 1.06f), P(door + half + 0.08f, 1.06f), 0.07f, Swatch.Timber);
            for (int side = 0; side < 2; side++)
            {
                float a = side == 0 ? x0 + 0.09f : door + half, b = side == 0 ? door - half : x1 - 0.09f;
                int own = seed + side * 31;
                if (b - a < 0.62f) { LapWall(k, P(a, 0f), P(b, 0f), 0f, 0.68f + 0.4f * Gh(own, 4), 0.85f, own); continue; }
                float mid = (a + b) * 0.5f, pane = Mathf.Min(0.27f, (b - a) * 0.28f);
                LapWall(k, P(a, 0f), P(b, 0f), 0f, 0.42f, 0.95f, own);
                LapWall(k, P(a, 0f), P(mid - pane, 0f), 0.42f, 0.95f, 0.8f, own + 5);
                LapWall(k, P(mid + pane, 0f), P(b, 0f), 0.42f, 0.95f, 0.8f, own + 9);
                k.Beam(P(mid - pane - 0.05f, 0.43f, -0.02f), P(mid + pane + 0.05f, 0.43f, -0.02f), 0.05f, Swatch.TimberDark);
                k.Beam(P(mid - pane - 0.05f, 0.96f, -0.02f), P(mid + pane + 0.05f, 0.96f, -0.02f), 0.05f, Swatch.TimberDark);
                if (Gh(own, 6) < 0.5f) OldBoard(k, P(mid - pane, 0.55f, -0.04f), P(mid + pane, 0.82f, -0.04f), Vector3.up * 0.06f, Swatch.Weathered); // boarded up once
            }
            // The sign, straight or hanging by one end, and the cornice with its gap.
            float wide = Mathf.Min(w * 0.86f, 2.3f), tall = wide / 5f, foot = high - tall - 0.12f;
            float hang = Gh(seed, 7) < 0.35f ? (Gh(seed, 8) < 0.5f ? -7f : 7f) : 0f;
            var pin = P((x0 + x1) * 0.5f - Mathf.Sign(hang) * wide * 0.5f, foot + tall, -0.06f);
            k.Push(Matrix4x4.TRS(pin, Quaternion.Euler(0f, 0f, hang), Vector3.one) * Matrix4x4.Translate(-pin));
            var s0 = P((x0 + x1) * 0.5f - wide * 0.5f, foot, -0.06f); var up = Vector3.up * tall; var right = Vector3.right * wide;
            OldBoard(k, s0 + up * 0.5f, s0 + up * 0.5f + right, up * 0.5f, Swatch.Weathered, 0.04f);
            var paint = SignPaint.Strip(word, out float v0, out float v1);
            var front = Vector3.back * 0.026f;
            k.Quad(s0 + front, s0 + up + front, s0 + up + right + front, s0 + right + front, paint, v0, v1);
            k.Pop();
            float broken = 0.55f + 0.45f * Gh(seed, 9);
            k.Beam(P(x0 - 0.04f, high, -0.02f), P(Mathf.Lerp(x0, x1, broken), high, -0.02f), 0.1f, Swatch.Timber);
            k.Beam(P(x0 + 0.05f, 1.1f), P(x1 - 0.05f, 1.1f), 0.05f, Swatch.Timber);
            foreach (float x in new[] { x0 + 0.12f, x1 - 0.12f }) k.Beam(P(x, high - 0.25f, 0.04f), P(x, 0.03f, 0.8f), 0.05f, Swatch.Timber);
            k.Pop();
            // The door leaf, fallen in or swinging on one hinge.
            if (Gh(seed, 10) < 0.45f) OldBoard(k, P(door - half * 0.7f, 0.08f, 0.25f), P(door - half * 0.3f, 0.12f, 1.05f), Vector3.right * half * 0.8f, Swatch.Timber, 0.04f);
            else OldBoard(k, P(door - half + 0.18f, 0.06f, 0.2f), P(door - half + 0.14f, 1f, 0.22f), new Vector3(0.14f, 0f, 0.2f), Swatch.Timber, 0.04f);
        }

        /// <summary>A strip of roof still hanging on a wall's head: from its broken inner edge down to the eaves.</summary>
        public static void RoofStrip(MeshKit k, Vector3 in0, Vector3 in1, Vector3 out0, Vector3 out1, Swatch s)
        {
            var d = Vector3.down * 0.05f;
            plank[0] = in0 + d; plank[1] = in1 + d; plank[2] = out1 + d; plank[3] = out0 + d;
            plank[4] = in0; plank[5] = in1; plank[6] = out1; plank[7] = out0;
            k.Hexa(plank, s, s, true);
        }

        /// <summary>The chapel's steeple: a square tower open below, its bell, and a spire that has lost most of its shingles and leans.</summary>
        public static void CrookedSteeple(MeshKit k, Vector3 at, int seed)
        {
            const float r = 0.42f, eaves = 1.75f;
            k.Push(Matrix4x4.TRS(at, Quaternion.Euler(1.5f, 0f, -2.5f), Vector3.one));
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -r : r, z = i < 2 ? -r : r;
                k.Beam(new Vector3(x, 0f, z), new Vector3(x, eaves, z), 0.08f, Swatch.Whitewash);
            }
            foreach (float y in new[] { 1.15f, eaves })
                for (int i = 0; i < 4; i++)
                {
                    var turn = Quaternion.Euler(0f, i * 90f, 0f);
                    k.Beam(turn * new Vector3(-r - 0.05f, y, -r), turn * new Vector3(r + 0.05f, y, -r), 0.07f, Swatch.Whitewash);
                }
            BoardWall(k, new Vector3(-r, 0f, -r), new Vector3(-0.2f, 0f, -r), 1.1f, 1.1f, 0.9f, seed);
            BoardWall(k, new Vector3(0.2f, 0f, -r), new Vector3(r, 0f, -r), 1.1f, 1.1f, 0.9f, seed + 1);
            k.Cylinder(new Vector3(0f, 1.3f, 0f), 0.15f, 0.06f, 0.24f, 8, Swatch.Brass, Swatch.Brass);
            k.Beam(new Vector3(-r, 1.56f, 0f), new Vector3(r, 1.56f, 0f), 0.05f, Swatch.TimberDark);
            // The spire hangs over to one side.
            k.Push(Matrix4x4.TRS(new Vector3(0.05f, eaves, 0f), Quaternion.Euler(4f, 0f, -13f), Vector3.one));
            const float high = 1.25f;
            var tip = new Vector3(0f, high, 0f);
            for (int i = 0; i < 4; i++)
            {
                var turn = Quaternion.Euler(0f, i * 90f, 0f);
                var a = turn * new Vector3(-r - 0.04f, 0f, -r - 0.04f); var b = turn * new Vector3(r + 0.04f, 0f, -r - 0.04f);
                k.Beam(a, tip, 0.05f, Swatch.TimberDark);
                k.Beam(a, b, 0.05f, Swatch.TimberDark);
                for (int row = 0; row < 7; row++)
                {
                    // Whole near the tip, more and more gaps toward the eaves.
                    if (Gh(seed, 200 + i * 10 + row) > 0.35f + row * 0.11f) continue;
                    float t0 = row / 7f, t1 = (row + 1.1f) / 7f;
                    k.Quad(Vector3.Lerp(a, tip, t0), Vector3.Lerp(a, tip, Mathf.Min(1f, t1)), Vector3.Lerp(b, tip, Mathf.Min(1f, t1)), Vector3.Lerp(b, tip, t0), Swatch.Shingle, 0.2f, 0.8f, true);
                }
            }
            k.Beam(tip + Vector3.down * 0.05f, tip + Vector3.up * 0.42f, 0.045f, Swatch.Iron);
            k.Beam(tip + new Vector3(-0.13f, 0.27f, 0f), tip + new Vector3(0.13f, 0.27f, 0f), 0.04f, Swatch.Iron);
            k.Pop();
            k.Pop();
        }

        /// <summary>A water tower down to three legs: the tank tilts over the fourth, half its staves gone, its hoops still round it.</summary>
        public static void ThreeLegTower(MeshKit k, Vector3 at, float yaw, int seed)
        {
            const float deck = 1.35f, r = 0.42f;
            k.Push(at, yaw, 1f);
            for (int i = 0; i < 4; i++)
            {
                var dir = Quaternion.Euler(0f, 45f + i * 90f, 0f) * Vector3.forward;
                if (i == 3) { k.Beam(dir * 0.62f + Vector3.up * 0.04f, dir * 0.3f + new Vector3(0.75f, 0.06f, 0.3f), 0.085f, Swatch.Timber); continue; }
                k.Beam(dir * 0.62f, dir * 0.42f + Vector3.up * (deck - (i == 0 ? 0.03f : 0.1f)), 0.085f, Swatch.TimberDark);
                if (i < 2) k.Beam(dir * 0.56f + Vector3.up * 0.4f, Quaternion.Euler(0f, 90f, 0f) * dir * 0.47f + Vector3.up * 1.05f, 0.045f, Swatch.Timber);
            }
            k.Push(Matrix4x4.TRS(new Vector3(0f, deck - 0.1f, 0f), Quaternion.Euler(-8f, 0f, 9f), Vector3.one));
            for (int i = 0; i < 4; i++) k.Block(new Vector3(-0.42f + i * 0.28f, 0f, 0f), new Vector3(0.24f, 0.05f, 1.02f), Swatch.Weathered);
            int staves = GraphicsQuality.Low ? 8 : 16;
            for (int i = 0; i < staves; i++)
            {
                if (Gh(seed, i) > 0.62f) continue;
                float a = i * 360f / staves;
                var turn = Quaternion.Euler(0f, a, 0f);
                var foot = turn * new Vector3(0f, 0.05f, r);
                OldBoard(k, foot, foot + Vector3.up * (0.45f + 0.2f * Gh(seed, i + 40)), turn * Vector3.right * (r * Mathf.PI / staves * 0.95f), i % 3 == 0 ? Swatch.Timber : Swatch.Weathered);
            }
            foreach (float y in new[] { 0.16f, 0.5f })
                for (int i = 0; i < 12; i++)
                {
                    var a = Quaternion.Euler(0f, i * 30f, 0f) * new Vector3(0f, y, r + 0.02f); var b = Quaternion.Euler(0f, i * 30f + 30f, 0f) * new Vector3(0f, y, r + 0.02f);
                    OldBoard(k, a, b, Vector3.up * 0.02f, Swatch.Iron, 0.012f);
                }
            k.Pop();
            k.Pop();
        }

        /// <summary>A dry well: the stone ring with a bite out of it, one post standing, the bucket on its side.</summary>
        public static void DryWell(MeshKit k, Vector3 at, int seed)
        {
            k.Push(at, 0f, 1f);
            const int stones = 12;
            for (int i = 0; i < stones; i++)
            {
                float a = i * 360f / stones, h = i > 8 ? 0.12f : 0.36f + 0.12f * Gh(seed, i);
                k.Push(Matrix4x4.TRS(Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, 0.42f), Quaternion.Euler(0f, a + (Gh(seed, i + 20) - 0.5f) * 14f, 0f), Vector3.one));
                k.Taper(Vector3.zero, new Vector2(0.25f, 0.17f), new Vector2(0.21f, 0.15f), h, i % 3 == 0 ? Swatch.RockDark : Swatch.Stone, Swatch.Stone);
                k.Pop();
            }
            k.Ring(new Vector3(0f, 0.02f, 0f), 0f, 0.36f, 10, Swatch.FeltBlack);
            k.Beam(new Vector3(-0.5f, 0f, 0f), new Vector3(-0.46f, 1.05f, 0.03f), 0.08f, Swatch.TimberDark);
            k.Beam(new Vector3(-0.5f, 0.95f, 0f), new Vector3(0.52f, 0.1f, 0.12f), 0.06f, Swatch.Timber);
            k.Push(Matrix4x4.TRS(new Vector3(0.34f, 0.09f, -0.5f), Quaternion.Euler(84f, 40f, 0f), Vector3.one));
            k.Cylinder(Vector3.zero, 0.08f, 0.1f, 0.17f, 8, Swatch.Weathered, Swatch.TimberDark);
            k.Pop();
            k.Pop();
        }

        /// <summary>A chimney left standing where its house has gone: the open hearth to the south, fallen stones at its foot.</summary>
        public static void LoneChimney(MeshKit k, Vector3 at, float high, int seed)
        {
            k.Push(at, (Gh(seed, 1) - 0.5f) * 16f, 1f);
            for (int side = -1; side <= 1; side += 2) k.Block(new Vector3(side * 0.24f, 0f, 0f), new Vector3(0.16f, 0.42f, 0.36f), Swatch.Stone, Swatch.Rock);
            k.Block(new Vector3(0f, 0f, 0.12f), new Vector3(0.34f, 0.42f, 0.1f), Swatch.FeltBlack);
            k.Block(new Vector3(0f, 0.4f, 0f), new Vector3(0.66f, 0.1f, 0.4f), Swatch.Rock, Swatch.Stone);
            k.Taper(new Vector3(0f, 0.5f, 0.02f), new Vector2(0.44f, 0.3f), new Vector2(0.27f, 0.24f), high - 0.5f, Swatch.Stone, Swatch.RockDark, new Vector2(0.03f, 0f));
            for (int i = 0; i < 5; i++)
                k.Block(new Vector3((Gh(seed, i + 10) - 0.5f) * 0.95f, -0.02f, (Gh(seed, i + 20) - 0.6f) * 0.8f), new Vector3(0.17f, 0.1f, 0.13f), i % 2 == 0 ? Swatch.Stone : Swatch.RockDark);
            k.Pop();
        }

        /// <summary>Barrels and a crate, sunk in the salt to their middles.</summary>
        public static void SunkBarrels(MeshKit k, Vector3 at, float yaw, int seed)
        {
            k.Push(at, yaw, 1f);
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.2f + Gh(seed, i);
                k.Push(Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * 0.27f, i == 1 ? 0.06f : -0.05f - 0.06f * Gh(seed, i + 9), Mathf.Sin(a) * 0.27f), Quaternion.Euler(i == 1 ? 78f : 14f * Gh(seed, i + 5), i * 70f, 0f), Vector3.one));
                k.Cylinder(Vector3.zero, 0.12f, 0.15f, 0.19f, 9, Swatch.Weathered, Swatch.TimberDark);
                k.Cylinder(new Vector3(0f, 0.19f, 0f), 0.15f, 0.12f, 0.19f, 9, Swatch.Weathered, Swatch.TimberDark);
                k.Cylinder(new Vector3(0f, 0.17f, 0f), 0.156f, 0.156f, 0.035f, 9, Swatch.Iron, Swatch.Iron, false);
                k.Pop();
            }
            k.Push(Matrix4x4.TRS(new Vector3(-0.12f, -0.05f, -0.3f), Quaternion.Euler(9f, 24f, 7f), Vector3.one));
            k.Block(Vector3.zero, new Vector3(0.3f, 0.26f, 0.28f), Swatch.Plank, Swatch.Weathered);
            k.Pop();
            k.Pop();
        }

        /// <summary>What a wall leaves when it comes down: boards crosswise, one still propped on the rest.</summary>
        public static void PlankHeap(MeshKit k, Vector3 at, int seed)
        {
            for (int i = 0; i < 7; i++)
            {
                float a = Gh(seed, 1) * 180f + (Gh(seed, i + 10) - 0.5f) * 70f, len = 0.38f + 0.14f * Gh(seed, i + 20);
                var dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                var mid = at + new Vector3((Gh(seed, i + 30) - 0.5f) * 0.3f, 0.03f + i * 0.035f, (Gh(seed, i + 40) - 0.5f) * 0.3f);
                var tilt = Vector3.up * (i == 6 ? 0.24f : (Gh(seed, i + 50) - 0.5f) * 0.1f);
                OldBoard(k, mid - dir * len - tilt * 0.4f, mid + dir * len + tilt, Quaternion.Euler(0f, 90f, 0f) * dir * 0.075f, OldWood(seed, i));
            }
        }

        /// <summary>A wagon that lost its wheels: the box flat in the salt, one side out, a wheel against it. About 1.7 long, along x.</summary>
        public static void WheellessWagon(MeshKit k, Vector3 at, float yaw, int seed)
        {
            k.Push(Matrix4x4.TRS(at, Quaternion.Euler(-3f, yaw, 5f), Vector3.one));
            for (int i = 0; i < 4; i++) k.Block(new Vector3(0f, 0.05f, -0.27f + i * 0.18f), new Vector3(1.55f - 0.2f * Gh(seed, i), 0.04f, 0.165f), Swatch.Weathered);
            LapWall(k, new Vector3(-0.78f, 0.06f, 0.37f), new Vector3(0.78f, 0.06f, 0.37f), 0f, 0.34f, 1f, seed);
            LapWall(k, new Vector3(-0.78f, 0.06f, -0.37f), new Vector3(0.3f, 0.06f, -0.37f), 0f, 0.17f, 1f, seed + 1);
            LapWall(k, new Vector3(0.78f, 0.06f, -0.37f), new Vector3(0.78f, 0.06f, 0.37f), 0f, 0.34f, 1f, seed + 2);
            for (int i = 0; i < 2; i++)
            {
                float x = -0.4f + i * 0.75f;
                Vector3 last = new Vector3(x, 0.3f, 0.37f);
                for (int j = 1; j <= (i == 0 ? 6 : 3); j++)
                {
                    float a = j * Mathf.PI / 6f;
                    var next = new Vector3(x, 0.3f + Mathf.Sin(a) * 0.45f, Mathf.Cos(a) * 0.37f);
                    k.Beam(last, next, 0.028f, Swatch.Iron);
                    last = next;
                }
            }
            k.Beam(new Vector3(-0.8f, 0.1f, 0f), new Vector3(-1.35f, 0.02f, -0.12f), 0.055f, Swatch.Timber);
            Wheel(k, new Vector3(0.45f, 0.26f, -0.5f), Quaternion.Euler(-16f, 0f, 0f), 0.29f);
            k.Pop();
        }

        /// <summary>A horse trough split down its side, and the hitching rail over it.</summary>
        public static void DryTrough(MeshKit k, Vector3 at, float yaw, int seed)
        {
            k.Push(at, yaw, 1f);
            foreach (float z in new[] { -0.15f, 0.15f }) OldBoard(k, new Vector3(-0.42f, 0.16f, z), new Vector3(z < 0f ? 0.18f : 0.42f, 0.16f, z), Vector3.up * 0.12f, Swatch.Timber, 0.04f);
            foreach (float x in new[] { -0.42f, 0.42f }) OldBoard(k, new Vector3(x, 0.16f, -0.17f), new Vector3(x, 0.16f, 0.17f), Vector3.up * 0.12f, Swatch.TimberDark, 0.04f);
            k.Block(new Vector3(0f, 0.02f, 0f), new Vector3(0.82f, 0.05f, 0.27f), Swatch.Dirt);
            k.Beam(new Vector3(-0.45f, 0f, 0.32f), new Vector3(-0.43f, 0.55f, 0.32f), 0.07f, Swatch.TimberDark);
            k.Beam(new Vector3(0.45f, 0f, 0.32f), new Vector3(0.47f, 0.5f, 0.3f), 0.07f, Swatch.TimberDark);
            k.Beam(new Vector3(-0.52f, 0.5f, 0.32f), new Vector3(0.54f, 0.45f, 0.3f), 0.05f, Swatch.Weathered);
            k.Pop();
        }

        /// <summary>A cold iron stove and its bent pipe, a bedstead beside it: somebody lived here.</summary>
        public static void ColdHearth(MeshKit k, Vector3 at, float yaw, int seed)
        {
            k.Push(at, yaw, 1f);
            k.Block(new Vector3(-0.24f, 0.09f, 0.12f), new Vector3(0.3f, 0.3f, 0.26f), Swatch.BlackIron, Swatch.Iron);
            for (int i = 0; i < 4; i++) k.Block(new Vector3(-0.24f + (i % 2 - 0.5f) * 0.24f, 0f, 0.12f + (i / 2 - 0.5f) * 0.2f), new Vector3(0.03f, 0.1f, 0.03f), Swatch.Iron);
            k.Beam(new Vector3(-0.24f, 0.39f, 0.16f), new Vector3(-0.22f, 0.72f, 0.17f), 0.075f, Swatch.Iron);
            k.Beam(new Vector3(-0.22f, 0.72f, 0.17f), new Vector3(0f, 0.86f, 0.2f), 0.07f, Swatch.Iron);
            foreach (float z in new[] { -0.42f, 0.4f })
            {
                float h = z > 0f ? 0.5f : 0.34f;
                foreach (float x in new[] { 0.1f, 0.44f }) k.Beam(new Vector3(x, 0f, z), new Vector3(x, h, z), 0.032f, Swatch.Iron);
                k.Beam(new Vector3(0.1f, h, z), new Vector3(0.44f, h, z), 0.032f, Swatch.Iron);
            }
            OldBoard(k, new Vector3(0.27f, 0.17f, -0.42f), new Vector3(0.27f, 0.05f, 0.4f), Vector3.right * 0.16f, Swatch.Canvas);
            k.Pop();
        }

        /// <summary>Dust and salt blown up against something: a low heap, longer than it is deep.</summary>
        public static void DustDrift(MeshKit k, Vector3 at, float yaw, float wide, float deep, Swatch s, int seed)
        {
            k.Push(at, yaw, 1f);
            k.Blob(new Vector3(0f, -0.02f, 0f), new Vector3(wide * 0.5f, 0.09f, deep * 0.5f), GraphicsQuality.Low ? 6 : 9, 3, s, 0.12f, seed);
            k.Pop();
        }
    }
}
