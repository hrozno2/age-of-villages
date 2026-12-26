using UnityEngine;

namespace AgeOfVillages.View
{
    // The strangers: seven heroes who came down the trail later (owner, 26 Dec). As with the eight (PlaceholderModels.Hero.cs)
    // each reads by the outline from above, has one accent that is neither side's, and wears the side's colour broad:
    //   Wizard       a tall hat bent at the top, a robe to the boots, feelers behind, an old green eye over the open hand
    //   Bard         a wide hat pulled down on one side with a long feather, a short cape, a lute, a tiger's stripes at the waist
    //   River Pirate a three-cornered hat, a coat flared behind, a cutlass up, a spyglass
    //   Peacekeeper  the widest: an iron breastplate, a door of a shield with a star, a great hammer up
    //   Wanted Man   no hat: long hair in a headband, crossed bandoliers, two barrels, the poster pinned on the back
    //   Coffee Smith small and wide: a copper coffee boiler on the back with its chimney, a hammer as big as the smith, a mug
    //   Oathkeeper   short and broad: a full suit of pale plate, a winged helmet, a braided beard, a long sword up, a round shield with a sun
    public static partial class PlaceholderModels
    {
        static void Wizard(Swatch team, Swatch dark)
        {
            HeroLegs(0.056f, 0.32f, 0.066f, Swatch.FeltBlack, Swatch.Leather, Swatch.Leather);
            Trunk(0.31f, new Vector2(0.11f, 0.08f), new Vector2(0.13f, 0.085f), 0.26f, Swatch.Lapis);
            // The robe down to the boots, eaten away at the hem, and a mantle over it.
            var robe = new Cloth { At = new Vector3(0f, 0.05f, 0f), Hem = new Vector2(0.24f, 0.21f), Top = new Vector2(0.12f, 0.09f), Height = 0.4f, Sides = 14, Sweep = 0.1f, Ragged = 0.05f };
            Hang(robe, Swatch.Lapis);
            Stripe(robe, 0.62f, 0.72f, team);
            var mantle = new Cloth { At = new Vector3(0f, 0.42f, 0f), Hem = new Vector2(0.235f, 0.19f), Top = new Vector2(0.09f, 0.08f), Height = 0.18f, Sides = 12, Sweep = 0.05f, Ragged = 0.04f };
            Hang(mantle, team);
            if (!lite) Stripe(mantle, 0f, 0.14f, dark);
            Belt(0.33f, 0.135f, 0.1f, 0.04f, Swatch.Leather);
            // The book on the hip, shut with a strap.
            f.Block(new Vector3(-0.17f, 0.2f, 0.05f), new Vector3(0.06f, 0.15f, 0.12f), Swatch.Canvas, Swatch.PlumCanvas);
            f.Block(new Vector3(-0.17f, 0.25f, 0.05f), new Vector3(0.068f, 0.025f, 0.128f), Swatch.Brass);
            // What follows behind: feelers curling up over the shoulders.
            for (int side = -1; side <= 1; side += 2)
            {
                f.Beam(new Vector3(side * 0.08f, 0.4f, -0.14f), new Vector3(side * 0.26f, 0.56f, -0.24f), 0.05f, Swatch.PlumCanvas);
                f.Beam(new Vector3(side * 0.26f, 0.56f, -0.24f), new Vector3(side * 0.31f, 0.76f, -0.2f), 0.04f, Swatch.PlumCanvas);
                f.Beam(new Vector3(side * 0.31f, 0.76f, -0.2f), new Vector3(side * 0.24f, 0.88f, -0.12f), 0.028f, Swatch.PlumCanvas);
            }
            HeroArm(-1, new Vector3(-0.145f, 0.52f, 0), new Vector3(-0.26f, 0.42f, 0f), new Vector3(-0.24f, 0.32f, 0.1f), 0.062f, Swatch.Lapis, Swatch.PlumCanvas);
            HeroArm(1, new Vector3(0.145f, 0.52f, 0), new Vector3(0.28f, 0.47f, 0.06f), new Vector3(0.28f, 0.6f, 0.22f), 0.062f, Swatch.Lapis, Swatch.PlumCanvas);
            // The eye over the open hand, looking where the wizard looks, and small feelers under it.
            var eye = new Vector3(0.28f, 0.76f, 0.24f);
            f.Blob(eye, new Vector3(0.09f, 0.09f, 0.09f), 10, 6, Swatch.HagGlow);
            f.Blob(eye + new Vector3(0f, 0f, 0.062f), new Vector3(0.022f, 0.062f, 0.036f), 8, 4, Swatch.FeltBlack);
            for (int i = 0; i < (lite ? 2 : 4); i++)
            {
                float a = i * 1.571f + 0.6f;
                var root = eye + new Vector3(Mathf.Cos(a) * 0.05f, -0.06f, Mathf.Sin(a) * 0.05f);
                f.Beam(root, root + new Vector3(Mathf.Cos(a) * 0.06f, -0.09f, Mathf.Sin(a) * 0.06f), 0.022f, Swatch.PlumCanvas);
            }
            Head(0.62f, 0.71f, 0.08f);
            // Pointed ears, dark hair, and the tall hat, bent at the top.
            for (int e = -1; e <= 1; e += 2) f.Beam(new Vector3(e * 0.075f, 0.69f, 0f), new Vector3(e * 0.135f, 0.735f, -0.03f), 0.026f, Swatch.Skin);
            f.Taper(new Vector3(0, 0.6f, -0.04f), new Vector2(0.17f, 0.08f), new Vector2(0.17f, 0.1f), 0.15f, Swatch.HorseDark, Swatch.HorseDark);
            Brim(0.772f, 0.24f, 0.24f, 14, Swatch.Lapis, -0.03f, -0.02f, -0.02f);
            f.Cylinder(new Vector3(0f, 0.774f, 0f), 0.108f, 0.1f, 0.045f, 12, team, team, false);
            f.Cylinder(new Vector3(0f, 0.815f, 0f), 0.1f, 0.055f, 0.17f, 12, Swatch.Lapis, Swatch.Lapis);
            f.Beam(new Vector3(0f, 0.97f, 0f), new Vector3(-0.03f, 1.09f, -0.07f), 0.075f, Swatch.Lapis);
            f.Beam(new Vector3(-0.03f, 1.08f, -0.065f), new Vector3(-0.05f, 1.11f, -0.19f), 0.045f, Swatch.Lapis);
            f.To(Limb.Upper);
        }

