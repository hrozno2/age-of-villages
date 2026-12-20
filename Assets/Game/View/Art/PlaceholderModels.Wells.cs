using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The wells: main street's five buildings (Bathhouse, Apothecary, Clock Tower, Livery, Powder House) and the three
    /// posts by a lane tower. Each has one big sign of what it gives, readable from the play camera, a boardwalk in
    /// front and muted timber or stone, with the side's colour on cloth and trim only.
    /// </summary>
    public static partial class PlaceholderModels
    {
        // A plank walk along the front, on short posts, with a lantern.
        static void Boardwalk(float width, float z, float depth, float lampX)
        {
            int n = Mathf.Max(3, Mathf.RoundToInt(width / 0.22f));
            for (int i = 0; i < n; i++)
            {
                float x = -width * 0.5f + (i + 0.5f) * width / n;
                body.Block(new Vector3(x, 0.02f, z + (i % 2) * 0.02f), new Vector3(width / n - 0.015f, 0.09f, depth), i % 3 == 0 ? Swatch.Plank : Swatch.Weathered);
            }
            body.Beam(new Vector3(lampX, 0f, z - depth * 0.35f), new Vector3(lampX, 0.82f, z - depth * 0.35f), 0.045f, Swatch.TimberDark);
            lit.Block(new Vector3(lampX, 0.82f, z - depth * 0.35f), new Vector3(0.09f, 0.12f, 0.09f), Swatch.Hay);
            body.Block(new Vector3(lampX, 0.94f, z - depth * 0.35f), new Vector3(0.13f, 0.03f, 0.13f), Swatch.Iron);
        }

        // Corner posts and a sill, so a plain box reads as a timber frame.
        static void Frame(Vector3 at, float w, float h, float d, Swatch s)
        {
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    body.Block(at + new Vector3(sx * w * 0.5f, 0f, sz * d * 0.5f), new Vector3(0.08f, h, 0.08f), s);
            body.Block(at + new Vector3(0f, h - 0.08f, -d * 0.5f), new Vector3(w, 0.08f, 0.07f), s);
        }

        // A long low house with a round copper boiler, a tall flue, and a steaming tub on the walk.
        static void Bathhouse(Swatch team)
        {
            Foundation(1.85f, 1.8f);
            const float b = 0.1f;
            body.Block(new Vector3(-0.12f, b, 0.28f), new Vector3(1.42f, 0.82f, 1.05f), Swatch.Adobe);
            Frame(new Vector3(-0.12f, b, 0.28f), 1.42f, 0.82f, 1.05f, Swatch.TimberDark);
            Roof(new Vector3(-0.12f, b + 0.82f, 0.28f), 1.42f, 1.05f, 0.5f, 0.12f, Swatch.Cedar, Swatch.Plank, true, Swatch.TimberDark, 23);
            // A vent along the ridge, where the steam goes out.
            body.Block(new Vector3(-0.3f, b + 1.2f, 0.28f), new Vector3(0.5f, 0.2f, 0.24f), Swatch.TimberDark);
            body.Gable(new Vector3(-0.3f, b + 1.4f, 0.28f), 0.5f, 0.24f, 0.12f, 0.06f, Swatch.Shingle, Swatch.TimberDark, true);
            Opening(-0.5f, b, -0.25f, 0.32f, 0.58f, Swatch.TimberDark, Swatch.Timber);
            Opening(0.12f, b + 0.32f, -0.25f, 0.3f, 0.26f);
            body.Cylinder(new Vector3(0.74f, b, 0.42f), 0.2f, 0.2f, 0.62f, 10, Swatch.Copper, Swatch.Copper);
            body.Blob(new Vector3(0.74f, b + 0.62f, 0.42f), new Vector3(0.2f, 0.1f, 0.2f), 10, 3, Swatch.Copper);
            body.Beam(new Vector3(0.74f, b + 0.66f, 0.42f), new Vector3(0.74f, b + 1.62f, 0.42f), 0.09f, Swatch.Iron);
            body.Cylinder(new Vector3(0.74f, b + 1.6f, 0.42f), 0.1f, 0.06f, 0.08f, 8, Swatch.Iron, Swatch.FeltBlack);
            Boardwalk(1.7f, -0.58f, 0.5f, -0.78f);
            CrestBoard(new Vector3(-0.12f, b + 0.86f, -0.38f), 0.6f, 0.26f, team);
            Valance(new Vector3(-0.12f, b + 0.76f, -0.385f), 1.6f, 0.14f, 9, team);
            // The tub: staves, two hoops, blue water.
            body.Cylinder(new Vector3(0.42f, 0.11f, -0.6f), 0.26f, 0.3f, 0.26f, 12, Swatch.Plank, Swatch.Denim);
            body.Ring(new Vector3(0.42f, 0.2f, -0.6f), 0.27f, 0.31f, 12, Swatch.Iron);
            body.Blob(new Vector3(0.36f, 0.38f, -0.62f), new Vector3(0.12f, 0.05f, 0.1f), 7, 3, Swatch.Canvas, 0.05f, 3);
            body.Blob(new Vector3(0.5f, 0.38f, -0.56f), new Vector3(0.08f, 0.04f, 0.08f), 6, 3, Swatch.Canvas, 0.05f, 5);
            // Towels on a line in the side's colour.
            body.Beam(new Vector3(-0.45f, 0.72f, -0.72f), new Vector3(0.1f, 0.72f, -0.72f), 0.02f, Swatch.Timber);
            for (int i = 0; i < 3; i++) body.Block(new Vector3(-0.36f + i * 0.19f, 0.44f + (i % 2) * 0.05f, -0.72f), new Vector3(0.14f, 0.28f - (i % 2) * 0.05f, 0.02f), i == 1 ? Swatch.Canvas : team);
        }

        // A narrow two-storey shop with a bay window of coloured bottles and a giant bottle on its sign.
        static void Apothecary(Swatch team)
        {
            Foundation(1.7f, 1.7f);
            const float b = 0.1f;
            body.Block(new Vector3(0f, b, 0.22f), new Vector3(1.3f, 1.42f, 1.1f), Swatch.Paint);
            Frame(new Vector3(0f, b, 0.22f), 1.3f, 1.42f, 1.1f, Swatch.Timber);
            // A square false front with a cornice hides the low roof.
            body.Block(new Vector3(0f, b + 1.42f, -0.31f), new Vector3(1.42f, 0.42f, 0.08f), Swatch.Paint, Swatch.Timber);
            body.Block(new Vector3(0f, b + 1.5f, -0.36f), new Vector3(0.9f, 0.24f, 0.03f), Swatch.Juniper, Swatch.Juniper);
            body.Block(new Vector3(0f, b + 1.84f, -0.33f), new Vector3(1.54f, 0.07f, 0.16f), Swatch.TimberDark);
            Slab(new Vector3(-0.7f, b + 1.66f, -0.27f), new Vector3(0.7f, b + 1.66f, -0.27f), new Vector3(0.7f, b + 1.4f, 0.84f), new Vector3(-0.7f, b + 1.4f, 0.84f), 0.06f, Swatch.Shingle);
            for (int e = -1; e <= 1; e += 2)
            {
                var q0 = new Vector3(e * 0.65f, b + 1.42f, -0.3f); var q1 = new Vector3(q0.x, b + 1.67f, -0.3f); var q2 = new Vector3(q0.x, b + 1.42f, 0.77f);
                if (e < 0) body.Tri(q2, q1, q0, Swatch.Paint); else body.Tri(q0, q1, q2, Swatch.Paint);
            }
            Opening(-0.36f, b, -0.33f, 0.32f, 0.62f, Swatch.TimberDark, Swatch.Paint);
            Opening(-0.34f, b + 0.92f, -0.33f, 0.24f, 0.3f);
            Opening(0.34f, b + 0.92f, -0.33f, 0.24f, 0.3f);
            body.Block(new Vector3(0.28f, b + 0.18f, -0.42f), new Vector3(0.56f, 0.06f, 0.2f), Swatch.Paint);
            Opening(0.28f, b + 0.26f, -0.33f, 0.5f, 0.36f);
            Swatch[] jars = { Swatch.Brick, Swatch.Electric, Swatch.GoldFleck, Swatch.Cactus };
            for (int i = 0; i < 4; i++)
            {
                body.Cylinder(new Vector3(0.08f + i * 0.135f, b + 0.24f, -0.46f), 0.045f, 0.045f, 0.12f, 6, jars[i], jars[i]);
                body.Cylinder(new Vector3(0.08f + i * 0.135f, b + 0.36f, -0.46f), 0.018f, 0.018f, 0.04f, 5, Swatch.Canvas, Swatch.Plank);
            }
            Awning(new Vector3(0.28f, b + 0.78f, -0.34f), 0.66f, 0.3f, 0.1f, team, 4);
            Boardwalk(1.6f, -0.62f, 0.44f, 0.74f);
            // The sign: a bottle as tall as a man, standing on the cornice.
            body.Cylinder(new Vector3(0f, b + 1.9f, -0.28f), 0.2f, 0.2f, 0.36f, 10, Swatch.Brick, Swatch.Brick);
            body.Cylinder(new Vector3(0f, b + 2.26f, -0.28f), 0.2f, 0.07f, 0.12f, 10, Swatch.Brick, Swatch.Brick);
            body.Cylinder(new Vector3(0f, b + 2.38f, -0.28f), 0.07f, 0.07f, 0.1f, 8, Swatch.Canvas, Swatch.Plank);
            body.Cylinder(new Vector3(0f, b + 1.98f, -0.28f), 0.21f, 0.21f, 0.16f, 10, Swatch.Canvas, Swatch.Canvas, false);
        }

        // A slim brick tower with a clock on each side, a louvred belfry and a steep cap.
        static void ClockTowerModel(Swatch team)
        {
            Foundation(1.5f, 1.5f, 0.14f);
            const float b = 0.14f;
            body.Taper(new Vector3(0f, b, 0.08f), new Vector2(1.0f, 1.0f), new Vector2(0.8f, 0.8f), 1.5f, Swatch.Brick, Swatch.Stone);
            body.Block(new Vector3(0f, b + 1.5f, 0.08f), new Vector3(0.94f, 0.07f, 0.94f), Swatch.Stone);
            body.Block(new Vector3(0f, b + 1.57f, 0.08f), new Vector3(0.82f, 0.66f, 0.82f), Swatch.Plank);
            for (int i = 0; i < 4; i++)
            {
                body.Push(new Vector3(0f, b + 1.9f, 0.08f), i * 90f);
                body.Block(new Vector3(0f, -0.27f, -0.42f), new Vector3(0.54f, 0.54f, 0.03f), Swatch.TimberDark);
                body.Block(new Vector3(0f, -0.22f, -0.44f), new Vector3(0.44f, 0.44f, 0.02f), Swatch.Canvas);
                body.Beam(new Vector3(0f, 0f, -0.46f), new Vector3(0f, 0.17f, -0.46f), 0.03f, Swatch.FeltBlack);
                body.Beam(new Vector3(0f, 0f, -0.46f), new Vector3(0.11f, -0.05f, -0.46f), 0.035f, Swatch.FeltBlack);
                body.Pop();
            }
            body.Block(new Vector3(0f, b + 2.23f, 0.08f), new Vector3(0.96f, 0.07f, 0.96f), Swatch.Weathered);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    body.Block(new Vector3(sx * 0.3f, b + 2.3f, 0.08f + sz * 0.3f), new Vector3(0.07f, 0.34f, 0.07f), Swatch.Weathered);
            body.Cylinder(new Vector3(0f, b + 2.36f, 0.08f), 0.17f, 0.08f, 0.2f, 8, Swatch.Brass, Swatch.Brass);
            body.Taper(new Vector3(0f, b + 2.64f, 0.08f), new Vector2(0.9f, 0.9f), new Vector2(0.06f, 0.06f), 0.62f, Swatch.Shingle, Swatch.Brass);
            body.Beam(new Vector3(0f, b + 3.2f, 0.08f), new Vector3(0f, b + 3.5f, 0.08f), 0.03f, Swatch.Brass);
            Opening(0f, b, -0.44f, 0.3f, 0.58f, Swatch.TimberDark, Swatch.Stone);
            Banner(new Vector3(0f, b + 1.38f, -0.455f), 0.34f, 0.62f, team);
            Valance(new Vector3(0f, b + 1.5f, -0.42f), 0.8f, 0.13f, 5, team);
            Boardwalk(1.3f, -0.66f, 0.3f, 0.6f);
        }

        // An open-fronted barn with a hayloft door, two stalls and a saddled horse at the rail.
        static void Livery(Swatch team)
        {
            Foundation(1.85f, 1.7f, 0.06f);
            const float b = 0.06f;
            body.Block(new Vector3(0f, b, 0.62f), new Vector3(1.6f, 0.9f, 0.1f), Swatch.Timber);
            body.Block(new Vector3(-0.76f, b, 0.2f), new Vector3(0.1f, 0.9f, 0.9f), Swatch.Timber);
            body.Block(new Vector3(0.76f, b, 0.2f), new Vector3(0.1f, 0.9f, 0.9f), Swatch.Timber);
            for (int i = 0; i < 3; i++) body.Block(new Vector3(-0.76f + i * 0.76f, b, -0.24f), new Vector3(0.1f, 0.9f, 0.1f), Swatch.TimberDark);
            body.Block(new Vector3(0f, b, 0.22f), new Vector3(0.06f, 0.5f, 0.78f), Swatch.Plank);
            body.Block(new Vector3(0f, b + 0.9f, 0.2f), new Vector3(1.66f, 0.08f, 1.02f), Swatch.TimberDark);
            Roof(new Vector3(0f, b + 0.98f, 0.2f), 1.62f, 1.0f, 0.56f, 0.13f, Swatch.Cedar, Swatch.Timber, false, Swatch.TimberDark, 29);
            body.Blob(new Vector3(-0.4f, b + 0.1f, 0.4f), new Vector3(0.22f, 0.16f, 0.16f), 7, 3, Swatch.Hay, 0.1f, 2);
            body.Blob(new Vector3(0.42f, b + 0.1f, 0.4f), new Vector3(0.2f, 0.13f, 0.16f), 7, 3, Swatch.Hay, 0.1f, 8);
            CrestBoard(new Vector3(0f, b + 0.94f, -0.36f), 0.8f, 0.22f, team);
            Valance(new Vector3(0f, b + 0.92f, -0.34f), 1.5f, 0.13f, 9, team);
            // The sign: a horseshoe over the stalls.
            for (int i = 0; i < 7; i++)
            {
                float a0 = Mathf.PI * (-0.15f + i * 1.3f / 7f), a1 = Mathf.PI * (-0.15f + (i + 1) * 1.3f / 7f);
                body.Beam(new Vector3(Mathf.Cos(a0) * 0.22f, b + 1.42f + Mathf.Sin(a0) * 0.22f, -0.4f), new Vector3(Mathf.Cos(a1) * 0.22f, b + 1.42f + Mathf.Sin(a1) * 0.22f, -0.4f), 0.075f, Swatch.Brass);
            }
            body.Beam(new Vector3(-0.7f, 0f, -0.82f), new Vector3(-0.7f, 0.4f, -0.82f), 0.05f, Swatch.TimberDark);
            body.Beam(new Vector3(0.7f, 0f, -0.82f), new Vector3(0.7f, 0.4f, -0.82f), 0.05f, Swatch.TimberDark);
            body.Beam(new Vector3(-0.75f, 0.38f, -0.82f), new Vector3(0.75f, 0.38f, -0.82f), 0.04f, Swatch.Timber);
            body.Push(new Vector3(0.36f, 0f, -0.5f), 168f, 0.82f);
            HorseShape(body, team, true);
            body.Pop();
            body.Block(new Vector3(-0.4f, 0f, -0.66f), new Vector3(0.5f, 0.16f, 0.2f), Swatch.TimberDark, Swatch.Denim);
        }

        // A squat stone magazine with a barrel roof, iron door and kegs under a cloth.
        static void PowderHouse(Swatch team)
        {
            Foundation(1.75f, 1.7f, 0.12f);
            const float b = 0.12f;
            body.Taper(new Vector3(0f, b, 0.22f), new Vector2(1.4f, 1.16f), new Vector2(1.24f, 1.02f), 0.72f, Swatch.Stone, Swatch.Stone);
            // The vault, in five flat strips.
            const int strips = 6;
            for (int i = 0; i < strips; i++)
            {
                float a0 = Mathf.PI * i / strips, a1 = Mathf.PI * (i + 1) / strips;
                float x0 = -Mathf.Cos(a0) * 0.68f, x1 = -Mathf.Cos(a1) * 0.68f, y0 = b + 0.7f + Mathf.Sin(a0) * 0.42f, y1 = b + 0.7f + Mathf.Sin(a1) * 0.42f;
                body.Quad(new Vector3(x0, y0, -0.36f), new Vector3(x0, y0, 0.8f), new Vector3(x1, y1, 0.8f), new Vector3(x1, y1, -0.36f), i % 2 == 0 ? Swatch.Cedar : Swatch.Weathered, 0f, 1f, true);
                body.Tri(new Vector3(x0, y0, -0.34f), new Vector3(x1, y1, -0.34f), new Vector3(0f, b + 0.7f, -0.34f), Swatch.Stone);
                body.Tri(new Vector3(x1, y1, 0.78f), new Vector3(x0, y0, 0.78f), new Vector3(0f, b + 0.7f, 0.78f), Swatch.Stone);
            }
            Opening(0f, b, -0.36f, 0.42f, 0.6f, Swatch.Iron, Swatch.RockDark);
            for (int i = 0; i < 2; i++) body.Block(new Vector3(0f, b + 0.14f + i * 0.3f, -0.42f), new Vector3(0.44f, 0.05f, 0.02f), Swatch.FeltBlack);
            CrestBoard(new Vector3(0f, b + 0.76f, -0.4f), 0.5f, 0.24f, team);
            Valance(new Vector3(0f, b + 0.75f, -0.4f), 0.62f, 0.13f, 5, team);
            Barrel(new Vector3(-0.62f, 0.02f, -0.6f), 1f);
            Barrel(new Vector3(-0.34f, 0.02f, -0.68f), 0.9f);
            Barrel(new Vector3(-0.5f, 0.32f, -0.62f), 0.8f);
            Crate(new Vector3(0.56f, 0.02f, -0.62f), 0.3f, 14f);
            Crate(new Vector3(0.6f, 0.32f, -0.6f), 0.2f, -18f);
            // A fuse reel on a post: the sign.
            body.Beam(new Vector3(0.78f, 0f, -0.3f), new Vector3(0.78f, 1.3f, -0.3f), 0.05f, Swatch.TimberDark);
            body.Cylinder(new Vector3(0.78f, 1.26f, -0.3f), 0.13f, 0.13f, 0.2f, 10, Swatch.Canvas, Swatch.Brick);
        }

        // One tile: a water barrel on a two-wheeled cart with a spigot and a tin cup.
        static void WaterWagon(Swatch team)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                body.Push(Matrix4x4.TRS(new Vector3(side * 0.32f, 0.2f, 0.06f), Quaternion.Euler(0f, 0f, 90f), Vector3.one));
                body.Cylinder(new Vector3(0f, -0.03f, 0f), 0.2f, 0.2f, 0.06f, 10, Swatch.TimberDark, Swatch.Timber);
                body.Pop();
            }
            body.Block(new Vector3(0f, 0.24f, 0.04f), new Vector3(0.54f, 0.06f, 0.78f), Swatch.Plank);
            body.Cylinder(new Vector3(0f, 0.3f, 0.1f), 0.24f, 0.24f, 0.46f, 12, Swatch.Timber, Swatch.Denim);
            for (int i = 0; i < 2; i++) body.Cylinder(new Vector3(0f, 0.38f + i * 0.24f, 0.1f), 0.255f, 0.255f, 0.04f, 12, Swatch.Iron, Swatch.Iron, false);
            body.Beam(new Vector3(0f, 0.4f, -0.14f), new Vector3(0f, 0.4f, -0.26f), 0.04f, Swatch.Brass);
            body.Beam(new Vector3(-0.14f, 0.26f, -0.34f), new Vector3(-0.14f, 0.06f, -0.62f), 0.04f, Swatch.Timber);
            body.Beam(new Vector3(0.14f, 0.26f, -0.34f), new Vector3(0.14f, 0.06f, -0.62f), 0.04f, Swatch.Timber);
            body.Beam(new Vector3(0.24f, 0.3f, 0.36f), new Vector3(0.24f, 1.2f, 0.36f), 0.035f, Swatch.TimberDark);
            body.Block(new Vector3(0.08f, 0.92f, 0.36f), new Vector3(0.36f, 0.26f, 0.02f), team);
            Crest(new Vector3(0.08f, 1.05f, 0.335f), 0.09f, Swatch.Canvas);
        }

        // One tile: an open crate of cartridges on a trestle, belts over the side.
        static void AmmoCrate(Swatch team)
        {
            body.Block(new Vector3(0f, 0f, 0f), new Vector3(0.78f, 0.06f, 0.6f), Swatch.Weathered);
            body.Block(new Vector3(0f, 0.06f, 0.02f), new Vector3(0.66f, 0.34f, 0.42f), Swatch.Plank, Swatch.FeltBlack);
            for (int i = 0; i < 2; i++) body.Block(new Vector3(-0.22f + i * 0.44f, 0.06f, 0.02f), new Vector3(0.06f, 0.36f, 0.45f), Swatch.TimberDark);
            for (int x = 0; x < 5; x++)
                for (int z = 0; z < 3; z++) body.Cylinder(new Vector3(-0.22f + x * 0.11f, 0.36f, -0.1f + z * 0.12f), 0.032f, 0.022f, 0.13f, 6, Swatch.Brass, Swatch.Copper);
            body.Push(Matrix4x4.TRS(new Vector3(0f, 0.4f, 0.25f), Quaternion.Euler(-62f, 0f, 0f), Vector3.one));
            body.Block(new Vector3(0f, 0f, 0.2f), new Vector3(0.66f, 0.04f, 0.42f), Swatch.Plank, Swatch.Plank);
            body.Block(new Vector3(0f, 0.03f, 0.2f), new Vector3(0.66f, 0.015f, 0.26f), team);
            body.Block(new Vector3(0f, 0.04f, 0.2f), side == 1 ? new Vector3(0.15f, 0.012f, 0.15f) : new Vector3(0.06f, 0.012f, 0.26f), Swatch.Canvas);
            if (side != 1) body.Block(new Vector3(0f, 0.04f, 0.2f), new Vector3(0.26f, 0.012f, 0.06f), Swatch.Canvas);
            body.Pop();
            for (int i = 0; i < 5; i++) body.Cylinder(new Vector3(0.36f, 0.32f - i * 0.07f, -0.12f + i * 0.02f), 0.028f, 0.028f, 0.05f, 5, Swatch.Brass, Swatch.Brass);
        }

        // One tile: a rail, a trough and a saddled horse.
        static void HitchingPost(Swatch team)
        {
            body.Beam(new Vector3(-0.42f, 0f, -0.36f), new Vector3(-0.42f, 0.5f, -0.36f), 0.07f, Swatch.TimberDark);
            body.Beam(new Vector3(0.42f, 0f, -0.36f), new Vector3(0.42f, 0.5f, -0.36f), 0.07f, Swatch.TimberDark);
            body.Beam(new Vector3(-0.48f, 0.44f, -0.36f), new Vector3(0.48f, 0.44f, -0.36f), 0.05f, Swatch.Timber);
            body.Block(new Vector3(-0.26f, 0f, -0.18f), new Vector3(0.4f, 0.16f, 0.18f), Swatch.TimberDark, Swatch.Denim);
            body.Push(new Vector3(0.14f, 0f, 0.14f), 172f, 0.8f);
            HorseShape(body, team, true);
            body.Pop();
            body.Beam(new Vector3(-0.42f, 0.5f, -0.36f), new Vector3(-0.42f, 1.15f, -0.36f), 0.035f, Swatch.TimberDark);
            body.Block(new Vector3(-0.25f, 0.86f, -0.36f), new Vector3(0.32f, 0.26f, 0.02f), team);
            Crest(new Vector3(-0.25f, 0.99f, -0.385f), 0.09f, Swatch.Canvas);
        }
    }
}
