using UnityEngine;
using static UnityEngine.Mathf;

namespace AgeOfVillages.View.Tests
{
    /// <summary>One point near a sculpted bust: how far the surface is (centimetres, below 0 inside), its colour (linear),
    /// its gloss, and how much light goes under it (skin 1, cloth 0).</summary>
    public struct Clay
    {
        public float D, Gloss, Skin;
        public Vector3 C;
    }

    /// <summary>
    /// The modelling clay the campaign's leaders are made of: balls, eggs, rods and slabs that melt into each other, given
    /// as distances, and a head with a face that is told apart by a page of numbers. Centimetres; the eyes at height 0,
    /// the face towards +z. Only the picture taker uses it (CampaignLeadersTest): nothing of it is in the game.
    /// </summary>
    public static partial class LeaderClay
    {
        // ---------------------------------------------------------------- clay

        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

        static Vector3 Hex(int h)
        {
            return V(Lin(((h >> 16) & 255) / 255f), Lin(((h >> 8) & 255) / 255f), Lin((h & 255) / 255f));
        }

        static float Lin(float s) { return s <= 0.04045f ? s / 12.92f : Pow((s + 0.055f) / 1.055f, 2.4f); }

        static Clay M(float d, Vector3 c, float gloss = 0.15f, float skin = 0f) { return new Clay { D = d, C = c, Gloss = gloss, Skin = skin }; }

        static Clay Join(Clay a, Clay b) { return a.D < b.D ? a : b; }

        static float Smin(float a, float b, float k)
        {
            float h = Clamp01(0.5f + 0.5f * (b - a) / k);
            return b + (a - b) * h - k * h * (1f - h);
        }

        static float Smax(float a, float b, float k) { return -Smin(-a, -b, k); }

        static float Ball(Vector3 p, Vector3 c, float r) { return (p - c).magnitude - r; }

        static float Egg(Vector3 p, Vector3 c, Vector3 r)
        {
            var q = p - c;
            var a = V(q.x / r.x, q.y / r.y, q.z / r.z);
            float k = a.magnitude, g = V(a.x / r.x, a.y / r.y, a.z / r.z).magnitude;
            return g < 1e-5f ? -Min(r.x, Min(r.y, r.z)) : k * (k - 1f) / g;
        }

        static float Along(Vector3 p, Vector3 a, Vector3 b) { var d = b - a; return Clamp01(Vector3.Dot(p - a, d) / d.sqrMagnitude); }

        static float Rod(Vector3 p, Vector3 a, Vector3 b, float ra, float rb)
        {
            float h = Along(p, a, b);
            return (p - a - (b - a) * h).magnitude - (ra + (rb - ra) * h);
        }

        static float Slab(Vector3 p, Vector3 half, float round)
        {
            var q = V(Abs(p.x) - half.x + round, Abs(p.y) - half.y + round, Abs(p.z) - half.z + round);
            return V(Max(q.x, 0f), Max(q.y, 0f), Max(q.z, 0f)).magnitude + Min(0f, Max(q.x, Max(q.y, q.z))) - round;
        }

        // A ring lying in the x-y plane (its axis is z).
        static float Ring(Vector3 p, float radius, float thick)
        {
            float a = Sqrt(p.x * p.x + p.y * p.y) - radius;
            return Sqrt(a * a + p.z * p.z) - thick;
        }

        // An oval wall round the y axis: how far outside the oval (rx, rz) the point is.
        static float Oval(float x, float z, float rx, float rz)
        {
            float k = Sqrt(x * x / (rx * rx) + z * z / (rz * rz));
            float g = Sqrt(x * x / (rx * rx * rx * rx) + z * z / (rz * rz * rz * rz));
            return g < 1e-5f ? -Min(rx, rz) : k * (k - 1f) / g;
        }

        static Vector3 Turn(Vector3 p, Vector3 at, float x, float y, float z) { return Quaternion.Euler(x, y, z) * (p - at); }

