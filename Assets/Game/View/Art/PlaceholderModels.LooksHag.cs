using UnityEngine;

namespace AgeOfVillages.View
{
    // The Hags' looks of the build board (the table is in PlaceholderModels.BoardLooks.cs). 
    //   kettlesmoke    the Curses and Cures: every roof an open kettle of green brew, bent stacks, cauldrons at the street
    //   crookedthatch  the Steal Soldiers: tall straw roofs that lean and sag, a leaning turret in a straw hat
    //   nightstalls    the Gold for the Dead: slack cloth in black and amber between lamp poles, a stall at the street, strings of green lamps
    public static partial class PlaceholderModels
    {
        static void KettleRoof(in LookRoof r)
        {
            // The whole roof is one open kettle on a plank deck, brew to the brim, its handle standing over it.
            float x = r.X + r.Over, z = r.Z + r.Over, h = Mathf.Max(0.3f, r.Rise * 0.85f);
            body.Block(new Vector3(0f, -0.04f, 0f), new Vector3(2f * x, 0.1f, 2f * z), Swatch.TimberDark);
            body.Push(Matrix4x4.Scale(new Vector3(x, 1f, z)));
            body.Cylinder(Vector3.up * 0.05f, 0.66f, 0.98f, h, 12, Swatch.FeltBlack, Swatch.FeltBlack);
            body.Cylinder(Vector3.up * (h - 0.02f), 1.06f, 1.06f, 0.1f, 12, Swatch.Iron, Swatch.Iron);
            body.Cylinder(Vector3.up * (h + 0.08f), 0.86f, 0.82f, 0.02f, 12, Swatch.Leaf, Swatch.Leaf);
            body.Pop();
            Bubbles(Vector3.up * (h + 0.1f), x * 0.72f, z * 0.72f, 11);
            Tube(t => new Vector3(-Mathf.Cos(t * Mathf.PI) * x, h + Mathf.Sin(t * Mathf.PI) * 0.45f, 0f), 0.035f, 0.035f, Swatch.Iron);
        }

        // The brew boils: rings of froth and bubbles of every size over the dark green (a plain bright disc looked like a missing texture).
        static void Bubbles(Vector3 at, float x, float z, int count)
        {
            if (!body.Fine) count = count * 2 / 5; // far off, or on Low
            for (int i = 0; i < count; i++)
            {
                float a = i * 2.4f, r = Mathf.Sqrt((i + 0.5f) / count), big = Mathf.Min(x, z) * (0.07f + 0.09f * Th(i, 17));
                body.Blob(at + new Vector3(Mathf.Cos(a) * r * x, 0f, Mathf.Sin(a) * r * z), new Vector3(big, big * 0.6f, big), 6, 3, i % 4 == 0 ? Swatch.HagGlow : i % 2 == 0 ? Swatch.PineLight : Swatch.Juniper);
            }
        }

        // A cauldron on its three legs, full to the brim.
        static void Cauldron(Vector3 foot, float r)
        {
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3f + 0.5f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                body.Beam(foot + d, foot + d * 0.6f + Vector3.up * r * 0.6f, r * 0.18f, Swatch.FeltBlack);
            }
            body.Blob(foot + Vector3.up * r * 0.95f, new Vector3(r, r * 0.8f, r), 9, 5, Swatch.FeltBlack);
            body.Cylinder(foot + Vector3.up * r * 1.55f, r * 0.86f, r * 0.98f, r * 0.24f, 9, Swatch.Iron, Swatch.Leaf);
            Bubbles(foot + Vector3.up * r * 1.79f, r * 0.7f, r * 0.7f, 6);
        }

        // A stovepipe with a kink in it and a little hat; returns the height of its tip.
        static float BentStack(Vector3 foot, float tall, float r)
        {
            var a = foot + new Vector3(0.05f, tall * 0.55f, 0f); var b = foot + new Vector3(-0.12f, tall * 0.8f, -0.03f); var c = b + Vector3.up * tall * 0.2f;
            body.Beam(foot, a, r * 1.6f, Swatch.Iron);
            body.Beam(a, b, r * 1.5f, Swatch.Iron);
            body.Beam(b, c, r * 1.4f, Swatch.Iron);
            body.Cylinder(c + Vector3.up * 0.05f, r * 1.7f, 0f, r * 1.2f, 7, Swatch.FeltBlack, Swatch.FeltBlack, false);
            return c.y + r;
        }

