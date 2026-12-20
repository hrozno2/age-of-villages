using UnityEngine;

namespace AgeOfVillages.View
{
    public static partial class PlaceholderModels
    {
        /// <summary>The def id of the first hero, whose model is <see cref="Marshal"/>.</summary>
        public const string MarshalId = "marshal";
        public const string PreacherId = "preacher", TinkererId = "tinkerer", ProspectorId = "prospector", OutlawId = "outlaw";
        public const string WranglerId = "wrangler", SapperId = "sapper", SawbonesId = "sawbones";

        /// <summary>Whether the id is one of the eight heroes' (drawn at hero scale).</summary>
        public static bool IsHeroId(string id)
        {
            return id == MarshalId || id == PreacherId || id == TinkererId || id == ProspectorId || id == OutlawId
                || id == WranglerId || id == SapperId || id == SawbonesId;
        }

        /// <summary>Heroes stand a head taller than the soldiers beside them, no more: the ring under them, their bar and
        /// their outfit mark them, not their size (the drawing only).</summary>
        const float HeroScale = 1.15f;

        static Mesh barBack, barFill;
        static readonly System.Collections.Generic.Dictionary<int, Mesh> teamBarFills = new System.Collections.Generic.Dictionary<int, Mesh>();

        /// <summary>The fill of a hero's health bar in its owner's team colour (see <see cref="HeroBarMesh"/>).</summary>
        public static Mesh HeroBarFill(int owner)
        {
            if (teamBarFills.TryGetValue(owner, out var cached) && cached != null) return cached;
            var k = new MeshKit();
            const float h = 0.11f;
            k.Quad(new Vector3(0, 0, -0.002f), new Vector3(0, h, -0.002f), new Vector3(1, h, -0.002f), new Vector3(1, 0, -0.002f), Swatches.Team(owner), 0.2f, 1f, true);
            // A lighter top edge, so the bar reads as a raised strip.
            k.Quad(new Vector3(0, h * 0.62f, -0.003f), new Vector3(0, h, -0.003f), new Vector3(1, h, -0.003f), new Vector3(1, h * 0.62f, -0.003f), Swatch.Canvas, 0.85f, 1f, true);
            var mesh = k.ToMesh("Hero bar fill " + owner);
            teamBarFills[owner] = mesh;
            return mesh;
        }

        // ---------------------------------------------------------------- heroes (figure space, scaled by HeroScale)
        //
        // Every hero reads by its outline first, from above as well as from the side, because the match camera looks
        // down at 55 degrees: the hat's plan shape, what stands up above the hat, and what sticks out past the body.
        //   Marshal     a tall pinched hat on a long pointed brim, a shoulder cape, coat tails, a long rifle low across
        //   Preacher    a wide flat disc of a hat with a ribbon edge, a bell-shaped cassock, a sunburst lantern staff
        //   Tinkerer    short and round, a bowler, a coil tower with rings and two prongs standing over the head
        //   Prospector  the broadest, a bare dome of a helmet, a gold pan on the arm, a great pickaxe up, a full pack
        //   Outlaw      a blanket cut to four corners, long plumes swept back off a low hat, a pistol at each hip
        //   Wrangler    woolly chaps, a hat rolled up at both sides, a coil of rope over the body, a loop overhead
        //   Sapper      squat in a thick collar, no brim, a powder keg as big as the body on one shoulder
        //   Sawbones    a crooked stovepipe, a long white coat, a doctor's bag with a green cross, a green bottle
        // Then one accent each that is neither side's colour: brass star, lantern gold, copper and spark, gold pan and
        // white beard, white plumes, rope, red sticks on olive, white and tonic green. The side's colour is always a
        // broad piece that the camera sees: cape, ribbon and pennon, shirt, blanket, cap and keg band, tippet.

        /// <summary>The most vertices a hero's whole figure (body and glow) may have; HeroLookTest holds every hero to it.</summary>
        public const int HeroVertexBudget = 3000;

        /// <summary>A neckerchief with its knot hanging in front.</summary>
        static void Scarf(float y, float r, Swatch s)
        {
            f.Cylinder(new Vector3(0, y, 0), r, r * 0.95f, 0.05f, 7, s, s);
            f.Taper(new Vector3(0, y - 0.08f, r * 0.78f), new Vector2(0.012f, 0.02f), new Vector2(0.11f, 0.03f), 0.09f, s, s);
        }

        /// <summary>A brass spur behind each boot heel (call after <see cref="HeroLegs"/>).</summary>
        static void Spurs(float spread, float thick)
        {
            f.To(Limb.LegL);
            f.Block(new Vector3(-spread, 0.03f, -thick * 1.25f), new Vector3(0.022f, 0.022f, 0.075f), Swatch.Brass);
            f.To(Limb.LegR);
            f.Block(new Vector3(spread, 0.03f, -thick * 1.25f), new Vector3(0.022f, 0.022f, 0.075f), Swatch.Brass);
            f.To(Limb.Upper);
        }

        static void Marshal(Swatch team, Swatch dark)
        {
            // The Marshal: a tall pinched hat on a long brim, a shoulder cape in the side's colour with a brass star on
            // the back, a pale duster to the ankles with its tails swept behind, and a long rifle held low across the
            // body (it comes up level to fire). A second revolver sits on the hip for fanning.
            HeroLegs(0.064f, 0.3f, 0.08f, Swatch.FeltBlack, Swatch.Leather, Swatch.TimberDark);
            Spurs(0.064f, 0.08f);
            Trunk(0.28f, new Vector2(0.135f, 0.09f), new Vector2(0.165f, 0.1f), 0.3f, Swatch.Shirt);
            var coat = new Cloth { At = new Vector3(0f, 0.04f, 0f), Hem = new Vector2(0.27f, 0.2f), Top = new Vector2(0.17f, 0.112f), Height = 0.52f, Sides = 12, From = 24f, To = 336f, Sweep = 0.14f };
            Hang(coat, Swatch.Duster);
            if (!lite)
            {
                Stripe(coat, 0f, 0.07f, Swatch.TimberDark);
                // The lapels turned back down the front edges.
                f.Beam(new Vector3(-0.06f, 0.54f, 0.112f), new Vector3(-0.088f, 0.24f, 0.155f), 0.034f, Swatch.TimberDark);
                f.Beam(new Vector3(0.06f, 0.54f, 0.112f), new Vector3(0.088f, 0.24f, 0.155f), 0.034f, Swatch.TimberDark);
            }
            Belt(0.3f, 0.148f, 0.1f, 0.045f, Swatch.TimberDark);
            // A bandolier across the chest, and the holster on the left hip.
            f.Beam(new Vector3(0.1f, 0.5f, 0.1f), new Vector3(-0.1f, 0.34f, 0.1f), 0.036f, Swatch.Leather);
            Loops(new Vector3(0.09f, 0.48f, 0.12f), new Vector3(-0.09f, 0.335f, 0.12f), 6, new Vector3(0.014f, 0.034f, 0.014f), Swatch.Brass);
            Holster(-0.225f, 0.15f, 0.05f);
            var cape = new Cloth { At = new Vector3(0f, 0.43f, -0.005f), Hem = new Vector2(0.285f, 0.205f), Top = new Vector2(0.1f, 0.085f), Height = 0.18f, Sides = 12, From = 20f, To = 340f, Sweep = 0.04f };
            Hang(cape, team);
            Stripe(cape, 0f, 0.14f, dark);
            if (!lite) Stripe(cape, 0.14f, 0.2f, Swatch.Brass, 0.008f);
            // The star on the chest, and a bigger one on the back of the cape.
            f.Push(At(-0.085f, 0.475f, 0.135f, -12f, 180f));
            f.Star(Vector3.zero, 0.058f, 0.014f, Swatch.Brass);
            f.Pop();
            f.Push(At(0f, 0.51f, -0.175f, 34f));
            f.Star(Vector3.zero, 0.085f, 0.014f, Swatch.Brass);
            f.Pop();
            Scarf(0.6f, 0.09f, dark);
            HeroArm(-1, new Vector3(-0.155f, 0.465f, 0), new Vector3(-0.235f, 0.36f, 0.1f), new Vector3(0.02f, 0.37f, 0.28f), 0.074f, Swatch.Duster, Swatch.TimberDark, Swatch.Leather);
            HeroArm(1, new Vector3(0.155f, 0.465f, 0), new Vector3(0.265f, 0.38f, -0.02f), new Vector3(0.14f, 0.42f, 0.12f), 0.074f, Swatch.Duster, Swatch.TimberDark, Swatch.Leather);
            // The rifle, on the right arm: butt by the hip, the barrel down and across past the left hand.
            f.Beam(new Vector3(0.23f, 0.5f, -0.1f), new Vector3(0.15f, 0.44f, 0.08f), 0.066f, Swatch.Timber);
            f.Beam(new Vector3(0.15f, 0.44f, 0.08f), new Vector3(0.105f, 0.404f, 0.17f), 0.058f, Swatch.Brass);
            f.Beam(new Vector3(0.11f, 0.41f, 0.16f), new Vector3(-0.15f, 0.2f, 0.7f), 0.034f, Swatch.Iron);
            f.Beam(new Vector3(0.1f, 0.39f, 0.17f), new Vector3(-0.03f, 0.285f, 0.44f), 0.05f, Swatch.Timber);
            if (!lite)
            {
                f.Block(new Vector3(0.135f, 0.355f, 0.1f), new Vector3(0.02f, 0.055f, 0.07f), Swatch.Iron);
                f.Block(new Vector3(-0.142f, 0.222f, 0.68f), new Vector3(0.014f, 0.03f, 0.02f), Swatch.Brass);
            }
            Head(0.64f, 0.72f, 0.088f);
            Moustache(0.693f, 0.088f, 0.062f, 0.045f, Swatch.Bark);
            Brim(0.785f, 0.19f, 0.275f, 14, Swatch.FeltBlack, 0.075f, -0.02f, -0.015f);
            Crown(0.79f, new Vector2(0.092f, 0.108f), new Vector2(0.058f, 0.085f), 0.25f, 0.05f, Swatch.FeltBlack, team, 0.055f, 10, 0.02f);
            f.Push(At(0f, 0.835f, 0.108f, -8f, 180f));
            f.Star(Vector3.zero, 0.036f, 0.012f, Swatch.Brass);
            f.Pop();
            f.To(Limb.Upper);
        }

