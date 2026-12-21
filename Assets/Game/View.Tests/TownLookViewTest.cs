using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;

namespace AgeOfVillages.View.Tests
{
    // Buildings lane: both towns filled with every kind of building (direct state writes) render without errors, and the
    // frame is timed with the full towns on screen. With AOV_TOWN_SHOTS=<folder> it also saves the towns, a lineup of
    // every building model and a close-up of each.
    public class TownLookViewTest
    {
        const int ShotWidth = 1600, ShotHeight = 900;

        [UnitySetUp]
        public IEnumerator WaitForStartup()
        {
            yield return null;
        }

        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_TOWN_SHOTS"); } }

        internal static readonly string[] TownIds =
        {
            "house", "house", "house", "house", "farm", "windmill", "sawmill", "goldmine", "saloon", "generator", "smithy",
            "sheriff", "range", "stable", "teslaworkshop", "market", "watchtower", "gatlingtower", "sharpshootertower",
            "homestead", "lumbercamp", "mine", "depot", "meetinghouse", "outpost",
        };

        internal static readonly string[] LineupIds =
        {
            "townhall", "house", "farm", "windmill", "sawmill", "goldmine", "saloon", "generator", "smithy", "sheriff",
            "range", "stable", "teslaworkshop", "market", "watchtower", "gatlingtower", "sharpshootertower", "outertower",
            "innertower", "homestead", "lumbercamp", "mine", "depot", "meetinghouse", "guardpost", "outpost", "wall", "gate",
        };

        [TearDown]
        public void Unforce()
        {
            FactionLook.ClearForced();
            TownLife.Forced = null;
        }

        internal static readonly string[] SkinLineupIds =
        {
            "townhall", "house", "farm", "windmill", "sawmill", "goldmine", "saloon", "generator", "smithy", "sheriff",
            "range", "stable", "teslaworkshop", "market", "watchtower", "gatlingtower", "sharpshootertower", "outertower",
            "depot", "meetinghouse", "courthouse", "reliquary", "waystation", "boilerhouse",
        };

        [UnityTest]
        public IEnumerator FullTownsRenderAndAreTimed()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var m = runner.Match;
            var bviews = Object.FindAnyObjectByType<BuildingViews>();
            FactionLook.Force(0, FactionLook.Compact);
            FactionLook.Force(1, FactionLook.Saints);
            bviews.Redraw();
            for (int p = 0; p < 2; p++) FillTown(m, p);
            for (int p = 0; p < 2; p++)
            {
                m.State.Players[p].Wood += 5000 * 1000; m.State.Players[p].Gold += 5000 * 1000;
                m.State.Tech.Players[p].HallTier = System.Math.Max(2, m.State.Tech.Players[p].HallTier); // direct test write: the pace opens the wall with the second act
                if (FortSystem.CheckBuy(m.State, m.Defs, p) == FortResult.Ok) runner.Enqueue(new BuyTownWall { Player = p });
            }
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp)
            {
                var f0 = FortSystem.Side(m.State, 0);
                var f1 = FortSystem.Side(m.State, 1);
                if (f0 == null || f1 == null || (f0.Ring.Count > 0 && f0.Raise >= f0.Ring.Count && f1.Ring.Count > 0 && f1.Raise >= f1.Ring.Count)) break;
                runner.DebugFastForward(10);
                yield return null;
            }
            yield return SimWait.Ticks(runner, 4);

            var cam = Camera.main;
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            var rt = new RenderTexture(ShotWidth, ShotHeight, 24);
            var hall0 = HallCentre(m, 0);
            rts.LookAt(hall0, 26f);
            for (int i = 0; i < 20; i++) { Render(cam, rt); yield return null; }

