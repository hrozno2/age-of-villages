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

        /// <summary>The enemy Town Hall your soldiers have come to (its building id), 0 while none are in an enemy town. It gets its flag and its health bar.</summary>
        public static int MarkedHall { get; private set; }

        MatchRunner runner;
        Match boundTo;
        bool saidBurn;
        int shownTick, seenEvents;
        int[] starts; // where each trail's soldiers started when last looked at (see Place), by seat * trails + trail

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
            StartNews(s, m.Defs, runner.HumanPlayer);
            TheirTown(s, m.Defs, runner.HumanPlayer);
        }

        // Your soldiers in an enemy town: which Town Hall it is, and once a match what to do with it.
        void TheirTown(MatchState s, GameDefs d, int me)
        {
            MarkedHall = 0;
            int hall = DefIndex.Building(d, Sim.Placement.TownHallId);
            foreach (var b in s.Buildings)
            {
                if (b.Def != hall || b.Hp <= 0 || !Sides.Hostile(s, b.Owner, me)) continue;
                foreach (var u in s.Units)
                    if (u.Owner == me && !u.IsHero && u.Hp > 0 && Defence.InZone(s, d, b.Owner, u.Pos)) { MarkedHall = b.Id; break; }
                if (MarkedHall == 0) continue;
                if (!saidBurn) SayBurn(s, WorldSpace.FootprintCenter(b.Origin, d.buildings[hall].width, d.buildings[hall].height), me);
                saidBurn = true;
                return;
            }
        }

        // For itself, so that what it remembers is not made anew every tick.
        static void SayBurn(MatchState s, UnityEngine.Vector3 at, int me)
        {
            int from = s.Tick;
            MatchEvents.Current.Post(new MatchEvent { Kind = MatchEventKind.InTheirTown, Side = me, HeroDef = -1, At = at, Still = () => MarkedHall != 0 && s.Tick - from < 300 });
        }

        // One line when the soldiers of a trail start somewhere else than before.
        void StartNews(MatchState s, GameDefs d, int me)
        {
            int lanes = Lanes.Count(s.Map);
            for (int i = 0; Stream.On(s) && i < starts.Length; i++)
            {
                var tower = Stream.StartTower(s, d, i / lanes, i % lanes);
                int now = Place(d, tower), was = starts[i];
                if (now == was) continue;
                starts[i] = now;
                bool mine = i / lanes == me;
                Post(i / lanes, (mine ? "Your" : "Their") + " soldiers start farther " + (now > was ? "forward" : "back"),
                    StreamActions.LaneName(i % lanes) + ": from " + (tower == null ? "town again" : (mine ? "your " : "their ") + d.buildings[tower.Def].name.ToLowerInvariant() + " now"));
            }
        }

        // How far forward a start is: 0 the town, 1 the inner tower, 2 the outer one.
        static int Place(GameDefs d, Building tower) { return tower == null ? 0 : 3 - d.buildings[tower.Def].laneTier; }

        void Bind(Match m)
        {
            boundTo = m; saidBurn = false; MarkedHall = 0;
            var s = m.State;
            shownTick = int.MinValue;
            seenEvents = s.HouseRules.Total;
            int lanes = Lanes.Count(s.Map);
            starts = new int[s.Players.Length * lanes];
            for (int i = 0; i < starts.Length; i++) starts[i] = Place(m.Defs, Stream.StartTower(s, m.Defs, i / lanes, i % lanes)); // a loaded match brings no old news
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
                case HouseRuleEventKind.TrainIn:
                    Post(e.Player, ours ? "The train is in" : "Enemy train!", e.Gold + " soldiers on the " + StreamActions.LaneName(e.Hero));
                    return;
                case HouseRuleEventKind.BoardPicked: // the build board: ours in full, theirs only the build itself
                    var picked = BoardPick(m, e);
                    if (picked == null) return;
                    if (ours) StrongerMarks.OverHall(picked.name);
                    if (ours) Post(e.Player, (e.Hero == 3 ? "Perk: " : e.Hero == 0 ? "Your play style: " : "You chose ") + picked.name, picked.text);
                    else if (e.Hero == 0) Post(e.Player, "The enemy plays " + picked.name + ". " + BuildBoard.Rules(m.Defs).answers.Find(a => a.id == picked.id).text, "");
                    return;
                case HouseRuleEventKind.Stampede:
                    var rider = m.State.Units.FindLast(u => u.Owner == e.Player && !u.IsHero && u.Lane == e.Hero); // they have just come
                    if (rider == null) return;
                    MatchEvents.Current.Post(new MatchEvent
                    {
                        Kind = MatchEventKind.Charge, Side = e.Player, HeroDef = -1, Lane = e.Hero,
                        Text = e.Gold + " of " + (ours ? "your " : HudArt.Friend(e.Player, me) ? "your ally's " : "their ") + m.Defs.units[rider.Def].name.ToLowerInvariant() + "s charge down " + LaneColours.Name(m.State.Map, e.Hero),
                    });
                    return;
                case HouseRuleEventKind.Roar:
                    Post(e.Player, ours ? "The Ruckus roars!" : "The enemy roars!", (ours ? "Your" : "Their") + " buildings send soldiers faster for " + HudArt.Seconds(m.Defs.houseRules.stream.ruckus.roarTicks) + " seconds");
                    return;
                case HouseRuleEventKind.BoardStrike:
                    var strike = BuildBoard.Striker(m.State, m.Defs, e.Player);
                    if (strike != null) Post(e.Player, strike.name, e.Gold + (ours ? " enemy soldiers struck on the " : " of your soldiers struck on the ") + StreamActions.LaneName(e.Hero));
                    return;
                case HouseRuleEventKind.GalleryOpen:
                    Post(e.Player, ours ? "Gallery opened" : "They dig a gallery!", ours ? "your soldiers on the " + StreamActions.LaneName(e.Hero) + " go under the ice" : "their soldiers will come up on the " + StreamActions.LaneName(e.Hero) + ". Break the mouth to end it");
                    return;
                case HouseRuleEventKind.GalleryRazed:
                    Post(e.Player, ours ? "Your gallery is broken" : "Their gallery is broken", "the next one takes twice as long");
                    return;
                case HouseRuleEventKind.BargainOffered:
                    if (ours) EventFeed.Post(NewsKind.Brass, "bargain", "The covens offer two bargains", "Look", () => { if (!DeepRacesHud.Open) DeepRacesHud.Toggle(); });
                    return;
                case HouseRuleEventKind.BargainStruck: case HouseRuleEventKind.BargainDue:
                    var deal = m.Defs.houseRules.stream.deep.covens.bargains[e.Gold];
                    if (ours && e.Kind == HouseRuleEventKind.BargainStruck) Post(e.Player, deal.name, deal.now);
                    else if (ours) Post(e.Player, "The price is due", deal.name);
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
