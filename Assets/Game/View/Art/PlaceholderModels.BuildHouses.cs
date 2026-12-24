using UnityEngine;

namespace AgeOfVillages.View
{
    // The buildings the build board opens, each with an outline of its own (they borrowed other buildings' models before).
    public static partial class PlaceholderModels
    {
        /// <summary>Builds one of them; false for any other id.</summary>
        static bool BuildHouse(Spec s, string id, Swatch team, ref float h)
        {
            switch (id)
            {
                case "wagonworks": WagonWorks(s, team); h = 2.1f; return true;
                case "gunworks": GunWorks(s, team); h = 2.1f; return true;
                case "foundry": Foundry(s, team); h = 2.7f; return true;
                case "hawkhouse": HawkHouse(s, team); h = 3.0f; return true;
                case "cartridgeworks": CartridgeWorks(s, team); h = 2.0f; return true;
                case "church": Church(s, team); h = 3.4f; return true;
                case "tonicshop": TonicShop(s, team); h = 2.3f; return true;
                case "skydock": SkyDock(s, team); h = 3.3f; return true;
                default: return false;
            }
        }

        /// <summary>Whether a building of the core game has a model of its own, whatever look the data lends it.</summary>
        public static bool HasOwnModel(string id)
        {
            switch (id)
            {
                case "wagonworks": case "gunworks": case "foundry": case "hawkhouse": case "cartridgeworks": case "church": case "tonicshop": case "skydock": return true;
                default: return false;
            }
        }

        // The Wagon Works: a wide shed open to the street, a wagon box up on trestles in its mouth, a great wheel over it.
        static void WagonWorks(Spec s, Swatch team)
        {
            Foundation(1.9f, 1.8f);
            const float b = 0.1f, fz = -0.42f, wall = 1.0f;
            body.Block(new Vector3(0, b, 0.78f), new Vector3(1.7f, wall, 0.1f), Swatch.Ochre);
            for (int e = -1; e <= 1; e += 2)
            {
                body.Block(new Vector3(e * 0.8f, b, 0.18f), new Vector3(0.1f, wall, 1.2f), Swatch.Ochre);
                Post(e * 0.8f, fz, b, b + wall, 0.12f, Swatch.TimberDark);
                body.Block(new Vector3(e * 0.62f, b, fz - 0.03f), new Vector3(0.26f, 0.86f, 0.05f), Swatch.Timber); // the doors, folded back
            }
            body.Block(new Vector3(0, b + wall - 0.12f, fz), new Vector3(1.72f, 0.14f, 0.12f), Swatch.TimberDark);
            body.Block(new Vector3(0, b, 0.7f), new Vector3(1.5f, wall, 0.02f), Swatch.FeltBlack);
            Roof(new Vector3(0, b + wall, 0.18f), 1.7f, 1.2f, 0.66f, 0.12f, Swatch.Shingle, Swatch.Ochre, false, Swatch.TimberDark, 51);
            CartWheel(new Vector3(0, b + wall + 0.3f, fz - 0.12f), 0.3f, Quaternion.identity);
            Crest(new Vector3(0, b + wall + 0.3f, fz - 0.15f), 0.11f, team);
            // The wagon being built: its bed on trestles, one wheel on, hoops waiting for their canvas.
            body.Block(new Vector3(0.02f, 0.4f, -0.5f), new Vector3(0.62f, 0.2f, 0.9f), Swatch.Plank, Swatch.TimberDark);
            for (int i = 0; i < 2; i++) for (int e = -1; e <= 1; e += 2) body.Beam(new Vector3(e * 0.26f, 0f, -0.78f + i * 0.56f), new Vector3(e * 0.16f, 0.42f, -0.78f + i * 0.56f), 0.05f, Swatch.Timber);
            CartWheel(new Vector3(0.38f, 0.3f, -0.76f), 0.24f, Quaternion.Euler(0f, 90f, 0f));
            for (int i = 0; i < 3; i++)
            {
                float z = -0.86f + i * 0.34f;
                Tube(v => new Vector3(0.02f - 0.3f * Mathf.Cos(v * Mathf.PI), 0.58f + 0.36f * Mathf.Sin(v * Mathf.PI), z), 0.018f, 0.018f, Swatch.Canvas);
            }
            CartWheel(new Vector3(-0.78f, 0.27f, -0.62f), 0.26f, Quaternion.Euler(16f, 24f, 0f));
            CartWheel(new Vector3(-0.68f, 0.27f, -0.74f), 0.26f, Quaternion.Euler(18f, 24f, 0f));
            WoodPile(new Vector3(0.78f, 0f, -0.7f), 0.3f, 3);
            LampBox(new Vector3(0.8f, b + 0.6f, fz - 0.12f));
            FlagPole(s, new Vector3(0.7f, b + wall, 0.7f), 0.95f);
        }