        static void Preacher(Swatch team, Swatch dark)
        {
            // The Preacher: a hat like a dinner plate with a ribbon in the side's colour round its edge, a buttoned black
            // cassock belled out to the ground, a pale stole, and a staff taller than he is: a hoop of brass rays with a
            // lantern hung in it and a pennon below. A short pistol hangs in the other hand.
            HeroLegs(0.056f, 0.3f, 0.07f, Swatch.FeltBlack, Swatch.FeltBlack, Swatch.Iron);
            var gown = new Cloth { At = new Vector3(0f, 0.035f, 0f), Hem = new Vector2(0.255f, 0.225f), Top = new Vector2(0.145f, 0.1f), Height = 0.53f, Sides = 12, Sweep = 0.05f };
            Hang(gown, Swatch.FeltBlack);
            Stripe(gown, 0f, 0.06f, Swatch.Iron);
            Belt(0.315f, 0.225f, 0.19f, 0.04f, dark);
            var mantle = new Cloth { At = new Vector3(0f, 0.45f, 0f), Hem = new Vector2(0.235f, 0.165f), Top = new Vector2(0.085f, 0.075f), Height = 0.15f, Sides = 12 };
            Hang(mantle, Swatch.Iron);
            Stripe(mantle, 0f, 0.16f, team);
            // The stole: two pale strips down the front, each ending in the side's colour and a brass fringe.
            for (int side = -1; side <= 1; side += 2)
            {
                f.Beam(new Vector3(side * 0.052f, 0.585f, 0.085f), new Vector3(side * 0.06f, 0.45f, 0.17f), 0.044f, Swatch.Paint);
                f.Beam(new Vector3(side * 0.06f, 0.45f, 0.17f), new Vector3(side * 0.072f, 0.2f, 0.196f), 0.044f, Swatch.Paint);
                f.Beam(new Vector3(side * 0.072f, 0.21f, 0.197f), new Vector3(side * 0.075f, 0.13f, 0.212f), 0.052f, team);
                if (!lite) f.Beam(new Vector3(side * 0.075f, 0.13f, 0.212f), new Vector3(side * 0.076f, 0.1f, 0.217f), 0.054f, Swatch.Brass);
            }
            if (!lite) Loops(new Vector3(0f, 0.43f, 0.162f), new Vector3(0f, 0.08f, 0.222f), 6, new Vector3(0.016f, 0.016f, 0.016f), Swatch.Brass);
            // The hymn book on a strap at the right hip: a pale page edge and a brass clasp.
            f.Block(new Vector3(0.232f, 0.2f, -0.03f), new Vector3(0.06f, 0.15f, 0.115f), Swatch.Leather, Swatch.Paint);
            f.Block(new Vector3(0.262f, 0.255f, -0.03f), new Vector3(0.012f, 0.035f, 0.035f), Swatch.Brass);
            Scarf(0.6f, 0.078f, Swatch.Paint);
            HeroArm(-1, new Vector3(-0.17f, 0.55f, 0), new Vector3(-0.25f, 0.43f, 0.03f), new Vector3(-0.275f, 0.46f, 0.16f), 0.07f, Swatch.FeltBlack, Swatch.Paint);
            // The staff planted by the left foot, the hoop of rays, the lantern in it, the pennon.
            const float sx = -0.285f, sy = 1.06f, sz = 0.16f;
            f.Beam(new Vector3(sx, 0f, sz + 0.02f), new Vector3(sx, sy - 0.125f, sz), 0.034f, Swatch.Timber);
            if (!lite) f.Beam(new Vector3(sx, 0.4f, sz + 0.012f), new Vector3(sx, 0.52f, sz + 0.009f), 0.046f, Swatch.Leather);
            Hoop(At(sx, sy, sz, 90f), 0.125f, 0.018f, 12, Swatch.Brass);
            for (int i = -2; i <= 2; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                var d = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
                f.Beam(new Vector3(sx, sy, sz) + d * 0.13f, new Vector3(sx, sy, sz) + d * 0.2f, 0.026f, Swatch.Brass);
            }
            f.Block(new Vector3(sx, sy - 0.068f, sz), new Vector3(0.115f, 0.02f, 0.115f), Swatch.Iron);
            f.Block(new Vector3(sx, sy - 0.05f, sz), new Vector3(0.09f, 0.095f, 0.09f), Swatch.GoldFleck);
            f.Taper(new Vector3(sx, sy + 0.045f, sz), new Vector2(0.12f, 0.12f), new Vector2(0.03f, 0.03f), 0.05f, Swatch.Iron, Swatch.Iron);
            f.Quad(new Vector3(sx, 0.67f, sz), new Vector3(sx, 0.91f, sz), new Vector3(sx - 0.16f, 0.88f, sz - 0.05f), new Vector3(sx - 0.15f, 0.72f, sz - 0.05f), team, true);
            f.Quad(new Vector3(sx - 0.15f, 0.72f, sz - 0.05f), new Vector3(sx - 0.16f, 0.88f, sz - 0.05f), new Vector3(sx - 0.27f, 0.84f, sz - 0.02f), new Vector3(sx - 0.2f, 0.77f, sz - 0.03f), team, true);
            HeroArm(1, new Vector3(0.17f, 0.55f, 0), new Vector3(0.235f, 0.43f, -0.02f), new Vector3(0.22f, 0.33f, 0.08f), 0.07f, Swatch.FeltBlack, Swatch.Paint);
            // The pistol hangs along the arm, so raising the arm levels it.
            Revolver(new Vector3(0.22f, 0.33f, 0.08f), new Vector3(0.235f, 0.19f, 0.135f), Swatch.Iron);
            Head(0.62f, 0.7f, 0.08f);
            // Grey hair at the sides and back, under the plate of a hat.
            f.Taper(new Vector3(0, 0.64f, -0.035f), new Vector2(0.15f, 0.08f), new Vector2(0.172f, 0.11f), 0.11f, Swatch.Weathered, Swatch.Weathered);
            Brim(0.765f, 0.33f, 0.33f, 16, Swatch.FeltBlack, 0f, 0f, 0f, 0.17f, team);
            Crown(0.77f, new Vector2(0.105f, 0.105f), new Vector2(0.098f, 0.098f), 0.085f, 0f, Swatch.FeltBlack, Swatch.Paint, 0.035f);
            f.To(Limb.Upper);
        }

