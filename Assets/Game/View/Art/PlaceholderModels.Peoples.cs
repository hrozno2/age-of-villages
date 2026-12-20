using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>Peoples round: the Glacians' Gallery Mouth, one tile: a ring of ice blocks round a dark shaft, a timber
    /// frame with a winch over it and the owner's pennant.</summary>
    public static partial class PlaceholderModels
    {
        static void GalleryMouth(Swatch team)
        {
            // The ring: eight blocks of ice, alternately tall and short, and the dark of the shaft inside.
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                var at = new Vector3(Mathf.Cos(a) * 0.34f, 0f, Mathf.Sin(a) * 0.34f);
                body.Push(at, -i * 45f, 1f);
                body.Block(Vector3.zero, new Vector3(0.2f, i % 2 == 0 ? 0.3f : 0.2f, 0.26f), i % 2 == 0 ? Swatch.IceStone : Swatch.IceDark, Swatch.Snow);
                body.Pop();
            }
            body.Cylinder(new Vector3(0, 0.02f, 0), 0.27f, 0.27f, 0.02f, 8, Swatch.FeltBlack, Swatch.FeltBlack);
            // The frame and winch.
            body.Beam(new Vector3(-0.36f, 0f, 0f), new Vector3(-0.3f, 0.78f, 0f), 0.06f, Swatch.TimberDark);
            body.Beam(new Vector3(0.36f, 0f, 0f), new Vector3(0.3f, 0.78f, 0f), 0.06f, Swatch.TimberDark);
            body.Beam(new Vector3(-0.36f, 0.76f, 0f), new Vector3(0.36f, 0.76f, 0f), 0.07f, Swatch.Timber);
            body.Beam(new Vector3(0f, 0.72f, 0f), new Vector3(0f, 0.2f, 0f), 0.02f, Swatch.Canvas);
            body.Block(new Vector3(0.3f, 0.78f, 0f), new Vector3(0.04f, 0.22f, 0.02f), Swatch.Timber, Swatch.Timber);
            body.Block(new Vector3(0.38f, 0.9f, 0f), new Vector3(0.16f, 0.1f, 0.02f), team, team);
        }
    }
}
