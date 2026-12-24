using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // Art direction: every soldier, worker, beast and hero in pictures, and held to its triangle limit. With
    // AOV_UNIT_SHEETS=<folder> it saves what a reviewer looks at (AOV_SHOT_TAG prefixes the names):
    //   soldiers.png  each soldier and the builder: red, blue, red from behind
    //   peoples.png   the same as elf, orc, glacian and Ancient Elf
    //   wild.png      camp creatures and the boss; the supply wagon, a hauler with each load
    //   heroes.png    the eight: red, blue, red from behind; riding.png the eight in the saddle, with a bottle or fresh powder
    //   play.png      both sides in a crowd with two heroes each, from the match camera's home height; near.png closer
    //   motion.png    strides and blows, 0.1 s apart; fight-a to d.png three moments of a fight, and from close by
    //   triangles.txt triangles per figure
    public class UnitSheetTest
    {
        static readonly string[] Soldiers = { "deputy", "gunslinger", "rider", "sparker", "builder" };
        static readonly string[] Heroes = { "marshal", "preacher", "tinkerer", "prospector", "outlaw", "wrangler", "sapper", "sawbones" };
        static readonly string[] Wild = { "coyote", "grizzly", "lanterneye", "mudjaw", "hollowback", "thunderbird" };

        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_UNIT_SHEETS"); } }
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

        static long Triangles(GameObject go)
        {
            var parts = go.GetComponent<ModelParts>();
            long n = 0;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true)) // the whole body is there once; the skin is the same triangles
                if (mf.name != "Marker" && mf.sharedMesh != null) n += mf.sharedMesh.GetIndexCount(0) / 3;
            return n;
        }

        [UnityTest]
        public IEnumerator EveryFigureKeepsToItsTriangleLimitAndIsDrawn()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Paused = true;
            yield return null;
            FigureStyle.LevelOverride = GraphicsQuality.Level.High;
            var text = new StringBuilder();
            var over = new StringBuilder();
            foreach (var id in Soldiers) Count(id, 0, id == "rider" ? 5000 : 3200, text, over); // a rider is a person and a horse
            // Rounded on High (Low keeps the old shapes); measured with 300 of them in UnitLookTest's creature run.
            foreach (var id in Wild) Count(id, Camps.Neutral, id == "thunderbird" || id == "hollowback" ? 5000 : 4500, text, over);
            // The core game's great monsters stand three men high, and there is only ever one of them.
            Count("redghost", Camps.Neutral, 14500, text, over);
            Count("flyer", Camps.Neutral, 6000, text, over);
            foreach (var id in Heroes) Count(id, 0, 5600, text, over);
            // A hero in the saddle is a hero and a horse; and every people's heads fit the same limits.
            foreach (var id in Heroes) Count(PlaceholderModels.Mounted(id), 0, 8200, text, over);
            foreach (var race in new[] { "elf", "orc", "glacian", "ancient_elf" })
            {
                PlaceholderModels.SetRaces(new[] { race, race });
                text.Append("-- ").Append(race).Append('\n');
                foreach (var id in Soldiers) Count(id, 0, id == "rider" ? 5000 : 3200, text, over); // a rider is a person and a horse
                foreach (var id in Heroes) Count(id, 0, 5600, text, over);
            }
            PlaceholderModels.SetRaces(null);
            if (!string.IsNullOrEmpty(Folder))
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(Path.Combine(Folder, Tag + "triangles.txt"), text.ToString());
                yield return Sheets(runner);
            }
            Assert.IsEmpty(over.ToString(), "figures over their triangle limit");
            runner.Paused = false;
            LogAssert.NoUnexpectedReceived();
        }

        // The Tombstone Flyer is built and moves like no other figure (its front legs are wings, its left leg a tail): on every
        // level it beats its wings above the railway's bridge over its camp, strikes, and comes down when it dies.
        [UnityTest]
        public IEnumerator TheTombstoneFlyerFliesStrikesAndComesDown()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var m = Object.FindAnyObjectByType<MatchRunner>().Match;
            var camp = System.Array.Find(m.State.Lane.Camps, c => m.Defs.lane.campKinds[c.Kind].boss);
            var lair = WorldSpace.TileCenter(camp.Pos);
            Object.FindAnyObjectByType<RtsCamera>().LookAt(lair, RtsCamera.HomeHeight);
            var cam = Camera.main;
            cam.targetTexture = new RenderTexture(64, 64, 24);
            foreach (var level in new[] { GraphicsQuality.Level.High, GraphicsQuality.Level.Medium, GraphicsQuality.Level.Low })
            {
                FigureStyle.LevelOverride = level;
                var v = Spawn("flyer", Camps.Neutral, lair, 97950, level != GraphicsQuality.Level.Low);
                Assert.Greater(v.Current.y, WorldGround.Height(lair.x, lair.z) + 2f, level + ": over the bridge, not in it");
                var wing = v.Rigged ? v.Limbs[(int)PlaceholderModels.Limb.LegFL] : v.Parts.Flaps[0];
                float low = 180f, high = -180f;
                bool struck = false;
                for (float from = ViewClock.Time; ViewClock.Time < from + 2f;)
                {
                    if (!struck && ViewClock.Time > from + 1f) { struck = true; v.Attacked(lair + Vector3.right * 2f, true); }
                    cam.Render(); // a figure no camera draws only bobs
                    v.Render(1f, ViewClock.Delta);
                    float up = Mathf.DeltaAngle(0f, wing.localEulerAngles.z);
                    low = Mathf.Min(low, up); high = Mathf.Max(high, up);
                    yield return null;
                }
                Assert.Greater(high - low, 30f, level + ": its wings beat");
                v.Die();
                for (float from = ViewClock.Time; ViewClock.Time < from + 1.2f;) { v.Render(1f, ViewClock.Delta); yield return null; }
                Assert.Less(v.Parts.Body.localPosition.y, -0.4f * v.Parts.Height, level + ": it lies on the ground");
                Object.Destroy(v.gameObject);
            }
            LogAssert.NoUnexpectedReceived();
        }

        // What a hero has from the town shows on it: a fresh horse, fresh powder, a bottle; and goes when it is used up.
        [UnityTest]
        public IEnumerator AHeroWithAFreshHorseRidesAndShowsItsPowderAndBottle()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Paused = true;
            yield return null;
            var spot = Spot(runner.Match.State);
            foreach (var level in new[] { GraphicsQuality.Level.High, GraphicsQuality.Level.Low })
            {
                FigureStyle.LevelOverride = level;
                foreach (var id in Heroes)
                {
                    var v = Spawn(id, 1, spot, 97900, level != GraphicsQuality.Level.Low);
                    var foot = v.Parts; float height = v.Parts.Height;
                    v.Show(false, false, false);
                    Assert.IsFalse(v.Riding || v.Powder || v.Bottle, id + ": on foot with nothing");
                    Assert.AreEqual(0, v.Bars.Pips);
                    v.Show(true, true, true);
                    for (int f = 0; f < 3; f++) { v.Render(1f, 0.02f); yield return null; }
                    Assert.IsTrue(v.Riding && v.Powder && v.Bottle, id + ": rides, powder fresh, bottle on the belt");
                    Assert.AreEqual(Gait.Rider, v.Gait, id + ": moves as a rider");
                    Assert.Greater(v.Parts.Height, height + 0.05f, id + ": sits higher");
                    Assert.IsFalse(foot.Body.gameObject.activeInHierarchy, id + ": one figure is shown, not two");
                    Assert.AreEqual(3, v.Bars.Pips);
                    v.Show(false, false, false);
                    for (int f = 0; f < 3; f++) { v.Render(1f, 0.02f); yield return null; }
                    Assert.IsFalse(v.Riding || v.Powder || v.Bottle, id + ": down again");
                    Assert.AreSame(foot, v.Parts);
                    Assert.IsTrue(foot.Body.gameObject.activeInHierarchy, id + ": the figure on foot is back");
                    Object.Destroy(v.gameObject);
                    yield return null;
                }
            }
            runner.Paused = false;
            LogAssert.NoUnexpectedReceived();
        }

        static void Count(string id, int owner, int limit, StringBuilder text, StringBuilder over)
        {
            var go = PlaceholderModels.Unit(id, owner);
            long n = Triangles(go);
            text.Append(id).Append(' ').Append(n).Append('\n');
            if (n > limit) over.Append(id).Append(' ').Append(n).Append(" > ").Append(limit).Append("; ");
            Object.Destroy(go);
        }

        // ------------------------------------------------------------------ pictures

        static UnitView Spawn(string id, int owner, Vector3 at, int entity, bool rig = true)
        {
            var go = PlaceholderModels.Unit(id, owner);
            var view = go.AddComponent<UnitView>();
            view.Init(entity, owner, -1, go.GetComponent<ModelParts>(), at, 0);
            view.Setup(id, rig);
            if (PlaceholderModels.IsHeroId(id)) view.Bars = HeroBars.Attach(view);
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
            Object.Destroy(tex);
        }

        // Looks at a figure of this height from around degrees off its front, as steep as a three-quarter portrait.
        static void Frame(Camera cam, Transform t, float height, float around, float back = 2.5f)
        {
            var dir = Quaternion.Euler(0f, around, 0f) * t.forward;
            var look = t.position + Vector3.up * (height * 0.48f);
            float dist = height * back + 0.6f;
            cam.transform.position = look + dir * dist + Vector3.up * (dist * 0.42f);
            cam.transform.LookAt(look);
        }

        static Vector3 Spot(MatchState s)
        {
            var best = new TilePos(s.Map.Width / 2, s.Map.Height / 2);
            int clear = -1;
            for (int y = 10; y < s.Map.Height - 10; y++)
                for (int x = 12; x < s.Map.Width - 12; x++)
                {
                    int open = 0;
                    for (int dy = -5; dy <= 6; dy++)
                        for (int dx = -8; dx <= 8; dx++)
                            if (s.Map.At(x + dx, y + dy) != AgeOfVillages.Sim.Terrain.Forest && s.Occupancy.BuildingAt(new TilePos(x + dx, y + dy)) == 0) open++;
                    if (open > clear) { clear = open; best = new TilePos(x, y); }
                }
            return WorldGround.On(WorldSpace.FromMilli(Geo.TileCenter(best)));
        }

        static IEnumerator Sheets(MatchRunner runner)
        {
            var spot = Spot(runner.Match.State);
            foreach (var v in Object.FindObjectsByType<UnitView>(FindObjectsInactive.Exclude)) v.gameObject.SetActive(false);
            var camGo = new GameObject("Sheet camera");
            var cam = camGo.AddComponent<Camera>();
            cam.CopyFrom(Camera.main);
            cam.enabled = false;
            cam.fieldOfView = 26f;
            cam.nearClipPlane = 0.1f;

            yield return Grid(cam, spot, "soldiers", 400, Soldiers, new[] { "", "", "" }, new[] { 0, 1, 0 }, new[] { 32f, 32f, 205f });
            yield return Grid(cam, spot, "peoples", 320, Soldiers, new[] { "elf", "orc", "glacian", "ancient_elf" }, new[] { 0, 1, 0, 1 }, new[] { 32f, 32f, 32f, 32f });
            yield return Grid(cam, spot, "heroes", 250, Heroes, new[] { "", "", "" }, new[] { 0, 1, 0 }, new[] { 32f, 32f, 205f });
            yield return Grid(cam, spot, "riding", 300, Heroes, new[] { "", "" }, new[] { 0, 1 }, new[] { 40f, 100f }, true);
            yield return WildSheet(cam, spot, runner);
            // The match stays held; only the clock its figures move by runs.
            ViewClock.Follow(null);
            yield return Motion(cam, spot);
            yield return Fight(spot);
            ViewClock.Follow(runner);
            yield return Crowd(spot);
            Object.Destroy(camGo);
        }

        static IEnumerator Grid(Camera cam, Vector3 spot, string name, int cell, string[] ids, string[] races, int[] owners, float[] around, bool ride = false)
        {
            var rt = new RenderTexture(cell, cell, 24) { antiAliasing = 4 };
            var sheet = new Texture2D(cell * ids.Length, cell * races.Length, TextureFormat.RGB24, false);
            for (int row = 0; row < races.Length; row++)
            {
                PlaceholderModels.SetRaces(races[row] == "" ? null : new[] { races[row], races[row] });
                for (int i = 0; i < ids.Length; i++)
                {
                    var v = Spawn(ids[i], owners[row], spot, 97000 + i);
                    if (ride) v.Show(true, row == 1, row == 0);
                    for (int f = 0; f < 2; f++) { v.Render(1f, 0.02f); yield return null; }
                    v.Render(1f, 0.02f);
                    Frame(cam, v.transform, v.Parts.Height, around[row]);
                    Grab(cam, rt, sheet, i * cell, (races.Length - 1 - row) * cell);
                    Object.Destroy(v.gameObject);
                    yield return null;
                }
            }
            PlaceholderModels.SetRaces(null);
            Save(sheet, name);
            rt.Release();
        }

        static IEnumerator WildSheet(Camera cam, Vector3 spot, MatchRunner runner)
        {
            const int cell = 400;
            var rt = new RenderTexture(cell, cell, 24) { antiAliasing = 4 };
            var sheet = new Texture2D(cell * 5, cell * 2, TextureFormat.RGB24, false);
            for (int i = 0; i < 10; i++)
            {
                GameObject go;
                float height;
                if (i < Wild.Length)
                {
                    var v = Spawn(Wild[i], Camps.Neutral, spot, 97100 + i);
                    for (int f = 0; f < 2; f++) { v.Render(1f, 0.02f); yield return null; }
                    go = v.gameObject; height = v.Parts.Height;
                }
                else
                {
                    // The wagon and the haulers are made by their own views.
                    const BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic;
                    if (i == 6)
                    {
                        var args = new object[] { 0, null };
                        go = ((Transform)typeof(WagonView).GetMethod("Make", any).Invoke(Object.FindAnyObjectByType<WagonView>(), args)).gameObject;
                        height = 1.5f;
                    }
                    else
                    {
                        go = ((Transform)typeof(GatherView).GetMethod("MakeHauler", any).Invoke(Object.FindAnyObjectByType<GatherView>(), new object[] { i % 2 })).gameObject;
                        go.transform.GetChild(0).GetChild(i - 7).gameObject.SetActive(true);
                        height = 0.7f;
                    }
                    go.transform.SetPositionAndRotation(spot, Quaternion.Euler(0f, 225f, 0f));
                    yield return null;
                }
                Frame(cam, go.transform, height, i == 6 ? 60f : 35f, i == 6 ? 4f : i == 5 ? 3.4f : 2.9f);
                Grab(cam, rt, sheet, (i % 5) * cell, (1 - i / 5) * cell);
                Object.Destroy(go);
                yield return null;
            }
            Save(sheet, "wild");
            rt.Release();
        }

        // Each row one figure and one action, eight frames 0.1 s apart from the side.
        static IEnumerator Motion(Camera cam, Vector3 spot)
        {
            const int cell = 240, frames = 8;
            string[] ids = { "deputy", "gunslinger", "rider", "deputy", "gunslinger", "sparker", "rider", "marshal", "prospector", "wrangler" };
            bool[] walks = { true, true, true, false, false, false, false, false, false, false };
            var rt = new RenderTexture(cell, cell, 24) { antiAliasing = 4 };
            var sheet = new Texture2D(cell * frames, cell * ids.Length, TextureFormat.RGB24, false);
            cam.targetTexture = rt;
            var east = Vector3.right;
            for (int row = 0; row < ids.Length; row++)
            {
                var v = Spawn(ids[row], row % 2, spot, 97200);
                float begin = ViewClock.Time, last = begin, next = begin + 0.8f, pace = ids[row] == "rider" ? 2.2f : 1.2f;
                int shot = 0;
                float giveUp = Time.realtimeSinceStartup + 12f;
                while (shot < frames && Time.realtimeSinceStartup < giveUp)
                {
                    float t = ViewClock.Time - begin, dt = ViewClock.Time - last;
                    last = ViewClock.Time;
                    if (walks[row]) v.Step(spot + east * (t * pace));
                    else
                    {
                        v.Step(spot);
                        var mark = spot + east * 3f + Vector3.up * 0.7f;
                        v.Aim(mark);
                        float c = Mathf.Repeat(t, 0.8f);
                        v.WindUp(0.8f - c);
                        if (c < dt) v.Attacked(mark, !FigureStyle.IsRanged(v.Weapon));
                    }
                    Frame(cam, v.transform, v.Parts.Height, 75f);
                    cam.Render();
                    v.Render(1f, dt);
                    if (ViewClock.Time >= next) { Frame(cam, v.transform, v.Parts.Height, 75f); Grab(cam, rt, sheet, shot++ * cell, (ids.Length - 1 - row) * cell); next += 0.1f; }
                    yield return null;
                }
                Object.Destroy(v.gameObject);
                yield return null;
            }
            cam.targetTexture = null;
            Save(sheet, "motion");
            rt.Release();
        }

        // A fight as it looks in a match: shots, smoke, steps and falls through the game's own effects, three moments of it
        // from a little under the home height, and the last one again from close by.
        static IEnumerator Fight(Vector3 spot)
        {
            var fx = Object.FindAnyObjectByType<CombatEffects>();
            string[] mix = { "deputy", "gunslinger", "marshal", "sparker", "rider", "deputy", "outlaw", "gunslinger" };
            var all = new List<UnitView>();
            for (int side = 0; side < 2; side++)
                for (int i = 0; i < mix.Length; i++)
                {
                    float s = side == 0 ? -1f : 1f;
                    var v = Spawn(mix[(i + side * 3) % mix.Length], side, spot + new Vector3(s * (2f + (i % 3) * 0.8f), 0f, -3f + i * 0.85f), 98200 + side * 20 + i);
                    v.Fx = fx;
                    all.Add(v);
                }
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            var rt = new RenderTexture(1920, 1080, 24) { antiAliasing = 4 };
            rts.LookAt(spot, 18f);
            float begin = ViewClock.Time, last = begin;
            float[] at = { 1.3f, 2.2f, 3.1f, 3.5f };
            int shot = 0;
            float giveUp = Time.realtimeSinceStartup + 25f;
            while (shot < at.Length && Time.realtimeSinceStartup < giveUp)
            {
                float now = ViewClock.Time, t = now - begin, dt = now - last;
                last = now;
                for (int i = 0; i < all.Count; i++)
                {
                    var v = all[i];
                    if (v == null) continue;
                    if (v.Dying) { v.Render(1f, dt); continue; }
                    // The third and the sixth of each side fall.
                    if ((i == 2 && t > 2f) || (i == 13 && t > 1.5f)) { v.Die(); fx.Dust(v.Current, 0.7f, 6); continue; }
                    var foe = all[(i + mix.Length) % all.Count];
                    var mark = foe != null ? foe.Current + Vector3.up * 0.45f : v.Current + v.transform.forward * 3f;
                    v.Step(i % 8 == 4 ? v.Current + new Vector3(v.Owner == 0 ? 0.6f : -0.6f, 0f, 0f) * dt : v.Current);
                    v.Aim(mark);
                    float turn = 0.9f, beat = Mathf.Repeat(t + i * 0.23f, turn);
                    v.WindUp(turn - beat);
                    if (beat < dt)
                    {
                        v.Attacked(mark, !FigureStyle.IsRanged(v.Weapon));
                        UnitViews.Fire(fx, v, mark, 0f, false);
                        if (foe != null && !foe.Dying) foe.Hit();
                    }
                    v.Render(1f, dt);
                }
                yield return null;
                if (t < at[shot]) continue;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                Grab(Camera.main, rt, tex, 0, 0);
                Save(tex, "fight-" + (char)('a' + shot));
                if (++shot == 3) rts.LookAt(spot, 10f);
            }
            foreach (var v in all) if (v != null) Object.Destroy(v.gameObject);
            rt.Release();
        }

        // Two lines meeting, two heroes a side in the thick of it.
        static IEnumerator Crowd(Vector3 spot)
        {
            var line = new List<UnitView>();
            string[] mix = { "deputy", "gunslinger", "deputy", "sparker", "rider", "gunslinger" };
            string[] lead = { "marshal", "sapper", "outlaw", "sawbones" };
            for (int side = 0; side < 2; side++)
            {
                float s = side == 0 ? -1f : 1f;
                for (int i = 0; i < 12; i++)
                {
                    var at = spot + new Vector3(s * (1.1f + (i / 6) * 1.1f + (i % 2) * 0.35f), 0f, -2.6f + (i % 6) * 1.05f);
                    line.Add(Spawn(mix[i % 6], side, at, 98000 + side * 100 + i));
                }
                for (int h = 0; h < 2; h++) line.Add(Spawn(lead[side * 2 + h], side, spot + new Vector3(s * (1.7f + h * 1.3f), 0f, -0.9f + h * 2.1f), 98050 + side * 100 + h));
                // Two more standing clear of the crowd.
                line.Add(Spawn(side == 0 ? "preacher" : "wrangler", side, spot + new Vector3(s * 5.2f, 0f, 2.2f), 98060 + side * 100));
            }
            // One lone hero a side has a fresh horse, powder and a bottle.
            for (int side = 0; side < 2; side++)
            {
                var rider = Spawn(side == 0 ? "marshal" : "outlaw", side, spot + new Vector3(side == 0 ? -5.2f : 5.2f, 0f, -1.6f), 98070 + side);
                rider.Show(true, true, true);
                line.Add(rider);
            }
            foreach (var v in line) v.Aim(spot + new Vector3(v.Owner == 0 ? 3f : -3f, 0.6f, v.transform.position.z - spot.z));
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            var big = new RenderTexture(1920, 1080, 24) { antiAliasing = 4 };
            float[] heights = { RtsCamera.HomeHeight, 13f };
            for (int k = 0; k < heights.Length; k++)
            {
                rts.LookAt(spot, heights[k]);
                for (int f = 0; f < 12; f++)
                {
                    foreach (var v in line) { v.WindUp(0.4f); v.Render(1f, 0.05f); }
                    yield return null;
                }
                var shot = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                Grab(Camera.main, big, shot, 0, 0);
                if (k == 0)
                {
                    // The middle of the same frame, twice its size.
                    var crop = new Texture2D(1600, 900, TextureFormat.RGB24, false);
                    for (int y = 0; y < 900; y++) for (int x = 0; x < 1600; x++) crop.SetPixel(x, y, shot.GetPixel(560 + x / 2, 315 + y / 2));
                    Save(crop, "play-crop");
                }
                Save(shot, k == 0 ? "play" : "near");
            }
            foreach (var v in line) Object.Destroy(v.gameObject);
            big.Release();
        }
    }
}
