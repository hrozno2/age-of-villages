using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The wanted-poster banner under the score header (Hud.uxml "announce"): one at a time, 3 seconds each, the rest
    /// queue; the queue waits while the scoreboard is held. Kinds: Tower destroyed / Tower lost, the Thunderbird has
    /// risen / is taken, High noon, Sundown, Town under attack, the weather coming on and passing. The ink follows who the news is good for (your side,
    /// theirs, neutral, or the noon tint). Takes over v1's town-alert label and hero toast, which stay in the
    /// document (hidden) for the code and tests that read them. Fed by <see cref="MatchEvents"/>.
    /// </summary>
    public sealed class Announcer : IHudPart
    {
        public const float ShowSeconds = 3f;
        const int MaxQueue = 4;

        MatchRunner runner;
        VisualElement region, poster, hud;
        Label title, sub;
        VisualElement icon;
        string iconClass;
        MatchEvents events;
        readonly Queue<MatchEvent> queue = new Queue<MatchEvent>();
        float shownUntil = -1f;

        /// <summary>The poster's title now, or "" when none shows (for tests).</summary>
        public string Showing { get { return poster != null && !poster.ClassListContains("hidden") ? title.text : ""; } }

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.runner = runner;
            hud = root.Q("hud") ?? root;
            region = root.Q("announce");
            var old = region.Q("poster");
            if (old != null) old.RemoveFromHierarchy();
            poster = HudArt.Box("poster hidden", region, "poster");
            icon = HudArt.Icon(null, "poster__icon");
            poster.Add(icon);
            var words = HudArt.Box("poster__words", poster);
            title = HudArt.Text("", "poster__title", words, "poster-title");
            sub = HudArt.Text("", "poster__sub", words);
            queue.Clear();
            shownUntil = -1f;
            if (events != null) events.Raised -= OnEvent;
            events = MatchEvents.Current;
            if (events != null) events.Raised += OnEvent;
        }

        void OnEvent(MatchEvent e)
        {
            switch (e.Kind)
            {
                case MatchEventKind.TowerFell: case MatchEventKind.BossRisen: case MatchEventKind.BossTaken:
                // cine: High noon is declared by its own banner (Cine.CineNoonBanner), not by a poster here.
                case MatchEventKind.Sundown: case MatchEventKind.TownAttack:
                case TownPlanLines.QuestEvent: // loop-town: a sidequest done
                case MatchEventKind.Supplies: // loop-shop round
                case MatchEventKind.Signature: // hero paths round
                case HouseRulesHud.RuleEvent: // house rules: a bounty posted or claimed
                case FrontierHud.FrontierEvent: // content wave: a freight's whistle, the Wheel
                case WeatherHud.WeatherEvent: // weather maps round: the weather comes on or passes (never dropped: it changes the rules)
                case MapEventView.EventKind: // map events round: a map event warns, a prize is paid
                    if (queue.Count < MaxQueue || e.Kind == WeatherHud.WeatherEvent) queue.Enqueue(e);
                    break;
            }
        }

        public void Refresh()
        {
            if (poster == null) return;
            if (events != MatchEvents.Current)
            {
                if (events != null) events.Raised -= OnEvent;
                events = MatchEvents.Current;
                if (events != null) events.Raised += OnEvent;
            }
            if (hud.ClassListContains("hud--scoreboard")) { if (shownUntil > 0f) shownUntil += ViewClock.Delta; return; }
            float now = ViewClock.Time;
            if (shownUntil > 0f && now < shownUntil) return;
            if (queue.Count == 0)
            {
                if (shownUntil > 0f) { poster.AddToClassList("hidden"); shownUntil = -1f; }
                return;
            }
            Show(queue.Dequeue());
            shownUntil = now + ShowSeconds;
        }

        void Show(MatchEvent e)
        {
            int viewer = runner != null ? runner.HumanPlayer : 0;
            string ink, glyph;
            switch (e.Kind)
            {
                case MatchEventKind.TowerFell:
                    ink = HudArt.Friend(e.Side, viewer) ? "poster--enemy" : "poster--ally"; glyph = "icon-i-tower"; break;
                case MatchEventKind.BossTaken:
                    ink = HudArt.Friend(e.Side, viewer) ? "poster--ally" : "poster--enemy"; glyph = "icon-i-boss"; break;
                case MatchEventKind.BossRisen: ink = "poster--neutral"; glyph = "icon-i-boss"; break;
                case MatchEventKind.HighNoon: case MatchEventKind.Sundown: ink = "poster--noon"; glyph = "icon-i-sun"; break;
                case TownPlanLines.QuestEvent: ink = "poster--ally"; glyph = "icon-i-check"; break; // loop-town
                case MatchEventKind.Supplies: ink = "poster--ally"; glyph = "icon-i-check"; break; // loop-shop round
                case MatchEventKind.Signature: ink = HudArt.Friend(e.Side, viewer) ? "poster--ally" : "poster--enemy"; glyph = "icon-i-lead"; break; // hero paths round
                case HouseRulesHud.RuleEvent: ink = e.Side < 0 ? "poster--noon" : HudArt.Friend(e.Side, viewer) ? "poster--ally" : "poster--enemy"; glyph = "icon-i-gold"; break; // house rules
                case FrontierHud.FrontierEvent: ink = "poster--noon"; glyph = "icon-i-alert"; break; // content wave
                case WeatherHud.WeatherEvent: ink = "poster--noon"; glyph = "icon-i-sun"; break; // weather maps round
                case MapEventView.EventKind: ink = e.Side < 0 ? "poster--neutral" : HudArt.Friend(e.Side, viewer) ? "poster--ally" : "poster--enemy"; glyph = "icon-i-alert"; break; // map events round
                default: ink = "poster--enemy"; glyph = "icon-i-alert"; break;
            }
            // The weather's line is its whole list of effects: that poster grows and wraps instead of running wide.
            poster.EnableInClassList("poster--long", e.Kind == WeatherHud.WeatherEvent || e.Kind == FrontierHud.FrontierEvent);
            poster.RemoveFromClassList("poster--ally"); poster.RemoveFromClassList("poster--enemy");
            poster.RemoveFromClassList("poster--neutral"); poster.RemoveFromClassList("poster--noon");
            poster.AddToClassList(ink);
            if (iconClass != null) icon.RemoveFromClassList(iconClass);
            iconClass = glyph;
            icon.AddToClassList(glyph);
            title.text = e.Text.ToUpperInvariant();
            sub.text = e.Sub ?? "";
            sub.EnableInClassList("hidden", string.IsNullOrEmpty(e.Sub));
            poster.RemoveFromClassList("hidden");
        }
    }
}
