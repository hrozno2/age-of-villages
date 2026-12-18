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
            menu.ShowTitle(); yield return Shoot("1-title-" + size);

            menu.StartTutorial();
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (FindAnyObjectByType<TutorialOverlay>() == null && Time.realtimeSinceStartup < giveUp) yield return null;
            for (int f = 0; f < 30; f++) yield return null;
            var tut = FindAnyObjectByType<TutorialOverlay>();
            var runner = FindAnyObjectByType<MatchRunner>();
            var hud = FindAnyObjectByType<HudController>();
            int guard = 0;
            while (tut != null && tut.Active && guard++ < 12)
            {
                yield return Shoot("tutorial-" + tut.ShownSteps.Count + "-" + tut.StepId + "-" + size);
                var m = runner.Match;
                switch (tut.StepId)
                {
                    case "build":
                        int house = DefIndex.Building(m.Defs, "house");
                        for (int y = 0; y < m.State.Map.Height; y++)
                            for (int x = 0; x < m.State.Map.Width; x++)
                                if (Placement.Validate(m.State, m.Defs, 0, house, new TilePos(x, y)) == PlacementResult.Ok)
                                {
                                    runner.Enqueue(new PlaceBuilding { Player = 0, Def = house, Origin = new TilePos(x, y) });
                                    y = m.State.Map.Height; break;
                                }
                        break;
                    case "staff": runner.Enqueue(new AutoWorkers { Player = 0, BuildingId = m.State.Buildings[0].Id }); break;
                    case "wave": runner.DebugFastForward(m.State.Players[0].WaveCountdown + 2); break;
                    case "hero": var p = FindAnyObjectByType<HeroPanel>(); p.Select(p.Slot == 1 ? 2 : 1); break;
                    case "shop": runner.Enqueue(new QueueCraft { Player = 0, Item = 0 }); break;
                    case "keys": hud.State.ForceScoreboard = true; break;
                    default: tut.Advance(); break;
                }
                for (int f = 0; f < 10; f++) yield return null;
                hud.State.ForceScoreboard = false;
            }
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
