using UnityEngine;
using static UnityEngine.Mathf;

namespace AgeOfVillages.View.Tests
{
    /// <summary>The leaders themselves, after docs/world/factions.md and campaign-text.json: who they are, how old, what they wear.</summary>
    public static partial class LeaderClay
    {
        /// <summary>Everyone with a portrait, by the id campaign-text.json gives them under "leaders".</summary>
        public static readonly string[] Everyone = { "compact", "dominion", "saints", "kin", "hags", "glacians", "elves" };

        static readonly Vector3 Brass = Hex(0xAE8848), Gold = Hex(0xBF9A55), Bone = Hex(0xCFC3A8), Soot = Hex(0x2C2724), Dark = Hex(0x0C0A09);

        /// <summary>The bust of a leader, asked point by point.</summary>
        public static Clay Bust(string id, Vector3 p)
        {
            switch (id)
            {
                case "compact": return Hollis(p);
                case "dominion": return Felk(p);
                case "saints": return Spar(p);
                case "kin": return Tallow(p);
                case "hags": return Wrack(p);
                case "glacians": return Isholt(p);
                default: return Saelin(p);
            }
        }

        // ---------------------------------------------------------------- clothes and hair

        // Cloth: a weave, wear, and a little unevenness.
        static Clay Cloth(float d, Vector3 p, Vector3 c, float gloss = 0.12f)
        {
            if (d > 2f) return M(d, c, gloss);
            float weave = 0.06f * Sin(p.x * 9f + p.y * 2f) * Sin(p.y * 9f - p.z * 3f);
            return M(d + 0.05f * Rough(p * 0.8f), c * (1f + 0.24f * Rough(p * 0.32f) + weave + 0.08f * Noise(p * 4f)), gloss);
        }

        static Clay Metal(float d, Vector3 p, Vector3 c) { return M(d, c * (1f + 0.25f * Rough(p * 0.9f)), 0.74f); }

        // Hair: at says where a strand is, across it in x and z, along it in y.
        static Clay Hair(float d, Vector3 at, Vector3 c, float deep = 0.3f)
        {
            if (d > 2f) return M(d, c, 0.4f);
            at.y *= 0.13f;
            float n = Noise(at * 1.7f) * 0.5f + Noise(at * 4.3f) * 0.5f;
            return M(d - deep * n, c * (0.85f + 0.5f * n), 0.4f);
        }

        // Combed back from the brow, and spread down from the mouth.
        static Vector3 Back(Vector3 p) { return V(Atan2(p.x, p.y + 1f) * 9f, p.z, 0f); }
        static Vector3 Down(Vector3 p) { return V(Atan2(p.x, 1f - p.y) * 11f, p.y, p.z * 0.4f); }

        static float Shoulders(Vector3 p, float wide, float drop)
        {
            var q = V(Abs(p.x), p.y, p.z);
            float d = Egg(p, V(0f, -31f, -3.5f), V(wide * 0.95f, 14f, 11.5f));
            d = Smin(d, Rod(q, V(3f, -19f, -4.5f), V(wide * 0.86f, -21.5f - drop, -4.5f), 4.2f, 5.2f), 4f);
            d = Smin(d, Rod(q, V(wide * 0.88f, -22f - drop, -4.5f), V(wide * 1.02f, -40f, -3f), 5.4f, 5f), 2.5f);
            // Folds from the neck to the armpit.
            return d + 0.35f * Sin(q.x * 0.9f + p.y * 0.55f) * Clamp01((q.x - 6f) * 0.12f);
        }

        // A flat sheet cut to a triangle and laid on the chest: a, b, c its corners, clockwise as seen.
        static float Flap(Vector3 p, Vector3 a, Vector3 b, Vector3 c, float thick)
        {
            var n = Vector3.Cross(b - a, c - a).normalized;
            float h = Vector3.Dot(p - a, n);
            var q = p - n * h;
            return Smax(Max(Edge(q, a, b, n), Max(Edge(q, b, c, n), Edge(q, c, a, n))), Abs(h) - thick, 0.25f);
        }

        static float Edge(Vector3 q, Vector3 a, Vector3 b, Vector3 n) { return Vector3.Dot(q - a, Vector3.Cross(b - a, n).normalized); }

        static float BothSides(Vector3 p, Vector3 a, Vector3 b, Vector3 c, float thick)
        {
            return Flap(V(Abs(p.x), p.y, p.z), a, b, c, thick);
        }

        // A stand-up collar round the neck, open in front by gap degrees either side.
        static float Collar(Vector3 p, float low, float high, float y0, float y1, float thick, float gap)
        {
            float t = Clamp01((p.y - y0) / (y1 - y0)), r = Lerp(high, low, t);
            float a = Abs(Atan2(p.x, p.z + 2.5f)) * Rad2Deg;
            float wall = Abs(Oval(p.x, p.z + 2.5f, r, r * 1.05f)) - thick;
            return Smax(Smax(wall, Max(p.y - y1 + 2.2f * Clamp01(1f - a / 120f), y0 - p.y), 0.35f), (gap * (0.55f + 0.45f * t) - a) * 0.13f, 0.3f);
        }

