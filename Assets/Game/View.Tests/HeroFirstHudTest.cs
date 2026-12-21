using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Hero-first round: Buy on the resource bar trades at the Marketplace, a hero card's need button does what it
    // says, and the shared hover card tells an item's and an upgrade's exact numbers.
    public class HeroFirstHudTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [TearDown]
        public void Unpin() { MatchRunner.PinComps = null; HoverCard.Hide(); }

        [UnityTest]
        public IEnumerator BuyOnTheResourceBarTradesALotAtTheMarketplace()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var m = runner.Match;
            var buy = root.Q<Button>("bar-buy-wood");
            Assert.IsNotNull(buy, "the wood stat has a Buy button");
            Assert.IsTrue(buy.ClassListContains("greyed"), "greyed with no Marketplace");

            Building market = null;
            yield return BuySectionTest.Build(runner, MarketSystem.MarketId, b => market = b, b => b.Complete);
            yield return SimWait.Ticks(runner, 6);
            Assert.IsFalse(buy.ClassListContains("greyed"), "live once the Marketplace stands");
            StringAssert.StartsWith("Buy " + MarketSystem.BuyPrice(m.State, m.Defs, 0, Resource.Wood), buy.Q<Label>().text);

            var p = m.State.Players[0];
            p.Gold = 1000 * 1000; // direct test write: gold to trade with
            int wood = p.Wood, gold = p.Gold, price = MarketSystem.BuyPrice(m.State, m.Defs, 0, Resource.Wood);
            InfoCardControlsTest.Submit(buy);
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(wood + m.Defs.market.lot * 1000, p.Wood, "one lot of wood came in");
            Assert.AreEqual(gold - price * 1000, p.Gold, "at the going price");
            Assert.Greater(MarketSystem.BuyPrice(m.State, m.Defs, 0, Resource.Wood), price, "the next lot costs more");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator AHeroCardsNeedButtonDoesWhatItSays()
        {
            MatchRunner.PinComps = new[] { TeamComps.Classic, TeamComps.Classic };
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var m = runner.Match;
            m.State.Players[0].Wood = m.State.Players[0].Gold = 5000 * 1000; // direct test write: the town can pay
            yield return SimWait.Ticks(runner, 10);

            var h = Teams.At(m.State, 0, 0);
            var need = HeroNeeds.Of(m.State, m.Defs, h);
            Assert.AreNotEqual(NeedKind.None, need.Kind, "the first hero wants something at the start");
            Assert.AreEqual(HeroNeeds.Label(m.State, m.Defs, need), root.Q<Label>("roster-need-text-0").text);
            var button = root.Q<Button>("roster-need-do-0");
            Assert.AreEqual(HeroNeeds.Verb(need.Kind), button.Q<Label>().text);

            string why = HeroNeeds.Blocked(m.State, m.Defs, 0, need);
            if (why.Length > 0)
            {
                // Blocked: the card says why and the button is greyed.
                Assert.AreEqual(why, root.Q<Label>("roster-need-why-0").text);
                Assert.IsTrue(button.ClassListContains("greyed"), "a blocked need's button is greyed");
                LogAssert.NoUnexpectedReceived();
                yield break;
            }
            var shop = ShopSystem.Of(m.State, 0);
            int queued = shop != null ? shop.Queue.Count : 0;
            InfoCardControlsTest.Submit(button);
            yield return SimWait.Ticks(runner, 3);
            switch (need.Kind)
            {
                case NeedKind.Building: Assert.AreEqual(need.Subject, placement.Def, "Build starts placing that building"); break;
                case NeedKind.Item:
                    Assert.Greater(shop.Queue.Count, queued, "Craft queues the item (step " + HeroNeeds.CraftStep(m.State, m.Defs, 0, need.Subject)
                        + ", check " + ShopSystem.CheckCraft(m.State, m.Defs, 0, System.Math.Max(0, HeroNeeds.CraftStep(m.State, m.Defs, 0, need.Subject))) + ")");
                    break;
                case NeedKind.Tier: Assert.AreEqual(TechJob.Tier, TownTech.Entry(m.State, HallId(m.State)).Job, "Raise starts the hall tier"); break;
                case NeedKind.Bond: Assert.IsTrue(Object.FindAnyObjectByType<BoardPanel>().Open, "the board opens"); break;
            }
            placement.Cancel();
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TheHoverCardTellsAnItemAndAnUpgradeExactly()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var m = runner.Match;
            var d = m.Defs;

            // An item: its name, every stat from defs, cost, time, parts.
            int coat = -1;
            for (int i = 0; i < d.shop.items.Count; i++) if (d.shop.items[i].parts != null && d.shop.items[i].parts.Count > 0 && d.shop.items[i].hp > 0) { coat = i; break; }
            Assert.GreaterOrEqual(coat, 0, "some built item adds health");
            var it = d.shop.items[coat];
            var shop = ShopSystem.BuildingOf(m.State, 0);
            placement.Select(shop.Id);
            yield return null; yield return null;
            InfoCardControlsTest.Submit(root.Q<Button>("shop-view-item"));
            yield return null; yield return null;
            var cell = root.Q("shop-item-" + it.id);
            Assert.IsNotNull(cell);
            using (var enter = PointerEnterEvent.GetPooled()) { enter.target = cell; cell.SendEvent(enter); }
            yield return Until(() => HoverCard.Open); // it opens once the pointer has rested there
            Assert.IsTrue(HoverCard.Open, "hovering the item opens the card");
            string text = HoverCard.Shown.AllText();
            StringAssert.Contains(it.name, text);
            StringAssert.Contains("+" + it.hp + " health", text);
            StringAssert.Contains(it.costWood > 0 ? it.costWood + " wood" : it.costGold + " gold", text);
            StringAssert.Contains("Built from", text);
            placement.Select(0);
            HoverCard.Hide();

            // An upgrade: the hall tier, with its price and what it unlocks.
            placement.Select(m.State.Occupancy.BuildingAt(m.State.Map.TownHalls[0]));
            yield return null; yield return null;
            var tier = root.Q("cell-buy-tier");
            Assert.IsNotNull(tier, "the hall's action row has its tier button");
            using (var enter = PointerEnterEvent.GetPooled()) { enter.target = tier; tier.SendEvent(enter); }
            yield return Until(() => HoverCard.Open);
            text = HoverCard.Shown.AllText();
            var price = TownTech.TierPrice(d, 2);
            StringAssert.Contains("Become a " + BuyPanel.TierName(d, 2), text);
            StringAssert.Contains(price.Wood + " wood", text);
            StringAssert.Contains("Hero Shop items unlock", text);
            LogAssert.NoUnexpectedReceived();
        }

        static IEnumerator Until(System.Func<bool> done)
        {
            float giveUp = Time.realtimeSinceStartup + 2f;
            while (!done() && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        static int HallId(MatchState s) { return s.Occupancy.BuildingAt(s.Map.TownHalls[0]); }
    }
}
