using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using M = AgeOfVillages.View.PlaceholderModels;

namespace AgeOfVillages.View
{
    // The country round the menu's shots, made of the match's own pieces: the desert ground shader with its photo
    // materials, the map's rock (RockMesh in RockLook's stone), the badlands trees and grass of MapFlora, and a film
    // grade over it all. Nothing here runs per frame.
    public sealed partial class MenuShot
    {
        static MapLook Look { get { return MapLook.Default; } }

        // The ground: one flat sheet in the desert ground shader; its paint (earth, grass, the trodden street) is drawn
        // here in code, the shader lays the photographed earth, sand, grass and gravel over it by colour.

        // Two sheets of the same paint: a fine one under the shot, a coarse one out to the horizon.
        void DesertSheet(ViewArt art, System.Func<float, float, float> trodden)
        {
            Sheet(art, trodden, new Rect(-300f, -120f, 700f, 620f), Low ? 256 : 512, -0.09f);
            Sheet(art, trodden, new Rect(-34f, -16f, 88f, 88f), Low ? 512 : 1024, -0.02f);
        }

        void Sheet(ViewArt art, System.Func<float, float, float> trodden, Rect area, int n, float level)
        {
            float GroundX0 = area.x, GroundZ0 = area.y, GroundW = area.width, GroundD = area.height;
            var look = Look;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Menu ground paint", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            var trail = Color.Lerp(look.Trail, new Color(0.78f, 0.65f, 0.54f), 0.75f); var rut = look.TrailRut;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float x = GroundX0 + (i + 0.5f) / n * GroundW, z = GroundZ0 + (j + 0.5f) / n * GroundD;
                    float big = Mathf.PerlinNoise(x * 0.018f + 3.1f, z * 0.018f + 7.7f);
                    var c = Color.Lerp(look.Earth, look.EarthDark, DesertZones.Step(0.35f, 0.8f, big) * 0.6f);
                    float g = Grassy(x, z);
                    c = Color.Lerp(c, Color.Lerp(look.Grass, look.GrassDark, Mathf.PerlinNoise(x * 0.2f, z * 0.2f)), g);
                    float t = trodden(x, z);
                    c = Color.Lerp(c, trail, t);
                    float r = Mathf.PerlinNoise(x * 0.9f + 11f, z * 0.9f) * t;
                    if (r > 0.55f) c = Color.Lerp(c, rut, (r - 0.55f) * 1.6f);
                    float stone = DesertZones.Step(0.62f, 0.8f, Mathf.PerlinNoise(x * 0.07f + 40f, z * 0.07f + 9f)) * (1f - t);
                    c = Color.Lerp(c, look.VergeStone, stone * 0.7f);
// Red earth where it is bare, sand on the trodden ways, the sage kept grey-green.
                    c = Color.Lerp(c, Red(c), (0.8f - 0.62f * g) * (1f - 0.72f * t));
                    // Hooves, wheels and rain: small darker scuffs everywhere.
                    float scuff = Mathf.PerlinNoise(x * 1.7f + 5f, z * 1.7f + 31f) * Mathf.PerlinNoise(x * 0.31f + 2f, z * 0.31f + 3f);
                    px[j * n + i] = c * ((0.96f + 0.04f * t) * (1f - 0.4f * (1f - 0.7f * t) * DesertZones.Step(0.2f, 0.5f, scuff)));
                }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            owned.Add(tex);

            var shader = Resources.Load<Shader>("DesertGround");
            Material mat;
            if (shader != null && shader.isSupported)
            {
                mat = new Material(shader) { name = "Menu ground (runtime)" };
                mat.SetTexture("_BaseMap", tex);
                mat.SetTexture("_NoiseMap", DesertTextures.NoiseMap);
                mat.SetVector("_WindDir", new Vector4(0.93f, 0.37f, 0f, 0f));
                look.Apply(mat);
                GroundMaterials.Dress(mat, look);
                if (Low) mat.EnableKeyword("_GROUND_LITE");
            }
            else
            {
                mat = new Material(art.Ground) { name = "Menu ground (runtime, plain)" };
                mat.SetTexture("_BaseMap", tex);
            }
            owned.Add(mat);

            var mesh = new Mesh { name = "Menu ground" };
            mesh.vertices = new[]
            {
                new Vector3(GroundX0, level, GroundZ0), new Vector3(GroundX0 + GroundW, level, GroundZ0),
                new Vector3(GroundX0 + GroundW, level, GroundZ0 + GroundD), new Vector3(GroundX0, level, GroundZ0 + GroundD),
            };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            owned.Add(mesh);
            var go = MeshObject("Ground", mesh, mat, false);
            go.GetComponent<MeshRenderer>().receiveShadows = true;
        }

