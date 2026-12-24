using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // Every soldier kind of the core game in every race: each its own shape,
    // each inside its triangle limit. With AOV_RACE_SHEETS=<folder> it saves what a reviewer looks at (AOV_SHOT_TAG
    // prefixes the names):
    //   race-<race>.png   the 15 soldier kinds from the front in red, then from behind in blue
    //   play-0/1.png      all races (a row each) and all kinds (a column each) from the play camera, red and blue
    //   grove.png         the Elves' Grove, red and blue, beside the map's own forest
    //   race-triangles.txt
    public class RaceSheetTest
    {
        static readonly string[] Kinds =
        {
            "deputy", "gunslinger", "rider", "sparker", "medic", "hawker", "ironwagon", "airship", "ammomule", "tonicseller", "gatlingwagon", "fieldcannon", "preacher", "brawler", "longrifle",
        };
        static readonly string[] Races = { "human", "orc", "elf", "glacian", "ancient_elf", "hag" };
        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_RACE_SHEETS"); } }
        static string Tag { get { return System.Environment.GetEnvironmentVariable("AOV_SHOT_TAG") ?? ""; } }

        [UnitySetUp]
        public IEnumerator WaitForStartup()
        {
            yield return null;
        }

        [TearDown]
        public void Reset()
        {
            PlaceholderModels.SetRaces(null);
            FigureStyle.LevelOverride = null;
        }

        static Mesh Body(GameObject go) { return go.GetComponent<ModelParts>().Body.GetComponent<MeshFilter>().sharedMesh; }

        static string Shape(Mesh m) { return m.GetIndexCount(0) + " " + m.bounds.size.ToString("0.000") + m.bounds.center.ToString("0.000"); }

        static long Triangles(GameObject go)
        {
            long n = 0;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(false))
                if (mf.name != "Marker" && mf.name != "Contact" && mf.sharedMesh != null) n += mf.sharedMesh.GetIndexCount(0) / 3;
            return n;
        }

        static UnitView Spawn(string id, int owner, Vector3 at, int entity)
        {
            id = PlaceholderModels.SoldierFigure(id);
            var go = PlaceholderModels.Unit(id, owner);
            var view = go.AddComponent<UnitView>();
            view.Init(entity, owner, -1, go.GetComponent<ModelParts>(), at, 0);
            view.Setup(id, true);
            return view;
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator EverySoldierIsItsRacesOwn()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Paused = true;
            yield return null;
            var text = new StringBuilder();
            var faults = new List<string>();
            foreach (var level in new[] { GraphicsQuality.Level.Low, GraphicsQuality.Level.Medium, GraphicsQuality.Level.High })
            {
                FigureStyle.LevelOverride = level;
                bool low = level == GraphicsQuality.Level.Low;
                var seen = new Dictionary<string, string>();
                text.Append("--- soldiers ").Append(level).Append('\n');
                foreach (var race in Races)
                {
                    PlaceholderModels.SetRaces(new[] { race, race });
                    text.Append(race);
                    foreach (var id in Kinds)
                    {
                        var go = PlaceholderModels.Unit(PlaceholderModels.SoldierFigure(id), 0);
                        long n = Triangles(go);
                        text.Append(' ').Append(id).Append(' ').Append(n);
                        bool horse = id == "rider", wagon = id == "ironwagon" || id == "gatlingwagon";
                        int limit = low ? (horse || wagon ? 900 : 620) : horse ? 5400 : 3600;
                        if (n > limit) faults.Add(level + " " + race + " " + id + " has " + n + " triangles, over " + limit);
                        string shape = Shape(Body(go));
                        if (seen.TryGetValue(shape, out var twin)) faults.Add(level + ": " + race + " " + id + " is drawn like " + twin);
                        else seen[shape] = race + " " + id;
                        Object.DestroyImmediate(go);
                    }
                    text.Append('\n');
                }
            }
            Debug.Log(text.ToString());
            if (!string.IsNullOrEmpty(Folder))
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(Path.Combine(Folder, Tag + "race-triangles.txt"), text + "\n" + string.Join("\n", faults));
                yield return Pictures(runner);
            }
            Assert.IsEmpty(faults, string.Join("\n", faults));
        }

        static IEnumerator Pictures(MatchRunner runner)
        {
            var spot = Open(runner.Match.State);
            foreach (var v in Object.FindObjectsByType<UnitView>(FindObjectsInactive.Exclude)) v.gameObject.SetActive(false);
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            var main = Camera.main;
            var camGo = new GameObject("Sheet camera");
            var cam = camGo.AddComponent<Camera>();
            cam.CopyFrom(main);
            cam.enabled = false;
            cam.fieldOfView = 26f;
            cam.nearClipPlane = 0.1f;
            const int cw = 190, ch = 200, cols = 8;
            var small = new RenderTexture(cw, ch, 24) { antiAliasing = 4 };
            var wide = new RenderTexture(1366, 768, 24) { antiAliasing = 4 };
            foreach (var race in Races)
            {
                PlaceholderModels.SetRaces(new[] { race, race });
                var sheet = new Texture2D(cw * cols, ch * 4, TextureFormat.RGB24, false);
                for (int i = 0; i < Kinds.Length * 2; i++)
                {
                    bool back = i >= Kinds.Length;
                    int k = i % Kinds.Length, cell = back ? k + 16 : k;
                    var v = Spawn(Kinds[k], back ? 1 : 0, spot, 97000 + i);
                    for (int f = 0; f < 2; f++) { v.Render(1f, 0.02f); yield return null; }
                    v.Render(1f, 0.02f);
                    float h = v.Parts.Height, size = Mathf.Max(h, 1.15f);
                    var look = v.transform.position + Vector3.up * (Kinds[k] == "airship" ? h * 0.8f : h * 0.48f);
                    float dist = Kinds[k] == "airship" ? 4.6f : size * 2.5f + 0.6f;
                    var dir = Quaternion.Euler(0f, back ? 205f : 32f, 0f) * v.transform.forward;
                    cam.transform.position = look + dir * dist + Vector3.up * (dist * 0.55f);
                    cam.transform.LookAt(look);
                    Grab(cam, small, sheet, cell % cols * cw, (3 - cell / cols) * ch);
                    Object.Destroy(v.gameObject);
                    yield return null;
                }
                Save(sheet, "race-" + race);
            }
            // All of them at once from the play camera.
            for (int side = 0; side < 2; side++)
            {
                var all = new List<UnitView>();
                for (int r = 0; r < Races.Length; r++)
                {
                    PlaceholderModels.SetRaces(new[] { Races[r], Races[r] });
                    for (int k = 0; k < Kinds.Length; k++)
                        all.Add(Spawn(Kinds[k], side, spot + new Vector3((k - 7) * 1.55f, 0f, 5.6f - r * 2.1f), 98000 + r * 20 + k));
                }
                for (int f = 0; f < 4; f++) { foreach (var v in all) v.Render(1f, 0.02f); yield return null; }
                rts.LookAt(spot, RtsCamera.HomeHeight);
                for (int f = 0; f < 4; f++) { foreach (var v in all) v.Render(1f, 0.02f); yield return null; }
                var tex = new Texture2D(1366, 768, TextureFormat.RGB24, false);
                Grab(main, wide, tex, 0, 0);
                Save(tex, "play-" + side);
                foreach (var v in all) Object.Destroy(v.gameObject);
                yield return null;
            }
            // The Elves' Grove among the forest's trees.
            PlaceholderModels.SetRaces(new[] { "elf", "elf" });
            var groves = new List<GameObject>();
            for (int side = 0; side < 2; side++)
            {
                groves.Add(PlaceholderModels.Building("grove", side, FactionLook.Compact));
                groves[side].transform.position = spot + new Vector3(side * 4f - 2f, 0f, 6f);
            }
            rts.LookAt(spot + Vector3.forward * 5f, 16f);
            for (int f = 0; f < 6; f++) yield return null;
            var shot = new Texture2D(1366, 768, TextureFormat.RGB24, false);
            Grab(main, wide, shot, 0, 0);
            Save(shot, "grove");
            Debug.Log("grove: " + Triangles(groves[0]) + " triangles");
            foreach (var g in groves) Object.Destroy(g);
            Object.Destroy(camGo);
            small.Release(); wide.Release();
        }

        static void Grab(Camera cam, RenderTexture rt, Texture2D into, int x, int y)
        {
            var old = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = old;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            into.ReadPixels(new Rect(0, 0, rt.width, rt.height), x, y);
            RenderTexture.active = prev;
        }

        static void Save(Texture2D tex, string name)
        {
            tex.Apply();
            File.WriteAllBytes(Path.Combine(Folder, Tag + name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
        }

        // The middle of the emptiest 19 by 13 tiles.
        static Vector3 Open(MatchState s)
        {
            var best = new TilePos(s.Map.Width / 2, s.Map.Height / 2);
            int clear = -1;
            for (int y = 12; y < s.Map.Height - 12; y++)
                for (int x = 14; x < s.Map.Width - 14; x++)
                {
                    int open = 0;
                    for (int dy = -6; dy <= 6; dy++)
                        for (int dx = -9; dx <= 9; dx++)
                            if (s.Map.At(x + dx, y + dy) != AgeOfVillages.Sim.Terrain.Forest && s.Occupancy.BuildingAt(new TilePos(x + dx, y + dy)) == 0) open++;
                    if (open > clear) { clear = open; best = new TilePos(x, y); }
                }
            return WorldGround.On(WorldSpace.FromMilli(Geo.TileCenter(best)));
        }
    }
}
