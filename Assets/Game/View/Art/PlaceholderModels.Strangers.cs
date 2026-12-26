using UnityEngine;

namespace AgeOfVillages.View
{
    // The strangers: five heroes who came down the trail later (owner, 26 Dec). As with the eight (PlaceholderModels.Hero.cs)
    // each reads by the outline from above, has one accent that is neither side's, and wears the side's colour broad:
    //   Drifter      a torn hat with its brim hanging, a long ragged poncho, a ball of loose fire over the open hand
    //   Singer       a bell of skirts, a feather boa, hair piled up under a fan of feathers, a guitar
    //   River Pirate a three-cornered hat, a coat flared behind, a cutlass up, a spyglass
    //   Peacekeeper  the widest: an iron breastplate, a door of a shield with a star, a great hammer up
    //   Wanted Man   no hat: long hair in a headband, crossed bandoliers, two barrels, the poster pinned on the back
    public static partial class PlaceholderModels
    {
        static void Drifter(Swatch team, Swatch dark)
        {
            HeroLegs(0.056f, 0.34f, 0.066f, Swatch.TimberDark, Swatch.Leather, Swatch.Leather);
            Spurs(0.056f, 0.066f);
            Trunk(0.31f, new Vector2(0.115f, 0.08f), new Vector2(0.13f, 0.082f), 0.26f, Swatch.Shirt);
            Belt(0.31f, 0.125f, 0.088f, 0.045f, Swatch.Leather);
            // The coat to the calves, worn through at the hem, and the poncho over it.
            var coat = new Cloth { At = new Vector3(0f, 0.1f, 0f), Hem = new Vector2(0.225f, 0.19f), Top = new Vector2(0.14f, 0.095f), Height = 0.42f, Sides = 12, From = 26f, To = 334f, Sweep = 0.12f, Ragged = 0.05f };
            Hang(coat, Swatch.Weathered);
            var poncho = new Cloth { At = new Vector3(0f, 0.31f, 0f), Hem = new Vector2(0.3f, 0.26f), Top = new Vector2(0.09f, 0.08f), Height = 0.28f, Sides = 12, Sweep = 0.05f, Ragged = 0.05f };
            Hang(poncho, Swatch.Copper);
            Stripe(poncho, 0.22f, 0.32f, Swatch.Hay);
            if (!lite) Stripe(poncho, 0.5f, 0.56f, dark);
            // The scarf wound high, one end blown behind.
            Scarf(0.605f, 0.092f, Swatch.Copper);
            f.Beam(new Vector3(0.05f, 0.61f, -0.08f), new Vector3(0.13f, 0.58f, -0.24f), 0.05f, Swatch.Copper);
            f.Beam(new Vector3(0.13f, 0.58f, -0.24f), new Vector3(0.12f, 0.5f, -0.38f), 0.042f, Swatch.Copper);
            HeroArm(-1, new Vector3(-0.145f, 0.52f, 0), new Vector3(-0.27f, 0.42f, 0f), new Vector3(-0.25f, 0.3f, 0.08f), 0.06f, Swatch.Weathered, Swatch.Leather, Swatch.Leather);
            HeroArm(1, new Vector3(0.145f, 0.52f, 0), new Vector3(0.28f, 0.47f, 0.06f), new Vector3(0.28f, 0.6f, 0.22f), 0.06f, Swatch.Weathered, Swatch.Leather);
            // The fire over the open hand: a bright heart, tongues round it.
            var fire = new Vector3(0.28f, 0.74f, 0.24f);
            f.Blob(fire, new Vector3(0.085f, 0.085f, 0.085f), 8, 5, Swatch.Hay);
            for (int i = 0; i < (lite ? 3 : 5); i++)
            {
                float a = i * 1.257f;
                var foot = fire + new Vector3(Mathf.Cos(a) * 0.05f, 0.01f, Mathf.Sin(a) * 0.05f);
                f.Cylinder(foot, 0.045f, 0.004f, 0.16f + 0.05f * (i % 2), 6, Swatch.Copper, Swatch.Copper, false);
            }
            f.Cylinder(fire + Vector3.up * 0.04f, 0.05f, 0.004f, 0.2f, 6, Swatch.GoldFleck, Swatch.GoldFleck, false);
            Head(0.62f, 0.71f, 0.08f);
            // Pointed ears out past the hair, and the torn hat, its brim hanging at the sides.
            for (int e = -1; e <= 1; e += 2) f.Beam(new Vector3(e * 0.075f, 0.69f, 0f), new Vector3(e * 0.135f, 0.735f, -0.03f), 0.026f, Swatch.Skin);
            f.Taper(new Vector3(0, 0.62f, -0.035f), new Vector2(0.16f, 0.08f), new Vector2(0.17f, 0.1f), 0.13f, Swatch.HorseDark, Swatch.HorseDark);
            Brim(0.772f, 0.235f, 0.25f, 14, Swatch.Leather, -0.06f, -0.02f, -0.03f);
            Crown(0.774f, new Vector2(0.092f, 0.102f), new Vector2(0.062f, 0.075f), 0.17f, 0.045f, Swatch.Leather, Swatch.Copper, 0.036f, 10, 0.03f);
            f.To(Limb.Upper);
        }

