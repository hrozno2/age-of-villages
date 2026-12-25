using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // Maps round: each Badlands-family map starts in the match scene and draws its terrain (water, mesas, tints).
    // With AOV_TEXT_SHOTS=<folder> a top-down picture of the whole map is saved per layout.
    public class MapTerrainViewTest
    {
        // Every family layout, the four weather maps included.
        static readonly MapLayout[] Layouts = BadlandsFamily.Layouts;

        [UnityTest]
        public IEnumerator EachFamilyMapStartsAndDrawsItsTerrain()
        {
            foreach (var layout in Layouts)
            {
                yield return MatchScene.Load(layout);
                yield return SimWait.SceneStarted();
                for (int f = 0; f < 3; f++) yield return null;
                var runner = Object.FindAnyObjectByType<MatchRunner>();
                Assert.IsNotNull(runner.Match, layout + " started");
                Assert.AreEqual(layout, runner.Match.State.Map.Features.Shape, "the scene plays " + layout);
                bool water = GameObject.Find("River") != null, solids = GameObject.Find("Mesas and ruins") != null;
                // Bitter Flats has no water and on many seeds no mesas: its terrain is the ghost town (the salt itself is
                // painted into the ground).
                bool tints = GameObject.Find("Terrain tints") != null, town = GameObject.Find("Ghost town") != null;
                Assert.IsTrue(water || solids || tints || town, layout + " draws its terrain");
                Shot(layout.ToString());
            }
        }

        static void Shot(string name)
        {
            var folder = System.Environment.GetEnvironmentVariable("AOV_TEXT_SHOTS");
            if (string.IsNullOrEmpty(folder)) return;
            var go = new GameObject("Map shot camera");
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 66f;
            cam.transform.position = new Vector3(64f, 120f, 64f);
            cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            cam.farClipPlane = 400f;
            var rt = new RenderTexture(1024, 1024, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            System.IO.Directory.CreateDirectory(folder);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, "map-" + name + ".png"), t.EncodeToPNG());
            cam.targetTexture = null;
            Object.Destroy(t); rt.Release(); Object.Destroy(rt); Object.Destroy(go);
        }
    }
}
