using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The one-lane map's towers on screen: the Push and Defend bar, a model each, and the shield on the info card.
    public class LaneTowerViewTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [UnityTest]
        public IEnumerator TargetBarOnOneLaneIsPushAndDefend()
        {
            yield return SceneManager.LoadSceneAsync("Match"); yield return null; yield return null;
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var buttons = root.Q("target-bar").Query<Button>().ToList();
            Assert.AreEqual(2, buttons.Count);
            Assert.AreEqual("Defend", buttons[0].Q<Label>(className: "target-button__name").text);
            Assert.AreEqual("Push", buttons[1].Q<Label>(className: "target-button__name").text);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator SelectingAnEnemyTowerShowsItIsShielded()
        {
            yield return SceneManager.LoadSceneAsync("Match"); yield return null; yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var m = runner.Match;
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var inner = Tower(m, 1, "innertower");
            var outer = Tower(m, 1, "outertower");

            placement.Select(inner.Id);
            yield return null; yield return null;
            var status = root.Q<Label>("info-status").text;
            StringAssert.StartsWith("Enemy town", status);
            StringAssert.Contains("shielded", status);
            StringAssert.Contains("75%", status);
            Assert.AreEqual("7000 / 7000", root.Q<Label>("info-hp").text);
            Assert.AreEqual("40 per shot", root.Q<Label>("info-output").text);

            placement.Select(outer.Id);
            yield return null; yield return null;
            StringAssert.StartsWith("Enemy town", root.Q<Label>("info-status").text);
            StringAssert.DoesNotContain("shielded", root.Q<Label>("info-status").text);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator EveryLaneTowerHasAModel()
        {
            yield return SceneManager.LoadSceneAsync("Match"); yield return null; yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            int found = 0;
            float outerHeight = 0, innerHeight = 0;
            foreach (var b in runner.Match.State.Buildings)
            {
                string id = runner.Match.Defs.buildings[b.Def].id;
                if (id != "outertower" && id != "innertower") continue;
                var go = GameObject.Find(id + " #" + b.Id);
                Assert.IsNotNull(go, id + " #" + b.Id + " has a view");
                var renderers = go.GetComponentsInChildren<Renderer>();
                Assert.IsNotEmpty(renderers, "and it draws something");
                var box = renderers[0].bounds;
                foreach (var r in renderers) box.Encapsulate(r.bounds);
                // The stand-in for an unknown id is a squat block (about 1.2 tall); a real tower rises well above it.
                Assert.Greater(box.size.y, 3f, id + " has its own tall model, not the fallback");
                if (id == "outertower") outerHeight = box.size.y; else innerHeight = box.size.y;
                found++;
            }
            Assert.Greater(innerHeight, outerHeight, "the inner tower stands taller than the outer");
            Assert.AreEqual(4, found);
            LogAssert.NoUnexpectedReceived();
        }

        static Building Tower(Match m, int owner, string id)
        {
            foreach (var b in m.State.Buildings)
                if (b.Owner == owner && m.Defs.buildings[b.Def].id == id) return b;
            Assert.Fail("no " + id + " for player " + owner);
            return null;
        }
    }
}
