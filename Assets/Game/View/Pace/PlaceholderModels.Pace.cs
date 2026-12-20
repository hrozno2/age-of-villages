using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>The four landmarks and the siege engine: simple shapes, each told apart by its outline.</summary>
    public static partial class PlaceholderModels
    {
        // Draws the landmark of this id; false for any other building.
        static bool Landmark(Spec s, string id, Swatch team, Swatch roof, ref float h)
        {
            const float b = 0.1f;
            switch (id)
            {
                case "hospital": // a long white house with a cupola and a red cross
                    Foundation(2.8f, 2.6f);
                    body.Block(new Vector3(0, b, 0.2f), new Vector3(2.4f, 1.5f, 1.5f), Swatch.Paint);
                    body.Gable(new Vector3(0, b + 1.5f, 0.2f), 2.4f, 1.5f, 0.6f, 0.14f, roof, Swatch.Paint, true);
                    body.Block(new Vector3(0, b + 1.9f, 0.2f), new Vector3(0.6f, 0.7f, 0.6f), Swatch.Paint, roof);
                    body.Block(new Vector3(0, b + 0.85f, -0.58f), new Vector3(0.16f, 0.5f, 0.05f), Swatch.TeamRed);
                    body.Block(new Vector3(0, b + 1.02f, -0.58f), new Vector3(0.5f, 0.16f, 0.05f), Swatch.TeamRed);
                    for (int i = -1; i <= 1; i += 2) { Opening(i * 0.75f, b + 0.3f, -0.56f, 0.32f, 0.36f); Opening(i * 0.75f, b + 0.95f, -0.56f, 0.32f, 0.36f); }
                    Opening(0, b, -0.56f, 0.44f, 0.66f, Swatch.TimberDark, Swatch.Timber);
                    FlagPole(s, new Vector3(0, b + 2.6f, 0.2f), 0.6f);
                    h = 3.4f; return true;
                case "ironworks": // a brick hall with two tall stacks
                    Foundation(2.8f, 2.6f);
                    body.Block(new Vector3(-0.2f, b, 0.1f), new Vector3(2.1f, 1.3f, 1.8f), Swatch.Brick);
                    body.Gable(new Vector3(-0.2f, b + 1.3f, 0.1f), 2.1f, 1.8f, 0.5f, 0.1f, Swatch.Iron, Swatch.Brick, true);
                    for (int i = 0; i < 2; i++)
                    {
                        body.Cylinder(new Vector3(1.1f, b, -0.35f + i * 0.9f), 0.24f, 0.16f, 2.9f, 10, Swatch.Brick, Swatch.FeltBlack);
                        body.Ring(new Vector3(1.1f, b + 2.7f, -0.35f + i * 0.9f), 0.16f, 0.24f, 10, team);
                    }
                    Opening(-0.2f, b, -0.82f, 0.9f, 0.85f, Swatch.Electric, Swatch.Iron);
                    body.Block(new Vector3(-0.2f, b + 1.0f, -0.83f), new Vector3(1.3f, 0.14f, 0.06f), team);
                    h = 3.2f; return true;
                case "trophylodge": // a log lodge under a steep roof, great horns over the door
                    Foundation(2.8f, 2.6f);
                    for (int i = 0; i < 6; i++) body.Block(new Vector3(0, b + i * 0.2f, 0.15f), new Vector3(2.2f + (i % 2) * 0.12f, 0.19f, 1.7f + ((i + 1) % 2) * 0.12f), i % 2 == 0 ? Swatch.Timber : Swatch.TimberDark);
                    body.Gable(new Vector3(0, b + 1.2f, 0.15f), 2.3f, 1.8f, 1.3f, 0.22f, roof, Swatch.Timber, false);
                    Opening(0, b, -0.78f, 0.5f, 0.75f, Swatch.TimberDark, Swatch.Plank);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        body.Beam(new Vector3(0, b + 1.35f, -0.95f), new Vector3(i * 0.55f, b + 1.5f, -1.0f), 0.1f, Swatch.Canvas);
                        body.Beam(new Vector3(i * 0.55f, b + 1.5f, -1.0f), new Vector3(i * 0.7f, b + 1.95f, -1.0f), 0.07f, Swatch.Canvas);
                        body.Block(new Vector3(i * 0.95f, b + 0.2f, -0.82f), new Vector3(0.3f, 0.8f, 0.03f), team);
                    }
                    h = 2.9f; return true;
                case "citadel": // a square stone keep with four corner towers
                    Foundation(2.9f, 2.9f);
                    body.Block(new Vector3(0, b, 0), new Vector3(1.7f, 1.9f, 1.7f), Swatch.Stone);
                    for (int x = -1; x <= 1; x += 2)
                        for (int z = -1; z <= 1; z += 2)
                        {
                            body.Cylinder(new Vector3(x * 0.95f, b, z * 0.95f), 0.42f, 0.36f, 2.3f, 8, Swatch.Stone, Swatch.RockDark);
                            body.Ring(new Vector3(x * 0.95f, b + 2.1f, z * 0.95f), 0.36f, 0.44f, 8, team);
                        }
                    for (int i = -1; i <= 1; i++) body.Block(new Vector3(i * 0.5f, b + 1.9f, -0.75f), new Vector3(0.26f, 0.24f, 0.2f), Swatch.Stone);
                    Opening(0, b, -0.87f, 0.56f, 0.8f, Swatch.TimberDark, Swatch.Iron);
                    FlagPole(s, new Vector3(0, b + 1.9f, 0), 0.9f);
                    h = 3.2f; return true;
                default: return false;
            }
        }

        // An armoured steam engine on four big wheels with a long gun, facing +z.
        static Spec SiegeEngine(int owner)
        {
            body.Clear(); lit.Clear(); glow.Clear();
            var team = Swatches.Team(owner);
            body.Block(new Vector3(0, 0.3f, 0), new Vector3(0.95f, 0.22f, 1.9f), Swatch.TimberDark);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    body.Cylinder(new Vector3(x * 0.56f, 0f, z * 0.62f), 0.3f, 0.3f, 0.6f, 10, Swatch.Iron, Swatch.Brass);
                    body.Block(new Vector3(x * 0.5f, 0.52f, z * 0.45f), new Vector3(0.08f, 0.5f, 0.85f), Swatch.Iron, team);
                }
            body.Block(new Vector3(0, 0.52f, -0.55f), new Vector3(0.8f, 0.75f, 0.7f), Swatch.Iron, team);
            body.Cylinder(new Vector3(0, 0.52f, -0.05f), 0.3f, 0.3f, 0.5f, 10, Swatch.Brass, Swatch.Iron);
            body.Cylinder(new Vector3(0, 1.2f, -0.6f), 0.12f, 0.2f, 0.5f, 8, Swatch.Iron, Swatch.FeltBlack);
            body.Beam(new Vector3(0, 0.85f, 0.1f), new Vector3(0, 1.05f, 1.45f), 0.22f, Swatch.Iron);
            body.Beam(new Vector3(0, 1.03f, 1.3f), new Vector3(0, 1.07f, 1.5f), 0.3f, Swatch.Brass);
            return Finish(new Spec(), "siegetrain", new Vector2(1.4f, 2f), 1.7f, false);
        }
    }
}
