using System.Collections;
using System.IO;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // Hero paths round (Badlands): the signature visuals in a fight, staged directly: the Wrangler on Lasso Hand at its
    // first mark and at full, two enemy heroes beside it, its Lasso ready. A cast draws the brass double ring (bigger at
    // full, with a spark) and a second rope to the second target; a signature buff draws a coloured ring under the unit
    // (brass armor, green speed, red damage). With AOV_TEXT_SHOTS=<folder> each is also written there as a PNG.
    public class HeroPathVisualsTest
    {
        const int ShotWidth = 1366, ShotHeight = 768;

        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [TearDown]
        public void Unpin() { MatchRunner.PinComps = null; }

        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_TEXT_SHOTS"); } }

        static void Render(Camera cam, RenderTexture rt)
        {
            var old = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = old;
        }

        static void Shot(Camera cam, RenderTexture rt, string name)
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

        // An open tile near the map's middle.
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

        static int PathIndex(GameDefs d, int heroDef, string id)
        {
            for (int k = 0; k < BuildPaths.Count(d, heroDef); k++) if (BuildPaths.Get(d, heroDef, k).id == id) return k;
            return -1;
        }

        // Direct test writes: the wrangler at the middle with its Lasso ready and two enemy heroes 2.5 tiles either side;
        // every other hero parked at its own hall.
        static void Stage(MatchState s, HeroState w, Vec2i at)
        {
            var wu = HeroSystem.HeroUnit(s, w);
            foreach (var other in s.Heroes)
            {
                var ou = HeroSystem.HeroUnit(s, other);
                if (ou == null || ou == wu) continue;
                var hall = s.Map.TownHalls[other.Owner];
                ou.Pos = Geo.TileCenter(new TilePos(hall.X + 1, hall.Y + 4));
            }
            wu.Pos = at;
            wu.MaxHp = wu.Hp = 5000;
            for (int i = 1; i <= 2; i++)
            {
                var fu = HeroSystem.HeroUnit(s, Teams.At(s, 1, i));
                fu.Pos = new Vec2i(at.X + (i == 1 ? 2500 : -2500), at.Y);
                fu.MaxHp = fu.Hp = 5000;
                fu.StunTicks = 0;
            }
            if (!Abilities.CanFireIn(w.Mode)) w.Mode = HeroMode.Fight;
            var t = TeamSystem.Of(s, w);
            t.AbilityCooldown = 0;
            t.QuietTicks = 10000;
            var g = SupportSystem.Of(s, w);
            if (g != null) g.Grit = 1000000;
        }

        [UnityTest]
        public IEnumerator SignatureCastRingsTheSecondRopeAndBuffRingsShow()
        {
            MatchRunner.PinComps = new[] { "hardriders", TeamComps.Classic };
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.DebugFastForward(400); // the heroes out of town and on their lanes
            yield return SimWait.Ticks(runner, 2);
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            var effects = Object.FindAnyObjectByType<CombatEffects>();
            var cam = Camera.main;
            Assert.IsNotNull(effects);
            Assert.IsNotNull(cam);
            var m = runner.Match;
            var s = m.State; var d = m.Defs;
            HeroState w = null;
            for (int k = 0; k < s.TeamSize; k++)
            {
                var h = Teams.At(s, 0, k);
                if (h != null && d.heroes[h.Def].id == "wrangler") w = h;
            }
            Assert.IsNotNull(w, "the Hard Riders have the Wrangler");
            int path = PathIndex(d, w.Def, "lassohand");
            Assert.GreaterOrEqual(path, 0);
            var items = BuildPaths.Items(s, d, w.Def, path);
            var sp = s.Shop.Players[0];
            var at = Centre(s);
            var ground = WorldGround.On(WorldSpace.FromMilli(at));
            var rt = new RenderTexture(ShotWidth, ShotHeight, 24);

            for (int stage = 1; stage <= 2; stage++)
            {
                runner.Paused = true;
                sp.Path[w.Slot] = path; // direct test writes
                foreach (var it in items.Take(stage == 1 ? 3 : 6)) if (!w.Items.Contains(it)) { w.Items.Add(it); sp.Sold++; }
                Assert.AreEqual(stage, Signatures.Stage(s, d, w));
                Stage(s, w, at);
                // Let the views catch up with the moved heroes before the cast (the Lasso held back for these ticks).
                TeamSystem.Of(s, w).AbilityCooldown = 6;
                rts.LookAt(ground, 15f);
                runner.Paused = false;
                yield return SimWait.Ticks(runner, 3);
                Stage(s, w, at);
                // The cast: wait for the tick it lands on.
                bool cast = false;
                int second = 0, castStage = 0;
                string log = "";
                for (int i = 0; i < 20 && !cast; i++)
                {
                    yield return SimWait.Ticks(runner, 1);
                    var wu0 = HeroSystem.HeroUnit(s, w);
                    log += " | t" + s.Tick + " mode " + w.Mode + " cd " + TeamSystem.Of(s, w).AbilityCooldown + " stun " + (wu0 != null ? wu0.StunTicks : -1)
                        + " grit " + SupportSystem.HasGrit(s, d, w);
                    for (int e = 1; e <= 2; e++) { var fu = HeroSystem.HeroUnit(s, Teams.At(s, 1, e)); log += " foe" + e + " " + (fu == null || wu0 == null ? "none" : (fu.Hp + "hp d" + (int)System.Math.Sqrt(Geo.DistSq(fu.Pos, wu0.Pos)))); }
                    foreach (var c in s.Shop.Casts)
                        if (c.Hero == w.Index) { cast = true; second = c.Second; castStage = c.Stage; }
                }
                Assert.IsTrue(cast, "the Wrangler's Lasso went off at stage " + stage + log);
                Assert.AreEqual(stage, castStage);
                Assert.AreNotEqual(0, second, "Lasso Hand ropes a second target at stage " + stage);
                runner.Paused = true;
                // The ring grows over its life: a few frames in, then the shot.
                for (int f = 0; f < 5; f++) { Render(cam, rt); yield return null; }
                Assert.Greater(effects.Live, 0, "the cast left effects on screen");
                Shot(cam, rt, stage == 1 ? "path-cast-mark" : "path-cast-full");
                runner.Paused = false;
            }

            // A buff of each colour on three of the posse standing at the middle, once the casts' rings have faded.
            TeamSystem.Of(s, w).AbilityCooldown = 2000;
            runner.Paused = true;
            for (float until = Time.realtimeSinceStartup + 4f; effects.Live > 0 && Time.realtimeSinceStartup < until;) yield return null;
            var stats = new[] { BuffStat.Armor, BuffStat.Speed, BuffStat.Damage };
            int placed = 0;
            for (int k = 0; k < s.TeamSize && placed < 3; k++)
            {
                var h = Teams.At(s, 0, k);
                var hu = HeroSystem.HeroUnit(s, h);
                if (hu == null || h == w) continue;
                hu.Pos = new Vec2i(at.X + (placed - 1) * 1600, at.Y + 4000); // direct test writes
                hu.MaxHp = hu.Hp = 5000;
                s.Shop.Buffs.Add(new PathBuff { UnitId = hu.Id, Stat = stats[placed], Percent = 20, Ticks = 600 });
                placed++;
            }
            Assert.AreEqual(3, placed);
            for (int i = 1; i <= 2; i++) HeroSystem.HeroUnit(s, Teams.At(s, 1, i)).Pos = Geo.TileCenter(new TilePos(s.Map.TownHalls[1].X + 1, s.Map.TownHalls[1].Y + 4));
            rts.LookAt(ground + new Vector3(0f, 0f, 4f), 12f);
            runner.Paused = false;
            yield return SimWait.Ticks(runner, 3);
            runner.Paused = true;
            for (int f = 0; f < 6; f++) { Render(cam, rt); yield return null; }
            Assert.AreEqual(3, s.Shop.Buffs.Count(b => b.Ticks > 0), "the three buffs still run");
            Shot(cam, rt, "path-buffs");
            runner.Paused = false;
            rt.Release();
            Object.Destroy(rt);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
