using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>How much a message matters: good to know, you can do something, you are losing something now.</summary>
    public enum NewsKind { Grey, Brass, Red }

    /// <summary>
    /// The one place for messages (Hud.uxml "event-feed", over the minimap): at most three lines, the newest at the
    /// bottom, each gone after six seconds. A line is one sentence with a coloured left edge (red: you are losing
    /// something now; brass: you can do something; grey: good to know) and at most one button; a click on the line does
    /// what its button does. Red pushes grey out, and a grey line never pushes out a louder one. The same fact is not told
    /// twice within <see cref="RepeatSeconds"/> (a fact is its key, whatever the numbers in it). Match events
    /// (<see cref="MatchEvents"/>) come in here by themselves; everything else says its piece with <see cref="Post"/>,
    /// mostly through <see cref="MatchNews"/>. Hero chat is spoken over the hero's head (<see cref="HeroSpeech"/>), only a
    /// request comes here. The three rows are made once and refilled only when a line comes or goes.
    /// The core game (<see cref="CoreScreen"/>) keeps the list as its log instead: every event is a line there
    /// (<see cref="Voice"/> has the words), scrollable back over the last <see cref="LogLines"/> lines, the newest at the
    /// bottom. It is closed until the player presses its button in the row under it (<see cref="StreamHud"/>), which counts
    /// what came since; only the deputy of the guided first match opens it by itself.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class EventFeed : IHudPart
    {
        public const int MaxLines = 3, LogLines = 40;
        public const string LogName = "news-log";
        public const float LineSeconds = 6f, RepeatSeconds = 45f;
        /// <summary>The core game's log (owner, 23 Dec: "the tips should be more sparse, and not spam the player"): no
        /// advice in a match's first QuietSeconds, then at most one advice line every AdviceGapSeconds (match time).</summary>
        public const int QuietSeconds = 60, AdviceGapSeconds = 45;
        int lastAdviceTick = int.MinValue / 2;
        const float AttachSeconds = 2f;

        sealed class Line { public NewsKind Kind; public string Key, Text, Icon, Button, Name; public Action Go; public float Born; public NewsButton[] More; public bool Old; }

        sealed class Row { public VisualElement Box, Icon; public Label Text; public Button Do; public string IconClass; public Line Shown; public readonly List<Button> Buttons = new List<Button>(); }

        MatchRunner runner;
        Match boundTo;
        VisualElement feed;
        MatchEvents events;
        readonly List<Line> lines = new List<Line>(); // oldest first
        readonly Row[] rows = new Row[MaxLines];
        readonly Dictionary<string, float> told = new Dictionary<string, float>();
        // The core game's log: its scroll view, its rows in line order, the rows put by, the first line not dimmed yet.
        bool log;
        ScrollView scroll;
        readonly List<Row> logRows = new List<Row>(), spare = new List<Row>();
        int firstBright;
        EventCallback<GeometryChangedEvent> onLaidOut;
        // The window keeps to the newest line until the player scrolls back, and again once they scroll to the end.
        bool follow = true, setting;

        /// <summary>The part built last.</summary>
        public static EventFeed Current { get; private set; }

        /// <summary>How many lines show now (for tests).</summary>
        public int Count { get { return lines.Count; } }

        /// <summary>The words of line i, the newest first; "" when there is none (for tests).</summary>
        public string TextOf(int i) { return i >= 0 && i < lines.Count ? lines[lines.Count - 1 - i].Text : ""; }

        /// <summary>Whether the list is the core game's log (for tests).</summary>
        public bool Log { get { return log; } }

        /// <summary>Whether the core game's log is open, and how many lines came since it was.</summary>
        public bool Open { get; private set; }
        public int Unread { get; private set; }
        bool openedByGuide;

        public void SetOpen(bool on)
        {
            if (!log) return;
            Open = on;
            Unread = 0;
            openedByGuide = false;
            scroll.EnableInClassList("hidden", !on);
        }

        public void Build(VisualElement root, MatchRunner runner)
        {
            Current = this;
            this.runner = runner;
            var place = root.Q("event-feed");
            if (place == feed && boundTo == runner.Match) return; // the HUD only binds again (a changed key): what was said stays
            feed = place; boundTo = runner.Match;
            feed.Clear();
            lines.Clear();
            told.Clear();
            logRows.Clear(); spare.Clear(); firstBright = 0;
            log = CoreScreen.On(runner);
            feed.EnableInClassList("event-feed--log", log);
            if (log)
            {
                feed.pickingMode = PickingMode.Position;
                scroll = new ScrollView(ScrollViewMode.Vertical) { name = LogName, horizontalScrollerVisibility = ScrollerVisibility.Hidden };
                scroll.AddToClassList("news-log");
                feed.Add(scroll);
                // The newest line is shown once the window has laid it out (its place is known only then).
                if (onLaidOut == null) onLaidOut = OnLaidOut;
                scroll.contentContainer.RegisterCallback(onLaidOut);
                scroll.verticalScroller.valueChanged += OnScrolled;
                follow = true;
                SetOpen(false);
            }
            else feed.pickingMode = PickingMode.Ignore;
            for (int i = 0; i < rows.Length && !log; i++)
            {
                int k = i;
                var r = rows[i] = new Row();
                r.Box = HudArt.Box("news hidden", feed, "news-" + i);
                r.Icon = HudArt.Icon(null, "news__icon");
                r.Box.Add(r.Icon);
                r.Text = HudArt.Text("", "news__text", r.Box, "news-text-" + i);
                r.Do = new Button(() => Press(k)) { name = "news-do-" + i, focusable = false, text = "" };
                r.Do.ClearClassList();
                r.Do.AddToClassList("news__do");
                r.Box.Add(r.Do);
                r.Box.RegisterCallback<ClickEvent>(e => { if (!(e.target is Button)) Press(k); });
                // Two lines at most on the rail: the whole of a long one in its hover card.
                HoverCard.Attach(r.Box, () => r.Shown != null && r.Text.text.Length > 60 ? new CardInfo { Title = r.Shown.Text } : null);
            }
            if (events != null) events.Raised -= OnEvent;
            events = MatchEvents.Current;
            if (events != null) events.Raised += OnEvent;
            lastAdviceTick = int.MinValue / 2;
        }

        void Press(int row)
        {
            var l = rows[row].Shown;
            if (l == null || l.Go == null) return;
            lines.Remove(l); // answered: it need not stay
            var go = l.Go;
            Fill();
            go();
        }

        /// <summary>
        /// Says something in the list; false when it was said too lately or louder lines hold all three rows. The same key
        /// again while its line shows only updates the words. button and go: the one thing to press, and what it does (a
        /// null button with a go still makes the line clickable).
        /// </summary>
        public static bool Post(NewsKind kind, string key, string text, string button = null, Action go = null, string icon = null, float again = RepeatSeconds)
        {
            return Current != null && Current.Add(kind, key, text, button, go, icon, again);
        }

        /// <summary>
        /// As <see cref="Post"/>, with up to three named buttons on the line (the core game's log shows them all; the
        /// normal list only the first).
        /// </summary>
        public static bool PostButtons(NewsKind kind, string key, string text, string icon, float again, params NewsButton[] buttons)
        {
            var f = Current;
            if (f == null) return false;
            var first = buttons != null && buttons.Length > 0 ? buttons[0] : default(NewsButton);
            bool added = f.Add(kind, key, text, first.Text, first.Go, icon, again);
            var l = f.Find(key);
            if (l == null) return added;
            l.Name = first.Name;
            l.More = buttons != null && buttons.Length > 1 ? buttons : null;
            f.Fill();
            if (f.log && !f.Open) { f.SetOpen(true); f.openedByGuide = true; } // only the guided match's deputy speaks with several buttons
            return added;
        }

        /// <summary>Takes the buttons off the line with this key, the words stay (a tip answered, a step done).</summary>
        public static void Retire(string key)
        {
            var f = Current;
            var l = f != null ? f.Find(key) : null;
            if (l == null || (l.Go == null && l.More == null)) return;
            l.Button = null; l.Go = null; l.More = null; l.Name = null;
            f.Fill();
            if (f.openedByGuide) f.SetOpen(false);
        }

        Line Find(string key)
        {
            for (int i = lines.Count - 1; i >= 0; i--) if (lines[i].Key == key) return lines[i];
            return null;
        }

        /// <summary>The answer to the player's last press, while its line is bright; else null.</summary>
        public string Answer
        {
            get
            {
                for (int i = lines.Count - 1; i >= firstBright; i--) if (lines[i].Key.StartsWith("answer:", StringComparison.Ordinal)) return lines[i].Text;
                return null;
            }
        }

        /// <summary>Whether a line with this key is in the list.</summary>
        public static bool Shows(string key) { return Current != null && Current.Find(key) != null; }

        /// <summary>Puts a button on the newest line if it has none and has only just come (the replay of what it tells).</summary>
        public static bool Attach(string button, Action go)
        {
            var f = Current;
            if (f == null || f.lines.Count == 0) return false;
            var l = f.lines[f.lines.Count - 1];
            if (l.Button != null || ViewClock.Time - l.Born > AttachSeconds) return false;
            l.Button = button; l.Go = go;
            f.Fill();
            return true;
        }

        /// <summary>Takes that button off every line again (the replay it plays is no longer offered).</summary>
        public static void Detach(string button)
        {
            var f = Current;
            if (f == null) return;
            foreach (var l in f.lines) if (l.Button == button) { l.Button = null; l.Go = null; }
            f.Fill();
        }

        bool Add(NewsKind kind, string key, string text, string button, Action go, string icon, float again)
        {
            if (feed == null || string.IsNullOrEmpty(text)) return false;
            float now = ViewClock.Time;
            if (log) return AddToLog(kind, key, text, button, go, icon, again, now);
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].Key != key) continue;
                if (lines[i].Text == text) return false;
                lines[i].Text = text; lines[i].Button = button; lines[i].Go = go;
                Fill();
                return false;
            }
            if (told.TryGetValue(key, out float last) && now - last < again && now >= last) return false;
            if (lines.Count >= MaxLines)
            {
                int out0 = -1;
                for (int i = 0; i < lines.Count; i++)
                    if (lines[i].Kind <= kind && (out0 < 0 || lines[i].Kind < lines[out0].Kind)) out0 = i;
                if (out0 < 0) return false;
                lines.RemoveAt(out0);
            }
            told[key] = now;
            lines.Add(new Line { Kind = kind, Key = key, Text = text, Button = button, Go = go, Icon = icon, Born = now });
            Fill();
            return true;
        }

        // The log: the same fact again while it may not be told anew only changes its line's words and button.
        bool AddToLog(NewsKind kind, string key, string text, string button, Action go, string icon, float again, float now)
        {
            var same = Find(key);
            if (Advice(kind, key) && same == null && !AdviceNow(key)) return false; // the source tries again later
            bool recent = told.TryGetValue(key, out float last) && now - last < again && now >= last;
            if (recent)
            {
                if (same == null || (same.Text == text && same.Button == button)) return false;
                same.Text = text; same.Button = button; same.Go = go;
                Fill();
                return false;
            }
            told[key] = now;
            if (same != null) { same.Button = null; same.Go = null; same.More = null; same.Name = null; Fill(); } // the newest line of it has the button
            if (lines.Count >= LogLines)
            {
                int old = Mathf.Max(0, lines.FindIndex(l => l.Kind == NewsKind.Grey)); // small talk goes before a loss
                lines.RemoveAt(old);
                var r0 = logRows[old];
                logRows.RemoveAt(old);
                r0.Box.RemoveFromHierarchy();
                spare.Add(r0);
                if (firstBright > old) firstBright--;
            }
            lines.Add(new Line { Kind = kind, Key = key, Text = text, Button = button, Go = go, Icon = icon, Born = now });
            var r = spare.Count > 0 ? spare[spare.Count - 1] : NewLogRow();
            if (spare.Count > 0) spare.RemoveAt(spare.Count - 1);
            logRows.Add(r);
            scroll.Add(r.Box);
            r.Box.name = "news-" + (lines.Count - 1);
            Show(r, lines[lines.Count - 1]);
            if (!Open) Unread++;
            return true;
        }

        /// <summary>A line of advice: not red, not something that happened in the match (those keys start with its
        /// number), not the answer to a click, not what the game says itself (a save, a battle's goal, a replay to watch).</summary>
        static bool Advice(NewsKind kind, string key)
        {
            return kind != NewsKind.Red && !string.IsNullOrEmpty(key) && !char.IsDigit(key[0]) && key != "refused" && key != "goal" && !key.StartsWith("save:") && !key.StartsWith("answer:") && !key.StartsWith("watch:");
        }

        // The guided first match's own tips keep their own pace (GuideHud) and hold the rest back; other advice waits for
        // the quiet start and the gap, and the Tips setting turns it off.
        bool AdviceNow(string key)
        {
            var m = runner != null ? runner.Match : null;
            int tick = m != null ? m.State.Tick : 0;
            bool guide = key.StartsWith("guide:");
            bool quiet = tick < QuietSeconds * 10;
            if (!guide && (!GameSettings.Tips || quiet || tick - lastAdviceTick < AdviceGapSeconds * 10)) return false;
            lastAdviceTick = tick;
            return true;
        }

        void OnLaidOut(GeometryChangedEvent e) { if (follow) ShowNewest(); }

        void OnScrolled(float y)
        {
            if (setting || scroll == null) return;
            follow = y >= scroll.contentContainer.layout.height - scroll.contentViewport.layout.height - 4f;
        }

        // The newest line in the window: its first words, when it is longer than the window.
        void ShowNewest()
        {
            if (scroll == null || logRows.Count == 0) return;
            var last = logRows[logRows.Count - 1].Box.layout;
            float window = scroll.contentViewport.layout.height;
            if (float.IsNaN(last.yMax) || float.IsNaN(window)) return;
            // The first line that still lets the newest one in whole stands at the top edge, so no line is cut there;
            // what is left over is empty space under the newest.
            float top = 0f;
            for (int i = 0; i < logRows.Count && last.yMax - top > window; i++) top = logRows[i].Box.layout.y;
            scroll.contentContainer.style.minHeight = top + window;
            setting = true;
            scroll.verticalScroller.highValue = top;
            scroll.scrollOffset = new Vector2(0f, top);
            setting = false;
        }

        Row NewLogRow()
        {
            var r = new Row();
            r.Box = HudArt.Box("news news--log", null);
            r.Icon = HudArt.Icon(null, "news__icon");
            r.Box.Add(r.Icon);
            r.Text = HudArt.Text("", "news__text", r.Box);
            r.Box.RegisterCallback<ClickEvent>(e => { if (!(e.target is Button) && r.Shown != null && r.Shown.Go != null) r.Shown.Go(); });
            if (onLaidOut == null) onLaidOut = OnLaidOut;
            r.Box.RegisterCallback(onLaidOut); // a reused row moves to the end: the content's size may not change
            HoverCard.Attach(r.Box, () => r.Shown != null && r.Text.text.Length > 70 ? new CardInfo { Title = r.Shown.Text } : null);
            return r;
        }

        // A log row's button i: made once, reused; its name and words from the line.
        Button LogButton(Row r, int i)
        {
            while (r.Buttons.Count <= i)
            {
                int k = r.Buttons.Count;
                var b = new Button(() => PressLog(r, k)) { focusable = false, text = "" };
                b.ClearClassList();
                b.AddToClassList("news__do");
                r.Box.Add(b);
                r.Buttons.Add(b);
            }
            return r.Buttons[i];
        }

        static void PressLog(Row r, int i)
        {
            var l = r.Shown;
            if (l == null) return;
            if (l.More != null) { if (i < l.More.Length && l.More[i].Go != null) l.More[i].Go(); }
            else if (i == 0 && l.Go != null) l.Go();
        }

        void Show(Row r, Line l)
        {
            r.Shown = l;
            r.Box.EnableInClassList("news--red", l.Kind == NewsKind.Red);
            r.Box.EnableInClassList("news--brass", l.Kind == NewsKind.Brass);
            r.Box.EnableInClassList("news--link", l.Go != null);
            r.Box.EnableInClassList("news--old", l.Old);
            r.Box.EnableInClassList("news--wide", l.More != null || l.Text.Length > 45); // the buttons go under the words
            if (r.Text.text != l.Text) r.Text.text = l.Text;
            if (r.IconClass != l.Icon)
            {
                if (r.IconClass != null) r.Icon.RemoveFromClassList(r.IconClass);
                if (l.Icon != null) r.Icon.AddToClassList(l.Icon);
                r.IconClass = l.Icon;
            }
            r.Icon.EnableInClassList("hidden", l.Icon == null);
            int n = l.More != null ? l.More.Length : l.Button != null ? 1 : 0;
            for (int i = 0; i < Mathf.Max(n, r.Buttons.Count); i++)
            {
                var b = LogButton(r, i);
                bool on = i < n;
                b.EnableInClassList("hidden", !on);
                if (!on) { b.name = ""; continue; }
                string words = l.More != null ? l.More[i].Text : l.Button;
                string name = l.More != null ? l.More[i].Name : l.Name;
                if (b.text != words) b.text = words;
                b.name = name ?? "";
            }
        }

        void OnEvent(MatchEvent e)
        {
            int me = runner != null ? runner.HumanPlayer : 0;
            bool mine = e.Side == me;
            if (log) { Tell(e, me); return; }
            switch (e.Kind)
            {
                case MatchEventKind.HeroDied: Say(e, NewsKind.Grey, "icon-i-death"); break;
                case MatchEventKind.HeroLevel: if (mine) Say(e, NewsKind.Grey, "icon-i-sun"); break; // theirs is on the scoreboard
                // These come up large in the middle (Announcer), and the list does not say them again.
                case MatchEventKind.TowerFell: case MatchEventKind.BossRisen: break;
                case MatchEventKind.Signature: if (!Announcer.Large(e)) Say(e, NewsKind.Grey, "icon-i-lead"); break;
                // MatchNews says which building is hit, with the way there; only a lost wagon comes as an event alone.
                case MatchEventKind.TownAttack: if (e.Text == "Supply wagon lost") Say(e, NewsKind.Red, "icon-i-alert"); break;
                case MatchEventKind.Chat:
                    if (mine && Asks(e)) Ask(e);
                    break;
                case MatchEventKind.Call: Say(e, NewsKind.Grey, e.Sub); break;
                case MatchEventKind.BossTaken: Say(e, NewsKind.Grey, "icon-i-boss"); break;
                case MatchEventKind.Supplies: case TownPlanLines.QuestEvent: Say(e, NewsKind.Grey, "icon-i-check"); break;
                case MatchEventKind.HighNoon: case MatchEventKind.Sundown: Say(e, NewsKind.Grey, "icon-i-sun"); break;
                case WeatherHud.WeatherEvent: Say(e, NewsKind.Grey, "icon-i-sun"); break;
                default: Say(e, NewsKind.Grey, "icon-i-alert"); break;
            }
        }

        // The core game: every event is a line, in the words and with the button of the one table (Voice). Hero talk too,
        // ours only.
        void Tell(MatchEvent e, int me)
        {
            if (e.Kind == MatchEventKind.HeroLevel) return;
            if (e.Kind == MatchEventKind.Chat)
            {
                if (e.Side != me) return;
                if (Asks(e)) Ask(e);
                else Post(NewsKind.Grey, "chat:" + e.HeroDef + ":" + e.Text, e.Text, null, null, Face(e), 20f);
                return;
            }
            var how = Voice.Of(e, me);
            // A tower is told every time; the weather, which stands under the clock while it blows, once.
            float again = e.Kind >= MatchEventKind.TowerHit && e.Kind <= MatchEventKind.HelpNeeded && e.Kind != MatchEventKind.TownHit || e.Kind == MatchEventKind.TowerFell ? 0f : e.Kind == WeatherHud.WeatherEvent ? float.MaxValue : RepeatSeconds;
            string key = (int)e.Kind + ":" + e.Side + ":" + e.HeroDef + ":" + e.Text, button = Voice.Button(how, e, runner), call = Voice.Defence(how, e, runner);
            var go = Voice.Do(how.Act, e, runner);
            if (!Post(how.Kind, key, Voice.Words(how, e), button, go, Face(e) ?? how.Icon, again) || call == null) return;
            Find(key).More = new[] { new NewsButton(null, button, go), new NewsButton(null, call, () => StreamControls.AllTo(runner, e.Lane)) };
            Fill();
        }

        static bool Asks(MatchEvent e) { return e.Ask && (e.AskItem >= 0 || e.AskBuilding >= 0 || e.AskUnit >= 0); }

        void Ask(MatchEvent e) { Post(NewsKind.Brass, "ask:" + e.HeroDef, e.Text, "Show", () => AskJump.Go(runner, e), Face(e)); }

        string Face(MatchEvent e)
        {
            return e.HeroDef >= 0 && runner != null && runner.Match != null ? HudArt.Portrait(runner.Match.Defs, e.HeroDef) : null;
        }

        void Say(MatchEvent e, NewsKind kind, string icon)
        {
            Action go = null;
            if (e.At != Vector3.zero) { var at = e.At; go = () => MatchNews.Look(at); }
            Post(kind, (int)e.Kind + ":" + e.Side + ":" + e.HeroDef + ":" + e.Text, Sentence(e.Text), null, go, Face(e) ?? icon);
        }

        /// <summary>Words in capitals ("HIGH NOON") as a line of normal letters.</summary>
        public static string Sentence(string text)
        {
            if (string.IsNullOrEmpty(text) || text.ToUpperInvariant() != text) return text;
            return char.ToUpperInvariant(text[0]) + text.Substring(1).ToLowerInvariant();
        }

        public void Refresh()
        {
            if (feed == null) return;
            if (events != MatchEvents.Current)
            {
                if (events != null) events.Raised -= OnEvent;
                events = MatchEvents.Current;
                if (events != null) events.Raised += OnEvent;
            }
            float now = ViewClock.Time;
            if (log)
            {
                // Older lines dim; nothing goes. One look at the oldest bright line a frame.
                while (firstBright < lines.Count && now - lines[firstBright].Born >= LineSeconds)
                {
                    lines[firstBright].Old = true;
                    logRows[firstBright].Box.AddToClassList("news--old");
                    firstBright++;
                }
                return;
            }
            bool changed = false;
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                if (now - lines[i].Born < LineSeconds) continue;
                lines.RemoveAt(i);
                changed = true;
            }
            if (changed) Fill();
        }

        void Fill()
        {
            if (log) { for (int i = 0; i < logRows.Count && i < lines.Count; i++) Show(logRows[i], lines[i]); return; }
            for (int i = 0; i < rows.Length; i++)
            {
                var r = rows[i];
                // The newest on top; the older ones under it, fading.
                var l = i < lines.Count ? lines[lines.Count - 1 - i] : null;
                r.Shown = l;
                r.Box.EnableInClassList("hidden", l == null);
                if (l == null) continue;
                r.Box.EnableInClassList("news--older", i == 1);
                r.Box.EnableInClassList("news--oldest", i >= 2);
                r.Box.EnableInClassList("news--red", l.Kind == NewsKind.Red);
                r.Box.EnableInClassList("news--brass", l.Kind == NewsKind.Brass);
                r.Box.EnableInClassList("news--link", l.Go != null);
                r.Box.pickingMode = l.Go != null ? PickingMode.Position : PickingMode.Ignore;
                if (r.Text.text != l.Text) r.Text.text = l.Text;
                if (r.IconClass != l.Icon)
                {
                    if (r.IconClass != null) r.Icon.RemoveFromClassList(r.IconClass);
                    if (l.Icon != null) r.Icon.AddToClassList(l.Icon);
                    r.IconClass = l.Icon;
                }
                r.Icon.EnableInClassList("hidden", l.Icon == null);
                r.Do.EnableInClassList("hidden", l.Button == null);
                if (l.Button != null && r.Do.text != l.Button) r.Do.text = l.Button;
            }
        }
    }

    /// <summary>A button on a line of the list: its element name (for tests and the guide), its words, what it does.</summary>
    public struct NewsButton
    {
        public string Name, Text;
        public Action Go;
        public NewsButton(string name, string text, Action go) { Name = name; Text = text; Go = go; }
    }

    /// <summary>
    /// wiring: a click on a hero's request in the feed goes to the thing it asks for: the Hero Shop for an item, the
    /// hall's card (its tier purchase) for a hall tier, the build bar's button for a building (and starts placing it),
    /// the board with a token of the unit in hand for bonded creeps.
    /// </summary>
    public static class AskJump
    {
        public static void Go(MatchRunner runner, MatchEvent e)
        {
            if (runner == null || runner.Match == null) return;
            var s = runner.Match.State;
            var placement = UnityEngine.Object.FindAnyObjectByType<PlacementController>();
            var hud = UnityEngine.Object.FindAnyObjectByType<HudController>();
            if (e.AskUnit >= 0)
            {
                var board = UnityEngine.Object.FindAnyObjectByType<BoardPanel>();
                if (board == null) return;
                board.SetOpen(true);
                board.Pick(e.AskUnit, -1);
                return;
            }
            if (e.AskBuilding >= 0)
            {
                if (hud != null && hud.BuildBar != null && hud.BuildBar.Reveal(e.AskBuilding))
                {
                    if (hud.State != null) hud.State.SetCollapsed(false);
                    if (placement != null && !placement.InputBlocked && !(placement.Active && placement.Def == e.AskBuilding)) placement.Begin(e.AskBuilding);
                }
                return;
            }
            if (placement == null) return;
            if (e.AskTier)
            {
                int hall = s.Occupancy.BuildingAt(s.Map.TownHalls[runner.HumanPlayer]);
                if (hall != 0) placement.Select(hall);
                return;
            }
            var shop = ShopSystem.BuildingOf(s, runner.HumanPlayer);
            if (shop != null) placement.Select(shop.Id);
        }
    }
}
