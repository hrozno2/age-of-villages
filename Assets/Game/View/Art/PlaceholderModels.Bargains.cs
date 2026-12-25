using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Hag Covens: their Ledger House, and the look their whole town and people take. A hag town is every shared building
    /// in bog-dark boards, crooked (it leans one way and back again as it rises) and up on stilts over black water; a
    /// bent chimney-stack of a hat stands on its roof, a lantern with a green flame hangs from it, and the three tied
    /// loops are nailed over the front. Its people are grey-green, stooped under a shawl and a pale bonnet.
    /// </summary>
    public static partial class PlaceholderModels
    {
        static Swatch[] hagRemap;

        // Bog-dark timber, moss on every roof that is not the side's colour, pale bone trim.
        static Swatch[] HagRemap()
        {
            return hagRemap ?? (hagRemap = MakeRemap(
                Swatch.Weathered, Swatch.TimberDark, Swatch.Timber, Swatch.Bark, Swatch.Plank, Swatch.HorseDark, Swatch.Adobe, Swatch.TimberDark,
                Swatch.Brick, Swatch.RockDark, Swatch.Stone, Swatch.Bark, Swatch.Shingle, Swatch.Pine, Swatch.Paint, Swatch.Juniper,
                Swatch.Canvas, Swatch.Duster, Swatch.Hay, Swatch.Juniper));
        }

        // How far a hag building stands off the ground: a walled one is on stilts, a field or a yard is not.
        static float HagStilts(float height) { return height >= 1.2f ? 0.3f : 0f; }

        // Narrow, drawn up, leaning out and back as it rises.
        static Vector3 HagWarp(Vector3 p, float height)
        {
            float t = height > 0f ? Mathf.Clamp(p.y / height, 0f, 1.2f) : 0f;
            float lean = 0.13f * height * Mathf.Sin(t * 2.6f) * (height >= 1.2f ? 0.5f : 0f);
            return new Vector3(p.x * 0.93f + lean, p.y * 1.01f + HagStilts(height), p.z * 0.93f);
        }

        // What a hag building stands on, a field and a yard too: all but the lowest are lifted off the ground.
        static void HagStand(Vector2 fp, float k, float stilts)
        {
            if (stilts <= 0f) return;
            // Black water under the floor, and the stilts, none of them quite straight.
            float w = fp.x * 0.43f, d = fp.y * 0.43f;
            body.Cylinder(Vector3.up * 0.005f, Mathf.Min(fp.x, fp.y) * 0.5f, Mathf.Min(fp.x, fp.y) * 0.47f, 0.02f, 9, Swatch.BogWater, Swatch.BogWater);
            for (int i = 0; i < 4; i++)
            {
                float sx = i == 0 || i == 3 ? -1f : 1f, sz = i < 2 ? -1f : 1f;
                body.Beam(new Vector3(sx * (w + 0.04f), 0f, sz * (d + 0.04f)), new Vector3(sx * w * 0.86f, stilts + 0.08f, sz * d * 0.86f), 0.1f * k, Swatch.Bark);
            }
            // Steps up to the door.
            for (int i = 0; i < 3; i++)
                body.Block(new Vector3(-0.12f, stilts * (0.28f + 0.24f * i), -fp.y * 0.5f + 0.02f + 0.07f * i), new Vector3(0.42f, 0.035f, 0.1f), Swatch.HorseDark, Swatch.HorseDark);
        }

        /// <summary>Dresses the building in body (already in hag proportions) as a hag one; returns the height of its tip.</summary>
        static float HagTown(Vector2 fp, float k, bool roofed, RoofBox r, float stilts)
        {
            HagStand(fp, k, stilts);
            if (!roofed)
            {
                // A crooked post with the lantern on it, in a back corner.
                var at = BackCorner(fp, fp.x * 0.36f);
                var mid = at + new Vector3(0.1f, 0.5f, 0f) * k;
                var top = at + new Vector3(-0.04f, 1.0f, -0.04f) * k;
                body.Beam(at, mid, 0.09f * k, Swatch.Bark);
                body.Beam(mid, top, 0.07f * k, Swatch.Bark);
                HagLantern(top, new Vector3(0.22f, 0.04f, -0.06f) * k, k);
                return top.y;
            }
            var p = r.P;
            // The bent hat of a chimney: wide at the brim, kinked half-way.
            float tall = 0.85f * k, foot = (r.Pointed ? 0.2f : 0.26f) * k;
            // Where the top is a flag's pole the hat goes over it, down on the roof.
            float on = Mathf.Max(Mathf.Max(body.HeightAt(p.x + foot, p.z), body.HeightAt(p.x - foot, p.z)), Mathf.Max(body.HeightAt(p.x, p.z + foot), body.HeightAt(p.x, p.z - foot)));
            if (on > 0.5f && p.y - on > foot * 1.6f) p.y = on + foot * 0.5f;
            var a = p + Vector3.down * 0.05f;
            var knee = new Vector3(0.1f, 0.55f, 0.05f) * tall;
            body.Cylinder(a, foot * 1.5f, foot * 1.35f, 0.07f * k, 7, Swatch.FeltBlack, Swatch.FeltBlack);
            body.Push(Matrix4x4.TRS(a + Vector3.up * 0.06f * k, Quaternion.FromToRotation(Vector3.up, knee), Vector3.one));
            body.Cylinder(Vector3.zero, foot, foot * 0.55f, knee.magnitude, 6, Swatch.TimberDark, Swatch.TimberDark, false);
            body.Pop();
            var b = a + Vector3.up * 0.04f * k + knee;
            body.Push(Matrix4x4.TRS(b, Quaternion.FromToRotation(Vector3.up, new Vector3(-0.62f, 0.8f, 0f)), Vector3.one));
            body.Cylinder(Vector3.zero, foot * 0.55f, 0f, tall * 0.62f, 6, Swatch.TimberDark, Swatch.TimberDark, false);
            body.Pop();
            HagLantern(b + new Vector3(-0.34f, 0.42f, 0f) * tall * 0.9f, new Vector3(-0.06f, 0.02f, -0.05f) * k, k);

            // Moss hanging over the front eave, and the covens' mark on the front: three loops tied in a row.
            float z = r.Z0 - 0.03f, eave = body.HeightAt(Mathf.Lerp(r.X0, r.X1, 0.5f), r.Z0 + 0.07f);
            if (eave >= 0.7f && fp.x >= 2f)
            {
                for (int i = 0; i < 4; i++)
                {
                    float x = Mathf.Lerp(r.X0, r.X1, 0.12f + i * 0.25f), drop = (i % 2 == 0 ? 0.26f : 0.17f) * k;
                    float from = body.HeightAt(x, r.Z0 + 0.07f) - 0.02f; // under the roof just there, a gable's slope too
                    if (from < 0.5f) continue;
                    body.Quad(new Vector3(x - 0.07f * k, from, z), new Vector3(x + 0.07f * k, from, z), new Vector3(x + 0.02f, from - drop, z), new Vector3(x - 0.02f, from - drop, z), Swatch.Juniper, 0f, 1f, true);
                }
                ThreeLoops(body, new Vector3(Mathf.Lerp(r.X0, r.X1, 0.5f), eave + 0.02f, z - 0.05f), 0.1f * k, Swatch.HagGlow);
            }
            return p.y + tall * 1.3f;
        }

        // A lantern on a short arm: an iron cap over a green flame.
        static void HagLantern(Vector3 from, Vector3 arm, float k)
        {
            var at = from + arm;
            body.Beam(from, at, 0.03f * k, Swatch.Iron);
            body.Beam(at, at + Vector3.down * (0.08f * k), 0.015f, Swatch.Iron);
            body.Cylinder(at + Vector3.down * (0.12f * k), 0.085f * k, 0.02f * k, 0.06f * k, 5, Swatch.Iron, Swatch.Iron);
            body.Cylinder(at + Vector3.down * (0.29f * k), 0.05f * k, 0.075f * k, 0.17f * k, 5, Swatch.HagGlow, Swatch.HagGlow);
        }

        // The mark of the three tied loops, facing -z: three square rings in a row with a knot between each two.
        static void ThreeLoops(MeshKit kit, Vector3 c, float r, Swatch s)
        {
            for (int i = -1; i <= 1; i++)
            {
                var o = c + Vector3.right * (i * r * 2.1f);
                for (int e = 0; e < 4; e++)
                {
                    var u = e == 0 ? Vector3.up : e == 1 ? Vector3.right : e == 2 ? Vector3.down : Vector3.left;
                    var v = e == 0 ? Vector3.right : e == 1 ? Vector3.down : e == 2 ? Vector3.left : Vector3.up;
                    kit.Quad(o + u * r, o + v * r, o + v * r * 0.6f, o + u * r * 0.6f, s, 0f, 1f, true);
                }
            }
        }

        // The Ledger House: a tall narrow counting-house under a steep roof, one crooked upper storey hanging out over the
        // porch, the great book open on its stand by the door with a lantern over it, and pages pinned along the wall.
        static void LedgerHouse(Spec s, Swatch team, Swatch roof)
        {
            Foundation(1.6f, 1.6f);
            const float b = 0.1f;
            body.Block(new Vector3(0.1f, b, 0.25f), new Vector3(1.15f, 0.85f, 1.0f), Swatch.TimberDark, Swatch.TimberDark);
            body.Block(new Vector3(0.1f, b + 0.85f, 0.12f), new Vector3(1.3f, 0.75f, 1.25f), Swatch.Bark, Swatch.Bark);
            body.Gable(new Vector3(0.1f, b + 1.6f, 0.12f), 1.3f, 1.25f, 1.0f, 0.12f, roof, Swatch.TimberDark, true);
            body.Beam(new Vector3(-0.45f, b, -0.45f), new Vector3(-0.5f, b + 0.86f, -0.46f), 0.08f, Swatch.Bark);
            body.Beam(new Vector3(0.65f, b, -0.45f), new Vector3(0.7f, b + 0.86f, -0.46f), 0.08f, Swatch.Bark);
            Opening(0.28f, b, -0.26f, 0.34f, 0.62f, Swatch.FeltBlack, Swatch.Juniper);
            Opening(-0.18f, b + 1.1f, -0.52f, 0.24f, 0.32f);
            Opening(0.42f, b + 1.1f, -0.52f, 0.24f, 0.32f);
            body.Block(new Vector3(0.1f, b + 0.83f, -0.53f), new Vector3(1.36f, 0.06f, 0.05f), team, team);
            // The book on its stand.
            body.Beam(new Vector3(-0.42f, 0f, -0.7f), new Vector3(-0.42f, 0.42f, -0.7f), 0.09f, Swatch.Bark);
            for (int side = -1; side <= 1; side += 2)
            {
                var spine = new Vector3(-0.42f, 0.44f, -0.72f);
                var outer = spine + new Vector3(side * 0.26f, 0.08f, 0f);
                var up = new Vector3(0f, 0.16f, 0.26f);
                body.Quad(spine - up * 0.5f, outer - up * 0.5f, outer + up * 0.5f, spine + up * 0.5f, Swatch.Canvas, 0f, 1f, true);
                var lift = new Vector3(0f, 0.012f, -0.006f);
                for (int l = 0; l < 3; l++)
                {
                    var q = Vector3.Lerp(spine, outer, 0.18f) + up * (0.26f - l * 0.24f) + lift;
                    var e = Vector3.Lerp(spine, outer, 0.84f) + up * (0.26f - l * 0.24f) + lift;
                    body.Beam(q, e, 0.012f, Swatch.FeltBlack);
                }
            }
            // Signed pages pinned along the left wall.
            for (int i = 0; i < 3; i++)
                body.Quad(new Vector3(-0.49f, b + 0.36f + 0.05f * (i % 2), -0.1f + i * 0.28f), new Vector3(-0.49f, b + 0.36f + 0.05f * (i % 2), 0.08f + i * 0.28f),
                    new Vector3(-0.49f, b + 0.62f + 0.05f * (i % 2), 0.08f + i * 0.28f), new Vector3(-0.49f, b + 0.62f + 0.05f * (i % 2), -0.1f + i * 0.28f), Swatch.Canvas, 0f, 1f, true);
            FlagPole(s, new Vector3(0.75f, b + 1.6f, 0.75f), 0.6f);
        }

        // The one thing a hag's head carries, under whatever hat she has: a bone-pale bonnet behind the head, its two
        // lappets down the sides of the face and tied in a bow under the chin, a long nose, and a shawl over the shoulders.
        static void HagHead(float y, float r)
        {
            f.Beam(new Vector3(0, y - r * 0.05f, r * 0.85f), new Vector3(0, y - r * 0.5f, r * 1.7f), r * 0.3f, skinNow);
            f.Blob(new Vector3(0, y - r * 0.05f, -r * 0.42f), new Vector3(r * 1.28f, r * 1.1f, r * 1.0f), 7, 4, Swatch.Canvas);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Beam(new Vector3(side * r * 1.1f, y + r * 0.5f, r * 0.3f), new Vector3(side * r * 0.95f, y - r * 0.75f, r * 0.5f), r * 0.42f, Swatch.Canvas);
                f.Beam(new Vector3(side * r * 0.95f, y - r * 0.7f, r * 0.5f), new Vector3(side * r * 0.1f, y - r * 1.15f, r * 1.05f), r * 0.3f, Swatch.Canvas);
                f.Beam(new Vector3(side * r * 0.1f, y - r * 1.15f, r * 1.1f), new Vector3(side * r * 0.7f, y - r * 1.5f, r * 1.2f), r * 0.28f, Swatch.Canvas);
            }
            f.Taper(new Vector3(0, y - r * 2.35f, -r * 0.1f), new Vector2(r * 4.7f, r * 3.7f), new Vector2(r * 1.8f, r * 1.8f), r * 1.35f, Swatch.HagShawl, Swatch.HagShawl);
        }
    }
}
