using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // The shared model shader (Weathered.shader): it runs on this machine, buildings wear and people do not, the sides'
    // colours are on its list of clear swatches, and Low gets the cheap variant. With AOV_WEATHER_SHOTS=<folder> it also
    // saves a full town under plain URP Lit and under this shader, and times both at each graphics level in turn.
    public class WeatheringTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = UnityEngine.Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && UnityEngine.Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [TearDown]
        public void Unforce()
        {
            FactionLook.ClearForced();
            TownLife.Forced = null;
            GraphicsQuality.Apply(GraphicsQuality.Level.High);
        }

        // Round 5 once came out with every worn top black. A slab of the worn and of the clear material, bare and with a lamp
        // beside it, from the very first picture on: its top must be about as bright as stock URP Lit shows it.
        [UnityTest]
        public IEnumerator ASlabBesideALampIsNeverBlack()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            GraphicsQuality.Apply(GraphicsQuality.Level.High);
            var art = ViewArt.Require();
            var main = Camera.main;
            var eye = new GameObject("Slab camera").AddComponent<Camera>();
            eye.CopyFrom(main);
            eye.enabled = false;
            var kit = new MeshKit().Clear();
            kit.Block(Vector3.zero, new Vector3(3f, 0.2f, 3f), Swatch.Plank);
            var slab = new GameObject("Slab", typeof(MeshFilter), typeof(MeshRenderer));
            var mesh = kit.ToMesh("Slab");
            slab.GetComponent<MeshFilter>().sharedMesh = mesh;
            slab.transform.position = main.transform.position + Vector3.up * 30f;
            eye.transform.position = slab.transform.position + new Vector3(0f, 4f, -3f);
            eye.transform.LookAt(slab.transform.position);
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.type = LightType.Point; lamp.range = 6f; lamp.intensity = 8f;
            lamp.transform.position = slab.transform.position + new Vector3(1f, 0.8f, 0f);
            var rt = new RenderTexture(256, 256, 24);
            var plain = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            plain.SetTexture("_BaseMap", art.ModelMaterial.GetTexture("_BaseMap"));
            plain.SetFloat("_Smoothness", 0.12f);
            var report = new System.Text.StringBuilder();
            var dark = new List<string>();
            foreach (var level in new[] { GraphicsQuality.Level.High, GraphicsQuality.Level.Medium, GraphicsQuality.Level.Low })
            {
                GraphicsQuality.Apply(level);
                foreach (bool lit in new[] { false, true })
                {
                    lamp.enabled = lit;
                    var mats = new[] { art.ModelMaterial, art.FigureMaterial, plain };
                    var seen = new float[3, 4];
                    for (int look = 0; look < 4; look++)
                        for (int i = 0; i < 3; i++)
                        {
                            slab.GetComponent<MeshRenderer>().sharedMaterial = mats[i];
                            seen[i, look] = Brightness(eye, rt);
                            report.Append(level + (lit ? " lamp " : " bare ") + i + " look " + look + ": " + seen[i, look].ToString("F3") + (Compiling ? " (compiling)" : "") + "\n");
                            if (look > 0) yield return null;
                        }
                    for (int i = 0; i < 2; i++)
                        for (int look = 0; look < 4; look++)
                            if (!(seen[i, look] > 0.4f * seen[2, 3])) dark.Add(level + (lit ? " lamp" : " bare") + (i == 0 ? " worn" : " clear") + " look " + look);
                }
            }
            UnityEngine.Debug.Log("[slab]\n" + report);
            GraphicsQuality.Apply(GraphicsQuality.Level.High);
            Object.Destroy(slab); Object.Destroy(eye.gameObject); Object.Destroy(lamp.gameObject); Object.Destroy(plain); Object.Destroy(mesh);
            rt.Release(); Object.Destroy(rt);
            Assert.IsEmpty(string.Join(", ", dark), report.ToString());
        }

        static bool Compiling
        {
            get
            {
#if UNITY_EDITOR
                return UnityEditor.ShaderUtil.anythingCompiling;
#else
                return false;
#endif
            }
        }

        static float Brightness(Camera eye, RenderTexture rt)
        {
            TownLookViewTest.Render(eye, rt);
            var before = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(32, 32, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(112, 112, 32, 32), 0, 0);
            tex.Apply();
            RenderTexture.active = before;
            float sum = 0f;
            foreach (var p in tex.GetPixels()) sum += p.grayscale;
            Object.Destroy(tex);
            return sum / (32 * 32);
        }

        [UnityTest]
        public IEnumerator TownsWearPeopleStayClear()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var m = runner.Match;
            var art = ViewArt.Require();
            var models = art.ModelMaterial;
            Assert.AreEqual("AgeOfVillages/Weathered", models.shader.name);
            Assert.IsTrue(models.shader.isSupported, "the shader runs here");
            foreach (var pass in new[] { "ForwardLit", "ShadowCaster", "DepthOnly", "DepthNormals" })
                Assert.GreaterOrEqual(models.FindPass(pass), 0, pass);
            Assert.IsTrue(models.IsKeywordEnabled("_WEATHERED"));
            Assert.IsFalse(art.FigureMaterial.IsKeywordEnabled("_WEATHERED"));
            Assert.IsTrue(SkinAtlas.For(FactionLook.Saints).IsKeywordEnabled("_WEATHERED"), "skins wear too");
            Assert.IsNotNull(Shader.GetGlobalTexture("_LayerTone"), "the surface layers are there");
            Assert.AreEqual(SurfaceLayers.Count, ((Texture2DArray)Shader.GetGlobalTexture("_LayerBump")).depth);
            Assert.AreNotSame(models.GetTexture("_SwatchTable"), SkinAtlas.For(FactionLook.Saints).GetTexture("_SwatchTable"), "a skin is made of its own surfaces");
            GraphicsQuality.Apply(GraphicsQuality.Level.Low);
            Assert.IsTrue(Shader.IsKeywordEnabled("_WEATHER_CHEAP"), "Low takes the cheap variant");
            GraphicsQuality.Apply(GraphicsQuality.Level.Medium);
            Assert.IsFalse(Shader.IsKeywordEnabled("_WEATHER_CHEAP"));
            GraphicsQuality.Apply(GraphicsQuality.Level.High);

            var bviews = Object.FindAnyObjectByType<BuildingViews>();
            FactionLook.Force(0, FactionLook.Compact);
            FactionLook.Force(1, FactionLook.Saints);
            bviews.Redraw();
            for (int p = 0; p < 2; p++) TownLookViewTest.FillTown(m, p);
            yield return SimWait.Ticks(runner, 4);
            var cam = Camera.main;
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            var rt = new RenderTexture(1920, 1080, 24);
            var hall = TownLookViewTest.HallCentre(m, 0);
            rts.LookAt(hall, 26f);
            for (int i = 0; i < 20; i++) { TownLookViewTest.Render(cam, rt); yield return null; }

            string folder = System.Environment.GetEnvironmentVariable("AOV_WEATHER_SHOTS");
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
                var report = new System.Text.StringBuilder();
                // Plain and worn in turn, twice over, so a slow minute on the Mac does not land on one of them.
                foreach (var level in new[] { GraphicsQuality.Level.High, GraphicsQuality.Level.Medium, GraphicsQuality.Level.Low })
                {
                    TownLife.Forced = level;
                    GraphicsQuality.Apply(level);
                    var ms = new[] { new List<double>(), new List<double>() };
                    for (int turn = 0; turn < 4; turn++)
                    {
                        bool worn = turn % 2 == 1;
                        Use(worn);
                        yield return Measure(cam, rt, ms[worn ? 1 : 0]);
                    }
                    report.AppendLine(level + ": URP Lit " + Middle(ms[0]) + ", Weathered " + Middle(ms[1]));
                }
                File.WriteAllText(Path.Combine(folder, "frametime.txt"), report.ToString());
                UnityEngine.Debug.Log(report.ToString());
                GraphicsQuality.Apply(GraphicsQuality.Level.High);
                TownLife.Forced = GraphicsQuality.Level.High;
                Use(false);
                yield return Pictures(cam, rts, rt, m, folder, "plain");
                Use(true);
                yield return Pictures(cam, rts, rt, m, folder, "worn");
                GraphicsQuality.Apply(GraphicsQuality.Level.Low);
                yield return Pictures(cam, rts, rt, m, folder, "low");
                GraphicsQuality.Apply(GraphicsQuality.Level.High);
            }
            rt.Release();
            Object.Destroy(rt);
        }

        // Every model material on our shader, or on stock URP Lit with the same atlas.
        static List<Material> all;
        static void Use(bool worn)
        {
            if (all == null || all.Count == 0 || all[0] == null)
            {
                all = new List<Material>();
                foreach (var mat in Resources.FindObjectsOfTypeAll<Material>())
                    if (mat.shader.name == "AgeOfVillages/Weathered" && mat.name.Contains("(runtime)")) all.Add(mat);
            }
            var shader = Shader.Find(worn ? "AgeOfVillages/Weathered" : "Universal Render Pipeline/Lit");
            foreach (var mat in all)
            {
                mat.shader = shader;
                if (worn && !mat.name.StartsWith("Figures")) mat.EnableKeyword("_WEATHERED"); else mat.DisableKeyword("_WEATHERED");
                if (!worn) mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            }
        }

        // Drawn to the end: one pixel is read back, so the time holds the graphics processor's work too.
        static IEnumerator Measure(Camera cam, RenderTexture rt, List<double> ms)
        {
            var watch = new Stopwatch();
            var one = new Texture2D(1, 1, TextureFormat.RGB24, false);
            for (int i = 0; i < 70; i++)
            {
                watch.Restart();
                TownLookViewTest.Render(cam, rt);
                RenderTexture.active = rt;
                one.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                RenderTexture.active = null;
                if (i >= 20) ms.Add(watch.Elapsed.TotalMilliseconds);
                yield return null;
            }
            Object.Destroy(one);
        }

        static string Middle(List<double> ms)
        {
            ms.Sort();
            return string.Format(CultureInfo.InvariantCulture, "median {0:0.00} ms, p95 {1:0.00}", ms[ms.Count / 2], ms[(int)(ms.Count * 0.95f)]);
        }

        static IEnumerator Pictures(Camera cam, RtsCamera rts, RenderTexture rt, Match m, string folder, string name)
        {
            for (int p = 0; p < 2; p++)
                foreach (var far in new[] { 24f, 11f })
                {
                    rts.LookAt(TownLookViewTest.HallCentre(m, p) + new Vector3(far < 20f ? 3f : 0f, 0f, 1f), far);
                    for (int i = 0; i < 6; i++) { TownLookViewTest.Render(cam, rt); yield return null; }
                    RenderTexture.active = rt;
                    var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(folder, "town" + p + (far < 20f ? "-close-" : "-") + name + ".png"), tex.EncodeToPNG());
                    Object.Destroy(tex);
                }
        }
    }
}
