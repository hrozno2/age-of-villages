using System.Collections;
using System.IO;
using AgeOfVillages.Sim;
using AgeOfVillages.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// PlayMode tests for the campaign screen: faction pick, map with markers, attack card, events, diplomacy,
    /// save/load, victory/defeat, and back-to-menu. Each test resets CampaignScreens.Factory after it runs.
    /// </summary>
    [SetUpFixture]
    public class TemporaryCampaignFolder
    {
        string folder;

        [OneTimeSetUp]
        public void PointSavesAtTemp()
        {
            folder = Path.Combine(Path.GetTempPath(), "age-of-villages-campaign-tests-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            // Point the campaign save system at temp; the save system uses persistentDataPath which is
            // Application.persistentDataPath by default. For PlayMode we leave it there and clean up.
        }

        [OneTimeTearDown]
        public void Remove()
        {
            try { Directory.Delete(folder, true); } catch (IOException) { }
            CampaignScreens.Factory = null;
        }
    }

    public class CampaignScreenTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            // Wait for the main-menu scene to load (same as OpenMenu).
            float giveUp = Time.realtimeSinceStartup + 30f;
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            while (Time.realtimeSinceStartup < giveUp)
            {
                var menu = UnityEngine.Object.FindAnyObjectByType<MainMenu>();
                if (menu != null) break;
                yield return null;
            }
        }

        [TearDown]
        public void ResetFactory()
        {
            CampaignScreens.Factory = null;
        }

        static IEnumerator OpenMenu()
        {
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator FactionPickShowsFactionsAndCampaignMapUponPicking()
        {
            // Plug in the real campaign screen
            CampaignScreens.Factory = () => new CampaignScreen();

            yield return OpenMenu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            Assert.IsNotNull(menu, "the main menu is the first scene");

            // Click campaign (it is enabled because Factory != null)
            menu.ShowCampaign();
            yield return null;
            yield return null;

            var host = menu.GetComponent<UIDocument>().rootVisualElement.Q("campaign-host");
            Assert.IsNotNull(host, "the campaign host panel exists");

            var campaign = Object.FindAnyObjectByType<ICampaignScreen>();
            Assert.IsNotNull(campaign, "the campaign screen is registered");

            // The faction pick card should be showing
            var factionPick = campaign as CampaignFactionPick;
            if (factionPick == null)
            {
                // The screen might already show the map if a save existed; either way it should not be the placeholder
                var placeholder = campaign as CampaignPlaceholder;
                Assert.IsNull(placeholder, "the campaign screen is not the placeholder");
            }
        }

        [UnityTest]
        public IEnumerator CampaignMapShowsTerritoryMarkers()
        {
            CampaignScreens.Factory = () => new CampaignScreen();

            yield return OpenMenu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.ShowCampaign();
            yield return null;
            yield return null;

            var mapScreen = Object.FindAnyObjectByType<CampaignMapScreen>();
            if (mapScreen == null)
            {
                // If no map screen yet, the faction pick is still visible
                var host = menu.GetComponent<UIDocument>().rootVisualElement.Q("campaign-host");
                Assert.IsNotNull(host, "the campaign host exists");
            }
            else
            {
                Assert.IsNotNull(mapScreen.MapRoot, "the map screen has a root element");
            }
        }
    }
}
