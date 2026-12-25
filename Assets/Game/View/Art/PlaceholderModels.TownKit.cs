using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The pieces every frontier building is put together from: weathered roofs with a ridge cap and mended patches,
    /// porches, decks, railings, lamps, and the worn ground at the foot of the walls. A side's colour goes on cloth,
    /// trim, doors and signs only, and each side also has its own cut: player 0's cloth ends in points and its crest is
    /// a disc, player 1's ends in square tabs and its crest is a square (the same circle and square as the unit markers).
    /// </summary>
    public static partial class PlaceholderModels
    {
        // The owner of the model being built (for the cut of its cloth), and where its door is, for the path to it.
        static int side;
        static float doorX;
        // Which of its looks the model being built has (0 unless it has several, see Looks).
        static int variant;

        /// <summary>How many looks a building has, so that two side by side need not be copies.</summary>
        public static int Looks(string id)
        {
            var kind = KindOf(id);
            return kind == LookKind.Hall || kind == LookKind.Field || !RaceLooks(id) || id == "outertower" || id == "innertower" ? 1 : 4;
        }

        /// <summary>Which look a building at this place gets. Read off the place alone, so it never changes; any two of one
        /// size that touch, by a side or a corner, get different ones.</summary>
        public static int LookAt(int x, int y, int width, int height) { return (x / width + 2 * (y / height)) & 3; }

        // What each roof is laid in instead, in looks 1 to 3. A swatch not named here stays.
        static readonly Swatch[][] RoofTones =
        {
            new[] { Swatch.Shingle, Swatch.Timber, Swatch.BarnRed, Swatch.Sage },
            new[] { Swatch.Cedar, Swatch.Timber, Swatch.BarnRed, Swatch.Sage },
            new[] { Swatch.Tin, Swatch.Shingle, Swatch.BarnRed, Swatch.Sage },
            new[] { Swatch.Leather, Swatch.Duster, Swatch.HorseDark, Swatch.Mesa },
            new[] { Swatch.Leaf, Swatch.Crop, Swatch.Hay, Swatch.Juniper },
            new[] { Swatch.IceDark, Swatch.SkinGlacian, Swatch.BlackIron, Swatch.IceStone },
            new[] { Swatch.Lapis, Swatch.IceStone, Swatch.SkinGlacian, Swatch.IceDark },
            new[] { Swatch.Pine, Swatch.Juniper, Swatch.BogWater, Swatch.Bark },
            // the build looks' own
            new[] { Swatch.BlackIron, Swatch.Tin, Swatch.RockDark, Swatch.Copper },
            new[] { Swatch.RanchRed, Swatch.BarnRed, Swatch.Timber, Swatch.Mesa },
            new[] { Swatch.PlumCanvas, Swatch.HagShawl, Swatch.Ochre, Swatch.Sage },
            new[] { Swatch.HorseDark, Swatch.Leather, Swatch.Duster, Swatch.Bark },
            new[] { Swatch.Crop, Swatch.Juniper, Swatch.Pine, Swatch.Hay },
            new[] { Swatch.Hay, Swatch.Tuft, Swatch.Duster, Swatch.Shingle },
            new[] { Swatch.SkinGlacian, Swatch.IceStone, Swatch.IceDark, Swatch.BlackIron },
            new[] { Swatch.Copper, Swatch.Timber, Swatch.Brass, Swatch.Mesa },
        };

        // ---------------------------------------------------------------- cloth and crests

        /// <summary>A hanging cloth edge facing -z, from its top centre: points for player 0, square tabs for player 1.
        /// Both cuts have the same number of vertices and the same bounds.</summary>
        static void Valance(Vector3 top, float width, float drop, int n, Swatch cloth, bool plain = false)
        {
            body.Block(top + new Vector3(0, -0.03f, 0.012f), new Vector3(width, 0.045f, 0.03f), cloth, cloth);
            float p = width / n;
            float foot = side == 1 ? 0.36f : 0.1f, head = side == 1 ? 0.36f : 0.5f;
            for (int i = 0; i < n; i++)
            {
                float x = -width * 0.5f + (i + 0.5f) * p;
                body.Quad(top + new Vector3(x - foot * p, -drop, -0.006f), top + new Vector3(x - head * p, 0f, -0.006f),
                    top + new Vector3(x + head * p, 0f, -0.006f), top + new Vector3(x + foot * p, -drop, -0.006f),
                    plain || i % 2 == 0 ? cloth : Swatch.Canvas, 0.2f, 1f, true);
            }
        }

        /// <summary>A side's crest facing -z: a disc for player 0, a square for player 1, a diamond for anyone else.</summary>
        static void Crest(Vector3 c, float r, Swatch s)
        {
            // The disc and the square are fans of as many triangles, so either side's building has as many vertices.
            int n = side <= 1 ? (body.Fine ? 24 : 12) : 4;
            var f = new Vector3(0, 0, -0.01f);
            for (int i = 0; i < n; i++)
            {
                float a0 = (side == 1 ? Mathf.PI * 0.25f : Mathf.PI * 0.5f) + i * Mathf.PI * 2f / n, a1 = a0 + Mathf.PI * 2f / n;
                body.Tri(c + f, c + f + CrestEdge(a1, n) * r, c + f + CrestEdge(a0, n) * r, s, 0.5f, 1f);
            }
        }

        // A point on the crest's rim: on the circle for player 0, on the upright square for player 1 (its fan starts at a
        // corner, and every quarter of it ends at the next).
        static Vector3 CrestEdge(float a, int n)
        {
            var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            if (side != 1) return d;
            return d / Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)) * 0.82f;
        }

        /// <summary>A long banner hanging from its top centre, facing -z, with the crest on it.</summary>
        static void Banner(Vector3 top, float w, float h, Swatch cloth)
        {
            body.Block(top + new Vector3(0, -0.02f, 0), new Vector3(w + 0.08f, 0.04f, 0.04f), Swatch.TimberDark);
            float cut = side == 1 ? 0f : w * 0.45f;
            body.Quad(top + new Vector3(-w * 0.5f, -h + cut, -0.015f), top + new Vector3(-w * 0.5f, 0, -0.015f), top + new Vector3(w * 0.5f, 0, -0.015f), top + new Vector3(w * 0.5f, -h + cut, -0.015f), cloth, 0.2f, 1f, true);
            {
                // Player 0's point under it; player 1's banner has the same two triangles just behind the cloth, unseen.
                var back = new Vector3(0f, 0f, cut > 0f ? 0f : 0.0015f);
                var a = top + new Vector3(-w * 0.5f, -h + cut, -0.015f) + back; var b = top + new Vector3(w * 0.5f, -h + cut, -0.015f) + back;
                var c = top + new Vector3(0, cut > 0f ? -h : -h * 0.6f, -0.015f) + back;
                body.Tri(a, b, c, cloth, 0.2f, 0f);
                body.Tri(b, a, c, cloth, 0.2f, 0f);
            }
            Crest(top + new Vector3(0, -h * 0.42f, -0.02f), w * 0.32f, Swatch.Canvas);
        }

        /// <summary>A painted board with the side's crest, facing -z, framed in dark timber.</summary>
        static void CrestBoard(Vector3 bottom, float w, float h, Swatch cloth)
        {
            body.Block(bottom + new Vector3(0, -0.03f, 0.02f), new Vector3(w + 0.07f, h + 0.06f, 0.03f), Swatch.TimberDark);
            body.Block(bottom, new Vector3(w, h, 0.04f), cloth, cloth);
            Crest(bottom + new Vector3(0, h * 0.5f, -0.022f), Mathf.Min(w, h) * 0.36f, Swatch.Canvas);
        }

        /// <summary>An old sign board with painted letters (see <see cref="SignPaint"/>), facing -z, and the side's crest at its
        /// left end: the one spot of the side's colour up there.</summary>
        static void Sign(Vector3 bottom, float w, float h, string word, Swatch cloth)
        {
            body.Block(bottom + new Vector3(0, 0, 0.01f), new Vector3(w, h, 0.05f), Swatch.TimberDark);
            float l = -w * 0.5f + h * 0.92f, r = w * 0.5f - 0.015f, z = bottom.z - 0.022f, y0 = bottom.y + 0.015f, y1 = bottom.y + h - 0.015f;
            var s = SignPaint.Strip(word, out float v0, out float v1);
            body.Quad(new Vector3(bottom.x + l, y0, z), new Vector3(bottom.x + l, y1, z), new Vector3(bottom.x + r, y1, z), new Vector3(bottom.x + r, y0, z), s, v0, v1);
            Crest(new Vector3(bottom.x - w * 0.5f + h * 0.5f, bottom.y + h * 0.5f, z), h * 0.38f, cloth);
        }

        // ---------------------------------------------------------------- roofs

        /// <summary>A gable roof with a ridge cap, barge boards on its front end (or a fascia along the front eave when the
        /// ridge runs along x) in the trim swatch, and a few mended patches.</summary>
        static void Roof(Vector3 eave, float w, float d, float rise, float over, Swatch roof, Swatch gable, bool alongX, Swatch trim, int seed)
        {
            if (RoofByLook(eave, w, d, rise, over, gable, alongX, seed)) return;
            body.Gable(eave, w, d, rise, over, roof, gable, alongX);
            body.Push(Matrix4x4.TRS(eave, alongX ? Quaternion.identity : Quaternion.Euler(0, 90, 0), Vector3.one));
            float L = (alongX ? w : d) * 0.5f + over, H = (alongX ? d : w) * 0.5f, drop = rise * over / H;
            float sag = body.Fine && L > 0.35f ? MeshKit.Sag(2f * L) : 0f;
            RidgeCap(L + 0.015f, rise, sag);
            for (int i = 0; i < 2; i++)
            {
                float t = 0.22f + 0.42f * Noise.Hash(i, seed, 3), u = (Noise.Hash(i, seed, 5) - 0.5f) * 1.5f * L, hu = 0.12f + 0.07f * Noise.Hash(i, seed, 7), t1 = t + 0.2f;
                RoofPatch(i == 1 ? 1f : -1f, u - hu, u + hu, t, t1, rise, H, L, sag, i == 1 ? (roof == Swatch.Tin ? Swatch.Weathered : Swatch.Tin) : roof == Swatch.Shingle ? Swatch.Timber : roof == Swatch.Cedar ? Swatch.Weathered : Swatch.Cedar);
            }
            // Board ends of every length past the eaves: no roof here was cut to a line.
            for (int i = 0; i < 10 && !body.Fine; i++)
            {
                float slope = i % 2 == 0 ? -1f : 1f, u = ((i / 2 + 0.2f + 0.6f * Noise.Hash(i, seed, 41)) / 5f * 2f - 1f) * (L - 0.1f);
                float t0 = (H + over) / H, t1 = t0 + (0.03f + 0.055f * Noise.Hash(i, seed, 43)) / H;
                RoofPatch(slope, u - 0.055f, u + 0.055f, t0 - 0.02f, t1, rise, H, L, 0f, roof);
            }
            if (alongX) body.Block(new Vector3(0, -drop - 0.085f, -(H + over) - 0.012f), new Vector3(2f * L, 0.075f, 0.035f), trim, trim);
            else
                for (int z = -1; z <= 1; z += 2)
                    body.Beam(new Vector3(L + 0.015f, -drop - 0.02f, z * (H + over)), new Vector3(L + 0.015f, rise, 0), 0.075f, trim);
            body.Pop();
        }

        // The dark cap along a ridge from -L to L, hanging down in the middle as the ridge does.
        static void RidgeCap(float L, float y, float sag)
        {
            if (sag <= 0f) { body.Block(new Vector3(0, y - 0.02f, 0), new Vector3(2f * L, 0.05f, 0.11f), Swatch.TimberDark); return; }
            const int n = 6;
            for (int i = 0; i < n; i++)
            {
                float u0 = i / (float)n, u1 = (i + 1f) / n, x0 = (u0 * 2f - 1f) * L, x1 = (u1 * 2f - 1f) * L, y0 = y + 0.005f - sag * 4f * u0 * (1f - u0), y1 = y + 0.005f - sag * 4f * u1 * (1f - u1);
                for (int s = -1; s <= 1; s += 2)
                {
                    // Two boards leaning on each other over the ridge.
                    float z0 = s < 0 ? -0.085f : 0f, z1 = s < 0 ? 0f : 0.085f, a = s < 0 ? -0.05f : 0f, b = s < 0 ? 0f : -0.05f;
                    slab[0] = new Vector3(x0, y0 + a, z0); slab[1] = new Vector3(x1, y1 + a, z0); slab[2] = new Vector3(x1, y1 + b, z1); slab[3] = new Vector3(x0, y0 + b, z1);
                    for (int k = 0; k < 4; k++) slab[k + 4] = slab[k] + Vector3.up * 0.034f;
                    body.Hexa(slab, Swatch.TimberDark, Swatch.TimberDark, true);
                }
            }
        }

        // A patch of other boards on one slope of a roof whose ridge runs along x (t 0 at the ridge, 1 at the wall).
        static void RoofPatch(float slope, float u0, float u1, float t0, float t1, float rise, float H, float L, float sag, Swatch s)
        {
            if (body.Fine)
            {
                // Two or three odd boards nailed over the roofing, lying as it lies.
                float mid = (u0 + u1) * 0.5f / L, down = 0.03f - sag * (1f - mid * mid) * (1f - 0.22f * (t0 + t1));
                body.RoofFace(new Vector3(u0, rise * (1f - t0) + down, slope * H * t0), new Vector3(u1, rise * (1f - t0) + down, slope * H * t0),
                    new Vector3(u0, rise * (1f - t1) + down, slope * H * t1), new Vector3(u1, rise * (1f - t1) + down, slope * H * t1), s, 0f, Mathf.RoundToInt(u0 * 90f));
                return;
            }
            var lo0 = new Vector3(u0, rise * (1f - t1) + 0.014f, slope * H * t1); var hi0 = new Vector3(u0, rise * (1f - t0) + 0.014f, slope * H * t0);
            var lo1 = new Vector3(u1, lo0.y, lo0.z); var hi1 = new Vector3(u1, hi0.y, hi0.z);
            if (slope < 0f) body.Quad(lo0, hi0, hi1, lo1, s);
            else body.Quad(lo1, hi1, hi0, lo0, s);
        }

        static readonly Vector3[] slab = new Vector3[8];

        /// <summary>A flat slanted roof or awning board: front-left, front-right, back-right, back-left, and how thick.</summary>
        static void Slab(Vector3 fl, Vector3 fr, Vector3 br, Vector3 bl, float thick, Swatch s)
        {
            slab[0] = fl; slab[1] = fr; slab[2] = br; slab[3] = bl;
            for (int i = 0; i < 4; i++) slab[i + 4] = slab[i] + Vector3.up * thick;
            body.Hexa(slab, s, s, true);
        }

        /// <summary>A lean-to roof over x0..x1, low at zf (yf) and high at zb (yb).</summary>
        static void Lean(float x0, float x1, float zf, float yf, float zb, float yb, Swatch s)
        {
            Slab(new Vector3(x0, yf, zf), new Vector3(x1, yf, zf), new Vector3(x1, yb, zb), new Vector3(x0, yb, zb), 0.055f, s);
        }

        /// <summary>A barn roof in four slopes, its gable end facing the street.</summary>
        static void Gambrel(Vector3 eave, float w, float d, float rise, float over, Swatch roof, Swatch gable, Swatch trim)
        {
            if (RoofByLook(eave, w, d, rise, over, gable, false, 45)) return;
            float hw = w * 0.5f, z0 = eave.z - d * 0.5f, z1 = eave.z + d * 0.5f;
            var px = new[] { -hw - over, -hw * 0.66f, 0f, hw * 0.66f, hw + over };
            var py = new[] { -rise * 0.14f, rise * 0.64f, rise, rise * 0.64f, -rise * 0.14f };
            for (int i = 0; i < 4; i++)
            {
                var a = new Vector3(eave.x + px[i], eave.y + py[i], 0); var b = new Vector3(eave.x + px[i + 1], eave.y + py[i + 1], 0);
                var f = new Vector3(0, 0, z0 - over); var k = new Vector3(0, 0, z1 + over); var dn = Vector3.down * 0.05f;
                if (body.Fine)
                {
                    body.Quad(a + f, a + k, b + k, b + f, Swatch.TimberDark);
                    if (a.y > b.y) body.RoofFace(a + f, a + k, b + f, b + k, roof, 0f, i * 11);
                    else body.RoofFace(b + f, b + k, a + f, a + k, roof, 0f, i * 11);
                }
                else body.Quad(a + f, a + k, b + k, b + f, roof);
                body.Quad(b + f + dn, b + k + dn, a + k + dn, a + f + dn, roof, 0f, 0.2f);
                body.Quad(b + k + dn, b + k, a + k, a + k + dn, roof, 0f, 0.2f);
                body.Beam(a + f, b + f, 0.075f, trim);
                // The boarded end under this slope, front and back, from the eave line up.
                float ax = Mathf.Clamp(a.x - eave.x, -hw, hw) + eave.x, bx = Mathf.Clamp(b.x - eave.x, -hw, hw) + eave.x;
                float ay = Mathf.Max(a.y, eave.y), by = Mathf.Max(b.y, eave.y);
                body.Quad(new Vector3(ax, eave.y, z0), new Vector3(ax, ay, z0), new Vector3(bx, by, z0), new Vector3(bx, eave.y, z0), gable);
                body.Quad(new Vector3(bx, eave.y, z1), new Vector3(bx, by, z1), new Vector3(ax, ay, z1), new Vector3(ax, eave.y, z1), gable);
            }
            body.Block(new Vector3(eave.x, eave.y + rise - 0.02f, eave.z), new Vector3(0.12f, 0.05f, d + over * 2f + 0.03f), Swatch.TimberDark);
        }

        // ---------------------------------------------------------------- porches, rails, lamps, props

        /// <summary>A deck of uneven planks in front of a building, its top at `top`.</summary>
        static void Deck(float x, float z, float width, float depth, float top, int boards)
        {
            top += 0.02f; // clear of the foundation it lies on
            for (int i = 0; i < boards; i++)
            {
                float w = width / boards, jut = (i * 7 % 3) * 0.018f;
                body.Block(new Vector3(x - width * 0.5f + (i + 0.5f) * w, 0.01f, z - jut), new Vector3(w - 0.016f, top - 0.01f, depth), Swatch.Plank);
            }
        }

        static void Post(float x, float z, float y0, float y1, float t, Swatch s) { body.Block(new Vector3(x, y0, z), new Vector3(t, y1 - y0, t), s); }

        /// <summary>A railing with balusters from a to b at their feet.</summary>
        static void Rail(Vector3 a, Vector3 b, float height, int balusters, Swatch s)
        {
            body.Beam(a + Vector3.up * height, b + Vector3.up * height, 0.045f, s);
            for (int i = 0; i <= balusters; i++)
            {
                var p = Vector3.Lerp(a, b, i / (float)balusters);
                body.Block(p, new Vector3(0.03f, height, 0.03f), s);
            }
        }

        static void Steps(float x, float zFront, float width, int n, float top)
        {
            for (int i = 0; i < n; i++)
                body.Block(new Vector3(x, 0f, zFront + i * 0.11f), new Vector3(width, top * (i + 1) / n, 0.12f), i % 2 == 0 ? Swatch.Stone : Swatch.Plank);
        }

        /// <summary>A lamp post that glows at dusk.</summary>
        static void LampPost(float x, float z, float height)
        {
            body.Block(new Vector3(x, 0f, z), new Vector3(0.1f, 0.08f, 0.1f), Swatch.Stone);
            body.Block(new Vector3(x, 0.08f, z), new Vector3(0.045f, height - 0.08f, 0.045f), Swatch.Iron);
            LampBox(new Vector3(x, height, z));
        }

        /// <summary>A lamp on a wall or a post: a glowing box under an iron cap.</summary>
        static void LampBox(Vector3 at)
        {
            body.Block(at, new Vector3(0.1f, 0.02f, 0.1f), Swatch.Iron);
            body.Block(at + Vector3.up * 0.02f, new Vector3(0.09f, 0.14f, 0.09f), Swatch.Hay);
            lit.Block(at + Vector3.up * 0.02f, new Vector3(0.11f, 0.14f, 0.11f), Swatch.Hay);
            life.Lamps.Add(at + new Vector3(0f, 0.09f, -0.06f));
            body.Taper(at + Vector3.up * 0.16f, new Vector2(0.16f, 0.16f), new Vector2(0.03f, 0.03f), 0.06f, Swatch.Iron, Swatch.Iron);
        }

        static void StovePipe(Spec s, Vector3 at, float height, bool smoke)
        {
            body.Cylinder(at, 0.05f, 0.05f, height, 6, Swatch.Iron, Swatch.Iron, false);
            body.Cylinder(at + Vector3.up * height, 0.09f, 0.02f, 0.07f, 6, Swatch.Iron, Swatch.Iron);
            if (smoke) s.Smoke.Add(at + Vector3.up * (height + 0.12f));
        }

        /// <summary>A stone chimney standing on the ground against a wall.</summary>
        static void Chimney(Spec s, Vector3 at, float w, float height, Swatch stone, Swatch cap)
        {
            body.Taper(at, new Vector2(w * 1.35f, w * 1.2f), new Vector2(w, w), height * 0.55f, stone, stone);
            body.Block(at + Vector3.up * (height * 0.55f), new Vector3(w * 0.8f, height * 0.45f, w * 0.8f), stone, cap);
            body.Block(at + Vector3.up * (height - 0.02f), new Vector3(w * 1.02f, 0.06f, w * 1.02f), cap);
            s.Smoke.Add(at + Vector3.up * (height + 0.1f));
            if (!body.Fine) return;
            // Corner stones, long and short by turns, standing a little proud of the rest.
            for (int i = 0; i < Mathf.RoundToInt(height / 0.15f) - 1; i++)
            {
                float y = 0.03f + i * 0.15f, wide = y < height * 0.55f ? Mathf.Lerp(w * 1.35f, w, y / (height * 0.55f)) : w * 0.8f, deep = wide == w * 0.8f ? wide : wide * 0.92f;
                for (int c = 0; c < 4; c++)
                {
                    if (c >= 2 && (i + c) % 2 == 0) continue; // fewer behind
                    float l = (i + c) % 2 == 0 ? 0.1f : 0.06f, q = 0.12f + 0.03f * Noise.Hash(i, c, 61);
                    body.Block(at + new Vector3((c % 2 == 0 ? -1f : 1f) * (wide * 0.5f + 0.008f - l * 0.5f), y, (c < 2 ? -1f : 1f) * (deep * 0.5f + 0.008f - (0.16f - l) * 0.5f)), new Vector3(l, q, 0.16f - l), stone);
                }
            }
        }

        /// <summary>A bell under a little pointed roof on four posts. Returns the height of its tip.</summary>
        static float BellCote(Vector3 at, float w, float post, float cap, Swatch frame, Swatch roof)
        {
            for (int i = 0; i < 4; i++)
                body.Block(at + new Vector3((i % 2 == 0 ? -1 : 1) * (w * 0.5f - 0.04f), 0, (i < 2 ? -1 : 1) * (w * 0.5f - 0.04f)), new Vector3(0.065f, post, 0.065f), frame);
            body.Cylinder(at + Vector3.up * (post * 0.28f), w * 0.3f, w * 0.14f, post * 0.5f, 8, Swatch.Brass, Swatch.Brass);
            body.Block(at + Vector3.up * (post - 0.05f), new Vector3(w + 0.06f, 0.07f, w + 0.06f), frame);
            body.Cylinder(at + Vector3.up * (post + 0.02f), w * 0.92f, 0f, cap, 4, roof, roof, false, 45f);
            return at.y + post + cap;
        }

        static void Trough(Vector3 at, float length, bool alongX)
        {
            var size = alongX ? new Vector3(length, 0.2f, 0.24f) : new Vector3(0.24f, 0.2f, length);
            body.Block(at, size, Swatch.TimberDark, Swatch.Plank);
            body.Block(at + Vector3.up * 0.19f, new Vector3(size.x - 0.07f, 0.02f, size.z - 0.07f), Swatch.Denim);
        }

        /// <summary>A hitching rail along x.</summary>
        static void HitchRail(float x0, float x1, float z)
        {
            body.Block(new Vector3(x0, 0, z), new Vector3(0.055f, 0.44f, 0.055f), Swatch.TimberDark);
            body.Block(new Vector3(x1, 0, z), new Vector3(0.055f, 0.44f, 0.055f), Swatch.TimberDark);
            body.Beam(new Vector3(x0 - 0.06f, 0.4f, z), new Vector3(x1 + 0.06f, 0.4f, z), 0.045f, Swatch.Timber);
        }

        static void CartWheel(Vector3 centre, float r, Quaternion turn)
        {
            body.Push(Matrix4x4.TRS(centre, turn, Vector3.one));
            int rim = body.Fine ? 18 : 8;
            for (int i = 0; i < rim; i++)
            {
                float a0 = i * Mathf.PI * 2f / rim, a1 = a0 + Mathf.PI * 2f / rim;
                var p0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0) * r; var p1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0) * r;
                body.Quad(p0 * 0.8f, p0, p1, p1 * 0.8f, Swatch.TimberDark, 0f, 1f, true);
            }
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI / 3f;
                var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * r * 0.85f;
                body.Beam(-d, d, 0.03f, Swatch.Timber);
            }
            body.Pop();
        }

        static void WoodPile(Vector3 at, float length, int high)
        {
            for (int r = 0; r < high; r++)
                body.Block(at + new Vector3((r % 2) * 0.03f, r * 0.12f, (r % 2) * 0.02f), new Vector3(length - r * 0.05f, 0.11f, 0.26f), r % 2 == 0 ? Swatch.Bark : Swatch.Timber, Swatch.Plank);
        }

        static void Sack(Vector3 at, float size, int seed) { body.Blob(at + Vector3.up * size * 0.7f, new Vector3(size, size * 0.8f, size * 0.85f), 6, 3, Swatch.Canvas, 0.07f, seed); }

        static void NoticeBoard(float x, float z, Swatch team)
        {
            Post(x - 0.2f, z, 0, 0.7f, 0.045f, Swatch.TimberDark);
            Post(x + 0.2f, z, 0, 0.7f, 0.045f, Swatch.TimberDark);
            body.Block(new Vector3(x, 0.32f, z - 0.02f), new Vector3(0.46f, 0.34f, 0.035f), Swatch.Plank);
            for (int i = 0; i < 3; i++) body.Block(new Vector3(x - 0.14f + i * 0.14f, 0.4f + (i % 2) * 0.04f, z - 0.045f), new Vector3(0.1f, 0.15f, 0.012f), i == 1 ? team : Swatch.Canvas);
        }

        static void Ladder(Vector3 foot, Vector3 top, float width, int rungs)
        {
            var across = new Vector3(width * 0.5f, 0, 0);
            body.Beam(foot - across, top - across, 0.035f, Swatch.TimberDark);
            body.Beam(foot + across, top + across, 0.035f, Swatch.TimberDark);
            for (int i = 1; i <= rungs; i++)
            {
                var p = Vector3.Lerp(foot, top, i / (rungs + 1f));
                body.Block(p, new Vector3(width, 0.025f, 0.03f), Swatch.Plank);
            }
        }

        // ---------------------------------------------------------------- the ground at its feet

        /// <summary>A few goods set down at a free corner of the plot: a barrel upright, one on its side or a sack, and a crate.
        /// Nothing where there is no room, or where the model is already as detailed as it may be.</summary>
        static void Goods(Vector2 fp, int seed)
        {
            if (fp.x < 2f || (!body.Fine && body.VertexCount > 1900)) return;
            float hx = fp.x * 0.5f - 0.1f, hz = fp.y * 0.5f - 0.1f;
            for (int i = 0; i < 6; i++)
            {
                // The front corners first, where the camera sees them, then along the sides and the back.
                int k = (i / 2) * 2 + (i + seed) % 2;
                var at = new Vector3((k % 2 == 0 ? -1f : 1f) * hx, 0f, k < 2 ? -hz : k < 4 ? -hz * 0.1f : hz - 0.25f);
                float lift = body.HeightAt(at.x, at.z), inward = k % 2 == 0 ? 1f : -1f;
                if (lift > 0.16f || Mathf.Abs(body.HeightAt(at.x, at.z + (k < 4 ? 0.24f : -0.24f)) - lift) > 0.06f || Mathf.Abs(body.HeightAt(at.x + inward * 0.2f, at.z) - lift) > 0.06f) continue;
                at.y = lift;
                body.Cylinder(at, 0.085f, 0.1f, 0.13f, 7, Swatch.Timber, Swatch.Plank, false);
                body.Cylinder(at + Vector3.up * 0.13f, 0.1f, 0.085f, 0.13f, 7, Swatch.Timber, Swatch.Plank);
                body.Push(at + new Vector3(inward * 0.02f, 0f, k < 4 ? 0.23f : -0.23f), 17f + seed % 40); // at the back it lies inwards
                body.Block(Vector3.zero, new Vector3(0.2f, 0.17f, 0.18f), Swatch.Plank, Swatch.Plank);
                body.Pop();
                if (seed % 3 == 0) body.Cylinder(at + new Vector3(inward * 0.2f, 0f, 0.04f), 0.1f, 0.05f, 0.15f, 6, Swatch.Canvas, Swatch.Canvas);
                else
                {
                    body.Push(Matrix4x4.TRS(at + new Vector3(inward * 0.16f, 0.07f, -0.02f), Quaternion.Euler(90f, 30f + seed % 50, 0f), Vector3.one));
                    body.Cylinder(Vector3.zero, 0.07f, 0.07f, 0.18f, 6, Swatch.TimberDark, Swatch.Plank);
                    body.Pop();
                }
                return;
            }
        }

        /// <summary>What lies at the foot of the walls: goods, loose boards, broken stone, grass tufts. The worn earth under
        /// it is <see cref="ContactShadow"/>'s, which fades out into whatever ground is there.</summary>
        static void Ground(Vector2 fp, int seed)
        {
            Goods(fp, seed); // before the earth, so a free corner is one with nothing on it
            float hx = fp.x * 0.5f + 0.07f, hz = fp.y * 0.5f + 0.07f;
            // Loose boards and broken stone lying about, clear of the door.
            for (int i = 0; i < 5; i++)
            {
                float q = Noise.Hash(i, seed, 31), along = (Noise.Hash(i, seed, 33) - 0.5f) * 0.8f, len = 0.1f + 0.1f * q, turn = Noise.Hash(i, seed, 35) * Mathf.PI;
                var at = i % 2 == 0 ? new Vector3((i == 0 ? -1f : 1f) * (hx - 0.13f), 0.02f, along * fp.y) : new Vector3((i == 1 ? -1f : 1f) * hx * 0.78f, 0.02f, hz * (i == 1 ? -0.93f : 0.9f));
                var d = new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn)); var w = new Vector3(-d.z, 0, d.x) * 0.035f;
                d *= len;
                if (i == 3) at.z = Mathf.Min(at.z, fp.y * 0.5f + 0.14f - Mathf.Abs(d.z)); // never out of the plot at the back
                body.Quad(at - d - w, at - d + w, at + d + w + Vector3.up * 0.02f, at + d - w + Vector3.up * 0.02f, i % 2 == 0 ? Swatch.Cedar : Swatch.Plank);
                var pebble = at + new Vector3(0.1f * (q - 0.5f) + 0.07f, -0.02f, 0.12f * (0.5f - q));
                for (int b = 0; b < 3; b++)
                {
                    float a0 = -b * 2.1f - q * 5f, a1 = a0 - 2.1f;
                    body.Tri(pebble + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * 0.06f, pebble + Vector3.up * 0.06f, pebble + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * 0.06f, i % 2 == 0 ? Swatch.Rock : Swatch.RockDark);
                }
            }
            for (int i = 0; i < 4; i++)
            {
                // Along the two sides and the back, never across the door.
                float u = Noise.Hash(i, seed, 17) - 0.5f;
                var at = i == 0 ? new Vector3(-hx + 0.03f, 0, u * fp.y) : i == 1 ? new Vector3(hx - 0.03f, 0, u * fp.y)
                    : new Vector3((i == 2 ? -1 : 1) * hx * (0.62f + u * 0.5f), 0, i == 2 ? -hz + 0.02f : hz - 0.03f);
                for (int b = 0; b < 3; b++)
                {
                    float a = b * 2.1f + i;
                    var foot = at + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.03f;
                    var across = new Vector3(Mathf.Cos(a + 0.8f), 0, Mathf.Sin(a + 0.8f)) * 0.03f;
                    var tip = foot + new Vector3(Mathf.Cos(a) * 0.06f, 0.15f + 0.05f * (b % 2), Mathf.Sin(a) * 0.06f);
                    body.Tri(foot - across, tip, foot + across, Swatch.Tuft);
                    body.Tri(foot + across, tip, foot - across, Swatch.Tuft);
                }
                if (i % 2 == 1) continue;
                body.Push(at + new Vector3(0.12f, -0.01f, 0.08f), seed * 37 + i * 50);
                body.Taper(Vector3.zero, new Vector2(0.13f, 0.1f), new Vector2(0.07f, 0.05f), 0.07f, Swatch.Rock, Swatch.Rock);
                body.Pop();
            }
        }
    }
}
