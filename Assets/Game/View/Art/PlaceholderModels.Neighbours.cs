using System.Collections.Generic;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// What stands between two buildings that help each other: a plank path across their shared wall and one thing that
    /// says which pair it is. While placing it is held up between two posts, over the roofs; in the town it is small, on
    /// a short post by the doors, so a packed block of houses stays a block of houses.
    /// </summary>
    public static partial class PlaceholderModels
    {
        static readonly Dictionary<string, Mesh> paths = new Dictionary<string, Mesh>();

        /// <summary>The pair's small sign in the town: the same thing at half its size, on a post as high as a door.</summary>
        public static Mesh NeighbourSign(string prop)
        {
            string key = "sign " + prop;
            if (paths.TryGetValue(key, out var made) && made != null) return made;
            var k = new MeshKit();
            if (prop == "lanterns")
            {
                k.Block(Vector3.zero, new Vector3(0.06f, 0.95f, 0.06f), Swatch.TimberDark);
                k.Beam(new Vector3(0f, 0.92f, 0f), new Vector3(0f, 0.92f, -0.22f), 0.05f, Swatch.TimberDark);
                k.Push(Matrix4x4.TRS(new Vector3(0f, 0.86f, -0.2f), Quaternion.identity, Vector3.one * 0.55f));
                Lamp(k, Vector3.zero);
                k.Pop();
            }
            else
            {
                float lift = prop == "bell" ? 0.3f : 0f; // it hangs
                k.Block(Vector3.zero, new Vector3(0.08f, prop == "ladder" ? 0.3f : 0.6f, 0.08f), Swatch.TimberDark);
                k.Push(Matrix4x4.TRS(new Vector3(0f, (prop == "ladder" ? 0.95f : 0.6f) + lift, 0f), Quaternion.identity, Vector3.one * 0.5f));
                NeighbourProp(k, prop);
                k.Pop();
            }
            return paths[key] = k.ToMesh("Neighbours " + key);
        }

        /// <summary>The path for this prop, along x from one building to the other; not whole: every other board, and no prop.</summary>
        public static Mesh NeighbourPath(string prop, bool whole)
        {
            string key = whole ? prop : "";
            if (paths.TryGetValue(key, out var made) && made != null) return made;
            var k = new MeshKit();
            for (int i = -4; i <= 4; i += whole ? 1 : 2)
                k.Block(new Vector3(i * 0.2f, 0.02f, 0f), new Vector3(0.17f, 0.07f, 0.78f), Swatch.Plank, Swatch.Plank);
            if (whole)
            {
                for (int i = -1; i <= 1; i += 2) k.Block(new Vector3(0f, 0f, i * 0.46f), new Vector3(0.07f, 2f, 0.07f), Swatch.TimberDark);
                k.Beam(new Vector3(0f, 2f, -0.62f), new Vector3(0f, 2f, 0.62f), 0.1f, Swatch.TimberDark);
                k.Push(new Vector3(0f, 2.05f, 0f));
                NeighbourProp(k, prop);
                k.Pop();
            }
            return paths[key] = k.ToMesh("Neighbours " + key);
        }

        // Each stands on the beam, about half a tile across.
        static void NeighbourProp(MeshKit k, string prop)
        {
            switch (prop)
            {
                case "lanterns":
                    for (int i = -1; i <= 1; i++) { k.Beam(new Vector3(i * 0.55f, 0.02f, 0f), new Vector3((i + 0.5f) * 0.55f, -0.16f, 0f), 0.03f, Swatch.Leather); Lamp(k, new Vector3(i * 0.55f, -0.2f, 0f)); }
                    break;
                case "anvil":
                    k.Block(Vector3.zero, new Vector3(0.6f, 0.16f, 0.4f), Swatch.Stone);
                    k.Block(new Vector3(0f, 0.16f, 0f), new Vector3(0.26f, 0.3f, 0.24f), Swatch.Stone);
                    k.Block(new Vector3(-0.1f, 0.46f, 0f), new Vector3(0.78f, 0.24f, 0.36f), Swatch.Stone);
                    k.Cylinder(new Vector3(0.42f, 0.48f, 0f), 0.17f, 0.03f, 0.22f, 8, Swatch.Stone, Swatch.Stone); // its horn
                    k.Block(new Vector3(-0.1f, 0.7f, 0f), new Vector3(0.62f, 0.09f, 0.15f), Swatch.GoldFleck); // the bar on it, hot
                    break;
                case "sacks":
                    for (int i = -1; i <= 1; i++) k.Blob(new Vector3(0f, 0.17f, i * 0.3f), new Vector3(0.2f, 0.19f, 0.16f), 8, 5, Swatch.Canvas);
                    k.Blob(new Vector3(0f, 0.42f, 0f), new Vector3(0.19f, 0.16f, 0.17f), 8, 5, Swatch.Whitewash);
                    break;
                case "planks":
                    for (int i = 0; i < 4; i++) k.Block(new Vector3(0f, i * 0.12f, 0f), new Vector3(0.34f, 0.09f, 0.9f - i * 0.1f), Swatch.Plank, Swatch.Plank);
                    break;
                case "ore":
                    for (int i = 0; i < 4; i++) k.Blob(new Vector3(0f, i == 3 ? 0.38f : 0.15f, i == 3 ? 0f : (i - 1) * 0.3f), Vector3.one * 0.18f, 6, 4, i % 2 == 0 ? Swatch.Rock : Swatch.GoldFleck, 0.2f, i);
                    break;
                case "blocks":
                    for (int i = 0; i < 3; i++) k.Block(new Vector3(0f, i == 2 ? 0.27f : 0f, i == 2 ? 0f : (i * 2 - 1) * 0.22f), new Vector3(0.36f, 0.25f, 0.4f), Swatch.Stone, Swatch.Stone);
                    break;
                case "coil":
                    for (int i = 0; i < 4; i++) k.Cylinder(new Vector3(0f, i * 0.13f, 0f), 0.15f - i * 0.02f, 0.15f - i * 0.02f, 0.07f, 10, Swatch.Copper, Swatch.Copper);
                    k.Blob(new Vector3(0f, 0.62f, 0f), Vector3.one * 0.15f, 8, 6, Swatch.Electric);
                    break;
                case "ladder":
                    for (int i = -1; i <= 1; i += 2) k.Beam(new Vector3(-0.75f, -1.9f, i * 0.16f), new Vector3(0.45f, 0.5f, i * 0.16f), 0.06f, Swatch.Timber);
                    for (int i = 0; i < 8; i++) { var at = Vector3.Lerp(new Vector3(-0.75f, -1.9f, 0f), new Vector3(0.45f, 0.5f, 0f), (i + 0.5f) / 8f); k.Beam(at - Vector3.forward * 0.16f, at + Vector3.forward * 0.16f, 0.045f, Swatch.Timber); }
                    break;
                case "barrels":
                case "kegs":
                    var hoop = prop == "kegs" ? Swatch.BlackIron : Swatch.Brass; var side = prop == "kegs" ? Swatch.BarnRed : Swatch.Timber;
                    for (int i = 0; i < 3; i++)
                    {
                        var at = i < 2 ? new Vector3(0f, 0f, (i * 2 - 1) * 0.18f) : new Vector3(0f, 0.36f, 0f);
                        k.Cylinder(at, 0.14f, 0.17f, 0.17f, 9, side, side); k.Cylinder(at + Vector3.up * 0.17f, 0.17f, 0.14f, 0.17f, 9, side, Swatch.Plank);
                        k.Cylinder(at + Vector3.up * 0.15f, 0.18f, 0.18f, 0.04f, 9, hoop, hoop);
                    }
                    break;
                case "hay":
                    k.Block(new Vector3(0f, 0f, -0.24f), new Vector3(0.36f, 0.28f, 0.44f), Swatch.Hay); k.Block(new Vector3(0f, 0f, 0.24f), new Vector3(0.36f, 0.28f, 0.44f), Swatch.Hay);
                    k.Block(new Vector3(0f, 0.28f, 0f), new Vector3(0.36f, 0.28f, 0.44f), Swatch.Hay);
                    break;
                case "platform":
                    k.Cylinder(Vector3.zero, 0.05f, 0.05f, 0.25f, 6, Swatch.Iron, Swatch.Iron); k.Blob(new Vector3(0f, 0.42f, 0f), new Vector3(0.09f, 0.22f, 0.22f), 12, 6, Swatch.Whitewash);
                    k.Beam(new Vector3(0.1f, 0.42f, 0f), new Vector3(0.1f, 0.57f, 0f), 0.035f, Swatch.FeltBlack); k.Beam(new Vector3(0.1f, 0.42f, 0f), new Vector3(0.1f, 0.42f, 0.11f), 0.035f, Swatch.FeltBlack);
                    break;
                case "stall":
                    k.Block(Vector3.zero, new Vector3(0.44f, 0.3f, 0.62f), Swatch.BarnRed); // the peddler's chest, full
                    for (int i = -1; i <= 1; i += 2) k.Block(new Vector3(0f, 0f, i * 0.2f), new Vector3(0.48f, 0.32f, 0.07f), Swatch.BlackIron);
                    k.Blob(new Vector3(0f, 0.32f, 0f), new Vector3(0.2f, 0.17f, 0.29f), 9, 5, Swatch.GoldFleck);
                    break;
                case "bell":
                    k.Cylinder(new Vector3(0f, -0.42f, 0f), 0.22f, 0.12f, 0.3f, 10, Swatch.Brass, Swatch.Brass); k.Blob(new Vector3(0f, -0.44f, 0f), Vector3.one * 0.06f, 6, 4, Swatch.Iron);
                    break;
                case "drum":
                    k.Cylinder(Vector3.zero, 0.26f, 0.3f, 0.36f, 12, Swatch.BarnRed, Swatch.Canvas); k.Cylinder(new Vector3(0f, 0.3f, 0f), 0.32f, 0.32f, 0.05f, 12, Swatch.BlackIron, Swatch.Canvas);
                    break;
                case "candle":
                    k.Cylinder(Vector3.zero, 0.24f, 0.24f, 0.06f, 10, Swatch.Brass, Swatch.Brass); k.Cylinder(new Vector3(0f, 0.06f, 0f), 0.13f, 0.11f, 0.75f, 9, Swatch.HagGlow, Swatch.HagGlow);
                    k.Blob(new Vector3(0f, 0.95f, 0f), new Vector3(0.09f, 0.17f, 0.09f), 7, 5, Swatch.GoldFleck);
                    break;
                case "steam":
                    k.Cylinder(new Vector3(0f, -0.05f, 0f), 0.3f, 0.34f, 0.26f, 10, Swatch.Timber, Swatch.Electric);
                    for (int i = 0; i < 3; i++) k.Blob(new Vector3((i % 2 - 0.5f) * 0.2f, 0.4f + i * 0.24f, 0f), Vector3.one * (0.14f + i * 0.04f), 8, 5, Swatch.Snow);
                    break;
                default: // vines, and any prop without a figure: leaves over the beam
                    for (int i = 0; i < 6; i++) k.Blob(new Vector3((i % 2 - 0.5f) * 0.2f, 0.05f - i % 3 * 0.12f, -0.5f + i * 0.2f), new Vector3(0.17f, 0.14f, 0.17f), 6, 4, i % 2 == 0 ? Swatch.Leaf : Swatch.Cactus);
                    break;
            }
        }

        static void Lamp(MeshKit k, Vector3 at)
        {
            k.Blob(at + Vector3.down * 0.1f, new Vector3(0.17f, 0.2f, 0.17f), 9, 6, Swatch.GoldFleck); // round and bright: seen from above
            k.Cylinder(at + Vector3.up * 0.08f, 0.06f, 0.04f, 0.06f, 6, Swatch.BlackIron, Swatch.BlackIron);
        }
    }
}
