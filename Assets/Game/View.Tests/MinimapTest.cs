using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    public class MinimapTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartup()
        {
            yield return null;
        }

        [TearDown]
        public void PutThingsBack()
        {
            FogOfWar.Force = false; // as FogOffForOtherTests leaves it
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
        }

        [UnityTest]
        public IEnumerator MinimapShowsBothTownHalls()
        {
            yield return MatchScene.Load(); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var root = hud.Root;
            var map = root.Q("minimap-map");
            Assert.IsNotNull(map);
            Assert.AreEqual(DisplayStyle.Flex, root.Q("minimap").resolvedStyle.display);
            Assert.Greater(map.worldBound.width, 100f, "about 200 px at 1080p");
            Assert.AreEqual(map.worldBound.width, map.worldBound.height, 0.5f, "square");

            var s = runner.Match.State;
            var hallDef = runner.Match.Defs.buildings[DefIndex.Building(runner.Match.Defs, Placement.TownHallId)];
            for (int i = 0; i < 2; i++)
            {
                var mark = root.Q("minimap-hall-" + i);
                Assert.IsNotNull(mark, "hall " + i);
                Assert.AreEqual(DisplayStyle.Flex, mark.resolvedStyle.display, "hall " + i + " shown");
                Assert.Greater(mark.layout.width, 4f, "hall " + i + " has a size");
                var expected = hud.Minimap.ToMinimap(WorldSpace.FootprintCenter(s.Map.TownHalls[i], hallDef.width, hallDef.height));
                var centre = mark.layout.center - map.contentRect.position; // inside the brass rim
                Assert.AreEqual(expected.x, centre.x, 2.5f, "hall " + i + " x");
                Assert.AreEqual(expected.y, centre.y, 2.5f, "hall " + i + " y");
            }
            // The human's hall is near the bottom-left corner, the enemy's near the top-right.
            Assert.Less(root.Q("minimap-hall-0").layout.x, root.Q("minimap-hall-1").layout.x);
            Assert.Greater(root.Q("minimap-hall-0").layout.y, root.Q("minimap-hall-1").layout.y);
            LogAssert.NoUnexpectedReceived();
        }

        // A town that grows has only its outline moved: the picture must be the one a minimap made now would paint.
        [UnityTest]
        public IEnumerator AGrownTownMovesItsOutlineAndNothingElse()
        {
            yield return MatchScene.Load(MapLayout.Badlands); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var m = runner.Match;
            runner.Paused = true;
            yield return null; yield return null;
            var before = Picture(hud.Minimap, "minimap-map");
            for (int tier = 2; tier <= 3; tier++)
                for (int p = 0; p < 2; p++)
                {
                    m.State.Tech.Players[p].HallTier = tier;
                    yield return null; yield return null;
                }
            var moved = Picture(hud.Minimap, "minimap-map");
            CollectionAssert.AreNotEqual(before, moved, "the outlines moved");
            var fresh = new Minimap(new VisualElement(), runner);
            fresh.Update(m, Camera.main);
            CollectionAssert.AreEqual(Picture(fresh, "minimap-map"), moved, "the coloured land");
            var fog = Picture(fresh, "minimap-fog");
            var fogMoved = Picture(hud.Minimap, "minimap-fog");
            for (int i = 0; i < fog.Length; i++) Assert.AreEqual(fog[i].r, fogMoved[i].r, "the land in black and white, pixel " + i);
            fresh.Dispose();
        }

        static Color32[] Picture(Minimap map, string layer)
        {
            var e = layer == "minimap-map" ? map.Map : map.Map.Q(layer);
            return e.style.backgroundImage.value.texture.GetPixels32();
        }

        [UnityTest]
        public IEnumerator ClickingTheMinimapMovesTheCamera()
        {
            yield return MatchScene.Load(); yield return SimWait.SceneStarted();
            var hud = Object.FindAnyObjectByType<HudController>();
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            var map = hud.Root.Q("minimap-map");

            var target = new Vector3(60f, 0f, 40f);
            var at = map.worldBound.position + hud.Minimap.ToMinimap(target);
            Press(map, at);
            Release(map, at);
            yield return null;
            Assert.AreEqual(target.x, rts.Focus.x, 0.6f);
            Assert.AreEqual(target.z, rts.Focus.z, 0.6f);

            // A drag follows the pointer.
            var second = new Vector3(30f, 0f, 70f);
            var from = map.worldBound.position + hud.Minimap.ToMinimap(target);
            var to = map.worldBound.position + hud.Minimap.ToMinimap(second);
            Press(map, from);
            Move(map, to);
            yield return null;
            Assert.AreEqual(second.x, rts.Focus.x, 0.6f);
            Assert.AreEqual(second.z, rts.Focus.z, 0.6f);
            Release(map, to);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator AClickOnTheMinimapPlacesNothing()
        {
            yield return MatchScene.Load(); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var map = hud.Root.Q("minimap-map");
            int house = DefIndex.Building(runner.Match.Defs, "house");
            int before = OwnedBy(runner.Match, 0);

            placement.Begin(house);
            var centre = map.worldBound.center;
            Assert.IsTrue(placement.IsOverUi(PanelToScreen(hud.Root.panel, centre)), "the minimap takes the pointer");
            Press(map, centre);
            Release(map, centre);
            yield return SimWait.Ticks(runner);
            Assert.AreEqual(before, OwnedBy(runner.Match, 0), "nothing was placed");
            Assert.AreEqual(0, runner.Match.State.Builders[0].Queue.Count);
            LogAssert.NoUnexpectedReceived();
        }

        // Playtest: "on minimap my heroes should always be visible". The viewer's heads are the last glyphs drawn (so
        // over the enemy's heads, the towers, the camps and the pins), larger than the enemy's, and one of its heroes
        // that is down stays on the map, dimmed, while a dead enemy's head hides. Only the alert layer is above them.
        [UnityTest]
        public IEnumerator YourHeroesAreDrawnOverEveryOtherGlyphAndStayWhenDown()
        {
            yield return MatchScene.Load(MapLayout.Badlands); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var root = hud.Root;
            var s = runner.Match.State;
            int me = runner.HumanPlayer;
            yield return new WaitForSecondsRealtime(0.5f); // the marks are placed five times a second

            var map = root.Q("minimap-map");
            var glyphs = root.Q("minimap-glyphs");
            var alerts = root.Q("minimap-alerts");
            Assert.IsNotNull(glyphs); Assert.IsNotNull(alerts);
            Assert.AreEqual(map.childCount - 1, map.IndexOf(alerts), "the alert layer is the map's last child");
            Assert.Less(map.IndexOf(glyphs), map.IndexOf(alerts));

            int mine = 0, lowestMine = int.MaxValue, highestOther = -1;
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var head = root.Q("minimap-head-" + i);
                Assert.IsNotNull(head, "hero " + i + " has a head");
                int at = glyphs.IndexOf(head);
                Assert.GreaterOrEqual(at, 0);
                if (s.Heroes[i].Owner == me)
                {
                    mine++;
                    lowestMine = Mathf.Min(lowestMine, at);
                    Assert.IsTrue(head.ClassListContains("ally"), "hero " + i + " is yours");
                    Assert.AreEqual(DisplayStyle.Flex, head.resolvedStyle.display, "your hero " + i + " shows");
                    Assert.AreEqual(16f, head.layout.width, 1.5f, "your heads are 16 px (to the nearest screen pixel)");
                }
                else
                {
                    highestOther = Mathf.Max(highestOther, at);
                    Assert.IsTrue(head.ClassListContains("enemy"));
                }
            }
            Assert.Greater(mine, 0);
            Assert.AreEqual(glyphs.childCount - mine, lowestMine, "your heads are the last children of the glyph layer");
            Assert.Less(highestOther, lowestMine, "every enemy head is under yours");

            // Test-only write, as the sim tests do: one hero of each side is taken off the field for good.
            int myHero = -1, theirHero = -1;
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                if (HeroSystem.HeroUnit(s, s.Heroes[i]) == null) continue;
                if (s.Heroes[i].Owner == me && myHero < 0) myHero = i;
                if (s.Heroes[i].Owner != me && theirHero < 0) theirHero = i;
            }
            Assert.GreaterOrEqual(myHero, 0); Assert.GreaterOrEqual(theirHero, 0);
            var fellAt = hud.Minimap.ToMinimap(WorldSpace.FromMilli(HeroSystem.HeroUnit(s, s.Heroes[myHero]).Pos));
            foreach (int i in new[] { myHero, theirHero })
            {
                var h = s.Heroes[i];
                s.Units.Remove(HeroSystem.HeroUnit(s, h));
                h.UnitId = 0; h.Mode = HeroMode.Dead; h.RespawnTicks = 1000000000;
            }
            yield return new WaitForSecondsRealtime(0.5f);
            var down = root.Q("minimap-head-" + myHero);
            Assert.AreEqual(DisplayStyle.Flex, down.resolvedStyle.display, "your dead hero stays on the map");
            Assert.IsTrue(down.ClassListContains("down"), "dimmed");
            Assert.Less(down.resolvedStyle.opacity, 0.9f);
            Assert.AreEqual(fellAt.x, down.layout.center.x, 3f, "where it fell (x)");
            Assert.AreEqual(fellAt.y, down.layout.center.y, 3f, "where it fell (y)");
            Assert.AreEqual(DisplayStyle.None, root.Q("minimap-head-" + theirHero).resolvedStyle.display, "a dead enemy's head hides");
            LogAssert.NoUnexpectedReceived();
        }

        // The core game (24 Dec): the Red Ghost charged into the town while its sign, a bird, stayed at its camp across the
        // map; and the time until the next great monster never showed.
        [UnityTest]
        public IEnumerator TheGreatMonstersSignGoesWithItAndItsEmptyCampTellsTheTime()
        {
            MatchLaunch.StartSkirmish(new SkirmishSetup { Layout = MapLayout.Badlands, Seed = 3, PlayerRace = "human", RivalRace = "human", HouseRules = "stream" });
            yield return null; yield return SimWait.SceneStarted();
            FogOfWar.Force = true;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var s = runner.Match.State; var d = runner.Match.Defs;
            var camp = System.Array.Find(s.Lane.Camps, c => d.lane.campKinds[c.Kind].boss);
            var hall = Geo.TileCenter(s.Map.TownHalls[runner.HumanPlayer]);
            runner.Paused = true;
            yield return new WaitForSecondsRealtime(0.5f); // the marks are placed five times a second
            var sign = hud.Root.Q(className: "minimap__boss");
            var time = hud.Root.Q<Label>("minimap-boss-time");
            SignIs(hud, sign, "icon-i-flyer", false, WorldSpace.TileCenter(camp.Pos), "the Flyer comes first");
            Assert.AreEqual(DisplayStyle.Flex, time.resolvedStyle.display, "and when is under its camp");
            Assert.AreEqual(HudArt.Clock(HudArt.Seconds(camp.RespawnTicks)), time.text);

            runner.Paused = false;
            camp.Kind = d.lane.campKinds.FindIndex(k => k.id == "redghost"); camp.RespawnTicks = 1; s.HouseRules.GhostCame = true;
            yield return SimWait.Ticks(runner, 4);
            runner.Paused = true;
            var ghost = s.Units.Find(u => u.Id == s.HouseRules.GhostId);
            s.HouseRules.GhostLane = 0; // it charges
            ghost.Pos = new Vec2i(hall.X + 6000, hall.Y);
            yield return new WaitForSecondsRealtime(0.5f);
            SignIs(hud, sign, "icon-i-redghost", true, WorldSpace.FromMilli(ghost.Pos), "in our town");
            Assert.AreEqual(DisplayStyle.None, time.resolvedStyle.display);

            ghost.Pos = Geo.TileCenter(s.Map.TownHalls[1 - runner.HumanPlayer]);
            yield return new WaitForSecondsRealtime(0.5f);
            SignIs(hud, sign, "icon-i-redghost", false, WorldSpace.TileCenter(camp.Pos), "out of our sight: grey, at its camp");
            LogAssert.NoUnexpectedReceived();
        }

        static void SignIs(HudController hud, VisualElement sign, string icon, bool up, Vector3 at, string why)
        {
            Assert.IsTrue(sign.ClassListContains(icon), why);
            Assert.AreEqual(up, sign.ClassListContains("up"), why);
            var want = hud.Minimap.ToMinimap(at);
            Assert.AreEqual(want.x, sign.layout.center.x, 2.5f, why); // to the nearest pixel of the test's small window
            Assert.AreEqual(want.y, sign.layout.center.y, 2.5f, why);
        }

        // Playtest: "for towers or buildings under attack, a minimap alert on that location should show up". A building
        // of yours that loses health gets the marker (over everything, at its spot), not again within 8 s however
        // often it is hit; another building gets its own; a frame that only pulses the markers allocates nothing.
        [UnityTest]
        public IEnumerator ABuildingUnderAttackIsMarkedOnTheMinimap()
        {
            yield return MatchScene.Load(MapLayout.Badlands); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var bar = Object.FindAnyObjectByType<TargetBar>();
            var m = runner.Match;
            var s = m.State;
            int me = runner.HumanPlayer;
            yield return null; yield return null; // the alert has looked at the town once

            // A lane tower of yours and one more building of yours (the hall will do).
            Building tower = null, other = null;
            foreach (var b in s.Buildings)
            {
                if (b.Owner != me || b.Hp <= 100) continue;
                if (m.Defs.buildings[b.Def].laneTier > 0) { if (tower == null) tower = b; }
                else if (other == null) other = b;
            }
            Assert.IsNotNull(tower, "the human has a lane tower on Badlands");
            Assert.IsNotNull(other);
            Assert.AreEqual(0, hud.Minimap.LiveAlerts, "no marker at the start");
            int before = bar.Alert.BuildingPings;

            // Test-only write: the tower is hit.
            tower.Hp -= 10;
            yield return SimWait.Ticks(runner);
            var towerDef = m.Defs.buildings[tower.Def];
            var towerAt = WorldSpace.FootprintCenter(tower.Origin, towerDef.width, towerDef.height);
            Assert.AreEqual(before + 1, bar.Alert.BuildingPings, "the hit was noticed once");
            Assert.AreEqual(1, hud.Minimap.LiveAlerts);
            Assert.IsTrue(hud.Minimap.AlertShownAt(towerAt), "the marker is on the tower");
            VisualElement mark = null;
            for (int i = 0; i < Minimap.MaxAlerts; i++)
            {
                var e = hud.Root.Q("minimap-alert-" + i);
                Assert.IsNotNull(e);
                if (e.resolvedStyle.display == DisplayStyle.Flex) { Assert.IsNull(mark, "one marker shows"); mark = e; }
            }
            Assert.IsNotNull(mark, "a marker element shows");
            var expected = hud.Minimap.ToMinimap(towerAt);
            Assert.AreEqual(expected.x, mark.layout.center.x, 1.5f, "marker x");
            Assert.AreEqual(expected.y, mark.layout.center.y, 1.5f, "marker y");

            // Hit again and again: no second marker and no second count inside the quiet time.
            for (int k = 0; k < 3; k++) { tower.Hp -= 10; yield return SimWait.Ticks(runner); }
            Assert.AreEqual(before + 1, bar.Alert.BuildingPings, "not again within 8 s");
            Assert.AreEqual(1, hud.Minimap.LiveAlerts);

            // Another building is its own alert.
            other.Hp -= 10;
            yield return SimWait.Ticks(runner);
            var otherDef = m.Defs.buildings[other.Def];
            Assert.AreEqual(before + 2, bar.Alert.BuildingPings);
            Assert.AreEqual(2, hud.Minimap.LiveAlerts);
            Assert.IsTrue(hud.Minimap.AlertShownAt(WorldSpace.FootprintCenter(other.Origin, otherDef.width, otherDef.height)));

            // Frames that only pulse the markers (the marks are re-placed five times a second; the least of ten
            // frames is one that did not) allocate nothing.
            var cam = Camera.main;
            long least = long.MaxValue;
            for (int f = 0; f < 10; f++)
            {
                long b0 = System.GC.GetAllocatedBytesForCurrentThread();
                hud.Minimap.Update(m, cam);
                long used = System.GC.GetAllocatedBytesForCurrentThread() - b0;
                if (used < least) least = used;
                yield return null;
            }
            Assert.AreEqual(0, least, "pulsing the markers allocates nothing");

            // The markers go by themselves.
            yield return new WaitForSecondsRealtime(Minimap.AlertSeconds + 0.5f);
            Assert.AreEqual(0, hud.Minimap.LiveAlerts, "the markers are gone after " + Minimap.AlertSeconds + " s");
            Assert.AreEqual(DisplayStyle.None, mark.resolvedStyle.display);
            LogAssert.NoUnexpectedReceived();
        }

        // The Input System screen point (origin bottom-left) that a panel point maps from.
        static Vector2 PanelToScreen(IPanel panel, Vector2 panelPoint)
        {
            var p0 = RuntimePanelUtils.ScreenToPanel(panel, Vector2.zero);
            var p1 = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(100f, 100f));
            var scale = (p1 - p0) / 100f;
            var topLeft = new Vector2((panelPoint.x - p0.x) / scale.x, (panelPoint.y - p0.y) / scale.y);
            return new Vector2(topLeft.x, Screen.height - topLeft.y);
        }

        static int OwnedBy(Match m, int player)
        {
            int n = 0;
            foreach (var b in m.State.Buildings) if (b.Owner == player) n++;
            return n;
        }

        static void Press(VisualElement target, Vector2 at)
        {
            var ev = new Event { type = EventType.MouseDown, mousePosition = at, button = 0, clickCount = 1 };
            using (var e = PointerDownEvent.GetPooled(ev)) target.SendEvent(e);
        }

        static void Move(VisualElement target, Vector2 at)
        {
            var ev = new Event { type = EventType.MouseDrag, mousePosition = at, button = 0 };
            using (var e = PointerMoveEvent.GetPooled(ev)) target.SendEvent(e);
        }

        static void Release(VisualElement target, Vector2 at)
        {
            var ev = new Event { type = EventType.MouseUp, mousePosition = at, button = 0, clickCount = 1 };
            using (var e = PointerUpEvent.GetPooled(ev)) target.SendEvent(e);
        }
    }
}
