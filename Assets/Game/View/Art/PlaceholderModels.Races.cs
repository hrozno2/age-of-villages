using System.Collections.Generic;
using UnityEngine;

namespace AgeOfVillages.View
{
    // Races round: a people's town look. One system over every building kind, on top of the shared shape and the
    // faction skin: (1) the people's materials, by repainting swatches while the shape is built (MeshKit.Remap; team
    // cells are never repainted, so a side's colour reads the same); (2) the people's proportions, by moving the built
    // vertices (MeshKit.Warp) and every animated part's pivot the same way; (3) the people's crown, a few boxes and cones
    // set on the roof's highest broad point, found from the built faces (MeshKit.HeightAt), so it fits any kind and skin.
    // It all goes into the one body mesh, built once per (kind, owner, skin, race) and cached: no objects, materials or
    // draw calls are added, and a human (or no race at all) takes none of these steps.
    //   orc     squat, wide, walls leaning in; dark timber, rust fronts, hide roofs; horns and bone spikes on the ridge,
    //           hides thrown over the roof, a hide awning on poles at the front.
    //   elf     tall and slim, the roofs drawn up steep; birch-white boards with deep green trim and fronts; a spire a
    //           third of the building's height with a leaf blade on it, the eave corners swept out and up, greenery
    //           climbing one side, a young tree at a front corner.
    //   glacian blue-grey ice stone on thick walls sloping out to the ground; snow heaped round the ridge and rolled
    //           along the eaves, past the roof's edge, icicles from the front, a cluster of tall ice shards on top and
    //           a snowdrift against one side.
    // The roofs, awnings and signs in a side's colour are never repainted, and the snow and greenery leave them showing.
    public static partial class PlaceholderModels
    {
        /// <summary>The people whose look this owner's buildings take: "orc", "elf", "glacian", "hag", or empty for the human town.</summary>
        public static string BuildingRace(int owner)
        {
            var r = RaceOf(owner);
            return r == "orc" || r == "elf" || r == "glacian" || r == LatticeRace || r == "hag" ? r : "";
        }

        // Wall and gate pieces must meet their neighbours edge to edge, so they keep the shared shape.
        static bool RaceLooks(string id) { return id != "wall" && id != "gate" && id != "latticespire"; }

        // The cache key's race part: empty for the human town, so those keys (and meshes) are the ones from before.
        static string RaceKey(int owner)
        {
            var r = BuildingRace(owner);
            return r.Length == 0 ? "" : ":" + r;
        }

        static Swatch[] orcRemap, elfRemap, glacianRemap;

        static Swatch[] RaceRemap(string race)
        {
            if (echoNow) return EchoRemap(); // Ancient Elves: a recalled tower
            switch (race)
            {
                case "orc":
                    // Dark heavy timber, rust-red fronts and trim, hide roofs, ochre cloth.
                    return orcRemap ?? (orcRemap = MakeRemap(
                        Swatch.Weathered, Swatch.TimberDark, Swatch.Plank, Swatch.Timber, Swatch.Paint, Swatch.Copper,
                        Swatch.Shingle, Swatch.Leather, Swatch.Cedar, Swatch.Leather, Swatch.Stone, Swatch.RockDark, Swatch.Adobe, Swatch.Mesa,
                        Swatch.Brick, Swatch.Mesa, Swatch.Canvas, Swatch.Hay, Swatch.Brass, Swatch.Copper));
                case "elf":
                    // Birch-white boards, deep green trim, fronts and (where a roof is not the side's colour) roofs.
                    return elfRemap ?? (elfRemap = MakeRemap(
                        Swatch.Timber, Swatch.Birch, Swatch.Weathered, Swatch.Birch, Swatch.Adobe, Swatch.Birch,
                        Swatch.Plank, Swatch.Canvas, Swatch.TimberDark, Swatch.Leaf, Swatch.Paint, Swatch.Leaf,
                        Swatch.Shingle, Swatch.Leaf, Swatch.Cedar, Swatch.Leaf, Swatch.Stone, Swatch.Rock, Swatch.Brick, Swatch.MesaLight));
                case "glacian":
                    // Blue-grey ice stone for every wall and board, darker stone for footings, beams and slates, snow-white fronts.
                    return glacianRemap ?? (glacianRemap = MakeRemap(
                        Swatch.Weathered, Swatch.IceStone, Swatch.Timber, Swatch.IceStone, Swatch.Adobe, Swatch.IceStone,
                        Swatch.TimberDark, Swatch.IceDark, Swatch.Stone, Swatch.IceDark, Swatch.Brick, Swatch.IceDark,
                        Swatch.Shingle, Swatch.IceDark, Swatch.Cedar, Swatch.IceDark, Swatch.Plank, Swatch.SkinGlacian, Swatch.Paint, Swatch.Snow));
                case LatticeRace: return LatticeRemap();
                case "hag": return HagRemap(); // Hag Covens
                default:
                    return null;
            }
        }

        // Pairs of (from, to); every other swatch stays itself.
        static Swatch[] MakeRemap(params Swatch[] pairs)
        {
            var map = new Swatch[Swatches.Count];
            for (int i = 0; i < map.Length; i++) map[i] = (Swatch)i;
            for (int i = 0; i + 1 < pairs.Length; i += 2) map[(int)pairs[i]] = pairs[i + 1];
            // A people builds in its own stuff: no tin, and none of the human town's body colours.
            map[(int)Swatch.Tin] = map[(int)Swatch.Shingle];
            for (var c = Swatch.BarnRed; c <= Swatch.Sage; c++) map[(int)c] = map[(int)Swatch.Weathered];
            return map;
        }

