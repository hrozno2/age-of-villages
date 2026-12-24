using UnityEngine;

namespace AgeOfVillages.View
{
    // The Hags' looks of the build board (the table is in PlaceholderModels.BoardLooks.cs). 
    //   kettlesmoke    the Black Kettle: roofs bellied like kettles turned over, bent stacks, cauldrons of green brew
    //   crookedthatch  the Crooked Court: tall straw roofs that lean and sag, a leaning turret in a straw hat
    //   nightstalls    the Night Market: tents striped purple and straw, a stall at the street, strings of green lamps
    public static partial class PlaceholderModels
    {
        static void KettleRoof(in LookRoof r)
        {
            CurvedRoof(r, t => new Vector2(Mathf.Sin(t * 1.95f), 1.05f * Mathf.Cos(t * 1.95f) + 0.14f), c => c % 2 == 0 ? Swatch.Iron : Swatch.FeltBlack, Swatch.RockDark);
            body.Beam(new Vector3(-r.X - r.Over, r.Rise * 1.2f, 0f), new Vector3(r.X + r.Over, r.Rise * 1.2f, 0f), 0.09f, Swatch.Juniper);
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
            body.Cylinder(foot + Vector3.up * r * 1.55f, r * 0.86f, r * 0.98f, r * 0.24f, 9, Swatch.Iron, Swatch.HagGlow);
            body.Blob(foot + new Vector3(r * 0.25f, r * 1.8f, -r * 0.2f), Vector3.one * r * 0.26f, 6, 3, Swatch.HagGlow);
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
            RoofTheFlat(at, KettleRoof, Swatch.TimberDark);
            if (at.Kind == LookKind.Field || at.Kind == LookKind.Tower) return;
            var top = RidgeOf(at) + Vector3.down * 0.1f;
            if (at.Kind != LookKind.Hall) at.Top = Mathf.Max(at.Top, BentStack(top + Vector3.right * 0.18f, at.Big ? 0.85f : 0.6f, 0.07f));
            if (!at.Big) return;
            Cauldron(new Vector3(at.Hx - 0.3f, 0f, -at.Hz + 0.24f), 0.26f);
            if (at.Level > 1 && at.Kind == LookKind.Soldier) Cauldron(at.Back(0.26f), 0.3f);
            if (at.Kind != LookKind.Hall) return;
            // The great kettle boils over the hall's own bell.
            Cauldron(top + Vector3.down * 0.4f, 0.5f);
            at.Top = Mathf.Max(at.Top, top.y + 0.5f);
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
            RoofTheFlat(at, ThatchRoof, Swatch.TimberDark);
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

        static Swatch StallStripe(int c) { return c % 2 == 0 ? Swatch.HagShawl : Swatch.Duster; }

        static void StallRoof(in LookRoof r)
        {
            CurvedRoof(r, t => new Vector2(t * 1.04f, 1.28f * (1f - t) - 0.3f * Mathf.Sin(t * Mathf.PI) - 0.05f), StallStripe, Swatch.Bark, 6);
        }

        static void StallDress(LookSite at)
        {
            RoofTheFlat(at, StallRoof, Swatch.TimberDark);
            if (at.Kind == LookKind.Field || at.Kind == LookKind.Tower) return;
            // A stall by the street: a striped awning on two poles, a counter with jars that glow.
            float w = at.Big ? 0.72f : 0.5f, x = at.Hx - w * 0.5f, z = -at.Hz + 0.1f, y = at.Big ? 0.98f : 0.78f;
            for (int side = -1; side <= 1; side += 2) body.Beam(new Vector3(x + side * w * 0.46f, 0f, z), new Vector3(x + side * w * 0.46f, y, z), 0.05f, Swatch.Bark);
            body.Drape((u, v) => new Vector3(x + (u - 0.5f) * w, y + 0.24f * (1f - v) - 0.05f * Mathf.Sin(v * Mathf.PI), z + 0.42f - 0.52f * v), 5, body.Fine ? 4 : 2, StallStripe, Vector3.up, true);
            body.Block(new Vector3(x, 0.28f, z + 0.12f), new Vector3(w * 0.9f, 0.08f, 0.24f), Swatch.Bark);
            for (int i = 0; i < 3; i++) body.Cylinder(new Vector3(x + (i - 1) * w * 0.27f, 0.36f, z + 0.1f), 0.05f, 0.04f, 0.12f, 6, i == 1 ? Swatch.Electric : Swatch.HagGlow, Swatch.Bark);
            // A string of lamps from the ridge down to a pole at the other corner.
            var from = RidgeOf(at); var to = new Vector3(-at.Hx + 0.08f, y + 0.2f, z);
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
            body.Cylinder(foot, 0.62f, 0.05f, 1.0f, 8, Swatch.HagShawl, Swatch.HagShawl, false);
            body.Cylinder(foot + Vector3.down * 0.04f, 0.66f, 0.62f, 0.12f, 8, at.Team, at.Team, false);
            body.Blob(foot + Vector3.up * 1.05f, Vector3.one * 0.1f, 7, 4, Swatch.HagGlow);
            at.Top = Mathf.Max(at.Top, foot.y + 1.1f);
        }
    }
}
