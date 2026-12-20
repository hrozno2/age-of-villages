using System.Collections;
using System.IO;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// DEBUG: a player started with <c>-menuShots &lt;folder&gt;</c> walks the front end on its own and writes a screenshot
    /// of every screen (several title backdrops, the skirmish screen on every map and faction, the loading screen, the
    /// campaign seam, settings, the tutorial's cards, the pause menu)
    /// into the folder, then quits. Saves go to that folder too and the player's tutorial flag is put back, so nothing
    /// of the player's own is touched. Without the argument it does nothing.
    /// </summary>
    public sealed class MenuShots : MonoBehaviour
    {
        string folder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-menuShots")
                {
                    var go = new GameObject("Menu shots");
                    DontDestroyOnLoad(go);
                    go.AddComponent<MenuShots>().folder = args[i + 1];
                    SaveSlots.RootOverride = args[i + 1];
                }
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            bool hadFlag = PlayerPrefs.HasKey(GameSettings.TutorialOfferedKey);
            int flag = PlayerPrefs.GetInt(GameSettings.TutorialOfferedKey, 0);
            string size = Screen.width.ToString();

            for (int v = 0; v < 6; v++)
            {
                MenuShot.ForcedSeed = 1000 + v * 7919;
                yield return Open(MatchLaunch.MenuScene);
                var shot = FindAnyObjectByType<MenuShot>();
                yield return Shoot("shot-" + v + "-" + shot.Scene + "-" + shot.Time + "-" + shot.Stance + "-" + size);
            }
            var menu = FindAnyObjectByType<MainMenu>();
            menu.ShowLoad(); yield return Shoot("2-load-" + size);
            menu.ShowSettings(); yield return Shoot("3-settings-" + size);
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 0);
            menu.NewGame(); yield return Shoot("4-tutorial-offer-" + size);
            menu.ShowMaps(); yield return Shoot("5-maps-" + size);
            menu.PickMap(MapLayout.Badlands); menu.ShowTeam(); yield return Shoot("6-team-" + size);
            // The skirmish screen on every layout, and with each faction and the comp picks.
            string keepFaction = menu.PlayerFaction, keepRival = menu.RivalFaction;
            var keepLevel = menu.Level;
            foreach (var l in MainMenu.Layouts()) { menu.PickMap(l); yield return Shoot("5-maps-" + l + "-" + size); }
            menu.PickMap(MapLayout.Badlands);
            foreach (var f in FactionCatalog.All) { menu.PickFaction(f.id); yield return Shoot("5-faction-" + f.id + "-" + size); }
            menu.PickRival(FactionArt.Dominion); menu.PickDifficulty(Difficulty.Hardcase); menu.PickComp(TeamComps.Classic);
            yield return Shoot("6-team-classic-" + size);
            menu.ShowLoadingPreview(); yield return Shoot("9-loading-" + size);
            menu.PickFaction(keepFaction); menu.PickRival(keepRival); menu.PickDifficulty(keepLevel); menu.PickComp(null);
            menu.ShowCampaign(); yield return Shoot("2-campaign-" + size);
            if (menu.Campaign is CampaignScreen campaign && CampaignScreen.LoadLessons() != null)
            {
                campaign.ShowChapters(); yield return Shoot("2-chapters-" + size);
                foreach (var c in CampaignScreen.LoadLessons().Chapters) { campaign.StartChapter(c.Id); yield return Shoot("2-chapter-" + c.Id + "-" + size); }
                campaign.ShowChapters();
            }
            menu.ShowTitle(); yield return Shoot("1-title-" + size);

            menu.ShowLessons(); yield return Shoot("1-lessons-" + size);
            menu.StartTutorial();
            float giveUp = Time.realtimeSinceStartup + 30f;
            while ((FindAnyObjectByType<TrainingOverlay>() == null || !FindAnyObjectByType<TrainingOverlay>().Active) && Time.realtimeSinceStartup < giveUp) yield return null;
            for (int f = 0; f < 60; f++) yield return null;
            yield return Shoot("lesson-" + size);
            var end = FindAnyObjectByType<EndScreen>();
            end.OpenMenu(); yield return Shoot("7-pause-" + size);
            end.ShowSettings();
            yield return Shoot("8-pause-settings-" + size);

            if (hadFlag) PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, flag); else PlayerPrefs.DeleteKey(GameSettings.TutorialOfferedKey);
            PlayerPrefs.Save();
            Application.Quit();
        }

        static IEnumerator Open(string scene)
        {
            SceneManager.LoadScene(scene);
            for (int f = 0; f < 20; f++) yield return null;
        }

        IEnumerator Shoot(string name)
        {
            for (int f = 0; f < 15; f++) yield return null;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            yield return null;
            yield return null;
        }
    }
}
