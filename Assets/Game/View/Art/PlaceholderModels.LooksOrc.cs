using UnityEngine;

namespace AgeOfVillages.View
{
    // The Orcs' looks: Brawlers (black hides and war paint under tusks and spikes), Exploding Wagons (odd plates, cogs, crooked pipes)
    // and Riders and Bears (tall hide tents, antlers, drying racks).
    public static partial class PlaceholderModels
    {
        const Swatch BoneSwatch = Swatch.Canvas;

        // ---------------------------------------------------------------- Brawlers

        static Swatch DarkHide(int c) { return (c * 7 % 5) switch { 0 => Swatch.RanchRed, 1 => Swatch.FeltBlack, 2 => Swatch.HorseDark, 3 => Swatch.Horse, _ => Swatch.FeltBlack }; }

        // Hides stretched over a ridge that climbs at both ends to crossed poles, a row of bone spikes along it.
        static void SpikedRoof(in LookRoof r)
        {
            float x = r.X + r.Over, z = r.Z + r.Over, high = r.Rise * 1.25f + 0.08f;
            float Top(float u) { return high * (0.9f + 0.34f * (2f * u - 1f) * (2f * u - 1f)); }
            int n = Mathf.Max(3, Mathf.RoundToInt(x / 0.17f));
            for (int s = -1; s <= 1; s += 2)
            {
                float side = s;
                body.Drape((u, v) => new Vector3(Mathf.Lerp(-x, x, u), Top(u) * Mathf.Pow(1f - v, 1.18f) - 0.04f * v, side * z * v), n, 5, DarkHide, Vector3.up);
                for (int c = 0; c < n; c++)
                {
                    // Ragged edges, and a sharpened stake sticking out under every other hide.
                    var a = new Vector3(Mathf.Lerp(-x, x, c / (float)n), -0.04f, s * z); var b = new Vector3(Mathf.Lerp(-x, x, (c + 1f) / n), -0.04f, s * z);
                    Scallop(a, b, DarkHide(c));
                    if (c % 2 == 1 || r.Small) continue;
                    var root = (a + b) * 0.5f + new Vector3(0f, 0.02f, -s * 0.12f);
                    Tube(v => root + new Vector3(0f, 0.12f * v * v, s * 0.3f * v), 0.055f, 0.004f, BoneSwatch);
                }
            }
            Ends(r, t => Top(0f) * Mathf.Pow(1f - Mathf.Abs(t), 1.18f));
            for (int e = -1; e <= 1; e += 2)
                for (int s = -1; s <= 1; s += 2)
                {
                    var foot = new Vector3(e * (x - 0.02f), 0f, s * r.Z * 0.62f); var tip = new Vector3(e * (x + 0.1f), Top(0f) + (r.Small ? 0.16f : 0.42f), -s * r.Z * 0.24f);
                    Tube(v => Vector3.Lerp(foot, tip, v) + Vector3.up * (0.1f * Mathf.Sin(v * Mathf.PI)), 0.055f, 0.012f, Swatch.TimberDark);
                }
            if (r.Small) return;
            int spikes = Mathf.Max(2, Mathf.RoundToInt(x / 0.17f));
            for (int i = 0; i < spikes; i++)
            {
                float u = (i + 0.5f) / spikes;
                body.Cylinder(new Vector3(Mathf.Lerp(-x, x, u), Top(u) - 0.05f, 0f), 0.08f, 0f, i % 2 == 0 ? 0.48f : 0.34f, 6, BoneSwatch, BoneSwatch, false);
            }
        }

        static void SpikedDress(LookSite at)
        {
            if (at.Kind == LookKind.Tower || at.Kind == LookKind.Field) return;
            if (body.Fine) Palisade(at);
            if (!at.Big) return;
            // Great tusks standing at the front corners, bent over the way in; a pair more at the back when the town is grand.
            float tall = 1.15f + 0.22f * at.Level;
            for (int s = -1; s <= 1; s += 2)
            {
                Tusk(new Vector3(s * (at.Hx - 0.06f), 0f, -at.Hz + 0.06f), -s, tall);
                if (at.Grand) Tusk(new Vector3(s * (at.Hx - 0.1f), 0f, at.Hz - 0.1f), -s, tall + 0.35f);
            }
            SkullPole(at, new Vector3(at.Hx * 0.55f, 0f, -at.Hz + 0.02f), 1.2f);
        }

