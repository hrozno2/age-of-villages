using UnityEngine;

namespace AgeOfVillages.View
{
    // Three more buildings with an outline of their own (the table is in PlaceholderModels.BuildHouses.cs). Each has one big
    // thing that names it from the play camera: a ring, antlers, a railway track.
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
    }
}
