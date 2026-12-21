using System.Collections;
using AgeOfVillages.Sim;
using AgeOfVillages.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    public class MatchSceneSmokeTest
    {
        // The project's startup services (Assets/PlayerAuthentication) sign in when Play mode starts and log the
        // result. Waiting for that here keeps its log out of the test's own log scope, so NoUnexpectedReceived
        // judges only what the match scene logs.
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [UnityTest]
        public IEnumerator MatchSceneRunsWithoutErrors()
        {
            yield return MatchScene.Load();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            Assert.IsNotNull(runner);
            yield return new WaitForSeconds(3f);
            Assert.Greater(runner.Match.State.Tick, 20);
            yield return TextPixels.AssertDrawsOnScreen("at the end of MatchSceneRunsWithoutErrors");
            LogAssert.NoUnexpectedReceived();
            Assert.IsNotNull(Object.FindAnyObjectByType<MapView>());
            Assert.GreaterOrEqual(Object.FindObjectsByType<BuildingView>().Length, 2);
        }

        [UnityTest]
        public IEnumerator PressingPlayStartsBadlandsWithFiveHeroes()
        {
            yield return SceneManager.LoadSceneAsync("Match");
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            Assert.AreEqual(MapLayout.Badlands, runner.Match.State.Map.Layout);
            Assert.AreEqual(5, runner.Match.State.TeamSize);
            yield return SimWait.Ticks(runner, 20);
            yield return TextPixels.AssertDrawsOnScreen("at the end of PressingPlayStartsBadlandsWithFiveHeroes");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator PlacingAHouseThroughTheControllerBuildsIt()
        {
            yield return MatchScene.Load();
            yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var d = runner.Match.Defs;
            int house = DefIndex.Building(d, "house");
            TilePos spot = FindValidSpot(runner.Match, 0, house);
            runner.Enqueue(new PlaceBuilding { Player = 0, Def = house, Origin = spot });
            yield return SimWait.Ticks(runner, 5);
            // The bot (player 1) may already have placed its own first site, so count the human's buildings:
            // the town hall, the new house site and the player's two lane towers.
            Assert.AreEqual(4, CountOwnedBy(runner.Match, 0));
            Assert.IsTrue(HasBuildingAt(runner.Match, 0, house, spot));
            var doc = Object.FindAnyObjectByType<UIDocument>();
            Assert.IsNotNull(doc.rootVisualElement.Q("board-panel"));
            Assert.IsNotNull(doc.rootVisualElement.Q("end-screen"));
            yield return TextPixels.AssertDrawsOnScreen("at the end of PlacingAHouseThroughTheControllerBuildsIt");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ResignShowsEndScreenAndRestartWorks()
        {
            yield return MatchScene.Load(); yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Enqueue(new Resign { Player = 0 }); yield return SimWait.Ticks(runner);
            Assert.AreEqual(Winner.Player1, runner.Match.State.Winner);
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            Assert.AreEqual(DisplayStyle.Flex, root.Q("end-screen").resolvedStyle.display);
            int seed = runner.Seed;
            runner.Restart(); yield return SimWait.Ticks(runner);
            Assert.AreEqual(seed + 1, runner.Seed, "play again moves on to the next seed");
            Assert.AreEqual(Winner.None, runner.Match.State.Winner);
            Assert.AreEqual(DisplayStyle.None, root.Q("end-screen").resolvedStyle.display);
            yield return TextPixels.AssertDrawsOnScreen("at the end of ResignShowsEndScreenAndRestartWorks");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TargetBarButtonsSetTheTarget()
        {
            yield return MatchScene.Load(); yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            yield return null;
            var bar = Object.FindAnyObjectByType<TargetBar>();
            var buttons = root.Q("target-bar").Query<Button>().ToList();
            int points = runner.Match.State.Points.Length;
            Assert.AreEqual(points + 2, buttons.Count, "Defend, one button per capture point and one for the enemy town");
            Assert.AreEqual(Targets.Home(runner.Match.State), bar.ButtonTargets[0], "Defend comes first");
            Assert.AreEqual(Targets.EnemyTown(runner.Match.State), bar.ButtonTargets[points + 1]);

            int before = runner.Match.State.Players[0].TargetId;
            int index = bar.ButtonTargets[0] == before ? 1 : 0;
            int pick = bar.ButtonTargets[index];
            var other = buttons[index];
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = other;
                other.SendEvent(submit);
            }
            yield return SimWait.Ticks(runner);
            Assert.AreEqual(pick, runner.Match.State.Players[0].TargetId);
            Assert.IsTrue(other.ClassListContains("current"));
            yield return TextPixels.AssertDrawsOnScreen("at the end of TargetBarButtonsSetTheTarget");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator BoardPanelPlacesADeputy()
        {
            yield return MatchScene.Load(); yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var board = Object.FindAnyObjectByType<BoardPanel>();
            var m = runner.Match;
            int sheriff = DefIndex.Building(m.Defs, "sheriff");
            int deputy = DefIndex.Unit(m.Defs, "deputy");

            // A real Sheriff's Office, through the same command the build menu sends; the debug fast-forward lets the
            // builder walk there and finish it.
            runner.Enqueue(new PlaceBuilding { Player = 0, Def = sheriff, Origin = FindValidSpot(m, 0, sheriff) });
            for (int i = 0; i < 40 && Board.TokensOwned(m.State, m.Defs, 0, deputy) == 0; i++)
            {
                runner.DebugFastForward(50);
                yield return null;
            }
            Assert.Greater(Board.TokensOwned(m.State, m.Defs, 0, deputy), 0, "the Sheriff's Office was finished");
            yield return ClearBoard(runner);
            Assert.IsFalse(board.Open, "the first recruits are a message, not a panel");
            board.SetOpen(true);
            yield return null; yield return null;

            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var stack = root.Q("stack-deputy");
            var slot0 = root.Q("slot-0");
            var slot1 = root.Q("slot-1");
            Assert.IsNotNull(stack); Assert.IsNotNull(slot0); Assert.IsNotNull(slot1);

            // Click the tray's deputy stack (press, capture, release) to pick a token up ...
            Press(stack, stack.worldBound.center);
            Assert.IsTrue(stack.HasPointerCapture(PointerId.mousePointerId), "the press captures the pointer");
            Release(stack, stack.worldBound.center);
            Assert.IsFalse(stack.HasPointerCapture(PointerId.mousePointerId), "the release lets the pointer go");
            Assert.AreEqual(deputy, board.HeldUnit);
            // ... then click the front-left slot to put it down.
            Press(slot0, slot0.worldBound.center);
            Release(slot0, slot0.worldBound.center);
            yield return SimWait.Ticks(runner);
            Assert.AreEqual(deputy, m.State.Players[0].BoardSlots[0]);
            Assert.AreEqual(-1, board.HeldUnit);

            // Drag it a slot to the right: press on slot 0, move past the drag threshold onto slot 1, release there.
            Press(slot0, slot0.worldBound.center);
            Move(slot0, slot1.worldBound.center);
            Release(slot0, slot1.worldBound.center);
            yield return SimWait.Ticks(runner);
            Assert.AreEqual(-1, m.State.Players[0].BoardSlots[0]);
            Assert.AreEqual(deputy, m.State.Players[0].BoardSlots[1]);

            // Right-click clears it.
            Press(slot1, slot1.worldBound.center, 1);
            Release(slot1, slot1.worldBound.center, 1);
            yield return SimWait.Ticks(runner);
            Assert.AreEqual(-1, m.State.Players[0].BoardSlots[1]);
            yield return TextPixels.AssertDrawsOnScreen("at the end of BoardPanelPlacesADeputy");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator MovingATokenOntoTheSameUnitKeepsBoth()
        {
            yield return MatchScene.Load(); yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var board = Object.FindAnyObjectByType<BoardPanel>();
            var m = runner.Match;
            int sheriff = DefIndex.Building(m.Defs, "sheriff");
            int deputy = DefIndex.Unit(m.Defs, "deputy");
            runner.Enqueue(new PlaceBuilding { Player = 0, Def = sheriff, Origin = FindValidSpot(m, 0, sheriff) });
            for (int i = 0; i < 40 && Board.TokensOwned(m.State, m.Defs, 0, deputy) == 0; i++)
            {
                runner.DebugFastForward(50);
                yield return null;
            }
            Assert.GreaterOrEqual(Board.TokensOwned(m.State, m.Defs, 0, deputy), 2);
            yield return ClearBoard(runner);

            board.Pick(deputy, -1); board.DropOn(0);
            board.Pick(deputy, -1); board.DropOn(1);
            yield return SimWait.Ticks(runner);
            Assert.AreEqual(deputy, m.State.Players[0].BoardSlots[0]);
            Assert.AreEqual(deputy, m.State.Players[0].BoardSlots[1]);

            board.Pick(deputy, 0); // drag the deputy in slot 0 onto the deputy in slot 1
            board.DropOn(1);
            yield return SimWait.Ticks(runner);
            Assert.AreEqual(deputy, m.State.Players[0].BoardSlots[0], "no token is lost");
            Assert.AreEqual(deputy, m.State.Players[0].BoardSlots[1]);
            Assert.AreEqual(2, Board.TokensPlaced(m.State, m.Defs, 0, deputy));
            yield return TextPixels.AssertDrawsOnScreen("at the end of MovingATokenOntoTheSameUnitKeepsBoth");
            LogAssert.NoUnexpectedReceived();
        }

        // Recruits may have joined the board by themselves (automatic enlisting); the board tests start from an empty
        // one. A cleared slot is never refilled.
        static IEnumerator ClearBoard(MatchRunner runner)
        {
            var slots = runner.Match.State.Players[runner.HumanPlayer].BoardSlots;
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] != -1) runner.Enqueue(new SetBoardSlot { Player = runner.HumanPlayer, Slot = i, UnitDef = -1 });
            yield return SimWait.Ticks(runner);
            for (int i = 0; i < slots.Length; i++) Assert.AreEqual(-1, slots[i], "slot " + i + " cleared");
        }

        // A town with no farm runs out of food: the HUD says it is starving, that its farms feed nobody while it has
        // homes, and that the next wave cannot be paid for lack of food (gold is still in stock).
        [UnityTest]
        public IEnumerator RunningOutOfFoodIsExplainedOnScreen()
        {
            yield return MatchScene.Load(); yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var m = runner.Match;
            int sheriff = DefIndex.Building(m.Defs, "sheriff");
            int deputy = DefIndex.Unit(m.Defs, "deputy");
            // Direct test write on this match's own defs: no recruit joins by itself, so none is fielded while the
            // town still has food and the slot below is the only one.
            m.Defs.rules.autoEnlistMinWorkers = 1000;
            runner.Enqueue(new PlaceBuilding { Player = 0, Def = sheriff, Origin = FindValidSpot(m, 0, sheriff) });
            var p = m.State.Players[0];
            for (int i = 0; i < 100 && p.Food >= 1000; i++)
            {
                runner.DebugFastForward(100);
                yield return null;
            }
            Assert.Less(p.Food, 1000, "the stock ran out");
            Assert.AreEqual(Winner.None, m.State.Winner);
            Assert.Greater(Board.TokensOwned(m.State, m.Defs, 0, deputy), 0, "the Sheriff's Office was finished");
            Assert.Greater(p.Population, 0, "someone is left to recruit");
            Assert.GreaterOrEqual(p.Gold, m.Defs.units[deputy].costGold * 1000, "gold is not what stops the wave");

            runner.Enqueue(new SetBoardSlot { Player = 0, Slot = 0, UnitDef = deputy });
            yield return SimWait.Ticks(runner);
            Assert.Less(p.Food, m.Defs.units[deputy].costFood * 1000, "still too little food for a deputy");

            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var starving = root.Q<Label>("starving");
            Assert.IsFalse(starving.ClassListContains("hidden"));
            Assert.AreEqual(DisplayStyle.Flex, starving.resolvedStyle.display, "the starving banner is shown");
            StringAssert.StartsWith("No food", starving.text);

            var feeds = root.Q<Label>("feeds-value");
            Assert.AreEqual("feeds 0", feeds.text);
            Assert.IsTrue(feeds.ClassListContains("bad"), "housing allows more people than the farms feed");
            Assert.AreEqual(DisplayStyle.Flex, feeds.resolvedStyle.display);

            var units = root.Q<Label>("wave-units");
            StringAssert.EndsWith("- no food", units.text);
            StringAssert.StartsWith("0 of 1", units.text);
            yield return TextPixels.AssertDrawsOnScreen("at the end of RunningOutOfFoodIsExplainedOnScreen");
            LogAssert.NoUnexpectedReceived();
        }

        // Pointer events as the mouse sends them, at a panel position.
        static void Press(VisualElement target, Vector2 at, int button = 0)
        {
            var ev = new Event { type = EventType.MouseDown, mousePosition = at, button = button, clickCount = 1 };
            using (var e = PointerDownEvent.GetPooled(ev)) target.SendEvent(e);
        }

        static void Move(VisualElement target, Vector2 at)
        {
            var ev = new Event { type = EventType.MouseDrag, mousePosition = at, button = 0 };
            using (var e = PointerMoveEvent.GetPooled(ev)) target.SendEvent(e);
        }

        static void Release(VisualElement target, Vector2 at, int button = 0)
        {
            var ev = new Event { type = EventType.MouseUp, mousePosition = at, button = button, clickCount = 1 };
            using (var e = PointerUpEvent.GetPooled(ev)) target.SendEvent(e);
        }

        internal static TilePos FindValidSpot(Match m, int player, int def)
        {
            var map = m.State.Map;
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    var t = new TilePos(x, y);
                    if (Placement.Validate(m.State, m.Defs, player, def, t) == PlacementResult.Ok) return t;
                }
            Assert.Fail("No valid spot for building def " + def);
            return default;
        }

        static int CountOwnedBy(Match m, int player)
        {
            int n = 0;
            foreach (var b in m.State.Buildings) if (b.Owner == player) n++;
            return n;
        }

        static bool HasBuildingAt(Match m, int player, int def, TilePos origin)
        {
            foreach (var b in m.State.Buildings)
                if (b.Owner == player && b.Def == def && b.Origin.X == origin.X && b.Origin.Y == origin.Y) return true;
            return false;
        }
    }
}
