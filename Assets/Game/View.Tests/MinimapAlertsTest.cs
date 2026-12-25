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
    /// <summary>
    /// The minimap's big marks (owner, 24 Dec: "if my guys are attacking something or im being attacked in terms of towers
    /// or important moments i want bigger alerts on the minimap"). The match is held and hit by hand, a tick at a time.
    /// The last test only takes pictures: minimap-alerts-*.png in AOV_HOUSERULES_SHOTS.
    /// </summary>
    public class MinimapAlertsTest
    {
        MatchRunner runner;
        HudController hud;
        MatchState s;
        GameDefs d;
        int me, them;

        [SetUp] public void AsInTheApp() { MatchWiring.OldGame = false; }
        [TearDown] public void PutBack() { MatchWiring.OldGame = true; FogOfWar.Force = false; } // as FogOffForOtherTests leaves it

        IEnumerator Begin(bool fog)
        {
            FogOfWar.Force = fog;
            yield return MatchScene.Load(MapLayout.Badlands); yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            hud = Object.FindAnyObjectByType<HudController>();
            s = runner.Match.State; d = runner.Match.Defs;
            me = runner.HumanPlayer; them = Sides.Rival(s, me);
            runner.Paused = true;
            yield return Frames();
            Assert.IsEmpty(Marks(), "nothing is marked at the start");
        }

        static IEnumerator Frames() { yield return new WaitForSecondsRealtime(0.3f); yield return null; } // the marks are placed five times a second

        Building Tower(int owner, int lane)
        {
            return s.Buildings.Where(b => b.Owner == owner && b.Lane == lane && b.Hp > 0 && d.buildings[b.Def].laneTier > 0 && d.buildings[b.Def].laneTier < 3)
                .OrderBy(b => d.buildings[b.Def].laneTier).First();
        }

        Building Hall(int owner) { return s.Buildings.First(b => b.Owner == owner && d.buildings[b.Def].id == Placement.TownHallId); }

        Vector3 At(Building b) { return WorldSpace.FootprintCenter(b.Origin, d.buildings[b.Def].width, d.buildings[b.Def].height); }

        IEnumerator Hit(params Building[] all)
        {
            foreach (var b in all) b.Hp -= 10;
            s.Tick++;
            yield return Frames();
        }

        IEnumerator Fell(Building b)
        {
            yield return Hit(b);
            s.Tick++; s.Buildings.Remove(b);
            yield return Frames();
        }

        List<VisualElement> Marks() { return hud.Root.Q("minimap-alerts").Children().Where(e => e.resolvedStyle.display == DisplayStyle.Flex).ToList(); }

        VisualElement MarkAt(Vector3 world) { return Marks().FirstOrDefault(e => (e.layout.center - hud.Minimap.ToMinimap(world)).magnitude < 4f); } // the test's screen is small: a pixel is 2 to 3 units

        IEnumerator ClickLooksAt(Vector3 world)
        {
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            var at = hud.Minimap.Map.worldBound.position + MarkAt(world).layout.center;
            var ev = new Event { type = EventType.MouseDown, mousePosition = at, button = 0, clickCount = 1 };
            using (var e = PointerDownEvent.GetPooled(ev)) hud.Root.panel.Pick(at).SendEvent(e);
            yield return null;
            Assert.Less((rts.Focus - world).magnitude, 2f, "the camera is there");
        }

        [UnityTest]
        public IEnumerator MyTowerAndTheirsHaveBigMarksOfTheirOwnKind()
        {
            yield return Begin(false);
            Building mine = Tower(me, 0), theirs = Tower(them, 2);
            yield return Hit(mine);
            Assert.AreEqual(1, Marks().Count);
            var red = MarkAt(At(mine));
            Assert.IsNotNull(red, "the mark is on my tower");
            Assert.GreaterOrEqual(red.layout.width, 28f, "big");
            Assert.IsFalse(red.ClassListContains("theirs"));

            yield return Hit(theirs);
            Assert.AreEqual(2, Marks().Count);
            var gold = MarkAt(At(theirs));
            Assert.IsNotNull(gold, "the mark is on their tower");
            Assert.AreEqual(red.layout.width, gold.layout.width, 0.5f, "as big as mine");
            Assert.IsTrue(gold.ClassListContains("theirs"));
            Assert.AreNotEqual(red[1].resolvedStyle.borderTopColor, gold[1].resolvedStyle.borderTopColor, "another colour");
            Assert.AreNotEqual(red[1].resolvedStyle.borderTopLeftRadius, gold[1].resolvedStyle.borderTopLeftRadius, "another shape");

            // In the pause it stands still; a frame that only moves the marks allocates nothing.
            var still = red[0].resolvedStyle.scale.value;
            long least = long.MaxValue;
            for (int f = 0; f < 10; f++)
            {
                long b0 = System.GC.GetAllocatedBytesForCurrentThread();
                hud.Minimap.Update(runner.Match, Camera.main);
                least = System.Math.Min(least, System.GC.GetAllocatedBytesForCurrentThread() - b0);
                yield return null;
            }
            Assert.AreEqual(0, least, "moving the marks allocates nothing");
            Assert.AreEqual(still, red[0].resolvedStyle.scale.value, "the pause holds it");

            yield return ClickLooksAt(At(theirs));
        }

        [UnityTest]
        public IEnumerator TheMarkStaysAsLongAsTheAttackAndThenGoes()
        {
            yield return Begin(false);
            var mine = Tower(me, 0);
            runner.Paused = false;
            for (int i = 0; i < 14; i++)
            {
                mine.Hp -= 10;
                yield return SimWait.Ticks(runner, 5);
                Assert.IsNotNull(MarkAt(At(mine)), "marked while it is hit, half second " + i);
            }
            yield return new WaitForSeconds(6f);
            Assert.IsNull(MarkAt(At(mine)), "gone when the attack is over");
        }

        [UnityTest]
        public IEnumerator AFallenTowerStaysBrokenAndTellsWhoseItWas()
        {
            yield return Begin(false);
            Building mine = Tower(me, 0), theirs = Tower(them, 2);
            yield return Hit(mine);
            float attacked = MarkAt(At(mine)).layout.width;
            yield return Fell(mine);
            yield return Fell(theirs);
            foreach (var b in new[] { mine, theirs })
            {
                var mark = MarkAt(At(b));
                Assert.IsNotNull(mark);
                Assert.Greater(mark.layout.width, attacked * 1.3f, "a fall has the biggest mark");
                Assert.AreEqual(b == theirs, mark.ClassListContains("theirs"));
            }
            Broken(mine, "ally"); Broken(theirs, "enemy");

            // A match loaded later: the HUD starts over from the state and still knows both places.
            s.Tick -= 3;
            yield return Frames();
            Broken(mine, "ally"); Broken(theirs, "enemy");
        }

        void Broken(Building b, string whose)
        {
            var place = hud.Root.Query(className: "minimap__tower").ToList().FirstOrDefault(e => e.resolvedStyle.display == DisplayStyle.Flex && (e.layout.center - hud.Minimap.ToMinimap(At(b))).magnitude < 4f);
            Assert.IsNotNull(place, whose + ": the place stays on the map");
            Assert.IsTrue(place.ClassListContains("fallen"), whose + ": broken");
            Assert.IsTrue(place.ClassListContains(whose), "it was the " + whose + "'s");
        }

        [UnityTest]
        public IEnumerator TheFogGivesNothingAway()
        {
            yield return Begin(true);
            var theirs = Tower(them, 2);
            Assert.IsFalse(FogOfWar.Sees(At(theirs)), "their tower is out of sight");
            yield return Hit(theirs, Hall(them));
            Assert.IsEmpty(Marks(), "what we cannot see is not told");
            FogOfWar.Force = false;
            for (int i = 0; i < 100; i++) { s.Tick++; yield return null; }
            yield return Hit(theirs);
            Assert.IsNotNull(MarkAt(At(theirs)), "in sight it is");
        }

        [UnityTest]
        public IEnumerator OnlyBuildingsAreMarkedAndNeverMany()
        {
            yield return Begin(false);
            runner.DebugBotPlaysHuman = true;
            for (int i = 0; i < 40 && !s.Units.Any(u => !u.IsHero && !Camps.IsNeutral(u)); i++) runner.DebugFastForward(100);
            runner.DebugBotPlaysHuman = false;
            yield return Frames();
            Assert.IsTrue(s.Units.Any(u => !u.IsHero && !Camps.IsNeutral(u)), "soldiers are out");
            Assert.IsEmpty(Marks());
            foreach (var u in s.Units) u.Hp -= 1;
            s.Tick++;
            yield return Frames();
            Assert.IsEmpty(Marks(), "a fight on a trail is no mark");

            // Everything at once: few marks, and mine before theirs.
            yield return Hit(Tower(them, 0), Tower(them, 1), Tower(them, 2), Hall(them));
            yield return Hit(Tower(me, 0), Tower(me, 1), Tower(me, 2));
            Assert.LessOrEqual(Marks().Count, 4);
            for (int lane = 0; lane < 3; lane++)
            {
                var mark = MarkAt(At(Tower(me, lane)));
                Assert.IsNotNull(mark, "my tower on trail " + lane);
                Assert.IsFalse(mark.ClassListContains("theirs"));
            }
        }

        [UnityTest]
        public IEnumerator TwoAtOnePlaceAreOneMark()
        {
            yield return Begin(false);
            var hall = Hall(me);
            int house = DefIndex.Building(d, "house");
            var near = new Building { Id = s.NextEntityId++, Owner = me, Def = house, Origin = new TilePos(hall.Origin.X + 4, hall.Origin.Y), Hp = 300, Complete = true };
            s.Buildings.Add(near);
            s.Tick++;
            yield return Frames();
            yield return Hit(hall, near);
            Assert.AreEqual(1, Marks().Count, "the hall and the house beside it");
            var stranger = new Building { Id = s.NextEntityId++, Owner = them, Def = DefIndex.Building(d, "watchtower"), Origin = new TilePos(hall.Origin.X, hall.Origin.Y + 5), Hp = 300, Complete = true };
            s.Buildings.Add(stranger);
            s.Tick++;
            yield return Frames();
            yield return Hit(stranger);
            Assert.AreEqual(1, Marks().Count, "a tower of theirs at the same place");
            Assert.IsFalse(Marks()[0].ClassListContains("theirs"), "my own danger comes first");
        }

        Building InnerTower(int owner, int lane) { return s.Buildings.First(b => b.Owner == owner && b.Lane == lane && d.buildings[b.Def].laneTier == 2); }

        Building House(int x, int y)
        {
            var b = new Building { Id = s.NextEntityId++, Owner = me, Def = DefIndex.Building(d, "house"), Origin = new TilePos(x, y), Hp = 300, Complete = true };
            s.Buildings.Add(b);
            return b;
        }

        // The checker, 25 Dec: a tower hit once kept the only mark while the hall burned beside it.
        [UnityTest]
        public IEnumerator MyBurningHallIsMarkedNotTheTowerHitBefore()
        {
            yield return Begin(false);
            var hall = Hall(me);
            for (int lane = 0; lane < 3; lane++)
            {
                var t = InnerTower(me, lane);
                Debug.Log("inner tower " + lane + ": " + (hud.Minimap.ToMinimap(At(t)) - hud.Minimap.ToMinimap(At(hall))).magnitude + " units from the hall, " + (At(t) - At(hall)).magnitude + " tiles");
            }
            var tower = InnerTower(me, 0);
            yield return Hit(tower);
            float side = MarkAt(At(tower)).layout.width;
            runner.Paused = false;
            for (int i = 0; i < 14; i++)
            {
                hall.Hp -= 10;
                yield return SimWait.Ticks(runner, 5);
                Assert.IsNotNull(MarkAt(At(hall)), "the hall is marked while it is hit, half second " + i);
            }
            Assert.Greater(MarkAt(At(hall)).layout.width, side * 1.15f, "larger than any other attack");
            Assert.IsNull(MarkAt(At(tower)), "nobody is at the tower any more");
            Assert.AreEqual(1, Marks().Count);
            yield return ClickLooksAt(At(hall));
        }

        [UnityTest]
        public IEnumerator MyHallIsMarkedWhateverElseIsAttacked()
        {
            yield return Begin(false);
            var hall = Hall(me);
            var far = House(s.Map.Width / 2, s.Map.Height / 2);
            s.Tick++;
            yield return Frames();
            yield return Hit(Tower(me, 0), Tower(me, 1), Tower(me, 2), far);
            Assert.AreEqual(4, Marks().Count, "every mark is in use");
            yield return Hit(hall);
            Assert.IsNotNull(MarkAt(At(hall)), "the hall takes one");
            Assert.AreEqual(4, Marks().Count);
        }

        [UnityTest]
        public IEnumerator HousesDoNotPushOutATrailTower()
        {
            yield return Begin(false);
            var o = Hall(me).Origin;
            var houses = new[] { House(o.X - 8, o.Y - 8), House(o.X + 8, o.Y - 8), House(o.X - 8, o.Y + 8), House(o.X + 8, o.Y + 8) };
            s.Tick++;
            yield return Frames();
            yield return Hit(houses);
            Assert.AreEqual(4, Marks().Count, "a town attacked on every side");
            yield return Hit(Tower(me, 1));
            Assert.IsNotNull(MarkAt(At(Tower(me, 1))), "the tower on the trail is marked");
        }

        // ---------------- Pictures ----------------

        [UnityTest, Timeout(500000)]
        public IEnumerator Pictures()
        {
            if (System.Environment.GetEnvironmentVariable("AOV_HOUSERULES_SHOTS") == null) Assert.Ignore("no folder for pictures");
            yield return Begin(true);
            runner.DebugBotPlaysHuman = true;
            runner.DebugFastForward(6000);
            runner.DebugBotPlaysHuman = false;
            yield return Frames();
            Object.FindAnyObjectByType<RtsCamera>().LookAt(At(Hall(me)), 24f);
            runner.Paused = false;
            yield return new WaitForSeconds(7f);
            Building mine = Tower(me, 0), theirs = Tower(them, 2);

            yield return Fight(mine, theirs);
            yield return Shots("1-attacked");
            yield return Fight(mine, theirs);
            mine.Hp = 0;
            yield return SimWait.Ticks(runner, 8);
            yield return Shots("2-mine-fell");
            yield return Fight(null, theirs);
            theirs.Hp = 0;
            yield return SimWait.Ticks(runner, 8);
            yield return Shots("3-theirs-fell");
            yield return new WaitForSeconds(9f);
            yield return Shots("4-afterwards");
            Tower(me, 2).Hp -= 20; // its inner one, the outer one has long fallen
            yield return Frames();
            yield return Fight(Hall(me), Tower(them, 1));
            yield return Shots("5-my-hall");
        }

        // Three of their heroes stand at my tower and three of mine at theirs, for two seconds of the real match.
        IEnumerator Fight(Building mine, Building theirs)
        {
            runner.Paused = false;
            for (int t = 0; t < 15; t++)
            {
                int a = 0, b = 0;
                foreach (var u in s.Units)
                {
                    if (!u.IsHero) continue;
                    if (u.Owner == them && mine != null && a < 3) u.Pos = Beside(mine, a++);
                    if (u.Owner == me && b < 3) u.Pos = Beside(theirs, b++);
                }
                if (mine != null) mine.Hp -= 20;
                theirs.Hp -= 20;
                yield return SimWait.Ticks(runner, 2);
            }
        }

        static Vec2i Beside(Building b, int i) { return Geo.TileCenter(new TilePos(b.Origin.X - 1 + i * 2, b.Origin.Y - 2)); }

        IEnumerator Shots(string name)
        {
            runner.Paused = true;
            string tag = System.Environment.GetEnvironmentVariable("AOV_SHOT_TAG") ?? "after";
            var doc = hud.GetComponent<UIDocument>();
            yield return CoreHudTest.Shot(doc, "minimap-alerts-" + name + "-" + tag, 1366, 768);
            yield return CoreHudTest.Shot(doc, "minimap-alerts-" + name + "-" + tag, 1920, 1080);
            runner.Paused = false;
        }
    }
}