        static void Tinkerer(Swatch team, Swatch dark)
        {
            // The Tinkerer: short and round in a leather apron over a shirt in the side's colour, a bowler, brass goggles
            // and a curled moustache, big cuffed gauntlets, and on the back a copper coil tower: three rings growing to
            // the top, a crackling ball over them and a spark prong out on each side. A two-pronged spark fork in hand.
            HeroLegs(0.07f, 0.21f, 0.078f, Swatch.Denim, Swatch.Leather, Swatch.Copper);
            f.Blob(new Vector3(0, 0.33f, 0.01f), new Vector3(0.2f, 0.17f, 0.165f), lite ? 6 : 9, lite ? 3 : 4, team);
            var apron = new Cloth { At = new Vector3(0f, 0.08f, 0.01f), Hem = new Vector2(0.21f, 0.18f), Top = new Vector2(0.2f, 0.172f), Height = 0.26f, Sides = 8, From = -78f, To = 78f };
            Hang(apron, Swatch.Leather);
            f.Taper(new Vector3(0, 0.33f, 0.158f), new Vector2(0.22f, 0.03f), new Vector2(0.14f, 0.03f), 0.13f, Swatch.Leather, Swatch.Leather, new Vector2(0f, -0.055f));
            Belt(0.23f, 0.208f, 0.18f, 0.04f, Swatch.TimberDark);
            if (!lite)
            {
                Stripe(apron, 0f, 0.1f, Swatch.TimberDark);
                // Pockets with tools in them.
                f.Block(new Vector3(-0.09f, 0.13f, 0.178f), new Vector3(0.075f, 0.075f, 0.024f), Swatch.TimberDark);
                f.Block(new Vector3(0.09f, 0.13f, 0.178f), new Vector3(0.075f, 0.075f, 0.024f), Swatch.TimberDark);
                f.Block(new Vector3(-0.105f, 0.16f, 0.18f), new Vector3(0.016f, 0.085f, 0.016f), Swatch.Copper);
                f.Block(new Vector3(-0.077f, 0.16f, 0.18f), new Vector3(0.014f, 0.07f, 0.016f), Swatch.Stone);
                f.Block(new Vector3(0.09f, 0.16f, 0.18f), new Vector3(0.03f, 0.08f, 0.014f), Swatch.Brass);
            }
            // A great wrench through the belt at the left hip.
            f.Beam(new Vector3(-0.215f, 0.06f, 0f), new Vector3(-0.215f, 0.29f, 0.03f), 0.03f, Swatch.Iron);
            f.Block(new Vector3(-0.215f, 0.285f, 0.005f), new Vector3(0.034f, 0.065f, 0.026f), Swatch.Iron);
            f.Block(new Vector3(-0.215f, 0.285f, 0.06f), new Vector3(0.034f, 0.065f, 0.026f), Swatch.Iron);
            // The coil: a brass drum with a dial, a copper mast, rings growing towards the top, the ball over them.
            const float z = -0.215f;
            f.Cylinder(new Vector3(0, 0.17f, z), 0.12f, 0.12f, 0.27f, lite ? 6 : 10, Swatch.Brass, Swatch.Copper);
            if (!lite)
            {
                Hoop(At(0, 0.2f, z), 0.122f, 0.012f, 10, Swatch.Copper);
                f.Block(new Vector3(0f, 0.27f, z - 0.118f), new Vector3(0.08f, 0.08f, 0.02f), Swatch.Paint);
            }
            f.Beam(new Vector3(0, 0.44f, z), new Vector3(0, 0.97f, z), 0.036f, Swatch.Copper);
            Hoop(At(0, 0.58f, z), 0.072f, 0.02f, 8, Swatch.Copper);
            Hoop(At(0, 0.72f, z), 0.105f, 0.022f, 10, Swatch.Copper);
            Hoop(At(0, 0.88f, z), 0.15f, 0.03f, 12, Swatch.Brass);
            f.GlowBlob(new Vector3(0, 1.02f, z), Vector3.one * 0.08f, Swatch.Electric);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Beam(new Vector3(side * 0.09f, 0.4f, z), new Vector3(side * 0.28f, 0.52f, z), 0.03f, Swatch.Copper);
                f.Beam(new Vector3(side * 0.28f, 0.52f, z), new Vector3(side * 0.32f, 0.74f, z), 0.026f, Swatch.Copper);
                f.Block(new Vector3(side * 0.32f, 0.73f, z), new Vector3(0.06f, 0.06f, 0.06f), Swatch.Brass);
            }
            f.Beam(new Vector3(0.09f, 0.38f, -0.14f), new Vector3(0.17f, 0.45f, 0f), 0.024f, Swatch.FeltBlack);
            Scarf(0.46f, 0.085f, dark);
            HeroArm(-1, new Vector3(-0.185f, 0.43f, 0), new Vector3(-0.275f, 0.33f, 0.02f), new Vector3(-0.25f, 0.24f, 0.11f), 0.074f, team, Swatch.Copper, Swatch.Leather);
            HeroArm(1, new Vector3(0.185f, 0.43f, 0), new Vector3(0.27f, 0.33f, 0.05f), new Vector3(0.22f, 0.34f, 0.2f), 0.074f, team, Swatch.Copper, Swatch.Leather);
            // The spark fork: a copper handle, two brass prongs, the spark between them.
            f.Beam(new Vector3(0.21f, 0.29f, 0.13f), new Vector3(0.23f, 0.42f, 0.38f), 0.036f, Swatch.Copper);
            f.Beam(new Vector3(0.17f, 0.415f, 0.375f), new Vector3(0.29f, 0.415f, 0.375f), 0.03f, Swatch.Brass);
            f.Beam(new Vector3(0.18f, 0.42f, 0.38f), new Vector3(0.17f, 0.5f, 0.55f), 0.022f, Swatch.Brass);
            f.Beam(new Vector3(0.28f, 0.42f, 0.38f), new Vector3(0.29f, 0.5f, 0.55f), 0.022f, Swatch.Brass);
            f.GlowBlob(new Vector3(0.23f, 0.475f, 0.49f), Vector3.one * 0.04f, Swatch.Electric);
            Head(0.49f, 0.57f, 0.095f);
            Moustache(0.535f, 0.1f, 0.1f, -0.035f, Swatch.Copper);
            // The bowler, and the goggles down over the eyes.
            Brim(0.632f, 0.155f, 0.17f, 12, Swatch.Felt, 0.035f);
            f.Blob(new Vector3(0, 0.66f, 0), new Vector3(0.112f, 0.115f, 0.118f), lite ? 6 : 9, 4, Swatch.Felt);
            f.Cylinder(new Vector3(0, 0.645f, 0), 0.118f, 0.117f, 0.04f, lite ? 6 : 9, team, team, false);
            f.Block(new Vector3(-0.046f, 0.555f, 0.09f), new Vector3(0.078f, 0.062f, 0.05f), Swatch.Brass);
            f.Block(new Vector3(0.046f, 0.555f, 0.09f), new Vector3(0.078f, 0.062f, 0.05f), Swatch.Brass);
            f.GlowBlock(new Vector3(-0.046f, 0.565f, 0.115f), new Vector3(0.052f, 0.042f, 0.008f), Swatch.Electric);
            f.GlowBlock(new Vector3(0.046f, 0.565f, 0.115f), new Vector3(0.052f, 0.042f, 0.008f), Swatch.Electric);
            f.To(Limb.Upper);
        }