        static void Tusk(Vector3 foot, int inward, float tall)
        {
            Tube(v => foot + new Vector3(inward * (0.3f * v * v * v - 0.12f * Mathf.Sin(v * Mathf.PI)) * tall * 0.7f, tall * Mathf.Sin(v * 1.35f), 0f), 0.16f, 0.01f, BoneSwatch);
            body.Cylinder(foot, 0.19f, 0.17f, 0.16f, 8, Swatch.Leather, Swatch.Leather);
        }

        // A horned skull on a pole, the side's banner under it.
        static void SkullPole(LookSite at, Vector3 foot, float tall)
        {
            BannerPole(at, foot, tall, Swatch.TimberDark);
            var head = foot + Vector3.up * (tall + 0.08f);
            body.Blob(head, new Vector3(0.1f, 0.12f, 0.11f), 8, 5, BoneSwatch);
            body.Taper(head + new Vector3(0f, -0.16f, -0.05f), new Vector2(0.07f, 0.07f), new Vector2(0.12f, 0.12f), 0.12f, BoneSwatch, BoneSwatch);
            for (int s = -1; s <= 1; s += 2) Tube(v => head + new Vector3(s * (0.08f + 0.2f * v), 0.04f + 0.18f * v * v, 0f), 0.04f, 0.004f, BoneSwatch);
        }

        // Sharpened logs round the back and down the sides, no two as high.
        static void Palisade(LookSite at)
        {
            float x = at.Hx - 0.06f, z = at.Hz - 0.06f, front = at.Big ? -at.Hz * 0.35f : at.Hz * 0.2f;
            void Row(Vector3 a, Vector3 b)
            {
                int n = Mathf.RoundToInt((b - a).magnitude / 0.18f);
                for (int i = 0; i <= n; i++)
                {
                    float tall = 0.36f + 0.2f * Noise.Hash(i, n, 23);
                    var p = Vector3.Lerp(a, b, i / (float)n);
                    body.Cylinder(p, 0.045f, 0.045f, tall, 5, Swatch.Timber, Swatch.Timber, false);
                    body.Cylinder(p + Vector3.up * tall, 0.045f, 0f, 0.13f, 5, Swatch.Plank, Swatch.Plank, false);
                }
            }
            Row(new Vector3(-x, 0, z), new Vector3(x, 0, z));
            for (int s = -1; s <= 1; s += 2) Row(new Vector3(s * x, 0, front), new Vector3(s * x, 0, z));
        }

        // ---------------------------------------------------------------- Exploding Wagons

        static readonly Swatch[] scrap = { Swatch.Tin, Swatch.Copper, Swatch.BlackIron, Swatch.Tin, Swatch.Ochre, Swatch.Weathered, Swatch.BlackIron, Swatch.Mesa };

        static Swatch Scrap(int i, int j, int seed) { return scrap[Mathf.FloorToInt(Noise.Hash(i, j, seed) * scrap.Length) % scrap.Length]; }

