using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The buildings round an Outpost, each known by its outline from the play camera: the Storehouse (a barn on stilts
    /// with a hoist), the Bunkhouse (long and low, washing out), the Sawpit (a log high on trestles over a pit), the Stamp
    /// mill (three steps down a hill, iron stamps in front), the Ranch (a house, a corral, a wind pump), the Guard post (a
    /// corner of sharpened logs), the Relay station (open stalls under a great signboard) and the Deep shaft (a headframe).
    /// </summary>
    public static partial class PlaceholderModels
    {
        /// <summary>The models of a mine camp and a lumber camp with nothing left round them, and of a homestead that lives off its field.</summary>
        public const string MineSpentId = "minespent", LumberSpentId = "lumberspent", FieldId = "homesteadfield";

        /// <summary>Builds one of the Outpost models; false for any other id.</summary>
        static bool OutpostShape(Spec s, string id, Swatch team, ref Vector2 fp, ref float h)
        {
            switch (id)
            {
                case "storehouse": Storehouse(s, team); h = 2.2f; return true;
                case "bunkhouse": Bunkhouse(s, team); h = 1.5f; return true;
                case "sawpit": Sawpit(s, team); h = 1.7f; return true;
                case "stampmill": StampMill(s, team); h = 2.3f; return true;
                case "ranch": Ranch(s, team); fp = new Vector2(3, 2); h = 2.4f; return true;
                case "picket": Picket(s, team); fp = new Vector2(1, 1); h = 2.2f; return true;
                case "relaystation": RelayStation(s, team); h = 2.2f; return true;
                case "deepshaft": DeepShaft(s, team); h = 3.1f; return true;
                // A camp whose site is used up (LandView.Worn).
                case MineSpentId: MineSpent(team); h = 1.4f; return true;
                case LumberSpentId: LumberSpent(team); h = 1.3f; return true;
                case FieldId: HomesteadField(s, team); h = 1.4f; return true;
                default: return false;
            }
        }

        // A tall plank barn on stilts, its end to the street: a loft door with a hoist beam over it and a crate on the
        // rope, a ladder up to the doors, crates stacked as high as the floor.
        static void Storehouse(Spec s, Swatch team)
        {
            const float f = 0.56f, fz = -0.3f, x0 = -0.14f, w = 1.22f, d = 1.2f, wall = 0.7f;
            for (int i = 0; i < 6; i++) Post(x0 + (i % 3 - 1) * 0.54f, i < 3 ? fz + 0.1f : fz + d - 0.1f, 0, f, 0.12f, Swatch.Bark);
            body.Block(new Vector3(x0, 0.01f, fz + d * 0.55f), new Vector3(w * 0.8f, f, d * 0.5f), Swatch.FeltBlack);
            body.Block(new Vector3(x0, f - 0.06f, fz + d * 0.5f), new Vector3(w + 0.16f, 0.09f, d + 0.12f), Swatch.TimberDark, Swatch.Plank);
            body.Block(new Vector3(x0, f, fz + d * 0.5f), new Vector3(w, wall, d), Swatch.Weathered);
            Frame(new Vector3(x0, f, fz + d * 0.5f), w, wall, d, Swatch.TimberDark);
            Gambrel(new Vector3(x0, f + wall, fz + d * 0.5f), w, d, 0.82f, 0.14f, Swatch.Cedar, Swatch.Weathered, Swatch.TimberDark);
            // The dock, the doors with their braces, the loft door in the side's colour.
            Deck(x0, -0.5f, 1.4f, 0.42f, f, 7);
            Post(x0 - 0.64f, -0.66f, 0, f, 0.09f, Swatch.Bark);
            Post(x0 + 0.64f, -0.66f, 0, f, 0.09f, Swatch.Bark);
            Opening(x0, f + 0.02f, fz, 0.66f, 0.58f, Swatch.TimberDark, Swatch.Plank);
            for (int i = -1; i <= 1; i += 2) body.Beam(new Vector3(x0 + i * 0.3f, f + 0.05f, fz - 0.05f), new Vector3(x0 + i * 0.04f, f + 0.56f, fz - 0.05f), 0.045f, Swatch.Plank);
            Opening(x0, f + wall + 0.14f, fz, 0.38f, 0.36f, team, Swatch.Plank);
            // The hoist.
            body.Beam(new Vector3(x0, f + wall + 0.74f, 0.2f), new Vector3(x0, f + wall + 0.74f, -0.98f), 0.1f, Swatch.TimberDark);
            body.Beam(new Vector3(x0, f + wall + 0.5f, fz), new Vector3(x0, f + wall + 0.72f, -0.76f), 0.05f, Swatch.TimberDark);
            body.Cylinder(new Vector3(x0, f + wall + 0.58f, -0.9f), 0.06f, 0.06f, 0.1f, 6, Swatch.Iron, Swatch.Iron);
            body.Beam(new Vector3(x0, f + wall + 0.6f, -0.9f), new Vector3(x0, 1.2f, -0.9f), 0.025f, Swatch.Canvas);
            Crate(new Vector3(x0, 0.93f, -0.9f), 0.27f, 18f);
            Ladder(new Vector3(-0.66f, 0, -0.96f), new Vector3(-0.66f, f, -0.7f), 0.24f, 4);
            // Goods: a stack by the wall as high as a man, a covered one, barrels.
            Crate(new Vector3(0.78f, 0, -0.74f), 0.36f, 6f);
            Crate(new Vector3(0.8f, 0, -0.32f), 0.36f, -8f);
            Crate(new Vector3(0.78f, 0.36f, -0.6f), 0.32f, 22f);
            Crate(new Vector3(0.8f, 0.36f, -0.2f), 0.28f, 4f);
            Crate(new Vector3(0.78f, 0.68f, -0.52f), 0.25f, -14f);
            Barrel(new Vector3(0.8f, 0, 0.14f), 0.95f);
            Sack(new Vector3(0.4f, f, -0.5f), 0.11f, 4);
            Valance(new Vector3(x0, f + wall + 0.02f, fz - 0.16f), w + 0.16f, 0.15f, 7, team);
            LampBox(new Vector3(x0 - 0.5f, f + 0.46f, fz - 0.08f));
            doorX = -0.6f;
        }

        // A long low cabin of squared logs with two doors and a row of small windows, a stove pipe at one end, the crew's
        // washing across the yard.
        static void Bunkhouse(Spec s, Swatch team)
        {
            const float b = 0.08f, fz = -0.02f, d = 0.84f, wall = 0.56f, w = 1.8f;
            Foundation(1.9f, 0.94f, b);
            body.Block(new Vector3(0, 0, 0.4f), new Vector3(1.9f, b, 1.0f), Swatch.Stone);
            body.Block(new Vector3(0, b, fz + d * 0.5f), new Vector3(w, wall, d), Swatch.Timber);
            // Log ends crossed at the corners.
            for (int i = 0; i < 8; i++)
            {
                float y = b + 0.02f + (i / 2) * 0.14f, sx = i % 2 == 0 ? -1f : 1f;
                body.Block(new Vector3(sx * w * 0.5f, y, fz - 0.03f), new Vector3(0.13f, 0.1f, 0.14f), Swatch.Bark, Swatch.Plank);
            }
            Roof(new Vector3(0, b + wall, fz + d * 0.5f), w, d, 0.36f, 0.14f, Swatch.Shingle, Swatch.Timber, true, Swatch.TimberDark, 33);
            Lean(-0.98f, 0.98f, -0.44f, b + 0.44f, fz, b + 0.55f, Swatch.Cedar);
            for (int i = 0; i < 4; i++) Post(-0.9f + i * 0.6f, -0.39f, 0, b + 0.46f, 0.06f, Swatch.Bark);
            Deck(0, -0.26f, 1.86f, 0.42f, b, 9);
            Valance(new Vector3(0, b + 0.46f, -0.455f), 1.94f, 0.1f, 13, team);
            for (int i = -1; i <= 1; i += 2) Opening(i * 0.36f, b, fz, 0.26f, 0.45f, team, Swatch.Plank);
            for (int i = 0; i < 3; i++) Opening(-0.72f + i * 0.72f, b + 0.2f, fz, 0.2f, 0.18f, Swatch.Window, Swatch.Plank);
            StovePipe(s, new Vector3(0.62f, b + wall + 0.06f, 0.62f), 0.72f, true);
            StovePipe(s, new Vector3(-0.6f, b + wall + 0.06f, 0.62f), 0.56f, false);
            // The washing line from post to post: long johns, shirts, a blanket in the side's colour.
            var a = new Vector3(-0.94f, 0.66f, -0.72f); var c = new Vector3(0.62f, 0.66f, -0.84f);
            Post(a.x, a.z, 0, 0.72f, 0.05f, Swatch.TimberDark);
            Post(c.x, c.z, 0, 0.72f, 0.05f, Swatch.TimberDark);
            body.Beam(a, c, 0.014f, Swatch.Canvas);
            for (int i = 0; i < 6; i++)
            {
                bool blanket = i == 2;
                float drop = blanket ? 0.4f : 0.24f + (i % 3) * 0.05f;
                body.Push(Vector3.Lerp(a, c, 0.12f + i * 0.155f), 4.5f);
                body.Block(new Vector3(0, -drop, 0), new Vector3(blanket ? 0.26f : 0.16f, drop, 0.018f), blanket ? team : i == 4 ? Swatch.Denim : i == 1 ? Swatch.Brick : Swatch.Canvas);
                body.Pop();
            }
            // A wash tub on a fire, a bench, a split-log table.
            body.Cylinder(new Vector3(0.84f, 0.1f, -0.74f), 0.12f, 0.15f, 0.17f, 8, Swatch.Iron, Swatch.Canvas);
            for (int i = 0; i < 3; i++) body.Beam(new Vector3(0.84f + Mathf.Cos(i * 2.1f) * 0.18f, 0.02f, -0.74f + Mathf.Sin(i * 2.1f) * 0.18f), new Vector3(0.84f, 0.07f, -0.74f), 0.05f, Swatch.Bark);
            body.Block(new Vector3(-0.02f, b + 0.15f, -0.2f), new Vector3(0.3f, 0.035f, 0.12f), Swatch.Plank);
            body.Block(new Vector3(-0.02f, b, -0.2f), new Vector3(0.22f, 0.15f, 0.05f), Swatch.TimberDark);
            WoodPile(new Vector3(0.86f, b, -0.2f), 0.2f, 3);
            doorX = -0.36f;
        }

        // A pit in the ground with a great log over it on trestles, the long two-man saw halfway down its length, sawn
        // sawn boards stacked to dry, a canvas fly over the tools.
        static void Sawpit(Spec s, Swatch team)
        {
            // The pit: dark, shored with boards, its earth thrown up behind.
            body.Block(new Vector3(-0.1f, 0.02f, -0.12f), new Vector3(1.24f, 0.015f, 0.62f), Swatch.FeltBlack);
            for (int i = -1; i <= 1; i += 2)
            {
                body.Block(new Vector3(-0.1f, 0, -0.12f + i * 0.36f), new Vector3(1.44f, 0.12f, 0.1f), Swatch.TimberDark, Swatch.Plank);
                body.Block(new Vector3(-0.1f + i * 0.67f, 0, -0.12f), new Vector3(0.1f, 0.12f, 0.62f), Swatch.TimberDark, Swatch.Plank);
            }
            body.Blob(new Vector3(-0.5f, -0.04f, 0.66f), new Vector3(0.46f, 0.3f, 0.28f), 8, 3, Swatch.Soil, 0.14f, 5);
            // Trestles and the log.
            for (int i = 0; i < 2; i++)
            {
                float x = -0.72f + i * 1.24f;
                for (int z = -1; z <= 1; z += 2)
                {
                    body.Beam(new Vector3(x - 0.04f, 0, -0.12f + z * 0.46f), new Vector3(x, 0.86f, -0.12f + z * 0.1f), 0.08f, Swatch.Timber);
                    body.Beam(new Vector3(x, 0.82f, -0.12f + z * 0.08f), new Vector3(x, 1.02f, -0.12f + z * 0.22f), 0.07f, Swatch.Timber);
                }
                body.Beam(new Vector3(x, 0.4f, -0.44f), new Vector3(x, 0.4f, 0.2f), 0.055f, Swatch.TimberDark);
            }
            body.Push(Matrix4x4.TRS(new Vector3(-1.02f, 0.98f, -0.12f), Quaternion.Euler(0, 0, -90), Vector3.one));
            body.Cylinder(Vector3.zero, 0.19f, 0.16f, 1.86f, 9, Swatch.Bark, Swatch.Plank);
            body.Pop();
            // The near side is squared and the cut runs in from the right end.
            body.Block(new Vector3(0.28f, 0.84f, -0.3f), new Vector3(1.1f, 0.26f, 0.03f), Swatch.Plank);
            body.Block(new Vector3(0.4f, 1.13f, -0.12f), new Vector3(0.92f, 0.03f, 0.04f), Swatch.FeltBlack);
            // The saw, a blade as long as a man with a bar at each end.
            body.Block(new Vector3(-0.06f, 0.16f, -0.12f), new Vector3(0.2f, 1.56f, 0.025f), Swatch.Stone);
            for (int i = 0; i < 6; i++) body.Tri(new Vector3(0.035f, 0.2f + i * 0.25f, -0.135f), new Vector3(0.035f, 0.43f + i * 0.25f, -0.135f), new Vector3(0.11f, 0.31f + i * 0.25f, -0.135f), Swatch.Stone);
            body.Beam(new Vector3(-0.28f, 1.72f, -0.12f), new Vector3(0.16f, 1.72f, -0.12f), 0.075f, Swatch.Hay);
            body.Beam(new Vector3(-0.06f, 0.2f, -0.34f), new Vector3(-0.06f, 0.2f, 0.1f), 0.05f, Swatch.Timber);
            // Planks drying in a stack, and a heap of sawdust.
            for (int i = 0; i < 6; i++) body.Block(new Vector3(0.52f - (i % 2) * 0.03f, i * 0.07f, -0.78f), new Vector3(0.84f, 0.05f, 0.3f), i % 3 == 1 ? Swatch.Hay : Swatch.Plank);
            body.Blob(new Vector3(-0.36f, 0f, -0.74f), new Vector3(0.28f, 0.17f, 0.2f), 8, 3, Swatch.Hay, 0.1f, 6);
            Logs(new Vector3(-0.58f, 0, -0.88f), 0.56f, 2);
            // The fly over the tool chest.
            for (int i = 0; i < 2; i++) { Post(0.36f + i * 0.5f, 0.42f, 0, 0.82f, 0.05f, Swatch.TimberDark); Post(0.36f + i * 0.5f, 0.92f, 0, 0.98f, 0.05f, Swatch.TimberDark); }
            Awning(new Vector3(0.61f, 1.02f, 0.96f), 0.66f, 0.62f, 0.2f, team, 3);
            body.Block(new Vector3(0.61f, 0, 0.72f), new Vector3(0.4f, 0.22f, 0.24f), Swatch.TimberDark, Swatch.Timber);
            FlagPole(s, new Vector3(-0.92f, 0, 0.8f), 1.5f);
            doorX = float.NaN;
        }

        // Three timber steps down from an ore bin at the back to an open bay in front where a row of iron stamps stands
        // under its cam shaft; a belt wheel at the side, a chute coming in at the top.
        static void StampMill(Spec s, Swatch team)
        {
            Foundation(1.9f, 1.86f, 0.1f);
            const float b = 0.1f;
            body.Block(new Vector3(-0.1f, b, 0.6f), new Vector3(1.34f, 1.72f, 0.56f), Swatch.Timber);
            Frame(new Vector3(-0.1f, b, 0.6f), 1.34f, 1.72f, 0.56f, Swatch.TimberDark);
            body.Block(new Vector3(-0.1f, b, 0.08f), new Vector3(1.42f, 1.2f, 0.5f), Swatch.Weathered);
            Lean(-0.86f, 0.66f, 0.2f, b + 1.66f, 0.96f, b + 1.96f, Swatch.Iron);
            Lean(-0.9f, 0.7f, -0.3f, b + 1.1f, 0.34f, b + 1.36f, Swatch.Cedar);
            for (int i = 0; i < 3; i++) Opening(-0.52f + i * 0.42f, b + 1.38f, 0.32f, 0.22f, 0.2f, Swatch.Window, Swatch.TimberDark);
            // The stamp bay: a dark wall, four posts, the shaft with its cams, five stamps at different heights.
            body.Block(new Vector3(-0.1f, b, -0.19f), new Vector3(1.34f, 1.0f, 0.04f), Swatch.FeltBlack);
            body.Block(new Vector3(-0.1f, b, -0.46f), new Vector3(1.44f, 0.22f, 0.36f), Swatch.TimberDark, Swatch.Iron);
            for (int i = -1; i <= 1; i += 2) Post(-0.1f + i * 0.7f, -0.5f, b, b + 1.2f, 0.12f, Swatch.TimberDark);
            body.Block(new Vector3(-0.1f, b + 1.12f, -0.5f), new Vector3(1.62f, 0.13f, 0.14f), Swatch.TimberDark);
            body.Beam(new Vector3(-0.86f, b + 0.78f, -0.42f), new Vector3(0.86f, b + 0.78f, -0.42f), 0.08f, Swatch.Brass);
            for (int i = 0; i < 5; i++)
            {
                float x = -0.58f + i * 0.24f, lift = (i * 2 % 5) * 0.05f;
                body.Block(new Vector3(x, b + 0.24f + lift, -0.54f), new Vector3(0.15f, 0.24f, 0.15f), Swatch.Iron);
                body.Block(new Vector3(x, b + 0.48f + lift, -0.54f), new Vector3(0.06f, 0.84f, 0.06f), Swatch.Stone);
                body.Block(new Vector3(x, b + 0.86f + lift, -0.54f), new Vector3(0.12f, 0.07f, 0.12f), Swatch.Brass);
            }
            Valance(new Vector3(-0.1f, b + 1.1f, -0.58f), 1.28f, 0.13f, 9, team);
            CrestBoard(new Vector3(-0.1f, b + 1.3f, 0.02f), 0.6f, 0.3f, team);
            // The belt wheel, turning.
            var k = part.Clear();
            k.Push(Matrix4x4.Rotate(Quaternion.Euler(0, 0, 90)));
            k.Cylinder(new Vector3(0, -0.04f, 0), 0.12f, 0.12f, 0.1f, 6, Swatch.Iron, Swatch.Brass);
            k.Pop();
            for (int i = 0; i < 10; i++)
            {
                float a0 = i * Mathf.PI / 5f, a1 = a0 + Mathf.PI / 5f;
                var p0 = new Vector3(0, Mathf.Cos(a0), Mathf.Sin(a0)) * 0.44f; var p1 = new Vector3(0, Mathf.Cos(a1), Mathf.Sin(a1)) * 0.44f;
                var t = new Vector3(0.05f, 0, 0);
                k.Quad(p0 - t, p0 + t, p1 + t, p1 - t, Swatch.TimberDark, 0f, 1f, true);
                k.Quad(p0 + t, p0 * 0.8f + t, p1 * 0.8f + t, p1 + t, Swatch.Timber, 0f, 1f, true);
                if (i < 3) k.Beam(new Vector3(0, Mathf.Cos(a0 * 1.67f), Mathf.Sin(a0 * 1.67f)) * -0.4f, new Vector3(0, Mathf.Cos(a0 * 1.67f), Mathf.Sin(a0 * 1.67f)) * 0.4f, 0.045f, Swatch.Timber);
            }
            AddSpinner(s, new Vector3(0.9f, b + 0.78f, -0.42f), Vector3.zero, Vector3.right, 70f, "Belt wheel");
            // The ore chute down from the bin, on a bent, with ore in it.
            Slab(new Vector3(0.96f, b + 0.96f, 0.5f), new Vector3(0.96f, b + 0.96f, 0.82f), new Vector3(0.5f, b + 1.62f, 0.82f), new Vector3(0.5f, b + 1.62f, 0.5f), 0.04f, Swatch.Plank);
            for (int i = 0; i < 2; i++) body.Beam(new Vector3(0.98f, b + 1.02f, 0.5f + i * 0.32f), new Vector3(0.5f, b + 1.72f, 0.5f + i * 0.32f), 0.06f, Swatch.TimberDark);
            Post(0.9f, 0.5f, 0, b + 0.98f, 0.07f, Swatch.TimberDark);
            Post(0.9f, 0.82f, 0, b + 0.98f, 0.07f, Swatch.TimberDark);
            for (int i = 0; i < 3; i++) body.Blob(new Vector3(0.86f - i * 0.13f, b + 1.18f + i * 0.18f, 0.66f), Vector3.one * 0.09f, 5, 3, i == 1 ? Swatch.GoldFleck : Swatch.Rock, 0.2f, i);
            body.Blob(new Vector3(0.82f, 0.04f, 0.24f), new Vector3(0.22f, 0.22f, 0.26f), 7, 3, Swatch.Rock, 0.18f, 9);
            // The stack, the sluice with the pulp running out.
            StovePipe(s, new Vector3(-0.62f, b + 1.7f, 0.72f), 0.62f, true);
            body.Block(new Vector3(-0.1f, 0.02f, -0.82f), new Vector3(1.1f, 0.13f, 0.28f), Swatch.TimberDark, Swatch.Stone);
            for (int i = 0; i < 3; i++) body.Block(new Vector3(-0.46f + i * 0.36f, 0.14f, -0.82f), new Vector3(0.05f, 0.03f, 0.26f), Swatch.GoldFleck);
            doorX = float.NaN;
        }

        // A low adobe house under the side's board, with a long porch, a corral with steers at the trough, and
        // the wind pump over it all.
        static void Ranch(Spec s, Swatch team)
        {
            const float b = 0.08f, x0 = -0.84f, fz = 0.06f;
            body.Block(new Vector3(x0, 0, 0.46f), new Vector3(1.22f, b, 0.94f), Swatch.Stone);
            body.Block(new Vector3(x0, b, fz + 0.4f), new Vector3(1.12f, 0.6f, 0.8f), Swatch.Adobe);
            Roof(new Vector3(x0, b + 0.6f, fz + 0.4f), 1.12f, 0.8f, 0.36f, 0.12f, Swatch.Cedar, Swatch.Plank, true, Swatch.TimberDark, 14);
            Lean(x0 - 0.66f, x0 + 0.66f, -0.36f, b + 0.48f, fz, b + 0.6f, Swatch.Cedar);
            Valance(new Vector3(x0, b + 0.5f, -0.375f), 1.3f, 0.11f, 9, team);
            for (int i = 0; i < 3; i++) Post(x0 - 0.58f + i * 0.58f, -0.31f, 0, b + 0.5f, 0.055f, Swatch.Bark);
            Deck(x0, -0.16f, 1.26f, 0.38f, b, 6);
            Opening(x0 - 0.24f, b, fz, 0.28f, 0.46f, team, Swatch.Plank);
            Opening(x0 + 0.26f, b + 0.2f, fz, 0.26f, 0.2f, Swatch.Window, Swatch.Plank);
            StovePipe(s, new Vector3(-1.2f, b + 0.66f, 0.62f), 0.5f, true);
            CrestBoard(new Vector3(x0 + 0.1f, b + 0.62f, -0.3f), 0.5f, 0.24f, team);
            // The corral.
            Fence(new Vector3(-0.12f, 0, -0.86f), new Vector3(1.42f, 0, -0.86f), Swatch.Weathered, 0.36f);
            Fence(new Vector3(1.42f, 0, -0.86f), new Vector3(1.42f, 0, 0.9f), Swatch.Weathered, 0.36f);
            Fence(new Vector3(-0.12f, 0, -0.86f), new Vector3(-0.12f, 0, -0.1f), Swatch.Weathered, 0.36f);
            body.Beam(new Vector3(1.42f, 0.34f, 0.9f), new Vector3(0.5f, 0.34f, 0.9f), 0.04f, Swatch.Weathered);
            Trough(new Vector3(0.58f, 0, 0.3f), 0.62f, true);
            Steer(new Vector3(0.34f, 0, -0.3f), 34f, Swatch.Leather);
            Steer(new Vector3(1.04f, 0, -0.12f), -62f, Swatch.Canvas);
            Steer(new Vector3(0.84f, 0, -0.6f), 110f, Swatch.Horse);
            body.Blob(new Vector3(1.16f, 0, 0.62f), new Vector3(0.22f, 0.28f, 0.2f), 7, 3, Swatch.Hay, 0.08f, 3);
            // The wind pump.
            var wp = new Vector3(0.24f, 0, 0.66f);
            const float top = 1.95f;
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -0.2f : 0.2f, z = i < 2 ? -0.2f : 0.2f;
                body.Beam(wp + new Vector3(x, 0, z), wp + new Vector3(x * 0.28f, top, z * 0.28f), 0.045f, Swatch.Timber);
                body.Push(wp, i * 90f);
                body.Beam(new Vector3(-0.145f, 0.7f, -0.145f), new Vector3(0.145f, 0.7f, -0.145f), 0.03f, Swatch.Timber);
                body.Beam(new Vector3(-0.145f, 0.7f, -0.145f), new Vector3(0.095f, 1.35f, -0.095f), 0.025f, Swatch.Timber);
                body.Pop();
            }
            body.Block(wp + new Vector3(0, top, 0.02f), new Vector3(0.12f, 0.12f, 0.26f), Swatch.Iron);
            body.Beam(wp + new Vector3(0, top + 0.06f, 0.1f), wp + new Vector3(0.12f, top + 0.06f, 0.42f), 0.03f, Swatch.Iron);
            body.Push(wp + new Vector3(0.14f, top - 0.08f, 0.4f), 70f);
            body.Panel(Vector3.zero, 0.3f, 0.28f, team);
            body.Pop();
            var k = part.Clear();
            for (int i = 0; i < 10; i++)
            {
                k.Push(Matrix4x4.Rotate(Quaternion.Euler(0, 0, i * 36f)));
                k.Quad(new Vector3(-0.03f, 0.08f, 0.01f), new Vector3(-0.09f, 0.54f, 0.03f), new Vector3(0.09f, 0.54f, -0.03f), new Vector3(0.03f, 0.08f, -0.01f), i % 2 == 0 ? Swatch.Paint : Swatch.Weathered, 0f, 1f, true);
                k.Pop();
            }
            k.Block(new Vector3(0, -0.06f, -0.03f), new Vector3(0.12f, 0.12f, 0.06f), Swatch.Iron);
            AddSpinner(s, wp + new Vector3(0, top + 0.06f, -0.2f), Vector3.zero, Vector3.forward, 100f, "Ranch pump fan");
            doorX = x0 - 0.24f;
        }

        // A longhorn, standing.
        static void Steer(Vector3 at, float yaw, Swatch hide)
        {
            body.Push(at, yaw);
            for (int i = 0; i < 4; i++) body.Block(new Vector3(i % 2 == 0 ? -0.075f : 0.075f, 0, i < 2 ? -0.2f : 0.2f), new Vector3(0.055f, 0.2f, 0.06f), hide);
            body.Taper(new Vector3(0, 0.18f, 0), new Vector2(0.2f, 0.52f), new Vector2(0.16f, 0.5f), 0.22f, hide, hide);
            body.Block(new Vector3(0, 0.26f, 0.32f), new Vector3(0.12f, 0.15f, 0.2f), hide, Swatch.HorseDark);
            body.Beam(new Vector3(-0.03f, 0.39f, 0.31f), new Vector3(-0.22f, 0.46f, 0.34f), 0.03f, Swatch.Canvas);
            body.Beam(new Vector3(0.03f, 0.39f, 0.31f), new Vector3(0.22f, 0.46f, 0.34f), 0.03f, Swatch.Canvas);
            body.Pop();
        }

        // A corner of sharpened logs with a lookout's floor in its angle, a ladder up, sandbags to fire over, a lantern on a
        // tall arm.
        static void Picket(Spec s, Swatch team)
        {
            for (int i = 0; i < 9; i++)
            {
                // Five along the back, four down the right side.
                var at = i < 5 ? new Vector3(-0.42f + i * 0.205f, 0, 0.42f) : new Vector3(0.42f, 0, 0.215f - (i - 5) * 0.205f);
                float tall = 1.46f + 0.16f * Noise.Hash(i, 3, 7) - (i >= 7 ? (i - 6) * 0.2f : 0f) - (i == 0 ? 0.3f : 0f);
                body.Cylinder(at, 0.105f, 0.1f, tall, 6, i % 3 == 1 ? Swatch.Timber : Swatch.Bark, Swatch.Plank, false, i * 23f);
                body.Cylinder(at + Vector3.up * tall, 0.1f, 0f, 0.2f, 6, Swatch.Plank, Swatch.Plank, false, i * 23f);
            }
            body.Beam(new Vector3(-0.5f, 0.6f, 0.3f), new Vector3(0.36f, 0.6f, 0.3f), 0.06f, Swatch.TimberDark);
            // The floor and its front wall of sandbags.
            body.Block(new Vector3(0.0f, 0.78f, 0.04f), new Vector3(0.74f, 0.07f, 0.64f), Swatch.TimberDark, Swatch.Plank, true);
            Post(-0.33f, -0.24f, 0, 0.8f, 0.08f, Swatch.Timber);
            Post(0.2f, -0.24f, 0, 0.8f, 0.08f, Swatch.Timber);
            body.Beam(new Vector3(-0.33f, 0.14f, -0.24f), new Vector3(0.2f, 0.7f, -0.24f), 0.05f, Swatch.TimberDark);
            for (int i = 0; i < 3; i++) body.Block(new Vector3(-0.02f + i * 0.17f, 0.85f, -0.22f), new Vector3(0.2f, 0.12f, 0.15f), i == 1 ? Swatch.Hay : Swatch.Canvas);
            for (int i = 0; i < 2; i++) body.Block(new Vector3(0.07f + i * 0.17f, 0.97f, -0.22f), new Vector3(0.2f, 0.11f, 0.14f), i == 1 ? Swatch.Hay : Swatch.Canvas);
            Valance(new Vector3(0.0f, 0.81f, -0.31f), 0.74f, 0.2f, 4, team);
            Ladder(new Vector3(-0.28f, 0, -0.56f), new Vector3(-0.28f, 0.98f, -0.26f), 0.2f, 4);
            // The lantern's arm, and the pennant.
            body.Beam(new Vector3(-0.4f, 0, 0.26f), new Vector3(-0.4f, 2.0f, 0.26f), 0.075f, Swatch.TimberDark);
            body.Beam(new Vector3(-0.4f, 1.94f, 0.3f), new Vector3(-0.4f, 1.94f, -0.24f), 0.05f, Swatch.TimberDark);
            body.Beam(new Vector3(-0.4f, 1.6f, 0.24f), new Vector3(-0.4f, 1.92f, -0.06f), 0.035f, Swatch.TimberDark);
            body.Push(new Vector3(-0.4f, 1.6f, -0.2f), 0f, 1.7f);
            LampBox(Vector3.zero);
            body.Pop();
            lit.Block(new Vector3(-0.4f, 1.63f, -0.2f), new Vector3(0.15f, 0.19f, 0.15f), Swatch.Hay);
            FlagPole(s, new Vector3(0.42f, 1.6f, 0.42f), 0.72f);
            doorX = float.NaN;
        }

        // Three open stalls under one long roof, saddles on the rail in front, hay on the loft, and over it all a signboard
        // a rider can read from a mile off.
        static void RelayStation(Spec s, Swatch team)
        {
            const float fz = 0.0f;
            body.Block(new Vector3(0, 0, 0.5f), new Vector3(1.9f, 0.05f, 0.96f), Swatch.Hay, Swatch.Hay);
            body.Block(new Vector3(0, 0, 0.9f), new Vector3(1.84f, 0.98f, 0.07f), Swatch.TimberDark);
            for (int i = 0; i < 4; i++)
            {
                float x = -0.9f + i * 0.6f;
                body.Block(new Vector3(x, 0, 0.5f), new Vector3(0.06f, i % 3 == 0 ? 0.86f : 0.5f, 0.8f), Swatch.Timber);
                Post(x, fz, 0, 0.92f, 0.1f, Swatch.TimberDark);
                if (i == 3) continue;
                // Half doors: two shut, the middle one standing open with nobody home.
                if (i == 1) { body.Push(new Vector3(x + 0.06f, 0.06f, fz - 0.04f), 70f); body.Block(new Vector3(0.22f, 0, 0), new Vector3(0.44f, 0.36f, 0.04f), Swatch.Plank); body.Pop(); }
                else
                {
                    body.Block(new Vector3(x + 0.3f, 0.06f, fz - 0.03f), new Vector3(0.48f, 0.36f, 0.04f), Swatch.Plank);
                    body.Block(new Vector3(x + 0.3f, 0.35f, fz - 0.05f), new Vector3(0.5f, 0.08f, 0.04f), team);
                    body.Beam(new Vector3(x + 0.09f, 0.1f, fz - 0.06f), new Vector3(x + 0.51f, 0.34f, fz - 0.06f), 0.04f, Swatch.TimberDark);
                }
            }
            Slab(new Vector3(-1.04f, 0.94f, -0.1f), new Vector3(1.04f, 0.94f, -0.1f), new Vector3(1.04f, 1.2f, 1.0f), new Vector3(-1.04f, 1.2f, 1.0f), 0.06f, Swatch.Shingle);
            for (int i = 0; i < 4; i++) body.Block(new Vector3(-0.7f + i * 0.46f, 1.0f + (i % 2) * 0.1f, 0.0f + (i % 2) * 0.4f), new Vector3(0.22f, 0.07f, 0.34f), i % 2 == 0 ? Swatch.Plank : Swatch.TimberDark);
            // Horses look out of the two shut stalls.
            StallHorse(new Vector3(-0.6f, 0, -0.06f), Swatch.Horse);
            StallHorse(new Vector3(0.6f, 0, -0.06f), Swatch.Duster);
            // The signboard on two tall poles: the side's board, a horseshoe over it.
            for (int i = -1; i <= 1; i += 2) body.Beam(new Vector3(i * 0.62f, 0, 0.2f), new Vector3(i * 0.62f, 2.02f, 0.2f), 0.085f, Swatch.Bark);
            body.Block(new Vector3(0, 1.42f, 0.14f), new Vector3(1.5f, 0.5f, 0.05f), Swatch.Paint);
            body.Block(new Vector3(0, 1.92f, 0.14f), new Vector3(1.6f, 0.07f, 0.12f), Swatch.TimberDark);
            body.Block(new Vector3(0, 1.38f, 0.14f), new Vector3(1.6f, 0.06f, 0.09f), Swatch.TimberDark);
            body.Block(new Vector3(-0.54f, 1.47f, 0.1f), new Vector3(0.3f, 0.4f, 0.03f), team);
            body.Block(new Vector3(0.54f, 1.47f, 0.1f), new Vector3(0.3f, 0.4f, 0.03f), team);
            Crest(new Vector3(-0.54f, 1.67f, 0.08f), 0.11f, Swatch.Canvas);
            Crest(new Vector3(0.54f, 1.67f, 0.08f), 0.11f, Swatch.Canvas);
            for (int i = 0; i < 6; i++)
            {
                float a0 = (-50f + i * 46.7f) * Mathf.Deg2Rad, a1 = a0 + 46.7f * Mathf.Deg2Rad;
                var c = new Vector3(0, 1.66f, 0.1f);
                body.Beam(c + new Vector3(Mathf.Cos(a0) * 0.14f, Mathf.Sin(a0) * 0.16f, 0), c + new Vector3(Mathf.Cos(a1) * 0.14f, Mathf.Sin(a1) * 0.16f, 0), 0.055f, Swatch.Iron);
            }
            // The rail, with three saddles ready, the trough, hay.
            HitchRail(-0.78f, 0.44f, -0.66f);
            for (int i = 0; i < 3; i++)
            {
                var at = new Vector3(-0.56f + i * 0.4f, 0.42f, -0.66f);
                body.Taper(at + new Vector3(0, -0.14f, 0), new Vector2(0.24f, 0.28f), new Vector2(0.2f, 0.1f), 0.18f, i == 1 ? team : Swatch.Canvas, Swatch.Leather);
                body.Block(at + new Vector3(0, 0.03f, 0), new Vector3(0.18f, 0.06f, 0.2f), Swatch.Leather);
                body.Block(at + new Vector3(-0.08f, 0.08f, 0), new Vector3(0.04f, 0.07f, 0.16f), Swatch.Leather);
                body.Block(at + new Vector3(0.08f, 0.08f, 0), new Vector3(0.04f, 0.09f, 0.04f), Swatch.TimberDark);
            }
            Trough(new Vector3(0.78f, 0, -0.56f), 0.6f, false);
            LampBox(new Vector3(-0.9f, 0.6f, -0.1f));
            doorX = 0f;
        }

        // The head and neck of a horse over a half door.
        static void StallHorse(Vector3 at, Swatch coat)
        {
            body.Beam(at + new Vector3(0, 0.3f, 0.1f), at + new Vector3(0, 0.66f, -0.14f), 0.15f, coat);
            body.Push(Matrix4x4.TRS(at + new Vector3(0, 0.7f, -0.12f), Quaternion.Euler(-125f, 0, 0), Vector3.one));
            body.Taper(Vector3.zero, new Vector2(0.13f, 0.15f), new Vector2(0.09f, 0.09f), 0.28f, coat, Swatch.HorseDark);
            body.Pop();
            for (int i = -1; i <= 1; i += 2) body.Block(at + new Vector3(i * 0.045f, 0.72f, -0.1f), new Vector3(0.03f, 0.09f, 0.03f), coat);
            body.Block(at + new Vector3(0, 0.5f, -0.22f), new Vector3(0.055f, 0.16f, 0.02f), Swatch.Canvas);
        }

        // A tall timber headframe raked back against the pull of the cable, its wheel at the top, over a planked collar;
        // rails run out from it past an ore cart, a heap of spoil beside.
        static void DeepShaft(Spec s, Swatch team)
        {
            const float top = 2.46f;
            // The collar and the black mouth of the shaft.
            body.Block(new Vector3(-0.1f, 0, 0.02f), new Vector3(1.08f, 0.22f, 0.96f), Swatch.TimberDark, Swatch.Plank);
            body.Block(new Vector3(-0.1f, 0.215f, 0.02f), new Vector3(0.6f, 0.015f, 0.5f), Swatch.FeltBlack);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                float x = -0.1f + sx * 0.42f, xt = -0.1f + sx * 0.2f;
                body.Beam(new Vector3(x, 0.1f, -0.34f), new Vector3(xt, top, -0.14f), 0.105f, Swatch.Timber);
                body.Beam(new Vector3(x, 0.1f, 0.36f), new Vector3(xt, top, 0.12f), 0.105f, Swatch.Timber);
                // The back legs, well out behind.
                body.Beam(new Vector3(x * 1.1f, 0f, 0.98f), new Vector3(xt, top - 0.12f, 0.16f), 0.1f, Swatch.TimberDark);
                body.Beam(new Vector3(Mathf.Lerp(x, xt, 0.4f), 1.04f, -0.26f), new Vector3(Mathf.Lerp(x, xt, 0.4f), 1.04f, 0.6f), 0.06f, Swatch.TimberDark);
                body.Beam(new Vector3(Mathf.Lerp(x, xt, 0.05f), 0.24f, -0.34f), new Vector3(Mathf.Lerp(-0.1f - sx * 0.42f, -0.1f - sx * 0.2f, 0.4f), 1.04f, -0.26f), 0.05f, Swatch.TimberDark);
                body.Beam(new Vector3(Mathf.Lerp(x, xt, 0.4f), 1.04f, -0.26f), new Vector3(Mathf.Lerp(-0.1f - sx * 0.42f, -0.1f - sx * 0.2f, 0.75f), 1.84f, -0.2f), 0.045f, Swatch.TimberDark);
            }
            body.Beam(new Vector3(-0.5f, 1.04f, -0.27f), new Vector3(0.3f, 1.04f, -0.27f), 0.07f, Swatch.TimberDark);
            body.Beam(new Vector3(-0.42f, 1.84f, -0.2f), new Vector3(0.22f, 1.84f, -0.2f), 0.07f, Swatch.TimberDark);
            // The head: a deck, the wheel between its bearings.
            body.Block(new Vector3(-0.1f, top, 0f), new Vector3(0.66f, 0.07f, 0.56f), Swatch.TimberDark, Swatch.Plank, true);
            for (int i = -1; i <= 1; i += 2) Post(-0.1f, -0.02f + i * 0.13f, top, top + 0.42f, 0.08f, Swatch.TimberDark);
            var k = part.Clear();
            for (int i = 0; i < 12; i++)
            {
                float a0 = i * Mathf.PI / 6f, a1 = a0 + Mathf.PI / 6f;
                var p0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0) * 0.44f; var p1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0) * 0.44f;
                var t = new Vector3(0, 0, -0.04f);
                k.Quad(p0 - t, p0 + t, p1 + t, p1 - t, Swatch.Iron, 0f, 1f, true);
                k.Quad(p0 + t, p0 * 0.82f + t, p1 * 0.82f + t, p1 + t, Swatch.Iron, 0f, 1f, true);
                if (i < 3) k.Beam(new Vector3(Mathf.Cos(a0 * 2f), Mathf.Sin(a0 * 2f), 0) * -0.42f, new Vector3(Mathf.Cos(a0 * 2f), Mathf.Sin(a0 * 2f), 0) * 0.42f, 0.04f, Swatch.Brass);
            }
            AddSpinner(s, new Vector3(-0.1f, top + 0.4f, -0.02f), Vector3.zero, Vector3.forward, 80f, "Headframe wheel");
            body.Beam(new Vector3(0.32f, top + 0.3f, -0.02f), new Vector3(0.1f, 0.2f, 0.02f), 0.022f, Swatch.Iron);
            body.Beam(new Vector3(-0.5f, top + 0.3f, -0.02f), new Vector3(-0.8f, 0.7f, 0.3f), 0.022f, Swatch.Iron);
            Valance(new Vector3(-0.1f, top + 0.05f, -0.3f), 0.68f, 0.17f, 5, team);
            CrestBoard(new Vector3(-0.1f, 1.1f, -0.32f), 0.46f, 0.3f, team);
            // The rails, the cart heaped with ore.
            for (int sx = -1; sx <= 1; sx += 2) body.Beam(new Vector3(-0.1f + sx * 0.14f, 0.05f, -0.46f), new Vector3(-0.1f + sx * 0.14f, 0.05f, -1.06f), 0.035f, Swatch.Iron);
            for (int i = 0; i < 4; i++) body.Block(new Vector3(-0.1f, 0, -0.54f - i * 0.15f), new Vector3(0.44f, 0.03f, 0.07f), Swatch.TimberDark);
            for (int i = 0; i < 4; i++) CartWheel(new Vector3(-0.1f + (i % 2 == 0 ? -0.15f : 0.15f), 0.14f, i < 2 ? -0.88f : -0.64f), 0.08f, Quaternion.Euler(0, 90, 0));
            body.Taper(new Vector3(-0.1f, 0.14f, -0.76f), new Vector2(0.26f, 0.36f), new Vector2(0.4f, 0.5f), 0.26f, Swatch.Iron, Swatch.RockDark);
            for (int i = 0; i < 4; i++) body.Blob(new Vector3(-0.2f + (i % 2) * 0.18f, 0.42f, -0.86f + (i / 2) * 0.2f), Vector3.one * 0.1f, 5, 3, i == 1 ? Swatch.GoldFleck : Swatch.Rock, 0.2f, i);
            // Spoil on the right, a windlass house no bigger than a privy on the left.
            body.Blob(new Vector3(0.7f, -0.06f, -0.1f), new Vector3(0.36f, 0.48f, 0.5f), 8, 4, Swatch.RockDark, 0.12f, 41);
            body.Blob(new Vector3(0.78f, -0.05f, 0.54f), new Vector3(0.28f, 0.32f, 0.34f), 7, 3, Swatch.Rock, 0.16f, 12);
            body.Beam(new Vector3(0.36f, 0.24f, 0.02f), new Vector3(0.7f, 0.46f, -0.06f), 0.1f, Swatch.Plank);
            body.Block(new Vector3(-0.8f, 0, 0.3f), new Vector3(0.36f, 0.62f, 0.5f), Swatch.Weathered);
            Slab(new Vector3(-1.04f, 0.6f, -0.02f), new Vector3(-0.56f, 0.76f, -0.02f), new Vector3(-0.56f, 0.76f, 0.62f), new Vector3(-1.04f, 0.6f, 0.62f), 0.05f, Swatch.Cedar);
            Opening(-0.8f, 0.02f, 0.05f, 0.2f, 0.44f, team, Swatch.Plank);
            StovePipe(s, new Vector3(-0.86f, 0.66f, 0.46f), 0.4f, true);
            LampBox(new Vector3(-0.5f, 0.24f, -0.4f));
            doorX = -0.1f;
        }

        // ---------------------------------------------------------------- sites with nothing left

        // The mine camp given up: the adit nailed shut under grey rock, the tipple fallen in, its cart tipped over.
        static void MineSpent(Swatch team)
        {
            body.Blob(new Vector3(0.36f, -0.1f, 0.5f), new Vector3(0.6f, 0.74f, 0.46f), 8, 5, Swatch.RockDark, 0.16f, 41);
            body.Blob(new Vector3(-0.2f, -0.08f, 0.72f), new Vector3(0.42f, 0.36f, 0.26f), 7, 4, Swatch.Rock, 0.16f, 12);
            body.Block(new Vector3(0.36f, 0, -0.04f), new Vector3(0.56f, 0.6f, 0.16f), Swatch.FeltBlack, Swatch.Weathered);
            for (int sx = -1; sx <= 1; sx += 2) Post(0.36f + sx * 0.3f, -0.16f, 0, 0.64f, 0.1f, Swatch.Weathered);
            body.Beam(new Vector3(-0.06f, 0.62f, -0.17f), new Vector3(0.78f, 0.7f, -0.17f), 0.11f, Swatch.Weathered);
            for (int i = 0; i < 3; i++) body.Beam(new Vector3(0.02f, 0.14f + i * 0.17f, -0.23f), new Vector3(0.7f, 0.2f + i * 0.17f - (i % 2) * 0.12f, -0.23f), 0.07f, i == 1 ? Swatch.Plank : Swatch.Weathered);
            body.Beam(new Vector3(0.06f, 0.08f, -0.27f), new Vector3(0.66f, 0.58f, -0.27f), 0.08f, Swatch.Weathered);
            body.Beam(new Vector3(0.66f, 0.08f, -0.27f), new Vector3(0.06f, 0.58f, -0.27f), 0.08f, Swatch.Plank);
            // The tipple: two legs still up, the hopper on the ground.
            body.Beam(new Vector3(-0.86f, 0, 0.06f), new Vector3(-0.8f, 1.02f, 0.02f), 0.075f, Swatch.Weathered);
            body.Beam(new Vector3(-0.34f, 0, 0.06f), new Vector3(-0.46f, 0.7f, 0.04f), 0.075f, Swatch.Weathered);
            body.Beam(new Vector3(-0.84f, 0.9f, 0.04f), new Vector3(-0.3f, 0.3f, -0.1f), 0.05f, Swatch.Weathered);
            body.Push(Matrix4x4.TRS(new Vector3(-0.56f, 0.1f, -0.34f), Quaternion.Euler(8f, 14f, 24f), Vector3.one));
            body.Taper(Vector3.zero, new Vector2(0.42f, 0.42f), new Vector2(0.64f, 0.62f), 0.34f, Swatch.Weathered, Swatch.FeltBlack);
            body.Pop();
            // The side's board, hanging by one nail.
            body.Push(Matrix4x4.TRS(new Vector3(-0.66f, 0.66f, 0f), Quaternion.Euler(0, 0, -24f), Vector3.one));
            CrestBoard(Vector3.zero, 0.36f, 0.22f, team);
            body.Pop();
            // Rails that stop short, the cart on its side, a little dead rock.
            for (int sx = -1; sx <= 1; sx += 2) body.Beam(new Vector3(0.36f + sx * 0.12f, 0.035f, -0.3f), new Vector3(0.36f + sx * 0.12f, 0.035f, -0.62f - sx * 0.1f), 0.03f, Swatch.Iron);
            for (int i = 0; i < 2; i++) body.Block(new Vector3(0.36f, 0, -0.4f - i * 0.17f), new Vector3(0.38f, 0.02f, 0.06f), Swatch.Weathered);
            body.Push(Matrix4x4.TRS(new Vector3(0.74f, 0.16f, -0.72f), Quaternion.Euler(0, 24f, 84f), Vector3.one));
            body.Taper(Vector3.zero, new Vector2(0.24f, 0.3f), new Vector2(0.34f, 0.42f), 0.24f, Swatch.Iron, Swatch.FeltBlack);
            body.Pop();
            CartWheel(new Vector3(0.86f, 0.2f, -0.92f), 0.09f, Quaternion.Euler(0, 24f, 0));
            for (int i = 0; i < 4; i++) body.Blob(new Vector3(0.28f + i * 0.1f, 0.03f, -0.84f + (i % 2) * 0.12f), Vector3.one * (0.07f + 0.02f * (i % 2)), 5, 3, Swatch.RockDark, 0.2f, i);
            doorX = float.NaN;
        }

        // The lumber camp with no tree left: a field of stumps, the tent half struck, the spar cut down to a post.
        static void LumberSpent(Swatch team)
        {
            for (int i = 0; i < 9; i++)
            {
                float x = -0.12f + (i % 3) * 0.42f + 0.16f * (Noise.Hash(i, 1, 9) - 0.5f), z = -0.74f + (i / 3) * 0.56f + 0.2f * (Noise.Hash(i, 2, 9) - 0.5f);
                float r = 0.1f + 0.06f * Noise.Hash(i, 3, 9), tall = 0.1f + 0.12f * Noise.Hash(i, 4, 9);
                body.Cylinder(new Vector3(x, 0, z), r * 1.3f, r, tall, 7, Swatch.Bark, Swatch.Plank, true, i * 31f);
                body.Cylinder(new Vector3(x, 0, z), r * 1.7f, r * 1.1f, tall * 0.3f, 5, Swatch.Bark, Swatch.Bark, false, i * 50f);
            }
            // The tent: the frame bare at the front, the canvas slid back.
            body.Gable(new Vector3(-0.56f, 0.04f, 0.62f), 0.74f, 0.5f, 0.62f, 0.03f, Swatch.Canvas, Swatch.Canvas, false);
            for (int sx = -1; sx <= 1; sx += 2) body.Beam(new Vector3(-0.56f + sx * 0.42f, 0, -0.06f), new Vector3(-0.56f - sx * 0.06f, 0.78f, -0.06f), 0.045f, Swatch.Weathered);
            body.Beam(new Vector3(-0.56f, 0.7f, -0.12f), new Vector3(-0.56f, 0.7f, 0.94f), 0.045f, Swatch.Weathered);
            Banner(new Vector3(-0.56f, 0.69f, -0.1f), 0.24f, 0.5f, team);
            body.Cylinder(new Vector3(0.26f, 0, 0.84f), 0.1f, 0.08f, 0.94f, 7, Swatch.Bark, Swatch.Plank);
            body.Push(Matrix4x4.TRS(new Vector3(0.34f, 0.07f, 0.86f), Quaternion.Euler(0, 14f, -88f), Vector3.one));
            body.Cylinder(Vector3.zero, 0.07f, 0.05f, 0.6f, 7, Swatch.Bark, Swatch.Plank);
            body.Pop();
            // One log nobody came for, an axe in a stump, chips.
            body.Push(Matrix4x4.TRS(new Vector3(-0.96f, 0.09f, -0.5f), Quaternion.Euler(0, 12f, -90f), Vector3.one));
            body.Cylinder(Vector3.zero, 0.1f, 0.09f, 0.66f, 8, Swatch.Weathered, Swatch.Plank);
            body.Pop();
            body.Beam(new Vector3(-0.08f, 0.16f, -0.7f), new Vector3(0.1f, 0.44f, -0.74f), 0.03f, Swatch.Plank);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 2.4f;
                body.Push(new Vector3(0.26f + Mathf.Cos(a) * 0.5f, 0.012f, -0.16f + Mathf.Sin(a) * 0.5f), i * 47f);
                body.Block(Vector3.zero, new Vector3(0.16f, 0.015f, 0.05f), i % 2 == 0 ? Swatch.Plank : Swatch.Hay);
                body.Pop();
            }
            doorX = float.NaN;
        }

        // The homestead when the wild food is gone: the plot is all ploughed land, long furrows with green only coming up,
        // a tool shed, a plough, a scarecrow in the side's shirt.
        static void HomesteadField(Spec s, Swatch team)
        {
            body.Block(Vector3.zero, new Vector3(1.92f, 0.04f, 1.92f), Swatch.Soil, Swatch.Soil);
            for (int i = 0; i < 7; i++)
            {
                float z = -0.8f + i * 0.21f;
                body.Taper(new Vector3(0, 0.04f, z), new Vector2(1.84f, 0.15f), new Vector2(1.8f, 0.05f), 0.06f, Swatch.Furrow, Swatch.Soil);
                for (int j = 0; j < 6; j++)
                {
                    // Sown unevenly: gaps, and the rows nearest the shed further on.
                    if (Noise.Hash(i, j, 21) < 0.2f) continue;
                    var at = new Vector3(-0.78f + j * 0.31f + 0.08f * Noise.Hash(i, j, 5), 0.09f, z);
                    float tall = 0.09f + i * 0.018f;
                    body.Taper(at, new Vector2(0.05f, 0.05f), new Vector2(0.13f, 0.1f), tall, Swatch.Crop, i > 3 ? Swatch.Hay : Swatch.PineLight);
                }
            }
            // The shed across the back left corner.
            body.Block(new Vector3(-0.6f, 0, 0.74f), new Vector3(0.62f, 0.56f, 0.42f), Swatch.Timber);
            Lean(-0.98f, -0.22f, 0.44f, 0.56f, 0.98f, 0.8f, Swatch.Hay);
            Opening(-0.6f, 0.03f, 0.53f, 0.26f, 0.42f, team, Swatch.Plank);
            // The scarecrow.
            var c = new Vector3(0.42f, 0, 0.16f);
            body.Beam(c, c + Vector3.up * 0.8f, 0.04f, Swatch.TimberDark);
            body.Beam(c + new Vector3(-0.26f, 0.6f, 0), c + new Vector3(0.26f, 0.6f, 0), 0.07f, team);
            body.Taper(c + Vector3.up * 0.34f, new Vector2(0.22f, 0.1f), new Vector2(0.24f, 0.12f), 0.32f, team, team);
            body.Blob(c + Vector3.up * 0.75f, Vector3.one * 0.085f, 6, 3, Swatch.Canvas);
            body.Cylinder(c + Vector3.up * 0.81f, 0.17f, 0.17f, 0.02f, 8, Swatch.Hay, Swatch.Hay);
            body.Cylinder(c + Vector3.up * 0.83f, 0.08f, 0.05f, 0.08f, 6, Swatch.Hay, Swatch.Hay);
            // The plough at the end of its furrow.
            body.Beam(new Vector3(0.36f, 0.2f, 0.78f), new Vector3(0.86f, 0.24f, 0.78f), 0.055f, Swatch.Timber);
            body.Beam(new Vector3(0.44f, 0.2f, 0.72f), new Vector3(0.22f, 0.46f, 0.66f), 0.04f, Swatch.Timber);
            body.Beam(new Vector3(0.44f, 0.2f, 0.84f), new Vector3(0.22f, 0.46f, 0.9f), 0.04f, Swatch.Timber);
            body.Taper(new Vector3(0.48f, 0.04f, 0.78f), new Vector2(0.06f, 0.16f), new Vector2(0.2f, 0.05f), 0.18f, Swatch.Iron, Swatch.Iron);
            CartWheel(new Vector3(0.82f, 0.14f, 0.73f), 0.12f, Quaternion.identity);
            FlagPole(s, new Vector3(-0.92f, 0, 0.5f), 1.3f);
            doorX = float.NaN;
        }

        /// <summary>What is left on open ground where a vein or a herd is used up: a boarded hole in grey rock, or dry stubble.
        /// Added to the map's one mesh of sites (<see cref="LandView"/>).</summary>
        public static void SpentSite(MeshKit k, Vector3 at, bool gold, int seed)
        {
            k.Push(at, gold ? -20f + seed * 37 % 40 : seed * 53 % 60);
            if (gold)
            {
                k.Blob(new Vector3(0.1f, -0.06f, 0.42f), new Vector3(0.74f, 0.6f, 0.46f), 7, 4, Swatch.RockDark, 0.2f, seed);
                k.Blob(new Vector3(-0.62f, -0.06f, 0.2f), new Vector3(0.34f, 0.3f, 0.32f), 6, 3, Swatch.Rock, 0.2f, seed + 3);
                k.Block(new Vector3(0.1f, 0, -0.04f), new Vector3(0.54f, 0.46f, 0.14f), Swatch.FeltBlack, Swatch.Weathered);
                for (int i = -1; i <= 1; i += 2)
                {
                    k.Beam(new Vector3(0.1f + i * 0.3f, 0, -0.12f), new Vector3(0.1f + i * 0.27f, 0.56f, -0.12f), 0.09f, Swatch.Weathered);
                    k.Beam(new Vector3(0.1f - i * 0.28f, 0.08f, -0.2f), new Vector3(0.1f + i * 0.28f, 0.46f, -0.2f), 0.075f, i > 0 ? Swatch.Plank : Swatch.Weathered);
                }
                k.Beam(new Vector3(-0.3f, 0.54f, -0.13f), new Vector3(0.5f, 0.6f, -0.13f), 0.1f, Swatch.Weathered);
                for (int i = 0; i < 3; i++) k.Blob(new Vector3(-0.3f + i * 0.34f, 0.02f, -0.5f - (i % 2) * 0.14f), Vector3.one * 0.1f, 5, 3, Swatch.RockDark, 0.2f, seed + i);
            }
            else
                for (int i = 0; i < 12; i++)
                {
                    float a = i * 2.4f, r = 0.3f * Mathf.Sqrt(i);
                    var c = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                    for (int b = 0; b < 3; b++)
                    {
                        float t = b * 2.1f + i;
                        var foot = c + new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t)) * 0.05f;
                        k.Beam(foot, foot + new Vector3(Mathf.Cos(t) * 0.1f, 0.14f + 0.05f * b, Mathf.Sin(t) * 0.1f), 0.022f, i % 3 == 0 ? Swatch.Weathered : Swatch.Tuft);
                    }
                }
            k.Pop();
        }
    }
}
