using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The big moments, in the middle under the score (Hud.uxml "announce"): a tower falls, a big fight starts (the
    /// Thunderbird is up), a hero's full signature. One at a time, 3 seconds each, the rest queue; the queue waits while the
    /// scoreboard is held. Everything else is a line in the message list (<see cref="EventFeed"/>). The ink follows who the
    /// news is good for (your side, theirs, neutral). The old town-alert label and hero toast stay in the document, never
    /// shown, for what reads them. Fed by <see cref="MatchEvents"/>.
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
            if (Large(e) && queue.Count < MaxQueue) queue.Enqueue(e);
        }

        /// <summary>Whether this event is one of the few that come up in the middle of the screen.</summary>
        public static bool Large(MatchEvent e)
        {
            if (e.Kind == MatchEventKind.TowerFell || e.Kind == MatchEventKind.BossRisen) return true;
            return e.Kind == MatchEventKind.Signature && e.Sub != null && e.Sub.StartsWith("Full");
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
                case MatchEventKind.BossRisen: ink = "poster--neutral"; glyph = "icon-i-boss"; break;
                case MatchEventKind.Signature: ink = HudArt.Friend(e.Side, viewer) ? "poster--ally" : "poster--enemy"; glyph = "icon-i-lead"; break; // hero paths round
                default: ink = "poster--enemy"; glyph = "icon-i-alert"; break;
            }
            poster.RemoveFromClassList("poster--ally"); poster.RemoveFromClassList("poster--enemy");
            poster.RemoveFromClassList("poster--neutral"); poster.RemoveFromClassList("poster--noon");
            poster.AddToClassList(ink);
            if (iconClass != null) icon.RemoveFromClassList(iconClass);
            iconClass = glyph;
            icon.AddToClassList(glyph);
            title.text = EventFeed.Sentence(e.Text);
            sub.text = e.Sub ?? "";
            sub.EnableInClassList("hidden", string.IsNullOrEmpty(e.Sub));
            poster.RemoveFromClassList("hidden");
        }
    }
}
