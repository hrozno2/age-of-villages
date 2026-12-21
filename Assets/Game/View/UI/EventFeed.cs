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
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class EventFeed : IHudPart
    {
        public const int MaxLines = 3;
        public const float LineSeconds = 6f, RepeatSeconds = 45f;
        const float AttachSeconds = 2f;

        sealed class Line { public NewsKind Kind; public string Key, Text, Icon, Button; public Action Go; public float Born; }

        sealed class Row { public VisualElement Box, Icon; public Label Text; public Button Do; public string IconClass; public Line Shown; }

        MatchRunner runner;
        VisualElement feed;
        MatchEvents events;
        readonly List<Line> lines = new List<Line>(); // oldest first
        readonly Row[] rows = new Row[MaxLines];
        readonly Dictionary<string, float> told = new Dictionary<string, float>();

        /// <summary>The part built last.</summary>
        public static EventFeed Current { get; private set; }

        /// <summary>How many lines show now (for tests).</summary>
        public int Count { get { return lines.Count; } }

        /// <summary>The words of line i, the newest first; "" when there is none (for tests).</summary>
        public string TextOf(int i) { return i >= 0 && i < lines.Count ? lines[lines.Count - 1 - i].Text : ""; }

        public void Build(VisualElement root, MatchRunner runner)
        {
            Current = this;
            this.runner = runner;
            feed = root.Q("event-feed");
            feed.Clear();
            lines.Clear();
            told.Clear();
            for (int i = 0; i < rows.Length; i++)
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

        bool Add(NewsKind kind, string key, string text, string button, Action go, string icon, float again)
        {
            if (feed == null || string.IsNullOrEmpty(text)) return false;
            float now = ViewClock.Time;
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

        void OnEvent(MatchEvent e)
        {
            int me = runner != null ? runner.HumanPlayer : 0;
            bool mine = e.Side == me;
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
                    if (!mine || !e.Ask || (e.AskItem < 0 && e.AskBuilding < 0 && e.AskUnit < 0)) break;
                    var ask = e;
                    Post(NewsKind.Brass, "ask:" + e.HeroDef, e.Text, "Show", () => AskJump.Go(runner, ask), Face(e));
                    break;
                case MatchEventKind.Call: Say(e, NewsKind.Grey, e.Sub); break;
                case MatchEventKind.BossTaken: Say(e, NewsKind.Grey, "icon-i-boss"); break;
                case MatchEventKind.Supplies: case TownPlanLines.QuestEvent: Say(e, NewsKind.Grey, "icon-i-check"); break;
                case MatchEventKind.HighNoon: case MatchEventKind.Sundown: case WeatherHud.WeatherEvent: Say(e, NewsKind.Grey, "icon-i-sun"); break;
                default: Say(e, NewsKind.Grey, "icon-i-alert"); break;
            }
        }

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
