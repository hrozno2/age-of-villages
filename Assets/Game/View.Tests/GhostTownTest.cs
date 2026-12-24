using System.Collections;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using Unity.Collections;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;
using Terrain = AgeOfVillages.Sim.Terrain;

namespace AgeOfVillages.View.Tests
{
    // The ghost town on the ruin tiles. They give cover and stop nobody, so every one of them carries something, nothing
    // stands on any other tile, and a soldier in the town is never lost to the play camera. AOV_GHOST_SHOTS=<folder>
    // takes the pictures: the graphics audit's two cameras, a fight in the main street, and the whole town from above with
    // the tiles that block and the tiles that cover painted over it.
    public class GhostTownTest
    {
        static readonly int[] seeds = { 7, 11, 42 };
        const float Px = 0.04f; // one step of the pictures of depth, in tiles

        [TearDown]
        public void PutBack()
        {
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
            FogOfWar.Force = false;
            Time.captureDeltaTime = 0f;
            GraphicsQuality.EndPlay();
        }

        static MapDef Flats(int seed) { return MapGenerator.Create(MapLayout.BitterFlats, seed); }

        // The town on level ground.
        static void Town(MapDef map, out Vector3[] verts, out int[] tris, bool low = false)
        {
            WorldGround.Use(null);
            GraphicsQuality.Apply(low ? GraphicsQuality.Level.Low : GraphicsQuality.Level.Medium);
            var k = new MeshKit { Fine = !low };
            GhostTown.Build(k, map);
            Read(k.ToMesh("Ghost town"), out verts, out tris);
        }

        // A mesh that is on the graphics card can only be read this way.
        static void Read(Mesh mesh, out Vector3[] verts, out int[] tris)
        {
            verts = null; tris = null;
#if UNITY_EDITOR
            using (var read = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh))
            {
                var corners = new NativeArray<Vector3>(read[0].vertexCount, Allocator.Temp);
                var triangles = new NativeArray<int>(read[0].GetSubMesh(0).indexCount, Allocator.Temp);
                read[0].GetVertices(corners);
                read[0].GetIndices(triangles, 0);
                verts = corners.ToArray(); tris = triangles.ToArray();
            }
#endif
        }

        [Test]
        public void EveryRuinTileCarriesSomethingAndNothingStandsOnOtherGround()
        {
            foreach (int seed in seeds)
            {
                var map = Flats(seed);
                Town(map, out var verts, out var tris);
                // The highest thing between the knee and the hat, and the highest thing at all, at the middle of each tile.
                var any = new bool[map.Tiles.Length]; var solid = new bool[map.Tiles.Length];
                for (int t = 0; t < tris.Length; t += 3)
                {
                    var c = (verts[tris[t]] + verts[tris[t + 1]] + verts[tris[t + 2]]) / 3f;
                    int x = Mathf.FloorToInt(c.x), y = Mathf.FloorToInt(c.z);
                    if (!map.InBounds(x, y)) continue;
                    any[y * map.Width + x] |= c.y > 0.02f;
                    solid[y * map.Width + x] |= c.y > 0.3f && c.y < 0.9f && Mathf.Abs(c.x - x - 0.5f) < 0.3f && Mathf.Abs(c.z - y - 0.5f) < 0.3f;
                }
                for (int i = 0; i < any.Length; i++)
                {
                    string where = "seed " + seed + ", tile " + i % map.Width + "," + i / map.Width;
                    if (map.Tiles[i] == Terrain.Ruins) Assert.IsTrue(any[i], where + " gives cover and shows nothing");
                    else Assert.IsFalse(solid[i], where + " is open ground and something stands on it");
                }
            }
        }

        [Test]
        public void ASoldierInTheTownIsNeverLostToThePlayCamera()
        {
            foreach (int seed in seeds)
            {
                var map = Flats(seed);
                Town(map, out var verts, out var tris);
                var hidden = Hidden(verts, tris, 44, 84);
                float all = 0f, worst = 0f; int ruins = 0, half = 0;
                string at = "";
                for (int i = 0; i < hidden.Length; i++)
                {
                    int x = 44 + i / 9 % 40, y = 44 + i / 360;
                    if (map.At(x, y) == Terrain.Ruins) { all += hidden[i]; ruins++; }
                    if (hidden[i] > 0.5f) half++;
                    if (hidden[i] > worst) { worst = hidden[i]; at = x + "," + y; }
                }
                Debug.Log("[ghost town] seed " + seed + ": " + (all / ruins).ToString("0.0%") + " of a soldier hidden on a ruin tile, over half at " + half + " of " + hidden.Length + " spots, worst " + worst.ToString("0%") + " at " + at);
                Assert.Less(all / ruins, 0.2f, "seed " + seed);
                Assert.Less(half, hidden.Length * 0.01f, "seed " + seed + ": spots where more than half of him is gone");
                Assert.Less(worst, 0.9f, "seed " + seed + " at " + at); // right behind the chapel's spire
            }
        }