        static void Prospector(Swatch team, Swatch dark)
        {
            // The Prospector: the broadest of them, a white beard to the belt under a miner's dome with a brass lamp, a
            // shirt in the side's colour under braces, a pack stacked with a bedroll, a kettle and a bundle of dynamite,
            // a gold pan worn on the left arm as a shield, and a great pickaxe up.
            HeroLegs(0.09f, 0.27f, 0.098f, Swatch.Denim, Swatch.Leather, Swatch.TimberDark);
            if (!lite)
            {
                f.To(Limb.LegL);
                f.Block(new Vector3(-0.09f, 0.13f, 0.058f), new Vector3(0.085f, 0.07f, 0.02f), Swatch.Canvas);
                f.To(Limb.LegR);
                f.Block(new Vector3(0.09f, 0.13f, 0.058f), new Vector3(0.085f, 0.07f, 0.02f), Swatch.Canvas);
                f.To(Limb.Upper);
            }
            Trunk(0.24f, new Vector2(0.205f, 0.15f), new Vector2(0.235f, 0.14f), 0.32f, team, 10);
            f.Beam(new Vector3(-0.12f, 0.28f, 0.14f), new Vector3(-0.13f, 0.555f, 0.12f), 0.034f, Swatch.Leather);
            f.Beam(new Vector3(0.12f, 0.28f, 0.14f), new Vector3(0.13f, 0.555f, 0.12f), 0.034f, Swatch.Leather);
            Belt(0.255f, 0.214f, 0.158f, 0.05f, Swatch.Leather);
            // A poke of dust on the belt, gold showing, and two sticks beside it.
            f.Taper(new Vector3(0.17f, 0.165f, 0.11f), new Vector2(0.09f, 0.08f), new Vector2(0.06f, 0.055f), 0.1f, Swatch.Canvas, Swatch.GoldFleck);
            if (!lite)
            {
                f.Block(new Vector3(-0.15f, 0.2f, 0.135f), new Vector3(0.032f, 0.12f, 0.032f), Swatch.Brick);
                f.Block(new Vector3(-0.11f, 0.2f, 0.152f), new Vector3(0.032f, 0.12f, 0.032f), Swatch.Brick);
            }
            // The pack: canvas with leather straps, the bedroll across it wider than the shoulders, the dynamite on top.
            f.Taper(new Vector3(0, 0.25f, -0.225f), new Vector2(0.36f, 0.17f), new Vector2(0.32f, 0.14f), 0.3f, Swatch.Canvas, Swatch.Leather);
            f.Beam(new Vector3(-0.3f, 0.61f, -0.21f), new Vector3(0.3f, 0.61f, -0.21f), 0.135f, dark);
            f.Block(new Vector3(-0.15f, 0.536f, -0.21f), new Vector3(0.034f, 0.15f, 0.152f), Swatch.Leather);
            f.Block(new Vector3(0.15f, 0.536f, -0.21f), new Vector3(0.034f, 0.15f, 0.152f), Swatch.Leather);
            for (int i = -1; i <= 1; i++) f.Beam(new Vector3(i * 0.05f, 0.7f, -0.3f), new Vector3(i * 0.05f, 0.7f, -0.12f), 0.044f, Swatch.Brick);
            if (!lite)
            {
                f.Block(new Vector3(0f, 0.672f, -0.21f), new Vector3(0.17f, 0.058f, 0.03f), Swatch.Hay);
                f.Beam(new Vector3(0f, 0.7f, -0.3f), new Vector3(0.03f, 0.76f, -0.34f), 0.014f, Swatch.Hay);
                // The kettle swinging from the pack's corner.
                f.Cylinder(new Vector3(0.22f, 0.3f, -0.26f), 0.052f, 0.042f, 0.08f, 7, Swatch.Iron, Swatch.Stone);
                f.Block(new Vector3(0f, 0.3f, -0.315f), new Vector3(0.14f, 0.12f, 0.02f), Swatch.Leather);
            }
            Scarf(0.555f, 0.105f, dark);
            HeroArm(-1, new Vector3(-0.255f, 0.51f, 0), new Vector3(-0.32f, 0.4f, 0.08f), new Vector3(-0.29f, 0.38f, 0.2f), 0.092f, team, Swatch.Shirt, Swatch.Leather);
            // The gold pan, its bottom to the enemy, a raised rim and a fleck of gold.
            f.Push(At(-0.3f, 0.37f, 0.24f, 90f));
            f.Cylinder(Vector3.zero, 0.205f, 0.135f, 0.055f, lite ? 8 : 12, Swatch.Brass, Swatch.GoldFleck);
            f.Pop();
            f.Push(At(-0.3f, 0.37f, 0.24f, -90f));
            f.Cylinder(Vector3.zero, 0.2f, 0.2f, 0.002f, lite ? 8 : 12, Swatch.Copper, Swatch.Copper);
            f.Pop();
            Hoop(At(-0.3f, 0.37f, 0.24f, 90f), 0.205f, 0.016f, 12, Swatch.GoldFleck);
            f.Beam(new Vector3(-0.42f, 0.37f, 0.225f), new Vector3(-0.18f, 0.37f, 0.225f), 0.03f, Swatch.Leather);
            HeroArm(1, new Vector3(0.255f, 0.51f, 0), new Vector3(0.33f, 0.41f, 0.02f), new Vector3(0.27f, 0.42f, 0.15f), 0.092f, team, Swatch.Shirt, Swatch.Leather);
            // The pickaxe: haft up from the fist, a curved iron head across the top, drawn to two points.
            f.Beam(new Vector3(0.275f, 0.22f, 0.17f), new Vector3(0.25f, 0.95f, 0.07f), 0.042f, Swatch.Timber);
            f.Beam(new Vector3(0.252f, 0.91f, 0.075f), new Vector3(0.252f, 0.88f, 0.25f), 0.056f, Swatch.Iron);
            f.Beam(new Vector3(0.252f, 0.88f, 0.25f), new Vector3(0.252f, 0.79f, 0.38f), 0.036f, Swatch.Stone);
            f.Beam(new Vector3(0.252f, 0.91f, 0.075f), new Vector3(0.252f, 0.88f, -0.1f), 0.056f, Swatch.Iron);
            f.Beam(new Vector3(0.252f, 0.88f, -0.1f), new Vector3(0.252f, 0.79f, -0.23f), 0.036f, Swatch.Stone);
            f.Block(new Vector3(0.252f, 0.865f, 0.075f), new Vector3(0.075f, 0.085f, 0.085f), Swatch.Iron);
            Head(0.59f, 0.67f, 0.1f);
            // The beard, in two falls, and the moustache over it.
            f.Taper(new Vector3(0, 0.36f, 0.165f), new Vector2(0.05f, 0.03f), new Vector2(0.2f, 0.09f), 0.17f, Swatch.Paint, Swatch.Paint, new Vector2(0f, -0.03f));
            f.Blob(new Vector3(0, 0.595f, 0.07f), new Vector3(0.12f, 0.085f, 0.085f), lite ? 5 : 7, 3, Swatch.Paint);
            Moustache(0.642f, 0.115f, 0.075f, 0.03f, Swatch.Weathered);
            // The miner's dome: a short rolled rim, a ridge over the top, ear flaps, and the lamp on the front.
            Brim(0.735f, 0.145f, 0.16f, 10, Swatch.Leather);
            f.Blob(new Vector3(0, 0.75f, 0), new Vector3(0.122f, 0.12f, 0.128f), lite ? 6 : 9, 4, Swatch.Leather);
            if (!lite)
            {
                f.Block(new Vector3(0, 0.84f, 0f), new Vector3(0.03f, 0.042f, 0.14f), Swatch.TimberDark);
                f.Block(new Vector3(-0.104f, 0.65f, -0.01f), new Vector3(0.024f, 0.09f, 0.07f), Swatch.TimberDark);
                f.Block(new Vector3(0.104f, 0.65f, -0.01f), new Vector3(0.024f, 0.09f, 0.07f), Swatch.TimberDark);
            }
            f.Push(At(0f, 0.805f, 0.1f, 80f));
            f.Cylinder(Vector3.zero, 0.035f, 0.06f, 0.045f, 8, Swatch.Brass, Swatch.Brass);
            f.Pop();
            f.Blob(new Vector3(0, 0.815f, 0.145f), Vector3.one * 0.042f, 6, 3, Swatch.GoldFleck);
            f.To(Limb.Upper);
        }

