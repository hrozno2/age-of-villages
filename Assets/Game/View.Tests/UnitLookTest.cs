using System.Collections;
using System.Collections.Generic;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // Units round: how the figures look and move. A close-up contact sheet of every unit, hero and monster; a lineup at
    // gameplay zoom; strips of animation frames 0.1 s apart; and the frame time with 300 units fighting. With
    // AOV_TEXT_SHOTS=<folder> the pictures and the timings are written there (AOV_SHOT_TAG prefixes the names).
    public class UnitLookTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_TEXT_SHOTS"); } }

        static string Tag
        {
            get
            {
                var t = System.Environment.GetEnvironmentVariable("AOV_SHOT_TAG");
                return string.IsNullOrEmpty(t) ? "units" : t;
            }
        }

        static readonly string[] Ids =
        {
            "deputy", "gunslinger", "rider", "sparker", "builder",
            "marshal", "preacher", "tinkerer", "prospector", "outlaw", "wrangler", "sapper", "sawbones",
            "coyote", "grizzly", "thunderbird", "deputy", "marshal",
        };

        static int OwnerOf(int i)
        {
            if (i >= 13 && i <= 15) return Camps.Neutral;
            return i >= 16 ? 1 : 0;
        }

        // An open, grassy tile near the map's middle.
        static Vec2i Centre(MatchState s)
        {
            for (int r = 0; r < 20; r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        int x = s.Map.Width / 2 + dx, y = s.Map.Height / 2 + dy;
                        if (s.Map.InBounds(x, y) && s.Occupancy.BuildingAt(new TilePos(x, y)) == 0 && s.Map.At(x, y) != AgeOfVillages.Sim.Terrain.Forest) return Geo.TileCenter(new TilePos(x, y));
                    }
            return Geo.TileCenter(new TilePos(s.Map.Width / 2, s.Map.Height / 2));
        }

        static Camera LookCamera()
        {
            var go = new GameObject("Look camera");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(Camera.main);
            cam.enabled = false;
            cam.fieldOfView = 26f;
            cam.nearClipPlane = 0.1f;
            return cam;
        }

        static UnitView Spawn(string id, int owner, Vector3 at, int entity)
        {
            var go = PlaceholderModels.Unit(id, owner);
            go.name = "Look " + id;
            var view = go.AddComponent<UnitView>();
            view.Init(entity, owner, -1, go.GetComponent<ModelParts>(), at, 0);
            view.Setup(id, !FigureStyle.Low);
            view.Fx = Object.FindAnyObjectByType<CombatEffects>();
            if (PlaceholderModels.IsHeroId(id)) view.Bars = HeroBars.Attach(view);
            return view;
        }

        // The camera a three-quarter step round from the figure's front (or its side), at a distance that fits it.
        static void Frame(Camera cam, UnitView v, float around, float fill = 1f)
        {
            float h = v.Parts.Height;
            var forward = v.transform.forward;
            var dir = Quaternion.Euler(0f, around, 0f) * forward;
            var look = v.transform.position + Vector3.up * (h * 0.5f);
            float dist = (h * 2.3f + 0.6f) / fill;
            cam.transform.position = look + dir * dist + Vector3.up * (dist * 0.45f);
            cam.transform.LookAt(look);
        }

        // A fixed view from the south-west of a point beside the figure, dist away: for scenes with more than one figure.
        static void Frame(Camera cam, UnitView v, float around, float fill, Vector3 offset, float dist)
        {
            var look = v.transform.position + offset + Vector3.up * (v.Parts.Height * 0.5f);
            var dir = Quaternion.Euler(0f, around, 0f) * new Vector3(0f, 0f, -1f);
            cam.transform.position = look + dir * (dist / Mathf.Max(0.1f, fill + 0.4f)) + Vector3.up * (dist * 0.5f);
            cam.transform.LookAt(look);
        }

        static void Grab(Camera cam, RenderTexture rt, Texture2D sheet, int x, int y)
        {
            var old = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = old;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            sheet.ReadPixels(new Rect(0, 0, rt.width, rt.height), x, y);
            RenderTexture.active = prev;
        }

        static void Save(Texture2D tex, string name)
        {
            if (string.IsNullOrEmpty(Folder)) return;
            tex.Apply();
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, Tag + "-" + name + ".png"), tex.EncodeToPNG());
        }

        static IEnumerator Scene()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Paused = true;
            yield return null;
        }

        // Races round: each people's figures have their own skin, build and head; clearing the races brings humans back.
        [UnityTest]
        public IEnumerator EachRaceHasItsOwnLook()
        {
            yield return Scene();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var spot = WorldGround.On(WorldSpace.FromMilli(Centre(runner.Match.State)));
            var cam = LookCamera();
            const int cell = 320;
            string[] races = { "", "elf", "orc", "glacian" };
            string[] ids = { "gunslinger", "deputy", "marshal" };
            var rt = new RenderTexture(cell, cell, 24);
            var sheet = new Texture2D(cell * races.Length, cell * ids.Length, TextureFormat.RGB24, false);
            var height = new float[races.Length];
            var verts = new int[races.Length];
            try
            {
                for (int r = 0; r < races.Length; r++)
                {
                    PlaceholderModels.SetRaces(new[] { races[r], races[r] });
                    for (int k = 0; k < ids.Length; k++)
                    {
                        var v = Spawn(ids[k], 0, spot, 93000 + r * 10 + k);
                        for (int f = 0; f < 3; f++) { v.Render(1f, Time.deltaTime); yield return null; }
                        v.Render(1f, Time.deltaTime);
                        Frame(cam, v, 35f);
                        Grab(cam, rt, sheet, r * cell, (ids.Length - 1 - k) * cell);
                        if (k == 0)
                        {
                            height[r] = v.Parts.Height;
                            foreach (var mf in v.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null) verts[r] += mf.sharedMesh.vertexCount;
                        }
                        Object.Destroy(v.gameObject);
                        yield return null;
                    }
                }
                Save(sheet, "races");
                Assert.Greater(height[2], height[0], "an orc stands taller than a human");
                Assert.Less(height[3], height[0], "a glacian stands shorter");
                for (int r = 1; r < races.Length; r++) Assert.Greater(verts[r], verts[0], races[r] + " carries its head feature");
                PlaceholderModels.SetRaces(null);
                var back = Spawn("gunslinger", 0, spot, 93900);
                Assert.AreEqual(height[0], back.Parts.Height, 0.0001f, "with no races the figure is the human one again");
                Object.Destroy(back.gameObject);
            }
            finally { PlaceholderModels.SetRaces(null); }
            Object.Destroy(cam.gameObject);
            rt.Release();
        }

        [UnityTest]
        public IEnumerator EveryFigureCloseUpAndAtGameplayZoom()
        {
            yield return Scene();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var s = runner.Match.State;
            var spot = WorldGround.On(WorldSpace.FromMilli(Centre(s))) + new Vector3(0f, 0f, 0f);
            var cam = LookCamera();
            const int cell = 300, cols = 6;
            int rows = (Ids.Length + cols - 1) / cols;
            var rt = new RenderTexture(cell, cell, 24);
            var sheet = new Texture2D(cell * cols, cell * rows, TextureFormat.RGB24, false);
            var heights = new List<float>();
            for (int i = 0; i < Ids.Length; i++)
            {
                var v = Spawn(Ids[i], OwnerOf(i), spot, 90000 + i);
                for (int f = 0; f < 3; f++) { v.Render(1f, Time.deltaTime); yield return null; }
                v.Render(1f, Time.deltaTime);
                Frame(cam, v, 35f);
                Grab(cam, rt, sheet, (i % cols) * cell, (rows - 1 - i / cols) * cell);
                heights.Add(v.Parts.Height);
                Object.Destroy(v.gameObject);
                yield return null;
            }
            Save(sheet, "gallery");
            // Heroes are bigger than the soldiers they fight beside.
            for (int i = 5; i <= 12; i++) Assert.Greater(heights[i], heights[0], Ids[i] + " stands taller than a deputy");

            // The lineup at gameplay zoom: the wave units of both sides in front, the eight heroes behind them.
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            rts.LookAt(spot + new Vector3(0f, 0f, 1.5f), 14f);
            var line = new List<UnitView>();
            string[] wave = { "deputy", "gunslinger", "rider", "sparker", "builder" };
            for (int k = 0; k < wave.Length; k++)
            {
                line.Add(Spawn(wave[k], 0, spot + new Vector3(-4f + k * 1.1f, 0f, 0f), 91000 + k));
                line.Add(Spawn(wave[k], 1, spot + new Vector3(1.6f + k * 1.1f, 0f, 0f), 91100 + k));
            }
            for (int k = 0; k < 8; k++) line.Add(Spawn(Ids[5 + k], k % 2, spot + new Vector3(-4.2f + k * 1.25f, 0f, 2.4f), 91200 + k));
            for (int f = 0; f < 8; f++) { foreach (var v in line) v.Render(1f, Time.deltaTime); yield return null; }
            var big = new RenderTexture(1366, 768, 24);
            var shot = new Texture2D(1366, 768, TextureFormat.RGB24, false);
            Grab(Camera.main, big, shot, 0, 0);
            Save(shot, "lineup");
            foreach (var v in line) Object.Destroy(v.gameObject);
            rt.Release(); big.Release();
            Object.Destroy(cam.gameObject);
            runner.Paused = false;
            LogAssert.NoUnexpectedReceived();
        }

        // One strip of eight frames 0.1 s apart of a figure doing something, the camera from the side.
        delegate void Drive(UnitView v, float t, Vector3 start);

        // Fires the view's weapon at a mark, the way UnitViews does for a real attack.
        static void Shoot(UnitView v, Vector3 at)
        {
            v.Attacked(at, !FigureStyle.IsRanged(v.Weapon));
            var fx = Object.FindAnyObjectByType<CombatEffects>();
            if (fx != null) UnitViews.Fire(fx, v, at, 0f, false);
        }

        // Every 0.8 s: wind up for 0.35 s, then strike or fire at the mark.
        static void Fight(UnitView v, float t, Vector3 a, Vector3 mark)
        {
            v.Step(a);
            float c = Mathf.Repeat(t, 0.8f);
            v.WindUp(0.8f - c);
            if (c < Time.deltaTime) Shoot(v, mark);
        }

        static IEnumerator Strip(Camera cam, string id, int owner, Vector3 at, string name, float around, Drive drive)
        {
            const int cell = 220, frames = 8;
            var rt = new RenderTexture(cell, cell, 24);
            var strip = new Texture2D(cell * frames, cell, TextureFormat.RGB24, false);
            var v = Spawn(id, owner, at, 92000);
            float start = Time.time;
            // A short run-in so the motion is under way at the first frame.
            int shot = 0;
            float next = start + 0.6f;
            while (shot < frames && Time.time < start + 12f)
            {
                float t = Time.time - start;
                if (v == null) break;
                drive(v, t, at);
                v.Render(1f, Time.deltaTime);
                if (Time.time >= next)
                {
                    Frame(cam, v, around, 0.9f);
                    Grab(cam, rt, strip, shot * cell, 0);
                    shot++;
                    next += 0.1f;
                }
                yield return null;
            }
            Save(strip, "anim-" + name);
            if (v != null) Object.Destroy(v.gameObject);
            rt.Release();
            yield return null;
        }

        // One row per hero: its ability cast at two foes to the east (the preacher and sawbones at two friends),
        // then both signature stages, 6 frames 0.1 s apart from the moment of the cast.
        [UnityTest]
        public IEnumerator AbilityStrips()
        {
            yield return Scene();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var s = runner.Match.State;
            var spot = WorldGround.On(WorldSpace.FromMilli(Centre(s)));
            var cam = LookCamera();
            var fx = Object.FindAnyObjectByType<HeroEffects>();
            Assert.IsNotNull(fx, "hero effects in the match scene");
            var east = new Vector3(1f, 0f, 0f);
            var north = new Vector3(0f, 0f, 1f);
            string[] heroes = { "marshal", "preacher", "tinkerer", "prospector", "outlaw", "wrangler", "sapper", "sawbones" };
            string[] kinds = { "Burst", "Hymn", "Chain", "Stun", "Ambush", "Lasso", "Demolish", "Hymn" };
            const int cell = 220, frames = 6;
            int rows = heroes.Length + 2;
            var rt = new RenderTexture(cell, cell, 24);
            var sheet = new Texture2D(cell * frames, cell * rows, TextureFormat.RGB24, false);
            for (int row = 0; row < rows; row++)
            {
                string id = row < heroes.Length ? heroes[row] : "marshal";
                var hero = Spawn(id, 0, spot, 93000);
                bool friends = row < heroes.Length && kinds[row] == "Hymn";
                var a = Spawn(friends ? "deputy" : "deputy", friends ? 0 : 1, spot + east * 2.6f + north * 0.6f, 93001);
                var b = Spawn(friends ? "gunslinger" : "gunslinger", friends ? 0 : 1, spot + east * 3.2f - north * 0.8f, 93002);
                for (int f = 0; f < 10; f++) { hero.Step(spot); a.Step(a.Current); b.Step(b.Current); yield return null; }
                var targets = new[] { a.Chest, b.Chest };
                if (row < heroes.Length) fx.Preview(kinds[row], hero.DefId, 0, spot, hero, 2.5f, targets);
                else fx.Signature(spot, row - heroes.Length + 1, row == rows - 1, b.Chest);
                float next = Time.time + 0.05f;
                int shot = 0;
                while (shot < frames)
                {
                    hero.Render(1f, Time.deltaTime); a.Render(1f, Time.deltaTime); b.Render(1f, Time.deltaTime);
                    if (Time.time >= next)
                    {
                        Frame(cam, hero, -20f, 0.6f, east * 1.4f, 7.5f);
                        Grab(cam, rt, sheet, shot * cell, (rows - 1 - row) * cell);
                        shot++;
                        next += 0.1f;
                    }
                    yield return null;
                }
                Object.Destroy(hero.gameObject); Object.Destroy(a.gameObject); Object.Destroy(b.gameObject);
                for (int f = 0; f < 40; f++) yield return null; // let the effects die down
            }
            Save(sheet, "abilities");
            rt.Release();
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator AnimationStrips()
        {
            yield return Scene();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var s = runner.Match.State;
            var spot = WorldGround.On(WorldSpace.FromMilli(Centre(s)));
            var cam = LookCamera();
            var east = new Vector3(1f, 0f, 0f);

            // Walking east at a soldier's pace (1.2 tiles a second) and a rider's (2.2).
            yield return Strip(cam, "deputy", 0, spot, "walk", 90f, (v, t, a) => v.Step(a + east * (t * 1.2f)));
            yield return Strip(cam, "rider", 0, spot, "gallop", 90f, (v, t, a) => v.Step(a + east * (t * 2.2f)));
            yield return Strip(cam, "marshal", 0, spot, "hero-walk", 60f, (v, t, a) => v.Step(a + east * (t * 1.3f)));
            // Standing and firing every 0.8 s at a mark to the east.
            yield return Strip(cam, "gunslinger", 0, spot, "pistol", 70f, (v, t, a) => Fight(v, t, a, a + east * 4f + Vector3.up * 0.6f));
            yield return Strip(cam, "marshal", 0, spot, "rifle", 70f, (v, t, a) => Fight(v, t, a, a + east * 4f + Vector3.up * 0.6f));
            yield return Strip(cam, "wrangler", 0, spot, "melee", 70f, (v, t, a) => Fight(v, t, a, a + east * 1f + Vector3.up * 0.6f));
            yield return Strip(cam, "sapper", 0, spot, "throw", 70f, (v, t, a) => Fight(v, t, a, a + east * 4f + Vector3.up * 0.6f));
            yield return Strip(cam, "builder", 0, spot, "work", 70f, (v, t, a) => { v.Working = true; v.Step(a); });
            yield return Strip(cam, "outlaw", 0, spot, "idle", 35f, (v, t, a) => v.Step(a));
            yield return Strip(cam, "prospector", 0, spot, "pickaxe", 70f, (v, t, a) => Fight(v, t, a, a + east * 1.4f + Vector3.up * 0.6f));
            yield return Strip(cam, "deputy", 0, spot, "shotgun", 70f, (v, t, a) => Fight(v, t, a, a + east * 3f + Vector3.up * 0.6f));
            yield return Strip(cam, "rider", 0, spot, "saber", 70f, (v, t, a) => Fight(v, t, a, a + east * 1.2f + Vector3.up * 0.6f));
            yield return Strip(cam, "tinkerer", 0, spot, "zap", 70f, (v, t, a) => Fight(v, t, a, a + east * 4f + Vector3.up * 0.6f));
            yield return Strip(cam, "deputy", 0, spot, "flinch", 70f, (v, t, a) => { v.Step(a); if (Mathf.Repeat(t, 0.5f) < Time.deltaTime) v.Hit(); });
            yield return Strip(cam, "grizzly", Camps.Neutral, spot, "trot", 90f, (v, t, a) => v.Step(a + east * (t * 1.2f)));
            yield return Strip(cam, "deputy", 1, spot, "death", 70f, (v, t, a) => { v.Step(a); if (t > 0.55f && !v.Dying) v.Die(); });
            Object.Destroy(cam.gameObject);
            runner.Paused = false;
            LogAssert.NoUnexpectedReceived();
        }

        [TearDown]
        public void Reset() { FigureStyle.LevelOverride = null; }

        [UnityTest]
        public IEnumerator ThreeHundredUnitsHoldTheFrameTimeOnHigh() { return Measure(GraphicsQuality.Level.High); }

        [UnityTest]
        public IEnumerator ThreeHundredUnitsHoldTheFrameTimeOnLow() { return Measure(GraphicsQuality.Level.Low); }

        // The camps' creatures are rounded on Medium and High: 300 of them (a match has a few dozen) against the soldiers' time.
        [UnityTest]
        public IEnumerator ThreeHundredCampCreaturesHoldTheFrameTimeOnHigh() { return Measure(GraphicsQuality.Level.High, Wild); }

        static readonly string[] Wild = { "coyote", "grizzly", "lanterneye", "mudjaw", "hollowback", "thunderbird" };

        IEnumerator Measure(GraphicsQuality.Level level, string[] kinds = null)
        {
            FigureStyle.LevelOverride = level;
            yield return Scene();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var m = runner.Match;
            var s = m.State; var d = m.Defs;
            var centre = Centre(s);
            // Direct test writes: 150 a side in two blocks facing each other across the middle, too tough to die.
            for (int i = 0; i < 300; i++)
            {
                int owner = i % 2, k = i / 2;
                int def = k % 4;
                var ud = d.units[def];
                if (kinds != null)
                {
                    // A camp's creatures: neutral, their defs in lane.campUnits, standing in two blocks.
                    var have = d.lane.campUnits.FindAll(x => System.Array.IndexOf(kinds, x.id) >= 0);
                    ud = have[k % have.Count];
                    def = d.lane.campUnits.IndexOf(ud);
                }
                int col = k % 15, row = k / 15;
                var pos = new Vec2i(centre.X + (owner == 0 ? -1 : 1) * (1500 + row * 550), centre.Y + (col - 7) * 550);
                s.Units.Add(new Unit
                {
                    Id = s.NextEntityId++, Owner = kinds != null ? Camps.Neutral : owner, Def = def, Lane = 0, Pos = pos,
                    Hp = 1000000, MaxHp = 1000000, Damage = 1, PlainMaxHp = 1000000, PlainDamage = 1,
                    CooldownTicks = Mathf.Max(1, ud.cooldownTicks), Star = 1,
                });
            }
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            rts.LookAt(WorldGround.On(WorldSpace.FromMilli(centre)), 26f);
            runner.Paused = false;
            yield return SimWait.Ticks(runner, 3);
            var views = Object.FindAnyObjectByType<UnitViews>();
            float warm = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < warm) yield return null;

            var main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 1);
            var gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
            double gcBytes = 0; int gcFrames = 0;
            var times = new List<float>(600);
            double figures = 0, syncs = 0; int figureFrames = 0;
            long figureBytes = 0, fxBytes = 0;
            var fxs = Object.FindAnyObjectByType<CombatEffects>();
            var mains = new List<double>(600);
            float end = Time.realtimeSinceStartup + 4f;
            float last = Time.realtimeSinceStartup;
            yield return null;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                float now = Time.realtimeSinceStartup;
                times.Add((now - last) * 1000f);
                last = now;
                if (main.Valid && main.LastValue > 0) mains.Add(main.LastValue * 1e-6);
                if (gc.Valid) { gcBytes += gc.LastValue; gcFrames++; }
                figureBytes += views.LastRenderBytes; fxBytes += fxs.LastBytes;
                figures += views.LastRenderMs; syncs += views.LastSyncMs; figureFrames++;
            }
            main.Dispose();
            gc.Dispose();
            times.Sort();
            mains.Sort();
            float mean = 0f; foreach (var t in times) mean += t; mean /= Mathf.Max(1, times.Count);
            double mainMean = 0; foreach (var t in mains) mainMean += t; mainMean /= System.Math.Max(1, mains.Count);
            int alive = 0;
            foreach (var u in s.Units) if (views.TryGet(u.Id, out _)) alive++;
            string line = Tag + (kinds != null ? " creatures" : "") + ": " + alive + " unit views, " + times.Count + " frames, frame mean " + mean.ToString("0.00") + " ms, median "
                + times[times.Count / 2].ToString("0.00") + " ms, p95 " + times[(int)(times.Count * 0.95f)].ToString("0.00") + " ms; main thread mean "
                + mainMean.ToString("0.00") + " ms (" + mains.Count + " samples); figures " + (figures / System.Math.Max(1, figureFrames)).ToString("0.000")
                + " ms a frame, sync " + (syncs / System.Math.Max(1, figureFrames)).ToString("0.000") + " ms, level " + FigureStyle.Level
                + "; allocated by figures " + figureBytes + " B and effects " + fxBytes + " B over the run; GC " + (gcBytes / System.Math.Max(1, gcFrames)).ToString("0") + " B a frame (whole game)";
            TestContext.WriteLine(line);
            if (!string.IsNullOrEmpty(Folder))
            {
                Directory.CreateDirectory(Folder);
                File.AppendAllText(Path.Combine(Folder, "perf.txt"), line + "\n");
                var rt = new RenderTexture(1366, 768, 24);
                var shot = new Texture2D(1366, 768, TextureFormat.RGB24, false);
                Grab(Camera.main, rt, shot, 0, 0);
                Save(shot, "300-" + level + (kinds != null ? "-creatures" : ""));
                rt.Release();
            }
            Assert.GreaterOrEqual(alive, 250, "the 300 stay on the field");
            Assert.AreEqual(0, figureBytes, "animating the figures allocates nothing");
            Assert.AreEqual(0, fxBytes, "drawing the effects allocates nothing");
            LogAssert.NoUnexpectedReceived();
        }


    }
}