        // ---------------------------------------------------------------- proportions

        static string warpRace = "";
        static float warpHeight = 1f;

        // Where a point of the shared shape sits in this people's building (model space, ground at y = 0).
        static Vector3 WarpPoint(Vector3 p)
        {
            float t = warpHeight > 0f ? Mathf.Clamp01(p.y / warpHeight) : 0f;
            switch (warpRace)
            {
                case "orc":
                {
                    // Squat and wide, the walls leaning in a little towards the top.
                    float k = 1.02f + 0.05f * (1f - t);
                    return new Vector3(p.x * k, p.y * 0.81f, p.z * k);
                }
                case "elf":
                {
                    // Slim and tall, and the upper half (the roofs, the towers) drawn out much further: steep points.
                    float y = p.y * 1.08f + Mathf.Max(0f, p.y - warpHeight * 0.5f) * 0.34f;
                    return new Vector3(p.x * 0.88f, y, p.z * 0.88f);
                }
                case "glacian":
                {
                    // Thick walls: the lower part slopes out to the ground, everything sits a little lower.
                    float k = 1f + 0.09f * Mathf.Clamp01(1f - t / 0.4f);
                    return new Vector3(p.x * k, p.y * 0.95f, p.z * k);
                }
                case LatticeRace: return LatticeWarp(p, t);
                case "hag": return HagWarp(p, warpHeight); // Hag Covens
                default:
                    return p;
            }
        }

        static void WarpList(List<Vector3> list, System.Func<Vector3, Vector3> warp)
        {
            for (int i = 0; i < list.Count; i++) list[i] = warp(list[i]);
        }

        static void WarpList(List<LivePart> list, System.Func<Vector3, Vector3> warp)
        {
            for (int i = 0; i < list.Count; i++) { var p = list[i]; p.Pivot = warp(p.Pivot); list[i] = p; }
        }

        // Moves the still meshes through a function, and the pivot of everything that moves or burns with them.
        static void Reshape(Spec s, System.Func<Vector3, Vector3> warp)
        {
            body.Warp(warp);
            glow.Warp(warp);
            lit.Warp(warp);
            // The moving parts keep their own shape (a blade, a gun, a sign) and move with the walls they hang on.
            for (int i = 0; i < s.Spinners.Count; i++) { var sp = s.Spinners[i]; sp.Position = warp(sp.Position); s.Spinners[i] = sp; }
            for (int i = 0; i < s.Flaps.Count; i++) { var f = s.Flaps[i]; f.Pivot = warp(f.Pivot); s.Flaps[i] = f; }
            WarpList(s.Flags, warp);
            WarpList(s.Smoke, warp);
            WarpList(life.Swings, warp);
            WarpList(life.Rockers, warp);
            WarpList(life.Heads, warp);
            if (life.HasTurret) life.Turret.Pivot = warp(life.Turret.Pivot);
            WarpList(life.Forges, warp);
            WarpList(life.Sparks, warp);
            WarpList(life.Lamps, warp);
        }

        /// <summary>
        /// Gives the building being built (in body, glow and lit, with its spec and live parts) this people's look:
        /// its proportions and its crown. Ends the material repaint. With no race it only does the last.
        /// </summary>
        static void RaceLook(Spec s, string race, Vector2 fp, ref float h)
        {
            body.Remap = null;
            if (string.IsNullOrEmpty(race)) return;
            // An elf or glacian town reads its roof from the shared shape, before the walls move: where the highest broad
            // point is, how far the roof runs from it, and how tall the building stood.
            bool ownCrown = lookNow != null && lookNow.OwnCrown, roofed = false;
            var roof = new RoofBox();
            float plainTop = 0f, plainWide;
            if (plainTwin != null) { roofed = plainTwin.Roofed; roof = plainTwin.Roof; plainTop = plainTwin.PlainTop; }
            else if (race != "orc" && !ownCrown)
            {
                body.Extent(out plainTop, out plainWide);
                roofed = FindRoof(s, fp, out roof);
                s.Roofed = roofed; s.Roof = roof; s.PlainTop = plainTop;
            }
            warpRace = race;
            warpHeight = h;
            Reshape(s, WarpPoint);
            h = WarpPoint(new Vector3(0f, h, 0f)).y;
            if (ownCrown) return;
            if (race == "orc")
            {
                float top = RaceCrown(s, race, fp);
                if (top - 0.15f > h) h = top - 0.15f;
                return;
            }
            float k = Mathf.Clamp(Mathf.Min(fp.x, fp.y) * 0.5f, 0.75f, 1.3f);
            if (roofed) roof = Warped(roof);
            float tip = race == LatticeRace ? LatticeTown(fp, k, roofed, roof, h) : race == "elf" ? ElfTown(fp, k, roofed, roof, h, plainTop) : race == "hag" ? HagTown(fp, k, roofed, roof, HagStilts(warpHeight)) : GlacianTown(fp, k, roofed, roof, h, plainTop);
            // A spire or a shard stands well over the building; its bars and scaffold rise only part of the way with it.
            if (tip - 0.15f > h) h = Mathf.Min(tip - 0.15f, h * 1.2f);
        }

        // ---------------------------------------------------------------- the crown

        const int ApexGrid = 9;
        static readonly float[] apexHeights = new float[ApexGrid * ApexGrid];

