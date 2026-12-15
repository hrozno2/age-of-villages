using UnityEngine;

namespace AgeOfVillages.View
{
    public static partial class PlaceholderModels
    {
        /// <summary>The def id of the first hero, whose model is <see cref="Marshal"/>.</summary>
        public const string MarshalId = "marshal";
        public const string PreacherId = "preacher", TinkererId = "tinkerer", ProspectorId = "prospector", OutlawId = "outlaw";
        public const string WranglerId = "wrangler", SapperId = "sapper", SawbonesId = "sawbones";

        /// <summary>Whether the id is one of the five heroes' (drawn at hero scale).</summary>
        public static bool IsHeroId(string id)
        {
            return id == MarshalId || id == PreacherId || id == TinkererId || id == ProspectorId || id == OutlawId
                || id == WranglerId || id == SapperId || id == SawbonesId;
        }

        /// <summary>Heroes are drawn a third bigger than the other figures.</summary>
        const float HeroScale = 1.35f;

        static Mesh barBack, barFill;
        static readonly System.Collections.Generic.Dictionary<int, Mesh> teamBarFills = new System.Collections.Generic.Dictionary<int, Mesh>();

        /// <summary>The fill of a hero's health bar in its owner's team colour (see <see cref="HeroBarMesh"/>).</summary>
        public static Mesh HeroBarFill(int owner)
        {
            if (teamBarFills.TryGetValue(owner, out var cached) && cached != null) return cached;
            var k = new MeshKit();
            const float h = 0.09f;
            k.Quad(new Vector3(0, 0, -0.002f), new Vector3(0, h, -0.002f), new Vector3(1, h, -0.002f), new Vector3(1, 0, -0.002f), Swatches.Team(owner), 0.2f, 1f, true);
            var mesh = k.ToMesh("Hero bar fill " + owner);
            teamBarFills[owner] = mesh;
            return mesh;
        }

        static void Marshal(Swatch team)
        {
            // The Marshal: tall, a long duster down to the boots, a tall brimmed hat with a brass star, the team
            // bandana at the throat, a rifle held across the body.
            Legs(0.06f, 0.3f, 0.075f, Swatch.FeltBlack, Swatch.Leather);
            Torso(0.3f, 0.26f, new Vector2(0.26f, 0.17f), new Vector2(0.32f, 0.19f), Swatch.Shirt);
            body.Taper(new Vector3(0, 0.06f, -0.01f), new Vector2(0.4f, 0.26f), new Vector2(0.32f, 0.2f), 0.54f, Swatch.Duster, Swatch.Duster);
            body.Block(new Vector3(0, 0.6f, -0.01f), new Vector3(0.36f, 0.035f, 0.2f), Swatch.Duster);
            // Shoulder cape and a belt with a brass buckle.
            body.Block(new Vector3(0, 0.56f, -0.01f), new Vector3(0.4f, 0.06f, 0.24f), Swatch.Leather);
            body.Block(new Vector3(0, 0.33f, 0.095f), new Vector3(0.05f, 0.045f, 0.02f), Swatch.Brass);
            Arm(new Vector3(-0.19f, 0.58f, 0), new Vector3(-0.12f, 0.42f, 0.2f), 0.07f, Swatch.Duster);
            Arm(new Vector3(0.19f, 0.58f, 0), new Vector3(0.15f, 0.5f, 0.24f), 0.07f, Swatch.Duster);
            body.Beam(new Vector3(-0.18f, 0.33f, 0.2f), new Vector3(0.24f, 0.68f, 0.24f), 0.035f, Swatch.Iron);
            body.Beam(new Vector3(-0.22f, 0.31f, 0.2f), new Vector3(-0.1f, 0.4f, 0.21f), 0.055f, Swatch.Timber);
            body.Push(Matrix4x4.TRS(new Vector3(0.12f, 0.5f, 0.103f), Quaternion.Euler(0, 180, 0), Vector3.one));
            Star(body, Vector3.zero, 0.045f, 0.012f, Swatch.Brass);
            body.Pop();
            Bandana(0.64f, 0.085f, team);
            Head(0.73f, 0.085f);
            Hat(0.79f, 0.2f, 0.14f, 0.085f, Swatch.FeltBlack);
            body.Push(Matrix4x4.TRS(new Vector3(0, 0.84f, 0.083f), Quaternion.Euler(0, 180, 0), Vector3.one));
            Star(body, Vector3.zero, 0.035f, 0.01f, Swatch.Brass);
            body.Pop();
        }