        // The Gun Carriage Works: a long low shop behind, a timber gantry before it with a many-barrelled gun on its hook.
        static void GunWorks(Spec s, Swatch team)
        {
            Foundation(1.9f, 1.8f);
            const float b = 0.1f, fz = 0.12f;
            body.Block(new Vector3(0, b, 0.48f), new Vector3(1.72f, 0.9f, 0.74f), Swatch.Weathered);
            Frame(new Vector3(0, b, 0.48f), 1.72f, 0.9f, 0.74f, Swatch.TimberDark);
            Roof(new Vector3(0, b + 0.9f, 0.48f), 1.72f, 0.74f, 0.46f, 0.12f, Swatch.Tin, Swatch.Weathered, true, Swatch.TimberDark, 52);
            Opening(-0.5f, b, fz, 0.46f, 0.66f, team, Swatch.TimberDark);
            Opening(0.12f, b + 0.3f, fz, 0.34f, 0.32f);
            Opening(0.6f, b + 0.3f, fz, 0.34f, 0.32f);
            // The gantry.
            for (int e = -1; e <= 1; e += 2)
            {
                body.Beam(new Vector3(e * 0.86f, 0f, -0.86f), new Vector3(e * 0.78f, 1.62f, -0.52f), 0.09f, Swatch.TimberDark);
                body.Beam(new Vector3(e * 0.86f, 0f, -0.16f), new Vector3(e * 0.78f, 1.62f, -0.5f), 0.09f, Swatch.TimberDark);
                body.Beam(new Vector3(e * 0.85f, 0.7f, -0.72f), new Vector3(e * 0.85f, 0.7f, -0.3f), 0.06f, Swatch.Timber);
            }
            body.Beam(new Vector3(-0.95f, 1.64f, -0.51f), new Vector3(0.95f, 1.64f, -0.51f), 0.13f, Swatch.Timber);
            body.Block(new Vector3(0.1f, 1.68f, -0.51f), new Vector3(0.26f, 0.14f, 0.22f), Swatch.Iron);
            body.Beam(new Vector3(0.1f, 1.6f, -0.51f), new Vector3(0.1f, 0.98f, -0.51f), 0.022f, Swatch.Iron);
            CrestBoard(new Vector3(-0.42f, 1.32f, -0.6f), 0.42f, 0.26f, team);
            // The gun: six barrels round a rod between two plates, hung over its carriage.
            body.Push(Matrix4x4.TRS(new Vector3(0.1f, 0.84f, -0.1f), Quaternion.Euler(-96f, 0f, 0f), Vector3.one));
            for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; body.Cylinder(new Vector3(Mathf.Cos(a) * 0.08f, 0f, Mathf.Sin(a) * 0.08f), 0.034f, 0.034f, 0.78f, 6, Swatch.Iron, Swatch.FeltBlack); }
            body.Cylinder(new Vector3(0, 0.02f, 0), 0.15f, 0.15f, 0.12f, 10, Swatch.Brass, Swatch.Brass);
            body.Cylinder(new Vector3(0, 0.62f, 0), 0.135f, 0.135f, 0.05f, 10, Swatch.Brass, Swatch.Brass);
            body.Pop();
            body.Block(new Vector3(0.1f, 0.34f, -0.48f), new Vector3(0.3f, 0.14f, 0.66f), Swatch.Timber);
            for (int e = -1; e <= 1; e += 2) CartWheel(new Vector3(0.1f + e * 0.24f, 0.3f, -0.5f), 0.29f, Quaternion.Euler(0f, 90f, 0f));
            Crate(new Vector3(-0.56f, b, -0.6f), 0.26f, 14f);
            Barrel(new Vector3(-0.72f, b, -0.3f), 0.85f);
            StovePipe(s, new Vector3(0.62f, b + 1.0f, 0.62f), 0.6f, true);
            doorX = -0.5f;
        }