        // A felt hat: an oval crown of height h on an oval brim whose sides curl; pinned turns its left side up that far.
        static Clay Hat(Vector3 p, float foot, float h, float top, float dent, float brimX, float brimZ, float curl, float pinned, Vector3 felt, Vector3 band)
        {
            p = Turn(p, V(0f, foot, -1.4f), 5f, 0f, 0f);
            float t = Clamp01(p.y / h), rx = 8.5f * Lerp(1f, top, t), rz = 10f * Lerp(1f, top, t);
            float roof = p.y - h + dent * Exp(-p.x * p.x / 7f) * Clamp01(1.3f - Abs(p.z) * 0.07f);
            float crown = Smax(Smax(Oval(p.x, p.z, rx, rz), roof, 1.4f), -p.y - 0.6f, 0.3f);
            float sx = p.x / brimX, o = Sqrt(sx * sx + p.z * p.z / (brimZ * brimZ)), lift = curl * sx * sx * sx * sx - 0.7f * o * o;
            float brim = Smax(Oval(p.x, p.z, brimX, brimZ), Abs(p.y - lift) - 0.3f, 0.3f);
            if (pinned > 0f)
            {
                float up = Smax(Abs(Oval(p.x, p.z, 9.6f + p.y * 0.12f, 11.4f + p.y * 0.12f)) - 0.3f, Max(-0.4f - p.y, p.y - pinned + 0.035f * p.z * p.z), 0.3f);
                brim = Min(Smax(brim, -8.6f - p.x, 0.4f), Smax(up, p.x + 5f, 0.4f));
            }
            var c = Cloth(Smin(crown, brim, 0.8f), p, Mix(felt, felt * 1.4f, Clamp01(o - 0.8f) * 3f), 0.1f);
            float at = Lerp(1f, top, 1.6f / h), ring = Smax(Abs(p.y - 1.6f) - 1f, Oval(p.x, p.z, 8.5f * at + 0.24f, 10f * at + 0.24f), 0.2f);
            return Join(c, Cloth(ring, p, band, 0.2f));
        }

        // ---------------------------------------------------------------- Tamsin Hollis, 58: keeps every promise, and every threat

        static readonly Face hollis = new Face
        {
            Skin = Hex(0xCBA08A), Lips = Hex(0xA8504A), Brows = Hex(0x6A625A), Iris = Hex(0x7890A0), Wide = 0.9f, Neck = 0.72f, Jaw = 3.9f, Chin = -10.9f, ChinWide = 1f,
            Gaunt = 0.25f, Cheek = 1.08f, Nose = 0.94f, NoseWide = 0.78f, Hook = 0.05f, Brow = 0.6f, BrowThick = 0.22f, BrowLift = 0.6f, Lash = 1f, Age = 0.6f, Open = 0.56f, Low = 0.36f, Slant = 0.12f, Mouth = 2.25f, Smile = 0.05f, Lip = 1.5f, Ear = 0.6f,
        };

        static Clay Hollis(Vector3 p)
        {
            var c = Head(hollis, p);
            // An old scar: a white notch through her left brow.
            if (c.Skin > 0.9f) c.C = Mix(c.C, Hex(0xF0DCCB), 1.4f * Crease(p, V(-3.9f, 1f, 8f), V(-3.2f, 4.2f, 7.4f), 0.26f));
            // Iron-grey hair swept back over her ears into a braid that comes forward over her right shoulder.
            var iron = Hex(0x9A9893);
            float locks = Smax(Egg(p, V(0f, 1.6f, -2.8f), V(7.9f, 9.6f, 9.6f)), p.z - 2.8f + 0.42f * Abs(p.y + 1f), 0.8f);
            c = Join(c, Hair(locks, V(p.y + 0.35f * p.z, p.z, p.x * 0.3f), iron, 0.4f));
            // Three strands, each in turn over the other two.
            Vector3 from = V(6.2f, -3.5f, -4.6f), way = V(2.4f, -24f, 14.2f), wide = V(0.9f, 0.1f, -0.4f), deep = V(0.35f, 0.5f, 0.78f);
            float k = Along(p, from, from + way), thin = 1f - 0.35f * k;
            for (int i = 0; i < 3; i++)
            {
                float turn = k * 23f + i * 2.094f;
                var e = p - from - way * k - wide * (1.35f * thin * Sin(turn) + Sin(PI * k)) - deep * (0.6f * thin * Sin(2f * turn));
                c = Join(c, Hair(e.magnitude - 1.15f * thin, V(Vector3.Dot(e, wide), k * 28f, Vector3.Dot(e, deep)), iron, 0.25f));
            }
            c = Join(c, Hat(p, 6f, 7f, 0.94f, 0.4f, 15.5f, 16.5f, 0.7f, 0f, Hex(0x40352D), Bone));
            // Reading spectacles pushed up onto the brim.
            var s = Turn(p, V(0f, 8f, 11.6f), 25f, 0f, 0f);
            s.x = Abs(s.x);
            c = Join(c, Metal(Min(Ring(s - V(2.5f, 0f, 0f), 1.9f, 0.2f), Rod(s, V(0f, 0.35f, 0f), V(0.7f, 0.2f, 0f), 0.17f, 0.17f)), p, Brass));
            // The indigo coat: its collar turned up, long lapels, the seal of the Compact on her left.
            var coat = Hex(0x3A4870);
            float body = Shoulders(p, 21f, 1.5f), lapel = BothSides(p, V(2.6f, -16.5f, 6.8f), V(4f, -36f, 9.4f), V(12f, -19.5f, 6f), 0.5f);
            c = Join(c, Cloth(Min(body, lapel), p, lapel < body ? coat * 1.25f : coat));
            c = Join(c, Cloth(Collar(p, 8.2f, 10.4f, -19f, -9.8f, 0.45f, 40f), p, coat * 1.15f));
            c = Join(c, Cloth(Egg(p, V(0f, -25f, 1f), V(6.5f, 9f, 6.4f)), p, Bone * 0.75f));
            var b = Turn(p, V(-9.6f, -21.5f, 7.2f), 14f, -12f, 0f);
            float seal = Min(Smax(Sqrt(b.x * b.x + b.y * b.y) - 1.9f, Abs(b.z) - 0.35f, 0.2f), Min(Ring(b - V(0f, 0f, 0.35f), 1.6f, 0.2f), Rod(b, V(0f, -0.9f, 0.4f), V(0f, 0.8f, 0.4f), 0.3f, 0.2f)));
            return Join(c, Metal(seal, p, Brass));
        }

