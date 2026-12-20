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
        static readonly string[] NorthRow = { "house", "saloon", "sheriff", "bank", "smithy", "market", "chapel", "house", "docsoffice" };
        static readonly string[] SouthRow = { "house", "stable", "telegraph", "house", "generator", "range" };

        Vector3 townCam, townLook;
        int looks;

        // Where the town stands: no tree, tuft or stone grows here.
        static bool InTown(float x, float z)
        {
            if (x > -30f && x < 34f && z > -9.5f && z < 9.5f) return true;           // the street and its two rows
            if (x > -19f && x < 0f && z > 9f && z < 22f) return true;               // the farms and the windmill
            if (x > 2f && x < 30f && z > 7f && z < 19f) return true;                // water tower, sawmill, mine
            if (z > 18.5f && z < 23.5f && x > -60f && x < 70f) return true;          // the railway
            return x > 30f && x < 120f && Mathf.Abs(z - Road(x)) < 3f;               // the wagon road out
        }

        // Where no grass grows inside the town: the street, under the two rows, the yards of the other buildings.
        static bool Built(float x, float z)
        {
            if (x > -30f && x < 36f && Mathf.Abs(z) < 2.4f) return true;
            if (x > -18f && x < 20f && z > 2.2f && z < 9f) return true;
            if (x > -15f && x < 13f && z < -2.6f && z > -9f) return true;
            if (x > -28f && x < -20f && Mathf.Abs(z) < 5f) return true;
            if (x > -19f && x < 0f && z > 9f && z < 22f) return true;
            if (x > 2f && x < 30f && z > 7f && z < 17f) return true;
            return z > 18.5f && z < 23.5f && x > -60f && x < 70f;
        }

        static float Road(float x) { return -2.2f - (x - 30f) * 0.08f; }

        // How trodden the ground is: the street, the side street to the farms, the yard of the town, the road out.
        static float Trodden(float x, float z)
        {
            float t = 0f;
            if (x > -30f && x < 36f) t = Mathf.Max(t, 1f - Mathf.SmoothStep(2f, 3.2f, Mathf.Abs(z)));
            if (x > -11f && x < -7f && z > 0f && z < 16f) t = Mathf.Max(t, 1f - Mathf.SmoothStep(1f, 2f, Mathf.Abs(x + 9f)));
            if (x > 30f) t = Mathf.Max(t, 1f - Mathf.SmoothStep(1f, 1.8f, Mathf.Abs(z - Road(x))));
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
            k.Block(new Vector3(1f, 0f, 2.75f), new Vector3(38f, 0.12f, 1.1f), Swatch.Plank, Swatch.Plank);
            Add(k, "Boardwalk", art);
            Grass(art, rng, new Vector2(-10f, -30f), new Vector2(40f, 35f), Low ? 300 : 1100, Built);
            Grass(art, rng, new Vector2(-80f, -50f), new Vector2(60f, 70f), Low ? 120 : 400, InTown);
            // Woods behind the town and across the railway, a few in the yards, two big trees framing the right.
            Woods(art, rng, new Vector2(-90f, 23.5f), new Vector2(40f, 75f), Low ? 50 : 150, 2.1f, InTown, 3);
            Woods(art, rng, new Vector2(-6f, 9f), new Vector2(24f, 45f), Low ? 16 : 45, 1.9f, Built, 5);
            Woods(art, rng, new Vector2(-70f, -45f), new Vector2(20f, -10f), Low ? 14 : 50, 1.8f, Built, 7);
            Woods(art, rng, new Vector2(-30f, 9f), new Vector2(30f, 18f), Low ? 4 : 10, 1.4f, InTown, 11);
            Tree(art, new Vector3(21f, 0f, 9.8f), 1.9f, 51, 0.04f);
            Tree(art, new Vector3(25.5f, 0f, -10.5f), 1.7f, 52, 0.05f);
            Tree(art, new Vector3(12f, 0f, 9.4f), 1.6f, 53, 0.3f);
            // Red cliffs round the far side, a nearer butte, boulders at the town's edge.
            Escarpment(art, rng, new Vector3(-150f, 0f, -80f), new Vector3(-135f, 0f, 90f), Low ? 6 : 10, 26f, 100);
            Escarpment(art, rng, new Vector3(-110f, 0f, 95f), new Vector3(40f, 0f, 120f), Low ? 5 : 9, 22f, 300);
            Escarpment(art, rng, new Vector3(-80f, 0f, 40f), new Vector3(-62f, 0f, 58f), 2, 15f, 500);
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
            TownBuilding("townhall", new Vector3(-24.5f, 0f, 0.4f), 270f);
            TownBuilding("windmill", new Vector3(-13f, 0f, 12f), 20f);
            TownBuilding("farm", new Vector3(-6.5f, 0f, 12.5f), -10f);
            TownBuilding("watchtower", new Vector3(-28f, 0f, -7f), 30f);
            if (!Low)
            {
                TownBuilding("farm", new Vector3(-15f, 0f, 18f), 15f);
                TownBuilding("sawmill", new Vector3(14f, 0f, 12f), -20f);
                TownBuilding("goldmine", new Vector3(26f, 0f, 15f), -35f);
                TownBuilding("homestead", new Vector3(-26f, 0f, 6f), 40f);
            }

            var k = new MeshKit();
            PlaceholderModels.WaterTower(k, new Vector3(5.5f, 0f, 10f), 20f, 7);
            Railway(k, 21f);
            Locomotive(k, new Vector3(9f, 0f, 21f));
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
                go.transform.position = new Vector3(x + w * 0.5f, 0f, z + Mathf.Sign(z) * d * 0.5f);
                x += w + 0.7f;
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
                if (!Low && i >= 4)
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
        // A film still of a standoff at the end of the day: the low sun just over the cliffs at the far end of the street,
        // behind the heroes, so their edges glow and their shadows run long toward the camera; a cool teal fill from the
        // camera's side keeps faces and hat brims readable; haze only in the far layer, so the near ones stay crisp.
        const float HeroX = 12f, CamX = 19f;

        void TownMood()
        {
            bool dusk = Time == TimeOfDay.Dusk;
            if (sun != null)
            {
                sun.color = dusk ? new Color(1f, 0.55f, 0.3f) : new Color(1f, 0.7f, 0.42f);
                sun.intensity = dusk ? 2.2f : 2.8f;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.9f;
                sun.transform.rotation = Quaternion.Euler(dusk ? 7f : 9f, 98f, 0f);
            }
            if (fill != null)
            {
                // From the camera's left, a little high: the side light on the faces, cool against the warm rim.
                fill.color = dusk ? new Color(0.45f, 0.62f, 0.78f) : new Color(0.55f, 0.72f, 0.82f);
                fill.intensity = dusk ? 0.75f : 0.85f;
                fill.transform.rotation = Quaternion.Euler(22f, 98f + 180f + 38f, 0f);
            }
            if (rim != null)
            {
                // A warm kicker behind the pair, low, for the glow on shoulders and hats.
                rim.enabled = true;
                rim.color = dusk ? new Color(1f, 0.6f, 0.35f) : new Color(1f, 0.75f, 0.5f);
                rim.intensity = 14f;
                rim.range = 9f;
                rim.spotAngle = 60f;
                rim.transform.position = new Vector3(HeroX - 4f, 2.2f, 0.9f);
                rim.transform.LookAt(new Vector3(HeroX, 1f, 0.9f));
            }
            // A soft key from the camera's left for the faces and hat brims (no shadows), so they never go to silhouette.
            var key = new GameObject("Key light").AddComponent<UnityEngine.Light>();
            key.transform.SetParent(stage.transform, false);
            key.type = LightType.Spot;
            key.color = dusk ? new Color(0.8f, 0.82f, 0.95f) : new Color(1f, 0.9f, 0.8f);
            key.intensity = 10f;
            key.range = 14f;
            key.spotAngle = 40f;
            key.shadows = LightShadows.None;
            key.transform.position = new Vector3(CamX - 1f, 2.6f, -3.2f);
            key.transform.LookAt(new Vector3(HeroX, 1.1f, 1.2f));
            RenderSettings.ambientSkyColor = dusk ? new Color(0.22f, 0.32f, 0.42f) : new Color(0.3f, 0.4f, 0.5f);
            RenderSettings.ambientEquatorColor = dusk ? new Color(0.3f, 0.26f, 0.26f) : new Color(0.42f, 0.34f, 0.3f);
            RenderSettings.ambientGroundColor = dusk ? new Color(0.06f, 0.05f, 0.05f) : new Color(0.09f, 0.07f, 0.06f);
            RenderSettings.fogColor = dusk ? new Color(0.78f, 0.48f, 0.36f) : new Color(0.92f, 0.66f, 0.44f);
            skyTop = dusk ? new Color(0.12f, 0.2f, 0.34f) : new Color(0.2f, 0.34f, 0.5f);
            skyHorizon = dusk ? new Color(1f, 0.55f, 0.3f) : new Color(1f, 0.76f, 0.46f);
        }

        void TownFigures(System.Random rng)
        {
            // In the right two thirds, about a third of the frame high, turned three-quarters to the camera.
            if (Stance == Pose.Standoff && Heroes.Count > 1)
            {
                Figure(Heroes[0], 0, new Vector3(HeroX, 0f, 0.1f), 40f, 0f);
                Figure(Heroes[1], 1, new Vector3(HeroX - 0.3f, 0f, 2.35f), 140f, 0f);
                return;
            }
            Figure(Heroes[0], 0, new Vector3(HeroX, 0f, 1.1f), 70f + (float)rng.NextDouble() * 25f, 0f);
            if (Heroes.Count > 1) Figure(Heroes[1], 0, new Vector3(HeroX - 1.2f, 0f, 2.3f), 85f + (float)rng.NextDouble() * 20f, 0f);
        }

        void TownFrame(System.Random rng)
        {
            lamps.RemoveAll(t => t == null);
            if (cam == null) return;
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 450f;
            RenderSettings.fogStartDistance = 70f;
            RenderSettings.fogEndDistance = 400f;
            // Low in the street, a long lens: the pair sharp, the false fronts and the water tower behind, the cliffs in
            // the haze, and a cart at the bottom right edge for the near layer.
            townCam = new Vector3(CamX, 1.6f, 0.15f);
            townLook = new Vector3(HeroX, 1.05f, 0.05f);
            TownPlace(0f);
            var k = new MeshKit();
            Goods(k, AgeOfVillages.View.Clutter.Cart, new Vector3(CamX - 2.6f, 0f, 1.55f), 80f, 90);
            Goods(k, AgeOfVillages.View.Clutter.Barrels, new Vector3(CamX - 2.2f, 0f, 0.95f), 20f, 91);
            Add(k, "Near layer", ViewArt.Require());
            Grade(Vector3.Distance(townCam, townLook));
        }

        void TownPlace(float t)
        {
            // A slow dolly along the street and a gentle rise and fall: about four minutes for a full swing.
            float s = Mathf.Sin(t * 0.026f + phase), c = Mathf.Cos(t * 0.019f + phase * 0.7f);
            var drift = new Vector3(s * 0.5f, Mathf.Sin(t * 0.04f + phase) * 0.06f, c * 0.25f);
            cam.transform.position = townCam + drift;
            cam.transform.rotation = Quaternion.LookRotation(townLook + new Vector3(0f, 0f, drift.z * 0.5f) - cam.transform.position);
            var face = Quaternion.LookRotation(-cam.transform.forward);
            for (int i = 0; i < lamps.Count; i++) if (lamps[i] != null) lamps[i].rotation = face;
        }
    }
}
