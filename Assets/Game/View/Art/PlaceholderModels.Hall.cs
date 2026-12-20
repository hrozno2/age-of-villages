using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The town hall in its three tiers, the same house growing up with its town: a log meeting hall with a shed and a
    /// woodpile; then a whitewashed hall behind a false front, with a balcony and an office wing; then a brick and
    /// painted hall with two wings, a full gallery and a clock tower over the street.
    /// </summary>
    public static partial class PlaceholderModels
    {
        /// <summary>The model of a hall at a tier (1 to 3).</summary>
        public static string HallModel(int tier) { return tier >= 3 ? "townhall3" : tier == 2 ? "townhall2" : "townhall"; }

        static int HallTierOf(string id) { return id == "townhall" ? 1 : id == "townhall2" ? 2 : id == "townhall3" ? 3 : 0; }

        static float TownHall(Spec s, Swatch team, int tier)
        {
            return tier == 1 ? HallOfLogs(s, team) : tier == 2 ? HallOfBoards(s, team) : HallOfBrick(s, team);
        }

        // Tier 1: logs under silvered shakes, but already the biggest roof in town: a painted bell tower stands on its front
        // gable with the side's banner, and a veranda runs the whole width over a deck and broad steps.
        static float HallOfLogs(Spec s, Swatch team)
        {
            const float b = 0.2f, fz = -0.5f, d = 1.72f, zc = fz + d * 0.5f, w = 2.16f, wall = 1.28f, rise = 1.0f;
            body.Block(new Vector3(0, 0, zc), new Vector3(w + 0.16f, b, d + 0.14f), Swatch.Stone, Swatch.Stone);
            body.Block(new Vector3(0, b, zc), new Vector3(w, wall, d), Swatch.Timber);
            // Log ends crossing at the corners, and the dark seams between the logs.
            for (int i = 0; i < 4; i++)
            {
                float y = b + 0.06f + i * 0.31f;
                for (int sx = -1; sx <= 1; sx += 2)
                    body.Block(new Vector3(sx * (w * 0.5f - 0.04f), y, fz - 0.07f), new Vector3(0.16f, 0.15f, 0.16f), Swatch.TimberDark);
                body.Block(new Vector3(0, y + 0.15f, fz - 0.012f), new Vector3(w, 0.025f, 0.03f), Swatch.TimberDark);
            }
            Roof(new Vector3(0, b + wall, zc), w, d, rise, 0.17f, Swatch.Cedar, Swatch.Weathered, false, Swatch.TimberDark, 4);
            Opening(-0.56f, b + wall + 0.08f, fz - 0.01f, 0.26f, 0.3f);
            Opening(0.56f, b + wall + 0.08f, fz - 0.01f, 0.26f, 0.3f);
            // The veranda.
            Deck(0, -0.88f, 2.3f, 0.72f, b, 9);
            Lean(-1.2f, 1.2f, -1.3f, b + 0.9f, fz, b + 1.14f, Swatch.Cedar);
            for (int i = 0; i < 4; i++) Post(-1.08f + i * 0.72f, -1.18f, b, b + 0.92f, 0.085f, Swatch.Paint);
            Valance(new Vector3(0, b + 0.92f, -1.315f), 2.36f, 0.17f, 11, team);
            Rail(new Vector3(-1.08f, b, -1.18f), new Vector3(-0.4f, b, -1.18f), 0.26f, 4, Swatch.Paint);
            Rail(new Vector3(0.4f, b, -1.18f), new Vector3(1.08f, b, -1.18f), 0.26f, 4, Swatch.Paint);
            Opening(0, b, fz - 0.02f, 0.58f, 0.8f, team, Swatch.Paint);
            Opening(-0.72f, b + 0.34f, fz - 0.02f, 0.36f, 0.4f);
            Opening(0.72f, b + 0.34f, fz - 0.02f, 0.36f, 0.4f);
            Steps(0, -1.46f, 0.8f, 2, 0.15f);
            LampBox(new Vector3(-0.36f, b + 0.58f, -1.25f));
            LampBox(new Vector3(0.36f, b + 0.58f, -1.25f));
            // The bell tower that calls the town, the banner down its face, the flag over all.
            var tower = new Vector3(0, b + wall + 0.5f, fz + 0.1f);
            body.Block(tower, new Vector3(0.6f, 0.84f, 0.6f), Swatch.Paint, Swatch.Paint);
            body.Block(tower + Vector3.up * 0.8f, new Vector3(0.7f, 0.07f, 0.7f), Swatch.TimberDark, Swatch.TimberDark);
            Banner(tower + new Vector3(0, 0.76f, -0.33f), 0.36f, 0.74f, team);
            float tip = BellCote(tower + Vector3.up * 0.86f, 0.5f, 0.4f, 0.44f, Swatch.Paint, Swatch.Shingle);
            FlagPole(s, new Vector3(0, tip - 0.04f, tower.z), 0.6f);
            // A tool shed on the left, a stovepipe, and the yard: wood, a stump and axe, barrels, a cart wheel.
            body.Block(new Vector3(-1.28f, 0.04f, 0.56f), new Vector3(0.42f, 0.78f, 0.9f), Swatch.Plank);
            Slab(new Vector3(-1.54f, 0.74f, 0.04f), new Vector3(-1.06f, 1.0f, 0.04f), new Vector3(-1.06f, 1.0f, 1.08f), new Vector3(-1.54f, 0.74f, 1.08f), 0.05f, Swatch.Cedar);
            Opening(-1.28f, 0.05f, 0.1f, 0.26f, 0.54f, Swatch.TimberDark, Swatch.Timber);
            StovePipe(s, new Vector3(0.66f, b + wall + 0.2f, 0.82f), 0.78f, true);
            WoodPile(new Vector3(1.32f, 0.01f, 0.5f), 0.34f, 4);
            WoodPile(new Vector3(1.32f, 0.01f, 0.82f), 0.34f, 3);
            body.Cylinder(new Vector3(1.32f, 0, -0.2f), 0.14f, 0.13f, 0.2f, 8, Swatch.Bark, Swatch.Plank);
            body.Beam(new Vector3(1.32f, 0.2f, -0.2f), new Vector3(1.46f, 0.5f, -0.24f), 0.03f, Swatch.Timber);
            body.Block(new Vector3(1.3f, 0.19f, -0.2f), new Vector3(0.14f, 0.09f, 0.035f), Swatch.Iron);
            Barrel(new Vector3(-1.32f, 0, -0.1f));
            Barrel(new Vector3(-1.34f, 0, -0.36f), 0.85f);
            CartWheel(new Vector3(-1.36f, 0.26f, -0.66f), 0.27f, Quaternion.Euler(12f, 62f, 0f));
            doorX = 0f;
            return 3.75f;
        }

        // Tier 2: limewashed boards, a tall painted front with a cornice, a balcony on posts, an office wing.
        static float HallOfBoards(Spec s, Swatch team)
        {
            const float b = 0.16f, fz = -0.46f, zc = 0.34f, w = 1.75f, d = 1.6f, wall = 1.84f;
            Foundation(2.8f, 2.5f, b);
            body.Block(new Vector3(-0.2f, b, zc), new Vector3(w, wall, d), Swatch.Weathered);
            Frame(new Vector3(-0.2f, b, zc), w, wall, d, Swatch.TimberDark);
            Roof(new Vector3(-0.2f, b + wall, zc + 0.06f), w, d, 0.72f, 0.06f, Swatch.Shingle, Swatch.Weathered, false, Swatch.TimberDark, 9);
            // The false front: boards stepped up to a crown, a cornice, the crest board.
            const float ff = fz - 0.1f;
            body.Block(new Vector3(-0.2f, b, ff), new Vector3(1.95f, wall + 0.62f, 0.1f), Swatch.Paint, Swatch.Paint);
            body.Block(new Vector3(-0.2f, b + wall + 0.62f, ff), new Vector3(1.1f, 0.26f, 0.1f), Swatch.Paint, Swatch.Paint);
            body.Block(new Vector3(-0.2f, b + wall + 0.58f, ff - 0.03f), new Vector3(2.04f, 0.07f, 0.2f), Swatch.TimberDark);
            body.Block(new Vector3(-0.2f, b + wall + 0.86f, ff - 0.02f), new Vector3(1.18f, 0.06f, 0.18f), Swatch.TimberDark);
            CrestBoard(new Vector3(-0.2f, b + wall + 0.1f, ff - 0.08f), 1.2f, 0.4f, team);
            // Street floor, then the balcony and its two glazed doors.
            Opening(-0.2f, b, ff - 0.06f, 0.5f, 0.72f, team, Swatch.TimberDark);
            Opening(-0.82f, b + 0.28f, ff - 0.06f, 0.36f, 0.36f);
            Opening(0.42f, b + 0.28f, ff - 0.06f, 0.36f, 0.36f);
            const float bal = b + 0.94f;
            body.Block(new Vector3(-0.2f, bal, -0.88f), new Vector3(2.04f, 0.07f, 0.66f), Swatch.Plank, Swatch.Plank, true);
            for (int i = 0; i < 4; i++) Post(-1.14f + i * 0.627f, -1.14f, b - 0.04f, bal, 0.075f, Swatch.TimberDark);
            Rail(new Vector3(-1.18f, bal + 0.07f, -1.16f), new Vector3(0.78f, bal + 0.07f, -1.16f), 0.28f, 10, Swatch.Paint);
            Valance(new Vector3(-0.2f, bal + 0.02f, -1.225f), 2.02f, 0.16f, 11, team);
            Opening(-0.62f, bal + 0.07f, ff - 0.06f, 0.3f, 0.5f);
            Opening(0.22f, bal + 0.07f, ff - 0.06f, 0.3f, 0.5f);
            Deck(-0.1f, -0.92f, 2.6f, 0.66f, b, 11);
            Steps(-0.2f, -1.4f, 0.7f, 2, 0.14f);
            // The office wing on the right, its own little roof, a brick chimney.
            body.Block(new Vector3(1.04f, b, 0.36f), new Vector3(0.74f, 0.92f, 1.2f), Swatch.Plank);
            Roof(new Vector3(1.04f, b + 0.92f, 0.36f), 0.74f, 1.2f, 0.4f, 0.1f, Swatch.Cedar, Swatch.Plank, false, Swatch.TimberDark, 5);
            Opening(1.04f, b + 0.28f, -0.25f, 0.34f, 0.36f);
            Chimney(s, new Vector3(1.4f, 0, 0.62f), 0.2f, 1.95f, Swatch.Brick, Swatch.Stone);
            // Louvred cupola with the bell, the flag over all.
            body.Block(new Vector3(-0.2f, b + wall + 0.42f, 0.3f), new Vector3(0.52f, 0.5f, 0.52f), Swatch.Paint);
            for (int i = 0; i < 2; i++) body.Block(new Vector3(-0.2f, b + wall + 0.62f + i * 0.12f, 0.035f), new Vector3(0.36f, 0.05f, 0.03f), Swatch.TimberDark);
            float tip = BellCote(new Vector3(-0.2f, b + wall + 0.92f, 0.3f), 0.48f, 0.4f, 0.42f, Swatch.Paint, Swatch.Shingle);
            FlagPole(s, new Vector3(-0.2f, tip - 0.04f, 0.3f), 0.76f);
            LampPost(0.95f, -1.3f, 0.86f);
            Lantern(new Vector3(-0.62f, bal - 0.02f, -1.02f));
            Trough(new Vector3(-1.28f, 0, 0.05f), 0.6f, false);
            Barrel(new Vector3(-1.28f, 0, 0.62f));
            NoticeBoard(1.18f, -0.72f, team);
            doorX = -0.2f;
            return 4.2f;
        }

        // Tier 3: brick below and paint above, two parapet wings, a gallery the whole width, the clock tower.
        static float HallOfBrick(Spec s, Swatch team)
        {
            const float b = 0.18f, fz = -0.4f, zc = 0.42f, w = 1.5f, d = 1.6f, low = 0.98f, wall = 2.0f;
            Foundation(2.9f, 2.7f, b);
            body.Block(new Vector3(0, b, zc), new Vector3(w, low, d), Swatch.Brick);
            body.Block(new Vector3(0, b + low, zc), new Vector3(w, wall - low, d), Swatch.Paint);
            Frame(new Vector3(0, b + low, zc), w, wall - low, d, Swatch.TimberDark);
            Roof(new Vector3(0, b + wall, zc), w, d, 0.66f, 0.14f, Swatch.Shingle, Swatch.Paint, false, Swatch.TimberDark, 13);
            // Wings: brick shops with parapets, cornices and tall windows.
            for (int sx = -1; sx <= 1; sx += 2)
            {
                float x = sx * 1.06f;
                body.Block(new Vector3(x, b, 0.42f), new Vector3(0.68f, 1.28f, 1.5f), Swatch.Brick, Swatch.TimberDark);
                body.Block(new Vector3(x, b + 1.28f, -0.3f), new Vector3(0.72f, 0.2f, 0.08f), Swatch.Brick, Swatch.Stone);
                body.Block(new Vector3(x, b + 1.46f, -0.32f), new Vector3(0.8f, 0.06f, 0.16f), Swatch.Stone);
                body.Block(new Vector3(sx * 1.38f, b + 1.28f, 0.42f), new Vector3(0.06f, 0.12f, 1.5f), Swatch.Stone);
                Opening(x, b + 0.22f, fz + 0.05f, 0.4f, 0.48f);
                Opening(x - 0.13f, b + 0.96f, fz + 0.05f, 0.17f, 0.24f);
                Opening(x + 0.13f, b + 0.96f, fz + 0.05f, 0.17f, 0.24f);
                LampPost(sx * 1.34f, -1.34f, 1.0f);
            }
            // The gallery: a deck the whole width, a balcony over the door hung with cloth.
            const float bal = b + 0.98f;
            Deck(0, -0.86f, 2.8f, 0.74f, b, 12);
            body.Block(new Vector3(0, bal, -0.8f), new Vector3(1.66f, 0.07f, 0.7f), Swatch.Plank, Swatch.Plank, true);
            for (int i = 0; i < 4; i++) Post(-0.76f + i * 0.507f, -1.08f, b, bal, 0.08f, Swatch.Paint);
            Rail(new Vector3(-0.8f, bal + 0.07f, -1.1f), new Vector3(0.8f, bal + 0.07f, -1.1f), 0.28f, 9, Swatch.Paint);
            Valance(new Vector3(0, bal + 0.02f, -1.165f), 1.66f, 0.17f, 9, team);
            Opening(0, b, fz - 0.02f, 0.54f, 0.76f, team, Swatch.Stone);
            body.Block(new Vector3(0, b, fz - 0.07f), new Vector3(0.02f, 0.76f, 0.02f), Swatch.TimberDark);
            Opening(-0.52f, b + 0.24f, fz - 0.02f, 0.28f, 0.44f);
            Opening(0.52f, b + 0.24f, fz - 0.02f, 0.28f, 0.44f);
            Opening(-0.55f, bal + 0.12f, fz - 0.02f, 0.24f, 0.5f);
            Opening(0.55f, bal + 0.12f, fz - 0.02f, 0.24f, 0.5f);
            Steps(0, -1.44f, 0.9f, 2, 0.16f);
            // The clock tower standing out of the front: shaft, banner, a face each way, belfry, spire.
            const float tz = -0.24f, shaft = b + 3.02f;
            body.Block(new Vector3(0, bal + 0.07f, tz), new Vector3(0.66f, shaft - bal - 0.07f, 0.6f), Swatch.Paint);
            for (int sx = -1; sx <= 1; sx += 2) body.Block(new Vector3(sx * 0.31f, bal + 0.07f, tz - 0.29f), new Vector3(0.08f, shaft - bal - 0.07f, 0.06f), Swatch.TimberDark);
            Banner(new Vector3(0, b + 2.2f, tz - 0.32f), 0.36f, 0.84f, team);
            for (int i = 0; i < 4; i++)
            {
                if (i == 2) continue; // the back, never seen
                body.Push(new Vector3(0, b + 2.62f, tz), i * 90f);
                float o = i == 0 ? -0.3f : -0.33f;
                body.Block(new Vector3(0, -0.24f, o), new Vector3(0.48f, 0.48f, 0.04f), Swatch.TimberDark);
                body.Block(new Vector3(0, -0.2f, o - 0.02f), new Vector3(0.4f, 0.4f, 0.03f), Swatch.Canvas);
                body.Beam(new Vector3(0, 0, o - 0.045f), new Vector3(0, 0.15f, o - 0.045f), 0.03f, Swatch.FeltBlack);
                body.Beam(new Vector3(0, 0, o - 0.045f), new Vector3(0.1f, -0.05f, o - 0.045f), 0.03f, Swatch.FeltBlack);
                body.Pop();
            }
            body.Block(new Vector3(0, shaft, tz), new Vector3(0.8f, 0.08f, 0.76f), Swatch.TimberDark);
            float tip = BellCote(new Vector3(0, shaft + 0.08f, tz), 0.6f, 0.44f, 0.78f, Swatch.Paint, Swatch.Shingle);
            body.Beam(new Vector3(0, tip - 0.05f, tz), new Vector3(0, tip + 0.28f, tz), 0.03f, Swatch.Brass);
            body.Blob(new Vector3(0, tip + 0.02f, tz), Vector3.one * 0.06f, 6, 3, Swatch.Brass);
            // Flags on both wings, chimneys behind, freight by the side door.
            for (int sx = -1; sx <= 1; sx += 2)
            {
                FlagPole(s, new Vector3(sx * 1.06f, b + 1.5f, -0.3f), 0.85f);
                body.Block(new Vector3(sx * 0.98f, b + 1.28f, 0.86f), new Vector3(0.24f, 0.75f, 0.24f), Swatch.Brick, Swatch.Iron);
                body.Block(new Vector3(sx * 0.98f, b + 2.0f, 0.86f), new Vector3(0.3f, 0.06f, 0.3f), Swatch.Stone);
            }
            s.Smoke.Add(new Vector3(0.98f, b + 2.2f, 0.86f));
            Barrel(new Vector3(1.0f, b, -0.72f), 0.8f);
            Crate(new Vector3(-1.04f, b, -0.72f), 0.24f, 14f);
            return 4.75f;
        }

        // The Kin's lodge keeps its shape and gathers smaller lodges, then a second totem, as the town grows.
        static void LodgeGrowth(Spec s, Swatch team, int tier)
        {
            for (int i = 0; i < (tier - 1) * 2; i++)
            {
                float sx = i % 2 == 0 ? -1f : 1f, z = i < 2 ? 1.02f : -0.62f, r = i < 2 ? 0.42f : 0.34f;
                var t = new Vector3(sx * (1.5f - r), 0.04f, z);
                body.Cylinder(t, r, 0.05f, r * 2.9f, 8, Swatch.Weathered, Swatch.Weathered, false, 20f);
                body.Cylinder(t + Vector3.up * (r * 0.9f), r * 0.73f, r * 0.64f, 0.12f, 8, i < 2 ? team : Swatch.Paint, team, false, 20f);
                for (int j = 0; j < 3; j++)
                {
                    float a = j * Mathf.PI * 2f / 3f + 0.4f;
                    var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    body.Beam(t + d * (r * 0.9f), t + Vector3.up * (r * 3.6f) - d * 0.06f, 0.03f, Swatch.Timber);
                }
                body.Block(t + new Vector3(0, 0, -r * 0.82f), new Vector3(0.2f, 0.34f, 0.04f), Swatch.Window);
            }
            if (tier < 3) return;
            var p = new Vector3(1.05f, 0, -1.2f);
            body.Cylinder(p, 0.12f, 0.1f, 2.9f, 6, Swatch.Timber, Swatch.Timber);
            body.Block(p + Vector3.up * 1.2f, new Vector3(0.3f, 0.28f, 0.28f), team, team);
            body.Block(p + Vector3.up * 2.1f, new Vector3(0.32f, 0.3f, 0.3f), Swatch.Paint, Swatch.Paint);
            body.Block(p + Vector3.up * 2.45f, new Vector3(0.8f, 0.1f, 0.14f), Swatch.Timber, Swatch.Timber);
            FlagPole(s, p + Vector3.up * 2.9f, 0.6f);
            Valance(new Vector3(0, 1.95f, -1.1f), 1.9f, 0.2f, 9, team);
        }
    }
}
