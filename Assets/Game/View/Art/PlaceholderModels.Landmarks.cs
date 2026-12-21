using UnityEngine;

namespace AgeOfVillages.View
{
    public static partial class PlaceholderModels
    {
        /// <summary>The flag mesh in an owner's colour (-1 for unowned canvas).</summary>
        public static Mesh FlagMeshFor(int owner) { return FlagMesh(owner); }

        /// <summary>
        /// A capture point: a ring of stones the size of its capture radius around a tall flagpole on a cairn.
        /// The flag (registered in ModelParts.Flags) starts unowned; swap its mesh with <see cref="FlagMeshFor"/>.
        /// </summary>
        public static GameObject CapturePoint(float radius)
        {
            var spec = SpecFor(CloseKey("cp:" + radius), () => CloseUp(() =>
            {
                body.Clear();
                glow.Clear();
                var s = new Spec();
                int stones = Mathf.Max(10, Mathf.RoundToInt(radius * 6f));
                for (int i = 0; i < stones; i++)
                {
                    float a = i * Mathf.PI * 2f / stones;
                    var at = new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius);
                    Rock(body, at, i * 47f, 0.55f + Noise.Hash(i, 1, 61) * 0.25f, i + 100);
                }
                body.Blob(new Vector3(0, -0.05f, 0), new Vector3(0.45f, 0.3f, 0.45f), 7, 3, Swatch.Stone, 0.15f, 5);
                body.Blob(new Vector3(0.05f, 0.18f, 0.02f), new Vector3(0.28f, 0.2f, 0.28f), 6, 3, Swatch.Rock, 0.15f, 6);
                body.Cylinder(new Vector3(0, 0.2f, 0), 0.04f, 0.03f, 2.4f, 6, Swatch.Timber, Swatch.Brass);
                body.Blob(new Vector3(0, 2.62f, 0), Vector3.one * 0.06f, 6, 3, Swatch.Brass);
                s.Flags.Add(new Vector3(0, 2.15f, 0));
                return Finish(s, "Capture point", new Vector2(radius * 2f, radius * 2f), 2.7f, false);
            }));
            return Assemble(spec, "Capture point", -1, false);
        }
    }
}