        static void Preacher(Swatch team)
        {
            // The Preacher: a black frock coat to the knees, a white collar, a wide flat-brimmed hat, a book held out.
            Legs(0.055f, 0.3f, 0.07f, Swatch.FeltBlack, Swatch.FeltBlack);
            Torso(0.3f, 0.27f, new Vector2(0.24f, 0.16f), new Vector2(0.28f, 0.18f), Swatch.FeltBlack);
            body.Taper(new Vector3(0, 0.12f, -0.01f), new Vector2(0.34f, 0.22f), new Vector2(0.28f, 0.19f), 0.46f, Swatch.FeltBlack, Swatch.FeltBlack);
            body.Block(new Vector3(0, 0.57f, 0.07f), new Vector3(0.1f, 0.04f, 0.04f), Swatch.Canvas);
            Arm(new Vector3(-0.17f, 0.56f, 0), new Vector3(-0.2f, 0.32f, 0.04f), 0.065f, Swatch.FeltBlack);
            Arm(new Vector3(0.17f, 0.56f, 0), new Vector3(0.14f, 0.52f, 0.3f), 0.065f, Swatch.FeltBlack);
            body.Block(new Vector3(0.14f, 0.53f, 0.33f), new Vector3(0.14f, 0.03f, 0.1f), Swatch.Leather);
            body.Block(new Vector3(0.14f, 0.56f, 0.33f), new Vector3(0.12f, 0.012f, 0.09f), Swatch.Canvas);
            Bandana(0.62f, 0.08f, team);
            Head(0.71f, 0.08f);
            Hat(0.77f, 0.27f, 0.07f, 0.08f, Swatch.FeltBlack, false);
        }

        static void Tinkerer(Swatch team)
        {
            // The Tinkerer: short, a leather apron, brass goggles on the hat, a coil on its back with a glowing tip.
            Legs(0.06f, 0.2f, 0.07f, Swatch.Denim, Swatch.Leather);
            Torso(0.2f, 0.24f, new Vector2(0.26f, 0.18f), new Vector2(0.28f, 0.19f), Swatch.Shirt);
            body.Block(new Vector3(0, 0.1f, 0.09f), new Vector3(0.24f, 0.32f, 0.03f), Swatch.Leather);
            Arm(new Vector3(-0.17f, 0.42f, 0), new Vector3(-0.2f, 0.24f, 0.1f), 0.065f, Swatch.Shirt);
            Arm(new Vector3(0.17f, 0.42f, 0), new Vector3(0.2f, 0.3f, 0.18f), 0.065f, Swatch.Shirt);
            body.Beam(new Vector3(0.2f, 0.3f, 0.18f), new Vector3(0.2f, 0.22f, 0.3f), 0.03f, Swatch.Iron);
            // The coil: a brass drum on the back and a copper rod up to the glowing tip.
            body.Cylinder(new Vector3(0, 0.24f, -0.17f), 0.09f, 0.09f, 0.2f, 8, Swatch.Brass, Swatch.Copper);
            body.Beam(new Vector3(0, 0.44f, -0.17f), new Vector3(0, 0.82f, -0.17f), 0.025f, Swatch.Copper);
            glow.Blob(new Vector3(0, 0.86f, -0.17f), Vector3.one * 0.06f, 7, 4, Swatch.Electric);
            Bandana(0.47f, 0.08f, team);
            Head(0.56f, 0.085f);
            Hat(0.62f, 0.15f, 0.09f, 0.085f, Swatch.Felt);
            body.Block(new Vector3(-0.045f, 0.66f, 0.075f), new Vector3(0.06f, 0.04f, 0.03f), Swatch.Brass);
            body.Block(new Vector3(0.045f, 0.66f, 0.075f), new Vector3(0.06f, 0.04f, 0.03f), Swatch.Brass);
        }

