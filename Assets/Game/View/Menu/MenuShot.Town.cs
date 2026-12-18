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

        void TownGround(ViewArt art, System.Random rng)
        {
            lamps.Clear();
            TownName = FrontendText.Load().Town(rng.Next(1000));
            var k = new MeshKit();
            k.Cylinder(new Vector3(0, -0.1f, 20f), 190f, 190f, 0.1f, 28, Swatch.Adobe, Swatch.Adobe);
            // Main street, a side street to the farms, and the wagon road out of town.
            k.Block(new Vector3(3f, -0.03f, 0f), new Vector3(48f, 0.04f, 4.6f), Swatch.Soil);
            k.Block(new Vector3(-9f, -0.035f, 8f), new Vector3(3f, 0.04f, 13f), Swatch.Soil);
            k.Block(new Vector3(34f, -0.04f, -3f), new Vector3(22f, 0.04f, 2.6f), Swatch.Soil);
            // Boardwalks in front of the north row.
            k.Block(new Vector3(1f, 0f, 2.75f), new Vector3(38f, 0.12f, 1.1f), Swatch.Plank, Swatch.Plank);
            int scatter = Low ? 40 : 110;
            for (int i = 0; i < scatter; i++)
            {
                var at = new Vector3(-40f + (float)rng.NextDouble() * 85f, 0f, -22f + (float)rng.NextDouble() * 50f);
                if (at.x > -24f && at.x < 30f && at.z > -9f && at.z < 9f) continue; // the town itself
                int pick = rng.Next(6);
                float yaw = (float)rng.NextDouble() * 360f;
                if (pick <= 1) PlaceholderModels.Tuft(k, at, yaw, 0.8f + (float)rng.NextDouble() * 0.7f, i);
                else if (pick == 2) PlaceholderModels.Rock(k, at, yaw, 0.4f + (float)rng.NextDouble() * 0.8f, i);
                else if (pick == 3) PlaceholderModels.DryBush(k, at, yaw, 0.7f, i);
                else PlaceholderModels.Cactus(k, at, yaw, 1f + (float)rng.NextDouble() * 0.7f, i);
            }
            // Mesas round the horizon, a red ridge behind the town.
            for (int i = 0; i < 11; i++)
            {
                float a = (-40f + i * 26f) * Mathf.Deg2Rad;
                var at = new Vector3(Mathf.Sin(a) * 120f + 10f, 0f, Mathf.Cos(a) * 95f + 30f + (float)rng.NextDouble() * 20f);
                PlaceholderModels.Mesa(k, at, (float)rng.NextDouble() * 360f, 12f + (float)rng.NextDouble() * 14f, 10f + (float)rng.NextDouble() * 18f, i + 3);
            }
            for (int i = 0; i < 4; i++)
                PlaceholderModels.Mesa(k, new Vector3(-10f + i * 16f + (float)rng.NextDouble() * 6f, 0f, 46f + (float)rng.NextDouble() * 10f),
                    (float)rng.NextDouble() * 360f, 6f + (float)rng.NextDouble() * 4f, 8f + (float)rng.NextDouble() * 7f, i + 40);
            Add(k, "Town ground", art);
        }

        void TownProps(ViewArt art, System.Random rng)
        {
            float lit = Time == TimeOfDay.Dusk ? 1f : 0.75f;
            WindowGlow.Level = lit;
            Row(NorthRow, -17f, 3.4f, 0f);
            Row(SouthRow, -14f, -3.4f, 180f);
            TownBuilding("townhall", new Vector3(24.5f, 0f, 0.6f), 90f);
            TownBuilding("windmill", new Vector3(-13f, 0f, 12f), 20f);
            TownBuilding("farm", new Vector3(-6.5f, 0f, 12.5f), -10f);
            TownBuilding("watchtower", new Vector3(-22f, 0f, -5f), 30f);
            if (!Low)
            {
                TownBuilding("farm", new Vector3(-15f, 0f, 18f), 15f);
                TownBuilding("sawmill", new Vector3(14f, 0f, 12f), -20f);
                TownBuilding("goldmine", new Vector3(26f, 0f, 15f), -35f);
                TownBuilding("homestead", new Vector3(-26f, 0f, 6f), 40f);
            }

            var k = new MeshKit();
            WaterTower(k, new Vector3(5.5f, 0f, 10f));
            Railway(k, 21f);
            Locomotive(k, new Vector3(9f, 0f, 21f));
            Fence(k, new Vector3(-17f, 0f, 9f), 9);
            for (int i = 0; i < 6; i++) Hitch(k, new Vector3(-13f + i * 6.2f, 0f, 1.95f));
            for (int i = 0; i < 9; i++) Barrel(k, new Vector3(-15f + i * 4.6f + (float)rng.NextDouble(), 0f, 2.1f + (i % 2) * 0.3f));
            Add(k, "Town props", art);
            Lamps(art);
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
            try { go = PlaceholderModels.Building(id, 0); }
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
            }
            Add(k, "Lamps", art);
        }

        readonly System.Collections.Generic.List<Transform> lamps = new System.Collections.Generic.List<Transform>();

        // The town's own light: a low warm sun raking down the street, cool blue shade, a violet haze far off,
        // so the lit windows and lamps read against it. Sundown is the same street half an hour earlier.
        void TownMood()
        {
            bool dusk = Time == TimeOfDay.Dusk;
            if (sun != null)
            {
                sun.color = dusk ? new Color(1f, 0.56f, 0.36f) : new Color(1f, 0.7f, 0.45f);
                sun.intensity = dusk ? 1.05f : 1.5f;
                sun.transform.rotation = Quaternion.Euler(dusk ? 7f : 13f, 248f, 0f);
            }
            RenderSettings.ambientSkyColor = dusk ? new Color(0.3f, 0.34f, 0.55f) : new Color(0.42f, 0.44f, 0.6f);
            RenderSettings.ambientEquatorColor = dusk ? new Color(0.42f, 0.33f, 0.4f) : new Color(0.58f, 0.44f, 0.42f);
            RenderSettings.ambientGroundColor = dusk ? new Color(0.13f, 0.1f, 0.12f) : new Color(0.2f, 0.15f, 0.13f);
            RenderSettings.fogColor = dusk ? new Color(0.42f, 0.33f, 0.46f) : new Color(0.66f, 0.47f, 0.44f);
            skyTop = dusk ? new Color(0.08f, 0.1f, 0.26f) : new Color(0.2f, 0.2f, 0.4f);
            skyHorizon = dusk ? new Color(0.86f, 0.44f, 0.36f) : new Color(0.98f, 0.6f, 0.36f);
        }

        void TownFigures(System.Random rng)
        {
            Figure(Heroes[0], 0, new Vector3(6.2f, 0f, -0.6f), 190f + (float)rng.NextDouble() * 30f, 0f);
            if (Heroes.Count > 1)
                Figure(Heroes[1], Stance == Pose.Standoff ? 1 : 0, Stance == Pose.Standoff ? new Vector3(10.5f, 0f, 0.2f) : new Vector3(7.3f, 0f, 0.2f),
                    Stance == Pose.Standoff ? 270f : 200f, 0f);
            if (Stance == Pose.Standoff && figures.Count > 0) figures[0].rotation = Quaternion.Euler(0f, 90f, 0f);
        }

        void TownFrame(System.Random rng)
        {
            lamps.RemoveAll(t => t == null);
            if (cam == null) return;
            cam.fieldOfView = 38f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 420f;
            RenderSettings.fogStartDistance = 60f;
            RenderSettings.fogEndDistance = 300f;
            // The town sits right of centre, clear of the title column on the left.
            townCam = new Vector3(-9f + (float)rng.NextDouble() * 2f, 8.6f, -18.5f);
            townLook = new Vector3(-0.5f, 2.2f, 3f);
            TownPlace(0f);
        }

        void TownPlace(float t)
        {
            // A slow dolly along the street and a gentle rise and fall: about four minutes for a full swing.
            float s = Mathf.Sin(t * 0.026f + phase), c = Mathf.Cos(t * 0.019f + phase * 0.7f);
            var drift = new Vector3(s * 7f, Mathf.Sin(t * 0.04f + phase) * 0.8f, c * 2.2f);
            cam.transform.position = townCam + drift;
            cam.transform.rotation = Quaternion.LookRotation(townLook + new Vector3(drift.x * 0.55f, 0f, drift.z * 0.3f) - cam.transform.position);
            var face = Quaternion.LookRotation(-cam.transform.forward);
            for (int i = 0; i < lamps.Count; i++) if (lamps[i] != null) lamps[i].rotation = face;
        }
    }
}
