using UnityEngine;

namespace AgeOfVillages.View
{
    // The parts a ghost town is put together from (GhostTown says what stands where). A seed breaks each one its own way.
    public static partial class PlaceholderModels
    {
        static readonly Vector3[] plank = new Vector3[8];
        static readonly Swatch[] oldPaint = { Swatch.Whitewash, Swatch.Sage, Swatch.BarnRed, Swatch.Ochre, Swatch.Weathered };

        static float Gh(int seed, int i) { return Noise.Hash(seed, i, 7800); }

        /// <summary>What a house was painted with once, by its seed; every other board still shows it.</summary>
        public static Swatch OldPaint(int seed) { return oldPaint[(int)(Gh(seed, 499) * 4.99f)]; }

        static Swatch OldWood(int seed, int i, Swatch paint)
        {
            float own = Gh(seed, i + 500);
            return own < 0.58f ? paint : own < 0.84f ? Swatch.Weathered : own < 0.9f ? Swatch.Plank : Swatch.TimberDark;
        }

        /// <summary>The posts of a house: most have gone grey, some were tarred.</summary>
        public static Swatch OldPost(int seed) { return Gh(seed, 498) < 0.65f ? Swatch.Weathered : Swatch.TimberDark; }

        /// <summary>One board from a to b; half runs from its middle line to one edge.</summary>
        public static void OldBoard(MeshKit k, Vector3 a, Vector3 b, Vector3 half, Swatch s, float thick = 0.03f)
        {
            var n = Vector3.Cross(half, b - a).normalized * (thick * 0.5f);
            plank[0] = a - half - n; plank[1] = a + half - n; plank[2] = a + half + n; plank[3] = a - half + n;
            plank[4] = b - half - n; plank[5] = b + half - n; plank[6] = b + half + n; plank[7] = b - half + n;
            k.Hexa(plank, s, s, true);
        }

        /// <summary>Upright boards from a to b, broken off at uneven heights round ha and hb; keep is the share still there. With
        /// a gap, a soldier's width of them is down to the ankle, wide enough to step through.</summary>
        public static void BoardWall(MeshKit k, Vector3 a, Vector3 b, float ha, float hb, float keep, int seed, Swatch paint = Swatch.Weathered, bool gap = false)
        {
            var d = b - a;
            int n = Mathf.Max(1, Mathf.RoundToInt(d.magnitude / (GraphicsQuality.Low ? 0.33f : 0.17f)));
            var half = d / n * 0.46f;
            for (int i = 0; i < n; i++)
            {
                if (Gh(seed, i) > keep) continue;
                float t = (i + 0.5f) / n, own = Gh(seed, i + 60), h = Mathf.Lerp(ha, hb, t) * (1f - 0.5f * own * own * own), into = t - 0.5f * Gh(seed, 90);
                if (gap && into > 0f && into < 0.5f) h *= 0.18f;
                var foot = Vector3.Lerp(a, b, t);
                OldBoard(k, foot, foot + Vector3.up * h + half * ((Gh(seed, i + 120) - 0.5f) * 1.1f * h), half, OldWood(seed, i, paint));
            }
        }