        // The Cannon Foundry: a great brick furnace like a bottle, its mouth aglow, a casting shed at its side and new
        // cannon barrels in a row.
        static void Foundry(Spec s, Swatch team)
        {
            Foundation(1.9f, 1.8f);
            const float b = 0.1f;
            var f = new Vector3(-0.4f, b, 0.24f);
            float[] ys = { 0f, 0.5f, 1.1f, 1.7f, 2.4f }, rs = { 0.54f, 0.5f, 0.36f, 0.23f, 0.2f };
            for (int i = 0; i < 4; i++) body.Cylinder(f + Vector3.up * ys[i], rs[i], rs[i + 1], ys[i + 1] - ys[i], 12, Swatch.Brick, Swatch.FeltBlack, i == 3);
            for (int i = 1; i < 4; i++) body.Cylinder(f + Vector3.up * (ys[i] - 0.03f), rs[i] + 0.025f, rs[i] + 0.02f, 0.07f, 12, Swatch.Iron, Swatch.Iron);
            body.Cylinder(f + Vector3.up * 2.36f, 0.25f, 0.25f, 0.1f, 12, Swatch.Stone, Swatch.FeltBlack);
            s.Smoke.Add(f + Vector3.up * 2.55f);
            // The tapping arch, the glow in it and the runner to the moulds.
            body.Block(new Vector3(f.x, b, -0.24f), new Vector3(0.52f, 0.56f, 0.18f), Swatch.Stone);
            body.Block(new Vector3(f.x, b + 0.02f, -0.335f), new Vector3(0.32f, 0.38f, 0.02f), Swatch.FeltBlack);
            lit.Block(new Vector3(f.x, b + 0.03f, -0.35f), new Vector3(0.24f, 0.26f, 0.01f), Swatch.Hay);
            body.Block(new Vector3(f.x, b + 0.03f, -0.35f), new Vector3(0.23f, 0.25f, 0.008f), Swatch.HardHat);
            life.Forges.Add(new Vector3(f.x, b + 0.25f, -0.44f));
            body.Block(new Vector3(f.x, b, -0.5f), new Vector3(0.12f, 0.03f, 0.3f), Swatch.HardHat);
            CrestBoard(new Vector3(f.x, b + 0.62f, -0.3f), 0.42f, 0.26f, team);
            // The casting shed.
            body.Block(new Vector3(0.48f, b, 0.38f), new Vector3(0.84f, 0.8f, 0.94f), Swatch.Weathered);
            Roof(new Vector3(0.48f, b + 0.8f, 0.38f), 0.84f, 0.94f, 0.4f, 0.1f, Swatch.Tin, Swatch.Weathered, false, Swatch.TimberDark, 53);
            Opening(0.48f, b, -0.1f, 0.46f, 0.6f, Swatch.FeltBlack, Swatch.TimberDark);
            // Cannon barrels on skids, muzzles to the street.
            for (int e = -1; e <= 1; e += 2) body.Block(new Vector3(0.36f, 0.04f, -0.62f + e * 0.16f), new Vector3(1.0f, 0.08f, 0.08f), Swatch.Timber);
            for (int i = 0; i < 3; i++)
            {
                body.Push(Matrix4x4.TRS(new Vector3(0.04f + i * 0.32f, 0.23f, -0.34f), Quaternion.Euler(-92f, 0f, 0f), Vector3.one));
                body.Cylinder(Vector3.zero, 0.11f, 0.085f, 0.56f, 10, i == 1 ? Swatch.Brass : Swatch.Iron, Swatch.FeltBlack);
                body.Cylinder(new Vector3(0, 0.5f, 0), 0.105f, 0.105f, 0.05f, 10, i == 1 ? Swatch.Brass : Swatch.Iron, Swatch.FeltBlack);
                body.Cylinder(new Vector3(0, 0.06f, 0), 0.125f, 0.12f, 0.05f, 10, Swatch.Iron, Swatch.Iron);
                body.Pop();
            }
            body.Blob(new Vector3(-0.78f, 0.02f, -0.6f), new Vector3(0.2f, 0.17f, 0.22f), 7, 3, Swatch.FeltBlack, 0.16f, 5);
            FlagPole(s, new Vector3(0.84f, b + 0.8f, 0.8f), 0.95f);
            doorX = 0.48f;
        }

