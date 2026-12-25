using System.Collections;
using Directory = System.IO.Directory;
using File = System.IO.File;
using Path = System.IO.Path;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The skirmish setup goes map, people, flag; one step shows at a time. The owner's decisions (23 Dec): only the
    /// strongest maps, each with its own weather (no picker); the flag is the player's own name and logo, look only;
    /// no posse pick, no house rules. The match starts in the core game on the map's weather.
    /// With AOV_TEXT_SHOTS=folder each step is written there at 1366 x 768.
    /// </summary>
    public class SkirmishStepsTest
    {
        static readonly string[] SetupKeys = { SkirmishSetup.RaceKey, SkirmishSetup.RivalRaceKey, Banners.NameKey, Banners.LogoKey };
        readonly System.Collections.Generic.Dictionary<string, string> kept = new System.Collections.Generic.Dictionary<string, string>();

        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_TEXT_SHOTS"); } }

        // The setup remembers its picks in PlayerPrefs. The test starts from none and puts back what it found, pass or fail.
        [SetUp]
        public void ForgetSetupPicks()
        {
            kept.Clear();
            foreach (var key in SetupKeys)
            {
                if (PlayerPrefs.HasKey(key)) kept[key] = PlayerPrefs.GetString(key);
                PlayerPrefs.DeleteKey(key);
            }
        }

        [TearDown]
        public void PutSetupPicksBack()
        {
            Banners.Clear();
            foreach (var key in SetupKeys)
            {
                if (kept.TryGetValue(key, out string was)) PlayerPrefs.SetString(key, was); else PlayerPrefs.DeleteKey(key);
            }
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TheSetupGoesMapPeopleFlagAndTheCoreGameStartsOnTheMapsWeather()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null;
            yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var doc = menu.GetComponent<UIDocument>();
            var root = doc.rootVisualElement;
            menu.NewGame();
            yield return null;

            // Step 1: the five strongest maps, each with its own weather, nothing to pick but the map.
            Assert.AreEqual(0, menu.Step);
            Assert.IsTrue(Shown(root, "map-row") && !Shown(root, "race-grid") && !Shown(root, "logo-row"), "step 1 shows only the ground");
            Assert.IsTrue(Shown(root, "map-seed"), "with its seed");
            Assert.AreEqual(5, root.Q("map-row").childCount, "a ticket for each of the five maps");
            Assert.IsNull(root.Q("map-" + MapLayout.ThunderheadStrand), "the rest are saved for later");
            Assert.IsNull(root.Q<Button>("weather-clear"), "no weather picker");
            Assert.IsNull(root.Q<Button>("rule-none"), "no house rules");
            menu.PickMap(MapLayout.Badlands);
            yield return null;
            Assert.AreEqual("dust", menu.Weather, "Badlands has its dust");
            menu.PickMap(MapLayout.BitterFlats);
            yield return null;
            Assert.AreEqual("heat", menu.Weather, "Bitter Flats its heat");
            Assert.AreEqual("Heat Wave", root.Q<Label>("weather-name").text);
            Assert.AreEqual("Heat Wave", root.Q<Label>("summary-weather").text);
            Assert.Greater(root.Q("weather-effects").childCount, 0, "what the weather does is on chips");
            MenuTip.Current.Show(root.Q("weather-name").parent);
            Assert.AreEqual("Building and hauling take longer.", root.Q<Label>("menu-tip-body").text, "and its hover card says it too");
            MenuTip.Current.Hide();
            yield return Shot(doc, "after-1-map");

            menu.NextStep();
            yield return null;
            Assert.AreEqual(1, menu.Step);
            Assert.IsTrue(!Shown(root, "map-row") && Shown(root, "race-grid") && !Shown(root, "logo-row"), "step 2 shows only the people");
            Assert.IsFalse(Shown(root, "map-seed"), "the seed belongs to the ground");
            Assert.AreEqual(DefsLoader.Load().races.races.Count, root.Q("race-grid").childCount, "a poster a people");
            Assert.AreEqual(3, root.Q("faction-grid").childCount, "and three factions of the one picked");
            menu.PickRace("human");
            menu.PickRivalRace("orc");
            yield return Shot(doc, "after-2-people");

            menu.NextStep();
            yield return null;
            Assert.AreEqual(2, menu.Step);
            Assert.IsTrue(!Shown(root, "race-grid") && Shown(root, "logo-row") && Shown(root, "banner-name"), "step 3 shows the flag");
            Assert.IsNull(root.Q("comp-row"), "no posse pick");
            Assert.IsFalse(Shown(root, "faction-grid"), "the faction belongs to step 2");
            Assert.AreEqual("Ride out", root.Q<Button>("team-continue").text);
            Assert.AreEqual(Banners.Logos.Length, root.Q("logo-row").childCount, "a card a logo");
            // The name keeps letters and single spaces only, twenty at most; empty shows the default.
            var field = root.Q<TextField>("banner-name");
            field.value = "Dry  Gulch 99 Boys!";
            yield return null;
            Assert.AreEqual("Dry Gulch Boys", menu.BannerName);
            Assert.AreEqual("Dry Gulch Boys", field.value);
            Assert.AreEqual("Dry Gulch Boys", root.Q<Label>("flag-name").text);
            Assert.AreEqual("Dry Gulch Boys", root.Q<Label>("summary-flag").text);
            field.value = "";
            yield return null;
            Assert.AreEqual(Banners.DefaultName, menu.BannerName);
            field.value = "Dry Gulch Boys";
            Assert.AreEqual("Abcdefghijklmnopqrst", Banners.Clean("Abcdefghijklmnopqrstuvwxyz"));
            menu.PickLogo(FactionArt.Cactus);
            yield return null;
            Assert.IsTrue(root.Q("logo-" + FactionArt.Cactus).ClassListContains("fe-faction--on"));
            Assert.AreEqual(menu.RivalBanner, root.Q<Label>("rival-name").text, "the rival's name, drawn from the seed");
            Assert.AreNotEqual(FactionArt.Cactus, menu.RivalLogo, "never the player's own logo");
            yield return Shot(doc, "after-3-flag");
            menu.PrevStep();
            Assert.AreEqual(1, menu.Step);
            menu.NextStep();
            Assert.AreEqual("Dry Gulch Boys", menu.BannerName, "going back keeps the name");
            string rivalName = menu.RivalBanner;

            menu.NextStep();
            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            Assert.IsNotNull(runner);
            var st = runner.Match.State;
            Assert.AreEqual(MapLayout.BitterFlats, runner.Layout);
            Assert.IsTrue(Stream.On(st), "the match plays the core game");
            Assert.AreEqual("heat", st.Weather.id, "on the map's own weather");
            Assert.AreEqual(menu.PlayerFaction, BuildBoard.Rules(runner.Match.Defs).builds[BuildBoard.BuildOf(st, runner.HumanPlayer)].id, "the faction picked");
            Assert.IsNull(FactionSystem.Def(st, runner.Match.Defs, 0), "the flag reaches no rule");
            CollectionAssert.AreEqual(new[] { "human", "orc" }, runner.Session.Races);
            Assert.AreEqual("Dry Gulch Boys", Banners.NameOf(runner.HumanPlayer), "the flag is the match's to show");
            Assert.AreEqual(rivalName, Banners.NameOf(1 - runner.HumanPlayer));
            Assert.AreEqual(Banners.Skin(FactionArt.Cactus), FactionLook.Of(st, runner.HumanPlayer), "and the town is drawn in the logo's look");

            // A quick save of the match loads back with its weather.
            runner.DebugFastForward(300);
            runner.Paused = true;
            int tick = runner.Match.State.Tick;
            Assert.IsTrue(runner.Save(SaveSlots.Quick));
            runner.Load(SaveSlots.Quick);
            float until = Time.realtimeSinceStartup + 60f;
            yield return null;
            while (runner.IsLoading && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsFalse(runner.IsLoading, "the load finished");
            Assert.AreEqual(tick, runner.Match.State.Tick);
            Assert.AreEqual("heat", runner.Match.State.Weather.id, "and its weather");
            Assert.IsTrue(Stream.On(runner.Match.State));

            // Leave no setup behind for the tests that start matches directly.
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
        }

        static bool Shown(VisualElement root, string name)
        {
            for (var e = root.Q(name); e != null; e = e.parent)
                if (e.resolvedStyle.display == DisplayStyle.None) return false;
            return root.Q(name) != null;
        }

        // The menu as the player sees it at 1366 x 768 (the UI over its backdrop is left out: the UI alone).
        static IEnumerator Shot(UIDocument doc, string name)
        {
            if (string.IsNullOrEmpty(Folder)) yield break;
            const int w = 1366, h = 768;
            var settings = doc.panelSettings;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt; settings.clearColor = true; settings.colorClearValue = new Color(0.08f, 0.06f, 0.05f, 1f);
            float settle = Time.realtimeSinceStartup + 0.8f;
            for (int f = 0; f < 10 || Time.realtimeSinceStartup < settle; f++) yield return null;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + "-" + w + "x" + h + ".png"), t.EncodeToPNG());
            Object.Destroy(t);
            settings.targetTexture = null; settings.clearColor = false;
            yield return null;
            rt.Release(); Object.Destroy(rt);
        }
    }
}
