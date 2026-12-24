using System.Collections;
using System.Collections.Generic;
using System.IO;
using AgeOfVillages.Sim;
using AgeOfVillages.View.Cine;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The fog of war: enemies, their town and what they do show only in sight of the viewer's side, on the ground and on
    // the minimap; halls and lane towers stand there from the start without telling news; a town scouted and left stays
    // as it was last seen; the viewer's own heroes always show. With AOV_FOG_SHOTS=<folder> pictures are saved (world
    // and HUD, 1366x768 and 1920x1080).
    public class FogOfWarViewTest
    {
        MatchRunner runner;
        HudController hud;
        RtsCamera rts;
        UnitViews units;
        BuildingViews buildings;
        PanelSettings settings;

        [UnitySetUp]
        public IEnumerator WaitForStartup()
        {
            FogOfWar.Force = null;
            yield return null;
        }

        [TearDown]
        public void Restore()
        {
            if (settings != null) { settings.targetTexture = null; settings.clearColor = false; settings = null; }
            FogOfWar.Force = false;
            FogOfWar.Mission = FogOfWar.MissionAsks = false;
            SetLast(null);
            typeof(MatchLaunch).GetProperty("Tutorial").SetValue(null, false);
            GraphicsQuality.EndPlay();
        }

        static void SetLast(SkirmishSetup setup) { typeof(SkirmishSetup).GetProperty("Last").SetValue(null, setup); }

        IEnumerator Start(MapLayout layout = MapLayout.Badlands)
        {
            yield return MatchScene.Load(layout);
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            hud = Object.FindAnyObjectByType<HudController>();
            rts = Object.FindAnyObjectByType<RtsCamera>();
            units = runner.GetComponent<UnitViews>();
            buildings = runner.GetComponent<BuildingViews>();
            // The intro plays without fog; this is about the match.
            if (CineDirector.Current != null) CineDirector.Current.Skip();
            yield return null;
            yield return Looks(2);
        }

        // Waits for the fog to look round this many times more.
        IEnumerator Looks(int n)
        {
            int target = FogOfWar.Current.Looks + n;
            float giveUp = Time.realtimeSinceStartup + 15f;
            while (FogOfWar.Current.Looks < target && Time.realtimeSinceStartup < giveUp) yield return null;
            Assert.GreaterOrEqual(FogOfWar.Current.Looks, target, "the fog looks round");
            yield return SimWait.Ticks(runner, 5); // and the figures go after their moment
        }

        int Me { get { return runner.HumanPlayer; } }

        // What every picture must hold to: nothing of the enemy's out of sight is there to see, hover, click or read.
        void CheckNothingLeaks(string when)
        {
            var s = runner.Match.State; var d = runner.Match.Defs;
            var problems = new List<string>();
            int hidden = 0, seen = 0;
            foreach (var u in s.Units)
            {
                Assert.IsTrue(units.TryGetAny(u.Id, out var any), when + ": every unit has a figure");
                bool there = units.TryGet(u.Id, out _);
                if (there != any.gameObject.activeSelf) problems.Add(any.name + " found " + there + " but active " + any.gameObject.activeSelf);
                var at = WorldSpace.FromMilli(u.Pos);
                if (u.Owner == Me) { if (!there) problems.Add("my own " + any.name + " is hidden"); continue; }
                if (there) seen++; else hidden++;
                // A figure may linger a moment at the edge: one well outside may not.
                if (there && !NearSight(at, 3)) problems.Add(any.name + " shows at " + at + " out of sight");
                if (!there && WellInSight(at)) problems.Add(any.name + " is in sight and hidden");
            }
            foreach (var b in s.Buildings)
            {
                if (b.Hp <= 0 || !buildings.TryGetAny(b.Id, out var v)) continue;
                var def = d.buildings[b.Def];
                if (b.Owner == Me) { if (!v.gameObject.activeSelf || !v.InSight) problems.Add("my own " + v.name + " is hidden"); continue; }
                bool ever = false;
                for (int y = 0; y < def.height; y++) for (int x = 0; x < def.width; x++) ever |= FogOfWar.Seen(new Vector3(b.Origin.X + x + 0.5f, 0f, b.Origin.Y + y + 0.5f));
                if (def.laneTier > 0)
                {
                    if (!v.gameObject.activeSelf) problems.Add(v.name + " stood there from the start and is hidden");
                    if (!ever && !v.AsStart) problems.Add(v.name + " was never seen and shows how it is doing");
                }
                else if (v.gameObject.activeSelf && !ever) problems.Add(v.name + " shows and was never seen");
                if (!ever && buildings.TryGetSeen(b.Id, out _)) problems.Add(v.name + " can be clicked and was never seen");
            }
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var u = HeroSystem.HeroUnit(s, s.Heroes[i]);
                var head = hud.Root.Q("minimap-head-" + i);
                bool shown = !head.ClassListContains("hidden");
                if (s.Heroes[i].Owner == Me) { if (u != null && !shown) problems.Add("my hero " + i + " is off the minimap"); }
                else if (u != null && shown && !NearSight(WorldSpace.FromMilli(u.Pos), 3)) problems.Add("enemy hero " + i + " is on the minimap out of sight");
            }
            if (problems.Count > 0) Assert.Fail(when + " (tick " + s.Tick + ", " + seen + " enemies in sight, " + hidden + " hidden):\n" + string.Join("\n", problems));
            Debug.Log("[fog] " + when + ": tick " + s.Tick + ", " + seen + " of theirs in sight, " + hidden + " hidden");
        }

        // Gun smoke of a fight nobody sees glowed through the fog and gave the fight away (24 Dec).
        [UnityTest]
        public IEnumerator SmokeOfAFightOutOfSightDoesNotShow()
        {
            yield return Start();
            var fx = runner.GetComponent<CombatEffects>();
            var far = WorldSpace.TileCenter(runner.Match.State.Map.TownHalls[1 - Me]);
            var near = WorldSpace.TileCenter(runner.Match.State.Map.TownHalls[Me]);
            Assert.IsFalse(FogOfWar.Sees(far)); Assert.IsTrue(FogOfWar.Sees(near));
            runner.Paused = true;
            yield return null;
            int before = fx.ParticlesAlive;
            fx.Muzzle(far, far + Vector3.right * 3f, 0.4f, Color.white);
            fx.Fog(far, 1f, 4, Color.white);
            Assert.AreEqual(before, fx.ParticlesAlive, "out of sight");
            fx.Fog(near, 1f, 4, Color.white);
            Assert.AreEqual(before + 4, fx.ParticlesAlive, "in sight");
            fx.Muzzle(near, near + Vector3.right * 3f, 0.4f, Color.white);
            Assert.AreEqual(before + 4 + CombatEffects.SoldierSmoke, fx.ParticlesAlive, "a soldier's shot leaves one cloud, or a big fight vanishes in smoke");
        }

        static bool NearSight(Vector3 at, int tiles)
        {
            for (int y = -tiles; y <= tiles; y++) for (int x = -tiles; x <= tiles; x++) if (FogOfWar.Sees(at + new Vector3(x, 0f, y))) return true;
            return false;
        }

        static bool WellInSight(Vector3 at)
        {
            for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) if (!FogOfWar.Sees(at + new Vector3(x, 0f, y))) return false;
            return true;
        }

        void CheckOwnHeads(string when)
        {
            var s = runner.Match.State;
            var glyphs = hud.Root.Q("minimap-glyphs");
            var at = new List<Vector2>();
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                if (s.Heroes[i].Owner != Me || HeroSystem.HeroUnit(s, s.Heroes[i]) == null) continue;
                var head = hud.Root.Q("minimap-head-" + i);
                Assert.IsFalse(head.ClassListContains("hidden"), when + ": my hero " + i + " is on the minimap");
                foreach (var mark in hud.Root.Query<VisualElement>(className: "objective-mark").ToList())
                    if (mark.parent == glyphs.parent) Assert.Less(mark.parent.IndexOf(mark), mark.parent.IndexOf(glyphs), when + ": " + mark.name + " lies under the heads");
                var c = new Vector2(head.style.left.value.value, head.style.top.value.value);
                foreach (var other in at) Assert.GreaterOrEqual((other - c).magnitude, 9.9f, when + ": my heroes do not cover each other");
                at.Add(c);
            }
            Assert.Greater(at.Count, 0);
        }

        // ---------------- a whole match from one side ----------------

        [UnityTest, Timeout(900000)]
        public IEnumerator NothingOfTheEnemysShowsOutOfSight()
        {
            FogOfWar.Force = true;
            yield return Start();
            Assert.IsTrue(FogOfWar.On);
            var s = runner.Match.State;
            CheckNothingLeaks("start");
            CheckOwnHeads("start");
            Assert.IsFalse(hud.Root.Q("minimap-hall-" + (1 - Me)).ClassListContains("hidden"), "their hall stands on the minimap from the start");
            Assert.IsFalse(hud.Root.Q("minimap-hall-" + Me).ClassListContains("hidden"));
            var home = WorldSpace.TileCenter(s.Map.TownHalls[Me]); var theirs = WorldSpace.TileCenter(s.Map.TownHalls[1 - Me]);
            yield return Shot(home, 24f, "1-start-home");
            yield return Shot(home + (theirs - home).normalized * 14f, 34f, "1-start-edge");
            yield return Shot(theirs, 30f, "1-start-enemy-town");

            runner.DebugBotPlaysHuman = true;
            long worst = 0; double ms = 0, most = 0; int frames = 0;
            for (int part = 0; part < 4; part++)
            {
                for (int i = 0; i < 75 && s.Winner == Winner.None; i++)
                {
                    runner.DebugFastForward(20);
                    for (int f = 0; f < 3; f++)
                    {
                        yield return null;
                        var fog = FogOfWar.Current;
                        if (i > 5) { worst = System.Math.Max(worst, fog.LastBytes); ms += fog.LastMs; most = System.Math.Max(most, fog.LastMs); frames++; }
                    }
                }
                if (s.Winner != Winner.None) break;
                yield return Looks(2);
                CheckNothingLeaks("part " + part);
                CheckOwnHeads("part " + part);
                CheckSounds();
            }
            Debug.Log("[fog] " + (ms / Mathf.Max(1, frames)).ToString("0.000") + " ms a frame over " + frames + " frames, most " + most.ToString("0.000") + " ms, most bytes " + worst);
            Assert.Less(ms / Mathf.Max(1, frames), 1.5, "the fog's frame work in the editor");
            var fight = home;
            foreach (var u in s.Units) if (u.Owner == Me && u.IsHero) { fight = WorldSpace.FromMilli(u.Pos); if (u.TargetEntityId != 0) break; }
            yield return Shot(fight, 24f, "2-mid-hero");
            yield return Shot((home + theirs) * 0.5f, 45f, "2-mid-middle");
            yield return Shot(theirs, 30f, "2-mid-enemy-town");
        }

        // Every sound of the tick is heard where the viewer sees, or told to both sides.
        void CheckSounds()
        {
            var ev = new AudioEvents(AudioTuning.Load());
            ev.Reset(runner.Match, Me);
            var list = new List<AudioEvent>();
            for (int i = 0; i < 20; i++) { runner.DebugFastForward(1); ev.Collect(runner.Match, list); }
            foreach (var e in list)
                if (!e.Global && e.Sound != Sound.TrainRumble && e.Sound != Sound.TowerFell)
                    Assert.IsTrue(FogOfWar.Sees(e.Pos), e.Sound + " is heard from " + e.Pos + " out of sight");
        }

        // ---------------- scouted, then left ----------------

        Unit OwnHero()
        {
            foreach (var u in runner.Match.State.Units) if (u.Owner == Me && u.IsHero) return u;
            return null;
        }

        // Keeps the scout at a spot for some ticks, unhurt.
        IEnumerator Hold(Unit scout, Vec2i at, int ticks)
        {
            for (int i = 0; i < ticks; i++) { scout.Pos = at; scout.Hp = scout.MaxHp; yield return SimWait.Ticks(runner, 1); }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ATownScoutedAndLeftStaysAsItWasLastSeen()
        {
            FogOfWar.Force = true;
            yield return Start();
            var s = runner.Match.State; var d = runner.Match.Defs;
            runner.DebugBotPlaysHuman = true;
            for (int i = 0; i < 60; i++) { runner.DebugFastForward(20); yield return null; }
            yield return Looks(2);
            var theirs = s.Map.TownHalls[1 - Me];
            var scout = OwnHero();
            Assert.IsNotNull(scout);
            var home = scout.Pos;
            var there = new Vec2i(theirs.X * Geo.Tile + 1500, theirs.Y * Geo.Tile - 2500);
            yield return Hold(scout, there, 12);
            yield return Shot(WorldSpace.FromMilli(there), 30f, "3-scouted", () => { scout.Pos = there; scout.Hp = scout.MaxHp; });
            yield return Hold(scout, there, 6);
            var known = new List<Building>();
            foreach (var b in s.Buildings)
                if (b.Owner != Me && d.buildings[b.Def].laneTier <= 0 && buildings.TryGetSeen(b.Id, out _)) known.Add(b);
            Assert.Greater(known.Count, 1, "the scout sees their town");

            yield return Hold(scout, home, 4);
            yield return Looks(2);
            int left = 0;
            Building gone = null;
            foreach (var b in known)
            {
                if (!buildings.TryGet(b.Id, out var v)) continue; // fell meanwhile
                if (v.InSight) continue;
                left++;
                Assert.IsTrue(v.gameObject.activeSelf, "still shown");
                Assert.IsFalse(buildings.TryGetSeen(b.Id, out _), "no bar and no click");
                gone = b;
            }
            Assert.Greater(left, 0, "their town is out of sight again");
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot(WorldSpace.FromMilli(there), 30f, "4-left");

            // One of them falls while nobody looks: it stands in memory until somebody does.
            buildings.TryGetAny(gone.Id, out var view);
            gone.Hp = 0;
            s.Buildings.Remove(gone);
            yield return SimWait.Ticks(runner, 3);
            Assert.IsTrue(view != null && view.gameObject.activeSelf && !view.Fallen, "it stands as last seen");
            Assert.Contains(view, buildings.Remembered);
            var at = new Vec2i(gone.Origin.X * Geo.Tile + 500, gone.Origin.Y * Geo.Tile - 1500);
            yield return Hold(scout, at, 12);
            yield return null;
            Assert.IsTrue(view == null, "it is gone once somebody looks");
        }

        // ---------------- the three states side by side ----------------

        // In sight, seen before and never seen in one picture, on a coloured map, a wet one and the nearly colourless
        // ones; and their mean colours must lie apart.
        [UnityTest, Timeout(900000)]
        public IEnumerator TheThreeStatesCanBeToldApart([Values(MapLayout.Badlands, MapLayout.Splitwater, MapLayout.HoarfrostPass, MapLayout.BitterFlats, MapLayout.AshfallCaldera)] MapLayout layout)
        {
            FogOfWar.Force = true;
            yield return Start(layout);
            var s = runner.Match.State;
            var scout = OwnHero();
            var hall = s.Map.TownHalls[Me]; var other = s.Map.TownHalls[1 - Me];
            var dir = new Vector2(other.X - hall.X, other.Y - hall.Y).normalized;
            Vec2i Along(float tiles) { return new Vec2i((int)((hall.X + dir.x * tiles) * Geo.Tile), (int)((hall.Y + dir.y * tiles) * Geo.Tile)); }
            // Out to a spot none of ours sees, then back by about its sight.
            float far = 36f;
            while (far < 80f && NearSight(WorldSpace.FromMilli(Along(far)), 8)) far += 4f;
            yield return Hold(scout, Along(far), 8);
            var stay = Along(far - 15f);
            yield return Hold(scout, stay, 8);
            var look = WorldSpace.FromMilli(Along(far));
            System.Action keep = () => { scout.Pos = stay; scout.Hp = scout.MaxHp; };
            yield return Shot(look, 40f, "5-states-" + layout, keep);
            if (layout == MapLayout.Badlands)
            {
                GraphicsQuality.Apply(GraphicsQuality.Level.Low);
                yield return Shot(look, 40f, "5-states-low", keep);
                GraphicsQuality.Apply(GraphicsQuality.Level.High);
            }
            yield return Hold(scout, stay, 4);

            // The same view with the fog and without it, tile by tile, sorted by what the fog says of them.
            var cam = Camera.main;
            rts.LookAt(look, 40f);
            yield return null;
            var fogged = Photo(cam);
            var state = new int[s.Map.Width * s.Map.Height];
            for (int y = 0; y < s.Map.Height; y++)
                for (int x = 0; x < s.Map.Width; x++)
                {
                    var world = new Vector3(x + 0.5f, 0f, y + 0.5f);
                    state[y * s.Map.Width + x] = WellInSight(world) ? 2 : NearSight(world, 2) ? -1 : FogOfWar.Seen(world) ? 1 : NearSeen(world, 2) ? -1 : 0;
                }
            FogOfWar.Force = false;
            yield return null; yield return null;
            rts.LookAt(look, 40f);
            var clear = Photo(cam);
            FogOfWar.Force = true;
            float[] light = new float[3], plain = new float[3], chroma = new float[3]; var n = new int[3];
            for (int i = 0; i < state.Length; i++)
            {
                var p = cam.WorldToViewportPoint(new Vector3(i % s.Map.Width + 0.5f, 0f, i / s.Map.Width + 0.5f));
                if (state[i] < 0 || p.z <= 0f || p.x < 0.02f || p.x > 0.98f || p.y < 0.02f || p.y > 0.98f) continue;
                int px = (int)(p.x * 960f), py = (int)(p.y * 540f), k = state[i];
                var c = fogged.GetPixel(px, py);
                light[k] += c.grayscale; plain[k] += clear.GetPixel(px, py).grayscale; n[k]++;
                chroma[k] += Mathf.Max(c.r, c.g, c.b) - Mathf.Min(c.r, c.g, c.b);
            }
            Object.Destroy(fogged); Object.Destroy(clear);
            for (int k = 0; k < 3; k++)
            {
                Assert.Greater(n[k], 10, layout + ": ground in state " + k + " is in the picture");
                chroma[k] /= n[k]; light[k] /= plain[k];
            }
            Debug.Log("[fog] " + layout + ": light kept never " + light[0].ToString("0.00") + ", before " + light[1].ToString("0.00") + ", in sight " + light[2].ToString("0.00")
                + "; colour never " + chroma[0].ToString("0.000") + ", before " + chroma[1].ToString("0.000") + ", in sight " + chroma[2].ToString("0.000"));
            Assert.Less(chroma[0], 0.035f, layout + ": never seen is black and white");
            // Snow has no colour of its own to keep: there the light has to tell them apart.
            Assert.IsTrue(chroma[1] > chroma[0] + 0.04f || light[1] > light[0] + 0.15f, layout + ": seen before is told from never seen");
            Assert.Greater(light[2], 0.9f, layout + ": in sight is as it is");
            Assert.Less(light[1], 0.92f, layout + ": seen before is darker than in sight");
            Assert.Less(light[0], light[1] - 0.08f, layout + ": never seen is darker still");
            Assert.Greater(light[0], 0.3f, layout + ": and not black");
        }

        static bool NearSeen(Vector3 at, int tiles)
        {
            for (int y = -tiles; y <= tiles; y++) for (int x = -tiles; x <= tiles; x++) if (FogOfWar.Seen(at + new Vector3(x, 0f, y))) return true;
            return false;
        }

        static Texture2D Photo(Camera cam)
        {
            var rt = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32);
            var was = cam.targetTexture;
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = was;
            var t = Read(rt);
            rt.Release(); Object.Destroy(rt);
            return t;
        }

        // ---------------- when there is no fog ----------------

        [UnityTest, Timeout(600000)]
        public IEnumerator TheSwitchTheTutorialACutsceneAndTheEnd()
        {
            SetLast(new SkirmishSetup { HouseRules = "", Layout = MapLayout.Badlands });
            yield return Start();
            Assert.IsTrue(FogOfWar.On, "on by default");
            int enemy = -1;
            foreach (var u in runner.Match.State.Units) if (u.Owner == 1 - Me && u.IsHero) { enemy = u.Id; break; }
            Assert.IsFalse(units.TryGet(enemy, out _));
            Assert.IsTrue(units.TryGetAny(enemy, out var figure));
            Assert.IsFalse(figure.gameObject.activeSelf);

            // A cutscene shows everything, and afterwards the enemy is as hidden as before.
            Assert.IsTrue(CineDirector.Attach().Play("intro", null), "a scene plays");
            yield return null; yield return null;
            Assert.IsFalse(FogOfWar.On, "no fog in a cutscene");
            Assert.IsTrue(figure.gameObject.activeSelf);
            CineDirector.Current.Skip();
            yield return null; yield return null;
            Assert.IsTrue(FogOfWar.On, "back after it");
            yield return SimWait.Ticks(runner, 5);
            Assert.IsFalse(units.TryGet(enemy, out _), "hidden again");

            // The tutorial and a training mission: none, unless the mission asks.
            typeof(MatchLaunch).GetProperty("Tutorial").SetValue(null, true);
            yield return null; yield return null;
            Assert.IsFalse(FogOfWar.On, "no fog in the tutorial");
            typeof(MatchLaunch).GetProperty("Tutorial").SetValue(null, false);
            FogOfWar.Mission = true;
            yield return null; yield return null;
            Assert.IsFalse(FogOfWar.On, "no fog in a training mission");
            FogOfWar.MissionAsks = true;
            yield return null; yield return null;
            Assert.IsTrue(FogOfWar.On, "a mission that asks has it");
            FogOfWar.Mission = FogOfWar.MissionAsks = false;

            // The match is over: everything shows.
            runner.Match.State.Winner = Me == 0 ? Winner.Player0 : Winner.Player1;
            yield return null; yield return null;
            Assert.IsFalse(FogOfWar.On, "no fog over a finished match");
            Assert.IsTrue(figure.gameObject.activeSelf);

            // The switch on the match setup.
            SetLast(new SkirmishSetup { HouseRules = "", Layout = MapLayout.Badlands, FogOfWar = false });
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted(4);
            Assert.IsFalse(FogOfWar.On, "switched off");
            foreach (var v in Object.FindAnyObjectByType<BuildingViews>().Shown) Assert.IsTrue(v.gameObject.activeSelf, v.name);
        }

        // ---------------- pictures ----------------

        IEnumerator Shot(Vector3 at, float height, string name, System.Action each = null)
        {
            var folder = System.Environment.GetEnvironmentVariable("AOV_FOG_SHOTS");
            if (string.IsNullOrEmpty(folder)) yield break;
            Directory.CreateDirectory(folder);
            foreach (var size in new[] { new Vector2Int(1366, 768), new Vector2Int(1920, 1080) })
            {
                rts.LookAt(at, height);
                settings = hud.GetComponent<UIDocument>().panelSettings;
                var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                settings.targetTexture = rt; settings.clearColor = true; settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
                float until = Time.realtimeSinceStartup + 0.6f;
                while (Time.realtimeSinceStartup < until) { each?.Invoke(); yield return null; }
                var cam = Camera.main;
                var world = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                var before = cam.targetTexture;
                cam.targetTexture = world; cam.Render(); cam.targetTexture = before;
                var ta = Read(world); var tb = Read(rt);
                var pa = ta.GetPixels32(); var pb = tb.GetPixels32();
                for (int i = 0; i < pa.Length; i++)
                {
                    float k = 1f - pb[i].a / 255f;
                    pa[i] = new Color32((byte)Mathf.Clamp(pb[i].r + pa[i].r * k, 0, 255), (byte)Mathf.Clamp(pb[i].g + pa[i].g * k, 0, 255), (byte)Mathf.Clamp(pb[i].b + pa[i].b * k, 0, 255), 255);
                }
                ta.SetPixels32(pa); ta.Apply();
                File.WriteAllBytes(Path.Combine(folder, name + "-" + size.x + ".png"), ta.EncodeToPNG());
                Object.Destroy(ta); Object.Destroy(tb);
                settings.targetTexture = null; settings.clearColor = false;
                yield return null;
                world.Release(); Object.Destroy(world); rt.Release(); Object.Destroy(rt);
            }
        }

        static Texture2D Read(RenderTexture rt)
        {
            var active = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply();
            RenderTexture.active = active;
            return t;
        }
    }
}