        static void Singer(Swatch team, Swatch dark)
        {
            HeroLegs(0.05f, 0.3f, 0.056f, Swatch.FeltBlack, Swatch.FeltBlack, Swatch.FeltBlack);
            // The skirts: three tiers of a wide bell, and a train behind.
            for (int i = 0; i < 3; i++)
            {
                var tier = new Cloth { At = new Vector3(0f, 0.05f + i * 0.085f, 0f), Hem = new Vector2(0.34f - i * 0.06f, 0.32f - i * 0.06f), Top = new Vector2(0.2f - i * 0.05f, 0.18f - i * 0.05f), Height = 0.13f, Sides = 14, Sweep = i == 0 ? 0.1f : 0.04f };
                Hang(tier, i == 1 ? Swatch.FeltBlack : Swatch.PlumCanvas);
                Stripe(tier, 0f, 0.14f, Swatch.Canvas);
            }
            Trunk(0.31f, new Vector2(0.092f, 0.072f), new Vector2(0.125f, 0.085f), 0.24f, Swatch.PlumCanvas);
            Belt(0.315f, 0.1f, 0.08f, 0.045f, Swatch.FeltBlack);
            if (!lite) Loops(new Vector3(0f, 0.5f, 0.09f), new Vector3(0f, 0.38f, 0.082f), 4, new Vector3(0.03f, 0.008f, 0.012f), Swatch.Canvas);
            // The boa: a fat ring of feathers on the shoulders, its ends hanging in front.
            Hoop(At(0f, 0.56f, 0f, 8f), 0.14f, 0.052f, 12, Swatch.Paint);
            f.Beam(new Vector3(-0.09f, 0.55f, 0.11f), new Vector3(-0.115f, 0.33f, 0.16f), 0.05f, Swatch.Paint);
            f.Beam(new Vector3(0.09f, 0.55f, 0.11f), new Vector3(0.15f, 0.42f, 0.14f), 0.05f, Swatch.Paint);
            HeroArm(-1, new Vector3(-0.135f, 0.52f, 0), new Vector3(-0.24f, 0.42f, 0.04f), new Vector3(-0.13f, 0.38f, 0.22f), 0.05f, Swatch.Skin, Swatch.FeltBlack, Swatch.FeltBlack);
            // The guitar, on the left arm: a waisted body, the neck up past the shoulder.
            f.Push(At(-0.09f, 0.32f, 0.2f, 78f, 0f, 40f));
            f.Cylinder(new Vector3(0f, -0.03f, 0f), 0.105f, 0.105f, 0.06f, 12, Swatch.Timber, Swatch.Plank);
            f.Cylinder(new Vector3(0f, -0.03f, 0.13f), 0.08f, 0.08f, 0.06f, 12, Swatch.Timber, Swatch.Plank);
            f.Cylinder(new Vector3(0f, 0.031f, 0.05f), 0.032f, 0.032f, 0.004f, 10, Swatch.FeltBlack, Swatch.FeltBlack);
            f.Beam(new Vector3(0f, 0.03f, 0.12f), new Vector3(0f, 0.03f, 0.46f), 0.034f, Swatch.TimberDark);
            f.Block(new Vector3(0f, 0.02f, 0.49f), new Vector3(0.05f, 0.03f, 0.08f), Swatch.TimberDark);
            f.Pop();
            HeroArm(1, new Vector3(0.135f, 0.52f, 0), new Vector3(0.25f, 0.42f, 0.02f), new Vector3(0.17f, 0.36f, 0.2f), 0.05f, Swatch.Skin, Swatch.FeltBlack, Swatch.FeltBlack);
            Head(0.62f, 0.7f, 0.076f);
            // Hair piled up in rolls, a band, three tall feathers fanned out behind.
            f.Blob(new Vector3(0f, 0.775f, -0.025f), new Vector3(0.105f, 0.075f, 0.105f), 10, 5, Swatch.Copper);
            f.Blob(new Vector3(-0.03f, 0.845f, -0.025f), new Vector3(0.075f, 0.055f, 0.075f), 9, 4, Swatch.Copper);
            f.Blob(new Vector3(0.02f, 0.68f, -0.075f), new Vector3(0.08f, 0.1f, 0.05f), 8, 4, Swatch.Copper);
            if (!lite) Hoop(At(0f, 0.765f, 0f, -12f), 0.093f, 0.018f, 12, Swatch.GoldFleck);
            Plume(new Vector3(0.05f, 0.8f, -0.05f), new Vector3(0.1f, 1.0f, -0.1f), new Vector3(0.2f, 1.1f, -0.2f), 0.09f, Swatch.Paint);
            Plume(new Vector3(0.03f, 0.8f, -0.06f), new Vector3(0.03f, 1.02f, -0.13f), new Vector3(0.06f, 1.13f, -0.26f), 0.09f, team);
            Plume(new Vector3(0.0f, 0.8f, -0.06f), new Vector3(-0.05f, 0.98f, -0.13f), new Vector3(-0.09f, 1.06f, -0.26f), 0.08f, Swatch.Paint);
            f.To(Limb.Upper);
        }

