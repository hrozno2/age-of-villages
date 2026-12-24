using UnityEngine;

namespace AgeOfVillages.View
{
    // The Humans' looks: Big Guns (brick and iron vaults under tall stacks), Fast Riders (red barns, silos, white fences)
    // and Healing and Magic (striped tents, bunting and lanterns).
    public static partial class PlaceholderModels
    {
        // ---------------------------------------------------------------- Big Guns

        // A low vault of dark iron sheets with pale riveted ribs, and a glazed vent along the ridge.
        static void IronRoof(in LookRoof r)
        {
            float x = r.X + r.Over, z = r.Z + r.Over, high = r.Rise * 1.3f;
            float Y(float t) { return high * (Mathf.Sqrt(1f - 0.96f * t * t) - 0.2f); }
            int sheets = Mathf.Max(2, Mathf.RoundToInt(x / 0.24f));
            body.Drape((u, v) => new Vector3(Mathf.Lerp(-x, x, u), Y(v * 2f - 1f), Mathf.Lerp(-z, z, v)), sheets, 10, c => Swatch.BlackIron, Vector3.up);
            for (int i = 0; i <= sheets; i += 2)
            {
                float at = Mathf.Clamp(Mathf.Lerp(-x, x, i / (float)sheets), -x + 0.03f, x - 0.03f), w = i == 0 || i == sheets ? 0.045f : 0.028f;
                body.Drape((u, v) => new Vector3(at + Mathf.Lerp(-w, w, u), Y(v * 2f - 1f) + 0.03f, Mathf.Lerp(-z, z, v) * 1.02f), 1, 10, c => Swatch.Tin, Vector3.up);
            }
            for (int s = -1; s <= 1; s += 2) body.Beam(new Vector3(-x, 0f, s * z), new Vector3(x, 0f, s * z), 0.07f, Swatch.BlackIron);
            Ends(r, Y);
            if (r.Small) return;
            float top = Y(0f) - 0.03f, l = x * 0.56f;
            body.Block(new Vector3(0, top, 0), new Vector3(l * 2f, 0.17f, 0.26f), Swatch.Window, Swatch.BlackIron);
            body.Block(new Vector3(0, top + 0.16f, 0), new Vector3(l * 2f + 0.12f, 0.05f, 0.4f), Swatch.BlackIron, Swatch.Tin);
        }

        static void IronDress(LookSite at)
        {
            if (at.Kind == LookKind.Tower || at.Kind == LookKind.Field) return;
            if (at.Kind == LookKind.House) { Smokestack(at, at.Back(0.2f), 0.09f, at.Roofline + 0.2f, false); return; }
            float tall = at.Roofline + (at.Big ? 0.35f + 0.12f * at.Level : 0.15f);
            Smokestack(at, at.Back(0.24f), at.Big ? 0.17f : 0.12f, tall, at.Big);
            if (!at.Big) return;
            BannerPole(at, new Vector3(at.Hx - 0.08f, 0f, -at.Hz + 0.04f), 1.3f, Swatch.BlackIron);
            if (at.Grand) Smokestack(at, at.Back(0.24f, -1f), 0.14f, tall - 0.35f, at.Kind == LookKind.Hall);
            // A boiler on its side by a free wall, piped into the roof.
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * (at.Hx - 0.16f);
                if (!at.Free(x, -0.1f) || !at.Free(x, 0.3f)) continue;
                body.Push(Matrix4x4.TRS(new Vector3(x, 0.24f, -0.25f), Quaternion.Euler(90f, 0f, 0f), Vector3.one));
                body.Cylinder(Vector3.zero, 0.18f, 0.18f, 0.7f, 10, Swatch.BlackIron, Swatch.Brass);
                for (int i = 0; i < 3; i++) body.Cylinder(Vector3.up * (0.06f + i * 0.26f), 0.195f, 0.195f, 0.05f, 10, Swatch.Brass, Swatch.Brass);
                body.Pop();
                body.Beam(new Vector3(x, 0.35f, 0.3f), new Vector3(x, 0.95f, 0.3f), 0.07f, Swatch.Brass);
                body.Beam(new Vector3(x, 0.92f, 0.3f), new Vector3(x - s * 0.4f, 0.92f, 0.3f), 0.07f, Swatch.Brass);
                break;
            }
        }