        // ---------------------------------------------------------------- Augustin Felk, 52: four minutes, and the Board bills for the fifth

        static readonly Face felk = new Face
        {
            Skin = Hex(0xD0A08A), Lips = Hex(0x9A5A50), Brows = Hex(0x3E3028), Wide = 1.1f, Jaw = 6f, Chin = -11.4f, ChinWide = 2.4f, Fat = 1.05f,
            Cheek = 1.1f, NoseWide = 1.2f, Brow = 1.15f, Age = 0.7f, Mouth = 2.5f, Smile = -0.4f, Skew = 0.35f, Lip = 0.5f, Stubble = 0.45f, Blush = 1.3f, BrowThick = 0.42f, BrowLift = -0.2f,
        };

        static Clay Felk(Vector3 p)
        {
            var c = Head(felk, p);
            float locks = Smax(Egg(p, V(0f, 3f, -2.2f), V(8.5f, 9f, 9.7f)), Max(-p.y - 1.8f, p.z - 2.6f), 0.6f);
            c = Join(c, Hair(locks, p, Hex(0x4A3A30), 0.2f));
            // The conductor's cap: a band, a flat top that flares, a short black peak, a brass plate.
            var h = Turn(p, V(0f, 4.4f, -1.2f), 7f, 0f, 0f);
            float t = Clamp01(h.y / 6.4f), wall = Oval(h.x, h.z, Lerp(9.1f, 10.4f, t * t), Lerp(10.2f, 11.6f, t * t));
            c.D = Max(c.D, h.y - 5.6f); // his head ends under the lid
            c = Join(c, Cloth(Smax(Smax(wall, h.y - 6.4f, 0.5f), -h.y - 0.3f, 0.3f), p, Soot));
            float hoop = Oval(h.x, h.z, 9.3f, 10.4f);
            c = Join(c, Metal(Min(Smax(Abs(h.y - 2.3f) - 0.22f, hoop - 0.12f, 0.1f), Smax(Abs(h.y - 6.3f) - 0.2f, Oval(h.x, h.z, 10.5f, 11.7f), 0.1f)), p, Brass));
            var k = Turn(h, V(0f, 0.2f, 6f), 24f, 0f, 0f);
            c = Join(c, M(Smax(Smax(Oval(k.x, k.z, 8.6f, 9f), Abs(k.y - 0.02f * k.x * k.x * -1f) - 0.22f, 0.2f), -k.z - 1f, 0.3f), Dark * 1.6f, 0.82f));
            var plate = h - V(0f, 4.3f, 10.9f);
            c = Join(c, Metal(Min(Slab(plate, V(2.5f, 1.35f, 0.35f), 0.3f), Slab(plate - V(0f, 0f, 0.3f), V(1.7f, 0.25f, 0.25f), 0.1f)), p, Brass * 1.1f));
            // Small round spectacles, green as bottles; the arms run back over the ears.
            var q = V(Abs(p.x), p.y, p.z);
            var g = Turn(q, V(3.3f, -0.25f, 8.35f), 0f, -10f, 0f);
            c = Join(c, Metal(Min(Ring(g, 2f, 0.2f), Min(Rod(q, V(0f, 0.2f, 9.2f), V(1.4f, 0.1f, 8.7f), 0.18f, 0.18f), Rod(q, V(5.3f, 0f, 7.9f), V(8.3f, 0.8f, 0f), 0.15f, 0.15f))), p, Brass));
            c = Join(c, M(Smax(Ball(g, V(0f, 0f, -3.4f), 3.9f), Max(Sqrt(g.x * g.x + g.y * g.y) - 1.95f, -g.z - 0.1f), 0.05f), Mix(Hex(0x0E2A1C), Hex(0x3E8A5A), 0.5f + g.y * 0.28f - g.x * 0.12f), 0.95f));
            // The brass hearing horn at his right ear.
            float horn = Smin(Rod(p, V(8.2f, -1.2f, -0.6f), V(10.4f, -2.2f, 1.6f), 0.6f, 0.8f), Rod(p, V(10.4f, -2.2f, 1.6f), V(12.4f, 0.8f, 5.4f), 0.8f, 2.5f), 0.4f);
            horn = Smax(horn, -Rod(p, V(10.8f, -1.6f, 2.3f), V(13.2f, 2f, 6.9f), 0.5f, 2.9f), 0.15f);
            c = Join(c, Metal(horn, p, Brass));
            // Black coat, claret waistcoat, a stiff white collar with its two points turned down, a black tie, the watch chain.
            c = Join(c, Cloth(Shoulders(p, 24f, 1f), p, Soot * 1.25f));
            c = Join(c, Cloth(BothSides(p, V(3.4f, -17f, 7.6f), V(4.2f, -38f, 10.6f), V(12.5f, -21f, 6.6f), 0.5f), p, Soot * 1.9f, 0.3f));
            c = Join(c, Cloth(Egg(p, V(0f, -30f, 0f), V(9f, 11f, 9.6f)), p, Hex(0x5A2028), 0.25f));
            c = Join(c, M(Collar(p, 8f, 8.6f, -18.5f, -10.2f, 0.4f, 6f), Hex(0xE4DFD2) * (1f + 0.06f * Rough(p * 0.5f)), 0.35f));
            c = Join(c, M(BothSides(p, V(0.5f, -12.4f, 6.9f), V(1.2f, -17.6f, 9.4f), V(5f, -13.4f, 6.2f), 0.3f), Hex(0xEDE8DB), 0.35f));
            c = Join(c, Cloth(Min(Egg(p, V(0f, -16.6f, 7.4f), V(1.7f, 1.4f, 1.3f)), Egg(p, V(0f, -22f, 8f), V(2.2f, 5.4f, 1.6f))), p, Dark * 1.8f, 0.4f));
            float link = Abs(p.x + 0.4f) < 9f ? Rod(p, V(p.x, -24.6f + 0.035f * p.x * p.x, 9.9f - 0.03f * p.x * p.x), V(p.x + 0.01f, -24.6f + 0.035f * p.x * p.x, 9.9f - 0.03f * p.x * p.x), 0.32f, 0.32f) + 0.12f * Sin(p.x * 7f) : 9f;
            return Join(c, Metal(link, p, Brass * 1.2f));
        }