        static void Bard(Swatch team, Swatch dark)
        {
            HeroLegs(0.056f, 0.33f, 0.062f, Swatch.FeltBlack, Swatch.Leather, Swatch.Ochre);
            Trunk(0.3f, new Vector2(0.105f, 0.078f), new Vector2(0.14f, 0.088f), 0.27f, Swatch.PlumCanvas);
            // The short skirt of the doublet, a row of buttons, and a tiger's stripes round the waist.
            var skirt = new Cloth { At = new Vector3(0f, 0.2f, 0f), Hem = new Vector2(0.175f, 0.145f), Top = new Vector2(0.115f, 0.088f), Height = 0.13f, Sides = 12 };
            Hang(skirt, Swatch.PlumCanvas);
            Stripe(skirt, 0f, 0.16f, Swatch.GoldFleck);
            Belt(0.32f, 0.128f, 0.096f, 0.075f, Swatch.Ochre, Swatch.GoldFleck);
            for (int i = 0; i < (lite ? 3 : 7); i++)
            {
                float a = (i - 3) * 0.55f;
                f.Block(new Vector3(Mathf.Sin(a) * 0.128f, 0.325f, Mathf.Cos(a) * 0.098f), new Vector3(0.018f, 0.06f, 0.018f), Swatch.FeltBlack);
            }
            if (!lite) Loops(new Vector3(0f, 0.54f, 0.092f), new Vector3(0f, 0.42f, 0.086f), 4, new Vector3(0.018f, 0.018f, 0.012f), Swatch.GoldFleck);
            // A short cape off the shoulders in the side's colour.
            var cape = new Cloth { At = new Vector3(0f, 0.24f, -0.01f), Hem = new Vector2(0.31f, 0.29f), Top = new Vector2(0.13f, 0.09f), Height = 0.35f, Sides = 12, From = 70f, To = 290f, Sweep = 0.12f };
            Hang(cape, team);
            Stripe(cape, 0f, 0.1f, dark);
            Scarf(0.6f, 0.09f, Swatch.Canvas);
            HeroArm(-1, new Vector3(-0.15f, 0.52f, 0), new Vector3(-0.27f, 0.42f, 0.06f), new Vector3(-0.2f, 0.5f, 0.24f), 0.06f, Swatch.PlumCanvas, Swatch.Canvas);
            // The lute, on the left arm: a round belly in front, the neck up into the left hand, its head bent back.
            f.Push(At(0.07f, 0.35f, 0.2f, 0f, 0f, 58f));
            f.Push(At(0f, 0f, 0f, 84f));
            f.Cylinder(new Vector3(0f, -0.03f, 0f), 0.125f, 0.125f, 0.07f, 14, Swatch.Timber, Swatch.Plank);
            f.Cylinder(new Vector3(0f, -0.028f, -0.11f), 0.075f, 0.075f, 0.064f, 12, Swatch.Timber, Swatch.Plank);
            f.Cylinder(new Vector3(0f, 0.041f, -0.03f), 0.036f, 0.036f, 0.004f, 10, Swatch.FeltBlack, Swatch.FeltBlack);
            f.Beam(new Vector3(0f, 0.03f, -0.14f), new Vector3(0f, 0.03f, -0.56f), 0.04f, Swatch.TimberDark);
            f.Beam(new Vector3(0f, 0.03f, -0.55f), new Vector3(0f, -0.06f, -0.64f), 0.055f, Swatch.TimberDark);
            f.Pop();
            f.Pop();
            HeroArm(1, new Vector3(0.15f, 0.52f, 0), new Vector3(0.27f, 0.41f, 0.02f), new Vector3(0.15f, 0.36f, 0.24f), 0.06f, Swatch.PlumCanvas, Swatch.Canvas);
            Head(0.62f, 0.7f, 0.08f);
            // White hair to the collar, pointed ears, the wide hat pulled down on one side and its long feather.
            for (int e = -1; e <= 1; e += 2) f.Beam(new Vector3(e * 0.075f, 0.69f, 0f), new Vector3(e * 0.14f, 0.74f, -0.03f), 0.026f, Swatch.Skin);
            f.Taper(new Vector3(0f, 0.55f, -0.055f), new Vector2(0.19f, 0.07f), new Vector2(0.18f, 0.11f), 0.22f, Swatch.Whitewash, Swatch.Whitewash);
            f.Push(At(0f, 0.775f, -0.01f, -4f, 0f, 14f));
            f.Cylinder(Vector3.zero, 0.265f, 0.25f, 0.022f, 16, Swatch.PlumCanvas, Swatch.PlumCanvas);
            f.Blob(new Vector3(-0.02f, 0.035f, 0f), new Vector3(0.125f, 0.07f, 0.125f), 10, 5, Swatch.PlumCanvas);
            f.Pop();
            if (!lite) Hoop(At(0f, 0.795f, -0.01f, -4f), 0.118f, 0.02f, 12, Swatch.GoldFleck);
            Plume(new Vector3(0.09f, 0.83f, 0f), new Vector3(0.2f, 1.02f, -0.06f), new Vector3(0.3f, 1.05f, -0.28f), 0.15f, Swatch.Ochre);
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

        static void CoffeeSmith(Swatch team, Swatch dark)
        {
            HeroLegs(0.085f, 0.24f, 0.1f, Swatch.Denim, Swatch.Leather, Swatch.TimberDark);
            Trunk(0.22f, new Vector2(0.17f, 0.125f), new Vector2(0.185f, 0.13f), 0.27f, team, 10);
            // The leather apron, a pocket with tools in it, the belt.
            f.Taper(new Vector3(0f, 0.12f, 0.125f), new Vector2(0.27f, 0.03f), new Vector2(0.2f, 0.035f), 0.32f, Swatch.Leather, Swatch.Leather);
            Belt(0.27f, 0.18f, 0.145f, 0.05f, Swatch.TimberDark);
            if (!lite) Loops(new Vector3(-0.07f, 0.21f, 0.155f), new Vector3(0.07f, 0.21f, 0.155f), 4, new Vector3(0.02f, 0.075f, 0.02f), Swatch.Iron);
            // The coffee boiler on the back: copper, two brass hoops, a gauge, a pipe with a cap standing over the head.
            f.Cylinder(new Vector3(0f, 0.2f, -0.24f), 0.135f, 0.135f, 0.36f, 14, Swatch.Copper, Swatch.Copper);
            f.Blob(new Vector3(0f, 0.56f, -0.24f), new Vector3(0.135f, 0.07f, 0.135f), 12, 4, Swatch.Copper);
            f.Cylinder(new Vector3(0f, 0.27f, -0.24f), 0.143f, 0.143f, 0.03f, 14, Swatch.Brass, Swatch.Brass, false);
            f.Cylinder(new Vector3(0f, 0.47f, -0.24f), 0.143f, 0.143f, 0.03f, 14, Swatch.Brass, Swatch.Brass, false);
            f.Cylinder(new Vector3(-0.05f, 0.58f, -0.27f), 0.034f, 0.034f, 0.32f, 8, Swatch.BlackIron, Swatch.BlackIron);
            f.Cylinder(new Vector3(-0.05f, 0.9f, -0.27f), 0.06f, 0.02f, 0.04f, 8, Swatch.BlackIron, Swatch.BlackIron);
            f.Beam(new Vector3(0.12f, 0.3f, -0.2f), new Vector3(0.2f, 0.3f, -0.02f), 0.03f, Swatch.Brass);
            HeroArm(-1, new Vector3(-0.2f, 0.45f, 0), new Vector3(-0.3f, 0.34f, 0.05f), new Vector3(-0.2f, 0.36f, 0.24f), 0.078f, Swatch.Skin, Swatch.Leather, Swatch.Leather);
            // The mug, full.
            f.Cylinder(new Vector3(-0.2f, 0.36f, 0.28f), 0.045f, 0.05f, 0.09f, 10, Swatch.Whitewash, Swatch.HorseDark);
            f.Beam(new Vector3(-0.25f, 0.43f, 0.28f), new Vector3(-0.275f, 0.385f, 0.28f), 0.018f, Swatch.Whitewash);
            HeroArm(1, new Vector3(0.2f, 0.45f, 0), new Vector3(0.32f, 0.53f, 0.02f), new Vector3(0.33f, 0.68f, 0.06f), 0.082f, Swatch.Skin, Swatch.Leather, Swatch.Leather);
            // The hammer: a long haft, a head like an anvil with a copper face.
            f.Beam(new Vector3(0.325f, 0.4f, 0.03f), new Vector3(0.34f, 1.02f, 0.1f), 0.042f, Swatch.Timber);
            f.Block(new Vector3(0.34f, 0.92f, 0.1f), new Vector3(0.19f, 0.19f, 0.27f), Swatch.BlackIron, Swatch.Iron);
            f.Block(new Vector3(0.34f, 0.91f, 0.255f), new Vector3(0.21f, 0.21f, 0.05f), Swatch.Copper);
            Head(0.5f, 0.6f, 0.1f);
            // A great moustache, goggles pushed up on a leather cap, tufts of hair at the sides.
            Moustache(0.57f, 0.1f, 0.13f, 0.06f, Swatch.Copper);
            for (int side = -1; side <= 1; side += 2) f.Blob(new Vector3(side * 0.1f, 0.61f, -0.03f), new Vector3(0.045f, 0.06f, 0.055f), 8, 4, Swatch.Copper);
            f.Blob(new Vector3(0f, 0.68f, -0.01f), new Vector3(0.112f, 0.065f, 0.118f), 12, 5, Swatch.Leather);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Push(At(side * 0.045f, 0.685f, 0.09f, 65f));
                f.Cylinder(Vector3.zero, 0.04f, 0.036f, 0.035f, 10, Swatch.Brass, Swatch.Window);
                f.Pop();
            }
            f.To(Limb.Upper);
        }