        static Color Red(Color c)
        {
            float v = (c.r + c.g + c.b) / 3f;
            return new Color(Mathf.Min(1f, v * 1.2f), v * 0.79f, v * 0.64f);
        }

        /// <summary>How much grass grows here (0 bare earth, 1 a thick patch), the same for the paint and the tufts.</summary>
        static float Grassy(float x, float z)
        {
            float a = Mathf.PerlinNoise(x * 0.06f + 1.7f, z * 0.06f + 5.3f) * 0.7f + Mathf.PerlinNoise(x * 0.21f, z * 0.21f + 2f) * 0.3f;
            return DesertZones.Step(0.42f, 0.62f, a);
        }

        // Grass and low bushes where the paint says grass grows, and loose stones in drifts.
        void Grass(ViewArt art, System.Random rng, Vector2 min, Vector2 max, int count, System.Func<float, float, bool> clear, float stones = 1f)
        {
            var k = new MeshKit();
            var rocks = new RockMesh();
            for (int i = 0, placed = 0; i < count * 4 && placed < count; i++)
            {
                float x = Mathf.Lerp(min.x, max.x, (float)rng.NextDouble()), z = Mathf.Lerp(min.y, max.y, (float)rng.NextDouble());
                if (clear(x, z)) continue;
                float g = Grassy(x, z), roll = (float)rng.NextDouble();
                var at = new Vector3(x, 0f, z);
                float yaw = (float)rng.NextDouble() * 360f;
                if (g > 0.3f || roll < 0.25f)
                {
                    if (roll < 0.12f) M.Bush(k, at, yaw, 0.55f + 0.5f * (float)rng.NextDouble(), i, roll < 0.06f ? M.JuniperGrey : M.SageGrey);
                    else M.GrassTuft(k, at, yaw, 0.7f + 0.6f * (float)rng.NextDouble(), i, roll < 0.6f ? M.SageGrey : M.Straw, roll > 0.85f);
                    placed++;
                }
                else if (roll > 0.9f && roll < 0.907f)
                {
                    M.Cactus(k, at, yaw, 0.75f + 0.55f * (float)rng.NextDouble(), i);
                    placed++;
                }
                else if (roll > 0.93f)
                {
                    rocks.Stone(at, stones * (0.15f + 0.35f * (float)rng.NextDouble()), i, roll > 0.97f);
                    placed++;
                }
            }
            Plants(k, "Grass", art);
            if (rocks.Verts.Count == 0) return;
            // Loose stones are dusty and dull, not the bright rock of the buttes.
            var dull = new Material(Rock(art)) { name = "Stones (runtime)" };
            owned.Add(dull);
            foreach (var id in new[] { "_Deep", "_Dark", "_Mid", "_Light", "_Cap" })
                if (dull.HasProperty(id)) dull.SetColor(id, Color.Lerp(dull.GetColor(id), new Color(0.5f, 0.41f, 0.36f) * (id == "_Deep" ? 0.4f : id == "_Dark" ? 0.7f : 1f), 0.7f));
            var mesh = rocks.ToMesh("Stones");
            owned.Add(mesh);
            MeshObject("Stones", mesh, dull, true);
        }

        // Trees of the badlands (MapFlora's own species): ragged pines, pinyons, junipers, now and then a cottonwood.
        void Woods(ViewArt art, System.Random rng, Vector2 min, Vector2 max, int count, float scale, System.Func<float, float, bool> clear, int salt)
        {
            var k = new MeshKit();
            for (int i = 0, placed = 0; i < count * 5 && placed < count; i++)
            {
                float x = Mathf.Lerp(min.x, max.x, (float)rng.NextDouble()), z = Mathf.Lerp(min.y, max.y, (float)rng.NextDouble());
                // In clumps: a tree stands where the woods' noise is high.
                if (Mathf.PerlinNoise(x * 0.08f + salt, z * 0.08f) < 0.42f || clear(x, z)) continue;
                MapFlora.Tree(Look, k, new Vector3(x, 0f, z), (float)rng.NextDouble() * 360f, scale * (0.8f + 0.5f * (float)rng.NextDouble()), salt * 1000 + i, 0.06f + 0.94f * (float)rng.NextDouble());
                placed++;
            }
            Plants(k, "Trees", art);
        }

        void Tree(ViewArt art, Vector3 at, float scale, int id, float pick)
        {
            var k = new MeshKit();
            MapFlora.Tree(Look, k, at, id * 37f, scale, id, pick);
            Plants(k, "Tree", art);
        }

        void Plants(MeshKit k, string name, ViewArt art)
        {
            var mesh = k.ToMesh(name);
            if (mesh.vertexCount == 0) { Destroy(mesh); return; }
            owned.Add(mesh);
            var go = MeshObject(name, mesh, art.ModelMaterial, true);
            go.GetComponent<MeshRenderer>().sharedMaterial = Flora.For(mesh, art.ModelMaterial);
        }

