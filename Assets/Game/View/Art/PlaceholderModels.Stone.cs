using UnityEngine;

namespace AgeOfVillages.View
{
    // The core game's fourth resource: the grey rock by every Town Hall, the Quarry on it, and the camps' helpers of one tile
    // (the Windmill's three cousins). Each helper has one big thing that turns or stands over it and names it from afar.
    public static partial class PlaceholderModels
    {
        /// <summary>One of the boulders round a rock; they stay when the Quarry is built.</summary>
        public static void StoneBoulder(MeshKit k, Vector3 at, float size, int seed)
        {
            k.Push(at, seed * 61 % 360);
            k.Blob(new Vector3(0f, -0.12f * size, 0f), new Vector3(0.62f, 0.7f, 0.54f) * size, 7, 4, seed % 3 == 0 ? Swatch.RockDark : Swatch.Stone, 0.2f, seed);
            k.Pop();
        }

        /// <summary>The big rock of a stone site, with a Quarry on it or not: pale grey, taller than a house, with squared blocks broken off it. Never gold.</summary>
        public static void StoneOutcrop(MeshKit k, Vector3 at, int seed)
        {
            k.Push(at, seed * 47 % 360, 1.6f);
            k.Blob(new Vector3(-0.1f, -0.1f, 0.2f), new Vector3(0.98f, 0.92f, 0.8f), 9, 5, Swatch.Stone, 0.16f, seed);
            k.Blob(new Vector3(0.72f, -0.08f, -0.14f), new Vector3(0.52f, 0.52f, 0.5f), 8, 4, Swatch.Stone, 0.18f, seed + 1);
            k.Blob(new Vector3(-0.86f, -0.08f, -0.3f), new Vector3(0.42f, 0.4f, 0.44f), 7, 4, Swatch.RockDark, 0.18f, seed + 2);
            CutBlock(k, new Vector3(0.1f, 0f, -0.92f), 0.42f, 14f);
            CutBlock(k, new Vector3(0.62f, 0f, -0.96f), 0.3f, -22f);
            CutBlock(k, new Vector3(-0.5f, 0f, -0.98f), 0.26f, 38f);
            k.Pop();
        }

        static void CutBlock(MeshKit k, Vector3 at, float size, float yaw)
        {
            k.Push(at, yaw);
            k.Block(Vector3.zero, new Vector3(size * 1.3f, size * 0.8f, size), Swatch.Stone, Swatch.Stone);
            k.Pop();
        }

        // The Quarry: a timber derrick standing on the rock, which itself stays as it was (LandView), taller than it: a deck with
        // a winch, the arm with a cut block on its rope, a ladder down the front, dressed blocks ready to go.
        static void QuarryCamp(Spec s, Swatch team)
        {
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -0.62f : 0.42f, z = i < 2 ? -0.5f : 0.54f;
                body.Beam(new Vector3(x, 0f, z), new Vector3(Mathf.Lerp(x, -0.1f, 0.2f), 1.62f, Mathf.Lerp(z, 0.02f, 0.2f)), 0.1f, Swatch.Timber);
            }
            body.Beam(new Vector3(-0.6f, 0.5f, -0.48f), new Vector3(0.34f, 1.5f, -0.42f), 0.05f, Swatch.TimberDark);
            body.Beam(new Vector3(0.4f, 0.5f, -0.48f), new Vector3(-0.54f, 1.5f, -0.42f), 0.05f, Swatch.TimberDark);
            body.Block(new Vector3(-0.1f, 1.6f, 0.02f), new Vector3(1.16f, 0.07f, 1.1f), Swatch.Plank, Swatch.TimberDark);
            Post(-0.1f, 0.1f, 1.66f, 2.9f, 0.11f, Swatch.Timber);
            body.Beam(new Vector3(-0.1f, 1.95f, 0.1f), new Vector3(0.62f, 2.72f, -0.72f), 0.08f, Swatch.Timber);
            body.Beam(new Vector3(-0.1f, 2.86f, 0.1f), new Vector3(0.62f, 2.72f, -0.72f), 0.03f, Swatch.Leather);
            body.Beam(new Vector3(0.62f, 2.7f, -0.72f), new Vector3(0.62f, 1.5f, -0.72f), 0.03f, Swatch.Leather);
            CutBlock(body, new Vector3(0.62f, 1.22f, -0.72f), 0.34f, 18f);
            body.Block(new Vector3(-0.38f, 1.67f, 0.12f), new Vector3(0.26f, 0.26f, 0.42f), Swatch.TimberDark, Swatch.Iron); // the winch
            Ladder(new Vector3(-0.42f, 0f, -0.98f), new Vector3(-0.42f, 1.68f, -0.56f), 0.2f, 7);
            for (int i = 0; i < 3; i++) CutBlock(body, new Vector3(0.3f + (i % 2) * 0.42f, i == 2 ? 0.24f : 0f, -0.86f), 0.3f, i * 7f);
            Tools(-0.8f, -0.9f, 0f, 2);
            CrestBoard(new Vector3(-0.1f, 1.7f, -0.54f), 0.4f, 0.26f, team);
            FlagPole(s, new Vector3(-0.56f, 1.66f, 0.46f), 1.2f);
            doorX = float.NaN;
        }