        /// <summary>Lapped boards lying one over the other from a to b, between the heights h0 and h1: some gone, some broken short, some hanging by one nail.</summary>
        public static void LapWall(MeshKit k, Vector3 a, Vector3 b, float h0, float h1, float keep, int seed, Swatch paint = Swatch.Weathered)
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
                OldBoard(k, Vector3.Lerp(a, b, u0) + Vector3.up * y, Vector3.Lerp(a, b, u1) + Vector3.up * (y - drop), Vector3.up * (high * 0.48f), OldWood(seed, r, paint));
            }
        }

        /// <summary>
        /// A shop's false front from x0 to x1, looking south: corner posts, boards round a doorway and its windows, the props
        /// that keep it up from behind, and the faded sign. One sign in five still hangs over the door, and every one with
        /// goods standing before it; it is the only solid band above the belt. The others lean at the wall's foot or lie in
        /// the street, and hide nobody.
        /// </summary>
        public static void FalseFront(MeshKit k, float x0, float x1, Vector3 at, string word, bool inTheWay, Swatch paint, int seed)
        {
            const float lintel = 1.27f, high = lintel + 0.31f;
            float w = x1 - x0, door = Mathf.Lerp(x0, x1, 0.38f + 0.24f * Gh(seed, 1)), half = Mathf.Min(0.34f, w * 0.17f), mid = (x0 + x1) * 0.5f;
            var post = OldPost(seed);
            Vector3 P(float x, float y, float z = 0f) { return new Vector3(x, at.y + y, at.z + z); }
            k.Push(Matrix4x4.Translate(P(mid, 0f)) * Matrix4x4.Rotate(Quaternion.Euler((Gh(seed, 2) - 0.6f) * 6f, 0f, (Gh(seed, 3) - 0.5f) * 5f)) * Matrix4x4.Translate(-P(mid, 0f)));
            k.Beam(P(x0 + 0.05f, 0f), P(x0 + 0.05f, high + 0.4f * Gh(seed, 5)), 0.09f, post);
            k.Beam(P(x1 - 0.05f, 0f), P(x1 - 0.05f, high + 0.4f * Gh(seed, 6)), 0.09f, post);
            foreach (float x in new[] { door - half, door + half }) k.Beam(P(x, 0f), P(x, lintel), 0.07f, post);
            for (int side = 0; side < 2; side++)
            {
                float a = side == 0 ? x0 + 0.09f : door + half, b = side == 0 ? door - half : x1 - 0.09f, pane = Mathf.Min(0.27f, (b - a) * 0.34f), c = (a + b) * 0.5f;
                int own = seed + side * 31;
                if (b - a < 0.5f) { LapWall(k, P(a, 0f), P(b, 0f), 0f, 0.36f + 0.3f * Gh(own, 4), 0.85f, own, paint); continue; }
                LapWall(k, P(a, 0f), P(b, 0f), 0f, 0.4f, 0.95f, own, paint);
                LapWall(k, P(a, 0f), P(c - pane, 0f), 0.4f, 0.74f, 0.4f, own + 5, paint);
                LapWall(k, P(c + pane, 0f), P(b, 0f), 0.4f, 0.74f, 0.4f, own + 9, paint);
                OldWindow(k, P(c, 0.42f, -0.02f), pane, own);
            }
            k.Beam(P(x0 + 0.05f, lintel), P(x1 - 0.05f, lintel), 0.06f, post);
            float fate = Gh(seed, 7), askew = (Gh(seed, 8) - 0.5f) * 16f;
            bool hangs = inTheWay || fate < 0.2f, leans = fate < 0.45f;
            if (hangs) OldSign(k, P(mid, lintel - 0.03f, -0.06f), Quaternion.Euler(0f, 0f, askew * 0.6f), Mathf.Min(w * 0.82f, 1.7f), word);
            k.Beam(P(x0 - 0.04f, high - 0.17f), P(Mathf.Lerp(x0, x1, 0.55f + 0.5f * Gh(seed, 9)), high - 0.17f), 0.06f, Swatch.Weathered);
            foreach (float x in new[] { x0 + 0.12f, x1 - 0.12f }) k.Beam(P(x, high - 0.1f, 0.04f), P(x, 0.03f, 0.95f), 0.05f, Swatch.Weathered);
            k.Pop();
            if (!hangs) OldSign(k, P(mid, 0.07f, leans ? -0.3f : -0.56f), Quaternion.Euler(leans ? 46f : 88f, askew, 0f), Mathf.Min(w * 0.88f, 2.1f), word);
            OldDoor(k, P(door, 0.08f, 0.2f), P(door + (Gh(seed, 10) - 0.5f) * 0.5f, 0.12f, 1.25f), Vector3.right * half * 0.85f, seed); // fallen in
            if (GraphicsQuality.Low) return;
            // What is left of the boardwalk before it.
            int boards = Mathf.RoundToInt(w * 5f);
            for (int i = 0; i < boards; i++)
            {
                if (Gh(seed, i + 300) > 0.72f) continue;
                float x = x0 + (i + 0.5f) / 5f, sunk = 0.035f * Gh(seed, i + 330);
                OldBoard(k, P(x, 0.03f - sunk, -0.6f + 0.16f * Gh(seed, i + 360)), P(x + (Gh(seed, i + 390) - 0.5f) * 0.14f, 0.045f - sunk, -0.06f), Vector3.right * 0.082f, OldWood(seed, i, Swatch.Plank));
            }
        }

        // A shop's sign, five times as wide as it is high; at is the middle of its lower edge, and it looks south before the turn.
        static void OldSign(MeshKit k, Vector3 at, Quaternion turn, float wide, string word)
        {
            var a = Vector3.left * wide * 0.5f; var right = Vector3.right * wide; var up = Vector3.up * wide * 0.2f; var front = Vector3.back * 0.026f;
            k.Push(Matrix4x4.TRS(at, turn, Vector3.one));
            OldBoard(k, a + up * 0.5f, a + up * 0.5f + right, up * 0.5f, Swatch.TimberDark, 0.04f);
            var letters = SignPaint.Strip(word, out float v0, out float v1);
            k.Quad(a + front, a + up + front, a + up + right + front, a + right + front, letters, v0, v1);
            k.Pop();
        }

        /// <summary>The frame of a window: its white paint has lasted, its glass and half its bars have not; in some a scrap of curtain.</summary>
        public static void OldWindow(MeshKit k, Vector3 sill, float half, int seed)
        {
            const float high = 0.5f;
            Vector3 P(float x, float y) { return sill + new Vector3(x, y, 0f); }
            OldBoard(k, P(-half - 0.06f, 0f), P(half + 0.06f, 0f), Vector3.up * 0.03f, Swatch.Whitewash);
            if (GraphicsQuality.Low) return;
            foreach (float x in new[] { -half, half }) OldBoard(k, P(x, 0f), P(x, high), Vector3.right * 0.028f, Swatch.Whitewash);
            OldBoard(k, P(-half - 0.04f, high), P(half + 0.04f, high - 0.05f * Gh(seed, 21)), Vector3.up * 0.028f, Swatch.Whitewash);
            OldBoard(k, P(0f, Gh(seed, 22) < 0.5f ? 0f : high * 0.5f), P(0f, high), Vector3.right * 0.013f, Swatch.Whitewash);
            OldBoard(k, P(Gh(seed, 23) < 0.5f ? -half : 0f, high * 0.5f), P(half, high * 0.5f), Vector3.up * 0.013f, Swatch.Whitewash);
            if (Gh(seed, 24) < 0.45f) OldBoard(k, P(-half * 0.55f, high - 0.03f) + Vector3.forward * 0.03f, P(-half * 0.75f, high * 0.3f) + Vector3.forward * 0.07f, Vector3.right * half * 0.36f, Swatch.Canvas, 0.01f);
        }

        /// <summary>A braced door from its foot to its head, lying or hanging; half runs from its middle line to one edge.</summary>
        public static void OldDoor(MeshKit k, Vector3 foot, Vector3 head, Vector3 half, int seed)
        {
            OldBoard(k, foot, head, half, Gh(seed, 11) < 0.5f ? Swatch.BarnRed : Swatch.Sage);
            if (GraphicsQuality.Low) return;
            var along = (head - foot).normalized; var face = Vector3.Cross(head - foot, half).normalized * 0.025f;
            if (face.y < 0f) face = -face;
            foreach (float t in new[] { 0.13f, 0.87f }) OldBoard(k, Vector3.Lerp(foot, head, t) + face - half * 0.92f, Vector3.Lerp(foot, head, t) + face + half * 0.92f, along * 0.05f, Swatch.Whitewash, 0.02f);
            OldBoard(k, Vector3.Lerp(foot, head, 0.17f) + face - half * 0.8f, Vector3.Lerp(foot, head, 0.83f) + face + half * 0.8f, half.normalized * 0.045f, Swatch.Whitewash, 0.02f);
        }

        /// <summary>A strip of roof still hanging on a wall's head: from its broken inner edge down to the eaves.</summary>
        public static void RoofStrip(MeshKit k, Vector3 in0, Vector3 in1, Vector3 out0, Vector3 out1, Swatch s)
        {
            var d = Vector3.down * 0.05f;
            plank[0] = in0 + d; plank[1] = in1 + d; plank[2] = out1 + d; plank[3] = out0 + d;
            plank[4] = in0; plank[5] = in1; plank[6] = out1; plank[7] = out0;
            k.Hexa(plank, s, s, true);
        }

        /// <summary>The chapel's steeple: a slim tower open below, its bell, and a spire that has lost half its shingles and leans.</summary>
        public static void CrookedSteeple(MeshKit k, Vector3 at, int seed)
        {
            const float r = 0.32f, eaves = 2.15f;
            k.Push(Matrix4x4.TRS(at, Quaternion.Euler(1.5f, 0f, -2.5f), Vector3.one));
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -r : r, z = i < 2 ? -r : r;
                k.Beam(new Vector3(x, 0f, z), new Vector3(x, eaves, z), 0.08f, Swatch.Whitewash);
            }
            foreach (float y in new[] { 1.3f, eaves })
                for (int i = 0; i < 4; i++)
                {
                    var turn = Quaternion.Euler(0f, i * 90f, 0f);
                    k.Beam(turn * new Vector3(-r - 0.05f, y, -r), turn * new Vector3(r + 0.05f, y, -r), 0.07f, Swatch.Whitewash);
                }
            BoardWall(k, new Vector3(-r, 0f, -r), new Vector3(-0.17f, 0f, -r), 0.8f, 0.8f, 0.9f, seed, Swatch.Whitewash);
            BoardWall(k, new Vector3(0.17f, 0f, -r), new Vector3(r, 0f, -r), 0.8f, 0.8f, 0.9f, seed + 1, Swatch.Whitewash);
            k.Cylinder(new Vector3(0f, 1.74f, 0f), 0.14f, 0.06f, 0.22f, 8, Swatch.Brass, Swatch.Brass);
            k.Beam(new Vector3(-r, 2f, 0f), new Vector3(r, 2f, 0f), 0.05f, Swatch.TimberDark);
            // The spire hangs over to one side.
            k.Push(Matrix4x4.TRS(new Vector3(0.05f, eaves, 0f), Quaternion.Euler(4f, 0f, -13f), Vector3.one));
            const float high = 1.55f;
            var tip = new Vector3(0f, high, 0f);
            for (int i = 0; i < 4; i++)
            {
                var turn = Quaternion.Euler(0f, i * 90f, 0f);
                var a = turn * new Vector3(-r - 0.04f, 0f, -r - 0.04f); var b = turn * new Vector3(r + 0.04f, 0f, -r - 0.04f);
                k.Beam(a, tip, 0.05f, Swatch.TimberDark);
                k.Beam(a, b, 0.05f, Swatch.TimberDark);
                for (int row = 0; row < 7; row++)
                {
                    // Whole near the tip, bare ribs toward the eaves.
                    if (Gh(seed, 200 + i * 10 + row) > row * 0.27f - 0.35f) continue;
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
            const float deck = 1.85f, r = 0.4f;
            k.Push(at, yaw, 1f);
            for (int i = 0; i < 4; i++)
            {
                var dir = Quaternion.Euler(0f, 45f + i * 90f, 0f) * Vector3.forward;
                if (i == 3) { k.Beam(dir * 0.62f + Vector3.up * 0.04f, dir * 0.3f + new Vector3(0.75f, 0.06f, 0.3f), 0.085f, Swatch.Timber); continue; }
                k.Beam(dir * 0.62f, dir * 0.42f + Vector3.up * (deck - (i == 0 ? 0.03f : 0.1f)), 0.085f, Swatch.TimberDark);
                if (i < 2) k.Beam(dir * 0.56f + Vector3.up * 0.4f, Quaternion.Euler(0f, 90f, 0f) * dir * 0.45f + Vector3.up * 1.5f, 0.045f, Swatch.Timber);
            }
            k.Push(Matrix4x4.TRS(new Vector3(0f, deck - 0.1f, 0f), Quaternion.Euler(-8f, 0f, 9f), Vector3.one));
            for (int i = -1; i <= 1; i += 2) k.Beam(new Vector3(i * 0.26f, 0.02f, -0.5f), new Vector3(i * 0.26f, 0.02f, 0.5f), 0.07f, Swatch.Weathered);
            int staves = GraphicsQuality.Low ? 8 : 16;
            for (int i = 0; i < staves; i++)
            {
                float a = i * 360f / staves;
                if (Gh(seed, i) > 0.7f || Mathf.Cos((a + yaw) * Mathf.Deg2Rad) < -0.1f) continue; // the near side has fallen in
                var turn = Quaternion.Euler(0f, a, 0f);
                var foot = turn * new Vector3(0f, 0.05f, r);
                OldBoard(k, foot, foot + Vector3.up * (0.4f + 0.18f * Gh(seed, i + 40)), turn * Vector3.right * (r * Mathf.PI / staves * 0.95f), i % 3 == 0 ? Swatch.Timber : Swatch.Weathered);
            }
            foreach (float y in new[] { 0.15f, 0.44f })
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
            k.Push(at + Vector3.forward * 0.28f, (Gh(seed, 1) - 0.5f) * 16f, 1f);
            for (int side = -1; side <= 1; side += 2) k.Block(new Vector3(side * 0.24f, 0f, 0f), new Vector3(0.16f, 0.42f, 0.36f), Swatch.Stone, Swatch.Rock);
            k.Block(new Vector3(0f, 0f, 0.12f), new Vector3(0.34f, 0.42f, 0.1f), Swatch.FeltBlack);
            k.Block(new Vector3(0f, 0.4f, 0f), new Vector3(0.66f, 0.1f, 0.4f), Swatch.Rock, Swatch.Stone);
            k.Taper(new Vector3(0f, 0.5f, 0.02f), new Vector2(0.44f, 0.3f), new Vector2(0.27f, 0.24f), high - 0.5f, Swatch.Stone, Swatch.RockDark, new Vector2(0.03f, 0f));
            for (int i = 0; i < 5; i++)
                k.Block(new Vector3((Gh(seed, i + 10) - 0.5f) * 0.95f, -0.02f, (Gh(seed, i + 20) - 0.8f) * 0.7f), new Vector3(0.17f, 0.1f, 0.13f), i % 2 == 0 ? Swatch.Stone : Swatch.RockDark);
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
                OldBoard(k, mid - dir * len - tilt * 0.4f, mid + dir * len + tilt, Quaternion.Euler(0f, 90f, 0f) * dir * 0.075f, OldWood(seed, i, Swatch.Plank));
            }
        }

        /// <summary>A wagon that lost its wheels: the box flat in the salt, one side out, a wheel against it. About 1.7 long, along x.</summary>
        public static void WheellessWagon(MeshKit k, Vector3 at, float yaw, int seed)
        {
            k.Push(Matrix4x4.TRS(at, Quaternion.Euler(-3f, yaw, 5f), Vector3.one));
            for (int i = 0; i < 4; i++) k.Block(new Vector3(0f, 0.05f, -0.27f + i * 0.18f), new Vector3(1.55f - 0.2f * Gh(seed, i), 0.03f, 0.165f), Swatch.Weathered);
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
            Wheel(k, new Vector3(0.45f, 0.26f, -0.43f), Quaternion.Euler(-12f, 0f, 0f), 0.29f);
            k.Pop();
        }

        /// <summary>A horse trough split down its side, and the hitching rail over it.</summary>
        public static void DryTrough(MeshKit k, Vector3 at, float yaw, int seed)
        {
            k.Push(at, yaw, 1f);
            foreach (float z in new[] { -0.15f, 0.15f }) OldBoard(k, new Vector3(-0.42f, 0.16f, z), new Vector3(z < 0f ? 0.18f : 0.42f, 0.16f, z), Vector3.up * 0.12f, Swatch.Timber);
            foreach (float x in new[] { -0.42f, 0.42f }) OldBoard(k, new Vector3(x, 0.16f, -0.17f), new Vector3(x, 0.16f, 0.17f), Vector3.up * 0.12f, Swatch.TimberDark);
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
                foreach (float x in new[] { 0.1f, 0.44f }) k.Beam(new Vector3(x, 0f, z), new Vector3(x, h, z), 0.031f, Swatch.Iron);
                k.Beam(new Vector3(0.1f, h, z), new Vector3(0.44f, h, z), 0.031f, Swatch.Iron);
            }
            OldBoard(k, new Vector3(0.27f, 0.17f, -0.42f), new Vector3(0.27f, 0.05f, 0.4f), Vector3.right * 0.16f, Swatch.Canvas);
            k.Pop();
        }

        /// <summary>What was too heavy to take along when they left: each trade's own, all of it below a soldier's belt.</summary>
        public static void LeftBehind(MeshKit k, Vector3 at, string word, int seed)
        {
            void Box(float x, float y, float z, float w, float h, float d, Swatch s) { k.Block(new Vector3(x, y, z), new Vector3(w, h, d), s, s); }
            k.Push(at, (Gh(seed, 1) - 0.5f) * 14f, 1f);
            switch (word)
            {
                case "SALOON": // the bar, and a table on its side
                    Box(0f, 0.05f, 0.2f, 0.86f, 0.4f, 0.2f, Swatch.Timber);
                    OldBoard(k, new Vector3(-0.48f, 0.47f, 0.18f), new Vector3(0.48f, 0.47f, 0.18f), Vector3.forward * 0.16f, Swatch.TimberDark, 0.04f);
                    k.Push(Matrix4x4.TRS(new Vector3(0.16f, 0.24f, -0.3f), Quaternion.Euler(74f, 30f, 0f), Vector3.one));
                    k.Cylinder(Vector3.zero, 0.24f, 0.24f, 0.04f, 10, Swatch.Weathered, Swatch.Weathered);
                    k.Pop();
                    break;
                case "BANK": // the safe, its door hanging open
                    Box(0f, 0.05f, 0.16f, 0.44f, 0.48f, 0.36f, Swatch.BlackIron);
                    Box(0f, 0.1f, -0.03f, 0.34f, 0.38f, 0.02f, Swatch.FeltBlack);
                    OldBoard(k, new Vector3(-0.3f, 0.09f, -0.18f), new Vector3(-0.3f, 0.5f, -0.18f), new Vector3(0.08f, 0f, 0.15f), Swatch.BlackIron, 0.05f);
                    break;
                case "SHERIFF": // the front of the cell
                    for (int i = 0; i < 7; i++) if (i != 4) k.Beam(new Vector3(-0.42f + i * 0.14f, 0.05f, 0f), new Vector3(-0.42f + i * 0.14f, 0.62f, 0f), 0.028f, Swatch.Iron);
                    foreach (float y in new[] { 0.08f, 0.6f }) k.Beam(new Vector3(-0.44f, y, 0f), new Vector3(0.44f, y, 0f), 0.031f, Swatch.Iron);
                    break;
                case "BATHS": // the tub
                    k.Cylinder(new Vector3(0f, 0.05f, 0.05f), 0.32f, 0.38f, 0.3f, 12, Swatch.Weathered, Swatch.Dirt);
                    k.Cylinder(new Vector3(0f, 0.22f, 0.05f), 0.375f, 0.38f, 0.04f, 12, Swatch.Iron, Swatch.Iron, false);
                    break;
                case "SMITHY": // the anvil on its stump
                    k.Cylinder(new Vector3(0f, 0.05f, 0f), 0.17f, 0.15f, 0.24f, 9, Swatch.Bark, Swatch.Weathered);
                    Box(0f, 0.29f, 0f, 0.14f, 0.09f, 0.1f, Swatch.BlackIron);
                    k.Taper(new Vector3(0f, 0.38f, 0f), new Vector2(0.24f, 0.1f), new Vector2(0.4f, 0.14f), 0.09f, Swatch.BlackIron, Swatch.Iron);
                    break;
                case "STABLE": case "BARN": // old hay and a manger
                    k.Blob(new Vector3(0.05f, 0.06f, 0.1f), new Vector3(0.42f, 0.24f, 0.34f), 10, 4, Swatch.Hay, 0.2f, seed);
                    foreach (float z in new[] { -0.34f, -0.12f }) OldBoard(k, new Vector3(-0.4f, 0.22f, z), new Vector3(0.36f, 0.22f, z), Vector3.up * 0.1f, Swatch.Weathered);
                    break;
                case "CHAPEL": // three benches
                    for (int i = 0; i < 3; i++)
                    {
                        float z = -0.32f + i * 0.32f, tip = i == 1 ? 0.12f : 0f;
                        OldBoard(k, new Vector3(-0.46f, 0.2f, z), new Vector3(0.46f, 0.2f - tip, z), Vector3.forward * 0.08f, Swatch.Timber);
                        OldBoard(k, new Vector3(-0.46f, 0.36f, z - 0.1f), new Vector3(0.46f, 0.36f - tip, z - 0.1f), Vector3.up * 0.06f, Swatch.Timber);
                        foreach (float x in new[] { -0.4f, 0.4f }) Box(x, 0.04f, z, 0.04f, 0.16f, 0.14f, Swatch.TimberDark);
                    }
                    break;
                default: // goods nobody came back for
                    Box(-0.16f, 0.05f, 0.14f, 0.36f, 0.32f, 0.32f, Swatch.Plank);
                    Box(0.22f, 0.05f, 0.18f, 0.3f, 0.26f, 0.28f, Swatch.Weathered);
                    k.Push(Matrix4x4.TRS(new Vector3(-0.1f, 0.37f, 0.16f), Quaternion.Euler(0f, 24f, 0f), Vector3.one));
                    Box(0f, 0f, 0f, 0.24f, 0.2f, 0.22f, Swatch.Plank);
                    k.Pop();
                    k.Blob(new Vector3(0.2f, 0.1f, -0.2f), new Vector3(0.17f, 0.12f, 0.13f), 8, 4, Swatch.Canvas, 0.1f, seed);
                    break;
            }
            k.Pop();
        }

        /// <summary>Dust and salt blown up against something: a low ridge that runs out flat all round.</summary>
        public static void DustDrift(MeshKit k, Vector3 at, float yaw, float wide, float deep, Swatch s, int seed)
        {
            const float high = 0.1f;
            int n = GraphicsQuality.Low ? 8 : 12, rings = GraphicsQuality.Low ? 2 : 3;
            float own = Gh(seed, 0) * 6f;
            // From the crest (r 0) out to the ground (r 1), where it lies flat.
            Vector3 At(int i, float r)
            {
                float a = i * Mathf.PI * 2f / n, reach = 0.5f + 0.05f * (Mathf.Sin(2f * a + own) + Mathf.Sin(3f * a - own));
                return new Vector3(Mathf.Cos(a) * wide * reach * (0.35f + 0.65f * r), high * (1f - r) * (1f - r) * (1f + 2f * r), Mathf.Sin(a) * deep * reach * r);
            }
            Vector3 Up(int i, float r) { float a = i * Mathf.PI * 2f / n, slope = 6f * r * (1f - r) * high; return new Vector3(Mathf.Cos(a) * slope / wide * 2f, 1f, Mathf.Sin(a) * slope / deep * 2f).normalized; }
            k.Push(at, yaw, 1f);
            for (int i = 0; i < n; i++)
                for (int r = 0; r < rings; r++)
                {
                    float near = (float)r / rings, far = (r + 1f) / rings;
                    k.Curved(At(i, far), At(i, near), At(i + 1, near), At(i + 1, far), Up(i, far), Up(i, near), Up(i + 1, near), Up(i + 1, far), s);
                }
            k.Pop();
        }
    }
}
