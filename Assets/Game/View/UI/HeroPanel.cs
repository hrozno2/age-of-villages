using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The hero panel (Hud.uxml "hero-panel", under the minimap): the human's hero by name, level, health, purse and
    /// what it is doing in words, with a button per stance and per focus. A click only enqueues
    /// <see cref="SetHeroStance"/> / <see cref="SetHeroFocus"/>; the hero is never ordered directly. Space jumps the
    /// camera to the hero. A short toast says when the hero dies or reaches a level (Hud.uxml "hero-toast").
    /// </summary>
    [DefaultExecutionOrder(106)]
    [RequireComponent(typeof(UIDocument))]
    public sealed class HeroPanel : MonoBehaviour
    {
        const float ToastSeconds = 4f;
        const int TicksPerSecond = 10;
        static readonly string[] StanceNames = { "Bold", "Steady", "Careful" };
        static readonly string[] FocusNames = { "Push", "Hunt", "Take points", "Guard" };
        static readonly string[] StanceKeys = { "bold", "steady", "careful" };
        static readonly string[] FocusKeys = { "push", "hunt", "points", "guard" };

        MatchRunner runner;
        PlacementController placement;
        UIDocument document;
        RtsCamera rtsCamera;
        VisualElement root, panel, hpFill;
        Label nameLabel, levelLabel, hpLabel, purseLabel, intentLabel, toast;
        readonly Button[] stanceButtons = new Button[3];
        readonly Button[] focusButtons = new Button[4];
        int shownStance = -1, shownFocus = -1, shownLevel = -1, shownHp = int.MinValue, shownMax = -1, shownPurse = -1;
        string shownIntent = "", shownName = "";
        bool shownPointsButton = true;
        int lastLevel = -1, lastMaxHp = 1;
        bool lastAlive = true, toastReady;
        float toastUntil;
        bool shownLaneWord;

        /// <summary>The team slot of the hero the panel shows and the buttons command (stream B).</summary>
        public int Slot { get; private set; }

        /// <summary>Shows and commands the human's hero in this slot; a slot outside the team is ignored.</summary>
        public void Select(int slot)
        {
            if (runner == null || runner.Match == null || slot < 0 || slot >= runner.Match.State.TeamSize || slot == Slot) return;
            Slot = slot;
            toastReady = false;
        }

        /// <summary>
        /// Selects the next slot (wrapping) whose hero is alive and moves the camera to it; with the whole team dead,
        /// selects the next slot and leaves the camera.
        /// </summary>
        public void CycleNext()
        {
            if (runner == null || runner.Match == null) return;
            var s = runner.Match.State;
            int n = s.TeamSize;
            if (n < 1) return;
            for (int k = 1; k <= n; k++)
            {
                int slot = (Slot + k) % n;
                if (HeroSystem.HeroUnit(s, Teams.At(s, runner.HumanPlayer, slot)) == null) continue;
                Select(slot);
                JumpToHero();
                return;
            }
            Select((Slot + 1) % n);
        }

        /// <summary>What the hero is doing, in words, for its mode; while dead, the respawn count in whole seconds (rounded up).</summary>
        public static string Intent(HeroState h) { return Intent(h.Mode, h.RespawnTicks); }

        static string Intent(HeroMode mode, int respawnTicks)
        {
            switch (mode)
            {
                case HeroMode.Fight: return "Fighting";
                case HeroMode.Retreat: return "Heading home to heal";
                case HeroMode.Defend: return "Guarding the town";
                case HeroMode.Dead: return "Respawning in " + ((respawnTicks + TicksPerSecond - 1) / TicksPerSecond) + " s";
                case HeroMode.Recall: return "Recalling to the hall";
                case HeroMode.Heal: return "Healing at the hall";
                case HeroMode.Rotate: return "Joining a fight";
                case HeroMode.Group: return "Waiting for the creeps";
                case HeroMode.Jungle: return "Clearing a camp";
                default: return "Pushing the lane";
            }
        }

        /// <summary>The Take points button is only useful on a map that has capture points.</summary>
        public static bool TakePointsVisible(MatchState s) { return s != null && s.Points != null && s.Points.Length > 0; }

        void Awake()
        {
            document = GetComponent<UIDocument>();
            runner = FindAnyObjectByType<MatchRunner>();
            placement = FindAnyObjectByType<PlacementController>();
            rtsCamera = FindAnyObjectByType<RtsCamera>();
        }

        void OnEnable() { if (runner != null) runner.MatchStarted += Bind; }

        void OnDisable() { if (runner != null) runner.MatchStarted -= Bind; root = null; }

        void Bind()
        {
            var doc = document != null ? document.rootVisualElement : null;
            if (doc == null || runner == null || runner.Match == null) return;
            root = doc;
            panel = doc.Q("hero-panel");
            panel.pickingMode = PickingMode.Position;
            hpFill = doc.Q("hero-hp-fill");
            hpFill.pickingMode = PickingMode.Ignore;
            nameLabel = doc.Q<Label>("hero-name"); levelLabel = doc.Q<Label>("hero-level");
            hpLabel = doc.Q<Label>("hero-hp"); purseLabel = doc.Q<Label>("hero-purse");
            intentLabel = doc.Q<Label>("hero-intent");
            toast = doc.Q<Label>("hero-toast");
            toast.pickingMode = PickingMode.Ignore;
            toast.AddToClassList("hidden");

            var stances = doc.Q("hero-stances"); stances.Clear();
            for (int i = 0; i < stanceButtons.Length; i++)
            {
                var stance = (HeroStance)i;
                stanceButtons[i] = AddButton(stances, "hero-stance-" + StanceKeys[i], StanceNames[i], () => SetStance(stance));
            }
            var focuses = doc.Q("hero-focuses"); focuses.Clear();
            for (int i = 0; i < focusButtons.Length; i++)
            {
                var focus = (HeroFocus)i;
                focusButtons[i] = AddButton(focuses, "hero-focus-" + FocusKeys[i], FocusNames[i], () => SetFocus(focus));
            }
            shownStance = shownFocus = shownLevel = shownMax = shownPurse = -1;
            shownHp = int.MinValue;
            shownIntent = shownName = "";
            shownPointsButton = true;
            toastReady = false;
            shownLaneWord = false;
            if (Slot >= runner.Match.State.TeamSize) Slot = 0;
        }

        static Button AddButton(VisualElement row, string name, string text, System.Action click)
        {
            var b = new Button(click) { focusable = false, name = name, text = text };
            b.ClearClassList();
            b.AddToClassList("hero-button");
            row.Add(b);
            return b;
        }

        /// <summary>Sends the selected hero this stance.</summary>
        public void SetStance(HeroStance stance)
        {
            if (runner == null || runner.Match == null || (placement != null && placement.InputBlocked)) return;
            runner.Enqueue(new SetHeroStance { Player = runner.HumanPlayer, Hero = Slot, Stance = stance });
        }

        /// <summary>Sends the selected hero this focus.</summary>
        public void SetFocus(HeroFocus focus)
        {
            if (runner == null || runner.Match == null || (placement != null && placement.InputBlocked)) return;
            runner.Enqueue(new SetHeroFocus { Player = runner.HumanPlayer, Hero = Slot, Focus = focus });
        }

        /// <summary>Moves the camera so the selected hero is in the middle of the view (does nothing while it is dead).</summary>
        public void JumpToHero()
        {
            if (runner == null || runner.Match == null) return;
            var s = runner.Match.State;
            var hero = HeroSystem.HeroUnit(s, Teams.At(s, runner.HumanPlayer, Slot));
            if (hero == null) return;
            if (rtsCamera == null) rtsCamera = FindAnyObjectByType<RtsCamera>();
            if (rtsCamera != null) rtsCamera.LookAt(WorldSpace.FromMilli(hero.Pos), rtsCamera.Height);
        }

        void LateUpdate()
        {
            if (root == null) Bind();
            if (root == null || runner.Match == null) return;
            var s = runner.Match.State;
            // The panel shows the selected hero; the roster strip shows the whole team.
            var h = Teams.At(s, runner.HumanPlayer, Slot);
            if (h == null) return;
            ReadHotkey();

            var heroes = runner.Match.Defs.heroes;
            if (heroes == null || h.Def < 0 || h.Def >= heroes.Count) { if (panel != null) panel.style.display = DisplayStyle.None; return; }
            var unit = HeroSystem.HeroUnit(s, h);
            bool alive = unit != null;
            if (alive) lastMaxHp = unit.MaxHp;
            int hp = alive ? unit.Hp : 0;
            int max = Mathf.Max(1, lastMaxHp);

            SetText(nameLabel, heroes[h.Def].name, ref shownName);
            if (h.Level != shownLevel) { levelLabel.text = "Level " + h.Level; shownLevel = h.Level; }
            if (hp != shownHp || max != shownMax)
            {
                hpLabel.text = hp + " / " + max;
                hpFill.style.width = Length.Percent(100f * hp / max);
                hpFill.EnableInClassList("low", hp * 100 < max * 35);
                shownHp = hp; shownMax = max;
            }
            int purse = h.Purse / 1000;
            if (purse != shownPurse) { purseLabel.text = purse.ToString(); shownPurse = purse; }
            SetText(intentLabel, alive ? Intent(h) : Intent(HeroMode.Dead, h.RespawnTicks), ref shownIntent);

            if ((int)h.Stance != shownStance)
            {
                for (int i = 0; i < stanceButtons.Length; i++) stanceButtons[i].EnableInClassList("current", i == (int)h.Stance);
                shownStance = (int)h.Stance;
            }
            if ((int)h.Focus != shownFocus)
            {
                for (int i = 0; i < focusButtons.Length; i++) focusButtons[i].EnableInClassList("current", i == (int)h.Focus);
                shownFocus = (int)h.Focus;
            }
            bool points = TakePointsVisible(s);
            if (points != shownPointsButton)
            {
                focusButtons[(int)HeroFocus.Points].EnableInClassList("hidden", !points);
                shownPointsButton = points;
            }

            bool laneWord = s.Map.Lanes != null && s.Map.Lanes.Length > 0;
            if (laneWord != shownLaneWord)
            {
                focusButtons[(int)HeroFocus.Push].text = laneWord ? "Lane" : FocusNames[(int)HeroFocus.Push];
                shownLaneWord = laneWord;
            }

            UpdateToast(h, alive);
        }

        void UpdateToast(HeroState h, bool alive)
        {
            if (!toastReady)
            {
                // The first reading after a bind is the starting state, not news.
                lastLevel = h.Level; lastAlive = alive; toastReady = true;
                return;
            }
            if (!alive && lastAlive) Say(runner.Match.State.TeamSize > 1 ? nameLabel.text + " died" : "Your hero died");
            else if (h.Level > lastLevel) Say(nameLabel.text + " reached level " + h.Level);
            lastLevel = h.Level; lastAlive = alive;
            if (toastUntil > 0f && Time.unscaledTime >= toastUntil)
            {
                toastUntil = 0f;
                toast.AddToClassList("hidden");
            }
        }

        void Say(string text)
        {
            toast.text = text;
            toast.RemoveFromClassList("hidden");
            toastUntil = Time.unscaledTime + ToastSeconds;
        }

        static void SetText(Label label, string text, ref string shown)
        {
            if (text == shown) return;
            label.text = text;
            shown = text;
        }

        // Space: find the hero. Not while typing into a text field.
        void ReadHotkey()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.spaceKey.wasPressedThisFrame) return;
            var focused = root.panel != null ? root.panel.focusController.focusedElement : null;
            if (focused is TextField) return;
            CycleNext();
        }
    }
}
