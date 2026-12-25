using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The load screen in the match: while a save loads (Continue or Load from the main menu) a card covers the HUD; a
    /// save with its snapshot takes a frame, an old-format save replays behind a progress bar. If the save cannot be
    /// continued it says so and offers the main menu or the fresh match behind it, instead of dropping the player into a
    /// match they did not ask for. A replay (an old-format save, or a save whose snapshot could not be read) also shows
    /// the card when started in the match (F9, the pause menu's Load); Esc calls it off: back to the menu when the menu
    /// asked for the load, else back to the match shown before. The card also says when an error stopped the match
    /// (<see cref="MatchRunner.Broken"/>). Adds itself to the HUD.
    /// </summary>
    [DefaultExecutionOrder(130)]
    public sealed class LoadingCard : MonoBehaviour
    {
        MatchRunner runner;
        VisualElement screen, fill;
        Label line, title;
        VisualElement buttons;
        bool watching, failed, inMatch, broken;
        string lastNotice = "";

        /// <summary>Whether the card is up (loading or showing why the load failed).</summary>
        public bool Shown { get { return screen != null && !screen.ClassListContains("hidden"); } }
        public bool Failed { get { return failed; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Attach();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { Attach(); }

        static void Attach()
        {
            var hud = FindAnyObjectByType<HudController>();
            if (hud == null) return;
            if (hud.GetComponent<LoadingCard>() == null) hud.gameObject.AddComponent<LoadingCard>();
            if (hud.GetComponent<TrainingOverlay>() == null) hud.gameObject.AddComponent<TrainingOverlay>();
        }

        void Awake() { runner = FindAnyObjectByType<MatchRunner>(); }

        void OnEnable() { if (runner != null) runner.Notice += OnNotice; }

        void OnDisable() { if (runner != null) runner.Notice -= OnNotice; }

        void OnNotice(string s) { lastNotice = s ?? ""; }

        void Start()
        {
            // The runner starts a menu load in its own Start, which runs first.
            watching = runner != null && (MatchLaunch.TakeLoadRequest() || runner.IsLoading);
        }

        void Build()
        {
            var doc = GetComponent<UIDocument>();
            var root = doc != null ? doc.rootVisualElement : null;
            if (root == null) return;
            screen = MenuUi.Box("loading-screen", root, "loading-screen");
            var card = MenuUi.Box("menu-card loading-card", screen, "loading-card");
            Wood.Nail(card);
            title = MenuUi.Text("Loading the saved match", "menu-heading", card, "loading-title");
            var bar = MenuUi.Box("loading-bar", card);
            fill = MenuUi.Box("loading-bar__fill", bar);
            line = MenuUi.Text("One moment...", "menu-body", card, "loading-line");
            buttons = MenuUi.Box("menu-row menu-row--end hidden", card);
            buttons.Add(MenuUi.Button("loading-menu", "Main menu", MatchLaunch.ToMenu, false));
            buttons.Add(MenuUi.Button("loading-play", "Play a new match", Dismiss, true));
        }

        /// <summary>Esc while a save replays: calls the load off; back to the menu if the menu asked for it.</summary>
        public void Cancel()
        {
            if (runner == null || !runner.IsLoading) return;
            runner.CancelLoad();
            if (inMatch)
            {
                watching = inMatch = false;
                if (screen != null) screen.AddToClassList("hidden");
                return;
            }
            watching = false;
            MatchLaunch.ToMenu();
        }

        void Dismiss()
        {
            failed = false;
            watching = false;
            if (screen != null) screen.RemoveFromHierarchy();
            screen = null; // the next card is built anew
            if (runner != null) runner.Paused = false;
        }

        // An error stopped the match for good: the last save, or a new match when none can go on, and the main menu.
        void SayBroken()
        {
            if (screen != null) screen.RemoveFromHierarchy();
            Build();
            if (screen == null) return;
            string slot = runner.Lan ? null : MatchLaunch.Newest(out _);
            if (slot != null && SaveSlots.Read(slot, out _).Winner != Winner.None) slot = null; // that match is over
            title.text = "Something went wrong in this match";
            line.text = slot != null ? "Your last save is safe." : "It cannot go on.";
            fill.parent.AddToClassList("hidden");
            buttons.Q("loading-play").RemoveFromHierarchy();
            if (slot != null) buttons.Add(MenuUi.Button("loading-last", "Load your last save", () => MatchLaunch.StartLoad(slot), true));
            else buttons.Add(MenuUi.Button("loading-again", "Play again", () => { runner.Restart(); Dismiss(); }, true));
            buttons.RemoveFromClassList("hidden");
            broken = true;
        }

        /// <summary>The card's line while a save replays.</summary>
        public string Line { get { return line != null ? line.text : ""; } }

        void Update()
        {
            if (runner == null) return;
            if (runner.Broken) { if (!broken) SayBroken(); return; }
            broken = false;
            // A replay started in the match (F9 or the pause menu's Load) shows the card too, so it can be called off.
            if (!watching && runner.IsReplaying) { watching = true; inMatch = true; failed = false; }
            if (!watching) return;
            if (screen == null) Build();
            if (screen == null) return;
            screen.BringToFront();
            if (runner.IsLoading)
            {
                if (failed) { failed = false; buttons.AddToClassList("hidden"); title.text = "Loading the saved match"; }
                screen.RemoveFromClassList("hidden");
                float p = runner.IsReplaying ? Mathf.Clamp01(runner.LoadProgress) : 1f;
                fill.style.width = Length.Percent(p * 100f);
                var path = runner.ReplayPath;
                string what = path == SaveFile.LoadPath.ReplayDamaged ? "The save is damaged: rebuilding it from its orders... "
                    : path == SaveFile.LoadPath.ReplaySnapshotUnreadable ? "Rebuilding the save from its orders... " : "Replaying an old-format save... ";
                line.text = runner.IsReplaying ? what + Mathf.FloorToInt(p * 100f) + "%  (Esc to cancel)" : "One moment...";
                var keyboard = Keyboard.current;
                if (runner.IsReplaying && keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Cancel();
                return;
            }
            if (inMatch)
            {
                // The match shown before the load is still there (or the loaded one is): the notice says how it went.
                watching = inMatch = false;
                screen.AddToClassList("hidden");
                return;
            }
            if (failed) return;
            if (lastNotice.StartsWith("Loaded"))
            {
                watching = false;
                screen.AddToClassList("hidden");
                return;
            }
            // The load failed (an old-format save whose replay no longer lands, or a file that can't be read): say so and
            // hold the fresh match until the player picks.
            failed = true;
            runner.Paused = true;
            title.text = "THIS SAVE NO LONGER LOADS";
            line.text = string.IsNullOrEmpty(lastNotice) || lastNotice.StartsWith("Loading") ? SaveFile.OlderVersionMessage : lastNotice;
            fill.style.width = Length.Percent(0f);
            buttons.RemoveFromClassList("hidden");
            screen.RemoveFromClassList("hidden");
        }
    }
}