        /// <summary>A tall flue on a brick foot, banded, with a flared mouth. Only a working chimney smokes.</summary>
        static void Smokestack(LookSite at, Vector3 foot, float r, float tall, bool smokes)
        {
            foot.y = 0f;
            body.Taper(foot, new Vector2(r * 3f, r * 3f), new Vector2(r * 2.3f, r * 2.3f), tall * 0.42f, Swatch.Brick, Swatch.Stone);
            body.Cylinder(foot + Vector3.up * (tall * 0.4f), r, r * 0.82f, tall * 0.56f, 10, Swatch.BlackIron, Swatch.FeltBlack);
            for (int i = 0; i < 2; i++) body.Cylinder(foot + Vector3.up * (tall * (0.55f + i * 0.2f)), r * 1.06f, r * 1.04f, 0.05f, 10, Swatch.Tin, Swatch.Tin);
            body.Cylinder(foot + Vector3.up * (tall * 0.94f), r * 0.9f, r * 1.4f, tall * 0.06f, 10, Swatch.Tin, Swatch.FeltBlack);
            if (smokes) at.S.Smoke.Add(foot + Vector3.up * (tall + 0.05f));
            at.Top = Mathf.Max(at.Top, tall - 0.3f);
        }

        // ---------------------------------------------------------------- Fast Riders

        // A high barn roof broken in four slopes, red with white edges, a hay hood over the street and a white cupola.
        static void BarnRoof(in LookRoof r)
        {
            float high = r.Rise * 1.2f + 0.1f, x = r.X + r.Over;
            body.Push(Vector3.zero, -90f);
            Gambrel(Vector3.zero, r.Z * 2f, r.X * 2f, high, r.Over, Swatch.RanchRed, r.Gable, Swatch.Whitewash);
            body.Pop();
            body.Beam(new Vector3(-x, high + 0.03f, 0), new Vector3(x, high + 0.03f, 0), 0.1f, Swatch.Whitewash);
            for (int s = -1; s <= 1; s += 2)
            {
                body.Beam(new Vector3(-x, high * 0.64f + 0.02f, s * r.Z * 0.66f), new Vector3(x, high * 0.64f + 0.02f, s * r.Z * 0.66f), 0.05f, Swatch.Whitewash);
                body.Beam(new Vector3(-x, -high * 0.14f, s * (r.Z + r.Over)), new Vector3(x, -high * 0.14f, s * (r.Z + r.Over)), 0.06f, Swatch.Whitewash);
            }
            if (r.Small) return;
            if (r.ToStreet)
            {
                var tip = new Vector3(x + 0.24f, high, 0);
                for (int s = -1; s <= 1; s += 2)
                    body.Quad(new Vector3(x, high * 0.72f, s * r.Z * 0.5f), new Vector3(x, high, 0), tip, tip, Swatch.RanchRed, 0f, 1f, true);
                body.Beam(new Vector3(x - 0.2f, high, 0), tip, 0.07f, Swatch.Whitewash);
            }
            body.Block(new Vector3(-x * 0.25f, high - 0.08f, 0), new Vector3(0.3f, 0.32f, 0.3f), Swatch.Whitewash, Swatch.Whitewash);
            body.Cylinder(new Vector3(-x * 0.25f, high + 0.24f, 0), 0.3f, 0f, 0.24f, 4, Swatch.RanchRed, Swatch.RanchRed, false, 45f);
            body.Beam(new Vector3(-x * 0.25f, high + 0.42f, 0), new Vector3(-x * 0.25f, high + 0.68f, 0), 0.022f, Swatch.Brass);
            body.Block(new Vector3(-x * 0.25f, high + 0.58f, 0), new Vector3(0.24f, 0.07f, 0.02f), Swatch.Brass);
        }

        static void BarnDress(LookSite at)
        {
            if (at.Kind == LookKind.Tower || at.Kind == LookKind.Field) return;
            if (body.Fine) YardFence(at, Swatch.Whitewash);
            HayBales(at);
            if (!at.Big) return;
            BannerPole(at, new Vector3(-at.Hx + 0.08f, 0f, -at.Hz + 0.04f), 1.3f, Swatch.Whitewash);
            // Silos at the back: the outline of a ranch.
            float tall = Mathf.Max(at.Roofline * 0.82f, 1.3f) + 0.1f * at.Level;
            Silo(at, at.Back(0.28f), 0.27f, tall);
            if (at.Grand) Silo(at, at.Back(0.28f, -1f), 0.23f, tall - 0.35f);
        }

