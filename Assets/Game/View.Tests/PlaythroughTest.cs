using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using AgeOfVillages.Sim;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The night's runs in the real scenes, started by Tools/overnight.sh; skipped everywhere else, because they take hours.
    /// AOV_PLAY_OUT is the folder: play.log says what was played and what was wrong with it, beside it are the pictures.
    /// </summary>
    public class PlaythroughTest
    {
        const int GiveUpTick = 26000;        // past Sundown on every family map
        const float StuckSeconds = 120f;

        static string Env(string name, string fallback) { var v = Environment.GetEnvironmentVariable(name); return string.IsNullOrEmpty(v) ? fallback : v; }
        static int Number(string name, int fallback) { return int.Parse(Env(name, fallback.ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture); }

        // ---------------- Core matches ----------------

        readonly List<string> problems = new List<string>();
        readonly HashSet<string> told = new HashSet<string>();
        MatchRunner runner;
        PlayerHands hands;
        string log;

        // The same trouble is told once a match, with where it was and what was pressed just before.
        void Problem(string what)
        {
            if (!told.Add(what.Split('\n')[0]) || problems.Count >= 20) return;
            problems.Add((runner != null && runner.Match != null ? "t" + runner.Match.State.Tick + " " : "") + what + (hands != null ? "\n      after: " + hands.Last : ""));
        }

        void Hear(string text, string stack, LogType type) { if (type != LogType.Log && type != LogType.Warning) Problem(type + ": " + text + "\n" + stack); }

        /// <summary>
        /// Core matches one after another in one process, as in a long evening: what the game does not give back adds up. A
        /// match is played by <see cref="PlayerHands"/> at the game's own double speed; every minute of it is written down with
        /// memory and frame times. AOV_PLAY_SEED: the first match (1); AOV_PLAY_MATCHES: how many (5); AOV_PLAY_SPEED: this
        /// many times faster still (1), which leaves no sense in the frame times.
        /// </summary>
        [UnityTest, Timeout(12 * 60 * 60 * 1000)]
        public IEnumerator CoreMatchesOneAfterAnother()
        {
            string dir = Env("AOV_PLAY_OUT", null);
            if (dir == null) Assert.Ignore("run by Tools/overnight.sh");
            Directory.CreateDirectory(dir);
            log = Path.Combine(dir, "play.log");
            Environment.SetEnvironmentVariable("AOV_HOUSERULES_SHOTS", dir); // where CoreHudTest.Shot puts its pictures
            string rootBefore = SaveSlots.RootOverride;
            var kept = new KeptPrefs(GameSettings.TutorialOfferedKey);
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            SaveSlots.RootOverride = Path.Combine(dir, "saves");
            FogOfWar.Force = null; Foreman.Force = null; // as the app ships, not as the other tests want it
            NewPlayerSeat.SetScreenSize();
            if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
            InputSystem.EnableDevice(Mouse.current);
            var input = InputSystem.settings;
            var background = input.backgroundBehavior; var editor = input.editorInputBehaviorInPlayMode;
            input.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            input.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += Hear;
            int bad = 0;
            try
            {
                int from = Number("AOV_PLAY_SEED", 1);
                for (int n = from; n < from + Number("AOV_PLAY_MATCHES", 5); n++)
                {
                    yield return PlayMatch(n);
                    if (problems.Count > 0) bad++;
                }
            }
            finally
            {
                Application.logMessageReceived -= Hear;
                LogAssert.ignoreFailingMessages = false;
                input.backgroundBehavior = background; input.editorInputBehaviorInPlayMode = editor;
                FogOfWar.Force = false; Foreman.Force = false;
                SaveSlots.RootOverride = rootBefore;
                kept.Dispose();
            }
            Assert.AreEqual(0, bad, "matches with something wrong; see " + log);
        }

        // Match n of the list that the rules' long tests play (SoakTests.Core): every map, people and level in turn.
        static SkirmishSetup Core(int n)
        {
            var d = DefsLoader.Load();
            var maps = MapCatalog.Picker(d); var races = d.races.races;
            var map = maps[n % maps.Count];
            return new SkirmishSetup
            {
                Layout = map, Seed = n, Weather = MapCatalog.Weather(d, map), Difficulty = (Difficulty)(n / races.Count % 3),
                PlayerRace = races[n % races.Count].id, RivalRace = races[(n + 1 + n / races.Count) % races.Count].id,
            };
        }

        IEnumerator PlayMatch(int n)
        {
            problems.Clear(); told.Clear(); runner = null; hands = null;
            var setup = Core(n);
            string name = "match-" + n, what = name + " " + setup.Layout + ", " + setup.PlayerRace + " against " + setup.RivalRace + ", " + setup.Difficulty;
            float started = Time.realtimeSinceStartup;
            MatchLaunch.StartSkirmish(setup);
            yield return Wait(() => { runner = UnityEngine.Object.FindAnyObjectByType<MatchRunner>(); return runner != null && runner.Match != null; }, "no match started");
            if (runner == null || runner.Match == null) { Tell("FAIL " + what); yield break; }
            if (!AgeOfVillages.Sim.Stream.On(runner.Match.State)) Problem("this is not the core game");
            yield return null;
            var doc = UnityEngine.Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>();
            hands = new PlayerHands(runner, n, Number("AOV_PLAY_SPEED", 1), Problem);
            runner.StartCoroutine(hands.Play());

            int lastTick = -1, minute = 0;
            float movedAt = Time.realtimeSinceStartup;
            var frames = new List<float>();
            while (runner.Match.State.Winner == Winner.None && runner.Match.State.Tick < GiveUpTick)
            {
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000f);
                var s = runner.Match.State;
                if (s.Tick != lastTick) { lastTick = s.Tick; movedAt = Time.realtimeSinceStartup; }
                else if (Time.realtimeSinceStartup - movedAt > StuckSeconds) { Problem("the match stood still for " + StuckSeconds + " s" + (runner.Paused ? ", paused" : "")); break; }
                if (s.Tick < (minute + 1) * 600) continue;
                minute++;
                frames.Sort();
                File.AppendAllText(log, "  " + name + " minute " + minute + ": " + s.Units.Count + " units, " + s.Buildings.Count + " buildings, " + Memory() + ", frame ms "
                    + Ms(frames, 0.5f) + ", one in a hundred " + Ms(frames, 0.99f) + ", worst " + Ms(frames, 1f) + ", " + hands.Presses + " presses\n");
                if (minute % 4 == 0) yield return CoreHudTest.Shot(doc, name + "-minute-" + minute, 1366, 768);
                frames.Clear();
            }

            var f = runner.Match.State;
            if (f.Winner == Winner.None) Problem("no winner by t" + f.Tick);
            string did = hands.Report();
            // The end screen (a Town Hall is seen to fall first), and by its button back to the menu.
            yield return Wait(() => f.Winner == Winner.None || HudOverlapTest.Shown(doc.rootVisualElement.Q("end-menu")), "the end screen did not come up");
            yield return CoreHudTest.Shot(doc, name + "-end", 1366, 768);
            if (f.Winner == Winner.None) MatchLaunch.ToMenu(); else CoreHudTest.Click(doc.rootVisualElement.Q<Button>("end-menu"));
            yield return Wait(() => UnityEngine.Object.FindAnyObjectByType<MainMenu>() != null, "the menu did not come back");
            yield return Resources.UnloadUnusedAssets();
            GC.Collect();
            Tell((problems.Count == 0 ? "ok   " : "FAIL ") + what + ": " + f.Winner + " at t" + f.Tick + ", " + (int)(Time.realtimeSinceStartup - started) + " s; " + did
                + "; graphics " + GraphicsQuality.Applied + "; back in the menu " + Memory() + "\n" + string.Concat(problems.ConvertAll(p => "    " + p + "\n")));
        }

        void Tell(string line) { File.AppendAllText(log, "[play] " + line.TrimEnd('\n') + "\n"); }

        IEnumerator Wait(Func<bool> done, string otherwise)
        {
            float giveUp = Time.realtimeSinceStartup + StuckSeconds;
            while (!done()) { if (Time.realtimeSinceStartup > giveUp) { Problem(otherwise); yield break; } yield return null; }
        }

        static string Memory() { return "memory " + (Profiler.GetTotalAllocatedMemoryLong() >> 20) + " MB, " + (GC.GetTotalMemory(false) >> 20) + " of it managed"; }

        static string Ms(List<float> sorted, float part) { return sorted[(int)((sorted.Count - 1) * part)].ToString("0.0", CultureInfo.InvariantCulture); }

        // ---------------- A campaign ----------------

        /// <summary>
        /// A whole campaign on the real screen: turns by the auto-player, every few turns a battle fought for real in the
        /// match scene and carried back, every card opened, save and continue every ten turns, and the final battle fought
        /// when the Banner flies or the Dread is full (a second try at it is settled by rule). AOV_CAMPAIGN_FACTION, AOV_PLAY_SEED, AOV_CAMPAIGN_BATTLES (real battles, default 2).
        /// </summary>
        [UnityTest, Timeout(4 * 60 * 60 * 1000)]
        public IEnumerator ACampaignPlaysItselfToAnEnding()
        {
            string dir = Env("AOV_PLAY_OUT", null);
            if (dir == null) Assert.Ignore("run by Tools/overnight.sh");
            Directory.CreateDirectory(dir);
            string faction = Env("AOV_CAMPAIGN_FACTION", "compact");
            int seed = int.Parse(Env("AOV_PLAY_SEED", "1"), CultureInfo.InvariantCulture);
            int battlesLeft = int.Parse(Env("AOV_CAMPAIGN_BATTLES", "2"), CultureInfo.InvariantCulture);
            string name = "campaign-" + faction + "-s" + seed;
            yield return null;

            var problems = new List<string>();
            var seen = new HashSet<string>();
            string doing = "start";
            Application.LogCallback onLog = (text, stack, type) =>
            {
                if (type == LogType.Log || type == LogType.Warning) return;
                if (seen.Add(text.Split('\n')[0]) && problems.Count < 20) problems.Add(type + " (" + doing + "): " + text + "\n" + stack);
            };
            string rootBefore = SaveSlots.RootOverride;
            var kept = new KeptPrefs(KeptKeys());
            bool glacian = RaceUnlocks.Unlocked("glacian"), ancient = RaceUnlocks.Unlocked(CampaignUnlocks.AncientElfRace);
            SaveSlots.RootOverride = Path.Combine(dir, "saves-" + name);
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += onLog;
            string end = "unfinished";
            int fought = 0, finals = 0, beats = 0, finds = 0, recordings = 0;
            var heard = new HashSet<string>();
            float started = Time.realtimeSinceStartup;
            try
            {
                PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
                CampaignSaveSystem.Delete();
                Cine.CineSettings.ForceAuto = true; // as it is for a player
                yield return OpenCampaign();
                var screen = opened;
                screen.StartNew(faction, seed);
                yield return null;
                for (int turn = 0; turn < 400; turn++)
                {
                    var g = screen.Game;
                    doing = "turn " + g.State.Turn;
                    // Read every card the story puts up; settle or fight what waits.
                    for (int guard = 0; guard < 60 && screen.CardShown != CampaignScreen.Card.None && screen.CardShown != CampaignScreen.Card.End; guard++)
                    {
                        recordings += HearLogs(heard, problems);
                        if (screen.CardShown == CampaignScreen.Card.Discovery) { finds++; screen.ReadDiscovery(); }
                        else if (screen.CardShown == CampaignScreen.Card.Story) { beats++; screen.ReadStory(); }
                        else if (screen.CardShown == CampaignScreen.Card.Battle)
                        {
                            var b = g.State.Pending;
                            if (b != null && ((b.Final && finals == 0) || (battlesLeft > 0 && g.State.Turn % 4 == 1 && !b.Final)))
                            {
                                if (b.Final) finals++; else battlesLeft--;
                                fought++;
                                doing = "battle, turn " + g.State.Turn + (b.Final ? " (final)" : "");
                                Cine.CineSettings.ForceAuto = null; // the battle itself runs without cutscenes
                                screen.FightBattle();
                                yield return FightOut(problems, doing);
                                screen = null;
                                Cine.CineSettings.ForceAuto = true;
                                yield return OpenCampaign(true);
                                screen = opened;
                                if (screen == null || screen.Game == null) { problems.Add("the campaign did not come back after the " + doing); break; }
                                g = screen.Game;
                                if (g.State.Phase == CampaignPhase.Battle) { problems.Add("the " + doing + " was not carried back"); screen.SettleBattle(); }
                            }
                            else screen.SettleBattle();
                        }
                        else screen.CloseCard();
                        yield return null;
                    }
                    if (screen != null) recordings += HearLogs(heard, problems);
                    if (screen == null || g.Over) break;
                    if (screen.CardShown != CampaignScreen.Card.None) { problems.Add("cards kept opening: " + screen.CardShown + " on turn " + g.State.Turn); break; }
                    // Look at every region's box and tip once in a while.
                    if (g.State.Turn % 7 == 0) for (int i = 0; i < g.TerritoryCount; i++) { screen.SelectRegion(i); screen.RegionTip(i); screen.AttackBlock(i); }
                    int was = g.State.Turn;
                    var targets = g.Targets(g.Player);
                    if ((g.BannerFlying || g.LastMarch) && screen.AttackBlock(g.Spire) == null) { screen.Attack(g.Spire); continue; }
                    if (battlesLeft > 0 && g.State.Turn % 4 == 1 && targets.Count > 0 && screen.AttackBlock(targets[0]) == null) { screen.Attack(targets[0]); if (screen.CardShown != CampaignScreen.Card.None) continue; }
                    if (g.State.Turn % 2 == 0) { CampaignAutoPlayer.PlayTurn(g); screen.Refresh(); }
                    else screen.EndTurn();
                    yield return null;
                    if (!screen.Game.Over && screen.Game.State.Turn == was && screen.CardShown == CampaignScreen.Card.None) { problems.Add("turn " + was + " did not end"); break; }
                    if (was % 10 == 0 && !screen.Game.Over && screen.CardShown == CampaignScreen.Card.None)
                    {
                        doing = "save and continue, turn " + was;
                        ulong sum = screen.Game.Checksum();
                        CampaignSaveSystem.Save(screen.Game);
                        yield return OpenCampaign();
                        screen = opened;
                        screen.ContinueGame();
                        yield return null;
                        if (screen.Game == null || screen.Game.Checksum() != sum) { problems.Add("the campaign came back different after " + doing); break; }
                    }
                }
                var last = screen != null ? screen.Game : null;
                end = last == null ? "lost the screen" : (last.Over ? last.Ending.ToString() : "still going") + " on turn " + last.State.Turn;
                if (last != null && !last.Over && problems.Count == 0) problems.Add("no ending after 400 steps");
                for (int i = 0; i < 60; i++) yield return null;
            }
            finally
            {
                Application.logMessageReceived -= onLog;
                LogAssert.ignoreFailingMessages = false;
                CampaignBattle.Clear();
                Cine.CineSettings.ForceAuto = null;
                SaveSlots.RootOverride = rootBefore;
                if (!glacian) RaceUnlocks.Forget("glacian");
                if (!ancient) RaceUnlocks.Forget(CampaignUnlocks.AncientElfRace);
                if (AudiologPlayer.Instance != null) UnityEngine.Object.DestroyImmediate(AudiologPlayer.Instance.gameObject);
                kept.Dispose();
                File.AppendAllText(Path.Combine(dir, "play.log"), "[play] " + (problems.Count == 0 ? "ok   " : "FAIL ") + name + ": " + end + ", " + fought + " real battles, "
                    + beats + " story cards, " + finds + " finds, " + recordings + " recordings, " + (int)(Time.realtimeSinceStartup - started) + " s\n"
                    + (problems.Count == 0 ? "" : "  " + string.Join("\n  ", problems) + "\n"));
            }
            if (problems.Count > 0) Assert.Fail(problems.Count + " problems in " + name + ":\n" + string.Join("\n", problems));
        }

        static string[] KeptKeys()
        {
            var keys = new List<string>(KeptPrefs.Campaign) { GameSettings.TutorialOfferedKey };
            return keys.ToArray();
        }

        // The recordings the last turn found: each has words and a speaker, and can be played. How many there were.
        static int HearLogs(HashSet<string> heard, List<string> problems)
        {
            var p = AudiologPlayer.Ensure();
            int n = 0;
            for (int i = 0; i < 20 && p.Current != null && heard.Add(p.Current.id); i++)
            {
                if (p.Caption.Length == 0 || p.Length < 5f || Audiologs.Load().Who(p.Current) == null) problems.Add("the recording " + p.Current.id + " has no words or speaker");
                n++;
                p.Next();
            }
            return n;
        }

        CampaignScreen opened;

        // The menu with the campaign on it; after a battle the menu opens it by itself.
        IEnumerator OpenCampaign(bool afterBattle = false)
        {
            opened = null;
            MainMenu menu = null;
            if (!afterBattle) yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp)
            {
                yield return null;
                menu = UnityEngine.Object.FindAnyObjectByType<MainMenu>();
                if (menu != null) break;
            }
            for (int i = 0; i < 5; i++) yield return null;
            if (menu == null) yield break;
            opened = menu.Campaign as CampaignScreen;
            if (!afterBattle || opened == null || opened.Game == null) { menu.ShowCampaign(); yield return null; opened = menu.Campaign as CampaignScreen; }
        }

        // The battle as a match, bots on both sides, then the way the end screen hands it back.
        IEnumerator FightOut(List<string> problems, string what)
        {
            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 90f;
            while ((runner == null || runner.Match == null) && Time.realtimeSinceStartup < giveUp) { yield return null; runner = UnityEngine.Object.FindAnyObjectByType<MatchRunner>(); }
            if (runner == null || runner.Match == null) { problems.Add("no match started for the " + what); yield break; }
            runner.DebugBotPlaysHuman = true;
            runner.DebugSpeed = int.Parse(Env("AOV_PLAY_SPEED", "16"), CultureInfo.InvariantCulture);
            int tick = -1; float moved = Time.realtimeSinceStartup;
            while (runner.Match.State.Winner == Winner.None && runner.Match.State.Tick < GiveUpTick)
            {
                yield return null;
                if (runner.Paused) runner.Paused = false;
                if (runner.Match.State.Tick != tick) { tick = runner.Match.State.Tick; moved = Time.realtimeSinceStartup; }
                else if (Time.realtimeSinceStartup - moved > StuckSeconds) { problems.Add("the " + what + " stood still at t" + tick); break; }
            }
            if (runner.Match.State.Winner == Winner.None) problems.Add("the " + what + " had no winner by t" + runner.Match.State.Tick);
            for (int i = 0; i < 30; i++) yield return null;
            CampaignBattle.Finish(runner.Match.State.Winner, runner.HumanPlayer, runner.Seed);
            yield return null;
        }
    }
}
