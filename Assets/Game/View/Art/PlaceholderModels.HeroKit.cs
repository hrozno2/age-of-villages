using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The pieces the heroes are tailored from: round-cut coats and capes with hems and trims, shaped hat brims and
    /// crowns, hoops, boots with soles and cuffs, bent arms, revolvers. All of it goes into the one mesh of the limb
    /// being drawn, so a piece costs vertices and nothing else. At the light level (see <see cref="lite"/>) rounds have
    /// fewer sides and the trimmings are left out; the outline stays.
    /// </summary>
    public static partial class PlaceholderModels
    {
        // Whether the figure being built is the light version, for the Low graphics level.
        static bool lite;
        // Whether the hero being built sits on a horse, and the colours of the side it is built for (the horse's blanket).
        static bool mounted;
        static Swatch teamNow = Swatch.TeamRed, teamDarkNow = Swatch.TeamRedDark;

        /// <summary>Marks the cache keys of each graphics level's figures.</summary>
        static string LevelKey(string id) { return FigureStyle.Light ? ":light" : FigureStyle.High ? ":high" : ""; }

        static int Sides(int n) { return lite ? Mathf.Max(5, n * 2 / 3) : n; }

        /// <summary>
        /// A piece of cut cloth hung round the body: an oval at the hem, an oval at the top, and how it falls between.
        /// Angles go round from the front (0) by the figure's right (90) to the back (180).
        /// </summary>
        struct Cloth
        {
            public Vector3 At;
            public Vector2 Hem, Top;
            public float Height;
            public int Sides;
            /// <summary>The arc the cloth covers in degrees; both 0 means all the way round.</summary>
            public float From, To;
            /// <summary>How far the hem is swept back behind, and lifted at the sides.</summary>
            public float Sweep, Lift;
            /// <summary>How much every other hem corner is lifted: a ragged or scalloped edge.</summary>
            public float Ragged;
            /// <summary>Cut square with the corners front, back and at the sides, as a blanket hangs.</summary>
            public bool Blanket;
        }

        static Vector3 ClothPoint(in Cloth c, int i, int n, float t, float grow)
        {
            float from = c.From, to = c.From == 0f && c.To == 0f ? 360f : c.To;
            float a = Mathf.Lerp(from, to, i / (float)n) * Mathf.Deg2Rad;
            float sin = Mathf.Sin(a), cos = Mathf.Cos(a);
            float k = c.Blanket ? Mathf.Lerp(1f / (Mathf.Abs(sin) + Mathf.Abs(cos)), 1f, t) : 1f;
            var r = Vector2.Lerp(c.Hem, c.Top, t);
            float low = 1f - t;
            float y = c.Height * t + low * (c.Lift * sin * sin + (i % 2 == 1 ? c.Ragged : 0f));
            float back = cos < 0f ? -cos * c.Sweep * low * low : 0f;
            return c.At + new Vector3(sin * (r.x * k + grow), y, cos * (r.y * k + grow) - back);
        }

        /// <summary>The whole cloth, both faces.</summary>
        static void Hang(in Cloth c, Swatch s)
        {
            if (fine) { FineHang(c, s); return; }
            int n = Sides(c.Sides);
            if (c.Blanket) n = lite ? 8 : 12; // the corners fall on quarter turns
            for (int i = 0; i < n; i++)
                f.Quad(ClothPoint(c, i + 1, n, 0f, 0f), ClothPoint(c, i + 1, n, 1f, 0f), ClothPoint(c, i, n, 1f, 0f), ClothPoint(c, i, n, 0f, 0f), s, true);
        }

        /// <summary>A stripe or hem on the cloth, from t0 to t1 of its height (0 the hem, 1 the top).</summary>
        static void Stripe(in Cloth c, float t0, float t1, Swatch s, float grow = 0.006f)
        {
            if (fine)
            {
                if (t0 <= 0f && t1 >= 1f) FineHang(c, s); else FineStripe(c, t0, t1, s, grow);
                return;
            }
            int n = Sides(c.Sides);
            if (c.Blanket) n = lite ? 8 : 12;
            for (int i = 0; i < n; i++)
                f.Quad(ClothPoint(c, i + 1, n, t0, grow), ClothPoint(c, i + 1, n, t1, grow), ClothPoint(c, i, n, t1, grow), ClothPoint(c, i, n, t0, grow), s);
        }

        /// <summary>A round-cut body (or belt) from y up, closed on top.</summary>
        static void Trunk(float y, Vector2 bottom, Vector2 top, float h, Swatch s, int sides = 8, bool cap = true)
        {
            if (fine) { FineTrunk(y, bottom, top, h, s, cap); return; }
            var c = new Cloth { At = new Vector3(0f, y, 0f), Hem = bottom, Top = top, Height = h, Sides = sides };
            Stripe(c, 0f, 1f, s, 0f);
            if (!cap) return;
            int n = Sides(sides);
            var mid = new Vector3(0f, y + h, 0f);
            for (int i = 0; i < n; i++) f.Tri(ClothPoint(c, i + 1, n, 1f, 0f), mid, ClothPoint(c, i, n, 1f, 0f), s);
        }

        static void Belt(float y, float rx, float rz, float h, Swatch s, Swatch buckle = Swatch.Brass)
        {
            Trunk(y, new Vector2(rx, rz), new Vector2(rx, rz), h, s, 8, false);
            f.Block(new Vector3(0f, y - 0.006f, rz), new Vector3(h * 1.5f, h + 0.012f, 0.02f), buckle);
        }

        // ---------------------------------------------------------------- hats

        /// <summary>
        /// An oval hat brim reaching rx to each side and rz to front and back, its sides curled up by curl, its front and back
        /// edge raised (or dipped) by front and back. A trim above 0 paints that much of the edge in its own colour.
        /// </summary>
        static void Brim(float y, float rx, float rz, int sides, Swatch s, float curl = 0f, float front = 0f, float back = 0f, float trim = 0f, Swatch trimmed = Swatch.Canvas)
        {
            if (fine) { FineBrim(y, rx, rz, s, curl, front, back, trim, trimmed); return; }
            int n = Sides(sides);
            const float inner = 0.06f, thick = 0.02f;
            for (int i = 0; i < n; i++)
            {
                var o0 = BrimEdge(y, rx, rz, i, n, curl, front, back); var o1 = BrimEdge(y, rx, rz, i + 1, n, curl, front, back);
                var i0 = BrimEdge(y, inner, inner, i, n, 0f, 0f, 0f); var i1 = BrimEdge(y, inner, inner, i + 1, n, 0f, 0f, 0f);
                var m0 = trim > 0f ? Vector3.Lerp(o0, i0, trim) : o0; var m1 = trim > 0f ? Vector3.Lerp(o1, i1, trim) : o1;
                f.Quad(i1, i0, m0, m1, s);
                if (trim > 0f) f.Quad(m1, m0, o0, o1, trimmed);
                var d = Vector3.down * thick;
                f.QuadV(i0 + d, i1 + d, o1, o0, s, 0f, 0.2f);
            }
        }

        static Vector3 BrimEdge(float y, float rx, float rz, int i, int n, float curl, float front, float back)
        {
            float a = i * Mathf.PI * 2f / n, sin = Mathf.Sin(a), cos = Mathf.Cos(a);
            return new Vector3(sin * rx, y + curl * sin * sin * sin * sin + (cos > 0f ? front : back) * cos * cos, cos * rz);
        }

        /// <summary>A hat's crown standing on the brim, dented along the top, with a band round its foot.</summary>
        static void Crown(float y, Vector2 bottom, Vector2 top, float h, float dent, Swatch s, Swatch band, float bandHeight, int sides = 10, float slant = 0f)
        {
            if (fine) { FineCrown(y, bottom, top, h, dent, s, band, bandHeight, slant); return; }
            int n = Sides(sides);
            var c = new Cloth { At = new Vector3(0f, y, 0f), Hem = bottom, Top = top, Height = h, Sides = sides };
            var mid = new Vector3(0f, y + h - dent, 0f);
            for (int i = 0; i < n; i++)
            {
                var b0 = ClothPoint(c, i, n, 0f, 0f); var b1 = ClothPoint(c, i + 1, n, 0f, 0f);
                var t0 = ClothPoint(c, i, n, 1f, 0f); var t1 = ClothPoint(c, i + 1, n, 1f, 0f);
                t0.y -= slant * t0.z / top.y; t1.y -= slant * t1.z / top.y;
                f.Quad(b1, t1, t0, b0, s);
                f.Tri(t1, mid, t0, s);
            }
            Stripe(c, 0f, bandHeight / h, band, 0.005f);
        }

        // ---------------------------------------------------------------- rings and ropes

        /// <summary>A hoop lying flat about the origin of the matrix (rope, rim, coil), four-sided in section.</summary>
        static void Hoop(Matrix4x4 at, float radius, float thick, int sides, Swatch s)
        {
            if (fine) { FineHoop(at, radius, thick, sides, s); return; }
            int n = Sides(sides);
            f.Push(at);
            const int m = 3;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < m; j++)
                    f.Quad(HoopPoint(radius, thick, i + 1, n, j, m), HoopPoint(radius, thick, i + 1, n, j + 1, m), HoopPoint(radius, thick, i, n, j + 1, m), HoopPoint(radius, thick, i, n, j, m), s);
            f.Pop();
        }

        static Vector3 HoopPoint(float radius, float thick, int i, int n, int j, int m)
        {
            float a = i * Mathf.PI * 2f / n, p = j * Mathf.PI * 2f / m;
            float r = radius + Mathf.Cos(p) * thick;
            return new Vector3(Mathf.Sin(a) * r, Mathf.Sin(p) * thick, Mathf.Cos(a) * r);
        }

        static Matrix4x4 At(float x, float y, float z, float rx = 0f, float ry = 0f, float rz = 0f)
        {
            return Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(rx, ry, rz), Vector3.one);
        }

        // ---------------------------------------------------------------- limbs

        /// <summary>Legs in shaped boots: a sole, a toe, a heel, a shaft with a turned-down cuff. Upper stays selected.</summary>
        static void HeroLegs(float spread, float hip, float thick, Swatch trousers, Swatch boots, Swatch cuff)
        {
            if (mounted)
            {
                // In the saddle: the horse, the legs down its flanks, and the rest of the figure lifted so the hips sit.
                Mount(teamNow, teamDarkNow, true);
                Astride(thick, trousers, boots);
                f.Seat(HorseSeat - hip);
                f.To(Limb.Upper, new Vector3(0f, hip, 0f));
                return;
            }
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * spread, boot = hip * 0.34f;
                f.To(side < 0 ? Limb.LegL : Limb.LegR, new Vector3(x, hip, 0f));
                if (fine) { FineLeg(side < 0 ? Limb.LegL : Limb.LegR, side < 0 ? Limb.ShinL : Limb.ShinR, x, hip, thick * 1.3f, 0.42f, trousers, boots, cuff, true); continue; }
                f.Taper(new Vector3(x, 0.012f, 0.03f), new Vector2(thick * 1.2f, thick * 2.1f), new Vector2(thick * 0.95f, thick * 1.2f), boot * 0.42f, boots, boots, new Vector2(0f, -0.028f));
                f.Taper(new Vector3(x, boot * 0.4f, 0f), new Vector2(thick * 1.02f, thick * 1.15f), new Vector2(thick * 1.18f, thick * 1.25f), boot * 0.62f, boots, boots);
                f.Taper(new Vector3(x, boot, 0f), new Vector2(thick, thick), new Vector2(thick * 1.25f, thick * 1.2f), hip - boot + 0.012f, trousers, trousers);
                if (lite) continue;
                f.Block(new Vector3(x, boot * 0.86f, 0f), new Vector3(thick * 1.36f, boot * 0.2f, thick * 1.42f), cuff);
            }
            f.To(Limb.Upper, new Vector3(0f, hip, 0f));
        }

        /// <summary>A bent arm: shoulder, elbow, a cuffed wrist and the hand. The arm stays selected for what it holds.</summary>
        static void HeroArm(int side, Vector3 shoulder, Vector3 elbow, Vector3 hand, float thick, Swatch sleeve, Swatch cuff, Swatch glove = Swatch.Skin)
        {
            if (glove == Swatch.Skin) glove = skinNow;
            f.To(side < 0 ? Limb.ArmL : Limb.ArmR, shoulder);
            if (fine)
            {
                FineArm(shoulder, elbow, hand, thick, sleeve, sleeve, glove);
                Tube(new[] { Vector3.Lerp(elbow, hand, 0.55f), Vector3.Lerp(elbow, hand, 0.88f) }, new[] { thick * 0.56f, thick * 0.66f }, Detail(10), One(cuff), 1);
                return;
            }
            Rod(shoulder + (shoulder - elbow).normalized * thick * 0.45f, elbow, thick * 1.35f, thick * 1.02f, sleeve);
            Rod(elbow, hand, thick * 1.02f, thick * 0.9f, sleeve);
            if (!lite) Rod(Vector3.Lerp(elbow, hand, 0.5f), Vector3.Lerp(elbow, hand, 0.95f), thick * 1.2f, thick * 1.5f, cuff);
            f.Blob(hand, Vector3.one * thick * 0.78f, 4, 2, glove);
        }

        /// <summary>A long-barrelled revolver held at grip, its muzzle at muzzle.</summary>
        static void Revolver(Vector3 grip, Vector3 muzzle, Swatch metal)
        {
            Rod(grip, muzzle, 0.034f, 0.03f, metal);
            Rod(Vector3.Lerp(grip, muzzle, 0.15f), Vector3.Lerp(grip, muzzle, 0.5f), 0.062f, 0.056f, metal);
        }

        /// <summary>A holster on the hip at x, the butt of a revolver showing.</summary>
        static void Holster(float x, float y, float z)
        {
            f.Taper(new Vector3(x, y, z), new Vector2(0.034f, 0.05f), new Vector2(0.05f, 0.085f), 0.14f, Swatch.TimberDark, Swatch.TimberDark);
            f.Block(new Vector3(x, y + 0.13f, z + 0.012f), new Vector3(0.03f, 0.06f, 0.036f), Swatch.Timber);
            if (!lite) f.Block(new Vector3(x, y + 0.09f, z), new Vector3(0.058f, 0.018f, 0.092f), Swatch.Brass);
        }

        /// <summary>Cartridges (or sticks) in their loops along a strap from a to b.</summary>
        static void Loops(Vector3 a, Vector3 b, int count, Vector3 size, Swatch s)
        {
            if (lite) count = (count + 1) / 2;
            for (int i = 0; i < count; i++) f.Block(Vector3.Lerp(a, b, (i + 0.5f) / count), size, s);
        }

        /// <summary>A flat pane facing the front, half wide w and half high h: a goggle's glass.</summary>
        static void Pane(Vector3 c, float w, float h, Swatch s)
        {
            f.Quad(c + new Vector3(w, -h, 0f), c + new Vector3(w, h, 0f), c + new Vector3(-w, h, 0f), c + new Vector3(-w, -h, 0f), s);
        }

        /// <summary>A moustache whose ends droop (or curl up, for drop below 0).</summary>
        static void Moustache(float y, float r, float wide, float drop, Swatch s)
        {
            Rod(new Vector3(-0.01f, y, r * 1.04f), new Vector3(wide, y - drop, r * 0.86f), 0.034f, 0.014f, s);
            Rod(new Vector3(0.01f, y, r * 1.04f), new Vector3(-wide, y - drop, r * 0.86f), 0.034f, 0.014f, s);
        }
    }
}
