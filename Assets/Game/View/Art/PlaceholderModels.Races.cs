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
    //   elf     tall and slim with steeper roofs; pale wood, green trim and roofs; a slender spire with a leaf finial.
    //   glacian blocky stone with lowered roofs; ice-blue trim; stepped snow slabs on the roof and a frost crystal.
    public static partial class PlaceholderModels
    {
        /// <summary>The people whose look this owner's buildings take: "orc", "elf", "glacian", or empty for the human town.</summary>
        public static string BuildingRace(int owner)
        {
            var r = RaceOf(owner);
            return r == "orc" || r == "elf" || r == "glacian" ? r : "";
        }

        // Wall and gate pieces must meet their neighbours edge to edge, so they keep the shared shape.
        static bool RaceLooks(string id) { return id != "wall" && id != "gate"; }

        // The cache key's race part: empty for the human town, so those keys (and meshes) are the ones from before.
        static string RaceKey(int owner)
        {
            var r = BuildingRace(owner);
            return r.Length == 0 ? "" : ":" + r;
        }

        static Swatch[] orcRemap, elfRemap, glacianRemap;

        static Swatch[] RaceRemap(string race)
        {
            switch (race)
            {
                case "orc":
                    // Dark heavy timber, rust-red fronts and trim, hide roofs, ochre cloth.
                    return orcRemap ?? (orcRemap = MakeRemap(
                        Swatch.Weathered, Swatch.TimberDark, Swatch.Plank, Swatch.Timber, Swatch.Paint, Swatch.Copper,
                        Swatch.Shingle, Swatch.Leather, Swatch.Stone, Swatch.RockDark, Swatch.Adobe, Swatch.Mesa,
                        Swatch.Brick, Swatch.Mesa, Swatch.Canvas, Swatch.Hay, Swatch.Brass, Swatch.Copper));
                case "elf":
                    // Pale wood, soft green trim and fronts, deep green roofs.
                    return elfRemap ?? (elfRemap = MakeRemap(
                        Swatch.Timber, Swatch.Plank, Swatch.TimberDark, Swatch.Timber, Swatch.Plank, Swatch.Canvas,
                        Swatch.Paint, Swatch.Juniper, Swatch.Shingle, Swatch.Pine, Swatch.Stone, Swatch.Rock,
                        Swatch.Adobe, Swatch.Canvas, Swatch.Brick, Swatch.MesaLight));
                case "glacian":
                    // Stone for every wall and board, ice-blue trim and fronts.
                    return glacianRemap ?? (glacianRemap = MakeRemap(
                        Swatch.Weathered, Swatch.Stone, Swatch.Timber, Swatch.RockDark, Swatch.TimberDark, Swatch.RockDark,
                        Swatch.Plank, Swatch.Rock, Swatch.Adobe, Swatch.Stone, Swatch.Brick, Swatch.Rock,
                        Swatch.Shingle, Swatch.RockDark, Swatch.Paint, Swatch.SkinGlacian));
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
                    return new Vector3(p.x * k, p.y * 0.86f, p.z * k);
                }
                case "elf":
                {
                    // Slim and tall, and the upper half (the roofs, the towers) drawn out further: steeper points.
                    float y = p.y * 1.06f + Mathf.Max(0f, p.y - warpHeight * 0.5f) * 0.24f;
                    return new Vector3(p.x * 0.92f, y, p.z * 0.92f);
                }
                case "glacian":
                {
                    // Blocky: full-height walls under roofs pressed lower and flatter.
                    float y0 = warpHeight * 0.65f;
                    return new Vector3(p.x, p.y <= y0 ? p.y : y0 + (p.y - y0) * 0.75f, p.z);
                }
                default:
                    return p;
            }
        }

        static void WarpList(List<Vector3> list)
        {
            for (int i = 0; i < list.Count; i++) list[i] = WarpPoint(list[i]);
        }

        static void WarpList(List<LivePart> list)
        {
            for (int i = 0; i < list.Count; i++) { var p = list[i]; p.Pivot = WarpPoint(p.Pivot); list[i] = p; }
        }

        /// <summary>
        /// Gives the building being built (in body, glow and lit, with its spec and live parts) this people's look:
        /// its proportions and its crown. Ends the material repaint. With no race it only does the last.
        /// </summary>
        static void RaceLook(Spec s, string race, Vector2 fp, ref float h)
        {
            body.Remap = null;
            if (string.IsNullOrEmpty(race)) return;
            warpRace = race;
            warpHeight = h;
            System.Func<Vector3, Vector3> warp = WarpPoint;
            body.Warp(warp);
            glow.Warp(warp);
            lit.Warp(warp);
            // The moving parts keep their own shape (a blade, a gun, a sign) and move with the walls they hang on.
            for (int i = 0; i < s.Spinners.Count; i++) { var sp = s.Spinners[i]; sp.Position = WarpPoint(sp.Position); s.Spinners[i] = sp; }
            for (int i = 0; i < s.Flaps.Count; i++) { var f = s.Flaps[i]; f.Pivot = WarpPoint(f.Pivot); s.Flaps[i] = f; }
            WarpList(s.Flags);
            WarpList(s.Smoke);
            WarpList(life.Swings);
            WarpList(life.Rockers);
            WarpList(life.Heads);
            if (life.HasTurret) life.Turret.Pivot = WarpPoint(life.Turret.Pivot);
            WarpList(life.Forges);
            WarpList(life.Sparks);
            WarpList(life.Lamps);
            h = WarpPoint(new Vector3(0f, h, 0f)).y;
            float top = RaceCrown(s, race, fp);
            if (top - 0.15f > h) h = top - 0.15f;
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
            if (cy >= p.y - 0.1f) p = new Vector3(cx, Mathf.Max(cy, p.y - drop), cz);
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
                case "orc":
                    body.Beam(at, at + Vector3.up * (0.85f * k), 0.09f * k, Swatch.TimberDark);
                    body.Block(at + Vector3.up * (0.5f * k), new Vector3(0.16f, 0.07f, 0.16f) * k, Swatch.Copper);
                    return at + Vector3.up * (0.85f * k);
                case "elf":
                    body.Cylinder(at, 0.05f * k, 0.035f * k, 0.8f * k, 5, Swatch.Canvas, Swatch.Canvas);
                    return at + Vector3.up * (0.8f * k);
                default:
                    body.Block(at, new Vector3(0.26f * k, 0.42f * k, 0.26f * k), Swatch.Rock, Swatch.RockDark);
                    return at + Vector3.up * (0.42f * k);
            }
        }

        /// <summary>Sets the people's crown on the building in body; returns the height of its tip.</summary>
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
                case "elf":
                {
                    float spire = 0.7f * k;
                    body.Block(p + Vector3.down * 0.04f, new Vector3(0.16f, 0.1f, 0.16f) * k, Swatch.Canvas, Swatch.Canvas);
                    body.Cylinder(p + Vector3.up * (0.04f * k), 0.065f * k, 0f, spire, 5, Swatch.Canvas, Swatch.Canvas, false);
                    Leaf(p + Vector3.up * (spire - 0.04f * k), 0.32f * k);
                    if (len > 0.9f)
                    {
                        // A lesser point at each end of a long ridge.
                        body.Cylinder(p + dir * half + Vector3.down * 0.02f, 0.04f * k, 0f, 0.34f * k, 4, Swatch.Cactus, Swatch.Cactus, false, 45f);
                        body.Cylinder(p - dir * half + Vector3.down * 0.02f, 0.04f * k, 0f, 0.34f * k, 4, Swatch.Cactus, Swatch.Cactus, false, 45f);
                    }
                    return p.y + spire + 0.28f * k;
                }
                default:
                {
                    // Snow in steps: a wide slab lying lower on the roof, a narrower one over the ridge, the crystal on top.
                    float wx = Mathf.Clamp(lenX, 0.25f * k, fp.x * 0.8f) + 0.12f, wz = Mathf.Clamp(lenZ, 0.25f * k, fp.y * 0.8f) + 0.12f;
                    if (roof)
                    {
                        float off = (alongX ? wz : wx) * 0.5f + 0.1f;
                        var a = p + cross * off; var b = p - cross * off;
                        float low = Mathf.Min(body.HeightAt(a.x, a.z), body.HeightAt(b.x, b.z));
                        if (low > p.y - 0.5f && low < p.y - 0.03f)
                            body.Block(new Vector3(p.x, low - 0.01f, p.z), new Vector3(wx + (alongX ? 0f : 0.44f), 0.07f, wz + (alongX ? 0.44f : 0f)), Swatch.Paint, Swatch.Paint);
                        body.Block(new Vector3(p.x, p.y - 0.05f, p.z), new Vector3(wx, 0.08f, wz), Swatch.Paint, Swatch.Paint);
                    }
                    var foot = p + Vector3.up * 0.02f;
                    float tall = 0.5f * k;
                    Crystal(foot, tall, 0f);
                    Crystal(foot + dir * (0.07f * k), tall * 0.55f, -38f);
                    Crystal(foot - dir * (0.07f * k), tall * 0.45f, 34f);
                    return foot.y + tall;
                }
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

        // A leaf-shaped finial: two crossed green blades standing on a point.
        static void Leaf(Vector3 at, float size)
        {
            float w = size * 0.24f;
            for (int i = 0; i < 2; i++)
            {
                body.Push(at, i * 90f);
                body.Quad(Vector3.zero, new Vector3(-w, size * 0.42f, 0f), new Vector3(0f, size, 0f), new Vector3(w, size * 0.42f, 0f), Swatch.Cactus, 0f, 1f, true);
                body.Pop();
            }
        }

        // A frost crystal: a four-sided shard pointed at both ends, leaning by tilt degrees.
        static void Crystal(Vector3 at, float tall, float tilt)
        {
            float r = tall * 0.2f;
            body.Push(Matrix4x4.TRS(at, Quaternion.Euler(0f, 0f, tilt), Vector3.one));
            body.Cylinder(Vector3.zero, r * 0.25f, r, tall * 0.32f, 4, Swatch.SkinGlacian, Swatch.SkinGlacian, false, 45f);
            body.Cylinder(Vector3.up * (tall * 0.32f), r, 0f, tall * 0.68f, 4, Swatch.SkinGlacian, Swatch.SkinGlacian, false, 45f);
            body.Pop();
        }
    }
}
