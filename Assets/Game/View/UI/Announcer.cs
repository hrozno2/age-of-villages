using System.Collections.Generic;
using AgeOfVillages.Sim;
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
    /// In the core game it is the banner under the clock: what <see cref="Voice"/> gives to it, one at a time, 20 seconds
    /// of match time apart. A fallen trail tower and a hit on the Town Hall never wait, and several towers of one side
    /// within three seconds are one banner. Its button is on its line in the log too.
    /// </summary>
    public sealed class Announcer : IHudPart
    {
        public const float ShowSeconds = 3f;
        const int MaxQueue = 4;

        MatchRunner runner;
        VisualElement region, poster;
        Label title, sub;
        VisualElement icon;
        string iconClass;
        MatchEvents events;
        readonly Queue<MatchEvent> queue = new Queue<MatchEvent>();
        float shownUntil = -1f;
        // The core game's banner, in ticks of the match.
        const int Stays = 80, Apart = 200, AtOnceApart = 30;
        readonly List<MatchEvent> waiting = new List<MatchEvent>();
        MatchEvent shown;
        Button button, defend;
        System.Action act;
        Match boundTo;
        int shownAt, townAt, towers;
        bool oneTrail;

        /// <summary>The poster's title now, or "" when none shows (for tests).</summary>
        public string Showing { get { return poster != null && !poster.ClassListContains("hidden") ? title.text : ""; } }

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.runner = runner;
            region = root.Q("announce");
            var old = region.Q("poster");
            if (old != null) old.RemoveFromHierarchy();
            poster = HudArt.Box("poster hidden", region, "poster");
            icon = HudArt.Icon(null, "poster__icon");
            poster.Add(icon);
            var words = HudArt.Box("poster__words", poster);
            title = HudArt.Text("", "poster__title", words, "poster-title");
            sub = HudArt.Text("", "poster__sub", words);
            button = StreamHud.Small(poster, "poster-do", () => { if (act != null) act(); });
            defend = StreamHud.Small(poster, "poster-defend", () => StreamControls.AllTo(this.runner, shown.Lane));
            button.AddToClassList("hidden");
            defend.AddToClassList("hidden");
            boundTo = null;
            queue.Clear();
            shownUntil = -1f;
            if (events != null) events.Raised -= OnEvent;
            events = MatchEvents.Current;
            if (events != null) events.Raised += OnEvent;
        }

        void OnEvent(MatchEvent e)
        {
            var m = runner != null ? runner.Match : null;
            if (m != null && Stream.On(m.State))
            {
                Bind(m);
                if (Voice.Of(e, runner.HumanPlayer).Place < Place.Banner) return;
                if (e.Kind == MatchEventKind.TownHit) // riders in and out of the gate are one attack
                {
                    if (m.State.Tick - townAt < 600) return;
                    townAt = m.State.Tick;
                }
                waiting.Add(e);
                return;
            }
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
            if (region.ClassListContains("hud--scoreboard")) { if (shownUntil > 0f) shownUntil += ViewClock.Delta; return; }
            var m = runner != null ? runner.Match : null;
            if (m != null && Stream.On(m.State)) { Banner(m); return; }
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

        void Bind(Match m)
        {
            if (boundTo == m) return;
            boundTo = m; waiting.Clear(); shownAt = townAt = int.MinValue / 2;
            poster.AddToClassList("hidden");
        }

        void Banner(Match m)
        {
            int tick = m.State.Tick, me = runner.HumanPlayer;
            Bind(m);
            if (tick - shownAt >= Stays) poster.AddToClassList("hidden");
            if (waiting.Count == 0) return;
            for (int i = 0; i < waiting.Count; i++)
            {
                var more = waiting[i];
                if (more.Kind != MatchEventKind.TowerFell || shown.Kind != more.Kind || shown.Side != more.Side || tick - shownAt > AtOnceApart) continue;
                towers++;
                oneTrail &= more.Lane == shown.Lane;
                shown = more;
                waiting.RemoveAt(i--);
                string where = oneTrail && Lanes.Count(m.State.Map) > 1 ? " on the " + LaneColours.Trail(m.State.Map, more.Lane) : "";
                Fill(Voice.Of(more, me), more.Side == me ? towers + " towers lost" + where + "." : towers + " of their towers fell" + where + "!", more);
            }
            if (waiting.Count == 0) return;
            int next = 0;
            bool atOnce = false;
            for (int i = 0; i < waiting.Count && !atOnce; i++) if (Voice.Of(waiting[i], me).Place == Place.BannerAtOnce) { next = i; atOnce = true; }
            if (tick - shownAt < (atOnce ? AtOnceApart : Apart) || (!atOnce && !Voice.MaySpeak(tick))) return;
            shown = waiting[next];
            waiting.RemoveAt(next);
            shownAt = tick; towers = 1; oneTrail = true;
            var how = Voice.Of(shown, me);
            if (how.Defend) Voice.Spoke(tick);
            Fill(how, Voice.Words(how, shown), shown);
        }

        // The first sentence large, the rest under it.
        void Fill(Saying how, string words, MatchEvent e)
        {
            int end = words.IndexOfAny(new[] { '.', '!' }) + 1;
            title.text = end > 0 ? words.Substring(0, end).TrimEnd('.') : words;
            sub.text = end > 0 ? words.Substring(end).Trim() : "";
            sub.EnableInClassList("hidden", sub.text.Length == 0);
            poster.EnableInClassList("poster--loss", how.Kind == NewsKind.Red);
            if (iconClass != null) icon.RemoveFromClassList(iconClass);
            iconClass = how.Icon;
            icon.AddToClassList(iconClass);
            act = Voice.Do(how.Act, e, runner);
            string press = Voice.Button(how, e, runner);
            button.text = press ?? "";
            button.EnableInClassList("hidden", press == null);
            string call = Voice.Defence(how, e, runner);
            defend.text = call ?? "";
            defend.EnableInClassList("hidden", call == null);
            poster.RemoveFromClassList("hidden");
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
