using System.Collections;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// A full store sends out a column of wagons: the stock's card says so before it happens, the list when it happens, and
    /// the wagons are seen on the trail. Pictures "column-*" at 1366x768, beside CoreHudTest's.
    /// </summary>
    public class ColumnViewTest
    {
        readonly CoreHudTest core = new CoreHudTest();
        [SetUp] public void ForgetSetupPicks() { core.ForgetSetupPicks(); }
        [TearDown] public void PutThingsBack() { core.PutThingsBack(); }

        [UnityTest, Timeout(300000)]
        public IEnumerator AFullStoreSaysWhatItSendsAndTheWagonsRoll()
        {
            yield return CoreHudTest.StartCoreGame();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var hud = Object.FindAnyObjectByType<HudController>();
            var doc = hud.GetComponent<UIDocument>();
            var rig = Object.FindAnyObjectByType<RtsCamera>();
            IEnumerator Shot(string name) { return CoreHudTest.Shot(doc, "column-" + name, 1366, 768); }
            runner.DebugBotPlaysHuman = true;
            runner.DebugFastForward(5850 - s.Tick);
            runner.DebugBotPlaysHuman = false;

            void FullOfWood() { s.Players[me].Food = s.Players[me].Gold = 500000; s.Players[me].Wood = EconSystem.StorageCap(s, d, me) * 1000; }

            // Just before: the full stock's card.
            FullOfWood();
            rig.LookAt(WorldSpace.FromMilli(Geo.TileCenter(s.Map.TownHalls[me])), 26f);
            var stat = hud.Root.Q("wood-value").parent;
            HoverCard.Show(stat, () => StorageMarks.Current.Card(1));
            yield return null;
            Assert.IsTrue(HudOverlapTest.Shown(hud.Root.Q("storage-max-wood")));
            StringAssert.Contains(StreamColumn.Says(d), HoverCard.Card.Q<Label>("hover-card-hint").text);
            yield return Shot("1-card");
            HoverCard.Hide();

            // It leaves: one line in the list, and the wagons on the trail that line names.
            Assert.Less(s.Tick, 6000);
            FullOfWood();
            runner.DebugFastForward(6001 - s.Tick);
            var sent = s.HouseRules.Events.Last(e => e.Kind == HouseRuleEventKind.Column && e.Player == me);
            for (int f = 0; f < 20; f++) yield return null;
            string line = Enumerable.Range(0, EventFeed.Current.Count).Select(i => EventFeed.Current.TextOf(i)).FirstOrDefault(t => t.StartsWith("Wagon column"));
            Assert.AreEqual("Wagon column: our full store sends " + StreamColumn.Wagons(d, sent.Gold) + " down the " + StreamActions.LaneName(sent.Hero), line);
            Assert.Less(s.Players[me].Wood, EconSystem.StorageCap(s, d, me) * 1000);
            var wagons = s.Units.Where(u => !u.IsHero && u.Owner == me && u.Lane == sent.Hero && d.units[u.Def].id == d.houseRules.stream.column.unit).ToList();
            Assert.GreaterOrEqual(wagons.Count, sent.Gold);
            var first = wagons.OrderBy(u => u.Id).Last();
            runner.DebugFastForward(40);
            rig.LookAt(WorldSpace.FromMilli(first.Pos), 16f);
            for (int f = 0; f < 40; f++) yield return null;
            yield return Shot("2-leaves");
            runner.DebugFastForward(250);
            rig.LookAt(WorldSpace.FromMilli(first.Pos), 20f);
            for (int f = 0; f < 40; f++) yield return null;
            yield return Shot("3-front");
        }
    }
}
