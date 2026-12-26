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
    // Hero designs: every hero builds for every people, both sides and both levels of detail. With
    // AOV_HERO_SHOTS=<folder> it also saves what a reviewer looks at (AOV_SHOT_TAG prefixes the names):
    //   <tag>close.png   the eight at close range: red three-quarter, blue three-quarter, red from behind, low detail
    //   <tag>game.png    the eight from the match camera's home view, both sides, soldiers in front; under it the same
    //                    figures in plain black; under that the closest and the furthest zoom in black. Enlarged twice.
    //   <tag>poses.png   a stride, taking aim, mid-blow, from the side
    //   <tag>races.png   the eight as each people
    //   <tag>verts.txt   vertex counts
    public class HeroSheetTest
    {
        static readonly string[] Heroes = { "marshal", "preacher", "tinkerer", "prospector", "outlaw", "wrangler", "sapper", "sawbones", "drifter", "singer", "riverpirate", "peacekeeper", "wantedman", "smith", "oathkeeper" };
        static readonly string[] Races = { "", "elf", "orc", "glacian" };
        const int ShotLayer = 30;

        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_HERO_SHOTS"); } }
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

        static int Verts(GameObject go)
        {
            var parts = go.GetComponent<ModelParts>();
            int n = parts.Body.GetComponent<MeshFilter>().sharedMesh.vertexCount;
            if (parts.Glow != null) n += parts.Glow.GetComponent<MeshFilter>().sharedMesh.vertexCount;
            return n;
        }

        [UnityTest]
        public IEnumerator EveryHeroBuildsForEveryPeopleAndTheSheetsAreDrawn()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Paused = true;
            yield return null;
            var counts = new StringBuilder();
            foreach (var race in Races)
            {
                PlaceholderModels.SetRaces(race == "" ? null : new[] { race, race });
                foreach (var id in Heroes)
                {
                    int full = 0;
                    foreach (var level in new[] { GraphicsQuality.Level.High, GraphicsQuality.Level.Low })
                        for (int owner = 0; owner < 2; owner++)
                        {
                            FigureStyle.LevelOverride = level;
                            string what = (race == "" ? "human" : race) + " " + id + " " + level;
                            var go = PlaceholderModels.Unit(id, owner);
                            int n = Verts(go);
                            Assert.Greater(n, 600, what + ": a detailed figure");
                            if (level == GraphicsQuality.Level.High) full = n;
                            else Assert.LessOrEqual(n, full, what + ": no heavier than the full figure");
                            var limbs = PlaceholderModels.RigUnit(go, id, owner);
                            Assert.IsNotNull(limbs, what + ": jointed");
                            foreach (var l in new[] { PlaceholderModels.Limb.Upper, PlaceholderModels.Limb.Head, PlaceholderModels.Limb.ArmL, PlaceholderModels.Limb.ArmR, PlaceholderModels.Limb.LegL, PlaceholderModels.Limb.LegR })
                                Assert.IsNotNull(limbs[(int)l], what + ": has its " + l);
                            if (owner == 0) counts.Append(what).Append(' ').Append(n).Append('\n');
                            Object.Destroy(go);
                        }
                }
                yield return null;
            }
            PlaceholderModels.SetRaces(null);
            FigureStyle.LevelOverride = GraphicsQuality.Level.High;
            if (!string.IsNullOrEmpty(Folder))
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(Path.Combine(Folder, Tag + "verts.txt"), counts.ToString());
                yield return Sheets(runner);
            }
            runner.Paused = false;
            LogAssert.NoUnexpectedReceived();
        }

        // The whole company in evening light: <tag>group1.png from the front, group2.png lower and from the side.
        [UnityTest]
        public IEnumerator TheWholeCompanyStandsForAPicture()
        {
            if (string.IsNullOrEmpty(Folder)) Assert.Ignore("pictures only");
            Directory.CreateDirectory(Folder);
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Paused = true;
            FigureStyle.LevelOverride = GraphicsQuality.Level.High;
            var spot = Spot(runner.Match.State);
            Object.FindAnyObjectByType<RtsCamera>().LookAt(spot, 24f);
            yield return null;
            foreach (var v in Object.FindObjectsByType<UnitView>(FindObjectsInactive.Exclude)) v.gameObject.SetActive(false);
            string[] order = { "drifter", "oathkeeper", "smith", "singer", "riverpirate", "marshal", "peacekeeper", "preacher", "wantedman", "sapper", "wrangler", "tinkerer", "sawbones", "outlaw", "prospector" };
            int[] rows = { 4, 5, 6 };
            var all = new List<UnitView>();
            for (int row = 0, k = 0; row < rows.Length; row++)
                for (int i = 0; i < rows[row]; i++, k++)
                {
                    float x = (i - (rows[row] - 1) * 0.5f) * 1.65f;
                    var at = WorldGround.On(spot + new Vector3(x, 0f, row * 1.7f - Mathf.Abs(x) * 0.18f));
                    var v = Spawn(order[k], 1, at, 97800 + k);
                    v.Aim(at + new Vector3(-x * 0.12f, 0f, -1f));
                    all.Add(v);
                }
            // Houses and hedges between the camera and the company step aside; the towers and the land stay.
            foreach (var b in Object.FindObjectsByType<BuildingView>(FindObjectsInactive.Exclude))
                if (b.transform.position.z < spot.z + 5f && Vector3.Distance(b.transform.position, spot) < 22f) b.gameObject.SetActive(false);
            foreach (var sun in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                if (sun.type == LightType.Directional) { sun.transform.rotation = Quaternion.Euler(24f, 42f, 0f); sun.color = new Color(1f, 0.76f, 0.5f); sun.intensity *= 1.25f; }
            var go = new GameObject("Company camera");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(Camera.main);
            cam.enabled = false;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 600f;
            var rt = new RenderTexture(2560, 1440, 24) { antiAliasing = 4 };
            var shot = new Texture2D(2560, 1440, TextureFormat.RGB24, false);
            cam.targetTexture = rt;
            Vector3[] from = { new Vector3(0f, 2.9f, -9f), new Vector3(3.4f, 1.1f, -7.4f) };
            for (int s = 0; s < from.Length; s++)
            {
                cam.fieldOfView = s == 0 ? 33f : 38f;
                cam.transform.position = WorldGround.On(spot + from[s]) + Vector3.up * from[s].y;
                cam.transform.LookAt(spot + new Vector3(0f, s == 0 ? 1.5f : 1.75f, 1f));
                for (int f = 0; f < 12; f++)
                {
                    cam.Render();
                    foreach (var v in all) { v.Render(1f, 0.05f); foreach (var r in v.GetComponentsInChildren<Renderer>(true)) if (r.name == "Marker") r.enabled = false; }
                    yield return null;
                }
                Grab(cam, rt, shot, 0, 0);
                Save(shot, "group" + (s + 1));
            }
            cam.targetTexture = null;
            foreach (var v in all) Object.Destroy(v.gameObject);
            Object.Destroy(go);
            rt.Release();
        }

        static UnitView Spawn(string id, int owner, Vector3 at, int entity, bool rig = true)
        {
            var go = PlaceholderModels.Unit(id, owner);
            var view = go.AddComponent<UnitView>();
            view.Init(entity, owner, -1, go.GetComponent<ModelParts>(), at, 0);
            view.Setup(id, rig);
            return view;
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
        }

        // The most open ground on the map: clear of woods, the rails, buildings and the map's edge for the whole line-up.
        static Vector3 Spot(MatchState s)
        {
            var best = new TilePos(s.Map.Width / 2, s.Map.Height / 2);
            float clear = -1f;
            Vector2 a = Vector2.zero, b = Vector2.zero;
            bool rails = s.Map.Arroyo != null && s.Map.Arroyo.Length > 1;
            if (rails)
            {
                var r0 = s.Map.Arroyo[0]; var r1 = s.Map.Arroyo[s.Map.Arroyo.Length - 1];
                a = new Vector2(r0.X, r0.Y); b = new Vector2(r1.X, r1.Y);
            }
            for (int y = 8; y < s.Map.Height - 8; y++)
                for (int x = 12; x < s.Map.Width - 12; x++)
                {
                    if (rails)
                    {
                        var p = new Vector2(x, y);
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
                        if (Vector2.Distance(p, Vector2.Lerp(a, b, t)) < 11f) continue;
                    }
                    int open = 0;
                    for (int dy = -5; dy <= 6; dy++)
                        for (int dx = -9; dx <= 9; dx++)
                            if (s.Map.At(x + dx, y + dy) != AgeOfVillages.Sim.Terrain.Forest && s.Occupancy.BuildingAt(new TilePos(x + dx, y + dy)) == 0) open++;
                    if (open > clear) { clear = open; best = new TilePos(x, y); }
                }
            return WorldGround.On(WorldSpace.FromMilli(Geo.TileCenter(best)));
        }

        static IEnumerator Sheets(MatchRunner runner)
        {
            var spot = Spot(runner.Match.State);
            var camGo = new GameObject("Hero sheet camera");
            var cam = camGo.AddComponent<Camera>();
            cam.CopyFrom(Camera.main);
            cam.enabled = false;
            cam.fieldOfView = 26f;
            cam.nearClipPlane = 0.1f;
            const int cell = 360;
            var rt = new RenderTexture(cell, cell, 24);

            // Close range. The last row is the low-detail, one-mesh figure.
            var close = new Texture2D(cell * Heroes.Length, cell * 4, TextureFormat.RGB24, false);
            for (int row = 0; row < 4; row++)
            {
                FigureStyle.LevelOverride = row == 3 ? GraphicsQuality.Level.Low : GraphicsQuality.Level.High;
                for (int i = 0; i < Heroes.Length; i++) yield return Portrait(cam, rt, close, Heroes[i], row == 1 ? 1 : 0, spot, row == 2 ? 205f : 28f, i * cell, (3 - row) * cell, row != 3);
            }
            Save(close, "close");
            FigureStyle.LevelOverride = GraphicsQuality.Level.High;

            // Moving: a stride, taking aim, and the blow or shot just after it starts.
            // A figure no camera draws is not animated, and a run without a window draws nothing by itself: each frame is drawn here.
            cam.targetTexture = rt;
            var poses = new Texture2D(cell * Heroes.Length, cell * 3, TextureFormat.RGB24, false);
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < Heroes.Length; i++)
                {
                    var v = Spawn(Heroes[i], i % 2, spot, 97950);
                    Frame(cam, v, 62f);
                    for (int f = 0; f < 4; f++) { cam.Render(); v.Render(1f, 0.02f); yield return null; }
                    var arm = v.Limbs[(int)PlaceholderModels.Limb.ArmR];
                    var idle = arm.localRotation;
                    if (row == 0)
                        for (int f = 0; f < 9; f++) { v.Step(v.Current + v.transform.forward * 0.045f); Frame(cam, v, 62f); cam.Render(); v.Render(1f, 0.03f); yield return null; }
                    else
                    {
                        v.WindUp(5f);
                        v.Attacked(v.transform.position + v.transform.forward * 4f + Vector3.up, !FigureStyle.IsRanged(v.Weapon));
                        float wait = Time.realtimeSinceStartup + (row == 1 ? 0.7f : 0.1f);
                        do { cam.Render(); v.Render(1f, 0.05f); yield return null; } while (Time.realtimeSinceStartup < wait);
                        float least = Heroes[i] == "marshal" ? 15f : Heroes[i] == "preacher" ? 55f : Heroes[i] == "outlaw" ? 60f : 0f;
                        if (row == 1) Assert.GreaterOrEqual(Quaternion.Angle(idle, arm.localRotation), least, Heroes[i] + ": the gun arm comes up to aim");
                    }
                    Frame(cam, v, 62f);
                    Grab(cam, rt, poses, i * cell, (2 - row) * cell);
                    Object.Destroy(v.gameObject);
                    yield return null;
                }
            cam.targetTexture = null;
            Save(poses, "poses");
            var races = new Texture2D(cell * Heroes.Length, cell * 4, TextureFormat.RGB24, false);
            for (int r = 0; r < 4; r++)
            {
                PlaceholderModels.SetRaces(Races[r] == "" ? null : new[] { Races[r], Races[r] });
                for (int i = 0; i < Heroes.Length; i++) yield return Portrait(cam, rt, races, Heroes[i], i % 2, spot, 28f, i * cell, (3 - r) * cell, true);
            }
            PlaceholderModels.SetRaces(null);
            Save(races, "races");

            // From the match camera: heroes turned a little each way, as they stand in a fight.
            var line = new List<UnitView>();
            string[] wave = { "deputy", "gunslinger", "rider", "sparker", "deputy", "gunslinger", "rider", "sparker" };
            for (int i = 0; i < 8; i++)
            {
                float x = -6.3f + i * 1.8f;
                line.Add(Spawn(wave[i], i / 4, spot + new Vector3(x, 0f, -1.9f), 98000 + i));
                var red = Spawn(Heroes[i + 5], 0, spot + new Vector3(x, 0f, 0f), 98020 + i);
                var blue = Spawn(Heroes[i + 5], 1, spot + new Vector3(x, 0f, 3.4f), 98040 + i);
                red.Aim(red.transform.position + new Vector3(1f, 0f, -1.4f));
                blue.Aim(blue.transform.position + new Vector3(-1.4f, 0f, -1f));
                line.Add(red); line.Add(blue);
            }
            // The match's own figures and bars out of the picture.
            foreach (var v in Object.FindObjectsByType<UnitView>(FindObjectsInactive.Exclude)) if (!line.Contains(v)) v.gameObject.SetActive(false);
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            const int w = 1920, h = 1080, up = 2, cw = 900, ch = 440;
            var big = new RenderTexture(w, h, 24);
            var shot = new Texture2D(w, h, TextureFormat.RGB24, false);
            var game = new Texture2D(cw * up, ch * up * 4, TextureFormat.RGB24, false);
            var black = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            black.SetColor("_BaseColor", Color.black);
            float[] heights = { 24f, 24f, 14f, 40f };
            for (int panel = 0; panel < 4; panel++)
            {
                rts.LookAt(spot + new Vector3(0f, 0f, 1f), heights[panel]);
                for (int f = 0; f < 8; f++) { foreach (var v in line) v.Render(1f, 0.05f); yield return null; }
                if (panel == 1)
                {
                    foreach (var v in line)
                        foreach (var t in v.GetComponentsInChildren<Renderer>(true))
                        {
                            if (t.name == "Marker") { t.enabled = false; continue; }
                            t.gameObject.layer = ShotLayer;
                            t.sharedMaterial = black;
                        }
                    cam.cullingMask = 1 << ShotLayer;
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = new Color(0.8f, 0.72f, 0.58f);
                }
                var main = Camera.main;
                cam.transform.SetPositionAndRotation(main.transform.position, main.transform.rotation);
                cam.fieldOfView = main.fieldOfView;
                Grab(panel == 0 ? main : cam, big, shot, 0, 0);
                // The middle of the screen, twice its size.
                for (int y = 0; y < ch * up; y++)
                    for (int x = 0; x < cw * up; x++)
                        game.SetPixel(x, (3 - panel) * ch * up + y, shot.GetPixel((w - cw) / 2 + x / up, (h - ch) / 2 + y / up));
            }
            Save(game, "game");
            foreach (var v in line) Object.Destroy(v.gameObject);
            rt.Release(); big.Release();
            Object.Destroy(black);
            Object.Destroy(camGo);
        }

        static IEnumerator Portrait(Camera cam, RenderTexture rt, Texture2D sheet, string id, int owner, Vector3 spot, float around, int x, int y, bool rig)
        {
            var v = Spawn(id, owner, spot, 97900, rig);
            for (int f = 0; f < 3; f++) { v.Render(1f, 0.02f); yield return null; }
            v.Render(1f, 0.02f);
            Frame(cam, v, around);
            Grab(cam, rt, sheet, x, y);
            Object.Destroy(v.gameObject);
            yield return null;
        }

        static void Frame(Camera cam, UnitView v, float around)
        {
            var dir = Quaternion.Euler(0f, around, 0f) * v.transform.forward;
            var look = v.transform.position + Vector3.up * 1.15f;
            cam.transform.position = look + dir * 6f + Vector3.up * 2.2f;
            cam.transform.LookAt(look);
        }
    }
}