        // A point is broad when the roof carries on around it: a ridge, a cap, a flat top; not a flagpole, a beam end or
        // a chimney (close by it is all there, and a hand's width away it still is along x or along z).
        static bool Broad(float x, float z, float y)
        {
            const float d = 0.05f, drop = 0.15f, far = 0.2f, farDrop = 0.4f;
            if (body.HeightAt(x - d, z) < y - drop || body.HeightAt(x + d, z) < y - drop
                || body.HeightAt(x, z - d) < y - drop || body.HeightAt(x, z + d) < y - drop) return false;
            return (body.HeightAt(x - far, z) >= y - farDrop && body.HeightAt(x + far, z) >= y - farDrop)
                || (body.HeightAt(x, z - far) >= y - farDrop && body.HeightAt(x, z + far) >= y - farDrop);
        }

        static bool Near(List<Vector3> list, float x, float z, float r)
        {
            for (int i = 0; i < list.Count; i++)
            {
                float dx = list[i].x - x, dz = list[i].z - z;
                if (dx * dx + dz * dz < r * r) return true;
            }
            return false;
        }

        // Not where smoke rises or a pennant flies, and not under a tower's gun.
        static bool Taken(Spec s, float x, float z, float y)
        {
            if (Near(s.Smoke, x, z, 0.25f) || Near(s.Flags, x, z, 0.2f)) return true;
            if (!life.HasTurret) return false;
            float dx = life.Turret.Pivot.x - x, dz = life.Turret.Pivot.z - z;
            return dx * dx + dz * dz < 0.3f * 0.3f && y < life.Turret.Pivot.y + 0.25f;
        }

        // The highest broad point of the built model over its footprint, walked uphill to the very ridge.
        static bool FindApex(Spec s, Vector2 fp, out Vector3 apex)
        {
            apex = Vector3.zero;
            for (int j = 0; j < ApexGrid; j++)
                for (int i = 0; i < ApexGrid; i++)
                    apexHeights[j * ApexGrid + i] = body.HeightAt((i / (ApexGrid - 1f) - 0.5f) * fp.x * 0.84f, (j / (ApexGrid - 1f) - 0.5f) * fp.y * 0.84f);
            for (int tries = 0; tries < apexHeights.Length; tries++)
            {
                int at = -1;
                float y = 0.3f;
                for (int k = 0; k < apexHeights.Length; k++) if (apexHeights[k] > y) { y = apexHeights[k]; at = k; }
                if (at < 0) return false;
                apexHeights[at] = 0f;
                float x = (at % ApexGrid / (ApexGrid - 1f) - 0.5f) * fp.x * 0.84f, z = (at / ApexGrid / (ApexGrid - 1f) - 0.5f) * fp.y * 0.84f;
                if (Taken(s, x, z, y) || !Broad(x, z, y)) continue;
                const float step = 0.04f;
                for (int it = 0; it < 12; it++)
                {
                    float bx = x, bz = z, by = y;
                    for (int n = 0; n < 4; n++)
                    {
                        float nx = x + (n == 0 ? step : n == 1 ? -step : 0f), nz = z + (n == 2 ? step : n == 3 ? -step : 0f);
                        float ny = body.HeightAt(nx, nz);
                        // A small rise is the roof's slope; a jump is something thin standing on it.
                        if (ny > by + 0.004f && ny < y + 0.12f) { bx = nx; bz = nz; by = ny; }
                    }
                    if (by <= y) break;
                    x = bx; z = bz; y = by;
                }
                apex = new Vector3(x, y, z);
                return true;
            }
            return false;
        }

        // How far the roof stays level with the apex along x and along z (a ridge, a flat top), and the apex set mid-ridge.
        static void RidgeOf(ref Vector3 p, Vector2 fp, out float lenX, out float lenZ)
        {
            const float step = 0.06f, drop = 0.05f;
            float x0 = p.x, x1 = p.x, z0 = p.z, z1 = p.z;
            while (x0 - step > -fp.x * 0.5f && body.HeightAt(x0 - step, p.z) >= p.y - drop) x0 -= step;
            while (x1 + step < fp.x * 0.5f && body.HeightAt(x1 + step, p.z) >= p.y - drop) x1 += step;
            while (z0 - step > -fp.y * 0.5f && body.HeightAt(p.x, z0 - step) >= p.y - drop) z0 -= step;
            while (z1 + step < fp.y * 0.5f && body.HeightAt(p.x, z1 + step) >= p.y - drop) z1 += step;
            lenX = x1 - x0;
            lenZ = z1 - z0;
            float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f, cy = body.HeightAt(cx, cz);
            if (cy >= p.y - 0.1f) p = new Vector3(cx, Mathf.Clamp(cy, p.y - drop, p.y + 0.1f), cz); // a flagpole there is not the roof
        }

        // A people's marker post in a back corner, for a low building with no roof to crown (a field, a yard): its top.
        static Vector3 Totem(string race, Vector2 fp, float k)
        {
            float x = -fp.x * 0.36f, z = fp.y * 0.36f;
            if (body.HeightAt(x, z) > 0.35f) x = -x;
            float y = body.HeightAt(x, z);
            var at = new Vector3(x, y, z);
            switch (race)
            {
                default:
                    body.Beam(at, at + Vector3.up * (0.85f * k), 0.09f * k, Swatch.TimberDark);
                    body.Block(at + Vector3.up * (0.5f * k), new Vector3(0.16f, 0.07f, 0.16f) * k, Swatch.Copper);
                    return at + Vector3.up * (0.85f * k);
            }
        }

