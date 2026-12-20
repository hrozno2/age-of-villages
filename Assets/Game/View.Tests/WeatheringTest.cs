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

        static bool Kept(Material m, Swatch s)
        {
            return (((int)m.GetVector("_Keep")[(int)s / 16] >> ((int)s % 16)) & 1) == 1;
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
            foreach (var s in new[] { Swatch.TeamRed, Swatch.TeamBlue, Swatch.TeamRedDark, Swatch.TeamBlueDark, Swatch.Electric, Swatch.GoldFleck, Swatch.Lapis })
                Assert.IsTrue(Kept(models, s), s + " stays clear");
            foreach (var s in new[] { Swatch.Timber, Swatch.Plank, Swatch.Brick, Swatch.Shingle, Swatch.Stone, Swatch.Cedar, Swatch.Dirt })
                Assert.IsFalse(Kept(models, s), s + " wears");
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
                        yield return Time(cam, rt, ms[worn ? 1 : 0]);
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
        static IEnumerator Time(Camera cam, RenderTexture rt, List<double> ms)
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