        static void Oathkeeper(Swatch team, Swatch dark)
        {
            HeroLegs(0.09f, 0.25f, 0.105f, Swatch.Stone, Swatch.Iron, Swatch.Brass);
            Trunk(0.23f, new Vector2(0.18f, 0.13f), new Vector2(0.21f, 0.14f), 0.29f, Swatch.Whitewash, 10);
            // The tabard in the side's colour front and back, a gold hem, the belt.
            var tabard = new Cloth { At = new Vector3(0f, 0.08f, 0f), Hem = new Vector2(0.22f, 0.19f), Top = new Vector2(0.185f, 0.145f), Height = 0.24f, Sides = 12 };
            Hang(tabard, team);
            Stripe(tabard, 0f, 0.13f, Swatch.GoldFleck);
            Belt(0.31f, 0.2f, 0.155f, 0.05f, Swatch.Leather, Swatch.GoldFleck);
            // A cape to the heels.
            var cape = new Cloth { At = new Vector3(0f, 0.08f, -0.02f), Hem = new Vector2(0.29f, 0.27f), Top = new Vector2(0.17f, 0.12f), Height = 0.42f, Sides = 12, From = 95f, To = 265f, Sweep = 0.14f };
            Hang(cape, team);
            Stripe(cape, 0f, 0.08f, Swatch.GoldFleck);
            // Round shoulder plates with a gold rim.
            for (int side = -1; side <= 1; side += 2)
            {
                f.Blob(new Vector3(side * 0.225f, 0.51f, 0f), new Vector3(0.1f, 0.075f, 0.11f), 10, 4, Swatch.Whitewash);
                if (!lite) Hoop(At(side * 0.225f, 0.49f, 0f, 0f), 0.1f, 0.018f, 12, Swatch.GoldFleck);
            }
            HeroArm(-1, new Vector3(-0.225f, 0.46f, 0), new Vector3(-0.33f, 0.36f, 0.06f), new Vector3(-0.26f, 0.35f, 0.22f), 0.086f, Swatch.Stone, Swatch.Brass, Swatch.Iron);
            // The round shield on the left arm: a gold rim, a sun on it.
            f.Push(At(-0.27f, 0.34f, 0.27f, 84f, -14f));
            f.Cylinder(new Vector3(0f, -0.02f, 0f), 0.2f, 0.2f, 0.03f, 18, Swatch.GoldFleck, Swatch.Whitewash);
            f.Cylinder(new Vector3(0f, 0.01f, 0f), 0.06f, 0.05f, 0.03f, 12, Swatch.GoldFleck, Swatch.GoldFleck);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                var ray = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                f.Beam(ray * 0.075f + Vector3.up * 0.018f, ray * 0.145f + Vector3.up * 0.018f, 0.02f, Swatch.GoldFleck);
            }
            f.Pop();
            HeroArm(1, new Vector3(0.225f, 0.46f, 0), new Vector3(0.34f, 0.52f, 0.02f), new Vector3(0.34f, 0.66f, 0.08f), 0.086f, Swatch.Stone, Swatch.Brass, Swatch.Iron);
            // The sword up: a gold guard, a broad blade as long as the dwarf is wide.
            f.Beam(new Vector3(0.34f, 0.58f, 0.06f), new Vector3(0.34f, 0.72f, 0.1f), 0.032f, Swatch.Leather);
            f.Blob(new Vector3(0.34f, 0.57f, 0.057f), new Vector3(0.028f, 0.028f, 0.028f), 8, 4, Swatch.GoldFleck);
            f.Block(new Vector3(0.34f, 0.715f, 0.1f), new Vector3(0.2f, 0.035f, 0.045f), Swatch.GoldFleck);
            f.Push(At(0.34f, 0.74f, 0.105f, 14f));
            f.Taper(Vector3.zero, new Vector2(0.075f, 0.022f), new Vector2(0.06f, 0.018f), 0.46f, Swatch.Whitewash, Swatch.Whitewash);
            f.Taper(new Vector3(0f, 0.46f, 0f), new Vector2(0.06f, 0.018f), new Vector2(0.004f, 0.004f), 0.09f, Swatch.Whitewash, Swatch.Whitewash);
            f.Block(new Vector3(0f, 0.02f, 0f), new Vector3(0.018f, 0.36f, 0.028f), Swatch.Stone);
            f.Pop();
            Head(0.54f, 0.63f, 0.095f);
            // The beard: broad, in two braids with gold rings.
            f.Taper(new Vector3(0f, 0.47f, 0.09f), new Vector2(0.1f, 0.04f), new Vector2(0.18f, 0.07f), 0.13f, Swatch.Copper, Swatch.Copper);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Beam(new Vector3(side * 0.045f, 0.5f, 0.125f), new Vector3(side * 0.06f, 0.33f, 0.175f), 0.045f, Swatch.Copper);
                f.Block(new Vector3(side * 0.057f, 0.36f, 0.168f), new Vector3(0.056f, 0.025f, 0.056f), Swatch.GoldFleck);
            }
            Moustache(0.603f, 0.095f, 0.1f, 0.045f, Swatch.Copper);
            // The helmet: open in front, a gold band and nose guard, a wing on each side.
            f.Blob(new Vector3(0f, 0.69f, -0.01f), new Vector3(0.115f, 0.095f, 0.12f), 12, 6, Swatch.Stone);
            f.Cylinder(new Vector3(0f, 0.675f, -0.008f), 0.12f, 0.12f, 0.03f, 14, Swatch.GoldFleck, Swatch.GoldFleck, false);
            f.Beam(new Vector3(0f, 0.7f, 0.112f), new Vector3(0f, 0.62f, 0.115f), 0.022f, Swatch.GoldFleck);
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < (lite ? 2 : 3); i++)
                    f.Beam(new Vector3(side * 0.115f, 0.7f, -0.01f - i * 0.02f), new Vector3(side * (0.2f - i * 0.02f), 0.86f - i * 0.05f, -0.06f - i * 0.05f), 0.036f, Swatch.Whitewash);
            f.To(Limb.Upper);
        }
    }
}