        // The Hawk House: a tall narrow loft on four legs, open under the roof, perches out on every side with birds on them.
        static void HawkHouse(Spec s, Swatch team)
        {
            Foundation(1.6f, 1.5f, 0.08f);
            const float deck = 1.24f, z = 0.1f;
            for (int i = 0; i < 4; i++)
            {
                float sx = i % 2 == 0 ? -1f : 1f, sz = i < 2 ? -1f : 1f;
                body.Beam(new Vector3(sx * 0.62f, 0f, z + sz * 0.6f), new Vector3(sx * 0.44f, deck, z + sz * 0.42f), 0.1f, Swatch.TimberDark);
                Post(sx * 0.42f, z + sz * 0.4f, deck, deck + 0.95f, 0.08f, Swatch.TimberDark);
            }
            for (int e = -1; e <= 1; e += 2)
            {
                body.Beam(new Vector3(e * 0.6f, 0.12f, z - 0.58f), new Vector3(e * 0.46f, deck - 0.08f, z + 0.42f), 0.05f, Swatch.Timber);
                body.Beam(new Vector3(-0.58f, e < 0 ? 0.16f : deck - 0.1f, z - 0.56f), new Vector3(0.58f, e < 0 ? deck - 0.1f : 0.16f, z - 0.56f), 0.05f, Swatch.Timber);
            }
            body.Block(new Vector3(0, deck, z), new Vector3(1.28f, 0.09f, 1.26f), Swatch.Plank);
            // Half walls of slats, dark inside.
            body.Block(new Vector3(0, deck + 0.09f, z), new Vector3(0.76f, 0.4f, 0.74f), Swatch.Sage);
            body.Block(new Vector3(0, deck + 0.49f, z), new Vector3(0.62f, 0.44f, 0.6f), Swatch.FeltBlack);
            Rail(new Vector3(-0.6f, deck + 0.09f, z - 0.6f), new Vector3(0.6f, deck + 0.09f, z - 0.6f), 0.2f, 6, Swatch.Paint);
            Roof(new Vector3(0, deck + 0.95f, z), 0.96f, 0.94f, 0.62f, 0.2f, Swatch.Shingle, Swatch.Sage, false, Swatch.TimberDark, 54);
            Banner(new Vector3(0, deck - 0.02f, z - 0.66f), 0.36f, 0.72f, team);
            Ladder(new Vector3(-0.42f, 0.02f, -0.86f), new Vector3(-0.42f, deck, z - 0.6f), 0.24f, 6);
            // Perches and hawks.
            Perch(new Vector3(0.6f, deck + 0.1f, z - 0.3f), new Vector3(0.92f, deck + 0.34f, z - 0.42f), -1f);
            Perch(new Vector3(-0.6f, deck + 0.1f, z + 0.1f), new Vector3(-0.92f, deck + 0.42f, z), 1f);
            Perch(new Vector3(0.74f, 0f, -0.66f), new Vector3(0.74f, 0.66f, -0.66f), -1f);
            Crate(new Vector3(0.36f, 0.08f, z), 0.26f, 20f);
            Barrel(new Vector3(-0.2f, 0.08f, z + 0.2f), 0.85f);
            doorX = -0.42f;
        }