        static void RiverPirate(Swatch team, Swatch dark)
        {
            HeroLegs(0.056f, 0.33f, 0.07f, Swatch.Canvas, Swatch.FeltBlack, Swatch.Leather);
            Trunk(0.3f, new Vector2(0.105f, 0.075f), new Vector2(0.135f, 0.085f), 0.27f, Swatch.Canvas);
            // A sash with its ends hanging, and a buckle as big as a plate.
            Belt(0.31f, 0.125f, 0.09f, 0.07f, Swatch.Cactus, Swatch.GoldFleck);
            f.Beam(new Vector3(0.1f, 0.33f, 0.07f), new Vector3(0.14f, 0.14f, 0.09f), 0.045f, Swatch.Cactus);
            var coat = new Cloth { At = new Vector3(0f, 0.12f, 0f), Hem = new Vector2(0.29f, 0.24f), Top = new Vector2(0.155f, 0.1f), Height = 0.45f, Sides = 12, From = 34f, To = 326f, Sweep = 0.16f };
            Hang(coat, Swatch.Cactus);
            Stripe(coat, 0f, 0.1f, Swatch.GoldFleck);
            if (!lite)
            {
                f.Beam(new Vector3(-0.075f, 0.55f, 0.1f), new Vector3(-0.13f, 0.2f, 0.15f), 0.036f, dark);
                f.Beam(new Vector3(0.075f, 0.55f, 0.1f), new Vector3(0.13f, 0.2f, 0.15f), 0.036f, dark);
                Loops(new Vector3(-0.1f, 0.5f, 0.125f), new Vector3(-0.13f, 0.3f, 0.155f), 4, new Vector3(0.018f, 0.018f, 0.014f), Swatch.GoldFleck);
            }
            // The baldric across the chest, a spyglass on the left hip.
            f.Beam(new Vector3(0.12f, 0.54f, 0.085f), new Vector3(-0.11f, 0.34f, 0.1f), 0.04f, Swatch.Leather);
            f.Beam(new Vector3(-0.2f, 0.3f, 0.02f), new Vector3(-0.215f, 0.16f, -0.06f), 0.046f, Swatch.Brass);
            Scarf(0.6f, 0.085f, Swatch.Cactus);
            HeroArm(-1, new Vector3(-0.16f, 0.53f, 0), new Vector3(-0.27f, 0.42f, -0.02f), new Vector3(-0.23f, 0.33f, 0.1f), 0.066f, Swatch.Cactus, Swatch.GoldFleck, Swatch.Leather);
            HeroArm(1, new Vector3(0.16f, 0.53f, 0), new Vector3(0.29f, 0.6f, 0.03f), new Vector3(0.29f, 0.76f, 0.1f), 0.066f, Swatch.Cactus, Swatch.GoldFleck, Swatch.Leather);
            // The cutlass: a brass bowl at the fist, a broad blade curving back.
            f.Blob(new Vector3(0.29f, 0.8f, 0.11f), new Vector3(0.05f, 0.022f, 0.05f), 8, 4, Swatch.GoldFleck);
            f.Beam(new Vector3(0.29f, 0.8f, 0.11f), new Vector3(0.3f, 0.98f, 0.12f), 0.05f, Swatch.Stone);
            f.Beam(new Vector3(0.3f, 0.97f, 0.12f), new Vector3(0.29f, 1.13f, 0.04f), 0.044f, Swatch.Stone);
            f.Beam(new Vector3(0.29f, 1.12f, 0.045f), new Vector3(0.27f, 1.2f, -0.05f), 0.026f, Swatch.Stone);
            Head(0.62f, 0.7f, 0.08f);
            // A patch over one eye, a braid, and the three-cornered hat.
            f.Block(new Vector3(0.035f, 0.695f, 0.077f), new Vector3(0.05f, 0.042f, 0.014f), Swatch.FeltBlack);
            f.Beam(new Vector3(-0.08f, 0.72f, 0.055f), new Vector3(0.08f, 0.735f, 0.055f), 0.012f, Swatch.FeltBlack);
            f.Taper(new Vector3(0, 0.63f, -0.035f), new Vector2(0.15f, 0.08f), new Vector2(0.165f, 0.1f), 0.12f, Swatch.HorseDark, Swatch.HorseDark);
            f.Beam(new Vector3(0f, 0.66f, -0.09f), new Vector3(0.02f, 0.44f, -0.17f), 0.04f, Swatch.HorseDark);
            Crown(0.765f, new Vector2(0.095f, 0.105f), new Vector2(0.075f, 0.085f), 0.085f, 0f, Swatch.FeltBlack, team, 0.03f);
            for (int i = 0; i < 3; i++) // the brim turned up along three sides
            {
                float a = (i * 120f + 90f) * Mathf.Deg2Rad, b = a + 120f * Mathf.Deg2Rad;
                var p = new Vector3(Mathf.Cos(a) * 0.22f, 0.785f, Mathf.Sin(a) * 0.22f);
                var q = new Vector3(Mathf.Cos(b) * 0.22f, 0.785f, Mathf.Sin(b) * 0.22f);
                var mid = (p + q) * 0.5f; mid.x *= 1.05f; mid.z *= 1.05f; mid.y = 0.87f;
                f.Beam(p, mid, 0.05f, Swatch.FeltBlack); f.Beam(mid, q, 0.05f, Swatch.FeltBlack);
                f.Quad(p, mid, new Vector3(0f, 0.775f, 0f), q, Swatch.FeltBlack, true);
                if (!lite) { f.Beam(p + Vector3.up * 0.03f, mid + Vector3.up * 0.03f, 0.016f, Swatch.GoldFleck); f.Beam(mid + Vector3.up * 0.03f, q + Vector3.up * 0.03f, 0.016f, Swatch.GoldFleck); }
            }
            Plume(new Vector3(-0.08f, 0.83f, 0f), new Vector3(-0.17f, 0.97f, -0.1f), new Vector3(-0.2f, 0.95f, -0.28f), 0.08f, Swatch.Cactus);
            f.To(Limb.Upper);
        }