        // ---------------- Rock ----------------

        Material rockMat;

        Material Rock(ViewArt art)
        {
            if (rockMat == null) { rockMat = RockLook.Material(Look, art); owned.Add(rockMat);
                if (rockMat.HasProperty("_Beds")) rockMat.SetVector("_Beds", new Vector4(0.1f, 0.035f, 0.55f, 1.3f)); // buttes: thick level beds
                if (rockMat.HasProperty("_Foot")) rockMat.SetColor("_Foot", Red(Color.Lerp(Look.Earth, Look.EarthDark, 0.35f))); }
            return rockMat;
        }

        void RockObject(RockMesh m, string name, ViewArt art, bool shadows = true)
        {
            if (m.Verts.Count == 0) return;
            var mesh = m.ToMesh(name);
            owned.Add(mesh);
            MeshObject(name, mesh, Rock(art), shadows);
        }

        static RockShape Cut(float radius, float height, System.Random rng, bool far)
        {
            float f = (float)rng.NextDouble(), g = (float)rng.NextDouble();
            bool big = height > 1.5f || radius > 1.2f;
            return new RockShape
            {
                Radius = radius, Depth = 0.72f + 0.26f * f, Height = height,
                Sides = Low ? (big ? 14 : 10) : far ? 26 : big ? 30 : 20,
                Layers = Low ? (big ? 3 : 1) : Mathf.Clamp(Mathf.RoundToInt(height / (far ? 3f : 0.5f)), 2, 7),
                Crease = 0.21f + 0.09f * g, Ledge = 0.045f + 0.05f * f, Square = far ? 4.2f + 1.2f * g : 2.7f + 2.2f * g,
                Block = far ? 0.8f : 0.45f + 0.4f * f,
                Lean = new Vector2(g - 0.5f, f - 0.5f) * height * 0.04f,
            };
        }

