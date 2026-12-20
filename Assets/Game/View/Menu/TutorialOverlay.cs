using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The tutorial's guided overlay over the real HUD (only in a match the menu started as the tutorial): one small
    /// card at a time beside the control it is about, which glows. A step ends when the player does the thing (its
    /// "done" list in tutorial.json: ack, command:&lt;Type&gt;, click:&lt;element&gt;, hud:scoreboard|collapsed|shop|stats,
    /// hero, wave), or on Skip step; Skip tutorial is always on the card. A step whose target is not in the HUD is
    /// skipped. After the last step the match simply goes on.
    /// </summary>
    [DefaultExecutionOrder(140)]
    public sealed class TutorialOverlay : MonoBehaviour
    {
        const float Gap = 14f;

        MatchRunner runner;
        HudController hud;
        HeroPanel heroPanel;
        List<TutorialStep> steps;
        int index = -1;
        VisualElement root, layer, glow, card;
        Label counter, title, body;
        Button next, skipStep;
        readonly HashSet<string> commandsSeen = new HashSet<string>();
        readonly HashSet<string> clicked = new HashSet<string>();
        readonly List<VisualElement> watched = new List<VisualElement>();
        VisualElement target;
        int heroSlotAtStart, lastCountdown;
        bool waveSent, active;
        int lastTick;

        /// <summary>The step showing, or -1 before the first and after the last.</summary>
        public int StepIndex { get { return active ? index : -1; } }
        public string StepId { get { return active && index >= 0 && index < steps.Count ? steps[index].id : null; } }
        public int StepCount { get { return steps != null ? steps.Count : 0; } }
        /// <summary>Ids of the steps shown so far, in order (skipped-for-missing-target steps are not in it).</summary>
        public readonly List<string> ShownSteps = new List<string>();
        public bool Finished { get; private set; }
        public bool Active { get { return active; } }

        void Awake()
        {
            runner = FindAnyObjectByType<MatchRunner>();
            hud = GetComponent<HudController>();
            heroPanel = GetComponent<HeroPanel>() ?? FindAnyObjectByType<HeroPanel>();
        }

        MatchSession listening;

        /// <summary>The session whose commands the overlay hears (for tests).</summary>
        public MatchSession ListeningTo { get { return listening; } }

        void OnEnable() { Listen(); }

        void OnDisable() { if (listening != null) listening.CommandQueued -= OnCommand; listening = null; Unwatch(); }

        // QA 2 M4: Play again and a load make a new session; the overlay moves its ear to it. True when it moved.
        bool Listen()
        {
            var now = runner != null ? runner.Session : null;
            if (now == listening) return false;
            if (listening != null) listening.CommandQueued -= OnCommand;
            listening = now;
            if (listening != null) listening.CommandQueued += OnCommand;
            return true;
        }

        // A new session (Play again, a load) starts the step's watch over: its wave clock and tick start elsewhere,
        // and the hero panel went back to the first hero, none of which is the player doing the step.
        void Rebase()
        {
            heroSlotAtStart = heroPanel != null ? heroPanel.Slot : 0;
            lastCountdown = Countdown();
            lastTick = Tick();
        }

        void OnCommand(int tick, Command c)
        {
            if (c != null && active) commandsSeen.Add(c.GetType().Name);
        }

        void Start()
        {
            if (!MatchLaunch.Tutorial) { enabled = false; return; }
            Begin();
        }

        /// <summary>Starts the overlay (the tutorial match does this itself; tests may call it on any match).</summary>
        public void Begin()
        {
            steps = MenuText.TutorialSteps();
            root = hud != null ? hud.Root : null;
            if (root == null) { var doc = GetComponent<UIDocument>(); root = doc != null ? doc.rootVisualElement : null; }
            if (root == null || steps.Count == 0) { Finish(); return; }
            enabled = true;
            if (layer != null) layer.RemoveFromHierarchy();
            layer = MenuUi.Box("tutorial-layer", root, "tutorial-layer");
            layer.pickingMode = PickingMode.Ignore;
            glow = MenuUi.Box("tutorial-glow hidden", layer, "tutorial-glow");
            glow.pickingMode = PickingMode.Ignore;
            card = MenuUi.Box("tutorial-card", layer, "tutorial-card");
            Wood.Nail(card);
            var top = MenuUi.Box("tutorial-card__top", card);
            counter = MenuUi.Text("", "tutorial-card__counter", top, "tutorial-counter");
            top.Add(MenuUi.Button("tutorial-skip-all", "Skip tutorial", Finish, false, "menu-button--small"));
            title = MenuUi.Text("", "tutorial-card__title", card, "tutorial-title");
            body = MenuUi.Text("", "tutorial-card__body", card, "tutorial-body");
            var row = MenuUi.Box("menu-row menu-row--end", card);
            skipStep = MenuUi.Button("tutorial-skip-step", "Skip step", Advance, false, "menu-button--small");
            next = MenuUi.Button("tutorial-next", "Next", Advance, true, "menu-button--small");
            row.Add(skipStep); row.Add(next);
            active = true;
            Finished = false;
            Listen();
            index = -1;
            ShownSteps.Clear();
            Advance();
        }

        /// <summary>Goes to the next step whose target is in the HUD (the Next and Skip step buttons).</summary>
        public void Advance()
        {
            if (!active) return;
            Unwatch();
            while (++index < steps.Count)
            {
                if (TargetOf(steps[index], out target)) break;
            }
            if (index >= steps.Count) { Finish(); return; }
            var st = steps[index];
            ShownSteps.Add(st.id);
            commandsSeen.Clear(); clicked.Clear(); waveSent = false;
            heroSlotAtStart = heroPanel != null ? heroPanel.Slot : 0;
            lastCountdown = Countdown();
            lastTick = Tick();
            counter.text = "Step " + ShownSteps.Count + " of " + steps.Count;
            title.text = st.title;
            body.text = st.body;
            bool ack = Has(st, "ack");
            next.EnableInClassList("hidden", !ack);
            skipStep.EnableInClassList("hidden", ack);
            next.text = index == steps.Count - 1 ? "Ride on" : "Next";
            foreach (var c in Conditions(st))
                if (c.StartsWith("click:"))
                {
                    var e = root.Q(c.Substring(6));
                    if (e == null) continue;
                    string key = c;
                    EventCallback<PointerDownEvent> cb = _ => clicked.Add(key);
                    e.RegisterCallback(cb, TrickleDown.TrickleDown);
                    watched.Add(e);
                    callbacks.Add(cb);
                }
            card.style.visibility = Visibility.Hidden; // placed once laid out
        }

        readonly List<EventCallback<PointerDownEvent>> callbacks = new List<EventCallback<PointerDownEvent>>();

        void Unwatch()
        {
            for (int i = 0; i < watched.Count; i++) watched[i].UnregisterCallback(callbacks[i], TrickleDown.TrickleDown);
            watched.Clear(); callbacks.Clear();
        }

        /// <summary>Ends the overlay; the match goes on.</summary>
        public void Finish()
        {
            Unwatch();
            active = false;
            Finished = true;
            index = steps != null ? steps.Count : 0;
            if (layer != null) layer.RemoveFromHierarchy();
            layer = null;
            MatchLaunch.EndTutorial();
        }

        static string[] Conditions(TutorialStep st) { return string.IsNullOrEmpty(st.done) ? new[] { "ack" } : st.done.Split('|'); }

        static bool Has(TutorialStep st, string c)
        {
            foreach (var x in Conditions(st)) if (x == c) return true;
            return false;
        }

        // The first of the step's targets that is in the HUD (preferring one on screen); false if it names targets
        // and none exists. A step without a target shows its card in the middle.
        bool TargetOf(TutorialStep st, out VisualElement found)
        {
            found = null;
            if (string.IsNullOrEmpty(st.target)) return true;
            VisualElement any = null;
            foreach (var n in st.target.Split('|'))
            {
                var e = root.Q(n);
                if (e == null) continue;
                if (any == null) any = e;
                if (OnScreen(e)) { found = e; return true; }
            }
            found = any;
            return any != null;
        }

        static bool OnScreen(VisualElement e)
        {
            for (var p = e; p != null; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden) return false;
            return e.worldBound.width >= 2f && e.worldBound.height >= 2f;
        }

        int Tick()
        {
            var m = runner != null ? runner.Match : null;
            return m != null ? m.State.Tick : 0;
        }

        int Countdown()
        {
            var m = runner != null ? runner.Match : null;
            return m != null ? m.State.Players[runner.HumanPlayer].WaveCountdown : 0;
        }

        bool Met(TutorialStep st)
        {
            foreach (var c in Conditions(st))
            {
                if (c == "ack") continue;
                if (c.StartsWith("command:") && commandsSeen.Contains(c.Substring(8))) return true;
                if (c.StartsWith("click:") && clicked.Contains(c)) return true;
                if (c == "hero" && heroPanel != null && heroPanel.Slot != heroSlotAtStart) return true;
                if (c == "wave" && waveSent) return true;
                if (hud != null && c == "hud:scoreboard" && hud.State.ScoreboardHeld) return true;
                if (hud != null && c == "hud:collapsed" && hud.State.BuilderCollapsed) return true;
                if (hud != null && c == "hud:shop" && hud.State.ShopOpen) return true;
                if (c == "hud:stats" && AdvancedStats.IsOpen) return true; // UI declutter round
            }
            return false;
        }

        void Update()
        {
            bool moved = Listen();
            if (!active || layer == null) return;
            if (moved) Rebase();
            int cd = Countdown();
            int tick = Tick();
            // The clock ran out since last frame: it went back up, or more ticks passed than it had left.
            if (cd > lastCountdown || tick - lastTick >= lastCountdown) waveSent = true;
            lastCountdown = cd;
            lastTick = tick;
            // The pause menu, the end screen and the load card own the screen: the card waits under them.
            bool covered = Covered();
            layer.style.display = covered ? DisplayStyle.None : DisplayStyle.Flex;
            if (covered) return;
            layer.BringToFront();
            var st = steps[index];
            if (Met(st)) { Advance(); return; }
            // A target that was hidden at the start (no building picked) may show later, and the other way round.
            if (target == null || !OnScreen(target))
            {
                TargetOf(st, out var better);
                if (better != null && OnScreen(better)) target = better;
            }
            Place();
        }

        EndScreen endScreen;
        LoadingCard loadingCard;

        bool Covered()
        {
            if (endScreen == null) endScreen = GetComponent<EndScreen>() ?? FindAnyObjectByType<EndScreen>();
            if (loadingCard == null) loadingCard = GetComponent<LoadingCard>();
            var m = runner != null ? runner.Match : null;
            return (endScreen != null && endScreen.MenuOpen) || (loadingCard != null && loadingCard.Shown)
                || (m != null && m.State.Winner != Winner.None);
        }

        void Place()
        {
            var screen = layer.layout;
            if (float.IsNaN(screen.width) || screen.width < 10f) return;
            var size = card.layout.size;
            if (float.IsNaN(size.x) || size.x < 10f) return;
            Rect t;
            if (target != null && OnScreen(target))
            {
                var wb = target.worldBound;
                var tl = layer.WorldToLocal(wb.min);
                var br = layer.WorldToLocal(wb.max);
                t = Rect.MinMaxRect(tl.x, tl.y, br.x, br.y);
                glow.RemoveFromClassList("hidden");
                glow.style.left = t.x - 4f; glow.style.top = t.y - 4f;
                glow.style.width = t.width + 8f; glow.style.height = t.height + 8f;
            }
            else
            {
                glow.AddToClassList("hidden");
                t = new Rect(screen.width * 0.5f, screen.height * 0.42f, 0f, 0f);
            }

            // Beside a tall column (the roster, the army), above a target in the lower half, below one in the upper half.
            Vector2 at;
            if (t.width <= 0f) at = new Vector2(t.x - size.x * 0.5f, t.y - size.y * 0.5f);
            else if (t.height > t.width && t.center.x < screen.width * 0.5f) at = new Vector2(t.xMax + Gap, t.y);
            else if (t.height > t.width) at = new Vector2(t.xMin - Gap - size.x, t.y);
            else if (t.center.y > screen.height * 0.5f) at = new Vector2(t.center.x - size.x * 0.5f, t.yMin - Gap - size.y);
            else at = new Vector2(t.center.x - size.x * 0.5f, t.yMax + Gap);
            at.x = Mathf.Clamp(at.x, 8f, screen.width - size.x - 8f);
            at.y = Mathf.Clamp(at.y, 8f, screen.height - size.y - 8f);
            card.style.left = at.x;
            card.style.top = at.y;
            card.style.visibility = Visibility.Visible;
        }
    }
}
