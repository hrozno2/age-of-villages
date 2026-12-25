using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgeOfVillages.Sim;
using AgeOfVillages.View.Cine;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // The war machines at work, the Railroad Station's train, the flood on Splitwater and the ice on Longwinter Hollow, as
    // the play camera sees them and close up: the same ticks from the same places every run, with what each view costs to
    // draw. The pictures go to ~/.cache/age-of-villages/machines/<AOV_SHOT_TAG>/; AOV_LEVEL is the graphics level (1, Medium).
    public class MachinesLookTest
    {
        static readonly string[] Machines = { "fieldcannon", "gatlingwagon", "ironwagon" };
        ProfilerRecorder draws, triangles;
        RenderTexture small;
        System.Action hold; // what a scene keeps in its place, every frame

        static int Level { get { return int.TryParse(System.Environment.GetEnvironmentVariable("AOV_LEVEL"), out int l) ? l : 1; } }

        static string Folder
        {
            get
            {
                var tag = System.Environment.GetEnvironmentVariable("AOV_SHOT_TAG");
                return Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), ".cache/age-of-villages/machines", string.IsNullOrEmpty(tag) ? "now" : tag);
            }
        }

        [UnitySetUp]
        public IEnumerator Begin()
        {
            yield return null;
            CineSettings.ForceAuto = false;
            GraphicsQuality.Apply((GraphicsQuality.Level)Level);
            if (Level == 0) TownLife.Forced = FigureStyle.LevelOverride = GraphicsQuality.Level.Low;
            Time.captureDeltaTime = 0.1f; // a frame a tick, however slow the computer is
            draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            small = new RenderTexture(64, 36, 24);
            Directory.CreateDirectory(Folder);
        }

        [TearDown]
        public void End()
        {
            Time.captureDeltaTime = 0f;
            CineSettings.ForceAuto = null;
            GraphicsQuality.Apply(GraphicsQuality.Level.High); // as test runs keep it
            TownLife.Forced = FigureStyle.LevelOverride = null;
            FogOfWar.Force = false; // as FogOffForOtherTests keeps it
            draws.Dispose(); triangles.Dispose();
            hold = null;
            Object.Destroy(small);
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
        }

        static IEnumerator Core(MapLayout layout)
        {
            MatchLaunch.StartSkirmish(new SkirmishSetup { Layout = layout, Seed = 3, PlayerRace = "human", RivalRace = "human" });
            yield return null;
            yield return SimWait.SceneStarted();
        }

        // Frames of the match, each drawn small: figures only move their limbs while a camera sees them.
        IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++)
            {
                hold?.Invoke();
                yield return null;
                var cam = Camera.main;
                cam.targetTexture = small; cam.Render(); cam.targetTexture = null;
            }
        }

        static Texture2D See(int w, int h)
        {
            var cam = Camera.main;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
            var before = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            t.Apply();
            RenderTexture.active = before;
            rt.Release(); Object.Destroy(rt);
            return t;
        }

        static void Save(Texture2D t, string name)
        {
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), t.EncodeToPNG());
            Object.Destroy(t);
        }

        // One full picture from where the camera is, and what it cost.
        IEnumerator Shot(string name)
        {
            yield return null;
            Save(See(1366, 768), name);
            yield return null;
            Debug.Log("[machines] " + name + ": " + draws.LastValue + " draws, " + triangles.LastValue + " triangles");
        }

        // Many small pictures in one.
        sealed class Sheet
        {
            readonly Texture2D t;
            readonly int cols, rows, w, h;
            int next;
            public Sheet(int cols, int rows, int w, int h) { this.cols = cols; this.rows = rows; this.w = w; this.h = h; t = new Texture2D(cols * w, rows * h, TextureFormat.RGB24, false); }
            public void Add()
            {
                var one = See(w, h);
                t.SetPixels32(next % cols * w, (rows - 1 - next / cols) * h, w, h, one.GetPixels32());
                next++;
                Object.Destroy(one);
            }
            public void Save(string name) { t.Apply(); MachinesLookTest.Save(t, name); }
        }

        // The play camera lets go and looks from one point to another.
        static void Look(Vector3 from, Vector3 at, float fov)
        {
            var cam = Camera.main;
            Object.FindAnyObjectByType<RtsCamera>().enabled = false;
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            cam.fieldOfView = fov;
        }

        static float playFov;

        static void Play(Vector3 at, float height)
        {
            var rig = Object.FindAnyObjectByType<RtsCamera>();
            Camera.main.fieldOfView = playFov;
            rig.enabled = true;
            rig.LookAt(at, height);
        }

        static Unit Field(MatchState s, GameDefs d, string id, int owner, int lane, Vec2i at)
        {
            var u = WaveSystem.Field(s, d, owner, 0, DefIndex.Unit(d, id), lane, 1, new TilePos(at.X / Geo.Tile, at.Y / Geo.Tile), 0, 0, 0);
            u.Pos = at;
            u.Hp = u.MaxHp = 60000;
            return u;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheMachinesRollFireAndBreak()
        {
            yield return Core(MapLayout.Badlands);
            Time.captureDeltaTime = 1f / 30f; // three frames a tick: a flash is gone after a tenth of a second
            playFov = Camera.main.fieldOfView;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var units = runner.GetComponent<UnitViews>();
            var s = runner.Match.State; var d = runner.Match.Defs;
            int me = runner.HumanPlayer;
            var men = new List<Unit>();
            var where = new List<Vec2i>();
            hold = () =>
            {
                foreach (var u in s.Units) if (u.IsHero) u.Pos = Geo.TileCenter(s.Map.TownHalls[u.Owner]); // the heroes stay at home
                for (int k = 0; k < men.Count; k++) { men[k].Pos = where[k]; men[k].Cooldown = 1000; }
            };
            // The south trail's first leg runs across the picture, on our own side and with nothing beside it.
            const int Lane = 2, Row = 12500;
            var row = new Vector3(0f, 0f, Row / 1000f);

            // Rolling: one behind the other, seen from the side as each goes.
            var rolling = new List<Unit>();
            for (int i = 0; i < 3; i++) rolling.Add(Field(s, d, Machines[i], me, Lane, new Vec2i(44000 + i * 3200, Row)));
            Play(row + Vector3.right * 48f, 14f);
            yield return Frames(30);
            yield return Shot("roll-play");
            float lo = float.MaxValue, hi = float.MinValue;
            var sheet = new Sheet(6, 3, 320, 240);
            for (int m = 0; m < 3; m++)
            {
                Assert.IsTrue(units.TryGet(rolling[m].Id, out var v), Machines[m] + " is drawn");
                float covered = 0f, turned = 0f;
                for (int f = 0; f < 6; f++)
                {
                    var p = v.transform.position;
                    var wheel = v.Limbs != null ? v.Limbs[(int)PlaceholderModels.Limb.LegFL] : null;
                    var was = wheel != null ? wheel.localRotation : Quaternion.identity;
                    Look(p + new Vector3(0.9f, 1.5f, -2.6f), p + Vector3.up * 0.42f, 26f);
                    yield return Frames(2);
                    float y = v.Parts.Body.position.y;
                    lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y);
                    sheet.Add();
                    if (wheel == null || f < 2) continue; // Low draws the machine in one piece; wheels turn only while a camera sees them
                    covered += (v.transform.position - p).magnitude;
                    turned += Quaternion.Angle(was, wheel.localRotation) * Mathf.Deg2Rad * wheel.localPosition.y;
                }
                Debug.Log("[machines] " + Machines[m] + " rolling: its body goes up and down by " + (hi - lo).ToString("0.000") + " tiles; ground covered " + covered.ToString("0.000") + ", its wheels rolled " + turned.ToString("0.000"));
                Assert.Less(hi - lo, 0.005f, Machines[m] + " rides level");
                Assert.AreEqual(covered, turned, covered * 0.05f, Machines[m] + "'s wheels turn with the ground covered");
                lo = float.MaxValue; hi = float.MinValue;
            }
            sheet.Save("roll-close");
            foreach (var u in rolling) u.Hp = 0;
            Play(row + Vector3.right * 48f, 14f);
            yield return Frames(120);

            // Firing: each at its own men, who stand where they are put.
            int[] at = { 46000, 59000, 67000 }, far = { 5400, 2700, 1350 };
            var guns = new Unit[3];
            for (int m = 0; m < 3; m++)
            {
                guns[m] = Field(s, d, Machines[m], me, Lane, new Vec2i(at[m], Row));
                for (int k = 0; k < 4; k++) { where.Add(new Vec2i(at[m] + far[m] + k / 2 * 700, Row - 450 + k % 2 * 900)); men.Add(Field(s, d, "deputy", 1 - me, Lane, where[where.Count - 1])); }
            }
            // Until the gun shoots again.
            IEnumerator Fires(Unit gun)
            {
                int last = gun.Cooldown;
                for (int i = 0; i < 300; i++) { yield return Frames(1); if (gun.Cooldown > last) yield break; last = gun.Cooldown; }
                Assert.Fail(d.units[gun.Def].id + " never fired");
            }
            Play(row + Vector3.right * 57f, 24f);
            yield return Frames(40);
            yield return Fires(guns[0]);
            yield return Frames(2);
            yield return Shot("fire-play");
            yield return Frames(7);
            yield return Shot("fire-play-lands");
            sheet = new Sheet(6, 3, 480, 270);
            for (int m = 0; m < 3; m++)
            {
                var a = new Vector3(at[m] / 1000f, 0f, row.z); var b = a + Vector3.right * (far[m] / 1000f + 0.4f);
                var mid = (a + b) * 0.5f + Vector3.up * 0.4f;
                float span = (b - a).magnitude + 1.6f;
                Look(mid + new Vector3(0f, 0.55f, -0.9f) * span, mid, 48f);
                yield return Frames(6);
                yield return Fires(guns[m]);
                int now = 0;
                foreach (int f in new[] { 1, 3, 6, 10, 16, 24 }) { yield return Frames(f - now); now = f; sheet.Add(); }
            }
            sheet.Save("fire-close");

            // Breaking.
            sheet = new Sheet(6, 3, 480, 270);
            for (int m = 0; m < 3; m++)
            {
                units.TryGet(guns[m].Id, out var v);
                var p = v.transform.position;
                Look(p + new Vector3(1.1f, 1.9f, -2.9f), p + Vector3.up * 0.3f, 30f);
                yield return Frames(6);
                guns[m].Hp = 0;
                int now = 0;
                foreach (int f in new[] { 6, 12, 24, 45, 78, 110 })
                {
                    yield return Frames(f - now); now = f;
                    sheet.Add();
                    if (f != 24) continue;
                    var cam = Camera.main.transform;
                    var from = cam.position; var turn = cam.rotation;
                    Play(p, 14f);
                    yield return Frames(1); now++;
                    yield return Shot("die-play-" + Machines[m]); now += 2;
                    Look(from, from + turn * Vector3.forward, 30f);
                }
                Assert.IsFalse(Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Any(h => h.name == "Hat" && (h.transform.position - p).magnitude < 2f), "a machine leaves no hat");
                yield return Frames(90);
                Assert.IsTrue(v == null, "the wreck of the " + Machines[m] + " goes in the end");
            }
            sheet.Save("die-close");
        }

        static void PutStation(MatchRunner runner, int player)
        {
            var s = runner.Match.State; var d = runner.Match.Defs;
            s.Tech.Players[player].HallTier = 3;
            s.Players[player].Wood = s.Players[player].Stone = s.Players[player].Gold = 5000000;
            s.HouseRules.BoardPick[player] = BuildBoard.Rules(d).builds.FindIndex(b => b.id == "ironhorse"); // the Station is Big Guns' alone
            int def = DefIndex.Building(d, "railstation");
            var hall = s.Map.TownHalls[player];
            for (int r = 5; r < 24; r++)
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x++)
                    {
                        var site = new TilePos(hall.X + x, hall.Y + y);
                        if (Placement.Validate(s, d, player, def, site) != PlacementResult.Ok) continue;
                        runner.Enqueue(new PlaceBuilding { Player = player, Def = def, Origin = site });
                        return;
                    }
            Assert.Fail("no room for a Railroad Station");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheStationsTrainBringsItsSoldiers()
        {
            yield return Core(MapLayout.Badlands);
            playFov = Camera.main.fieldOfView;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var trains = runner.GetComponent<StationTrainView>();
            var units = runner.GetComponent<UnitViews>();
            var s = runner.Match.State; var d = runner.Match.Defs;
            for (int p = 0; p < 2; p++)
            {
                PutStation(runner, p);
                yield return Frames(9);
                foreach (var b in s.Buildings.Where(b => b.Owner == p && !b.Complete)) { b.BuildProgress = d.buildings[b.Def].buildTicks; b.Complete = true; b.Hp = d.buildings[b.Def].hp; }
                Assert.IsTrue(s.Buildings.Any(b => b.Owner == p && b.Complete && d.buildings[b.Def].id == "railstation"), "side " + p + "'s Station stands");
                s.Players[p].Wood = s.Players[p].Gold = 0;
            }
            for (int k = 0; k < 2; k++)
            {
                int p = k == 0 ? runner.HumanPlayer : 1 - runner.HumanPlayer;
                string who = k == 0 ? "ours" : "theirs";
                s.HouseRules.TrainLane[p] = 1; // main street, trees close on both sides
                s.HouseRules.TrainWait[p] = 70;
                yield return Frames(3);
                var stop = WorldSpace.FromMilli(StreamPlaces.Stop(s, d, p, 1));
                Play(stop, 20f);
                Assert.IsNull(trains.Engine(p), "no train before its time");
                int came = s.Tick + s.HouseRules.TrainWait[p];
                var sheet = new Sheet(3, 4, 640, 360);
                foreach (int t in new[] { -46, -36, -26, -14, -4, 2, 10, 20, 30, 40, 52, 66 })
                {
                    while (s.Tick < came + t) yield return Frames(1);
                    sheet.Add();
                    var engine = trains.Engine(p);
                    if (t == -26 || t == 2) Assert.IsNotNull(engine, "tick " + t + ": the train is seen");
                    if (t == 2)
                    {
                        Assert.Less((engine.position - stop).magnitude, 4.5f, "it stands beside the stop");
                        Assert.GreaterOrEqual(s.Units.Count(u => u.Owner == p && units.TryGet(u.Id, out var v) && (v.Current - stop).sqrMagnitude < 49f && (v.transform.position - v.Current).magnitude > 0.5f), 8, "the soldiers are on their way from its cars");
                    }
                    if (t == 66) Assert.IsNull(engine, "it has left");
                    if (t == -26 || t == 2 || t == 40) yield return Shot("train-" + who + "-" + t);
                    if (t == 10) { Play(stop, 12f); yield return Frames(1); yield return Shot("train-" + who + "-near"); Play(stop, 20f); }
                }
                sheet.Save("train-" + who);
            }
        }

        // The tiles whose middle a flat drawn sheet covers. Where its uv.x is below zero the sheet draws nothing.
        static HashSet<int> Covered(Mesh sheet, int width)
        {
            var v = sheet.vertices; var t = sheet.triangles; var uv = new List<Vector2>();
            sheet.GetUVs(0, uv);
            var on = new HashSet<int>();
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = v[t[i]], b = v[t[i + 1]] - a, c = v[t[i + 2]] - a;
                float area = b.x * c.z - c.x * b.z;
                if (Mathf.Abs(area) < 1e-6f) continue;
                for (int y = Mathf.FloorToInt(a.z + Mathf.Min(0f, b.z, c.z)); y <= a.z + Mathf.Max(0f, b.z, c.z); y++)
                    for (int x = Mathf.FloorToInt(a.x + Mathf.Min(0f, b.x, c.x)); x <= a.x + Mathf.Max(0f, b.x, c.x); x++)
                    {
                        float px = x + 0.5f - a.x, pz = y + 0.5f - a.z;
                        float p = (px * c.z - c.x * pz) / area, q = (b.x * pz - px * b.z) / area;
                        if (p >= 0f && q >= 0f && p + q <= 1f && uv[t[i]].x * (1f - p - q) + uv[t[i + 1]].x * p + uv[t[i + 2]].x * q >= 0f) on.Add(y * width + x);
                    }
            }
            return on;
        }

        // A map's event from before its warning until after it is over, with what must hold of its drawing on the quiet map.
        // Saves a sheet from the height the camera shows it at, one from nearer, and full pictures of the named moments.
        IEnumerator Event(MapLayout layout, float near, System.Action<MatchRunner> holds, params (string name, System.Func<MatchState, bool> when)[] moments)
        {
            yield return Core(layout);
            playFov = Camera.main.fieldOfView;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var s = runner.Match.State; var d = runner.Match.Defs;
            var site = s.Map.Features.Events[0];
            var focus = new Vector3(site.Focus.X + 0.5f, 0f, site.Focus.Y + 0.5f);
            Play(focus, 34f);
            yield return Frames(30);
            yield return Shot(layout + "-0-quiet");
            holds(runner);
            MapEventSystem.StartIn(s, 0, MapEventSystem.Def(d, site).warningTicks);
            var wide = new Sheet(4, 3, 480, 270); var close = new Sheet(4, 3, 480, 270);
            for (int i = 0; i < moments.Length; i++)
            {
                for (int f = 0; f < 2400 && !moments[i].when(s); f++) yield return Frames(1);
                Assert.IsTrue(moments[i].when(s), layout + ": " + moments[i].name);
                Play(focus, 34f);
                yield return Frames(1);
                wide.Add();
                bool full = moments[i].name.Length > 0;
                if (full) yield return Shot(layout + "-" + (i + 1) + "-" + moments[i].name);
                Play(focus, near);
                yield return Frames(1);
                close.Add();
                if (full) yield return Shot(layout + "-" + (i + 1) + "-" + moments[i].name + "-near");
            }
            wide.Save(layout + "-wide"); close.Save(layout + "-close");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheFloodRisesAndDrains()
        {
            // The middle ford lies half way down the line; the front is where the rules say it is, in tiles.
            System.Func<MatchState, bool> Front(float tiles) { return s => s.Lane.Events.Sites[0].Phase == MapEventPhase.Active && s.Lane.Events.Sites[0].Front >= tiles * Geo.Tile; }
            int passed = 0;
            System.Func<MatchState, bool> After(int ticks) { return s => { var st = s.Lane.Events.Sites[0]; if (st.Phase == MapEventPhase.Active) { passed = s.Tick; return false; } return s.Tick >= passed + ticks; }; }
            // Each line's water covers the river's tiles that the rules flood there, and no dry one.
            void Holds(MatchRunner runner)
            {
                var map = runner.Match.State.Map; var site = map.Features.Events[0];
                long wide = MapEventSystem.Def(runner.Match.Defs, site).halfWidth;
                var beds = runner.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name == "Flood").Select(f => Covered(f.sharedMesh, map.Width)).ToArray();
                Assert.AreEqual(site.Lines.Length, beds.Length);
                for (int l = 0; l < beds.Length; l++)
                {
                    MapEventSystem.Ends(site, l, out var from, out var to);
                    var a = new Vector2(from.X, from.Y); var dir = new Vector2(to.X, to.Y) - a; float len = dir.magnitude; dir /= len;
                    int wet = 0, dry = 0, missed = 0;
                    for (int i = 0; i < map.Width * map.Height; i++)
                    {
                        var t = map.At(i % map.Width, i / map.Width);
                        var p = new Vector2(i % map.Width + 0.5f, i / map.Width + 0.5f) * Geo.Tile - a;
                        float along = Vector2.Dot(p, dir), across = dir.x * p.y - dir.y * p.x;
                        bool floods = (t == Sim.Terrain.Water || t == Sim.Terrain.Ford) && along >= 0f && along <= len && Mathf.Abs(across) <= wide;
                        if (floods) wet++;
                        if (floods && !beds[l].Contains(i)) missed++;
                        if (!floods && t != Sim.Terrain.Bridge && beds[l].Contains(i)) dry++;
                    }
                    Debug.Log("[machines] flood line " + l + ": " + wet + " tiles flood; the drawn water leaves out " + missed + " of them and covers " + dry + " dry ones");
                    Assert.LessOrEqual(missed, GraphicsQuality.Low ? 6 : 4, "the drawn flood covers what the rules flood"); // tiles on the bank's very line; Low draws the bank coarser (five of 730)
                    Assert.LessOrEqual(dry, GraphicsQuality.Low ? 3 : 1, "and nothing else");
                }
            }
            yield return Event(MapLayout.Splitwater, 16f, Holds,
                ("warning", s => s.Lane.Events.Sites[0].Phase == MapEventPhase.Warning && s.Lane.Events.Sites[0].NextStart - s.Tick < 60),
                ("", Front(68f)), ("front", Front(77f)), ("", Front(86f)), ("body", Front(110f)), ("", Front(135f)),
                ("tail", Front(141f)), ("", Front(147f)), ("drains", Front(154f)), ("", Front(165f)), ("", Front(185f)), ("over", After(30)));
        }

        // The flood is drawn after the fog of war's sheet and takes the fog on itself: out of sight it is as dark as the land.
        [UnityTest, Timeout(600000)]
        public IEnumerator TheFloodLiesUnderTheFogOfWar()
        {
            FogOfWar.Force = true;
            yield return Core(MapLayout.Splitwater);
            playFov = Camera.main.fieldOfView;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var s = runner.Match.State; var d = runner.Match.Defs;
            var man = Field(s, d, "deputy", runner.HumanPlayer, 1, new Vec2i(54500, 62500)); // on the bank, by the middle ford
            hold = () => man.Pos = new Vec2i(54500, 62500);
            var site = s.Lane.Events.Sites[0];
            MapEventSystem.StartIn(s, 0, 5);
            for (int f = 0; f < 600 && !(site.Phase == MapEventPhase.Active && site.Front > 110000); f++) yield return Frames(1);
            Play(new Vector3(63.5f, 0f, 63.5f), 34f);
            yield return Frames(20);
            var t = See(1366, 768);
            float Bright(float x, float z)
            {
                var cam = Camera.main;
                cam.targetTexture = small; var at = cam.WorldToViewportPoint(new Vector3(x, 0f, z)); cam.targetTexture = null;
                return t.GetPixels((int)(at.x * 1366f) - 12, (int)(at.y * 768f) - 12, 25, 25).Average(c => c.grayscale);
            }
            float seen = Bright(57.5f, 66.5f), hidden = Bright(74.5f, 57.5f);
            Save(t, "Splitwater-fog");
            Debug.Log("[machines] the flood's brightness in sight " + seen.ToString("0.000") + ", out of sight " + hidden.ToString("0.000"));
            Assert.Less(hidden, seen * 0.8f, "the flood is darker where nobody sees it");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheIceBreaksAndFreezesOver()
        {
            int opened = 0;
            System.Func<MatchState, bool> Open(int ticks) { return s => { var st = s.Lane.Events.Sites[0]; if (st.Phase != MapEventPhase.Active) { opened = s.Tick; return false; } return s.Tick >= opened + ticks; }; }
            System.Func<MatchState, bool> Left(int ticks) { return s => s.Lane.Events.Sites[0].Phase == MapEventPhase.Active && s.Lane.Events.Sites[0].EndsAt - s.Tick <= ticks; }
            int shut = 0;
            System.Func<MatchState, bool> After(int ticks) { return s => { if (s.Lane.Events.Sites[0].Phase == MapEventPhase.Active) { shut = s.Tick; return false; } return s.Tick >= shut + ticks; }; }
            // The open water covers the tiles the rules shut, no other, and every floe lies in it.
            void Holds(MatchRunner runner)
            {
                var map = runner.Match.State.Map;
                var shutTiles = new HashSet<int>(MapEventSystem.Zone(runner.Match.State, runner.Match.Defs, 0));
                var water = Covered(runner.GetComponentsInChildren<MeshFilter>(true).First(f => f.name == "Open water").sharedMesh, map.Width);
                var floes = runner.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(f => f.name == "Floes").sharedMesh;
                var at = floes.vertices; var adrift = new Vector3[at.Length];
                floes.GetBlendShapeFrameVertices(0, 0, adrift, null, null);
                float off = 0f;
                for (int i = 0; i < at.Length; i++)
                    foreach (var p in new[] { at[i], at[i] + adrift[i] })
                    {
                        float near = 9f; // how far beyond the nearest tile of ice
                        for (int y = (int)p.z - 1; y <= (int)p.z + 1; y++)
                            for (int x = (int)p.x - 1; x <= (int)p.x + 1; x++)
                                if (map.At(x, y) == Sim.Terrain.Ice) near = Mathf.Min(near, new Vector2(Mathf.Max(0f, x - p.x, p.x - x - 1f), Mathf.Max(0f, y - p.z, p.z - y - 1f)).magnitude);
                        off = Mathf.Max(off, near);
                    }
                Debug.Log("[machines] ice: " + shutTiles.Count + " tiles shut; the open water leaves out " + shutTiles.Count(i => !water.Contains(i)) + " of them (the creek's ends are drawn round) and covers " + water.Count(i => !shutTiles.Contains(i))
                    + " others; " + at.Length + " corners of floes, the farthest " + off.ToString("0.00") + " tiles beyond a tile of ice; " + floes.triangles.Length / 3 + " triangles");
                Assert.LessOrEqual(shutTiles.Count(i => !water.Contains(i)), 14, "the open water covers what the rules shut");
                Assert.AreEqual(0, water.Count(i => !shutTiles.Contains(i)), "and nothing else");
                Assert.Less(off, 0.3f, "no floe lies on the snow");
            }
            yield return Event(MapLayout.LongwinterHollow, 14f, Holds,
                ("", s => s.Lane.Events.Sites[0].Phase == MapEventPhase.Warning), ("warning", s => s.Lane.Events.Sites[0].NextStart - s.Tick < 40),
                ("", s => s.Lane.Events.Sites[0].NextStart - s.Tick < 4 || s.Lane.Events.Sites[0].Phase == MapEventPhase.Active),
                ("", Open(3)), ("opens", Open(8)), ("", Open(20)), ("open", Open(100)), ("", Left(30)), ("closing", Left(12)), ("", Left(3)), ("", After(6)), ("over", After(30)));
        }
    }
}
