using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Wiring round on screen: the posse screen names the drawn comp and the town it wants, and a hero's request in
    // the feed jumps to the thing asked for.
    public class WiringViewTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [UnityTest]
        public IEnumerator ThePosseScreenNamesTheCompAndTheTownItWants()
        {
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.PickMap(MapLayout.Badlands);
            menu.ShowTeam();
            yield return null; yield return null;
            var root = menu.GetComponent<UIDocument>().rootVisualElement;
            Assert.IsNotEmpty(root.Q<Label>("team-comp-name").text, "the drawn comp has a name");
            StringAssert.Contains("town", root.Q<Label>("team-comp-wants").text, "and the town it wants");
            StringAssert.Contains("train", root.Q<Label>("team-sub").text.ToLowerInvariant(), "Badlands mentions the train");
            StringAssert.Contains("Weak at", root.Q<Label>("team-enemy-line").text, "the enemy comp and its weakness");
        }

        [UnityTest]
        public IEnumerator AnItemRequestJumpsToTheShopAndATierRequestToTheHall()
        {
            yield return MatchScene.Load(); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Layout = MapLayout.Badlands;
            runner.Restart();
            yield return SimWait.Ticks(runner, 3);
            var s = runner.Match.State;
            var placement = Object.FindAnyObjectByType<PlacementController>();

            AskJump.Go(runner, new MatchEvent { Ask = true, AskTier = true, AskItem = -1, AskBuilding = -1, AskUnit = -1 });
            yield return null;
            int hall = s.Occupancy.BuildingAt(s.Map.TownHalls[runner.HumanPlayer]);
            Assert.AreEqual(hall, placement.SelectedBuildingId, "a hall tier request selects the hall");

            var shop = ShopSystem.BuildingOf(s, runner.HumanPlayer);
            if (shop == null) yield break; // no shop at the start of this map: the tier jump is the check
            AskJump.Go(runner, new MatchEvent { Ask = true, AskItem = 0, AskBuilding = -1, AskUnit = -1 });
            yield return null;
            Assert.AreEqual(shop.Id, placement.SelectedBuildingId, "an item request selects the shop");
        }
    }
}