        static void Silo(LookSite at, Vector3 foot, float r, float tall)
        {
            foot.y = 0f;
            body.Cylinder(foot, r, r, tall, 12, Swatch.Whitewash, Swatch.Whitewash, false);
            for (int i = 0; i < 4; i++) body.Cylinder(foot + Vector3.up * (tall * (0.12f + i * 0.24f)), r * 1.03f, r * 1.03f, 0.04f, 12, Swatch.Iron, Swatch.Iron, false);
            body.Blob(foot + Vector3.up * tall, new Vector3(r * 1.06f, r * 0.7f, r * 1.06f), 12, 6, Swatch.RanchRed);
            body.Cylinder(foot + Vector3.up * (tall + r * 0.75f), 0.04f, 0.02f, 0.12f, 6, Swatch.Brass, Swatch.Brass);
            at.Top = Mathf.Max(at.Top, tall);
        }

        // Bales by a free corner at the front, one upon two.
        static void HayBales(LookSite at)
        {
            for (int s = 1; s >= -1; s -= 2)
            {
                float x = s * (at.Hx - 0.2f), z = -at.Hz + 0.25f;
                if (!at.Free(x, z) || !at.Free(x - s * 0.22f, z)) continue;
                for (int i = 0; i < 3; i++)
                    body.Block(new Vector3(x - (i == 1 ? s * 0.25f : i == 2 ? s * 0.12f : 0f), i == 2 ? 0.18f : 0f, z), new Vector3(0.23f, 0.18f, 0.32f), Swatch.Hay, Swatch.Hay);
                return;
            }
        }

        // A rail fence round the back and down both sides of the plot.
        static void YardFence(LookSite at, Swatch wood)
        {
            float x = at.Hx - 0.03f, z = at.Hz - 0.03f, front = at.Big ? -at.Hz * 0.7f : 0f;
            Fence(new Vector3(-x, 0, z), new Vector3(x, 0, z), wood, 0.34f);
            for (int s = -1; s <= 1; s += 2) Fence(new Vector3(s * x, 0, front), new Vector3(s * x, 0, z), wood, 0.34f);
        }

        // ---------------------------------------------------------------- Healing and Magic

        static Swatch Striped(int c) { return c % 2 == 0 ? Swatch.PlumCanvas : Swatch.Canvas; }

        // Canvas in broad stripes: over a gable to the street a ridge tent on two poles, else one or two big tops.
        static void TentRoof(in LookRoof r)
        {
            float x = r.X + r.Over, z = r.Z + r.Over, high = r.Rise * 1.4f + 0.15f;
            if (!r.ToStreet)
            {
                int tops = r.X > r.Z * 1.45f ? 2 : 1;
                for (int i = 0; i < tops; i++) BigTop(new Vector3(tops == 1 ? 0f : (i * 2 - 1) * x * 0.5f, 0f, 0f), x / tops, z, high, r.Small ? 8 : 16);
                return;
            }
            float Y(float t) { return high * Mathf.Pow(1f - Mathf.Abs(t), 1.35f); }
            int n = Mathf.Max(4, Mathf.RoundToInt(x / 0.17f) * 2 + 1);
            float sag = r.Small ? 0f : 0.14f;
            for (int s = -1; s <= 1; s += 2)
            {
                float side = s;
                body.Drape((u, v) => new Vector3(Mathf.Lerp(-x, x, u), Y(v) * (1f - sag * Mathf.Sin(u * Mathf.PI)) - 0.02f, side * z * v), n, 6, Striped, Vector3.up);
                for (int c = 0; c < n; c++) Scallop(new Vector3(Mathf.Lerp(-x, x, c / (float)n), -0.02f, s * z), new Vector3(Mathf.Lerp(-x, x, (c + 1f) / n), -0.02f, s * z), Striped(c));
            }
            Ends(r, Y);
            for (int e = -1; e <= 1; e += 2)
            {
                if (r.Small && e < 0) continue;
                TentPole(new Vector3(e * (x - 0.03f), high - 0.1f, 0f), 0.45f);
            }
        }