        // A post with a cross bar and a hawk sitting on it, looking to one side.
        static void Perch(Vector3 foot, Vector3 top, float look)
        {
            body.Beam(foot, top, 0.045f, Swatch.Timber);
            body.Beam(top + new Vector3(-0.14f, 0f, 0f), top + new Vector3(0.14f, 0f, 0f), 0.04f, Swatch.TimberDark);
            body.Blob(top + new Vector3(0f, 0.14f, 0f), new Vector3(0.07f, 0.12f, 0.07f), 6, 4, Swatch.HorseDark);
            body.Blob(top + new Vector3(look * 0.03f, 0.28f, -0.01f), new Vector3(0.05f, 0.05f, 0.05f), 6, 4, Swatch.Canvas);
            body.Taper(top + new Vector3(-look * 0.05f, -0.06f, 0f), new Vector2(0.1f, 0.03f), new Vector2(0.06f, 0.05f), 0.14f, Swatch.HorseDark, Swatch.HorseDark);
            body.Beam(top + new Vector3(look * 0.06f, 0.28f, -0.01f), top + new Vector3(look * 0.11f, 0.26f, -0.01f), 0.025f, Swatch.Brass);
        }

        // The Cartridge Works: thick stone blast walls round a low shop, and two cartridges as tall as the door either side of it.
        static void CartridgeWorks(Spec s, Swatch team)
        {
            Foundation(1.9f, 1.8f);
            const float b = 0.1f, fz = -0.3f;
            for (int e = -1; e <= 1; e += 2) body.Taper(new Vector3(e * 0.84f, 0f, 0.22f), new Vector2(0.26f, 1.36f), new Vector2(0.16f, 1.28f), 1.12f, Swatch.Stone, Swatch.Stone);
            body.Taper(new Vector3(0, 0f, 0.84f), new Vector2(1.86f, 0.22f), new Vector2(1.76f, 0.14f), 1.2f, Swatch.Stone, Swatch.Stone);
            body.Block(new Vector3(0, b, 0.24f), new Vector3(1.4f, 0.82f, 1.06f), Swatch.Weathered);
            Roof(new Vector3(0, b + 0.82f, 0.24f), 1.4f, 1.06f, 0.42f, 0.06f, Swatch.Tin, Swatch.Weathered, true, Swatch.TimberDark, 55);
            Opening(0, b, fz, 0.46f, 0.64f, team, Swatch.Timber);
            Awning(new Vector3(0, b + 0.84f, fz - 0.01f), 0.8f, 0.3f, 0.12f, team, 3);
            for (int e = -1; e <= 1; e += 2)
            {
                var c = new Vector3(e * 0.56f, 0f, -0.56f);
                body.Cylinder(c, 0.21f, 0.21f, 0.07f, 12, Swatch.Brass, Swatch.Brass);
                body.Cylinder(c + Vector3.up * 0.07f, 0.17f, 0.17f, 0.04f, 12, Swatch.Copper, Swatch.Copper, false);
                body.Cylinder(c + Vector3.up * 0.11f, 0.2f, 0.19f, 0.84f, 12, Swatch.Brass, Swatch.Brass);
                body.Cylinder(c + Vector3.up * 0.95f, 0.15f, 0.12f, 0.24f, 12, Swatch.Iron, Swatch.Iron);
                body.Cylinder(c + Vector3.up * 1.19f, 0.12f, 0.03f, 0.18f, 12, Swatch.Iron, Swatch.Iron);
            }
            for (int i = 0; i < 3; i++) Crate(new Vector3(-0.2f + i * 0.2f, i == 1 ? 0.2f : 0f, -0.82f), 0.2f, i * 9f);
            StovePipe(s, new Vector3(0.4f, b + 1.0f, 0.44f), 0.62f, true);
            FlagPole(s, new Vector3(-0.8f, 1.1f, 0.8f), 0.8f);
        }