            // The frame with a full town on screen and a full town on the other side, at normal speed: as the setting
            // stands (as the before measurement ran), then at each graphics level.
            int count = 0;
            foreach (var b in m.State.Buildings) if (b.Hp > 0) count++;
            var report = new System.Text.StringBuilder();
            var line = new string[1];
            yield return Time150(cam, rt, m, count, "default", line);
            report.AppendLine(line[0]);
            report.AppendLine("default town life level: " + TownLife.Detail);
            var levels = new[] { GraphicsQuality.Level.High, GraphicsQuality.Level.Medium, GraphicsQuality.Level.Low };
            foreach (var level in levels)
            {
                TownLife.Forced = level;
                GraphicsQuality.Apply(level);
                yield return Time150(cam, rt, m, count, level.ToString(), line);
                report.AppendLine(line[0]);
            }
            // The same with the town's life switched off, to show what it costs (time and garbage).
            var lifeOff = Object.FindAnyObjectByType<TownLife>();
            TownLife.Forced = GraphicsQuality.Level.High;
            lifeOff.enabled = false;
            yield return Time150(cam, rt, m, count, "High, town life off", line);
            report.AppendLine(line[0]);
            lifeOff.enabled = true;
            report.AppendLine("default town life level: " + TownLife.Detail + " (recommended " + GraphicsQuality.Recommended() + ")");
            TownLife.Forced = GraphicsQuality.Level.High;
            GraphicsQuality.Apply(GraphicsQuality.Level.High);
            Debug.Log(report.ToString());
            Assert.Greater(count, 40, "both towns are full");
            for (int i = 0; i < 5; i++) { Render(cam, rt); yield return null; }
            var life = Object.FindAnyObjectByType<TownLife>();
            Assert.IsNotNull(life, "the town's life runs");
            Assert.Greater(life.Guns, 4, "tower guns turn");
            Assert.Greater(life.Swinging, 4, "signs and lanterns swing");

