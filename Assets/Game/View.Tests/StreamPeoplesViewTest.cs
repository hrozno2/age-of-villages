using System.Collections;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The core game's Orcs and Elves on the screen: the Ruckus meter filling and roaring, the town's soldier buildings
    // beating with it, a machine going off, and a Grove healing soldiers. Pictures as CoreHudTest's (AOV_HOUSERULES_SHOTS).
    public class StreamPeoplesViewTest
    {
        MatchRunner runner;
        HudController hud;
        UIDocument doc;
        RtsCamera rig;
        MatchState s;
        GameDefs d;
        int me;

        [TearDown]
        public void PutThingsBack() { typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null); }

        IEnumerator Start(string race)
        {
            MatchLaunch.StartSkirmish(new SkirmishSetup { Layout = MapLayout.Badlands, Seed = 3, PlayerRace = race, RivalRace = "human", HouseRules = "stream" });
            yield return null;
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>(); hud = Object.FindAnyObjectByType<HudController>(); rig = Object.FindAnyObjectByType<RtsCamera>();
            doc = hud.GetComponent<UIDocument>();
            s = runner.Match.State; d = runner.Match.Defs; me = runner.HumanPlayer;
            runner.DebugBotPlaysHuman = true;
        }

        void Build(string id) { s.HouseRules.BoardPick[me] = BuildBoard.Rules(d).builds.FindIndex(b => b.id == id); }

        Sim.Unit Soldier(int owner, string id, Vec2i at)
        {
            var u = WaveSystem.Field(s, d, owner, 0, DefIndex.Unit(d, id), 0, 1, new TilePos(at.X / Geo.Tile, at.Y / Geo.Tile), 0, 0, 0);
            u.Pos = at;
            return u;
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator AnOrcTownsRuckusFillsAndRoars()
        {
            yield return Start("orc");
            var row = hud.Root.Q(RuckusHud.RowName);
            Assert.IsTrue(HudOverlapTest.Shown(row), "the meter is there from the start");
            Assert.IsFalse(HudOverlapTest.Shown(hud.Root.Q(PeoplesHud.RowName)), "and only this one");
            Build("scrapyard");
            runner.DebugFastForward(2400);
            runner.DebugBotPlaysHuman = false;
            s.Peoples.Ruckus.Meter[me] = 60000;
            var hall = WorldSpace.FromMilli(Geo.TileCenter(s.Map.TownHalls[me]));
            rig.LookAt(hall, 26f);
            yield return SimWait.Ticks(runner, 12);
            for (int i = 0; i < 20 && !EventFeed.Shows("people"); i++) { runner.DebugFastForward(30); yield return null; yield return null; }
            s.Peoples.Ruckus.Meter[me] = 60000;
            yield return SimWait.Ticks(runner, 2);
            Assert.IsTrue(EventFeed.Shows("people"), "the people's tip was said");
            yield return CoreHudTest.Shot(doc, "peoples-orc-filling", 1366, 768);
            s.Peoples.Ruckus.Meter[me] = 100000;
            yield return SimWait.Ticks(runner, 14);
            Assert.IsTrue(RuckusSystem.Roaring(s, me));
            Assert.AreEqual("THE RUCKUS ROARS!", row.Q<Label>("ruckus-words").text);
            yield return CoreHudTest.Shot(doc, "peoples-orc-roar", 1366, 768);

            var at = Geo.TileCenter(new TilePos(30, 30)); // on the middle trail, before our own town
            rig.LookAt(WorldSpace.FromMilli(at), 16f);
            for (int i = 0; i < 6; i++) Soldier(1 - me, "deputy", new Vec2i(at.X + 1500, at.Y + (i - 3) * 600));
            Soldier(me, "ironwagon", at).Hp = 0;
            yield return SimWait.Ticks(runner, 2);
            Assert.AreEqual(1, s.HouseRules.Blown[me]);
            yield return CoreHudTest.Shot(doc, "peoples-orc-machine", 1366, 768);
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator AnElfTownsGroveHealsTheSoldiersBesideIt()
        {
            yield return Start("elf");
            Assert.IsFalse(HudOverlapTest.Shown(hud.Root.Q(RuckusHud.RowName)), "no Ruckus for Elves");
            Build("heartwood");
            for (int i = 0; i < 40 && !s.Buildings.Any(b => b.Owner == me && b.Complete && StreamElves.IsGrove(d, b.Def)); i++) runner.DebugFastForward(100);
            runner.DebugBotPlaysHuman = false;
            var grove = s.Buildings.First(b => b.Owner == me && b.Complete && StreamElves.IsGrove(d, b.Def));
            var at = StreamElves.Middle(d, grove.Def, grove.Origin);
            rig.LookAt(WorldSpace.FromMilli(at), 18f);
            for (int i = 0; i < 6; i++) { var u = Soldier(me, i % 2 == 0 ? "deputy" : "gunslinger", new Vec2i(at.X + (i - 3) * 900, at.Y - 2200)); u.Hp = u.MaxHp / 3; }
            yield return SimWait.Ticks(runner, 14);
            Assert.Greater(s.HouseRules.GroveHealed[me], 0);
            yield return CoreHudTest.Shot(doc, "peoples-elf-grove", 1366, 768);
        }
    }
}