        // A lopsided roof of odd plates, each lying as it was dropped, and a great cog stood in the ridge.
        static void ScrapRoof(in LookRoof r)
        {
            float x = r.X + r.Over, z = r.Z + r.Over, high = r.Rise * 1.15f + 0.05f, off = r.Z * 0.28f;
            body.Beam(new Vector3(-x, high, off), new Vector3(x, high, off), 0.1f, Swatch.Iron);
            for (int s = -1; s <= 1; s += 2)
            {
                float run = s * z - off;
                body.Quad(new Vector3(-s * -x, 0f, s * z), new Vector3(-s * -x, high, off), new Vector3(-s * x, high, off), new Vector3(-s * x, 0f, s * z), Swatch.FeltBlack, 0f, 1f, true);
                int cols = Mathf.Max(2, Mathf.RoundToInt(x / 0.23f)), rows = Mathf.Abs(run) > 0.5f ? 2 : 1;
                for (int j = 0; j < rows; j++)
                    for (int i = 0; i < cols; i++)
                    {
                        float q = Noise.Hash(i, j, r.Seed + s), w = x / cols * (1.08f + 0.2f * q), cx = Mathf.Lerp(-x, x, (i + 0.5f) / cols), skew = (Noise.Hash(i, j, r.Seed + 7) - 0.5f) * 0.12f;
                        float v0 = j / (float)rows, v1 = (j + 1f) / rows + 0.07f + 0.06f * q, lift = 0.05f + 0.05f * q + (j == 0 ? 0.05f : 0f);
                        var hi = new Vector3(cx, Mathf.Lerp(high, 0f, v0) + lift * 0.6f, off + run * v0); var lo = new Vector3(cx + skew, Mathf.Lerp(high, 0f, v1) + lift, off + run * v1);
                        var a = new Vector3(w, 0f, skew);
                        if (s < 0) Slab(lo - a, lo + a, hi + a, hi - a, 0.03f, Scrap(i, j, r.Seed + s));
                        else Slab(hi - a, hi + a, lo + a, lo - a, 0.03f, Scrap(i, j, r.Seed + s));
                    }
            }
            float mid = off / z;
            Ends(r, t => high * (t < mid ? (t + 1f) / (1f + mid) : (1f - t) / (1f - mid)));
            if (!r.Small) Cog(new Vector3(-r.X * 0.3f, high + 0.08f, off), 0.36f, Quaternion.identity, Swatch.Copper);
        }

        // A cog facing -z.
        static void Cog(Vector3 at, float r, Quaternion turn, Swatch metal)
        {
            body.Push(Matrix4x4.TRS(at, turn * Quaternion.Euler(-90f, 0f, 0f), Vector3.one));
            body.Cylinder(new Vector3(0, -0.04f, 0), r * 0.82f, r * 0.82f, 0.08f, 12, metal, metal);
            body.Cylinder(new Vector3(0, -0.06f, 0), r * 0.3f, r * 0.3f, 0.12f, 8, Swatch.Iron, Swatch.FeltBlack);
            int teeth = body.Fine ? 10 : 6;
            for (int i = 0; i < teeth; i++)
            {
                body.Push(Matrix4x4.Rotate(Quaternion.Euler(0f, i * 360f / teeth, 0f)));
                body.Block(new Vector3(r * 0.88f, -0.04f, 0f), new Vector3(r * 0.26f, 0.08f, r * 0.24f), metal, metal);
                body.Pop();
            }
            body.Pop();
        }

        static void ScrapDress(LookSite at)
        {
            if (at.Kind == LookKind.Tower || at.Kind == LookKind.Field) return;
            if (body.Fine) ScrapFence(at);
            float tall = at.Roofline + (at.Big ? 0.6f : 0.15f);
            CrookedPipe(at, at.Back(0.2f), at.Big ? 0.13f : 0.08f, tall, at.Big);
            if (!at.Big) return;
            // A cog against the front corner, a tank on legs from Town on, a second pipe in Boomtown.
            Cog(new Vector3(-at.Hx + 0.24f, 0.34f, -at.Hz + 0.02f), 0.34f, Quaternion.Euler(14f, 16f, 0f), Swatch.Iron);
            BannerPole(at, new Vector3(at.Hx - 0.08f, 0f, -at.Hz + 0.04f), 1.35f, Swatch.Iron);
            if (at.Grand) CrookedPipe(at, at.Back(0.2f) + new Vector3(0f, 0f, -0.36f), 0.1f, tall - 0.4f, false);
            if (at.Level < 2) return;
            var t = at.Back(0.28f, -1f);
            float leg = Mathf.Max(0.9f, at.Eave.y * 0.95f);
            for (int i = 0; i < 4; i++)
            {
                var d = new Vector3(i % 2 == 0 ? -0.2f : 0.2f, 0f, i < 2 ? -0.2f : 0.2f);
                body.Beam(new Vector3(t.x, 0f, t.z) + d, new Vector3(t.x, leg, t.z) + d * 0.8f, 0.05f, Swatch.Iron);
            }
            body.Cylinder(new Vector3(t.x, leg, t.z), 0.27f, 0.27f, 0.5f, 12, Swatch.Copper, Swatch.Iron);
            for (int i = 0; i < 2; i++) body.Cylinder(new Vector3(t.x, leg + 0.08f + i * 0.3f, t.z), 0.285f, 0.285f, 0.05f, 12, Swatch.Iron, Swatch.Iron, false);
            body.Blob(new Vector3(t.x, leg + 0.5f, t.z), new Vector3(0.27f, 0.12f, 0.27f), 12, 5, Swatch.Copper);
            at.Top = Mathf.Max(at.Top, leg + 0.5f);
        }

