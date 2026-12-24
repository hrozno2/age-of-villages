using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>What the looks of the Glacians, the Ancient Elves and the Hags share: a roof drawn through one curve, a
    /// banner, an arch and a cluster of crystals.</summary>
    public static partial class PlaceholderModels
    {
        /// <summary>A roof's outline: from the ridge (t 0) to the eave's edge (t 1), how far out (0 to 1) and how high
        /// (1 the ridge of the plain roof, 0 the wall tops).</summary>
        delegate Vector2 RoofLine(float t);

        /// <summary>Roofs a gable along a curve, boards its ends in and edges them with trim. lean lifts one end of the
        /// ridge and drops the other; skin gives each strip along the ridge its swatch.</summary>
        static void CurvedRoof(LookRoof r, RoofLine line, System.Func<int, Swatch> skin, Swatch trim, int strips = 4, float lean = 0f)
        {
            int rows = body.Fine ? 6 : 3;
            float X = r.X + r.Over, Z = r.Z + r.Over;
            Vector3 On(float x, float t, int side) { var p = line(t); return new Vector3(x, p.y * r.Rise + lean * r.Rise * (1f - t) * x / X, side * p.x * Z); }
            for (int side = -1; side <= 1; side += 2)
            {
                int s = side;
                body.Drape((u, v) => On(Mathf.Lerp(-X, X, u), v, s), strips, rows, skin, new Vector3(0f, 1f, s), true);
                for (int end = -1; end <= 1; end += 2)
                    for (int i = 0; i < rows; i++)
                    {
                        float t0 = i / (float)rows, t1 = (i + 1f) / rows;
                        body.Beam(On(end * X, t0, s), On(end * X, t1, s), 0.07f, trim);
                        Vector3 a = On(end * r.X, t0, s), b = On(end * r.X, t1, s);
                        a.z = Mathf.Clamp(a.z, -r.Z, r.Z); b.z = Mathf.Clamp(b.z, -r.Z, r.Z); a.y = Mathf.Max(a.y, 0f); b.y = Mathf.Max(b.y, 0f);
                        body.Quad(new Vector3(a.x, 0f, a.z), a, b, new Vector3(b.x, 0f, b.z), r.Gable, 0f, 1f, true);
                    }
            }
        }

        /// <summary>The side's colour before every hall and soldier building, whatever its look.</summary>
        static void SideBanner(LookSite at)
        {
            if (at.Big) BannerPole(at, new Vector3(0.1f - at.Hx, 0f, 0.04f - at.Hz), 1.35f, Swatch.TimberDark);
        }

        // The middle of the biggest roof's ridge, or of the building's top.
        static Vector3 RoofTop(LookSite at)
        {
            float x = at.Roofed ? at.Eave.x : 0f, z = at.Roofed ? at.Eave.z : 0f;
            return new Vector3(x, Mathf.Max(body.HeightAt(x, z), 0.05f), z);
        }

        // Where the street meets the door.
        static Vector3 DoorStep(LookSite at)
        {
            return new Vector3(Mathf.Abs(at.S.Door) < at.Hx - 0.5f ? at.S.Door : 0f, 0f, -at.Hz + 0.06f);
        }

        /// <summary>A round-headed arch across the street front, half wide and high to its top.</summary>
        static void StreetArch(Vector3 foot, float half, float high, float thick, Swatch s)
        {
            const int n = 7;
            Vector3 On(int i) { float a = Mathf.PI * i / n; return foot + new Vector3(-Mathf.Cos(a) * half, high - half + Mathf.Sin(a) * half, 0f); }
            for (int side = -1; side <= 1; side += 2)
                body.Block(foot + Vector3.right * side * half, new Vector3(thick * 1.25f, high - half, thick * 1.25f), s);
            for (int i = 0; i < n; i++) body.Beam(On(i), On(i + 1), thick, s);
        }

        // A handful of crystals leaning out of one foot.
        static void Cluster(Vector3 foot, float tall)
        {
            Crystal(foot, tall, Vector3.up, 0f);
            Crystal(foot, tall * 0.62f, new Vector3(0.8f, 0f, -0.6f), 32f);
            Crystal(foot, tall * 0.5f, new Vector3(-0.9f, 0f, -0.3f), 38f);
        }
    }
}