            if (!string.IsNullOrEmpty(Folder))
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(Path.Combine(Folder, "frametime.txt"), report.ToString());
                Save(cam, rt, "town0");
                rts.LookAt(hall0 + new Vector3(0f, 0f, 2f), 14f);
                for (int i = 0; i < 6; i++) { Render(cam, rt); yield return null; }
                Save(cam, rt, "town0-close");
                rts.LookAt(HallCentre(m, 1), 26f);
                for (int i = 0; i < 6; i++) { Render(cam, rt); yield return null; }
                Save(cam, rt, "town1");
                var atmosphere = Object.FindAnyObjectByType<Atmosphere>();
                rts.LookAt(hall0, 20f);
                for (int i = 0; i < 6; i++) { Render(cam, rt); yield return null; }
                if (atmosphere != null) atmosphere.Apply(1f, 1f);
                Save(cam, rt, "town0-sundown");
            }

            // Saints on the right: the Saints town, close.
            rts.LookAt(HallCentre(m, 1) + new Vector3(0f, 0f, 2f), 14f);
            for (int i = 0; i < 6; i++) { Render(cam, rt); yield return null; }
            Save(cam, rt, "skin-saints-town");
            rts.LookAt(hall0 + new Vector3(0f, 0f, 2f), 14f);
            for (int i = 0; i < 6; i++) { Render(cam, rt); yield return null; }
            Save(cam, rt, "skin-compact-town");

            // The Kin and the Dominion in the same towns.
            FactionLook.Force(0, FactionLook.Kin);
            FactionLook.Force(1, FactionLook.Dominion);
            bviews.Redraw();
            yield return SimWait.Ticks(runner, 2);
            Assert.AreEqual(FactionLook.Kin, FactionLook.Of(m.State, 0));
            var hallView = HallView(bviews, m, 0);
            Assert.IsNotNull(hallView);
            Assert.AreEqual(FactionLook.Kin, hallView.Life.Skin, "the hall is drawn in the forced skin");
            Assert.AreNotSame(ViewArt.Require().ModelMaterial, hallView.Parts.Body.GetComponent<MeshRenderer>().sharedMaterial,
                "a faction skin draws on its own material");
            rts.LookAt(hall0 + new Vector3(0f, 0f, 2f), 14f);
            for (int i = 0; i < 6; i++) { Render(cam, rt); yield return null; }
            Save(cam, rt, "skin-kin-town");
            rts.LookAt(HallCentre(m, 1) + new Vector3(0f, 0f, 2f), 14f);
            for (int i = 0; i < 6; i++) { Render(cam, rt); yield return null; }
            Save(cam, rt, "skin-dominion-town");

            // Stages: some buildings going up, some hurt, some badly hurt, one destroyed into rubble.
            FactionLook.Force(0, FactionLook.Compact);
            bviews.Redraw();
            yield return SimWait.Ticks(runner, 2);
            int k = 0;
            Building doomed = null;
            foreach (var b in m.State.Buildings)
            {
                if (b.Owner != 0 || Walls.IsPieceDef(m.State, b.Def)) continue;
                var bd = m.Defs.buildings[b.Def];
                if (bd.id == Placement.TownHallId || bd.laneTier > 0) continue;
                int slot = k++ % 6;
                if (slot == 0) { b.Complete = false; b.BuildProgress = bd.buildTicks / 6; }
                else if (slot == 1) { b.Complete = false; b.BuildProgress = bd.buildTicks / 2; }
                else if (slot == 2) { b.Complete = false; b.BuildProgress = bd.buildTicks * 4 / 5; }
                else if (slot == 3) b.Hp = TownTech.MaxHp(m.State, m.Defs, b) / 2;
                else if (slot == 4) b.Hp = TownTech.MaxHp(m.State, m.Defs, b) / 5;
                else if (doomed == null) doomed = b;
            }
            Assert.IsNotNull(doomed);
            int doomedId = doomed.Id;
            yield return SimWait.Ticks(runner, 2);
            BuildingView burning = null;
            foreach (var v in bviews.Shown) if (v != null && v.Damage == 2) { burning = v; break; }
            Assert.IsNotNull(burning, "a badly hurt building shows its damage");
            for (int i = 0; i < 20; i++) { Render(cam, rt); yield return null; }
            Assert.Greater(life.Flames, 0, "badly hurt buildings burn");
            rts.LookAt(hall0 + new Vector3(0f, 0f, 2f), 14f);
            for (int i = 0; i < 30; i++) { Render(cam, rt); yield return null; }
            Save(cam, rt, "stages-town");
            m.State.Buildings.Remove(doomed);
            m.State.Occupancy.Clear(doomed, m.Defs.buildings[doomed.Def]);
            yield return SimWait.Ticks(runner, 2);
            float until = Time.realtimeSinceStartup + 2.5f;
            while (Time.realtimeSinceStartup < until) { Render(cam, rt); yield return null; }
            Assert.Greater(bviews.Ruins, 0, "a destroyed building leaves rubble");
            Save(cam, rt, "stages-rubble");

            if (!string.IsNullOrEmpty(Folder))
            {
                rts.enabled = false;
                foreach (var skin in FactionLook.All) yield return Lineup(cam, rt, 0, "lineup-" + skin, skin, SkinLineupIds);
                yield return Lineup(cam, rt, 1, "lineup-blue", FactionLook.Compact, SkinLineupIds);
                rts.enabled = true;
            }
            rt.Release();
            Object.Destroy(rt);
        }

        static IEnumerator Time150(Camera cam, RenderTexture rt, Match m, int count, string label, string[] line)
        {
            var times = new List<double>();
            var watch = new Stopwatch();
            using (var gc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame"))
            {
                long allocated = 0; int samples = 0;
                for (int i = 0; i < 150; i++)
                {
                    watch.Restart();
                    Render(cam, rt);
                    yield return null;
                    if (i >= 30)
                    {
                        times.Add(watch.Elapsed.TotalMilliseconds);
                        if (gc.Valid) { allocated += gc.LastValue; samples++; }
                    }
                }
                times.Sort();
                double sum = 0;
                foreach (var t in times) sum += t;
                line[0] = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "town frame ms ({0}): mean {1:0.00}, p95 {2:0.00}, buildings {3}, units {4}, GC bytes/frame {5}",
                    label, sum / times.Count, times[(int)(times.Count * 0.95f)], count, m.State.Units.Count,
                    samples > 0 ? (allocated / samples).ToString() : "n/a");
            }
        }

        static BuildingView HallView(BuildingViews bviews, Match m, int p)
        {
            foreach (var b in m.State.Buildings)
                if (b.Owner == p && m.Defs.buildings[b.Def].id == Placement.TownHallId && bviews.TryGet(b.Id, out var v)) return v;
            return null;
        }

        internal static IEnumerator Lineup(Camera cam, RenderTexture rt, int owner, string name)
        {
            yield return Lineup(cam, rt, owner, name, null, LineupIds);
        }

        // Every building model in rows on a plain plate high above the map, then each one close up.
        internal static IEnumerator Lineup(Camera cam, RenderTexture rt, int owner, string name, string skin, string[] ids)
        {
            var root = new GameObject("Lineup");
            var origin = new Vector3(20f, 40f, 20f);
            var kit = new MeshKit();
            kit.Block(new Vector3(12f, -0.1f, 8f), new Vector3(36f, 0.1f, 30f), Swatch.Adobe, Swatch.Stone);
            var plateMesh = kit.ToMesh("Lineup plate");
            var plate = new GameObject("Plate");
            plate.transform.SetParent(root.transform, false);
            plate.transform.position = origin;
            plate.AddComponent<MeshFilter>().sharedMesh = plateMesh;
            plate.AddComponent<MeshRenderer>().sharedMaterial = ViewArt.Require().ModelMaterial;
            var placed = new List<GameObject>();
            const int perRow = 6;
            for (int i = 0; i < ids.Length; i++)
            {
                var go = skin == null ? PlaceholderModels.Building(ids[i], owner) : PlaceholderModels.Building(ids[i], owner, skin);
                go.transform.SetParent(root.transform, false);
                go.transform.position = origin + new Vector3((i % perRow) * 4.6f, 0f, (i / perRow) * 5f);
                placed.Add(go);
            }
            yield return null;
            Aim(cam, origin + new Vector3(11.5f, 0f, 7.5f), 34f, 50f);
            Save(cam, rt, name);
            var small = new RenderTexture(800, 600, 24);
            for (int i = 0; i < placed.Count; i++)
            {
                var parts = placed[i].GetComponent<ModelParts>();
                float size = Mathf.Max(parts.Height, Mathf.Max(parts.Footprint.x, parts.Footprint.y));
                Aim(cam, placed[i].transform.position + Vector3.up * parts.Height * 0.4f, size * 2.1f + 2f, 35f);
                Save(cam, small, name + "-" + i.ToString("00") + "-" + ids[i]);
            }
            small.Release();
            Object.Destroy(small);
            Object.Destroy(root);
            Object.Destroy(plateMesh);
        }

        // The camera looking down at focus from the south at this pitch and distance.
        internal static void Aim(Camera cam, Vector3 focus, float distance, float pitch)
        {
            var rot = Quaternion.Euler(pitch, 0f, 0f);
            cam.transform.rotation = rot;
            cam.transform.position = focus - rot * Vector3.forward * distance;
        }

        internal static Vector3 HallCentre(Match m, int p)
        {
            var h = m.State.Map.TownHalls[p];
            return new Vector3(h.X + 1.5f, 0f, h.Y + 1.5f);
        }

        // Every kind of building added finished on free ground spiralling out from the hall.
        internal static void FillTown(Match m, int p) { FillTown(m, p, TownIds); }

        internal static void FillTown(Match m, int p, string[] ids)
        {
            var s = m.State; var d = m.Defs;
            var hall = s.Map.TownHalls[p];
            foreach (var id in ids)
            {
                int def = -1;
                for (int i = 0; i < d.buildings.Count; i++) if (d.buildings[i].id == id) { def = i; break; }
                if (def < 0) continue;
                var bd = d.buildings[def];
                if (!FindSpot(m, p, hall, bd, out var origin)) continue;
                var b = new Building { Id = s.NextEntityId++, Owner = p, Def = def, Origin = origin, Hp = bd.hp, BuildProgress = bd.buildTicks, Complete = true };
                s.Buildings.Add(b);
                s.Occupancy.Set(b, bd);
            }
        }

        static bool FindSpot(Match m, int p, TilePos hall, BuildingDef bd, out TilePos origin)
        {
            var s = m.State;
            for (int r = 3; r < 16; r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != r) continue;
                        var o = new TilePos(hall.X + 1 + dx, hall.Y + 1 + dy);
                        if (Free(m, p, o, bd)) { origin = o; return true; }
                    }
            origin = default;
            return false;
        }

        // The site and a one-tile margin round it are open, in the zone, off forest.
        static bool Free(Match m, int p, TilePos o, BuildingDef bd)
        {
            var s = m.State;
            for (int y = o.Y - 1; y <= o.Y + bd.height; y++)
                for (int x = o.X - 1; x <= o.X + bd.width; x++)
                {
                    if (!s.Map.InBounds(x, y)) return false;
                    var t = new TilePos(x, y);
                    if (s.Occupancy.BuildingAt(t) != 0) return false;
                    if (Walls.KindAt(s, x, y) != Walls.None) return false;
                    if (s.Map.At(x, y) == AgeOfVillages.Sim.Terrain.Forest) return false;
                    if (!Placement.InZone(m.State, m.Defs, p, t)) return false;
                }
            return true;
        }

        internal static void Render(Camera cam, RenderTexture rt)
        {
#if UNITY_EDITOR
            // The editor otherwise draws a shader's first frame while it still compiles: round 5's black fight1-a.
            UnityEditor.ShaderUtil.allowAsyncCompilation = false;
#endif
            var old = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = old;
        }

        internal static void Save(Camera cam, RenderTexture rt, string name)
        {
            if (string.IsNullOrEmpty(Folder)) return;
            Render(cam, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
        }
    }
}