        // A round-cornered tent on one pole, its stripes running down from the top.
        static void BigTop(Vector3 at, float hx, float hz, float high, int stripes)
        {
            Tent(at, hx, hz, high, 1.5f, stripes, Striped);
            for (int c = 0; c < stripes; c++) Scallop(at + TentEdge(c / (float)stripes, hx, hz) + Vector3.down * 0.02f, at + TentEdge((c + 1f) / stripes, hx, hz) + Vector3.down * 0.02f, Striped(c));
            TentPole(at + Vector3.up * (high - 0.1f), 0.45f);
        }

        // One tongue of a tent's hanging edge, from a to b.
        static void Scallop(Vector3 a, Vector3 b, Swatch cloth)
        {
            var d = Vector3.down * 0.15f;
            body.Quad(Vector3.Lerp(a, b, 0.2f) + d, a, b, Vector3.Lerp(a, b, 0.8f) + d, cloth, 0f, 1f, true);
        }

        // The pole's end with a gilt ball and a pennant in the side's colour.
        static void TentPole(Vector3 at, float tall)
        {
            body.Cylinder(at, 0.03f, 0.022f, tall, 6, Swatch.Timber, Swatch.Brass);
            body.Blob(at + Vector3.up * tall, Vector3.one * 0.055f, 8, 4, Swatch.Brass);
            var h = at + Vector3.up * (tall - 0.05f); var cloth = Swatches.Team(side);
            var tip = h + new Vector3(0.38f, -0.1f, -0.06f);
            body.Quad(h + Vector3.down * 0.2f, h, tip, tip, cloth, 0f, 1f, true);
        }

        static void TentDress(LookSite at)
        {
            if (at.Kind == LookKind.Tower || at.Kind == LookKind.Field) return;
            float x = at.Hx - 0.08f, z = -at.Hz + 0.06f, tall = at.Big ? 1.25f : 0.95f;
            var l = new Vector3(-x, 0f, z); var r = new Vector3(x, 0f, z);
            LanternPole(r, tall);
            if (!at.Big) return;
            LanternPole(l, tall);
            // Bunting across the front.
            int n = body.Fine ? 10 : 5;
            Vector3 Line(int i) { float u = i / (float)n; return Vector3.Lerp(l, r, u) + Vector3.up * (tall - 0.05f - 0.9f * u * (1f - u)); }
            for (int i = 0; i < n; i++)
            {
                body.Beam(Line(i), Line(i + 1), 0.014f, Swatch.Canvas);
                var m = (Line(i) + Line(i + 1)) * 0.5f; var h = new Vector3(0.07f, 0f, 0f);
                body.Quad(m + Vector3.down * 0.16f, m - h, m + h, m + Vector3.down * 0.16f, i % 3 == 0 ? at.Team : i % 3 == 1 ? Swatch.Hay : Swatch.PlumCanvas, 0f, 1f, true);
            }
            // Booths at the back, a second one when the town is grand.
            for (int i = 0; i < (at.Grand ? 2 : 1); i++)
            {
                var c = at.Back(0.34f, i % 2 == 0 ? 1f : -1f);
                float eave = at.Ridge > 0f ? Mathf.Min(at.Eave.y * 0.8f, 1.2f) : 0.9f;
                body.Cylinder(new Vector3(c.x, 0f, c.z), 0.3f, 0.3f, eave, 10, Swatch.Canvas, Swatch.Canvas, false);
                BigTop(new Vector3(c.x, eave, c.z), 0.38f, 0.38f, 0.62f, 10);
            }
        }

        static void LanternPole(Vector3 foot, float tall)
        {
            body.Cylinder(foot, 0.035f, 0.028f, tall, 6, Swatch.PlumCanvas, Swatch.Brass);
            body.Blob(foot + Vector3.up * (tall + 0.03f), Vector3.one * 0.05f, 8, 4, Swatch.Brass);
            float inward = foot.x > 0f ? -0.14f : 0.14f;
            body.Beam(foot + Vector3.up * (tall - 0.1f), foot + new Vector3(inward, tall - 0.1f, 0f), 0.025f, Swatch.Brass);
            var lamp = foot + new Vector3(inward, tall - 0.3f, 0f);
            body.Cylinder(lamp, 0.06f, 0.06f, 0.15f, 8, Swatch.HardHat, Swatch.Brass);
            body.Cylinder(lamp + Vector3.up * 0.15f, 0.08f, 0.01f, 0.06f, 8, Swatch.PlumCanvas, Swatch.PlumCanvas, false);
            life.Lamps.Add(lamp + Vector3.up * 0.08f);
        }
    }
}