        static void Prospector(Swatch team)
        {
            // The Prospector: broad and bearded under a round-crowned hat, a pickaxe over the shoulder, a lantern at
            // the belt.
            Legs(0.08f, 0.27f, 0.085f, Swatch.Denim, Swatch.Leather);
            Torso(0.27f, 0.28f, new Vector2(0.36f, 0.24f), new Vector2(0.4f, 0.25f), Swatch.Shirt);
            body.Block(new Vector3(0, 0.3f, 0.12f), new Vector3(0.32f, 0.04f, 0.02f), Swatch.Leather);
            Arm(new Vector3(-0.23f, 0.52f, 0), new Vector3(-0.25f, 0.3f, 0.05f), 0.08f, Swatch.Shirt);
            Arm(new Vector3(0.23f, 0.52f, 0), new Vector3(0.2f, 0.62f, 0.05f), 0.08f, Swatch.Shirt);
            body.Beam(new Vector3(0.24f, 0.4f, 0.12f), new Vector3(0.16f, 0.9f, -0.12f), 0.035f, Swatch.Timber);
            body.Beam(new Vector3(0.02f, 0.86f, -0.16f), new Vector3(0.3f, 0.92f, -0.08f), 0.03f, Swatch.Iron);
            body.Cylinder(new Vector3(-0.2f, 0.16f, 0.1f), 0.04f, 0.04f, 0.08f, 6, Swatch.Iron, Swatch.Iron);
            glow.Blob(new Vector3(-0.2f, 0.2f, 0.1f), Vector3.one * 0.03f, 5, 3, Swatch.Hay);
            Bandana(0.58f, 0.1f, team);
            Head(0.67f, 0.095f);
            body.Blob(new Vector3(0, 0.6f, 0.07f), new Vector3(0.09f, 0.08f, 0.05f), 6, 3, Swatch.Weathered);
            Hat(0.74f, 0.17f, 0.1f, 0.1f, Swatch.Felt, false);
            body.Blob(new Vector3(0, 0.86f, 0), new Vector3(0.1f, 0.05f, 0.1f), 7, 3, Swatch.Felt);
        }

        static void Outlaw(Swatch team)
        {
            // The Outlaw: lean in a long poncho and a low wide hat, the bandana up over the face, two pistols.
            Legs(0.05f, 0.34f, 0.06f, Swatch.Leather, Swatch.FeltBlack);
            Torso(0.34f, 0.24f, new Vector2(0.2f, 0.14f), new Vector2(0.22f, 0.15f), Swatch.Shirt);
            body.Taper(new Vector3(0, 0.3f, 0), new Vector2(0.4f, 0.3f), new Vector2(0.16f, 0.14f), 0.32f, Swatch.Canvas, Swatch.Canvas);
            Arm(new Vector3(-0.12f, 0.52f, 0), new Vector3(-0.22f, 0.36f, 0.16f), 0.055f, Swatch.Canvas);
            Arm(new Vector3(0.12f, 0.52f, 0), new Vector3(0.22f, 0.36f, 0.16f), 0.055f, Swatch.Canvas);
            body.Beam(new Vector3(-0.22f, 0.36f, 0.16f), new Vector3(-0.22f, 0.38f, 0.3f), 0.03f, Swatch.Iron);
            body.Beam(new Vector3(0.22f, 0.36f, 0.16f), new Vector3(0.22f, 0.38f, 0.3f), 0.03f, Swatch.Iron);
            Head(0.71f, 0.075f);
            body.Cylinder(new Vector3(0, 0.63f, 0), 0.082f, 0.08f, 0.08f, 8, team, team);
            Hat(0.77f, 0.24f, 0.06f, 0.075f, Swatch.Leather);
        }

        static void Wrangler(Swatch team)
        {
            // The Wrangler: broad in a hide vest and chaps, a coiled lasso on one hip, a rope swung overhead.
            Legs(0.075f, 0.3f, 0.08f, Swatch.Leather, Swatch.Leather);
            Torso(0.3f, 0.27f, new Vector2(0.32f, 0.21f), new Vector2(0.36f, 0.22f), Swatch.Shirt);
            body.Block(new Vector3(0, 0.44f, 0.02f), new Vector3(0.34f, 0.26f, 0.2f), Swatch.Horse);
            Arm(new Vector3(-0.2f, 0.56f, 0), new Vector3(-0.24f, 0.34f, 0.06f), 0.075f, Swatch.Shirt);
            Arm(new Vector3(0.2f, 0.56f, 0), new Vector3(0.24f, 0.92f, 0.02f), 0.075f, Swatch.Shirt);
            body.Ring(new Vector3(0.24f, 0.98f, 0.02f), 0.13f, 0.16f, 12, Swatch.Hay);
            body.Cylinder(new Vector3(-0.22f, 0.24f, 0.06f), 0.08f, 0.08f, 0.05f, 10, Swatch.Hay, Swatch.Hay);
            Bandana(0.62f, 0.09f, team);
            Head(0.71f, 0.09f);
            Hat(0.77f, 0.22f, 0.1f, 0.09f, Swatch.Felt);
        }

