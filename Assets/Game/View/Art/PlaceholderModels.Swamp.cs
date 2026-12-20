using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Hazards round: the three creatures of Hangmoss Bayou's camps, in the same low-poly parts as the desert's
    /// (four rigged legs, a neck part, glow parts for the eyes). All three are this game's own inventions.
    /// </summary>
    public static partial class PlaceholderModels
    {
        /// <summary>True for the swamp camp creatures (drawn as animals: no race, no team colours).</summary>
        static bool SwampCreature(string id) { return id == "lanterneye" || id == "mudjaw" || id == "hollowback"; }

        /// <summary>Builds a swamp creature's figure; false when the id is not one.</summary>
        static bool Swamp(string id, out float height)
        {
            switch (id)
            {
                case "lanterneye": LanternEye(); height = 0.5f; return true;
                case "mudjaw": Mudjaw(); height = 0.46f; return true;
                case "hollowback": Hollowback(); height = 0.95f; return true;
                default: height = 0f; return false;
            }
        }

        static void LanternEye()
        {
            // A night stalker: a gaunt black body on long thin legs, a whip tail, and a small head that is mostly two
            // round yellow eyes, bright enough to see across the swamp.
            Quadruped(0.3f, 0.15f, -0.15f, 0.055f, 0.028f, Swatch.FeltBlack, Swatch.FeltBlack);
            f.Blob(new Vector3(0, 0.33f, 0), new Vector3(0.065f, 0.075f, 0.21f), 7, 4, Swatch.FeltBlack);
            f.Blob(new Vector3(0, 0.38f, 0.1f), new Vector3(0.06f, 0.06f, 0.09f), 6, 3, Swatch.Felt);
            f.Beam(new Vector3(0, 0.34f, -0.19f), new Vector3(0, 0.46f, -0.36f), 0.026f, Swatch.FeltBlack);
            f.Beam(new Vector3(0, 0.46f, -0.36f), new Vector3(0, 0.4f, -0.48f), 0.02f, Swatch.FeltBlack);
            f.To(Limb.Neck, new Vector3(0f, 0.37f, 0.18f));
            f.Beam(new Vector3(0, 0.36f, 0.17f), new Vector3(0, 0.44f, 0.25f), 0.05f, Swatch.FeltBlack);
            f.Blob(new Vector3(0, 0.46f, 0.27f), new Vector3(0.07f, 0.06f, 0.07f), 6, 3, Swatch.FeltBlack);
            f.Tri(new Vector3(-0.06f, 0.5f, 0.25f), new Vector3(-0.035f, 0.59f, 0.23f), new Vector3(-0.015f, 0.5f, 0.26f), Swatch.Felt);
            f.Tri(new Vector3(0.06f, 0.5f, 0.25f), new Vector3(0.015f, 0.5f, 0.26f), new Vector3(0.035f, 0.59f, 0.23f), Swatch.Felt);
            f.GlowBlob(new Vector3(-0.036f, 0.47f, 0.325f), Vector3.one * 0.03f, Swatch.Hay);
            f.GlowBlob(new Vector3(0.036f, 0.47f, 0.325f), Vector3.one * 0.03f, Swatch.Hay);
            f.To(Limb.Base);
        }

        static void Mudjaw()
        {
            // A bog lurker: low and very wide, a mossy plated back, stub legs, and a flat jaw as long as the rest of
            // it with a row of pale teeth.
            Quadruped(0.15f, 0.17f, -0.2f, 0.17f, 0.085f, Swatch.RockDark, Swatch.Canvas);
            f.Blob(new Vector3(0, 0.2f, -0.03f), new Vector3(0.23f, 0.13f, 0.33f), 8, 4, Swatch.Juniper);
            for (int i = 0; i < 4; i++)
                f.Block(new Vector3(0, 0.3f - i * 0.012f, 0.12f - i * 0.12f), new Vector3(0.2f - i * 0.025f, 0.05f, 0.08f), Swatch.Pine);
            f.Taper(new Vector3(0, 0.12f, -0.52f), new Vector2(0.05f, 0.05f), new Vector2(0.18f, 0.14f), 0.22f, Swatch.Juniper, Swatch.Juniper);
            f.To(Limb.Neck, new Vector3(0f, 0.2f, 0.26f));
            f.Block(new Vector3(0, 0.2f, 0.42f), new Vector3(0.3f, 0.09f, 0.36f), Swatch.Juniper, Swatch.Pine);
            f.Block(new Vector3(0, 0.1f, 0.42f), new Vector3(0.27f, 0.05f, 0.34f), Swatch.RockDark);
            for (int i = -2; i <= 2; i++)
                f.Block(new Vector3(i * 0.055f, 0.15f, 0.59f), new Vector3(0.026f, 0.05f, 0.02f), Swatch.Canvas);
            f.Blob(new Vector3(-0.11f, 0.3f, 0.3f), Vector3.one * 0.045f, 5, 2, Swatch.Pine);
            f.Blob(new Vector3(0.11f, 0.3f, 0.3f), Vector3.one * 0.045f, 5, 2, Swatch.Pine);
            f.GlowBlob(new Vector3(-0.115f, 0.315f, 0.325f), Vector3.one * 0.022f, Swatch.Crop);
            f.GlowBlob(new Vector3(0.115f, 0.315f, 0.325f), Vector3.one * 0.022f, Swatch.Crop);
            f.To(Limb.Base);
        }

        static void Hollowback()
        {
            // Old Hollowback, the bayou's guard: a hulking beast grown over like a rotten cypress stump. Bark hide,
            // hanging moss, a back split open and hollow with a sick glow down inside, and a low heavy head.
            Quadruped(0.36f, 0.26f, -0.24f, 0.19f, 0.13f, Swatch.Bark, Swatch.TimberDark);
            f.Blob(new Vector3(0, 0.5f, 0), new Vector3(0.32f, 0.27f, 0.43f), 9, 5, Swatch.Bark);
            // The hollow: a ring of broken trunk on the back, dark inside, glowing at the bottom.
            for (int i = 0; i < 7; i++)
            {
                float a = i * Mathf.PI * 2f / 7f;
                var at = new Vector3(Mathf.Cos(a) * 0.17f, 0.7f, -0.04f + Mathf.Sin(a) * 0.19f);
                f.Beam(at, at + new Vector3(Mathf.Cos(a) * 0.05f, 0.14f + (i % 3) * 0.06f, Mathf.Sin(a) * 0.05f), 0.1f, i % 2 == 0 ? Swatch.TimberDark : Swatch.Bark);
            }
            f.Block(new Vector3(0, 0.72f, -0.04f), new Vector3(0.24f, 0.02f, 0.28f), Swatch.FeltBlack);
            f.GlowBlob(new Vector3(0, 0.76f, -0.04f), new Vector3(0.09f, 0.03f, 0.11f), Swatch.Crop);
            // Moss hanging off the flanks.
            for (int i = -2; i <= 2; i++)
            {
                f.Block(new Vector3(-0.315f, 0.3f, i * 0.14f), new Vector3(0.025f, 0.26f, 0.12f), Swatch.Juniper);
                f.Block(new Vector3(0.315f, 0.32f, i * 0.14f + 0.05f), new Vector3(0.025f, 0.24f, 0.12f), Swatch.Pine);
            }
            f.To(Limb.Neck, new Vector3(0f, 0.5f, 0.36f));
            f.Blob(new Vector3(0, 0.44f, 0.5f), new Vector3(0.17f, 0.15f, 0.19f), 8, 4, Swatch.Bark);
            f.Block(new Vector3(0, 0.3f, 0.6f), new Vector3(0.2f, 0.09f, 0.16f), Swatch.TimberDark);
            // Two stub horns like snapped branches, and small deep-set eyes.
            f.Beam(new Vector3(-0.12f, 0.54f, 0.48f), new Vector3(-0.26f, 0.68f, 0.42f), 0.06f, Swatch.TimberDark);
            f.Beam(new Vector3(0.12f, 0.54f, 0.48f), new Vector3(0.24f, 0.64f, 0.5f), 0.06f, Swatch.TimberDark);
            f.GlowBlob(new Vector3(-0.075f, 0.47f, 0.675f), Vector3.one * 0.026f, Swatch.Crop);
            f.GlowBlob(new Vector3(0.075f, 0.47f, 0.675f), Vector3.one * 0.026f, Swatch.Crop);
            f.To(Limb.Base);
        }
    }
}
