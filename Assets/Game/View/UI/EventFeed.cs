using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The telegraph-tape feed under the team column (Hud.uxml "event-feed"): one strip of paper per match event
    /// (deaths, levels, towers, the Thunderbird, your calls), newest on top, at most three (the Advanced stats board keeps the recent ones), each fading by its place
    /// and gone after 12 seconds. Ink follows whose event it is. Fed by <see cref="MatchEvents"/>.
    /// Morale round: a hero's chat line is a taller hero-speech tape (face, then the line in its own words, up to two
    /// rows); the feed keeps only as many tapes as fit its height.
    /// </summary>
    public sealed class EventFeed : IHudPart
    {
        public const int MaxLines = 3; // UI declutter round: six stacked tapes covered the minimap; the rest is on the stats board
        const float LineSeconds = 12f;
        static readonly float[] FadeByPlace = { 1f, 1f, 0.95f, 0.9f, 0.85f, 0.8f }; // wiring: the old tail faded to near nothing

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
            box.AddToClassList(e.Side < 0 ? "tape--neutral" : HudArt.Friend(e.Side, viewer) ? "tape--ally" : "tape--enemy");
            bool chat = e.Kind == MatchEventKind.Chat;
            if (chat) box.AddToClassList("tape--chat");
            if (chat && e.Sub == "ask") box.AddToClassList("tape--ask");
            if (e.Ask && (e.AskItem >= 0 || e.AskBuilding >= 0 || e.AskUnit >= 0))
            {
                // wiring: a request to the player's town jumps to the thing asked for.
                var ask = e;
                box.AddToClassList("tape--link");
                box.pickingMode = PickingMode.Position;
                box.tooltip = "Click: go to what the hero asks for";
                box.RegisterCallback<ClickEvent>(_ => AskJump.Go(runner, ask));
            }
            if (e.Jump)
            {
                // Land round: a site running out; the click goes to a free one.
                var to = e.At;
                box.AddToClassList("tape--link");
                box.pickingMode = PickingMode.Position;
                box.tooltip = "Click: go there";
                box.RegisterCallback<ClickEvent>(_ =>
                {
                    var rts = Object.FindAnyObjectByType<RtsCamera>();
                    if (rts != null) rts.LookAt(to, rts.Height);
                });
            }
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
            lines.Insert(0, new Line { Box = box, Born = ViewClock.Time, Height = chat ? ChatHeight : TapeHeight });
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
            float now = ViewClock.Time;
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
            // QA 2: the tape itself stays solid (it must read on bright ground); only its words fade a little with age.
            for (int i = 0; i < lines.Count; i++)
            {
                var box = lines[i].Box;
                box.style.opacity = 1f;
                float fade = FadeByPlace[Mathf.Min(i, FadeByPlace.Length - 1)];
                foreach (var child in box.Children()) child.style.opacity = fade;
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
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var hud = Object.FindAnyObjectByType<HudController>();
            if (e.AskUnit >= 0)
            {
                var board = Object.FindAnyObjectByType<BoardPanel>();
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
