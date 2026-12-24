using UnityEngine;

namespace AgeOfVillages.View
{
    // Six more buildings with an outline of their own (the table is in PlaceholderModels.BuildHouses.cs). Each has one big
    // thing that names it from the play camera: a ring, antlers, a top hat, a railway track, a telescope, a wall of bells.
    public static partial class PlaceholderModels
    {
        // The Brawl Pit: a round floor of pale sand deep between rough benches that climb to the back, a great fist on a stump
        // there with a gong beside it, and a low gate with horns.
        static void BrawlPit(Spec s, Swatch team)
        {
            const float gap = 0.44f; // half the gate's gap in the round, in radians
            int n = body.Fine ? 15 : 10, edge = body.Fine ? 20 : 12, stake = body.Fine ? 6 : 4;
            Vector3 On(float a, float r, float y) { return new Vector3(Mathf.Sin(a) * r, y, -Mathf.Cos(a) * r); } // a 0 at the gate
            body.Cylinder(Vector3.zero, 0.98f, 0.96f, 0.02f, edge, Swatch.Dirt, Swatch.Dirt);
            body.Cylinder(Vector3.zero, 0.6f, 0.6f, 0.035f, edge, Swatch.Hay, Swatch.MesaLight);
            var p = new Vector3[8];
            for (int i = 0; i < n; i++)
            {
                float a0 = Mathf.Lerp(gap, 2f * Mathf.PI - gap, i / (float)n), a1 = Mathf.Lerp(gap, 2f * Mathf.PI - gap, (i + 1f) / n);
                float climb = 1f - 0.4f * Mathf.Cos((a0 + a1) * 0.5f);
                for (int t = 0; t < 3; t++)
                {
                    float r0 = 0.57f + 0.13f * t, y = (0.18f + 0.15f * t) * climb + 0.03f * Noise.Hash(i, t, 5);
                    p[0] = On(a0, r0, 0f); p[1] = On(a0, r0 + 0.14f, 0f); p[2] = On(a1, r0 + 0.14f, 0f); p[3] = On(a1, r0, 0f);
                    for (int k = 0; k < 4; k++) p[k + 4] = p[k] + Vector3.up * y;
                    body.Hexa(p, Swatch.TimberDark, t == 0 ? Swatch.Weathered : t == 1 ? Swatch.Shingle : Swatch.Paint);
                }
                // Sharpened stakes round the outside.
                var foot = On(a0, 0.97f, 0f);
                body.Cylinder(foot, 0.05f, 0.045f, 0.56f * climb, stake, Swatch.Bark, Swatch.Bark, false);
                body.Cylinder(foot + Vector3.up * 0.56f * climb, 0.045f, 0f, 0.13f, stake, Swatch.Plank, Swatch.Plank, false);
            }
            // The great fist at the back, on a stump, a gong beside it.
            body.Cylinder(new Vector3(0, 0f, 0.74f), 0.36f, 0.3f, 0.74f, 10, Swatch.Bark, Swatch.Plank);
            Fist(new Vector3(0, 0.74f, 0.74f), 1.5f, team);
            for (int e = -1; e <= 1; e += 2) Post(0.68f + e * 0.24f, 0.56f, 0.3f, 1.3f, 0.07f, Swatch.TimberDark);
            body.Beam(new Vector3(0.38f, 1.28f, 0.56f), new Vector3(0.98f, 1.28f, 0.56f), 0.08f, Swatch.TimberDark);
            Disc(new Vector3(0.68f, 0.98f, 0.56f), 0.2f, 0.05f, Swatch.Brass, Swatch.Brass);
            // The gate.
            for (int e = -1; e <= 1; e += 2)
            {
                body.Beam(new Vector3(e * 0.44f, 0f, -0.92f), new Vector3(e * 0.38f, 0.8f, -0.88f), 0.15f, Swatch.Bark);
                Tube(v => new Vector3(e * (0.46f + 0.26f * Mathf.Sin(v * 1.5f)), 0.7f + 0.42f * v * v, -0.89f), 0.075f, 0.01f, Swatch.Birch);
            }
            body.Beam(new Vector3(-0.54f, 0.72f, -0.89f), new Vector3(0.54f, 0.72f, -0.89f), 0.13f, Swatch.TimberDark);
            CrestBoard(new Vector3(0, 0.6f, -0.97f), 0.34f, 0.24f, team);
            s.OwnTop = true;
            doorX = 0f;
        }

