using AgeOfVillages.Sim;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's news: one line in the feed for each thing its rules did that the player should know (a relic home,
    /// a stampede, a spot won). It has nothing on the screen itself. Adds the world view (<see cref="HouseRulesView"/>) too.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class HouseRulesHud : IHudPart
    {
        /// <summary>The announcer's kind for these lines (a part's own kind, like the weather's).</summary>
        public const MatchEventKind RuleEvent = (MatchEventKind)120;

        /// <summary>The last line's title, for tests.</summary>
        public static string LastAnnounced { get; private set; } = "";

        MatchRunner runner;
        Match boundTo;
        int shownTick, seenEvents;
        bool[] spotSaid; // which spots the log last said are won, by seat * trails + trail
        int[] spotSince; // and since when each is otherwise

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            LastAnnounced = "";
            boundTo = null;
            if (runner != null && runner.GetComponent<HouseRulesView>() == null) runner.gameObject.AddComponent<HouseRulesView>();
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            var s = m.State;
            if (!ReferenceEquals(m, boundTo)) Bind(m);
            if (!Stream.On(s) || s.Tick == shownTick) return;
            shownTick = s.Tick;
            Announce(m);
            SpotNews(s, m.Defs, runner.HumanPlayer);
        }

        // One line when a side has held the spot of a fallen tower for five seconds, one when it has lost it as long.
        void SpotNews(MatchState s, GameDefs d, int me)
        {
            if (s.Tick % 10 != 0) return;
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
            shownTick = int.MinValue;
            seenEvents = s.HouseRules.Total;
            spotSaid = new bool[s.Players.Length * Lanes.Count(s.Map)];
            spotSince = new int[spotSaid.Length];
        }

        void Announce(Match m)
        {
            var st = m.State.HouseRules;
            if (seenEvents < st.Dropped) seenEvents = st.Dropped;
            for (; seenEvents < st.Total; seenEvents++) News(m, st.Events[seenEvents - st.Dropped], runner.HumanPlayer);
        }

        // One line each for what the player should know; the other kinds show themselves in the world.
        static void News(Match m, HouseRuleEvent e, int me)
        {
            bool ours = e.Player == me;
            switch (e.Kind)
            {
                case HouseRuleEventKind.RelicHome:
                    Post(e.Player, ours ? "Relic brought home" : "The enemy has a relic home", Name(m, e.Hero) + " carried it to the Monastery: " + m.Defs.houseRules.stream.places.relicGold + " gold a minute for " + (ours ? "us" : "them"));
                    return;
                case HouseRuleEventKind.TrainIn:
                    Post(e.Player, ours ? "The train is in" : "Enemy train!", e.Gold + " soldiers on the " + StreamActions.LaneName(e.Hero));
                    return;
                case HouseRuleEventKind.InJail:
                    Post(e.Player, ours ? "Into the Jail" : "Our hero is in jail", Name(m, e.Hero) + (ours ? " waits twice as long. Their side may try to break in" : " waits twice as long. Ride to their Jail to break it out"));
                    return;
                case HouseRuleEventKind.PrisonBreak:
                    Post(e.Player, "Prison break!", Name(m, e.Hero) + (ours ? " is out and back with us" : " broke out of our Jail"));
                    return;
                case HouseRuleEventKind.BoardPicked: // the build board: ours in full, theirs only the build itself
                    var picked = BoardPick(m, e);
                    if (picked == null) return;
                    if (ours) StrongerMarks.OverHall(picked.name);
                    if (ours) Post(e.Player, (e.Hero == 3 ? "Perk: " : e.Hero == 0 ? "Your play style: " : "You chose ") + picked.name, picked.text);
                    else if (e.Hero == 0) Post(e.Player, "The enemy plays " + picked.name, "");
                    return;
                case HouseRuleEventKind.Stampede:
                    Post(e.Player, ours ? "Stampede!" : "Enemy stampede!", e.Gold + " soldiers charge down the " + StreamActions.LaneName(e.Hero));
                    return;
                case HouseRuleEventKind.Roar:
                    Post(e.Player, ours ? "The Ruckus roars!" : "The enemy roars!", (ours ? "Our" : "Their") + " buildings send soldiers faster for " + HudArt.Seconds(m.Defs.houseRules.stream.ruckus.roarTicks) + " seconds");
                    return;
                case HouseRuleEventKind.Revived:
                    if (ours) Post(e.Player, "Back on its feet", "a fallen soldier marches again from your town"); // said again only after a while (the feed's repeat)
                    return;
                case HouseRuleEventKind.BoardStrike:
                    var strike = BuildBoard.Striker(m.State, m.Defs, e.Player);
                    if (strike != null) Post(e.Player, strike.name, e.Gold + (ours ? " enemy soldiers struck on the " : " of our soldiers struck on the ") + StreamActions.LaneName(e.Hero));
                    return;
                case HouseRuleEventKind.GalleryOpen:
                    Post(e.Player, ours ? "Gallery opened" : "They dig a gallery!", ours ? "our soldiers on the " + StreamActions.LaneName(e.Hero) + " go under the ice" : "their soldiers will come up on the " + StreamActions.LaneName(e.Hero) + ". Break the mouth to end it");
                    return;
                case HouseRuleEventKind.GalleryRazed:
                    Post(e.Player, ours ? "Our gallery is broken" : "Their gallery is broken", "the next one takes twice as long");
                    return;
                case HouseRuleEventKind.BargainOffered:
                    if (ours) EventFeed.Post(NewsKind.Brass, "0:bargain", "The covens offer two bargains", "Look", () => { if (!DeepRacesHud.Open) DeepRacesHud.Toggle(); });
                    return;
                case HouseRuleEventKind.BargainStruck: case HouseRuleEventKind.BargainDue:
                    var deal = m.Defs.houseRules.stream.deep.covens.bargains[e.Gold];
                    bool struck = e.Kind == HouseRuleEventKind.BargainStruck;
                    if (ours && struck) EventFeed.Retire("0:bargain"); // taken: nothing to look at
                    if (ours) Post(e.Player, struck ? deal.name : "The price is due", struck ? deal.now : deal.name);
                    else if (struck && !string.IsNullOrEmpty(deal.foe)) Post(e.Player, "Enemy bargain, " + deal.name, deal.foe);
                    return;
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
    }
}
