using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Walls round on screen: a placed wall line and gate get views. Town-wall round: on Badlands the Defence tab offers the
    // Town Wall instead of loose pieces, and buying it raises a ring of section models.
    public class WallViewTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [UnityTest]
        public IEnumerator AWallLineAndAGateArePlacedAndSeen()
        {
            yield return MatchScene.Load(); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Layout = MapLayout.Badlands;
            runner.Restart();
            yield return SimWait.Ticks(runner);
            var m = runner.Match;
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            Assert.IsNull(root.Q<Button>("build-wall"), "loose wall pieces are off the Badlands build bar");
            Assert.IsNull(root.Q<Button>("build-gate"), "and so are gates");

            int wall = Walls.WallDef(m.State), gate = Walls.GateDef(m.State);
            var p = m.State.Players[runner.HumanPlayer];
            p.Wood += 500; p.Gold += 500;
            var line = new System.Collections.Generic.List<TilePos>();
            var start = FreeRun(m, runner.HumanPlayer, wall, 5);
            PlacementController.LineTiles(start, new TilePos(start.X, start.Y + 3), line);
            Assert.AreEqual(4, line.Count, "a dragged line covers every tile from end to end");
            foreach (var t in line) runner.Enqueue(new PlaceBuilding { Player = runner.HumanPlayer, Def = wall, Origin = t });
            runner.Enqueue(new PlaceBuilding { Player = runner.HumanPlayer, Def = gate, Origin = new TilePos(start.X, start.Y + 4) });
            yield return SimWait.Ticks(runner, 3);

            int walls = 0, gates = 0;
            foreach (var b in m.State.Buildings)
            {
                if (b.Def != wall && b.Def != gate) continue;
                var go = GameObject.Find(m.Defs.buildings[b.Def].id + " #" + b.Id);
                Assert.IsNotNull(go, "piece #" + b.Id + " has a view");
                Assert.IsNotEmpty(go.GetComponentsInChildren<Renderer>(), "and it draws something");
                if (b.Def == wall) walls++; else gates++;
            }
            Assert.AreEqual(4, walls);
            Assert.AreEqual(1, gates);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator BuyingTheTownWallRaisesARingOfModels()
        {
            yield return MatchScene.Load(); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Layout = MapLayout.Badlands;
            runner.Restart();
            yield return SimWait.Ticks(runner);
            var m = runner.Match;
            int me = runner.HumanPlayer;
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            Assert.IsNotNull(root.Q<Button>("build-townwall"), "the build bar offers the Town Wall");
            var p = m.State.Players[me];
            p.Wood += 1000; p.Gold += 1000;
            Assert.AreEqual(FortResult.Ok, FortSystem.CheckBuy(m.State, m.Defs, me));
            runner.Enqueue(new BuyTownWall { Player = me });
            var f = FortSystem.Side(m.State, me);
            float giveUp = Time.realtimeSinceStartup + 60f;
            while ((f.Ring.Count == 0 || f.Raise < f.Ring.Count) && Time.realtimeSinceStartup < giveUp) yield return SimWait.Ticks(runner, 10);
            Assert.AreEqual(1, f.Level, "the wall is bought");
            Assert.Greater(f.Sections, 10, "and its ring stands");
            yield return SimWait.Ticks(runner, 2);

            int seen = 0;
            foreach (var b in m.State.Buildings)
            {
                if (b.Owner != me || !Walls.IsPieceDef(m.State, b.Def)) continue;
                var go = GameObject.Find(m.Defs.buildings[b.Def].id + " #" + b.Id);
                Assert.IsNotNull(go, "section #" + b.Id + " has a view");
                Assert.IsNotEmpty(go.GetComponentsInChildren<Renderer>(), "and it draws something");
                seen++;
            }
            Assert.AreEqual(f.Sections, seen, "every raised section is on screen");
            LogAssert.NoUnexpectedReceived();
        }

        // A column of free tiles in the player's build zone where a piece may go on each.
        static TilePos FreeRun(Match m, int player, int def, int length)
        {
            for (int x = 2; x < 30; x++)
                for (int y = 2; y < 30; y++)
                {
                    bool ok = true;
                    for (int k = 0; k < length && ok; k++)
                        ok = Placement.Validate(m.State, m.Defs, player, def, new TilePos(x, y + k)) == PlacementResult.Ok;
                    if (ok) return new TilePos(x, y);
                }
            Assert.Fail("no free run of tiles for a wall line");
            return default;
        }
    }
}