        // ---------------------------------------------------------------- Ottoline Spar, 71: gentle, patient, oil on her hands

        static readonly Face spar = new Face
        {
            Skin = Hex(0xD0A48C), Lips = Hex(0xA06A60), Brows = Hex(0xBDB4A8), Iris = Hex(0x5E8AA0), Wide = 0.93f, Jaw = 4f, Chin = -10.4f, ChinWide = 1.2f, Fat = 0.72f,
            Cheek = 1.12f, Nose = 0.98f, NoseWide = 1.05f, Brow = 0.8f, BrowThick = 0.22f, BrowLift = 0.4f, Kind = 0.5f, Lash = 0.7f, Age = 1.1f, Open = 0.56f, Low = 0.42f, Mouth = 2.6f, Smile = 0.45f, Lip = 0.5f, Blush = 1.2f, Ear = 0.6f,
        };

        static Clay Spar(Vector3 p)
        {
            var c = Head(spar, p);
            // The close leather hood: sewn along the crown, piped round the face, tied at the throat.
            var leather = Mix(Hex(0x70402A), Hex(0x3E261C), 0.5f + 0.9f * Rough(p * 0.22f));
            float hood = Smin(Egg(p, V(0f, 3.4f, -1.9f), V(8.2f, 9.6f, 10.2f)), Rod(p, V(0f, -4f, -2.6f), V(0f, -16f, -4f), 7.4f, 9.4f), 2f);
            float face = Egg(p, V(0f, -1.6f, 9f), V(6.2f, 8.4f, 9.5f));
            float shell = Smax(hood, -face, 0.35f) + 0.25f * Bump(p.x, 0.22f) - 0.18f * Bump(Abs(p.x) - 0.7f, 0.3f) + 0.22f * Sin(p.y * 0.9f + Abs(p.x) * 0.5f) * Clamp01((-6f - p.y) * 0.2f);
            float stitch = Bump(Abs(p.x) - 1.1f, 0.16f) * Clamp01(3f * Sin(p.y * 3.4f + p.z * 3.4f));
            var worn = Mix(leather, Hex(0xA87850), Clamp01(0.55f * Bump(Abs(p.x) - 0.75f, 0.35f) + 0.8f * (Rough(p * 1.1f) - 0.35f)));
            c = Join(c, Cloth(shell - 0.1f * stitch + 0.045f * Noise(p * 1.8f), p, Mix(worn * (1f - 0.5f * Bump(p.x, 0.22f)), Bone, stitch), 0.42f));
            c = Join(c, Cloth(Sqrt(Sq(Max(0f, hood + 0.1f)) + face * face) - 0.5f, p, leather * 0.62f, 0.4f));
            var q = V(Abs(p.x), p.y, p.z);
            c = Join(c, Cloth(Min(Egg(p, V(0f, -12.6f, 6.6f), V(1.3f, 1f, 1f)), Rod(q, V(0.5f, -13f, 7f), V(2f, -19.5f, 8.8f), 0.36f, 0.3f)), p, leather * 0.7f, 0.35f));
            // The lens she sees with: a thick brass ring with three rivets, dark glass, on a strap.
            var g = Turn(p, V(3.35f, 0f, 7.9f), 0f, -14f, 0f);
            float r = Sqrt(g.x * g.x + g.y * g.y), tube = Smax(Abs(r - 2.1f) - 0.62f, Abs(g.z + 0.3f) - 1f, 0.3f);
            for (int i = 0; i < 3; i++) { float a = 0.5f + i * 2.094f; tube = Min(tube, Ball(g, V(Sin(a) * 2.1f, Cos(a) * 2.1f, 0.72f), 0.34f)); }
            c = Join(c, Metal(tube, p, Brass * 1.15f));
            c = Join(c, M(Smax(Ball(g, V(0f, 0f, -2.6f), 3f), r - 1.6f, 0.05f), Mix(Hex(0x1B3A44), Hex(0x7FC0C4), 0.35f + g.y * 0.3f + g.x * 0.12f), 0.95f));
            float strap = Smax(Abs(face) - 0.9f, Abs(p.y - 1.6f - 0.42f * (p.x - 3.3f)) - 0.55f, 0.2f);
            strap = Smax(Abs(FaceShape(spar, p)) - 0.28f, Max(Abs(p.y - 1.9f + 0.32f * (p.x - 1.2f)) - 0.6f, p.x - 1.8f), 0.15f);
            c = Join(c, Cloth(strap, p, Hex(0x3E2A20), 0.4f));
            // A brown shift under a verdigris apron with a riveted plate, and the wrench she wears like a cross.
            c = Join(c, Cloth(Shoulders(p, 17.5f, 3f), p, Hex(0x6A5442)));
            float bib = Smax(Egg(p, V(0f, -31f, -2.6f), V(17f, 14.4f, 12.4f)), Max(q.x - 7.4f, p.y + 19.5f), 0.4f);
            c = Join(c, Cloth(Min(bib, Rod(q, V(6.4f, -20f, 7.2f), V(8.4f, -15.4f, -2f), 0.9f, 0.9f)), p, Hex(0x3F7A6A), 0.25f));
            float chain = Rod(q, V(0.4f, -22.4f, 9.6f), V(6.8f, -13.8f, 4.6f), 0.26f, 0.26f) + 0.1f * Sin(p.y * 7f);
            var w = Turn(p, V(0f, -25.4f, 10.2f), 0f, 0f, 8f);
            float wrench = Min(Slab(w, V(0.55f, 2.6f, 0.35f), 0.2f), Smax(Sqrt(w.x * w.x + Sq(w.y - 3f)) - 1.35f, Max(Abs(w.z) - 0.4f, 0.55f - Max(Abs(w.x), 3f - w.y)), 0.1f));
            return Join(c, Metal(Min(chain, wrench), p, Hex(0xB8B2A6)));
        }