        // A carved fist held up: four fingers rolled in towards the street, the thumb laid across them, a cloth in the side's
        // colour round the wrist.
        static void Fist(Vector3 at, float k, Swatch cloth)
        {
            body.Cylinder(at, 0.19f * k, 0.165f * k, 0.24f * k, 10, cloth, cloth, false);
            body.Blob(at + new Vector3(0f, 0.42f, 0.07f) * k, new Vector3(0.255f, 0.27f, 0.19f) * k, 10, 6, Swatch.SkinOrc);
            for (int i = 0; i < 4; i++)
            {
                float x = -0.195f + i * 0.13f, up = 0.25f - 0.012f * (i - 1) * (i - 1);
                Tube(v => at + new Vector3(x * (1f - 0.12f * v), 0.42f + Mathf.Sin(0.6f + v * 3.6f) * up, -0.04f + Mathf.Cos(0.6f + v * 3.6f) * 0.19f) * k, 0.07f * k, 0.066f * k, Swatch.SkinOrc);
            }
            Vector3 Thumb(float v) { return at + new Vector3(0.27f - 0.33f * v, 0.2f + 0.13f * Mathf.Sin(v * 1.9f), -0.05f - 0.22f * Mathf.Sin(v * 1.7f)) * k; }
            Tube(Thumb, 0.085f * k, 0.066f * k, Swatch.SkinOrc);
            body.Blob(Thumb(1f), Vector3.one * 0.068f * k, 8, 5, Swatch.SkinOrc);
        }

        // A round plate facing the street: a gong, a clock, a window.
        static void Disc(Vector3 at, float r, float thick, Swatch rim, Swatch face)
        {
            body.Push(Matrix4x4.TRS(at, Quaternion.Euler(-90f, 0f, 0f), Vector3.one));
            body.Cylinder(Vector3.zero, r, r, thick, 8, rim, face);
            body.Pop();
        }

        // The Rifle Lodge: a long log house under a steep roof, antlers as wide as its door is tall over the porch, a rifle
        // the length of the front under them, and a raised stand to shoot from at the corner.
        static void RifleLodge(Spec s, Swatch team)
        {
            Foundation(1.9f, 1.8f);
            const float b = 0.1f, fz = 0.02f, wall = 0.8f;
            body.Block(new Vector3(0, b, 0.46f), new Vector3(1.66f, wall, 0.86f), Swatch.Timber);
            if (body.Fine)
                for (int i = 0; i < 4; i++)
                {
                    float y = b + 0.1f + i * 0.2f;
                    Log(new Vector3(-0.92f, y, fz), new Vector3(0.92f, y, fz));
                    for (int e = -1; e <= 1; e += 2) Log(new Vector3(e * 0.83f, y + 0.07f, -0.08f), new Vector3(e * 0.83f, y + 0.07f, 0.94f));
                }
            Roof(new Vector3(0, b + wall, 0.46f), 1.68f, 0.9f, 0.56f, 0.12f, Swatch.Shingle, Swatch.Timber, true, Swatch.TimberDark, 62);
            Chimney(s, new Vector3(-0.62f, b + wall, 0.7f), 0.26f, 0.9f, Swatch.Stone, Swatch.RockDark);
            Opening(-0.3f, b, fz - 0.08f, 0.44f, 0.62f, team, Swatch.TimberDark);
            Opening(0.4f, b + 0.28f, fz - 0.08f, 0.38f, 0.34f);
            // The porch, the rifle along its roof and the antlers over that.
            Lean(-0.8f, 0.2f, -0.44f, b + 0.72f, 0.06f, b + 0.86f, Swatch.Shingle);
            for (int e = 0; e < 2; e++) Post(-0.74f + e * 0.88f, -0.38f, b, b + 0.74f, 0.07f, Swatch.TimberDark);
            SignRifle(new Vector3(0.02f, b + 0.98f, -0.3f), 1.7f);
            Antlers(new Vector3(0f, b + 1.2f, -0.1f), 0.95f, 0f, Swatch.HorseDark);
            for (int e = -1; e <= 1; e += 2) body.Block(new Vector3(e * 0.055f, b + 1.17f, -0.24f), new Vector3(0.055f, 0.07f, 0.04f), Swatch.FeltBlack); // the skull's eyes
            // The stand, a rifle laid over its rail.
            for (int i = 0; i < 4; i++) Post(0.6f + (i % 2 == 0 ? -0.2f : 0.2f), -0.62f + (i < 2 ? -0.2f : 0.2f), 0f, 0.5f, 0.07f, Swatch.TimberDark);
            body.Block(new Vector3(0.6f, 0.48f, -0.62f), new Vector3(0.54f, 0.07f, 0.54f), Swatch.Plank);
            Rail(new Vector3(0.36f, 0.55f, -0.87f), new Vector3(0.84f, 0.55f, -0.87f), 0.22f, 2, Swatch.Timber);
            Rail(new Vector3(0.85f, 0.55f, -0.87f), new Vector3(0.85f, 0.55f, -0.37f), 0.22f, 2, Swatch.Timber);
            Ladder(new Vector3(0.16f, 0.02f, -0.6f), new Vector3(0.32f, 0.55f, -0.6f), 0.2f, 3);
            body.Beam(new Vector3(0.6f, 0.82f, -0.62f), new Vector3(0.54f, 0.79f, -1.0f), 0.035f, Swatch.Iron);
            doorX = -0.3f;
        }

