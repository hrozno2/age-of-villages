using UnityEngine;

namespace AgeOfVillages.View
{
    public static partial class PlaceholderModels
    {
        /// <summary>The def id of the first hero, whose model is <see cref="Marshal"/>.</summary>
        public const string MarshalId = "marshal";

        /// <summary>Heroes are drawn a third bigger than the other figures.</summary>
        const float HeroScale = 1.35f;

        static Mesh barBack, barFill;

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