        static void Peacekeeper(Swatch team, Swatch dark)
        {
            HeroLegs(0.085f, 0.3f, 0.1f, Swatch.Iron, Swatch.BlackIron, Swatch.Stone);
            Trunk(0.28f, new Vector2(0.175f, 0.12f), new Vector2(0.215f, 0.13f), 0.31f, Swatch.Stone, 10);
            // The surcoat in front and behind, a star hammered on the breast.
            var tabard = new Cloth { At = new Vector3(0f, 0.1f, 0f), Hem = new Vector2(0.23f, 0.18f), Top = new Vector2(0.19f, 0.135f), Height = 0.3f, Sides = 12 };
            Hang(tabard, Swatch.Canvas);
            Stripe(tabard, 0f, 0.14f, dark);
            Belt(0.36f, 0.2f, 0.145f, 0.055f, Swatch.Leather);
            f.Push(At(0f, 0.5f, 0.142f, -8f, 180f));
            f.Star(Vector3.zero, 0.07f, 0.016f, Swatch.Brass);
            f.Pop();
            // Shoulder plates, two deep, and the collar.
            for (int side = -1; side <= 1; side += 2)
            {
                f.Blob(new Vector3(side * 0.225f, 0.58f, 0f), new Vector3(0.095f, 0.07f, 0.105f), 9, 4, Swatch.Stone);
                if (!lite) f.Blob(new Vector3(side * 0.255f, 0.53f, 0f), new Vector3(0.08f, 0.05f, 0.095f), 9, 4, Swatch.Iron);
            }
            f.Cylinder(new Vector3(0f, 0.575f, 0f), 0.13f, 0.11f, 0.07f, 10, Swatch.Stone, Swatch.Stone, false);
            HeroArm(-1, new Vector3(-0.235f, 0.54f, 0), new Vector3(-0.31f, 0.42f, 0.06f), new Vector3(-0.24f, 0.38f, 0.2f), 0.086f, Swatch.Iron, Swatch.Stone, Swatch.Leather);
            // The shield: a door of iron, bound in brass, the side's colour across it and a star.
            f.Push(At(-0.23f, 0.12f, 0.27f, -4f, -10f));
            f.Block(Vector3.zero, new Vector3(0.36f, 0.56f, 0.035f), Swatch.Iron);
            f.Block(new Vector3(0f, 0.34f, 0.01f), new Vector3(0.365f, 0.14f, 0.035f), team);
            f.Block(new Vector3(0f, 0.55f, 0f), new Vector3(0.39f, 0.03f, 0.05f), Swatch.Brass);
            f.Block(new Vector3(0f, -0.01f, 0f), new Vector3(0.39f, 0.03f, 0.05f), Swatch.Brass);
            f.Push(At(0f, 0.24f, 0.026f, 0f, 180f));
            f.Star(Vector3.zero, 0.1f, 0.02f, Swatch.Brass);
            f.Pop();
            f.Pop();
            HeroArm(1, new Vector3(0.235f, 0.54f, 0), new Vector3(0.35f, 0.62f, 0f), new Vector3(0.34f, 0.8f, 0.05f), 0.086f, Swatch.Iron, Swatch.Stone, Swatch.Leather);
            // The hammer, head up.
            f.Beam(new Vector3(0.34f, 0.62f, 0.02f), new Vector3(0.345f, 1.08f, 0.09f), 0.036f, Swatch.Timber);
            f.Block(new Vector3(0.345f, 1.04f, 0.09f), new Vector3(0.13f, 0.13f, 0.25f), Swatch.BlackIron, Swatch.Iron);
            f.Block(new Vector3(0.345f, 1.03f, 0.09f), new Vector3(0.14f, 0.15f, 0.045f), Swatch.Brass);
            Head(0.63f, 0.71f, 0.09f);
            Moustache(0.683f, 0.092f, 0.09f, 0.035f, Swatch.Weathered);
            // The campaign hat: a dead flat brim, a pinched peak, the cord round it.
            Brim(0.785f, 0.25f, 0.24f, 16, Swatch.Duster);
            Crown(0.788f, new Vector2(0.105f, 0.115f), new Vector2(0.055f, 0.065f), 0.16f, 0.03f, Swatch.Duster, team, 0.04f);
            f.To(Limb.Upper);
        }

