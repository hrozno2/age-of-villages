using System.Collections;
using System.Collections.Generic;
using System.IO;
using AgeOfVillages.Sim;
using AgeOfVillages.Sim.Campaign;
using Stream = AgeOfVillages.Sim.Stream;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The core game is the only way to play (owner, 23 Dec): every way into a match plays it, and what became of the saves
    /// from before it. Every save here is made up, in a folder of its own. With AOV_TEXT_SHOTS=folder the changed screens
    /// are written there at 1366 x 768.
    /// </summary>
    public class CoreOnlyTest
    {
        string rootBefore, folder;
        PanelSettings settings;

        [SetUp]
        public void AsInTheApp()
        {
            MatchWiring.OldGame = false;
            rootBefore = SaveSlots.RootOverride;
            folder = Path.Combine(Path.GetTempPath(), "age-of-villages-made-up-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(folder, "saves"));
            SaveSlots.RootOverride = folder;
            SaveSlots.Removed = false;
        }

        [TearDown]
        public void PutBack()
        {
            MatchWiring.OldGame = true;
            SaveSlots.RootOverride = rootBefore;
            SaveSlots.Removed = false;
            CampaignBattle.Clear();
            LanGame.Clear();
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
            MatchRunner.StartLayout = null; MatchRunner.StartSeed = null;
            if (settings != null) { settings.targetTexture = null; settings.clearColor = false; }
            Directory.Delete(folder, true);
        }

        // ---------------- Every way in ----------------

        [UnityTest, Timeout(300000)]
        public IEnumerator EveryWayIntoAMatchPlaysTheCoreGame()
        {
            Assert.IsTrue(Stream.On(LanGame.SessionFor(LanSetup.Parse(new LanSetup().Write()), DefsLoader.Load()).Match.State), "a LAN game");
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return Core("the match scene opened by itself");
            MatchLaunch.StartSkirmish(new SkirmishSetup { PlayerRace = "elf", RivalRace = "orc", Weather = "rain", FogOfWar = false, Difficulty = Difficulty.Hardcase, PlayerBanner = "Dry Gulch Boys", PlayerLogo = FactionArt.Cactus, RivalBanner = "Dust Devils", RivalLogo = FactionArt.Saints });
            yield return Core("a skirmish");
            Assert.IsTrue(Object.FindAnyObjectByType<MatchRunner>().Save(SaveSlots.Quick, false));
            MatchLaunch.StartLoad(SaveSlots.Quick);
            yield return Core("a loaded skirmish");
            Object.FindAnyObjectByType<MatchRunner>().Restart();
            yield return Core("Play again after a loaded skirmish");
            var again = Object.FindAnyObjectByType<MatchRunner>();
            CollectionAssert.AreEqual(new[] { "elf", "orc" }, again.Session.Races, "with the same peoples");
            Assert.AreEqual("rain", again.Session.Weather);
            Assert.AreEqual(BotLevels.Hard, again.Session.BotLevel);
            Assert.IsFalse(SkirmishSetup.Last.FogOfWar);
            Assert.AreEqual("Dry Gulch Boys", Banners.NameOf(again.HumanPlayer));
            MatchLaunch.StartGuided(1);
            yield return Core("the guided first match");
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            Assert.IsTrue(runner.Save(SaveSlots.Quick, false));
            MatchLaunch.StartLoad(SaveSlots.Quick);
            yield return Core("a loaded save");
            Object.FindAnyObjectByType<MatchRunner>().Restart();
            yield return Core("Play again after a loaded save");
            Assert.IsTrue(LanGame.Host("Hosty", new LanSetup()), LanGame.Status);
            LanGame.StartMatch();
            yield return Core("a hosted LAN match");
            Object.FindAnyObjectByType<MatchRunner>().Restart();
            yield return Core("Play again after a LAN match");
        }

        static IEnumerator Core(string way)
        {
            yield return null; yield return null;
            MatchRunner runner = null;
            for (float end = Time.realtimeSinceStartup + 60f; Time.realtimeSinceStartup < end && (runner == null || runner.Match == null || runner.IsLoading);) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            Assert.IsTrue(Stream.On(runner.Match.State), way);
            Assert.IsFalse(runner.Match.State.Objective.On, way + ": no big fights");
            runner.DebugFastForward(5);
        }

        // ---------------- Saves from before ----------------

        // A match as the game saves it; by the old rules unless told otherwise.
        static SaveFile Match(bool core = false, string mission = null, MatchBonus[] bonuses = null)
        {
            var s = new MatchSession(MapLayout.OneLane, 3, 1, 0, DefsLoader.Load(), bonuses: bonuses, oldGame: !core, mission: mission);
            for (int i = 0; i < 20; i++) s.Step();
            var f = SaveFile.From(s);
            f.Extras["savedAt"] = "2026-12-20T10:00:00.0000000Z";
            return f;
        }

        // The same match as a game before version 3 wrote it: its rules on a line of their own, which the old game had not.
        static string Version2(SaveFile f, string rules = null)
        {
            f.Version = 2; f.OldGame = false;
            return rules == null ? f.Write() : SaveFile.Reseal(f.Write().Replace("sealed=1\n", "sealed=1\nhouseRules=" + rules + "\n"));
        }

        [Test]
        public void OnlyOldSkirmishesTheGameWroteAreRemoved()
        {
            string old = Version2(Match());
            var battle = Match(); battle.Extras[CampaignBattle.SaveKey] = "3";
            var lesson = Match(); lesson.Training = "hero";
            var newer = Match(); newer.Version++;
            var noDate = Match(); noDate.Extras.Clear();
            var cases = new Dictionary<string, string>
            {
                { "a core game", Match(true).Write() },
                { "a core game of version 2", Version2(Match(true), "stream") },
                { "a core game with another rule", Version2(Match(true), "eclipse+stream") },
                { "a campaign battle", Version2(battle) },
                { "a battle told by its goal", Version2(Match(mission: "goal:hall;side:0;count:1;limit:0")) },
                { "a battle told by its supplies", Version2(Match(bonuses: new[] { new MatchBonus { StartGold = 50 }, null })) },
                { "a lesson", Version2(lesson) },
                { "a save of a later game", newer.Write() },
                { "a save without its date", Version2(noDate) },
                { "a damaged save", old.Substring(0, old.Length - 40) },
                { "a changed save", old.Replace("seed=3", "seed=4") },
                { "a save from before seals", old.Replace("sealed=1\n", "").Substring(0, old.LastIndexOf("end=") - "sealed=1\n".Length) },
                { "something else", "my shopping list" },
                { "an empty file", "" },
            };
            // Beside them: what the game never removes, whatever is in it.
            var beside = new[] { "campaign.sav", "campaign-result.sav", "saves/quicksave.sav.tmp", "saves/my old match.sav", "saves/quicksave copy.sav" };
            foreach (var b in beside) File.WriteAllText(Path.Combine(folder, b), old);
            foreach (var slot in SaveSlots.All)
            {
                foreach (var c in cases)
                {
                    File.WriteAllText(SaveSlots.PathOf(slot), c.Value);
                    SaveSlots.RemoveOldSkirmishes();
                    Assert.IsTrue(File.Exists(SaveSlots.PathOf(slot)), c.Key + " stays");
                    Assert.AreEqual(c.Value, File.ReadAllText(SaveSlots.PathOf(slot)), c.Key + " is as it was");
                    Assert.IsFalse(SaveSlots.Removed, c.Key);
                }
                File.WriteAllText(SaveSlots.PathOf(slot), old);
                SaveSlots.RemoveOldSkirmishes();
                Assert.IsFalse(File.Exists(SaveSlots.PathOf(slot)), "an old skirmish goes");
                Assert.IsTrue(SaveSlots.Removed);
                SaveSlots.Removed = false;
                File.WriteAllText(SaveSlots.PathOf(slot), Version2(Match(), "gold_rush+eclipse"));
                SaveSlots.RemoveOldSkirmishes();
                Assert.IsFalse(File.Exists(SaveSlots.PathOf(slot)), "one with the old house rules too");
                SaveSlots.Removed = false;
            }
            foreach (var b in beside) Assert.AreEqual(old, File.ReadAllText(Path.Combine(folder, b)), b);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheMenuSaysWhyASkirmishIsGoneAndKeepsTheCoreGameSave()
        {
            File.WriteAllText(SaveSlots.PathOf(SaveSlots.Quick), Version2(Match()));
            SaveSlots.Write(SaveSlots.Auto, Match(true));
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
            var doc = Object.FindAnyObjectByType<MainMenu>().GetComponent<UIDocument>();
            var root = doc.rootVisualElement;
            Assert.IsFalse(File.Exists(SaveSlots.PathOf(SaveSlots.Quick)));
            Assert.AreEqual(SaveSlots.RemovedNote, root.Q<Label>("menu-saves-removed").text);
            Assert.IsTrue(root.Q<Button>("menu-continue").enabledSelf, "the core game's save goes on");
            yield return Shot(doc, "menu-title");
            Object.FindAnyObjectByType<MainMenu>().ShowMaps();
            yield return null;
            Assert.IsNull(root.Q("fights-row"));
            Assert.IsNotNull(root.Q("fog-row"), "the fog of war is still a choice");
            yield return Shot(doc, "menu-setup");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator AnUnreadableCampaignIsKeptWhenANewOneStarts()
        {
            string path = CampaignSaveSystem.PathOf, aside = Path.Combine(folder, CampaignSaveSystem.AsideName);
            for (int n = 1; n <= 2; n++)
            {
                File.WriteAllText(path, "campaign=99\nmonths of play " + n);
                yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
                yield return null; yield return null;
                var menu = Object.FindAnyObjectByType<MainMenu>();
                menu.ShowCampaign();
                yield return null;
                StringAssert.Contains(CampaignSaveSystem.AsideName, menu.GetComponent<UIDocument>().rootVisualElement.Q<Label>("campaign-save-note").text);
                if (n == 1) yield return Shot(menu.GetComponent<UIDocument>(), "campaign-unreadable");
                ((CampaignScreen)menu.Campaign).PickFaction("compact");
                yield return null;
                Assert.IsNotNull(CampaignSaveSystem.Load(CampaignDefs.Parse(Resources.Load<TextAsset>("campaign").text), out _), "the new campaign is saved");
                menu.ShowTitle();
            }
            Assert.AreEqual("campaign=99\nmonths of play 1", File.ReadAllText(aside));
            Assert.AreEqual("campaign=99\nmonths of play 2", File.ReadAllText(aside.Replace(".sav", "-2.sav")), "nor does a second one write over the first");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ABattleSavedHalfwayUnderTheOldRulesStartsOver()
        {
            var game = CampaignGame.New(CampaignDefs.Parse(Resources.Load<TextAsset>("campaign").text), 9, "compact", "easy");
            Assert.AreEqual(ActionResult.Ok, game.Attack(game.Targets(game.Player)[0]));
            CampaignSaveSystem.Save(game);
            var b = game.State.Pending;
            b.TryLayout(out var layout);
            var old = new MatchSession(layout, b.Seed, MatchSession.DefaultTeamSize(layout), 0, DefsLoader.Load(), bonuses: b.MatchBonuses(), oldGame: true);
            for (int i = 0; i < 400; i++) old.Step();
            var save = SaveFile.From(old);
            save.Extras[CampaignBattle.SaveKey] = b.Seed.ToString();
            save.Version = 2; save.OldGame = false; // as Version2: no word of its rules
            SaveSlots.Write(SaveSlots.Auto, save);
            Assert.AreEqual(SaveSlots.Auto, MatchLaunch.Newest(out _), "Continue offers it");

            MatchLaunch.StartLoad(SaveSlots.Auto);
            for (float end = Time.realtimeSinceStartup + 90f; Time.realtimeSinceStartup < end && !(CampaignBattle.StartedOver && Object.FindAnyObjectByType<EndScreen>() != null && Object.FindAnyObjectByType<EndScreen>().NoticeText.Contains("Goal"));) yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            Assert.AreEqual(b.Seed, runner.Session.Seed);
            Assert.Less(runner.Match.State.Tick, 400, "from the beginning");
            Assert.IsTrue(Stream.On(runner.Match.State), "on the core rules");
            Assert.AreEqual(b.MatchMission(0), runner.Session.Mission, "with today's goal");
            StringAssert.StartsWith("This battle was saved under the old rules, so it starts over.", Object.FindAnyObjectByType<EndScreen>().NoticeText);
            string said = Object.FindAnyObjectByType<EndScreen>().NoticeText;
            for (float end = Time.realtimeSinceStartup + 5f; Time.realtimeSinceStartup < end && !EventFeed.Shows("save:" + said);) yield return null;
            Assert.IsTrue(EventFeed.Shows("save:" + said), "the player reads it, and the goal, from the first moment");
            yield return Shot(Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>(), "battle-started-over");

            // Settled since: the save has nothing to go back to, and nothing on disk is lost.
            save.Winner = Winner.Player0;
            SaveSlots.Write(SaveSlots.Auto, save);
            Assert.IsNull(MatchLaunch.Newest(out _), "an ended one is not offered");
            runner.Load(SaveSlots.Auto);
            Assert.IsFalse(runner.IsLoading);
            Assert.AreEqual(SaveSlots.OldRulesMessage, Object.FindAnyObjectByType<EndScreen>().NoticeText);
            Assert.IsTrue(File.Exists(SaveSlots.PathOf(SaveSlots.Auto)) && CampaignSaveSystem.HasSave);
        }

        // ---------------- Pictures ----------------

        IEnumerator Shot(UIDocument doc, string name)
        {
            string to = System.Environment.GetEnvironmentVariable("AOV_TEXT_SHOTS");
            if (string.IsNullOrEmpty(to)) yield break;
            settings = doc.panelSettings;
            var rt = new RenderTexture(1366, 768, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt; settings.clearColor = true; settings.colorClearValue = new Color(0.08f, 0.06f, 0.05f, 1f);
            for (float end = Time.realtimeSinceStartup + 1.2f; Time.realtimeSinceStartup < end;) yield return null;
            var before = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(1366, 768, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, 1366, 768), 0, 0);
            t.Apply();
            RenderTexture.active = before;
            Directory.CreateDirectory(to);
            File.WriteAllBytes(Path.Combine(to, name + ".png"), t.EncodeToPNG());
            Object.Destroy(t);
            settings.targetTexture = null; settings.clearColor = false;
            yield return null;
            rt.Release(); Object.Destroy(rt);
        }
    }
}
