using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>What the looks of the Glacians, the Ancient Elves and the Hags share: a roof drawn through one curve, the
    /// same roof set on a building that has a flat one, an arch and a crystal.</summary>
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

        /// <summary>Sets the look's own roof on a hall or a soldier building that has a flat one, so none goes without.</summary>
        static void RoofTheFlat(LookSite at, RoofMaker roof, Swatch gable)
        {
            if (at.Roofed || !at.Big) return;
            float z = at.Hz * 0.3f, top = body.HeightAt(0f, z);
            if (top < 0.9f) return;
            bool Level(float x, float dz) { return Mathf.Abs(body.HeightAt(x, z + dz) - top) < 0.2f; }
            float hx = 0f, hz = 0f;
            while (hx < at.Hx - 0.15f && Level(hx + 0.08f, 0f) && Level(-hx - 0.08f, 0f)) hx += 0.08f;
            while (hz < at.Hz - z - 0.12f && Level(0f, hz + 0.08f) && Level(0f, -hz - 0.08f)) hz += 0.08f;
            if (hx < 0.3f || hz < 0.24f) return;
            at.Roofed = true; at.AlongX = true;
            at.Eave = new Vector3(0f, top - 0.04f, z); at.RoofX = hx; at.RoofZ = hz; at.Ridge = top + 0.5f;
            body.Push(at.Eave);
            roof(new LookRoof { X = hx, Z = hz, Rise = 0.5f, Over = 0.04f, Gable = gable });
            body.Pop();
            at.Top = Mathf.Max(at.Top, at.Ridge + 0.1f);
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