        // A flue of three odd lengths that never met straight, under a rain cap.
        static void CrookedPipe(LookSite at, Vector3 foot, float r, float tall, bool smokes)
        {
            foot.y = 0f;
            var a = foot + new Vector3(0f, tall * 0.45f, 0f); var b = a + new Vector3(-Mathf.Sign(foot.x) * 0.16f, tall * 0.2f, -0.05f); var c = b + new Vector3(0.03f, tall * 0.35f, 0f);
            Tube(v => Vector3.Lerp(foot, a, v), r * 1.3f, r * 1.2f, Swatch.Mesa);
            Tube(v => Vector3.Lerp(a, b, v), r * 1.05f, r * 1.05f, Swatch.Iron);
            Tube(v => Vector3.Lerp(b, c, v), r, r, Swatch.Tin);
            body.Cylinder(a + Vector3.down * 0.04f, r * 1.4f, r * 1.4f, 0.08f, 8, Swatch.Copper, Swatch.Copper);
            body.Cylinder(b + Vector3.down * 0.04f, r * 1.3f, r * 1.3f, 0.08f, 8, Swatch.Copper, Swatch.Copper);
            body.Cylinder(c + Vector3.up * 0.05f, r * 1.7f, 0.01f, 0.1f, 8, Swatch.Iron, Swatch.Iron, false);
            if (smokes) at.S.Smoke.Add(c + Vector3.up * 0.15f);
            at.Top = Mathf.Max(at.Top, c.y - 0.3f);
        }

        // Plates stood on end round the back and sides, no two alike.
        static void ScrapFence(LookSite at)
        {
            float x = at.Hx - 0.04f, z = at.Hz - 0.04f, front = at.Big ? -at.Hz * 0.35f : at.Hz * 0.2f;
            void Row(Vector3 a, Vector3 b, float yaw)
            {
                int n = Mathf.RoundToInt((b - a).magnitude / 0.32f);
                for (int i = 0; i < n; i++)
                {
                    float q = Noise.Hash(i, n, 29);
                    body.Push(Matrix4x4.TRS(Vector3.Lerp(a, b, (i + 0.5f) / n), Quaternion.Euler(0f, yaw, (q - 0.5f) * 14f), Vector3.one));
                    body.Block(Vector3.zero, new Vector3(0.33f, 0.34f + 0.3f * q, 0.04f), Scrap(i, n, 31), Swatch.Iron);
                    body.Pop();
                }
            }
            Row(new Vector3(-x, 0, z), new Vector3(x, 0, z), 0f);
            for (int s = -1; s <= 1; s += 2) Row(new Vector3(s * x, 0, front), new Vector3(s * x, 0, z), 90f);
        }

        // ---------------------------------------------------------------- Riders and Bears

        static Swatch PaleHide(int c) { return (c * 5 % 4) switch { 0 => Swatch.Shirt, 1 => Swatch.Canvas, 2 => Swatch.Duster, _ => Swatch.Shirt }; }

        // One or two tall hide tents, a painted band round them, their poles crossing over the smoke hole.
        static void HideRoof(in LookRoof r)
        {
            float x = r.X + r.Over, z = r.Z + r.Over, high = r.Rise * 1.7f + 0.4f;
            int tops = r.X > r.Z * 1.45f ? 2 : 1;
            for (int i = 0; i < tops; i++) HideTent(new Vector3(tops == 1 ? 0f : (i * 2 - 1) * x * 0.5f, 0f, 0f), x / tops, z, high, r.Small ? 8 : 12);
            if (!r.ToStreet) return;
            // A low hood over the street end, so the gable's windows have a wall to sit in.
            float hood = r.Rise * 0.8f, w = z * 0.92f, back = r.X * 0.2f;
            float gable = r.X;
            var tip = new Vector3(gable + 0.12f, hood, 0f);
            for (int s = -1; s <= 1; s += 2)
                body.Quad(new Vector3(gable + 0.12f, -0.03f, s * w), tip, new Vector3(back, hood, 0f), new Vector3(back, -0.03f, s * w), Swatch.Leather, 0f, 1f, true);
            body.Tri(new Vector3(gable, 0f, -w), new Vector3(gable, hood, 0f), new Vector3(gable, 0f, w), r.Gable);
            if (!r.Small) Antlers(tip + Vector3.up * 0.02f, 0.62f, 90f);
        }