        // The Church: a white nave end to the street under a tall square steeple, a round window over the door.
        static void Church(Spec s, Swatch team)
        {
            Foundation(1.7f, 1.9f);
            const float b = 0.1f, fz = -0.36f, tz = -0.5f;
            body.Block(new Vector3(0, b, 0.28f), new Vector3(1.2f, 0.98f, 1.28f), Swatch.Whitewash);
            Frame(new Vector3(0, b, 0.28f), 1.2f, 0.98f, 1.28f, Swatch.Paint);
            Roof(new Vector3(0, b + 0.98f, 0.28f), 1.2f, 1.28f, 0.84f, 0.12f, Swatch.Shingle, Swatch.Whitewash, false, Swatch.TimberDark, 56);
            for (int e = -1; e <= 1; e += 2)
                for (int i = 0; i < 2; i++)
                {
                    body.Block(new Vector3(e * 0.605f, b + 0.24f, 0.1f + i * 0.5f), new Vector3(0.03f, 0.52f, 0.2f), Swatch.Window);
                    lit.Block(new Vector3(e * 0.622f, b + 0.27f, 0.1f + i * 0.5f), new Vector3(0.01f, 0.46f, 0.15f), Swatch.Hay);
                    body.Taper(new Vector3(e * 0.68f, 0f, -0.15f + i * 0.5f), new Vector2(0.2f, 0.12f), new Vector2(0.08f, 0.12f), 0.86f, Swatch.Stone, Swatch.Stone, new Vector2(-e * 0.05f, 0f)); // buttresses
                }
            // The steeple.
            body.Block(new Vector3(0, b, tz), new Vector3(0.56f, 1.85f, 0.5f), Swatch.Whitewash);
            body.Block(new Vector3(0, b + 1.83f, tz), new Vector3(0.66f, 0.07f, 0.6f), Swatch.TimberDark);
            float tip = BellCote(new Vector3(0, b + 1.9f, tz), 0.5f, 0.36f, 0.95f, Swatch.Paint, Swatch.Shingle);
            body.Beam(new Vector3(0, tip - 0.08f, tz), new Vector3(0, tip + 0.2f, tz), 0.025f, Swatch.Brass);
            Star(body, new Vector3(0, tip + 0.24f, tz + 0.02f), 0.12f, 0.03f, Swatch.Brass);
            Opening(0, b, tz - 0.26f, 0.32f, 0.58f, team, Swatch.TimberDark);
            body.Push(Matrix4x4.TRS(new Vector3(0, b + 1.06f, tz - 0.24f), Quaternion.Euler(-90f, 0f, 0f), Vector3.one));
            body.Cylinder(Vector3.zero, 0.17f, 0.17f, 0.03f, 12, Swatch.TimberDark, Swatch.TimberDark);
            body.Cylinder(new Vector3(0, 0.03f, 0), 0.13f, 0.13f, 0.01f, 12, Swatch.Window, Swatch.Window);
            body.Pop();
            Banner(new Vector3(0, b + 1.78f, tz - 0.27f), 0.24f, 0.42f, team);
            Steps(0, -0.98f, 0.5f, 2, 0.1f);
            // Headstones under the wall and a bench.
            for (int i = 0; i < 3; i++) body.Taper(new Vector3(0.72f, 0f, -0.86f + i * 0.24f), new Vector2(0.05f, 0.15f), new Vector2(0.04f, 0.1f), 0.2f + 0.05f * (i % 2), Swatch.Rock, Swatch.Rock);
            Fence(new Vector3(-0.92f, 0, -0.9f), new Vector3(-0.36f, 0, -0.9f), Swatch.Paint, 0.24f);
            LampPost(-0.5f, -0.76f, 0.72f);
        }