        static float Sq(float x) { return x * x; }

        // ---------------------------------------------------------------- Mags Tallow, 44: friend means customer

        static readonly Face tallow = new Face
        {
            Skin = Hex(0x9C6748), Lips = Hex(0x8E4A3E), Brows = Hex(0x2A1C14), Iris = Hex(0x7A4E22), Wide = 1.06f, Jaw = 5.2f, Chin = -10.6f, ChinWide = 1.7f, Fat = 0.92f,
            Cheek = 1.12f, Nose = 0.93f, NoseWide = 1.16f, Brow = 0.9f, BrowThick = 0.36f, BrowLift = 0.5f, Lash = 1f, Age = 0.45f, Open = 0.5f, Low = 0.3f, Slant = 0.08f, Mouth = 3.2f, Smile = 1.15f, Lip = 0.9f, Grin = 0.95f, Freckles = 1f, Blush = 1.1f,
        };

        static Clay Tallow(Vector3 p)
        {
            var c = Head(tallow, p);
            // Loose dark hair, bleached by the sun at the ends.
            var q = V(Abs(p.x), p.y, p.z);
            float locks = Smin(Smax(Egg(p, V(0f, 3f, -2.2f), V(8.7f, 9.4f, 9.9f)), p.z - 2.4f + 0.2f * p.y, 0.6f), Rod(q, V(7.8f, -1f, -1.6f), V(8.6f, -15f, 1f), 2f, 1.1f), 1.4f);
            c = Join(c, Hair(locks, V(p.x + 0.5f * Sin(p.y * 0.6f), p.y, p.z), Mix(Hex(0x8A5C34), Hex(0x3A2418), (p.y + 13f) * 0.1f), 0.5f));
            c = Join(c, Hat(p, 5.6f, 8.6f, 0.82f, 1.5f, 16.8f, 17f, 1.6f, 7.6f, Hex(0x8F6C42), Hex(0x4A3222)));
            // Goggles of smoked glass pushed up on the crown, and the knots of what people owe her on the pinned side.
            var g = Turn(p, V(0f, 9f, 9.4f), -8f, 0f, 0f);
            g.z += 0.045f * g.x * g.x;
            c = Join(c, Cloth(Slab(g, V(6f, 1.9f, 1f), 0.9f), p, Hex(0x3A2C24), 0.4f));
            c = Join(c, M(Slab(V(Abs(g.x) - 2.9f, g.y, g.z - 0.75f), V(2.2f, 0.85f, 0.5f), 0.45f), Hex(0x1E2428), 0.95f));
            for (int i = 0; i < 3; i++)
            {
                float x = -9.4f + i * 0.3f, z = 4.4f - i * 2f, len = 9f + (i * 5 % 3) * 1.6f, y = Clamp(p.y, 11f - len, 11f);
                float cord = (p - V(x - 1f, y, z)).magnitude - 0.24f - 0.3f * Bump(Repeat(p.y + i, 2.6f) - 1.3f, 0.4f);
                c = Join(c, Cloth(cord, p, Bone));
            }
            // The dust scarf, dark red, loose round the neck, its point on the chest.
            float scarf = 9f;
            for (int i = 0; i < 3; i++) { var s = Turn(p, V(0f, -13.4f - i * 1.9f, -1.6f + i * 0.5f), 14f + i * 3f, 0f, i * 5f - 4f); scarf = Smin(scarf, Sqrt(Sq(Oval(s.x, s.z, 8f + i * 0.9f, 8.6f + i * 0.9f)) + s.y * s.y) - 1.5f, 0.6f); }
            scarf = Smin(scarf, Flap(p, V(-7.4f, -17.4f, 7f), V(7.4f, -17.4f, 7f), V(0.6f, -27f, 11f), 0.45f), 0.8f);
            c = Join(c, Cloth(scarf + 0.22f * Sin(p.x * 1.3f + p.y * 1.1f), p, Hex(0x8A2A22)));
            // The canvas coat, patch on patch.
            float cell = Noise(V(Floor((p.x + 0.4f * p.y) / 5.2f) * 7.7f, Floor((p.y - 0.2f * p.x) / 4.4f) * 5.3f, 3f));
            float ex = Abs(Repeat((p.x + 0.4f * p.y) / 5.2f, 1f) - 0.5f), ey = Abs(Repeat((p.y - 0.2f * p.x) / 4.4f, 1f) - 0.5f), seam = Clamp01((Max(ex, ey) - 0.45f) * 24f);
            return Join(c, Cloth(Shoulders(p, 22.5f, 1f) + 0.16f * seam, p, Mix(Hex(0xB08A50), Hex(0x7E6238), cell * 1.6f + 0.3f) * (1f - 0.35f * seam)));
        }

