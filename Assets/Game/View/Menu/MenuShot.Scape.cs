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
        const float GroundX0 = -200f, GroundZ0 = -130f, GroundW = 440f, GroundD = 440f;

        void DesertSheet(ViewArt art, System.Func<float, float, float> trodden)
        {
            var look = Look;
            int n = Low ? 512 : 1024;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Menu ground paint", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            var trail = look.Trail; var rut = look.TrailRut;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float x = GroundX0 + (i + 0.5f) / n * GroundW, z = GroundZ0 + (j + 0.5f) / n * GroundD;
                    float big = Mathf.PerlinNoise(x * 0.018f + 3.1f, z * 0.018f + 7.7f);
                    var c = Color.Lerp(look.Earth, look.EarthDark, Mathf.SmoothStep(0.35f, 0.8f, big) * 0.6f);
                    float g = Grassy(x, z);
                    c = Color.Lerp(c, Color.Lerp(look.Grass, look.GrassDark, Mathf.PerlinNoise(x * 0.2f, z * 0.2f)), g);
                    float t = trodden(x, z);
                    c = Color.Lerp(c, trail, t * 0.9f);
                    float r = Mathf.PerlinNoise(x * 0.9f + 11f, z * 0.9f) * t;
                    if (r > 0.55f) c = Color.Lerp(c, rut, (r - 0.55f) * 1.6f);
                    float stone = Mathf.SmoothStep(0.62f, 0.8f, Mathf.PerlinNoise(x * 0.07f + 40f, z * 0.07f + 9f)) * (1f - t);
                    c = Color.Lerp(c, look.VergeStone, stone * 0.7f);
                    px[j * n + i] = Color.Lerp(c, Red(c), 0.85f); // the red desert floor of the badlands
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
                new Vector3(GroundX0, -0.02f, GroundZ0), new Vector3(GroundX0 + GroundW, -0.02f, GroundZ0),
                new Vector3(GroundX0 + GroundW, -0.02f, GroundZ0 + GroundD), new Vector3(GroundX0, -0.02f, GroundZ0 + GroundD),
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
            return new Color(Mathf.Min(1f, v * 1.28f), v * 0.7f, v * 0.5f);
        }

        /// <summary>How much grass grows here (0 bare earth, 1 a thick patch), the same for the paint and the tufts.</summary>
        static float Grassy(float x, float z)
        {
            float a = Mathf.PerlinNoise(x * 0.06f + 1.7f, z * 0.06f + 5.3f) * 0.7f + Mathf.PerlinNoise(x * 0.21f, z * 0.21f + 2f) * 0.3f;
            return Mathf.SmoothStep(0.42f, 0.62f, a);
        }

        // Grass and low bushes where the paint says grass grows, and loose stones in drifts.
        void Grass(ViewArt art, System.Random rng, Vector2 min, Vector2 max, int count, System.Func<float, float, bool> clear)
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
                    if (roll < 0.12f) M.Bush(k, at, yaw, 0.9f + 0.7f * (float)rng.NextDouble(), i, roll < 0.06f ? M.JuniperGrey : M.SageGrey);
                    else M.GrassTuft(k, at, yaw, 0.7f + 0.6f * (float)rng.NextDouble(), i, roll < 0.6f ? M.SageGrey : M.Straw, roll > 0.85f);
                    placed++;
                }
                else if (roll > 0.9f && roll < 0.93f)
                {
                    M.Cactus(k, at, yaw, 1.2f + 0.8f * (float)rng.NextDouble(), i);
                    placed++;
                }
                else if (roll > 0.93f)
                {
                    rocks.Stone(at, 0.15f + 0.35f * (float)rng.NextDouble(), i, roll > 0.97f);
                    placed++;
                }
            }
            Plants(k, "Grass", art);
            RockObject(rocks, "Stones", art);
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
            if (rockMat == null) { rockMat = RockLook.Material(Look, art); owned.Add(rockMat); }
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

        // A film grade over the shot: a little more contrast, warm white balance, a soft brown vignette and, but on Low,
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
            grade.contrast.Override(20f);
            grade.saturation.Override(6f);
            grade.postExposure.Override(dusk ? 0.25f : 0.15f);
            grade.colorFilter.Override(Color.white);
            // Teal in the shade, warm in the light.
            var split = profile.Add<SplitToning>(false);
            split.shadows.Override(new Color(0.32f, 0.55f, 0.62f));
            split.highlights.Override(new Color(0.85f, 0.6f, 0.38f));
            split.balance.Override(10f);
            var smh = profile.Add<ShadowsMidtonesHighlights>(false);
            smh.shadows.Override(new Vector4(0.96f, 1f, 1.04f, 0.04f));
            if (focus > 0f && GraphicsQuality.Current == GraphicsQuality.Level.High) // not in the high view (focus < 0)
            {
                var dof = profile.Add<DepthOfField>(false);
                dof.mode.Override(DepthOfFieldMode.Bokeh);
                dof.focusDistance.Override(focus);
                dof.focalLength.Override(70f);
                dof.aperture.Override(4f);
            }
            var balance = profile.Add<WhiteBalance>(false);
            balance.temperature.Override(dusk ? 2f : 6f);
            balance.tint.Override(2f);
            var vignette = profile.Add<Vignette>(false);
            vignette.color.Override(new Color(0.09f, 0.04f, 0.02f));
            vignette.intensity.Override(0.34f);
            vignette.smoothness.Override(0.5f);
            var bloom = profile.Add<Bloom>(false);
            bloom.intensity.Override(dusk ? 0.35f : 0.25f);
            bloom.threshold.Override(1.15f);
            bloom.scatter.Override(0.5f);
            bloom.tint.Override(new Color(1f, 0.8f, 0.6f));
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
