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
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [UnityTest]
        public IEnumerator MinimapShowsBothTownHalls()
        {
            yield return SceneManager.LoadSceneAsync("Match"); yield return new WaitForSeconds(0.3f);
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
                var centre = mark.layout.center;
                Assert.AreEqual(expected.x, centre.x, 1.5f, "hall " + i + " x");
                Assert.AreEqual(expected.y, centre.y, 1.5f, "hall " + i + " y");
            }
            // The human's hall is near the bottom-left corner, the enemy's near the top-right.
            Assert.Less(root.Q("minimap-hall-0").layout.x, root.Q("minimap-hall-1").layout.x);
            Assert.Greater(root.Q("minimap-hall-0").layout.y, root.Q("minimap-hall-1").layout.y);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ClickingTheMinimapMovesTheCamera()
        {
            yield return SceneManager.LoadSceneAsync("Match"); yield return new WaitForSeconds(0.3f);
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
            yield return SceneManager.LoadSceneAsync("Match"); yield return new WaitForSeconds(0.3f);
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
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(before, OwnedBy(runner.Match, 0), "nothing was placed");
            Assert.AreEqual(0, runner.Match.State.Builders[0].Queue.Count);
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