        // ---------------------------------------------------------------- Mother Wrack, eldest of the covens: sweet as a grandmother

        static readonly Face wrack = new Face
        {
            Skin = Hex(0x93A07C), Lips = Hex(0x6E5A58), Brows = Hex(0xC8CDBE), Iris = Hex(0x9CF2A0), Wide = 0.9f, Jaw = 3.9f, Chin = -12f, ChinWide = 0.8f, Gaunt = 0.95f,
            Cheek = 1.15f, Nose = 1.32f, NoseWide = 1.02f, Hook = 0.95f, Brow = 1.05f, BrowThick = 0.3f, BrowLift = 0.25f, Kind = 0.7f, Age = 1.5f, Open = 0.6f, Low = 0.44f, Slant = -0.12f, Mouth = 2.8f, Smile = 0.8f, Lip = 0.4f, Blush = 0.5f, Ear = 1.1f,
        };

        static Clay Wrack(Vector3 p)
        {
            var c = Head(wrack, p);
            if (p.z > 5f) c = Join(c, M(Smin(c.D, Min(Ball(p, V(1.7f, -9.7f, 8f), 0.5f), Ball(p, V(-0.6f, -2.6f, 10.6f), 0.42f)), 0.3f), wrack.Skin * 0.8f, 0.4f, 1f));
            var q = V(Abs(p.x), p.y, p.z);
            // White hair in strings, out from under the shawl.
            float locks = Smax(Egg(p, V(0f, 3f, -1.6f), V(7.6f, 8.9f, 9.6f)), -Egg(p, V(0f, -3f, 9.5f), V(5.4f, 9f, 9f)), 0.5f);
            for (int i = 0; i < 4; i++)
            {
                float x = 5.6f + i * 0.8f, wave = 0.5f * Sin(p.y * (0.5f + 0.09f * i) + i * 2f + (p.x > 0f ? 1f : 0f)), end = -11f - (i * 7 % 4) * 2.6f;
                locks = Smin(locks, Rod(q - V(wave, 0f, 0.4f * wave), V(x - 0.8f, 3f, 4.4f - i * 0.6f), V(x + 0.9f, end, 6.4f - i * 0.5f), 0.95f, 0.22f), 0.5f);
            }
            c = Join(c, Hair(locks, p, Hex(0xBFC3B4), 0.4f));
            // The shawl over her head: ragged at the edge, heavy, plum gone grey.
            float over = Smin(Egg(p, V(0f, 3.2f, -3f), V(9.8f, 10.6f, 11f)), Rod(p, V(0f, -5f, -4f), V(0f, -20f, -5f), 9f, 13f), 3f);
            float open = Egg(p, V(0f, -3.4f, 10f), V(7.7f, 11.8f, 10.4f)) + 0.5f * Noise(p * 0.7f);
            float round = Atan2(p.x, p.z + 3f), fold = 0.55f * Sin(round * 11f + p.y * 0.14f + 1.6f * Noise(p * 0.2f)) * Clamp01((7f - p.y) * 0.09f);
            var plum = Mix(Hex(0x2E2434), Hex(0x5A4460), 0.5f + p.y * 0.04f + 0.5f * Rough(p * 0.25f));
            c = Join(c, Cloth(Smax(over + fold, -open, 0.6f), p, plum));
            c = Join(c, Cloth(Shoulders(p, 18f, 3.5f) + fold, p, plum * 0.7f));
            // A bone pin, and the bog light she keeps in a vial.
            c = Join(c, M(Min(Rod(p, V(-4.4f, -15.4f, 9f), V(4f, -13.6f, 9.6f), 0.42f, 0.3f), Ball(p, V(-4.8f, -15.5f, 9f), 0.85f)), Bone, 0.4f));
            return Join(c, M(Egg(p, V(0.4f, -18.8f, 10.4f), V(1.3f, 2f, 1.2f)), Hex(0x8FF0A8) * 2.6f, 0.9f));
        }

