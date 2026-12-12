using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The selected building's card: its buttons send commands the match acts on, and the HUD shows the result.
    public class InfoCardControlsTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [UnityTest]
        public IEnumerator MinusAndPlusChangeStaffingAndTheFreeReadout()
        {
            yield return SceneManager.LoadSceneAsync("Match"); yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var m = runner.Match;
            int farmDef = DefIndex.Building(m.Defs, "farm");
            var spot = MatchSceneSmokeTest.FindValidSpot(m, 0, farmDef);
            runner.Enqueue(new PlaceBuilding { Player = 0, Def = farmDef, Origin = spot });
            Building farm = null;
            for (int i = 0; i < 40 && (farm == null || farm.Workers < 2); i++)
            {
                runner.DebugFastForward(50);
                yield return null;
                farm = BuildingAt(m, spot);
            }
            Assert.IsNotNull(farm);
            Assert.AreEqual(2, farm.Workers, "a new farm fills itself");

            placement.Select(farm.Id);
            yield return null; yield return null;
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var free = root.Q<Label>("free-value");
            var count = root.Q<Label>("workers-count");
            Assert.AreEqual(DisplayStyle.Flex, root.Q("info-workers-panel").resolvedStyle.display, "the card shows the workers row");
            Assert.AreEqual("2 / 2", count.text);
            int freeBefore = EconomySystem.FreeWorkers(m.State, m.Defs, 0);

            Submit(root.Q<Button>("workers-minus"));
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(1, farm.Workers);
            Assert.IsTrue(farm.HandSet);
            Assert.AreEqual("1 / 2", count.text);
            int freeNow = EconomySystem.FreeWorkers(m.State, m.Defs, 0);
            Assert.GreaterOrEqual(freeNow, freeBefore + 1, "the worker taken off is free");
            Assert.AreEqual("free " + freeNow, free.text);

            Submit(root.Q<Button>("workers-plus"));
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(2, farm.Workers);
            Assert.AreEqual("2 / 2", count.text);
            Assert.AreEqual("free " + EconomySystem.FreeWorkers(m.State, m.Defs, 0), free.text);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ATradeButtonChangesTheResourceBar()
        {
            yield return SceneManager.LoadSceneAsync("Match"); yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var m = runner.Match;
            int marketDef = DefIndex.Building(m.Defs, MarketSystem.MarketId);
            var spot = MatchSceneSmokeTest.FindValidSpot(m, 0, marketDef);
            runner.Enqueue(new PlaceBuilding { Player = 0, Def = marketDef, Origin = spot });
            Building market = null;
            for (int i = 0; i < 40 && (market == null || market.Workers < 1); i++)
            {
                runner.DebugFastForward(50);
                yield return null;
                market = BuildingAt(m, spot);
            }
            Assert.IsNotNull(market);
            Assert.AreEqual(1, market.Workers, "the marketplace is staffed");

            placement.Select(market.Id);
            yield return null; yield return null;
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            Assert.AreEqual(DisplayStyle.Flex, root.Q("info-market").resolvedStyle.display, "the card shows the trades");
            var sell = root.Q<Button>(MarketPanel.TradeName(Resource.Wood, Resource.Gold));
            StringAssert.StartsWith("100 wood → 25 gold", sell.Q<Label>(className: "trade-button__text").text);
            Assert.IsTrue(sell.enabledSelf, "the town has the wood");
            var gold = root.Q<Label>("gold-value");
            var wood = root.Q<Label>("wood-value");
            int goldBefore = int.Parse(gold.text), woodBefore = int.Parse(wood.text);
            // No mine, sawmill or capture point yet, so only the trade moves these two stocks.
            Assert.AreEqual(m.State.Players[0].Gold / 1000, goldBefore);

            Submit(sell);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(goldBefore + 25, int.Parse(gold.text));
            Assert.AreEqual(woodBefore - 100, int.Parse(wood.text));
            Assert.IsFalse(sell.enabledSelf, "the market is cooling down");
            StringAssert.StartsWith("Next trade in", root.Q<Label>("trade-status").text);
            LogAssert.NoUnexpectedReceived();
        }

        internal static void Submit(Button b)
        {
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = b;
                b.SendEvent(submit);
            }
        }

        internal static Building BuildingAt(Match m, TilePos origin)
        {
            foreach (var b in m.State.Buildings)
                if (b.Origin.X == origin.X && b.Origin.Y == origin.Y) return b;
            return null;
        }
    }
}
