using UnityEngine;

namespace AgeOfVillages.View
{
    // Walls round: the wall and gate pieces. Each fills its tile edge to edge, so a line of them reads as one wall.
    public static partial class PlaceholderModels
    {
        /// <summary>A log palisade on a stone footing, sharpened stakes on top, a team band along it.</summary>
        static void WallPiece(Swatch team)
        {
            body.Block(Vector3.zero, new Vector3(1f, 0.12f, 1f), Swatch.Stone, Swatch.Stone);
            const int logs = 4;
            for (int i = 0; i < logs; i++)
            {
                float x = -0.375f + i * 0.25f;
                for (int j = 0; j < logs; j++)
                {
                    float z = -0.375f + j * 0.25f;
                    if (j != 1 && j != 2) continue;
                    body.Cylinder(new Vector3(x, 0.12f, z), 0.13f, 0.13f, 0.85f, 6, Swatch.Timber, Swatch.Plank, true, i * 30f);
                    body.Cylinder(new Vector3(x, 0.97f, z), 0.13f, 0.01f, 0.2f, 6, Swatch.Plank, Swatch.Plank, false, i * 30f);
                }
            }
            body.Block(new Vector3(0, 0.55f, 0), new Vector3(1.02f, 0.1f, 0.62f), team);
        }

        /// <summary>Two heavy posts, a crossbeam with a team banner and a pair of plank doors between them.</summary>
        static void GatePiece(Swatch team, Swatch roof)
        {
            body.Block(Vector3.zero, new Vector3(1f, 0.08f, 1f), Swatch.Stone, Swatch.Stone);
            body.Block(new Vector3(-0.42f, 0.08f, 0), new Vector3(0.18f, 1.35f, 0.5f), Swatch.TimberDark);
            body.Block(new Vector3(0.42f, 0.08f, 0), new Vector3(0.18f, 1.35f, 0.5f), Swatch.TimberDark);
            body.Block(new Vector3(0, 1.3f, 0), new Vector3(1.04f, 0.16f, 0.56f), Swatch.Timber, roof);
            body.Block(new Vector3(0, 1.0f, -0.29f), new Vector3(0.5f, 0.26f, 0.03f), team);
            body.Block(new Vector3(-0.17f, 0.12f, 0.02f), new Vector3(0.32f, 0.78f, 0.08f), Swatch.Plank);
            body.Block(new Vector3(0.17f, 0.12f, 0.02f), new Vector3(0.32f, 0.78f, 0.08f), Swatch.Plank);
            body.Beam(new Vector3(-0.32f, 0.5f, -0.03f), new Vector3(0.32f, 0.5f, -0.03f), 0.04f, Swatch.Iron);
        }
    }
}
