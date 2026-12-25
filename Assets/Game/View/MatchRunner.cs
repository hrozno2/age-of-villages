using System;
using System.Globalization;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Owns the running match: creates it, ticks it at 10 Hz from an accumulator, lets the bot play player 1, and
    /// forwards the view's commands (recorded by the <see cref="MatchSession"/>). Saves and loads it: F5 saves, F9 loads
    /// the last save made, an autosave every two minutes of match time and on quit. Views read <see cref="Match"/>; nothing here writes to its state directly.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class MatchRunner : MonoBehaviour
    {
        public const float TickSeconds = 0.1f;
        const int MaxTicksPerFrame = 5;
        /// <summary>Autosave every two minutes of match time.</summary>
        public const int AutosaveTicks = 1200;
        /// <summary>A match played for less than this (a minute) takes no other match's autosave.</summary>
        public const int AutosaveFrom = 600;
        // How long one frame may spend replaying a save before it shows progress and goes on next frame.
        const float ReplaySecondsPerFrame = 0.05f;

        public int Seed = 1;
        /// <summary>The town of the person at this screen. It wears "your own" colours on it, whichever town it is.</summary>
        public int HumanPlayer { get { return humanPlayer; } set { humanPlayer = value; PlaceholderModels.SetViewer(value); } }
        int humanPlayer;
        [Tooltip("The map: Badlands (three lanes, five heroes a side) by default; one lane or the old three-lane map for tests. Play again keeps it.")]
        public MapLayout Layout = MapLayout.Badlands;

        /// <summary>If set, the next runner to wake uses this layout instead of its own and clears it (tests pick a map this way).</summary>
        public static MapLayout? StartLayout;

        /// <summary>If set, the next runner to wake uses this seed and clears it (the menu's map picker).</summary>
        public static int? StartSeed;
        /// <summary>If set, the next runner to wake plays this tutorial mission and clears it (see <see cref="MatchLaunch.StartMission"/>).</summary>
        public static string StartMission;
        /// <summary>If set, the next match's hero who has this build path rides it from the start (the last lesson's
        /// "play it for real"); cleared by the match that takes it.</summary>
        public static string StartPath;
        /// <summary>The tutorial mission this runner plays, or null.</summary>
        public string Mission { get; private set; }
        /// <summary>Tutorial: the clock waits for the player's order. Unlike <see cref="Paused"/> the player may act.</summary>
        public bool Held;
        /// <summary>Holds the match. A LAN match is never held: the pause menu opens over a running game.</summary>
        public bool Paused { get { return Broken || (paused && !Lan); } set { paused = value; } }
        bool paused;
        /// <summary>An error in the rules stopped the match in the middle of a tick: it cannot go on and is not saved any more
        /// (<see cref="LoadingCard"/> tells the player).</summary>
        public bool Broken { get; private set; }

        /// <summary>The player's fast setting: twice as many ticks a second, each the same tick. Never in a LAN match, a lesson or a cutscene.</summary>
        public bool Fast;
        public bool MayBeFast { get { return !Lan && Mission == null; } }
        /// <summary>How fast the match and everything that moves in it run now: 1 or 2.</summary>
        public int Speed { get { return Fast && MayBeFast && (Cine.CineDirector.Current == null || !Cine.CineDirector.Current.Playing) ? 2 : 1; } }

        [Header("Debug")]
        [Tooltip("DEBUG: multiplies the tick rate (the per-frame cap scales with it). 1 for normal play.")]
        [Range(1, 64)] public int DebugSpeed = 1;
        [Tooltip("DEBUG: a second bot also plays the human's side, to watch a whole match unattended.")]
        public bool DebugBotPlaysHuman;

        public Match Match { get { return Session != null ? Session.Match : null; } }

        /// <summary>The match with its bots and the record of the human's commands (what a save holds).</summary>
        public MatchSession Session { get; private set; }

        /// <summary>True while a save is being loaded (one frame for a save with its snapshot; an old-format save
        /// replays over many); the shown match is frozen meanwhile.</summary>
        public bool IsLoading { get { return replay != null || restoring != null; } }

        /// <summary>True while an old-format save (no snapshot) is being replayed from its first tick.</summary>
        public bool IsReplaying { get { return replay != null; } }

        /// <summary>0..1 while loading.</summary>
        public float LoadProgress { get { return replay != null ? replay.Progress : 0f; } }

        /// <summary>A short line for the player: "Saved", "Loading... 40%", "Loaded: minute 12", or why a load failed.</summary>
        public event Action<string> Notice;

        /// <summary>0..1: how far real time has advanced from the last tick towards the next.</summary>
        public float TickAlpha { get; private set; }

        /// <summary>Raised after a new match is created (on start and on every Restart).</summary>
        public event Action MatchStarted;

        /// <summary>Raised after every single tick, so views can sample state changes that last only one tick.</summary>
        public event Action Ticked;

        GameDefs defs;
        Replay replay;
        string replaySlot;
        // A save with its snapshot, restored a frame later (so the loading card shows for a frame).
        SaveFile restoring;
        // Frames to wait before restoring, so the loading card is up for at least one frame.
        int restoreWait;
        float accumulator;

        // The event log of the current match, and of a save being replayed (kept in memory until the load succeeds).
        MatchLog log, replayLog;
        MatchLogFile logFile, replayLogFile;
        float nextFlush;
        const float FlushSeconds = 2f;

        /// <summary>The current match's event log file (JSON lines).</summary>
        public string LogPath { get { return logFile != null ? logFile.Path : null; } }
        public MatchLog Log { get { return log; } }

        void OnEnable() { Application.logMessageReceived += OnUnityLog; ViewClock.Follow(this); }

        void OnDisable()
        {
            ViewClock.Release(this);
            Application.logMessageReceived -= OnUnityLog;
            if (logFile != null) logFile.Flush();
        }

        // Unity errors and exceptions go into the match log with the tick.
        void OnUnityLog(string condition, string stackTrace, LogType type)
        {
            if (log == null || (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)) return;
            string where = stackTrace ?? "";
            int nl = where.IndexOf('\n');
            if (nl >= 0) where = where.Substring(0, nl);
            log.Note("unity_" + type.ToString().ToLowerInvariant(), "message", condition + (where.Length > 0 ? " @ " + where : ""));
            log.LastError = BugReport.ErrorLine(Session.Match.State.Tick, condition, stackTrace);
        }

        void Awake()
        {
            if (StartLayout.HasValue) { Layout = StartLayout.Value; StartLayout = null; }
            if (StartSeed.HasValue) { Seed = StartSeed.Value; StartSeed = null; }
            Mission = StartMission; StartMission = null;
            FogOfWar.Mission = Mission != null; // a lesson plays without fog
            CreateMatch();
        }

        void Start()
        {
            MatchStarted?.Invoke();
            PickStartPath();
            // The main menu's Continue and Load: the save replays behind the loading card.
            var pending = MatchLaunch.PendingLoad;
            MatchLaunch.PendingLoad = null;
            if (pending != null) Load(pending);
        }

        void PickStartPath()
        {
            string id = StartPath;
            StartPath = null;
            if (string.IsNullOrEmpty(id) || Mission != null || Lan || MatchLaunch.PendingLoad != null) return;
            var s = Match.State;
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = Teams.At(s, HumanPlayer, slot);
                for (int k = 0; h != null && k < BuildPaths.Count(defs, h.Def); k++)
                    if (BuildPaths.Get(defs, h.Def, k).id == id) { Enqueue(new SetBuildPath { Player = HumanPlayer, Hero = slot, Path = k }); return; }
            }
        }

        /// <summary>The notice when an order is given while a load is in progress (the order is dropped).</summary>
        /// <summary>The notice when a save was made by a newer version of the game.</summary>
        public const string NewerSaveMessage = "This save was made by a newer version of the game and can't be loaded here.";

        public const string DroppedWhileLoading = "Still loading: that order was not given.";

        /// <summary>LAN round: this match is a LAN game's (orders go over the wire, no saves).</summary>
        public bool Lan { get; private set; }
        /// <summary>The pause menu is up. A LAN match runs on under it, but takes no keys or clicks.</summary>
        public bool MenuUp;

        public void Enqueue(Command c)
        {
            if (Lan && Session != null) { if (LanGame.Net != null) LanGame.Net.Add(c); }
            else if (Session != null && !IsLoading) Session.Enqueue(c);
            else if (IsLoading) Notice?.Invoke(DroppedWhileLoading);
        }

        /// <summary>
        /// Throws the current match away and starts a fresh one on the next seed and the same layout, so "Play again"
        /// meets a new map decoration and bot build order (the same sequence every session).
        /// </summary>
        public void Restart()
        {
            replay = null;
            replayPath = SaveFile.LoadPath.ReplayOldFormat;
            restoring = null;
            if (replayLog != null) { replayLog.Detach(); replayLog = null; replayLogFile = null; }
            Seed++;
            CreateMatch();
            MatchStarted?.Invoke();
        }

        /// <summary>Tests: the comps new matches pin (see MatchSetup.Comps); null draws them from the seed.</summary>
        public static string[] PinComps;

        void CreateMatch()
        {
            defs = DefsLoader.Load(); // each match changes its defs (the core game's prices and soldiers), so none gets another's
            Lan = LanGame.TakeStart();
            if (Lan)
            {
                // LAN round: the same match on every machine (side 0 is the rules' own "human" side everywhere; a side
                // with nobody on it is the bot's). Which side this screen shows is this machine's person's.
                HumanPlayer = LanGame.LocalSide;
                var lanSession = LanGame.TakeResumed() ?? LanGame.NewSession(defs);
                defs = lanSession.Match.Defs;
                LanGame.SetBanners(); // look only: the outfits' names and logos from the host's line
                SkirmishSetup.Last = SkirmishSetup.Of(lanSession, HumanPlayer, !LanGame.Setup.FogOff); // what Play again starts, from this person's side
                MatchWiring.Hook(defs);
                var lanFile = new MatchLogFile();
                var lanLog = new MatchLog(lanSession, lanFile.Add);
                lanFile.Open(MatchLogFile.NewPath(Seed));
                UseSession(lanSession, lanLog, lanFile);
                HumanPlayer = LanGame.LocalSide;
                return;
            }
            if (LanGame.Playing) LanGame.Clear(); // Play again after a LAN match is an ordinary match
            if (Mission != null)
            {
                var lesson = new MatchSession(MapLayout.SawtoothGorge, Seed, 1, HumanPlayer, defs, training: Mission);
                Banners.Clear();
                MatchWiring.Hook(defs);
                var lessonFile = new MatchLogFile();
                var lessonLog = new MatchLog(lesson, lessonFile.Add);
                lessonFile.Open(MatchLogFile.NewPath(Seed));
                UseSession(lesson, lessonLog, lessonFile);
                return;
            }
            var battle = CampaignBattle.Fighting; // campaign: a battle fought as a match brings its own factions, bonuses, weather, goal and twist
            var session = FinalBattle.NewSession(defs, Layout, Seed, HumanPlayer, battle); // a map with several towns: the final battle
            bool core = (HouseRules.Read(defs, MatchWiring.HouseRules(defs)) & HouseRule.Stream) != 0; // the core game: no team calls and no powers
            if (session == null) session = battle != null
                ? battle.ToSession(defs, HumanPlayer, CampaignBattle.Factions(defs, HumanPlayer), PinComps)
                : new MatchSession(Layout, Seed, MatchSession.DefaultTeamSize(Layout), HumanPlayer, defs, PinComps, openCalls: !core && !MatchLaunch.Tutorial && SkirmishSetup.Last != null, hand: !core && HandView.InNewMatches, factions: MatchWiring.Factions(defs, HumanPlayer, Seed), botLevel: MatchWiring.BotLevel(), races: MatchWiring.Races(defs, HumanPlayer, Seed), weather: MatchWiring.Weather(defs), houseRules: MatchWiring.HouseRules(defs)); // factions round; QA round
            if (battle == null && SkirmishSetup.Last != null && SkirmishSetup.Last.Testing) EmptyEnemy(session);
            Banners.ForMatch(battle == null ? SkirmishSetup.Last : null, HumanPlayer); // look only: the skirmish's own outfit names and logos
            MatchWiring.Hook(defs);
            var file = new MatchLogFile();
            var matchLog = new MatchLog(session, file.Add);
            file.Open(MatchLogFile.NewPath(Seed));
            UseSession(session, matchLog, file);
        }

        // The testing map: the enemy's player is silent, its heroes never come. All else is a
        // skirmish's, unless the helpers are on: then building takes a second and everything is open.
        static void EmptyEnemy(MatchSession session)
        {
            session.EnemyBotOff = true;
            var s = session.Match.State;
            int me = session.HumanPlayer;
            foreach (var h in s.Heroes) if (h.Owner != me) { h.Mode = HeroMode.Dead; h.UnitId = 0; h.RespawnTicks = 0; }
            s.Units.RemoveAll(u => u.Owner == 1 - me);
            var d = session.Match.Defs;
            if (!SkirmishSetup.Last.Helpers) return;
            foreach (var b in d.buildings) if (b.buildTicks > 10) b.buildTicks = Math.Max(10, b.buildTicks / 15); // a building takes a second
            d.rules.builderSpeed *= 4;
            if (BuildBoard.On(s, d)) d.houseRules.stream.board.openAll = true;
        }

        void UseSession(MatchSession session, MatchLog matchLog, MatchLogFile file)
        {
            if (log != null) log.Detach();
            if (logFile != null) logFile.Flush();
            log = matchLog; logFile = file;
            Session = session;
            Seed = session.Seed; Layout = session.Layout; HumanPlayer = session.HumanPlayer;
            accumulator = 0f;
            autosaveDue = false;
            autosave = null; playedFrom = session.Match.State.Tick;
            jumped = false;
            TickAlpha = 0f;
            Broken = false;
            Paused = false;
            Held = false;
        }

        void Update()
        {
            if (Match == null) return;
            if (Lan && LanGame.Resumed) TakeOver();
            if (logFile != null && Time.realtimeSinceStartup >= nextFlush) { long t0 = PerfProbe.Begin(); logFile.FlushSoon(); nextFlush = Time.realtimeSinceStartup + FlushSeconds; PerfProbe.EndNamed("log flush", t0); }
            if (SaveSlots.LostOne()) Notice?.Invoke(SaveSlots.FailedNote);
            if (restoring != null) { if (restoreWait-- <= 0) FinishRestore(); return; }
            if (replay != null) { ContinueLoad(); return; }
            var keyboard = Keyboard.current;
            bool f5 = keyboard != null && keyboard.f5Key.wasPressedThisFrame, f9 = keyboard != null && keyboard.f9Key.wasPressedThisFrame;
            // Under the load card ("This save no longer loads") the match behind is an empty stand-in, not worth a save: the
            // keys wait for the card's buttons.
            if ((f5 || f9) && CardUp()) f5 = f9 = false;
            if (f5) Save(SaveSlots.New());
            if (f9) { Load(SaveSlots.Newest().Find(s => !SaveSlots.IsAuto(s)) ?? SaveSlots.Quick); return; }
            if (Match.State.Winner != Winner.None)
            {
                TickAlpha = 1f;
                return;
            }
            if (GameWindow.Away && !Lan && !Paused) OpenPauseMenu();
            // Paused: hold TickAlpha where it is, so moving units freeze in place instead of snapping ahead.
            if (Paused || Held) return;
            if (Lan && LanGame.Status != lanStatus) { lanStatus = LanGame.Status; if (!string.IsNullOrEmpty(lanStatus)) Notice?.Invoke(lanStatus); }

            int speed = Lan ? 1 : Mathf.Max(1, DebugSpeed) * Speed;
            accumulator += Time.deltaTime * speed;
            int ticks = 0, cap = MaxTicksPerFrame * speed;
            while (accumulator >= TickSeconds && ticks < cap)
            {
                if (!StepOnce(true)) { accumulator = Mathf.Min(accumulator, TickSeconds); break; } // LAN: waiting for the others' orders
                accumulator -= TickSeconds;
                ticks++;
            }
            if (ticks == cap && accumulator > TickSeconds) accumulator = TickSeconds;
            TickAlpha = Mathf.Clamp01(accumulator / TickSeconds);
            AutosaveIfDue(ticks > 0);
        }

        // LAN: somebody came back, or two machines differed: the match goes on from the host's, with the view where it was.
        void TakeOver()
        {
            var cam = FindAnyObjectByType<RtsCamera>();
            Vector3 at = cam != null ? cam.Focus : Vector3.zero;
            float height = cam != null ? cam.Height : 0f;
            CreateMatch();
            MatchStarted?.Invoke();
            if (cam != null) cam.LookAt(at, height);
        }

        readonly Foreman foreman = new Foreman();
        LoadingCard card;
        string lanStatus;

        bool CardUp()
        {
            if (card == null) card = FindAnyObjectByType<LoadingCard>();
            return card != null && card.Shown;
        }

        static void OpenPauseMenu()
        {
            var screen = FindAnyObjectByType<EndScreen>();
            if (screen != null) screen.OpenMenu();
        }

        // An autosave that fell due in a running frame waits for the next frame with no tick in it: the match stands still
        // between ticks, so it is the same save, and its cost does not come on top of the tick's.
        bool autosaveDue;
        int autosaveWait;

        void AutosaveIfDue(bool ticked)
        {
            if (!autosaveDue || (ticked && ++autosaveWait < 5)) return;
            autosaveDue = false; autosaveWait = 0;
            long t0 = PerfProbe.Begin();
            Autosave(true);
            PerfProbe.EndNamed("autosave", t0);
        }

        // The slot this match autosaves in (null: none yet), and the tick it was started or loaded at.
        string autosave;
        int playedFrom;

        /// <summary>Autosaves the match. The last three matches keep theirs: one takes over the oldest once it has been
        /// played for a minute, and one loaded from an autosave goes on in that.</summary>
        public void Autosave(bool soon = false)
        {
            if (SkirmishSetup.Last != null && SkirmishSetup.Last.Testing) return;
            if (autosave == null && Match.State.Tick - playedFrom < AutosaveFrom) return;
            if (autosave == null) autosave = SaveSlots.NextAuto();
            Save(autosave, false, soon);
        }

        bool jumped;

        /// <summary>The testing map only: puts the clock forward to this tick. Nothing in between is played.</summary>
        public void JumpTo(int tick)
        {
            if (!TestMatch.On || Match == null || Match.State.Winner != Winner.None || tick <= Match.State.Tick) return;
            Match.State.Tick = tick;
            jumped = true;
            if (log != null) log.Note("jump", "tick", tick.ToString(CultureInfo.InvariantCulture));
        }

        bool StepOnce(bool running = false)
        {
            if (!Lan) Session.BotPlaysHuman = DebugBotPlaysHuman;
            if (!Lan && SkirmishSetup.Last != null && SkirmishSetup.Last.Testing && SkirmishSetup.Last.Helpers)
            {
                var mine = Match.State.Players[HumanPlayer];
                mine.Food = mine.Wood = mine.Stone = mine.Gold = 99999 * 1000; // the testing map's helpers: never short of anything
            }
            long t0 = PerfProbe.Begin();
            bool wasOn = Match.State.Winner == Winner.None;
            try
            {
                if (Lan) { if (!LanGame.TryStep(Session)) { PerfProbe.End(PerfProbe.Section.Sim, t0); return false; } }
                else Session.Step();
            }
            catch (Exception e) when (running)
            {
                // Tried again, the same tick would fail on every frame.
                Broken = true;
                Debug.LogException(e); // the match log takes it from there (OnUnityLog)
                if (logFile != null) logFile.Flush();
                return false;
            }
            PerfProbe.End(PerfProbe.Section.Sim, t0);
            PerfProbe.EndNamed("sim", t0);
            if (Match.State.Tick % AutosaveTicks == 0 && Match.State.Winner == Winner.None)
            {
                autosaveDue = true; autosaveWait = 0;
                if (!running) AutosaveIfDue(false);
            }
            // The tick the match ends on: the autosave becomes the ended match, so Continue opens its end screen
            // (Play again, Main menu) instead of resuming an older autosave of a match that is over.
            if (wasOn && Match.State.Winner != Winner.None)
            {
                autosaveDue = false;
                Autosave();
                CampaignBattle.Record(Match.State.Winner, HumanPlayer, Session.Seed); // campaign: the result is safe whatever the player presses next
            }
            t0 = PerfProbe.Begin();
            foreman.Tick(this); // the town foreman: routine orders for the person at this screen
            PerfProbe.EndNamed("foreman", t0); t0 = PerfProbe.Begin();
            Ticked?.Invoke();
            PerfProbe.EndNamed("ticked", t0);
            return true;
        }

        void OnApplicationQuit()
        {
            // Also runs when Play mode stops in the editor.
            if (Session != null && !IsLoading && Match.State.Tick > 0 && Match.State.Winner == Winner.None)
                Autosave();
            if (logFile != null) logFile.Flush();
        }

        // ---------------- Save and load ----------------

        /// <summary>Writes the match to a slot (with the camera and speed as extras). False, with a notice, if it could not.
        /// Soon: the file is written on another thread, so a running match does not stop for the disk (Update says if it could not).</summary>
        public bool Save(string slot, bool announce = true, bool soon = false)
        {
            if (Broken) return false;
            if (Session == null || IsLoading) return false;
            if (Mission != null) return false; // a lesson is short and never writes over the player's saves
            if (Lan) { if (announce) Notice?.Invoke("A LAN match is not saved."); return false; }
            if (jumped) { if (announce) Notice?.Invoke("A test that jumped ahead is not saved."); return false; } // a save plays the match again from its start
            SaveFile save;
            try { save = SaveFile.From(Session); }
            catch (Exception e) { return CouldNot(e); }
            save.Extras["savedAt"] = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            save.Extras["game"] = Application.version;
            save.Extras["speed"] = DebugSpeed.ToString(CultureInfo.InvariantCulture);
            if (Fast) save.Extras["fast"] = "1";
            var cam = FindAnyObjectByType<RtsCamera>();
            if (cam != null)
                save.Extras["camera"] = string.Join(",", F(cam.Focus.x), F(cam.Focus.z), F(cam.Height));
            if (CampaignBattle.Fighting != null && CampaignBattle.Fighting.Seed == Session.Seed) save.Extras[CampaignBattle.SaveKey] = Session.Seed.ToString(CultureInfo.InvariantCulture);
            SkirmishSetup.Write(save);
            FogOfWar.Write(save);
            GuideHud.Write(save);
            if (logFile != null && logFile.Path != null) save.Extras["log"] = System.IO.Path.GetFileName(logFile.Path);
            try { if (soon) SaveSlots.WriteSoon(slot, save); else SaveSlots.Write(slot, save); }
            catch (Exception e) { return CouldNot(e); }
            if (log != null) log.Note("save", "slot", slot);
            if (logFile != null) { if (soon) logFile.FlushSoon(); else logFile.Flush(); }
            if (announce) Notice?.Invoke("Saved");
            return true;
        }

        bool CouldNot(Exception e)
        {
            Debug.LogWarning("Save failed: " + e.Message);
            Notice?.Invoke(SaveSlots.FailedNote);
            return false;
        }

        /// <summary>
        /// Starts loading a slot. A save with its snapshot is restored a frame or two later, under today's rules. An
        /// old-format save (no snapshot) is replayed over the next frames ("Loading... n%") while the current match stays
        /// frozen, and is swapped in only if the replay lands on the saved checksum.
        /// </summary>
        public void Load(string slot)
        {
            if (IsLoading || defs == null || Mission != null) return;
            if (Lan) { Notice?.Invoke("Leave the LAN match to load a save."); return; }
            var save = SaveSlots.Read(slot, out var error);
            if (error != null) { Notice?.Invoke(error); return; }
            // As the menu's load list: a save from a newer game, or with no version, is not tried.
            if (save.Version < 1 || save.Version > SaveFile.CurrentVersion) { Notice?.Invoke(NewerSaveMessage); return; }
            if (SaveSlots.OldRules(save))
            {
                if (!CampaignBattle.StartOver(save)) Refuse(save, SaveSlots.OldRulesMessage);
                return;
            }
            defs = DefsLoader.Load(); // clean ones: the match on screen has added its own buildings to these, in its own order
            replaySlot = slot;
            // A sealed file that does not match its seal (cut short or changed) is not restored from: its orders are
            // replayed from tick 0 behind the loading card's bar, and checked against the saved checksum.
            if (save.ExpectedPath == SaveFile.LoadPath.ReplayDamaged)
            {
                if (log != null) log.Note("load_note", "text", slot + ": the file is damaged; replaying its orders");
                if (!StartReplay(save, SaveFile.LoadPath.ReplayDamaged)) { Refuse(save, DamagedMessage); return; }
                Notice?.Invoke("Loading...");
                return;
            }
            if (save.HasSnapshot)
            {
                restoring = save;
                restoreWait = 1;
                replaySlot = slot;
                Notice?.Invoke("Loading...");
                return;
            }
            if (!StartReplay(save, SaveFile.LoadPath.ReplayOldFormat)) { Refuse(save, SaveFile.OlderVersionMessage); return; }
            Notice?.Invoke("Loading...");
        }

        /// <summary>True while the replay under way stands in for a damaged file or a snapshot that could not be read.</summary>
        public bool IsReplayingForBrokenSnapshot { get { return replay != null && replayPath != SaveFile.LoadPath.ReplayOldFormat; } }
        /// <summary>Why the replay under way runs (None when none does): a damaged file, an unreadable snapshot or an old format.</summary>
        public SaveFile.LoadPath ReplayPath { get { return replay != null ? replayPath : SaveFile.LoadPath.None; } }
        SaveFile.LoadPath replayPath = SaveFile.LoadPath.ReplayOldFormat;

        /// <summary>The notices when a damaged save, or one whose match could not be read, is rebuilt from its orders or not.</summary>
        public const string RecoveredDamaged = "The save was damaged; it was rebuilt from its orders.";
        public const string RecoveredUnreadable = "The save's match could not be read; it was rebuilt from its orders.";
        public const string DamagedMessage = "This save is damaged (cut short or changed) and its orders no longer rebuild it, so it can't be continued.";

        // A load that did not go: the save says so (LoadedBy, LoadReason) and the player gets the message.
        void Refuse(SaveFile save, string message)
        {
            if (save != null)
            {
                save.LoadedBy = SaveFile.LoadPath.Refused;
                save.LoadReason = (save.LoadReason == null ? "" : save.LoadReason + "; ") + "refused: " + message;
            }
            if (log != null) log.Note("load_failed", "slot", replaySlot + ": " + message);
            Notice?.Invoke(message);
        }

        string RefusalFor(SaveFile.LoadPath path)
        {
            if (path == SaveFile.LoadPath.ReplayDamaged) return DamagedMessage;
            return path == SaveFile.LoadPath.ReplaySnapshotUnreadable ? SaveFile.UnreadableMessage : SaveFile.OlderVersionMessage;
        }

        // Starts replaying a save's commands from tick 0 over the next frames (ContinueLoad); false if it cannot start.
        bool StartReplay(SaveFile save, SaveFile.LoadPath path)
        {
            try
            {
                replay = new Replay(save, defs);
                replayLogFile = new MatchLogFile();
                replayLog = new MatchLog(replay.Session, replayLogFile.Add);
            }
            catch (Exception) { replay = null; replayLog = null; replayLogFile = null; return false; }
            replayPath = path;
            save.LoadedBy = path;
            save.LoadReason = path == SaveFile.LoadPath.ReplayDamaged ? "the file is damaged: replaying its orders"
                : path == SaveFile.LoadPath.ReplaySnapshotUnreadable ? "the snapshot could not be read: replaying its orders"
                : "an old-format save with no snapshot: replaying it";
            return true;
        }

        /// <summary>The notice when a load is called off.</summary>
        public const string LoadCancelled = "Load cancelled.";

        /// <summary>Calls off a load in progress (Esc on the loading card); the match shown before stays.</summary>
        public void CancelLoad()
        {
            if (!IsLoading) return;
            replay = null;
            restoring = null;
            if (replayLog != null) { replayLog.Detach(); replayLog = null; replayLogFile = null; }
            if (log != null) log.Note("load_cancelled", "slot", replaySlot);
            Notice?.Invoke(LoadCancelled);
        }

        void ContinueLoad()
        {
            var r = replay;
            float stop = Time.realtimeSinceStartup + ReplaySecondsPerFrame;
            try
            {
                while (!r.Advance(200) && Time.realtimeSinceStartup < stop) { }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Replaying " + replaySlot + " failed: " + e.Message);
                replay = null;
                Refuse(r.Save, RefusalFor(replayPath));
                return;
            }
            if (!r.Done) { Notice?.Invoke("Loading... " + Mathf.FloorToInt(r.Progress * 100f) + "%"); return; }
            replay = null;
            if (!r.Matches) { Refuse(r.Save, RefusalFor(replayPath)); return; }

            replayLog.Note("load", "slot", replaySlot + (r.Save.Extra("log") != null ? " (made in " + r.Save.Extra("log") + ")" : ""));
            replayLogFile.Open(MatchLogFile.NewPath(r.Save.Seed));
            UseSession(r.Session, replayLog, replayLogFile);
            replayLog = null; replayLogFile = null;
            Loaded(r.Save, replayPath == SaveFile.LoadPath.ReplayDamaged ? RecoveredDamaged
                : replayPath == SaveFile.LoadPath.ReplaySnapshotUnreadable ? RecoveredUnreadable : null);
        }

        // A save with its snapshot: the match as it stood, under today's rules (no replay).
        void FinishRestore()
        {
            var save = restoring;
            restoring = null;
            var notes = new System.Collections.Generic.List<string>();
            MatchSession session = null;
            string why = null;
            // The snapshot only: when it cannot be read, the save's commands are replayed from tick 0 over the next
            // frames behind the loading card's bar (as an old-format save is), never in one frozen frame.
            try { session = Snapshot.Restore(save, defs, notes); }
            catch (Exception e)
            {
                why = "the snapshot could not be read (" + e.GetType().Name + ": " + e.Message + ")";
                if (log != null) log.Note("load_note", "text", replaySlot + ": " + why + "; replaying its orders");
                if (!StartReplay(save, SaveFile.LoadPath.ReplaySnapshotUnreadable)) Refuse(save, SaveFile.UnreadableMessage);
                return;
            }
            // A snapshot cut short (a file that was not written out whole) reads as a fresh match with only its first
            // fields restored: the tick is the plainest sign. Such a save no longer loads.
            if (session.Match.State.Tick != save.Tick)
            {
                if (log != null) log.Note("load_note", "text", replaySlot + ": the snapshot came back at tick " + session.Match.State.Tick + ", saved at " + save.Tick);
                Refuse(save, SaveFile.UnreadableMessage);
                return;
            }

            var file = new MatchLogFile();
            var matchLog = new MatchLog(session, file.Add);
            matchLog.Note("load", "slot", replaySlot + (save.Extra("log") != null ? " (made in " + save.Extra("log") + ")" : ""));
            foreach (var n in notes)
            {
                matchLog.Note("load_note", "text", n);
                Debug.Log("Loading " + replaySlot + ": " + n);
            }
            file.Open(MatchLogFile.NewPath(save.Seed));
            UseSession(session, matchLog, file);
            save.LoadedBy = SaveFile.LoadPath.Snapshot;
            save.LoadReason = "loaded from the snapshot";
            Loaded(save, null);
        }

        // After a load: the save's speed and camera, then "Loaded".
        void Loaded(SaveFile save, string recovered)
        {
            Fast = save.Extra("fast") != null;
            if (int.TryParse(save.Extra("speed"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var speed)) DebugSpeed = Mathf.Clamp(speed, 1, 64);
            if (SaveSlots.IsAuto(replaySlot)) autosave = replaySlot;
            CampaignBattle.Resume(save); // campaign: a battle's save is that battle again
            if (CampaignBattle.Fighting == null) SkirmishSetup.Read(save, Session); // its fog and flags, and what Play again starts
            else SkirmishSetup.Last = null;
            FogOfWar.Read(save);
            GuideHud.Read(save);
            MatchStarted?.Invoke();
            var cam = FindAnyObjectByType<RtsCamera>();
            var parts = save.Extra("camera")?.Split(',');
            if (cam != null && parts != null && parts.Length == 3 && TryF(parts[0], out var x) && TryF(parts[1], out var z) && TryF(parts[2], out var h))
                cam.LookAt(new Vector3(x, 0f, z), h);
            // A save rebuilt from its orders says so: the player should know the file was not whole.
            Notice?.Invoke("Loaded: minute " + (int)(Match.State.Tick * TickSeconds / 60f) + (recovered != null ? ". " + recovered : ""));
        }

        static string F(float v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }
        static bool TryF(string s, out float v) { return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v); }

        /// <summary>DEBUG: runs this many ticks at once (views catch up next frame). For screenshots and playtests.</summary>
        public void DebugFastForward(int tickCount)
        {
            for (int i = 0; i < tickCount && Match.State.Winner == Winner.None; i++) StepOnce();
        }
    }
}