        /// <summary>Sets the orc crown on the building in body; returns the height of its tip.</summary>
        static float RaceCrown(Spec s, string race, Vector2 fp)
        {
            float k = Mathf.Clamp(Mathf.Min(fp.x, fp.y) * 0.5f, 0.75f, 1.3f);
            Vector3 p;
            float lenX = 0f, lenZ = 0f;
            bool roof = FindApex(s, fp, out p) && p.y >= 0.9f;
            if (roof) RidgeOf(ref p, fp, out lenX, out lenZ);
            else p = Totem(race, fp, k);
            bool alongX = lenX >= lenZ;
            float len = alongX ? lenX : lenZ;
            var dir = alongX ? Vector3.right : Vector3.forward;
            var cross = alongX ? Vector3.forward : Vector3.right;
            float half = Mathf.Max(len * 0.5f - 0.04f, 0.07f * k);
            switch (race)
            {
                case "orc":
                    Horn(p + dir * half, dir, k);
                    Horn(p - dir * half, -dir, k);
                    if (len > 0.9f)
                        for (int i = -1; i <= 1; i++)
                            body.Cylinder(p + dir * (i * len * 0.25f) + Vector3.down * 0.02f, 0.045f * k, 0f, 0.2f * k, 4, Swatch.Canvas, Swatch.Canvas, false, 45f);
                    if (roof)
                    {
                        if (!HidePatch(p + cross * (0.3f * k) - dir * (0.12f * k), dir, cross, k, p.y, Swatch.Leather))
                            HidePatch(p - cross * (0.3f * k) - dir * (0.12f * k), dir, cross, k, p.y, Swatch.Leather);
                        HidePatch(p - cross * (0.26f * k) + dir * (0.3f * k), dir, cross, k * 0.7f, p.y, Swatch.Hay);
                    }
                    if (fp.x >= 2f) HideAwning(fp, k);
                    return p.y + 0.44f * k;
                default:
                    return p.y;
            }
        }

        // A horn rising from a ridge end and curling up: two bone beams, the tip thinner.
        static void Horn(Vector3 root, Vector3 outward, float k)
        {
            // It stands on the roof under it (beside a pointed cap the roof is lower than the tip).
            float on = body.HeightAt(root.x, root.z);
            if (on > root.y - 0.4f && on < root.y) root.y = on;
            var a = root + Vector3.down * 0.03f;
            var b = a + outward * (0.2f * k) + Vector3.up * (0.14f * k);
            var c = b + outward * (0.03f * k) + Vector3.up * (0.3f * k);
            body.Beam(a, b, 0.1f * k, Swatch.Canvas);
            body.Beam(b, c, 0.06f * k, Swatch.Canvas);
        }

        // A hide lying on the roof by the ridge, its corners on the roof's own faces. False where the roof falls away.
        static bool HidePatch(Vector3 c, Vector3 dir, Vector3 cross, float k, float ridge, Swatch hide)
        {
            var p0 = c - dir * (0.22f * k) - cross * (0.18f * k); var p1 = c - dir * (0.22f * k) + cross * (0.18f * k);
            var p2 = c + dir * (0.22f * k) + cross * (0.18f * k); var p3 = c + dir * (0.22f * k) - cross * (0.18f * k);
            p0.y = body.HeightAt(p0.x, p0.z); p1.y = body.HeightAt(p1.x, p1.z); p2.y = body.HeightAt(p2.x, p2.z); p3.y = body.HeightAt(p3.x, p3.z);
            float lowest = Mathf.Min(Mathf.Min(p0.y, p1.y), Mathf.Min(p2.y, p3.y));
            float highest = Mathf.Max(Mathf.Max(p0.y, p1.y), Mathf.Max(p2.y, p3.y));
            if (lowest < ridge - 0.6f || highest > ridge + 0.05f) return false;
            var up = Vector3.up * 0.025f;
            body.Quad(p0 + up, p1 + up, p2 + up, p3 + up, hide, 0f, 1f, true);
            return true;
        }

        // A hide stretched from the front wall down to two poles, left of the door.
        static void HideAwning(Vector2 fp, float k)
        {
            float x = -fp.x * 0.24f, w = fp.x * 0.26f, edge = -fp.y * 0.5f;
            float wall = float.NaN;
            for (float z = edge + 0.04f; z < 0f; z += 0.04f)
                if (body.HeightAt(x, z) >= 0.8f) { wall = z; break; }
            if (float.IsNaN(wall)) return;
            float depth = Mathf.Min(0.36f * k, wall - edge + 0.04f);
            if (depth < 0.14f) return;
            float top = Mathf.Clamp(body.HeightAt(x, wall + 0.02f) - 0.06f, 0.7f, 1.15f), low = top - 0.22f;
            float x0 = x - w * 0.5f, x1 = x + w * 0.5f, zf = wall - depth, zb = wall + 0.01f;
            var q = new Vector3[8];
            q[0] = new Vector3(x0, low - 0.03f, zf); q[1] = new Vector3(x1, low - 0.03f, zf);
            q[2] = new Vector3(x1, top - 0.03f, zb); q[3] = new Vector3(x0, top - 0.03f, zb);
            q[4] = new Vector3(x0, low, zf); q[5] = new Vector3(x1, low, zf);
            q[6] = new Vector3(x1, top, zb); q[7] = new Vector3(x0, top, zb);
            body.Hexa(q, Swatch.Leather, Swatch.Leather, true);
            body.Beam(new Vector3(x0 + 0.03f, 0f, zf + 0.03f), new Vector3(x0 + 0.03f, low + 0.06f, zf + 0.03f), 0.045f, Swatch.TimberDark);
            body.Beam(new Vector3(x1 - 0.03f, 0f, zf + 0.03f), new Vector3(x1 - 0.03f, low + 0.06f, zf + 0.03f), 0.045f, Swatch.TimberDark);
        }

