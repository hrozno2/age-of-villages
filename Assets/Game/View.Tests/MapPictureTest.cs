using System;
using System.Collections;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The saved pictures of the maps for the set-up page and the loading screen (MapPicture). When a map changes, or a new
    /// one is offered, make them again and commit them:
    /// AOV_MAP_PICTURES=1 bash Tools/unity-test.sh map-pictures MapPictureTest 600
    /// </summary>
    public class MapPictureTest
    {
        const string Folder = "Assets/Game/View/Menu/Resources/Maps";
        const int Size = 1024;

        [Test]
        public void EveryOfferedMapHasItsPicture()
        {
            foreach (var l in MainMenu.Layouts()) Assert.IsNotNull(MapPicture.Saved(l), l + " has no picture yet: how to make it stands at the top of this file");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator MakeThePictures()
        {
            if (Environment.GetEnvironmentVariable("AOV_MAP_PICTURES") == null) Assert.Ignore("set AOV_MAP_PICTURES=1 to make them again");
            GraphicsQuality.Apply(GraphicsQuality.Level.High);
            foreach (var layout in MainMenu.Layouts())
            {
                MatchWiring.OldGame = false;
                yield return MatchScene.Load(layout);
                yield return SimWait.SceneStarted();
                MatchWiring.OldGame = true;
                var runner = Object.FindAnyObjectByType<MatchRunner>();
                runner.Paused = true;
                for (int f = 0; f < 90; f++) yield return null; // the ground is built over some frames
                // Only what every match on this map has: towers move with the seed, so the page puts them on itself.
                foreach (var v in Object.FindObjectsByType<UnitView>()) v.gameObject.SetActive(false);
                foreach (var v in Object.FindObjectsByType<BuildingView>()) v.gameObject.SetActive(false);
                RenderSettings.fog = false;
                var map = runner.Match.State.Map;
                var t = FromAbove(map);
                var px = t.GetPixels();
                Trails(px, map);
                t.SetPixels(px);
                File.WriteAllBytes(Folder + "/" + layout + ".jpg", t.EncodeToJPG(85));
                Object.Destroy(t);
            }
            GraphicsQuality.EndPlay();
            GraphicsQuality.Apply(GraphicsQuality.Current);
        }

        // The whole map from straight above, drawn at twice the size and halved, so that small things do not flicker.
        static Texture2D FromAbove(MapDef map)
        {
            var go = new GameObject("Map picture camera");
            var cam = go.AddComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.orthographicSize = map.Height * 0.5f;
            cam.transform.SetPositionAndRotation(new Vector3(map.Width * 0.5f, 120f, map.Height * 0.5f), Quaternion.Euler(90f, 0f, 0f));
            cam.farClipPlane = 400f;
            cam.cullingMask = ~(1 << MarkNeeds.Layer);
            var big = new RenderTexture(Size * 2, Size * 2, 24, RenderTextureFormat.ARGB32);
            var half = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGB32);
            cam.targetTexture = big;
            cam.Render();
            Graphics.Blit(big, half);
            var prev = RenderTexture.active;
            RenderTexture.active = half;
            var t = new Texture2D(Size, Size, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            RenderTexture.active = prev;
            cam.targetTexture = null;
            Object.Destroy(go); big.Release(); half.Release(); Object.Destroy(big); Object.Destroy(half);
            return t;
        }

        // The trails, broad and light with a dark edge, so that they can be counted on the small ticket too.
        static void Trails(Color[] px, MapDef map)
        {
            Color light = new Color32(236, 205, 150, 255), dark = new Color32(48, 28, 14, 255);
            var roads = MapView.RoadLines(map);
            float tile = map.Width / (float)Size; // tiles a pixel
            for (int i = 0; i < px.Length; i++)
            {
                var p = new Vector2(i % Size + 0.5f, i / Size + 0.5f) * tile;
                float off = float.MaxValue; // tiles to the middle of the nearest trail
                for (int r = 0; r < roads.Length; r += 2)
                {
                    var way = roads[r + 1] - roads[r];
                    off = Mathf.Min(off, (roads[r] + way * Mathf.Clamp01(Vector2.Dot(p - roads[r], way) / way.sqrMagnitude) - p).magnitude);
                }
                px[i] = Color.Lerp(px[i], dark, 0.62f * Mathf.Clamp01((2f - off) / tile));
                px[i] = Color.Lerp(px[i], light, 0.82f * Mathf.Clamp01((1.3f - off) / tile));
            }
        }
    }
}
