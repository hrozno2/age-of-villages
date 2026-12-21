using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Glue round: the resource bar's full state at the storage limit, the helps' chips, the discount mark on the posse
    // header, and a Thunderbird hint lighting its call button.
    public class GlueHudTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [TearDown]
        public void Hide() { HoverCard.Hide(); }

        static bool Shown(VisualElement e)
        {
            for (var p = e; p != null; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None || p.ClassListContains("hidden")) return false;
            return true;
        }

        [UnityTest]
        public IEnumerator TheResourceBarShowsAStockFullAtItsStorageLimit()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var root = Object.FindAnyObjectByType<HudController>().Root;
            var m = runner.Match;
            var s = m.State;
            int cap = EconSystem.StorageCap(s, m.Defs, 0);
            Assert.Less(cap, int.MaxValue, "Badlands has a storage limit");
            var gold = root.Q<Label>("gold-value");
            var max = root.Q<Label>("storage-max-gold");
            Assert.IsNotNull(max, "the gold stat has its max mark");

            s.Players[0].Gold = (cap - 50) * 1000; // direct test write: under the limit
            yield return SimWait.Ticks(runner, 2);
            Assert.IsFalse(Shown(max), "no mark under the limit");
            Assert.IsFalse(gold.ClassListContains("stat__value--full"));

            s.Players[0].Gold = (cap + 200) * 1000; // direct test write: over the limit, so spending a little leaves it full
            s.Players[0].Wood = 0;
            yield return SimWait.Ticks(runner, 2);
            Assert.IsTrue(Shown(max), "the max mark shows at the limit");
            Assert.IsTrue(gold.ClassListContains("stat__value--full"), "the amount turns the full colour");
            Assert.IsFalse(Shown(root.Q<Label>("storage-max-wood")), "only the full stock is marked");

            VisualElement stat = gold;
            while (stat != null && !stat.ClassListContains("stat")) stat = stat.parent;
            HoverCard.Show(stat, () => StorageMarks.Current.Card(2));
            yield return null;
            Assert.IsTrue(HoverCard.Open, "the gold stat has a hover card");
            StringAssert.Contains(StorageMarks.StorageFullLine, HoverCard.Card.Q<Label>("hover-card-blocked").text);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator HelpsShowAsChipsAndTheDiscountMarksThePosse()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var root = Object.FindAnyObjectByType<HudController>().Root;
            var m = runner.Match;
            var s = m.State;
            yield return SimWait.Ticks(runner, 2);
            Assert.IsFalse(Shown(root.Q(HelpChips.RowName)), "no chips while no help runs");

            // The sim re-checks the discount step every discount.checkTicks: set it well clear of a check.
            int every = m.Defs.econ.discount.checkTicks;
            while (s.Tick % every > every - 10) yield return null;
            var side = EconSystem.Side(s, 0);
            side.BountyTicks = 600; side.Provisions = true; // direct test write: a bounty running, provisions on
            side.Step = 2; side.DiscountOn = true; // direct test write: the catch-up discount open and on
            yield return SimWait.Ticks(runner, 3);
            Assert.IsFalse(root.Q(HelpChips.RowName).ClassListContains("hidden"), "the helps run (their times are on the statistics board)");
            StringAssert.StartsWith("Bounty ", root.Q<Label>("help-chip-0").text);
            Assert.AreEqual("Provisions", root.Q<Label>("help-chip-2").text);
            Assert.IsTrue(root.Q<Label>("help-chip-1").ClassListContains("hidden"), "hired hands are not running");
            var mark = root.Q<Label>("roster-discount");
            Assert.IsTrue(Shown(mark), "the posse header marks the discount");
            Assert.AreEqual(EconSystem.DiscountPercent(s, m.Defs, 0) + "% off", mark.text);
            Assert.Greater(EconSystem.DiscountPercent(s, m.Defs, 0), 0);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