        // ---------------------------------------------------------------- the roof, read from the built faces

        // The roof under a building's highest broad point. P is that point, mid-ridge; LenX and LenZ how far the roof
        // stays level with it. C* is the roof P stands on (a cupola's cap, or the whole roof); X0..Z1 that roof and, where
        // it steps down once onto a lower one (a cupola on a ridge), the lower one too.
        struct RoofBox
        {
            public Vector3 P;
            public float LenX, LenZ;
            public float X0, X1, Z0, Z1;
            public float CX0, CX1, CZ0, CZ1;
            public bool Stepped, AlongX, Pointed;
        }

        // How far the roof runs from p along (dx, dz) before it ends: it may slope down, and may once drop onto a lower
        // roof (cap is where; fall how far that lower roof then sinks, or -1 with no drop), but ends where it falls to
        // the walls or something taller than p stands on it.
        static float Reach(Vector3 p, float dx, float dz, float limit, out float cap, out float fall)
        {
            const float step = 0.04f;
            float d = 0f, y = p.y, low = Mathf.Max(0.9f, p.y * 0.5f), after = 0f;
            cap = -1f;
            fall = -1f;
            while (d + step <= limit)
            {
                float nd = d + step, ny = body.HeightAt(p.x + dx * nd, p.z + dz * nd);
                if (ny > y + 0.03f && ny > p.y + 0.06f) break;
                if (y - ny > 0.16f)
                {
                    if (cap >= 0f || ny < low) break;
                    cap = d;
                    after = ny;
                }
                d = nd;
                y = ny;
            }
            if (cap >= 0f) fall = Mathf.Max(0f, after - y);
            else cap = d;
            return d;
        }

        static bool FindRoof(Spec s, Vector2 fp, out RoofBox r)
        {
            r = new RoofBox();
            Vector3 p;
            if (!FindApex(s, fp, out p) || p.y < 0.9f) return false;
            RidgeOf(ref p, fp, out r.LenX, out r.LenZ);
            r.P = p;
            float lx = fp.x * 0.5f + 0.12f, lz = fp.y * 0.5f + 0.12f;
            float cx0, cx1, cz0, cz1, fx0, fx1, fz0, fz1;
            r.X0 = p.x - Reach(p, -1f, 0f, lx + p.x, out cx0, out fx0);
            r.X1 = p.x + Reach(p, 1f, 0f, lx - p.x, out cx1, out fx1);
            r.Z0 = p.z - Reach(p, 0f, -1f, lz + p.z, out cz0, out fz0);
            r.Z1 = p.z + Reach(p, 0f, 1f, lz - p.z, out cz1, out fz1);
            r.CX0 = p.x - cx0; r.CX1 = p.x + cx1; r.CZ0 = p.z - cz0; r.CZ1 = p.z + cz1;
            bool stepX = fx0 >= 0f || fx1 >= 0f, stepZ = fz0 >= 0f || fz1 >= 0f;
            r.Stepped = stepX || stepZ;
            r.Pointed = Mathf.Max(r.LenX, r.LenZ) < 0.3f;
            r.AlongX = r.LenX >= r.LenZ;
            // A pointed cap on a lower roof: that roof's ridge runs the way it stays level.
            if (r.Pointed && r.Stepped)
                r.AlongX = stepX && (!stepZ || Mathf.Max(fx0, fx1) < Mathf.Max(fz0, fz1));
            return true;
        }

        // The roof read from the shared shape, where it sits once the people's proportions have moved the walls.
        static RoofBox Warped(RoofBox r)
        {
            var k = WarpPoint(new Vector3(1f, r.P.y * 0.8f, 1f));
            r.P = WarpPoint(r.P);
            r.LenX *= k.x; r.X0 *= k.x; r.X1 *= k.x; r.CX0 *= k.x; r.CX1 *= k.x;
            r.LenZ *= k.z; r.Z0 *= k.z; r.Z1 *= k.z; r.CZ0 *= k.z; r.CZ1 *= k.z;
            return r;
        }

        // A free back corner of a building with no roof to crown (a field, a yard), on whatever lies there.
        static Vector3 BackCorner(Vector2 fp, float keepX)
        {
            float x = Mathf.Min(fp.x * 0.36f, keepX), z = fp.y * 0.36f;
            if (body.HeightAt(-x, z) <= 0.35f) x = -x;
            return new Vector3(x, body.HeightAt(x, z), z);
        }

        // ---------------------------------------------------------------- the elf town

