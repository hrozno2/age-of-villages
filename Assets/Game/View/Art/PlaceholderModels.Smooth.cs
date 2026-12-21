using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The rounded figures of Medium and High: the same people, horses and beasts the Low figures show, drawn through
    /// smooth sheets instead of facets. Limbs bend over their joints, cloth falls in folds with a turned hem, boots have
    /// feet, hats a rolled brim and a pinched crown, and every box has its edges taken off. Low keeps the simple shapes.
    /// </summary>
    public static partial class PlaceholderModels
    {
        // Whether the figure being built is a rounded one, and how many of the drawn sides and rings it gets: a hero on
        // High all of them, the soldiers (hundreds at a time) about half.
        static bool fine, heroFine;
        // The side's own colour while a figure is built (team may stand for a natural cloth on a rounded hero).
        static Swatch sideNow = Swatch.TeamRed;
        static float detail = 1f;

        static void SetFine(bool hero = false)
        {
            fine = !FigureStyle.Light;
            heroFine = fine && hero;
            detail = hero ? (FigureStyle.High ? 0.7f : 0.55f) : FigureStyle.High ? 0.56f : 0.48f;
        }

        static Swatch HeroCloth(string id)
        {
            switch (id)
            {
                // Cloth and leather only, so that the worn material lays a weave or a hide on them.
                case MarshalId: return Swatch.Leather;
                case OutlawId: return Swatch.Felt;
                case PreacherId: return Swatch.FeltBlack;
                case TinkererId: return Swatch.Canvas;
                case ProspectorId: return Swatch.Leather;
                case WranglerId: return Swatch.Shirt;
                case SapperId: return Swatch.Duster;
                default: return Swatch.Felt;
            }
        }

        // A hero's cape or poncho hangs closer and lower than the Low figure's: narrower at the hem, longer.
        static Cloth Tame(in Cloth c)
        {
            if (!heroFine || c.Height > 0.36f || c.Hem.x < c.Top.x * 1.45f) return c;
            var t = c;
            t.Hem = c.Top + (c.Hem - c.Top) * 0.6f;
            t.At.y -= c.Height * 0.25f;
            t.Height = c.Height * 1.25f;
            return t;
        }

        // Rounded bodies are narrower across the shoulders and the waist than the Low figures' boxes.
        const float Slim = 0.9f;

        static int Detail(int n) { return Mathf.Max(6, Mathf.CeilToInt(n * detail)); }

        static int Steps(int n) { return Mathf.Max(1, Mathf.RoundToInt(n * Mathf.Min(1f, detail * 1.1f))); }

        static readonly Swatch[] one = new Swatch[1];
        static Swatch[] One(Swatch s) { one[0] = s; return one; }

        static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
        }

        // ---------------------------------------------------------------- tubes

        /// <summary>
        /// A round tube along a path, bent smoothly where the path turns, r thick at each point of it, closed with round ends.
        /// swatches has one entry per length between points, or one for all. folds wrinkles it like a sleeve.
        /// </summary>
        static void Tube(Vector3[] at, float[] r, int sides, Swatch[] swatches, int sub = 3, float folds = 0f, float v0 = 0.2f, float v1 = 0.95f)
        {
            sub = Steps(sub);
            int last = at.Length - 1, body = last * sub + 1, rows = body + 4;
            var path = new Vector3[body]; var wide = new float[body]; var bands = new Swatch[rows - 1];
            for (int i = 0; i < body; i++)
            {
                int k = Mathf.Min(i / sub, last - 1); float t = (i - k * sub) / (float)sub;
                path[i] = last == 1 ? Vector3.Lerp(at[0], at[1], t) : Curve(at[Mathf.Max(0, k - 1)], at[k], at[k + 1], at[Mathf.Min(last, k + 2)], t);
                wide[i] = Mathf.Lerp(r[k], r[k + 1], t * t * (3f - 2f * t));
                if (folds > 0f && i > 0 && i < body - 1) wide[i] *= 1f + folds * ((i & 1) == 0 ? 1f : -0.6f);
            }
            for (int i = 0; i < rows - 1; i++) bands[i] = swatches[swatches.Length == 1 ? 0 : Mathf.Clamp((i - 2) / sub, 0, last - 1)];
            var p = new Vector3[rows * sides];
            var along = (path[1] - path[0]).normalized;
            var u = Vector3.Cross(along, Mathf.Abs(along.z) < 0.9f ? Vector3.forward : Vector3.right).normalized;
            for (int row = 0; row < rows; row++)
            {
                int i = Mathf.Clamp(row - 2, 0, body - 1);
                var d = (path[Mathf.Min(i + 1, body - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                u = (u - d * Vector3.Dot(u, d)).normalized;
                var w = Vector3.Cross(u, d);
                float size = wide[i]; var c = path[i];
                if (row == 0 || row == rows - 1) { c += d * (size * 0.75f * (row == 0 ? -1f : 1f)); size = 0f; }
                else if (row == 1 || row == rows - 2) { c += d * (size * 0.5f * (row == 1 ? -1f : 1f)); size *= 0.72f; }
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    p[row * sides + s] = c + (u * Mathf.Cos(a) + w * Mathf.Sin(a)) * size;
                }
            }
            f.Sheet(p, sides, rows, true, false, bands, v0, v1);
        }

        static void FineRod(Vector3 a, Vector3 b, float t0, float t1, Swatch s)
        {
            float thick = Mathf.Max(t0, t1);
            Tube(new[] { a, b }, new[] { t0 * 0.54f, t1 * 0.54f }, thick < 0.035f ? 6 : Detail(9), One(s), 1);
        }

        /// <summary>The body of a beast (see <see cref="Loft"/>) with the rings between drawn in and its ends rounded.</summary>
        static void FineLoft(Vector3[] at, Vector2[] r, int sides, Swatch[] swatches, bool caps)
        {
            sides = Detail(Mathf.Max(sides * 2, 8));
            int last = at.Length - 1, sub = Steps(at.Length > 4 ? 2 : 3), body = last * sub + 1, lead = caps ? 2 : 0, rows = body + 2 * lead;
            var path = new Vector3[body]; var wide = new Vector2[body]; var bands = new Swatch[rows - 1];
            for (int i = 0; i < body; i++)
            {
                int k = Mathf.Min(i / sub, last - 1); float t = (i - k * sub) / (float)sub;
                int a = Mathf.Max(0, k - 1), d = Mathf.Min(last, k + 2);
                path[i] = Curve(at[a], at[k], at[k + 1], at[d], t);
                var w = Curve(r[a], r[k], r[k + 1], r[d], t);
                wide[i] = new Vector2(Mathf.Max(0.001f, w.x), Mathf.Max(0.001f, w.y));
            }
            for (int i = 0; i < rows - 1; i++) bands[i] = swatches[Mathf.Clamp((i - lead) / sub, 0, last - 1)];
            var p = new Vector3[rows * sides]; var v = new float[rows * sides];
            for (int row = 0; row < rows; row++)
            {
                int i = Mathf.Clamp(row - lead, 0, body - 1);
                var d = (path[Mathf.Min(i + 1, body - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                var across = new Vector3(0f, d.z, -d.y);
                var size = wide[i]; var c = path[i];
                if (caps && (row < 2 || row >= rows - 2))
                {
                    float way = row < 2 ? -1f : 1f, deep = Mathf.Min(size.x, size.y);
                    bool pole = row == 0 || row == rows - 1;
                    c += d * (deep * (pole ? 0.7f : 0.45f) * way);
                    size *= pole ? 0f : 0.74f;
                }
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides, sin = Mathf.Sin(a);
                    p[row * sides + s] = c + new Vector3(Mathf.Cos(a) * size.x, 0f, 0f) + across * (sin * size.y);
                    v[row * sides + s] = 0.5f + 0.4f * sin * across.y;
                }
            }
            f.Sheet(p, sides, rows, true, true, bands, 0f, 1f, v);
        }

        // ---------------------------------------------------------------- cloth

        // How far a fold stands out at this angle: deep at the hem, gone at the seam.
        static float Fold(float a, float t, float size)
        {
            float low = 1f - t;
            return (0.5f + 0.5f * Mathf.Cos(a * 7f + 1.3f * Mathf.Sin(a * 2f))) * low * Mathf.Sqrt(low) * size;
        }

        static Vector3 FinePoint(in Cloth c, float a, float t, float grow)
        {
            float sin = Mathf.Sin(a), cos = Mathf.Cos(a), low = 1f - t;
            float k = c.Blanket ? Mathf.Lerp(1f / Mathf.Pow(Mathf.Pow(Mathf.Abs(sin), 1.25f) + Mathf.Pow(Mathf.Abs(cos), 1.25f), 0.8f), 1f, t) : 1f;
            var r = Vector2.Lerp(c.Hem, c.Top, t);
            r.x *= Slim;
            // Cloth falls in a curve from the shoulder, not down a straight cone.
            float full = c.Height > 0.15f ? Mathf.Sin(t * Mathf.PI) * 0.05f * Mathf.Max(c.Top.x, c.Top.y) * 2f : 0f;
            if (c.Top.x < c.Hem.x * 0.55f) full = Mathf.Sin(t * Mathf.PI) * c.Hem.x * 0.16f;
            grow += full + Fold(a, t, Mathf.Min(c.Hem.x, c.Height) * 0.17f);
            float y = c.Height * t + low * (c.Lift * sin * sin + c.Ragged * (0.5f + 0.5f * Mathf.Cos(a * c.Sides * 0.5f)));
            float back = cos < 0f ? -cos * c.Sweep * low * low : 0f;
            return c.At + new Vector3(sin * (r.x * k + grow), y, cos * (r.y * k + grow) - back);
        }

        static int ClothCols(in Cloth c, out bool round, out float from, out float to)
        {
            round = c.From == 0f && c.To == 0f;
            from = c.From * Mathf.Deg2Rad; to = (round ? 360f : c.To) * Mathf.Deg2Rad;
            return Mathf.Max(6, Detail(Mathf.RoundToInt((c.Blanket ? 28 : Mathf.Min(c.Hem.x, c.Height) > 0.12f ? 24 : 14) * (to - from) / (Mathf.PI * 2f))));
        }

        /// <summary>A piece of cloth with an inside: down the lining, round the hem, up the face.</summary>
        static void FineHang(in Cloth cloth, Swatch s)
        {
            var c = Tame(cloth);
            int cols = ClothCols(c, out bool round, out float from, out float to);
            int face = c.Height > 0.2f ? 5 : 3, rows = face + 2;
            var p = new Vector3[cols * rows]; var v = new float[cols * rows];
            for (int row = 0; row < rows; row++)
            {
                bool lining = row < 2;
                float t = lining ? 1f - row : (row - 2f) / (face - 1f);
                for (int i = 0; i < cols; i++)
                {
                    float a = Mathf.Lerp(from, to, i / (float)(round ? cols : cols - 1));
                    p[row * cols + i] = FinePoint(c, a, t, lining ? -0.007f : 0.004f);
                    v[row * cols + i] = lining ? 0.05f : 0.35f + 0.6f * t;
                }
            }
            f.Sheet(p, cols, rows, round, true, One(s), 0f, 1f, v);
        }

        /// <summary>A trim on the cloth, rolled a little over its edges.</summary>
        static void FineStripe(in Cloth cloth, float t0, float t1, Swatch s, float grow)
        {
            var c = Tame(cloth);
            int cols = ClothCols(c, out bool round, out float from, out float to);
            int mid = Mathf.Clamp(Mathf.RoundToInt((t1 - t0) * 5f), 1, 4), rows = mid + 3;
            var p = new Vector3[cols * rows];
            float edge = Mathf.Min(0.012f / Mathf.Max(0.02f, c.Height), (t1 - t0) * 0.2f);
            for (int row = 0; row < rows; row++)
            {
                float t = row == 0 ? t0 : row == rows - 1 ? t1 : Mathf.Lerp(t0 + edge, t1 - edge, (row - 1f) / mid);
                float g = row == 0 || row == rows - 1 ? -0.002f : grow + 0.005f;
                for (int i = 0; i < cols; i++) p[row * cols + i] = FinePoint(c, Mathf.Lerp(from, to, i / (float)(round ? cols : cols - 1)), t, g);
            }
            f.Sheet(p, cols, rows, round, true, One(s), 0.35f, 0.95f);
        }

        static readonly float[] bodyT = { -0.16f, -0.13f, 0f, 0.28f, 0.56f, 0.8f, 0.93f, 1.03f, 1.11f };
        static readonly float[] bodyR = { 0f, 0.7f, 1f, 0.985f, 1.04f, 1.03f, 0.9f, 0.6f, 0f };
        static readonly float[] beltT = { 0f, 0.14f, 0.5f, 0.86f, 1f };
        static readonly float[] beltR = { -0.01f, 0f, 0.004f, 0f, -0.01f };

        /// <summary>A body from hips to sloping shoulders (cap), or a belt round it.</summary>
        static void FineTrunk(float y, Vector2 bottom, Vector2 top, float h, Swatch s, bool cap)
        {
            int cols = Detail(16), rows = cap ? bodyT.Length : beltT.Length;
            var p = new Vector3[cols * rows];
            for (int row = 0; row < rows; row++)
            {
                float t = cap ? bodyT[row] : beltT[row];
                var r = Vector2.Lerp(bottom, top, t);
                if (cap) r *= bodyR[row]; else r += Vector2.one * beltR[row];
                r.x *= Slim;
                for (int i = 0; i < cols; i++)
                {
                    float a = i * Mathf.PI * 2f / cols;
                    p[row * cols + i] = new Vector3(Mathf.Sin(a) * r.x, y + h * t, Mathf.Cos(a) * r.y);
                }
            }
            f.Sheet(p, cols, rows, true, true, One(s), cap ? 0.15f : 0.4f, 0.95f);
        }

        /// <summary>A roll of cloth round the neck, a corner hanging in front and a longer one behind.</summary>
        static void FineKerchief(float y, float r, float drop, float front, float back, Swatch s)
        {
            if (heroFine) s = sideNow;
            FineHoop(Matrix4x4.TRS(new Vector3(0f, y - 0.028f, 0f), Quaternion.Euler(8f, 0f, 0f), new Vector3(1f, 0.85f, 1f)), r * 0.98f, 0.03f, 14, s);
            Drape(y - 0.02f, r, drop, front, s);
            Drape(y - 0.02f, r * 1.2f, drop * 1.15f, -back * 0.92f, s);
        }

        static void Drape(float y, float r, float drop, float z, Swatch s)
        {
            FineLoft(new[] { new Vector3(0f, y, z * 0.72f), new Vector3(0f, y - drop * 0.42f, z * 1.02f), new Vector3(0f, y - drop * 0.95f, z * 1.06f) },
                new[] { new Vector2(r * 1.05f, 0.016f), new Vector2(r * 0.72f, 0.015f), new Vector2(0.012f, 0.008f) }, 5, new[] { s, s }, true);
        }

        // ---------------------------------------------------------------- hats

        /// <summary>A felt brim of even thickness with a rolled edge, curled up at the sides. trim paints the edge.</summary>
        static void FineBrim(float y, float rx, float rz, Swatch s, float curl, float front, float back, float trim, Swatch trimmed)
        {
            int cols = Detail(24);
            float edge = trim > 0f ? 1f - trim : 0.9f;
            float[] k = { 0f, 0.55f, edge, 1f, 1f, edge, 0.55f, 0f };
            float[] up = { -0.012f, -0.011f, -0.009f, -0.006f, 0.004f, 0.008f, 0.007f, 0.007f };
            const int rows = 8;
            var p = new Vector3[cols * rows]; var bands = new Swatch[rows - 1];
            for (int i = 0; i < rows - 1; i++) bands[i] = trim > 0f && i >= 2 && i <= 4 ? trimmed : s;
            for (int row = 0; row < rows; row++)
                for (int i = 0; i < cols; i++)
                {
                    float a = i * Mathf.PI * 2f / cols, sin = Mathf.Sin(a), cos = Mathf.Cos(a), t = k[row];
                    float lift = (curl * sin * sin * sin * sin + (cos > 0f ? front : back) * cos * cos) * t * t;
                    p[row * cols + i] = new Vector3(sin * Mathf.Lerp(0.05f, rx, t), y + lift + up[row], cos * Mathf.Lerp(0.05f, rz, t));
                }
            f.Sheet(p, cols, rows, true, true, bands, 0.1f, 0.95f);
        }

        /// <summary>A hat's crown: round shoulders, a crease along the top, pinched in front; the band round its foot.</summary>
        static void FineCrown(float y, Vector2 bottom, Vector2 top, float h, float dent, Swatch s, Swatch band, float bandHeight, float slant)
        {
            int cols = Detail(18);
            float[] t = { 0f, 0.4f, 0.78f, 0.93f, 1f, 1f, 1f };
            float[] k = { 1.02f, 1.01f, 1f, 0.95f, 0.8f, 0.45f, 0f };
            const int rows = 7;
            var p = new Vector3[cols * rows];
            for (int row = 0; row < rows; row++)
                for (int i = 0; i < cols; i++)
                {
                    float a = i * Mathf.PI * 2f / cols, sin = Mathf.Sin(a), cos = Mathf.Cos(a);
                    var r = Vector2.Lerp(bottom, top, t[row]) * k[row];
                    float pinch = dent > 0f && row >= 2 ? 1f - 0.3f * Mathf.Max(0f, cos) * Mathf.Min(1f, (row - 1) * 0.5f) : 1f;
                    float sink = row >= 4 ? dent * (row - 4) * 0.5f * (1f - 0.25f * cos * k[row]) : 0f;
                    float z = cos * r.y;
                    p[row * cols + i] = new Vector3(sin * r.x * pinch, y + h * t[row] - sink - slant * z / top.y * t[row], z);
                }
            f.Sheet(p, cols, rows, true, true, One(s), 0.2f, 1f);
            if (heroFine) band = sideNow;
            float share = bandHeight / h;
            FineTrunk(y + 0.002f, bottom * 1.02f + Vector2.one * 0.006f, Vector2.Lerp(bottom, top, share) * 1.02f + Vector2.one * 0.006f, bandHeight, band, false);
        }

        static void FineHoop(Matrix4x4 at, float radius, float thick, int sides, Swatch s)
        {
            int cols = Detail(Mathf.Max(12, sides * 2)), rows = 7;
            var p = new Vector3[cols * rows];
            for (int row = 0; row < rows; row++)
                for (int i = 0; i < cols; i++)
                {
                    float a = i * Mathf.PI * 2f / cols, q = row * Mathf.PI * 2f / (rows - 1) + Mathf.PI, d = radius + Mathf.Cos(q) * thick;
                    p[row * cols + i] = new Vector3(Mathf.Sin(a) * d, -Mathf.Sin(q) * thick, Mathf.Cos(a) * d);
                }
            f.Push(at);
            f.Sheet(p, cols, rows, true, false, One(s), 0.2f, 0.9f);
            f.Pop();
        }

        // ---------------------------------------------------------------- people

        /// <summary>A skull narrowing to the chin, with nose, ears, eyes under a brow, and hair at the back and sides.</summary>
        static void FineHead(float neck, float y, float r)
        {
            Tube(new[] { new Vector3(0f, neck - 0.04f, -0.008f), new Vector3(0f, y - r * 0.3f, 0f) }, new[] { r * 0.62f, r * 0.56f }, 8, One(skinNow), 1);
            int cols = Detail(14), rows = Detail(10);
            var p = new Vector3[cols * rows];
            for (int row = 0; row < rows; row++)
                for (int i = 0; i < cols; i++)
                {
                    float b = Mathf.PI * (row / (rows - 1f) - 0.5f), a = i * Mathf.PI * 2f / cols, low = Mathf.Max(0f, -Mathf.Sin(b));
                    float x = Mathf.Cos(a) * Mathf.Cos(b), z = Mathf.Sin(a) * Mathf.Cos(b);
                    p[row * cols + i] = new Vector3(x * r * 0.94f * (1f - 0.3f * low), y + Mathf.Sin(b) * r * 1.16f, z * r * (1f - 0.12f * low) + low * r * 0.16f);
                }
            f.Sheet(p, cols, rows, true, false, One(skinNow), 0.2f, 0.95f);
            f.Blob(new Vector3(0f, y - r * 0.12f, r * 1.02f), new Vector3(r * 0.15f, r * 0.24f, r * 0.2f), 6, 4, skinNow);
            var hair = raceNow == "orc" ? Swatch.FeltBlack : raceNow == "elf" ? Swatch.Canvas : raceNow == "glacian" ? Swatch.Paint : raceNow == LatticeRace ? Swatch.Snow : Swatch.HorseDark;
            f.Blob(new Vector3(0f, y + r * 0.14f, -r * 0.16f), new Vector3(r * 1.03f, r * 1.08f, r * 1.0f), 12, 7, hair);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Blob(new Vector3(side * r * 0.36f, y + r * 0.12f, r * 0.88f), new Vector3(r * 0.13f, r * 0.1f, r * 0.08f), 6, 4, Swatch.FeltBlack);
                if (raceNow == "" || raceNow == "orc") f.Blob(new Vector3(side * r * 0.98f, y, -r * 0.02f), new Vector3(r * 0.1f, r * 0.24f, r * 0.15f), 6, 4, skinNow);
            }
        }

        static readonly Vector3[] three = new Vector3[3];

        /// <summary>A sleeve bent at the elbow with its wrinkles and cuff, and a closed hand with its thumb over the grip.</summary>
        static void FineArm(Vector3 shoulder, Vector3 elbow, Vector3 hand, float thick, Swatch sleeve, Swatch fore, Swatch glove)
        {
            var wrist = Vector3.Lerp(elbow, hand, 0.86f);
            Tube(new[] { shoulder, elbow, wrist }, new[] { thick * 0.74f, thick * 0.56f, thick * 0.44f }, Detail(10), new[] { sleeve, fore }, 5, 0.045f);
            var down = (hand - elbow).normalized;
            Tube(new[] { wrist - down * thick * 0.18f, wrist + down * thick * 0.1f }, new[] { thick * 0.5f, thick * 0.54f }, Detail(10), One(fore), 1);
            Tube(new[] { wrist, hand + down * thick * 0.12f }, new[] { thick * 0.34f, thick * 0.46f }, 8, One(glove), 1);
            f.Blob(hand + new Vector3(0f, thick * 0.36f, thick * 0.12f), new Vector3(thick * 0.17f, thick * 0.2f, thick * 0.34f), 6, 4, glove);
        }

        /// <summary>One leg with its knee: trousers wrinkled behind the knee and over the boot, a boot with heel, instep and toe.</summary>
        static void FineLeg(Limb leg, Limb shin, float x, float hip, float thick, float tall, Swatch trousers, Swatch boots, Swatch cuff, bool cuffed)
        {
            float boot = hip * tall;
            f.Bends(shin, new Vector3(x, hip * 0.52f, 0f), hip * 0.09f);
            Tube(new[] { new Vector3(x, hip + 0.015f, 0f), new Vector3(x, hip * 0.74f, 0.006f), new Vector3(x, hip * 0.52f, 0.022f), new Vector3(x, hip * 0.34f, -0.006f), new Vector3(x, boot * 0.82f, 0f) },
                new[] { thick * 0.72f, thick * 0.66f, thick * 0.54f, thick * 0.55f, thick * (cuffed ? 0.5f : 0.6f) }, Detail(10), One(trousers), 3, 0.035f);
            Tube(new[] { new Vector3(x, hip * 0.07f, -thick * 0.08f), new Vector3(x, boot * 0.6f, -thick * 0.04f), new Vector3(x, boot, 0f) }, new[] { thick * 0.5f, thick * 0.5f, thick * (cuffed ? 0.64f : 0.56f) }, Detail(10), One(boots), 2);
            if (cuffed) Tube(new[] { new Vector3(x, boot * 0.84f, 0f), new Vector3(x, boot * 1.02f, 0f) }, new[] { thick * 0.68f, thick * 0.7f }, Detail(10), One(cuff), 1);
            BootFoot(x, 0f, 0f, thick, hip * 0.085f, boots);
        }

        /// <summary>A holster on the right hip with a pistol's grip out of it.</summary>
        static void HipHolster(float x, float y, float z)
        {
            FineRod(new Vector3(x + 0.012f, y + 0.02f, z), new Vector3(x + 0.03f, y - 0.1f, z + 0.015f), 0.07f, 0.04f, Swatch.Leather);
            FineRod(new Vector3(x + 0.014f, y + 0.03f, z - 0.005f), new Vector3(x + 0.02f, y + 0.065f, z - 0.035f), 0.026f, 0.034f, Swatch.TimberDark);
        }

        static void BootFoot(float x, float y, float z, float thick, float high, Swatch boots)
        {
            FineLoft(new[] { new Vector3(x, y + high * 0.95f, z - thick * 0.62f), new Vector3(x, y + high * 1.05f, z - thick * 0.1f), new Vector3(x, y + high * 0.82f, z + thick * 0.65f), new Vector3(x, y + high * 0.6f, z + thick * 1.25f) },
                new[] { new Vector2(thick * 0.42f, high * 0.95f), new Vector2(thick * 0.46f, high * 1.05f), new Vector2(thick * 0.5f, high * 0.82f), new Vector2(thick * 0.33f, high * 0.58f) }, 5, new[] { boots, boots, boots }, true);
        }

        /// <summary>A rider's legs: the thigh along the saddle, the knee forward, the boot in its stirrup.</summary>
        static void FineAstride(float thick, Swatch trousers, Swatch boots)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.185f, low = HorseSeat - 0.4f;
                var knee = new Vector3(x, HorseSeat - 0.1f, 0.13f);
                Tube(new[] { new Vector3(side * 0.07f, HorseSeat + 0.03f, -0.02f), knee, new Vector3(x, HorseSeat - 0.26f, 0.07f) }, new[] { thick * 0.74f, thick * 0.6f, thick * 0.52f }, Detail(10), One(trousers), 4, 0.03f);
                Tube(new[] { new Vector3(x, HorseSeat - 0.2f, 0.09f), new Vector3(x, low + 0.04f, 0.05f) }, new[] { thick * 0.62f, thick * 0.48f }, Detail(10), One(boots), 2);
                BootFoot(x, low, 0.06f, thick, 0.03f, boots);
                FineHoop(Matrix4x4.TRS(new Vector3(x, low + 0.02f, 0.08f), Quaternion.Euler(90f, 0f, 0f), Vector3.one), 0.05f, 0.008f, 6, Swatch.Iron);
            }
        }

        // ---------------------------------------------------------------- the horse

        // A horse standing at a building's rail: the same rounded horse with fewer rings and no tack, so two of them fit
        // in a building's triangles.
        static bool propHorse;

        static void FineHorseLeg(Limb limb, Limb shin, float x, float z, bool hind)
        {
            float b = hind ? -0.05f : 0.012f;
            if (propHorse)
            {
                FineLoft(new[] { new Vector3(x * 0.8f, 0.54f, z), new Vector3(x, 0.24f, z + b), new Vector3(x, 0.02f, z + 0.012f) },
                    new[] { new Vector2(0.058f, 0.1f), new Vector2(0.026f, 0.032f), new Vector2(0.032f, 0.04f) }, 4, new[] { Swatch.Horse, Swatch.HorseDark }, true);
                return;
            }
            f.Bends(shin, new Vector3(x, hind ? 0.235f : 0.215f, z + b), 0.03f);
            var at = hind
                ? new[] { new Vector3(x * 0.8f, 0.54f, z + 0.01f), new Vector3(x, 0.4f, z + 0.015f), new Vector3(x, 0.25f, z + b), new Vector3(x, 0.14f, z + b * 0.8f), new Vector3(x, 0.06f, z + b * 0.6f), new Vector3(x, 0.02f, z + b * 0.3f + 0.012f) }
                : new[] { new Vector3(x * 0.8f, 0.54f, z), new Vector3(x, 0.38f, z), new Vector3(x, 0.22f, z + b), new Vector3(x, 0.13f, z), new Vector3(x, 0.055f, z), new Vector3(x, 0.02f, z + 0.018f) };
            var r = hind
                ? new[] { new Vector2(0.062f, 0.115f), new Vector2(0.046f, 0.075f), new Vector2(0.027f, 0.036f), new Vector2(0.02f, 0.024f), new Vector2(0.026f, 0.028f), new Vector2(0.034f, 0.042f) }
                : new[] { new Vector2(0.056f, 0.085f), new Vector2(0.04f, 0.052f), new Vector2(0.029f, 0.032f), new Vector2(0.019f, 0.022f), new Vector2(0.025f, 0.027f), new Vector2(0.034f, 0.042f) };
            FineLoft(at, r, 4, new[] { Swatch.Horse, Swatch.Horse, Swatch.Horse, Swatch.HorseDark, Swatch.FeltBlack }, true);
        }

        static void FineHorseTrunk(Swatch blanket, Swatch dark, bool saddled)
        {
            if (propHorse)
            {
                FineLoft(new[] { new Vector3(0f, 0.535f, -0.4f), new Vector3(0f, 0.515f, -0.2f), new Vector3(0f, 0.5f, 0.18f), new Vector3(0f, 0.54f, 0.35f) },
                    new[] { new Vector2(0.075f, 0.085f), new Vector2(0.127f, 0.135f), new Vector2(0.122f, 0.148f), new Vector2(0.06f, 0.095f) }, 8,
                    new[] { Swatch.Horse, Swatch.Horse, Swatch.Horse }, true);
                FineLoft(new[] { new Vector3(0f, 0.6f, -0.4f), new Vector3(0f, 0.45f, -0.51f), new Vector3(0f, 0.17f, -0.5f) },
                    new[] { new Vector2(0.024f, 0.028f), new Vector2(0.042f, 0.044f), new Vector2(0.012f, 0.016f) }, 5, new[] { Swatch.HorseDark, Swatch.HorseDark }, true);
            }
            else FineLoft(new[] { new Vector3(0f, 0.535f, -0.4f), new Vector3(0f, 0.535f, -0.29f), new Vector3(0f, 0.505f, -0.1f), new Vector3(0f, 0.49f, 0.1f), new Vector3(0f, 0.51f, 0.26f), new Vector3(0f, 0.54f, 0.35f) },
                new[] { new Vector2(0.075f, 0.085f), new Vector2(0.128f, 0.135f), new Vector2(0.122f, 0.132f), new Vector2(0.126f, 0.145f), new Vector2(0.112f, 0.15f), new Vector2(0.06f, 0.095f) }, 8,
                new[] { Swatch.Horse, Swatch.Horse, Swatch.Horse, Swatch.Horse, Swatch.Horse }, true);
            if (!propHorse) FineLoft(new[] { new Vector3(0f, 0.6f, -0.4f), new Vector3(0f, 0.55f, -0.49f), new Vector3(0f, 0.38f, -0.52f), new Vector3(0f, 0.17f, -0.5f) },
                new[] { new Vector2(0.022f, 0.026f), new Vector2(0.034f, 0.036f), new Vector2(0.045f, 0.046f), new Vector2(0.012f, 0.016f) }, 5, new[] { Swatch.HorseDark, Swatch.HorseDark, Swatch.HorseDark }, true);
            // The blanket lies over the back and hangs down both flanks, rippling at its hems.
            int cols = Detail(9), rows = propHorse ? 7 : 11;
            var p = new Vector3[cols * rows]; var bands = new Swatch[rows - 1];
            for (int i = 0; i < rows - 1; i++) bands[i] = i == 0 || i == rows - 2 ? dark : blanket;
            for (int row = 0; row < rows; row++)
            {
                float a = Mathf.Lerp(-112f, 112f, row / (rows - 1f)) * Mathf.Deg2Rad, down = Mathf.Abs(a) / (112f * Mathf.Deg2Rad);
                for (int i = 0; i < cols; i++)
                {
                    float z = Mathf.Lerp(-0.19f, 0.15f, i / (cols - 1f));
                    float wave = 0.008f * down * down * (1f + Mathf.Sin(i * 2.1f + (a > 0f ? 1f : 0f)));
                    p[row * cols + i] = new Vector3(Mathf.Sin(a) * (0.14f + wave), 0.5f + Mathf.Cos(a) * 0.152f, z);
                }
            }
            f.Sheet(p, cols, rows, false, true, bands, 0.3f, 0.9f);
            if (!saddled) return;
            FineLoft(new[] { new Vector3(0f, 0.7f, -0.175f), new Vector3(0f, 0.665f, -0.12f), new Vector3(0f, 0.645f, -0.02f), new Vector3(0f, 0.665f, 0.07f), new Vector3(0f, 0.705f, 0.1f) },
                new[] { new Vector2(0.07f, 0.02f), new Vector2(0.095f, 0.03f), new Vector2(0.085f, 0.03f), new Vector2(0.055f, 0.03f), new Vector2(0.018f, 0.018f) }, 6, new[] { Swatch.Leather, Swatch.Leather, Swatch.Leather, Swatch.TimberDark }, true);
            FineTrunkGirth();
        }

        // The girth strap under the belly.
        static void FineTrunkGirth()
        {
            f.Push(Matrix4x4.TRS(new Vector3(0f, 0.495f, 0.03f), Quaternion.Euler(90f, 0f, 0f), new Vector3(1f, 1f, 1.1f)));
            FineTrunk(-0.02f, new Vector2(0.13f, 0.134f), new Vector2(0.13f, 0.134f), 0.04f, Swatch.TimberDark, false);
            f.Pop();
        }

        static void FineHorseNeck()
        {
            if (propHorse)
            {
                FineLoft(new[] { new Vector3(0f, 0.53f, 0.25f), new Vector3(0f, 0.72f, 0.38f), new Vector3(0f, 0.87f, 0.45f) },
                    new[] { new Vector2(0.078f, 0.14f), new Vector2(0.052f, 0.085f), new Vector2(0.04f, 0.05f) }, 6, new[] { Swatch.Horse, Swatch.Horse }, true);
                FineLoft(new[] { new Vector3(0f, 0.865f, 0.41f), new Vector3(0f, 0.8f, 0.52f), new Vector3(0f, 0.7f, 0.62f), new Vector3(0f, 0.655f, 0.67f) },
                    new[] { new Vector2(0.046f, 0.05f), new Vector2(0.046f, 0.064f), new Vector2(0.035f, 0.042f), new Vector2(0.028f, 0.03f) }, 5, new[] { Swatch.Horse, Swatch.Horse, Swatch.HorseDark }, true);
                Tube(new[] { new Vector3(0.012f, 0.9f, 0.4f), new Vector3(0.03f, 0.79f, 0.31f), new Vector3(0.03f, 0.64f, 0.2f) }, new[] { 0.03f, 0.032f, 0.02f }, 6, One(Swatch.HorseDark), 2);
                for (int side = -1; side <= 1; side += 2)
                {
                    var root = new Vector3(side * 0.03f, 0.885f, 0.41f); var tip = root + new Vector3(side * 0.014f, 0.075f, 0.012f); var lean = new Vector3(0.016f, 0f, 0f);
                    f.Tri(root - lean, tip, root + lean, Swatch.HorseDark); f.Tri(root + lean, tip, root - lean, Swatch.Horse);
                }
                return;
            }
            FineLoft(new[] { new Vector3(0f, 0.53f, 0.25f), new Vector3(0f, 0.65f, 0.33f), new Vector3(0f, 0.78f, 0.41f), new Vector3(0f, 0.87f, 0.45f) },
                new[] { new Vector2(0.078f, 0.14f), new Vector2(0.06f, 0.105f), new Vector2(0.046f, 0.075f), new Vector2(0.04f, 0.05f) }, 6, new[] { Swatch.Horse, Swatch.Horse, Swatch.Horse }, true);
            FineLoft(new[] { new Vector3(0f, 0.865f, 0.41f), new Vector3(0f, 0.825f, 0.49f), new Vector3(0f, 0.75f, 0.575f), new Vector3(0f, 0.685f, 0.64f), new Vector3(0f, 0.655f, 0.67f) },
                new[] { new Vector2(0.046f, 0.05f), new Vector2(0.05f, 0.07f), new Vector2(0.034f, 0.046f), new Vector2(0.035f, 0.04f), new Vector2(0.028f, 0.03f) }, 5, new[] { Swatch.Horse, Swatch.Horse, Swatch.HorseDark, Swatch.HorseDark }, true);
            // The mane: locks falling to the near side, a forelock between the ears.
            for (int i = 0; i < 6; i++)
            {
                float t = i / 5f;
                var root = Vector3.Lerp(new Vector3(0f, 0.9f, 0.39f), new Vector3(0f, 0.665f, 0.2f), t);
                Tube(new[] { root, root + new Vector3(0.05f, -0.035f, -0.015f), root + new Vector3(0.066f, -0.12f, 0.01f) }, new[] { 0.024f, 0.028f, 0.008f }, 6, One(Swatch.HorseDark), 2);
            }
            FineRod(new Vector3(0f, 0.905f, 0.42f), new Vector3(0.008f, 0.83f, 0.515f), 0.035f, 0.012f, Swatch.HorseDark);
            for (int side = -1; side <= 1; side += 2)
            {
                var root = new Vector3(side * 0.03f, 0.885f, 0.41f);
                FineRod(root, root + new Vector3(side * 0.014f, 0.075f, 0.012f), 0.034f, 0.008f, Swatch.Horse);
                f.Blob(new Vector3(side * 0.045f, 0.835f, 0.5f), Vector3.one * 0.011f, 6, 4, Swatch.FeltBlack);
                // The bridle's cheek strap and the rein back to the hand.
                FineRod(new Vector3(side * 0.05f, 0.87f, 0.445f), new Vector3(side * 0.04f, 0.71f, 0.61f), 0.012f, 0.012f, Swatch.TimberDark);
                FineRod(new Vector3(side * 0.04f, 0.71f, 0.6f), new Vector3(side * 0.06f, 0.73f, 0.24f), 0.011f, 0.011f, Swatch.TimberDark);
            }
        }
    }
}