        static void Outlaw(Swatch team, Swatch dark)
        {
            // The Outlaw: lean under a low black hat with two long pale plumes swept back off it, a blanket in the side's
            // colour with pale stripes hanging to four corners, crossed gunbelts below it, a mask over the face with its
            // tails flying behind, and a long pistol hanging at each hip.
            HeroLegs(0.052f, 0.35f, 0.064f, Swatch.TimberDark, Swatch.FeltBlack, Swatch.Leather);
            Spurs(0.052f, 0.064f);
            Trunk(0.32f, new Vector2(0.1f, 0.07f), new Vector2(0.11f, 0.075f), 0.25f, Swatch.FeltBlack);
            // Two gunbelts crossed over the hips, cartridges in their loops, a buckle where they meet, two holsters.
            f.Beam(new Vector3(-0.135f, 0.38f, 0.08f), new Vector3(0.135f, 0.3f, 0.08f), 0.042f, Swatch.Leather);
            f.Beam(new Vector3(0.135f, 0.38f, 0.084f), new Vector3(-0.135f, 0.3f, 0.084f), 0.042f, Swatch.Leather);
            Loops(new Vector3(0.125f, 0.365f, 0.106f), new Vector3(0.03f, 0.335f, 0.106f), 3, new Vector3(0.014f, 0.03f, 0.014f), Swatch.Brass);
            Loops(new Vector3(-0.125f, 0.365f, 0.106f), new Vector3(-0.03f, 0.335f, 0.106f), 3, new Vector3(0.014f, 0.03f, 0.014f), Swatch.Brass);
            f.Block(new Vector3(0, 0.31f, 0.1f), new Vector3(0.056f, 0.05f, 0.02f), Swatch.Brass);
            Holster(-0.135f, 0.18f, 0.02f);
            Holster(0.135f, 0.18f, 0.02f);
            // The blanket: corners front, back and at each shoulder; a dark edge, two pale stripes.
            var blanket = new Cloth { At = new Vector3(0f, 0.27f, 0f), Hem = new Vector2(0.35f, 0.33f), Top = new Vector2(0.085f, 0.075f), Height = 0.33f, Sides = 12, Lift = 0.18f, Blanket = true };
            Hang(blanket, team);
            Stripe(blanket, 0f, 0.1f, Swatch.FeltBlack);
            Stripe(blanket, 0.2f, 0.32f, Swatch.Canvas);
            if (!lite) Stripe(blanket, 0.42f, 0.48f, Swatch.Canvas);
            Stripe(blanket, 0.6f, 0.72f, dark);
            // Each pistol hangs along its arm, so raising the arm levels it.
            for (int side = -1; side <= 1; side += 2)
            {
                HeroArm(side, new Vector3(side * 0.14f, 0.52f, 0), new Vector3(side * 0.28f, 0.42f, -0.01f), new Vector3(side * 0.3f, 0.3f, 0.06f), 0.06f, Swatch.FeltBlack, Swatch.Leather, Swatch.FeltBlack);
                Revolver(new Vector3(side * 0.3f, 0.3f, 0.06f), new Vector3(side * 0.31f, 0.11f, 0.112f), Swatch.Stone);
            }
            Head(0.62f, 0.71f, 0.078f);
            // The mask, and its tails behind.
            f.Cylinder(new Vector3(0, 0.63f, 0), 0.086f, 0.085f, 0.085f, 8, dark, dark);
            f.Taper(new Vector3(0, 0.585f, 0.062f), new Vector2(0.06f, 0.03f), new Vector2(0.15f, 0.05f), 0.09f, dark, dark);
            f.Beam(new Vector3(0.01f, 0.68f, -0.078f), new Vector3(0.07f, 0.61f, -0.24f), 0.034f, dark);
            f.Beam(new Vector3(-0.01f, 0.68f, -0.078f), new Vector3(-0.03f, 0.56f, -0.22f), 0.03f, dark);
            Brim(0.768f, 0.245f, 0.215f, 14, Swatch.FeltBlack, 0.05f, -0.035f, 0.03f);
            Crown(0.772f, new Vector2(0.09f, 0.1f), new Vector2(0.07f, 0.085f), 0.085f, 0.03f, Swatch.FeltBlack, Swatch.Brass, 0.026f);
            Plume(new Vector3(0.085f, 0.79f, 0.01f), new Vector3(0.19f, 0.95f, -0.14f), new Vector3(0.27f, 0.97f, -0.38f), 0.1f, Swatch.Paint);
            Plume(new Vector3(0.08f, 0.79f, -0.03f), new Vector3(0.12f, 0.9f, -0.18f), new Vector3(0.13f, 0.84f, -0.38f), 0.08f, Swatch.Weathered);
            f.To(Limb.Upper);
        }

        /// <summary>A long feather from its quill over a bend to its tip, broad in the middle, seen from both sides.</summary>
        static void Plume(Vector3 quill, Vector3 bend, Vector3 tip, float width, Swatch s)
        {
            // Set on the slant, so it is broad from above and from the side.
            var side = (Vector3.Cross(tip - quill, Vector3.up).normalized + Vector3.up * 0.8f).normalized * width * 0.5f;
            f.Quad(quill - side * 0.3f, bend - side, bend + side, quill + side * 0.3f, s, true);
            f.Quad(bend - side, tip - side * 0.25f, tip + side * 0.25f, bend + side, s, true);
        }

