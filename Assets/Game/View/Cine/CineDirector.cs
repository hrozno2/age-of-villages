using System;
using System.Text;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Cine
{
    /// <summary>
    /// Plays the scenes of cine.json. It takes the camera from the player (the RTS camera is switched off, so its keys
    /// do nothing meanwhile), runs the shots (eased camera moves and hard cuts, letterbox, cards, slow motion, the
    /// warm grade and vignette), and gives the camera back exactly where the player had it: after a short glide when
    /// a scene ends, at once when it is skipped (Esc, Space, Enter or a click). View only: the match's outcome never
    /// changes. In a single player match a scene may hold the match through <see cref="MatchRunner.Paused"/> and
    /// slow it with <c>Time.timeScale</c>, which the runner's tick clock follows, so slow motion only spaces the same
    /// ticks out in time; in a match shared with another machine (<see cref="SharedMatch"/>) it does neither.
    /// Costs nothing while no scene plays.
    ///
    /// Only the opening scene starts by itself (on a new match from the menu, by the Cinematics setting). Every
    /// other scene is optional: the match's moments (a hero kill, a tower, the Thunderbird, High noon's stand-off)
    /// come up as Watch cards (<see cref="CineAlertChips"/>) the player may click or ignore, and the end of the
    /// match is the end screen's Watch the showdown button. The campaign's leader card and territory scenes
    /// (<see cref="CineCampaign"/>) are started by the campaign screen. Attached by itself to the match scene's runner.
    /// </summary>
    [DefaultExecutionOrder(125)]
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class CineDirector : MonoBehaviour
    {
        public const int MaxShots = 48;

        public static CineDirector Current { get; private set; }

        // ---------------- attaching ----------------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Current = null;
            SharedMatch = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AfterFirstScene() { Attach(); }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // A scene cut off by a scene change never leaves the game in slow motion.
            if (Current == null || !Current.Playing) Time.timeScale = 1f;
            Attach();
        }

        /// <summary>Puts a director on the scene's match runner if it has none (no runner: nothing).</summary>
        public static CineDirector Attach()
        {
            var runner = FindAnyObjectByType<MatchRunner>();
            if (runner == null) return null;
            var d = runner.GetComponent<CineDirector>();
            if (d == null) d = runner.gameObject.AddComponent<CineDirector>();
            return d;
        }

        /// <summary>A director for a screen with no match (the campaign screen): one on its own object.</summary>
        public static CineDirector ForOverlay()
        {
            if (Current != null) return Current;
            var d = Attach();
            if (d != null) return d;
            var go = new GameObject("Cine director");
            return go.AddComponent<CineDirector>();
        }

        // ---------------- public state (tests) ----------------

        public bool Playing { get { return scene != null; } }
        public string PlayingId { get { return scene != null ? scene.id : null; } }
        /// <summary>The shot playing now, as an index into cine.json's list for the scene (-1 during the glide back).</summary>
        public int ShotNow { get { return scene != null && !returning && cur < count ? plan[cur] : -1; } }
        public int PlanLength { get { return count; } }
        public bool Returning { get { return returning; } }
        public float SceneTime { get; private set; }
        public string LastFinished { get; private set; }
        public bool LastSkipped { get; private set; }
        public int Finishes { get; private set; }
        /// <summary>Tests: a fixed number of seconds each frame advances a scene by (frame sequences).</summary>
        public float StepOverride;
        /// <summary>Bytes this director allocated in its frame work while scenes played (after each scene's first frames).</summary>
        public long AllocatedWhilePlaying { get; private set; }
        /// <summary>Bytes this director allocated in its last playing frame.</summary>
        public long AllocatedLastFrame { get; private set; }
        public CineOverlay Overlay { get { return overlay; } }
        public CineMoments Moments { get { return moments; } }
        public event Action<string, bool> Finished;

        // ---------------- parts ----------------

        MatchRunner runner;
        RtsCamera rts;
        Camera cam;
        UnitViews units;
        EndScreen endScreen;
        VisualElement hudRoot;
        CineOverlay overlay;
        CineGrade grade;
        CineMoments moments;
        CineReplay replay;
        BuildingViews buildings;
        CombatEffects effects;
        // A replay plays: the scene's heroA and heroB are the replay's two framed figures, and its pace is the shots'.
        bool replayOn;
        float replayRate = 1f, clearYaw;
        Sound? duelShot;
        // The showdown: a stand-in for the fallen hall, up again until the blow; null when no hall fell.
        BuildingView hallAgain;
        bool hallFell;
        // The showdown: the clip kept on the tick the match ended, who stood where, and the first card's words.
        bool ended, blowShown;
        int showSerial, showClip = -1, showSubject, showActor, showSide;
        Vector3 showHome;
        string showKicker = "", showTitle = "";

        /// <summary>True when the end of this match was recorded, so the showdown is a replay (else the staged ending).</summary>
        public bool HasShowdown { get { return replay != null && replay.Has(showClip, showSerial); } }

        /// <summary>The replays' recorder and player (null on a screen with no match).</summary>
        public CineReplay Replay { get { return replay; } }

        // ---------------- the scene playing ----------------

        CineSceneData scene;
        Action onDone;
        readonly int[] plan = new int[MaxShots];
        readonly float[] planDur = new float[MaxShots];
        readonly CineOverlay.Style[] planStyle = new CineOverlay.Style[MaxShots];
        readonly bool[] planCarries = new bool[MaxShots];
        readonly string[] kicker = new string[MaxShots], title = new string[MaxShots], sub = new string[MaxShots], stamp = new string[MaxShots];
        readonly string[][] typed = new string[MaxShots][];
        int count, cur, framesPlaying;
        float shotT, returnT, bars, flashT = -1f, shakeT = -1f, stampT = -1f;
        bool returning, overlayOnly, cardCarried;
        // Where a scene leaves the camera, the one rule: exactly where the player had it; or on the viewer's own town
        // (landHome) after the opening scene, and when a new or loaded match cut the scene short.
        bool landHome;

        struct Pose { public Vector3 Target; public float Dist, Pitch, Yaw, Fov, Lat; }
        Pose frozen, last;
        bool fromFrozen, haveLast;
        float yawFrom, yawTo, sepNow;
        Vector3 retPos; Quaternion retRot; float retFov;

        // What the scene is about.
        int ctxA = -1, ctxB = -1, ctxLoser = -1, ctxSeed;
        CineAlert ctxAlert;
        readonly Vector3[] trail = new Vector3[CineAlert.TrailCapacity];
        int trailCount;
        Vector3 ctxEvent, lastA, lastB;
        readonly System.Collections.Generic.List<string> tokenKeys = new System.Collections.Generic.List<string>();
        readonly System.Collections.Generic.List<string> tokenValues = new System.Collections.Generic.List<string>();

        // What is given back at the end.
        Vector3 savedPos, savedFocus; Quaternion savedRot; float savedFov, savedHeight, savedTimeScale = 1f;
        int savedMask;
        Atmosphere atmosphere;
        bool savedRtsEnabled, savedWatching, savedPaused, pausedByMe, menuWasOpen, ducked, hudHidden, timeTaken;

        // Triggers.
        bool introPending; int introWait;
        Match seenMatch;

        /// <summary>The LAN lane (and tests): true while the match is shared with another machine. A scene then never
        /// holds the match and never slows time (the tick clock follows the time scale): it only moves the camera and
        /// draws over the live match. Unset, the runner's own <c>Lan</c> flag is read.</summary>
        public static Func<bool> SharedMatch;
        bool shared;

        bool IsShared()
        {
            if (SharedMatch != null) return SharedMatch();
            return runner != null && runner.Lan;
        }

        void Awake()
        {
            Current = this;
            runner = GetComponent<MatchRunner>();
            if (runner != null)
            {
                moments = new CineMoments(runner);
                moments.Raised += OnMoment;
                replay = new CineReplay(transform);
                units = runner.GetComponent<UnitViews>();
                buildings = runner.GetComponent<BuildingViews>();
                effects = runner.GetComponent<CombatEffects>();
            }
        }

        void OnEnable()
        {
            if (runner == null) return;
            runner.MatchStarted += OnMatchStarted;
            runner.Ticked += OnTicked;
            // Attached after the runner's Start (a scene opened in the editor): a match that is already on.
            if (runner.Match != null && seenMatch == null) OnMatchStarted();
        }

        void OnDisable()
        {
            if (Playing) Finish(true);
            if (runner == null) return;
            runner.MatchStarted -= OnMatchStarted;
            runner.Ticked -= OnTicked;
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (moments != null) { moments.Raised -= OnMoment; moments.Release(); }
            if (replay != null) replay.Destroy();
            if (overlay != null) overlay.Destroy();
            if (grade != null) grade.Destroy();
        }

        void OnMatchStarted()
        {
            // The place the player had belongs to the match before.
            if (Playing) { landHome = true; Finish(true); }
            var m = runner.Match;
            if (replay != null && m != seenMatch)
            {
                replay.Reset();
                showSerial = 0; showClip = -1; hallFell = false;
                // A loaded match that is already over has no recording of its end.
                ended = m != null && m.State.Winner != Winner.None;
            }
            // The same match again (this director attached itself before the runner's Start): only a load to come
            // can call the intro off.
            if (m == seenMatch)
            {
                if (MatchLaunch.PendingLoad != null || runner.IsLoading) introPending = false;
                return;
            }
            seenMatch = m;
            bool fresh = m != null && m.State.Tick == 0 && !runner.IsLoading && MatchLaunch.PendingLoad == null;
            introPending = fresh && CineSettings.Auto && !MatchLaunch.Tutorial && !MatchLaunch.Guided; // the guided match starts at once: nothing to just watch
            introWait = 2;
        }

        // Nothing but the opening scene starts by itself: the match's moments are only recorded here, and the Watch
        // cards (CineAlertChips) and the end screen's button offer them.
        void OnTicked()
        {
            if (runner.Match == null) return;
            // The tick goes into the replay ring first, so a moment found in it keeps a clip that ends on it.
            if (replay != null) replay.Record(runner.Match.State, units, buildings);
            if (moments != null) moments.Tick();
            if (runner.Match.State.Winner == Winner.None) ended = false;
            else if (!ended) { ended = true; KeepShowdown(runner.Match); }
        }

        // The tick the match ended on: the last seconds at the deciding place are kept for the end screen's button.
        // The hall fell: the falling hall and the winner's hero nearest it (the replay finds one of that side when
        // no hero is near). No hall fell (sundown, a resignation): the two closest opposing heroes.
        void KeepShowdown(Match m)
        {
            if (replay == null) return;
            var s = m.State;
            var text = CineData.File.text;
            int me = runner.HumanPlayer;
            bool draw = s.Winner == Winner.Draw;
            int winner = draw ? Sides.Rival(s, me) : s.Winner == Winner.Player0 ? 0 : 1;
            int loser = 1 - winner;
            bool sundown = (s.Lane != null && s.Lane.Sundown) || s.Mission.End != MissionEnd.None; // a campaign goal: no hall fell
            bool resigned = s.Players.Length > 1 && (s.Players[0].Resigned || s.Players[1].Resigned);
            Vector3 focus;
            showSubject = showActor = 0;
            hallFell = !sundown && !resigned;
            if (hallFell)
            {
                focus = Hall(s, loser);
                showSide = winner;
                showHome = Hall(s, winner);
                showKicker = text.showdownKicker;
                showTitle = text.showdownHallAlone;
                long best = (long)CineReplay.ClipRadius * Geo.Tile; best *= best;
                var hallAt = s.Map.TownHalls[loser];
                var centre = new Vec2i(hallAt.X * Geo.Tile + Geo.Tile * 3 / 2, hallAt.Y * Geo.Tile + Geo.Tile * 3 / 2);
                for (int i = 0; i < s.Heroes.Length; i++)
                {
                    if (s.Heroes[i].Owner != winner) continue;
                    var u = HeroSystem.HeroUnit(s, s.Heroes[i]);
                    if (u == null) continue;
                    long d2 = Geo.DistSq(u.Pos, centre);
                    if (d2 >= best) continue;
                    best = d2;
                    showActor = u.Id;
                    showTitle = text.showdownHall.Replace("{hero}", MatchEvents.HeroName(m.Defs, s.Heroes[i].Def));
                }
            }
            else if (NearestPair(s, out int a, out int b, out _))
            {
                var ua = HeroSystem.HeroUnit(s, s.Heroes[a]);
                var ub = HeroSystem.HeroUnit(s, s.Heroes[b]);
                // The winner's hero is the one who does it; the other the one it happens to.
                bool mine = winner == me;
                showActor = (mine ? ua : ub).Id;
                showSubject = (mine ? ub : ua).Id;
                showSide = winner;
                showHome = Hall(s, winner);
                focus = (WorldSpace.FromMilli(ua.Pos) + WorldSpace.FromMilli(ub.Pos)) * 0.5f;
                showKicker = text.showdownKickerPair;
                showTitle = text.showdownPair.Replace("{heroA}", MatchEvents.HeroName(m.Defs, s.Heroes[mine ? a : b].Def))
                    .Replace("{heroB}", MatchEvents.HeroName(m.Defs, s.Heroes[mine ? b : a].Def));
            }
            else { showSerial = 0; showClip = -1; return; }
            showSerial = replay.Keep(focus, true, out showClip);
        }

        // A moment with something to show again keeps the last seconds around its place (a finished building, a
        // signature and High noon have no fight to replay: they keep their staged scenes).
        void OnMoment(CineAlert a)
        {
            if (replay == null || a == null) return;
            switch (a.Kind)
            {
                case "building": case "signature": case "noon": return;
                case CineMoments.MapEventKind: return; // map events round: its own short scene, at the place
            }
            a.ClipSerial = replay.Keep(a.At, false, out a.Clip);
        }

        /// <summary>The closest living pair of a human hero and an enemy hero (indices into the match's heroes).</summary>
        public bool NearestPair(MatchState s, out int a, out int b, out float tiles)
        {
            a = b = -1; tiles = float.MaxValue;
            if (runner == null) return false;
            int me = runner.HumanPlayer;
            long best = long.MaxValue;
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                if (s.Heroes[i].Owner != me) continue;
                var ui = HeroSystem.HeroUnit(s, s.Heroes[i]);
                if (ui == null) continue;
                for (int j = 0; j < s.Heroes.Length; j++)
                {
                    if (HudArt.Friend(s.Heroes[j].Owner, me)) continue;
                    var uj = HeroSystem.HeroUnit(s, s.Heroes[j]);
                    if (uj == null) continue;
                    long dx = ui.Pos.X - uj.Pos.X, dy = ui.Pos.Y - uj.Pos.Y;
                    long d2 = dx * dx + dy * dy;
                    if (d2 < best) { best = d2; a = i; b = j; }
                }
            }
            if (a < 0) return false;
            tiles = Mathf.Sqrt(best) / Geo.Tile;
            return true;
        }

        // ---------------- starting scenes ----------------

        public bool PlayIntro()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return false;
            BeginTokens(runner.Seed);
            MatchTokens(m);
            var heroes = new StringBuilder();
            var s = m.State;
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                if (s.Heroes[i].Owner != runner.HumanPlayer) continue;
                if (heroes.Length > 0) heroes.Append("  ·  ");
                heroes.Append(HudArt.ShortName(MatchEvents.HeroName(m.Defs, s.Heroes[i].Def)));
            }
            Token("heroes", heroes.ToString());
            return Play("intro", null);
        }

        /// <summary>
        /// High noon's stand-off, a scene that never happened: stand-ins of the two heroes face each other on an open stretch
        /// of trail and one falls, the lower level (the enemy's when they are level). The match waits as in a replay, and the
        /// last card says that both still stand in it.
        /// </summary>
        public bool PlayDuel(int heroA, int heroB)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || Playing || replay == null || units == null || heroA < 0 || heroB < 0 || heroA >= m.State.Heroes.Length || heroB >= m.State.Heroes.Length) return false;
            var s = m.State;
            if (s.Heroes[heroB].Level > s.Heroes[heroA].Level) (heroA, heroB) = (heroB, heroA);
            var a = HeroSystem.HeroUnit(s, s.Heroes[heroA]);
            var b = HeroSystem.HeroUnit(s, s.Heroes[heroB]);
            if (a == null || b == null || !units.TryGetAny(a.Id, out var va) || !units.TryGetAny(b.Id, out var vb)) return false;
            var at = CineStage.OpenTrail(s, (WorldSpace.FromMilli(a.Pos) + WorldSpace.FromMilli(b.Pos)) * 0.5f, out var way);
            int serial = replay.Stage(va, vb, at, way, out int clip);
            if (!replay.Begin(clip, serial, b.Id, a.Id, a.Owner, false, at - way, effects)) return false;
            replay.Dress(va, vb);
            var text = CineData.File.text;
            BeginTokens(runner.Seed * 31 + s.Tick / 600 + heroA * 7 + heroB * 13);
            MatchTokens(m);
            Token("heroA", MatchEvents.HeroName(m.Defs, s.Heroes[heroA].Def));
            Token("heroB", MatchEvents.HeroName(m.Defs, s.Heroes[heroB].Def));
            Token("sideA", SideName(m, a.Owner));
            Token("sideB", SideName(m, b.Owner));
            Token("duelKicker", text.duelKicker);
            Token("duelTitle", text.duelTitle);
            Token("duelEnd", text.duelEnd.Replace("{heroA}", MatchEvents.HeroName(m.Defs, s.Heroes[heroA].Def)));
            var audio = runner.GetComponent<MatchAudio>();
            duelShot = audio != null && audio.Events != null ? audio.Events.WeaponOf(UnitStats.Of(s, m.Defs, a), RaceSystem.Def(s, m.Defs, a.Owner)?.id == "orc") : null;
            return StartReplay("duel");
        }

        public bool PlayAlert(CineAlert a)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || a == null || Playing) return false;
            // High noon's card: the stand-off of the nearest opposing pair (the staged duel), when there is a pair.
            if (a.Kind == "noon" && NearestPair(m.State, out int pa, out int pb, out _) && PlayDuel(pa, pb)) return true;
            // Map events round: a map event's card plays its short scene at the place.
            if (a.Kind == CineMoments.MapEventKind) return PlayMapEvent(a.Hero, a.Title, a.Meaning, a.At);
            // What happened, played again from the clip kept for it; the staged scene when there is none.
            if (PlayReplay(a)) return true;
            BeginTokens(a.Serial * 977 + runner.Seed);
            MatchTokens(m);
            ctxAlert = a;
            ctxEvent = a.At;
            trailCount = Mathf.Min(a.TrailCount, trail.Length);
            Array.Copy(a.Trail, trail, trailCount);
            Token("title", a.Title);
            Token("meaning", a.Meaning);
            int ago = Mathf.Max(0, (m.State.Tick - a.Tick) / 10);
            var text = CineData.File.text;
            Token("ago", ago < 3 ? text.justNow : text.ago.Replace("{n}", ago.ToString()));
            return Play("alert", null);
        }

        /// <summary>
        /// Map events round: the short scene of a map event (cine.json "mapEvent"): the camera goes to the place under a
        /// title card and comes back. It never holds the match. False while another scene plays.
        /// </summary>
        public bool PlayMapEvent(string kicker, string title, string line, Vector3 at)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || Playing) return false;
            BeginTokens(runner.Seed * 131 + m.State.Tick);
            MatchTokens(m);
            ctxEvent = at;
            Token("eventKicker", kicker);
            Token("eventTitle", title);
            Token("eventLine", line);
            return Play("mapEvent", null);
        }

        public bool PlayOutro()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || m.State.Winner == Winner.None) return false;
            if (Playing) Finish(true);
            BeginTokens(runner.Seed);
            MatchTokens(m);
            ResultTokens(m);
            var hall = Hall(m.State, ctxLoser);
            clearYaw = CineStage.ClearYaw(m.State, m.Defs, hall, Hall(m.State, 1 - ctxLoser));
            if (hallFell && buildings != null) buildings.StandInHall(ctxLoser).Collapse(effects); // long rubble by now: it falls once more
            return Play("outro", null);
        }

        /// <summary>
        /// A moment's replay: the clip kept for it is played back by stand-in figures (the live ones are hidden), the
        /// camera frames the one who did it (heroA) and the one it happened to (heroB) with cine.json's "replay"
        /// shots, and the blow comes in that scene's slow shot. A single player match is held meanwhile; a shared
        /// match goes on underneath, unheld and at its own speed (the replay's slow motion is then only the clip's
        /// frames spaced out). False if the clip is gone or has nobody in it.
        /// </summary>
        public bool PlayReplay(CineAlert a)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || a == null || replay == null || Playing) return false;
            bool fallen = a.Kind == "firstblood" || a.Kind == "streak" || a.Kind == "boss";
            int side = a.Side;
            var home = side >= 0 ? Hall(m.State, side) : a.At + Vector3.back;
            if (!replay.Begin(a.Clip, a.ClipSerial, a.SubjectUnit, a.ActorUnit, side, fallen, home, effects)) return false;
            BeginTokens(a.Serial * 977 + runner.Seed);
            MatchTokens(m);
            ctxAlert = a;
            ctxEvent = a.At;
            Token("title", a.Title);
            Token("meaning", a.Meaning);
            Token("hero", string.IsNullOrEmpty(a.Hero) ? a.Chip : a.Hero);
            int ago = Mathf.Max(0, (m.State.Tick - a.Tick) / 10);
            var text = CineData.File.text;
            Token("ago", ago < 3 ? text.justNow : text.ago.Replace("{n}", ago.ToString()));
            return StartReplay("replay");
        }

        // Plays a replay scene over the clip the replay has begun: the scene's shots are timed first, then the clip
        // is started so its moment falls just before the end of the scene's last slow shot, and the first shot is
        // set up again from where the figures stand then.
        bool StartReplay(string sceneId)
        {
            replayOn = true;
            blowShown = false;
            int loser = ctxLoser;
            ctxA = 0; ctxB = 1;
            ctxLoser = loser;
            if (!Play(sceneId, null)) { replayOn = false; replay.End(); return false; }
            int slowShot = -1;
            for (int i = 0; i < count; i++) if (scene.shots[plan[i]].slow < 0.9f && !scene.shots[plan[i]].hold) slowShot = i;
            if (slowShot < 0) slowShot = count - 1;
            float lead = 0f;
            for (int i = 0; i <= slowShot; i++) lead += planDur[i] * Rate(scene.shots[plan[i]]);
            replay.Start(Mathf.Max(0f, lead - 0.25f));
            clearYaw = CineStage.ClearYaw(runner.Match.State, runner.Match.Defs, replay.PosB, replay.PosA);
            replayRate = Rate(scene.shots[plan[0]]);
            StartShot(0);
            Evaluate(0f);
            return true;
        }

        // How fast a replay's clip runs during a shot: the shot's slow motion; not at all in a held beat.
        static float Rate(CineShot sh) { return sh.hold ? 0f : Mathf.Clamp(sh.slow, 0.05f, 1f); }

        /// <summary>The end screen's Watch the showdown button: how the match ended, then the end screen again.
        /// It is the showdown replay when the match's end was recorded: the two it came down to in a wide two-shot (the
        /// hero and the falling hall, or the two closest opposing heroes), a held beat, the deciding blow in slow
        /// motion with a flash, then the result. Else the staged ending (a loaded match that was already over).</summary>
        public bool PlayShowdown()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || m.State.Winner == Winner.None) return false;
            if (Playing) Finish(true);
            if (!HasShowdown || !replay.Begin(showClip, showSerial, showSubject, showActor, showSide, false, showHome, effects)) return PlayOutro();
            BeginTokens(runner.Seed);
            MatchTokens(m);
            ResultTokens(m);
            Token("showKicker", showKicker);
            Token("showTitle", showTitle);
            if (hallFell && buildings != null) hallAgain = buildings.StandInHall(ctxLoser);
            return StartReplay("showdown") || PlayOutro();
        }

        void ResultTokens(Match m)
        {
            var s = m.State;
            var text = CineData.File.text;
            int me = runner.HumanPlayer;
            bool draw = s.Winner == Winner.Draw;
            bool won = Sides.Won(s, me);
            ctxLoser = draw ? me : won ? Sides.Rival(s, me) : me;
            bool sundown = s.Lane != null && s.Lane.Sundown;
            bool resigned = s.Players.Length > 1 && (s.Players[0].Resigned || s.Players[1].Resigned);
            Token("result", draw ? text.draw : won ? text.victory : text.defeat);
            Token("resultLine", CampaignGoal.EndLine(s, me) ?? (draw ? text.drawLine : resigned ? text.resignLine
                : sundown ? (won ? text.sundownVictoryLine : text.sundownDefeatLine)
                : won ? text.victoryLine : text.defeatLine));
        }

        /// <summary>The campaign's leader card: the faction's leader, title and a quote of the kind (greet, war, ...).</summary>
        public bool PlayLeader(string factionId, string quoteKind, int seed, Action done)
        {
            var f = CineText.FactionOf(factionId);
            BeginTokens(seed);
            Token("factionName", f.Name);
            Token("leader", f.Leader);
            Token("leaderTitle", f.Title);
            Token("quote", "“" + CineText.Quote(factionId, quoteKind, seed) + "”");
            var art = overlayArt(CineOverlay.Style.Leader);
            if (art != null) { art.InkColor = f.Ink; art.PaperColor = f.Paper; art.Variant = VariantOf(f.Id); }
            return Play("leader", done);
        }

        /// <summary>The campaign's territory taken scene: the territory's plate filled in the taker's ink, stamped.</summary>
        public bool PlayTerritory(string territoryId, string factionId, Action done)
        {
            var f = CineText.FactionOf(factionId);
            int seed = territoryId != null ? territoryId.GetHashCode() : 0;
            BeginTokens(seed);
            Token("factionName", f.Name);
            Token("territory", CineText.TerritoryName(territoryId));
            Token("territoryBlurb", CineText.TerritoryBlurb(territoryId));
            var art = overlayArt(CineOverlay.Style.Territory);
            if (art != null) { art.InkColor = f.Ink; art.PaperColor = f.Paper; art.Seed = seed; }
            return Play("territory", done);
        }

        static int VariantOf(string faction)
        {
            switch (faction) { case "saints": return 1; case "kin": return 2; case "dominion": return 3; default: return 0; }
        }

        Painted overlayArt(CineOverlay.Style s)
        {
            EnsureOverlay();
            var c = overlay.Get(s);
            return c != null ? c.Art : null;
        }

        string SideName(Match m, int player)
        {
            var text = CineData.File.text;
            string n = CineText.SideName != null ? CineText.SideName(player) : null;
            if (string.IsNullOrEmpty(n))
            {
                var comp = TeamComps.CompOf(m.State, m.Defs, player);
                if (comp != null && !string.IsNullOrEmpty(comp.name) && comp.id != TeamComps.Classic) n = comp.name.StartsWith("The ") ? comp.name : "The " + comp.name;
            }
            if (string.IsNullOrEmpty(n)) n = player == runner.HumanPlayer ? text.ownFallback : text.enemyFallback;
            return n;
        }

        void BeginTokens(int seed)
        {
            tokenKeys.Clear(); tokenValues.Clear();
            ctxSeed = seed;
            ctxA = ctxB = ctxLoser = -1;
            ctxAlert = null;
            trailCount = 0;
        }

        void MatchTokens(Match m)
        {
            var text = CineData.File.text;
            int me = runner.HumanPlayer;
            Token("own", SideName(m, me));
            Token("enemy", SideName(m, Sides.Rival(m.State, me)));
            var info = MapCatalog.Info(MapTerrainView.LayoutOf(m.State.Map)); // Badlands and the old test maps have none
            Token("map", info != null ? info.Name : m.State.Map.Layout == MapLayout.Badlands ? text.mapName : text.mapNameOld);
            string goal = CampaignBattle.Fighting != null ? CampaignGoal.Goal(CampaignBattle.Fighting) : "";
            Token("objective", goal.Length > 0 ? goal : text.objective);
            Token("objectiveSub", goal.Length > 0 ? "" : text.objectiveSub);
        }

        void Token(string key, string value) { tokenKeys.Add(key); tokenValues.Add(value ?? ""); }

        string Fill(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf('{') < 0) return s ?? "";
            var sb = new StringBuilder(s);
            for (int i = 0; i < tokenKeys.Count; i++) sb.Replace("{" + tokenKeys[i] + "}", tokenValues[i]);
            return sb.ToString();
        }

        // ---------------- playing ----------------

        /// <summary>Plays a scene of cine.json by id (tokens set by the Play... methods). False if it has no shots.</summary>
        public bool Play(string id, Action done)
        {
            var data = CineData.File.Scene(id);
            if (data == null || data.shots == null || data.shots.Count == 0) return false;
            if (Playing) Finish(true);
            landHome = id == "intro" && runner != null;
            bool shorter = CineSettings.Current == CineSettings.Mode.Short;
            var set = CineData.File.settings;
            count = 0;
            for (int i = 0; i < data.shots.Count && count < MaxShots; i++)
            {
                var sh = data.shots[i];
                if (shorter && sh.@long) continue;
                if (!string.IsNullOrEmpty(sh.pick) && !Picked(data, i)) continue;
                plan[count] = i;
                planDur[count] = Mathf.Max(0.05f, sh.dur * (shorter ? set.shortScale : 1f));
                planStyle[count] = StyleOf(sh.card);
                kicker[count] = Fill(sh.card.kicker).ToUpperInvariant();
                title[count] = Fill(sh.card.title);
                if (planStyle[count] == CineOverlay.Style.Title || planStyle[count] == CineOverlay.Style.Clock || planStyle[count] == CineOverlay.Style.Name
                    || planStyle[count] == CineOverlay.Style.Territory)
                    title[count] = title[count].ToUpperInvariant();
                sub[count] = Fill(sh.card.sub);
                stamp[count] = Fill(sh.card.stamp).ToUpperInvariant();
                typed[count] = Prefixes(Fill(sh.card.quote));
                count++;
            }
            if (count == 0) return false;
            // A card carried on from the shot before (same style and words) does not fade out and back in.
            for (int i = 0; i < count; i++)
                planCarries[i] = i > 0 && planStyle[i] != CineOverlay.Style.None && planStyle[i] == planStyle[i - 1] && title[i] == title[i - 1];
            scene = data;
            onDone = done;
            overlayOnly = !string.IsNullOrEmpty(data.overlay);
            SceneTime = 0f;
            framesPlaying = 0;
            returning = false;
            haveLast = false;
            bars = 0f;
            flashT = shakeT = stampT = -1f;
            TakeOver();
            StartShot(0);
            Evaluate(0f);
            return true;
        }

        bool Picked(CineSceneData data, int index)
        {
            string group = data.shots[index].pick;
            int n = 0, k = 0;
            for (int i = 0; i < data.shots.Count; i++)
            {
                if (data.shots[i].pick != group) continue;
                if (i == index) k = n;
                n++;
            }
            uint h = (uint)ctxSeed * 2654435761u ^ (uint)group.GetHashCode();
            h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
            return n <= 1 || (int)(h % (uint)n) == k;
        }

        string[] Prefixes(string q)
        {
            if (string.IsNullOrEmpty(q)) return null;
            var p = new string[q.Length + 1];
            for (int i = 0; i <= q.Length; i++) p[i] = q.Substring(0, i);
            return p;
        }

        static CineOverlay.Style StyleOf(CineCard c)
        {
            if (c == null || c.Empty) return CineOverlay.Style.None;
            switch (c.style)
            {
                case "title": return CineOverlay.Style.Title;
                case "lower": return CineOverlay.Style.Lower;
                case "name": return CineOverlay.Style.Name;
                case "line": return CineOverlay.Style.Line;
                case "clock": return CineOverlay.Style.Clock;
                case "leader": return CineOverlay.Style.Leader;
                case "territory": return CineOverlay.Style.Territory;
                default: return CineOverlay.Style.None;
            }
        }

        void EnsureOverlay()
        {
            if (overlay == null) overlay = new CineOverlay(transform);
        }

        void TakeOver()
        {
            EnsureOverlay();
            overlay.Show(CineData.File.text.skipHint);
            if (overlayOnly) return;
            if (rts == null) rts = FindAnyObjectByType<RtsCamera>();
            cam = rts != null ? rts.GetComponent<Camera>() : null;
            if (cam == null) cam = Camera.main;
            if (units == null && runner != null) units = runner.GetComponent<UnitViews>();
            if (replayOn && units != null) units.Hidden = true;
            if (endScreen == null) endScreen = FindAnyObjectByType<EndScreen>();
            // The opening scene: the camera is put on the viewer's town first, so what is remembered is the home view
            // whatever the camera did in the frames before the scene (a pan during the load hitch, a parked view).
            if (landHome && rts != null) { rts.SetWatching(false); rts.FocusOnHome(); }
            if (cam != null)
            {
                savedPos = cam.transform.position; savedRot = cam.transform.rotation; savedFov = cam.fieldOfView;
                savedMask = cam.cullingMask;
                cam.cullingMask &= ~(1 << MarkNeeds.Layer); // no bars, plates or rings in a scene
                if (grade == null) grade = new CineGrade(transform, CineData.File.look);
            }
            if (rts != null)
            {
                savedRtsEnabled = rts.enabled; savedFocus = rts.Focus; savedHeight = rts.Height; savedWatching = rts.Watching;
                rts.enabled = false;
            }
            shared = IsShared();
            savedTimeScale = Time.timeScale;
            timeTaken = true;
            savedPaused = runner != null && runner.Paused;
            pausedByMe = false;
            menuWasOpen = endScreen != null && endScreen.MenuOpen;
            var hud = FindAnyObjectByType<HudController>();
            var doc = hud != null ? hud.GetComponent<UIDocument>() : null;
            hudRoot = doc != null ? doc.rootVisualElement : null;
            if (hudRoot != null) { hudRoot.style.visibility = Visibility.Hidden; hudHidden = true; }
            HoverCard.Hide();
        }

        void StartShot(int i)
        {
            cur = i;
            shotT = 0f;
            var sh = scene.shots[plan[i]];
            if (!overlayOnly)
            {
                sepNow = Separation();
                yawFrom = BaseYaw(sh.from.yawMode) + sh.from.yaw;
                yawTo = BaseYaw(sh.to.yawMode) + sh.to.yaw;
                if (atmosphere == null) atmosphere = FindAnyObjectByType<Atmosphere>();
                if (atmosphere != null) atmosphere.TurnSun(sh.sun != 0f ? yawTo + sh.sun : float.NaN);
                fromFrozen = !sh.cut && i > 0 && haveLast;
                if (fromFrozen) frozen = last;
                if (sh.cut || i == 0) SetScale(sh.slow, true);
            }
            var style = planStyle[i];
            var card = overlay.SetCard(style);
            cardCarried = planCarries[i];
            if (card != null)
            {
                CineOverlay.SetText(card.Kicker, kicker[i]);
                CineOverlay.SetText(card.Title, title[i]);
                CineOverlay.SetText(card.Sub, sub[i]);
                if (card.Quote != null) CineOverlay.SetText(card.Quote, typed[i] != null ? typed[i][0] : "");
                // The quote keeps its room while it waits to be typed, so the card does not jump when it starts.
                if (card.Quote != null) card.Quote.style.display = DisplayStyle.Flex;
                if (card.Stamp != null)
                {
                    CineOverlay.SetText(card.Stamp, stamp[i]);
                    stampT = string.IsNullOrEmpty(stamp[i]) ? -1f : 0f;
                }
                if (!cardCarried) overlay.CardIn(0f, 14f);
            }
            switch (sh.fx)
            {
                case "bell": if (AudioEngine.Instance != null && !AudioEngine.Instance.InSilence) Sfx.Play(Sound.HighNoonBell); break; // not while the match's own toll
                case "flash": flashT = 0f; break;
                case "shake": shakeT = 0f; break;
                case "silence":
                    if (!ducked) { AudioListener.volume *= 0.2f; ducked = true; }
                    break;
            }
            if (sh.fx != "silence" && ducked) { GameSettings.ApplyVolume(); ducked = false; }
            ApplyHold(sh);
        }

        void ApplyHold(CineShot sh)
        {
            if (runner == null || runner.Match == null || overlayOnly || shared) return;
            if (runner.Match.State.Winner != Winner.None) return;
            bool hold = sh.hold || (scene.pause && !sh.run);
            // A replay shows the past: after the match is over there is nothing to hold (checked above), and before
            // it the whole replay holds a single player match, its held beat included.
            if (hold)
            {
                if (!runner.Paused) { runner.Paused = true; pausedByMe = true; }
            }
            else ReleasePause();
        }

        void ReleasePause()
        {
            if (runner == null || !pausedByMe) return;
            pausedByMe = false;
            if (runner.Match != null && runner.Match.State.Winner != Winner.None) return;
            if (endScreen != null && endScreen.MenuOpen) return;
            runner.Paused = savedPaused;
        }

        void SetScale(float slow, bool now)
        {
            if (runner == null || overlayOnly || shared) return;
            float target = Mathf.Clamp(slow, 0.05f, 1f) * savedTimeScale;
            Time.timeScale = now ? target : Mathf.Lerp(Time.timeScale, target, 1f - Mathf.Exp(-Dt * 5f));
        }

        float Dt { get { return StepOverride > 0f ? StepOverride : Time.unscaledDeltaTime; } }

        /// <summary>Ends the scene now and gives everything back (Esc does this at once; Space, Enter or a click
        /// after the scene's first half second, so the click that started it is not also the click that ends it).</summary>
        public void Skip() { if (Playing) Finish(true); }

        bool SkipPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) return true;
            if (SceneTime < 0.5f) return false;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) return true;
            var mouse = Mouse.current;
            return mouse != null && mouse.leftButton.wasPressedThisFrame;
        }

        void LateUpdate()
        {
            if (!Playing)
            {
                if (introPending && --introWait <= 0)
                {
                    introPending = false;
                    if (CineSettings.Auto && !LanGame.Playing) PlayIntro(); // a LAN match starts for everyone at once
                }
                return;
            }
            long a0 = GC.GetAllocatedBytesForCurrentThread();
            framesPlaying++;
            if (framesPlaying > 1 && SkipPressed()) { Finish(true); return; }
            float dt = Mathf.Min(Dt, 0.25f);
            if (StepOverride > 0f) dt = StepOverride;
            SceneTime += dt;
            if (!returning)
            {
                shotT += dt;
                while (!returning && shotT >= planDur[cur])
                {
                    float over = shotT - planDur[cur];
                    // The pose the shot ended on, for a blend into the next.
                    Evaluate(planDur[cur]);
                    if (cur + 1 >= count) { BeginReturn(); break; }
                    StartShot(cur + 1);
                    shotT = over;
                }
            }
            if (replayOn && replay != null)
            {
                // The clip's pace eases to the shot's (at once on a cut); it runs on at full speed under the glide back.
                float want = returning ? 1f : Rate(scene.shots[plan[cur]]);
                replayRate = !returning && scene.shots[plan[cur]].cut ? want : Mathf.MoveTowards(replayRate, want, dt * 4f);
                replay.Advance(dt, replayRate, shared ? dt * replayRate : Time.deltaTime);
                // The showdown's deciding blow: a flash, a shake and the hall's fall on the frame it lands. The stand-off's: the shot.
                if (!blowShown && !returning && replay.FrameNow >= replay.MomentFrame)
                {
                    blowShown = true;
                    if (scene.id == "showdown") { flashT = 0f; shakeT = 0f; if (hallAgain != null) hallAgain.Collapse(effects); }
                    if (scene.id == "duel" && duelShot.HasValue) Sfx.Play(duelShot.Value);
                }
            }
            if (returning)
            {
                returnT += dt;
                float ret = overlayOnly ? CineData.File.settings.barsOutSeconds : CineData.File.settings.returnSeconds;
                float u = Mathf.Clamp01(returnT / Mathf.Max(0.01f, ret));
                GlideBack(u);
                if (u >= 1f) { Finish(false); return; }
            }
            else Evaluate(shotT);
            Frame(dt);
            AllocatedLastFrame = GC.GetAllocatedBytesForCurrentThread() - a0;
            if (framesPlaying > 2) AllocatedWhilePlaying += AllocatedLastFrame;
        }

        // The replay's stand-ins go back to their pool and the live figures show again.
        void EndReplay()
        {
            if (!replayOn) return;
            replayOn = false;
            if (replay != null) replay.End();
            if (hallAgain != null && !hallAgain.Fallen) hallAgain.Collapse(effects); // cut short: it still ends as rubble
            hallAgain = null;
            if (units != null) units.Hidden = false;
        }

        void BeginReturn()
        {
            returning = true;
            returnT = 0f;
            overlay.SetCard(CineOverlay.Style.None);
            // A replay is over when its last shot is: the glide back is over the live match again.
            EndReplay();
            HomeNow();
            if (cam != null) { retPos = cam.transform.position; retRot = cam.transform.rotation; retFov = cam.fieldOfView; }
            if (ducked) { GameSettings.ApplyVolume(); ducked = false; }
            SetScale(1f, true);
            ReleasePause();
        }

        // The opening scene's landing place, worked out again when it is needed: the viewer's side and the map as
        // they are now (a restart or a load during the scene, a side set after the match began).
        void HomeNow()
        {
            if (!landHome || overlayOnly || rts == null || !rts.HomeFocus(out var focus)) return;
            savedFocus = focus;
            savedHeight = RtsCamera.HomeHeight;
            savedWatching = false;
            rts.PoseFor(savedFocus, savedHeight, out savedPos, out savedRot);
        }

        void GlideBack(float u)
        {
            float e = Ease("inout", u);
            if (cam != null)
                cam.transform.SetPositionAndRotation(Vector3.Lerp(retPos, savedPos, e), Quaternion.Slerp(retRot, savedRot, e));
            if (cam != null) cam.fieldOfView = Mathf.Lerp(retFov, savedFov, e);
            if (grade != null) grade.Set(1f - e);
        }

        // Bars, cards, flash and the time scale, once a frame.
        void Frame(float dt)
        {
            var set = CineData.File.settings;
            float want = returning || overlayOnly ? 0f : scene.shots[plan[cur]].letterbox;
            float rate = want > bars ? 1f / Mathf.Max(0.01f, set.barsInSeconds) : 1f / Mathf.Max(0.01f, set.barsOutSeconds);
            bars = Mathf.MoveTowards(bars, want, dt * rate);
            overlay.Bars(Ease("inout", bars), set.letterbox);
            if (overlayOnly)
            {
                float a = Mathf.Clamp01(SceneTime / 0.4f) * (returning ? 1f - Mathf.Clamp01(returnT / Mathf.Max(0.01f, set.barsOutSeconds)) : 1f);
                overlay.Backdrop(a);
            }
            else if (!returning && grade != null) grade.Set(Mathf.Clamp01(SceneTime / 0.5f));
            if (flashT >= 0f)
            {
                flashT += dt;
                overlay.Flash(0.85f * (1f - flashT / 0.35f));
                if (flashT > 0.35f) { flashT = -1f; overlay.Flash(0f); }
            }
            if (returning) return;
            var sh = scene.shots[plan[cur]];
            if (!overlayOnly && !sh.cut) SetScale(sh.slow, false);
            var card = overlay.Get(planStyle[cur]);
            if (card == null) return;
            float fade = Mathf.Max(0.01f, set.cardFadeSeconds);
            float since = shotT - sh.card.at;
            float aIn = cardCarried ? 1f : Mathf.Clamp01(since / fade);
            bool nextCarries = cur + 1 < count && planCarries[cur + 1];
            float aOut = nextCarries ? 1f : Mathf.Clamp01((planDur[cur] - shotT) / fade);
            overlay.CardIn(Mathf.Min(aIn, aOut), 14f);
            var t = typed[cur];
            if (t != null && card.Quote != null)
            {
                int n = Mathf.Clamp(Mathf.FloorToInt(Mathf.Max(0f, since) * set.typeCharsPerSecond), 0, t.Length - 1);
                if (!ReferenceEquals(card.Quote.text, t[n])) card.Quote.text = t[n];
            }
            if (card.Art != null)
            {
                switch (planStyle[cur])
                {
                    case CineOverlay.Style.Clock:
                        card.Art.Progress = Mathf.Clamp01(since / 1.1f);
                        card.Art.Pulse = since > 1.1f ? Mathf.Clamp01(1f - (since - 1.1f) / 0.9f) : 0f;
                        break;
                    default:
                        card.Art.Progress = Mathf.Clamp01(SceneTime / 1.2f);
                        break;
                }
                card.Art.MarkDirtyRepaint();
            }
            if (card.Stamp != null && stampT >= 0f)
            {
                stampT += dt;
                float k = Mathf.Clamp01(stampT / 0.22f);
                float sc = Mathf.Lerp(1.8f, 1f, k * k);
                card.Stamp.style.scale = new Scale(new Vector3(sc, sc, 1f));
                card.Stamp.style.opacity = k;
            }
        }

        // ---------------- the camera ----------------

        void Evaluate(float t)
        {
            if (overlayOnly || cam == null) return;
            var sh = scene.shots[plan[cur]];
            float u = Ease(sh.ease, Mathf.Clamp01(t / planDur[cur]));
            var a = fromFrozen ? frozen : Resolve(sh.from, yawFrom);
            var b = Resolve(sh.to, yawTo);
            var p = new Pose
            {
                Target = Vector3.Lerp(a.Target, b.Target, u),
                Dist = Mathf.Lerp(a.Dist, b.Dist, u),
                Pitch = Mathf.Lerp(a.Pitch, b.Pitch, u),
                Yaw = Mathf.LerpAngle(a.Yaw, b.Yaw, u),
                Fov = Mathf.Lerp(a.Fov, b.Fov, u),
                Lat = Mathf.Lerp(a.Lat, b.Lat, u),
            };
            last = p;
            haveLast = true;
            var rot = Quaternion.Euler(p.Pitch, p.Yaw, 0f);
            var pos = p.Target - rot * Vector3.forward * p.Dist + rot * Vector3.right * p.Lat;
            float floor = WorldGround.Height(pos.x, pos.z) + CineData.File.settings.groundClearance;
            if (pos.y < floor) pos.y = floor;
            if (shakeT >= 0f)
            {
                shakeT += Dt;
                float k = Mathf.Clamp01(1f - shakeT / 2.2f) * 0.22f;
                pos += new Vector3(Mathf.Sin(SceneTime * 53f) * k, Mathf.Sin(SceneTime * 71f + 1.3f) * k * 0.6f, Mathf.Sin(SceneTime * 61f + 2.1f) * k);
                if (k <= 0f) shakeT = -1f;
            }
            var look = p.Target - pos;
            cam.transform.SetPositionAndRotation(pos, look.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(look) : rot);
            cam.fieldOfView = p.Fov;
        }

        Pose Resolve(CinePose c, float yaw)
        {
            float dist = c.dist + c.sep * sepNow;
            if (c.maxDist > 0f) dist = Mathf.Min(dist, c.maxDist);
            return new Pose { Target = Anchor(c), Dist = dist, Pitch = c.pitch, Yaw = yaw, Fov = c.fov, Lat = c.lat };
        }

        Vector3 Anchor(CinePose c)
        {
            Vector3 at;
            var s = runner != null && runner.Match != null ? runner.Match.State : null;
            int me = runner != null ? runner.HumanPlayer : 0;
            switch (c.at)
            {
                case "enemyHall": at = Hall(s, s == null ? 1 - me : Sides.Rival(s, me)); break;
                case "ownHall": at = Hall(s, me); break;
                case "loserHall": at = Hall(s, ctxLoser >= 0 ? ctxLoser : me); break;
                case "mapCentre": at = s != null ? new Vector3(s.Map.Width * 0.5f, 0f, s.Map.Height * 0.5f) : Vector3.zero; break;
                case "lane": at = LanePoint(s, c.lane, c.along); break;
                case "team": at = Team(s, me); break;
                case "heroA": at = HeroAt(ctxA, ref lastA); break;
                case "heroB": at = HeroAt(ctxB, ref lastB); break;
                case "pair": at = (HeroAt(ctxA, ref lastA) + HeroAt(ctxB, ref lastB)) * 0.5f; break;
                case "event": at = ctxEvent; break;
                case "trail": at = TrailPoint(c.along); break;
                default: at = Hall(s, me); break;
            }
            at.x += c.ox; at.z += c.oz;
            at.y = WorldGround.Height(at.x, at.z) + c.oy;
            return at;
        }

        static Vector3 Hall(MatchState s, int p)
        {
            if (s == null || p < 0 || p >= s.Map.TownHalls.Length) return Vector3.zero;
            var h = s.Map.TownHalls[p];
            return new Vector3(h.X + 1.5f, 0f, h.Y + 1.5f);
        }

        // Along a lane from your hall (0) to theirs (1); a straight line between the halls on maps without lanes.
        Vector3 LanePoint(MatchState s, int lane, float along)
        {
            if (s == null) return Vector3.zero;
            int me = runner.HumanPlayer;
            var lanes = s.Map.Lanes;
            if (lanes == null || lane < 0 || lane >= lanes.Length || lanes[lane].Waypoints == null || lanes[lane].Waypoints.Length < 2)
                return Vector3.Lerp(Hall(s, me), Hall(s, Sides.Rival(s, me)), along);
            var w = lanes[lane].Waypoints;
            // Waypoints run from player 0's hall to player 1's.
            float f = me == 0 ? along : 1f - along;
            float total = 0f;
            for (int i = 1; i < w.Length; i++) total += Dist(w[i - 1], w[i]);
            float goal = Mathf.Clamp01(f) * total, run = 0f;
            for (int i = 1; i < w.Length; i++)
            {
                float seg = Dist(w[i - 1], w[i]);
                if (run + seg >= goal || i == w.Length - 1)
                {
                    float k = seg > 0f ? Mathf.Clamp01((goal - run) / seg) : 0f;
                    return Vector3.Lerp(WorldSpace.TileCenter(w[i - 1]), WorldSpace.TileCenter(w[i]), k);
                }
                run += seg;
            }
            return WorldSpace.TileCenter(w[w.Length - 1]);
        }

        static float Dist(TilePos a, TilePos b) { float dx = a.X - b.X, dy = a.Y - b.Y; return Mathf.Sqrt(dx * dx + dy * dy); }

        Vector3 Team(MatchState s, int me)
        {
            if (s == null) return Vector3.zero;
            Vector3 sum = Vector3.zero;
            int n = 0;
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                if (s.Heroes[i].Owner != me) continue;
                var u = HeroSystem.HeroUnit(s, s.Heroes[i]);
                if (u == null) continue;
                sum += View(u.Id, WorldSpace.FromMilli(u.Pos));
                n++;
            }
            return n > 0 ? sum / n : Hall(s, me);
        }

        Vector3 View(int unitId, Vector3 fallback)
        {
            if (units != null && units.TryGetAny(unitId, out var v) && v != null) { var p = v.transform.position; p.y = 0f; return p; }
            return fallback;
        }

        Vector3 SimPos(MatchState s, int hero)
        {
            var u = hero >= 0 && hero < s.Heroes.Length ? HeroSystem.HeroUnit(s, s.Heroes[hero]) : null;
            return u != null ? WorldSpace.FromMilli(u.Pos) : Hall(s, hero >= 0 && hero < s.Heroes.Length ? s.Heroes[hero].Owner : 0);
        }

        // A duelling hero's place; where it was last seen if it has fallen since.
        Vector3 HeroAt(int hero, ref Vector3 lastSeen)
        {
            // A replay: heroA is the one who did it, heroB the one it happened to, as the replay's figures stand.
            if (replayOn && replay != null) { lastSeen = hero == ctxA ? replay.PosA : replay.PosB; return lastSeen; }
            var s = runner != null && runner.Match != null ? runner.Match.State : null;
            if (s == null || hero < 0 || hero >= s.Heroes.Length) return lastSeen;
            var u = HeroSystem.HeroUnit(s, s.Heroes[hero]);
            if (u != null) lastSeen = View(u.Id, WorldSpace.FromMilli(u.Pos));
            return lastSeen;
        }

        Vector3 TrailPoint(float along)
        {
            if (trailCount == 0) return ctxEvent;
            if (trailCount == 1) return trail[0];
            float f = Mathf.Clamp01(along) * (trailCount - 1);
            int i = Mathf.Min(trailCount - 2, Mathf.FloorToInt(f));
            return Vector3.Lerp(trail[i], trail[i + 1], f - i);
        }

        float Separation()
        {
            if (ctxA < 0 || ctxB < 0) return 0f;
            var a = HeroAt(ctxA, ref lastA); var b = HeroAt(ctxB, ref lastB);
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }

        float BaseYaw(string mode)
        {
            var s = runner != null && runner.Match != null ? runner.Match.State : null;
            switch (mode)
            {
                case "world": return 0f;
                case "side": return Angle(HeroAt(ctxB, ref lastB) - HeroAt(ctxA, ref lastA)) - 90f;
                case "clear": return clearYaw;
                case "behindB": case "faceA": return Angle(HeroAt(ctxA, ref lastA) - HeroAt(ctxB, ref lastB));
                case "behindA": case "faceB": return Angle(HeroAt(ctxB, ref lastB) - HeroAt(ctxA, ref lastA));
                case "trail":
                    if (trailCount >= 2)
                    {
                        var d = trail[trailCount - 1] - trail[0];
                        d.y = 0f;
                        if (d.sqrMagnitude > 4f) return Angle(d);
                    }
                    goto default;
                default:
                    if (s == null) return 0f;
                    int me = runner.HumanPlayer;
                    return Angle(Hall(s, s == null ? 1 - me : Sides.Rival(s, me)) - Hall(s, me));
            }
        }

        static float Angle(Vector3 v) { return v.sqrMagnitude < 1e-6f ? 0f : Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg; }

        public static float Ease(string kind, float t)
        {
            t = Mathf.Clamp01(t);
            switch (kind)
            {
                case "linear": return t;
                case "in": return t * t * t;
                case "out": { float k = 1f - t; return 1f - k * k * k; }
                case "hold": return 0f;
                default: return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
            }
        }

        // ---------------- ending ----------------

        void Finish(bool skipped)
        {
            if (scene == null) return;
            string id = scene.id;
            var done = onDone;
            scene = null;
            onDone = null;
            returning = false;
            EndReplay();
            HomeNow();
            if (!overlayOnly && cam != null)
            {
                cam.transform.SetPositionAndRotation(savedPos, savedRot);
                cam.fieldOfView = savedFov;
                cam.cullingMask = savedMask;
            }
            if (!overlayOnly && atmosphere != null) atmosphere.TurnSun(float.NaN);
            if (!overlayOnly && rts != null)
            {
                rts.enabled = savedRtsEnabled;
                rts.LookAt(savedFocus, savedHeight);
                rts.SetWatching(savedWatching);
                // LookAt places the camera from the same focus and height: the very pose the player had.
                if (cam != null) cam.transform.SetPositionAndRotation(savedPos, savedRot);
                // The opening scene ends on the viewer's town at the default height, played out or skipped.
                if (landHome) rts.FocusOnHome();
            }
            landHome = false;
            if (timeTaken) { Time.timeScale = savedTimeScale; timeTaken = false; }
            if (ducked) { GameSettings.ApplyVolume(); ducked = false; }
            // Esc both skips and, a moment earlier in the frame, opened the pause menu: close it again.
            if (skipped && endScreen != null && endScreen.MenuOpen && !menuWasOpen) endScreen.Resume();
            ReleasePause();
            if (hudHidden && hudRoot != null) hudRoot.style.visibility = StyleKeyword.Null;
            hudHidden = false;
            if (grade != null) grade.Set(0f);
            if (overlay != null) overlay.Hide();
            LastFinished = id;
            LastSkipped = skipped;
            Finishes++;
            Finished?.Invoke(id, skipped);
            done?.Invoke();
        }
    }
}
