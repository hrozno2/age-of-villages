using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using AgeOfVillages.Sim;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// Overnight: the real match scene plays itself to the end (bots on both sides) while a "monkey" presses HUD buttons,
    /// the camera tours the map, and the match is saved and loaded halfway. Any error or exception the game logs, a match
    /// that stands still, a load that comes back wrong or a match that never ends fails the test. Run by Tools/overnight.sh;
    /// skipped unless AOV_PLAY_OUT (a folder) is set. One match per process:
    ///   AOV_PLAY_LAYOUT, AOV_PLAY_SEED, AOV_PLAY_RACES=orc,elf, AOV_PLAY_WEATHER, AOV_PLAY_SPEED (default 16),
    ///   AOV_PLAY_MONKEY=0 to leave the buttons alone.
    /// </summary>
    public class PlaythroughTest
    {
        const int GiveUpTick = 26000;        // past Sundown on every family map
        const float StuckSeconds = 120f;
        // Buttons that leave the match, change the player's settings, or send something out of the game.
        static readonly string[] Leave = { "menu", "quit", "exit", "resign", "surrender", "restart", "again", "setting", "option", "save", "load",
            "speed", "pause", "report", "bug", "send-", "feedback", "lan", "continue", "leave", "tutorial", "replay", "fullscreen", "volume", "quality" };

        static string Env(string name, string fallback) { var v = Environment.GetEnvironmentVariable(name); return string.IsNullOrEmpty(v) ? fallback : v; }

        [UnityTest, Timeout(3 * 60 * 60 * 1000)]
        public IEnumerator AMatchPlaysItselfToTheEnd()
        {
            string dir = Env("AOV_PLAY_OUT", null);
            if (dir == null) Assert.Ignore("run by Tools/overnight.sh");
            Directory.CreateDirectory(dir);
            var layout = (MapLayout)Enum.Parse(typeof(MapLayout), Env("AOV_PLAY_LAYOUT", "Badlands"));
            int seed = int.Parse(Env("AOV_PLAY_SEED", "1"), CultureInfo.InvariantCulture);
            var races = Env("AOV_PLAY_RACES", ",").Split(',');
            string weather = Env("AOV_PLAY_WEATHER", "");
            int speed = int.Parse(Env("AOV_PLAY_SPEED", "16"), CultureInfo.InvariantCulture);
            bool monkey = Env("AOV_PLAY_MONKEY", "1") != "0";
            string name = layout + "-s" + seed;

            float signIn = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < signIn) yield return null;

            var problems = new List<string>();
            var seen = new HashSet<string>();
            var trail = new Queue<string>();
            MatchRunner runner = null;
            Application.LogCallback onLog = (text, stack, type) =>
            {
                if (type == LogType.Log || type == LogType.Warning) return;
                if (!seen.Add(text.Split('\n')[0]) || problems.Count >= 20) return;
                int at = runner != null && runner.Match != null ? runner.Match.State.Tick : -1;
                problems.Add("t" + at + " " + type + ": " + text + "\n" + stack + "  after: " + string.Join(" | ", trail));
            };
            string rootBefore = SaveSlots.RootOverride;
            var kept = new KeptPrefs();
            var lastSetup = typeof(SkirmishSetup).GetProperty("Last");
            SaveSlots.RootOverride = Path.Combine(dir, "saves-" + name); // never the player's own saves
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += onLog;
            var report = new StringBuilder();
            string end = "unfinished";
            try
            {
                // The session is built in the scene's first frame from these.
                lastSetup.GetSetMethod(true).Invoke(null, new object[] { new SkirmishSetup
                {
                    Layout = layout, Seed = seed, PlayerRace = races[0], RivalRace = races.Length > 1 ? races[1] : "", Weather = weather,
                } });
                MatchRunner.StartSeed = seed;
                yield return MatchScene.Load(layout);
                yield return SimWait.SceneStarted();
                runner = UnityEngine.Object.FindAnyObjectByType<MatchRunner>();
                runner.DebugBotPlaysHuman = true;
                runner.DebugSpeed = speed;
                var cam = UnityEngine.Object.FindAnyObjectByType<RtsCamera>();
                var rng = new System.Random(seed * 31 + (int)layout);
                int lastTick = -1, presses = 0, nextShot = 600, nextSample = 0;
                bool saved = false;
                float movedAt = Time.realtimeSinceStartup, nextPress = 0f, nextLook = 0f, started = Time.realtimeSinceStartup;
                var frames = new List<float>();
                while (runner.Match.State.Winner == Winner.None && runner.Match.State.Tick < GiveUpTick)
                {
                    yield return null;
                    float now = Time.realtimeSinceStartup;
                    frames.Add(Time.unscaledDeltaTime * 1000f);
                    var s = runner.Match.State;
                    if (s.Tick != lastTick) { lastTick = s.Tick; movedAt = now; }
                    else if (now - movedAt > StuckSeconds) { problems.Add("t" + s.Tick + " the match stood still for " + StuckSeconds + " s; after: " + string.Join(" | ", trail)); break; }
                    if (runner.Paused) runner.Paused = false;
                    if (cam != null && now >= nextLook)
                    {
                        nextLook = now + 1.5f;
                        var h = s.Heroes[rng.Next(s.Heroes.Length)];
                        Unit u = null;
                        foreach (var x in s.Units) if (x.Id == h.UnitId) u = x;
                        var at = u != null ? WorldSpace.FromMilli(u.Pos) : new Vector3(rng.Next(s.Map.Width), 0f, rng.Next(s.Map.Height));
                        cam.LookAt(at, 14f + rng.Next(22));
                    }
                    if (monkey && now >= nextPress)
                    {
                        nextPress = now + 0.5f;
                        string pressed = PressSomething(rng);
                        if (pressed != null) { presses++; trail.Enqueue("t" + s.Tick + " " + pressed); while (trail.Count > 8) trail.Dequeue(); }
                    }
                    if (!saved && s.Tick >= 4800)
                    {
                        saved = true;
                        int at = s.Tick; ulong sum = runner.Match.Checksum();
                        if (!runner.Save("overnight", false)) problems.Add("t" + at + " the match could not be saved");
                        else
                        {
                            runner.Load("overnight");
                            float giveUp = now + 60f;
                            while (runner.IsLoading && Time.realtimeSinceStartup < giveUp) yield return null;
                            if (runner.IsLoading) { problems.Add("t" + at + " the save was still loading after 60 s"); break; }
                            if (runner.Match.State.Tick < at) problems.Add("the save from t" + at + " came back at t" + runner.Match.State.Tick);
                            if (runner.Match.State.Tick == at && runner.Match.Checksum() != sum) problems.Add("the save from t" + at + " came back different");
                            movedAt = Time.realtimeSinceStartup;
                        }
                    }
                    if (s.Tick >= nextSample)
                    {
                        nextSample = s.Tick + 3000;
                        frames.Sort();
                        report.Append("  t").Append(s.Tick).Append(" units ").Append(s.Units.Count).Append(" memory MB ").Append(Profiler.GetTotalAllocatedMemoryLong() >> 20)
                              .Append(" gc MB ").Append(GC.GetTotalMemory(false) >> 20).Append(" frame ms median ").Append(frames[frames.Count / 2].ToString("0.0", CultureInfo.InvariantCulture))
                              .Append(" worst ").Append(frames[frames.Count - 1].ToString("0", CultureInfo.InvariantCulture)).Append('\n');
                        frames.Clear();
                    }
                    if (s.Tick >= nextShot) { nextShot = s.Tick + 4800; Shot(Path.Combine(dir, name + "-t" + s.Tick.ToString("00000") + ".png")); }
                }
                var f = runner.Match.State;
                end = f.Winner + " at t" + f.Tick + " (" + (f.Tick / 600) + " min), " + presses + " presses, " + (int)(Time.realtimeSinceStartup - started) + " s";
                if (f.Winner == Winner.None && f.Tick >= GiveUpTick) problems.Add("no winner by t" + GiveUpTick);
                // The end screen comes up and the game goes on drawing.
                for (int i = 0; i < 120; i++) yield return null;
                Shot(Path.Combine(dir, name + "-end.png"));
            }
            finally
            {
                Application.logMessageReceived -= onLog;
                LogAssert.ignoreFailingMessages = false;
                SaveSlots.RootOverride = rootBefore;
                kept.Dispose();
                MatchRunner.StartSeed = null;
                lastSetup.GetSetMethod(true).Invoke(null, new object[] { null });
                string line = "[play] " + (problems.Count == 0 ? "ok   " : "FAIL ") + name + " races " + string.Join("/", races) + " weather " + (weather == "" ? "none" : weather) + ": " + end + "\n"
                    + report + (problems.Count == 0 ? "" : "  " + string.Join("\n  ", problems) + "\n");
                File.AppendAllText(Path.Combine(dir, "play.log"), line);
            }
            if (problems.Count > 0) Assert.Fail(problems.Count + " problems in " + name + ":\n" + string.Join("\n", problems));
        }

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
            float signIn = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < signIn) yield return null;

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

        // Presses one visible, enabled button of any open document, as a keyboard submit. Null when there was none.
        static string PressSomething(System.Random rng)
        {
            var all = new List<Button>();
            foreach (var doc in UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
            {
                if (doc.rootVisualElement == null) continue;
                doc.rootVisualElement.Query<Button>().ForEach(b => { if (Shown(b) && b.enabledInHierarchy && !Leaves(b)) all.Add(b); });
            }
            if (all.Count == 0) return null;
            var pick = all[rng.Next(all.Count)];
            string what = string.IsNullOrEmpty(pick.name) ? "\"" + pick.text + "\"" : pick.name;
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = pick; pick.SendEvent(e); }
            return what;
        }

        static bool Shown(VisualElement e)
        {
            if (e.panel == null || e.worldBound.width < 1f || e.worldBound.height < 1f) return false;
            for (var p = e; p != null; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden) return false;
            return true;
        }

        static bool Leaves(Button b)
        {
            for (VisualElement p = b; p != null; p = p.parent)
            {
                string n = (p.name ?? "").ToLowerInvariant();
                foreach (var w in Leave) if (n.Contains(w)) return true;
            }
            string t = (b.text ?? "").ToLowerInvariant();
            foreach (var w in Leave) if (t.Contains(w)) return true;
            return false;
        }

        // The world as the game camera sees it (the HUD is checked by its own tests).
        static void Shot(string path)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            var before = cam.targetTexture; var active = RenderTexture.active;
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = before;
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply();
            RenderTexture.active = active;
            File.WriteAllBytes(path, t.EncodeToPNG());
            UnityEngine.Object.Destroy(t); rt.Release(); UnityEngine.Object.Destroy(rt);
        }
    }
}
