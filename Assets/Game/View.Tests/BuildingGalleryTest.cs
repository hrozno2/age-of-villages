using System.Collections;
using System.Collections.Generic;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // Art direction: every building kind is drawn in its own shape, in both sides' colours, inside its triangle limit
    // (1,200; 2,500 for the hall and the other three-tile buildings), no taller or wider than the height and footprint
    // the health bars and picking use say, with a side's colour on at most a sixth of it.
    // With AOV_TOWN_SHOTS=<folder> it saves the pages a reviewer looks at, always from the same cameras:
    //   close-N.png   eight buildings to a page, close, from the play camera's angle
    //   play-N.png    both sides' buildings side by side at the play camera's height
    //   dusk.png      the first of those at sundown, lamps lit
    //   gate.png      a run of wall with a gate in it, soldiers and a hero walking through, for both sides
    //   race-*.png, skin-*.png   each people's and each faction's town
    //   town-*.png    a filled town on a real map
    //   triangles.txt the count, top and width of every building
    public class BuildingGalleryTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartup()
        {
            yield return null;
        }

        [TearDown]
        public void Reset()
        {
            PlaceholderModels.SetRaces(null);
            FactionLook.ClearForced();
            TownLife.Forced = null;
        }

        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_TOWN_SHOTS"); } }

        internal static readonly string[] All =
        {
            "townhall", "townhall2", "townhall3", "house", "farm", "windmill", "sawmill", "goldmine",
            "homestead", "lumbercamp", "mine", "depot", "market", "saloon", "generator", "smithy",
            "sheriff", "range", "stable", "teslaworkshop", "watchtower", "gatlingtower", "sharpshootertower", "meetinghouse",
            "bathhouse", "apothecary", "clocktower", "livery", "powderhouse", "waterwagon", "ammocrate", "hitchingpost",
            "outpost", "guardpost", "lightningrod", "brazier", "switchhouse", "croupierspost", "freightdepot", "scrappost",
            "outertower", "innertower", "heroshop", "docsoffice", "chapel", "trainingyard", "stagecoach", "telegraph",
            "bank", "courthouse", "reliquary", "waystation", "boilerhouse", "gallerymouth", "latticespire", "wall",
            "storehouse", "bunkhouse", "sawpit", "stampmill", "ranch", "picket", "relaystation", "deepshaft",
            "minespent", "lumberspent", "homesteadfield",
            "wagonworks", "gunworks", "foundry", "hawkhouse", "cartridgeworks", "church", "tonicshop", "skydock",
            "brawlpit", "riflelodge", "conjurer", "railstation", "university", "monastery",
        };

        static readonly string[] Outposts = { "storehouse", "bunkhouse", "sawpit", "stampmill", "ranch", "picket", "relaystation", "deepshaft" };

        static readonly string[] Few = { "townhall", "house", "saloon", "smithy", "stable", "sheriff", "meetinghouse", "outertower" };

        const int CellW = 400, CellH = 400;

        GameObject root;
        readonly Vector3 origin = new Vector3(20f, 40f, 20f);

        Mesh Plate()
        {
            var kit = new MeshKit();
            for (int i = 0; i < 40; i++)
                for (int j = 0; j < 30; j++)
                    kit.Block(new Vector3(-12f + i * 4f, -0.1f, -12f + j * 4f), new Vector3(4f, 0.1f, 4f), Swatch.Rock, Swatch.Rock);
            var mesh = kit.ToMesh("Gallery plate");
            root = new GameObject("Gallery");
            var plate = new GameObject("Plate");
            plate.transform.SetParent(root.transform, false);
            plate.transform.position = origin;
            plate.AddComponent<MeshFilter>().sharedMesh = mesh;
            plate.AddComponent<MeshRenderer>().sharedMaterial = ViewArt.Require().ModelMaterial;
            return mesh;
        }

        GameObject Put(GameObject go, Vector3 at)
        {
            go.transform.SetParent(root.transform, false);
            go.transform.position = origin + at;
            return go;
        }

        // Eight buildings to a page, each in its own frame.
        void Page(Camera cam, RenderTexture cell, string[] ids, int from, int owner, string skin, string name)
        {
            var sheet = new Texture2D(CellW * 4, CellH * 2, TextureFormat.RGB24, false);
            var prev = RenderTexture.active;
            for (int i = 0; i < 8 && from + i < ids.Length; i++)
            {
                var go = Put(PlaceholderModels.Building(ids[from + i], owner, skin), new Vector3(60f, 0f, 40f));
                var parts = go.GetComponent<ModelParts>();
                float size = Mathf.Max(parts.Height * 0.9f, Mathf.Max(parts.Footprint.x, parts.Footprint.y));
                TownLookViewTest.Aim(cam, go.transform.position + Vector3.up * parts.Height * 0.36f, size * 1.75f + 1.6f, 42f);
                TownLookViewTest.Render(cam, cell);
                RenderTexture.active = cell;
                sheet.ReadPixels(new Rect(0, 0, CellW, CellH), (i % 4) * CellW, (1 - i / 4) * CellH);
                Object.DestroyImmediate(go);
            }
            RenderTexture.active = prev;
            sheet.Apply();
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), sheet.EncodeToPNG());
            Object.Destroy(sheet);
        }

        void PlayCamera(Camera cam, Vector3 at, float height)
        {
            TownLookViewTest.Aim(cam, origin + at, height / Mathf.Sin(55f * Mathf.Deg2Rad), 55f);
        }

        static int Triangles(Mesh m) { return m == null ? 0 : (int)(m.GetIndexCount(0) / 3); }

        [UnityTest]
        public IEnumerator EveryBuildingForReview()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Paused = true;
            yield return null;
            bool shots = !string.IsNullOrEmpty(Folder);
            if (shots) Directory.CreateDirectory(Folder);

            // The counts: what is drawn of a finished building (no scaffold, frame, loose boards or rubble).
            var report = new System.Text.StringBuilder();
            var faults = new List<string>();
            var watch = new System.Diagnostics.Stopwatch();
            var shapes = new Dictionary<string, string>();
            // The plain models Low draws, then the close-up ones (Medium and High), which the pictures show.
            foreach (var level in new[] { GraphicsQuality.Level.Low, GraphicsQuality.Level.High })
            foreach (var id in All)
            {
                bool low = level == GraphicsQuality.Level.Low;
                TownLife.Forced = level;
                if (id == All[0]) { report.AppendLine("--- " + level); shapes.Clear(); }
                watch.Start();
                var go = PlaceholderModels.Building(id, 0, FactionLook.Compact);
                watch.Stop();
                var parts = go.GetComponent<ModelParts>();
                int tris = 0;
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(false)) tris += Triangles(mf.sharedMesh);
                var body = parts.Body.GetComponent<MeshFilter>().sharedMesh;
                var box = body.bounds;
                report.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "{0,-18} tris {1,5}  body {2,5}  top {3:0.00} height {4:0.00}  x {5:0.00}..{6:0.00} z {7:0.00}..{8:0.00} foot {9}x{10}",
                    id, tris, Triangles(body), box.max.y, parts.Height, box.min.x, box.max.x, box.min.z, box.max.z, parts.Footprint.x, parts.Footprint.y));
                bool large = parts.Footprint.x >= 3f && parts.Footprint.y >= 3f;
                int limit = low ? (large ? 2500 : 1200) : large ? 12000 : 6200;
                if (tris > limit) faults.Add(level + " " + id + " has " + tris + " triangles, over " + limit);
                if (Mathf.Abs(box.max.y - parts.Height) > 0.75f) faults.Add(id + " stands " + box.max.y.ToString("0.00") + " high and says " + parts.Height.ToString("0.00"));
                if (box.max.x > parts.Footprint.x * 0.5f + 0.2f || -box.min.x > parts.Footprint.x * 0.5f + 0.2f
                    || box.max.z > parts.Footprint.y * 0.5f + 0.2f || -box.min.z > parts.Footprint.y * 0.5f + 0.4f) faults.Add(id + " reaches out of its footprint: " + box);
                string shape = Triangles(body) + " " + box.size.ToString("0.00");
                if (shapes.TryGetValue(shape, out var twin)) faults.Add(id + " has the same shape as " + twin);
                else shapes[shape] = id;
                Object.DestroyImmediate(go);
            }
            foreach (var skin in FactionLook.All)
                foreach (var id in Few)
                {
                    var go = PlaceholderModels.Building(id, 0, skin);
                    int tris = 0;
                    foreach (var mf in go.GetComponentsInChildren<MeshFilter>(false)) tris += Triangles(mf.sharedMesh);
                    report.AppendLine(skin + " " + id + " tris " + tris);
                    Object.DestroyImmediate(go);
                }
            report.AppendLine("both makes of all of them built in " + watch.ElapsedMilliseconds + " ms");
            Debug.Log(report.ToString());

            if (shots)
            {
                File.WriteAllText(Path.Combine(Folder, "triangles.txt"), report + "\n" + string.Join("\n", faults));
                var main = Camera.main;
                var rts = Object.FindAnyObjectByType<RtsCamera>();
                var cam = main;
                rts.enabled = false;
                var wide = new RenderTexture(1600, 900, 24) { antiAliasing = 4 };
                var cell = new RenderTexture(CellW, CellH, 24) { antiAliasing = 4 };
                var plate = Plate();
                yield return null;
                for (int i = 0; i < All.Length; i += 8) Page(cam, cell, All, i, i / 8 % 2, FactionLook.Compact, "close-" + (i / 8));

                // Both sides next to each other at the play camera's height: each kind in red, then in blue.
                var atmosphere = Object.FindAnyObjectByType<Atmosphere>();
                const int perShot = 20;
                for (int from = 0, shot = 0; from < All.Length; from += perShot, shot++)
                {
                    var placed = new List<GameObject>();
                    for (int i = 0; i < perShot && from + i < All.Length; i++)
                        for (int side = 0; side < 2; side++)
                            placed.Add(Put(PlaceholderModels.Building(All[from + i], side, FactionLook.Compact),
                                new Vector3((i % 5) * 7.4f + side * 3.4f, 0f, 14.4f - (i / 5) * 4.6f)));
                    yield return null;
                    PlayCamera(cam, new Vector3(16.5f, 0f, 7.6f), 24f);
                    TownLookViewTest.Save(cam, wide, "play-" + shot);
                    if (atmosphere != null && shot == 0)
                    {
                        atmosphere.Apply(0f, 1f);
                        TownLookViewTest.Save(cam, wide, "dusk");
                        PlayCamera(cam, new Vector3(9f, 0f, 12f), 12f);
                        TownLookViewTest.Save(cam, wide, "dusk-close");
                        atmosphere.Apply(0f, 0f);
                    }
                    foreach (var go in placed) Object.DestroyImmediate(go);
                }

                // A wall with a gate three tiles wide and a corner, at each wall level, for both sides.
                var line = new List<GameObject>();
                for (int side = 0; side < 2; side++)
                {
                    var at = new Vector3(side * 12f, 0f, 0f);
                    for (int x = 0; x < 10; x++)
                    {
                        bool gate = x >= 4 && x <= 6;
                        int links = (x > 0 ? 4 : 0) | (x < 9 ? 1 : 0), gates = (x - 1 >= 4 && x - 1 <= 6 ? 4 : 0) | (x + 1 >= 4 && x + 1 <= 6 ? 1 : 0);
                        if (x == 0) links |= 2;
                        line.Add(Put(PlaceholderModels.WallSection(gate, side, links, gates, side == 0 ? 1 : 3, FactionLook.Compact), at + new Vector3(x, 0f, 0f)));
                    }
                    for (int z = 1; z < 4; z++)
                        line.Add(Put(PlaceholderModels.WallSection(false, side, z < 3 ? 10 : 8, 0, side == 0 ? 1 : 3, FactionLook.Compact), at + new Vector3(0f, 0f, z)));
                    line.Add(Put(PlaceholderModels.Unit("deputy", side), at + new Vector3(4.6f, 0f, -0.2f)));
                    line.Add(Put(PlaceholderModels.Unit("deputy", side), at + new Vector3(4.6f, 0f, -1.5f)));
                    line.Add(Put(PlaceholderModels.Unit("marshal", side), at + new Vector3(5.5f, 0f, -0.9f)));
                    line.Add(Put(PlaceholderModels.Building("house", side, FactionLook.Compact), at + new Vector3(3f, 0f, 3.4f)));
                    line.Add(Put(PlaceholderModels.Building("watchtower", side, FactionLook.Compact), at + new Vector3(8f, 0f, 2f)));
                }
                yield return null;
                PlayCamera(cam, new Vector3(10.5f, 0f, 0.8f), 14f);
                TownLookViewTest.Save(cam, wide, "gate");
                PlayCamera(cam, new Vector3(10.5f, 0f, 0.8f), 24f);
                TownLookViewTest.Save(cam, wide, "gate-play");
                foreach (var go in line) Object.DestroyImmediate(go);
                line.Clear();

                // The Outposts' buildings with the Outpost itself in a small camp, both sides; then being built and damaged.
                for (int side = 0; side < 2; side++)
                {
                    var c = new Vector3(side * 12f, 0f, 0f);
                    line.Add(Put(PlaceholderModels.Building("outpost", side, FactionLook.Compact), c + new Vector3(4.5f, 0f, 3f)));
                    for (int i = 0; i < Outposts.Length; i++)
                        line.Add(Put(PlaceholderModels.Building(Outposts[i], side, FactionLook.Compact), c + new Vector3(i % 4 * 2.9f, 0f, i < 4 ? 5.6f : 0f)));
                    line.Add(Put(PlaceholderModels.Unit("deputy", side), c + new Vector3(2.9f, 0f, 2.6f)));
                }
                yield return null;
                PlayCamera(cam, new Vector3(10.5f, 0f, 2.6f), 14f);
                TownLookViewTest.Save(cam, wide, "outposts");
                PlayCamera(cam, new Vector3(10.5f, 0f, 2.6f), 24f);
                TownLookViewTest.Save(cam, wide, "outposts-play");
                foreach (var go in line) Object.DestroyImmediate(go);
                line.Clear();
                var defs = runner.Match.Defs;
                for (int i = 0; i < Outposts.Length; i++)
                    for (int row = 0; row < 3; row++)
                    {
                        int def = DefIndex.Building(defs, Outposts[i]);
                        var bd = defs.buildings[def];
                        var go = Put(PlaceholderModels.Building(Outposts[i], i % 2, FactionLook.Compact), new Vector3(i * 3.2f, 0f, 8f - row * 4f));
                        var view = go.AddComponent<BuildingView>();
                        view.Init(90000 + i, i % 2, def, go.GetComponent<ModelParts>());
                        var b = new Building { Id = 90000 + i, Owner = i % 2, Def = def, Hp = bd.hp, BuildProgress = row == 0 ? bd.buildTicks * 3 / 10 : row == 1 ? bd.buildTicks * 7 / 10 : bd.buildTicks, Complete = row == 2 };
                        view.Apply(b, bd, row == 2 ? bd.hp / 4 : bd.hp, bd.hp, false);
                        line.Add(go);
                    }
                yield return null;
                PlayCamera(cam, new Vector3(11.2f, 0f, 3.6f), 17f);
                TownLookViewTest.Save(cam, wide, "outposts-states");
                foreach (var go in line) if (go != null) Object.DestroyImmediate(go);

                foreach (var skin in FactionLook.All) if (skin != FactionLook.Compact) Page(cam, cell, Few, 0, 0, skin, "skin-" + skin);
                foreach (var skin in FactionLook.All) if (skin != FactionLook.Compact) Page(cam, cell, Outposts, 0, 0, skin, "outposts-skin-" + skin);
                foreach (var race in new[] { "orc", "elf", "glacian", "ancient_elf" })
                {
                    PlaceholderModels.SetRaces(new[] { race, race });
                    Page(cam, cell, Few, 0, 1, FactionLook.Compact, "race-" + race);
                    Page(cam, cell, Outposts, 0, 1, FactionLook.Compact, "outposts-race-" + race);
                }
                PlaceholderModels.SetRaces(null);
                Object.DestroyImmediate(root);
                Object.Destroy(plate);
                rts.enabled = true;

                // Two filled towns on the map, from the game's own camera.
                for (int p = 0; p < 2; p++)
                {
                    TownLookViewTest.FillTown(runner.Match, p, TownOrder);
                    foreach (var b in runner.Match.State.Buildings) if (b.Owner == p && b.Hp > 0) b.Complete = true;
                }
                var views = Object.FindAnyObjectByType<BuildingViews>();
                views.Redraw();
                yield return null;
                for (int p = 0; p < 2; p++)
                {
                    var hall = TownLookViewTest.HallCentre(runner.Match, p);
                    rts.LookAt(hall, 24f);
                    for (int i = 0; i < 6; i++) { TownLookViewTest.Render(main, wide); yield return null; }
                    TownLookViewTest.Save(main, wide, "town-" + p);
                }
                rts.LookAt(TownLookViewTest.HallCentre(runner.Match, 0) + new Vector3(0f, 0f, -1f), 13f);
                for (int i = 0; i < 6; i++) { TownLookViewTest.Render(main, wide); yield return null; }
                TownLookViewTest.Save(main, wide, "town-close");

                // Sites used up, on the map: first bare, then with a camp on each, which must change to its worn look.
                var s = runner.Match.State;
                for (int kind = 0; kind < 2; kind++)
                {
                    int point = -1;
                    for (int i = 0; i < s.Map.ResourcePoints.Length && point < 0; i++)
                        if (s.Map.ResourcePoints[i].Kind == (kind == 0 ? Resource.Gold : Resource.Food) && Gathering.ClaimedBy(s, defs, i) == null && s.Map.ResourcePoints[i].Tier > 0) point = i;
                    if (point < 0) { faults.Add("no free point to use up"); continue; }
                    var pos = s.Map.ResourcePoints[point].Pos;
                    s.Land.PointLeft[point] = 0;
                    string name = kind == 0 ? "spent-gold" : "spent-food";
                    for (int step = 0; step < 2; step++)
                    {
                        runner.DebugFastForward(20);
                        float until = Time.realtimeSinceStartup + 2.5f;
                        rts.LookAt(WorldSpace.TileCenter(pos), 13f);
                        while (Time.realtimeSinceStartup < until) yield return null;
                        TownLookViewTest.Save(main, wide, name + (step == 0 ? "-bare" : "-camp"));
                        if (step == 1) break;
                        int def = DefIndex.Building(defs, kind == 0 ? "mine" : "homestead");
                        var b = new Building { Id = s.NextEntityId++, Owner = 0, Def = def, Origin = pos, Hp = defs.buildings[def].hp, BuildProgress = defs.buildings[def].buildTicks, Complete = true };
                        s.Buildings.Add(b);
                        s.Occupancy.Set(b, defs.buildings[def]);
                        s.Land.PointLeft[point] = 0; // wild food comes back while nobody claims it
                        if (!LandView.Worn(s, defs, b)) faults.Add(name + " does not read as used up");
                    }
                }
                cell.Release(); wide.Release();
                Object.Destroy(cell); Object.Destroy(wide);
            }
            Assert.IsEmpty(faults, string.Join("\n", faults));
        }

        static readonly string[] TownOrder =
        {
            "saloon", "house", "sheriff", "house", "smithy", "apothecary", "market", "depot", "house", "clocktower", "stable", "range",
            "bathhouse", "generator", "livery", "house", "meetinghouse", "teslaworkshop", "powderhouse", "windmill", "watchtower", "house",
        };
    }
}
