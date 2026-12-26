using System.Collections;
using System.Collections.Generic;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // The build board's looks (owner, 24 Dec: "build out the variants of buildings for the builds"): every look gives the
    // hall, the house and every soldier building an outline of its own, inside the plot and the triangle limits, with no
    // renderer and no material more.
    // With AOV_LOOK_SHOTS=<folder> it saves, always from the same cameras:
    //   sheet-<look>.png  the hall in its three tiers, three houses, every soldier building and some others, close
    //   town-<look>.png   a grown red town on the map at the play camera's height, 1366x768; rival-<look>.png a young blue one
    // AOV_LOOKS=<look,look,none> takes only those ("none": the three peoples without a build).
    public class BoardLooksTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartup() { yield return null; }

        [TearDown]
        public void Reset()
        {
            PlaceholderModels.SetRaces(null);
            Wear(0, null, 1); Wear(1, null, 1);
            TownLife.Forced = null;
            FogOfWar.Force = false; // as FogOffForOtherTests leaves it
        }

        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_LOOK_SHOTS"); } }

        // Look and the people that wear it.
        static readonly string[,] Looks =
        {
            { "ironroofs", "human" }, { "redbarns", "human" }, { "stripedcanvas", "human" },
            { "spikedhides", "orc" }, { "scrapplate", "orc" }, { "hidetents", "orc" },
            { "livingwood", "elf" }, { "silverleaf", "elf" }, { "leafsails", "elf" },
            { "icegate", "glacian" }, { "rimewall", "glacian" }, { "snowdrift", "glacian" },
            { "stormcopper", "ancient_elf" }, { "glassgrid", "ancient_elf" }, { "lanternarch", "ancient_elf" },
            { "kettlesmoke", "hag" }, { "crookedthatch", "hag" }, { "nightstalls", "hag" },
        };

        static readonly string[] Soldiers =
        {
            "sheriff", "range", "stable", "teslaworkshop", "church", "hawkhouse", "wagonworks", "gunworks",
            "foundry", "cartridgeworks", "tonicshop", "skydock", "brawlpit", "riflelodge",
        };

        static readonly string[] Others = { "smithy", "saloon", "homestead", "market", "railstation" };

        static void Wear(int owner, string look, int level) { PlaceholderModels.SetBoardLook(owner, look, level); }

        static Bounds Box(GameObject go) { return go.GetComponent<ModelParts>().Body.GetComponent<MeshFilter>().sharedMesh.bounds; }

        const int Glimpse = 128;

        // The building as the play camera sees it, small.
        static Color32[] See(Camera cam, RenderTexture rt, GameObject go)
        {
            var at = new Vector3(40f, 60f, 40f);
            if (go != null) go.transform.position = at;
            TownLookViewTest.Aim(cam, at + Vector3.up, 7f, 55f);
            TownLookViewTest.Render(cam, rt);
            RenderTexture.active = rt;
            var tex = new Texture2D(Glimpse, Glimpse, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Glimpse, Glimpse), 0, 0);
            RenderTexture.active = null;
            var px = tex.GetPixels32();
            Object.Destroy(tex);
            return px;
        }

        // How much of two glimpses differs, of all that is building in either.
        static float Apart(Color32[] a, Color32[] b, Color32[] ground)
        {
            int building = 0, differ = 0;
            bool Far(Color32 p, Color32 q) { return Mathf.Abs(p.r - q.r) + Mathf.Abs(p.g - q.g) + Mathf.Abs(p.b - q.b) > 60; }
            for (int i = 0; i < a.Length; i++)
            {
                if (!Far(a[i], ground[i]) && !Far(b[i], ground[i])) continue;
                building++;
                if (Far(a[i], b[i])) differ++;
            }
            return differ / (float)Mathf.Max(1, building);
        }

        static int Count(GameObject go, out int renderers, out int materials)
        {
            int tris = 0;
            var mats = new HashSet<Material>();
            var all = go.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var r in all) mats.Add(r.sharedMaterial);
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(false)) tris += (int)(mf.sharedMesh.GetIndexCount(0) / 3);
            renderers = all.Length; materials = mats.Count;
            return tris;
        }

        static bool Chosen(string look)
        {
            var only = System.Environment.GetEnvironmentVariable("AOV_LOOKS");
            return string.IsNullOrEmpty(only) || System.Array.IndexOf(only.Split(','), look) >= 0;
        }

        [UnityTest]
        public IEnumerator EveryLookIsAVariantOfItsOwn()
        {
            FogOfWar.Force = false; // the ground in the pictures
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Paused = true;
            var defs = runner.Match.Defs;
            yield return null;

            var cam = Camera.main;
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            rts.enabled = false;
            var small = new RenderTexture(Glimpse, Glimpse, 24);
            var ground = See(cam, small, null);
            var report = new System.Text.StringBuilder();
            var faults = new List<string>();
            var ids = new List<string> { "townhall", "townhall2", "townhall3", "house" };
            ids.AddRange(Soldiers); ids.AddRange(Others);
            var watch = new System.Diagnostics.Stopwatch();
            foreach (var level in new[] { GraphicsQuality.Level.Low, GraphicsQuality.Level.High })
            {
                TownLife.Forced = level;
                bool low = level == GraphicsQuality.Level.Low;
                foreach (var id in ids)
                {
                    var seen = new Dictionary<string, Color32[]>();
                    for (int l = 0; l < Looks.GetLength(0); l++)
                    {
                        string look = Looks[l, 0], what = level + " " + look + " " + id;
                        if (!Chosen(look)) continue;
                        PlaceholderModels.SetRaces(new[] { Looks[l, 1], Looks[l, 1] });
                        Wear(0, null, 1);
                        var plain = PlaceholderModels.Building(LandView.Look(defs, id), 0, FactionLook.Compact);
                        Wear(0, look, 3);
                        watch.Restart();
                        var go = PlaceholderModels.Building(LandView.Look(defs, id), 0, FactionLook.Compact);
                        double ms = watch.Elapsed.TotalMilliseconds;
                        var parts = go.GetComponent<ModelParts>();
                        var box = Box(go);
                        int tris = Count(go, out int rend, out int mats), had = Count(plain, out int rendHad, out int matsHad);
                        report.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                            "{0,-4} {1,-14} {2,-15} tris {3,5} (plain {4,5})  top {5:0.00} height {6:0.00}  x {7:0.00}..{8:0.00} z {9:0.00}..{10:0.00}  {11:0} ms",
                            level, look, id, tris, had, box.max.y, parts.Height, box.min.x, box.max.x, box.min.z, box.max.z, ms));
                        bool large = parts.Footprint.x >= 3f && parts.Footprint.y >= 3f;
                        int limit = low ? (large ? 3100 : 2100) : large ? 12000 : 8000;
                        if (tris > limit) faults.Add(what + " has " + tris + " triangles, over " + limit);
                        float hx = parts.Footprint.x * 0.5f, hz = parts.Footprint.y * 0.5f;
                        if (box.max.x > hx + 0.3f || -box.min.x > hx + 0.3f || box.max.z > hz + 0.3f || -box.min.z > hz + 0.5f) faults.Add(what + " reaches out of its plot: " + box.min + " " + box.max);
                        if (rend > rendHad) faults.Add(what + " has " + (rend - rendHad) + " renderers more");
                        if (mats > matsHad) faults.Add(what + " has " + (mats - matsHad) + " materials more");
                        // The Brawl Pit is the Orcs' own: no match ever shows it in another people's look.
                        // A people's own version of a building (owner, 26 Dec) is told apart by people, not by faction.
                        if (!low && System.Array.IndexOf(Others, id) < 0 && PeopleNames.Of(defs, id, Looks[l, 1]) == null && (id != "brawlpit" || Looks[l, 1] == "orc"))
                        {
                            go.SetActive(false);
                            seen["plain " + Looks[l, 1]] = See(cam, small, plain);
                            go.SetActive(true); plain.SetActive(false);
                            var glimpse = See(cam, small, go);
                            foreach (var o in seen)
                            {
                                if (o.Key.StartsWith("plain") && o.Key != "plain " + Looks[l, 1]) continue;
                                float apart = Apart(glimpse, o.Value, ground);
                                report.AppendLine("  " + what + " against " + o.Key + ": " + Mathf.RoundToInt(apart * 100f) + "% of it differs");
                                // The plain people without a faction is never on a map, so it may be a little nearer.
                                if (apart < (o.Key.StartsWith("plain") ? 0.18f : 0.25f)) faults.Add(what + " looks too much like " + o.Key + " (" + Mathf.RoundToInt(apart * 100f) + "% differs)");
                            }
                            seen[look] = glimpse;
                        }
                        Object.DestroyImmediate(go); Object.DestroyImmediate(plain);
                    }
                }
                yield return null;
            }
            rts.enabled = true;
            small.Release();
            // A look nobody knows is the plain town.
            PlaceholderModels.SetRaces(null);
            Wear(0, "nosuchlook", 1);
            if (PlaceholderModels.BoardLookOf(0) != null) faults.Add("an unknown look is worn");
            Debug.Log(report.ToString());
            if (!string.IsNullOrEmpty(Folder))
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(Path.Combine(Folder, "triangles.txt"), report + "\n" + string.Join("\n", faults));
                yield return Shots(runner.Match);
            }
            Assert.IsEmpty(faults, string.Join("\n", faults));
        }

        // The town in the pictures: what stands where round the hall, in tiles.
        static readonly object[,] Town =
        {
            { "sheriff", -4.2f, -0.4f }, { "range", -7f, -0.6f }, { "stable", 4.2f, 0.2f }, { "teslaworkshop", 7.4f, 0f },
            { "house", -2.6f, -3.8f }, { "house", 0.2f, -4f }, { "house", 3f, -3.8f }, { "smithy", 5.8f, -3.6f }, { "saloon", -5.4f, -3.8f }, { "wagonworks", -8.2f, -3.8f }, { "homestead", 8.6f, -3.6f },
            { "church", -2.8f, 3.6f }, { "gunworks", 0.2f, 3.8f }, { "hawkhouse", 3f, 3.6f }, { "foundry", 5.8f, 3.4f }, { "cartridgeworks", 8.6f, 3.4f }, { "tonicshop", -5.6f, 3.4f }, { "skydock", -8.4f, 3.2f },
            { "brawlpit", -8.2f, 6.6f }, { "riflelodge", -5.4f, 6.8f }, { "railstation", 0.2f, 7f },
        };

        IEnumerator Shots(Match match)
        {
            var defs = match.Defs;
            var cam = Camera.main;
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            foreach (var v in Object.FindObjectsByType<BuildingView>(FindObjectsSortMode.None)) v.gameObject.SetActive(false);
            var hall = TownLookViewTest.HallCentre(match, 0);
            var kit = new MeshKit();
            for (int i = 0; i < 12; i++) for (int j = 0; j < 8; j++) kit.Block(new Vector3(i * 4f, -0.1f, j * 4f), new Vector3(4f, 0.1f, 4f), Swatch.Dirt, Swatch.Dirt);
            var plate = new GameObject("Plate");
            plate.transform.position = new Vector3(20f, 40f, 20f);
            var plateMesh = kit.ToMesh("Looks plate");
            plate.AddComponent<MeshFilter>().sharedMesh = plateMesh;
            plate.AddComponent<MeshRenderer>().sharedMaterial = ViewArt.Require().ModelMaterial;
            const int cols = 6, w = 380, h = 340;
            var cell = new RenderTexture(w, h, 24) { antiAliasing = 4 };
            var wide = new RenderTexture(1366, 768, 24) { antiAliasing = 4 };
            var ids = new List<string> { "townhall", "townhall2", "townhall3", "house", "house", "house" };
            ids.AddRange(Soldiers); ids.AddRange(Others); ids.Add("watchtower");
            int rows = (ids.Count + cols - 1) / cols;
            var towns = new List<string[]>();
            for (int l = 0; l < Looks.GetLength(0); l++) if (Chosen(Looks[l, 0])) towns.Add(new[] { Looks[l, 0], Looks[l, 1], Looks[l, 0] });
            if (Chosen("none")) foreach (var race in new[] { "human", "orc", "elf" }) towns.Add(new[] { null, race, "none-" + race });
            foreach (var t in towns)
            {
                PlaceholderModels.SetRaces(new[] { t[1], t[1] });
                Wear(0, t[0], 3); Wear(1, t[0], 1);
                rts.enabled = false;
                var sheet = new Texture2D(w * cols, h * rows, TextureFormat.RGB24, false);
                for (int i = 0; i < ids.Count; i++)
                {
                    var go = PlaceholderModels.Building(LandView.Look(defs, ids[i]), i / cols % 2, FactionLook.Compact, i % 3);
                    go.transform.position = new Vector3(40f, 40f, 32f);
                    var parts = go.GetComponent<ModelParts>();
                    float size = Mathf.Max(parts.Height * 0.9f, Mathf.Max(parts.Footprint.x, parts.Footprint.y));
                    TownLookViewTest.Aim(cam, go.transform.position + Vector3.up * parts.Height * 0.36f, size * 1.6f + 1.4f, 42f);
                    TownLookViewTest.Render(cam, cell);
                    RenderTexture.active = cell;
                    sheet.ReadPixels(new Rect(0, 0, w, h), i % cols * w, (rows - 1 - i / cols) * h);
                    RenderTexture.active = null;
                    Object.DestroyImmediate(go);
                }
                File.WriteAllBytes(Path.Combine(Folder, "sheet-" + t[2] + ".png"), sheet.EncodeToPNG());
                Object.Destroy(sheet);
                rts.enabled = true;
                for (int side = 0; side < 2; side++)
                {
                    var town = new GameObject("Town");
                    void Stand(string model, int look, float x, float z)
                    {
                        var go = PlaceholderModels.Building(model, side, FactionLook.Compact, look);
                        go.transform.SetParent(town.transform, false);
                        go.transform.position = WorldGround.On(hall + new Vector3(x, 0f, z));
                        foreach (var ps in go.GetComponent<ModelParts>().Smoke) { ps.Play(); ps.Simulate(3f, true, true); }
                    }
                    Stand(PlaceholderModels.HallModel(side == 0 ? 3 : 1), 0, 0f, 0f);
                    for (int i = 0; i < Town.GetLength(0); i++) Stand(LandView.Look(defs, (string)Town[i, 0]), i % 3, (float)Town[i, 1], (float)Town[i, 2]);
                    rts.LookAt(hall, 18f);
                    for (int i = 0; i < 4; i++) { TownLookViewTest.Render(cam, wide); yield return null; }
                    RenderTexture.active = wide;
                    var shot = new Texture2D(wide.width, wide.height, TextureFormat.RGB24, false);
                    shot.ReadPixels(new Rect(0, 0, wide.width, wide.height), 0, 0);
                    RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(Folder, (side == 0 ? "town-" : "rival-") + t[2] + ".png"), shot.EncodeToPNG());
                    Object.Destroy(shot);
                    Object.DestroyImmediate(town);
                }
            }
            Object.Destroy(plate); Object.Destroy(plateMesh);
            cell.Release(); wide.Release();
        }
    }
}
