using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The camp on a won tower's spot, the people on the road to it, and the doors new soldiers come out of. Pictures as
    // CoreHudTest's (AOV_HOUSERULES_SHOTS): camp-<people>-<moment>; the "bare" ones are the same places without the camp.
    public class ForwardCampViewTest
    {
        MatchRunner runner;
        ForwardCampView camps;
        UnitViews units;
        UIDocument doc;
        RtsCamera rig;
        MatchState s;
        GameDefs d;
        int me;

        [TearDown]
        public void PutThingsBack() { typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null); FigureStyle.LevelOverride = null; }

        IEnumerator Start(string race, bool camp = true)
        {
            MatchLaunch.StartSkirmish(new SkirmishSetup { Layout = MapLayout.Badlands, Seed = 3, PlayerRace = race, RivalRace = "human", HouseRules = "stream" });
            yield return null;
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>(); rig = Object.FindAnyObjectByType<RtsCamera>();
            doc = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>();
            camps = runner.GetComponent<ForwardCampView>(); units = runner.GetComponent<UnitViews>();
            s = runner.Match.State; d = runner.Match.Defs; me = runner.HumanPlayer;
            runner.DebugBotPlaysHuman = true;
            if (camp) yield break;
            Object.Destroy(camps);
            yield return null;
        }

        void To(int tick) { runner.DebugFastForward(Mathf.Max(0, tick - s.Tick)); }

        // The enemy's tower of this trail falls.
        Vector3 Take(int lane, int tier = 1)
        {
            var t = s.Buildings.First(b => b.Owner == 1 - me && b.Lane == lane && d.buildings[b.Def].laneTier == tier);
            t.Hp = 0;
            runner.DebugFastForward(1);
            Stream.WonSpot(s, d, me, lane, out var spot);
            return WorldSpace.TileCenter(spot);
        }

        // Ticks without a living enemy anywhere.
        void Quiet(int ticks)
        {
            for (int i = 0; i < ticks; i++) { foreach (var u in s.Units) if (u.Owner == 1 - me) u.Hp = 0; runner.DebugFastForward(1); }
        }

        static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }

        [UnityTest, Timeout(600000)]
        public IEnumerator EveryNewSoldierComesOutOfADoorOrATent()
        {
            yield return Start("human");
            var known = new HashSet<int>(s.Units.Select(u => u.Id));
            var bad = new Dictionary<string, int>();
            int seen = 0, tents = 0;
            for (int i = 0; i < 6000 && s.Winner == Winner.None; i++)
            {
                if (i == 1500) Take(1);
                if (i == 2500) Take(0);
                if (i == 3500) Take(1, 2);
                runner.DebugFastForward(1);
                if (i % 200 == 0) yield return null;
                foreach (var u in s.Units)
                {
                    if (!known.Add(u.Id) || u.Owner < 0 || u.Owner > 1 || !units.TryGetAny(u.Id, out var v)) continue;
                    seen++;
                    var at = v.transform.position;
                    if (s.Buildings.Any(b => b.Owner == u.Owner && SoldierDoors.Wall(b, d.buildings[b.Def], at) < 1f)) continue;
                    if (camps.GetComponentsInChildren<Transform>(true).Any(t => (t.name == "Camp piece" || t.name == "Supply wagon") && Flat(t.position, at) < 1f)) { tents++; continue; }
                    string what = (u.IsHero ? "hero" : u.Def < 0 ? "?" : d.units[u.Def].id) + (s.HouseRules.Events.Any(e => e.Tick >= s.Tick - 1 && e.Kind == HouseRuleEventKind.TrainIn) ? " off the train" : "");
                    if (!bad.TryGetValue(what, out int n)) Debug.Log("on open ground: " + what + " of " + u.Owner + " at " + at + " tick " + s.Tick);
                    bad[what] = n + 1;
                }
            }
            Debug.Log("new figures " + seen + ", out of the camp " + tents + ", on open ground " + string.Join(", ", bad.Select(b => b.Key + " " + b.Value)));
            Assert.Greater(seen, 100); Assert.Greater(tents, 20);
            Assert.IsEmpty(bad.Keys.Where(k => !k.EndsWith("off the train")));
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheStreamStopsForEnemiesAndEndsWithTheSpot()
        {
            yield return Start("human");
            To(600);
            Assert.AreEqual(0, camps.People, "nothing won, nobody on the road");
            var spot = Take(1);
            Quiet(900);
            int busy = camps.People;
            Assert.Greater(busy, 8, "the road is full of people"); Assert.Less(busy, 45, "but no crowd");
            var w = s.Map.Lanes[1].Waypoints;
            var mid = Geo.TileCenter(w[w.Length / 2]);
            var enemy = WaveSystem.Field(s, d, 1 - me, 0, DefIndex.Unit(d, "deputy"), 1, 1, w[w.Length / 2], 0, 0, 0);
            for (int i = 0; i < 400; i++) { foreach (var u in s.Units) if (u.Owner == 1 - me && u != enemy) u.Hp = 0; enemy.Hp = 5000; enemy.Pos = mid; runner.DebugFastForward(1); }
            Assert.AreEqual(0, camps.People, "an enemy on the road: everybody is indoors");
            Quiet(400);
            Assert.Greater(camps.People, 4, "quiet again: they are back on the road");
            for (int i = 0; i < 700; i++)
            {
                if (i % 50 == 0) for (int k = 0; k < 25; k++) WaveSystem.Field(s, d, 1 - me, 0, DefIndex.Unit(d, "deputy"), 1, 1, new TilePos((int)spot.x, (int)spot.z), 900, 0, 0);
                runner.DebugFastForward(1);
                if (Stream.WonSpot(s, d, me, 1, out _)) i = Mathf.Max(0, i - 1);
                if (s.Tick > 6000) break;
            }
            Assert.IsFalse(Stream.WonSpot(s, d, me, 1, out _));
            Assert.AreEqual(0, camps.People, "the spot is lost, and so is the road to it");
            yield return null; yield return null;
            Assert.IsFalse(camps.GetComponentsInChildren<Transform>().Any(t => t.name == "Camp piece"), "the tents are struck");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheCampChangesNothingInTheMatch()
        {
            var sums = new List<ulong>();
            for (int k = 0; k < 2; k++)
            {
                yield return Start("human", k == 0);
                To(1000); Take(1); To(1600); Take(0); To(2200); Take(1, 2); To(4000);
                if (k == 0) Assert.Greater(camps.People, 0);
                sums.Add(runner.Match.Checksum());
            }
            Assert.AreEqual(sums[1], sums[0]);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator PicturesAndCost()
        {
            foreach (string race in new[] { "human", "orc", "elf" })
                for (int k = race == "human" ? 0 : 1; k < 2; k++)
                {
                    FigureStyle.LevelOverride = GraphicsQuality.Level.Medium;
                    yield return Start(race, k == 1);
                    To(1400);
                    string name = "camp-" + race + (k == 1 ? "-" : "-bare-");
                    var spot = Take(1);
                    rig.LookAt(spot, 20f);
                    if (k == 1 && race == "human")
                        for (int i = 1; i <= 4; i++) { Quiet(24); yield return CoreHudTest.Shot(doc, name + "pitch" + i, 1366, 768); }
                    Quiet(1000);
                    yield return CoreHudTest.Shot(doc, name + "play", 1366, 768);
                    rig.LookAt(spot, 12f);
                    int last = s.NextEntityId;
                    for (int i = 0; i < 300 && !s.Units.Any(u => u.Id >= last && u.Owner == me && !u.IsHero && Flat(WorldSpace.FromMilli(u.Pos), spot) < 3f); i++) Quiet(1);
                    Quiet(4);
                    yield return CoreHudTest.Shot(doc, name + "start", 1366, 768);
                    var w = s.Map.Lanes[1].Waypoints;
                    rig.LookAt(Vector3.Lerp(spot, WorldSpace.TileCenter(w[me == s.Map.Lanes[1].A ? 0 : w.Length - 1]), 0.45f), 24f);
                    yield return CoreHudTest.Shot(doc, name + "road", 1366, 768);
                    double cost = 0, figures = 0; long bytes = 0;
                    yield return null;
                    for (int f = 0; f < 60; f++) { yield return null; figures += units.LastRenderMs; if (k == 1) { cost += camps.LastMs; bytes = System.Math.Max(bytes, camps.LastBytes); } }
                    Debug.Log(name + ": on the road " + (k == 1 ? camps.People : 0) + ", drawn " + (k == 1 ? camps.Drawn : 0) + ", camp ms " + (cost / 60).ToString("0.000") + ", figures ms " + (figures / 60).ToString("0.000") + ", units " + s.Units.Count + ", bytes " + bytes);
                    if (k == 1) Assert.LessOrEqual(camps.Drawn, ForwardCampView.Most);
                    if (race != "human" || k == 0) continue;
                    // Twenty seconds at the camp, as the match goes on.
                    rig.LookAt(spot, 17f);
                    for (int i = 0; i < 10; i++) { yield return SimWait.Ticks(runner, 20); yield return CoreHudTest.Shot(doc, "film-" + i, 1366, 768); }
                }
        }
    }
}
