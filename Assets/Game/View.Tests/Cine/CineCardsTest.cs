using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AgeOfVillages.Sim;
using AgeOfVillages.View.Cine;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The Watch cards of a core match: nothing takes the camera without a click, the cards keep two minutes apart and
    // one at a time, a plain hero death brings none, and an old card leaves no dead button in the news list.
    public class CineCardsTest
    {
        [TearDown]
        public void PutThingsBack()
        {
            CineSettings.ForceAuto = null;
            CineData.Reload();
        }

        /// <summary>One hero kills another, credited as in a fight (the hit's stamp and the health are direct writes).</summary>
        internal static void Kill(MatchState s, int killer, int victim)
        {
            var t = TeamSystem.Of(s, s.Heroes[victim]);
            t.HitTick = Enumerable.Repeat(-1, s.Heroes.Length).ToArray();
            t.HitTick[killer] = s.Tick;
            HeroSystem.HeroUnit(s, s.Heroes[victim]).Hp = 0;
        }

        internal static List<int> Side(MatchState s, int owner)
        {
            return Enumerable.Range(0, s.Heroes.Length).Where(i => s.Heroes[i].Owner == owner && HeroSystem.HeroUnit(s, s.Heroes[i]) != null).ToList();
        }

        static IEnumerator CoreMatch()
        {
            var last = typeof(SkirmishSetup).GetProperty("Last");
            last.SetValue(null, new SkirmishSetup { HouseRules = "stream" });
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            last.SetValue(null, null);
        }

        [UnityTest, Timeout(540000)]
        public IEnumerator OverAWholeMatchNothingTakesTheCameraAndTheCardsKeepTheirDistance()
        {
            yield return CoreMatch();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var d = runner.GetComponent<CineDirector>();
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            Assert.IsTrue(Stream.On(runner.Match.State), "the core game");
            var cards = new List<(int Tick, string Kind, string Chip)>();
            d.Moments.Raised += a => cards.Add((a.Tick, a.Kind, a.Chip));
            CineSettings.ForceAuto = true; // Cinematics on Full, as it comes
            runner.DebugBotPlaysHuman = true;
            while (runner.Match.State.Winner == Winner.None && runner.Match.State.Tick < 18000)
            {
                runner.DebugFastForward(30);
                yield return null;
                Assert.IsFalse(d.Playing, "a scene started by itself at tick " + runner.Match.State.Tick + ": " + d.PlayingId);
                Assert.IsTrue(rts.enabled, "the camera stays the player's");
                Assert.LessOrEqual(CineAlertChips.Current.Showing, 1, "one card at a time");
            }
            Debug.Log("[cine-cards] " + runner.Match.State.Winner + " at " + runner.Match.State.Tick + ": " + string.Join(" | ", cards.Select(c => c.Tick / 600 + ":" + (c.Tick / 10 % 60).ToString("00") + " " + c.Kind + " " + c.Chip)));
            Assert.Greater(cards.Count, 2, "cards were offered");
            // Only something that really happened may follow a staged scene sooner.
            for (int i = 1; i < cards.Count; i++)
                if (Staged(cards[i].Kind) || !Staged(cards[i - 1].Kind))
                    Assert.GreaterOrEqual(cards[i].Tick - cards[i - 1].Tick, 1200, cards[i - 1].Chip + ", then " + cards[i].Chip);
            Assert.LessOrEqual(cards.Count(c => c.Kind == CineMoments.MapEventKind), 2, "the first train and the first map event");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator OnlyTheFirstKillAndStreaksOfThreeAreOfferedAndAnOldCardLeavesNoButton()
        {
            yield return CoreMatch();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var chips = CineAlertChips.Current;
            var root = Object.FindAnyObjectByType<HudController>().Root;
            var s = runner.Match.State;
            var set = CineData.File.settings;
            set.cardGapSeconds = 0f;
            set.alertSeconds = 2f;
            var kinds = new List<string>();
            CineMoments.Current.Raised += a => kinds.Add(a.Kind);
            int me = Side(s, runner.HumanPlayer)[0];
            var them = Side(s, 1 - runner.HumanPlayer);
            Assert.GreaterOrEqual(them.Count, 5);

            // Nobody's kill (a tower's, a monster's), then the match's first, a second, a third in a row.
            HeroSystem.HeroUnit(s, s.Heroes[them[0]]).Hp = 0;
            yield return SimWait.Ticks(runner, 3);
            CollectionAssert.IsEmpty(kinds, "a death without a killer is no news");
            Kill(s, me, them[1]);
            yield return SimWait.Ticks(runner, 3);
            CollectionAssert.AreEqual(new[] { "firstblood" }, kinds);
            yield return null; yield return null;
            Assert.AreEqual(1, WatchButtons(root), "the news list offers it");
            Kill(s, me, them[2]);
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(1, kinds.Count, "the second is an ordinary death");
            Kill(s, me, them[3]);
            yield return SimWait.Ticks(runner, 3);
            CollectionAssert.AreEqual(new[] { "firstblood", "streak" }, kinds);
            StringAssert.Contains("3 KILLS IN A ROW", chips.NewestText.ToUpperInvariant());

            // Not clicked, it goes, and its button with it.
            float giveUp = Time.realtimeSinceStartup + 10f;
            while (chips.Showing > 0 && Time.realtimeSinceStartup < giveUp) yield return null;
            Assert.AreEqual(0, chips.Showing, "gone by itself");
            for (int i = 0; i < 30; i++) yield return null;
            Assert.AreEqual(0, WatchButtons(root), "no dead button stays in the list");

            // With the two minutes on, the next kill in the row passes: the last card is too fresh.
            set.cardGapSeconds = 120f;
            Kill(s, me, them[4]);
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(2, kinds.Count, "no card so soon after the last");
        }

        static bool Staged(string kind) { return kind == CineMoments.MapEventKind || kind == "noon"; }

        [UnityTest, Timeout(240000)]
        public IEnumerator TheTrainNeverHoldsBackTheFirstKill()
        {
            yield return CoreMatch();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var s = runner.Match.State;
            Assert.AreEqual(120f, CineData.File.settings.cardGapSeconds);
            var moments = CineMoments.Current;
            Assert.IsNotNull(moments.MapEvent(Vector3.zero, "Train coming", "", "", ""));
            Assert.IsNull(moments.MapEvent(Vector3.zero, "Flash flood coming", "", "", ""), "two staged scenes keep apart");
            var kinds = new List<string>();
            moments.Raised += a => kinds.Add(a.Kind);
            Kill(s, Side(s, runner.HumanPlayer)[0], Side(s, 1 - runner.HumanPlayer)[0]);
            yield return SimWait.Ticks(runner, 3);
            CollectionAssert.AreEqual(new[] { "firstblood" }, kinds);
            Assert.IsNull(moments.MapEvent(Vector3.zero, "Train coming", "", "", ""), "a staged scene waits for the kill's card");
        }

        static int WatchButtons(VisualElement root)
        {
            return root.Query<Button>().ToList().Count(b => b.text.StartsWith("Watch (") && b.resolvedStyle.display != DisplayStyle.None);
        }

        // A house beside the hall, on the side the camera would come from: it looks from another side.
        [Test]
        public void TheFallingHallIsSeenPastTheRoofs()
        {
            var match = new MatchSession(MapLayout.Badlands, 1, 5, 1, DefsLoader.Load()).Match;
            var s = match.State;
            s.Buildings.Clear();
            Vector3 hall = new Vector3(50.5f, 0f, 50.5f), attacker = new Vector3(50.5f, 0f, 40f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, CineStage.ClearYaw(s, match.Defs, hall, attacker)), 0.1f, "from the attacker's side");
            s.Buildings.Add(new Building { Def = DefIndex.Building(match.Defs, "house"), Origin = new TilePos(50, 44), Hp = 1, Complete = true });
            Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(0f, CineStage.ClearYaw(s, match.Defs, hall, attacker))), 14f, "not over a house in the way");
        }
    }
}
