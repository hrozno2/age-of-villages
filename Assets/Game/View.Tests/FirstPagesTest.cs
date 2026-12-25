using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using AgeOfVillages.Sim;
using AgeOfVillages.View.Cine;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The pages before a match, as somebody new meets them: three clicks to a match, plain words, the rest behind "More",
    /// and a film that names the two chosen outfits. With AOV_TEXT_SHOTS=folder every page is written there at both sizes,
    /// and at the size the very large text gives.
    /// </summary>
    public class FirstPagesTest
    {
        static readonly string[] Words = { SkirmishSetup.RaceKey, SkirmishSetup.RivalRaceKey, Banners.NameKey, Banners.LogoKey, "skirmish.map" };
        static readonly string[] Numbers = { SkirmishSetup.DifficultyKey, SkirmishSetup.FogOfWarKey, GameSettings.TutorialOfferedKey };
        static readonly Regex Puzzling = new Regex(@"\blanes?\b|plough|\bseeds?\b|\broll\b|still being tested|[{}]", RegexOptions.IgnoreCase);
        readonly Dictionary<string, object> kept = new Dictionary<string, object>();
        MainMenu menu;
        VisualElement root;
        PanelSettings panel;
        Vector2Int reference;

        // As on a new machine, except that the tutorial was offered; what was there is put back.
        [SetUp]
        public void ForgetPicks()
        {
            kept.Clear();
            foreach (var k in Words) if (PlayerPrefs.HasKey(k)) kept[k] = PlayerPrefs.GetString(k);
            foreach (var k in Numbers) if (PlayerPrefs.HasKey(k)) kept[k] = PlayerPrefs.GetInt(k);
            foreach (var k in Words.Concat(Numbers)) PlayerPrefs.DeleteKey(k);
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
        }

        [TearDown]
        public void PutPicksBack()
        {
            foreach (var k in Words.Concat(Numbers)) PlayerPrefs.DeleteKey(k);
            foreach (var p in kept) if (p.Value is string s) PlayerPrefs.SetString(p.Key, s); else PlayerPrefs.SetInt(p.Key, (int)p.Value);
            if (panel != null) { panel.targetTexture = null; panel.clearColor = false; panel.referenceResolution = reference; }
            panel = null;
            LanGame.Clear();
            Banners.Clear();
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator ThreeClicksReachAMatchAndTheFilmNamesTheTwoOutfits()
        {
            yield return Open();
            Assert.LessOrEqual(root.Query<Button>().ToList().Count(b => Seen(b) && b.text == "Play"), 1, "no second Play");
            foreach (var click in new[] { "menu-new", "team-continue", "team-continue" }) { Press(click); yield return null; }
            Assert.AreEqual(MainMenu.Screen.Leaving, menu.Showing, "Play, Next, Ride out");
            foreach (var said in Said(root)) Assert.IsFalse(Puzzling.IsMatch(said), "the loading screen says: " + said);
            string own = menu.BannerName, rival = menu.RivalBanner;
            MatchRunner runner = null;
            yield return Until(() => (runner = Object.FindAnyObjectByType<MatchRunner>()) != null && runner.Match != null);
            Assert.AreEqual(MapLayout.Badlands, runner.Layout);
            Assert.IsTrue(SkirmishSetup.Last.FogOfWar, "the fog is on without opening More");
            Assert.AreEqual("human", SkirmishSetup.Last.PlayerRace);

            var film = CineDirector.Attach();
            var said2 = Film(film);
            StringAssert.Contains(own.ToUpperInvariant(), said2);
            StringAssert.Contains(rival.ToUpperInvariant(), said2);
            StringAssert.DoesNotContain("POSSE", said2);
            StringAssert.DoesNotContain("AMBUSH", said2);
            StringAssert.DoesNotContain("{", said2);
            Banners.Clear(); // an old save, a campaign battle: no names
            said2 = Film(film);
            StringAssert.DoesNotContain("VERSUS", said2, "no name, no board");
            StringAssert.DoesNotContain("HOLD THE FAR TOWN", said2);
            StringAssert.Contains("THE JOB", said2, "the other boards stay");
        }

        // Every word the film's boards show, in capitals.
        static string Film(CineDirector film)
        {
            Assert.IsTrue(film.PlayIntro());
            object Of(string field) { return typeof(CineDirector).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(film); }
            var style = (CineOverlay.Style[])Of("planStyle");
            string all = "";
            for (int i = 0; i < film.PlanLength; i++)
                if (style[i] != CineOverlay.Style.None) all += string.Join(" | ", ((string[])Of("kicker"))[i], ((string[])Of("title"))[i], ((string[])Of("sub"))[i]) + "\n";
            film.Skip();
            return all.ToUpperInvariant();
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator NoPageHasAPuzzlingWordAndNothingCoversTheMap()
        {
            var problems = new List<string>();
            yield return Open();
            foreach (var (size, big) in new[] { (new Vector2Int(1366, 768), false), (new Vector2Int(1920, 1080), false), (new Vector2Int(1366, 768), true) })
            {
                Screen(size, big);
                Press("menu-new");
                foreach (var l in MainMenu.Layouts())
                {
                    Press("map-" + l);
                    yield return Wait(0.1f);
                    Read("the map page, " + l, problems);
                    if (root.Q("map-preview").Q(className: "fe-mark__trail")?.layout.height > 40) problems.Add("the word Trail is a block on " + l);
                    var tags = MenuText.Load().Map(l).special;
                    if (tags.Count > 3) problems.Add(l + " has " + tags.Count + " tags");
                    foreach (var t in tags) if (Regex.IsMatch(t, @"tiles|jungle|boss|monster|lane|plough", RegexOptions.IgnoreCase)) problems.Add(l + " tag: " + t);
                    foreach (var b in root.Query<Button>().ToList().Where(b => Seen(b) && MenuTip.Has(b)))
                    {
                        MenuTip.Current.Show(b);
                        yield return Wait(0.06f);
                        if (MenuTip.Current.Card.worldBound.Overlaps(root.Q("map-preview").worldBound)) problems.Add("the tip of " + b.name + " lies over the picture of " + l + " at " + size);
                    }
                    MenuTip.Current.Hide();
                }
                Press("team-continue");
                yield return Wait(0.1f);
                Read("the people page", problems);
                if (Styles().Count > 0) problems.Add(Styles().Count + " play styles before a people is clicked");
                foreach (var race in DefsLoader.Load().races.races)
                {
                    Press("race-" + race.id);
                    yield return Wait(0.1f);
                    Read("the people page, " + race.name, problems);
                    if (Styles().Count != 3) problems.Add(race.name + ": " + Styles().Count + " play styles after a click");
                    foreach (var s in Styles()) if (s is Button || s.pickingMode != PickingMode.Ignore) problems.Add(s.name + " can be clicked");
                    if (!Said(root).Contains("Later in the match you choose one of these")) problems.Add(race.name + ": no heading over the styles");
                    foreach (var said in Said(root.Q("race-" + race.id)))
                        if (Regex.IsMatch(said, "Rooted Tower|Ruckus|Grove|bargain|both buildings", RegexOptions.IgnoreCase)) problems.Add(race.name + "'s card: " + said);
                }
                foreach (Difficulty d in new[] { Difficulty.Tenderfoot, Difficulty.Regular, Difficulty.Hardcase })
                {
                    if (root.Q("difficulty-" + d.ToString().ToLowerInvariant()) is Button b && Seen(b)) { Press(b.name); b = root.Q<Button>(b.name); yield return Wait(0.1f); Read("the people page, " + d, problems); }
                    else { problems.Add(d + " is not on the last page"); continue; }
                    if (b.worldBound.yMax > root.Q("race-scroll")?.worldBound.yMax) problems.Add(d + " has to be scrolled to at " + size + (big ? ", larger text" : ""));
                    var words = b.Query<Label>().ToList();
                    if (words.Count > 1 && words[1].layout.yMin < words[0].layout.yMax - 1) problems.Add(d + "'s name and sentence run into each other");
                }
                if (root.Query(className: "sk-build__colour").ToList().Count > 0) problems.Add("colour squares");
                menu.ShowTitle();
            }
            foreach (var l in MainMenu.Layouts())
            {
                var info = LoadingScreen.ForMatch(menu, l, 1, new SkirmishSetup(), null);
                foreach (var said in new[] { info.Heading, info.Title, info.Objective, info.Line }) if (Puzzling.IsMatch(said)) problems.Add("the loading screen of " + l + ": " + said);
            }
            for (int i = 0; i < FrontendText.Load().tips.Count + FrontendText.Load().peoples.Count; i++) // each tip comes once, and how each people plays
            {
                var tip = LoadingScreen.ForMatch(menu, MapLayout.Badlands, 1, new SkirmishSetup(), null).Tip;
                if (Puzzling.IsMatch(tip)) problems.Add("a tip: " + tip);
            }
            Assert.IsEmpty(problems, string.Join("\n", problems.Distinct()));
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator MoreIsClosedAndHoldsTheSeedTheFlagTheFogAndTheNetworkGame()
        {
            yield return Open();
            Press("menu-new"); Press("team-continue");
            yield return Wait(0.1f);
            var inside = new[] { "map-seed", "map-random", "banner-name", "logo-row", "fog-on", "lan-host" };
            foreach (var name in inside) Assert.IsFalse(Seen(root.Q(name)), name + " waits behind More");
            Press("setup-more");
            yield return Wait(0.1f);
            foreach (var name in inside) Assert.IsTrue(Seen(root.Q(name)), name + " is in More");
            MenuTip.Current.Show(root.Q("fog-off"));
            Assert.AreEqual("You see enemies only near your own people.", root.Q<Label>("menu-tip-body").text);
            Assert.AreEqual("A new rival each time.", root.Q<Label>("rival-line").text);
            Press("map-back"); Press("team-continue");
            yield return Wait(0.1f);
            Assert.IsFalse(Seen(root.Q("map-seed")), "closed again when the page opens");

            Press("setup-more");
            Press("lan-host");
            yield return null;
            Assert.AreEqual(LanGame.Phase.Lobby, LanGame.State, "hosted: " + LanGame.Status);
            Press("lan-leave");
            yield return null;

            Press("menu-new"); Press("map-" + MapLayout.Splitwater); Press("team-continue"); Press("setup-more");
            root.Q<TextField>("map-seed").value = "4711";
            Press("logo-" + FactionArt.Cactus);
            yield return Wait(0.2f);
            string rival = menu.RivalBanner;
            Press("team-continue");
            MatchRunner runner = null;
            yield return Until(() => (runner = Object.FindAnyObjectByType<MatchRunner>()) != null && runner.Match != null);
            Assert.AreEqual(4711, runner.Seed);
            Assert.AreEqual(FactionArt.Cactus, Banners.LogoOf(runner.HumanPlayer));
            Assert.AreEqual(rival, Banners.NameOf(1 - runner.HumanPlayer));
            yield return Open();
            Press("menu-new");
            Assert.AreEqual(MapLayout.Splitwater, menu.Layout, "the last map is kept");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TheTutorialsOfferSaysWhatTheTutorialPlays()
        {
            PlayerPrefs.DeleteKey(GameSettings.TutorialOfferedKey);
            yield return Open();
            Press("menu-new");
            string line = root.Q<Label>("offer-line").text;
            MatchLaunch.StartGuided(1);
            var plays = SkirmishSetup.Last;
            StringAssert.Contains(FrontendText.Title(plays.Layout, MenuText.Load()), line);
            StringAssert.Contains(DefsLoader.Load().races.races.Find(r => r.id == (plays.PlayerRace == "" ? "human" : plays.PlayerRace)).name, line);
            yield return Until(() => Object.FindAnyObjectByType<MatchRunner>() != null);
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator Pictures()
        {
            string folder = Environment.GetEnvironmentVariable("AOV_TEXT_SHOTS");
            if (string.IsNullOrEmpty(folder)) Assert.Ignore("AOV_TEXT_SHOTS is not set");
            Directory.CreateDirectory(folder);
            yield return Open();
            foreach (var big in new[] { false, true })
                foreach (var size in new[] { new Vector2Int(1366, 768), new Vector2Int(1920, 1080) })
                {
                    Screen(size, big);
                    string end = "-" + size.x + (big ? "-larger" : "") + ".png";
                    PlayerPrefs.DeleteKey(GameSettings.TutorialOfferedKey);
                    menu.ShowTitle(); Press("menu-new");
                    yield return Shot(folder + "/0-offer" + end);
                    menu.ShowTitle(); Press("menu-new");
                    foreach (var l in MainMenu.Layouts()) { Press("map-" + l); yield return Shot(folder + "/1-map-" + l + end); }
                    Press("map-Badlands"); Press("team-continue");
                    yield return Shot(folder + "/2-people" + end);
                    foreach (var r in DefsLoader.Load().races.races) { Press("race-" + r.id); yield return Shot(folder + "/2-people-" + r.id + end); }
                    if (root.Q("setup-more") != null) Press("setup-more"); else Press("team-continue");
                    yield return Shot(folder + "/3-more-or-flag" + end);
                    menu.ShowLoadingPreview();
                    yield return Shot(folder + "/4-loading" + end);
                }
        }

        // ---------------- helpers ----------------

        IEnumerator Open()
        {
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
            menu = Object.FindAnyObjectByType<MainMenu>();
            root = menu.GetComponent<UIDocument>().rootVisualElement;
        }

        // big: the very large text, which gives the screen 1280 x 720 units instead of 1600 x 900.
        void Screen(Vector2Int size, bool big)
        {
            if (panel == null) { panel = menu.GetComponent<UIDocument>().panelSettings; reference = panel.referenceResolution; }
            panel.targetTexture = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
            panel.clearColor = true;
            panel.colorClearValue = new Color(0.2f, 0.15f, 0.1f, 1f);
            panel.referenceResolution = big ? new Vector2Int(reference.x * 4 / 5, reference.y * 4 / 5) : reference;
        }

        IEnumerator Shot(string file)
        {
            yield return Wait(0.6f);
            var rt = panel.targetTexture;
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = was;
            File.WriteAllBytes(file, t.EncodeToPNG());
            Object.Destroy(t);
        }

        void Press(string name)
        {
            var b = root.Q<Button>(name);
            Assert.IsNotNull(b, "a button " + name);
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
        }

        List<VisualElement> Styles() { return root.Query().Where(e => e.name != null && e.name.StartsWith("race-build-") && Seen(e)).ToList(); }

        // All the words on the page and in its hover texts.
        void Read(string page, List<string> problems)
        {
            foreach (var said in Said(root)) if (Puzzling.IsMatch(said)) problems.Add(page + ": " + said);
            foreach (var b in root.Query<Button>().ToList().Where(b => Seen(b) && MenuTip.Has(b)))
            {
                MenuTip.Current.Show(b);
                foreach (var l in MenuTip.Current.Card.Query<Label>().ToList()) if (Puzzling.IsMatch(l.text)) problems.Add(page + ", hover: " + l.text);
            }
            MenuTip.Current.Hide();
        }

        static List<string> Said(VisualElement under) { return under.Query<TextElement>().ToList().Where(t => Seen(t) && !string.IsNullOrEmpty(t.text)).Select(t => t.text).ToList(); }

        static bool Seen(VisualElement e)
        {
            if (e == null) return false;
            for (; e != null; e = e.parent) if (e.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        static IEnumerator Until(Func<bool> done)
        {
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (!done() && Time.realtimeSinceStartup < giveUp) yield return null;
            Assert.IsTrue(done(), "in a minute");
        }

        static IEnumerator Wait(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            for (int f = 0; f < 3 || Time.realtimeSinceStartup < until; f++) yield return null;
        }
    }
}