        /// <summary>A stand of tall rock grown together (a butte or a run of cliff), its talus round it.</summary>
        static void Butte(RockMesh m, Vector3 at, float radius, float tall, System.Random rng, int id)
        {
            int n = 3 + rng.Next(3);
            for (int i = 0; i < n; i++)
            {
                float a = i * 2.4f + (float)rng.NextDouble() * 6f, d = i == 0 ? 0f : radius * (0.7f + 0.3f * i / n);
                float r = radius * (i == 0 ? 1f : 0.45f + 0.3f * (float)rng.NextDouble());
                float h = tall * (i == 0 ? 1f : 0.35f + 0.5f * (float)rng.NextDouble());
                m.Body(at + new Vector3(Mathf.Cos(a) * d, -0.3f, Mathf.Sin(a) * d), a, Cut(r, h, rng, true), id + i);
            }
            int stones = Low ? 4 : 14;
            for (int i = 0; i < stones; i++)
            {
                float a = (float)rng.NextDouble() * 6.28f, d = radius * (1.3f + (float)rng.NextDouble());
                m.Stone(at + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d), radius * (0.06f + 0.1f * (float)rng.NextDouble()), id * 5 + i);
            }
        }

        /// <summary>A great layered butte: a broad stepped body, a narrower crown, towers grown to its sides, and a wide
        /// foot of fallen rock running out into the plain.</summary>
        static void Mesa(RockMesh m, Vector3 at, float radius, float tall, System.Random rng, int id)
        {
            rng = new System.Random(id * 7919); // the same rock at every launch: these stand where the picture needs them
            float turn = (float)rng.NextDouble() * 6.28f;
            var shape = new RockShape { Radius = radius, Depth = 0.85f, Height = tall * 0.6f, Sides = Low ? 22 : 42, Layers = Low ? 4 : 8,
                Crease = 0.26f, Ledge = 0.09f, Square = 4.2f, Block = 0.95f };
            m.Body(at, turn, shape, id);
            shape.Radius = radius * 0.7f; shape.Height = tall; shape.Square = 5f; shape.Layers = Low ? 5 : 11; shape.Ledge = 0.08f; shape.Crease = 0.24f;
            m.Body(at + new Vector3(radius * 0.08f, 0f, radius * 0.1f), turn + 1f, shape, id + 1);
            int towers = 3 + rng.Next(3);
            for (int i = 0; i < towers; i++)
            {
                float a = turn + i * 6.28f / towers + (float)rng.NextDouble(), r = radius * (0.26f + 0.2f * (float)rng.NextDouble());
                shape.Radius = r; shape.Height = tall * (0.3f + 0.45f * (float)rng.NextDouble()); shape.Sides = Low ? 14 : 26; shape.Layers = Low ? 3 : 7; shape.Square = 4f;
                m.Body(at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius * 0.86f, a, shape, id + 2 + i);
            }
            m.Talus(at, radius * 0.8f, radius * 2.15f, tall * 0.34f, Low ? 28 : 64, Low ? 7 : 12, id + 9);
            for (int i = 0; i < (Low ? 6 : 26); i++)
            {
                float a = (float)rng.NextDouble() * 6.28f, d = radius * (1.7f + 1.1f * (float)rng.NextDouble());
                m.Stone(at + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d), radius * (0.03f + 0.06f * (float)rng.NextDouble()), id * 5 + i);
            }
        }

        /// <summary>A long red escarpment along a line, broken into buttes, the near ones lower.</summary>
        void Escarpment(ViewArt art, System.Random rng, Vector3 from, Vector3 to, int stands, float tall, int id)
        {
            var m = new RockMesh();
            for (int i = 0; i < stands; i++)
            {
                float t = (i + (float)rng.NextDouble() * 0.6f) / stands;
                var at = Vector3.Lerp(from, to, t) + new Vector3((float)rng.NextDouble() * 10f - 5f, 0f, (float)rng.NextDouble() * 10f - 5f);
                Butte(m, at, 9f + 7f * (float)rng.NextDouble(), tall * (0.6f + 0.5f * (float)rng.NextDouble()), rng, id + i * 13);
            }
            RockObject(m, "Cliffs", art, !Low);
        }

        /// <summary>A few boulders in a group, low, with stones spilling off one side.</summary>
        void Boulders(ViewArt art, System.Random rng, Vector3 at, float size, int id)
        {
            var m = new RockMesh();
            m.Body(at, (float)rng.NextDouble() * 6f, Cut(size, size * 0.9f, rng, false), id);
            for (int i = 0; i < 3; i++)
            {
                float a = (float)rng.NextDouble() * 6.28f;
                m.Body(at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * size * 1.1f, a, Cut(size * 0.55f, size * 0.5f, rng, false), id + i + 1);
            }
            for (int i = 0; i < 8; i++)
            {
                float a = (float)rng.NextDouble() * 2f, d = size * (1.5f + (float)rng.NextDouble() * 1.5f);
                m.Stone(at + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d), size * 0.12f * (0.5f + (float)rng.NextDouble()), id * 7 + i);
            }
            RockObject(m, "Boulders", art);
        }

        // ---------------- The grade ----------------

        // A film grade over the shot: a little more contrast, cool shade, a light vignette and, but on Low,
        // a bloom for the low sun, the lamps and the windows. Low keeps the camera's post as it was (the menu's own
        // vignette texture still frames it).
        void Grade(float focus = 8f)
        {
            if (cam == null || Low) return;
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null) data.renderPostProcessing = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Menu grade (runtime)";
            owned.Add(profile);
            bool dusk = Time == TimeOfDay.Dusk;
            var grade = profile.Add<ColorAdjustments>(false);
            grade.contrast.Override(14f);
            grade.saturation.Override(4f);
            grade.postExposure.Override(dusk ? 0.5f : 0.4f);
            grade.colorFilter.Override(Color.white);
            // Blue-violet in the shade, only a breath of warmth in the light: the sun brings that itself.
            var split = profile.Add<SplitToning>(false);
            split.shadows.Override(new Color(0.45f, 0.48f, 0.57f));
            split.highlights.Override(new Color(0.54f, 0.51f, 0.47f));
            split.balance.Override(0f);
            var smh = profile.Add<ShadowsMidtonesHighlights>(false);
            smh.shadows.Override(new Vector4(0.98f, 1f, 1.03f, 0.05f));
            if (focus > 0f && GraphicsQuality.Current == GraphicsQuality.Level.High) // not in the high view (focus < 0)
            {
                var dof = profile.Add<DepthOfField>(false);
                dof.mode.Override(DepthOfFieldMode.Bokeh);
                dof.focusDistance.Override(focus);
                dof.focalLength.Override(70f);
                dof.aperture.Override(4f);
            }
            var balance = profile.Add<WhiteBalance>(false);
            balance.temperature.Override(0f);
            balance.tint.Override(0f);
            var vignette = profile.Add<Vignette>(false);
            vignette.color.Override(new Color(0.04f, 0.04f, 0.08f));
            vignette.intensity.Override(0.16f);
            vignette.smoothness.Override(0.5f);
            var bloom = profile.Add<Bloom>(false);
            bloom.intensity.Override(dusk ? 0.35f : 0.25f);
            bloom.threshold.Override(1.15f);
            bloom.scatter.Override(0.5f);
            bloom.tint.Override(new Color(1f, 0.92f, 0.84f));
            var go = new GameObject("Menu grade");
            go.transform.SetParent(stage.transform, false);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 30f;
            volume.weight = 1f;
            volume.sharedProfile = profile;
        }
    }
}