        static void Wrangler(Swatch team, Swatch dark)
        {
            // The Wrangler: a tall pale hat rolled up hard at both sides, a spotted hide vest over a shirt in the side's
            // colour, woolly chaps flared wide at the boot, a fat coil of rope slung over one shoulder and across the
            // body, and a great loop swung up overhead.
            HeroLegs(0.08f, 0.3f, 0.086f, Swatch.Leather, Swatch.Leather, Swatch.TimberDark);
            for (int side = -1; side <= 1; side += 2)
            {
                f.To(side < 0 ? Limb.LegL : Limb.LegR);
                var wool = new Cloth { At = new Vector3(side * 0.115f, 0.05f, 0f), Hem = new Vector2(0.125f, 0.13f), Top = new Vector2(0.095f, 0.095f), Height = 0.14f, Sides = 10, Ragged = 0.035f };
                Hang(wool, Swatch.Canvas);
                wool.At.y = 0.16f; wool.Hem = new Vector2(0.11f, 0.115f); wool.Top = new Vector2(0.068f, 0.075f);
                Hang(wool, Swatch.Canvas);
            }
            Spurs(0.08f, 0.086f);
            Trunk(0.28f, new Vector2(0.17f, 0.115f), new Vector2(0.195f, 0.115f), 0.3f, team, 10);
            var vest = new Cloth { At = new Vector3(0f, 0.33f, 0f), Hem = new Vector2(0.192f, 0.132f), Top = new Vector2(0.19f, 0.12f), Height = 0.22f, Sides = 10, From = 26f, To = 334f };
            Hang(vest, Swatch.HorseDark);
            // Pale patches on the hide.
            f.Block(new Vector3(0.06f, 0.42f, -0.13f), new Vector3(0.1f, 0.09f, 0.014f), Swatch.Canvas);
            if (!lite)
            {
                f.Block(new Vector3(-0.08f, 0.36f, -0.133f), new Vector3(0.07f, 0.07f, 0.014f), Swatch.Canvas);
                f.Block(new Vector3(0.115f, 0.36f, 0.115f), new Vector3(0.05f, 0.07f, 0.014f), Swatch.Canvas);
            }
            Belt(0.285f, 0.185f, 0.13f, 0.05f, Swatch.TimberDark);
            // The spare rope: a double coil from the left shoulder to the right hip, round the whole body.
            var sling = Matrix4x4.TRS(new Vector3(0.0f, 0.42f, 0f), Quaternion.Euler(0f, 0f, -42f), new Vector3(1.12f, 1f, 0.78f));
            Hoop(sling, 0.225f, 0.03f, 12, Swatch.Hay);
            if (!lite) Hoop(sling * Matrix4x4.Translate(new Vector3(0f, 0.048f, 0f)), 0.212f, 0.026f, 12, Swatch.Plank);
            Scarf(0.59f, 0.1f, dark);
            HeroArm(-1, new Vector3(-0.215f, 0.55f, 0), new Vector3(-0.3f, 0.43f, 0f), new Vector3(-0.26f, 0.34f, 0.1f), 0.082f, team, Swatch.Leather, Swatch.Leather);
            HeroArm(1, new Vector3(0.215f, 0.55f, 0), new Vector3(0.33f, 0.7f, 0f), new Vector3(0.3f, 0.9f, 0.04f), 0.082f, team, Swatch.Leather, Swatch.Leather);
            if (!lite)
                // A fringe hanging from the raised sleeve.
                for (int i = 0; i < 4; i++)
                    f.Beam(Vector3.Lerp(new Vector3(0.25f, 0.57f, 0f), new Vector3(0.34f, 0.72f, 0f), i / 3f), Vector3.Lerp(new Vector3(0.27f, 0.48f, 0f), new Vector3(0.4f, 0.61f, 0f), i / 3f), 0.018f, Swatch.Canvas);
            // The lariat: a loop overhead clear of the hat, the rope from the fist to its rim, the slack down behind.
            Hoop(At(0.36f, 1.06f, 0.02f, 8f, 0f, 14f), 0.25f, 0.02f, 16, Swatch.Hay);
            f.Beam(new Vector3(0.3f, 0.9f, 0.04f), new Vector3(0.13f, 1.0f, 0.06f), 0.026f, Swatch.Hay);
            f.Beam(new Vector3(0.3f, 0.88f, 0.03f), new Vector3(0.42f, 0.64f, -0.08f), 0.022f, Swatch.Hay);
            f.Beam(new Vector3(0.42f, 0.64f, -0.08f), new Vector3(0.36f, 0.46f, -0.14f), 0.022f, Swatch.Hay);
            Head(0.62f, 0.71f, 0.092f);
            Moustache(0.682f, 0.094f, 0.08f, 0.02f, Swatch.HorseDark);
            Brim(0.778f, 0.235f, 0.225f, 14, Swatch.Canvas, 0.14f, -0.03f, -0.02f);
            Crown(0.783f, new Vector2(0.098f, 0.112f), new Vector2(0.085f, 0.095f), 0.17f, 0.06f, Swatch.Canvas, team, 0.05f);
            f.To(Limb.Upper);
        }

        /// <summary>A burning fuse end: a bright flame. Painted, not on the glow material, which only burns electric blue.</summary>
        static void Spark(Vector3 at, float r)
        {
            f.Blob(at, new Vector3(r * 0.5f, r, r * 0.5f), 5, 2, Swatch.GoldFleck);
            f.Blob(at - Vector3.up * r * 0.3f, new Vector3(r * 0.62f, r * 0.5f, r * 0.62f), 5, 2, Swatch.HardHat);
        }

