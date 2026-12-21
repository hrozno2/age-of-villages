using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// A tutorial mission on the real HUD: the deputy's one line in the top left corner, a glow on the panel the step is
    /// about and marks on the ground. It only shows what the rules decided (<see cref="TrainingSystem"/> ends a step when
    /// its result happened in the match); everything the mission has not shown yet stays off the screen. The clock waits
    /// while something new is shown, runs quicker where nothing is asked, and a clearer line comes after a while of nothing.
    /// </summary>
    [DefaultExecutionOrder(140)]
    public sealed class TrainingOverlay : MonoBehaviour
    {
        public const string Speaker = "Deputy Ames";
        /// <summary>Seconds of no order before the clearer line; a task alone gets longer.</summary>
        public const float HintAfter = 20f, HintAfterAlone = 60f;
        const float GlowPad = 4f, MoveSeconds = 0.6f;

        MatchRunner runner;
        HudController hud;
        EndScreen endScreen;
        LoadingCard loadingCard;
        BoardPanel board;
        RtsCamera cam;
        TrainingMarks marks;
        MatchSession listening;
        VisualElement root, hudRoot, layer, glow, card, doneCard;
        Label speaker, line, count;
        int step = -1, repeats = -1;
        float quiet, sweep, marked;
        bool lingering, ordered, arriving;
        Vector3 from, to;
        float travel = 1f;

        /// <summary>True while a mission plays (its end card included).</summary>
        public bool Active { get { return layer != null; } }
        /// <summary>The step on screen, or null.</summary>
        public string StepId { get { var s = Step; return s != null ? s.id : null; } }
        public string Line { get { return line != null ? line.text : ""; } }
        public bool HintShown { get; private set; }
        public bool DoneShown { get { return doneCard != null; } }

        StepDef Step { get { var m = runner != null ? runner.Match : null; return m != null ? TrainingSystem.StepOf(m.State, m.Defs) : null; } }

        void Awake()
        {
            runner = FindAnyObjectByType<MatchRunner>();
            hud = GetComponent<HudController>();
        }

        void OnDisable() { End(); }

        void End()
        {
            if (listening != null) listening.CommandQueued -= OnCommand;
            listening = null;
            if (marks != null) marks.Dispose();
            marks = null;
            if (layer != null) layer.RemoveFromHierarchy();
            layer = null; doneCard = null;
            step = -1;
            if (runner != null && runner.Mission != null) { runner.Held = false; runner.DebugSpeed = 1; }
        }

        void OnCommand(int tick, Command c)
        {
            if (c == null || c.Player != runner.HumanPlayer) return;
            ordered = true;
            quiet = 0f;
            runner.Held = false;
        }

        void Begin()
        {
            root = hud.Root;
            hudRoot = root.Q("hud") ?? root;
            if (layer != null) layer.RemoveFromHierarchy();
            layer = MenuUi.Box("training-layer", root, "training-layer");
            layer.pickingMode = PickingMode.Ignore;
            glow = MenuUi.Box("training-glow hidden", layer, "training-glow");
            glow.pickingMode = PickingMode.Ignore;
            card = MenuUi.Box("training-card", layer, "training-card");
            Wood.Nail(card);
            var top = MenuUi.Box("training-card__top", card);
            speaker = MenuUi.Text(CampaignBattle.Fighting != null ? CampaignScreen.Quill : Speaker, "training-card__speaker", top, "training-speaker");
            count = MenuUi.Text("", "training-card__count", top, "training-count");
            line = MenuUi.Text("", "training-card__line", card, "training-line");
            var row = MenuUi.Box("menu-row menu-row--end", card);
            row.Add(MenuUi.Button("training-leave", "Leave", Leave, false, "menu-button--small"));
            doneCard = null;
            if (marks != null) marks.Dispose();
            marks = new TrainingMarks(runner, hud.Placement);
            step = -1; repeats = -1;
            if (listening != null) listening.CommandQueued -= OnCommand;
            listening = runner.Session;
            listening.CommandQueued += OnCommand;
        }

        static void Leave() { if (CampaignBattle.Fighting != null) CampaignBattle.Abandon(); else MatchLaunch.ToLessons(); }

        void Update()
        {
            if (runner == null || runner.Match == null || runner.Mission == null || hud == null || hud.Root == null) return;
            if (listening != runner.Session || root != hud.Root || layer == null) Begin();
            var s = runner.Match.State;
            var d = runner.Match.Defs;
            bool covered = Covered();
            layer.style.display = covered ? DisplayStyle.None : DisplayStyle.Flex;
            if (covered) { marks.Draw(false); return; }
            layer.BringToFront();
            sweep -= Time.unscaledDeltaTime;
            if (s.Training.Done && CampaignBattle.Fighting != null) { CampaignBattle.Finish(runner.HumanPlayer == 0 ? Winner.Player0 : Winner.Player1, runner.HumanPlayer, runner.Session.Seed); enabled = false; return; }
            if (s.Training.Done) { ShowDone(); marks.Draw(false); if (sweep <= 0f) { sweep = 0.25f; TrainingHud.Apply(hudRoot, s, d); } return; }
            var now = TrainingSystem.StepOf(s, d);
            if (now == null) return;
            if (s.Training.Step != step || s.Training.Repeats != repeats) Open(s, d, now);
            else if (sweep <= 0f) { sweep = 0.25f; TrainingHud.Apply(hudRoot, s, d); }
            Selection(s, d);
            Speak(s, now);
            runner.DebugSpeed = now.fast > 1 && s.Training.LingerTicks == 0 ? now.fast : 1;
            Travel();
            Point(now);
            marks.Draw(s.Training.LingerTicks == 0 && now.part != "alone" || now.part == "alone" && HintShown);
        }

        void Open(MatchState s, GameDefs d, StepDef now)
        {
            bool again = s.Training.Step == step;
            step = s.Training.Step; repeats = s.Training.Repeats;
            quiet = 0f; ordered = false; lingering = false;
            HintShown = again; // a scene that went wrong comes back with its clearer line
            TrainingHud.Apply(hudRoot, s, d);
            sweep = 0.25f;
            count.text = (step + 1) + " of " + TrainingSystem.MissionOf(s, d).steps.Count;
            // A building this step brings: its tab is open and its button lit.
            if (now.unlock != null)
                foreach (var u in now.unlock)
                {
                    if (u.StartsWith("build:") && hud.BuildBar != null) hud.BuildBar.Reveal(DefIndex.Building(d, u.Substring(6)));
                    if (u == "order:wall" && hud.BuildBar != null) hud.BuildBar.Reveal(DefIndex.Building(d, "watchtower"));
                    if (u == "order:craft") OpenShop(s);
                    if (u == "order:path" && PathPicker.Current != null) PathPicker.Current.Open(0);
                }
            if (now.point != null && now.point.StartsWith("shop-")) OpenShop(s);
            // The hero's sheet opens from the hero's row: a step about something on it, or a task alone once the focus
            // has been shown, opens it for the newcomer.
            if (NeedsSheet(s, d, now)) OpenSheet();
            runner.Held = now.hold && !again;
            arriving = !again;
            marked = 0f;
            if (marks.Show(now.world, out var at)) Fly(at);
        }

        // A step about something on the hero's sheet, or a task alone once the orders have been shown.
        bool NeedsSheet(MatchState s, GameDefs d, StepDef now)
        {
            return InSheet(now) || now.part == "alone" && TrainingSystem.Unlocked(s, d, "order:focus") && !(now.point != null && now.point.StartsWith("shop-"));
        }

        bool BoardOpen()
        {
            if (board == null) board = FindAnyObjectByType<BoardPanel>();
            return board != null && board.Open;
        }

        // True when what the step points at stands on the hero's sheet (closed until a hero's row is clicked).
        bool InSheet(StepDef now)
        {
            if (string.IsNullOrEmpty(now.point)) return false;
            var sheet = root.Q("hero-panel");
            if (sheet == null) return false;
            foreach (var n in now.point.Split('|'))
            {
                var e = root.Q(n);
                for (var p = e; p != null; p = p.parent) if (p == sheet) return true;
            }
            return false;
        }

        void OpenSheet()
        {
            if (hud.State == null || hud.State.HeroOpen) return;
            var panel = FindAnyObjectByType<HeroPanel>();
            if (panel != null) panel.Select(0);
            hud.State.SetHero(true);
        }

        void OpenShop(MatchState s)
        {
            var b = ShopSystem.BuildingOf(s, runner.HumanPlayer);
            if (b != null && hud.Placement != null) hud.Placement.Select(b.Id);
        }

        // A building whose card this mission has not shown cannot be picked: the hero's card would go for nothing.
        void Selection(MatchState s, GameDefs d)
        {
            var p = hud.Placement;
            if (p == null || p.SelectedBuildingId == 0) return;
            var shop = ShopSystem.BuildingOf(s, runner.HumanPlayer);
            bool isShop = shop != null && shop.Id == p.SelectedBuildingId;
            if (!TrainingSystem.Unlocked(s, d, isShop ? "order:craft" : "order:workers")) p.Select(0);
        }

        void Speak(MatchState s, StepDef now)
        {
            bool shows = s.Training.LingerTicks > 0 && !string.IsNullOrEmpty(now.after);
            if (shows && !lingering) { lingering = true; arriving = true; marked = 0f; }
            if (!ordered && !shows) quiet += Time.unscaledDeltaTime;
            else if (ordered && !shows) quiet += Time.unscaledDeltaTime * 0.5f; // an order was given: the scene plays, the hint can wait
            if (quiet > (now.part == "alone" ? HintAfterAlone : HintAfter) && !string.IsNullOrEmpty(now.hint)) HintShown = true;
            string say = shows ? now.after : HintShown ? now.hint : now.line;
            say = TrainingSystem.Fill(s, runner.Match.Defs, say);
            if (line.text != say) line.text = say;
            card.EnableInClassList("training-card--result", shows);
            card.EnableInClassList("training-card--alone", now.part == "alone");
        }

        // ---------------- The camera ----------------

        void Fly(Vector3 at)
        {
            if (cam == null) cam = FindAnyObjectByType<RtsCamera>();
            if (cam == null) return;
            cam.SetWatching(false);
            from = cam.Focus; to = at;
            travel = (from - to).sqrMagnitude < 4f ? 1f : 0f;
        }

        void Travel()
        {
            if (travel >= 1f || cam == null) return;
            travel = Mathf.Min(1f, travel + Time.unscaledDeltaTime / MoveSeconds);
            cam.LookAt(Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, travel)), cam.Height);
        }

        // ---------------- The glow ----------------

        static bool OnScreen(VisualElement e)
        {
            for (var p = e; p != null; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden) return false;
            return e.worldBound.width >= 2f && e.worldBound.height >= 2f;
        }

        void Point(StepDef now)
        {
            VisualElement target = null;
            if (!string.IsNullOrEmpty(now.point) && (now.part != "alone" || HintShown))
                foreach (var n in now.point.Split('|'))
                {
                    var e = root.Q(n);
                    if (e != null && OnScreen(e)) { target = e; break; }
                }
            // Closed again by the newcomer while the step needs it: back it comes (a lesson has no hero's row to click), unless
            // the board or another panel is open.
            if (hud.State != null && !hud.State.HeroOpen && !hud.State.ShopOpen && !hud.State.TownOpen && !BoardOpen() && NeedsSheet(runner.Match.State, runner.Match.Defs, now)) OpenSheet();
            glow.EnableInClassList("hidden", target == null);
            if (target == null) return;
            marked += Time.unscaledDeltaTime;
            var wb = target.worldBound;
            var tl = layer.WorldToLocal(wb.min);
            var br = layer.WorldToLocal(wb.max);
            // A panel arrives with the light closing in on it; then the light breathes.
            float far = arriving ? 26f * Mathf.Exp(-marked * 5f) : 0f;
            float pad = GlowPad + far + 1.5f * Mathf.Sin(Time.unscaledTime * 4f);
            glow.style.left = tl.x - pad; glow.style.top = tl.y - pad;
            glow.style.width = br.x - tl.x + 2f * pad; glow.style.height = br.y - tl.y + 2f * pad;
        }

        // ---------------- The end ----------------

        void ShowDone()
        {
            if (doneCard != null) return;
            var mission = TrainingSystem.MissionOf(runner.Match.State, runner.Match.Defs);
            TrainingProgress.SetDone(mission.id);
            PlayerPrefs.Save();
            runner.DebugSpeed = 1;
            runner.Held = true;
            glow.AddToClassList("hidden");
            card.AddToClassList("hidden");
            doneCard = MenuUi.Box("training-done", layer, "training-done");
            Wood.Nail(doneCard);
            MenuUi.Text("Lesson done", "training-card__speaker", doneCard, "training-done-head");
            MenuUi.Text(mission.concept, "training-done__title", doneCard, "training-done-title");
            MenuUi.Text(mission.done, "training-card__line", doneCard, "training-done-line");
            var row = MenuUi.Box("menu-row menu-row--end", doneCard);
            row.Add(MenuUi.Button("training-list", "All lessons", MatchLaunch.ToLessons, false));
            row.Add(MenuUi.Button("training-again", "Again", () => MatchLaunch.StartMission(mission.id), false));
            var next = TrainingProgress.Next(runner.Match.Defs, mission.id);
            if (next != null) row.Add(MenuUi.Button("training-next", "Next: " + next.concept, () => MatchLaunch.StartMission(next.id), true));
            else if (!string.IsNullOrEmpty(mission.build)) row.Add(MenuUi.Button("training-play", "Play it in a real match", () => PlayForReal(mission.build), true));
        }

        /// <summary>The first real match: the gentlest bot, with the build of the last lesson picked.</summary>
        public static void PlayForReal(string path)
        {
            MatchLaunch.StartSkirmish(new SkirmishSetup { Difficulty = Difficulty.Tenderfoot, Seed = new System.Random().Next(1, 1000000) });
            MatchRunner.StartPath = path;
        }

        bool Covered()
        {
            // Not with ??: in the editor a missing component is no real null, so the pause menu was never found and lay under the lesson.
            if (endScreen == null) endScreen = GetComponent<EndScreen>();
            if (endScreen == null) endScreen = FindAnyObjectByType<EndScreen>();
            if (loadingCard == null) loadingCard = GetComponent<LoadingCard>();
            return (endScreen != null && endScreen.MenuOpen) || (loadingCard != null && loadingCard.Shown) || runner.Match.State.Winner != Winner.None;
        }
    }
}
