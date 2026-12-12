using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    public class DefendTownTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [UnityTest]
        public IEnumerator DefendButtonSetsTheTargetHome()
        {
            yield return SceneManager.LoadSceneAsync("Match"); yield return new WaitForSeconds(0.3f);
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var defend = root.Q("target-bar").Query<Button>().First();
            StringAssert.Contains("Defend", defend.Q<Label>(className: "target-button__name").text);
            Assert.AreNotEqual(Targets.Home(runner.Match.State), runner.Match.State.Players[0].TargetId);

            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = defend;
                defend.SendEvent(submit);
            }
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(Targets.Home(runner.Match.State), runner.Match.State.Players[0].TargetId);
            Assert.IsTrue(defend.ClassListContains("current"));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator AnEnemyInTheZoneRaisesTheAlert()
        {
            yield return SceneManager.LoadSceneAsync("Match"); yield return new WaitForSeconds(0.3f);
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var alert = root.Q<Label>("town-alert");
            var defend = root.Q("target-bar").Query<Button>().First();
            Assert.IsTrue(alert.ClassListContains("hidden"), "no alert at the start");
            Assert.IsFalse(defend.ClassListContains("alert"));

            // Test-only write, as the sim tests do: an enemy rider walks into the human's zone.
            var s = runner.Match.State;
            var hall = s.Map.TownHalls[runner.HumanPlayer];
            var defIndex = DefIndex.Unit(runner.Match.Defs, "rider");
            var def = runner.Match.Defs.units[defIndex];
            s.Units.Add(new Unit
            {
                Id = s.NextEntityId++, Owner = 1 - runner.HumanPlayer, Def = defIndex, Slot = -1,
                Pos = Geo.TileCenter(new TilePos(hall.X + 6, hall.Y + 6)),
                Hp = def.hp, MaxHp = def.hp, Damage = def.damage, CooldownTicks = def.cooldownTicks,
            });
            yield return null; yield return null;
            Assert.IsFalse(alert.ClassListContains("hidden"), "the alert shows");
            Assert.AreEqual("TOWN UNDER ATTACK", alert.text);
            Assert.IsTrue(defend.ClassListContains("alert"), "the Defend button pulses");

            s.Units.RemoveAt(s.Units.Count - 1);
            yield return null; yield return null;
            Assert.IsTrue(alert.ClassListContains("hidden"), "and goes once the zone is clear");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