        // ---------------------------------------------------------------- Isholt, Warden of the Glacians: slow to speak, slow to forgive

        static readonly Face isholt = new Face
        {
            Skin = Hex(0x9DBBCB), Lips = Hex(0x7C93A4), Brows = Hex(0xE4EAEC), Iris = Hex(0x9ADCF0), Wide = 1.06f, Jaw = 5.6f, Chin = -11.6f, ChinWide = 2.2f, Gaunt = 0.4f,
            Cheek = 1.16f, Nose = 1.1f, NoseWide = 1.22f, Hook = 0.15f, Brow = 1.35f, BrowThick = 0.62f, BrowLift = -0.15f, Age = 0.9f, Open = 0.4f, Low = 0.28f, Mouth = 2.5f, Smile = -0.15f, Lip = 0.6f, Blush = 0.4f,
        };

        static Clay Isholt(Vector3 p)
        {
            var c = Head(isholt, p);
            var q = V(Abs(p.x), p.y, p.z);
            var snow = Hex(0xD8E0E4);
            float locks = Smax(Egg(p, V(0f, 3.4f, -2.2f), V(8.7f, 9.8f, 10f)), Max(-p.y - 6f, p.z - 4f + 0.62f * Max(0f, 5.5f - p.y) - 0.5f * Max(0f, p.y - 7f)), 0.7f);
            c = Join(c, Hair(locks, Back(p) * 1.5f, snow, 0.35f));
            // The beard: full from the cheekbones down, a moustache over it, two braids bound in silver.
            float beard = Smin(Smax(Egg(p, V(0f, -10.6f, 3.6f), V(6.9f, 7.4f, 6f)), -Egg(p, V(0f, -3.4f, 9.5f), V(5.4f, 4.4f, 6f)), 0.6f), Rod(q, V(7.4f, -1f, 0.6f), V(5.6f, -9f, 3f), 1.3f, 2.8f), 1.4f);
            beard = Smax(beard, -Egg(p, V(0f, -7.4f, 9.8f), V(1.9f, 0.75f, 2.4f)), 0.4f);
            beard = Smin(beard, Rod(q, V(0.5f, -5.4f, 9.4f), V(3.8f, -8.6f, 7.6f), 0.95f, 0.5f), 0.4f);
            c = Join(c, Hair(beard, Down(p) * 1.5f, snow, 0.45f));
            float braid = Rod(q, V(2.6f, -14f, 7.4f), V(3.4f, -25f, 9.6f), 1.5f, 0.9f) + 0.3f * Sin(p.y * 2.6f + q.x * 1.4f);
            c = Join(c, Hair(braid, p, snow * 0.92f, 0.3f));
            c = Join(c, Metal(Smax(Rod(q, V(2.7f, -15f, 7.6f), V(3.2f, -22f, 9f), 1.75f, 1.4f), Abs(Abs(p.y + 18.6f) - 2.6f) - 0.55f, 0.15f), p, Hex(0xA9B6BE)));
            // A warden's band of old silver with a splinter of ice over the brow.
            var h = Turn(p, V(0f, 6.2f, -1.6f), 10f, 0f, 0f);
            c = Join(c, Metal(Smax(Oval(h.x, h.z, 8.8f, 10.2f), Abs(h.y) - 0.9f, 0.2f), p, Hex(0x9FB0BC)));
            float ice = 9f;
            for (int i = -1; i <= 1; i++) ice = Min(ice, Rod(h, V(i * 2.3f, -0.6f, 9.9f - Abs(i) * 0.4f), V(i * 3f, 4.6f - Abs(i) * 1.6f, 9.8f), 0.85f, 0.12f));
            c = Join(c, M(ice, Hex(0x8FD4F0), 0.92f, 0.6f));
            // The cloak, and white fur thick round the neck.
            c = Join(c, Cloth(Shoulders(p, 25f, 0.5f), p, Hex(0x34506C)));
            float fur = Sqrt(Sq(Oval(p.x, p.z + 3.5f, 13.5f, 12.4f)) + Sq(p.y + 18.6f - 0.16f * p.z)) - 4.4f;
            return Join(c, Hair(fur, V(Atan2(p.x, p.z + 3.5f) * 24f, 9f * Atan2(p.y + 18.6f, Oval(p.x, p.z + 3.5f, 13.5f, 12.4f)), 0f), Hex(0xBAC4CA), 0.7f));
        }