        static void Sapper(Swatch team)
        {
            // The Sapper: stocky in a hard hat and canvas jacket, a powder keg on the back, a lit fuse in hand.
            Legs(0.07f, 0.24f, 0.075f, Swatch.Denim, Swatch.Leather);
            Torso(0.24f, 0.26f, new Vector2(0.3f, 0.2f), new Vector2(0.32f, 0.21f), Swatch.Canvas);
            body.Cylinder(new Vector3(0, 0.26f, -0.18f), 0.1f, 0.11f, 0.24f, 8, Swatch.Timber, Swatch.Iron);
            Arm(new Vector3(-0.18f, 0.48f, 0), new Vector3(-0.2f, 0.28f, 0.06f), 0.07f, Swatch.Canvas);
            Arm(new Vector3(0.18f, 0.48f, 0), new Vector3(0.18f, 0.4f, 0.24f), 0.07f, Swatch.Canvas);
            body.Beam(new Vector3(0.18f, 0.4f, 0.24f), new Vector3(0.2f, 0.5f, 0.3f), 0.02f, Swatch.Hay);
            glow.Blob(new Vector3(0.2f, 0.52f, 0.31f), Vector3.one * 0.035f, 5, 3, Swatch.Hay);
            Bandana(0.53f, 0.085f, team);
            Head(0.62f, 0.088f);
            Hat(0.68f, 0.13f, 0.08f, 0.088f, Swatch.HardHat, false);
        }

        static void Sawbones(Swatch team)
        {
            // The Sawbones: thin in a grey waistcoat and shirt sleeves, round spectacles, a black doctor's bag.
            Legs(0.05f, 0.32f, 0.06f, Swatch.FeltBlack, Swatch.FeltBlack);
            Torso(0.32f, 0.25f, new Vector2(0.22f, 0.15f), new Vector2(0.25f, 0.16f), Swatch.Shirt);
            body.Block(new Vector3(0, 0.46f, 0.02f), new Vector3(0.24f, 0.22f, 0.17f), Swatch.Stone);
            Arm(new Vector3(-0.15f, 0.56f, 0), new Vector3(-0.18f, 0.34f, 0.04f), 0.055f, Swatch.Shirt);
            Arm(new Vector3(0.15f, 0.56f, 0), new Vector3(0.2f, 0.3f, 0.08f), 0.055f, Swatch.Shirt);
            body.Block(new Vector3(0.21f, 0.22f, 0.08f), new Vector3(0.14f, 0.1f, 0.07f), Swatch.FeltBlack);
            body.Block(new Vector3(0.21f, 0.28f, 0.08f), new Vector3(0.04f, 0.02f, 0.02f), Swatch.Brass);
            Bandana(0.62f, 0.075f, team);
            Head(0.7f, 0.078f);
            body.Block(new Vector3(0, 0.72f, 0.075f), new Vector3(0.11f, 0.025f, 0.015f), Swatch.Brass);
            Hat(0.76f, 0.15f, 0.11f, 0.078f, Swatch.FeltBlack);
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
            const float h = 0.09f;
            if (part == 0) k.Quad(new Vector3(-0.025f, -0.025f, 0), new Vector3(-0.025f, h + 0.025f, 0), new Vector3(1.025f, h + 0.025f, 0), new Vector3(1.025f, -0.025f, 0), Swatch.FeltBlack, 0.2f, 1f, true);
            else k.Quad(new Vector3(0, 0, -0.002f), new Vector3(0, h, -0.002f), new Vector3(1, h, -0.002f), new Vector3(1, 0, -0.002f), Swatch.Crop, 0.2f, 1f, true);
            var mesh = k.ToMesh(part == 0 ? "Hero bar back" : "Hero bar fill");
            if (part == 0) barBack = mesh; else barFill = mesh;
            return mesh;
        }
    }
}