        // How deep a crease along a to b is felt here (1 on it, 0 away from it).
        static float Crease(Vector3 p, Vector3 a, Vector3 b, float wide)
        {
            float h = Along(p, a, b), d = (p - a - (b - a) * h).sqrMagnitude / (wide * wide);
            return d > 9f ? 0f : Exp(-d) * (0.35f + 0.65f * Sin(PI * Clamp01(0.12f + 0.76f * h)));
        }

        static float Bump(float x, float wide) { x /= wide; return x * x > 9f ? 0f : Exp(-x * x); }

        static float Hash(int x, int y, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffff) / 32767.5f - 1f;
            }
        }

        // Smooth noise, -1 to 1, a lump a unit.
        static float Noise(Vector3 p)
        {
            int x = FloorToInt(p.x), y = FloorToInt(p.y), z = FloorToInt(p.z);
            float u = p.x - x, v = p.y - y, w = p.z - z;
            u = u * u * (3f - 2f * u); v = v * v * (3f - 2f * v); w = w * w * (3f - 2f * w);
            float a = Hash(x, y, z), b = Hash(x + 1, y, z), c = Hash(x, y + 1, z), d = Hash(x + 1, y + 1, z);
            float e = Hash(x, y, z + 1), f = Hash(x + 1, y, z + 1), g = Hash(x, y + 1, z + 1), h = Hash(x + 1, y + 1, z + 1);
            a += (b - a) * u; c += (d - c) * u; e += (f - e) * u; g += (h - g) * u;
            a += (c - a) * v; e += (g - e) * v;
            return a + (e - a) * w;
        }

        static float Rough(Vector3 p) { return Noise(p) * 0.6f + Noise(p * 2.13f) * 0.3f + Noise(p * 4.31f) * 0.15f; }

        static Vector3 Mix(Vector3 a, Vector3 b, float t) { return a + (b - a) * Clamp01(t); }

        // ---------------------------------------------------------------- the head

        /// <summary>What makes one face another.</summary>
        public sealed class Face
        {
            public Vector3 Skin, Lips, Brows, Iris = Hex(0x5A4630);
            public float Wide = 1f, Jaw = 4.6f, Chin = -11.4f, ChinWide = 1.5f, Fat, Cheek = 1f, Gaunt;
            public float Nose = 1f, NoseWide = 1f, Hook, Brow = 1f, BrowThick = 0.34f, BrowLift, Kind, Lash = 0.5f, Age = 0.5f;
            public float Neck = 1f, Open = 0.62f, Low = 0.42f, Slant = 0.1f, Mouth = 2.5f, Smile, Skew, Lip = 1f, Grin, Stubble, Freckles, Blush = 1f, Ear = 1f, Point;
            public Vector3 Gaze = V(0.36f, 0.05f, 0.93f);
        }

        const float EyeX = 3.25f, EyeZ = 5.9f, EyeR = 1.32f;

        static float FaceShape(Face f, Vector3 p)
        {
            var q = V(Abs(p.x), p.y, p.z);
            float w = f.Wide;
            float d = Egg(q, V(0f, 4.2f, -1.6f), V(7.3f * w, 8.3f, 9.2f));
            d = Smin(d, Egg(q, V(0f, -2.4f, 1.4f), V(5.9f * w, 8f, 6.9f)), 2.4f);
            d = Smin(d, Rod(q, V(f.Jaw, -5.6f, 0.4f), V(f.ChinWide, f.Chin + 1.8f, 5.9f), 1.9f, 1.6f), 2f);
            d = Smin(d, Ball(q, V(0f, f.Chin + 1.8f, 6.7f), 1.7f), 1.4f);
            d = Smin(d, Egg(q, V(4.5f * w, -2.3f, 4.4f), V(2.1f, 1.4f, 2.1f) * f.Cheek), 1.6f);
            if (f.Fat > 0f) d = Smin(d, Egg(q, V(4.1f * w, -7.7f, 2.6f), V(2.3f, 2.7f, 3.4f) * f.Fat), 3.2f);
            if (f.Gaunt > 0f) d = Smax(d, -Egg(q, V(6.6f * w, -5.6f, 5.2f), V(2.2f, 2.8f, 2.4f) * f.Gaunt), 1.8f);
            d = Smin(d, Rod(q, V(0.9f, 1.75f, 7.1f), V(5f * w, 1.9f, 4.9f), 0.85f * f.Brow, 0.6f * f.Brow), 1.1f);
            d = Smax(d, -Ball(q, V(9f * w, 3.4f, 4.4f), 2.3f), 2f);
            d = Smax(d, -Egg(q, V(EyeX, 0.1f, 8.5f), V(2.1f, 1.35f, 2.2f)), 1f);

            // The nose: bridge, tip, wings, nostrils.
            float l = f.Nose, nw = f.NoseWide;
            var tip = V(0f, -3.1f * l, 9.35f + f.Hook * 0.5f);
            float n = Smin(Rod(q, V(0f, 1f, 7.1f), V(0f, -1.4f * l, 8.75f + f.Hook), 0.6f, 0.72f * nw), Rod(q, V(0f, -1.4f * l, 8.75f + f.Hook), tip, 0.72f * nw, 0.95f * nw), 0.4f);
            n = Smin(n, Egg(q, V(1.2f * nw, -3.45f * l, 8.4f), V(0.72f, 0.62f, 1f)), 0.5f);
            d = Smin(d, n, 0.9f);
            d = Smax(d, -Egg(q, V(0.6f * nw, -4.05f * l, 9f), V(0.36f, 0.4f, 0.55f)), 0.25f);

            // The mouth's mound; lips are laid on it below.
            d = Smin(d, Egg(q, V(0f, -6.7f, 5.7f), V(3.3f, 2.5f, 2.7f)), 1.5f);
            if (q.z > 3f)
            {
                float s = q.x / f.Mouth, inside = Clamp01(1.15f - s * s), line = MouthLine(f, p);
                d -= f.Lip * inside * (0.26f * Bump(p.y - line - 0.5f, 0.42f) + 0.34f * Bump(p.y - line + 0.55f, 0.5f));
                if (f.Grin <= 0f) d += 0.42f * Clamp01(1.35f - s * s) * Bump(p.y - line, 0.17f);
                d += 0.16f * Bump(q.x - f.Mouth, 0.4f) * Bump(p.y - line, 0.5f);

                // Age: from the nose to the mouth, down from its corners, the brow, between the brows, round the eyes.
                float a = f.Age;
                d += a * 0.5f * Crease(q, V(1.75f * nw, -3.3f * l, 8.2f), V(f.Mouth + 0.75f, -6.6f, 6.9f), 0.42f);
                d += a * 0.3f * Crease(q, V(f.Mouth + 0.35f, -7.4f, 6.9f), V(f.Mouth + 0.5f, -9.6f, 6f), 0.4f);
                d += a * 0.22f * Crease(q, V(2f, -1.7f, 7f), V(4.6f, -1.6f, 5.9f), 0.35f);
                d += a * 0.24f * Crease(q, V(0.55f, 1.3f, 8f), V(0.75f, 3.2f, 7.8f), 0.24f);
                for (int i = 0; i < 3; i++) d += a * 0.2f * Bump(p.y - 4f - i * 1.25f - 0.3f * Cos(p.x * 0.8f + i), 0.24f) * Clamp01(1.4f - q.x * 0.26f);
                for (int i = -1; i <= 1; i++) d += a * 0.24f * Crease(q, V(5f * w, 0.1f + i * 0.35f, 4.9f), V(6.4f * w, 0.3f + i * 1.05f, 3.6f), 0.22f);
                for (int i = 0; i < 2; i++) d += Max(0f, a - 0.6f) * 0.5f * Crease(q, V(4.6f * w + i * 0.8f, -3.6f, 5.4f - i), V(4.2f * w + i * 0.9f, -7.6f, 5f - i), 0.3f);
            }

            // The lids: a shell round the eyeball with an almond cut in it.
            var e = q - V(EyeX, 0f, EyeZ);
            float r = e.magnitude;
            if (r < 3f)
            {
                float lid = Max(Abs(r - EyeR - 0.11f) - 0.13f, EyeOpen(f, e));
                d = Smin(d, Max(lid, -e.z), 0.32f);
            }
            return d;
        }

        // Above 0 in the opening between the lids.
        static float EyeOpen(Face f, Vector3 e)
        {
            float x = e.x / 1.6f, arch = 1f - x * x, tilt = f.Slant * e.x;
            return Min(f.Open * arch + tilt - e.y, e.y + f.Low * arch - tilt);
        }

        static float MouthLine(Face f, Vector3 p)
        {
            float s = Min(1.3f, Abs(p.x) / f.Mouth);
            return -6.6f + (f.Smile + (p.x > 0f ? f.Skew : -f.Skew)) * s * s + 0.1f * Bump(p.x, 0.5f);
        }

        static float EarShape(Face f, Vector3 p)
        {
            var q = V(Abs(p.x), p.y, p.z);
            var e = Turn(q, V(7f * f.Wide, -0.6f, -0.9f), 8f, 22f, -8f);
            float d = Egg(e, Vector3.zero, V(0.75f, 3f, 1.9f) * f.Ear);
            if (f.Point > 0f) d = Smin(d, Rod(e, V(0f, 1f, -0.4f), V(0.8f + 1.6f * f.Point, 1f + 6.4f * f.Point, -1f - 4.6f * f.Point), 1.7f, 0.1f), 0.8f);
            return Smax(d, -Egg(e, V(0.75f, 0.3f, 0.35f), V(0.55f, 2f, 1.05f) * f.Ear), 0.4f);
        }

        static Clay Head(Face f, Vector3 p)
        {
            float far = Egg(p, V(0f, -0.5f, 0f), V(11f, 17f, 14f));
            if (far > 4f) return M(far, f.Skin);
            var q = V(Abs(p.x), p.y, p.z);
            float d = FaceShape(f, p), ear = EarShape(f, p), neck = Rod(p, V(0f, -8f, -1.8f), V(0f, -22f, -4f), 5.3f * f.Neck, 6f * f.Neck);
            // The two cords of the neck, from behind the ears to the collarbone.
            neck = Smin(neck, Rod(q, V(6f * f.Neck, -6f, -1.5f), V(1.4f, -20f, 2.4f), 1f, 0.9f), 1.2f);
            d = Smin(Smin(d, ear, 0.5f), neck, 1.6f);
            d += 0.02f * Rough(p * 1.7f);
            var skin = M(d, SkinAt(f, p, q, ear), 0.36f, 1f);

            // The brows: hair laid along the ridge, thinning outwards; and the dark line of the lashes.
            float t = (q.x - 1.2f) / 4.4f;
            if (p.z > 3f && t > -0.1f && t < 1.05f && d < 1f)
            {
                float brow = Abs(p.y - 1.75f - 0.5f * f.BrowLift - f.Kind * (1f - t) - t * (2f - 1.3f * t)) - f.BrowThick * (1.3f - 0.95f * t) - 0.1f * Noise(V(p.x * 3f + p.y * 2.4f, p.y * 1.5f, 0f));
                float on = Clamp01(0.5f - brow * 5f) * Clamp01((1f - t) * 5f) * Clamp01((t + 0.06f) * 9f);
                skin.C = Mix(skin.C, f.Brows, on * 0.92f);
                skin.D -= 0.13f * on;
            }
            var eye = p - V(p.x > 0f ? EyeX : -EyeX, 0f, EyeZ);
            float r = eye.magnitude;
            if (r < 2.2f) skin.C = Mix(skin.C, Hex(0x1C1210), f.Lash * Clamp01(1f - Abs(EyeOpen(f, V(Abs(p.x) - EyeX, eye.y, eye.z)) + 0.1f) * 5f) * Clamp01(eye.y * 1.4f + 0.45f));

            // A grin: the lips drawn back from the upper teeth, one of them gold.
            var teeth = M(9f, Bone);
            if (f.Grin > 0f && p.z > 4f && d < 2f)
            {
                float s = p.x / f.Mouth, arch = f.Grin * (1f - s * s), line = MouthLine(f, p);
                float gap = Max(p.y - line - 0.3f * arch, line - 0.95f * arch - p.y);
                float at = p.x / 0.8f + 0.5f, tooth = Abs(at - Floor(at) - 0.5f);
                skin.D = Smax(d, -Max(gap, -d - 1.1f), 0.14f);
                if (gap < 0.1f) skin.C = Mix(skin.C, Hex(0x2A0E0C), Clamp01(-d * 2.4f));
                teeth = M(Max(d + 0.32f, Max(gap, line - 0.62f * arch - p.y)) + 0.12f * Clamp01(tooth * 9f - 3.6f), Floor(at) == 2f ? Hex(0xD9A234) : Hex(0xDDD2B8) * (1f - 0.6f * Clamp01(tooth * 9f - 3.6f)), 0.7f, 0.3f);
            }

            // The eyes look the same way, so each is painted from its own middle.
            float off = (eye / Max(0.01f, r) - f.Gaze.normalized).magnitude;
            var white = Mix(Hex(0xE6DCCB), Hex(0xB98570), Clamp01(Abs(eye.x) - 0.85f));
            var ball = off < 0.2f ? Hex(0x070605) : off < 0.5f ? Mix(f.Iris * 1.35f, f.Iris * 0.45f, Abs(off - 0.32f) * 5f) : Mix(f.Iris * 0.2f, white, (off - 0.5f) * 14f);
            return Join(Join(skin, teeth), M(r - EyeR, ball * 0.9f, 0.93f, 0.3f));
        }

        static Vector3 SkinAt(Face f, Vector3 p, Vector3 q, float ear)
        {
            var c = f.Skin * (1f + 0.1f * Rough(p * 0.55f) + 0.07f * Rough(p * 2.6f));
            var red = V(1.12f, 0.72f, 0.66f);
            float blush = 0.75f * Bump((q - V(4.6f, -3f, 5.6f)).magnitude, 2.4f) + 0.85f * Bump((q - V(0f, -3.2f * f.Nose, 9.6f)).magnitude, 1.7f) + 0.6f * Clamp01(1f - ear * 2f);
            c = Mix(c, Vector3.Scale(c, red), blush * f.Blush);
            c = Mix(c, Vector3.Scale(c, V(0.62f, 0.5f, 0.52f)), 0.55f * Bump((q - V(EyeX, -0.2f, 7f)).magnitude, 2.1f)); // tired round the eyes
            if (f.Stubble > 0f && p.z > -2f)
            {
                float beard = Clamp01((-4.4f - p.y) * 0.45f + 0.1f * q.x) * Clamp01((p.y + 14f) * 0.4f) * Clamp01(1f + (p.z - 1f) * 0.4f);
                c = Mix(c, Vector3.Scale(c, V(0.52f, 0.55f, 0.62f)), beard * f.Stubble * (0.85f + 0.3f * Noise(p * 5f)));
            }
            if (f.Freckles > 0f)
            {
                float spot = Clamp01((Noise(V(p.x * 2.2f + p.y * 1.3f, p.y * 2.2f - p.x * 1.3f, p.z * 1.1f + p.x)) - 0.38f) * 5f) * Bump(p.y + 2.4f, 2f) * Clamp01((p.z - 3f) * 0.5f);
                c = Mix(c, Vector3.Scale(c, V(0.55f, 0.4f, 0.32f)), spot * f.Freckles);
            }
            if (p.z > 5f)
            {
                float s = q.x / f.Mouth, y = p.y - MouthLine(f, p), lips = Clamp01((0.95f - s * s) * 3f) * Clamp01((0.92f * Sqrt(Max(0f, 1.02f - s * s)) - Abs(y + 0.05f)) * 4f);
                c = Mix(c, f.Lips, lips * 0.8f);
                c = Mix(c, c * 0.3f, 0.8f * Clamp01(1.2f - s * s) * Bump(y, 0.15f));
            }
            // Dust and sweat in the creases of an old face.
            return c;
        }
    }
}
