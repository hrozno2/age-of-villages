using System.Collections;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Stream = AgeOfVillages.Sim.Stream;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The core game's panels keep their buttons, rows and pages from one opening to the next, so that opening one is no
    /// stutter. What they show must still be of now: the building that is selected, the item that is picked, the price
    /// the shop asks at this moment.
    /// </summary>
    public class PanelReuseTest
    {
        [TearDown]
        public void ForgetSetup() { StreamBoard.SetOpen(false); typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null); }

        static void Press(Button b) { using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); } }

        static int Gold(VisualElement of)
        {
            var tag = of.Q<PriceTag>();
            var coin = tag.Q(className: "pn-price__coin--gold");
            return coin == null || coin.ClassListContains("hidden") ? 0 : int.Parse(((Label)tag[tag.IndexOf(coin) + 1]).text);
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator KeptPanelsShowTheBuildingTheItemAndThePriceOfNow()
        {
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, new SkirmishSetup { HouseRules = "stream" });
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var root = Object.FindAnyObjectByType<HudController>().Root;
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            runner.DebugBotPlaysHuman = true;
            runner.DebugFastForward(6000);
            runner.DebugBotPlaysHuman = false;
            s.Players[me].Gold = 0; // direct test write: the town's shop orders nothing by itself meanwhile
            yield return SimWait.Ticks(runner, 3);

            // Two buildings with the same buttons: the second takes the first one's, and they speak of the second.
            var two = StreamOrders.SoldierBuildings(s, me).GroupBy(id => s.Buildings.Find(b => b.Id == id).Def).First(g => g.Count() > 1).Take(2).ToArray();
            runner.Enqueue(new SetBuildingLane { Player = me, BuildingId = two[0], Lane = 0 });
            runner.Enqueue(new SetBuildingLane { Player = me, BuildingId = two[1], Lane = 1 });
            yield return SimWait.Ticks(runner, 2);
            placement.Select(two[0]);
            yield return null; yield return null;
            var north = root.Q<Button>("send-lane-0"); var middle = root.Q<Button>("send-lane-1");
            Assert.IsTrue(north.ClassListContains("done"), "the first building's own trail is marked");
            placement.Select(two[1]);
            yield return null; yield return null;
            Assert.AreSame(north, root.Q<Button>("send-lane-0"), "the buttons are kept");
            Assert.IsFalse(north.ClassListContains("done"), "the first building's trail is not the second's");
            Assert.IsTrue(middle.ClassListContains("done"), "the second building's own trail is marked");
            Press(north);
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(0, Stream.LaneOf(s, two[1]), "a kept button orders the selected building");

            // The town board's rows: a building that is gone leaves its row to the next one.
            placement.Select(0);
            StreamBoard.SetOpen(true);
            yield return null; yield return null;
            s.Buildings.Find(b => b.Id == two[0]).Hp = 0; // direct test write: the first one falls
            yield return SimWait.Ticks(runner, 7);
            Assert.IsNull(root.Q("board-row-" + two[0]), "no row for a building that fell");
            foreach (int id in StreamOrders.SoldierBuildings(s, me))
            {
                var b = s.Buildings.Find(x => x.Id == id);
                Assert.AreEqual(d.buildings[b.Def].name + "  Lv " + TownTech.Level(s, b), root.Q("board-row-" + id).Q<Label>().text);
                Assert.IsTrue(root.Q<Button>("board-trail-" + id + "-" + System.Math.Min(3, Stream.LaneOf(s, id))).ClassListContains("current"), "its own trail is lit");
            }
            Press(root.Q<Button>("board-trail-" + two[1] + "-2"));
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(2, Stream.LaneOf(s, two[1]), "a kept row orders its own building");
            StreamBoard.SetOpen(false);

            // The shop's open page: the price falls when the hero gets a part, and rises again when it has the item.
            var h = s.Heroes.First(x => x.Owner == me);
            var sp = ShopSystem.Of(s, me);
            foreach (var l in new[] { h.Items, sp.Queue, sp.QueueFor, sp.Shelf, sp.ShelfIdle, sp.ShelfFor, sp.ShelfAt }) l.Clear(); // direct test write, as below: nothing owned, nothing on the way
            int item = Enumerable.Range(0, d.shop.items.Count).First(i => d.shop.items[i].parts != null && d.shop.items[i].parts.Count > 0 && StreamItems.Goals(s, d, h).Contains(i));
            placement.Select(ShopSystem.BuildingOf(s, me).Id);
            yield return null; yield return null;
            Press(root.Q<Button>("shop-item-" + d.shop.items[item].id));
            int part = ShopSystem.ItemIndex(d, d.shop.items[item].parts[0]), whole = 0;
            foreach (int gets in new[] { -1, part, item, part })
            {
                if (gets >= 0) h.Items.Add(gets);
                // Read again every fifth tick, and the match goes on meanwhile: right within ten ticks.
                int until = s.Tick + 10;
                yield return null;
                while (Wrong(s, d, me, item, root).Length > 0 && s.Tick < until) yield return null;
                Assert.AreEqual("", Wrong(s, d, me, item, root), "after getting " + gets);
                if (gets < 0) whole = Gold(root.Q("shop-page"));
                else if (gets == part && h.Items.Count == 1) Assert.Less(Gold(root.Q("shop-page")), whole, "cheaper with a part in hand");
            }
        }

        // The first thing the open shop shows that is not so; empty when all of it is.
        static string Wrong(MatchState s, GameDefs d, int me, int picked, VisualElement root)
        {
            if (root.Q<Label>("shop-page-name").text != d.shop.items[picked].name) return "the page is another item's";
            if (Gold(root.Q("shop-page")) != StreamItems.Price(s, d, me, picked, out _)) return "the page's price";
            for (int i = 0; i < d.shop.items.Count; i++)
            {
                var cell = root.Q("shop-item-" + d.shop.items[i].id);
                if (Gold(cell) != StreamItems.Price(s, d, me, i, out _)) return "the price of " + d.shop.items[i].id;
                if (cell.ClassListContains("core-item--wanted") != HeroNeeds.WantItem(s, d, me, i).Count > 0) return "whether a hero needs " + d.shop.items[i].id;
            }
            return "";
        }
    }
}
