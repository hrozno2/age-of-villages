using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // A town built wall to wall still reads as single buildings (owner, 25 Dec: "an unrecognizable mess, mainly a lot of the
    // same building"). With AOV_TOWN_SHOTS=<folder> it saves one crowded town of 51 buildings, always from the same places,
    // and what it costs to draw (cost.txt).
    public class ReadableTownTest
    {
        [TearDown]
        public void Reset()
        {
            PlaceholderModels.SetRaces(null);
            PlaceholderModels.SetBoardLook(0, null);
            TownLife.Forced = null;
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
        }

        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_TOWN_SHOTS"); } }

        // What stands where, in tiles from the field's lower left corner; every group touches.
        static readonly (string Id, int X, int Y)[] Crowded =
        {
            ("house", 0, 8), ("house", 2, 8), ("house", 4, 8), ("house", 6, 8), ("house", 0, 10), ("house", 2, 10), ("house", 4, 10), ("house", 6, 10),
            ("house", 0, 12), ("house", 2, 12), ("house", 4, 12), ("house", 6, 12),
            ("saloon", 11, 10), ("house", 9, 8), ("house", 11, 8), ("house", 13, 9), ("house", 9, 10), ("house", 13, 11), ("house", 10, 12), ("house", 12, 13),
            ("smithy", 18, 10), ("sheriff", 16, 10), ("range", 20, 10), ("teslaworkshop", 18, 12), ("stable", 17, 8), ("sheriff", 20, 12),
            ("sheriff", 0, 4), ("sheriff", 2, 4), ("sheriff", 4, 4), ("sheriff", 6, 4),
            ("range", 9, 3), ("range", 11, 3), ("range", 9, 5), ("range", 11, 5),
            ("lumbercamp", 14, 5), ("lumbercamp", 16, 5), ("lumbercamp", 18, 5), ("mine", 14, 2), ("depot", 16, 2), ("mine", 18, 2),
            ("homestead", 0, 1), ("homestead", 2, 1), ("market", 4, 1), ("bathhouse", 6, 1),
            ("livery", 9, 0), ("powderhouse", 11, 0), ("stable", 21, 5),
            ("watchtower", 21, 2), ("watchtower", 22, 2), ("watchtower", 21, 3), ("watchtower", 22, 3),
        };
        const int Wide = 24, High = 15;

        MatchRunner runner;
        BuildingViews views;
        TilePos field;
        readonly List<Building> mine = new List<Building>();

        IEnumerator Build()
        {
            MatchLaunch.StartSkirmish(new SkirmishSetup { Layout = MapLayout.Splitwater, Seed = 3, PlayerRace = "human", RivalRace = "human", HouseRules = "stream" });
            yield return null;
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Paused = true;
            var s = runner.Match.State; var d = runner.Match.Defs;
            int me = runner.HumanPlayer;
            var hall = s.Map.TownHalls[me];
            field = new TilePos(-1, -1);
            float best = float.MaxValue;
            for (int y = 0; y + High < s.Map.Height; y++)
                for (int x = 0; x + Wide < s.Map.Width; x++)
                {
                    // The nearest and barest ground; trees go where a building stands.
                    float cost = (new Vector2(x + Wide * 0.5f, y + High * 0.5f) - new Vector2(hall.X, hall.Y)).magnitude;
                    for (int j = 0; j < High; j++)
                        for (int i = 0; i < Wide; i++)
                        {
                            var t = s.Map.At(x + i, y + j);
                            if (s.Occupancy.BuildingAt(new TilePos(x + i, y + j)) != 0) cost = float.MaxValue;
                            else if (t != Sim.Terrain.Grass && t != Sim.Terrain.Dirt) cost += t == Sim.Terrain.Forest ? 1f : 5f;
                        }
                    if (cost < best) { best = cost; field = new TilePos(x, y); }
                }
            Assert.IsTrue(field.X >= 0, "no open field on the map");
            mine.Clear();
            foreach (var b in Crowded)
            {
                int def = DefIndex.Building(d, b.Id);
                Assert.IsTrue(def >= 0, b.Id);
                var bd = d.buildings[def];
                var built = new Building { Id = s.NextEntityId, Owner = me, Def = def, Origin = new TilePos(field.X + b.X, field.Y + b.Y), Hp = bd.hp, BuildProgress = bd.buildTicks, Complete = true };
                s.NextEntityId += 1 + mine.Count % 3; // soldiers take ids between two buildings
                s.Buildings.Add(built);
                s.Occupancy.Set(built, bd);
                mine.Add(built);
            }
            views = Object.FindAnyObjectByType<BuildingViews>();
            views.Redraw();
            yield return null;
        }

        void Raise(int level)
        {
            var s = runner.Match.State;
            foreach (var b in mine)
            {
                var tech = TownTech.Entry(s, b.Id);
                if (tech == null) s.Tech.Buildings.Add(tech = new BuildingTech { BuildingId = b.Id });
                tech.Level = level;
            }
            views.Redraw();
        }

        static Mesh Body(BuildingView v) { return v.Parts.Body.GetComponent<MeshFilter>().sharedMesh; }

        [UnityTest]
        public IEnumerator BuildingsThatTouchLookDifferentAndLeaveALane()
        {
            yield return Build();
            var d = runner.Match.Defs;
            var faults = new List<string>();
            int pairs = 0;
            foreach (var race in new[] { "human", "orc", "elf", "glacian", "ancient_elf", "hag" })
            {
                PlaceholderModels.SetRaces(new[] { race, race });
                Raise(3);
                yield return null; yield return null;
                foreach (var a in mine)
                {
                    var def = d.buildings[a.Def];
                    Assert.IsTrue(views.TryGetAny(a.Id, out var va));
                    var box = Body(va).bounds;
                    var middle = va.transform.position;
                    for (int c = 0; c < 4; c++)
                    {
                        var at = va.Parts.Body.TransformPoint(new Vector3(c % 2 == 0 ? box.min.x : box.max.x, 0f, c < 2 ? box.min.z : box.max.z)) - middle;
                        if (Mathf.Abs(at.x) > def.width * 0.5f - 0.09f || Mathf.Abs(at.z) > def.height * 0.5f - 0.09f) faults.Add(race + " " + def.id + " fills its plot: " + at);
                    }
                    foreach (var b in mine)
                    {
                        if (b.Id <= a.Id || b.Def != a.Def || Mathf.Abs(a.Origin.X - b.Origin.X) > def.width || Mathf.Abs(a.Origin.Y - b.Origin.Y) > def.height) continue;
                        pairs++; // a used-up homestead is a bare field, and fields are alike
                        Assert.IsTrue(views.TryGetAny(b.Id, out var vb));
                        if (Body(va) == Body(vb) && def.id != "homestead") faults.Add(race + ": two touching copies of " + def.id);
                    }
                }
            }
            Assert.Greater(pairs, 200, "pairs of one kind that touch");
            Assert.IsEmpty(faults, string.Join("\n", faults.Distinct()));
        }

        // Every size of plot, every way two of them can touch, aligned or not.
        [Test]
        public void NoTwoOfOneSizeThatTouchGetOneLook()
        {
            for (int w = 1; w <= 3; w++)
                for (int h = 1; h <= 3; h++)
                    for (int x = 10; x < 22; x++)
                        for (int y = 10; y < 22; y++)
                            for (int dx = -w; dx <= w; dx++)
                                for (int dy = -h; dy <= h; dy++)
                                    if (Mathf.Abs(dx) == w || Mathf.Abs(dy) == h)
                                        Assert.AreNotEqual(PlaceholderModels.LookAt(x, y, w, h), PlaceholderModels.LookAt(x + dx, y + dy, w, h), w + "x" + h + " at " + x + "," + y + " and " + dx + "," + dy + " off it");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ACrowdedTownForReview()
        {
            if (string.IsNullOrEmpty(Folder)) yield break;
            Directory.CreateDirectory(Folder);
            yield return Build();
            var s = runner.Match.State; var d = runner.Match.Defs;
            int me = runner.HumanPlayer;
            var clutter = Object.FindAnyObjectByType<TownClutter>();
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            var cam = Camera.main;
            var middle = new Vector3(field.X + Wide * 0.5f, 0f, field.Y + High * 0.5f);
            var full = new RenderTexture(1920, 1080, 24) { antiAliasing = 4 };
            var small = new RenderTexture(1366, 768, 24) { antiAliasing = 4 };
            IEnumerator Shot(string name, float height, RenderTexture rt, Vector3 at)
            {
                rts.LookAt(at, height);
                for (int i = 0; i < 5; i++) { TownLookViewTest.Render(cam, rt); yield return null; }
                TownLookViewTest.Save(cam, rt, name);
            }

            // What the town costs on Medium: its renderers, meshes and triangles, and the time its models take to make.
            TownLife.Forced = GraphicsQuality.Level.Medium;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            views.Redraw();
            watch.Stop();
            yield return null;
            int renderers = 0; long triangles = 0;
            var meshes = new HashSet<Mesh>();
            foreach (var b in mine)
            {
                Assert.IsTrue(views.TryGetAny(b.Id, out var view));
                foreach (var r in view.GetComponentsInChildren<MeshRenderer>(false))
                {
                    var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                    renderers++; triangles += mesh.GetIndexCount(0) / 3; meshes.Add(mesh);
                }
            }
            File.WriteAllText(Path.Combine(Folder, "cost.txt"), mine.Count + " buildings on Medium: " + renderers + " renderers, " + meshes.Count + " meshes, "
                + triangles + " triangles; all models of the match made in " + watch.ElapsedMilliseconds + " ms\n");
            TownLife.Forced = null;
            views.Redraw();
            clutter.Now();
            yield return null;

            yield return Shot("play", 24f, full, middle);
            yield return Shot("play-1366", 24f, small, middle);
            yield return Shot("closer", 17f, full, middle + new Vector3(-5f, 0f, 2f));
            yield return Shot("closer-right", 17f, full, middle + new Vector3(5f, 0f, 1f));
            yield return Shot("farther", 33f, full, middle);
            var sky = Object.FindAnyObjectByType<Atmosphere>();
            sky.enabled = false; // it would set its own hour again
            sky.Apply(0f, 1f);
            yield return Shot("dusk", 24f, full, middle);
            sky.Apply(0f, 0f);
            sky.enabled = true;
            for (int level = 2; level <= 3; level++)
            {
                Raise(level);
                yield return Shot("level-" + level, 24f, full, middle);
            }
            foreach (var b in mine) TownTech.Entry(s, b.Id).Level = 1;
            var builds = d.houseRules.stream.board.builds;
            s.HouseRules.BoardPick[me] = builds.FindIndex(b => b.look == "ironroofs");
            views.Redraw();
            yield return Shot("look-ironroofs", 24f, small, middle);
            s.HouseRules.BoardPick[me] = -1;
            foreach (var race in new[] { "orc", "elf", "glacian", "ancient_elf", "hag" })
            {
                PlaceholderModels.SetRaces(new[] { race, race });
                views.Redraw();
                yield return Shot("play-" + race, 24f, small, middle);
            }
            full.Release(); small.Release();
        }
    }
}
