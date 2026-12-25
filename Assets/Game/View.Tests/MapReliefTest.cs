using System.Collections;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // Landscape round: every family map's solid terrain is one merged mesh of a bounded size (no tile boxes), and its
    // rock stands where the mesa tiles are. With AOV_MAP_GALLERY=<folder> a close picture is saved per layout of the
    // rock rim, the water's bank and the ruins nearest the middle of the map (<Layout>-r-rock, -r-water, -r-ruins).
    public class MapReliefTest
    {
        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_MAP_GALLERY"); } }

        [UnityTest, Timeout(900000)]
        public IEnumerator TheSolidTerrainIsOneBoundedMeshOverTheBlockedTiles()
        {
            foreach (var layout in BadlandsFamily.Layouts)
            {
                yield return MatchScene.Load(layout);
                yield return SimWait.SceneStarted();
                for (int f = 0; f < 3; f++) yield return null;
                var runner = Object.FindAnyObjectByType<MatchRunner>();
                var map = runner.Match.State.Map;
                var solid = GameObject.Find("Mesas and ruins");
                if (solid == null && layout == MapLayout.BitterFlats) continue; // no rock on this seed; the ghost town is a mesh of its own
                Assert.IsNotNull(solid, layout + " draws its solid terrain");
                var mesh = solid.GetComponent<MeshFilter>().sharedMesh;
                // The tops may be a mesh of their own, drawn as open country; the budget covers both. Iron Horse Cut, the largest: 61,000.
                var tops = GameObject.Find("Mesa tops");
                int verts = mesh.vertexCount + (tops != null ? tops.GetComponent<MeshFilter>().sharedMesh.vertexCount : 0);
                Assert.Less(verts, 80000, layout + ": the solid terrain stays a modest mesh");
                int mesas = 0;
                for (int i = 0; i < map.Tiles.Length; i++) if (map.Tiles[i] == Sim.Terrain.Mesa) mesas++;
                if (mesas > 0)
                    Assert.Greater(mesh.bounds.max.y, 0.6f, layout + ": the rock stands up from the ground");
                // Far fewer vertices than a box a tile would need on the big masses (24 a box).
                if (mesas > 2000) Assert.Less(verts, mesas * 24, layout + ": big masses are drawn coarse inside");

                if (string.IsNullOrEmpty(Folder)) continue;
                var rts = Object.FindAnyObjectByType<RtsCamera>();
                var cam = Camera.main;
                var rt = new RenderTexture(1600, 900, 24);
                Vector3 at;
                if (Nearest(map, Sim.Terrain.Mesa, true, out at)) yield return Spot(rts, cam, rt, at + new Vector3(0f, 0f, 4f), 22f, layout + "-r-rock");
                if (Nearest(map, Sim.Terrain.Water, true, out at)) yield return Spot(rts, cam, rt, at, 16f, layout + "-r-water");
                if (Nearest(map, Sim.Terrain.Ruins, false, out at)) yield return Spot(rts, cam, rt, at, 13f, layout + "-r-ruins");
                rt.Release(); Object.Destroy(rt);
            }
        }

        // The tile of a kind nearest the middle of the map (with open ground to its south, when asked).
        static bool Nearest(MapDef map, Sim.Terrain kind, bool rim, out Vector3 at)
        {
            at = Vector3.zero;
            float best = float.MaxValue;
            for (int y = 1; y < map.Height - 1; y++)
                for (int x = 1; x < map.Width - 1; x++)
                {
                    if (map.At(x, y) != kind) continue;
                    if (rim && TerrainRules.IsBlocking(map.At(x, y - 1))) continue; // seen from the south, as the camera looks
                    float dx = x - map.Width * 0.5f, dy = y - map.Height * 0.5f, d = dx * dx + dy * dy;
                    if (d < best) { best = d; at = new Vector3(x + 0.5f, 0f, y + 0.5f); }
                }
            return best < float.MaxValue;
        }

        static IEnumerator Spot(RtsCamera rts, Camera cam, RenderTexture rt, Vector3 at, float h, string name)
        {
            rts.LookAt(at, h);
            for (int i = 0; i < 12; i++) yield return null;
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
