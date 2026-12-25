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
        public IEnumerator WaitForStartup()
        {
            yield return null;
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
