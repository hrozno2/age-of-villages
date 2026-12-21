using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    // The title's backdrop: a frontier town at dusk seen from above its main street, the camera drifting slowly.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed partial class MenuShot
    {
        /// <summary>The town's name for the caption (from frontend.json, drawn with the shot).</summary>
        public string TownName { get; private set; }

        static bool Low { get { return GraphicsQuality.Current == GraphicsQuality.Level.Low; } }

        // Buildings along the north side of the street face the camera; the south side shows its backs.
        static readonly string[] NorthRow = { "house", "saloon", "sheriff", "bank", "smithy", "market", "chapel", "house", "docsoffice", "house", "market", "smithy", "house" };
        static readonly string[] SouthRow = { "house", "range", "bank", "sheriff", "saloon", "docsoffice", "house", "stable", "house" };

        Vector3 townCam, townLook;
        int looks;

        // Where the town stands: no tree, tuft or stone grows here.
        static bool InTown(float x, float z)
        {
            if (x > -30f && x < 34f && z > -9.5f && z < 9.5f) return true;           // the street and its two rows
            if (OnLot(x, z) || Cross(x, z)) return true;
            if (x > -19f && x < 0f && z > 9f && z < 22f) return true;               // the farms and the windmill
            if (z > 18.5f && z < 23.5f && x > -60f && x < 70f) return true;          // the railway
            return x > 30f && x < 120f && Mathf.Abs(z - Road(x)) < 3f;               // the wagon road out
        }

        // Where no grass grows inside the town: the street, under the two rows, the yards of the other buildings.
        static bool Built(float x, float z)
        {
            if (x > -30f && x < 36f && Mathf.Abs(z) < 2.4f) return true;
            if (OnLot(x, z) || Cross(x, z) || (x - CrossX) * (x - CrossX) + (z - 11f) * (z - 11f) < 30f) return true;
            if (x > -18f && x < 20f && z > 2.2f && z < 9f) return true;
            if (x > -15f && x < 34f && z < -2.6f && z > -9f) return true;
            if (x > -28f && x < -20f && Mathf.Abs(z) < 5f) return true;
            if (x > -19f && x < 0f && z > 9f && z < 22f) return true;
            return z > 18.5f && z < 23.5f && x > -60f && x < 70f;
        }

        // Houses spreading out unevenly toward the edges (x, z, yaw).
        static readonly Vector3[] Lots =
        {
            new Vector3(-24f, -12f, 25f), new Vector3(-17f, -14.5f, -15f), new Vector3(-8f, -16f, 40f), new Vector3(5f, -13.5f, -30f),
            new Vector3(14f, -16f, 10f), new Vector3(27f, -13.5f, -50f), new Vector3(31f, 6f, 70f), new Vector3(-31f, 9f, 15f),
            new Vector3(22f, 12f, -25f), new Vector3(-27f, -3f, 80f),
            // Houses and sheds filling the plain between the street and the line.
            new Vector3(12.5f, 11.5f, 8f), new Vector3(26f, 15.5f, -12f), new Vector3(30.5f, 11f, 20f), new Vector3(35f, 15f, -5f), new Vector3(-1f, 11.5f, 15f),
        };

        static bool OnLot(float x, float z)
        {
            foreach (var l in Lots) if ((x - l.x) * (x - l.x) + (z - l.y) * (z - l.y) < 12f) return true;
            return x > 20f && x < 28f && z > -21f && z < -13f; // the corral
        }

        const float CrossX = 7f;

        static bool Cross(float x, float z) { return x > CrossX - 1.55f && x < CrossX + 1.55f && z > -16f && z < 16f; }

        static float Road(float x) { return -2.2f - (x - 30f) * 0.08f; }

        // How trodden the ground is: the street, the side street to the farms, the yard of the town, the road out.
        static float Trodden(float x, float z)
        {
            float t = 0f;
            if (x > -30f && x < 36f) t = Mathf.Max(t, 1f - Mathf.SmoothStep(2f, 3.2f, Mathf.Abs(z)));
            if (x > -11f && x < -7f && z > 0f && z < 16f) t = Mathf.Max(t, 1f - Mathf.SmoothStep(1f, 2f, Mathf.Abs(x + 9f)));
            if (x > 30f) t = Mathf.Max(t, 1f - Mathf.SmoothStep(1f, 1.8f, Mathf.Abs(z - Road(x))));
            if (z > -16f && z < 16f) t = Mathf.Max(t, 1f - Mathf.SmoothStep(1.2f, 2f, Mathf.Abs(x - CrossX)));
            // Wagon tracks from the street to the depot by the line.
            if (z > 2f && z < 18f) t = Mathf.Max(t, 0.55f * (1f - Mathf.SmoothStep(0.5f, 1.1f, Mathf.Abs(x - (14f + (z - 2f) * 0.22f)))));
            t = Mathf.Max(t, 0.9f * (1f - Mathf.SmoothStep(3.5f, 5.5f, Vector2.Distance(new Vector2(x, z), new Vector2(CrossX, 11f)))));
            foreach (var l in Lots) t = Mathf.Max(t, 0.35f * (1f - Mathf.SmoothStep(2.5f, 4.5f, Vector2.Distance(new Vector2(x, z), new Vector2(l.x, l.y)))));
            if (x > -28f && x < 32f) t = Mathf.Max(t, 0.45f * (1f - Mathf.SmoothStep(6f, 11f, Mathf.Abs(z))));
            return t;
        }

        void TownGround(ViewArt art, System.Random rng)
        {
            lamps.Clear();
            TownName = FrontendText.Load().Town(rng.Next(1000));
            DesertSheet(art, Trodden);
            var k = new MeshKit();
            // Boardwalks in front of the north row.
            k.Block(new Vector3(7f, 0f, 2.75f), new Vector3(50f, 0.12f, 1.1f), Swatch.Plank, Swatch.Plank);
            Add(k, "Boardwalk", art);
            Grass(art, rng, new Vector2(-10f, -30f), new Vector2(45f, 40f), Low ? 400 : 1800, Built);
            Grass(art, rng, new Vector2(-80f, -50f), new Vector2(60f, 70f), Low ? 120 : 400, InTown);
            // Woods behind the town and across the railway, a few in the yards, two big trees framing the right.
            Woods(art, rng, new Vector2(-90f, 26f), new Vector2(40f, 75f), Low ? 8 : 22, 1.6f, InTown, 3);
            Woods(art, rng, new Vector2(-6f, 9f), new Vector2(24f, 45f), Low ? 3 : 8, 1.6f, Built, 5);
            Woods(art, rng, new Vector2(-70f, -45f), new Vector2(20f, -10f), Low ? 4 : 12, 1.6f, Built, 7);
            Woods(art, rng, new Vector2(-30f, 9f), new Vector2(30f, 18f), Low ? 4 : 10, 1.4f, InTown, 11);
            Tree(art, new Vector3(21f, 0f, 9.8f), 1.9f, 51, 0.04f);
            Tree(art, new Vector3(25.5f, 0f, -10.5f), 1.7f, 52, 0.05f);
            Tree(art, new Vector3(12f, 0f, 9.4f), 1.6f, 53, 0.3f);
            // Red cliffs round the far side, a nearer butte, boulders at the town's edge.
            Escarpment(art, rng, new Vector3(-150f, 0f, -80f), new Vector3(-135f, 0f, 90f), Low ? 6 : 10, 26f, 100);
            Escarpment(art, rng, new Vector3(-140f, 0f, 285f), new Vector3(220f, 0f, 300f), Low ? 5 : 8, 22f, 300);
            Escarpment(art, rng, new Vector3(-80f, 0f, 40f), new Vector3(-62f, 0f, 58f), 2, 15f, 500);
            // Great layered buttes behind the town, nearer ones tall, farther ones paler in the haze.
            var buttes = new RockMesh();
            Butte(buttes, new Vector3(-20f, 0f, 190f), 17f, 56f, rng, 900);
            Butte(buttes, new Vector3(62f, 0f, 225f), 19f, 64f, rng, 920);
            Butte(buttes, new Vector3(135f, 0f, 175f), 15f, 48f, rng, 940);
            Butte(buttes, new Vector3(-95f, 0f, 235f), 20f, 56f, rng, 960);
            RockObject(buttes, "Buttes", art, !Low);
            Boulders(art, rng, new Vector3(-36f, 0f, -14f), 2.2f, 600);
            Boulders(art, rng, new Vector3(-44f, 0f, 14f), 3f, 620);
            if (!Low) Boulders(art, rng, new Vector3(36f, 0f, 9f), 1.4f, 640);
        }

        void TownProps(ViewArt art, System.Random rng)
        {
            float lit = Time == TimeOfDay.Dusk ? 1f : 0.75f;
            WindowGlow.Level = lit;
            Row(NorthRow, -17f, 3.4f, 0f);
            Row(SouthRow, -14f, -3.4f, 180f);
            // The hall on its square at the head of the cross street, the depot by the line.
            TownBuilding("townhall", new Vector3(CrossX, 0f, 14.5f), 0f);
            TownBuilding("telegraph", new Vector3(18.5f, 0f, 17.4f), 0f);
            TownBuilding("windmill", new Vector3(-14f, 0f, 13f), 20f);
            TownBuilding("farm", new Vector3(-8.5f, 0f, 13f), -10f);
            for (int i = 0; i < Lots.Length; i++)
                if (!Low || i % 2 == 0) TownBuilding(i == 4 || i == 12 ? "stable" : i == 14 ? "farm" : "house", new Vector3(Lots[i].x, 0f, Lots[i].y), Lots[i].z);
            TownBuilding("watchtower", new Vector3(-28f, 0f, -7f), 30f);
            if (!Low)
            {
                TownBuilding("farm", new Vector3(-15f, 0f, 18f), 15f);
                TownBuilding("homestead", new Vector3(-26f, 0f, 6f), 40f);
            }

            var k = new MeshKit();
            PlaceholderModels.WaterTower(k, new Vector3(1.5f, 0f, 16.6f), 20f, 7);
            // Between the buildings: barrels, crates, hay, a wagon, rail fences.
            var bits = new[] { AgeOfVillages.View.Clutter.Barrels, AgeOfVillages.View.Clutter.Hay, AgeOfVillages.View.Clutter.Crates, AgeOfVillages.View.Clutter.Cart,
                AgeOfVillages.View.Clutter.Barrel, AgeOfVillages.View.Clutter.Logs, AgeOfVillages.View.Clutter.Trough, AgeOfVillages.View.Clutter.Hay };
            for (int i = 0, put = 0; i < 60 && put < (Low ? 8 : 18); i++)
            {
                float bx = 10f + (float)rng.NextDouble() * 30f, bz = 8.5f + (float)rng.NextDouble() * 9f;
                if (OnLot(bx, bz) || Cross(bx, bz)) continue;
                Goods(k, bits[put % bits.Length], new Vector3(bx, 0f, bz), (float)rng.NextDouble() * 360f, 100 + put);
                put++;
            }
            for (int i = 0; i < 4; i++)
            {
                k.Push(new Vector3(15f + i * 7f, 0f, 9.5f + (i % 2) * 6f), 15f * (i - 1.5f));
                Fence(k, Vector3.zero, 4);
                k.Pop();
            }
            // The corral, a square of rails.
            for (int side = 0; side < 4; side++)
            {
                var c = new Vector3(24f, 0f, -17f);
                float a = side * 90f;
                var dir = Quaternion.Euler(0f, a, 0f);
                k.Push(c + dir * new Vector3(-2.8f, 0f, -2.8f), a);
                Fence(k, Vector3.zero, 5);
                k.Pop();
            }
            Goods(k, AgeOfVillages.View.Clutter.Hay, new Vector3(23f, 0f, -17.5f), 20f, 70);
            Goods(k, AgeOfVillages.View.Clutter.Trough, new Vector3(25f, 0f, -16f), 0f, 71);
            Goods(k, AgeOfVillages.View.Clutter.Hay, new Vector3(-12f, 0f, 17f), 50f, 72);
            // The line across the middle ground on its gravel bank, running off both sides of the shot.
            k.Taper(new Vector3(0f, -0.02f, 21f), new Vector2(150f, 2.6f), new Vector2(150f, 1.7f), 0.14f, Swatch.Stone, Swatch.Stone, Vector2.zero);
            Railway(k, 21f, 80f, 0.14f);
            Locomotive(k, new Vector3(24f, 0.14f, 21f));
            for (int i = 0; i < 3; i++)
            {
                var car = new Vector3(19.8f - i * 2.7f, 0.14f, 21f);
                k.Block(car + new Vector3(0f, 0.3f, 0f), new Vector3(2.4f, 1.1f, 1.05f), i == 1 ? Swatch.TeamRedDark : Swatch.Plank, Swatch.Shingle);
                k.Block(car + new Vector3(0f, 1.4f, 0f), new Vector3(2.5f, 0.08f, 1.2f), Swatch.TimberDark);
                k.Block(car + new Vector3(0f, 0.12f, 0f), new Vector3(2.3f, 0.2f, 0.9f), Swatch.Iron);
            }
            Fence(k, new Vector3(-17f, 0f, 9f), 9);
            // The match's own clutter along the boardwalk and in the street: hitch posts, barrels, crates, a cart, a trough.
            for (int i = 0; i < 6; i++) if (Mathf.Abs(-13f + i * 6.2f - HeroX) > 2.5f) Goods(k, AgeOfVillages.View.Clutter.HitchPost, new Vector3(-13f + i * 6.2f, 0f, 1.95f), 0f, i);
            var goods = new[] { AgeOfVillages.View.Clutter.Barrels, AgeOfVillages.View.Clutter.Crates, AgeOfVillages.View.Clutter.Sacks, AgeOfVillages.View.Clutter.Barrel,
                AgeOfVillages.View.Clutter.Trough, AgeOfVillages.View.Clutter.Crate, AgeOfVillages.View.Clutter.MilkCans, AgeOfVillages.View.Clutter.Bench, AgeOfVillages.View.Clutter.Barrow };
            for (int i = 0; i < goods.Length; i++)
                Goods(k, goods[i], new Vector3(-15f + i * 4.6f + (float)rng.NextDouble(), 0f, 2.15f + (i % 2) * 0.25f), (float)rng.NextDouble() * 40f - 20f, 20 + i);
            for (int i = 0; i < 5; i++)
                Goods(k, i % 2 == 0 ? AgeOfVillages.View.Clutter.Barrels : AgeOfVillages.View.Clutter.Crates, new Vector3(-12f + i * 5.3f, 0f, -2.3f), (float)rng.NextDouble() * 360f, 40 + i);
            Goods(k, AgeOfVillages.View.Clutter.Cart, new Vector3(4f, 0f, -1.9f), 75f, 60);
            Goods(k, AgeOfVillages.View.Clutter.Firewood, new Vector3(-4f, 0f, 9.5f), 10f, 61);
            Add(k, "Town props", art);
            Lamps(art);
        }

        static void Goods(MeshKit k, AgeOfVillages.View.Clutter kind, Vector3 at, float yaw, int seed)
        {
            k.Push(at, yaw);
            PlaceholderModels.ClutterModel(k, kind, seed, MapLook.Default, 1f);
            k.Pop();
        }

        void Row(string[] ids, float x, float z, float yaw)
        {
            foreach (var id in ids)
            {
                var go = TownBuilding(id, Vector3.zero, yaw);
                if (go == null) continue;
                var parts = go.GetComponent<ModelParts>();
                float w = parts != null ? Mathf.Max(1.5f, parts.Footprint.x) : 2.5f;
                float d = parts != null ? Mathf.Max(1.5f, parts.Footprint.y) : 2.5f;
                if (x < CrossX + 1.6f && x + w > CrossX - 1.6f) x = CrossX + 1.6f; // leave the cross street open
                int n = Mathf.RoundToInt(x * 7f);
                float back = (Mathf.Abs(Mathf.Sin(n * 12.9898f)) - 0.3f) * 1.1f, turn = Mathf.Sin(n * 4.1f) * 5f;
                go.transform.position = new Vector3(x + w * 0.5f, 0f, z + Mathf.Sign(z) * (d * 0.5f + Mathf.Max(0f, back)));
                go.transform.rotation = Quaternion.Euler(0f, yaw + turn, 0f);
                x += w + 0.7f + Mathf.Max(0f, back) * 0.8f;
            }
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

        // Lamp posts down the boardwalk with a warm glow at each head.
        void Lamps(ViewArt art)
        {
            var k = new MeshKit();
            var lamp = new Color(1f, 0.6f, 0.26f) * (Time == TimeOfDay.Dusk ? 0.75f : 0.5f);
            for (int i = 0; i < 7; i++)
            {
                var at = new Vector3(-14f + i * 6.2f, 0f, 1.7f);
                if (Mathf.Abs(at.x - HeroX) < 2.5f) continue; // no post between the camera and the pair
                k.Beam(at, at + Vector3.up * 2.3f, 0.07f, Swatch.TimberDark);
                k.Beam(at + Vector3.up * 2.2f, at + new Vector3(0f, 2.2f, -0.35f), 0.05f, Swatch.TimberDark);
                k.Block(at + new Vector3(0f, 1.95f, -0.35f), new Vector3(0.16f, 0.22f, 0.16f), Swatch.Brass);
                var glow = new GameObject("Lamp glow");
                glow.transform.SetParent(stage.transform, false);
                glow.transform.position = at + new Vector3(0f, 2.05f, -0.35f);
                var q = Quad(0.95f, lamp);
                owned.Add(q);
                glow.AddComponent<MeshFilter>().sharedMesh = q;
                var r = glow.AddComponent<MeshRenderer>();
                r.sharedMaterial = art.SoftGlow;
                r.shadowCastingMode = ShadowCastingMode.Off;
                lamps.Add(glow.transform);
                if (!Low && i >= 4 && Time == TimeOfDay.Dusk)
                {
                    var l = glow.AddComponent<UnityEngine.Light>();
                    l.type = LightType.Point;
                    l.color = new Color(1f, 0.62f, 0.3f);
                    l.intensity = Time == TimeOfDay.Dusk ? 2.2f : 1.2f;
                    l.range = 6f;
                    l.shadows = LightShadows.None;
                }
            }
            Add(k, "Lamps", art);
        }

        readonly System.Collections.Generic.List<Transform> lamps = new System.Collections.Generic.List<Transform>();

        // The town's own light: a low warm sun raking down the street, cool blue shade, a violet haze far off,
        // so the lit windows and lamps read against it. Sundown is the same street half an hour earlier.
        // The town's own light, like a still from a western at the end of the day: a low warm sun ahead and to the left,
        // raking across the street so every post and hero throws a long shadow toward the camera, cool blue fill in the
        // shade, a warm haze over the far third, so the lit windows and lamps read against it. Sundown is the same street
        // half an hour earlier.
        // Golden late afternoon seen from above, like the game's own camera but lower and wider: the whole town laid
        // out on the desert floor, bright warm sun from the right and behind, long readable shadows, the buttes behind
        // paler and hazier with distance, nothing near black.
        const float HeroX = 13.5f;

        void TownMood()
        {
            bool dusk = Time == TimeOfDay.Dusk;
            if (sun != null)
            {
                sun.color = dusk ? new Color(1f, 0.66f, 0.42f) : new Color(1f, 0.8f, 0.56f);
                sun.intensity = dusk ? 2.0f : 2.4f;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.92f;
                sun.transform.rotation = Quaternion.Euler(dusk ? 9f : 12f, 262f, 0f);
            }
            if (fill != null)
            {
                fill.color = new Color(0.62f, 0.72f, 0.9f);
                fill.intensity = 0.3f;
                fill.transform.rotation = Quaternion.Euler(35f, 262f + 180f, 0f);
            }
            if (rim != null) rim.enabled = false;
            RenderSettings.ambientSkyColor = dusk ? new Color(0.5f, 0.52f, 0.66f) : new Color(0.58f, 0.62f, 0.74f);
            RenderSettings.ambientEquatorColor = dusk ? new Color(0.66f, 0.5f, 0.42f) : new Color(0.76f, 0.6f, 0.46f);
            RenderSettings.ambientGroundColor = dusk ? new Color(0.3f, 0.21f, 0.16f) : new Color(0.36f, 0.26f, 0.18f);
            RenderSettings.fogColor = dusk ? new Color(0.92f, 0.68f, 0.52f) : new Color(0.96f, 0.8f, 0.62f);
            skyTop = dusk ? new Color(0.3f, 0.36f, 0.55f) : new Color(0.42f, 0.56f, 0.74f);
            skyHorizon = dusk ? new Color(1f, 0.68f, 0.44f) : new Color(1f, 0.84f, 0.6f);
        }

        void TownFigures(System.Random rng)
        {
            // Small in the street on the right: the pair facing each other, or one or two turned toward the camera.
            if (Stance == Pose.Standoff && Heroes.Count > 1)
            {
                Figure(Heroes[0], 0, new Vector3(HeroX - 1.8f, 0f, 0.1f), 90f, 0f);
                Figure(Heroes[1], 1, new Vector3(HeroX + 1.8f, 0f, 0.5f), 270f, 0f);
                return;
            }
            Figure(Heroes[0], 0, new Vector3(HeroX, 0f, 0.3f), 200f + (float)rng.NextDouble() * 30f, 0f);
            if (Heroes.Count > 1) Figure(Heroes[1], 0, new Vector3(HeroX + 1.1f, 0f, 0.9f), 205f + (float)rng.NextDouble() * 25f, 0f);
        }

        void TownFrame(System.Random rng)
        {
            lamps.RemoveAll(t => t == null);
            if (cam == null) return;
            cam.fieldOfView = 40f;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 600f;
            RenderSettings.fogStartDistance = 110f;
            RenderSettings.fogEndDistance = 460f;
            // From the south-west, high, looking down about 32 degrees: the main street on a diagonal from the bottom
            // left toward the hall's square, the railway at the town's far edge, the buttes beyond.
            townCam = new Vector3(-6f + (float)rng.NextDouble(), 12.5f, -21f);
            townLook = new Vector3(11f, 2.5f, 11f);
            TownPlace(0f);
            Grade(-1f);
            // The sun's glow low over the buttes on the right, and the engine's smoke.
            var art = ViewArt.Require();
            var glow = new GameObject("Low sun glow");
            glow.transform.SetParent(stage.transform, false);
            var toSun = new Vector3(0.97f, 0.09f, 0.22f).normalized;
            glow.transform.position = townCam + toSun * 380f;
            glow.transform.rotation = Quaternion.LookRotation(-toSun);
            var q = Quad(150f, new Color(1f, 0.8f, 0.56f) * 0.45f);
            owned.Add(q);
            glow.AddComponent<MeshFilter>().sharedMesh = q;
            var gr = glow.AddComponent<MeshRenderer>();
            gr.sharedMaterial = art.SoftGlow;
            gr.shadowCastingMode = ShadowCastingMode.Off;
            if (!Low) Smoke(art, new Vector3(25.2f, 1.7f, 21f));
        }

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
            main.startLifetime = 7f;
            main.startSpeed = 1.2f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startColor = new Color(0.86f, 0.82f, 0.78f, 0.5f);
            main.maxParticles = 120;
            var em = ps.emission; em.rateOverTime = 14f;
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

        // A few soft shafts of light falling from the sun's gap in the cliffs through the dust over the far street.
        void Shafts(ViewArt art)
        {
            if (sun == null) return;
            var dir = -sun.transform.forward;
            var gap = new Vector3(dir.x, 0f, dir.z).normalized;
            var c = sun.color * (Time == TimeOfDay.Dusk ? 0.09f : 0.12f);
            for (int i = 0; i < 4; i++)
            {
                float w = 5f + i * 2.5f, h = 70f;
                var m = new Mesh { name = "Light shaft" };
                m.vertices = new[] { new Vector3(-w * 0.15f, 0f, 0), new Vector3(w * 0.15f, 0f, 0), new Vector3(w * 0.5f, h, 0), new Vector3(-w * 0.5f, h, 0) };
                m.uv = new[] { new Vector2(0.3f, 0.5f), new Vector2(0.7f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f) };
                var col = new[] { c * 0.2f, c * 0.2f, c, c };
                m.colors = col;
                m.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
                m.RecalculateBounds();
                owned.Add(m);
                var go = new GameObject("Light shaft");
                go.transform.SetParent(stage.transform, false);
                float side = (i - 1.5f) * 9f;
                var foot = townCam + gap * (110f + i * 12f) + Vector3.Cross(Vector3.up, gap) * side;
                foot.y = -2f;
                go.transform.position = foot;
                go.transform.rotation = Quaternion.LookRotation(gap) * Quaternion.Euler(0f, 0f, side * 0.6f);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = art.SoftGlow;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        void TownPlace(float t)
        {
            // A slow dolly along the street and a gentle rise and fall: about four minutes for a full swing.
            float s = Mathf.Sin(t * 0.026f + phase), c = Mathf.Cos(t * 0.019f + phase * 0.7f);
            var drift = new Vector3(s * 2.5f, Mathf.Sin(t * 0.04f + phase) * 0.4f, c * 1.2f);
            cam.transform.position = townCam + drift;
            cam.transform.rotation = Quaternion.LookRotation(townLook + new Vector3(drift.x * 0.6f, 0f, drift.z * 0.5f) - cam.transform.position);
            var face = Quaternion.LookRotation(-cam.transform.forward);
            for (int i = 0; i < lamps.Count; i++) if (lamps[i] != null) lamps[i].rotation = face;
        }
    }
}
