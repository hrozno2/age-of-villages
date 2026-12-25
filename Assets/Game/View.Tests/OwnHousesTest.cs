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
    // What a player must know at one glance: the core game's own houses, the words on the signs, the gold and food sites
    // clicked first in every match, and the flag where soldiers start.
    // With AOV_OWN_SHOTS=<folder> it saves, always from the same cameras:
    //   houses-*.png, close-*.png, levels.png, signs.png   the six houses beside the models they borrowed, and signs
    //   sites-*.png                                        the start's gold and food: each graphics level, built on, unseen, in snow
    //   flag-*.png                                         the flag in each logo, and waving
    public class OwnHousesTest
    {
        [UnitySetUp] public IEnumerator WaitForStartup() { yield return null; }
        [SetUp] public void AsInTheApp() { MatchWiring.OldGame = false; }

        [TearDown]
        public void PutBack()
        {
            MatchWiring.OldGame = true;
            FogOfWar.Force = false; // as FogOffForOtherTests leaves it
            TownLife.Forced = null;
            GraphicsQuality.Apply(GraphicsQuality.Level.High);
            PlaceholderModels.SetRaces(null);
            for (int side = 0; side < 2; side++) PlaceholderModels.SetBoardLook(side, null, 1);
        }

        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_OWN_SHOTS"); } }

        // Each house, the model its building borrowed before, and its people with one of their looks.
        static readonly string[,] Own =
        {
            { "brawlpit", "sheriff", "orc", "spikedhides" }, { "riflelodge", "range", "elf", "silverleaf" }, { "conjurer", "docsoffice", "human", "ironroofs" },
            { "railstation", "freightdepot", "human", "ironroofs" }, { "university", "ledgerhouse", "human", "redbarns" }, { "monastery", "meetinghouse", "human", "redbarns" },
        };

        [Test]
        public void NoTwoBuildingsOfTheCoreGameWearTheSameHouse()
        {
            var d = DefsLoader.Load();
            var rules = d.houseRules.stream;
            var ids = new HashSet<string>(rules.buildings);
            foreach (var k in rules.kinds) if (k.building != null && !string.IsNullOrEmpty(k.building.id)) ids.Add(k.building.id);
            foreach (var w in rules.workshops) if (w.building != null && !string.IsNullOrEmpty(w.building.id)) ids.Add(w.building.id);
            foreach (var p in rules.places.list) if (p.building != null && !string.IsNullOrEmpty(p.building.id)) ids.Add(p.building.id);
            Assert.Greater(ids.Count, 30);
            var twins = ids.GroupBy(id => LandView.Look(d, id)).Where(g => g.Count() > 1).Select(g => g.Key + ": " + string.Join(", ", g));
            Assert.IsEmpty(twins, string.Join("; ", twins));
        }

        // Ten steps of a third of the way round and a little stood on three places, so a site looked nearly empty (24 Dec).
        [Test]
        public void TheHeapsRoundASiteStandOnPlacesOfTheirOwn()
        {
            for (int x = 0; x < 60; x++)
                for (int i = 0; i < LandView.Heaps; i++)
                    for (int k = 0; k < i; k++) Assert.Greater((LandView.Spot(new TilePos(x, x * 7 % 60), i) - LandView.Spot(new TilePos(x, x * 7 % 60), k)).magnitude, 0.75f, i + " and " + k + " of the site at " + x);
        }

        [Test]
        public void EveryLogoAPlayerCanChooseIsPaintedOnTheFlag()
        {
            string Mark(string logo) { return string.Concat(WarTowns.Emblem(logo).Select(c => (char)c.a)); }
            Assert.AreEqual(Banners.Logos.Length + 1, Banners.Logos.Append("a logo nobody drew").Select(Mark).Distinct().Count());
        }

        // The thicket goes when somebody builds in it: in the fog that would tell where the enemy is building.
        [UnityTest]
        public IEnumerator ASiteOutOfSightStaysAsLastSeen()
        {
            yield return MatchScene.Load(MapLayout.Badlands); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var m = runner.Match; int foe = 1 - runner.HumanPlayer;
            TilePos site = default;
            Mesh Drawn() { return runner.GetComponentsInChildren<MeshFilter>().Where(f => f.name == "Veins and berries").OrderBy(f => (f.sharedMesh.bounds.center - WorldSpace.TileCenter(site)).sqrMagnitude).First().sharedMesh; }
            FogOfWar.Force = true;
            yield return SimFrames(runner, 5);
            // One where the rival has not begun already: it builds at its own first thing.
            site = m.State.Map.ResourcePoints.First(p => p.Kind == Resource.Food && m.State.Occupancy.BuildingAt(p.Pos) == 0 && !FogOfWar.SeesAny(new TilePos(p.Pos.X - 1, p.Pos.Y - 1), 3, 3)).Pos;
            var seen = Drawn();
            BuildAt(m, foe, "homestead", site);
            yield return new WaitForSecondsRealtime(1.5f); // the sites are looked over once a second
            Assert.AreSame(seen, Drawn(), "out of sight");
            FogOfWar.Force = false;
            yield return SimFrames(runner, 5);
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.AreNotSame(seen, Drawn(), "in sight");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator PicturesOfTheHousesAndSigns()
        {
            if (string.IsNullOrEmpty(Folder)) Assert.Ignore("only with AOV_OWN_SHOTS");
            yield return MatchScene.Load(MapLayout.Badlands); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Paused = true;
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            Object.FindAnyObjectByType<UnitViews>().enabled = false;
            foreach (var v in Object.FindObjectsByType<UnitView>(FindObjectsSortMode.None)) v.gameObject.SetActive(false);
            foreach (var v in Object.FindObjectsByType<HeroBars>(FindObjectsSortMode.None)) v.gameObject.SetActive(false);
            foreach (var v in Object.FindObjectsByType<BuildingView>(FindObjectsSortMode.None)) v.gameObject.SetActive(false);
            var hall = TownLookViewTest.HallCentre(runner.Match, 0);
            GameObject House(int i, bool now, int side)
            {
                PlaceholderModels.SetRaces(new[] { Own[i, 2], Own[i, 2] });
                return PlaceholderModels.Building(Own[i, now ? 0 : 1], side, FactionLook.Compact);
            }
            foreach (bool now in new[] { false, true })
                for (int side = 0; side < 2; side++)
                {
                    // Red and plain, then blue in a look of its people, grown.
                    var town = new GameObject("Town");
                    for (int i = 0; i < Own.GetLength(0); i++)
                    {
                        PlaceholderModels.SetBoardLook(1, Own[i, 3], 3);
                        var go = House(i, now, side);
                        go.transform.SetParent(town.transform, false);
                        go.transform.position = WorldGround.On(hall + new Vector3(i * 4.3f - 12.75f, 0f, -0.6f));
                    }
                    foreach (int height in new[] { 18, 24 })
                    {
                        rts.LookAt(hall + new Vector3(-2f, 0f, -0.6f), height);
                        for (int f = 0; f < 6; f++) yield return null;
                        Shoot("houses-" + (now ? "new-" : "old-") + (side == 0 ? "plain-" : "look-") + height);
                    }
                    Object.DestroyImmediate(town);
                }
            rts.enabled = false;
            for (int half = 0; half < 2; half++)
                Sheet("close-" + half, 3, 2, 455, 384, i =>
                {
                    PlaceholderModels.SetBoardLook(0, Own[half * 3 + i % 3, 3], 2);
                    return House(half * 3 + i % 3, i / 3 == 1, 0);
                });
            PlaceholderModels.SetRaces(null);
            for (int side = 0; side < 2; side++) PlaceholderModels.SetBoardLook(side, null, 1);
            Sheet("signs", 2, 2, 683, 384, i => PlaceholderModels.Building(new[] { "stable", "livery", "heroshop", "market" }[i], 0, FactionLook.Compact));
            var grown = new[] { "brawlpit", "riflelodge", "monastery" };
            var looks = new[] { "spikedhides", "scrapplate", "hidetents", "livingwood", "silverleaf", "leafsails", "ironroofs", "redbarns", "stripedcanvas" };
            Sheet("levels", 9, 3, 300, 300, i =>
            {
                int c = i % 9;
                PlaceholderModels.SetRaces(new[] { c < 3 ? "orc" : c < 6 ? "elf" : "human", "human" });
                PlaceholderModels.SetBoardLook(0, looks[c], 1 + i / 9);
                return PlaceholderModels.Building(grown[c / 3], 0, FactionLook.Compact);
            });
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator PicturesOfTheSites()
        {
            if (string.IsNullOrEmpty(Folder)) Assert.Ignore("only with AOV_OWN_SHOTS");
            var report = new System.Text.StringBuilder();
            foreach (var map in new[] { MapLayout.Badlands, MapLayout.LongwinterHollow })
                foreach (var level in map == MapLayout.Badlands ? new[] { GraphicsQuality.Level.Low, GraphicsQuality.Level.High, GraphicsQuality.Level.Medium } : new[] { GraphicsQuality.Level.Medium })
                {
                    TownLife.Forced = level;
                    yield return MatchScene.Load(map); yield return SimWait.SceneStarted();
                    GraphicsQuality.Apply(level);
                    var runner = Object.FindAnyObjectByType<MatchRunner>();
                    runner.Restart();
                    yield return SimWait.Ticks(runner);
                    runner.Paused = true;
                    var m = runner.Match; var s = m.State;
                    var rts = Object.FindAnyObjectByType<RtsCamera>();
                    var home = TownLookViewTest.HallCentre(m, runner.HumanPlayer);
                    string name = "sites-" + map + "-" + level + "-";
                    IEnumerator At(Vector3 at, float height, string what)
                    {
                        rts.LookAt(at, height);
                        for (int f = 0; f < 8; f++) yield return null;
                        Shoot(name + what);
                    }
                    int gold = Site(s, home, Resource.Gold), food = Site(s, home, Resource.Food);
                    Vector3 goldAt = WorldSpace.TileCenter(s.Map.ResourcePoints[gold].Pos), foodAt = WorldSpace.TileCenter(s.Map.ResourcePoints[food].Pos);
                    yield return At(home, 24f, "start");
                    yield return At(goldAt, 24f, "gold-far");
                    yield return At(foodAt, 24f, "food-far");
                    yield return At(goldAt, 12f, "gold");
                    yield return At(foodAt, 12f, "food");
                    foreach (bool ore in new[] { true, false })
                    {
                        var kit = new MeshKit { Fine = level != GraphicsQuality.Level.Low }; var rock = new RockMesh();
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        if (ore) PlaceholderModels.OreOutcrop(rock, goldAt, 1); else PlaceholderModels.BerryThicket(kit, foodAt, 1);
                        for (int k = 0; k < LandView.Heaps; k++)
                            if (ore) PlaceholderModels.OreBoulder(rock, LandView.Spot(s.Map.ResourcePoints[gold].Pos, k), 1f, k); else PlaceholderModels.BerryBush(kit, LandView.Spot(s.Map.ResourcePoints[food].Pos, k), 1f, k);
                        var made = ore ? rock.ToMesh("Timed") : kit.ToMesh("Timed");
                        report.AppendLine(name + (ore ? " a gold" : " a food") + " site takes " + watch.Elapsed.TotalMilliseconds.ToString("0.00") + " ms to make");
                        Object.Destroy(made);
                    }
                    foreach (var f in runner.GetComponentsInChildren<MeshFilter>())
                        if (f.name == "Veins and berries") report.AppendLine(name + " " + f.sharedMesh.bounds.center.ToString("0") + " " + f.sharedMesh.GetIndexCount(0) / 3 + " triangles, " + f.GetComponent<MeshRenderer>().sharedMaterials.Length + " material " + f.GetComponent<MeshRenderer>().sharedMaterial.name);
                    if (level != GraphicsQuality.Level.Medium || map != MapLayout.Badlands) continue;
                    int far = Site(s, TownLookViewTest.HallCentre(m, 1 - runner.HumanPlayer), Resource.Gold), farFood = Site(s, TownLookViewTest.HallCentre(m, 1 - runner.HumanPlayer), Resource.Food);
                    FogOfWar.Force = true;
                    yield return SimFrames(runner, 5);
                    yield return At(WorldSpace.TileCenter(s.Map.ResourcePoints[far].Pos), 24f, "unseen-gold");
                    yield return At(WorldSpace.TileCenter(s.Map.ResourcePoints[farFood].Pos), 24f, "unseen-food");
                    FogOfWar.Force = false;
                    yield return SimFrames(runner, 5);
                    BuildAt(m, 0, "mine", s.Map.ResourcePoints[gold].Pos); BuildAt(m, 0, "homestead", s.Map.ResourcePoints[food].Pos);
                    yield return SimFrames(runner, 20);
                    yield return At(goldAt, 18f, "gold-mine");
                    yield return At(foodAt, 18f, "food-homestead");
                }
            File.WriteAllText(Path.Combine(Folder, "sites.txt"), report.ToString());
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheFlagWhereSoldiersStartCarriesTheChosenLogo()
        {
            yield return MatchScene.Load(MapLayout.Badlands); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var won = new Vector3[2];
            for (int side = 0; side < 2; side++)
            {
                var tower = s.Buildings.First(b => b.Owner == 1 - side && b.Lane == side && d.buildings[b.Def].laneTier == 1);
                won[side] = WorldSpace.FootprintCenter(s.Buildings.First(b => b.Owner == side && b.Lane == side && d.buildings[b.Def].laneTier == 2).Origin, 2, 2);
                tower.Hp = 0;
            }
            yield return SimWait.Ticks(runner, 95);
            runner.Paused = true;
            string[] Shown() { return runner.GetComponentsInChildren<MeshRenderer>().Where(r => r.name == "Spot flag").Select(r => r.sharedMaterial.GetTexture("_LeafMap").name).ToArray(); }
            CollectionAssert.AreEqual(new[] { "Spot flag ", "Spot flag " }, Shown(), "a flag at each start, plain in a match without logos");
            Banners.Set(0, "Mine", FactionArt.Cactus, "Theirs", FactionArt.Kin);
            yield return null; yield return null;
            CollectionAssert.AreEqual(new[] { "Spot flag " + FactionArt.Cactus, "Spot flag " + FactionArt.Kin }, Shown(), "each in its own side's logo");
            if (string.IsNullOrEmpty(Folder)) yield break;
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            rts.LookAt(won[me], 12f);
            runner.Paused = false; // paused, it stands still
            for (int i = 0; i < 4; i++) { yield return new WaitForSeconds(0.4f); Shoot("flag-waves-" + i); }
            runner.Paused = true;
            for (int l = 0; l < Banners.Logos.Length; l++)
            {
                Banners.Set(me, "Mine", Banners.Logos[l], "Theirs", Banners.Logos[(l + 1) % Banners.Logos.Length]);
                for (int side = 0; side < 2; side++)
                {
                    if (side == 1 && l > 0) continue;
                    foreach (int height in l == 0 ? new[] { 12, 18, 24 } : new[] { 12 })
                    {
                        rts.LookAt(won[side], height);
                        for (int f = 0; f < 6; f++) yield return null;
                        Shoot("flag-" + Banners.Logos[(l + (side == me ? 0 : 1)) % Banners.Logos.Length] + "-" + (side == 0 ? "red-" : "blue-") + height);
                    }
                }
            }
        }

        static IEnumerator SimFrames(MatchRunner runner, int ticks)
        {
            runner.Paused = false;
            yield return SimWait.Ticks(runner, ticks);
            runner.Paused = true;
        }

        static int Site(MatchState s, Vector3 near, Resource kind)
        {
            int best = -1; float least = float.MaxValue;
            for (int i = 0; i < s.Map.ResourcePoints.Length; i++)
            {
                float far = (WorldSpace.TileCenter(s.Map.ResourcePoints[i].Pos) - near).sqrMagnitude;
                if (s.Map.ResourcePoints[i].Kind == kind && far < least) { least = far; best = i; }
            }
            return best;
        }

        static void BuildAt(Match m, int owner, string id, TilePos site)
        {
            var s = m.State; int def = DefIndex.Building(m.Defs, id); var bd = m.Defs.buildings[def];
            var b = new Building { Id = s.NextEntityId++, Owner = owner, Def = def, Origin = new TilePos(site.X - bd.width / 2, site.Y - bd.height / 2), Hp = bd.hp, BuildProgress = bd.buildTicks, Complete = true };
            s.Buildings.Add(b);
            s.Occupancy.Set(b, bd);
        }

        // The game's own camera, as the player's screen shows it.
        static void Shoot(string name)
        {
            var rt = new RenderTexture(1366, 768, 24);
            TownLookViewTest.Render(Camera.main, rt);
            var t = new Texture2D(1366, 768, TextureFormat.RGB24, false);
            Read(rt, t, 0, 0);
            Write(t, name);
            rt.Release(); Object.Destroy(rt);
        }

        static void Sheet(string name, int cols, int rows, int w, int h, System.Func<int, GameObject> make)
        {
            var cam = Camera.main;
            var rt = new RenderTexture(w, h, 24) { antiAliasing = 4 };
            var sheet = new Texture2D(w * cols, h * rows, TextureFormat.RGB24, false);
            var kit = new MeshKit();
            for (int i = 0; i < 100; i++) kit.Block(new Vector3(i % 10 * 4f, -0.1f, i / 10 * 4f), new Vector3(4f, 0.1f, 4f), Swatch.Dirt, Swatch.Dirt);
            var plate = new GameObject("Plate");
            plate.transform.position = new Vector3(20f, 40f, 20f);
            plate.AddComponent<MeshFilter>().sharedMesh = kit.ToMesh("Own houses plate");
            plate.AddComponent<MeshRenderer>().sharedMaterial = ViewArt.Require().ModelMaterial;
            for (int i = 0; i < cols * rows; i++)
            {
                var go = make(i);
                go.transform.position = new Vector3(38f, 40f, 32f);
                var parts = go.GetComponent<ModelParts>();
                float size = Mathf.Max(parts.Height * 0.9f, Mathf.Max(parts.Footprint.x, parts.Footprint.y));
                TownLookViewTest.Aim(cam, go.transform.position + Vector3.up * parts.Height * 0.36f, size * 1.6f + 1.4f, 42f);
                TownLookViewTest.Render(cam, rt);
                Read(rt, sheet, i % cols * w, (rows - 1 - i / cols) * h);
                Object.DestroyImmediate(go);
            }
            Write(sheet, name);
            Object.Destroy(plate.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(plate);
            rt.Release(); Object.Destroy(rt);
        }

        static void Read(RenderTexture rt, Texture2D into, int x, int y)
        {
            RenderTexture.active = rt;
            into.ReadPixels(new Rect(0, 0, rt.width, rt.height), x, y);
            RenderTexture.active = null;
        }

        static void Write(Texture2D t, string name)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), t.EncodeToPNG());
            Object.Destroy(t);
        }
    }
}
