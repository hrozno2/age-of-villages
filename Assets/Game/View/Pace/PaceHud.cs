using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Pace: one row under the resource strip. It names the act and what both towns were founded on, and offers, one
    /// kind at a time, what is ready now: a masterwork for the hero that asks, the hall's next tier, a lane for the
    /// siege train, and, for a town founded on a mine, food for gold. It posts acts, trains and landmarks to the
    /// announcer. Hidden where the pace is off.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class PaceHud : IHudPart
    {
        public const string RowName = "pace-row";
        const int Offers = 6;

        /// <summary>What the row says now, for tests: "" when hidden; and the last announcement's title.</summary>
        public static string LastLine { get; private set; } = "";
        public static string LastAnnounced { get; private set; } = "";

        static readonly Color Wood = new Color(0.16f, 0.11f, 0.07f, 0.9f), Hot = new Color(0.98f, 0.5f, 0.3f, 1f);

        enum Offer : byte { None, Work, Hall, Train }

        MatchRunner runner;
        VisualElement row;
        Label title, state, ask;
        readonly Button[] buttons = new Button[Offers + 1]; // the last is food for gold
        readonly Label[] words = new Label[Offers + 1];
        readonly int[] means = new int[Offers];
        Offer offer;
        int hero;
        Match boundTo;
        int shownTick = int.MinValue, seen;
        string drawn;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            var old = root.Q(RowName);
            if (old != null) old.RemoveFromHierarchy();
            LastLine = ""; LastAnnounced = ""; boundTo = null; shownTick = int.MinValue; drawn = null;
            row = new VisualElement { name = RowName, pickingMode = PickingMode.Position };
            var s = row.style;
            s.position = Position.Absolute; s.left = 264; s.top = 184; s.maxWidth = 470; s.minHeight = 26;
            s.flexDirection = FlexDirection.Row; s.flexWrap = Wrap.Wrap; s.alignItems = Align.Center;
            s.paddingLeft = 8; s.paddingRight = 6; s.paddingTop = s.paddingBottom = 2;
            s.backgroundColor = Wood;
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 1;
            s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = new Color(HudArt.Brass.r, HudArt.Brass.g, HudArt.Brass.b, 0.7f);
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 3;
            s.display = DisplayStyle.None;
            (root.Q("hud") ?? root).Add(row);
            title = Text(HudArt.Brass, true);
            state = Text(HudArt.Cream, false);
            ask = Text(HudArt.Cream, false);
            for (int i = 0; i < buttons.Length; i++)
            {
                int n = i;
                var b = new Button(() => Press(n)) { name = "pace-button-" + i, focusable = false };
                b.ClearClassList();
                b.AddToClassList("bar-trade__button");
                b.style.height = 20; b.style.marginLeft = 0; b.style.marginRight = 4; b.style.marginTop = 1; b.style.marginBottom = 1; b.style.flexShrink = 0;
                words[i] = HudArt.Text("", "bar-trade__text", b);
                words[i].style.fontSize = 13;
                row.Add(b);
                buttons[i] = b;
                HoverCard.Attach(b, () => ButtonCard(n));
            }
            HoverCard.Attach(row, Card);
        }

        Label Text(Color color, bool bold)
        {
            var l = new Label { pickingMode = PickingMode.Ignore };
            var s = l.style;
            s.fontSize = 13; s.color = color; s.marginLeft = s.marginTop = s.marginBottom = 0; s.marginRight = 7;
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0;
            s.unityTextAlign = TextAnchor.MiddleLeft; s.flexShrink = 0;
            if (bold) s.unityFontStyleAndWeight = FontStyle.Bold;
            row.Add(l);
            return l;
        }

        /// <summary>Why the town's act does not take this order yet, in the player's words; "" when it does.</summary>
        public static string Why(MatchState s, GameDefs d, Command c)
        {
            return PaceSystem.Held(s, d, c) ? "Opens when the hall is a " + BuyPanel.TierName(d, PaceSystem.TierFor(s, d, c)) : "";
        }

        static string Lane(MatchState s, int lane) { return s.Map.Lanes.Length == PlayHints.LaneNames.Length ? PlayHints.LaneNames[lane] : "lane " + (lane + 1); }

        static string Founding(MatchState s, GameDefs d, int player) { var o = Openings.Of(s, d, player); return o == null ? "" : o.name; }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || row == null) return;
            var s = m.State; var d = m.Defs;
            if (!ReferenceEquals(m, boundTo))
            {
                boundTo = m; seen = s.Pace.Total; drawn = null; shownTick = int.MinValue; LastLine = "";
                row.style.display = PaceSystem.On(s) ? DisplayStyle.Flex : DisplayStyle.None;
                row.style.maxWidth = s.Weather != null ? 192 : 470; // the weather's line stands to the right
            }
            if (!PaceSystem.On(s) || s.Tick == shownTick || (s.Tick % 5 != 0 && drawn != null)) return;
            shownTick = s.Tick;
            Announce(s, d);
            Draw(s, d, runner.HumanPlayer);
        }

        void Draw(MatchState s, GameDefs d, int me)
        {
            offer = Offer.None;
            int count = 0;
            for (int slot = 0; slot < s.TeamSize && offer == Offer.None; slot++)
            {
                var h = Teams.At(s, me, slot);
                var e = PaceSystem.Hero(s, h);
                if (e == null || e.AskedAt < 0 || e.Work >= 0) continue;
                for (int w = 0; w < d.pace.masterworks.list.Count && count < Offers; w++)
                    if (Masterworks.Check(s, d, h, w) == WorkResult.Ok) means[count++] = w;
                if (count > 0) { offer = Offer.Work; hero = slot; }
            }
            var tier = TownTech.CheckTier(s, d, me);
            if (offer == Offer.None && tier == TechResult.Ok) { offer = Offer.Hall; means[count++] = 0; }
            if (offer == Offer.None)
            {
                for (int l = 0; l < s.Map.Lanes.Length && count < Offers; l++) if (SiegeTrain.Check(s, d, me, l) == TrainResult.Ok) means[count++] = l;
                if (count > 0) offer = Offer.Train;
            }
            int act = Mathf.Clamp(TownTech.HallTier(s, me), 1, d.pace.acts.Count);
            string mine = Founding(s, d, me), theirs = Founding(s, d, Sides.Rival(s, me));
            var side = PaceSystem.Side(s, me);
            string t = side.TrainWarn > 0 ? "siege train in " + HudArt.Seconds(side.TrainWarn) + " s" : SiegeTrain.Engine(s, me) != null ? "siege train on the " + Lane(s, side.TrainLane)
                : mine.Length == 0 ? "found the town: Homestead, Lumber camp, Mine or Sheriff" : mine + (theirs.Length > 0 ? " v " + theirs : "");
            string a = offer == Offer.Work ? d.heroes[Teams.At(s, me, hero).Def].name + " can have a masterwork made:" : offer == Offer.Train ? "siege train:" : "";
            var open = Openings.Of(s, d, me);
            bool food = open != null && open.buysFood;
            string line = d.pace.acts[act - 1].name.ToUpperInvariant() + " " + t + (a.Length > 0 ? " | " + a : "") + (offer == Offer.Hall ? " | hall" : "") + count + (food ? (Openings.CanBuyFood(s, d, me) ? "f" : "-") : "");
            if (line == drawn) return;
            drawn = line;
            title.text = d.pace.acts[act - 1].name.ToUpperInvariant();
            state.text = t;
            ask.text = a;
            ask.style.color = offer == Offer.Work ? HudArt.Noon : HudArt.Cream;
            ask.style.display = a.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            string said = "";
            for (int i = 0; i < Offers; i++)
            {
                buttons[i].style.display = i < count ? DisplayStyle.Flex : DisplayStyle.None;
                if (i >= count) continue;
                var price = offer == Offer.Hall ? TownTech.TierPrice(d, act + 1) : new TechPrice();
                words[i].text = offer == Offer.Work ? d.pace.masterworks.list[means[i]].name : offer == Offer.Train ? Lane(s, means[i])
                    : "Raise the hall to " + BuyPanel.TierName(d, act + 1) + ": " + BuyPanel.Price(price);
                said += " [" + words[i].text + "]";
            }
            buttons[Offers].style.display = food ? DisplayStyle.Flex : DisplayStyle.None;
            if (food)
            {
                words[Offers].text = d.pace.openings.foodLot + " food for " + d.pace.openings.foodGold + " gold";
                buttons[Offers].EnableInClassList("greyed", !Openings.CanBuyFood(s, d, me));
                said += " [" + words[Offers].text + "]";
            }
            LastLine = title.text + " " + t + (a.Length > 0 ? " | " + a : "") + said;
        }

        void Press(int n)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || runner.Paused || m.State.Winner != Winner.None) return;
            int me = runner.HumanPlayer;
            if (n == Offers) runner.Enqueue(new BuyFood { Player = me });
            else if (offer == Offer.Work) runner.Enqueue(new MakeMasterwork { Player = me, Hero = hero, Work = means[n] });
            else if (offer == Offer.Hall) runner.Enqueue(new BuyHallTier { Player = me });
            else if (offer == Offer.Train) runner.Enqueue(new SendSiegeTrain { Player = me, Lane = means[n] });
        }

        // ---- The announcer ----

        void Announce(MatchState s, GameDefs d)
        {
            int first = s.Pace.Total - s.Pace.Events.Count, me = runner.HumanPlayer;
            if (seen < first) seen = first;
            for (; seen < s.Pace.Total; seen++)
            {
                var e = s.Pace.Events[seen - first];
                if (s.Tick - e.Tick > 30) continue;
                bool mine = e.Player == me;
                string who = mine ? "Your" : "The enemy's";
                switch (e.Kind)
                {
                    case PaceEventKind.Act when mine && e.What <= d.pace.acts.Count: Post(d.pace.acts[e.What - 1].name, d.pace.acts[e.What - 1].text, e.Player); break;
                    case PaceEventKind.Founding: Post((mine ? "Founded on: " : "The enemy founded on: ") + d.pace.openings.list[e.What].name, d.pace.openings.list[e.What].text, e.Player); break;
                    case PaceEventKind.WorkMade: Post(d.pace.masterworks.list[e.What].name, (mine ? "Made for your " : "Made for the enemy's ") + d.heroes[Teams.At(s, e.Player, e.Hero).Def].name + ". " + d.pace.masterworks.list[e.What].text, e.Player); break;
                    case PaceEventKind.TrainCalled: Post(who + " siege train is coming", "Down the " + Lane(s, e.What) + " in " + HudArt.Seconds(d.pace.siegeTrain.warnTicks) + " seconds", e.Player); break;
                    case PaceEventKind.TrainStopped: Post(mine ? "Your siege train is lost" : "Siege train stopped!", (mine ? "The enemy" : "Your town") + " takes " + e.Gold + " gold", mine ? 1 - me : me); break;
                    case PaceEventKind.LandmarkBegun: Post((mine ? "Rising: " : "The enemy raises: ") + d.pace.landmarks.list[e.What].building.name, d.pace.landmarks.list[e.What].text, e.Player); break;
                    case PaceEventKind.LandmarkUp: Post(d.pace.landmarks.list[e.What].building.name + " stands", d.pace.landmarks.list[e.What].text, e.Player); break;
                    case PaceEventKind.LandmarkLost: Post(d.pace.landmarks.list[e.What].building.name + " has fallen", mine ? "Its help is gone" : "The enemy loses its help", mine ? 1 - me : me); break;
                }
            }
        }

        static void Post(string text, string sub, int side)
        {
            LastAnnounced = text;
            var events = MatchEvents.Current;
            if (events != null) events.Post(new MatchEvent { Kind = FrontierHud.FrontierEvent, Side = side, HeroDef = -1, Text = text, Sub = sub, AskItem = -1, AskBuilding = -1, AskUnit = -1 });
        }

        // ---- Cards ----

        CardInfo Card()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || !PaceSystem.On(m.State)) return null;
            var s = m.State; var d = m.Defs; int me = runner.HumanPlayer;
            var c = new CardInfo { Icon = "tier", Title = d.pace.acts[Mathf.Clamp(TownTech.HallTier(s, me), 1, d.pace.acts.Count) - 1].name };
            var own = Openings.Of(s, d, me);
            if (own != null) c.Effects.Add("Founded on the " + own.name + ": " + own.text);
            else foreach (var o in d.pace.openings.list) c.Effects.Add(o.name + " first: " + o.text);
            var other = Openings.Of(s, d, Sides.Rival(s, me));
            if (other != null) c.Effects.Add("The enemy, on the " + other.name + ": " + other.text);
            c.Hint = "The first of the four you finish counts for the whole match. Each hall tier opens the next act";
            return c;
        }

        CardInfo ButtonCard(int n)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || !PaceSystem.On(m.State)) return null;
            var d = m.Defs;
            if (n == Offers) { var f = new CardInfo { Icon = "buy", Title = "Buy food", Gold = d.pace.openings.foodGold }; f.Effects.Add(d.pace.openings.foodLot + " food at once"); return f; }
            if (offer == Offer.Work)
            {
                var w = d.pace.masterworks.list[means[n]];
                var c = new CardInfo { Icon = "craft", Title = w.name, CostNote = d.pace.masterworks.price + " gold from the hero's own purse" };
                c.Effects.Add(w.text);
                c.Hint = "One masterwork a hero. Without an answer it chooses for itself";
                return c;
            }
            if (offer == Offer.Train)
            {
                var r = d.pace.siegeTrain;
                var c = new CardInfo { Icon = "tier", Title = "Send the siege train", Wood = r.costWood, Gold = r.costGold, CostNote = "and " + r.purseGold + " gold from heroes with a masterwork" };
                c.Effects.Add("One engine rolls down the lane and breaks buildings. Friends close to it take " + r.guardPercent + "% less damage");
                c.Effects.Add("The enemy is warned, and earns " + r.stopGold + " gold for stopping it");
                return c;
            }
            return offer == Offer.Hall ? new CardInfo { Icon = "tier", Title = words[n].text, Hint = d.pace.acts[Mathf.Min(TownTech.HallTier(m.State, runner.HumanPlayer), d.pace.acts.Count - 1)].text } : null;
        }
    }
}
