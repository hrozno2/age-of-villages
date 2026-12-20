using System.Collections;
using System.Collections.Generic;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // The woods of a map at the play camera's height: the town's own wood, the biggest wood and a close look at it, with
    // the triangles its trees cost and the frame time there. With AOV_FLORA_SHOTS=<folder> the pictures are saved, always
    // from the same cameras. AOV_FLORA_MAPS names the layouts (comma separated); without it Badlands, snow and swamp.
    public class FloraShotsTest
    {
        // AOV_FLORA_DETAIL pins the trees' detail (0 low, 1 medium, 2 high); the rest of the picture stays High.
        [SetUp] public void Pin() { if (int.TryParse(System.Environment.GetEnvironmentVariable("AOV_FLORA_DETAIL"), out int d)) Flora.ForceDetail(d); }
        [TearDown] public void Unpin() { Flora.ForceDetail(-1); }

        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_FLORA_SHOTS"); } }

        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [UnityTest, Timeout(1500000)]
        public IEnumerator TheWoodsOfEachMap()
        {
            string only = System.Environment.GetEnvironmentVariable("AOV_FLORA_MAPS");
            if (string.IsNullOrEmpty(only)) only = "Badlands,LongwinterHollow,HangmossBayou";
            var report = new System.Text.StringBuilder();
            foreach (var name in only.Split(','))
            {
                var layout = (MapLayout)System.Enum.Parse(typeof(MapLayout), name);
                yield return MatchScene.Load(layout);
                yield return SimWait.SceneStarted();
                var runner = Object.FindAnyObjectByType<MatchRunner>();
                runner.Paused = true;
                var map = runner.Match.State.Map;
                var rts = Object.FindAnyObjectByType<RtsCamera>();
                var cam = Camera.main;
                var view = Object.FindAnyObjectByType<MapView>();
                Assert.Greater(view.TreeCount, 0, name + " has trees");

                long trees = 0, all = 0;
                foreach (var f in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude))
                {
                    var r = f.GetComponent<MeshRenderer>();
                    if (f.sharedMesh == null || r == null) continue;
                    long n = 0;
                    for (int i = 0; i < f.sharedMesh.subMeshCount; i++) n += f.sharedMesh.GetIndexCount(i) / 3;
                    all += n;
                    if (f.name.StartsWith("Trees ")) trees += n;
                }
                report.AppendLine(name + ": trees " + view.TreeCount + ", triangles in tree chunks " + trees + " (" + trees / view.TreeCount + " a tree), in the scene " + all);

                var hall = new Vector2(map.TownHalls[0].X + 1.5f, map.TownHalls[0].Y + 1.5f);
                var spots = new[] { Edge(map, hall, 20f), Edge(map, new Vector2(map.Width * 0.5f, map.Height * 0.5f), 400f) };
                var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 };
                for (int s = 0; s < spots.Length; s++)
                {
                    var at = new Vector3(spots[s].x, 0f, spots[s].y);
                    yield return Spot(rts, cam, rt, at, 24f, name + "-wood" + s);
                    yield return Spot(rts, cam, rt, at, 12f, name + "-wood" + s + "-close");
                }
                var watch = new System.Diagnostics.Stopwatch();
                var times = new List<double>();
                rts.LookAt(new Vector3(spots[1].x, 0f, spots[1].y), 45f);
                for (int i = 0; i < 150; i++)
                {
                    watch.Restart();
                    var old = cam.targetTexture;
                    cam.targetTexture = rt; cam.Render(); cam.targetTexture = old;
                    yield return null;
                    if (i >= 30) times.Add(watch.Elapsed.TotalMilliseconds);
                }
                times.Sort();
                report.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}: frame ms over the biggest wood, widest view: median {1:0.00}, p95 {2:0.00}",
                    name, times[times.Count / 2], times[(int)(times.Count * 0.95f)]));
                var forest = view.GetComponentInChildren<Forest>();
                report.AppendLine(name + ": graphics " + GraphicsQuality.Applied + ", detail " + Flora.Detail + (forest == null ? ", no detailed trees" : ", detailed trees " + forest.Count + ", in that view " + forest.DrawnNear + " full and " + forest.DrawnFar + " light"));
                rt.Release(); Object.Destroy(rt);
            }
            Debug.Log(report.ToString());
            if (!string.IsNullOrEmpty(Folder)) { Directory.CreateDirectory(Folder); File.WriteAllText(Path.Combine(Folder, "cost.txt"), report.ToString()); }
        }

        // The tile within reach of a point round which trees and open ground are most evenly mixed: a wood's edge.
        static Vector2 Edge(MapDef map, Vector2 from, float reach)
        {
            float best = -1f; var at = from;
            for (int y = 6; y < map.Height - 6; y++)
                for (int x = 6; x < map.Width - 6; x++)
                {
                    if ((new Vector2(x, y) - from).magnitude > reach) continue;
                    int trees = 0;
                    for (int j = -6; j <= 6; j++) for (int i = -6; i <= 6; i++) if (map.At(x + i, y + j) == Sim.Terrain.Forest) trees++;
                    float score = Mathf.Min(trees, 169 - trees);
                    if (score > best) { best = score; at = new Vector2(x + 0.5f, y + 0.5f); }
                }
            return at;
        }

        static IEnumerator Spot(RtsCamera rts, Camera cam, RenderTexture rt, Vector3 at, float h, string name)
        {
            rts.LookAt(at, h);
            for (int i = 0; i < 6; i++) yield return null;
            if (string.IsNullOrEmpty(Folder)) yield break;
            var old = cam.targetTexture;
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = old;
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
