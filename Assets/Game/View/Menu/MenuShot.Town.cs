using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    // The title's backdrop: a frontier town round its square at the end of the day, seen from just over the near
    // roofs, the camera drifting slowly.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed partial class MenuShot
    {
        /// <summary>The town's name for the caption (from frontend.json, drawn with the shot).</summary>
        public string TownName { get; private set; }

        static bool Low { get { return GraphicsQuality.Current == GraphicsQuality.Level.Low; } }

        // One building of the town: where it stands and which way its front looks (0 toward the camera, positive to the left).
        struct Lot
        {
            public string Id; public float X, Z, Yaw; public bool Porch;
            public Lot(string id, float x, float z, float yaw, bool porch = false) { Id = id; X = x; Z = z; Yaw = yaw; Porch = porch; }
        }

        // A small town grown round a square at the bend of its street: the hall at the head, shops round it each turned its
        // own way, yards and houses behind them, backs and sheds near the camera. The street comes in past the camera,
        // crosses the square and runs out to the right toward the low sun. The left third lies under the menu.
        static readonly Lot[] Lots =
        {
            new Lot("townhall", 4.4f, 9.6f, -16f, true),
            new Lot("saloon", 0.4f, 6.4f, -46f, true), new Lot("bank", -1.9f, 2.2f, -66f, true),
            new Lot("docsoffice", 8.2f, 10.2f, 10f, true), new Lot("market", 9.0f, 2.6f, 58f),
            new Lot("chapel", 13.4f, 11.4f, 28f), new Lot("smithy", 13.0f, 4.6f, 74f),
            new Lot("house", -2.6f, 8.4f, 24f), new Lot("house", -6.4f, 5.4f, -30f), new Lot("house", -5.6f, 12.6f, 12f),
            new Lot("stable", 9.4f, 16.0f, 22f), new Lot("house", 13.8f, 17.2f, -14f), new Lot("house", 18.6f, 13.6f, 40f),
            new Lot("farm", 20.5f, 20f, 10f), new Lot("windmill", 17.2f, 21f, 20f), new Lot("house", 24f, 18f, -20f),
            // Near the camera: backs, big at the bottom of the picture.
            new Lot("stable", -1.7f, -3.0f, 152f), new Lot("house", -5.2f, -3.4f, 200f),
        };

        // The street's middle line, from behind the camera through the square and out toward the sun.
        static readonly Vector2[] Street =
        {
            new Vector2(2.2f, -16f), new Vector2(2.6f, -8f), new Vector2(3.0f, -2f), new Vector2(4.6f, 3.4f), new Vector2(8.6f, 6.6f),
            new Vector2(15f, 8.2f), new Vector2(21.5f, 12f), new Vector2(29f, 26f), new Vector2(40f, 60f), new Vector2(62f, 130f),
        };
        static readonly Vector2[] Lane = { new Vector2(4.4f, 4f), new Vector2(2.2f, 10f), new Vector2(0.4f, 14f), new Vector2(1.6f, 21f) };
        static readonly Vector2 Square = new Vector2(5.2f, 4.2f);

        static float Along(Vector2[] line, Vector2 p)
        {
            float best = 1e9f;
            for (int i = 0; i + 1 < line.Length; i++)
            {
                var d = line[i + 1] - line[i];
                float t = Mathf.Clamp01(Vector2.Dot(p - line[i], d) / d.sqrMagnitude);
                best = Mathf.Min(best, (p - line[i] - d * t).sqrMagnitude);
            }
            return Mathf.Sqrt(best);
        }

        Vector3 townCam, townLook;
        int looks;

        static float RailZ(float x) { return 21.5f - x * 0.1f; }

        // Where no tree stands: the town and its line.
        static bool InTown(float x, float z)
        {
            if (x > -9f && x < 27f && z > -8f && z < 17f) return true;
            return Built(x, z);
        }

        // Where no grass grows: the street and the square, under the houses, the railway.
        static bool Built(float x, float z)
        {
            var p = new Vector2(x, z);
            if (Along(Street, p) < 1.5f || (p - Square).sqrMagnitude < 11f || Along(Lane, p) < 0.8f) return true;
            foreach (var l in Lots) if ((x - l.X) * (x - l.X) + (z - l.Z) * (z - l.Z) < (l.Id == "townhall" ? 5f : 2.6f)) return true;
            return Mathf.Abs(z - RailZ(x)) < 1.5f;
        }

        // How trodden the ground is: the street with its two wheel tracks, the square, the lane, the yard before each door.
        static float Trodden(float x, float z)
        {
            var p = new Vector2(x, z);
            float d = Along(Street, p) + (Mathf.PerlinNoise(x * 0.7f, z * 0.7f) - 0.5f) * 0.9f;
            float t = 1f - Mathf.SmoothStep(1f, 2.1f, d);
            t *= 1f - 0.4f * (1f - Mathf.SmoothStep(0.1f, 0.3f, Mathf.Abs(d - 0.62f)));
            if (x < -12f || x > 34f || z > 32f) return t;
            t = Mathf.Max(t, 0.95f * (1f - Mathf.SmoothStep(2.4f, 4.6f, (p - Square).magnitude + (Mathf.PerlinNoise(x * 0.5f + 9f, z * 0.5f) - 0.5f) * 2f)));
            t = Mathf.Max(t, 0.7f * (1f - Mathf.SmoothStep(0.5f, 1.3f, Along(Lane, p))));
            foreach (var l in Lots) t = Mathf.Max(t, 0.5f * (1f - Mathf.SmoothStep(1.6f, 3.2f, (p - new Vector2(l.X, l.Z)).magnitude + (Mathf.PerlinNoise(x * 0.8f + 3f, z * 0.8f) - 0.5f) * 1.4f)));
            return t;
        }

        void TownGround(ViewArt art, System.Random rng)
        {
            lamps.Clear();
            TownName = FrontendText.Load().Town(rng.Next(1000));
            DesertSheet(art, Trodden);
            Grass(art, rng, new Vector2(-9f, -9f), new Vector2(24f, 22f), Low ? 220 : 620, Built);
            Grass(art, rng, new Vector2(-24f, 16f), new Vector2(62f, 74f), Low ? 260 : 1500, Built);
            // A few junipers and a cottonwood, no forest: this is dry country.
            Woods(art, rng, new Vector2(-30f, 26f), new Vector2(60f, 70f), Low ? 4 : 10, 1.3f, InTown, 3);
            Tree(art, new Vector3(-3.8f, 0f, 14.8f), 1.5f, 51, 0.95f);
            Tree(art, new Vector3(16.4f, 0f, 9.4f), 1.3f, 53, 0.6f);
            // Layered buttes: two great ones close behind the town on either side of the sun's gap, others between and
            // beyond, each paler in the haze, and low tablelands all along the horizon so the plain never ends in a line.
            var near = new RockMesh();
            Mesa(near, new Vector3(5f, -1f, 94f), 14f, 26f, rng, 900);
            Mesa(near, new Vector3(74f, -1f, 84f), 16f, 32f, rng, 920);
            Mesa(near, new Vector3(-52f, -1f, 80f), 14f, 30f, rng, 940);
            RockObject(near, "Buttes", art, false);
            var far = new RockMesh();
            Mesa(far, new Vector3(-26f, -1f, 165f), 20f, 40f, rng, 960);
            Mesa(far, new Vector3(52f, -1f, 185f), 17f, 30f, rng, 980);
            Mesa(far, new Vector3(140f, -1f, 170f), 24f, 40f, rng, 1000);
            Mesa(far, new Vector3(-120f, -1f, 190f), 26f, 38f, rng, 1020);
            for (int i = 0; i < 11; i++)
                Butte(far, new Vector3(-230f + i * 50f + (float)rng.NextDouble() * 24f, -2f, 330f + (float)rng.NextDouble() * 50f), 26f + 12f * (float)rng.NextDouble(), 13f + 14f * (float)rng.NextDouble(), rng, 1100 + i * 20);
            RockObject(far, "Far buttes", art, false);
            Boulders(art, rng, new Vector3(25f, 0f, 28f), 1.6f, 600);
            Boulders(art, rng, new Vector3(-9f, 0f, 27f), 1.9f, 620);
            if (!Low) Boulders(art, rng, new Vector3(14.6f, 0f, -1.6f), 0.7f, 640);
        }

        void TownProps(ViewArt art, System.Random rng)
        {
            WindowGlow.Level = Time == TimeOfDay.Dusk ? 1f : 0.85f;
            var k = new MeshKit();
            foreach (var l in Lots)
            {
                if (Low && l.Z > 15f && l.Id == "house") continue;
                var go = TownBuilding(l.Id, new Vector3(l.X, 0f, l.Z), l.Yaw);
                if (go == null || !l.Porch) continue;
                var parts = go.GetComponent<ModelParts>();
                float w = parts != null ? parts.Footprint.x : 2f, d = parts != null ? parts.Footprint.y : 2f;
                // Boards before the door.
                k.Push(new Vector3(l.X, 0f, l.Z), l.Yaw);
                int n = Mathf.RoundToInt((w + 0.8f) / 0.26f);
                for (int i = 0; i < n; i++)
                    k.Block(new Vector3((i - (n - 1) * 0.5f) * 0.26f, -0.02f, -d * 0.5f - 0.42f), new Vector3(0.24f, 0.1f + 0.012f * (i % 3), 0.86f), i % 4 == 1 ? Swatch.Weathered : Swatch.Plank);
                k.Pop();
            }

            // The big near shapes: the railway's water tower standing half out of the picture on the right, two privies, a rail fence.
            k.Push(new Vector3(8.15f, 0f, -3.4f), 24f, 1.55f);
            PlaceholderModels.WaterTower(k, Vector3.zero, 0f, 7);
            k.Pop();
            Privy(k, new Vector3(4.5f, 0f, -3.7f), 196f);
            Privy(k, new Vector3(5.6f, 0f, -3.3f), 171f);
            Rails(k, new Vector3(3.9f, 0f, -4.4f), new Vector3(3.8f, 0f, -1.6f), new Vector3(5.6f, 0f, -0.6f), new Vector3(9.4f, 0f, -0.9f), new Vector3(13.5f, 0f, 0.4f));
            Rails(k, new Vector3(-4.2f, 0f, -0.9f), new Vector3(-2.4f, 0f, -0.5f), new Vector3(0.5f, 0f, -1.4f), new Vector3(1.1f, 0f, -3.4f));
            Rails(k, new Vector3(10.8f, 0f, 13.4f), new Vector3(12f, 0f, 19f), new Vector3(7.6f, 0f, 19.4f), new Vector3(7f, 0f, 14.6f));
            Rails(k, new Vector3(15.6f, 0f, 14.2f), new Vector3(21f, 0f, 16.6f), new Vector3(27f, 0f, 15.4f));
            Rails(k, new Vector3(-8f, 0f, 10f), new Vector3(-4f, 0f, 10.4f), new Vector3(-1.2f, 0f, 11.4f));

            // The match's own clutter round the square and in the yards.
            var goods = new (Clutter kind, float x, float z, float yaw)[]
            {
                (Clutter.HitchPost, 2.4f, 5.2f, -46f), (Clutter.TiedHorse, 2.9f, 4.5f, 40f), (Clutter.Barrels, -0.1f, 3.9f, 10f), (Clutter.Trough, 0.4f, 2.7f, -64f),
                (Clutter.Cart, 7.2f, 7.4f, 28f), (Clutter.Crates, 10.4f, 4.5f, 12f), (Clutter.Sacks, 8.0f, 4.1f, 40f), (Clutter.Barrel, 7.7f, 1.3f, 0f),
                (Clutter.Crate, 11.2f, 3.2f, 32f), (Clutter.Barrels, 6.6f, 9.0f, 60f), (Clutter.Bench, 6.4f, 7.7f, -14f), (Clutter.Hay, 0.6f, -2.6f, 20f),
                (Clutter.Barrow, -0.9f, -0.8f, 70f), (Clutter.Firewood, -3.4f, 5.9f, 24f), (Clutter.WashLine, -4.4f, 9.4f, 60f), (Clutter.Logs, 11.2f, 8.4f, 16f),
                (Clutter.Hay, 6.7f, -2.3f, 60f), (Clutter.Barrel, 3.7f, -4.0f, 0f), (Clutter.MilkCans, 2.4f, 7.7f, 0f), (Clutter.Wheel, 12.0f, 6.0f, 50f),
                (Clutter.Hay, 8.6f, 18.4f, 0f), (Clutter.Trough, 10.6f, 14.6f, 80f), (Clutter.Notice, 6.9f, 8.6f, -8f), (Clutter.Crates, 14.6f, 7.0f, 30f),
                (Clutter.Barrels, 16.6f, 12.6f, 0f), (Clutter.BrokenWagon, 21.5f, 9.2f, 130f), (Clutter.Signpost, 17.4f, 7.2f, 20f), (Clutter.Skeleton, 11.5f, -2.2f, 40f),
            };
            for (int i = 0; i < goods.Length; i++) Goods(k, goods[i].kind, new Vector3(goods[i].x, 0f, goods[i].z), goods[i].yaw, 20 + i);

            // The line behind the town on its gravel bank, slightly across the picture, and the train standing under steam.
            k.Push(new Vector3(0f, 0f, 21.5f), 5.7f);
            k.Taper(new Vector3(0f, -0.05f, 0f), new Vector2(260f, 4.6f), new Vector2(260f, 2.4f), 0.6f, Swatch.Stone, Swatch.Stone, Vector2.zero);
            Railway(k, 0f, 125f, 0.55f);
            k.Push(new Vector3(EngineX, 0.6f, 0f), 0f, 1.45f);
            Engine(k);
            for (int i = 0; i < 4; i++)
            {
                Car(k, new Vector3(-5.0f - i * 2.75f, 0f, 0f), i);
            }
            k.Pop();
            k.Pop();

            // The telegraph along the line and through the town, its lamps blue.
            Vector3? last = null;
            for (int i = 0; i < 9; i++)
            {
                float x = -22f + i * 9f;
                var at = new Vector3(x, 0f, RailZ(x) - 2.6f);
                k.Push(at, 0f, 1.25f); PlaceholderModels.TelegraphPole(k, Vector3.zero, 95f, (i % 3 - 1) * 1.5f, i); k.Pop();
                var top = at + Vector3.up * 2.85f;
                if (last.HasValue) PlaceholderModels.Wire(k, last.Value, top, 0.35f);
                last = top;
            }
            foreach (var at in new[] { new Vector3(1.6f, 0f, 0.6f), new Vector3(11.2f, 0f, 6.9f) })
            {
                k.Push(at, 0f, 1.3f); PlaceholderModels.TelegraphPole(k, Vector3.zero, 25f, 1.5f, (int)(at.x * 10f)); k.Pop();
                k.Blob(at + Vector3.up * 3.35f, Vector3.one * 0.11f, 8, 5, Swatch.SkinGlacian);
                Halo(art, at + Vector3.up * 3.37f, 1.2f, new Color(0.3f, 0.6f, 1f) * 0.36f);
            }
            PlaceholderModels.Wire(k, new Vector3(1.6f, 2.85f, 0.6f), new Vector3(11.2f, 2.85f, 6.9f), 0.4f);
            Add(k, "Town props", art);
            Lamps(art);
        }

        const float EngineX = 2.7f;

        // The engine and its tender, side on, heading right: an old wood burner with a banded boiler, a bell stack, brass
        // domes, a lamp, a cab with its windows, driving wheels with their rods and a cowcatcher.
        static void Engine(MeshKit k)
        {
            void Along(Vector3 at, float r0, float r1, float len, int sides, Swatch side, Swatch cap)
            {
                k.Push(Matrix4x4.TRS(at, Quaternion.Euler(0f, 0f, -90f), Vector3.one));
                k.Cylinder(Vector3.zero, r0, r1, len, sides, side, cap);
                k.Pop();
            }
            void Wheel(float x, float r)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    k.Push(Matrix4x4.TRS(new Vector3(x, r + 0.04f, side * 0.45f), Quaternion.Euler(90f, 0f, 0f), Vector3.one));
                    k.Cylinder(new Vector3(0f, -0.04f, 0f), r, r, 0.08f, 18, Swatch.Iron, Swatch.TeamRedDark);
                    k.Cylinder(new Vector3(0f, -0.055f, 0f), r * 0.3f, r * 0.3f, 0.11f, 8, Swatch.Iron, Swatch.Iron);
                    k.Pop();
                }
            }
            k.Block(new Vector3(0.1f, 0.42f, 0f), new Vector3(3.3f, 0.1f, 0.8f), Swatch.Iron);
            Along(new Vector3(-0.6f, 1.0f, 0f), 0.42f, 0.4f, 1.95f, 18, Swatch.FeltBlack, Swatch.Iron);
            Along(new Vector3(1.35f, 1.0f, 0f), 0.44f, 0.44f, 0.34f, 18, Swatch.Iron, Swatch.FeltBlack);
            for (int i = 0; i < 5; i++) Along(new Vector3(-0.42f + i * 0.42f, 1.0f, 0f), 0.435f, 0.435f, 0.035f, 18, Swatch.Brass, Swatch.Brass);
            k.Cylinder(new Vector3(1.48f, 1.38f, 0f), 0.12f, 0.13f, 0.42f, 12, Swatch.Iron, Swatch.Iron);
            k.Cylinder(new Vector3(1.48f, 1.74f, 0f), 0.13f, 0.31f, 0.3f, 14, Swatch.FeltBlack, Swatch.Iron);
            k.Cylinder(new Vector3(1.48f, 2.04f, 0f), 0.31f, 0.2f, 0.1f, 14, Swatch.Iron, Swatch.FeltBlack);
            k.Cylinder(new Vector3(0.72f, 1.36f, 0f), 0.15f, 0.15f, 0.16f, 12, Swatch.Brass, Swatch.Brass);
            k.Blob(new Vector3(0.72f, 1.52f, 0f), new Vector3(0.15f, 0.12f, 0.15f), 12, 5, Swatch.Brass);
            k.Cylinder(new Vector3(0.05f, 1.36f, 0f), 0.17f, 0.17f, 0.2f, 12, Swatch.TeamRedDark, Swatch.Brass);
            k.Blob(new Vector3(0.05f, 1.56f, 0f), new Vector3(0.17f, 0.13f, 0.17f), 12, 5, Swatch.Brass);
            k.Block(new Vector3(1.78f, 1.38f, 0f), new Vector3(0.22f, 0.26f, 0.24f), Swatch.Brass, Swatch.Iron);
            // The cab: a red panel below, posts, windows between them, a curved roof.
            k.Block(new Vector3(-1.05f, 0.5f, 0f), new Vector3(0.9f, 0.62f, 1.02f), Swatch.TeamRedDark);
            k.Block(new Vector3(-1.05f, 1.12f, 0f), new Vector3(0.8f, 0.52f, 0.86f), Swatch.FeltBlack);
            for (int i = 0; i < 3; i++)
                for (int side = -1; side <= 1; side += 2)
                    k.Block(new Vector3(-1.46f + i * 0.41f, 1.1f, side * 0.48f), new Vector3(0.07f, 0.58f, 0.06f), Swatch.TeamRed);
            k.Block(new Vector3(-1.05f, 1.1f, -0.52f), new Vector3(0.92f, 0.05f, 0.04f), Swatch.Brass);
            k.Block(new Vector3(-1.05f, 1.66f, 0f), new Vector3(1.12f, 0.07f, 1.2f), Swatch.TimberDark);
            k.Taper(new Vector3(-1.05f, 1.73f, 0f), new Vector2(1.08f, 1.0f), new Vector2(1.0f, 0.4f), 0.1f, Swatch.TimberDark, Swatch.Iron, Vector2.zero);
            Wheel(-1.0f, 0.36f); Wheel(-0.12f, 0.36f); Wheel(0.85f, 0.2f); Wheel(1.35f, 0.2f);
            k.Beam(new Vector3(-1.05f, 0.3f, -0.53f), new Vector3(0.95f, 0.44f, -0.53f), 0.06f, Swatch.Brass);
            k.Block(new Vector3(1.1f, 0.4f, -0.46f), new Vector3(0.46f, 0.24f, 0.2f), Swatch.Iron, Swatch.Brass);
            for (int i = -3; i <= 3; i++) k.Beam(new Vector3(1.75f, 0.5f, i * 0.12f), new Vector3(2.25f - Mathf.Abs(i) * 0.06f, 0.08f, i * 0.07f), 0.05f, Swatch.TeamRedDark);
            // The tender with its cordwood.
            k.Block(new Vector3(-2.65f, 0.42f, 0f), new Vector3(1.75f, 0.1f, 0.96f), Swatch.Iron);
            k.Block(new Vector3(-2.65f, 0.52f, 0f), new Vector3(1.68f, 0.55f, 0.94f), Swatch.TeamRedDark, Swatch.FeltBlack);
            k.Block(new Vector3(-2.65f, 1.05f, 0f), new Vector3(1.74f, 0.05f, 1.0f), Swatch.Brass);
            k.Block(new Vector3(-2.65f, 0.72f, -0.48f), new Vector3(1.3f, 0.04f, 0.02f), Swatch.Brass);
            for (int i = 0; i < 15; i++)
                k.Beam(new Vector3(-3.35f + (i % 5) * 0.34f, 1.14f + (i / 5) * 0.13f, -0.4f), new Vector3(-3.33f + (i % 5) * 0.34f, 1.15f + (i / 5) * 0.13f, 0.4f), 0.15f, i % 2 == 0 ? Swatch.Timber : Swatch.Weathered);
            Wheel(-3.15f, 0.2f); Wheel(-2.15f, 0.2f);
        }

        // A goods wagon: planked sides with their posts, a sliding door, a roof with a walk along it, bogies; the third is open and loaded.
        static void Car(MeshKit k, Vector3 at, int i)
        {
            bool open = i == 2;
            float tall = open ? 0.5f : 1.2f;
            var side = i % 2 == 0 ? Swatch.TeamRedDark : Swatch.Plank;
            k.Push(at);
            k.Block(new Vector3(0f, 0.34f, 0f), new Vector3(2.4f, 0.1f, 1.02f), Swatch.TimberDark);
            k.Block(new Vector3(0f, 0.44f, 0f), new Vector3(2.34f, tall, 0.98f), side, open ? Swatch.TimberDark : side);
            for (int p = 0; p <= 6; p++)
                k.Block(new Vector3(-1.15f + p * 0.383f, 0.42f, -0.5f), new Vector3(0.06f, tall + 0.04f, 0.05f), p % 6 == 0 ? Swatch.Iron : Swatch.TimberDark);
            for (int row = 1; row < (open ? 2 : 4); row++) k.Block(new Vector3(0f, 0.42f + row * 0.29f, -0.495f), new Vector3(2.32f, 0.022f, 0.02f), Swatch.TimberDark);
            if (open)
                for (int l = 0; l < 5; l++) k.Beam(new Vector3(-1.05f, 1.0f + 0.13f * (l % 2), -0.34f + l * 0.17f), new Vector3(1.05f, 1.0f + 0.13f * (l % 2), -0.34f + l * 0.17f), 0.17f, l % 2 == 0 ? Swatch.Timber : Swatch.Weathered);
            else
            {
                k.Block(new Vector3(0.05f, 0.46f, -0.53f), new Vector3(0.74f, tall - 0.08f, 0.05f), i % 2 == 0 ? Swatch.Timber : Swatch.TeamRedDark);
                k.Beam(new Vector3(-0.3f, 0.5f, -0.57f), new Vector3(0.4f, 0.46f + tall - 0.14f, -0.57f), 0.045f, Swatch.TimberDark);
                k.Beam(new Vector3(-1.1f, 0.47f + tall, -0.56f), new Vector3(1.1f, 0.47f + tall, -0.56f), 0.045f, Swatch.Iron);
                k.Taper(new Vector3(0f, 0.44f + tall, 0f), new Vector2(2.5f, 1.16f), new Vector2(2.44f, 0.5f), 0.17f, Swatch.Shingle, Swatch.Weathered, Vector2.zero);
                k.Block(new Vector3(0f, 0.62f + tall, 0f), new Vector3(2.5f, 0.04f, 0.3f), Swatch.Weathered);
            }
            for (int b = -1; b <= 1; b += 2)
            {
                k.Block(new Vector3(b * 0.78f, 0.2f, 0f), new Vector3(0.62f, 0.12f, 0.86f), Swatch.Iron);
                for (int w = -1; w <= 1; w += 2)
                {
                    k.Push(Matrix4x4.TRS(new Vector3(b * 0.78f + w * 0.2f, 0.24f, -0.46f), Quaternion.Euler(90f, 0f, 0f), Vector3.one));
                    k.Cylinder(new Vector3(0f, -0.03f, 0f), 0.17f, 0.17f, 0.07f, 12, Swatch.Iron, Swatch.FeltBlack);
                    k.Pop();
                }
            }
            k.Pop();
        }

        // A plank privy: a box, a lean-to roof, a door with its frame.
        static void Privy(MeshKit k, Vector3 at, float yaw)
        {
            k.Push(at, yaw);
            for (int i = 0; i < 4; i++)
            {
                float x = -0.33f + i * 0.22f;
                k.Block(new Vector3(x, 0f, -0.36f), new Vector3(0.205f, 1.32f + 0.02f * (i % 2), 0.04f), i % 2 == 0 ? Swatch.Weathered : Swatch.Plank);
                k.Block(new Vector3(x, 0f, 0.36f), new Vector3(0.205f, 1.12f, 0.04f), i % 2 == 0 ? Swatch.Plank : Swatch.Weathered);
                k.Block(new Vector3(-0.42f, 0f, x), new Vector3(0.04f, 1.2f, 0.205f), i % 2 == 0 ? Swatch.Weathered : Swatch.Timber);
                k.Block(new Vector3(0.42f, 0f, x), new Vector3(0.04f, 1.2f, 0.205f), i % 2 == 0 ? Swatch.Timber : Swatch.Weathered);
            }
            k.Block(new Vector3(0f, 0f, 0f), new Vector3(0.8f, 1.1f, 0.68f), Swatch.TimberDark);
            k.Push(Matrix4x4.TRS(new Vector3(0f, 1.27f, 0f), Quaternion.Euler(13f, 0f, 0f), Vector3.one));
            for (int i = 0; i < 5; i++) k.Block(new Vector3(-0.42f + i * 0.21f, 0.01f * (i % 2), 0f), new Vector3(0.2f, 0.05f, 1.06f), i % 2 == 0 ? Swatch.Shingle : Swatch.Weathered);
            k.Pop();
            k.Block(new Vector3(0f, 0.05f, -0.39f), new Vector3(0.5f, 1.08f, 0.03f), Swatch.Timber);
            k.Block(new Vector3(0.18f, 0.55f, -0.415f), new Vector3(0.05f, 0.08f, 0.03f), Swatch.Iron);
            k.Pop();
        }

        // A post-and-rail fence along a line of corners, its posts leaning a little.
        static void Rails(MeshKit k, params Vector3[] corners)
        {
            int seed = Mathf.RoundToInt(corners[0].x * 31f);
            for (int c = 0; c + 1 < corners.Length; c++)
            {
                Vector3 a = corners[c], b = corners[c + 1];
                int n = Mathf.Max(1, Mathf.RoundToInt((b - a).magnitude / 1.15f));
                for (int i = 0; i <= n; i++)
                {
                    var p = Vector3.Lerp(a, b, i / (float)n);
                    var top = p + new Vector3(0.05f * Mathf.Sin(seed + i * 2.3f), 0.68f + 0.06f * Mathf.Sin(seed + i * 5.1f), 0.05f * Mathf.Cos(seed + i * 1.7f));
                    k.Beam(p, top, 0.09f, i % 3 == 0 ? Swatch.TimberDark : Swatch.Weathered);
                    if (i == n) break;
                    var q = Vector3.Lerp(a, b, (i + 1) / (float)n);
                    k.Beam(p + Vector3.up * 0.56f, q + Vector3.up * (0.55f + 0.03f * Mathf.Sin(i * 3f)), 0.055f, Swatch.Weathered);
                    k.Beam(p + Vector3.up * 0.3f, q + Vector3.up * (0.29f + 0.03f * Mathf.Cos(i * 3f)), 0.055f, Swatch.Timber);
                }
            }
        }

        static void Goods(MeshKit k, Clutter kind, Vector3 at, float yaw, int seed)
        {
            k.Push(at, yaw);
            PlaceholderModels.ClutterModel(k, kind, seed, MapLook.Default, 1f);
            k.Pop();
        }

        GameObject TownBuilding(string id, Vector3 at, float yaw)
        {
            GameObject go;
            try { go = PlaceholderModels.Building(id, 0, FactionLook.Default, looks++); }
            catch (System.Exception) { return null; }
            go.transform.SetParent(stage.transform, false);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            var parts = go.GetComponent<ModelParts>();
            if (parts != null && parts.Glow != null) parts.Glow.SetActive(true);
            if (parts != null && parts.Smoke != null && !Low) foreach (var s in parts.Smoke) if (s != null) s.Play();
            return go;
        }

        // Lamp posts round the square and up the street, each with a warm glow and a pool of light under it.
        void Lamps(ViewArt art)
        {
            var k = new MeshKit();
            bool dusk = Time == TimeOfDay.Dusk;
            var posts = new[] { new Vector3(1.9f, 0f, 3.4f), new Vector3(2.6f, 0f, 7.6f), new Vector3(7.0f, 0f, 1.7f), new Vector3(9.7f, 0f, 8.3f), new Vector3(16.2f, 0f, 9.9f), new Vector3(1.5f, 0f, -2.2f) };
            for (int i = 0; i < posts.Length; i++)
            {
                var at = posts[i];
                var arm = (new Vector3(Square.x, 0f, Square.y) - at).normalized * 0.35f;
                k.Beam(at, at + Vector3.up * 2.3f, 0.08f, Swatch.TimberDark);
                k.Beam(at + Vector3.up * 2.2f, at + Vector3.up * 2.2f + arm, 0.05f, Swatch.TimberDark);
                k.Beam(at + Vector3.up * 1.9f, at + Vector3.up * 2.18f + arm * 0.8f, 0.03f, Swatch.TimberDark);
                k.Block(at + Vector3.up * 1.92f + arm, new Vector3(0.17f, 0.22f, 0.17f), Swatch.Brass);
                var head = at + Vector3.up * 2.03f + arm;
                var glow = Halo(art, head, 0.95f, new Color(1f, 0.6f, 0.3f) * (dusk ? 0.75f : 0.6f));
                if (Low || i == 4) continue;
                var l = glow.AddComponent<UnityEngine.Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.62f, 0.3f);
                l.intensity = dusk ? 4f : 2.6f;
                l.range = 4.5f;
                l.shadows = LightShadows.None;
            }
            Add(k, "Lamps", art);
        }

        GameObject Halo(ViewArt art, Vector3 at, float size, Color c)
        {
            var go = Card("Lamp glow", at, Quaternion.identity, size, size, c, art.SoftGlow);
            lamps.Add(go.transform);
            return go;
        }

        readonly System.Collections.Generic.List<Transform> lamps = new System.Collections.Generic.List<Transform>();

        // The town's own light, a still from a western at the end of the day: the sun stands low in the gap between two
        // buttes on the right; its light rakes across the street from that side, so walls and rock facing it are gold and
        // every post throws a long shadow; the shade is blue-violet from the open sky, and the far country goes lilac.
        void TownMood()
        {
            bool dusk = Time == TimeOfDay.Dusk;
            toSun = Quaternion.Euler(dusk ? -3.2f : -4.2f, SunAz, 0f) * Vector3.forward;
            const float keyFrom = 97f;
            if (sun != null)
            {
                sun.color = dusk ? new Color(1f, 0.75f, 0.53f) : new Color(1f, 0.82f, 0.6f);
                sun.intensity = dusk ? 3.0f : 3.5f;
                sun.shadows = Low ? LightShadows.Hard : LightShadows.Soft;
                sun.shadowStrength = 0.94f;
                sun.transform.rotation = Quaternion.Euler(dusk ? 17f : 20f, keyFrom + 180f, 0f);
            }
            if (fill != null)
            {
                // The sky behind the camera, so the fronts in the shade still read.
                fill.color = new Color(0.74f, 0.78f, 0.92f);
                fill.intensity = dusk ? 0.6f : 0.58f;
                fill.transform.rotation = Quaternion.Euler(38f, 12f, 0f);
            }
            if (rim != null) rim.enabled = false;
            RenderSettings.ambientSkyColor = dusk ? new Color(0.44f, 0.5f, 0.66f) : new Color(0.5f, 0.57f, 0.7f);
            RenderSettings.ambientEquatorColor = dusk ? new Color(0.48f, 0.46f, 0.52f) : new Color(0.55f, 0.52f, 0.54f);
            RenderSettings.ambientGroundColor = dusk ? new Color(0.3f, 0.24f, 0.27f) : new Color(0.36f, 0.28f, 0.28f);
            RenderSettings.fogColor = dusk ? new Color(0.68f, 0.58f, 0.63f) : new Color(0.78f, 0.69f, 0.69f);
            skyTop = Rgb(0x466488);
            skyHorizon = RenderSettings.fogColor;
            if (cam != null) cam.backgroundColor = skyHorizon;
        }

        const float SunAz = 24f;

        void TownFigures(System.Random rng)
        {
            // On the square, near enough to know them: the pair facing each other, or one or two turned toward the camera.
            if (Stance == Pose.Standoff && Heroes.Count > 1)
            {
                Figure(Heroes[0], 0, new Vector3(3.9f, 0f, 1.5f), 80f, 0f);
                Figure(Heroes[1], 1, new Vector3(7.0f, 0f, 3.3f), 250f, 0f);
                Townsfolk();
                return;
            }
            Figure(Heroes[0], 0, new Vector3(4.6f, 0f, 1.8f), 190f + (float)rng.NextDouble() * 30f, 0f);
            if (Heroes.Count > 1) Figure(Heroes[1], 0, new Vector3(5.7f, 0f, 2.5f), 200f + (float)rng.NextDouble() * 25f, 0f);
            Townsfolk();
        }

        // People about their day: at the saloon, before the doctor's, up the street, by the fence.
        void Townsfolk()
        {
            var at = new[] { new Vector3(1.9f, 0.1f, 5.0f), new Vector3(7.7f, 0f, 8.3f), new Vector3(14.2f, 0f, 7.6f), new Vector3(1.9f, 0f, -0.9f), new Vector3(10.6f, 0f, 6.3f) };
            var yaw = new[] { 130f, 200f, 250f, 330f, 60f };
            for (int i = 0; i < (Low ? 2 : at.Length); i++) Figure(PlaceholderModels.BuilderId, 0, at[i], yaw[i], 0f);
        }

        void TownFrame(System.Random rng)
        {
            lamps.RemoveAll(t => t == null);
            if (cam == null) return;
            cam.fieldOfView = 44f;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 640f;
            RenderSettings.fogStartDistance = 34f;
            RenderSettings.fogEndDistance = 330f;
            // Low over the near roofs, looking up the street: near backs at the bottom, the square in the middle, the line
            // and its train behind, the buttes over it all.
            townCam = new Vector3(0f, 5.4f, -14f);
            townLook = townCam + Quaternion.Euler(10.5f, 0f, 0f) * Vector3.forward * 20f;
            TownPlace(0f);
            Grade(-1f);
            var art = ViewArt.Require();
            Haze(art);
            if (!Low) Smoke(art, Quaternion.Euler(0f, 5.7f, 0f) * new Vector3(EngineX + 2.15f, 3.7f, 0f) + new Vector3(0f, 0f, 21.5f));
        }

        // Lit dust lying between the layers of the picture, the sun's glow, and faint shafts falling from its gap.
        void Haze(ViewArt art)
        {
            var warm = new Color(1f, 0.8f, 0.62f);
            var cool = RenderSettings.fogColor;
            var side = Quaternion.identity;
            Card("Haze", new Vector3(18f, 1.2f, 40f), side, 130f, 9f, With(Color.Lerp(cool, warm, 0.6f), 0.2f), art.Soft);
            Card("Haze", new Vector3(40f, 2f, 70f), side, 210f, 16f, With(Color.Lerp(cool, warm, 0.5f), 0.34f), art.Soft);
            Card("Haze", new Vector3(20f, 3f, 128f), side, 420f, 30f, With(Color.Lerp(cool, warm, 0.25f), 0.42f), art.Soft);
            var dir = toSun.normalized;
            var face = Quaternion.LookRotation(dir);
            Card("Sun glow", townCam + dir * 300f, face, 170f, 120f, new Color(1f, 0.7f, 0.4f) * 0.2f, art.SoftGlow);
            if (Low) return;
            var from = townCam + dir * 66f;
            for (int i = 0; i < 5; i++)
            {
                // Fanned round the sun, down across the gap and the plain.
                float a = -168f + i * 27f;
                var turn = face * Quaternion.Euler(0f, 0f, a);
                float len = 40f + 7f * (i % 3);
                Card("Light shaft", from + turn * new Vector3(len * 0.42f, 0f, 0f), turn, len, 2.2f + 1.5f * (i % 2), new Color(1f, 0.78f, 0.52f) * 0.3f, art.SoftGlow);
            }
        }

        static Color With(Color c, float a) { c.a = a; return c; }

        void Smoke(ViewArt art, Vector3 at)
        {
            var go = new GameObject("Engine smoke");
            go.transform.SetParent(stage.transform, false);
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = false; main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 9f;
            main.startSpeed = 1.2f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
            main.startColor = new Color(0.93f, 0.88f, 0.88f, 0.55f);
            main.maxParticles = 160;
            var em = ps.emission; em.rateOverTime = 15f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 8f; shape.radius = 0.1f;
            go.transform.rotation = Quaternion.LookRotation(Vector3.up);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-1.6f, -1.0f); vel.y = new ParticleSystem.MinMaxCurve(0.2f, 0.5f); vel.z = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 3.2f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.9f, 0.85f, 0.8f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.8f, 0.1f), new GradientAlphaKey(0.4f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = art.Soft;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
        }

        void TownPlace(float t)
        {
            // A slow dolly along the street and a gentle rise and fall: about four minutes for a full swing.
            float s = Mathf.Sin(t * 0.026f + phase), c = Mathf.Cos(t * 0.019f + phase * 0.7f);
            var drift = new Vector3(s * 0.7f, Mathf.Sin(t * 0.04f + phase) * 0.15f, c * 0.5f);
            cam.transform.position = townCam + drift;
            cam.transform.rotation = Quaternion.LookRotation(townLook + new Vector3(drift.x * 0.6f, 0f, drift.z * 0.5f) - cam.transform.position);
            var face = Quaternion.LookRotation(-cam.transform.forward);
            for (int i = 0; i < lamps.Count; i++) if (lamps[i] != null) lamps[i].rotation = face;
        }
    }
}