        // The Sawmill: a lean shed over a log on its bench, and a round saw as tall as a man turning in it.
        static void HelperSaw(Spec s, Swatch team)
        {
            HelperShed(team, Swatch.Cedar);
            body.Block(new Vector3(0f, 0.06f, -0.12f), new Vector3(0.8f, 0.34f, 0.2f), Swatch.TimberDark, Swatch.Plank);
            body.Push(Matrix4x4.TRS(new Vector3(-0.44f, 0.5f, -0.12f), Quaternion.Euler(0f, 0f, -90f), Vector3.one));
            body.Cylinder(Vector3.zero, 0.1f, 0.09f, 0.42f, 8, Swatch.Bark, Swatch.Plank);
            body.Pop();
            for (int i = 0; i < 3; i++) body.Block(new Vector3(0.02f, 0.06f + i * 0.05f, -0.36f), new Vector3(0.7f - i * 0.08f, 0.04f, 0.14f), Swatch.Plank);
            var k = part.Clear();
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI / 5f, b = a + Mathf.PI / 5f;
                Vector3 p = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.34f, q = new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0f) * 0.34f;
                k.Tri(Vector3.zero, q, p, Swatch.Tin); k.Tri(Vector3.zero, p, q, Swatch.Tin);
                k.Tri(p, q, q * 1.2f, Swatch.Iron); k.Tri(q, p, q * 1.2f, Swatch.Iron);
            }
            AddSpinner(s, new Vector3(0.12f, 0.52f, -0.24f), Vector3.zero, Vector3.forward, 300f, "Helper saw");
            doorX = float.NaN;
        }

        // The Stamp Mill: three iron stamps in a frame over a box of ore, and the belt wheel that lifts them.
        static void HelperStamps(Spec s, Swatch team)
        {
            HelperShed(team, Swatch.Tin);
            body.Block(new Vector3(-0.06f, 0.06f, -0.2f), new Vector3(0.66f, 0.2f, 0.28f), Swatch.TimberDark, Swatch.RockDark);
            for (int i = 0; i < 3; i++)
            {
                float x = -0.26f + i * 0.2f, lift = i * 2 % 3 * 0.07f;
                body.Block(new Vector3(x, 0.28f + lift, -0.22f), new Vector3(0.14f, 0.2f, 0.14f), Swatch.Iron);
                body.Block(new Vector3(x, 0.48f + lift, -0.22f), new Vector3(0.05f, 0.8f, 0.05f), Swatch.Tin);
            }
            for (int i = 0; i < 3; i++) body.Blob(new Vector3(-0.2f + i * 0.16f, 0.1f, -0.42f), Vector3.one * 0.07f, 5, 3, i == 1 ? Swatch.GoldFleck : Swatch.Rock, 0.2f, i);
            HelperWheel(s, new Vector3(0.44f, 0.6f, -0.1f), Vector3.right, "Helper belt wheel");
            doorX = float.NaN;
        }

        // The Stonecutter: a great round grindstone turning before a rack of squared blocks.
        static void HelperStone(Spec s, Swatch team)
        {
            HelperShed(team, Swatch.Shingle);
            for (int i = 0; i < 3; i++) CutBlock(body, new Vector3(-0.24f + (i % 2) * 0.32f, i == 2 ? 0.24f : 0.06f, 0.02f), 0.22f, 0f);
            for (int e = -1; e <= 1; e += 2) body.Beam(new Vector3(0.1f + e * 0.12f, 0.06f, -0.34f), new Vector3(0.1f + e * 0.12f, 0.42f, -0.34f), 0.05f, Swatch.TimberDark);
            CutBlock(body, new Vector3(-0.3f, 0.06f, -0.34f), 0.22f, 20f);
            var k = part.Clear();
            k.Push(Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, 90f)));
            k.Cylinder(new Vector3(0f, -0.07f, 0f), 0.3f, 0.3f, 0.14f, 14, Swatch.Stone, Swatch.Stone);
            k.Cylinder(new Vector3(0f, -0.12f, 0f), 0.05f, 0.05f, 0.24f, 6, Swatch.Iron, Swatch.Iron);
            k.Pop();
            AddSpinner(s, new Vector3(0.1f, 0.42f, -0.34f), Vector3.zero, Vector3.right, 120f, "Helper grindstone");
            doorX = float.NaN;
        }

        // What the three share: four posts, a roof leaning back, the side's cloth over the front.
        static void HelperShed(Swatch team, Swatch roof)
        {
            body.Block(Vector3.zero, new Vector3(0.94f, 0.06f, 0.94f), Swatch.Stone);
            for (int e = -1; e <= 1; e += 2) { Post(e * 0.4f, -0.06f, 0.06f, 1.42f, 0.08f, Swatch.TimberDark); Post(e * 0.4f, 0.4f, 0.06f, 1.12f, 0.08f, Swatch.TimberDark); }
            body.Block(new Vector3(0f, 0.06f, 0.42f), new Vector3(0.8f, 1.02f, 0.06f), Swatch.Weathered);
            Lean(-0.48f, 0.48f, -0.18f, 1.46f, 0.48f, 1.14f, roof);
            Banner(new Vector3(0f, 1.42f, -0.2f), 0.34f, 0.3f, team);
        }

        static void HelperWheel(Spec s, Vector3 at, Vector3 axis, string name)
        {
            var k = part.Clear();
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI / 5f, b = a + Mathf.PI / 5f;
                Vector3 p = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a)) * 0.32f, q = new Vector3(0f, Mathf.Cos(b), Mathf.Sin(b)) * 0.32f;
                k.Beam(p, q, 0.06f, Swatch.Timber);
                if (i < 3) k.Beam(Quaternion.Euler(i * 60f, 0f, 0f) * Vector3.up * -0.32f, Quaternion.Euler(i * 60f, 0f, 0f) * Vector3.up * 0.32f, 0.04f, Swatch.TimberDark);
            }
            AddSpinner(s, at, Vector3.zero, axis, 70f, name);
        }
    }
}