        static void Sapper(Swatch team, Swatch dark)
        {
            // The Sapper: squat in an olive jacket with a thick blast collar, a leather skullcap with ear flaps and
            // goggles pushed up, a bandolier of red sticks, a powder keg as big as the body with a band in the side's
            // colour carried on the left shoulder, its fuse already lit, a plunger box on the back, sticks in hand.
            HeroLegs(0.078f, 0.24f, 0.086f, Swatch.Denim, Swatch.Leather, Swatch.TimberDark);
            if (!lite)
            {
                f.To(Limb.LegL);
                f.Block(new Vector3(-0.078f, 0.12f, 0.052f), new Vector3(0.08f, 0.065f, 0.022f), Swatch.Leather);
                f.To(Limb.LegR);
                f.Block(new Vector3(0.078f, 0.12f, 0.052f), new Vector3(0.08f, 0.065f, 0.022f), Swatch.Leather);
                f.To(Limb.Upper);
            }
            Trunk(0.22f, new Vector2(0.17f, 0.125f), new Vector2(0.18f, 0.12f), 0.29f, Swatch.Juniper, 10);
            var jacket = new Cloth { At = new Vector3(0f, 0.14f, 0f), Hem = new Vector2(0.215f, 0.17f), Top = new Vector2(0.175f, 0.13f), Height = 0.13f, Sides = 10, From = 16f, To = 344f };
            Hang(jacket, Swatch.Juniper);
            if (!lite) Stripe(jacket, 0f, 0.2f, team);
            Belt(0.255f, 0.182f, 0.135f, 0.042f, Swatch.Leather);
            f.Beam(new Vector3(-0.15f, 0.48f, 0.125f), new Vector3(0.16f, 0.27f, 0.135f), 0.044f, Swatch.Leather);
            Loops(new Vector3(-0.14f, 0.435f, 0.155f), new Vector3(0.16f, 0.235f, 0.16f), 5, new Vector3(0.036f, 0.1f, 0.036f), Swatch.Brick);
            if (!lite) Hoop(At(0.215f, 0.2f, 0f, 0f, 0f, 90f), 0.06f, 0.018f, 8, Swatch.Hay); // a coil of fuse at the hip
            // The plunger box strapped on the back, its T handle up behind the right shoulder.
            f.Block(new Vector3(0.05f, 0.24f, -0.2f), new Vector3(0.24f, 0.2f, 0.14f), Swatch.Timber, Swatch.TimberDark);
            f.Beam(new Vector3(0.1f, 0.44f, -0.2f), new Vector3(0.1f, 0.63f, -0.2f), 0.026f, Swatch.Iron);
            f.Beam(new Vector3(0.015f, 0.63f, -0.2f), new Vector3(0.185f, 0.63f, -0.2f), 0.034f, Swatch.Brick);
            // The blast collar, standing round the neck.
            Hoop(At(0f, 0.53f, 0f), 0.115f, 0.045f, 10, Swatch.Leather);
            // The keg on the left shoulder: two bulged halves, iron hoops, the band, the fuse out of the front.
            const float kx = -0.25f, ky = 0.67f, kz = -0.02f;
            int staves = lite ? 8 : 10;
            for (int end = -1; end <= 1; end += 2)
            {
                f.Push(At(kx, ky, kz, end * 90f));
                f.Cylinder(Vector3.zero, 0.165f, 0.13f, 0.23f, staves, Swatch.Plank, Swatch.TimberDark);
                if (!lite) f.Cylinder(new Vector3(0, 0.15f, 0), 0.15f, 0.142f, 0.035f, staves, Swatch.Iron, Swatch.Iron, false);
                f.Pop();
            }
            f.Push(At(kx, ky, kz, 90f));
            f.Cylinder(new Vector3(0, -0.055f, 0), 0.172f, 0.172f, 0.11f, staves, team, team, false);
            f.Pop();
            f.Beam(new Vector3(kx, ky, kz + 0.23f), new Vector3(kx + 0.02f, ky + 0.1f, kz + 0.31f), 0.018f, Swatch.Canvas);
            Spark(new Vector3(kx + 0.02f, ky + 0.12f, kz + 0.32f), 0.075f);
            // The left arm up, steadying the keg.
            HeroArm(-1, new Vector3(-0.2f, 0.46f, 0), new Vector3(-0.36f, 0.42f, 0.08f), new Vector3(-0.4f, 0.6f, 0.11f), 0.078f, Swatch.Juniper, Swatch.Leather, Swatch.Leather);
            HeroArm(1, new Vector3(0.2f, 0.46f, 0), new Vector3(0.285f, 0.36f, 0.06f), new Vector3(0.23f, 0.42f, 0.22f), 0.078f, Swatch.Juniper, Swatch.Leather, Swatch.Leather);
            // Three sticks tied together, the fuse lit.
            f.Beam(new Vector3(0.21f, 0.36f, 0.22f), new Vector3(0.21f, 0.53f, 0.26f), 0.042f, Swatch.Brick);
            f.Beam(new Vector3(0.255f, 0.36f, 0.22f), new Vector3(0.255f, 0.53f, 0.26f), 0.042f, Swatch.Brick);
            f.Beam(new Vector3(0.232f, 0.36f, 0.26f), new Vector3(0.232f, 0.53f, 0.3f), 0.042f, Swatch.Brick);
            if (!lite) f.Beam(new Vector3(0.232f, 0.46f, 0.255f), new Vector3(0.232f, 0.485f, 0.26f), 0.1f, Swatch.Canvas);
            f.Beam(new Vector3(0.232f, 0.53f, 0.275f), new Vector3(0.245f, 0.6f, 0.3f), 0.014f, Swatch.Canvas);
            Spark(new Vector3(0.248f, 0.62f, 0.308f), 0.07f);
            Head(0.55f, 0.63f, 0.092f);
            // Soot-black stubble on the chin.
            f.Blob(new Vector3(0, 0.583f, 0.04f), new Vector3(0.076f, 0.042f, 0.062f), 6, 3, Swatch.FeltBlack);
            // The skullcap in the side's colour, its seam and flaps, the goggles pushed up on it.
            f.Blob(new Vector3(0, 0.675f, -0.008f), new Vector3(0.108f, 0.1f, 0.112f), lite ? 6 : 9, 4, team);
            f.Block(new Vector3(0f, 0.685f, -0.008f), new Vector3(0.03f, 0.1f, 0.2f), dark);
            f.Block(new Vector3(-0.1f, 0.57f, -0.012f), new Vector3(0.028f, 0.12f, 0.085f), Swatch.Leather);
            f.Block(new Vector3(0.1f, 0.57f, -0.012f), new Vector3(0.028f, 0.12f, 0.085f), Swatch.Leather);
            f.Cylinder(new Vector3(0, 0.69f, -0.006f), 0.112f, 0.11f, 0.03f, 8, Swatch.FeltBlack, Swatch.FeltBlack, false);
            f.Block(new Vector3(-0.05f, 0.682f, 0.09f), new Vector3(0.082f, 0.062f, 0.045f), Swatch.Brass);
            f.Block(new Vector3(0.05f, 0.682f, 0.09f), new Vector3(0.082f, 0.062f, 0.045f), Swatch.Brass);
            f.Block(new Vector3(-0.05f, 0.692f, 0.112f), new Vector3(0.054f, 0.042f, 0.008f), Swatch.Window);
            f.Block(new Vector3(0.05f, 0.692f, 0.112f), new Vector3(0.054f, 0.042f, 0.008f), Swatch.Window);
            f.To(Limb.Upper);
        }

