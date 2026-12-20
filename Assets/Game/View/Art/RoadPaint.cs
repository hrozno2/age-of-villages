using System.Collections.Generic;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Ground and light round: the lanes as worn roads, painted into the ground texture (so they look the same at every
    /// graphics level and cost nothing per frame). A lane's straight pieces are chained into one line, its corners
    /// rounded, and each pixel near it is placed by its distance along the road and its offset to one side: a pale
    /// packed bed a little sunk in the ground, one or two pairs of wagon ruts that wander apart and fade in and out,
    /// hoof marks between them, and down both sides a verge (dark worn growth, or ploughed snow) with kicked-out stones.
    /// The verge is what makes every lane stand apart from the country round it, on pale maps and dark ones.
    /// </summary>
    internal sealed class RoadPaint
    {
        struct Piece { public Vector2 A, B; public float Start, Total; public int Road; public bool OpenA, OpenB; }

        /// <summary>The furthest a road's paint reaches from its middle line, in tiles.</summary>
        public const float Reach = 3.6f;
        const float Round = 3f;

        readonly List<Piece> pieces = new List<Piece>();
        readonly List<int>[] near;
        readonly int border, span;
        readonly MapLook look;
        readonly Color rut, lip;

        /// <summary>lanes: pairs of points, each piece's start the last one's end where a lane runs on.</summary>
        public RoadPaint(Vector2[] lanes, int width, int border, MapLook look)
        {
            this.border = border;
            this.look = look;
            rut = look.TrailRut;
            lip = Color.Lerp(look.Trail, Color.white, 0.08f);
            span = width + 2 * border;
            near = new List<int>[span * span];
            var line = new List<Vector2>();
            var lines = new List<List<Vector2>>();
            for (int i = 0; i + 1 < lanes.Length; i += 2)
            {
                if (line.Count == 0 || (line[line.Count - 1] - lanes[i]).sqrMagnitude > 0.01f)
                {
                    line = new List<Vector2> { lanes[i] };
                    lines.Add(line);
                }
                line.Add(lanes[i + 1]);
            }
            for (int r = 0; r < lines.Count; r++) Add(Rounded(lines[r]), r, lines);
            for (int i = 0; i < pieces.Count; i++) File(i);
        }

        // The line with each corner swept round over at most Round tiles either side.
        static List<Vector2> Rounded(List<Vector2> p)
        {
            var to = new List<Vector2> { p[0] };
            for (int i = 1; i + 1 < p.Count; i++)
            {
                var a = p[i - 1] - p[i]; var b = p[i + 1] - p[i];
                float la = a.magnitude, lb = b.magnitude;
                if (la < 0.01f || lb < 0.01f) continue;
                if (Vector2.Dot(a, b) / (la * lb) < -0.995f) { to.Add(p[i]); continue; }
                var s = p[i] + a / la * Mathf.Min(Round, la * 0.45f);
                var e = p[i] + b / lb * Mathf.Min(Round, lb * 0.45f);
                for (int k = 0; k <= 6; k++)
                {
                    float t = k / 6f;
                    to.Add(Vector2.Lerp(Vector2.Lerp(s, p[i], t), Vector2.Lerp(p[i], e, t), t));
                }
            }
            to.Add(p[p.Count - 1]);
            return to;
        }

        void Add(List<Vector2> p, int road, List<List<Vector2>> all)
        {
            float total = 0f, at = 0f;
            for (int i = 0; i + 1 < p.Count; i++) total += (p[i + 1] - p[i]).magnitude;
            bool openA = !Joins(p[0], road, all), openB = !Joins(p[p.Count - 1], road, all);
            for (int i = 0; i + 1 < p.Count; i++)
            {
                pieces.Add(new Piece { A = p[i], B = p[i + 1], Start = at, Total = total, Road = road, OpenA = openA, OpenB = openB });
                at += (p[i + 1] - p[i]).magnitude;
            }
        }

        // Whether a lane's end lies on another lane's way (it then runs into it instead of fading out).
        static bool Joins(Vector2 end, int road, List<List<Vector2>> all)
        {
            for (int r = 0; r < all.Count; r++)
            {
                if (r == road) continue;
                for (int i = 0; i + 1 < all[r].Count; i++)
                {
                    float t = Along(end, all[r][i], all[r][i + 1]);
                    bool tip = (i == 0 && t < 0.02f) || (i + 2 == all[r].Count && t > 0.98f);
                    if (!tip && (Vector2.Lerp(all[r][i], all[r][i + 1], t) - end).sqrMagnitude < 4f) return true;
                }
            }
            return false;
        }

        static float Along(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            return Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
        }

        // Puts a piece on the list of every tile its paint can reach.
        void File(int i)
        {
            var s = pieces[i];
            const float r = Reach + 1f;
            int x0 = Cell(Mathf.Min(s.A.x, s.B.x) - r), x1 = Cell(Mathf.Max(s.A.x, s.B.x) + r);
            int y0 = Cell(Mathf.Min(s.A.y, s.B.y) - r), y1 = Cell(Mathf.Max(s.A.y, s.B.y) + r);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var c = new Vector2(x - border + 0.5f, y - border + 0.5f);
                    if ((Vector2.Lerp(s.A, s.B, Along(c, s.A, s.B)) - c).sqrMagnitude > (r + 0.8f) * (r + 0.8f)) continue;
                    ref var cell = ref near[y * span + x];
                    if (cell == null) cell = new List<int>();
                    cell.Add(i);
                }
        }

        int Cell(float v) { return Mathf.Clamp(Mathf.FloorToInt(v) + border, 0, span - 1); }

        static float Step(float a, float b, float x) { return DesertZones.Step(a, b, x); }

        /// <summary>The ground's colour at a point with the roads laid over it. open: how much of the ground there is
        /// open country (over a bridge, a ford or a field only the middle of the track shows).</summary>
        public Color Paint(Color c, float fx, float fy, int px, int py, float open)
        {
            var cell = near[Cell(fy) * span + Cell(fx)];
            if (cell == null) return c;
            var p = new Vector2(fx, fy);
            float best = float.MaxValue, side = 0f, along = 0f;
            int at = -1;
            for (int i = 0; i < cell.Count; i++)
            {
                var s = pieces[cell[i]];
                float t = Along(p, s.A, s.B);
                float dd = (Vector2.Lerp(s.A, s.B, t) - p).sqrMagnitude;
                if (dd >= best) continue;
                best = dd; at = cell[i];
                var ab = s.B - s.A;
                side = ab.x * (p.y - s.A.y) - ab.y * (p.x - s.A.x) >= 0f ? 1f : -1f;
                along = s.Start + t * ab.magnitude;
            }
            float d = Mathf.Sqrt(best);
            if (d > Reach) return c;
            var road = pieces[at];
            int id = 9300 + road.Road * 37;
            // A lane's end by a hall thins out into the trodden yard instead of stopping in a round cap.
            float ragged = (Noise.Value(fx * 0.8f, fy * 0.8f, 518) - 0.5f) * 5f;
            float end = 1f;
            if (road.OpenA) end = Mathf.Min(end, Step(0.4f, 8f, along + ragged));
            if (road.OpenB) end = Mathf.Min(end, Step(0.4f, 8f, road.Total - along + ragged));

            float rough = (Noise.Value(fx * 1.7f, fy * 1.7f, 506) - 0.5f) * 0.5f + (Noise.Value(fx * 4.3f, fy * 4.3f, 507) - 0.5f) * 0.26f;
            float half = 1.72f + (Noise.Value(along * 0.21f, side * 3.1f, id) - 0.5f) * 0.6f + rough;
            float dither = (Noise.Hash(px, py, 517) - 0.5f) * 0.1f;
            float bed = (1f - Step(half - 0.22f, half + 0.2f, d + dither)) * end;
            float middle = Mathf.Lerp(1f - Step(0.9f, 1.5f, d), 1f, open);

            // The verge: what the wheels and hooves leave standing, thrown up and dirtied down both sides.
            float reach = 0.75f + Noise.Value(along * 0.5f, side * 7.7f, id + 1) * 0.85f;
            float verge = Step(half - 0.2f, half + 0.14f, d) * (1f - Step(half + reach * 0.35f, half + reach, d + dither)) * open * end;
            if (verge > 0.01f)
            {
                var vc = look.Verge.a > 0f ? Color.Lerp(c, look.Verge, 0.8f) : new Color(c.r * 0.72f, c.g * 0.72f, c.b * 0.72f, 1f);
                float clump = 0.25f + 0.75f * Step(0.22f, 0.6f, Noise.Value(along * 0.45f, side * 5.5f, id + 8)); // thick here, worn through there
                c = Color.Lerp(c, vc, verge * clump * 0.72f * (0.45f + 0.55f * Noise.Value(fx * 2.6f, fy * 2.6f, 508)));
                // Dry grass standing in clumps along the edge, and stones kicked out of the road.
                float blades = Step(0.58f, 0.72f, Noise.Value(fx * 1.1f, fy * 1.1f, id + 11) * 0.5f + Noise.Value(fx * 5.2f, fy * 5.2f, 520) * 0.5f);
                c = Color.Lerp(c, Color.Lerp(look.GrassFleck, look.GrassDark, Noise.Value(fx * 8f, fy * 8f, 521)), verge * blades * 0.75f);
                const float cellSize = 0.62f;
                int sx = Mathf.FloorToInt(fx / cellSize), sy = Mathf.FloorToInt(fy / cellSize);
                if (Noise.Hash(sx, sy, 9391) > 0.62f)
                {
                    float big = Noise.Hash(sx, sy, 9392), r = 0.06f + big * big * 0.16f;
                    float ox = fx - (sx + 0.3f + Noise.Hash(sx, sy, 9393) * 0.4f) * cellSize, oy = fy - (sy + 0.3f + Noise.Hash(sx, sy, 9394) * 0.4f) * cellSize;
                    float m = Mathf.Sqrt(ox * ox + oy * oy);
                    if (m < r) c = Color.Lerp(look.VergeStone * (0.82f + 0.3f * Noise.Hash(sx, sy, 9395)), c * 0.6f, Step(r * 0.55f, r, m) * 0.5f);
                }
            }
            if (bed <= 0.003f) return c;
            float near0 = 1f;
            if (road.OpenA) near0 = Mathf.Min(near0, Step(4f, 16f, along));
            if (road.OpenB) near0 = Mathf.Min(near0, Step(4f, 16f, road.Total - along));

            // The bed: pale packed earth, mottled along the way, a shade darker at its sunk edges.
            float grain = 0.94f + Noise.Hash(px, py, 606) * 0.09f;
            float mottle = Noise.Value(along * 0.55f, d * side * 1.6f, id + 2);
            // Near a town it takes the colour of the yards it runs through.
            var tc = Color.Lerp(Color.Lerp(look.Trail, c, 0.16f + 0.4f * (1f - near0)), look.TrailHoof, 0.14f + mottle * 0.5f) * grain;
            tc *= 1f - 0.2f * Step(half - 0.6f, half - 0.05f, d);
            float soil = Step(0.5f, 0.75f, Noise.Value(fx * 0.9f, fy * 0.9f, 511) * 0.6f + Noise.Value(fx * 3.1f, fy * 3.1f, 512) * 0.4f);
            tc = Color.Lerp(tc, look.TrailHoof * 0.86f, soil * 0.6f);
            float x = d * side, crown = 1f;
            float dark = 0f, light = 0f;
            for (int k = 0; k < 2; k++)
            {
                // Each pair of wheels keeps its gauge and wanders over the road; the second comes and goes.
                float way = (Noise.Value(along * 0.075f, k * 5.3f, id + 3) - 0.5f) * 1.2f + (Noise.Value(along * 0.21f, k * 3.7f, id + 10) - 0.5f) * 0.3f;
                float deep = k == 0 ? 0.62f + 0.38f * Noise.Value(along * 0.17f, 2.2f, id + 4) : Step(0.35f, 0.8f, Noise.Value(along * 0.06f, k * 9.1f, id + 5)) * 0.7f;
                deep *= 0.35f + 0.65f * near0; // the wheels part ways over the yard
                if (deep < 0.02f) continue;
                if (k == 0) crown = Mathf.Abs(x - way);
                for (int w = -1; w <= 1; w += 2)
                {
                    float o = x - way - w * 0.56f - (Noise.Value(along * 0.8f, w + k * 3f, id + 6) - 0.5f) * 0.07f;
                    float wide = (k == 0 ? 0.1f : 0.075f) * (0.7f + 0.7f * Noise.Value(along * 0.6f, w * 2f + k * 7f, id + 9));
                    float cut = Noise.Value(along * 0.7f, w * 4f + k, id + 7) * 0.6f + Noise.Value(fx * 2.7f, fy * 2.7f, 519) * 0.4f; // shallower where the ground is hard, crumbled in places
                    float line = (1f - Step(wide * 0.1f, wide * 1.15f, Mathf.Abs(o))) * deep * (0.3f + 0.9f * Step(0.22f, 0.6f, cut));
                    dark = Mathf.Max(dark, line);
                    light = Mathf.Max(light, (1f - Step(0.02f, 0.1f, Mathf.Abs(o - wide - 0.05f))) * deep * 0.35f);
                }
            }
            // The crown between the wheels stands dry and pale; the wheel ways are packed a little darker.
            tc *= 1.02f - 0.1f * Step(0.2f, 0.55f, crown) * (1f - Step(0.7f, 1.2f, crown));
            tc = Color.Lerp(tc, lip, light * (1f - dark));
            tc = Color.Lerp(tc, rut, Mathf.Min(1f, dark) * 0.78f);
            // Hooves and boots: small dark prints over the middle of the road.
            const float print = 0.26f;
            int hx = Mathf.FloorToInt(fx / print), hy = Mathf.FloorToInt(fy / print);
            if (d < 1.3f && Noise.Hash(hx, hy, 608) > 0.93f - 0.22f * soil)
            {
                float ox = fx / print - hx - 0.3f - Noise.Hash(hx, hy, 609) * 0.4f, oy = fy / print - hy - 0.3f - Noise.Hash(hx, hy, 610) * 0.4f;
                float m = ox * ox * (0.7f + Noise.Hash(hx, hy, 611)) + oy * oy;
                if (m < 0.09f) tc = Color.Lerp(tc, rut, 0.3f * (1f - Step(0.03f, 0.09f, m)));
            }
            tc.a = 1f;
            // Between the wheels the country grows back through in patches.
            float grow = Step(0.52f, 0.74f, Noise.Value(fx * 1.3f, fy * 1.3f, 513) * 0.55f + Noise.Value(fx * 5f, fy * 5f, 514) * 0.45f) * (1f - Step(0.25f, 0.6f, crown));
            return Color.Lerp(c, tc, bed * middle * 0.95f * (1f - 0.55f * grow));
        }
    }
}
