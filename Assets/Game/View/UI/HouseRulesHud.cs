using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// House rules, in the match: a small board under the peoples' row, left of the weather's line, with a line or two for
    /// each rule this match plays. Gold Rush: the sacks lying out and what the town has banked from them. The Bounty
    /// Board: who is Wanted on each side with the time left, or the time to the next posting, and the free upgrades the
    /// town has waiting. The Eclipse: that it is on. Its hover card has every rule's text with the data's numbers. A poster says when the bounties go up and when
    /// one is claimed. Hidden in a match without house rules; the text is made again only when what it says changes.
    /// Adds the world view (<see cref="HouseRulesView"/>) too.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class HouseRulesHud : IHudPart
    {
        public const string RowName = "house-rules-row";
        /// <summary>The announcer's kind for a bounty posted or claimed (a part's own kind, like the weather's).</summary>
        public const MatchEventKind RuleEvent = (MatchEventKind)120;

        /// <summary>What the row says now, and the last poster's title, for tests.</summary>
        public static string LastLine { get; private set; } = "";
        public static string LastAnnounced { get; private set; } = "";

        static readonly Color Good = new Color(0.56f, 0.88f, 0.42f, 1f);

        MatchRunner runner;
        VisualElement row;
        Label rush, bounty, guard, free, eclipse;
        Match boundTo;
        int shownTick, seenEvents;
        int sigRush, sigBounty, sigTime, sigFree;
        bool[] spotSaid; // the core game: which spots the log last said are won, by seat * trails + trail
        int[] spotSince; // and since when each is otherwise

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            var old = root.Q(RowName);
            if (old != null) old.RemoveFromHierarchy();
            LastLine = LastAnnounced = "";
            boundTo = null;
            var hud = root.Q("hud") ?? root;
            row = new VisualElement { name = RowName, pickingMode = PickingMode.Position };
            var s = row.style;
            s.position = Position.Absolute; s.left = 264; s.top = 154; s.maxWidth = 190;
            s.flexDirection = FlexDirection.Column; s.alignItems = Align.FlexStart;
            s.paddingLeft = 8; s.paddingRight = 8; s.paddingTop = s.paddingBottom = 3;
            s.backgroundColor = new Color(0.16f, 0.11f, 0.07f, 0.9f);
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 1;
            s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = new Color(HudArt.Brass.r, HudArt.Brass.g, HudArt.Brass.b, 0.7f);
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 3;
            s.display = DisplayStyle.None;
            hud.Add(row);
            rush = Text(HudArt.Cream);
            bounty = Text(HudArt.Noon);
            guard = Text(HudArt.Cream);
            free = Text(Good);
            eclipse = Text(HudArt.Neutral);
            HoverCard.Attach(row, Card);
            if (runner != null && runner.GetComponent<HouseRulesView>() == null) runner.gameObject.AddComponent<HouseRulesView>();
        }

        Label Text(Color color)
        {
            var l = new Label { pickingMode = PickingMode.Ignore };
            var s = l.style;
            s.fontSize = 13; s.color = color; s.unityFontStyleAndWeight = FontStyle.Bold;
            s.marginLeft = s.marginRight = 0; s.marginTop = s.marginBottom = 1;
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0;
            s.unityTextAlign = TextAnchor.MiddleLeft; s.flexShrink = 0;
            row.Add(l);
            return l;
        }

        static void Show(VisualElement e, bool on) { e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || row == null) return;
            var s = m.State;
            if (!ReferenceEquals(m, boundTo)) Bind(m);
            if (s.HouseRules.On == 0 || s.Tick == shownTick) return;
            shownTick = s.Tick;
            var st = s.HouseRules;
            int me = runner.HumanPlayer;
            Announce(m);
            SpotNews(s, m.Defs, me);
            bool changed = false;
            if (HouseRules.On(s, HouseRule.GoldRush))
            {
                int sig = st.Sacks.Count * 1000003 + st.Banked[me] / 1000;
                if (sig != sigRush)
                {
                    sigRush = sig; changed = true;
                    rush.text = "Gold sacks: " + st.Sacks.Count + " out" + (st.Banked[me] > 0 ? ", " + st.Banked[me] / 1000 + "g in" : "");
                }
            }
            if (HouseRules.On(s, HouseRule.BountyBoard))
            {
                int them = BountyBoard.Quarry(s, me), us = BountyBoard.Guarded(s, me);
                int ticks = them >= 0 ? st.MarkTicks[s.Heroes[them].Owner] : us >= 0 ? st.MarkTicks[s.Heroes[us].Owner] : st.NextPosting - s.Tick;
                int sig = (them + 1) * 64 + us + 1, time = HudArt.Seconds(Mathf.Max(0, ticks));
                if (sig != sigBounty || time != sigTime)
                {
                    sigBounty = sig; sigTime = time; changed = true;
                    string clock = HudArt.Clock(time);
                    bounty.text = them >= 0 ? "Wanted: " + Name(m, them) + " " + clock : us >= 0 ? "Bounty claimed" : "Next bounty " + clock;
                    guard.text = us >= 0 ? "Guard: " + Name(m, us) + " " + clock : "";
                    Show(guard, us >= 0);
                }
                if (st.FreeSteps[me] != sigFree)
                {
                    sigFree = st.FreeSteps[me]; changed = true;
                    free.text = sigFree == 1 ? "Next upgrade free" : "Next " + sigFree + " upgrades free";
                    Show(free, sigFree > 0);
                }
            }
            if (changed) LastLine = rush.text + "|" + bounty.text + "|" + guard.text + "|" + (sigFree > 0 ? free.text : "") + "|" + eclipse.text;
        }

        // The core game: one line when a side has held the spot of a fallen tower for five seconds, one when it has lost it as long.
        void SpotNews(MatchState s, GameDefs d, int me)
        {
            if (!Stream.On(s) || s.Tick % 10 != 0) return;
            int lanes = Lanes.Count(s.Map);
            for (int i = 0; i < spotSaid.Length; i++)
            {
                int side = i / lanes;
                bool held = Stream.WonSpot(s, d, side, i % lanes, out _);
                if (held == spotSaid[i]) { spotSince[i] = s.Tick; continue; }
                if (s.Tick - spotSince[i] < 50) continue;
                spotSaid[i] = held;
                string who = side == me ? "Your" : "Their", trail = StreamActions.LaneName(i % lanes);
                Post(side, held ? (side == me ? "Spot won" : "They hold your tower's spot") : (side == me ? "Spot lost" : "Spot won back"), who + " soldiers for the " + trail + (held ? " start there now" : " start at home again"));
            }
        }

        static string Name(Match m, int hero) { return HudArt.ShortName(MatchEvents.HeroName(m.Defs, m.State.Heroes[hero].Def)); }

        void Bind(Match m)
        {
            boundTo = m;
            var s = m.State;
            shownTick = int.MinValue; sigRush = sigBounty = sigTime = int.MinValue; sigFree = 0;
            seenEvents = s.HouseRules.Total;
            spotSaid = new bool[s.Players.Length * Lanes.Count(s.Map)];
            spotSince = new int[spotSaid.Length];
            LastLine = "";
            Show(row, (s.HouseRules.On & ~(int)HouseRule.Stream) != 0); // the core game itself has no line here
            rush.text = bounty.text = guard.text = free.text = "";
            Show(rush, HouseRules.On(s, HouseRule.GoldRush));
            Show(bounty, HouseRules.On(s, HouseRule.BountyBoard));
            Show(guard, false);
            Show(free, false);
            bool dark = HouseRules.On(s, HouseRule.Eclipse);
            Show(eclipse, dark);
            eclipse.text = dark ? HouseRules.Def(m.Defs, HouseRule.Eclipse).shortName + ": " + m.Defs.houseRules.eclipse.rangedRangePercent + "% range" : "";
        }

        // The bounties going up make one poster for both sides; a bounty claimed makes one for the town that took it.
        void Announce(Match m)
        {
            var s = m.State;
            var st = s.HouseRules;
            if (seenEvents < st.Dropped) seenEvents = st.Dropped;
            int me = runner.HumanPlayer;
            bool posted = false;
            for (; seenEvents < st.Total; seenEvents++)
            {
                var e = st.Events[seenEvents - st.Dropped];
                if (e.Kind == HouseRuleEventKind.Posted) posted = true;
                else if (StreamNews(m, e, me)) { } // the core game's relics, train and Jail
                else if (e.Kind == HouseRuleEventKind.Claimed)
                    Post(e.Player, "Bounty claimed", Name(m, e.Hero) + (e.Player == me ? " is down. Our next upgrade is free" : " is down. Their next upgrade is free"));
            }
            if (!posted) return;
            int them = BountyBoard.Quarry(s, me), us = BountyBoard.Guarded(s, me);
            Post(-1, them >= 0 ? "Wanted: " + Name(m, them) : "Wanted", (them >= 0 ? "Bring it down for a free upgrade" : "") + (us >= 0 ? (them >= 0 ? ". " : "") + "Ours: guard " + Name(m, us) : ""));
        }

        // The core game's University, Monastery, Station and Jail: one line each for what the player should know.
        static bool StreamNews(Match m, HouseRuleEvent e, int me)
        {
            bool ours = e.Player == me;
            switch (e.Kind)
            {
                case HouseRuleEventKind.RelicHome:
                    Post(e.Player, ours ? "Relic brought home" : "The enemy has a relic home", Name(m, e.Hero) + " carried it to the Monastery: " + m.Defs.houseRules.stream.places.relicGold + " gold a minute for " + (ours ? "us" : "them"));
                    return true;
                case HouseRuleEventKind.TrainIn:
                    Post(e.Player, ours ? "The train is in" : "Enemy train!", e.Gold + " soldiers on the " + StreamActions.LaneName(e.Hero));
                    return true;
                case HouseRuleEventKind.InJail:
                    Post(e.Player, ours ? "Into the Jail" : "Our hero is in jail", Name(m, e.Hero) + (ours ? " waits twice as long. Their side may try to break in" : " waits twice as long. Ride to their Jail to break it out"));
                    return true;
                case HouseRuleEventKind.PrisonBreak:
                    Post(e.Player, "Prison break!", Name(m, e.Hero) + (ours ? " is out and back with us" : " broke out of our Jail"));
                    return true;
                case HouseRuleEventKind.BoardPicked: // the build board: ours in full, theirs only the build itself
                    var picked = BoardPick(m, e);
                    if (picked == null) return true;
                    if (ours) StrongerMarks.OverHall(picked.name);
                    if (ours) Post(e.Player, (e.Hero == 3 ? "Perk: " : e.Hero == 0 ? "Your play style: " : "You chose ") + picked.name, picked.text);
                    else if (e.Hero == 0) Post(e.Player, "The enemy plays " + picked.name + ". " + BuildBoard.Rules(m.Defs).answers.Find(a => a.id == picked.id).text, "");
                    return true;
                case HouseRuleEventKind.Stampede:
                    var rider = m.State.Units.FindLast(u => u.Owner == e.Player && !u.IsHero && u.Lane == e.Hero); // they have just come
                    if (rider == null) return true;
                    MatchEvents.Current.Post(new MatchEvent
                    {
                        Kind = MatchEventKind.Charge, Side = e.Player, HeroDef = -1, Lane = e.Hero,
                        Text = e.Gold + " of " + (ours ? "your " : HudArt.Friend(e.Player, me) ? "your ally's " : "their ") + m.Defs.units[rider.Def].name.ToLowerInvariant() + "s charge down " + LaneColours.Name(m.State.Map, e.Hero),
                    });
                    return true;
                case HouseRuleEventKind.Roar:
                    Post(e.Player, ours ? "The Ruckus roars!" : "The enemy roars!", (ours ? "Our" : "Their") + " buildings send soldiers faster for " + HudArt.Seconds(m.Defs.houseRules.stream.ruckus.roarTicks) + " seconds");
                    return true;
                case HouseRuleEventKind.BoardStrike:
                    var strike = BuildBoard.Striker(m.State, m.Defs, e.Player);
                    if (strike != null) Post(e.Player, strike.name, e.Gold + (ours ? " enemy soldiers struck on the " : " of our soldiers struck on the ") + StreamActions.LaneName(e.Hero));
                    return true;
                case HouseRuleEventKind.GalleryOpen:
                    Post(e.Player, ours ? "Gallery opened" : "They dig a gallery!", ours ? "our soldiers on the " + StreamActions.LaneName(e.Hero) + " go under the ice" : "their soldiers will come up on the " + StreamActions.LaneName(e.Hero) + ". Break the mouth to end it");
                    return true;
                case HouseRuleEventKind.GalleryRazed:
                    Post(e.Player, ours ? "Our gallery is broken" : "Their gallery is broken", "the next one takes twice as long");
                    return true;
                case HouseRuleEventKind.BargainOffered:
                    if (ours) EventFeed.Post(NewsKind.Brass, "0:bargain", "The covens offer two bargains", "Look", () => { if (!DeepRacesHud.Open) DeepRacesHud.Toggle(); });
                    return true;
                case HouseRuleEventKind.BargainStruck: case HouseRuleEventKind.BargainDue:
                    var deal = m.Defs.houseRules.stream.deep.covens.bargains[e.Gold];
                    bool struck = e.Kind == HouseRuleEventKind.BargainStruck;
                    if (ours && struck) EventFeed.Retire("0:bargain"); // taken: nothing to look at
                    if (ours) Post(e.Player, struck ? deal.name : "The price is due", struck ? deal.now : deal.name);
                    else if (struck && !string.IsNullOrEmpty(deal.foe)) Post(e.Player, "Enemy bargain, " + deal.name, deal.foe);
                    return true;
                default:
                    return e.Kind == HouseRuleEventKind.GalleryUp || e.Kind == HouseRuleEventKind.Revived || e.Kind == HouseRuleEventKind.RelicTaken || e.Kind == HouseRuleEventKind.Converted || e.Kind == HouseRuleEventKind.ScrapBlast;
            }
        }

        // What a BoardPicked event names: Hero is the step (0 the build, 1 at Town, 2 at Boomtown, 3 a perk), Gold the option.
        static BoardOption BoardPick(Match m, HouseRuleEvent e)
        {
            var r = BuildBoard.Rules(m.Defs);
            if (r == null) return null;
            int i = e.Gold;
            if (e.Hero == 0) return i >= 0 && i < r.builds.Count ? r.builds[i] : null;
            if (e.Hero == 3) return i >= 0 && i < r.perks.Count ? r.perks[i] : null;
            int b = BuildBoard.BuildOf(m.State, e.Player);
            var pair = b < 0 ? null : e.Hero == 1 ? r.builds[b].town : r.builds[b].boomtown;
            return pair != null && i >= 0 && i < pair.Count ? pair[i] : null;
        }

        static void Post(int side, string title, string sub)
        {
            LastAnnounced = title;
            var events = MatchEvents.Current;
            if (events != null) events.Post(new MatchEvent { Kind = RuleEvent, Side = side, HeroDef = -1, Text = title, Sub = sub, AskItem = -1, AskBuilding = -1, AskUnit = -1 });
        }

        CardInfo Card()
        {
            var c = new CardInfo { Title = "House rules" };
            var m = runner != null ? runner.Match : null;
            if (m == null || m.Defs.houseRules == null || m.Defs.houseRules.rules == null) return c;
            foreach (var r in m.Defs.houseRules.rules)
            {
                var rule = HouseRules.Parse(r.id);
                if (HouseRules.On(m.State, rule)) c.Effects.Add(r.name + ": " + HouseRules.Effects(m.Defs, rule));
            }
            return c;
        }
    }
}