        // The share of a standing soldier (half a tile wide, 1.1 high) that the mesh hides from the play camera, at nine spots of every tile.
        static float[] Hidden(Vector3[] verts, int[] tris, int from, int to)
        {
            var toCam = new Vector3(0f, Mathf.Sin(55f * Mathf.Deg2Rad), -Mathf.Cos(55f * Mathf.Deg2Rad));
            var up = Vector3.Cross(toCam, Vector3.right);
            int n = Mathf.CeilToInt((to - from + 6) / Px), wide = to - from;
            var centre = new Vector3((from + to) * 0.5f, 0f, (from + to) * 0.5f);
            var depth = new float[n * n];
            for (int i = 0; i < depth.Length; i++) depth[i] = float.MinValue;
            Vector3 Flat(Vector3 p) { p -= centre; return new Vector3(p.x / Px + n * 0.5f, Vector3.Dot(p, up) / Px + n * 0.5f, Vector3.Dot(p, toCam)); }
            for (int t = 0; t < tris.Length; t += 3)
            {
                var a = Flat(verts[tris[t]]); var b = Flat(verts[tris[t + 1]]); var c = Flat(verts[tris[t + 2]]);
                float d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
                if (Mathf.Abs(d) < 1e-6f) continue;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)))), x1 = Mathf.Min(n - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)))), y1 = Mathf.Min(n - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float u = ((b.y - c.y) * (x + 0.5f - c.x) + (c.x - b.x) * (y + 0.5f - c.y)) / d, v = ((c.y - a.y) * (x + 0.5f - c.x) + (a.x - c.x) * (y + 0.5f - c.y)) / d;
                        if (u < 0f || v < 0f || u + v > 1f) continue;
                        depth[y * n + x] = Mathf.Max(depth[y * n + x], a.z * u + b.z * v + c.z * (1f - u - v));
                    }
            }
            var hidden = new float[wide * wide * 9];
            for (int i = 0; i < hidden.Length; i++)
            {
                int tile = i / 9, behind = 0;
                var foot = new Vector3(from + tile % wide + 0.2f + i % 3 * 0.3f, 0.06f, from + tile / wide + 0.2f + i / 3 % 3 * 0.3f);
                for (int part = 0; part < 50; part++)
                {
                    var p = Flat(foot + new Vector3((part % 5 - 2) * 0.1f, part / 5 * 0.11f, 0f));
                    if (depth[(int)p.y * n + (int)p.x] > p.z + 0.2f) behind++;
                }
                hidden[i] = behind / 50f;
            }
            return hidden;
        }

        [Test]
        public void TheSameMapGivesTheSameTownAndNoTwoHousesAreAlike()
        {
            foreach (int seed in seeds)
            {
                var houses = GhostTown.Plan(Flats(seed), out var loose);
                var again = GhostTown.Plan(Flats(seed), out var looseAgain);
                CollectionAssert.AreEqual(houses, again, "seed " + seed);
                CollectionAssert.AreEqual(loose, looseAgain, "seed " + seed);
                Assert.Greater(houses.Count, 15, "a town, not a farm");
                Assert.AreEqual(1, houses.FindAll(h => h.Kind == GhostTown.Kind.Chapel).Count, "one chapel");
                foreach (GhostTown.Kind kind in System.Enum.GetValues(typeof(GhostTown.Kind))) Assert.IsTrue(houses.Exists(h => h.Kind == kind), kind + " on seed " + seed);
                for (int i = 0; i < houses.Count; i++)
                    for (int j = 0; j < i; j++) Assert.AreNotEqual(houses[i].Seed, houses[j].Seed);
            }
        }

        [Test]
        public void TheTownKeepsToItsShareOfThePicture()
        {
            foreach (int seed in new[] { 7, 38, 20 }) // one like most, and of forty the one with the most triangles, on Medium and on Low
            {
                var map = Flats(seed);
                Town(map, out _, out var tris, true);
                int low = tris.Length / 3;
                var clock = System.Diagnostics.Stopwatch.StartNew();
                Town(map, out _, out tris);
                int fine = tris.Length / 3;
                Debug.Log("[ghost town] seed " + seed + ": " + fine + " triangles made in " + clock.ElapsedMilliseconds + " ms, " + low + " on Low");
                Assert.Less(fine, 76000, "seed " + seed);
                Assert.Less(low, 30000, "seed " + seed + " on Low");
            }
        }

        [UnityTest]
        public IEnumerator TheTownLiesOnTheGroundAsItIs()
        {
            yield return Open(MapLayout.BitterFlats, GraphicsQuality.Level.Medium);
            Read(GameObject.Find("Ghost town").GetComponent<MeshFilter>().sharedMesh, out var drawn, out _);
            Town(runner.Match.State.Map, out var level, out _);
            WorldGround.Use(runner.Match);
            Assert.AreEqual(level.Length, drawn.Length);
            float worst = 0f; int sloping = 0;
            for (int i = 0; i < level.Length; i++)
            {
                float ground = WorldGround.Height(level[i].x, level[i].z);
                if (ground < -0.02f) sloping++;
                worst = Mathf.Max(worst, Mathf.Abs(drawn[i].y - level[i].y - ground));
            }
            Assert.Less(worst, 0.01f, "a house at the edge of the wash hangs over it");
            Assert.Greater(sloping, 0, "some of it stands at the edge of the wash");
        }

        // ---- Pictures ----

        string folder;
        MatchRunner runner;
        RtsCamera rts;
        Camera cam;

        [UnityTest, Timeout(600000)]
        public IEnumerator PicturesOfTheTown()
        {
            folder = System.Environment.GetEnvironmentVariable("AOV_GHOST_SHOTS");
            if (string.IsNullOrEmpty(folder)) Assert.Ignore("set AOV_GHOST_SHOTS to a folder");
            Directory.CreateDirectory(folder);
            LogAssert.ignoreFailingMessages = true;

            yield return Open(MapLayout.BitterFlats, GraphicsQuality.Level.Medium);
            var s = runner.Match.State; var map = s.Map;
            var middle = new Vector3(map.Width * 0.5f, 0f, map.Height * 0.5f);
            yield return Look("BitterFlats-1start-middle", middle, 24f);
            var town = GameObject.Find("Ghost town");
            yield return Cost("with the town", true, town);
            yield return Cost("without it", false, town);
            yield return Look("BitterFlats-1start-ground-ruins", Nearest(map, TownLookViewTest.HallCentre(runner.Match, 0)), 18f);
            var houses = GhostTown.Plan(map, out _);
            var chapel = houses.Find(h => h.Kind == GhostTown.Kind.Chapel).At.center;
            yield return Look("town-chapel", new Vector3(chapel.x, 0f, chapel.y), 9f);
            yield return Look("town-street", middle + new Vector3(9f, 0f, 3f), 11f);
            yield return Look("town-wide", middle, 40f);

            // Straight down, the tiles painted over it: red stops everybody, blue gives cover and lets everybody through.
            rts.enabled = false;
            cam.orthographic = true; cam.orthographicSize = 21f;
            cam.transform.SetPositionAndRotation(new Vector3(64f, 60f, 64f), Quaternion.Euler(90f, 0f, 0f));
            yield return Save("town-above", 1366, 768, (px, c) =>
            {
                float x = 64f + (px.x + 0.5f - 683f) * 42f / 768f, z = 64f + (px.y + 0.5f - 384f) * 42f / 768f;
                var tile = map.At(Mathf.FloorToInt(x), Mathf.FloorToInt(z));
                bool blocks = TerrainRules.IsBlocking(tile), cover = tile == Terrain.Ruins;
                if (!blocks && !cover) return c;
                bool rim = Mathf.Abs(x - Mathf.Round(x)) < 0.06f || Mathf.Abs(z - Mathf.Round(z)) < 0.06f;
                return Color.Lerp(c, blocks ? Color.red : new Color(0.1f, 0.45f, 1f), rim ? 0.75f : 0.22f);
            });
            cam.orthographic = false;
            rts.enabled = true;

            // A fight in the main street and through the houses either side of it, both heroes in it.
            string[] kinds = { "deputy", "gunslinger", "longrifle" };
            for (int i = 0; i < 36; i++)
            {
                int owner = i % 2, k = i / 2, def = Mathf.Max(0, runner.Match.Defs.units.FindIndex(u => u.id == kinds[k % 3]));
                var ud = runner.Match.Defs.units[def];
                s.Units.Add(new Unit
                {
                    Id = s.NextEntityId++, Owner = owner, Def = def, Lane = 0, Star = 1, Hp = 9000, MaxHp = 9000, PlainMaxHp = 9000, Damage = 1, PlainDamage = 1, CooldownTicks = Mathf.Max(1, ud.cooldownTicks),
                    Pos = new Vec2i(58500 + (owner == 0 ? -1 : 1) * (1300 + k % 3 * 900), 60000 + k / 3 * 1300),
                });
            }
            foreach (var h in s.Heroes) { var u = HeroSystem.HeroUnit(s, h); if (u != null && h.Owner < 2) u.Pos = new Vec2i(58500 + (h.Owner == 0 ? -900 : 900), 62800 + h.Index % 3 * 600); }
            rts.LookAt(new Vector3(58.5f, 0f, 63f), 24f);
            yield return SimWait.Ticks(runner, 14);
            yield return Look("town-fight", new Vector3(58.5f, 0f, 63f), 24f, 1);
            yield return Look("town-fight-close", new Vector3(58.5f, 0f, 62f), 13f, 1);

            yield return Open(MapLayout.BitterFlats, GraphicsQuality.Level.Low);
            yield return Look("low-middle", middle, 24f);
            yield return Open(MapLayout.Splitwater, GraphicsQuality.Level.Medium);
            map = runner.Match.State.Map;
            yield return Look("splitwater-ruins", Nearest(map, TownLookViewTest.HallCentre(runner.Match, 0)), 18f);
        }

        IEnumerator Open(MapLayout layout, GraphicsQuality.Level level)
        {
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, new SkirmishSetup { Layout = layout, Seed = 7, Weather = MapCatalog.Weather(DefsLoader.Load(), layout), HouseRules = "stream" });
            Time.captureDeltaTime = 1f / 30f;
            MatchRunner.StartSeed = 7;
            GraphicsQuality.Apply(level); // before the land is made
            yield return MatchScene.Load(layout);
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            rts = Object.FindAnyObjectByType<RtsCamera>();
            cam = Camera.main;
            if (Cine.CineDirector.Current != null) Cine.CineDirector.Current.Skip();
            runner.DebugBotPlaysHuman = true;
            runner.Match.State.Weather = null;
            FogOfWar.Force = false;
            while (runner.Match.State.Tick < 80) { runner.DebugFastForward(20); yield return null; }
        }

        static Vector3 Nearest(MapDef map, Vector3 from)
        {
            var best = Vector3.zero;
            for (int i = 0; i < map.Tiles.Length; i++)
            {
                var at = new Vector3(i % map.Width + 0.5f, 0f, i / map.Width + 0.5f);
                if (map.Tiles[i] == Terrain.Ruins && (best == Vector3.zero || (at - from).sqrMagnitude < (best - from).sqrMagnitude)) best = at;
            }
            return best;
        }

        // What the picture costs, the way the screen draws it: averaged over 30 frames.
        IEnumerator Cost(string name, bool shown, GameObject town)
        {
            town.SetActive(shown);
            using (var draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count"))
            using (var tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count"))
            {
                var rt = new RenderTexture(1366, 768, 24);
                cam.targetTexture = rt;
                for (int i = 0; i < 6; i++) yield return null;
                long d = 0, t = 0;
                for (int i = 0; i < 30; i++) { yield return null; d += draws.LastValue; t += tris.LastValue; }
                cam.targetTexture = null;
                rt.Release(); Object.Destroy(rt);
                Debug.Log("[ghost town] the middle " + name + ": " + d / 30 + " draw calls, " + t / 30 + " triangles a frame");
            }
            town.SetActive(true);
        }

        IEnumerator Look(string name, Vector3 at, float height, int settle = 12)
        {
            rts.LookAt(at, height);
            for (int i = 0; i < settle; i++) yield return null;
            yield return Save(name, 1366, 768, null);
        }

        IEnumerator Save(string name, int wide, int high, System.Func<Vector2Int, Color, Color> over)
        {
            var rt = new RenderTexture(wide, high, 24);
            for (int i = 0; i < 3; i++) { TownLookViewTest.Render(cam, rt); yield return null; }
            TownLookViewTest.Render(cam, rt);
            var before = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(wide, high, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, wide, high), 0, 0);
            RenderTexture.active = before;
            if (over != null)
            {
                var px = tex.GetPixels();
                for (int i = 0; i < px.Length; i++) px[i] = over(new Vector2Int(i % wide, i / wide), px[i]);
                tex.SetPixels(px);
            }
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release(); Object.Destroy(rt);
        }
    }
}
