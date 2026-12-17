using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Loop-town round: the Town plan opens from its button, ticks a set once the town has its buildings, and a click
    // on a line still to build opens that building's entry in the build menu. Balance3: groups start folded.
    public class TownPlanPanelTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [UnityTest]
        public IEnumerator TheTownPlanTicksASetAndOpensABuildEntry()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var m = runner.Match;
            Assert.IsTrue(TownPlan.Active(m.State, m.Defs), "the plan is on on Badlands");
            var toggle = root.Q<Button>(TownPlanPanel.ToggleName);
            Assert.IsNotNull(toggle);
            yield return SimWait.Ticks(runner, 5);
            StringAssert.StartsWith("Town plan ", root.Q<Label>("town-plan-summary").text);
            Assert.IsTrue(root.Q(TownPlanPanel.PanelName).ClassListContains("hidden"), "closed by default");

            InfoCardControlsTest.Submit(toggle);
            yield return null; yield return null;
            Assert.IsFalse(root.Q(TownPlanPanel.PanelName).ClassListContains("hidden"), "the button opens it");
            // Balance3: every group starts folded to one summary line; a click on it shows its lines.
            yield return SimWait.Ticks(runner, 5);
            Assert.IsNull(root.Q("town-plan-line-0"), "the groups start folded");
            StringAssert.Contains(" of ", root.Q<Button>("town-plan-group-" + TownPlanLines.Heroes).Q<Label>().text);
            InfoCardControlsTest.Submit(root.Q<Button>("town-plan-group-" + TownPlanLines.Sets));
            yield return null;

            // The Garrison: its three buildings, finished by a direct write, tick its line.
            var lines = TownPlanLines.Lines(m.State, m.Defs, runner.HumanPlayer);
            int set = lines.FindIndex(l => l.Group == TownPlanLines.Sets && l.Text.StartsWith("The Garrison"));
            Assert.GreaterOrEqual(set, 0, "the sets are listed");
            Assert.IsFalse(lines[set].Done);
            var built = new System.Collections.Generic.List<int>();
            foreach (var id in m.Defs.plan.sets.Find(x => x.id == "garrison").ids)
            {
                int def = DefIndex.Building(m.Defs, id);
                built.Add(def);
                var spot = MatchSceneSmokeTest.FindValidSpot(m, runner.HumanPlayer, def);
                var b = new Building { Id = m.State.NextEntityId++, Owner = runner.HumanPlayer, Def = def, Origin = spot, Hp = m.Defs.buildings[def].hp,
                    BuildProgress = m.Defs.buildings[def].buildTicks, Complete = true };
                m.State.Buildings.Add(b);
                m.State.Occupancy.Set(b, m.Defs.buildings[def]);
            }
            yield return SimWait.Ticks(runner, 10);
            // A finished line sorts after the open ones of its group, so look it up again.
            lines = TownPlanLines.Lines(m.State, m.Defs, runner.HumanPlayer);
            set = lines.FindIndex(l => l.Group == TownPlanLines.Sets && l.Text.StartsWith("The Garrison"));
            Assert.IsTrue(lines[set].Done);
            var row = root.Q("town-plan-line-" + set);
            Assert.IsNotNull(row);
            Assert.IsTrue(row.ClassListContains("town-plan__line--done"), "ticked once the town has the set");
            StringAssert.Contains("check", ((DrawnIcon)row.Q(className: "town-plan__tick")).Key);

            // A line still to build (not a camp or the Meeting House): its click opens the build entry.
            lines = TownPlanLines.Lines(m.State, m.Defs, runner.HumanPlayer);
            int click = lines.FindIndex(l => !l.Done && l.Reveal >= 0 && !built.Contains(l.Reveal) && !Gathering.IsCamp(m.Defs, l.Reveal)
                && l.Reveal != SupportSystem.HouseDef(m.Defs) && m.Defs.buildings[l.Reveal].category != "Defence");
            Assert.GreaterOrEqual(click, 0, "some line to build");
            int clickDef = lines[click].Reveal;
            if (lines[click].Group != TownPlanLines.Sets)
            {
                InfoCardControlsTest.Submit(root.Q<Button>("town-plan-group-" + lines[click].Group));
                yield return null;
            }

            InfoCardControlsTest.Submit(root.Q<Button>("town-plan-line-" + click));
            yield return null;
            var entry = root.Q("build-" + m.Defs.buildings[clickDef].id);
            Assert.IsNotNull(entry, "the build menu has the building");
            Assert.IsTrue(entry.ClassListContains("build-button--asked"), "the click opens its build entry");
            yield return TextPixels.AssertDrawsOnScreen("at the end of TheTownPlanTicksASetAndOpensABuildEntry");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
