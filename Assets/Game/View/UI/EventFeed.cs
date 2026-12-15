using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The telegraph-tape feed under the team column (Hud.uxml "event-feed"): one strip of paper per match event
    /// (deaths, levels, towers, the Thunderbird, your calls), newest on top, at most six, each fading by its place
    /// and gone after 12 seconds. Ink follows whose event it is. Fed by <see cref="MatchEvents"/>.
    /// Morale round: a hero's chat line is a taller hero-speech tape (face, then the line in its own words, up to two
    /// rows); the feed keeps only as many tapes as fit its height.
    /// </summary>
    public sealed class EventFeed : IHudPart
    {
        public const int MaxLines = 6;
        const float LineSeconds = 12f;
        static readonly float[] FadeByPlace = { 1f, 1f, 0.85f, 0.6f, 0.38f, 0.2f };

        // Heights in px (HudMatch.uss .tape and .tape--chat, each with its 2 px gap) and the feed's (HudLayout.uss).
        const float TapeHeight = 24f, ChatHeight = 38f, FeedHeight = 144f;

        sealed class Line { public VisualElement Box; public float Born, Height; }

        MatchRunner runner;
        VisualElement feed;
        MatchEvents events;
        readonly List<Line> lines = new List<Line>();

        /// <summary>The lines shown now, newest first (for tests).</summary>
        public int Count { get { return lines.Count; } }

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.runner = runner;
            feed = root.Q("event-feed");
            feed.Clear();
            lines.Clear();
            if (events != null) events.Raised -= OnEvent;
            events = MatchEvents.Current;
            if (events != null) events.Raised += OnEvent;
        }

        void OnEvent(MatchEvent e)
        {
            if (e.Kind == MatchEventKind.HighNoon || e.Kind == MatchEventKind.Sundown || e.Kind == MatchEventKind.TownAttack) return;
            int viewer = runner != null ? runner.HumanPlayer : 0;
            var box = HudArt.Box("tape");
            box.AddToClassList(e.Side < 0 ? "tape--neutral" : e.Side == viewer ? "tape--ally" : "tape--enemy");
            bool chat = e.Kind == MatchEventKind.Chat;
            if (chat) box.AddToClassList("tape--chat");
            if (chat && e.Sub == "ask") box.AddToClassList("tape--ask");
            string icon = null;
            switch (e.Kind)
            {
                case MatchEventKind.HeroDied: icon = "icon-i-death"; break;
                case MatchEventKind.HeroLevel: icon = "icon-i-sun"; break;
                case MatchEventKind.TowerFell: icon = "icon-i-tower"; break;
                case MatchEventKind.BossRisen: case MatchEventKind.BossTaken: icon = "icon-i-boss"; break;
                case MatchEventKind.Call: icon = e.Sub; break;
            }
            if (e.HeroDef >= 0 && runner != null && runner.Match != null)
                box.Add(HudArt.Icon(HudArt.Portrait(runner.Match.Defs, e.HeroDef), "tape__face"));
            if (icon != null) box.Add(HudArt.Icon(icon, "tape__icon"));
            string text = e.Kind == MatchEventKind.TowerFell ? e.Sub : e.Text;
            if (chat) HudArt.Text(text, "tape__text tape__speech", box);
            else HudArt.Text(text.ToUpperInvariant(), "tape__text", box);
            feed.Insert(0, box);
            lines.Insert(0, new Line { Box = box, Born = Time.unscaledTime, Height = chat ? ChatHeight : TapeHeight });
            float used = 0f;
            foreach (var l in lines) used += l.Height;
            while (lines.Count > MaxLines || used > FeedHeight + 0.5f)
            {
                used -= lines[lines.Count - 1].Height;
                lines[lines.Count - 1].Box.RemoveFromHierarchy();
                lines.RemoveAt(lines.Count - 1);
            }
            Fade();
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
            float now = Time.unscaledTime;
            bool changed = false;
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                if (now - lines[i].Born < LineSeconds) continue;
                lines[i].Box.RemoveFromHierarchy();
                lines.RemoveAt(i);
                changed = true;
            }
            if (changed) Fade();
        }

        void Fade()
        {
            for (int i = 0; i < lines.Count; i++) lines[i].Box.style.opacity = FadeByPlace[Mathf.Min(i, FadeByPlace.Length - 1)];
        }
    }
}
