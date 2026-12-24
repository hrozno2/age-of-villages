using System;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// What the two great monsters are made of: a body drawn through rings, and the things that lie on it or hang from
    /// it (hair, cloth, ropes, wings), all placed from the same skin, so nothing floats and nothing sinks in.
    /// </summary>
    public static partial class PlaceholderModels
    {
        /// <summary>One ring of a body: its middle, and how far it reaches to the sides, up and down, square to the body's
        /// line. Ridge draws the upper half together: a hump, a keel, a brow. Coat is where in its swatch's cell the belly and
        /// the back lie, on an animal whose colours run into each other (see <see cref="Palette.Coat"/>).</summary>
        struct Girth { public Vector3 At, Size; public float Ridge; public Vector2 Coat; }

        static Girth R(float z, float y, float side, float up, float down, float ridge = 0f, float x = 0f)
        {
            return new Girth { At = new Vector3(x, y, z), Size = new Vector3(side, up, down), Ridge = ridge };
        }

        /// <summary>A point on a body's skin: t counts along the rings, a runs round them in degrees (0 the back, 90 the
        /// right side, 180 the belly), off is how far above the skin.</summary>
        static Vector3 Skin(Girth[] r, float t, float a, float off = 0f)
        {
            int last = r.Length - 1, k = Mathf.Clamp((int)t, 0, last - 1), i = Mathf.Max(0, k - 1), j = Mathf.Min(last, k + 2);
            float u = t - k;
            Vector3 On(float w) { return Curve(r[i].At, r[k].At, r[k + 1].At, r[j].At, w); }
            var along = (On(u + 0.05f) - On(u - 0.05f)).normalized;
            var size = Vector3.Max(Curve(r[i].Size, r[k].Size, r[k + 1].Size, r[j].Size, u), Vector3.one * 0.002f);
            float sin = Mathf.Sin(a * Mathf.Deg2Rad), cos = Mathf.Cos(a * Mathf.Deg2Rad), top = Mathf.Max(0f, cos);
            float side = size.x * (1f - Mathf.Lerp(r[k].Ridge, r[k + 1].Ridge, u) * top * top) + off, high = (cos > 0f ? size.y : size.z) + off;
            return On(u) + new Vector3(sin * side, 0f, 0f) + new Vector3(0f, along.z, -along.y).normalized * (cos * high);
        }

        // Where in its swatch's cell the skin lies at this place: lit from above, or the animal's own coat.
        static float Shade(Girth[] r, float t, float a)
        {
            int k = Mathf.Clamp((int)t, 0, r.Length - 2);
            float back = 0.5f + 0.5f * Mathf.Cos(a * Mathf.Deg2Rad);
            var coat = Vector2.Lerp(r[k].Coat, r[k + 1].Coat, t - k);
            return coat == Vector2.zero ? 0.12f + 0.8f * back : Mathf.Lerp(coat.x, coat.y, back * back * (3f - 2f * back));
        }

        /// <summary>The body itself, closed at both ends; its hair or hide runs along it, or from the back down to the belly.
        /// bands holds one swatch per length between two rings, or one for all.</summary>
        static void Body(Girth[] r, int sides, int sub, bool along, params Swatch[] bands)
        {
            sides = Detail(sides); sub = Steps(sub);
            int last = r.Length - 1, body = last * sub + 1, rows = body + 2;
            var p = new Vector3[rows * sides]; var v = new float[rows * sides]; var lay = new Vector2[rows * (sides + 1)]; var paint = new Swatch[rows - 1];
            float way = 0f, wide = r[last / 2].Size.x;
            for (int row = 0; row < rows; row++)
            {
                float t = Mathf.Clamp(row - 1, 0, body - 1) / (float)sub;
                bool end = row == 0 || row == rows - 1;
                var pole = end ? Pole(r, row == 0) : Vector3.zero;
                if (row < rows - 1) paint[row] = bands[bands.Length == 1 ? 0 : Mathf.Clamp((row - 1) / sub, 0, last - 1)];
                for (int s = 0; s < sides; s++)
                {
                    float a = s * 360f / sides;
                    p[row * sides + s] = end ? pole : Skin(r, t, a);
                    v[row * sides + s] = Shade(r, t, a);
                }
                if (row > 0) way += (p[row * sides + sides / 4] - p[(row - 1) * sides + sides / 4]).magnitude;
                for (int s = 0; s <= sides; s++)
                {
                    float round = Mathf.Min(s, sides - s) * Mathf.PI * 2f / sides * wide;
                    lay[row * (sides + 1) + s] = along ? new Vector2(way, round) : new Vector2(round, way);
                }
            }
            f.Sheet(p, sides, rows, true, false, paint, 0f, 1f, v, lay);
        }

        // The point that closes a body, a little beyond its first or last ring.
        static Vector3 Pole(Girth[] r, bool first)
        {
            var end = r[first ? 0 : r.Length - 1]; var next = r[first ? 1 : r.Length - 2];
            return end.At + (end.At - next.At).normalized * (Mathf.Min(end.Size.x, end.Size.y) * 0.5f);
        }

        /// <summary>
        /// A hanging sheet, of hair or of cloth: cols columns side by side, each going from its root (t 0) to its end (t 1)
        /// by its own way, its strands running down it. Seen from the side on which the columns run to the left, or from the
        /// other when flip is set; lined shows it from both. bands holds one swatch per row from the end up, or one for all;
        /// shade where in that swatch's cell a place lies.
        /// </summary>
        static void Fall(int cols, int rows, bool flip, bool lined, Swatch[] bands, Func<int, float, Vector3> at, Func<int, float, float> shade = null)
        {
            var p = new Vector3[cols * (rows + 1)]; var lay = new Vector2[p.Length]; var v = shade == null ? null : new float[p.Length];
            for (int i = 0; i < cols; i++)
            {
                var root = at(i, 0f);
                float side = i == 0 ? 0f : lay[i - 1].y + Mathf.Max((root - at(i - 1, 0f)).magnitude, (at(i, 1f) - at(i - 1, 1f)).magnitude);
                for (int row = 0; row <= rows; row++)
                {
                    var here = p[row * cols + i] = at(i, 1f - row / (float)rows);
                    lay[row * cols + i] = new Vector2((here - root).magnitude, side);
                    if (v != null) v[row * cols + i] = shade(i, 1f - row / (float)rows);
                }
            }
            f.Sheet(p, cols, rows + 1, false, flip, bands, 0.2f, 0.95f, v, lay);
            if (lined) f.Sheet(p, cols, rows + 1, false, !flip, bands, 0.05f, 0.5f, v, lay);
        }

        // The same uneven numbers every time: how long this lock or this rag is, 0 to 1.
        static float Uneven(int i) { float n = Mathf.Sin(i * 12.9898f + 4.1f) * 43758.547f; return n - Mathf.Floor(n); }

        /// <summary>
        /// Matted locks lying on a body. They grow side by side on a line over the skin from one place to another (x along
        /// the rings, y round them in degrees) and lie down by fall; past the widest point they hang free, by hang at most.
        /// stand is how far the middle of a lock stands off. Their ends bend aside, neighbours much the same way.
        /// </summary>
        static void Locks(Girth[] r, Vector2 from, Vector2 to, Vector2 fall, int locks, float stand, float hang, Swatch s)
        {
            int cols = Mathf.Max(3, Mathf.RoundToInt(locks * Mathf.Min(1f, detail * 1.3f))) * 2 + 1, seed = Mathf.RoundToInt(from.x * 31f + from.y * 3f);
            bool left = (to.x - from.x) * fall.y - (to.y - from.y) * fall.x < 0f;
            Fall(cols, 3, left, false, One(s), (i, t) =>
            {
                bool mid = (i & 1) == 1;
                float u = Uneven(seed + i), far = t * (mid ? 0.6f + 0.4f * u : 0.3f + 0.25f * u);
                float bend = (mid ? 3.4f : 1.2f) * (Uneven(seed + i * 7) - 0.5f) + 0.9f * Mathf.Sin(i * 0.55f + seed);
                var on = Vector2.Lerp(from, to, Mathf.Clamp01((i + 0.7f * (Uneven(seed + i * 5) - 0.5f)) / (cols - 1f)));
                on += fall * far - fall * (0.35f * Uneven(seed + i * 3) * (1f - t)) + (to - from) * (bend * t * t / (cols - 1f));
                if (hang > 0f) on.y = Mathf.Clamp(on.y, -97f, 97f);
                var p = Skin(r, on.x, on.y, t == 0f ? -0.012f : stand * (mid ? 1f : 0.15f));
                p.y -= hang * far;
                return p;
            });
        }

        /// <summary>The same locks on both sides of a body, from ring place t0 to t1, growing at the angle a0 and lying down to a1.</summary>
        static void Mat(Girth[] r, float t0, float t1, float a0, float a1, int locks, float stand, float hang = 0f, Swatch s = Swatch.CamelHair)
        {
            for (int side = -1; side <= 1; side += 2)
                Locks(r, new Vector2(t0, side * a0), new Vector2(t1, side * a0), new Vector2(0f, side * (a1 - a0)), locks, stand, hang, s);
        }

        /// <summary>A rope or a bone of even thickness through these points.</summary>
        static void Cord(float thick, Swatch s, params Vector3[] at)
        {
            var r = new float[at.Length];
            for (int i = 0; i < r.Length; i++) r[i] = thick;
            Tube(at, r, 5, One(s), 2);
        }

        /// <summary>A living eye under a heavy lid: a wet amber ball, a pupil lying across it, a spark of light.</summary>
        static void Eye(int side, Vector3 at, float r, Swatch lid)
        {
            f.Push(Matrix4x4.TRS(at, Quaternion.LookRotation(new Vector3(side * 0.92f, 0.06f, 0.38f)), Vector3.one));
            f.Blob(Vector3.zero, Vector3.one * r, 7, 5, Swatch.GoldFleck);
            f.Blob(new Vector3(0f, -0.08f, 0.72f) * r, new Vector3(0.56f, 0.34f, 0.38f) * r, 6, 4, Swatch.BlackIron);
            f.Blob(new Vector3(-0.3f, 0.2f, 0.98f) * r, Vector3.one * (0.14f * r), 4, 2, Swatch.Snow);
            // The lids: the upper one hangs over a third of the ball, the lower one stops short of it.
            for (int k = 0; k < 2; k++)
            {
                float from = k == 0 ? 90f : -90f, to = k == 0 ? 22f : -30f;
                Fall(8, 3, k == 0, false, One(lid), (i, t) =>
                {
                    float a = Mathf.Lerp(-110f, 110f, i / 7f) * Mathf.Deg2Rad, b = Mathf.Lerp(from, to * Mathf.Cos(a * 0.6f), t) * Mathf.Deg2Rad;
                    return new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Cos(a) * Mathf.Cos(b)) * (r * (k == 0 ? 1.2f : 1.12f));
                });
            }
            f.Pop();
        }
    }
}
