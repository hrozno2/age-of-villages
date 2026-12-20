using System.Collections;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // Every skirmish layout starts and draws. With AOV_MAP_GALLERY=<folder> four pictures are saved per layout (the
    // whole map from above, the town, the middle, a lane) so the maps can be judged side by side. AOV_MAP_ONLY names the
    // layouts to run (comma separated); without it every one is.
    public class MapGalleryTest
    {
        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_MAP_GALLERY"); } }

        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator EveryLayoutStartsAndIsPictured()
        {
            string only = System.Environment.GetEnvironmentVariable("AOV_MAP_ONLY");
            foreach (MapLayout layout in System.Enum.GetValues(typeof(MapLayout)))
            {
                if (!string.IsNullOrEmpty(only) && System.Array.IndexOf(only.Split(','), layout.ToString()) < 0) continue;
                yield return MatchScene.Load(layout);
                yield return SimWait.SceneStarted();
                var runner = Object.FindAnyObjectByType<MatchRunner>();
                Assert.IsNotNull(runner.Match, layout + " started");
                var rts = Object.FindAnyObjectByType<RtsCamera>();
                var cam = Camera.main;
                var map = runner.Match.State.Map;
                var rt = new RenderTexture(1600, 900, 24);
                var hall = new Vector3(map.TownHalls[0].X + 1.5f, 0, map.TownHalls[0].Y + 1.5f);
                var middle = new Vector3(map.Width * 0.5f, 0, map.Height * 0.5f);
                var lane = middle;
                if (map.Lanes != null && map.Lanes.Length > 0)
                {
                    var w = map.Lanes[map.Lanes.Length - 1].Waypoints;
                    var p = w[w.Length / 3];
                    lane = new Vector3(p.X + 0.5f, 0, p.Y + 0.5f);
                }
                yield return Spot(rts, cam, rt, hall + new Vector3(4, 0, 4), 24f, layout + "-b-town");
                yield return Spot(rts, cam, rt, middle, 30f, layout + "-c-middle");
                yield return Spot(rts, cam, rt, lane, 22f, layout + "-d-lane");
                // Map looks round: the north edge and the country beyond it, then the layout's landmark set pieces.
                yield return Spot(rts, cam, rt, new Vector3(map.Width * 0.5f, 0, map.Height - 2f), 34f, layout + "-f-north");
                var marks = MapLandmarks.Plan(map);
                var listed = new System.Text.StringBuilder(layout + " landmarks:");
                int shown = 0;
                for (int i = 0; i < marks.Count; i++)
                {
                    listed.Append(' ').Append(marks[i].Kind).Append('@').Append(marks[i].At);
                    if (marks[i].Kind == LandmarkKind.TelegraphPole || marks[i].Kind == LandmarkKind.SeaRock || shown >= 3) continue;
                    yield return Spot(rts, cam, rt, new Vector3(marks[i].At.x, 0, marks[i].At.y), 17f, layout + "-e-landmark" + (++shown));
                }
                // What the scenery costs: every static mesh in the scene, counted.
                long verts = 0; int meshes = 0;
                foreach (var f in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
                    if (f.sharedMesh != null && f.GetComponent<MeshRenderer>() != null) { verts += f.sharedMesh.vertexCount; meshes++; }
                listed.Append(" | meshes ").Append(meshes).Append(" verts ").Append(verts);
                Debug.Log(listed.ToString());
                Above(map, layout + "-a-above");
                rt.Release(); Object.Destroy(rt);
            }
        }

        static IEnumerator Spot(RtsCamera rts, Camera cam, RenderTexture rt, Vector3 at, float h, string name)
        {
            rts.LookAt(at, h);
            for (int i = 0; i < 12; i++) yield return null;
            if (string.IsNullOrEmpty(Folder)) yield break;
            var old = cam.targetTexture;
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = old;
            Save(rt, name);
        }

        static void Above(MapDef map, string name)
        {
            if (string.IsNullOrEmpty(Folder)) return;
            var go = new GameObject("Map gallery camera");
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(map.Width, map.Height) * 0.52f;
            cam.transform.position = new Vector3(map.Width * 0.5f, 120f, map.Height * 0.5f);
            cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            cam.farClipPlane = 400f;
            var rt = new RenderTexture(1024, 1024, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            Save(rt, name);
            cam.targetTexture = null;
            rt.Release(); Object.Destroy(rt); Object.Destroy(go);
        }

        static void Save(RenderTexture rt, string name)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), t.EncodeToPNG());
            Object.Destroy(t);
        }
    }
}