        // The Tonic Shop: a narrow shop with a bow counter under an awning and a bottle on the roof as tall as the shop.
        static void TonicShop(Spec s, Swatch team)
        {
            Foundation(1.7f, 1.7f);
            const float b = 0.1f, fz = -0.26f;
            body.Block(new Vector3(0, b, 0.3f), new Vector3(1.4f, 0.92f, 1.1f), Swatch.Sage);
            Frame(new Vector3(0, b, 0.3f), 1.4f, 0.92f, 1.1f, Swatch.TimberDark);
            Roof(new Vector3(0, b + 0.92f, 0.3f), 1.4f, 1.1f, 0.4f, 0.12f, Swatch.Shingle, Swatch.Sage, true, Swatch.TimberDark, 57);
            Opening(-0.44f, b, fz, 0.32f, 0.62f, team, Swatch.TimberDark);
            Opening(0.26f, b + 0.36f, fz, 0.72f, 0.34f);
            Awning(new Vector3(0.0f, b + 0.92f, fz - 0.02f), 1.44f, 0.44f, 0.16f, team, 5);
            for (int e = -1; e <= 1; e += 2) Post(e * 0.66f, -0.68f, b, b + 0.76f, 0.05f, Swatch.TimberDark);
            // The counter with its bottles.
            body.Block(new Vector3(0.26f, b, -0.5f), new Vector3(0.8f, 0.32f, 0.24f), Swatch.Timber, Swatch.Plank);
            for (int i = 0; i < 5; i++) SmallBottle(new Vector3(-0.04f + i * 0.15f, b + 0.32f, -0.5f), i);
            // The great bottle: a foot on the ridge, a label, a long neck and a cork.
            var o = new Vector3(0.3f, b + 1.0f, 0.02f);
            body.Block(o + Vector3.up * -0.08f, new Vector3(0.5f, 0.16f, 0.5f), Swatch.TimberDark);
            body.Cylinder(o + Vector3.up * 0.08f, 0.22f, 0.22f, 0.56f, 12, Swatch.Pine, Swatch.Pine);
            body.Cylinder(o + Vector3.up * 0.2f, 0.226f, 0.226f, 0.3f, 12, Swatch.Canvas, Swatch.Canvas, false);
            Crest(o + new Vector3(0f, 0.35f, -0.23f), 0.09f, team);
            body.Cylinder(o + Vector3.up * 0.64f, 0.22f, 0.09f, 0.18f, 12, Swatch.Pine, Swatch.Pine);
            body.Cylinder(o + Vector3.up * 0.82f, 0.08f, 0.08f, 0.24f, 10, Swatch.Pine, Swatch.Pine);
            body.Cylinder(o + Vector3.up * 1.04f, 0.1f, 0.1f, 0.05f, 10, Swatch.Brass, Swatch.Brass);
            body.Cylinder(o + Vector3.up * 1.09f, 0.07f, 0.08f, 0.12f, 8, Swatch.Plank, Swatch.Plank);
            Barrel(new Vector3(-0.72f, b, -0.6f), 0.9f);
            Crate(new Vector3(0.74f, 0f, -0.72f), 0.22f, 18f);
            StovePipe(s, new Vector3(-0.44f, b + 1.0f, 0.5f), 0.55f, true);
            doorX = -0.44f;
        }

        static void SmallBottle(Vector3 at, int i)
        {
            var glass = i % 3 == 0 ? Swatch.Pine : i % 3 == 1 ? Swatch.Copper : Swatch.HagShawl;
            body.Cylinder(at, 0.04f, 0.04f, 0.12f, 6, glass, glass);
            body.Cylinder(at + Vector3.up * 0.12f, 0.018f, 0.018f, 0.07f, 6, glass, Swatch.Plank);
        }

