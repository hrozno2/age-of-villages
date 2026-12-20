using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Map looks round: the landmark set pieces, one or two per skirmish map (a water tower and corral, a hanging
    /// tree, a ruined mission, a lighthouse, a smoking cone, a frozen waterfall and the rest). Scenery only: they are
    /// written into the prop meshes, carry no collider and stand where <see cref="MapLandmarks"/> puts them.
    /// </summary>
    public static partial class PlaceholderModels
    {
        /// <summary>A railroad water tower: a hooped timber tank under a shingle cone on four braced legs, with its spout.</summary>
        public static void WaterTower(MeshKit k, Vector3 at, float yaw, int seed)
        {
            k.Push(at, yaw, 1f);
            const float deck = 2.3f, foot = 0.95f, head = 0.7f;
            for (int i = 0; i < 4; i++)
            {
                float a = (i * 90f + 45f) * Mathf.Deg2Rad, a2 = a + Mathf.PI * 0.5f;
                var b = new Vector3(Mathf.Cos(a) * foot, 0, Mathf.Sin(a) * foot); var t = new Vector3(Mathf.Cos(a) * head, deck, Mathf.Sin(a) * head);
                var b2 = new Vector3(Mathf.Cos(a2) * foot, 0, Mathf.Sin(a2) * foot); var t2 = new Vector3(Mathf.Cos(a2) * head, deck, Mathf.Sin(a2) * head);
                k.Beam(b, t, 0.13f, Swatch.TimberDark);
                k.Beam(Vector3.Lerp(b, t, 0.08f), Vector3.Lerp(b2, t2, 0.9f), 0.05f, Swatch.Timber);
                k.Beam(Vector3.Lerp(b, t, 0.5f), Vector3.Lerp(b2, t2, 0.5f), 0.06f, Swatch.TimberDark);
            }
            k.Cylinder(new Vector3(0, deck, 0), 1.12f, 1.12f, 0.1f, 10, Swatch.TimberDark, Swatch.Plank);
            k.Cylinder(new Vector3(0, deck + 0.1f, 0), 0.95f, 1.02f, 1.35f, 12, Swatch.Timber, Swatch.Timber, false);
            for (int i = 0; i < 3; i++)
                k.Cylinder(new Vector3(0, deck + 0.3f + i * 0.45f, 0), 1.0f + i * 0.02f, 1.0f + i * 0.02f, 0.06f, 12, Swatch.Iron, Swatch.Iron, false);
            k.Cylinder(new Vector3(0, deck + 1.45f, 0), 1.16f, 0.06f, 0.7f, 12, Swatch.Shingle, Swatch.Shingle, false);
            k.Blob(new Vector3(0, deck + 2.18f, 0), new Vector3(0.07f, 0.07f, 0.07f), 5, 2, Swatch.Brass);
            // The spout, swung out over where the track would be, and the ladder.
            k.Beam(new Vector3(0.9f, deck + 0.3f, 0), new Vector3(1.9f, deck - 0.45f, 0), 0.12f, Swatch.Iron);
            k.Beam(new Vector3(0.95f, deck + 1.2f, 0), new Vector3(1.85f, deck - 0.4f, 0), 0.02f, Swatch.Canvas);
            for (int side = -1; side <= 1; side += 2)
                k.Beam(new Vector3(side * 0.16f, 0, -0.98f), new Vector3(side * 0.16f, deck + 1.3f, -1.04f), 0.035f, Swatch.Weathered);
            for (int r = 0; r < 9; r++)
                k.Beam(new Vector3(-0.16f, 0.3f + r * 0.38f, -0.99f - r * 0.006f), new Vector3(0.16f, 0.3f + r * 0.38f, -0.99f - r * 0.006f), 0.028f, Swatch.Weathered);
            k.Pop();
        }

        /// <summary>
        /// A stock corral gone to ruin: a ring of post-and-rail fence with whole sides down (so nothing reads as a
        /// wall), a trough, a hitching rail and a stack of hay.
        /// </summary>
        public static void Corral(MeshKit k, Vector3 at, float yaw, float radius, int seed)
        {
            k.Push(at, yaw, 1f);
            const int sides = 10;
            for (int i = 0; i < sides; i++)
            {
                // Three runs in ten are open or fallen: the gate and two breaks.
                if (i == 0 || i == 4 || i == 7) continue;
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                FenceRun(k, new Vector3(Mathf.Cos(a0) * radius, 0, Mathf.Sin(a0) * radius), new Vector3(Mathf.Cos(a1) * radius, 0, Mathf.Sin(a1) * radius), seed + i);
            }
            // Gate posts with a high lintel and a skull.
            float g0 = 0f, g1 = Mathf.PI * 2f / sides;
            var p0 = new Vector3(Mathf.Cos(g0) * radius, 0, Mathf.Sin(g0) * radius); var p1 = new Vector3(Mathf.Cos(g1) * radius, 0, Mathf.Sin(g1) * radius);
            k.Beam(p0, p0 + Vector3.up * 1.9f, 0.12f, Swatch.TimberDark);
            k.Beam(p1, p1 + Vector3.up * 1.9f, 0.12f, Swatch.TimberDark);
            k.Beam(p0 + Vector3.up * 1.8f, p1 + Vector3.up * 1.8f, 0.1f, Swatch.Timber);
            Skull(k, (p0 + p1) * 0.5f + Vector3.up * 1.88f, yaw + 90f, 1.4f);
            // Inside: a trough, a hay stack, a snubbing post.
            k.Block(new Vector3(-radius * 0.4f, 0, radius * 0.3f), new Vector3(1.3f, 0.3f, 0.42f), Swatch.Timber, Swatch.IceDark);
            HayBale(k, new Vector3(radius * 0.25f, 0, -radius * 0.45f), 30f, 1.2f, seed);
            HayBale(k, new Vector3(radius * 0.45f, 0, -radius * 0.2f), 100f, 1.1f, seed + 1);
            k.Beam(Vector3.zero, new Vector3(0, 1.1f, 0), 0.14f, Swatch.TimberDark);
            k.Pop();
        }

        /// <summary>
        /// The hanging tree: a great dead oak, one limb reaching out level with a frayed rope left on it, crows in
        /// the top, and a few graves at its foot.
        /// </summary>
        public static void GallowsTree(MeshKit k, Vector3 at, float yaw, int seed)
        {
            k.Push(at, yaw, 1f);
            k.Cylinder(Vector3.zero, 0.5f, 0.3f, 1.5f, 8, Swatch.Bark, Swatch.Bark, false);
            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.26f;
                k.Beam(new Vector3(Mathf.Cos(a) * 0.3f, 0.25f, Mathf.Sin(a) * 0.3f), new Vector3(Mathf.Cos(a) * 0.95f, -0.05f, Mathf.Sin(a) * 0.95f), 0.16f, Swatch.Bark);
            }
            var crown = new Vector3(0.1f, 2.5f, 0.05f);
            k.Beam(new Vector3(0, 1.4f, 0), crown, 0.34f, Swatch.Bark);
            // The gallows limb, level, out to the side; the rope a short way along it.
            var limb = new Vector3(2.3f, 2.25f, 0.1f);
            k.Beam(new Vector3(0.05f, 1.95f, 0), limb, 0.2f, Swatch.Bark);
            k.Beam(limb, limb + new Vector3(0.6f, 0.35f, 0.2f), 0.09f, Swatch.Weathered);
            k.Beam(new Vector3(1.55f, 2.14f, 0.07f), new Vector3(1.55f, 1.25f, 0.07f), 0.035f, Swatch.Canvas);
            k.Ring(new Vector3(1.55f, 1.1f, 0.07f), 0.09f, 0.14f, 7, Swatch.Canvas);
            for (int i = 0; i < 5; i++)
            {
                float a = 1.1f + i * 1.15f;
                var from = Vector3.Lerp(new Vector3(0, 1.5f, 0), crown, 0.3f + i * 0.17f);
                var to = from + new Vector3(Mathf.Cos(a) * (1.0f + Fh(seed, i) * 0.5f), 0.7f + Fh(seed, 5 + i) * 0.6f, Mathf.Sin(a) * 1.1f);
                k.Beam(from, to, 0.14f, i % 2 == 0 ? Swatch.Bark : Swatch.Weathered);
                k.Beam(to, to + new Vector3(Mathf.Cos(a + 0.7f) * 0.5f, 0.45f, Mathf.Sin(a + 0.7f) * 0.5f), 0.06f, Swatch.Weathered);
                k.Beam(Vector3.Lerp(from, to, 0.55f), Vector3.Lerp(from, to, 0.55f) + new Vector3(Mathf.Cos(a - 0.9f) * 0.45f, 0.4f, Mathf.Sin(a - 0.9f) * 0.45f), 0.05f, Swatch.Bark);
                if (i % 2 == 0) k.Blob(to + Vector3.up * 0.08f, new Vector3(0.07f, 0.06f, 0.11f), 5, 2, Swatch.FeltBlack);
            }
            // Boot hill.
            for (int i = 0; i < 5; i++)
                GraveCross(k, new Vector3(-1.6f + i * 0.85f, 0, -1.9f - (i % 2) * 0.5f), 180f + (Fh(seed, 20 + i) - 0.5f) * 30f, 1.1f, seed + i);
            k.Pop();
        }

        /// <summary>
        /// A ruined adobe mission: the bell-gable front still standing over its arched door, the nave walls fallen to
        /// stubs with wide gaps, roof beams lying where they fell, a broken bell tower at one corner.
        /// </summary>
        public static void RuinedMission(MeshKit k, Vector3 at, float yaw, int seed)
        {
            k.Push(at, yaw, 1f);
            const float w = 3.4f, d = 5.2f, th = 0.4f;
            // The front (faces -z): two piers, the wall over the door, the stepped bell gable.
            k.Block(new Vector3(-w * 0.5f + 0.65f, 0, -d * 0.5f), new Vector3(1.3f, 2.4f, th), Swatch.Adobe, Swatch.Paint);
            k.Block(new Vector3(w * 0.5f - 0.65f, 0, -d * 0.5f), new Vector3(1.3f, 2.4f, th), Swatch.Adobe, Swatch.Paint);
            k.Block(new Vector3(0, 1.55f, -d * 0.5f), new Vector3(0.9f, 0.85f, th), Swatch.Adobe, Swatch.Paint);
            k.Taper(new Vector3(0, 2.4f, -d * 0.5f), new Vector2(2.6f, th), new Vector2(1.5f, th), 0.55f, Swatch.Paint, Swatch.Adobe);
            k.Block(new Vector3(-0.55f, 2.95f, -d * 0.5f), new Vector3(0.3f, 0.7f, th), Swatch.Paint, Swatch.Adobe);
            k.Block(new Vector3(0.55f, 2.95f, -d * 0.5f), new Vector3(0.3f, 0.7f, th), Swatch.Paint, Swatch.Adobe);
            k.Taper(new Vector3(0, 3.65f, -d * 0.5f), new Vector2(1.4f, th), new Vector2(0.5f, th * 0.8f), 0.4f, Swatch.Paint, Swatch.Adobe);
            // The bell in its opening, the cross over it.
            k.Beam(new Vector3(-0.4f, 3.55f, -d * 0.5f), new Vector3(0.4f, 3.55f, -d * 0.5f), 0.06f, Swatch.TimberDark);
            k.Cylinder(new Vector3(0, 3.1f, -d * 0.5f), 0.24f, 0.1f, 0.38f, 7, Swatch.Brass, Swatch.Brass);
            k.Beam(new Vector3(0, 4.05f, -d * 0.5f), new Vector3(0, 4.7f, -d * 0.5f), 0.07f, Swatch.TimberDark);
            k.Beam(new Vector3(-0.2f, 4.45f, -d * 0.5f), new Vector3(0.2f, 4.45f, -d * 0.5f), 0.06f, Swatch.TimberDark);
            // Side walls: stubs with gaps a wagon could pass, roof-beam ends (vigas) on the tallest.
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 4; i++)
                {
                    if ((i + (side > 0 ? 1 : 0) + seed) % 3 == 1) continue;
                    float h = 0.5f + Fh(seed, i * 2 + side + 3) * 1.6f;
                    float z = -d * 0.5f + 0.9f + i * 1.25f;
                    k.Taper(new Vector3(side * w * 0.5f, 0, z), new Vector2(th, 1.0f), new Vector2(th * 0.85f, 0.55f + Fh(seed, i + 30) * 0.4f), h, Swatch.Adobe, Swatch.Paint,
                        new Vector2(0f, (Fh(seed, i + 40) - 0.5f) * 0.3f));
                    if (h > 1.5f)
                        for (int v = 0; v < 2; v++)
                            k.Beam(new Vector3(side * (w * 0.5f - 0.1f), h - 0.25f, z - 0.2f + v * 0.4f), new Vector3(side * (w * 0.5f + 0.45f), h - 0.25f, z - 0.2f + v * 0.4f), 0.09f, Swatch.TimberDark);
                }
            // The back wall's two corners and the broken tower.
            k.Taper(new Vector3(-w * 0.5f + 0.5f, 0, d * 0.5f), new Vector2(1.0f, th), new Vector2(0.5f, th * 0.8f), 1.1f, Swatch.Adobe, Swatch.Paint, new Vector2(-0.2f, 0));
            k.Block(new Vector3(w * 0.5f + 0.35f, 0, d * 0.5f - 0.3f), new Vector3(1.2f, 2.9f, 1.2f), Swatch.Adobe, Swatch.Paint);
            k.Taper(new Vector3(w * 0.5f + 0.35f, 2.9f, d * 0.5f - 0.3f), new Vector2(1.2f, 1.2f), new Vector2(0.5f, 0.9f), 0.7f, Swatch.Adobe, Swatch.Brick, new Vector2(0.3f, 0.1f));
            k.Block(new Vector3(w * 0.5f + 0.35f, 1.9f, d * 0.5f - 0.92f), new Vector3(0.4f, 0.6f, 0.06f), Swatch.Window);
            // Fallen roof beams, rubble, an old jar.
            k.Beam(new Vector3(-1.2f, 0.1f, -0.6f), new Vector3(1.1f, 0.7f, 0.5f), 0.14f, Swatch.TimberDark);
            k.Beam(new Vector3(-0.9f, 0.08f, 1.4f), new Vector3(0.8f, 0.1f, 0.9f), 0.13f, Swatch.Timber);
            for (int i = 0; i < 6; i++)
                k.Blob(new Vector3((Fh(seed, 50 + i) - 0.5f) * w * 1.3f, 0, (Fh(seed, 60 + i) - 0.5f) * d * 1.1f), new Vector3(0.24f, 0.1f, 0.2f), 5, 2,
                    i % 3 == 0 ? Swatch.Brick : Swatch.Adobe, 0.25f, seed + i);
            ClayPot(k, new Vector3(0.8f, 0, -1.6f), 0, 1.5f, seed);
            k.Pop();
        }

        /// <summary>A stretch of ruined adobe arcade: three arches, the last one broken.</summary>
        public static void Arcade(MeshKit k, Vector3 at, float yaw, int seed)
        {
            k.Push(at, yaw, 1f);
            for (int i = 0; i < 4; i++)
            {
                float h = i == 3 ? 0.9f : 1.7f;
                k.Block(new Vector3(i * 1.3f, 0, 0), new Vector3(0.38f, h, 0.38f), Swatch.Adobe, Swatch.Paint);
                if (i < 2) k.Block(new Vector3(i * 1.3f + 0.65f, 1.45f, 0), new Vector3(0.95f, 0.42f, 0.34f), Swatch.Adobe, Swatch.Paint);
            }
            k.Taper(new Vector3(2.9f, 1.45f, 0), new Vector2(0.5f, 0.34f), new Vector2(0.15f, 0.3f), 0.4f, Swatch.Adobe, Swatch.Paint, new Vector2(-0.15f, 0));
            k.Blob(new Vector3(3.3f, 0, 0.3f), new Vector3(0.4f, 0.14f, 0.3f), 6, 2, Swatch.Adobe, 0.25f, seed);
            k.Pop();
        }

        /// <summary>
        /// A stern-wheel riverboat run aground: a white hull heeled over, a cabin deck and pilot house, two black
        /// stacks (one snapped) and the red paddle wheel at the stern. Lies along local x, about 6 long.
        /// </summary>
        public static void RiverboatWreck(MeshKit k, Vector3 at, float yaw, int seed)
        {
            k.Push(Matrix4x4.TRS(at + Vector3.down * 0.1f, Quaternion.Euler(7f, yaw, -4f), Vector3.one));
            // The hull: a pointed bow at +x.
            k.Taper(new Vector3(-0.6f, 0, 0), new Vector2(4.2f, 1.5f), new Vector2(4.4f, 1.7f), 0.5f, Swatch.Paint, Swatch.Plank);
            k.Taper(new Vector3(2.1f, 0, 0), new Vector2(1.2f, 1.5f), new Vector2(1.7f, 1.7f), 0.5f, Swatch.Paint, Swatch.Plank, new Vector2(0.25f, 0));
            k.Taper(new Vector3(3.0f, 0.05f, 0), new Vector2(0.6f, 0.8f), new Vector2(1.0f, 0.5f), 0.45f, Swatch.Weathered, Swatch.Plank, new Vector2(0.45f, 0));
            // The cabin deck, its row of doors, the roof and the pilot house.
            k.Block(new Vector3(-0.5f, 0.5f, 0), new Vector3(3.0f, 0.75f, 1.25f), Swatch.Weathered, Swatch.Paint);
            for (int i = 0; i < 5; i++)
            {
                k.Block(new Vector3(-1.7f + i * 0.6f, 0.62f, -0.64f), new Vector3(0.24f, 0.45f, 0.03f), Swatch.Window);
                k.Block(new Vector3(-1.7f + i * 0.6f, 0.62f, 0.64f), new Vector3(0.24f, 0.45f, 0.03f), Swatch.Window);
            }
            k.Block(new Vector3(-0.5f, 1.25f, 0), new Vector3(3.4f, 0.07f, 1.6f), Swatch.Shingle);
            k.Block(new Vector3(0.5f, 1.32f, 0), new Vector3(0.9f, 0.6f, 0.8f), Swatch.Paint, Swatch.Shingle);
            k.Block(new Vector3(0.96f, 1.5f, 0), new Vector3(0.03f, 0.3f, 0.6f), Swatch.Window);
            // Stacks.
            k.Cylinder(new Vector3(1.4f, 1.3f, -0.35f), 0.14f, 0.13f, 1.7f, 7, Swatch.Iron, Swatch.FeltBlack);
            k.Cylinder(new Vector3(1.4f, 2.9f, -0.35f), 0.2f, 0.2f, 0.12f, 7, Swatch.Iron, Swatch.FeltBlack);
            k.Cylinder(new Vector3(1.4f, 1.3f, 0.35f), 0.14f, 0.13f, 0.7f, 7, Swatch.Iron, Swatch.FeltBlack);
            k.Beam(new Vector3(1.5f, 1.95f, 0.5f), new Vector3(2.3f, 1.35f, 1.3f), 0.26f, Swatch.Iron);
            // The paddle wheel across the stern.
            var hub = new Vector3(-3.0f, 0.75f, 0);
            k.Beam(hub + new Vector3(0, 0, -0.85f), hub + new Vector3(0, 0, 0.85f), 0.1f, Swatch.Iron);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f + 0.2f;
                var r = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                for (int side = -1; side <= 1; side += 2)
                    k.Beam(hub + new Vector3(0, 0, side * 0.75f), hub + r * 0.85f + new Vector3(0, 0, side * 0.75f), 0.05f, Swatch.Brick);
                if (i != 2) k.Beam(hub + r * 0.8f + new Vector3(0, 0, -0.78f), hub + r * 0.8f + new Vector3(0, 0, 0.78f), 0.13f, Swatch.Brick);
            }
            k.Beam(new Vector3(-2.2f, 0.5f, -0.8f), hub + new Vector3(0, 0, -0.85f), 0.1f, Swatch.TimberDark);
            k.Beam(new Vector3(-2.2f, 0.5f, 0.8f), hub + new Vector3(0, 0, 0.85f), 0.1f, Swatch.TimberDark);
            k.Pop();
        }

        /// <summary>
        /// A natural rock arch: two red legs and a lumpy span, the opening wide enough to ride through. Spans local x.
        /// </summary>
        public static void RockArch(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            const int n = 11;
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.PI * i / n;
                float fat = 0.62f + 0.3f * Mathf.Abs(Mathf.Cos(a)) + Fh(seed, i) * 0.12f;
                var c = new Vector3(Mathf.Cos(a) * 1.9f, Mathf.Sin(a) * 2.5f + 0.1f, (Fh(seed, 20 + i) - 0.5f) * 0.25f);
                k.Blob(c, new Vector3(fat, fat * 0.95f, fat * 0.9f), 7, 4, i % 3 == 0 ? Swatch.MesaLight : i % 3 == 1 ? Swatch.Mesa : Swatch.Brick, 0.18f, seed + i * 7);
            }
            // Feet and fallen blocks.
            for (int side = -1; side <= 1; side += 2)
            {
                k.Blob(new Vector3(side * 2.1f, 0.1f, 0.1f), new Vector3(1.0f, 0.7f, 0.9f), 7, 3, Swatch.Mesa, 0.2f, seed + side);
                RedBoulder(k, new Vector3(side * 2.9f, 0, 0.7f), 40f * side, 1.5f, seed + 5 + side);
            }
            k.Pop();
        }

        /// <summary>A rock pedestal from the ground up (it stands inside a mesa, so only its head shows above the rim).</summary>
        public static void RockPlinth(MeshKit k, float radius, float height, Swatch side, Swatch top, int seed)
        {
            const int sides = 9;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                float l0 = 0.85f + Fh(seed, i) * 0.3f, l1 = 0.85f + Fh(seed, (i + 1) % sides) * 0.3f;
                var b0 = new Vector3(Mathf.Cos(a0) * radius * l0 * 1.15f, 0, Mathf.Sin(a0) * radius * l0 * 1.15f);
                var b1 = new Vector3(Mathf.Cos(a1) * radius * l1 * 1.15f, 0, Mathf.Sin(a1) * radius * l1 * 1.15f);
                var t0 = new Vector3(Mathf.Cos(a0) * radius * l0, height, Mathf.Sin(a0) * radius * l0);
                var t1 = new Vector3(Mathf.Cos(a1) * radius * l1, height, Mathf.Sin(a1) * radius * l1);
                k.Quad(b0, t0, t1, b1, side);
                k.Tri(t0, new Vector3(0, height, 0), t1, top, 0.85f, 1f);
            }
        }

        /// <summary>The crown: a ring of tall standing stones on a rock plinth, a cairn in the middle.</summary>
        public static void StoneCrown(MeshKit k, Vector3 at, float yaw, float plinth, int seed)
        {
            k.Push(at, yaw, 1f);
            RockPlinth(k, 2.3f, plinth, Swatch.Mesa, Swatch.MesaLight, seed);
            const int stones = 7;
            for (int i = 0; i < stones; i++)
            {
                float a = (i + Fh(seed, i) * 0.3f) * Mathf.PI * 2f / stones;
                float h = 1.5f + Fh(seed, 10 + i) * 1.3f;
                k.Push(Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * 1.65f, plinth - 0.1f, Mathf.Sin(a) * 1.65f),
                    Quaternion.Euler((Fh(seed, 20 + i) - 0.5f) * 14f, -a * Mathf.Rad2Deg, (Fh(seed, 30 + i) - 0.5f) * 14f), Vector3.one));
                k.Taper(Vector3.zero, new Vector2(0.4f, 0.7f), new Vector2(0.24f, 0.4f), h, i % 2 == 0 ? Swatch.Brick : Swatch.Mesa, Swatch.MesaLight);
                k.Pop();
            }
            // One lintel still up, across two of them.
            float l0 = 0f, l1 = Mathf.PI * 2f / stones;
            k.Beam(new Vector3(Mathf.Cos(l0) * 1.65f, plinth + 1.45f, Mathf.Sin(l0) * 1.65f), new Vector3(Mathf.Cos(l1) * 1.65f, plinth + 1.45f, Mathf.Sin(l1) * 1.65f), 0.36f, Swatch.MesaLight);
            for (int i = 0; i < 4; i++)
                k.Blob(new Vector3(0, plinth + 0.1f + i * 0.2f, 0), new Vector3(0.42f - i * 0.08f, 0.14f, 0.38f - i * 0.07f), 6, 2, i % 2 == 0 ? Swatch.Stone : Swatch.MesaLight, 0.2f, seed + i);
            k.Pop();
        }

        /// <summary>The sisters: three tall hoodoos on one footing, tallest in the middle.</summary>
        public static void HoodooSisters(MeshKit k, Vector3 at, float yaw, float plinth, int seed)
        {
            k.Push(at, yaw, 1f);
            if (plinth > 0f) RockPlinth(k, 1.7f, plinth, Swatch.Mesa, Swatch.MesaLight, seed);
            Hoodoo(k, new Vector3(0, plinth - 0.1f, 0), 10f, 2.3f, seed);
            Hoodoo(k, new Vector3(-1.1f, plinth - 0.1f, 0.2f), 80f, 1.7f, seed + 1);
            Hoodoo(k, new Vector3(1.05f, plinth - 0.1f, -0.15f), 150f, 1.5f, seed + 2);
            k.Pop();
        }

        /// <summary>The bleached bones of some great beast: a spine, arching ribs you could walk between, a horned skull.</summary>
        public static void GreatSkeleton(MeshKit k, Vector3 at, float yaw, float scale, int seed)
        {
            k.Push(at, yaw, scale);
            const int ribs = 7;
            var prev = new Vector3(-2.6f, 0.25f, 0);
            for (int i = 0; i <= ribs + 3; i++)
            {
                float u = i / (float)(ribs + 3);
                var p = new Vector3(-2.6f + u * 5.4f, 0.3f + Mathf.Sin(u * Mathf.PI) * 0.75f, Mathf.Sin(u * 5f) * 0.12f);
                k.Beam(prev, p, 0.16f, Swatch.Paint);
                k.Blob(p, new Vector3(0.14f, 0.14f, 0.14f), 5, 2, Swatch.Canvas);
                if (i >= 2 && i < 2 + ribs)
                {
                    float size = 0.7f + Mathf.Sin((i - 2) / (float)(ribs - 1) * Mathf.PI) * 0.7f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        if (side > 0 && i == 5) { k.Beam(p, p + new Vector3(0.1f, 0.2f, side * 0.5f * size), 0.09f, Swatch.Canvas); continue; } // one broken
                        var a = p;
                        for (int s = 1; s <= 4; s++)
                        {
                            float t = s / 4f;
                            var b = p + new Vector3(0.08f * s, Mathf.Sin(t * 2.2f) * 0.75f * size - t * t * 1.25f * size - p.y * t, side * (Mathf.Sin(t * 2.4f) * 0.95f * size));
                            k.Beam(a, b, 0.1f - s * 0.012f, s % 2 == 0 ? Swatch.Paint : Swatch.Canvas);
                            a = b;
                        }
                    }
                }
                prev = p;
            }
            // The skull at +x: cranium, snout, jaw, two horns.
            var head = new Vector3(3.3f, 0.5f, 0.1f);
            k.Blob(head, new Vector3(0.6f, 0.44f, 0.46f), 7, 3, Swatch.Paint, 0.1f, seed);
            k.Taper(head + new Vector3(0.35f, -0.3f, 0), new Vector2(0.8f, 0.5f), new Vector2(0.5f, 0.3f), 0.42f, Swatch.Canvas, Swatch.Paint, new Vector2(0.5f, 0));
            k.Block(head + new Vector3(0.2f, 0.05f, -0.46f), new Vector3(0.2f, 0.16f, 0.03f), Swatch.Window);
            k.Block(head + new Vector3(0.2f, 0.05f, 0.46f), new Vector3(0.2f, 0.16f, 0.03f), Swatch.Window);
            for (int side = -1; side <= 1; side += 2)
            {
                var h0 = head + new Vector3(-0.2f, 0.3f, side * 0.35f); var h1 = h0 + new Vector3(-0.3f, 0.5f, side * 0.7f); var h2 = h1 + new Vector3(0.35f, 0.5f, side * 0.15f);
                k.Beam(h0, h1, 0.14f, Swatch.Canvas);
                k.Beam(h1, h2, 0.08f, Swatch.Paint);
            }
            k.Pop();
        }

        /// <summary>
        /// A frozen waterfall hung on a cliff: a horn of rock from the ground up (it stands in the cliff), a curtain
        /// of blue-white ice columns down its face (-z), icicles under the lip and a mound of ice at the foot.
        /// </summary>
        public static void FrozenFall(MeshKit k, Vector3 at, float yaw, float height, int seed)
        {
            k.Push(at, yaw, 1f);
            k.Taper(new Vector3(0, 0, 0.9f), new Vector2(3.4f, 1.8f), new Vector2(2.6f, 1.3f), height, Swatch.IceStone, Swatch.Snow);
            k.Blob(new Vector3(0.2f, height + 0.05f, 0.9f), new Vector3(1.5f, 0.3f, 0.8f), 7, 2, Swatch.Snow, 0.12f, seed);
            const int cols = 8;
            for (int i = 0; i < cols; i++)
            {
                float x = -1.15f + i * 0.33f + (Fh(seed, i) - 0.5f) * 0.1f;
                float r = 0.2f + Fh(seed, 10 + i) * 0.12f;
                float h = height * (0.82f + Fh(seed, 20 + i) * 0.22f);
                float z = -0.02f - Fh(seed, 30 + i) * 0.16f;
                var s = i % 3 == 0 ? Swatch.Snow : i % 3 == 1 ? Swatch.SkinGlacian : Swatch.Paint;
                k.Cylinder(new Vector3(x, 0, z - 0.1f), r * 1.25f, r, h * 0.45f, 5, s, s, false, i * 31f);
                k.Cylinder(new Vector3(x, h * 0.45f, z - 0.06f), r, r * 0.8f, h * 0.55f, 5, s, Swatch.Snow, true, i * 31f + 20f);
            }
            // Icicles off the side ledges, the frozen splash.
            for (int i = 0; i < 7; i++)
            {
                float x = (i % 2 == 0 ? -1f : 1f) * (1.3f + (i / 2) * 0.13f);
                float len = 0.4f + Fh(seed, 40 + i) * 0.7f;
                k.Cylinder(new Vector3(x, height * 0.9f - len - (i / 2) * 0.25f, 0.02f), 0f, 0.07f, len, 4, Swatch.SkinGlacian, Swatch.Snow, false);
            }
            k.Blob(new Vector3(0, 0.0f, -0.25f), new Vector3(1.5f, 0.3f, 0.36f), 8, 2, Swatch.SkinGlacian, 0.14f, seed + 3);
            k.Blob(new Vector3(-0.3f, 0.12f, -0.22f), new Vector3(0.8f, 0.3f, 0.3f), 7, 2, Swatch.Snow, 0.14f, seed + 4);
            k.Pop();
        }

        /// <summary>An ice-fisher's shack on the frozen tarn: a tiny snow-roofed hut, its stovepipe, a sled and the hole.</summary>
        public static void IceHut(MeshKit k, Vector3 at, float yaw, int seed)
        {
            k.Push(at, yaw, 1f);
            k.Block(Vector3.zero, new Vector3(1.1f, 0.95f, 0.95f), Swatch.Weathered, Swatch.TimberDark);
            k.Gable(new Vector3(0, 0.95f, 0), 1.1f, 0.95f, 0.4f, 0.12f, Swatch.Snow, Swatch.Weathered);
            k.Block(new Vector3(0, 0, -0.49f), new Vector3(0.36f, 0.7f, 0.03f), Swatch.TimberDark);
            k.Cylinder(new Vector3(0.3f, 1.05f, 0.2f), 0.05f, 0.05f, 0.5f, 5, Swatch.Iron, Swatch.FeltBlack);
            k.Ring(new Vector3(1.1f, 0.012f, -0.5f), 0.02f, 0.26f, 8, Swatch.IceDark);
            k.Beam(new Vector3(0.95f, 0, -0.2f), new Vector3(1.2f, 0.65f, -0.5f), 0.03f, Swatch.Timber);
            // The sled.
            for (int side = -1; side <= 1; side += 2)
                k.Beam(new Vector3(-1.5f, 0.05f, side * 0.2f - 0.3f), new Vector3(-0.8f, 0.05f, side * 0.2f - 0.3f), 0.04f, Swatch.Timber);
            k.Block(new Vector3(-1.15f, 0.08f, -0.3f), new Vector3(0.6f, 0.05f, 0.44f), Swatch.Plank);
            k.Block(new Vector3(-1.2f, 0.13f, -0.3f), new Vector3(0.3f, 0.2f, 0.3f), Swatch.Canvas);
            k.Pop();
        }

        /// <summary>
        /// A lighthouse on a wave-washed rock: a tapering banded tower, a railed gallery, the lantern under a dark
        /// cap, a keeper's hut at its foot and foam where the sea breaks. About 6.5 tall.
        /// </summary>
        public static void Lighthouse(MeshKit k, Vector3 at, float yaw, int seed)
        {
            k.Push(at, yaw, 1f);
            k.Blob(new Vector3(0, 0.05f, 0), new Vector3(2.3f, 0.75f, 2.0f), 9, 3, Swatch.RockDark, 0.16f, seed);
            k.Blob(new Vector3(1.4f, 0f, -0.9f), new Vector3(1.0f, 0.5f, 0.8f), 7, 3, Swatch.IceDark, 0.2f, seed + 1);
            k.Ring(new Vector3(0, 0.06f, 0), 2.1f, 2.7f, 14, Swatch.Paint);
            float y = 0.6f, r = 0.86f;
            for (int i = 0; i < 5; i++)
            {
                float r1 = r - 0.085f;
                var s = i % 2 == 0 ? Swatch.Paint : Swatch.Brick;
                k.Cylinder(new Vector3(0, y, 0), r, r1, 0.86f, 10, s, s, false);
                y += 0.86f; r = r1;
            }
            k.Cylinder(new Vector3(0, y, 0), 0.74f, 0.74f, 0.08f, 10, Swatch.Iron, Swatch.Weathered);
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * 0.2f;
                k.Beam(new Vector3(Mathf.Cos(a) * 0.7f, y + 0.08f, Mathf.Sin(a) * 0.7f), new Vector3(Mathf.Cos(a) * 0.7f, y + 0.36f, Mathf.Sin(a) * 0.7f), 0.025f, Swatch.Iron);
            }
            k.Cylinder(new Vector3(0, y + 0.34f, 0), 0.72f, 0.72f, 0.03f, 10, Swatch.Iron, Swatch.Iron, false);
            k.Cylinder(new Vector3(0, y + 0.08f, 0), 0.36f, 0.36f, 0.55f, 8, Swatch.GoldFleck, Swatch.GoldFleck, false);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + 0.4f;
                k.Beam(new Vector3(Mathf.Cos(a) * 0.37f, y + 0.08f, Mathf.Sin(a) * 0.37f), new Vector3(Mathf.Cos(a) * 0.37f, y + 0.63f, Mathf.Sin(a) * 0.37f), 0.04f, Swatch.Iron);
            }
            k.Cylinder(new Vector3(0, y + 0.63f, 0), 0.46f, 0.04f, 0.42f, 8, Swatch.Iron, Swatch.Iron, false);
            k.Blob(new Vector3(0, y + 1.1f, 0), new Vector3(0.07f, 0.07f, 0.07f), 5, 2, Swatch.Brass);
            // Door, two windows up the tower, the hut.
            k.Block(new Vector3(0, 0.6f, -0.86f), new Vector3(0.34f, 0.6f, 0.05f), Swatch.TimberDark);
            k.Block(new Vector3(0, 2.3f, -0.72f), new Vector3(0.18f, 0.3f, 0.05f), Swatch.Window);
            k.Block(new Vector3(0, 3.9f, -0.57f), new Vector3(0.16f, 0.26f, 0.05f), Swatch.Window);
            k.Block(new Vector3(-1.25f, 0.55f, 0.2f), new Vector3(0.95f, 0.6f, 0.8f), Swatch.Paint, Swatch.Paint);
            k.Gable(new Vector3(-1.25f, 1.15f, 0.2f), 0.95f, 0.8f, 0.34f, 0.08f, Swatch.Brick, Swatch.Paint);
            k.Pop();
        }

        /// <summary>
        /// The bones of a wrecked ship in the shallows: a keel, bare ribs, a few strakes still on one side, a leaning
        /// mast with a rag of sail. Lies along local x, about 6 long.
        /// </summary>
        public static void ShipWreck(MeshKit k, Vector3 at, float yaw, int seed)
        {
            k.Push(Matrix4x4.TRS(at, Quaternion.Euler(16f, yaw, 5f), Vector3.one));
            k.Beam(new Vector3(-2.8f, 0.05f, 0), new Vector3(2.6f, 0.05f, 0), 0.2f, Swatch.TimberDark);
            k.Beam(new Vector3(2.6f, 0.05f, 0), new Vector3(3.5f, 1.3f, 0), 0.18f, Swatch.TimberDark);
            k.Beam(new Vector3(-2.8f, 0.05f, 0), new Vector3(-3.1f, 1.2f, 0), 0.18f, Swatch.TimberDark);
            const int ribs = 9;
            for (int i = 0; i < ribs; i++)
            {
                float u = i / (float)(ribs - 1);
                float x = -2.5f + u * 5f, w = 0.5f + Mathf.Sin(u * Mathf.PI) * 0.75f;
                float hh = 0.9f + Mathf.Sin(u * Mathf.PI) * 0.5f;
                for (int side = -1; side <= 1; side += 2)
                {
                    if (side > 0 && (i == 3 || i == 6)) continue;
                    var a = new Vector3(x, 0.05f, 0); var b = new Vector3(x, 0.3f, side * w * 0.8f); var c = new Vector3(x, hh * (side > 0 ? 0.7f : 1f), side * w);
                    k.Beam(a, b, 0.1f, Swatch.TimberDark);
                    k.Beam(b, c, 0.09f, Swatch.Timber);
                }
                // Strakes on the low side.
                if (i < ribs - 1 && i != 4)
                {
                    float u1 = (i + 1) / (float)(ribs - 1), x1 = -2.5f + u1 * 5f, w1 = 0.5f + Mathf.Sin(u1 * Mathf.PI) * 0.75f;
                    k.Quad(new Vector3(x, 0.3f, -w * 0.8f), new Vector3(x, 0.75f, -w * 0.97f), new Vector3(x1, 0.75f, -w1 * 0.97f), new Vector3(x1, 0.3f, -w1 * 0.8f),
                        i % 2 == 0 ? Swatch.Weathered : Swatch.Timber, 0f, 1f, true);
                }
            }
            var foot = new Vector3(0.3f, 0.1f, 0); var top = new Vector3(-0.5f, 3.6f, 0.5f);
            k.Beam(foot, top, 0.16f, Swatch.Timber);
            var yard = Vector3.Lerp(foot, top, 0.72f);
            k.Beam(yard + new Vector3(0, 0.1f, -1.1f), yard + new Vector3(0, -0.2f, 1.1f), 0.08f, Swatch.Timber);
            k.Quad(yard + new Vector3(0, 0.05f, -0.9f), yard + new Vector3(0.1f, -0.9f, -0.7f), yard + new Vector3(0.25f, -0.5f, 0.1f), yard + new Vector3(0, -0.05f, 0.3f), Swatch.Canvas, 0f, 1f, true);
            k.Pop();
        }

        /// <summary>
        /// A cinder cone: a lobed black cone with a glowing throat and tongues of lava down its flanks. A rock plinth
        /// carries it when it stands in a rim wall (plinth is the wall's height).
        /// </summary>
        public static void CinderCone(MeshKit k, Vector3 at, float yaw, float radius, float height, float plinth, int seed)
        {
            k.Push(at, yaw, 1f);
            if (plinth > 0f) RockPlinth(k, radius * 1.02f, plinth, Swatch.Iron, Swatch.FeltBlack, seed);
            const int sides = 12;
            var r0 = new Vector3[sides]; var r1 = new Vector3[sides]; var r2 = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides, l = 0.84f + Fh(seed, i) * 0.32f;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                r0[i] = d * radius * l + Vector3.up * (plinth - 0.15f);
                r1[i] = d * radius * 0.58f * (0.9f + Fh(seed, 20 + i) * 0.2f) + Vector3.up * (plinth + height * 0.62f);
                r2[i] = d * radius * 0.27f + Vector3.up * (plinth + height * (0.92f + Fh(seed, 40 + i) * 0.16f));
            }
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                bool lava = i % 5 == 1;
                k.Quad(r0[i], r1[i], r1[j], r0[j], i % 2 == 0 ? Swatch.Iron : Swatch.FeltBlack);
                k.Quad(r1[i], r2[i], r2[j], r1[j], lava ? Swatch.Copper : i % 2 == 0 ? Swatch.FeltBlack : Swatch.Iron);
                // The crater: a dark inner wall down to a small pool of glowing rock.
                var throat = new Vector3(0, plinth + height * 0.74f, 0);
                var p0 = new Vector3(r2[i].x * 0.5f, throat.y, r2[i].z * 0.5f);
                var p1 = new Vector3(r2[j].x * 0.5f, throat.y, r2[j].z * 0.5f);
                k.Quad(r2[i], p0, p1, r2[j], i % 2 == 0 ? Swatch.FeltBlack : Swatch.Iron, 0f, 1f, true);
                k.Tri(p0, throat, p1, i % 3 == 0 ? Swatch.GoldFleck : Swatch.Copper, 0.5f, 1f);
                k.Tri(p1, throat, p0, i % 3 == 0 ? Swatch.GoldFleck : Swatch.Copper, 0.5f, 1f);
                if (lava)
                {
                    // The tongue runs on down the lower flank, narrowing.
                    var m0 = Vector3.Lerp(r1[i], r1[j], 0.3f) + (r1[i] - throat).normalized * 0.02f + Vector3.up * 0.02f;
                    var m1 = Vector3.Lerp(r1[i], r1[j], 0.7f) + Vector3.up * 0.02f;
                    var e = Vector3.Lerp(r0[i], r0[j], 0.5f) * 0.8f + Vector3.Lerp(r1[i], r1[j], 0.5f) * 0.2f + Vector3.up * 0.03f;
                    k.Tri(m0, m1, e, Swatch.Copper, 0.3f, 0.9f);
                    k.Tri(m1, m0, e, Swatch.Copper, 0.3f, 0.9f);
                }
            }
            k.Pop();
        }
    }
}