        static void Sawbones(Swatch team, Swatch dark)
        {
            // The Sawbones: thin and tall under a crooked stovepipe with a head mirror, a long white coat open over a
            // waistcoat, a short tippet in the side's colour, a bone saw across the back, a great doctor's bag with a
            // green cross in one hand and a fat bottle of green tonic in the other.
            HeroLegs(0.05f, 0.33f, 0.062f, Swatch.FeltBlack, Swatch.FeltBlack, Swatch.Paint);
            Trunk(0.31f, new Vector2(0.11f, 0.075f), new Vector2(0.13f, 0.08f), 0.28f, team);
            if (!lite)
            {
                Loops(new Vector3(0f, 0.52f, 0.082f), new Vector3(0f, 0.32f, 0.08f), 4, new Vector3(0.016f, 0.016f, 0.014f), Swatch.Brass);
                f.Beam(new Vector3(0.01f, 0.4f, 0.088f), new Vector3(0.075f, 0.375f, 0.075f), 0.012f, Swatch.Brass); // a watch chain
            }
            var coat = new Cloth { At = new Vector3(0f, 0.08f, 0f), Hem = new Vector2(0.235f, 0.18f), Top = new Vector2(0.15f, 0.098f), Height = 0.49f, Sides = 12, From = 25f, To = 335f, Sweep = 0.06f };
            Hang(coat, Swatch.Snow);
            if (!lite)
            {
                // Turned-back lapels, and a pocket with a stethoscope's brass end out of it.
                f.Beam(new Vector3(-0.05f, 0.56f, 0.1f), new Vector3(-0.08f, 0.36f, 0.125f), 0.034f, Swatch.Paint);
                f.Beam(new Vector3(0.05f, 0.56f, 0.1f), new Vector3(0.08f, 0.36f, 0.125f), 0.034f, Swatch.Paint);
                f.Block(new Vector3(0.14f, 0.22f, 0.125f), new Vector3(0.075f, 0.07f, 0.02f), Swatch.Paint);
                f.Block(new Vector3(0.14f, 0.28f, 0.13f), new Vector3(0.02f, 0.04f, 0.02f), Swatch.Brass);
            }
            var tippet = new Cloth { At = new Vector3(0f, 0.47f, 0f), Hem = new Vector2(0.21f, 0.15f), Top = new Vector2(0.08f, 0.07f), Height = 0.12f, Sides = 12, From = 18f, To = 342f };
            Hang(tippet, team);
            Stripe(tippet, 0f, 0.18f, dark);
            // The bone saw slung across the back: a timber bow, its handle, and the blade.
            f.Beam(new Vector3(-0.19f, 0.26f, -0.175f), new Vector3(0.19f, 0.6f, -0.175f), 0.036f, Swatch.Timber);
            f.Beam(new Vector3(-0.145f, 0.19f, -0.18f), new Vector3(0.235f, 0.53f, -0.18f), 0.022f, Swatch.Stone);
            f.Beam(new Vector3(0.19f, 0.6f, -0.177f), new Vector3(0.235f, 0.53f, -0.177f), 0.03f, Swatch.Timber);
            f.Beam(new Vector3(-0.19f, 0.26f, -0.177f), new Vector3(-0.145f, 0.19f, -0.177f), 0.03f, Swatch.Timber);
            Scarf(0.6f, 0.07f, Swatch.FeltBlack);
            HeroArm(-1, new Vector3(-0.17f, 0.55f, 0), new Vector3(-0.25f, 0.44f, 0f), new Vector3(-0.265f, 0.34f, 0.05f), 0.062f, Swatch.Snow, team, Swatch.FeltBlack);
            // The bag: brown leather drawn to a brass-bound mouth, a handle, the green cross on its side and its top.
            const float bx = -0.27f, bz = 0.06f;
            f.Block(new Vector3(bx, 0.1f, bz), new Vector3(0.18f, 0.12f, 0.29f), Swatch.Leather);
            f.Taper(new Vector3(bx, 0.22f, bz), new Vector2(0.18f, 0.29f), new Vector2(0.1f, 0.27f), 0.055f, Swatch.Leather, Swatch.Snow);
            f.Block(new Vector3(bx, 0.275f, bz), new Vector3(0.034f, 0.012f, 0.13f), Swatch.Leaf);
            f.Block(new Vector3(bx, 0.275f, bz), new Vector3(0.09f, 0.012f, 0.04f), Swatch.Leaf);
            f.Beam(new Vector3(bx, 0.27f, bz - 0.07f), new Vector3(bx, 0.335f, bz - 0.035f), 0.018f, Swatch.Brass);
            f.Beam(new Vector3(bx, 0.27f, bz + 0.07f), new Vector3(bx, 0.335f, bz + 0.035f), 0.018f, Swatch.Brass);
            f.Beam(new Vector3(bx, 0.335f, bz - 0.04f), new Vector3(bx, 0.335f, bz + 0.04f), 0.024f, Swatch.FeltBlack);
            f.Block(new Vector3(bx - 0.094f, 0.105f, bz), new Vector3(0.01f, 0.11f, 0.13f), Swatch.Snow);
            f.Block(new Vector3(bx - 0.102f, 0.115f, bz), new Vector3(0.008f, 0.09f, 0.032f), Swatch.Leaf);
            f.Block(new Vector3(bx - 0.102f, 0.145f, bz), new Vector3(0.008f, 0.03f, 0.1f), Swatch.Leaf);
            HeroArm(1, new Vector3(0.17f, 0.55f, 0), new Vector3(0.26f, 0.44f, 0.04f), new Vector3(0.215f, 0.46f, 0.23f), 0.062f, Swatch.Snow, team, Swatch.FeltBlack);
            // The tonic: a fat green bottle, a pale label, a cork.
            f.Cylinder(new Vector3(0.215f, 0.43f, 0.28f), 0.055f, 0.055f, 0.11f, 8, Swatch.Cactus, Swatch.Cactus);
            f.Cylinder(new Vector3(0.215f, 0.54f, 0.28f), 0.055f, 0.022f, 0.04f, 8, Swatch.Cactus, Swatch.Cactus);
            f.Cylinder(new Vector3(0.215f, 0.58f, 0.28f), 0.024f, 0.024f, 0.045f, 6, Swatch.Timber, Swatch.Plank);
            if (!lite) f.Cylinder(new Vector3(0.215f, 0.46f, 0.28f), 0.058f, 0.058f, 0.05f, 8, Swatch.Snow, Swatch.Snow, false);
            Head(0.62f, 0.69f, 0.078f);
            // Round spectacles, side whiskers, a pointed grey beard.
            f.Block(new Vector3(-0.036f, 0.675f, 0.078f), new Vector3(0.056f, 0.044f, 0.012f), Swatch.Brass);
            f.Block(new Vector3(0.036f, 0.675f, 0.078f), new Vector3(0.056f, 0.044f, 0.012f), Swatch.Brass);
            if (!lite)
            {
                f.Block(new Vector3(-0.036f, 0.682f, 0.085f), new Vector3(0.036f, 0.028f, 0.01f), Swatch.Window);
                f.Block(new Vector3(0.036f, 0.682f, 0.085f), new Vector3(0.036f, 0.028f, 0.01f), Swatch.Window);
            }
            f.Taper(new Vector3(0, 0.555f, 0.09f), new Vector2(0.015f, 0.015f), new Vector2(0.085f, 0.05f), 0.085f, Swatch.Weathered, Swatch.Weathered, new Vector2(0f, -0.03f));
            f.Taper(new Vector3(0, 0.64f, -0.03f), new Vector2(0.15f, 0.08f), new Vector2(0.168f, 0.1f), 0.1f, Swatch.Weathered, Swatch.Weathered);
            // The stovepipe: a narrow brim, a tall pipe widening to the top and leaning, a deep band, the mirror.
            f.Push(Matrix4x4.TRS(new Vector3(0f, 0.75f, 0f), Quaternion.Euler(-5f, 0f, -6f), Vector3.one));
            Brim(0f, 0.15f, 0.16f, 12, Swatch.FeltBlack, 0.02f);
            Crown(0.004f, new Vector2(0.08f, 0.08f), new Vector2(0.104f, 0.104f), 0.33f, 0f, Swatch.FeltBlack, team, 0.085f);
            f.Push(At(0f, 0.11f, 0.083f, 82f));
            f.Cylinder(Vector3.zero, 0.042f, 0.042f, 0.018f, 8, Swatch.Brass, Swatch.Stone);
            f.Pop();
            f.Pop();
            f.To(Limb.Upper);
        }

        static Mesh barChip;
        static readonly System.Collections.Generic.Dictionary<int, Mesh> barTicks = new System.Collections.Generic.Dictionary<int, Mesh>();

        /// <summary>The pale strip behind a hero's fill that shows health just lost, then shrinks after it.</summary>
        public static Mesh HeroBarChip()
        {
            if (barChip != null) return barChip;
            var k = new MeshKit();
            const float h = 0.11f;
            k.Quad(new Vector3(0, 0, -0.001f), new Vector3(0, h, -0.001f), new Vector3(1, h, -0.001f), new Vector3(1, 0, -0.001f), Swatch.Paint, 0.6f, 1f, true);
            barChip = k.ToMesh("Hero bar chip");
            return barChip;
        }

        /// <summary>Dark tick marks splitting a hero's bar into count equal parts (count - 1 ticks), so health reads as blocks.</summary>
        public static Mesh HeroBarTicks(int count)
        {
            count = Mathf.Clamp(count, 1, 16);
            if (barTicks.TryGetValue(count, out var cached) && cached != null) return cached;
            var k = new MeshKit();
            const float h = 0.11f, w = 0.012f;
            for (int i = 1; i < count; i++)
            {
                float x = i / (float)count;
                k.Quad(new Vector3(x - w, 0, -0.004f), new Vector3(x - w, h, -0.004f), new Vector3(x + w, h, -0.004f), new Vector3(x + w, 0, -0.004f), Swatch.FeltBlack, 0.2f, 0.4f, true);
            }
            if (count == 1) k.Quad(Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, Swatch.FeltBlack);
            var mesh = k.ToMesh("Hero bar ticks " + count);
            barTicks[count] = mesh;
            return mesh;
        }

        /// <summary>
        /// The back (0) and fill (1) meshes of a hero's health bar, a flat bar one unit wide whose fill starts at x = 0
        /// and grows to x = 1, so scaling the fill's x scale shows the health left.
        /// </summary>
        public static Mesh HeroBarMesh(int part)
        {
            var cached = part == 0 ? barBack : barFill;
            if (cached != null) return cached;
            var k = new MeshKit();
            const float h = 0.11f;
            if (part == 0) k.Quad(new Vector3(-0.03f, -0.03f, 0), new Vector3(-0.03f, h + 0.03f, 0), new Vector3(1.03f, h + 0.03f, 0), new Vector3(1.03f, -0.03f, 0), Swatch.FeltBlack, 0.2f, 1f, true);
            else k.Quad(new Vector3(0, 0, -0.002f), new Vector3(0, h, -0.002f), new Vector3(1, h, -0.002f), new Vector3(1, 0, -0.002f), Swatch.Crop, 0.2f, 1f, true);
            var mesh = k.ToMesh(part == 0 ? "Hero bar back" : "Hero bar fill");
            if (part == 0) barBack = mesh; else barFill = mesh;
            return mesh;
        }
    }
}
