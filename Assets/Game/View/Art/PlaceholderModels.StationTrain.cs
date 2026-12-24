using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>The Railroad Station's own train: the length of track that is there only while it comes, and the car its
    /// soldiers ride in. Its engine is the night freight's (<see cref="NightEngine"/>).</summary>
    public static partial class PlaceholderModels
    {
        /// <summary>How high the wheels stand on <see cref="StationTrack"/>.</summary>
        public const float StationRail = 0.2f;

        /// <summary>A straight track along +z: a gravel bed, ties, two rails and a buffer stop at its far end.</summary>
        public static Mesh StationTrack(float from, float to)
        {
            var k = new MeshKit { Fine = DrawsCloseUp };
            const float bed = 0.09f, half = 0.5f;
            int n = Mathf.CeilToInt(to - from);
            float step = (to - from) / n;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = new Vector3(0f, 0.01f, from + i * step), b = a + Vector3.forward * step;
                RailBed.Bank(k, a, b, Vector3.right, Vector3.right, 0.8f, 1.2f, bed, i, 8700);
                RailBed.Gravel(k, a, b, Vector3.right, 0.8f, 1.2f, bed, i, 8700, true);
            }
            for (float z = from + 0.3f; z < to; z += 0.72f)
            {
                k.Push(new Vector3(0f, bed - 0.02f, z), (Noise.Hash((int)(z * 10f), 1, 8701) - 0.5f) * 6f);
                k.Block(Vector3.zero, new Vector3(1.55f, 0.08f, 0.26f), Swatch.TimberDark, Swatch.Timber);
                k.Pop();
            }
            for (int side = -1; side <= 1; side += 2)
            {
                k.Block(new Vector3(side * half, bed, (from + to) * 0.5f), new Vector3(0.1f, StationRail - bed, to - from), Swatch.Iron, Swatch.IceStone);
                k.Beam(new Vector3(side * half, 0f, to), new Vector3(side * half, 0.86f, to), 0.16f, Swatch.TimberDark);
            }
            k.Beam(new Vector3(-0.85f, 0.74f, to), new Vector3(0.85f, 0.74f, to), 0.22f, Swatch.Brick);
            return k.ToMesh("Station track");
        }

        /// <summary>A plank car with benches under a bowed canvas top in its side's cloth, built along +z.</summary>
        public static Mesh TroopCar(int owner)
        {
            var k = new MeshKit { Fine = DrawsCloseUp };
            k.Block(new Vector3(0f, 0.34f, 0f), new Vector3(1.1f, 0.13f, 2.2f), Swatch.TimberDark, Swatch.Plank);
            for (int side = -1; side <= 1; side += 2)
            {
                k.Block(new Vector3(side * 0.3f, 0.47f, 0f), new Vector3(0.24f, 0.2f, 1.9f), Swatch.Timber);
                for (int end = -1; end <= 1; end += 2)
                {
                    k.Push(Matrix4x4.TRS(new Vector3(side * 0.5f, 0.24f, end * 0.72f), Quaternion.Euler(0f, 0f, 90f), Vector3.one));
                    k.Cylinder(new Vector3(0f, -0.05f, 0f), 0.24f, 0.24f, 0.1f, 10, Swatch.Iron, Swatch.Iron);
                    k.Pop();
                    // Two boards a side, open in the middle to step out.
                    for (int b = 0; b < 2; b++) k.Block(new Vector3(side * 0.53f, 0.5f + b * 0.19f, end * 0.72f), new Vector3(0.05f, 0.16f, 0.74f), b == 0 ? Swatch.Plank : Swatch.Weathered);
                }
                for (int hoop = 0; hoop < 4; hoop++) k.Beam(new Vector3(side * 0.56f, 0.45f, -1.05f + hoop * 0.7f), new Vector3(side * 0.58f, 0.95f, -1.05f + hoop * 0.7f), 0.05f, Swatch.TimberDark);
            }
            // The canvas: bowed over four hoops, sagging between them, a pale stripe in the middle; its underside shows at the open sides.
            const int across = 9, along = 7;
            var p = new Vector3[across * along];
            for (int r = 0; r < along; r++)
                for (int c = 0; c < across; c++)
                {
                    float turn = c / (across - 1f) * Mathf.PI, sag = r % 2 == 0 ? 0f : 0.045f;
                    p[r * across + c] = new Vector3(-0.62f * Mathf.Cos(turn), 0.92f + (0.62f - sag) * Mathf.Sin(turn), -1.12f + r * 0.3733f);
                }
            Swatch cloth = Swatches.Cloth(owner), dark = Swatches.ClothDark(owner);
            k.Smooth(p, across, along, false, false, new[] { cloth, cloth, Swatch.Canvas, Swatch.Canvas, cloth, cloth });
            k.Smooth(p, across, along, false, true, new[] { dark });
            return k.ToMesh("Troop car " + owner);
        }
    }
}