        /// <summary>Dresses the building in body (already in elf proportions) as an elf one; returns the height of its tip.</summary>
        static float ElfTown(Vector2 fp, float k, bool roofed, RoofBox r, float h, float plainTop)
        {
            // Nothing added may reach further sideways than the slim building itself does.
            float reach, wide;
            body.Extent(out reach, out wide);
            wide -= 0.03f;
            if (!roofed)
            {
                float tall = 1.3f * k;
                return Sapling(BackCorner(fp, wide - 0.24f * tall), tall);
            }
            var p = r.P;
            var dir = r.AlongX ? Vector3.right : Vector3.forward;
            float len = r.AlongX ? r.LenX : r.LenZ;

            // The spire: over a third of the building's height, a pale needle carrying a leaf blade.
            float spire = Mathf.Min(Mathf.Max(Mathf.Max(0.38f * h, 1.36f * plainTop - p.y), 0.9f * k), 0.8f * h);
            float foot = (r.Pointed ? 0.17f : 0.12f) * k;
            body.Block(p + Vector3.down * 0.05f, new Vector3(foot * 2.4f, 0.12f * k, foot * 2.4f), Swatch.Leaf, Swatch.Leaf);
            body.Cylinder(p + Vector3.up * 0.03f, foot, 0f, spire * 0.74f, 5, Swatch.Birch, Swatch.Birch, false);
            LeafBlade(p + Vector3.up * (spire * 0.54f), spire * 0.46f);
            if (!r.Pointed && len > 0.9f)
                for (int e = -1; e <= 1; e += 2)
                {
                    // A lesser point at each end of a long ridge, standing on the roof there.
                    var at = p + dir * (e * (len * 0.5f - 0.04f));
                    float on = body.HeightAt(at.x, at.z);
                    if (on > p.y - 0.4f && on < p.y) at.y = on;
                    body.Cylinder(at + Vector3.down * 0.02f, 0.07f * k, 0f, 0.5f * k, 4, Swatch.Leaf, Swatch.Leaf, false, 45f);
                }

            // Swept eaves: at each corner of the roof a green tip running on out and up.
            for (int c = 0; c < 4; c++)
            {
                float sx = c == 0 || c == 3 ? -1f : 1f, sz = c < 2 ? -1f : 1f;
                float x = (sx < 0f ? r.X0 : r.X1) - sx * 0.07f, z = (sz < 0f ? r.Z0 : r.Z1) - sz * 0.07f;
                float y = body.HeightAt(x, z);
                if (y < 0.5f || y > p.y) continue;
                var a = new Vector3(x, y - 0.02f, z);
                var b = a + new Vector3(sx, 0f, sz) * (0.07f + 0.19f * k) + Vector3.up * (0.3f * k);
                float keep = wide - 0.06f * k;
                a.x = Mathf.Clamp(a.x, -keep, keep);
                b.x = Mathf.Clamp(b.x, -keep, keep);
                body.Beam(a, b, 0.08f * k, Swatch.Leaf);
            }

            // Greenery climbing the left side of a walled building, from the ground to the eave and over it.
            if (fp.x >= 2f)
            {
                float z = Mathf.Lerp(r.Z0, r.Z1, 0.62f);
                float eave = body.HeightAt(r.X0 + 0.07f, z);
                if (eave < 0.5f) eave = p.y * 0.5f;
                float x = Mathf.Max(r.X0 + 0.08f, 0.26f * k - wide);
                body.Blob(new Vector3(x, 0.2f * k, z), new Vector3(0.2f, 0.26f, 0.24f) * k, 5, 3, Swatch.Leaf, 0.1f, 11);
                body.Blob(new Vector3(x + 0.03f, Mathf.Lerp(0.2f * k, eave, 0.5f), z + 0.1f * k), new Vector3(0.17f, 0.26f, 0.2f) * k, 5, 3, Swatch.Juniper, 0.1f, 12);
                body.Blob(new Vector3(x + 0.06f, eave, z - 0.05f * k), new Vector3(0.2f, 0.15f, 0.26f) * k, 5, 3, Swatch.Leaf, 0.1f, 13);
            }

            // A young tree in a birch tub at a free front corner of a full-sized building.
            if (fp.x >= 2f && fp.y >= 2f)
            {
                float tall = 0.95f * k;
                float x = Mathf.Min(fp.x * 0.5f - 0.26f, wide - 0.24f * tall), z = 0.26f - fp.y * 0.5f;
                if (body.HeightAt(x, z) > 0.3f) x = -x;
                if (body.HeightAt(x, z) <= 0.3f)
                {
                    var at = new Vector3(x, 0f, z);
                    body.Block(at, new Vector3(0.24f, 0.12f, 0.24f) * k, Swatch.Birch, Swatch.Leaf);
                    Sapling(at, tall);
                }
            }
            return p.y + spire;
        }

        // A leaf blade: two crossed green leaves standing on their point.
        static void LeafBlade(Vector3 at, float size)
        {
            float w = size * 0.3f;
            for (int i = 0; i < 2; i++)
            {
                body.Push(at, i * 90f);
                body.Quad(Vector3.zero, new Vector3(-w, size * 0.42f, 0f), new Vector3(0f, size, 0f), new Vector3(w, size * 0.42f, 0f), Swatch.Leaf, 0f, 1f, true);
                body.Pop();
            }
        }

        // A young tree: a birch stem under two leafy masses. Returns the height of its top.
        static float Sapling(Vector3 at, float tall)
        {
            body.Beam(at, at + Vector3.up * (tall * 0.5f), 0.07f * tall, Swatch.Birch);
            body.Blob(at + Vector3.up * (tall * 0.58f), new Vector3(0.24f, 0.26f, 0.24f) * tall, 5, 3, Swatch.Leaf, 0.12f, 5);
            body.Blob(at + Vector3.up * (tall * 0.86f), new Vector3(0.15f, 0.18f, 0.15f) * tall, 5, 3, Swatch.Juniper, 0.12f, 6);
            return at.y + tall * 1.04f;
        }

        // ---------------------------------------------------------------- the glacian town

        static readonly float[] snowX = new float[5], snowZ = new float[5];
        static readonly Vector3[] snowV = new Vector3[25];

