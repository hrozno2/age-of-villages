using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The end of the match and the pause menu. When the match has a winner it stops and the end screen shows Victory,
    /// Defeat or Draw for the human, how long the match lasted, and Play again (<see cref="MatchRunner.Restart"/>) and
    /// Quit. During a match Esc, when nothing nearer used it (placing, a selection, the board), opens a small menu that
    /// pauses the match: Resume, Resign, Quit. Both cover the screen, so the world takes no clicks behind them.
    /// </summary>
    [DefaultExecutionOrder(120)]
    [RequireComponent(typeof(UIDocument))]
    public sealed class EndScreen : MonoBehaviour
    {
        MatchRunner runner;
        PlacementController placement;
        BoardPanel board;
        UIDocument document;
        VisualElement endScreen, pauseMenu;
        Label title, subtitle, length;
        bool endShown;

        /// <summary>True while the pause menu is open.</summary>
        public bool MenuOpen { get; private set; }

        void Awake()
        {
            document = GetComponent<UIDocument>();
            runner = FindAnyObjectByType<MatchRunner>();
            placement = FindAnyObjectByType<PlacementController>();
            board = GetComponent<BoardPanel>();
        }

        void OnEnable() { if (runner != null) runner.MatchStarted += Bind; }

        void OnDisable() { if (runner != null) runner.MatchStarted -= Bind; endScreen = null; }

        void Bind()
        {
            var root = document != null ? document.rootVisualElement : null;
            if (root == null || runner == null || runner.Match == null) return;

            endScreen = root.Q("end-screen");
            endScreen.Clear();
            var card = Card(endScreen, "end-card");
            title = new Label { name = "end-title" };
            title.AddToClassList("end-card__title");
            subtitle = new Label { name = "end-subtitle" };
            subtitle.AddToClassList("end-card__subtitle");
            length = new Label { name = "end-length" };
            length.AddToClassList("end-card__length");
            card.Add(title); card.Add(subtitle); card.Add(Rule()); card.Add(length);
            var buttons = Buttons(card);
            buttons.Add(MenuButton("end-play-again", "Play again", PlayAgain, true));
            buttons.Add(MenuButton("end-quit", "Quit", Quit, false));

            pauseMenu = root.Q("pause-menu");
            pauseMenu.Clear();
            var menu = Card(pauseMenu, "pause-card");
            var heading = new Label("Paused");
            heading.AddToClassList("end-card__title");
            heading.AddToClassList("pause-card__title");
            menu.Add(heading);
            menu.Add(Rule());
            var column = new VisualElement();
            column.AddToClassList("pause-card__buttons");
            column.Add(MenuButton("pause-resume", "Resume", Resume, true));
            column.Add(MenuButton("pause-resign", "Resign", ResignMatch, false));
            column.Add(MenuButton("pause-quit", "Quit", Quit, false));
            menu.Add(column);

            endScreen.AddToClassList("hidden");
            pauseMenu.AddToClassList("hidden");
            endShown = false;
            MenuOpen = false;
        }

        static VisualElement Card(VisualElement screen, string cls)
        {
            var card = new VisualElement();
            card.AddToClassList("panel-paper");
            card.AddToClassList("end-card");
            card.AddToClassList(cls);
            screen.Add(card);
            return card;
        }

        static VisualElement Rule()
        {
            var r = new VisualElement();
            r.AddToClassList("info-card__rule");
            return r;
        }

        static VisualElement Buttons(VisualElement card)
        {
            var row = new VisualElement();
            row.AddToClassList("end-card__buttons");
            card.Add(row);
            return row;
        }

        static Button MenuButton(string name, string text, System.Action onClick, bool primary)
        {
            var b = new Button(onClick) { name = name, text = text, focusable = false };
            b.ClearClassList();
            b.AddToClassList("menu-button");
            if (primary) b.AddToClassList("menu-button--primary");
            return b;
        }

        void Update()
        {
            if (endScreen == null) Bind();
            if (endScreen == null) return;
            var s = runner.Match.State;

            if (s.Winner != Winner.None)
            {
                if (!endShown) ShowEnd(s);
                return;
            }
            if (endShown) HideEnd(); // a new match was started

            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame) return;
            int frame = Time.frameCount;
            if (MenuOpen) { Resume(); return; }
            if (placement != null && placement.EscapeUsedFrame == frame) return;
            if (board != null && board.EscapeUsedFrame == frame) return;
            OpenMenu();
        }

        /// <summary>Opens the pause menu and pauses the match.</summary>
        public void OpenMenu()
        {
            if (endScreen == null || runner.Match.State.Winner != Winner.None) return;
            MenuOpen = true;
            runner.Paused = true;
            pauseMenu.RemoveFromClassList("hidden");
        }

        /// <summary>Closes the pause menu and lets the match run.</summary>
        public void Resume()
        {
            if (!MenuOpen) return;
            MenuOpen = false;
            runner.Paused = false;
            pauseMenu.AddToClassList("hidden");
        }

        void ResignMatch()
        {
            runner.Enqueue(new Resign { Player = runner.HumanPlayer });
            Resume(); // the next tick applies it and the end screen follows
        }

        void PlayAgain()
        {
            runner.Restart();
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void ShowEnd(MatchState s)
        {
            endShown = true;
            if (MenuOpen) { MenuOpen = false; pauseMenu.AddToClassList("hidden"); }
            runner.Paused = true;
            if (board != null) board.CancelPick();

            int human = runner.HumanPlayer;
            bool won = (s.Winner == Winner.Player0 && human == 0) || (s.Winner == Winner.Player1 && human == 1);
            bool draw = s.Winner == Winner.Draw;
            title.text = draw ? "Draw" : won ? "Victory" : "Defeat";
            subtitle.text = s.Lane.Sundown
                ? (draw ? "Sundown: both towns hold the same structure health."
                    : won ? "Sundown: your town has more structure health left."
                    : "Sundown: the enemy town has more structure health left.")
                : draw ? "Both town halls fell together."
                : won ? (s.Players[1 - human].Resigned ? "The enemy gave up the fight." : "The enemy town hall has fallen.")
                : (s.Players[human].Resigned ? "You resigned." : "Your town hall has fallen.");
            int seconds = Mathf.RoundToInt(s.Tick * MatchRunner.TickSeconds);
            length.text = "Match length  " + (seconds / 60) + ":" + (seconds % 60).ToString("00");
            endScreen.EnableInClassList("victory", won && !draw);
            endScreen.EnableInClassList("defeat", !won && !draw);
            endScreen.RemoveFromClassList("hidden");
        }

        void HideEnd()
        {
            endShown = false;
            endScreen.AddToClassList("hidden");
        }
    }
}