        // ---------------------------------------------------------------- Saelin Orrow, first of the ancient elves to wake: gentle, tired, a little sharp

        static readonly Face saelin = new Face
        {
            Skin = Hex(0xDFC4A8), Lips = Hex(0xB87468), Brows = Hex(0x3A2C28), Iris = Hex(0xC79A3A), Wide = 0.88f, Neck = 0.74f, Jaw = 3.5f, Chin = -11f, ChinWide = 0.75f, Gaunt = 0.3f,
            Cheek = 1.05f, Nose = 0.98f, NoseWide = 0.72f, Brow = 0.55f, BrowThick = 0.22f, BrowLift = 0.3f, Kind = 0.6f, Lash = 1f, Age = 0.12f, Open = 0.47f, Low = 0.38f, Slant = 0.12f, Mouth = 2.15f, Smile = 0.3f, Lip = 1.4f, Blush = 0.8f, Point = 1f,
        };

        static Clay Saelin(Vector3 p)
        {
            var c = Head(saelin, p);
            var q = V(Abs(p.x), p.y, p.z);
            // Long dark hair parted in the middle, behind the ears and down over the shoulders.
            float line = Lerp(1.6f, 7.4f, Clamp01((p.y - 0.5f) / 6.5f));
            float locks = Smax(Egg(p, V(0f, 3.8f, -2.2f), V(8.3f, 9.9f, 10.4f)) + 0.3f * Bump(p.x, 0.3f), p.z - line, 0.8f);
            locks = Smin(locks, Smin(Rod(q, V(5.8f, 1f, -4.4f), V(8.2f, -15f, -2.6f), 3f, 2.4f), Rod(q, V(8.2f, -15f, -2.6f), V(9.4f, -34f, 6f), 2.4f, 2f), 1f), 1.6f);
            locks = Smax(locks, 0.5f - EarShape(saelin, p), 0.4f);
            c = Join(c, Hair(locks, V(p.z, q.x - p.y, 0.8f * p.x * Clamp01((3f - p.y) * 0.2f)), Hex(0x3E3848), 0.3f));
            // The gold circlet with its blue stone.
            var h = Turn(p, V(0f, 6.9f, -1.8f), -4f, 0f, 0f);
            float dip = 1.3f * Exp(-h.x * h.x / 5f) * Clamp01(h.z);
            c = Join(c, Metal(Smax(Oval(h.x, h.z, 8.4f, 10.5f), Abs(h.y + dip) - 0.42f, 0.15f), p, Gold));
            c = Join(c, M(Egg(h, V(0f, -1.5f, 10.5f), V(0.95f, 1.35f, 0.6f)), Hex(0x2C5AC8) * 1.4f, 0.95f));
            // Robes of lapis with a high gold-edged collar.
            var lapis = Hex(0x2B4696);
            c = Join(c, Cloth(Shoulders(p, 19f, 3f), p, lapis));
            float wall = Collar(p, 9.4f, 9f, -20f, -11.5f, 0.4f, 34f);
            c = Join(c, Cloth(wall, p, lapis * 1.2f));
            c = Join(c, Metal(Smax(Abs(wall) - 0.25f, -p.y - 12.9f, 0.1f), p, Gold));
            c = Join(c, Cloth(Egg(p, V(0f, -26f, 0.4f), V(6.8f, 9f, 6.8f)), p, Hex(0xE2D8C2)));
            return Join(c, Metal(Flap(p, V(-1.2f, -18f, 8.2f), V(1.2f, -18f, 8.2f), V(0f, -23f, 9.8f), 0.4f), p, Gold));
        }
    }
}