        /// <summary>Dresses the building in body (already in glacian proportions) as a glacian one; returns the height of its tip.</summary>
        static float GlacianTown(Vector2 fp, float k, bool roofed, RoofBox r, float h, float plainTop)
        {
            float tall = Mathf.Max(0.3f * h, 0.5f * k);
            if (!roofed)
            {
                // A heap of snow in a back corner with the shards standing in it.
                var at = BackCorner(fp, fp.x * 0.36f);
                tall = Mathf.Max(tall, 0.95f * k);
                body.Blob(at, new Vector3(0.42f, 0.2f, 0.38f) * k, 6, 2, Swatch.Snow, 0.08f, 21);
                Shards(at + Vector3.up * (0.08f * k), tall, Vector3.right, Vector3.forward);
                return at.y + 0.08f * k + tall;
            }
            var p = r.P;
            // The shards stand over anything on the plain roof, a flagpole too.
            tall = Mathf.Clamp(plainTop + 0.2f - p.y, tall, tall * 1.8f);
            var dir = r.AlongX ? Vector3.right : Vector3.forward;
            var cross = r.AlongX ? Vector3.forward : Vector3.right;
            bool ridge = !r.Pointed;

            // Snow heaped on the roof round its top: along a ridge and out past its ends, half-way down the slopes, so
            // the roof's own colour still shows below it.
            float cx = r.CX1 - r.CX0, cz = r.CZ1 - r.CZ0;
            SnowSpan(snowX, p.x, r.CX0, r.CX1, ridge && r.AlongX, r.LenX >= cx * 0.6f);
            SnowSpan(snowZ, p.z, r.CZ0, r.CZ1, ridge && !r.AlongX, r.LenZ >= cz * 0.6f);
            for (int j = 0; j < 5; j++)
                for (int i = 0; i < 5; i++)
                {
                    float x = snowX[i], z = snowZ[j];
                    float ix = Mathf.Clamp(x, r.CX0 + 0.03f, r.CX1 - 0.03f), iz = Mathf.Clamp(z, r.CZ0 + 0.03f, r.CZ1 - 0.03f);
                    float y = Mathf.Min(body.HeightAt(ix, iz), p.y + 0.02f);
                    // A chimney through one slope: the snow lies as it does on the other.
                    float my = r.AlongX ? body.HeightAt(ix, 2f * p.z - iz) : body.HeightAt(2f * p.x - ix, iz);
                    if (my > 0.3f && my < y) y = my;
                    if (y < 0.3f) y = p.y - 0.4f;
                    if (ix != x || iz != z) y -= 0.05f;
                    float a = i * 0.5f - 1f, b = j * 0.5f - 1f;
                    snowV[j * 5 + i] = new Vector3(x, y + 0.04f + 0.17f * k * (1f - a * a) * (1f - b * b), z);
                }
            for (int j = 0; j < 4; j++)
                for (int i = 0; i < 4; i++)
                    body.Quad(snowV[j * 5 + i], snowV[(j + 1) * 5 + i], snowV[(j + 1) * 5 + i + 1], snowV[j * 5 + i + 1], Swatch.Snow);
            // Its edge, turned down onto the roof: front, right, back, left.
            for (int i = 0; i < 4; i++)
            {
                SnowEdge(snowV[i], snowV[i + 1]);
                SnowEdge(snowV[i * 5 + 4], snowV[(i + 1) * 5 + 4]);
                SnowEdge(snowV[20 + 4 - i], snowV[20 + 3 - i]);
                SnowEdge(snowV[(4 - i) * 5], snowV[(3 - i) * 5]);
            }

            // Snow rolled along the eaves, hanging out past the roof's edge: both eaves of a ridge roof, all four of a cap.
            // The lane towers (the only tall pointed roofs on a 2 x 2 plot) are round: a straight roll would hang in the air.
            bool round = r.Pointed && fp.x == 2f && p.y > 3.2f;
            if (!round && (r.AlongX || (r.Pointed && !r.Stepped)))
            {
                EaveRoll(new Vector3(r.X0, 0f, r.Z0), new Vector3(r.X1, 0f, r.Z0), Vector3.back, k, p.y);
                EaveRoll(new Vector3(r.X0, 0f, r.Z1), new Vector3(r.X1, 0f, r.Z1), Vector3.forward, k, p.y);
            }
            if (!round && (!r.AlongX || (r.Pointed && !r.Stepped)))
            {
                EaveRoll(new Vector3(r.X0, 0f, r.Z0), new Vector3(r.X0, 0f, r.Z1), Vector3.left, k, p.y);
                EaveRoll(new Vector3(r.X1, 0f, r.Z0), new Vector3(r.X1, 0f, r.Z1), Vector3.right, k, p.y);
            }
            // Under a cupola, snow along the lower ridge either side of it.
            if (r.Stepped)
                for (int e = -1; e <= 1; e += 2)
                {
                    float from = r.AlongX ? (e < 0 ? r.CX0 : r.CX1) : (e < 0 ? r.CZ0 : r.CZ1);
                    float to = r.AlongX ? (e < 0 ? r.X0 : r.X1) : (e < 0 ? r.Z0 : r.Z1);
                    if (Mathf.Abs(to - from) < 0.25f) continue;
                    var a = r.AlongX ? new Vector3(from + e * 0.02f, 0f, p.z) : new Vector3(p.x, 0f, from + e * 0.02f);
                    var b = r.AlongX ? new Vector3(to - e * 0.02f, 0f, p.z) : new Vector3(p.x, 0f, to - e * 0.02f);
                    float y = body.HeightAt((a.x + b.x) * 0.5f, (a.z + b.z) * 0.5f);
                    if (y < 0.5f || y > p.y) continue;
                    a.y = y - 0.04f; b.y = y - 0.04f;
                    body.Beam(a, b, 0.2f * k, Swatch.Snow);
                }

            // Icicles from the front edge.
            for (int i = 0; i < 4; i++)
            {
                float x = Mathf.Lerp(r.X0, r.X1, 0.16f + i * 0.23f);
                float y = body.HeightAt(x, r.Z0 + 0.07f) - 0.02f;
                if (y < 0.5f) continue;
                float drop = Mathf.Min((i == 1 ? 0.46f : i == 3 ? 0.38f : i == 0 ? 0.3f : 0.26f) * k, y - 0.25f);
                body.Cylinder(new Vector3(x, y - drop, r.Z0 - 0.02f), 0f, 0.06f * k, drop, 4, Swatch.SkinGlacian, Swatch.SkinGlacian, false, 45f);
            }

            // A snowdrift blown against the left side of a walled building, lying out from the wall to the ground.
            if (fp.x >= 2f)
            {
                float inner = r.X0 + 0.18f, outer = Mathf.Max(r.X0 - 0.5f * k, -fp.x * 0.5f - 0.06f);
                float za = Mathf.Lerp(r.Z0, r.Z1, 0.15f), zb = Mathf.Lerp(r.Z0, r.Z1, 0.85f);
                if (inner - outer > 0.2f && zb - za > 0.5f)
                {
                    float up = 0.5f * k;
                    var q = new Vector3[8];
                    q[0] = new Vector3(outer, 0f, za); q[1] = new Vector3(inner, 0f, za);
                    q[2] = new Vector3(inner, 0f, zb); q[3] = new Vector3(outer, 0f, zb);
                    q[4] = new Vector3(outer, 0.03f, za + 0.12f); q[5] = new Vector3(inner, up, za + 0.18f);
                    q[6] = new Vector3(inner, up, zb - 0.18f); q[7] = new Vector3(outer, 0.03f, zb - 0.12f);
                    body.Hexa(q, Swatch.Snow, Swatch.Snow);
                }
            }

            // The shards, standing in the snow on the roof's top.
            var base0 = p + Vector3.up * (0.08f * k);
            Shards(base0, tall, dir, cross);
            return base0.y + tall;
        }

