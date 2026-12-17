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

        /// <summary>Heroes are drawn half again as big as the soldiers they fight beside.</summary>
        const float HeroScale = 1.5f;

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

        static void Marshal(Swatch team, Swatch dark)
        {
            // The Marshal: tall, a long duster to the boots, a team sash across the chest, a tall black hat with a
            // brass star, a long rifle held across the body.
            Legs(0.062f, 0.3f, 0.078f, Swatch.FeltBlack, Swatch.Leather);
            f.Taper(new Vector3(0, 0.29f, 0), new Vector2(0.27f, 0.17f), new Vector2(0.33f, 0.19f), 0.28f, Swatch.Shirt, Swatch.Shirt);
            f.Taper(new Vector3(0, 0.04f, -0.035f), new Vector2(0.42f, 0.15f), new Vector2(0.33f, 0.14f), 0.56f, Swatch.Duster, Swatch.Duster);
            f.Taper(new Vector3(-0.14f, 0.06f, 0.035f), new Vector2(0.13f, 0.12f), new Vector2(0.09f, 0.13f), 0.53f, Swatch.Duster, Swatch.Duster);
            f.Taper(new Vector3(0.14f, 0.06f, 0.035f), new Vector2(0.13f, 0.12f), new Vector2(0.09f, 0.13f), 0.53f, Swatch.Duster, Swatch.Duster);
            // Shoulder cape, the team sash, a belt with a brass buckle.
            f.Block(new Vector3(0, 0.55f, -0.01f), new Vector3(0.42f, 0.07f, 0.25f), Swatch.Leather);
            Sash(0.31f, 0.56f, 0.13f, 0.1f, team);
            f.Block(new Vector3(0, 0.31f, 0f), new Vector3(0.3f, 0.045f, 0.2f), Swatch.TimberDark);
            f.Block(new Vector3(0, 0.315f, 0.1f), new Vector3(0.055f, 0.045f, 0.02f), Swatch.Brass);
            f.Push(Matrix4x4.TRS(new Vector3(-0.09f, 0.48f, 0.106f), Quaternion.Euler(0, 180, 0), Vector3.one));
            f.Star(Vector3.zero, 0.048f, 0.012f, Swatch.Brass);
            f.Pop();
            Bandana(0.62f, 0.088f, team);
            Arm(-1, new Vector3(-0.2f, 0.57f, 0), new Vector3(-0.07f, 0.44f, 0.24f), 0.072f, Swatch.Duster);
            Arm(1, new Vector3(0.2f, 0.57f, 0), new Vector3(0.15f, 0.42f, 0.12f), 0.072f, Swatch.Duster);
            // The rifle: stock at the right hip, long barrel forward past the left hand.
            f.Beam(new Vector3(0.15f, 0.4f, -0.08f), new Vector3(0.13f, 0.43f, 0.12f), 0.06f, Swatch.Timber);
            f.Beam(new Vector3(0.13f, 0.43f, 0.12f), new Vector3(0.05f, 0.5f, 0.62f), 0.034f, Swatch.Iron);
            f.Beam(new Vector3(0.12f, 0.42f, 0.16f), new Vector3(0.08f, 0.46f, 0.38f), 0.045f, Swatch.Timber);
            Head(0.64f, 0.72f, 0.086f);
            Hat(0.785f, 0.21f, 0.15f, 0.088f, Swatch.FeltBlack, team, true, 0.03f);
            f.Push(Matrix4x4.TRS(new Vector3(0, 0.86f, 0.084f), Quaternion.Euler(0, 180, 0), Vector3.one));
            f.Star(Vector3.zero, 0.038f, 0.01f, Swatch.Brass);
            f.Pop();
            f.To(Limb.Upper);
        }

        static void Preacher(Swatch team, Swatch dark)
        {
            // The Preacher: a black frock coat to the knees, a white collar, a team stole down the front, a very wide
            // flat-brimmed hat, a book held up in one hand and a short pistol in the other.
            Legs(0.056f, 0.3f, 0.07f, Swatch.FeltBlack, Swatch.FeltBlack);
            f.Taper(new Vector3(0, 0.29f, 0), new Vector2(0.25f, 0.16f), new Vector2(0.29f, 0.18f), 0.28f, Swatch.FeltBlack, Swatch.FeltBlack);
            f.Taper(new Vector3(0, 0.1f, -0.01f), new Vector2(0.36f, 0.22f), new Vector2(0.29f, 0.19f), 0.48f, Swatch.FeltBlack, Swatch.FeltBlack);
            f.Block(new Vector3(0, 0.565f, 0.075f), new Vector3(0.11f, 0.045f, 0.04f), Swatch.Paint);
            f.Block(new Vector3(-0.055f, 0.14f, 0.1f), new Vector3(0.045f, 0.43f, 0.02f), team);
            f.Block(new Vector3(0.055f, 0.14f, 0.1f), new Vector3(0.045f, 0.43f, 0.02f), team);
            f.Block(new Vector3(-0.055f, 0.12f, 0.1f), new Vector3(0.05f, 0.04f, 0.025f), Swatch.Brass);
            f.Block(new Vector3(0.055f, 0.12f, 0.1f), new Vector3(0.05f, 0.04f, 0.025f), Swatch.Brass);
            Bandana(0.6f, 0.078f, Swatch.Paint);
            Arm(-1, new Vector3(-0.17f, 0.55f, 0), new Vector3(-0.15f, 0.5f, 0.28f), 0.066f, Swatch.FeltBlack);
            f.Block(new Vector3(-0.15f, 0.5f, 0.31f), new Vector3(0.15f, 0.035f, 0.11f), Swatch.Leather);
            f.Block(new Vector3(-0.15f, 0.535f, 0.31f), new Vector3(0.13f, 0.012f, 0.1f), Swatch.Paint);
            f.Block(new Vector3(-0.15f, 0.548f, 0.31f), new Vector3(0.016f, 0.004f, 0.08f), team);
            Arm(1, new Vector3(0.17f, 0.55f, 0), new Vector3(0.19f, 0.36f, 0.1f), 0.066f, Swatch.FeltBlack);
            f.Block(new Vector3(0.19f, 0.33f, 0.12f), new Vector3(0.03f, 0.045f, 0.12f), Swatch.Iron);
            Head(0.62f, 0.7f, 0.08f);
            Hat(0.765f, 0.3f, 0.07f, 0.08f, Swatch.FeltBlack, team, false);
            f.To(Limb.Upper);
        }

        static void Tinkerer(Swatch team, Swatch dark)
        {
            // The Tinkerer: short and round in a leather apron over a team shirt, big brass goggles on the hat, a tall
            // coil on the back crowned with a crackling ball, a zap rod in hand.
            Legs(0.062f, 0.21f, 0.072f, Swatch.Denim, Swatch.Leather);
            f.Taper(new Vector3(0, 0.2f, 0), new Vector2(0.29f, 0.2f), new Vector2(0.3f, 0.2f), 0.26f, team, team);
            f.Block(new Vector3(0, 0.09f, 0.095f), new Vector3(0.25f, 0.34f, 0.03f), Swatch.Leather);
            f.Block(new Vector3(0, 0.25f, 0.112f), new Vector3(0.12f, 0.07f, 0.02f), Swatch.Leather);
            f.Block(new Vector3(-0.04f, 0.27f, 0.125f), new Vector3(0.018f, 0.05f, 0.012f), Swatch.Iron);
            f.Block(new Vector3(0.03f, 0.27f, 0.125f), new Vector3(0.03f, 0.02f, 0.012f), Swatch.Brass);
            // The coil: a brass drum on the back, rings up a copper mast, the ball at the top.
            f.Cylinder(new Vector3(0, 0.2f, -0.18f), 0.1f, 0.1f, 0.24f, 9, Swatch.Brass, Swatch.Copper);
            f.Beam(new Vector3(0, 0.44f, -0.18f), new Vector3(0, 0.92f, -0.18f), 0.028f, Swatch.Copper);
            for (float y = 0.5f; y < 0.86f; y += 0.07f)
                f.Cylinder(new Vector3(0, y, -0.18f), 0.07f - (y - 0.5f) * 0.08f, 0.07f - (y - 0.5f) * 0.08f, 0.018f, 8, Swatch.Brass, Swatch.Brass);
            f.GlowBlob(new Vector3(0, 0.96f, -0.18f), Vector3.one * 0.07f, Swatch.Electric);
            Bandana(0.47f, 0.08f, dark);
            Arm(-1, new Vector3(-0.18f, 0.43f, 0), new Vector3(-0.21f, 0.25f, 0.08f), 0.068f, team, Swatch.Leather);
            Arm(1, new Vector3(0.18f, 0.43f, 0), new Vector3(0.2f, 0.34f, 0.2f), 0.068f, team, Swatch.Leather);
            f.Beam(new Vector3(0.2f, 0.3f, 0.16f), new Vector3(0.21f, 0.42f, 0.42f), 0.03f, Swatch.Copper);
            f.Ring(new Vector3(0.21f, 0.42f, 0.42f), 0.02f, 0.045f, 8, Swatch.Brass);
            f.GlowBlob(new Vector3(0.21f, 0.43f, 0.43f), Vector3.one * 0.035f, Swatch.Electric);
            Head(0.49f, 0.57f, 0.09f);
            Hat(0.63f, 0.16f, 0.09f, 0.088f, Swatch.Felt, Swatch.Leather);
            f.Block(new Vector3(-0.05f, 0.665f, 0.07f), new Vector3(0.075f, 0.055f, 0.04f), Swatch.Brass);
            f.Block(new Vector3(0.05f, 0.665f, 0.07f), new Vector3(0.075f, 0.055f, 0.04f), Swatch.Brass);
            f.GlowBlock(new Vector3(-0.05f, 0.675f, 0.092f), new Vector3(0.045f, 0.035f, 0.005f), Swatch.Electric);
            f.GlowBlock(new Vector3(0.05f, 0.675f, 0.092f), new Vector3(0.045f, 0.035f, 0.005f), Swatch.Electric);
            f.To(Limb.Upper);
        }

        static void Prospector(Swatch team, Swatch dark)
        {
            // The Prospector: broad and bearded under a round-crowned hat, a team shirt and braces, a pickaxe in hand,
            // a pack with a gold pan on the back, a lantern at the belt.
            Legs(0.082f, 0.27f, 0.09f, Swatch.Denim, Swatch.Leather);
            f.Taper(new Vector3(0, 0.26f, 0), new Vector2(0.38f, 0.25f), new Vector2(0.42f, 0.26f), 0.29f, team, team);
            f.Beam(new Vector3(-0.1f, 0.28f, 0.13f), new Vector3(-0.11f, 0.54f, 0.11f), 0.03f, Swatch.Leather);
            f.Beam(new Vector3(0.1f, 0.28f, 0.13f), new Vector3(0.11f, 0.54f, 0.11f), 0.03f, Swatch.Leather);
            f.Block(new Vector3(0, 0.27f, 0f), new Vector3(0.4f, 0.045f, 0.27f), Swatch.Leather);
            f.Block(new Vector3(0, 0.3f, -0.19f), new Vector3(0.28f, 0.26f, 0.12f), Swatch.Canvas, Swatch.Leather);
            f.Push(Matrix4x4.TRS(new Vector3(0, 0.46f, -0.26f), Quaternion.Euler(-80, 0, 0), Vector3.one));
            f.Cylinder(Vector3.zero, 0.12f, 0.09f, 0.03f, 10, Swatch.Copper, Swatch.Brass);
            f.Pop();
            f.Cylinder(new Vector3(-0.22f, 0.15f, 0.1f), 0.04f, 0.04f, 0.08f, 6, Swatch.Iron, Swatch.Iron);
            f.GlowBlob(new Vector3(-0.22f, 0.19f, 0.1f), Vector3.one * 0.032f, Swatch.Hay);
            Bandana(0.57f, 0.1f, dark);
            Arm(-1, new Vector3(-0.24f, 0.51f, 0), new Vector3(-0.26f, 0.3f, 0.06f), 0.085f, team);
            Arm(1, new Vector3(0.24f, 0.51f, 0), new Vector3(0.22f, 0.4f, 0.15f), 0.085f, team);
            // The pickaxe: haft up from the fist, the head across the top.
            f.Beam(new Vector3(0.22f, 0.3f, 0.15f), new Vector3(0.2f, 0.82f, 0.08f), 0.036f, Swatch.Timber);
            f.Beam(new Vector3(0.2f, 0.8f, -0.1f), new Vector3(0.2f, 0.84f, 0.26f), 0.035f, Swatch.Iron);
            Head(0.59f, 0.67f, 0.096f);
            f.Blob(new Vector3(0, 0.6f, 0.075f), new Vector3(0.1f, 0.09f, 0.055f), 6, 3, Swatch.Weathered);
            Hat(0.745f, 0.18f, 0.1f, 0.1f, Swatch.Felt, Swatch.Leather, false, 0.02f);
            f.Blob(new Vector3(0, 0.86f, 0), new Vector3(0.1f, 0.05f, 0.1f), 7, 3, Swatch.Felt);
            f.To(Limb.Upper);
        }

        static void Outlaw(Swatch team, Swatch dark)
        {
            // The Outlaw: lean in a long striped poncho, a low wide hat, the team bandana pulled up over the face, a
            // pistol in each hand.
            Legs(0.05f, 0.34f, 0.062f, Swatch.Leather, Swatch.FeltBlack);
            f.Taper(new Vector3(0, 0.33f, 0), new Vector2(0.2f, 0.14f), new Vector2(0.22f, 0.15f), 0.25f, Swatch.Shirt, Swatch.Shirt);
            f.Taper(new Vector3(0, 0.27f, 0), new Vector2(0.44f, 0.32f), new Vector2(0.17f, 0.15f), 0.34f, Swatch.Canvas, Swatch.Canvas);
            f.Taper(new Vector3(0, 0.33f, 0), new Vector2(0.385f, 0.285f), new Vector2(0.34f, 0.26f), 0.045f, team, team);
            f.Taper(new Vector3(0, 0.42f, 0), new Vector2(0.31f, 0.24f), new Vector2(0.27f, 0.21f), 0.035f, dark, dark);
            Arm(-1, new Vector3(-0.13f, 0.52f, 0), new Vector3(-0.22f, 0.38f, 0.18f), 0.056f, Swatch.Canvas);
            f.Block(new Vector3(-0.22f, 0.37f, 0.22f), new Vector3(0.03f, 0.045f, 0.12f), Swatch.Iron);
            Arm(1, new Vector3(0.13f, 0.52f, 0), new Vector3(0.22f, 0.38f, 0.18f), 0.056f, Swatch.Canvas);
            f.Block(new Vector3(0.22f, 0.37f, 0.22f), new Vector3(0.03f, 0.045f, 0.12f), Swatch.Iron);
            Head(0.62f, 0.71f, 0.076f);
            f.Cylinder(new Vector3(0, 0.63f, 0), 0.083f, 0.081f, 0.085f, 8, team, team);
            f.Taper(new Vector3(0, 0.6f, 0.06f), new Vector2(0.1f, 0.03f), new Vector2(0.15f, 0.04f), 0.08f, team, team);
            Hat(0.765f, 0.26f, 0.055f, 0.076f, Swatch.Leather, Swatch.FeltBlack, true, 0.035f);
            f.To(Limb.Upper);
        }

        static void Wrangler(Swatch team, Swatch dark)
        {
            // The Wrangler: broad in a hide vest and chaps over a team shirt, a coiled rope on the hip, a lariat loop
            // swung up overhead.
            Legs(0.076f, 0.3f, 0.084f, Swatch.Leather, Swatch.Leather);
            f.To(Limb.LegL);
            f.Block(new Vector3(-0.076f, 0.09f, 0f), new Vector3(0.11f, 0.18f, 0.11f), Swatch.Horse);
            f.To(Limb.LegR);
            f.Block(new Vector3(0.076f, 0.09f, 0f), new Vector3(0.11f, 0.18f, 0.11f), Swatch.Horse);
            f.To(Limb.Upper);
            f.Taper(new Vector3(0, 0.29f, 0), new Vector2(0.33f, 0.21f), new Vector2(0.37f, 0.22f), 0.29f, team, team);
            f.Block(new Vector3(0, 0.42f, 0.0f), new Vector3(0.36f, 0.16f, 0.235f), Swatch.Horse);
            f.Block(new Vector3(0, 0.3f, 0f), new Vector3(0.36f, 0.05f, 0.23f), Swatch.TimberDark);
            f.Block(new Vector3(0, 0.305f, 0.115f), new Vector3(0.08f, 0.05f, 0.02f), Swatch.Brass);
            f.Cylinder(new Vector3(-0.21f, 0.2f, 0.04f), 0.085f, 0.085f, 0.06f, 10, Swatch.Hay, Swatch.Hay);
            Bandana(0.6f, 0.09f, dark);
            Arm(-1, new Vector3(-0.21f, 0.56f, 0), new Vector3(-0.24f, 0.36f, 0.08f), 0.078f, team, Swatch.Leather);
            Arm(1, new Vector3(0.21f, 0.56f, 0), new Vector3(0.24f, 0.9f, 0.04f), 0.078f, team, Swatch.Leather);
            f.Ring(new Vector3(0.24f, 0.96f, 0.04f), 0.15f, 0.185f, 14, Swatch.Hay);
            f.Beam(new Vector3(0.24f, 0.9f, 0.04f), new Vector3(0.1f, 0.96f, 0.08f), 0.02f, Swatch.Hay);
            Head(0.62f, 0.71f, 0.09f);
            Hat(0.775f, 0.24f, 0.1f, 0.092f, Swatch.Felt, team, true, 0.06f);
            f.To(Limb.Upper);
        }

        static void Sapper(Swatch team, Swatch dark)
        {
            // The Sapper: stocky in a hard hat and canvas jacket with a bandolier of red sticks, a powder keg with a team
            // band strapped on the back, a lit stick in hand.
            Legs(0.072f, 0.24f, 0.078f, Swatch.Denim, Swatch.Leather);
            f.Taper(new Vector3(0, 0.23f, 0), new Vector2(0.31f, 0.21f), new Vector2(0.33f, 0.22f), 0.27f, Swatch.Canvas, Swatch.Canvas);
            f.Beam(new Vector3(-0.15f, 0.47f, 0.11f), new Vector3(0.15f, 0.25f, 0.11f), 0.04f, Swatch.Leather);
            for (int i = 0; i < 4; i++)
            {
                float t = 0.2f + i * 0.2f;
                var p = Vector3.Lerp(new Vector3(-0.15f, 0.47f, 0.125f), new Vector3(0.15f, 0.25f, 0.125f), t);
                f.Block(p + Vector3.down * 0.035f, new Vector3(0.025f, 0.07f, 0.025f), Swatch.Brick);
            }
            f.Cylinder(new Vector3(0, 0.22f, -0.2f), 0.12f, 0.125f, 0.28f, 9, Swatch.Timber, Swatch.Iron);
            f.Cylinder(new Vector3(0, 0.3f, -0.2f), 0.13f, 0.13f, 0.04f, 9, team, team, false);
            f.Cylinder(new Vector3(0, 0.42f, -0.2f), 0.13f, 0.13f, 0.03f, 9, Swatch.Iron, Swatch.Iron, false);
            Bandana(0.52f, 0.088f, team);
            Arm(-1, new Vector3(-0.19f, 0.47f, 0), new Vector3(-0.21f, 0.28f, 0.07f), 0.074f, Swatch.Canvas);
            Arm(1, new Vector3(0.19f, 0.47f, 0), new Vector3(0.19f, 0.42f, 0.24f), 0.074f, Swatch.Canvas);
            f.Beam(new Vector3(0.19f, 0.39f, 0.25f), new Vector3(0.2f, 0.5f, 0.29f), 0.04f, Swatch.Brick);
            f.Beam(new Vector3(0.2f, 0.5f, 0.29f), new Vector3(0.21f, 0.55f, 0.31f), 0.012f, Swatch.Hay);
            f.GlowBlob(new Vector3(0.21f, 0.56f, 0.315f), Vector3.one * 0.035f, Swatch.Hay);
            Head(0.54f, 0.61f, 0.09f);
            f.Blob(new Vector3(0, 0.675f, 0), new Vector3(0.105f, 0.085f, 0.115f), 8, 2, Swatch.HardHat);
            f.Cylinder(new Vector3(0, 0.665f, 0.01f), 0.14f, 0.135f, 0.022f, 10, Swatch.HardHat, Swatch.HardHat);
            f.Block(new Vector3(0, 0.7f, 0.1f), new Vector3(0.045f, 0.035f, 0.02f), Swatch.Iron);
            f.GlowBlob(new Vector3(0, 0.717f, 0.112f), Vector3.one * 0.016f, Swatch.Hay);
            f.To(Limb.Upper);
        }

        static void Sawbones(Swatch team, Swatch dark)
        {
            // The Sawbones: thin and tall under a stovepipe hat, a grey waistcoat over shirt sleeves with a team armband,
            // round spectacles, a black doctor's bag in one hand and a green tonic in the other.
            Legs(0.05f, 0.33f, 0.062f, Swatch.FeltBlack, Swatch.FeltBlack);
            f.Taper(new Vector3(0, 0.32f, 0), new Vector2(0.22f, 0.15f), new Vector2(0.26f, 0.16f), 0.26f, Swatch.Shirt, Swatch.Shirt);
            f.Block(new Vector3(0, 0.33f, 0.01f), new Vector3(0.245f, 0.21f, 0.17f), Swatch.Stone);
            f.Beam(new Vector3(-0.06f, 0.46f, 0.09f), new Vector3(0.06f, 0.43f, 0.09f), 0.012f, Swatch.Brass);
            f.Taper(new Vector3(0, 0.12f, -0.02f), new Vector2(0.27f, 0.13f), new Vector2(0.25f, 0.15f), 0.24f, Swatch.FeltBlack, Swatch.FeltBlack);
            Bandana(0.6f, 0.07f, Swatch.Paint);
            Arm(-1, new Vector3(-0.16f, 0.56f, 0), new Vector3(-0.2f, 0.32f, 0.05f), 0.058f, Swatch.Shirt);
            f.Cylinder(new Vector3(-0.172f, 0.47f, 0.018f), 0.04f, 0.04f, 0.04f, 7, team, team, false);
            f.Block(new Vector3(-0.21f, 0.19f, 0.06f), new Vector3(0.16f, 0.11f, 0.08f), Swatch.FeltBlack);
            f.Block(new Vector3(-0.21f, 0.3f, 0.06f), new Vector3(0.05f, 0.02f, 0.02f), Swatch.Brass);
            Arm(1, new Vector3(0.16f, 0.56f, 0), new Vector3(0.18f, 0.45f, 0.24f), 0.058f, Swatch.Shirt);
            f.Cylinder(new Vector3(0.18f, 0.46f, 0.27f), 0.03f, 0.02f, 0.08f, 6, Swatch.Crop, Swatch.Crop);
            f.Block(new Vector3(0.18f, 0.54f, 0.27f), new Vector3(0.022f, 0.022f, 0.022f), Swatch.Timber);
            Head(0.62f, 0.69f, 0.078f);
            f.Block(new Vector3(-0.035f, 0.71f, 0.076f), new Vector3(0.05f, 0.03f, 0.012f), Swatch.Brass);
            f.Block(new Vector3(0.035f, 0.71f, 0.076f), new Vector3(0.05f, 0.03f, 0.012f), Swatch.Brass);
            f.Blob(new Vector3(0, 0.645f, 0.06f), new Vector3(0.05f, 0.025f, 0.03f), 5, 2, Swatch.Weathered);
            // A stovepipe: a narrow brim and a tall straight crown with a team band.
            f.Cylinder(new Vector3(0, 0.75f, 0), 0.13f, 0.125f, 0.022f, 12, Swatch.FeltBlack, Swatch.FeltBlack);
            f.Cylinder(new Vector3(0, 0.772f, 0), 0.075f, 0.08f, 0.2f, 10, Swatch.FeltBlack, Swatch.FeltBlack);
            f.Cylinder(new Vector3(0, 0.772f, 0), 0.079f, 0.08f, 0.04f, 10, team, team, false);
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
