using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The end of the match and the pause menu. When the match has a winner it stops (a Town Hall that fell is seen to
    /// fall first) and the end screen shows Victory, Defeat or Draw for the human, how long the match lasted, and Play again (<see cref="MatchRunner.Restart"/>) and
    /// Quit. During a match Esc, when nothing nearer used it (placing, a selection, the board), opens a small menu that
    /// pauses the match: Resume, Save, Load (a list of the save slots), Settings, Wiki, Resign, Quit to main menu (autosaves). Both cover the screen, so the world takes no clicks behind them.
    /// </summary>
    [DefaultExecutionOrder(120)]
    [RequireComponent(typeof(UIDocument))]
    public sealed class EndScreen : MonoBehaviour
    {
        MatchRunner runner;
        PlacementController placement;
        BoardPanel board;
        LoadingCard loading;
        UIDocument document;
        VisualElement endScreen, pauseMenu, column;
        Label note;
        float noteUntil;
        Label title, subtitle, length;
        VisualElement summary; // loss-feedback round: "How it went"
        bool endShown;

        const float FallSeconds = 3f;
        bool wasOn; // the match was still being played a frame ago: its end happens before the player's eyes
        float endAt;

        /// <summary>The summary shown on the end screen now (null before the end), for tests.</summary>
        public MatchSummary Summary { get; private set; }

        /// <summary>The wiki while it is open, else null.</summary>
        public WikiPage Wiki { get; private set; }
        bool menuWasUp, wasPaused;

        /// <summary>True while the pause menu is open.</summary>
        public bool MenuOpen { get; private set; }

        void Awake()
        {
            document = GetComponent<UIDocument>();
            runner = FindAnyObjectByType<MatchRunner>();
            placement = FindAnyObjectByType<PlacementController>();
            board = GetComponent<BoardPanel>();
        }

        void OnEnable()
        {
            if (runner == null) return;
            runner.MatchStarted += Bind;
            runner.Notice += ShowNotice;
        }

        void OnDisable()
        {
            if (runner != null) { runner.MatchStarted -= Bind; runner.Notice -= ShowNotice; }
            endScreen = null;
        }

        /// <summary>The save and load line last shown, for tests.</summary>
        public string NoticeText { get { return note != null ? note.text : ""; } }

        void ShowNotice(string text)
        {
            if (note == null) return;
            note.text = text;
            note.RemoveFromClassList("hidden");
            // A load in progress stays up until the next notice replaces it.
            noteUntil = text.StartsWith("Loading") ? float.MaxValue : Time.unscaledTime + 4f;
        }

        void SendLog() { if (runner != null) BugReport.SendLog(runner); }

        void ShowMainButtons()
        {
            column.Clear();
            if (CampaignBattle.Fighting != null && runner != null && runner.Match != null && runner.Match.State.Mission.Spec != null)
            {
                // campaign: the battle's goal and where it stands, at the top of the pause menu.
                var goal = new Label("Goal: " + CampaignGoal.Goal(CampaignBattle.Fighting) + "\n" + CampaignGoal.Standing(runner)) { name = "pause-goal" };
                goal.AddToClassList("end-card__subtitle");
                column.Add(goal);
            }
            column.Add(MenuButton("pause-resume", "Resume", Resume, true));
            bool lesson = runner != null && runner.Mission != null; // a lesson is not saved, only left or played again
            if (!lesson) column.Add(MenuButton("pause-save", "Save", SaveQuick, false));
            if (!lesson) column.Add(MenuButton("pause-load", "Load", ShowLoadList, false));
            if (runner != null && runner.MayBeFast) column.Add(MenuButton("pause-speed", SpeedWords(), ToggleSpeed, false));
            column.Add(MenuButton("pause-settings", "Settings", ShowSettings, false));
            column.Add(MenuButton("pause-help", "Wiki", () => ShowWiki(null), false));
            column.Add(MenuButton("pause-bug", "Report a bug", () => BugReport.Open(runner), false));
            column.Add(MenuButton("pause-sendlog", "Send this match to the makers", SendLog, false));
            if (lesson)
            {
                column.Add(MenuButton("pause-lesson-again", "Start the lesson again", () => MatchLaunch.StartMission(runner.Mission), false));
                column.Add(MenuButton("pause-quit", "Leave the lesson", MatchLaunch.ToLessons, false));
                return;
            }
            // The two that give the match up are the danger variant (a red edge and their word), below the rest.
            column.Add(Danger(MenuButton("pause-resign", "Resign", ResignMatch, false)));
            if (CampaignBattle.Fighting != null) column.Add(Danger(MenuButton("pause-quit", "Leave the battle", CampaignBattle.Abandon, false)));
            else column.Add(MenuButton("pause-quit", runner != null && (runner.Lan || runner.Mission != null) ? "Leave" : "Save and leave", MatchLaunch.ToMenu, false));
        }

        /// <summary>The pause menu's buttons give way to the settings rows and Back.</summary>
        public void ShowSettings()
        {
            column.Clear();
            SettingsPanel.Build(column, ShowMainButtons, () => ShowWiki(WikiBook.Keys));
        }

        /// <summary>The wiki over everything, open at a page (null: the first). The match stands still (not over the network);
        /// closing it leaves everything as it was.</summary>
        public void ShowWiki(string page)
        {
            if (endScreen == null || Wiki != null || endShown || CardUp()) return;
            HoverCard.Hide();
            menuWasUp = runner.MenuUp; wasPaused = runner.Paused;
            runner.MenuUp = runner.Paused = true;
            pauseMenu.parent.Add(Wiki = new WikiPage(runner.Match, page, CloseWiki));
        }

        public void CloseWiki()
        {
            if (Wiki == null) return;
            Wiki.RemoveFromHierarchy();
            Wiki = null;
            runner.MenuUp = menuWasUp; runner.Paused = wasPaused;
        }

        // The page about what the pointer is on, else about the selected building.
        string PointedAt()
        {
            if (HoverCard.Open && HoverCard.Shown.Wiki != null) return HoverCard.Shown.Wiki;
            var b = placement != null ? TownTech.Find(runner.Match.State, placement.SelectedBuildingId) : null;
            return b != null ? "building:" + runner.Match.Defs.buildings[b.Def].id : null;
        }

        string SpeedWords() { return runner.Fast ? "Speed x2 is on" : "Speed x2"; }

        void ToggleSpeed()
        {
            runner.Fast = !runner.Fast;
            column.Q<Button>("pause-speed").text = SpeedWords();
        }

        // The match stands still under the menu: saved once is enough, so the button says so and rests.
        void SaveQuick()
        {
            var b = column.Q<Button>("pause-save");
            bool saved = runner.Save(SaveSlots.New());
            b.text = saved ? "Saved" : "Could not save";
            b.SetEnabled(!saved);
        }

        // The pause menu's buttons give way to the saves and Back.
        void ShowLoadList()
        {
            column.Clear();
            column.Add(new SaveList("load-", (name, words, click) => MenuButton(name, words, click, false), save => LoadSlot(save.Slot)));
            column.Add(MenuButton("load-back", "Back", ShowMainButtons, true));
        }

        void LoadSlot(string slot)
        {
            Resume();
            runner.Load(slot);
        }

        void Bind()
        {
            var root = document != null ? document.rootVisualElement : null;
            if (root == null || runner == null || runner.Match == null) return;

            CloseWiki();
            WikiPage.Open = page => ShowWiki(page ?? PointedAt());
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
            summary = new VisualElement { name = "end-summary" };
            summary.AddToClassList("end-summary");
            card.Add(summary);
            var buttons = Buttons(card);
            // campaign: a battle fought from the campaign map reports its winner and goes back to the map.
            if (CampaignBattle.Fighting != null)
                buttons.Add(MenuButton("end-campaign", "Back to the campaign", BackToCampaign, true));
            else
            {
                buttons.Add(MenuButton("end-play-again", "Play again", PlayAgain, true));
                buttons.Add(MenuButton("end-menu", "Main menu", MatchLaunch.ToMenu, false));
            }
            // cine: how the match ended, to watch if the player likes (never forced).
            buttons.Add(MenuButton("end-watch", Cine.CineData.File.text.showdownButton, WatchShowdown, false));
            buttons.Add(MenuButton("end-sendlog", "Send this match to the makers", SendLog, false));
            buttons.Add(MenuButton("end-quit", "Quit", Quit, false));

            pauseMenu = root.Q("pause-menu");
            pauseMenu.Clear();
            var menu = Card(pauseMenu, "pause-card");
            var heading = new Label("Paused");
            heading.AddToClassList("end-card__title");
            heading.AddToClassList("pause-card__title");
            menu.Add(heading);
            menu.Add(Rule());
            column = new VisualElement();
            column.AddToClassList("pause-card__buttons");
            menu.Add(column);
            ShowMainButtons();

            // "Saved", "Loading... n%", "Loaded: minute 12" or why a load failed, under the resource bar in the toast look.
            var top = root.Q("top");
            if (note == null)
            {
                note = new Label { name = "save-note", pickingMode = PickingMode.Ignore };
                note.AddToClassList("free-note");
                note.AddToClassList("hero-toast");
            }
            var toast = top.Q("hero-toast");
            if (note.parent != top) top.Insert(toast != null ? top.IndexOf(toast) + 1 : top.childCount, note);
            if (noteUntil < Time.unscaledTime) note.AddToClassList("hidden");

            endScreen.AddToClassList("hidden");
            pauseMenu.AddToClassList("hidden");
            endShown = wasOn = false;
            MenuOpen = runner.MenuUp = false;
            Hud(false);
        }

        static VisualElement Card(VisualElement screen, string cls)
        {
            var card = new VisualElement();
            card.AddToClassList("end-card");
            card.AddToClassList(cls);
            screen.Add(card);
            Wood.Nail(card); // the wooden board (Wood.uss)
            return card;
        }

        // Under a card's title: a thin cut across the board.
        static VisualElement Rule()
        {
            var r = new VisualElement { pickingMode = PickingMode.Ignore };
            r.AddToClassList("wood-rule");
            return r;
        }

        static Button Danger(Button b)
        {
            b.AddToClassList("menu-button--danger");
            return b;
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
            if (note != null && Time.unscaledTime > noteUntil && !note.ClassListContains("hidden")) note.AddToClassList("hidden");
            var s = runner.Match.State;

            if (s.Winner != Winner.None)
            {
                if (wasOn) { wasOn = false; endAt = Time.unscaledTime + (LookAtTheFall(s) ? FallSeconds : 0f); }
                if (!endShown && Time.unscaledTime >= endAt) ShowEnd(s);
                return;
            }
            wasOn = true;
            if (endShown) HideEnd(); // a new match was started
            if (CampaignBattle.Fighting != null && Time.unscaledTime > noteUntil && (Cine.CineDirector.Current == null || !Cine.CineDirector.Current.Playing)) { string news = CampaignGoal.News(runner); if (news != null) ShowNotice(news); }

            if (GameKeys.Wiki.Pressed && !(pauseMenu.panel.focusController.focusedElement is TextField)) WikiPage.Open(null);
            if (runner.WaitsForPlayer && !CardUp()) { runner.WaitsForPlayer = false; OpenMenu(); }

            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame || GameKeys.Listening) return;
            Escape(Time.frameCount);
        }

        // QA 2 I3: the load card ("Loading" or "This save no longer loads") owns the screen: Esc does nothing then.
        bool CardUp()
        {
            if (loading == null) loading = GetComponent<LoadingCard>();
            return loading != null && loading.Shown;
        }

        /// <summary>Esc in the match on this frame: closes the pause menu, else opens it, unless placing, the board or
        /// the load card used it.</summary>
        public void Escape(int frame)
        {
            if (CardUp()) return;
            if (Wiki != null) { CloseWiki(); return; }
            if (AskButton.CloseOnEscape()) return;
            if (MenuOpen) { Resume(); return; }
            if (placement != null && placement.EscapeUsedFrame == frame) return;
            if (board != null && board.EscapeUsedFrame == frame) return;
            if (HandView.CancelOnEscape(frame)) return; // the Sheriff's Hand: Esc drops the aim first
            if (AdvancedStats.CloseOnEscape(frame)) return; // UI declutter round: Esc closes the stats board first
            if (BuildBoardHud.CloseOnEscape(frame) || StreamBoard.CloseOnEscape() || DeepRacesHud.CloseOnEscape()) return; // the core game: its two boards, the bargains
            if (TownPlanPanel.CloseOnEscape(frame)) return; // then the Town plan checklist
            // then a hero's card, the team calls or the town drawer; in a lesson those are the lesson's, and Esc is the way out
            if (runner.Mission == null && MatchScreen.CloseOnEscape(frame)) return;
            if (placement != null && placement.EscapeCameLate()) return; // meant for what has just closed by itself
            OpenMenu();
        }

        /// <summary>Opens the pause menu and pauses the match.</summary>
        public void OpenMenu()
        {
            AskButton.CloseOnEscape();
            if (endScreen == null || runner.Match.State.Winner != Winner.None || CardUp()) return;
            MenuOpen = runner.MenuUp = true;
            runner.Paused = true;
            if (CampaignBattle.Fighting != null) ShowMainButtons(); // campaign: the goal's numbers as they are now
            HoverCard.Hide(); // a card shown before Esc would float over the menu
            pauseMenu.RemoveFromClassList("hidden");
            pauseMenu.BringToFront(); // over the panels the HUD parts add to the HUD after it (stats board, Town plan)
            HudSkin.Enter(pauseMenu.Q(className: "pause-card")); // HUD theme round
        }

        /// <summary>Closes the pause menu and lets the match run.</summary>
        public void Resume()
        {
            if (!MenuOpen) return;
            MenuOpen = runner.MenuUp = false;
            if (!CardUp()) runner.Paused = false;
            pauseMenu.AddToClassList("hidden");
            ShowMainButtons();
        }

        // One click asks, the second gives the match up.
        void ResignMatch()
        {
            var b = column.Q<Button>("pause-resign");
            if (b != null && b.text == "Resign") { b.text = "Sure? Click again to give up"; return; }
            runner.Enqueue(new Resign { Player = runner.HumanPlayer });
            Resume(); // the next tick applies it and the end screen follows
        }

        void BackToCampaign()
        {
            CampaignBattle.Finish(runner.Match.State.Winner, runner.HumanPlayer, runner.Session.Seed);
        }

        static void WatchShowdown()
        {
            var d = Cine.CineDirector.Current;
            if (d != null) d.PlayShowdown();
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

        // The Town Hall whose fall ended the match: the view goes there. False when none did (resigned, sundown, a goal) and
        // with more than two towns, where a fallen hall stays on the map as a ruin.
        bool LookAtTheFall(MatchState s)
        {
            var hall = s.Map.TownHalls[Sides.Won(s, runner.HumanPlayer) ? Sides.Rival(s, runner.HumanPlayer) : runner.HumanPlayer];
            if (MenuOpen || SeatSystem.Active(s) || s.Buildings.Exists(b => b.Origin.X == hall.X && b.Origin.Y == hall.Y && b.Hp > 0)) return false;
            MatchNews.Look(WorldSpace.FootprintCenter(hall, 3, 3));
            return true;
        }

        void ShowEnd(MatchState s)
        {
            CloseWiki();
            endShown = true;
            if (MatchLaunch.Guided) PlayerPrefs.SetInt(GameSettings.TutorialDoneKey, 1);
            if (MenuOpen) { MenuOpen = runner.MenuUp = false; pauseMenu.AddToClassList("hidden"); }
            runner.Paused = true;
            HoverCard.Hide();
            if (board != null) board.CancelPick();

            int human = runner.HumanPlayer;
            bool won = Sides.Won(s, human);
            bool draw = s.Winner == Winner.Draw;
            title.text = draw ? "Draw" : won ? "Victory" : "Defeat";
            bool five = s.Players.Length > 2; // the final battle: four towns against the city
            subtitle.text = five
                ? (draw ? "Nobody is left standing at the Spire."
                    : won ? "The city has fallen. Four towns stand in the ruins, and the lanterns are out."
                    : s.Lane.Sundown ? "Sundown: the city has outlasted the siege." : "The last of the four towns has fallen.")
                : CampaignGoal.EndLine(s, human) ?? (s.Lane.Sundown
                ? (draw ? "Sundown: both towns hold the same structure health."
                    : won ? "Sundown: your town has more structure health left."
                    : "Sundown: the enemy town has more structure health left.")
                : draw ? "Both town halls fell together."
                : won ? (s.Players[Sides.Rival(s, human)].Resigned ? "The enemy gave up the fight." : "The enemy town hall has fallen.")
                : (s.Players[human].Resigned ? "You resigned." : "Your town hall has fallen."));
            int seconds = Mathf.RoundToInt(s.Tick * MatchRunner.TickSeconds);
            length.text = "Match length  " + (seconds / 60) + ":" + (seconds % 60).ToString("00");
            ShowSummary(s, human, won && !draw);
            endScreen.EnableInClassList("victory", won && !draw);
            endScreen.EnableInClassList("defeat", !won && !draw);
            endScreen.RemoveFromClassList("hidden");
            endScreen.BringToFront();
            // HUD theme round: the docked panels step back (hidden), so the card owns the screen and covers nothing.
            Hud(true);
            HudSkin.Enter(endScreen.Q(className: "end-card"));
        }

        // Loss-feedback round: a few sentences on the biggest gaps (or what went well), then the table, you against them.
        void ShowSummary(MatchState s, int human, bool won)
        {
            summary.Clear();
            Summary = s.Players.Length == 2 ? MatchSummary.Of(s, runner.Match.Defs, human, won) : null;
            summary.EnableInClassList("hidden", Summary == null || Summary.Rows.Count == 0);
            if (s.Players.Length > 2) { ShowTowns(s, human); return; }
            if (Summary == null || Summary.Rows.Count == 0) return;
            var head = new Label(won ? "How it went: what went well" : "How it went");
            head.name = "end-summary-head";
            head.AddToClassList("end-summary__head");
            summary.Add(head);
            for (int i = 0; i < Summary.Lines.Count; i++)
            {
                var l = new Label(Summary.Lines[i]) { name = "end-summary-line-" + i };
                l.AddToClassList("end-summary__line");
                summary.Add(l);
            }
            var table = new VisualElement { name = "end-summary-table" };
            table.AddToClassList("end-summary__table");
            summary.Add(table);
            table.Add(SummaryRowElement("", "You", "Enemy", 0, true));
            foreach (var r in Summary.Rows) table.Add(SummaryRowElement(r.Name, r.Mine, r.Theirs, r.Better, false));
        }

        // The final battle: a row for each of the five towns, how it stood at the end and what its heroes did.
        void ShowTowns(MatchState s, int human)
        {
            summary.RemoveFromClassList("hidden");
            var head = new Label("The five towns") { name = "end-summary-head" };
            head.AddToClassList("end-summary__head");
            summary.Add(head);
            var table = new VisualElement { name = "end-summary-table" };
            table.AddToClassList("end-summary__table");
            summary.Add(table);
            table.Add(SummaryRowElement("", "Town hall", "Kills / deaths", 0, true));
            for (int i = 0; i < s.Players.Length; i++)
            {
                int p = i == s.Players.Length - 1 ? BlackSpire.City : BlackSpire.Corner(i); // the city last
                int kills = 0, deaths = 0;
                foreach (var h in s.Heroes) if (h.Owner == p) { kills += KillCredit.Kills(s, h); deaths += KillCredit.Deaths(s, h); }
                int at = s.Seats.OutAt[p] >= 0 ? Mathf.RoundToInt(s.Seats.OutAt[p] * MatchRunner.TickSeconds) : -1;
                string hall = at >= 0 ? "fell at " + at / 60 + ":" + (at % 60).ToString("00") : SiegeHud.HallPercent(s, runner.Match.Defs, p) + "% standing";
                table.Add(SummaryRowElement(SiegeHud.Name(s, runner.Match.Defs, p, human), hall, kills + " / " + deaths, 0, false));
            }
        }

        static VisualElement SummaryRowElement(string name, string mine, string theirs, int better, bool header)
        {
            var row = new VisualElement();
            row.AddToClassList("end-summary__row");
            if (header) row.AddToClassList("end-summary__row--head");
            var n = new Label(name); n.AddToClassList("end-summary__name"); row.Add(n);
            var a = new Label(HudArt.Sign(better) + mine); a.AddToClassList("end-summary__value"); row.Add(a);
            var b = new Label(theirs); b.AddToClassList("end-summary__value"); row.Add(b);
            a.EnableInClassList("end-summary__value--good", better > 0);
            a.EnableInClassList("end-summary__value--bad", better < 0);
            return row;
        }

        void HideEnd()
        {
            endShown = false;
            endScreen.AddToClassList("hidden");
            Hud(false);
        }

        // HUD theme round: "hud--ended" on #hud while the end screen shows (HudSkin.uss hides the regions under it).
        void Hud(bool ended)
        {
            var hud = endScreen != null ? endScreen.parent : null;
            if (hud != null) hud.EnableInClassList("hud--ended", ended);
        }
    }
}