        static void KettleDress(LookSite at)
        {
            SideBanner(at);
            if (at.Kind == LookKind.Field || at.Kind == LookKind.Tower) return;
            if (at.Kind != LookKind.Hall) at.Top = Mathf.Max(at.Top, BentStack(at.Back(0.12f), at.Top * 0.85f, 0.07f));
            if (!at.Big) return;
            Cauldron(new Vector3(at.Hx - 0.3f, 0f, -at.Hz + 0.24f), 0.26f);
            if (at.Level > 1 && at.Kind == LookKind.Soldier) Cauldron(at.Back(0.26f), 0.3f);
            if (at.Kind != LookKind.Hall) return;
            // A greater one boils over the hall's own bell.
            var top = RoofTop(at);
            Cauldron(top + Vector3.down * 0.5f, 0.5f);
            at.Top = Mathf.Max(at.Top, top.y + 0.5f);
            // On the brick hall the clock tower hides it: one more boils on each wing.
            for (int side = -1; side <= 1 && at.Level == 3; side += 2) Cauldron(new Vector3(side * 0.95f, body.HeightAt(side * 0.95f, 0.1f) - 0.1f, 0.1f), 0.52f);
        }

        static void ThatchRoof(in LookRoof r)
        {
            // Straw a hand thick: one skin over another, a shaggy hem between them.
            float lean = r.Seed % 2 == 0 ? 0.32f : -0.32f;
            RoofLine line = t => new Vector2(t * 1.03f, 1.55f * (1f - t) - 0.22f * Mathf.Sin(t * Mathf.PI) - 0.1f * t);
            CurvedRoof(r, line, c => Swatch.Hay, Swatch.Duster, 5, lean);
            CurvedRoof(new LookRoof { X = r.X * 0.96f, Z = r.Z * 0.6f, Rise = r.Rise * 1.06f, Over = r.Over, Gable = Swatch.Duster }, line, c => c % 2 == 0 ? Swatch.Hay : Swatch.Duster, Swatch.Bark, 5, lean);
        }

        static void ThatchDress(LookSite at)
        {
            SideBanner(at);
            if (at.Kind == LookKind.Field || at.Kind == LookKind.Tower) return;
            // A leaning turret at the back in a tall straw hat; a small one on the houses.
            float k = at.Kind == LookKind.Hall ? 1.35f : at.Big ? 1f : 0.62f, tall = at.Big ? Mathf.Max(1.2f, at.Top * 0.62f) : 1.1f;
            var foot = at.Back(0.1f + 0.24f * k);
            var tilt = new Vector3(foot.x > 0f ? -0.12f : 0.12f, 1f, -0.06f);
            body.Push(Matrix4x4.TRS(foot, Quaternion.FromToRotation(Vector3.up, tilt.normalized), Vector3.one));
            body.Cylinder(Vector3.zero, 0.2f * k, 0.25f * k, tall, 7, Swatch.TimberDark, Swatch.TimberDark);
            body.Block(new Vector3(0f, tall * 0.68f, -0.23f * k), new Vector3(0.14f, 0.2f, 0.05f) * k, Swatch.HagGlow);
            body.Cylinder(Vector3.up * (tall - 0.05f), 0.36f * k, 0.13f * k, 0.5f * k, 9, Swatch.Hay, Swatch.Hay, false);
            body.Cylinder(Vector3.up * (tall + 0.42f * k), 0.15f * k, 0f, 0.55f * k, 8, Swatch.Duster, Swatch.Duster, false);
            body.Pop();
            at.Top = Mathf.Max(at.Top, tall + 0.85f * k);
            if (!at.Big) return;
            // The court's lantern, held out over the street on a crook.
            var post = new Vector3(at.Hx - 0.12f, 0f, -at.Hz + 0.1f);
            body.Beam(post, post + new Vector3(0.04f, 1.2f, 0f), 0.08f, Swatch.Bark);
            HagLantern(post + new Vector3(0.04f, 1.2f, 0f), new Vector3(-0.32f, 0.08f, 0f), 1.2f);
        }