        static void HideTent(Vector3 at, float hx, float hz, float high, int hides)
        {
            Tent(at, hx, hz, high, 1.12f, hides, PaleHide);
            float Y(float v) { return high * Mathf.Pow(1f - v, 1.12f); }
            body.Drape((u, v) => at + TentEdge(u, hx, hz) * Mathf.Lerp(0.5f, 0.62f, v) * 1.02f + Vector3.up * Y(Mathf.Lerp(0.5f, 0.62f, v)), hides, 1, c => c % 2 == 0 ? Swatch.Brick : Swatch.HorseDark, Vector3.up);
            float out_ = Mathf.Min(hx, hz);
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 0.4f + 0.3f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * out_;
                body.Beam(at + d * 0.16f + Vector3.up * (high * 0.82f), at - d * 0.24f + Vector3.up * (high + 0.34f), 0.04f, Swatch.Timber);
            }
        }

        // A pair of branching antlers, spread across the way yaw faces.
        static void Antlers(Vector3 at, float size, float yaw, Swatch horn = BoneSwatch)
        {
            body.Push(Matrix4x4.TRS(at, Quaternion.Euler(0f, yaw, 0f), Vector3.one * size));
            body.Blob(new Vector3(0f, 0f, -0.03f), new Vector3(0.14f, 0.2f, 0.13f), 8, 5, BoneSwatch);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 Main(float v) { return new Vector3(s * (0.08f + 0.62f * Mathf.Sin(v * 1.5f)), 0.1f + 0.72f * v * v, 0f); }
                Tube(Main, 0.06f, 0.012f, horn);
                for (int i = 1; i <= 3; i++) { var root = Main(i * 0.27f); Tube(v => root + new Vector3(s * -0.06f * v, 0.36f * v, -0.06f * v), 0.035f, 0.005f, horn); }
            }
            body.Pop();
        }

        static void HideDress(LookSite at)
        {
            if (at.Kind == LookKind.Tower || at.Kind == LookKind.Field) return;
            DryingRack(at);
            if (!at.Big) return;
            var pole = new Vector3(at.Hx - 0.14f, 0f, -at.Hz + 0.04f);
            BannerPole(at, pole, 1.3f, Swatch.Timber);
            Antlers(pole + Vector3.up * 1.34f, 0.5f, 0f);
            // Hunters' tents at the back, a second when the town is grand.
            for (int i = 0; i < (at.Grand ? 2 : 1); i++)
            {
                var c = at.Back(0.34f, i == 0 ? 1f : -1f);
                HideTent(new Vector3(c.x, 0.02f, c.z), 0.4f, 0.4f, 1.25f + 0.25f * at.Level, 8);
            }
        }

        // Hides laced in a frame by a free side of the plot.
        static void DryingRack(LookSite at)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * (at.Hx - 0.06f);
                if (!at.Free(x, -0.35f) || !at.Free(x, 0.25f)) continue;
                for (int i = 0; i < 2; i++) body.Beam(new Vector3(x, 0f, -0.45f + i * 0.8f), new Vector3(x, 0.78f, -0.45f + i * 0.8f), 0.045f, Swatch.Timber);
                body.Beam(new Vector3(x, 0.74f, -0.52f), new Vector3(x, 0.74f, 0.42f), 0.04f, Swatch.Timber);
                for (int i = 0; i < 2; i++)
                    body.Quad(new Vector3(x, 0.16f, -0.36f + i * 0.4f), new Vector3(x, 0.72f, -0.4f + i * 0.4f), new Vector3(x, 0.72f, -0.06f + i * 0.4f), new Vector3(x, 0.16f, -0.1f + i * 0.4f), i == 0 ? Swatch.Horse : Swatch.Duster, 0f, 1f, true);
                return;
            }
        }
    }
}