        // A log of a wall, cut ends out.
        static void Log(Vector3 a, Vector3 b)
        {
            body.Push(Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, (b - a).normalized), Vector3.one));
            body.Cylinder(Vector3.zero, 0.1f, 0.1f, (b - a).magnitude, 6, Swatch.Timber, Swatch.Plank);
            body.Pop();
        }

        // A long rifle as a shop sign, muzzle to the right: stock, brass, barrel and the telescope along it.
        static void SignRifle(Vector3 at, float length)
        {
            body.Push(Matrix4x4.TRS(at, Quaternion.identity, Vector3.one * length));
            body.Push(Matrix4x4.TRS(new Vector3(-0.14f, 0f, 0f), Quaternion.Euler(0f, 0f, 98f), Vector3.one));
            body.Taper(Vector3.zero, new Vector2(0.06f, 0.05f), new Vector2(0.13f, 0.05f), 0.36f, Swatch.Horse, Swatch.Brass, new Vector2(-0.015f, 0f), true);
            body.Pop();
            body.Block(new Vector3(-0.08f, -0.03f, 0f), new Vector3(0.15f, 0.08f, 0.055f), Swatch.Brass);
            body.Block(new Vector3(0.12f, -0.035f, 0f), new Vector3(0.3f, 0.05f, 0.05f), Swatch.Horse);
            body.Beam(new Vector3(-0.08f, 0.03f, 0f), new Vector3(0.5f, 0.03f, 0f), 0.036f, Swatch.Iron);
            body.Beam(new Vector3(-0.12f, 0.085f, 0f), new Vector3(0.24f, 0.085f, 0f), 0.028f, Swatch.Brass);
            body.Pop();
        }

        // The Magic Workshop: a round room under a conjurer's top hat as wide as the plot, a star over it that lights with
        // the power, a wand against the brim and a low wing behind.
        static void MagicWorkshop(Spec s, Swatch team)
        {
            Foundation(1.9f, 1.8f);
            const float b = 0.1f;
            body.Block(new Vector3(0.42f, b, 0.44f), new Vector3(0.94f, 0.66f, 0.84f), Swatch.Weathered);
            Roof(new Vector3(0.42f, b + 0.66f, 0.44f), 0.94f, 0.84f, 0.38f, 0.1f, Swatch.Shingle, Swatch.Weathered, true, Swatch.TimberDark, 63);
            var c = new Vector3(-0.16f, b, -0.1f);
            body.Cylinder(c, 0.62f, 0.6f, 0.72f, 14, Swatch.Whitewash, Swatch.TimberDark);
            for (int i = 0; i < 6; i++)
            {
                float a = (i + 0.5f) * Mathf.PI / 3f;
                body.Block(c + new Vector3(Mathf.Sin(a) * 0.61f, 0f, Mathf.Cos(a) * 0.61f), new Vector3(0.09f, 0.72f, 0.09f), Swatch.TimberDark);
            }
            Opening(c.x, b, c.z - 0.6f, 0.4f, 0.58f, team, Swatch.TimberDark);
            // The hat: a brim turned up at both sides, a crown that widens upwards, the side's band.
            float y = b + 0.74f;
            body.Drape((u, v) =>
            {
                float a = u * Mathf.PI * 2f, r = Mathf.Lerp(0.44f, 0.86f, v), x = Mathf.Cos(a);
                return new Vector3(c.x + x * r, y + v * v * (0.2f * x * x - 0.06f), c.z + Mathf.Sin(a) * r * 0.94f);
            }, 24, 4, g => Swatch.PlumCanvas, Vector3.up, true);
            float[] rs = { 0.52f, 0.48f, 0.5f, 0.58f }, ys = { 0f, 0.3f, 0.66f, 1.0f };
            for (int i = 0; i < 3; i++) body.Cylinder(new Vector3(c.x, y + ys[i], c.z), rs[i], rs[i + 1], ys[i + 1] - ys[i], 16, Swatch.PlumCanvas, Swatch.PlumCanvas, i == 2);
            body.Cylinder(new Vector3(c.x, y + 0.03f, c.z), 0.53f, 0.5f, 0.2f, 16, team, team, false);
            for (int i = 0; i < 5; i++) // little stars sewn on
            {
                float a = -1.25f + i * 0.62f;
                body.Push(Matrix4x4.TRS(new Vector3(c.x + Mathf.Sin(a) * 0.51f, y + 0.42f + 0.28f * (i % 2), c.z - Mathf.Cos(a) * 0.51f), Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), Vector3.one));
                Star(body, Vector3.zero, 0.09f, 0.03f, Swatch.GoldFleck);
                body.Pop();
            }
            // The star over it.
            var top = new Vector3(c.x, y + 1.34f, c.z);
            body.Beam(new Vector3(c.x, y + 0.98f, c.z), top, 0.03f, Swatch.Brass);
            body.Push(Matrix4x4.TRS(top, Quaternion.Euler(30f, 0f, 0f), Vector3.one));
            Star(body, Vector3.zero, 0.3f, 0.06f, Swatch.GoldFleck);
            body.Pop();
            glow.Push(Matrix4x4.TRS(top, Quaternion.Euler(30f, 0f, 0f), Vector3.one));
            Star(glow, new Vector3(0f, 0f, -0.02f), 0.24f, 0.06f, Swatch.Electric);
            glow.Pop();
            // The wand.
            Vector3 w0 = new Vector3(0.62f, 0.02f, -0.86f), w1 = new Vector3(0.5f, 1.5f, -0.42f);
            for (int i = 0; i < 3; i++) body.Beam(Vector3.Lerp(w0, w1, i == 0 ? 0f : i == 1 ? 0.16f : 0.84f), Vector3.Lerp(w0, w1, i == 0 ? 0.16f : i == 1 ? 0.84f : 1f), i == 1 ? 0.075f : 0.085f, i == 1 ? Swatch.FeltBlack : Swatch.Canvas);
            StovePipe(s, new Vector3(0.68f, b + 0.8f, 0.6f), 0.5f, true);
            s.OwnTop = true;
            doorX = c.x;
        }

        // The Railroad Station: a track across the front that ends at a buffer, a platform, and a house with a clock turret
        // behind a long canopy.
        static void RailStation(Spec s, Swatch team)
        {
            const float b = 0.2f, fz = 0.22f;
            body.Block(new Vector3(0, 0, 0.32f), new Vector3(1.9f, b, 1.22f), Swatch.Brick, Swatch.Stone);
            Deck(0, -0.14f, 1.92f, 0.36f, b + 0.01f, 7);
            body.Block(new Vector3(0, b, 0.58f), new Vector3(1.64f, 0.82f, 0.72f), Swatch.Ochre);
            Frame(new Vector3(0, b, 0.58f), 1.64f, 0.82f, 0.72f, Swatch.TimberDark);
            Roof(new Vector3(0, b + 0.82f, 0.58f), 1.64f, 0.76f, 0.46f, 0.08f, Swatch.Shingle, Swatch.Ochre, true, Swatch.TimberDark, 64);
            Opening(0, b, fz, 0.44f, 0.6f, team, Swatch.TimberDark);
            for (int e = -1; e <= 1; e += 2) Opening(e * 0.54f, b + 0.24f, fz, 0.3f, 0.32f);
            // The canopy, and the sign standing on it.
            Lean(-0.95f, 0.95f, -0.3f, b + 0.72f, fz + 0.02f, b + 0.86f, Swatch.Tin);
            for (int i = 0; i < 4; i++) Post(-0.86f + i * 0.573f, -0.22f, b, b + 0.74f, 0.06f, Swatch.TimberDark);
            Sign(new Vector3(0, b + 0.79f, -0.22f), 1.3f, 0.28f, "STATION", team);
            // The turret, and out in front of its eave the clock, leaning back: it is read from above.
            body.Block(new Vector3(0, b + 0.82f, 0.36f), new Vector3(0.58f, 0.68f, 0.44f), Swatch.Ochre);
            body.Cylinder(new Vector3(0, b + 1.5f, 0.38f), 0.48f, 0.03f, 0.46f, 4, Swatch.Shingle, Swatch.Shingle, false, 45f);
            body.Push(Matrix4x4.TRS(new Vector3(0, b + 1.27f, 0.02f), Quaternion.Euler(28f, 0f, 0f), Vector3.one));
            Clock(Vector3.zero, 0.3f);
            body.Pop();
            // The track: gravel, sleepers, two polished rails and the buffer stop, which leaves the right corner free.
            body.Block(new Vector3(-0.22f, 0, -0.68f), new Vector3(1.56f, 0.03f, 0.62f), Swatch.RockDark, Swatch.RockDark);
            for (int i = 0; i < 5; i++) body.Block(new Vector3(-0.86f + i * 0.27f, 0.03f, -0.68f), new Vector3(0.13f, 0.04f, 0.54f), Swatch.TimberDark, Swatch.Timber);
            for (int e = -1; e <= 1; e += 2)
            {
                float z = -0.68f + e * 0.16f;
                body.Block(new Vector3(-0.28f, 0.07f, z), new Vector3(1.44f, 0.05f, 0.05f), Swatch.Iron, Swatch.SkinGlacian);
                body.Beam(new Vector3(0.44f, 0f, z), new Vector3(0.44f, 0.42f, z), 0.09f, Swatch.TimberDark);
                body.Beam(new Vector3(0.6f, 0.02f, z), new Vector3(0.44f, 0.36f, z), 0.06f, Swatch.TimberDark);
            }
            body.Block(new Vector3(0.38f, 0.24f, -0.68f), new Vector3(0.09f, 0.18f, 0.56f), Swatch.Snow);
            for (int e = -1; e <= 1; e++) body.Block(new Vector3(0.375f, 0.235f, -0.68f + e * 0.2f), new Vector3(0.1f, 0.19f, 0.1f), Swatch.RanchRed);
            // The signal, on the side where its shadow does not cross the clock, and a trunk on the platform.
            body.Beam(new Vector3(0.92f, 0f, -0.34f), new Vector3(0.92f, 1.7f, -0.34f), 0.07f, Swatch.TimberDark);
            body.Push(Matrix4x4.TRS(new Vector3(0.92f, 1.56f, -0.4f), Quaternion.Euler(0f, 0f, -28f), Vector3.one));
            body.Block(new Vector3(-0.24f, -0.07f, 0f), new Vector3(0.44f, 0.14f, 0.03f), Swatch.RanchRed);
            body.Pop();
            body.Block(new Vector3(-0.62f, b + 0.03f, -0.1f), new Vector3(0.28f, 0.18f, 0.18f), Swatch.Leather);
            FlagPole(s, new Vector3(-0.72f, b + 0.9f, 0.86f), 0.9f);
            s.OwnTop = true;
            doorX = 0f;
        }

        // A clock face to the street, ten past ten.
        static void Clock(Vector3 at, float r)
        {
            Disc(at, r, 0.03f, Swatch.TimberDark, Swatch.TimberDark);
            Disc(at + Vector3.back * 0.03f, r * 0.86f, 0.012f, Swatch.Snow, Swatch.Snow);
            var c = at + Vector3.back * 0.05f;
            body.Beam(c, c + new Vector3(-r * 0.42f, r * 0.3f, 0f), r * 0.13f, Swatch.FeltBlack);
            body.Beam(c, c + new Vector3(r * 0.56f, r * 0.4f, 0f), r * 0.1f, Swatch.FeltBlack);
        }

        // The University: a brick hall behind white columns, an iron dome with a telescope out of its slit, and a great open
        // book over the door.
        static void University(Spec s, Swatch team)
        {
            Foundation(1.9f, 1.8f, 0.14f);
            const float b = 0.14f, fz = -0.12f, wall = 0.9f;
            body.Block(new Vector3(0, b, 0.38f), new Vector3(1.74f, wall, 1.0f), Swatch.Brick);
            Roof(new Vector3(0, b + wall, 0.38f), 1.74f, 1.0f, 0.34f, 0.08f, Swatch.Shingle, Swatch.Brick, true, Swatch.TimberDark, 66);
            for (int e = -1; e <= 1; e += 2)
            {
                Opening(e * 0.64f, b + 0.3f, fz, 0.26f, 0.4f);
                body.Block(new Vector3(e * 0.84f, b, fz - 0.02f), new Vector3(0.1f, wall, 0.08f), Swatch.Paint);
                for (int i = 0; i < 2; i++) body.Cylinder(new Vector3(e * (0.2f + i * 0.24f), b, -0.5f), 0.055f, 0.048f, 0.78f, 8, Swatch.Paint, Swatch.Paint);
            }
            Opening(0, b, fz, 0.34f, 0.62f, team, Swatch.Paint);
            body.Block(new Vector3(0, b + 0.78f, -0.34f), new Vector3(1.14f, 0.12f, 0.5f), Swatch.Paint);
            Steps(0, -0.94f, 1.1f, 3, b);
            // The book, leaning back on the portico: covers in the side's colour, two pages, lines of print.
            body.Push(Matrix4x4.TRS(new Vector3(0, b + 0.92f, -0.5f), Quaternion.Euler(48f, 0f, 0f), Vector3.one));
            for (int e = -1; e <= 1; e += 2)
            {
                body.Push(Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, e * -12f, 0f), Vector3.one));
                body.Block(new Vector3(e * 0.31f, 0f, 0.03f), new Vector3(0.62f, 0.6f, 0.04f), team);
                body.Block(new Vector3(e * 0.285f, 0.04f, -0.02f), new Vector3(0.55f, 0.52f, 0.07f), Swatch.Snow);
                for (int i = 0; i < 4; i++) body.Block(new Vector3(e * 0.29f, 0.12f + i * 0.11f, -0.057f), new Vector3(0.4f, 0.035f, 0.01f), Swatch.Felt);
                body.Pop();
            }
            body.Pop();
            // The dome on its drum: one gore open and dark, the telescope out of it.
            var d = new Vector3(0f, b + 0.96f, 0.46f);
            body.Cylinder(d, 0.5f, 0.5f, 0.34f, 16, Swatch.Paint, Swatch.Paint);
            body.Cylinder(d + Vector3.up * 0.32f, 0.55f, 0.55f, 0.05f, 16, Swatch.TimberDark, Swatch.TimberDark);
            body.Drape((u, v) =>
            {
                float a = (u + 1f / 32f) * Mathf.PI * 2f, up = v * Mathf.PI * 0.5f;
                return d + new Vector3(Mathf.Cos(a) * Mathf.Sin(up) * 0.52f, 0.36f + Mathf.Cos(up) * 0.5f, -Mathf.Sin(a) * Mathf.Sin(up) * 0.52f);
            }, 16, 6, g => g == 0 ? Swatch.FeltBlack : g % 4 == 0 ? Swatch.TimberDark : Swatch.Tin, Vector3.left);
            body.Push(Matrix4x4.TRS(d + Vector3.up * 0.4f, Quaternion.FromToRotation(Vector3.up, new Vector3(0.74f, 0.6f, -0.28f).normalized), Vector3.one));
            body.Cylinder(new Vector3(0, 0.3f, 0), 0.075f, 0.075f, 0.4f, 10, Swatch.Brass, Swatch.Brass);
            body.Cylinder(new Vector3(0, 0.7f, 0), 0.1f, 0.105f, 0.34f, 10, Swatch.Brass, Swatch.Window);
            for (int i = 0; i < 2; i++) body.Cylinder(new Vector3(0, 0.68f + i * 0.33f, 0), 0.12f, 0.12f, 0.045f, 10, Swatch.Iron, Swatch.Iron, false);
            body.Pop();
            FlagPole(s, new Vector3(-0.72f, b + wall + 0.1f, 0.7f), 0.85f);
            s.OwnTop = true;
            doorX = 0f;
        }

        // The Monastery: a cloister round a green court with the relics' golden shrine in its middle, and at the back the
        // chapel, whose front stands up as a wall with three bells in its arches.
        static void Monastery(Spec s, Swatch team)
        {
            Foundation(2.85f, 2.8f, 0.1f);
            const float b = 0.1f, fz = 0.42f;
            // The chapel.
            body.Block(new Vector3(0, b, 0.9f), new Vector3(2.6f, 0.95f, 0.9f), Swatch.Adobe);
            Roof(new Vector3(0, b + 0.95f, 0.9f), 2.6f, 0.9f, 0.5f, 0.1f, Swatch.Shingle, Swatch.Adobe, true, Swatch.TimberDark, 67);
            // The bell wall.
            body.Block(new Vector3(0, b, fz), new Vector3(1.5f, 1.3f, 0.24f), Swatch.Adobe);
            body.Block(new Vector3(0, b + 1.3f, fz), new Vector3(1.6f, 0.07f, 0.32f), Swatch.Paint);
            for (int e = -1; e <= 1; e += 2)
            {
                Archway(new Vector3(e * 0.35f, b + 1.37f, fz), 0.7f, 0.66f, 0.24f, 0.44f, Swatch.Adobe);
                Bell(new Vector3(e * 0.35f, b + 1.42f, fz), 0.18f);
                body.Cylinder(new Vector3(e * 0.79f, b + 1.37f, fz), 0.12f, 0.02f, 0.3f, 8, Swatch.Paint, Swatch.Paint);
                Banner(new Vector3(e * 0.52f, b + 1.24f, fz - 0.13f), 0.28f, 0.66f, team);
            }
            body.Block(new Vector3(0, b + 2.03f, fz), new Vector3(1.48f, 0.07f, 0.32f), Swatch.Paint);
            Archway(new Vector3(0, b + 2.1f, fz), 0.76f, 0.7f, 0.24f, 0.46f, Swatch.Adobe);
            Bell(new Vector3(0, b + 2.16f, fz), 0.19f);
            body.Gable(new Vector3(0, b + 2.8f, fz), 0.76f, 0.24f, 0.2f, 0.06f, Swatch.Shingle, Swatch.Adobe, false);
            Star(body, new Vector3(0, b + 3.16f, fz), 0.16f, 0.04f, Swatch.Brass);
            Opening(0, b, fz - 0.12f, 0.42f, 0.7f, Swatch.TimberDark, Swatch.Paint);
            // The cloister: arches in front, a wing down each side, the gate in the middle.
            for (int e = -1; e <= 1; e += 2)
            {
                for (int i = 0; i < 2; i++) Archway(new Vector3(e * (0.5f + i * 0.44f), b, -1.18f), 0.44f, 0.62f, 0.14f, 0.3f, Swatch.Adobe);
                body.Block(new Vector3(e * 1.36f, b, -0.36f), new Vector3(0.12f, 0.62f, 1.76f), Swatch.Adobe);
                Slab(new Vector3(e * 0.8f - 0.52f, b + 0.6f, -1.3f), new Vector3(e * 0.8f + 0.52f + 0.1f * e, b + 0.6f, -1.3f), new Vector3(e * 0.8f + 0.52f + 0.1f * e, b + 0.72f, -0.92f), new Vector3(e * 0.8f - 0.52f, b + 0.72f, -0.92f), 0.05f, Swatch.Shingle);
                float x0 = e < 0 ? -1.44f : 0.98f, x1 = x0 + 0.46f, y0 = b + (e < 0 ? 0.74f : 0.6f), y1 = b + (e < 0 ? 0.6f : 0.74f);
                Slab(new Vector3(x0, y0, -0.92f), new Vector3(x1, y1, -0.92f), new Vector3(x1, y1, 0.44f), new Vector3(x0, y0, 0.44f), 0.05f, Swatch.Shingle);
                for (int i = 0; i < 3; i++) Post(e * 1.02f, -0.7f + i * 0.5f, b, b + 0.62f, 0.09f, Swatch.Adobe);
                body.Beam(new Vector3(e * 0.32f, b + 0.64f, -1.31f), new Vector3(e * 1.44f, b + 0.64f, -1.31f), 0.09f, Swatch.TimberDark);
                body.Beam(new Vector3(e * 0.96f, b + 0.62f, -0.94f), new Vector3(e * 0.96f, b + 0.62f, 0.3f), 0.09f, Swatch.Paint);
            }
            Archway(new Vector3(0, b, -1.2f), 0.62f, 0.94f, 0.2f, 0.42f, Swatch.Adobe);
            body.Gable(new Vector3(0, b + 0.94f, -1.2f), 0.62f, 0.2f, 0.18f, 0.06f, Swatch.Shingle, Swatch.Adobe, false);
            Steps(0, -1.44f, 0.6f, 2, b);
            // The court: a painted floor, four green beds, the shrine between them.
            body.Block(new Vector3(0, b, -0.32f), new Vector3(1.96f, 0.02f, 1.3f), Swatch.Paint, Swatch.Paint);
            for (int i = 0; i < 4; i++) body.Block(new Vector3(i % 2 == 0 ? -0.56f : 0.56f, b, i < 2 ? -0.66f : -0.04f), new Vector3(0.6f, 0.08f, 0.38f), Swatch.Juniper);
            var q = new Vector3(0, b, -0.35f);
            body.Cylinder(q, 0.24f, 0.2f, 0.22f, 8, Swatch.Stone, Swatch.Stone);
            body.Block(q + Vector3.up * 0.22f, new Vector3(0.28f, 0.16f, 0.2f), Swatch.Brass);
            body.Block(q + Vector3.up * 0.38f, new Vector3(0.2f, 0.06f, 0.13f), Swatch.GoldFleck);
            for (int e = -1; e <= 1; e += 2) body.Blob(new Vector3(e * 0.94f, b + 0.6f, 0.26f), new Vector3(0.15f, 0.62f, 0.15f), 9, 7, Swatch.Pine, 0.1f, 4 + e);
            FlagPole(s, new Vector3(1.2f, b + 1.0f, 1.2f), 1.0f);
            doorX = 0f;
        }

        // A stretch of wall with a round-headed way through it, from the middle of its foot: two piers and the curved head.
        static void Archway(Vector3 foot, float w, float h, float thick, float open, Swatch s)
        {
            float half = open * 0.5f, pier = (w - open) * 0.5f, spring = h - half - 0.1f;
            for (int e = -1; e <= 1; e += 2) body.Block(foot + new Vector3(e * (half + pier * 0.5f), 0f, 0f), new Vector3(pier, h, thick), s);
            int n = body.Fine ? 10 : 4;
            for (int i = 0; i < n; i++)
            {
                float a0 = Mathf.PI * i / n, a1 = Mathf.PI * (i + 1) / n;
                var p0 = new Vector3(-Mathf.Cos(a0) * half, spring + Mathf.Sin(a0) * half, 0f); var p1 = new Vector3(-Mathf.Cos(a1) * half, spring + Mathf.Sin(a1) * half, 0f);
                var t0 = new Vector3(p0.x, h, 0f); var t1 = new Vector3(p1.x, h, 0f);
                Vector3 f = foot + Vector3.back * thick * 0.5f, k = foot + Vector3.forward * thick * 0.5f;
                body.Quad(f + p0, f + t0, f + t1, f + p1, s);
                body.Quad(k + p1, k + t1, k + t0, k + p0, s);
                body.Quad(k + p0, f + p0, f + p1, k + p1, s, 0f, 0.3f);
            }
            body.Block(foot + Vector3.up * (h - 0.02f), new Vector3(open + 0.02f, 0.02f, thick), s);
        }

        static void Bell(Vector3 foot, float r)
        {
            body.Cylinder(foot, r, r * 0.74f, r * 0.5f, 10, Swatch.Brass, Swatch.Brass, false);
            body.Cylinder(foot + Vector3.up * r * 0.5f, r * 0.74f, r * 0.36f, r * 0.9f, 10, Swatch.Brass, Swatch.Brass);
            body.Beam(foot + Vector3.up * r * 1.3f, foot + Vector3.up * r * 2.2f, 0.05f, Swatch.TimberDark);
        }
    }
}