        // Five places across the snow on one axis of the roof (from lo to hi, the top at mid): the whole length of a
        // ridge and a little past its ends, most of a flat top, the upper half of a slope.
        static void SnowSpan(float[] at, float mid, float lo, float hi, bool alongRidge, bool flat)
        {
            float span = hi - lo, a, b;
            if (alongRidge) { float over = Mathf.Max(0.05f, span * 0.04f); a = lo - over; b = hi + over; }
            else if (flat) { a = lo + span * 0.07f; b = hi - span * 0.07f; }
            else { a = Mathf.Max(lo, mid - span * 0.27f); b = Mathf.Min(hi, mid + span * 0.27f); }
            for (int i = 0; i < 5; i++) at[i] = Mathf.Lerp(a, b, i * 0.25f);
        }

        // One piece of the snow's edge, from a to b going round the heap anticlockwise seen from above, facing outward.
        static void SnowEdge(Vector3 a, Vector3 b)
        {
            body.Quad(a + Vector3.down * 0.09f, a, b, b + Vector3.down * 0.09f, Swatch.Snow, 0f, 0.4f);
        }

        // A roll of snow along one eave of the roof (from a to b, y unset), hanging outward past the edge.
        static void EaveRoll(Vector3 a, Vector3 b, Vector3 outward, float k, float top)
        {
            var mid = (a + b) * 0.5f - outward * 0.07f;
            float y = body.HeightAt(mid.x, mid.z);
            // A flag or a chimney over the middle of the eave: look to either side of it.
            if (y > top - 0.02f) y = body.HeightAt(Mathf.Lerp(a.x, b.x, 0.3f) - outward.x * 0.07f, Mathf.Lerp(a.z, b.z, 0.3f) - outward.z * 0.07f);
            if (y < 0.5f || y > top || (b - a).sqrMagnitude < 0.09f) return;
            var along = (b - a).normalized * 0.03f;
            var lift = outward * 0.05f + Vector3.up * (y - 0.03f);
            body.Beam(a - along + lift, b + along + lift, 0.14f * k, Swatch.Snow);
        }

        // A cluster of five ice shards: the tallest upright, four lesser ones leaning out along and across the ridge.
        static void Shards(Vector3 at, float tall, Vector3 dir, Vector3 cross)
        {
            Crystal(at + Vector3.down * 0.05f, tall + 0.05f, dir, 0f);
            Crystal(at + dir * (0.1f * tall) + Vector3.down * 0.06f, tall * 0.68f, dir, 28f);
            Crystal(at - dir * (0.1f * tall) + Vector3.down * 0.06f, tall * 0.55f, -dir, 34f);
            Crystal(at + cross * (0.09f * tall) + Vector3.down * 0.06f, tall * 0.6f, cross, 24f);
            Crystal(at - cross * (0.09f * tall) + Vector3.down * 0.06f, tall * 0.42f, -cross, 40f);
        }

        // An ice shard: four-sided, pointed at both ends, leaning by tilt degrees towards lean.
        static void Crystal(Vector3 at, float tall, Vector3 lean, float tilt)
        {
            float r = tall * 0.17f, rad = tilt * Mathf.Deg2Rad;
            var axis = Vector3.up * Mathf.Cos(rad) + lean * Mathf.Sin(rad);
            body.Push(Matrix4x4.TRS(at, Quaternion.FromToRotation(Vector3.up, axis), Vector3.one));
            body.Cylinder(Vector3.zero, r * 0.3f, r, tall * 0.3f, 4, Swatch.SkinGlacian, Swatch.SkinGlacian, false, 45f);
            body.Cylinder(Vector3.up * (tall * 0.3f), r, 0f, tall * 0.7f, 4, Swatch.SkinGlacian, Swatch.SkinGlacian, false, 45f);
            body.Pop();
        }
    }
}