        static void WantedMan(Swatch team, Swatch dark)
        {
            HeroLegs(0.07f, 0.32f, 0.084f, Swatch.Bark, Swatch.Leather, Swatch.TimberDark);
            Spurs(0.07f, 0.084f);
            Trunk(0.3f, new Vector2(0.14f, 0.095f), new Vector2(0.18f, 0.105f), 0.28f, Swatch.Shirt, 10);
            // A half cape off one shoulder and a waist wrap, both in the side's colour.
            var wrap = new Cloth { At = new Vector3(0f, 0.2f, 0f), Hem = new Vector2(0.21f, 0.17f), Top = new Vector2(0.15f, 0.105f), Height = 0.17f, Sides = 12, Ragged = 0.03f };
            Hang(wrap, team);
            Belt(0.33f, 0.165f, 0.115f, 0.05f, Swatch.Leather);
            var cape = new Cloth { At = new Vector3(0f, 0.36f, -0.01f), Hem = new Vector2(0.29f, 0.22f), Top = new Vector2(0.12f, 0.09f), Height = 0.24f, Sides = 12, From = 60f, To = 300f, Sweep = 0.08f, Ragged = 0.03f };
            Hang(cape, team);
            Stripe(cape, 0f, 0.14f, dark);
            // Two bandoliers of shells crossed on the chest.
            f.Beam(new Vector3(0.14f, 0.56f, 0.09f), new Vector3(-0.13f, 0.36f, 0.105f), 0.044f, Swatch.Leather);
            f.Beam(new Vector3(-0.14f, 0.56f, 0.094f), new Vector3(0.13f, 0.36f, 0.109f), 0.044f, Swatch.Leather);
            Loops(new Vector3(0.12f, 0.545f, 0.118f), new Vector3(-0.11f, 0.375f, 0.128f), lite ? 3 : 6, new Vector3(0.018f, 0.04f, 0.016f), Swatch.Copper);
            Loops(new Vector3(-0.12f, 0.545f, 0.12f), new Vector3(0.11f, 0.375f, 0.13f), lite ? 3 : 6, new Vector3(0.018f, 0.04f, 0.016f), Swatch.Copper);
            // The poster, pinned on the cape's back: worn with pride.
            f.Push(At(0f, 0.37f, -0.262f, -20f));
            f.Block(Vector3.zero, new Vector3(0.16f, 0.19f, 0.01f), Swatch.Canvas);
            f.Block(new Vector3(0f, 0.055f, -0.004f), new Vector3(0.09f, 0.085f, 0.01f), Swatch.TimberDark);
            f.Block(new Vector3(0f, 0.155f, -0.004f), new Vector3(0.13f, 0.018f, 0.01f), Swatch.TimberDark);
            f.Block(new Vector3(0f, 0.022f, -0.004f), new Vector3(0.1f, 0.014f, 0.01f), Swatch.TimberDark);
            f.Pop();
            HeroArm(-1, new Vector3(-0.2f, 0.52f, 0), new Vector3(-0.28f, 0.38f, 0.08f), new Vector3(-0.02f, 0.36f, 0.3f), 0.08f, Swatch.Skin, Swatch.Leather, Swatch.Leather);
            HeroArm(1, new Vector3(0.2f, 0.52f, 0), new Vector3(0.31f, 0.38f, -0.02f), new Vector3(0.17f, 0.4f, 0.13f), 0.08f, Swatch.Skin, Swatch.Leather, Swatch.Leather);
            // The shotgun, on the right arm: two short wide barrels side by side.
            f.Beam(new Vector3(0.25f, 0.48f, -0.1f), new Vector3(0.17f, 0.42f, 0.1f), 0.07f, Swatch.Timber);
            f.Beam(new Vector3(0.17f, 0.42f, 0.1f), new Vector3(0.12f, 0.385f, 0.19f), 0.06f, Swatch.Brass);
            for (int side = -1; side <= 1; side += 2)
                f.Beam(new Vector3(0.12f + side * 0.02f, 0.385f, 0.19f + side * 0.012f), new Vector3(-0.08f + side * 0.02f, 0.235f, 0.58f + side * 0.012f), 0.04f, Swatch.Iron);
            Head(0.62f, 0.7f, 0.088f);
            // Long hair down the back and beside the face, the headband with its tails, a short beard.
            f.Taper(new Vector3(0f, 0.5f, -0.07f), new Vector2(0.2f, 0.07f), new Vector2(0.19f, 0.12f), 0.28f, Swatch.HorseDark, Swatch.HorseDark);
            f.Blob(new Vector3(0f, 0.775f, -0.02f), new Vector3(0.105f, 0.06f, 0.11f), 10, 5, Swatch.HorseDark);
            for (int side = -1; side <= 1; side += 2) f.Beam(new Vector3(side * 0.09f, 0.77f, 0.02f), new Vector3(side * 0.105f, 0.56f, 0.04f), 0.044f, Swatch.HorseDark);
            f.Taper(new Vector3(0, 0.595f, 0.065f), new Vector2(0.05f, 0.03f), new Vector2(0.125f, 0.05f), 0.075f, Swatch.HorseDark, Swatch.HorseDark);
            f.Cylinder(new Vector3(0f, 0.742f, -0.005f), 0.103f, 0.103f, 0.038f, 10, team, team, false);
            f.Beam(new Vector3(0.08f, 0.76f, -0.08f), new Vector3(0.17f, 0.68f, -0.24f), 0.034f, team);
            f.Beam(new Vector3(0.07f, 0.755f, -0.09f), new Vector3(0.1f, 0.6f, -0.22f), 0.03f, team);
            f.To(Limb.Upper);
        }
    }
}
