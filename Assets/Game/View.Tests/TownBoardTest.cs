using System.Collections;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>The core game's town board and the one choice made at a building. Pictures: town-board-* in the folder of CoreControlsViewTest.</summary>
    public class TownBoardTest
    {
        [TearDown]
        public void CloseIt() { StreamBoard.SetOpen(false); typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null); }

        static void Press(Button b) { Assert.IsNotNull(b); using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); } }

        static bool Shown(VisualElement e) { return e != null && HudOverlapTest.Shown(e); }

        static IEnumerator Frames(int n) { for (int f = 0; f < n; f++) yield return null; }

        static IEnumerator Pictures(UIDocument doc, string name)
        {
            yield return CoreControlsViewTest.Shot(doc, name, 1366, 768);
            yield return CoreControlsViewTest.Shot(doc, name, 1920, 1080);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator OneBoardRaisesTheTownAndItsNoticeLeadsToTheTowerThatWaits()
        {
            MatchLaunch.StartSkirmish(new SkirmishSetup { Layout = MapLayout.Badlands, Seed = 3, HouseRules = "stream" });
            yield return null;
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var root = Object.FindAnyObjectByType<HudController>().Root;
            var doc = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var waiting = new System.Collections.Generic.List<Building>();

            foreach (int minute in new[] { 5, 14, 30 })
            {
                runner.DebugBotPlaysHuman = true;
                while (s.Tick < minute * 600 && s.Winner == Winner.None) runner.DebugFastForward(Mathf.Min(300, minute * 600 - s.Tick));
                runner.DebugBotPlaysHuman = false;
                Assert.AreEqual(Winner.None, s.Winner, "still on at minute " + minute);
                BuildBoardHud.SetOpen(false);
                StreamBoard.SetOpen(true);
                yield return SimWait.Ticks(runner, 8);
                yield return Frames(6);
                Assert.IsTrue(Shown(root.Q(StreamBoard.WindowName)));
                for (int i = 0; i < TownLines.List(d).Count; i++)
                {
                    var now = TownLines.Of(s, d, me, i);
                    string id = TownLines.List(d)[i].id;
                    if (now.At == null) Assert.IsFalse(Shown(root.Q("board-line-" + id)), id + " is not built: not listed");
                    else if (now.Next) Assert.AreNotEqual(DisplayStyle.None, root.Q("board-line-" + id).resolvedStyle.display, id);
                    if (now.Next && now.Left == 0) Assert.AreEqual(now.Check == TechResult.Ok || (id == TownLines.Hall && now.Check == TechResult.CannotAfford), root.Q<Button>("board-buy-" + id).enabledSelf, id); // a Town Hall short of its price can be put in line
                }
                TownLines.OpenChoices(s, d, me, waiting);
                Assert.AreEqual(waiting.Count > 0, Shown(root.Q("board-notice")), "the notice, only while a tower waits");
                yield return Pictures(doc, "town-board-minute-" + minute);
            }

            // One press raises a line; the row shows it growing.
            s.Players[me].Wood = s.Players[me].Gold = 90000000; // direct test write
            s.Tech.Players[me].HallTier = 3;
            int homes = TownLines.Index(d, "homes");
            s.Tech.Players[me].Raised[homes] = 0; s.Tech.Players[me].RaiseTicks[homes] = 0;
            yield return SimWait.Ticks(runner, 7);
            Press(root.Q<Button>("board-buy-homes"));
            yield return SimWait.Ticks(runner, 8);
            Assert.Greater(s.Tech.Players[me].RaiseTicks[homes], 0);
            Assert.IsTrue(root.Q("board-line-homes").Query<Label>().ToList().Any(l => l.text.StartsWith("Growing") && Shown(l)));

            // Two plain towers wait: the notice, the mark on the button, the way there, the choice, and the same for the other.
            int plain = DefIndex.Building(d, "watchtower"), gatling = DefIndex.Building(d, "gatlingtower");
            var towers = s.Buildings.Where(b => b.Owner == me && b.Complete && b.Hp > 0 && (b.Def == plain || d.buildings[b.Def].upgradeOf == "watchtower")).Take(2).ToList();
            Assert.AreEqual(2, towers.Count, "the computer built two towers by now");
            foreach (var t in s.Buildings.Where(b => b.Owner == me && b.Def == plain && !towers.Contains(b))) t.Def = gatling; // direct test write: chosen already
            foreach (var t in towers) { t.Def = plain; s.Tech.Buildings.RemoveAll(e => e.BuildingId == t.Id); }
            yield return SimWait.Ticks(runner, 8);
            TownLines.OpenChoices(s, d, me, waiting);
            Assert.AreEqual(2, waiting.Count);
            Assert.IsTrue(Shown(root.Q("board-notice")));
            Assert.AreEqual("2 towers wait for your choice", root.Q<Label>("board-notice-title").text);
            yield return Pictures(doc, "town-board-notice");
            Press(root.Q<Button>("board-show-me"));
            yield return SimWait.Ticks(runner, 8);
            yield return Frames(40);
            Assert.IsFalse(StreamBoard.Open);
            Assert.AreEqual(waiting[0].Id, placement.SelectedBuildingId, "its card is open");
            Assert.IsTrue(Shown(root.Q(TowerChoice.BoxName)));
            Assert.AreEqual("2", root.Q<Label>("town-mark").text);
            yield return Pictures(doc, "town-board-tower-card");
            Press(root.Q<Button>("choose-gatlingtower"));
            yield return SimWait.Ticks(runner, 8);
            Assert.AreEqual("1", root.Q<Label>("town-mark").text);
            var same = root.Q<Button>("choose-same");
            Assert.IsTrue(Shown(same));
            yield return Pictures(doc, "town-board-tower-same");
            Press(same);
            yield return SimWait.Ticks(runner, 8);
            Assert.IsFalse(Shown(root.Q<Label>("town-mark")));
            Assert.IsFalse(Shown(root.Q(TowerChoice.BoxName)));
            StreamBoard.SetOpen(true);
            yield return SimWait.Ticks(runner, 8);
            Assert.IsFalse(Shown(root.Q("board-notice")), "chosen: the notice is gone");
        }
    }
}