        static Swatch StallStripe(int c) { return c % 2 == 0 ? Swatch.BogWater : Swatch.Hay; }

        static void StallRoof(in LookRoof r)
        {
            // Black and amber cloth hung slack between tall poles, a lamp on each.
            CurvedRoof(r, t => new Vector2(t * 1.04f, 1.1f * (1f - t) - 0.42f * Mathf.Sin(t * Mathf.PI)), StallStripe, Swatch.Bark, 6);
            for (int i = 0; i < 4; i++)
            {
                var foot = new Vector3((i % 2 == 0 ? 1f : -1f) * (r.X + r.Over), -0.1f, (i < 2 ? 1f : -1f) * (r.Z + r.Over));
                body.Beam(foot, foot + Vector3.up * 0.62f, 0.05f, Swatch.Bark);
                body.Blob(foot + Vector3.up * 0.7f, new Vector3(0.08f, 0.1f, 0.08f), 7, 4, Swatch.HagGlow);
            }
        }

        static void StallDress(LookSite at)
        {
            SideBanner(at);
            if (at.Kind == LookKind.Field || at.Kind == LookKind.Tower) return;
            // A stall by the street: a striped awning on two poles, a counter with jars that glow.
            float w = at.Big ? 0.72f : 0.5f, x = at.Hx - w * 0.5f, z = -at.Hz + 0.1f, y = at.Big ? 0.98f : 0.78f;
            for (int side = -1; side <= 1; side += 2) body.Beam(new Vector3(x + side * w * 0.46f, 0f, z), new Vector3(x + side * w * 0.46f, y, z), 0.05f, Swatch.Bark);
            body.Drape((u, v) => new Vector3(x + (u - 0.5f) * w, y + 0.24f * (1f - v) - 0.05f * Mathf.Sin(v * Mathf.PI), z + 0.42f - 0.52f * v), 5, body.Fine ? 4 : 2, StallStripe, Vector3.up, true);
            body.Block(new Vector3(x, 0.28f, z + 0.12f), new Vector3(w * 0.9f, 0.08f, 0.24f), Swatch.Bark);
            for (int i = 0; i < 3 && body.Fine; i++) body.Cylinder(new Vector3(x + (i - 1) * w * 0.27f, 0.36f, z + 0.1f), 0.05f, 0.04f, 0.12f, 6, i == 1 ? Swatch.Electric : Swatch.HagGlow, Swatch.Bark);
            // A string of lamps from the ridge down to a pole at the other corner.
            var from = RoofTop(at); var to = new Vector3(-at.Hx + 0.08f, y + 0.2f, z);
            body.Beam(new Vector3(to.x, 0f, to.z), to, 0.05f, Swatch.Bark);
            int n = at.Big ? 5 : 3;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n, b = (i + 1f) / n;
                Vector3 On(float t) { return Vector3.Lerp(from, to, t) + Vector3.down * 0.3f * Mathf.Sin(t * Mathf.PI); }
                body.Beam(On(a), On(b), 0.018f, Swatch.FeltBlack);
                body.Blob(On(b) + Vector3.down * 0.08f, new Vector3(0.06f, 0.08f, 0.06f), 6, 4, i % 2 == 0 ? Swatch.HagGlow : Swatch.Hay);
            }
            if (at.Kind != LookKind.Hall) return;
            // The great tent's peak on the hall.
            var foot = from + Vector3.down * 0.5f;
            body.Cylinder(foot, 0.62f, 0.05f, 1.0f, 8, Swatch.BogWater, Swatch.BogWater, false);
            body.Cylinder(foot + Vector3.down * 0.04f, 0.66f, 0.62f, 0.12f, 8, at.Team, at.Team, false);
            body.Blob(foot + Vector3.up * 1.05f, Vector3.one * 0.1f, 7, 4, Swatch.HagGlow);
            at.Top = Mathf.Max(at.Top, foot.y + 1.1f);
        }
    }
}
