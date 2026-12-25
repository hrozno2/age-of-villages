using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgeOfVillages.Sim;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The campaign's training chapters on screen, at every size: nothing untaught is visible, no text under 13 px, the
    /// line covers neither a region nor a button, and nothing writes the campaign's save. The first chapter's battle is
    /// fought. The player's own progress and settings stay as they were. Pictures go to
    /// ~/.cache/age-of-villages/training-shots.
    /// </summary>
    public class TrainingViewTest
    {
        static string Folder { get { return Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), ".cache", "age-of-villages", "training-shots"); } }
        static readonly Vector2Int[] Sizes = { new Vector2Int(1366, 768), new Vector2Int(1920, 1080), new Vector2Int(3440, 1440) };

        readonly List<string> problems = new List<string>();
        KeptPrefs kept;
        string savesBefore, savesHere, prefixBefore;
        PanelSettings settings;
        RenderTexture into;

        [UnitySetUp]
        public IEnumerator KeepThePlayersOwn()
        {
            yield return null;
            kept = new KeptPrefs(CampaignUnlocks.LongWinterKey, GameSettings.TutorialOfferedKey);
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            prefixBefore = TrainingProgress.Prefix;
            TrainingProgress.Prefix = "test.training.";
            savesBefore = SaveSlots.RootOverride;
            savesHere = Path.Combine(Application.temporaryCachePath, "training-view-test");
            Directory.CreateDirectory(savesHere);
            SaveSlots.RootOverride = savesHere;
            problems.Clear();
        }

        [TearDown]
        public void PutThePlayersOwnBack()
        {
            if (settings != null) { settings.targetTexture = null; settings.clearColor = false; }
            if (into != null) { into.Release(); Object.Destroy(into); }
            settings = null; into = null;
            foreach (var c in CampaignScreen.LoadLessons().Chapters) PlayerPrefs.DeleteKey("test.training.done.campaign." + c.Id);
            TrainingProgress.Prefix = prefixBefore;
            SaveSlots.RootOverride = savesBefore;
            if (Directory.Exists(savesHere)) Directory.Delete(savesHere, true);
            CampaignBattle.Clear(); CampaignBattle.ReturnToCampaign = false;
            kept.Dispose();
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        static IEnumerator OpenMenu()
        {
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return Frames(2);
        }

        static IEnumerator WaitForMatch()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < giveUp && (Object.FindAnyObjectByType<MatchRunner>() == null || SceneManager.GetActiveScene().name != MatchLaunch.MatchSceneName)) yield return null;
            Assert.IsNotNull(Object.FindAnyObjectByType<MatchRunner>(), "the battle opened");
            yield return Frames(3);
        }

        static void Click(VisualElement root, string name)
        {
            var b = root.Q<Button>(name);
            Assert.IsNotNull(b, name + " is there");
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
        }

        static bool Shown(VisualElement e)
        {
            for (var p = e; p != null; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden || p.resolvedStyle.opacity < 0.05f) return false;
            return e.worldBound.width >= 2f && e.worldBound.height >= 2f;
        }

        IEnumerator Size(UIDocument doc, Vector2Int size)
        {
            if (settings != null) settings.targetTexture = null;
            if (into != null) { into.Release(); Object.Destroy(into); }
            settings = doc.panelSettings;
            into = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = into;
            settings.clearColor = true;
            settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            yield return Frames(3);
        }

        // Text on screen at its real size in pixels.
        void TextIsBigEnough(VisualElement root, float pixels, string at)
        {
            foreach (var t in root.Query<TextElement>().ToList())
                if (!string.IsNullOrEmpty(t.text) && Shown(t) && t.resolvedStyle.fontSize < 12.9f) problems.Add(t.name + " '" + t.text + "' is " + t.resolvedStyle.fontSize + " px" + at);
        }

        // The world with the interface over it, as the player sees them.
        void Picture(string name)
        {
            if (into == null || Camera.main == null) return;
            int w = into.width, h = into.height;
            var world = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var cam = Camera.main;
            var before = cam.targetTexture;
            cam.targetTexture = world; cam.Render(); cam.targetTexture = before;
            var a = Pixels(world); var b = Pixels(into);
            RenderTexture.ReleaseTemporary(world);
            var pa = a.GetPixels32(); var pb = b.GetPixels32();
            for (int i = 0; i < pa.Length; i++)
            {
                float k = 1f - pb[i].a / 255f;
                pa[i] = new Color32((byte)Mathf.Min(255f, pb[i].r + pa[i].r * k), (byte)Mathf.Min(255f, pb[i].g + pa[i].g * k), (byte)Mathf.Min(255f, pb[i].b + pa[i].b * k), 255);
            }
            a.SetPixels32(pa); a.Apply();
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), a.EncodeToPNG());
            Object.Destroy(a); Object.Destroy(b);
        }

        static Texture2D Pixels(RenderTexture rt)
        {
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            t.Apply();
            RenderTexture.active = was;
            return t;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator TheChaptersShowOnlyWhatTheyTaughtAndNeverTouchTheCampaignsSave()
        {
            yield return OpenMenu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.ShowCampaign();
            var screen = (CampaignScreen)menu.Campaign;
            yield return Frames(2);
            var root = menu.GetComponent<UIDocument>().rootVisualElement;
            Assert.IsNotNull(root.Q<Button>("campaign-learn"), "the ropes are offered");
            Click(root, "campaign-learn");
            yield return Frames(2);
            Assert.AreEqual(CampaignScreen.View.Chapters, screen.Showing);

            foreach (var chapter in CampaignScreen.LoadLessons().Chapters)
            {
                screen.StartChapter(chapter.Id);
                yield return Frames(3);
                Assert.AreEqual(chapter.Id, screen.Lesson.Chapter.Id);
                foreach (var size in Sizes)
                {
                    yield return Size(menu.GetComponent<UIDocument>(), size);
                    string at = " at " + chapter.Id + " " + size.x + "x" + size.y;
                    Gate(root, screen, "campaign-end-turn", "end-turn", at); Gate(root, screen, "campaign-leaders", "leaders", at); Gate(root, screen, "campaign-supplies", "supplies", at);
                    Gate(root, screen, "campaign-gold", "gold", at); Gate(root, screen, "campaign-food", "food", at); Gate(root, screen, "campaign-trail", "trail", at);
                    Gate(root, screen, "campaign-journal", "journal", at);
                    var card = root.Q("campaign-lesson-card");
                    if (!Shown(card)) { problems.Add("no line" + at); continue; }
                    var c = card.worldBound;
                    var all = root.panel.visualTree.layout;
                    if (c.xMin < 0 || c.yMin < 0 || c.xMax > all.width || c.yMax > all.height) problems.Add("the line leaves the screen" + at);
                    foreach (var t in screen.Lesson.Defs.Map.Territories)
                    {
                        var marker = root.Q("campaign-marker-" + t.Id);
                        if (marker != null && marker.worldBound.Overlaps(c)) problems.Add("the line covers " + t.Id + at);
                    }
                    foreach (var b in root.Query<Button>().ToList())
                        if (Shown(b) && !Inside(b, card) && b.worldBound.Overlaps(c)) problems.Add("the line covers the button " + b.name + at);
                    TextIsBigEnough(root, size.y, at);
                    if (size.x == 1366) Picture("chapter-" + chapter.Id);
                }
                settings.targetTexture = null;
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
            Assert.IsFalse(CampaignSaveSystem.HasSave, "no chapter writes the campaign's save");

            // A whole step by its real buttons: the ride on the railhead land of chapter 2, after the first pay day.
            screen.StartChapter("living");
            yield return Frames(2);
            Click(root, "campaign-end-turn");
            yield return Frames(2);
            Assert.IsTrue(screen.Lesson.Shown, "the land paid");
            screen.NextLessonStep();
            yield return Frames(2);
            screen.SelectRegion(screen.Lesson.Defs.Map.Territory("kettle"));
            yield return Frames(2);
            Click(root, "campaign-attack");
            yield return Frames(2);
            Assert.IsNull(root.Q<Button>("campaign-fight"), "only what chapter one has shown");
            Click(root, "campaign-settle");
            yield return Frames(2);
            Assert.IsTrue(screen.Lesson.Shown, "the hill was taken");
            Assert.IsFalse(CampaignSaveSystem.HasSave);

            // Straight to the race: the real campaign starts as it always did.
            screen.ShowChapters();
            yield return Frames(2);
            Click(root, "campaign-chapters-race");
            yield return Frames(2);
            screen.StartNew("compact", 5);
            yield return Frames(2);
            Assert.IsNull(screen.Lesson);
            Assert.Greater(screen.Game.TerritoryCount, 20);
            Assert.IsTrue(CampaignSaveSystem.HasSave);
            menu.ShowTitle();
            LogAssert.NoUnexpectedReceived();
        }

        // Chapter one's first step by its buttons: Attack, Fight it, a match with its goal and the deputy's three tips; left
        // half way it waits, won it gives the land. Nothing of it is written down.
        [UnityTest, Timeout(300000)]
        public IEnumerator TheFirstChaptersBattleIsFoughtAndLeadsBackToTheChapter()
        {
            yield return OpenMenu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.ShowCampaign();
            yield return Frames(2);
            var screen = (CampaignScreen)menu.Campaign;
            screen.StartChapter("ground");
            yield return Frames(3);
            var root = menu.GetComponent<UIDocument>().rootVisualElement;
            // Only the step's own land: another one next door would be a full match, and the turn's one attack gone.
            foreach (var id in new[] { "orchard", "quay", "mill" }) StringAssert.StartsWith("Not now", screen.AttackBlock(screen.Lesson.Defs.Map.Territory(id)), id);
            screen.SelectRegion(screen.Lesson.Defs.Map.Territory("flats"));
            yield return Frames(2);
            Click(root, "campaign-attack");
            yield return Size(menu.GetComponent<UIDocument>(), Sizes[0]);
            Assert.IsNull(root.Q<Button>("campaign-settle"), "settling comes after a battle was fought");
            StringAssert.Contains("tower", root.Q<Label>("campaign-battle-goal").text);
            Picture("battle-1card");
            Click(root, "campaign-fight");
            yield return WaitForMatch();

            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var s = runner.Match.State;
            Assert.AreEqual("stream", runner.Session.HouseRules, "the core game");
            Assert.AreEqual(BotLevels.NewPlayer, runner.Session.BotLevel, "the gentlest opponent");
            var hud = Object.FindAnyObjectByType<HudController>();
            var end = Object.FindAnyObjectByType<EndScreen>();
            yield return Size(hud.GetComponent<UIDocument>(), Sizes[0]);
            for (int i = 0; i < 40 && GuideHud.Now != "welcome"; i++) { runner.DebugFastForward(2); yield return null; }
            Assert.AreEqual("welcome", GuideHud.Now, "the deputy's first tip");
            yield return new WaitForSecondsRealtime(1f);
            Picture("battle-2start");
            end.OpenMenu();
            yield return Frames(3);
            Assert.IsNull(hud.Root.Q<Button>("pause-save"), "a training battle is not saved");
            Assert.IsFalse(runner.Save(SaveSlots.Quick));
            Picture("battle-3pause");
            Click(hud.Root, "pause-quit");

            // Left half way: the chapter still waits for this battle.
            yield return WaitForMenu();
            menu = Object.FindAnyObjectByType<MainMenu>();
            screen = (CampaignScreen)menu.Campaign;
            root = menu.GetComponent<UIDocument>().rootVisualElement;
            Assert.AreEqual("ground", screen.Lesson.Chapter.Id);
            Assert.IsFalse(screen.Lesson.Shown);
            Click(root, "campaign-fight");
            yield return WaitForMatch();

            // The tips to the end, then the goal: a tower of theirs falls.
            runner = Object.FindAnyObjectByType<MatchRunner>();
            s = runner.Match.State;
            hud = Object.FindAnyObjectByType<HudController>();
            yield return Size(hud.GetComponent<UIDocument>(), Sizes[0]);
            runner.Enqueue(new PickBuild { Player = 0, Build = 0 });
            int sheriff = DefIndex.Building(runner.Match.Defs, "sheriff");
            Assert.IsTrue(TownForeman.FirstSite(s, runner.Match.Defs, 0, sheriff, s.Map.TownHalls[0], 3, 30, out TilePos at));
            runner.Enqueue(new PlaceBuilding { Player = 0, Def = sheriff, Origin = at });
            for (int i = 0; i < 250; i++) { runner.DebugFastForward(10); yield return null; }
            CollectionAssert.IsSubsetOf(GuideHud.History, new[] { "welcome", "economy", "heroes" });
            CollectionAssert.Contains(GuideHud.History, "economy");
            if (s.Winner == Winner.None) CollectionAssert.Contains(GuideHud.History, "heroes"); // it comes at 2:30, and a quick win may be sooner
            Picture("battle-4later");
            if (s.Winner == Winner.None) s.Buildings.First(b => b.Owner == 1 && runner.Match.Defs.buildings[b.Def].laneTier == 1).Hp = 0;
            for (int i = 0; i < 40 && s.Winner == Winner.None; i++) { runner.DebugFastForward(1); yield return null; }
            Assert.AreEqual(Winner.Player0, s.Winner);
            yield return Frames(20);
            Picture("battle-5won");
            Click(hud.Root, "end-campaign");
            yield return WaitForMenu();
            menu = Object.FindAnyObjectByType<MainMenu>();
            screen = (CampaignScreen)menu.Campaign;
            Assert.AreEqual("ground", screen.Lesson.Chapter.Id);
            Assert.IsTrue(screen.Lesson.Shown, "the land is taken");
            Assert.AreEqual(screen.Game.Player, screen.Game.Owner(screen.Lesson.Defs.Map.Territory("flats")));
            yield return Size(menu.GetComponent<UIDocument>(), Sizes[0]);
            Picture("battle-6back");

            // The rest of the chapter, settled by its buttons; its end is heard.
            var sound = AudioEngine.Instance;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (!sound.Ready && Time.realtimeSinceStartup < giveUp) yield return null;
            root = menu.GetComponent<UIDocument>().rootVisualElement;
            foreach (var region in new[] { "kettle", "orchard", "quay" })
            {
                screen.NextLessonStep();
                yield return Frames(2);
                screen.SelectRegion(screen.Lesson.Defs.Map.Territory(region));
                yield return Frames(2);
                Click(root, "campaign-attack");
                yield return Frames(2);
                Click(root, "campaign-settle");
                Assert.IsTrue(screen.Lesson.Shown, region + " was taken");
            }
            screen.NextLessonStep();
            Assert.IsNotNull(root.Q("campaign-lesson-done"), "the chapter is done");
            Assert.AreEqual(1, sound.Director.Limiter.ActiveOf((int)Sound.LessonDone, Time.realtimeSinceStartupAsDouble), "it ends with a sound of its own");
            Assert.IsEmpty(Directory.GetFiles(savesHere), "no chapter writes a save"); // the match log, in its own folder, is no save
            LogAssert.NoUnexpectedReceived();
        }

        static IEnumerator WaitForMenu()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < giveUp && Object.FindAnyObjectByType<MainMenu>() == null) yield return null;
            Assert.IsNotNull(Object.FindAnyObjectByType<MainMenu>(), "back at the menu");
            yield return Frames(3);
        }

        static bool Inside(VisualElement e, VisualElement box)
        {
            for (var p = e; p != null; p = p.parent) if (p == box) return true;
            return false;
        }

        void Gate(VisualElement root, CampaignScreen screen, string name, string word, string at)
        {
            var e = root.Q(name);
            if (e != null && Shown(e) && !screen.Lesson.Unlocked(word)) problems.Add("untaught " + name + at);
        }
    }
}