        // The Sky Dock: a ladder tower with a landing at its head, a small airship moored to it over a low workshop.
        static void SkyDock(Spec s, Swatch team)
        {
            Foundation(1.9f, 1.8f);
            const float b = 0.1f, deck = 1.72f, tx = -0.56f, tz = 0.1f;
            // The workshop.
            body.Block(new Vector3(0.36f, b, 0.42f), new Vector3(1.0f, 0.62f, 0.84f), Swatch.Weathered);
            Roof(new Vector3(0.36f, b + 0.62f, 0.42f), 1.0f, 0.84f, 0.32f, 0.1f, Swatch.Tin, Swatch.Weathered, true, Swatch.TimberDark, 58);
            Opening(0.36f, b, 0f, 0.4f, 0.5f, team, Swatch.TimberDark);
            // The tower.
            for (int i = 0; i < 4; i++)
            {
                float sx = i % 2 == 0 ? -1f : 1f, sz = i < 2 ? -1f : 1f;
                body.Beam(new Vector3(tx + sx * 0.3f, 0f, tz + sz * 0.3f), new Vector3(tx + sx * 0.2f, deck, tz + sz * 0.2f), 0.07f, Swatch.TimberDark);
            }
            for (int i = 0; i < 3; i++)
            {
                float y0 = 0.1f + i * 0.54f, y1 = y0 + 0.5f;
                body.Beam(new Vector3(tx - 0.29f, y0, tz - 0.29f), new Vector3(tx + 0.25f, y1, tz - 0.25f), 0.035f, Swatch.Timber);
                body.Beam(new Vector3(tx + 0.29f, y0, tz - 0.29f), new Vector3(tx - 0.25f, y1, tz - 0.25f), 0.035f, Swatch.Timber);
                body.Beam(new Vector3(tx + 0.29f, y0, tz - 0.29f), new Vector3(tx + 0.25f, y1, tz + 0.25f), 0.035f, Swatch.Timber);
            }
            body.Block(new Vector3(tx + 0.06f, deck, tz), new Vector3(0.68f, 0.07f, 0.66f), Swatch.Plank);
            Rail(new Vector3(tx - 0.24f, deck + 0.07f, tz - 0.31f), new Vector3(tx + 0.38f, deck + 0.07f, tz - 0.31f), 0.18f, 4, Swatch.Paint);
            Ladder(new Vector3(tx, 0.02f, tz - 0.5f), new Vector3(tx, deck, tz - 0.28f), 0.22f, 8);
            // The airship: a long bag in gores of canvas, one band in the side's colour, a basket, fins and its line.
            var c = new Vector3(0.26f, 2.72f, tz);
            const float half = 0.82f, fat = 0.4f;
            body.Drape((u, v) =>
            {
                float a = u * Mathf.PI * 2f, r = fat * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.02f, 0.98f, v)), 0.62f);
                return c + new Vector3(Mathf.Lerp(-half, half, v), Mathf.Sin(a) * r, Mathf.Cos(a) * r);
            }, 14, 9, g => g % 2 == 0 ? Swatch.Canvas : Swatch.Hay, Vector3.back);
            body.Drape((u, v) => c + new Vector3(Mathf.Lerp(-0.13f, 0.13f, v), Mathf.Sin(u * Mathf.PI * 2f) * fat * 1.02f, Mathf.Cos(u * Mathf.PI * 2f) * fat * 1.02f), 16, 1, g => team, Vector3.back);
            for (int i = 0; i < 2; i++)
            {
                body.Push(Matrix4x4.TRS(c + Vector3.right * (half * 0.74f), Quaternion.Euler(i * 90f, 0f, 0f), Vector3.one));
                body.Block(new Vector3(0.08f, -0.34f, 0f), new Vector3(0.24f, 0.68f, 0.025f), Swatch.Copper);
                body.Pop();
            }
            body.Block(c + new Vector3(-0.05f, -0.68f, 0f), new Vector3(0.5f, 0.17f, 0.24f), Swatch.Timber, Swatch.TimberDark);
            for (int i = 0; i < 4; i++) body.Beam(c + new Vector3(-0.05f + (i % 2 == 0 ? -0.23f : 0.23f), -0.52f, i < 2 ? -0.1f : 0.1f), c + new Vector3(i % 2 == 0 ? -0.36f : 0.36f, -0.3f, i < 2 ? -0.16f : 0.16f), 0.016f, Swatch.Iron);
            body.Beam(new Vector3(tx, deck, tz), new Vector3(tx, 2.7f, tz), 0.05f, Swatch.Timber);
            Barrel(new Vector3(0.82f, 0f, -0.42f), 0.9f);
            for (int i = 0; i < 3; i++) Sack(new Vector3(0.1f + i * 0.2f, 0f, -0.66f), 0.1f, i);
            doorX = 0.36f;
        }
    }
}
