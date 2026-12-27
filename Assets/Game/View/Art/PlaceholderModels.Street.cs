using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The rest of main street, each with an outline of its own: the Hero Shop, the Freight Depot, the Scrap post, the
    /// Doc's Office, the Chapel, the Training Yard, the Stagecoach Station, the Telegraph Office and the Bank.
    /// </summary>
    public static partial class PlaceholderModels
    {
        // The Hero Shop: an outfitter's with a whole wall of wares under a deep awning, a great hat for a sign.
        static void TradingPost(Spec s, Swatch team)
        {
            Foundation(1.85f, 1.6f);
            const float b = 0.1f, fz = -0.22f;
            body.Block(new Vector3(0, b, 0.32f), new Vector3(1.7f, 1.04f, 1.08f), Swatch.Plank, Swatch.Shingle);
            Frame(new Vector3(0, b, 0.32f), 1.7f, 1.04f, 1.08f, Swatch.TimberDark);
            Lean(-0.92f, 0.92f, -0.3f, b + 1.32f, 0.92f, b + 1.02f, Swatch.Shingle);
            body.Block(new Vector3(0, b + 1.04f, fz - 0.04f), new Vector3(1.78f, 0.36f, 0.08f), Swatch.Timber);
            Sign(new Vector3(-0.35f, b + 1.07f, fz - 0.1f), 1.04f, 0.28f, "HERO SHOP", team);
            body.Block(new Vector3(0, b + 1.38f, fz - 0.06f), new Vector3(1.86f, 0.06f, 0.15f), Swatch.TimberDark);
            Opening(-0.02f, b, fz, 0.36f, 0.66f, Swatch.TimberDark, Swatch.Plank);
            Opening(-0.54f, b + 0.24f, fz, 0.44f, 0.4f);
            Opening(0.5f, b + 0.24f, fz, 0.44f, 0.4f);
            Awning(new Vector3(0, b + 0.98f, fz - 0.02f), 1.8f, 0.52f, 0.2f, Swatch.Sage, 7);
            for (int i = 0; i < 3; i++) Post(-0.84f + i * 0.84f, -0.7f, b, b + 0.78f, 0.055f, Swatch.TimberDark);
            Deck(0, -0.6f, 1.82f, 0.72f, b, 8);
            // The sign: a hat as wide as a door, the band in the side's colour.
            var hat = new Vector3(0.6f, b + 1.44f, fz + 0.04f);
            body.Cylinder(hat, 0.42f, 0.44f, 0.05f, 12, Swatch.Leather, Swatch.Leather);
            body.Cylinder(hat + Vector3.up * 0.05f, 0.24f, 0.24f, 0.08f, 12, team, team, false);
            body.Cylinder(hat + Vector3.up * 0.13f, 0.24f, 0.18f, 0.22f, 12, Swatch.Leather, Swatch.Felt);
            // Wares: a saddle on a trestle, coils of rope, an open chest, a barrel of spades.
            body.Block(new Vector3(-0.6f, b, -0.62f), new Vector3(0.06f, 0.3f, 0.3f), Swatch.Timber);
            body.Blob(new Vector3(-0.6f, b + 0.36f, -0.62f), new Vector3(0.17f, 0.09f, 0.2f), 7, 3, Swatch.Leather);
            for (int i = 0; i < 2; i++) body.Cylinder(new Vector3(-0.28f, b + i * 0.05f, -0.76f), 0.11f, 0.11f, 0.045f, 8, Swatch.Hay, Swatch.Canvas);
            body.Block(new Vector3(0.36f, b, -0.66f), new Vector3(0.36f, 0.18f, 0.24f), Swatch.Timber, Swatch.GoldFleck);
            body.Push(Matrix4x4.TRS(new Vector3(0.36f, b + 0.18f, -0.54f), Quaternion.Euler(-70f, 0, 0), Vector3.one));
            body.Block(new Vector3(0, 0, 0.12f), new Vector3(0.36f, 0.05f, 0.24f), Swatch.TimberDark);
            body.Pop();
            Barrel(new Vector3(0.74f, b, -0.5f), 0.8f);
            for (int i = 0; i < 3; i++) body.Beam(new Vector3(0.71f + i * 0.03f, b + 0.1f, -0.5f), new Vector3(0.64f + i * 0.1f, b + 0.56f, -0.5f + (i - 1) * 0.06f), 0.025f, Swatch.Timber);
            Lantern(new Vector3(0.28f, b + 0.8f, -0.72f));
        }

        // The Freight Depot: a station canopy on brackets over a long platform, a raised lantern roof, a signal mast.
        static void FreightDepot(Spec s, Swatch team)
        {
            const float b = 0.26f, fz = 0.1f;
            body.Block(new Vector3(0, 0, 0.08f), new Vector3(1.9f, b, 1.7f), Swatch.Brick, Swatch.Stone);
            Deck(0, -0.5f, 1.92f, 0.62f, b + 0.03f, 9);
            body.Block(new Vector3(-0.1f, b, 0.46f), new Vector3(1.5f, 0.86f, 0.74f), Swatch.Timber);
            Frame(new Vector3(-0.1f, b, 0.46f), 1.5f, 0.86f, 0.74f, Swatch.Weathered);
            // The roof in two steps, the upper one glazed along its side.
            Slab(new Vector3(-0.96f, b + 0.8f, -0.78f), new Vector3(0.78f, b + 0.8f, -0.78f), new Vector3(0.78f, b + 1.06f, 0.3f), new Vector3(-0.96f, b + 1.06f, 0.3f), 0.055f, Swatch.Tin);
            Slab(new Vector3(-0.96f, b + 1.06f, 0.58f), new Vector3(0.78f, b + 1.06f, 0.58f), new Vector3(0.78f, b + 0.8f, 0.98f), new Vector3(-0.96f, b + 0.8f, 0.98f), 0.055f, Swatch.Tin);
            body.Block(new Vector3(-0.09f, b + 1.02f, 0.44f), new Vector3(1.3f, 0.24f, 0.3f), Swatch.TimberDark);
            for (int i = 0; i < 4; i++) Opening(-0.57f + i * 0.32f, b + 1.1f, 0.29f, 0.2f, 0.11f, Swatch.Window, Swatch.Weathered);
            Roof(new Vector3(-0.09f, b + 1.26f, 0.44f), 1.3f, 0.34f, 0.2f, 0.1f, Swatch.Shingle, Swatch.TimberDark, true, Swatch.TimberDark, 26);
            for (int i = 0; i < 4; i++)
            {
                float x = -0.86f + i * 0.51f;
                Post(x, -0.68f, b, b + 0.8f, 0.07f, Swatch.TimberDark);
                body.Beam(new Vector3(x, b + 0.56f, -0.68f), new Vector3(x, b + 0.86f, -0.42f), 0.045f, Swatch.TimberDark);
            }
            Sign(new Vector3(-0.09f, b + 0.78f, -0.8f), 1.2f, 0.24f, "FREIGHT", team);
            Opening(-0.44f, b, fz - 0.01f, 0.52f, 0.62f, Swatch.TimberDark, Swatch.Weathered);
            Opening(0.2f, b + 0.22f, fz - 0.01f, 0.28f, 0.3f);
            // Freight: trunks on a two-wheeled barrow, sacks, a scale.
            body.Beam(new Vector3(0.02f, b + 0.12f, -0.4f), new Vector3(0.52f, b + 0.28f, -0.4f), 0.05f, Swatch.TimberDark);
            CartWheel(new Vector3(0.12f, b + 0.16f, -0.52f), 0.13f, Quaternion.identity);
            body.Block(new Vector3(0.24f, b + 0.22f, -0.38f), new Vector3(0.3f, 0.2f, 0.22f), Swatch.Leather, Swatch.Leather);
            body.Block(new Vector3(0.24f, b + 0.42f, -0.38f), new Vector3(0.22f, 0.14f, 0.18f), Swatch.Copper, Swatch.Copper);
            Sack(new Vector3(-0.72f, b + 0.02f, -0.5f), 0.1f, 3);
            Crate(new Vector3(-0.5f, b + 0.03f, -0.52f), 0.22f, 14f);
            // The signal mast and its arm.
            body.Beam(new Vector3(0.88f, 0, 0.3f), new Vector3(0.88f, 1.96f, 0.3f), 0.075f, Swatch.TimberDark);
            body.Push(Matrix4x4.TRS(new Vector3(0.88f, 1.8f, 0.24f), Quaternion.Euler(0, 0, 24f), Vector3.one));
            body.Block(new Vector3(-0.26f, -0.07f, 0), new Vector3(0.46f, 0.14f, 0.03f), team, team);
            body.Block(new Vector3(-0.42f, -0.07f, -0.005f), new Vector3(0.05f, 0.14f, 0.035f), Swatch.Canvas);
            body.Pop();
            LampBox(new Vector3(0.88f, 1.4f, 0.2f));
            Steps(0.6f, -0.98f, 0.5f, 2, b);
            doorX = 0.6f;
        }

        // The Elves' Grove: one old cottonwood and two younger, the forest's own trees in a brighter leaf, in a ring of
        // stones; the side's ribbon round the old one and its banner before it.
        static void Grove(Swatch team)
        {
            var leaves = CottonGreen.Toward(Hue(0x7F9A4C), 0.4f);
            Spread(body, 11, body.Fine ? 2 : 1, leaves, BarkPale, 2.45f, 0.82f, 0.75f, 0.17f, 0.1f, Leaf.LeafTwig, 5, 0.3f, 0f);
            for (int side = -1; side <= 1; side += 2)
            {
                body.Push(new Vector3(side * 0.6f, 0f, side * 0.35f), side * 70f);
                Spread(body, 23 + side, 1, leaves, BarkPale, 1.5f, 0.42f, 0.8f, 0.08f, 0.08f, Leaf.LeafTwig, 4, 0.3f, 0f);
                body.Pop();
            }
            body.Cylinder(new Vector3(0f, 0.5f, 0f), 0.2f, 0.19f, 0.13f, 8, team, team);
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * 0.2f;
                body.Blob(new Vector3(Mathf.Cos(a) * 0.92f, 0.04f, Mathf.Sin(a) * 0.92f), new Vector3(0.12f, 0.1f, 0.12f), 6, 3, Swatch.Rock, 0.2f, i);
            }
            body.Cylinder(new Vector3(0.45f, 0f, -0.78f), 0.03f, 0.025f, 0.95f, 6, Swatch.Birch, Swatch.Birch);
            Banner(new Vector3(0.45f, 0.9f, -0.82f), 0.26f, 0.5f, team);
        }

        // The Campfire: a ring of stones round a great heap of logs, more wood stacked beside it and the side's pennant. Its
        // flames are drawn by BattleTwistView while it burns.
        static void Campfire(Swatch team)
        {
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                body.Blob(new Vector3(Mathf.Cos(a) * 0.62f, 0.05f, Mathf.Sin(a) * 0.62f), new Vector3(0.16f, 0.14f, 0.16f), 6, 3, Swatch.Rock, 0.2f, i);
            }
            for (int i = 0; i < 7; i++)
            {
                float a = i * Mathf.PI * 2f / 7f;
                body.Beam(new Vector3(Mathf.Cos(a) * 0.46f, 0.04f, Mathf.Sin(a) * 0.46f), new Vector3(-Mathf.Cos(a) * 0.06f, 0.62f, -Mathf.Sin(a) * 0.06f), 0.1f, i % 2 == 0 ? Swatch.Timber : Swatch.TimberDark);
            }
            for (int i = 0; i < 3; i++) body.Beam(new Vector3(0.5f, 0.08f + i * 0.13f, -0.85f), new Vector3(0.95f, 0.08f + i * 0.13f, -0.3f), 0.12f, Swatch.Timber);
            body.Cylinder(new Vector3(-0.78f, 0f, -0.7f), 0.03f, 0.025f, 0.9f, 6, Swatch.Birch, Swatch.Birch);
            Banner(new Vector3(-0.78f, 0.85f, -0.74f), 0.24f, 0.4f, team);
        }

        // The Scrap post: a ring of broken iron as high as a man, boiler shells and wheels stood up in it, and in the middle
        // a stout sling with its arm laid back, loaded; a rag of the side's colour.
        static void ScrapPost(Swatch team)
        {
            for (int i = 0; i < 9; i++)
            {
                float a = i * 0.7f + 0.2f;
                body.Push(Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * 0.38f, 0f, Mathf.Sin(a) * 0.38f), Quaternion.Euler(16f * Mathf.Sin(i * 2.1f), -a * Mathf.Rad2Deg, 8f + 10f * Mathf.Cos(i * 1.7f)), Vector3.one));
                body.Block(Vector3.zero, new Vector3(0.12f, (a > 3.6f && a < 5.8f ? 0.24f : 0.5f) + (i % 3) * 0.12f, 0.3f), i % 3 == 0 ? Swatch.Copper : i % 3 == 1 ? Swatch.Iron : Swatch.Weathered, i % 2 == 0 ? Swatch.Iron : Swatch.Stone);
                body.Pop();
            }
            body.Blob(new Vector3(0, 0, 0.06f), new Vector3(0.36f, 0.34f, 0.34f), 7, 3, Swatch.RockDark, 0.2f, 8);
            // A boiler shell on its side at the front, a wheel against it, a barrel.
            body.Push(Matrix4x4.TRS(new Vector3(-0.1f, 0.16f, -0.44f), Quaternion.Euler(0, 8f, -90f), Vector3.one));
            body.Cylinder(Vector3.zero, 0.16f, 0.16f, 0.46f, 9, Swatch.Copper, Swatch.FeltBlack);
            body.Pop();
            CartWheel(new Vector3(-0.3f, 0.24f, -0.5f), 0.22f, Quaternion.Euler(16f, 18f, 0));
            // The sling: two heavy frames, the axle, the arm with its weight low in front and its cup behind.
            for (int sx = -1; sx <= 1; sx += 2)
            {
                body.Beam(new Vector3(sx * 0.2f, 0.1f, -0.32f), new Vector3(sx * 0.16f, 1.16f, 0f), 0.1f, Swatch.Timber);
                body.Beam(new Vector3(sx * 0.2f, 0.1f, 0.36f), new Vector3(sx * 0.16f, 1.16f, 0f), 0.1f, Swatch.Timber);
                CartWheel(new Vector3(sx * 0.25f, 1.12f, 0f), 0.14f, Quaternion.Euler(0, 90f, 0));
            }
            body.Beam(new Vector3(-0.28f, 1.12f, 0), new Vector3(0.28f, 1.12f, 0), 0.08f, Swatch.Iron);
            body.Beam(new Vector3(0, 0.84f, -0.42f), new Vector3(0, 1.62f, 0.46f), 0.12f, Swatch.TimberDark);
            body.Block(new Vector3(0, 0.6f, -0.4f), new Vector3(0.28f, 0.34f, 0.24f), Swatch.Iron, Swatch.RockDark);
            body.Taper(new Vector3(0, 1.6f, 0.42f), new Vector2(0.22f, 0.22f), new Vector2(0.38f, 0.34f), 0.15f, Swatch.Iron, Swatch.FeltBlack);
            body.Push(new Vector3(0, 1.68f, 0.42f), 32f);
            body.Block(Vector3.zero, new Vector3(0.2f, 0.16f, 0.16f), Swatch.Copper, Swatch.Stone);
            body.Pop();
            Banner(new Vector3(0, 0.9f, -0.53f), 0.26f, 0.3f, team);
            doorX = float.NaN;
        }

        // The Doc's Office: a narrow house under a hipped roof with a wrap-round porch, a lamp and a striped pole by the
        // door, a buggy waiting at the side.
        static void DocsOffice(Spec s, Swatch team)
        {
            Foundation(1.5f, 1.6f);
            const float b = 0.1f, x0 = -0.16f, fz = -0.22f;
            body.Block(new Vector3(x0, b, 0.3f), new Vector3(1.12f, 1.12f, 1.04f), Swatch.Whitewash);
            Frame(new Vector3(x0, b, 0.3f), 1.12f, 1.12f, 1.04f, Swatch.Sage);
            body.Taper(new Vector3(x0, b + 1.1f, 0.3f), new Vector2(1.4f, 1.32f), new Vector2(0.42f, 0.34f), 0.62f, Swatch.Cedar, Swatch.Cedar, Vector2.zero, true);
            body.Block(new Vector3(x0, b + 1.72f, 0.3f), new Vector3(0.46f, 0.05f, 0.38f), Swatch.Pine);
            body.Block(new Vector3(x0 + 0.3f, b + 1.4f, 0.5f), new Vector3(0.2f, 0.72f, 0.2f), Swatch.Brick, Swatch.FeltBlack);
            s.Smoke.Add(new Vector3(x0 + 0.3f, b + 2.2f, 0.5f));
            // A dormer looking at the street.
            body.Block(new Vector3(x0, b + 1.22f, -0.12f), new Vector3(0.36f, 0.3f, 0.3f), Swatch.Paint);
            body.Gable(new Vector3(x0, b + 1.52f, -0.12f), 0.36f, 0.3f, 0.2f, 0.07f, Swatch.Shingle, Swatch.Paint, false);
            Opening(x0, b + 1.28f, -0.27f, 0.2f, 0.2f);
            Opening(x0 - 0.26f, b, fz, 0.32f, 0.64f, team, Swatch.Pine);
            Opening(x0 + 0.24f, b + 0.26f, fz, 0.32f, 0.36f);
            Lean(x0 - 0.68f, x0 + 0.68f, -0.8f, b + 0.8f, fz, b + 0.98f, Swatch.Cedar);
            for (int i = 0; i < 3; i++) Post(x0 - 0.6f + i * 0.6f, -0.73f, b, b + 0.82f, 0.055f, Swatch.Paint);
            Deck(x0, -0.5f, 1.38f, 0.58f, b, 6);
            Sign(new Vector3(x0, b + 0.83f, -0.82f), 1.1f, 0.22f, "DOCTOR", team);
            // The sign: a white board with a green cross, hung from the porch.
            body.Block(new Vector3(x0 + 0.34f, b + 0.44f, -0.79f), new Vector3(0.28f, 0.28f, 0.03f), Swatch.Canvas);
            body.Block(new Vector3(x0 + 0.34f, b + 0.48f, -0.81f), new Vector3(0.07f, 0.2f, 0.02f), Swatch.Leaf);
            body.Block(new Vector3(x0 + 0.34f, b + 0.545f, -0.812f), new Vector3(0.2f, 0.07f, 0.02f), Swatch.Leaf);
            LampPost(x0 - 0.7f, -0.9f, 0.9f);
            // The buggy.
            body.Block(new Vector3(0.74f, 0.28f, 0.16f), new Vector3(0.36f, 0.12f, 0.5f), Swatch.FeltBlack, Swatch.Leather);
            body.Block(new Vector3(0.74f, 0.4f, 0.34f), new Vector3(0.36f, 0.22f, 0.06f), Swatch.Leather);
            Slab(new Vector3(0.54f, 0.84f, 0.02f), new Vector3(0.94f, 0.84f, 0.02f), new Vector3(0.94f, 0.76f, 0.44f), new Vector3(0.54f, 0.76f, 0.44f), 0.04f, Swatch.FeltBlack);
            for (int i = -1; i <= 1; i += 2)
            {
                Post(0.74f + i * 0.17f, 0.38f, 0.4f, 0.78f, 0.03f, Swatch.TimberDark);
                CartWheel(new Vector3(0.74f + i * 0.21f, 0.22f, 0.22f), 0.22f, Quaternion.Euler(0, 90, 0));
            }
            body.Beam(new Vector3(0.64f, 0.3f, -0.08f), new Vector3(0.64f, 0.14f, -0.62f), 0.03f, Swatch.Timber);
            body.Beam(new Vector3(0.84f, 0.3f, -0.08f), new Vector3(0.84f, 0.14f, -0.62f), 0.03f, Swatch.Timber);
            doorX = x0 - 0.26f;
        }

        // The Chapel: small, tall and steep, its spire over the door, a lantern window, a yard with a few markers.
        static void Chapel(Spec s, Swatch team)
        {
            Foundation(1.3f, 1.8f, 0.12f);
            const float b = 0.12f, fz = -0.34f;
            body.Block(new Vector3(0, b, 0.32f), new Vector3(1.02f, 0.86f, 1.16f), Swatch.Adobe);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int i = 0; i < 2; i++) body.Taper(new Vector3(sx * 0.55f, 0, 0.06f + i * 0.62f), new Vector2(0.22f, 0.18f), new Vector2(0.1f, 0.16f), 0.74f, Swatch.Stone, Swatch.Stone, new Vector2(-sx * 0.04f, 0));
            Roof(new Vector3(0, b + 0.86f, 0.32f), 1.02f, 1.16f, 0.92f, 0.12f, Swatch.Shingle, Swatch.Adobe, false, Swatch.Timber, 23);
            body.Block(new Vector3(0, b, fz - 0.1f), new Vector3(0.52f, 1.52f, 0.46f), Swatch.Adobe, Swatch.Stone);
            Opening(0, b, fz - 0.33f, 0.3f, 0.6f, team, Swatch.Timber);
            Banner(new Vector3(0, b + 1.32f, fz - 0.35f), 0.26f, 0.5f, team);
            float tip = BellCote(new Vector3(0, b + 1.52f, fz - 0.1f), 0.46f, 0.36f, 0.72f, Swatch.Timber, Swatch.Shingle);
            body.Beam(new Vector3(0, tip - 0.04f, fz - 0.1f), new Vector3(0, tip + 0.26f, fz - 0.1f), 0.035f, Swatch.Brass);
            body.Beam(new Vector3(-0.07f, tip + 0.15f, fz - 0.1f), new Vector3(0.07f, tip + 0.15f, fz - 0.1f), 0.035f, Swatch.Brass);
            for (int sx = -1; sx <= 1; sx += 2) Opening(sx * 0.38f, b + 0.24f, fz + 0.08f, 0.14f, 0.42f);
            Steps(0, -0.98f, 0.5f, 2, b);
            LampBox(new Vector3(0.3f, b + 0.5f, fz - 0.38f));
            // The yard: a rail, three markers, a bare bush of sage.
            Fence(new Vector3(0.7f, 0, -0.9f), new Vector3(0.96f, 0, -0.9f), Swatch.Paint, 0.24f);
            Fence(new Vector3(0.96f, 0, -0.9f), new Vector3(0.96f, 0, 0.8f), Swatch.Paint, 0.24f);
            for (int i = 0; i < 3; i++) body.Block(new Vector3(0.8f, 0, -0.5f + i * 0.44f), new Vector3(0.18f, 0.22f + (i % 2) * 0.06f, 0.05f), i == 1 ? Swatch.Weathered : Swatch.Stone);
            body.Blob(new Vector3(-0.78f, 0.1f, -0.5f), new Vector3(0.18f, 0.16f, 0.16f), 6, 3, Swatch.Juniper, 0.2f, 4);
        }

        // The Training Yard: a sanded ring in a rail fence, straw men, a tilting post, a canvas-roofed stand at the back.
        static void TrainingYard(Spec s, Swatch team)
        {
            body.Cylinder(Vector3.zero, 0.94f, 0.92f, 0.03f, 14, Swatch.Hay, Swatch.Dirt);
            for (int i = 0; i < 10; i++)
            {
                // A ring of posts and rails, open at the front.
                float a0 = (-70f + i * 32f) * Mathf.Deg2Rad, a1 = a0 + 32f * Mathf.Deg2Rad;
                var p = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * 0.94f; var q = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * 0.94f;
                body.Block(p, new Vector3(0.06f, 0.4f, 0.06f), Swatch.TimberDark);
                body.Beam(p + Vector3.up * 0.34f, q + Vector3.up * 0.34f, 0.04f, Swatch.Timber);
            }
            // The stand.
            body.Block(new Vector3(0, 0, 0.62f), new Vector3(1.0f, 0.28f, 0.42f), Swatch.Plank);
            body.Block(new Vector3(0, 0.28f, 0.74f), new Vector3(1.0f, 0.2f, 0.2f), Swatch.Timber);
            for (int sx = -1; sx <= 1; sx += 2) { Post(sx * 0.48f, 0.42f, 0, 1.16f, 0.055f, Swatch.TimberDark); Post(sx * 0.48f, 0.84f, 0, 1.42f, 0.055f, Swatch.TimberDark); }
            Awning(new Vector3(0, 1.46f, 0.88f), 1.12f, 0.56f, 0.28f, Swatch.Canvas, 5);
            // Straw men, one in an old hat, and the post with its swinging arm.
            for (int i = 0; i < 2; i++)
            {
                var at = new Vector3(-0.44f + i * 0.78f, 0, -0.04f - i * 0.2f);
                Post(at.x, at.z, 0, 0.7f, 0.05f, Swatch.TimberDark);
                body.Beam(at + new Vector3(-0.24f, 0.56f, 0), at + new Vector3(0.24f, 0.56f, 0), 0.07f, Swatch.Hay);
                body.Taper(at + Vector3.up * 0.28f, new Vector2(0.2f, 0.15f), new Vector2(0.28f, 0.18f), 0.36f, Swatch.Canvas, Swatch.Hay);
                Crest(at + new Vector3(0, 0.48f, -0.1f), 0.08f, team);
                body.Blob(at + Vector3.up * 0.76f, Vector3.one * 0.1f, 6, 3, Swatch.Hay, 0.05f, i);
                if (i == 0) { body.Cylinder(at + Vector3.up * 0.82f, 0.18f, 0.18f, 0.02f, 8, Swatch.Felt, Swatch.Felt); body.Cylinder(at + Vector3.up * 0.84f, 0.09f, 0.07f, 0.1f, 8, Swatch.Felt, Swatch.Felt); }
            }
            Post(0, -0.46f, 0, 0.92f, 0.07f, Swatch.Timber);
            body.Beam(new Vector3(-0.34f, 0.86f, -0.52f), new Vector3(0.34f, 0.86f, -0.4f), 0.05f, Swatch.TimberDark);
            body.Cylinder(new Vector3(0.32f, 0.5f, -0.41f), 0.07f, 0.07f, 0.28f, 7, Swatch.Canvas, Swatch.Leather);
            FlagPole(s, new Vector3(-0.48f, 1.4f, 0.84f), 0.6f);
            Barrel(new Vector3(0.74f, 0.02f, 0.3f), 0.8f);
        }

        // The Stagecoach Station: a low adobe house with an arched coach bay open to the street, the coach standing in it.
        static void StageStation(Spec s, Swatch team)
        {
            Foundation(1.9f, 1.7f, 0.06f);
            const float b = 0.06f, fz = -0.3f;
            body.Block(new Vector3(-0.56f, b, 0.28f), new Vector3(0.72f, 1.05f, 1.16f), Swatch.Adobe, Swatch.TimberDark);
            body.Block(new Vector3(0.36f, b, 0.8f), new Vector3(1.14f, 1.05f, 0.12f), Swatch.Adobe);
            body.Block(new Vector3(0.88f, b, 0.28f), new Vector3(0.12f, 1.05f, 1.16f), Swatch.Adobe);
            // The flat roof with its beam ends, a raised parapet over the bay with the side's board.
            body.Block(new Vector3(0, b + 1.05f, 0.28f), new Vector3(1.9f, 0.1f, 1.2f), Swatch.TimberDark, Swatch.Cedar, true);
            body.Block(new Vector3(0.34f, b + 1.02f, fz), new Vector3(1.26f, 0.42f, 0.12f), Swatch.Adobe);
            body.Block(new Vector3(0.34f, b + 1.44f, fz), new Vector3(0.74f, 0.16f, 0.12f), Swatch.Adobe);
            Sign(new Vector3(0.34f, b + 1.12f, fz - 0.09f), 1.1f, 0.26f, "STAGE", team);
            for (int i = 0; i < 3; i++) body.Beam(new Vector3(-0.82f + i * 0.26f, b + 0.96f, fz), new Vector3(-0.82f + i * 0.26f, b + 0.96f, fz - 0.2f), 0.06f, Swatch.TimberDark);
            for (int sx = -1; sx <= 1; sx += 2) body.Beam(new Vector3(0.34f + sx * 0.5f, b + 0.72f, fz), new Vector3(0.34f + sx * 0.26f, b + 1.02f, fz), 0.1f, Swatch.TimberDark);
            Opening(-0.68f, b, fz, 0.32f, 0.62f, Swatch.TimberDark, Swatch.Timber);
            Opening(-0.36f, b + 0.3f, fz, 0.2f, 0.28f, Swatch.Window, Swatch.Timber);
            StovePipe(s, new Vector3(-0.6f, b + 1.12f, 0.5f), 0.5f, true);
            // The coach: a curved body slung between four wheels, leather curtains, trunks on the roof.
            body.Taper(new Vector3(0.36f, 0.3f, -0.36f), new Vector2(0.36f, 0.5f), new Vector2(0.44f, 0.74f), 0.36f, Swatch.Brick, Swatch.Brick);
            body.Block(new Vector3(0.36f, 0.66f, -0.36f), new Vector3(0.42f, 0.2f, 0.7f), Swatch.FeltBlack);
            body.Block(new Vector3(0.36f, 0.86f, -0.36f), new Vector3(0.5f, 0.05f, 0.8f), Swatch.Timber);
            body.Block(new Vector3(0.36f, 0.91f, -0.26f), new Vector3(0.36f, 0.13f, 0.3f), Swatch.Leather);
            body.Block(new Vector3(0.36f, 0.44f, -0.78f), new Vector3(0.4f, 0.2f, 0.16f), Swatch.TimberDark);
            body.Block(new Vector3(0.59f, 0.42f, -0.36f), new Vector3(0.02f, 0.2f, 0.22f), Swatch.Ochre);
            body.Block(new Vector3(0.13f, 0.42f, -0.36f), new Vector3(0.02f, 0.2f, 0.22f), Swatch.Ochre);
            for (int i = 0; i < 4; i++) CartWheel(new Vector3(0.36f + (i % 2 == 0 ? -0.28f : 0.28f), i < 2 ? 0.2f : 0.24f, i < 2 ? -0.7f : -0.06f), i < 2 ? 0.2f : 0.24f, Quaternion.Euler(0, 90, 0));
            body.Beam(new Vector3(0.36f, 0.2f, -0.84f), new Vector3(0.36f, 0.16f, -1.18f), 0.04f, Swatch.Timber);
            Trough(new Vector3(-0.56f, 0, -0.82f), 0.56f, true);
            LampBox(new Vector3(-0.1f, b + 0.6f, fz - 0.1f));
            FlagPole(s, new Vector3(-0.84f, b + 1.14f, 0.1f), 0.7f);
            doorX = -0.68f;
        }

        // The Telegraph Office: a small office with a bay window beside a tall pole of arms and glass, wires running down.
        static void TelegraphOffice(Spec s, Swatch team)
        {
            Foundation(1.6f, 1.5f);
            const float b = 0.1f, x0 = -0.24f, fz = -0.2f;
            body.Block(new Vector3(x0, b, 0.28f), new Vector3(1.16f, 0.92f, 0.96f), Swatch.Pine);
            Frame(new Vector3(x0, b, 0.28f), 1.16f, 0.92f, 0.96f, Swatch.Weathered);
            Roof(new Vector3(x0, b + 0.92f, 0.28f), 1.16f, 0.96f, 0.36f, 0.16f, Swatch.Shingle, Swatch.Pine, true, Swatch.Weathered, 29);
            // The bay, with the operator's lamp in it.
            body.Block(new Vector3(x0 + 0.26f, b, fz - 0.1f), new Vector3(0.5f, 0.8f, 0.22f), Swatch.Weathered, Swatch.Shingle);
            Opening(x0 + 0.26f, b + 0.3f, fz - 0.21f, 0.4f, 0.38f);
            Opening(x0 - 0.28f, b, fz, 0.32f, 0.62f, team, Swatch.Weathered);
            Sign(new Vector3(x0, b + 0.96f, -0.44f), 1.16f, 0.24f, "TELEGRAPH", team);
            Deck(x0, -0.56f, 1.3f, 0.36f, b, 6);
            // The pole.
            var pole = new Vector3(0.66f, 0, 0.12f);
            body.Cylinder(pole, 0.08f, 0.05f, 2.7f, 7, Swatch.Bark, Swatch.Plank);
            for (int r = 0; r < 3; r++)
            {
                float y = 2.5f - r * 0.3f, half = 0.32f - r * 0.03f;
                body.Block(pole + new Vector3(0, y, -0.07f), new Vector3(half * 2f, 0.06f, 0.06f), Swatch.Timber);
                for (int i = 0; i < 4; i++) body.Block(pole + new Vector3(-half + 0.04f + i * (half * 2f - 0.08f) / 3f, y + 0.06f, -0.07f), new Vector3(0.05f, 0.08f, 0.05f), Swatch.Denim, Swatch.Canvas);
            }
            for (int i = 0; i < 3; i++) body.Beam(pole + new Vector3(-0.26f + i * 0.05f, 2.54f - i * 0.3f, -0.07f), new Vector3(x0 + 0.5f, b + 0.9f, 0.0f + i * 0.1f), 0.014f, Swatch.FeltBlack);
            body.Beam(pole + new Vector3(0, 1.9f, 0), new Vector3(0.94f, 0, 0.8f), 0.02f, Swatch.Iron);
            for (int i = 0; i < 6; i++) body.Block(pole + new Vector3(0, 0.3f + i * 0.26f, 0), new Vector3(0.26f, 0.025f, 0.03f), Swatch.Iron);
            glow.Blob(pole + new Vector3(0, 2.78f, 0), Vector3.one * 0.07f, 6, 3, Swatch.Electric);
            // Spare poles, a coil of wire, the messenger's horse.
            Logs(new Vector3(0.52f, 0, 0.78f), 0.8f, 2);
            body.Cylinder(new Vector3(0.62f, 0, -0.4f), 0.15f, 0.15f, 0.1f, 10, Swatch.Copper, Swatch.TimberDark);
            HitchRail(0.3f, 0.92f, -0.86f);
            LampBox(new Vector3(x0 - 0.54f, b + 0.56f, fz - 0.1f));
            doorX = x0 - 0.28f;
        }

        // The Bank: square and heavy, cut stone on a tall base, a deep barred front between two piers, a coffered cornice.
        static void Bank(Spec s, Swatch team)
        {
            Foundation(1.86f, 1.76f, 0.2f);
            const float b = 0.2f, fz = -0.4f;
            body.Block(new Vector3(0, b, 0.22f), new Vector3(1.56f, 1.34f, 1.24f), Swatch.Stone, Swatch.TimberDark);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                // Corner piers with a block at foot and head.
                body.Block(new Vector3(sx * 0.7f, b, fz - 0.08f), new Vector3(0.3f, 1.34f, 0.24f), Swatch.Stone);
                body.Block(new Vector3(sx * 0.7f, b, fz - 0.1f), new Vector3(0.38f, 0.16f, 0.3f), Swatch.RockDark);
                body.Block(new Vector3(sx * 0.7f, b + 1.2f, fz - 0.1f), new Vector3(0.38f, 0.1f, 0.3f), Swatch.RockDark);
                body.Cylinder(new Vector3(sx * 0.34f, b, fz - 0.14f), 0.1f, 0.085f, 1.2f, 8, Swatch.Paint, Swatch.Paint);
                Opening(sx * 0.52f, b + 0.34f, fz, 0.16f, 0.5f, Swatch.Window, Swatch.RockDark);
                body.Block(new Vector3(sx * 0.74f, b + 1.66f, 0.22f), new Vector3(0.12f, 0.2f, 1.2f), Swatch.Stone);
                LampPost(sx * 0.84f, -0.94f, 0.94f);
            }
            body.Block(new Vector3(0, b + 1.2f, fz - 0.1f), new Vector3(1.72f, 0.16f, 0.36f), Swatch.Stone);
            body.Block(new Vector3(0, b + 1.34f, 0.18f), new Vector3(1.8f, 0.1f, 1.46f), Swatch.RockDark);
            body.Block(new Vector3(0, b + 1.44f, fz - 0.04f), new Vector3(1.6f, 0.36f, 0.16f), Swatch.Stone);
            body.Block(new Vector3(0, b + 1.8f, fz - 0.04f), new Vector3(1.7f, 0.06f, 0.24f), Swatch.RockDark);
            body.Block(new Vector3(0, b + 1.74f, 0.78f), new Vector3(1.6f, 0.12f, 0.12f), Swatch.Stone);
            Sign(new Vector3(0, b + 1.47f, fz - 0.14f), 1.2f, 0.3f, "BANK", team);
            // The doors: iron, studded, under a brass coin.
            Opening(0, b, fz - 0.01f, 0.42f, 0.76f, Swatch.Iron, Swatch.Brass);
            for (int i = 0; i < 2; i++) body.Block(new Vector3(0, b + 0.2f + i * 0.28f, fz - 0.06f), new Vector3(0.42f, 0.05f, 0.02f), Swatch.Brass);
            body.Push(Matrix4x4.TRS(new Vector3(0, b + 1.02f, fz - 0.03f), Quaternion.Euler(-90f, 0f, 0f), Vector3.one));
            body.Cylinder(Vector3.zero, 0.13f, 0.13f, 0.05f, 12, Swatch.Brass, Swatch.GoldFleck);
            body.Pop();
            Banner(new Vector3(0.7f, b + 1.1f, fz - 0.22f), 0.2f, 0.62f, team);
            Steps(0, -0.98f, 0.9f, 3, b);
            body.Block(new Vector3(0.36f, b + 1.44f, 0.4f), new Vector3(0.24f, 0.5f, 0.24f), Swatch.Brick, Swatch.FeltBlack);
            // Strongboxes just delivered.
            body.Block(new Vector3(-0.52f, 0.02f, -0.84f), new Vector3(0.26f, 0.18f, 0.18f), Swatch.Iron, Swatch.Brass);
            body.Block(new Vector3(-0.5f, 0.2f, -0.84f), new Vector3(0.2f, 0.12f, 0.15f), Swatch.TimberDark, Swatch.Brass);
        }
    }
}
