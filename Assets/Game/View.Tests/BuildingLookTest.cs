using System.Collections;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // Races round: each people's town has its own building look (proportions, materials, a crown on the roof), built
    // into the one body mesh, so it costs no object, material or draw call; with no races the buildings are the human
    // ones from before. Each people's town must also read apart by its outline alone: an elf hall stands at least 1.3
    // times as tall as the human one, a glacian building is wider (its walls slope out, its snow overhangs), and every
    // people's house differs from every other's by 0.15 or more on some side of its bounds.
    // With AOV_TOWN_SHOTS=<folder> it also saves a lineup of every building for each people
    // (lineup-race-<id>.png and a close-up of each), through TownLookViewTest's lineup.
    public class BuildingLookTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [TearDown]
        public void HumansAgain()
        {
            PlaceholderModels.SetRaces(null);
            FactionLook.ClearForced();
            TownLife.Forced = null;
        }

        static readonly string[] Races = { "orc", "elf", "glacian", "ancient_elf", "hag" };
        static readonly string[] Kinds = { "townhall", "house", "smithy", "watchtower", "farm" };

        struct Look
        {
            public Mesh Body;
            public Bounds Bounds;
            public int BodyVerts, Verts, Renderers, Materials;
            public float Height;
            public Vector2 Footprint;
        }

        // What a building is made of: its body mesh, how many renderers (draw calls) and how many different materials.
        static Look Measure(GameObject go)
        {
            var parts = go.GetComponent<ModelParts>();
            var look = new Look { Height = parts.Height, Footprint = parts.Footprint };
            look.Body = parts.Body.GetComponent<MeshFilter>().sharedMesh;
            look.Bounds = look.Body.bounds;
            look.BodyVerts = look.Body.vertexCount;
            var mats = new HashSet<Material>();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                look.Renderers++;
                if (r.sharedMaterial != null) mats.Add(r.sharedMaterial);
            }
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh != null) look.Verts += mf.sharedMesh.vertexCount;
            look.Materials = mats.Count;
            Object.Destroy(go);
            return look;
        }

        static Look Skinned(string id, int owner) { return Measure(PlaceholderModels.Building(id, owner, FactionLook.Compact)); }

        // The furthest any one side of the two boxes lies apart.
        static float BoxGap(Bounds a, Bounds b)
        {
            var lo = a.min - b.min; var hi = a.max - b.max;
            return Mathf.Max(Mathf.Max(Mathf.Abs(lo.x), Mathf.Abs(lo.y), Mathf.Abs(lo.z)), Mathf.Max(Mathf.Abs(hi.x), Mathf.Abs(hi.y), Mathf.Abs(hi.z)));
        }

        static bool SameBox(Bounds a, Bounds b)
        {
            return (a.min - b.min).sqrMagnitude < 1e-8f && (a.max - b.max).sqrMagnitude < 1e-8f;
        }

        [UnityTest]
        public IEnumerator EachRaceHasItsOwnBuildings()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Paused = true;
            yield return null;

            // The plain models: a people's dressing is counted on them (the close-up ones turn every box into boards).
            TownLife.Forced = GraphicsQuality.Level.Low;
            yield return null;

            // No races: the human town, and it is the very mesh an all-human match draws.
            PlaceholderModels.SetRaces(null);
            var human = new Look[Kinds.Length];
            var plain = new Look[Kinds.Length];
            for (int k = 0; k < Kinds.Length; k++)
            {
                human[k] = Skinned(Kinds[k], 0);
                plain[k] = Measure(PlaceholderModels.Building(Kinds[k], 0));
            }
            PlaceholderModels.SetRaces(new[] { "human", "human" });
            for (int k = 0; k < Kinds.Length; k++)
            {
                var again = Skinned(Kinds[k], 0);
                Assert.AreSame(human[k].Body, again.Body, Kinds[k] + ": a human side draws the same cached mesh as a match with no races");
                Assert.AreSame(plain[k].Body, Measure(PlaceholderModels.Building(Kinds[k], 0)).Body, Kinds[k] + ": so does the unskinned model (placement ghost)");
            }
            yield return null;

            var houses = new Dictionary<string, Bounds> { { "human", human[1].Bounds } };
            foreach (var race in Races)
            {
                // Side 0 is this people, side 1 stays human: a look follows the owner, not the viewer.
                PlaceholderModels.SetRaces(new[] { race, "human" });
                Assert.AreEqual(race, PlaceholderModels.BuildingRace(0));
                Assert.AreEqual("", PlaceholderModels.BuildingRace(1));
                for (int k = 0; k < Kinds.Length; k++)
                {
                    string what = race + " " + Kinds[k];
                    var look = Skinned(Kinds[k], 0);
                    var h = human[k];
                    Assert.AreNotSame(h.Body, look.Body, what + ": its own mesh");
                    Assert.IsFalse(SameBox(h.Bounds, look.Bounds), what + ": a different shape from the human one (" + h.Bounds + " / " + look.Bounds + ")");
                    Assert.Greater(look.BodyVerts, h.BodyVerts, what + ": carries its crown");
                    Assert.Less(look.BodyVerts, h.BodyVerts + 600, what + ": the people's dressing is a few boxes and blobs, not a new model");
                    if (Kinds[k] == "house") houses[race] = look.Bounds;
                    Assert.AreEqual(h.Renderers, look.Renderers, what + ": no renderer (draw call) added");
                    Assert.AreEqual(h.Materials, look.Materials, what + ": no material added");
                    Assert.AreEqual(h.Footprint, look.Footprint, what + ": the same footprint");
                    if (Kinds[k] == "townhall" || Kinds[k] == "house")
                    {
                        if (race == "orc")
                        {
                            Assert.Greater(look.Bounds.size.x, h.Bounds.size.x, what + ": wider");
                            Assert.Less(look.Height, h.Height * 0.95f, what + ": squatter");
                        }
                        if (race == "elf")
                        {
                            Assert.Less(look.Bounds.size.x, h.Bounds.size.x, what + ": slimmer");
                            Assert.Greater(look.Bounds.max.y, h.Bounds.max.y, what + ": taller");
                            if (Kinds[k] == "townhall")
                                Assert.GreaterOrEqual(look.Bounds.size.y, h.Bounds.size.y * 1.3f, what + ": its spire carries it at least 1.3 times as high as the human hall");
                        }
                        if (race == "glacian")
                        {
                            // The body mesh is not readable once uploaded, so the eaves are judged by its bounds.
                            Assert.Greater(look.Bounds.size.x, h.Bounds.size.x + 0.05f, what + ": wider, by its sloped walls and overhanging snow");
                            Assert.Greater(look.Bounds.max.y, h.Bounds.max.y, what + ": its ice shards stand over the human roof");
                        }
                    }
                    // The same model for the same side comes from the cache.
                    Assert.AreSame(look.Body, Skinned(Kinds[k], 0).Body, what + ": built once");
                }
                // The human side next to it has the human shape (side 1's roof is blue, so compare shape, not mesh).
                var other = Measure(PlaceholderModels.Building("house", 1, FactionLook.Compact));
                Assert.AreEqual(human[1].BodyVerts, other.BodyVerts, race + ": the human side beside it keeps the human house");
                Assert.IsTrue(SameBox(human[1].Bounds, other.Bounds), race + ": the human side beside it keeps the human house's shape");
                // Wall pieces must still meet edge to edge.
                PlaceholderModels.SetRaces(null);
                var wall = Measure(PlaceholderModels.Building("wall", 0));
                PlaceholderModels.SetRaces(new[] { race, "human" });
                var raceWall = Measure(PlaceholderModels.Building("wall", 0));
                Assert.IsTrue(SameBox(wall.Bounds, raceWall.Bounds), race + ": a wall piece keeps the shared shape");
                Assert.AreEqual(wall.BodyVerts, raceWall.BodyVerts, race + ": a wall piece keeps the shared shape");
                yield return null;
            }

            // Every people's house has its own outline: no two alike within 0.15 on every side.
            var peoples = new List<string>(houses.Keys);
            Assert.AreEqual(Races.Length + 1, peoples.Count, "a house measured for each people");
            for (int m = 0; m < peoples.Count; m++)
                for (int n = m + 1; n < peoples.Count; n++)
                    Assert.GreaterOrEqual(BoxGap(houses[peoples[m]], houses[peoples[n]]), 0.15f,
                        peoples[m] + " and " + peoples[n] + " houses differ in outline (" + houses[peoples[m]] + " / " + houses[peoples[n]] + ")");

            // A faction skin still applies on top (its own shapes take the people's look too), and clearing the races
            // brings the human town back.
            PlaceholderModels.SetRaces(new[] { "orc", "elf" });
            foreach (var skin in FactionLook.All)
            {
                var a = Measure(PlaceholderModels.Building("house", 0, skin));
                var b = Measure(PlaceholderModels.Building("house", 1, skin));
                Assert.IsFalse(SameBox(a.Bounds, b.Bounds), skin + ": an orc and an elf house differ in this skin too");
            }
            PlaceholderModels.SetRaces(null);
            for (int k = 0; k < Kinds.Length; k++)
            {
                var back = Skinned(Kinds[k], 0);
                Assert.AreSame(human[k].Body, back.Body, Kinds[k] + ": with no races the building is the human one again");
                Assert.AreEqual(human[k].Height, back.Height, 0.0001f);
            }

            // The match's own buildings follow the races told to the models: redraw the towns as orcs against elves.
            var bviews = Object.FindAnyObjectByType<BuildingViews>();
            var s = runner.Match.State;
            var before = new Dictionary<int, Bounds>();
            foreach (var b in s.Buildings)
                if (b.Hp > 0 && runner.Match.Defs.buildings[b.Def].id == "townhall" && bviews.TryGet(b.Id, out var v))
                    before[b.Id] = v.Parts.Body.GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.Greater(before.Count, 0, "the match has town halls on screen");
            PlaceholderModels.SetRaces(new[] { "orc", "elf" });
            bviews.Redraw();
            yield return null;
            foreach (var kv in before)
            {
                Assert.IsTrue(bviews.TryGet(kv.Key, out var v), "the hall is drawn again");
                Assert.IsFalse(SameBox(kv.Value, v.Parts.Body.GetComponent<MeshFilter>().sharedMesh.bounds), "a hall of side " + v.Owner + " took its people's shape");
            }

            if (!string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("AOV_TOWN_SHOTS")))
            {
                var camGo = new GameObject("Look camera");
                var cam = camGo.AddComponent<Camera>();
                cam.CopyFrom(Camera.main);
                cam.enabled = false;
                var rt = new RenderTexture(1600, 900, 24);
                foreach (var race in new[] { "human", "orc", "elf", "glacian", "hag" })
                {
                    PlaceholderModels.SetRaces(new[] { race, race });
                    yield return TownLookViewTest.Lineup(cam, rt, 0, "lineup-race-" + race, FactionLook.Compact, TownLookViewTest.LineupIds);
                }
                PlaceholderModels.SetRaces(new[] { "orc", "elf" });
                yield return TownLookViewTest.Lineup(cam, rt, 1, "lineup-race-elf-blue", FactionLook.Compact, TownLookViewTest.LineupIds);
                rt.Release();
                Object.Destroy(rt);
                Object.Destroy(camGo);
            }
        }
    }
}
