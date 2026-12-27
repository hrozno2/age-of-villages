using System;
using System.Collections.Generic;
using AgeOfVillages.Sim.Campaign;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    // The cards that open over the map, one at a time.
    public sealed partial class CampaignScreen
    {
        /// <summary>Tests: called instead of loading the match scene when "Fight it" is pressed.</summary>
        public static Action<BattleSetup> FightHook;

        void OpenCard(Card which)
        {
            if (game == null || modal == null) return;
            // A battle, a discovery or the end must be answered before anything else opens.
            bool forced = discoveryQueue.Count > 0 || storyQueue.Count > 0 || game.Over || game.State.Phase == CampaignPhase.Battle;
            if (forced && (which == Card.Leaders || which == Card.Supplies || which == Card.Journal || which == Card.Banner))
                which = discoveryQueue.Count > 0 ? Card.Discovery : storyQueue.Count > 0 ? Card.Story : game.Over ? Card.End : Card.Battle;
            CardShown = which;
            modal.Clear();
            if (mapView != null) mapView.HideTip(); // the card has the word now
            modal.RemoveFromClassList("hidden");
            var card = MenuUi.Box("menu-card fe-sheet campaign-card", modal, "campaign-card");
            FrontendArt.Trim(card);
            switch (which)
            {
                case Card.Battle: BattleCard(card); break;
                case Card.Discovery: DiscoveryCard(card); break;
                case Card.Leaders: LeadersCard(card); break;
                case Card.Supplies: SuppliesCard(card); break;
                case Card.Journal: JournalCard(card); break;
                case Card.End: EndCard(card); break;
                case Card.Story: StoryCard(card); break;
                case Card.Banner: BannerCard(card); break;
                default: CloseCard(); return;
            }
            FrontendArt.Skin(card);
        }

        /// <summary>Closes the card over the map (the cards that must be answered open again at once).</summary>
        public void CloseCard()
        {
            CardShown = Card.None;
            if (modal == null) return;
            modal.Clear();
            modal.AddToClassList("hidden");
        }

        void CloseByButton()
        {
            CloseCard();
            StoryNotes();
        }

        static void Head(VisualElement card, string title, string sub)
        {
            var head = MenuUi.Box("fe-head", card);
            var words = MenuUi.Box("fe-head__words", head);
            MenuUi.Text(title, "fe-heading", words, "campaign-card-title");
            if (!string.IsNullOrEmpty(sub)) MenuUi.Text(sub, "fe-heading__sub", words, "campaign-card-sub");
        }

        // ---------------- Battle ----------------

        void BattleCard(VisualElement card)
        {
            var b = game.State.Pending;
            if (b.Rescue) { RescueCard(card, b); return; }
            var t = defs.Territories[b.Territory];
            string attacker = F(b.Attacker), defender = b.Defender >= 0 ? F(b.Defender) : text.People(b.EnemyRace, !b.Strangers);
            Head(card, b.Final ? "The final battle" : b.PlayerAttacks ? "Your attack" : "Under attack", Sentence(T(b.Territory) + ", " + attacker + " against " + defender));
            if (b.Final) MenuUi.Text("The covens' city stands fully built. Everything the Banner gathered goes up the road with you.", "fe-sub", card, "campaign-battle-final");
            string weather = WeatherName(b.Final ? FinalBattle.Weather(MatchDefs(), b) : b.Weather);
            if (lesson == null) MenuUi.Text((b.Final ? "Black bog" : text.TerrainName(t.Terrain)) + (weather.Length > 0 ? ", " + weather.ToLowerInvariant() + " likely" : "") + ". " + (b.Final ? "One road for each town, over black water, to one city. Five towns, four of them yours." : text.Terrain(t.Terrain).Blurb),
                "fe-body", card, "campaign-battle-ground");
            Briefing(card, b);
            if (Can("supplies") || Can("help")) MenuUi.Text("You bring: " + Bonus(b.PlayerBonus), "fe-body", card, "campaign-battle-yours");
            if (b.Joined.Count > 0)
            {
                var with = new List<string>();
                for (int k = 0; k < b.Joined.Count; k++)
                {
                    string brings = b.Final ? FinalBattle.Brings(MatchDefs(), b.Joined[k], b.JoinedSworn[k]) : "";
                    with.Add(text.FactionName(b.Joined[k]) + (b.JoinedSworn[k] ? " (sworn)" : " (taken)") + (brings.Length > 0 ? ": " + char.ToLowerInvariant(brings[0]) + brings.Substring(1) : ""));
                }
                MenuUi.Text("Under your Banner: " + string.Join(b.Final ? "; " : ", ", with) + ".", "fe-body", card, "campaign-battle-joined");
            }
            if (lesson == null) MenuUi.Text("They bring: " + (b.Final && FinalBattle.CityBrings(MatchDefs()).Length > 0 ? FinalBattle.CityBrings(MatchDefs()) + ". On top of it, " : "") + Bonus(b.EnemyBonus), "fe-body", card, "campaign-battle-theirs");
            BattleDeals(card, b);
            bool settle = game.CanSettle(b.Territory);
            if (Can("odds")) MenuUi.Text(!settle ? MustFight + " Win it on the field."
                : lesson != null ? "Your odds are " + (game.SettleChance(b) + 5) / 10 + " in 100."
                : "Settle it and your odds are " + (game.SettleChance(b) + 5) / 10 + " in 100. " + SettleWhy(b) + " Fight it, and it is up to you.", "fe-sub", card, "campaign-battle-odds");
            var foot = MenuUi.Box("menu-row menu-row--end", card);
            if (settle && Can("settle")) foot.Add(FrontendUi.Button("campaign-settle", lesson != null ? "Ride in" : "Settle it", SettleBattle, lesson != null));
            if (lesson == null) foot.Add(FrontendUi.Button("campaign-fight", "Fight it", FightBattle, true));
        }

        // Why this battle is fought, what wins it, what is different here, and a line from whoever leads the fight.
        void Briefing(VisualElement card, BattleSetup b)
        {
            if (b.Mission == null) return;
            var words = text.Battle(b.TerritoryId);
            if (words.Reason.Length > 0 && b.PlayerAttacks) MenuUi.Text(words.Reason, "fe-body", card, "campaign-battle-reason");
            MenuUi.Text("Goal: " + CampaignGoal.Goal(b), "fe-faction__bonus", card, "campaign-battle-goal");
            string twist = !b.PlayerAttacks && words.DefendTwist.Length > 0 ? words.DefendTwist : words.Twist;
            if (twist.Length > 0) MenuUi.Text("Here: " + twist, "fe-body", card, "campaign-battle-twist");
            foreach (string name in Sim.BattleTwists.Names(b.Mission.Twists))
                if (text.Twists.TryGetValue(name, out string rule)) MenuUi.Text(rule, "fe-faction__bonus", card, "campaign-battle-" + name);
            string goal = b.Mission.Goal == Sim.MissionGoal.Drive ? "hold" : b.Mission.Goal.ToString().ToLowerInvariant(); // the leaders' lines for a defence
            // The one across the field speaks; with nobody there to speak, the player's own leader does.
            int foe = b.PlayerAttacks ? b.Defender : b.Attacker;
            string nobody = defs.Factions[game.Player].Id;
            string who = foe < 0 ? (b.EnemyRace == "glacian" ? "glacians" : b.EnemyRace == "hag" ? "hags" : b.EnemyRace == "ancient_elf" ? "elves" : nobody)
                : game.IsElder(foe) ? (b.EnemyRace == "glacian" && !game.HasBeat(StoryBeat.Truth) ? "glacians" : "hags") : defs.Factions[foe].Id;
            var leader = text.Leader(who);
            bool own = who == defs.Factions[game.Player].Id;
            if (own && text.OwnPlace != null) { } // a faction of the player's own has no leader of the nation's
            else if ((own ? leader.Own : leader.Foe).TryGetValue(goal, out string line) && line.Length > 0)
                MenuUi.Text((b.Strangers ? "One of the strangers" : foe < 0 && who == "elves" ? "One of the ancient elves" : leader.Name) + ": \"" + line + "\"", "fe-sub", card, "campaign-battle-leader");
            if (game.Tries(b.Territory) > 0 && b.PlayerAttacks && game.Difficulty != null && game.Difficulty.HelpTries > 0)
                MenuUi.Text("You know this ground now. Your last try here helps you this time.", "fe-sub", card, "campaign-battle-help");
        }

        static string Bonus(BattleBonus b)
        {
            var parts = new List<string>();
            if (b.StartGold > 0) parts.Add(b.StartGold + " extra gold");
            if (b.StartWood > 0) parts.Add(b.StartWood + " extra wood");
            if (b.StartStone > 0) parts.Add(b.StartStone + " extra stone");
            if (b.WavePercent > 0) parts.Add("first soldiers " + b.WavePercent + "% stronger");
            if (b.FreeBuildings.Count > 0) parts.Add(b.FreeBuildings.Count == 1 ? "a building standing ready" : b.FreeBuildings.Count + " buildings standing ready");
            return parts.Count == 0 ? "nothing extra." : string.Join(", ", parts) + ".";
        }

        const string MustFight = "This land is too important to settle.";

        // Where the odds of settling come from, and what would raise them.
        string SettleWhy(BattleSetup b)
        {
            var friend = game.BestFriend(b, out int who);
            string s = friend == SettleFriend.Riding ? Sentence(F(who) + " rides with you.")
                : friend == SettleFriend.Pact ? "You have a pact with " + F(who) + ". Ask them to ride with you for better odds."
                : friend == SettleFriend.Friendly ? Sentence(F(who) + " is friendly. A pact gives better odds.")
                : "No nation is your friend yet. Trade with one for better odds.";
            if (game.SettleSupplies > 0) s += " Your supplies add " + game.SettleSupplies + ".";
            if (!b.PlayerAttacks && game.FortLevel(b.Territory) > 0) s += " Your fort adds " + game.FortLevel(b.Territory) * game.Rules.SettlePerFort + ".";
            return s;
        }

        /// <summary>Settles the waiting battle without fighting, where that is allowed.</summary>
        public void SettleBattle()
        {
            var b = game.State.Pending;
            if (b == null || game.State.Phase != CampaignPhase.Battle || b.Rescue || !game.CanSettle(b.Territory)) return;
            EndBattle(game.SettleIt(b));
        }

        /// <summary>Ends the waiting battle with this result (tests end the ones that must be fought with it).</summary>
        public void EndBattle(BattleResult result)
        {
            game.Resolve(result);
            AfterAction();
        }

        /// <summary>Fights the waiting battle as a match; the campaign waits in its save with the battle pending.</summary>
        public void FightBattle()
        {
            var b = game.State.Pending;
            if (b == null || game.State.Phase != CampaignPhase.Battle) return;
            CampaignSaveSystem.Save(game);
            if (FightHook != null) { FightHook(b); return; }
            CampaignBattle.Start(b);
        }

        // ---------------- Discovery ----------------

        void DiscoveryCard(VisualElement card)
        {
            int i = discoveryQueue.Peek();
            var t = defs.Territories[i];
            var d = text.Discovery(t.Id);
            Head(card, Wood.Plain(d.Title), Sentence(t.Spine > 0 ? "The trail, " + t.Spine + " of " + game.MaxSpine + ", " + T(i) : "Found in " + T(i)));
            if (!string.IsNullOrEmpty(d.Text)) MenuUi.Text(d.Text, "fe-body campaign-discovery__text", card, "campaign-discovery-text");
            var gains = new List<string>();
            if (t.DiscoveryGold > 0) gains.Add(t.DiscoveryGold + " gold");
            if (t.DiscoveryFood > 0) gains.Add(t.DiscoveryFood + " food");
            if (gains.Count > 0) MenuUi.Text("You carry off " + string.Join(" and ", gains) + ".", "fe-sub", card, "campaign-discovery-gain");
            var relic = defs.TreasureAt(i);
            if (relic != null && game.TreasureHolder(i) == game.Player)
            {
                var rw = text.Treasure(relic.Id);
                MenuUi.Text("Relic: " + rw.Name + ", " + Boon(relic) + ".", "fe-faction__bonus", card, "campaign-discovery-relic");
                if (rw.Text.Length > 0) MenuUi.Text(rw.Text, "fe-body fe-body--small", card, "campaign-discovery-relic-text");
            }
            if (!string.IsNullOrEmpty(d.UnlocksRace)) MenuUi.Text(WokenLine(d.UnlocksRace, ""), "fe-faction__bonus", card, "campaign-discovery-unlock");
            if (!string.IsNullOrEmpty(t.DiscoveryModifier)) MenuUi.Text("What you learned here will help in battles to come.", "fe-sub", card, "campaign-discovery-lesson");
            if (t.Spine > 0 && t.Spine < game.MaxSpine)
            {
                int next = game.SpineTerritory(t.Spine + 1);
                if (next >= 0) MenuUi.Text(Sentence("The way to " + T(next) + " is open."), "fe-sub", card, "campaign-discovery-next");
            }
            var foot = MenuUi.Box("menu-row menu-row--end", card);
            foot.Add(FrontendUi.Button("campaign-discovery-ok", "Ride on", ReadDiscovery, true));
        }

        /// <summary>Tests and shots: shows the discovery of this territory as if the player had just found it.</summary>
        public void ShowDiscovery(int territory)
        {
            discoveryQueue.Enqueue(territory);
            OpenCard(Card.Discovery);
        }

        /// <summary>Puts the shown discovery away and opens whatever waits next.</summary>
        public void ReadDiscovery()
        {
            if (discoveryQueue.Count > 0) discoveryQueue.Dequeue();
            CardShown = Card.None;
            NextCard();
        }

        // ---------------- The end ----------------

        void EndCard(VisualElement card)
        {
            bool won = game.PlayerWon;
            int winner = game.State.Winner, p = game.Player;
            if (!game.Story)
            {
                Head(card, won ? "The frontier is yours" : "The campaign is lost",
                    Sentence("Turn " + game.State.Turn + ", " + (won ? F(p) : winner >= 0 ? F(winner) + " holds the frontier" : "no one holds the frontier")));
                MenuUi.Text(won
                    ? "The last rival flag came down and the white lands have names now. You held " + game.Held(p) + " regions when it ended."
                    : "Your towns answer to another flag. The trail into the white lands goes on without you.", "fe-body", card, "campaign-end-text");
            }
            else
            {
                var words = text.Ending(EndingKey(game.Ending));
                Head(card, Wood.Plain(words.Title), Sentence("Turn " + game.State.Turn + ", " + (won ? F(p) + " under one Banner" : winner >= 0 ? F(winner) + " holds the frontier" : "no one holds the frontier")));
                MenuUi.Text(words.Text, "fe-body campaign-discovery__text", card, "campaign-end-text");
                if (won)
                {
                    var sworn = new List<string>();
                    var taken = new List<string>();
                    for (int f = 0; f < defs.Factions.Count; f++)
                    {
                        if (!game.IsRival(f)) continue;
                        (game.UnityOf(f) == UnityState.Sworn ? sworn : taken).Add(F(f));
                    }
                    MenuUi.Text((sworn.Count > 0 ? "Sworn: " + string.Join(", ", sworn) + ".  " : "") + (taken.Count > 0 ? "Taken: " + string.Join(", ", taken) + "." : ""),
                        "fe-sub", card, "campaign-end-unity");
                }
                MenuUi.Text("Relics carried home: " + game.Treasures(p) + " of " + defs.Treasures.Count + ".", "fe-sub", card, "campaign-end-relics");
                if (won) MenuUi.Text("How the other three came to you, by oath, by force or not at all, made this ending. Ride out again and it can end another way.", "fe-faction__bonus", card, "campaign-end-again");
            }
            var foot = MenuUi.Box("menu-row menu-row--end", card);
            foot.Add(FrontendUi.Button("campaign-end-ok", "Back to menu", OnBack, true));
            Showing = won ? View.Victory : View.Defeat;
        }

        // ---------------- Leaders ----------------

        void LeadersCard(VisualElement card)
        {
            int p = game.Player;
            Head(card, "The leaders", "One proposal to each leader a turn.");
            if (leadersNote.Length > 0) MenuUi.Text(leadersNote, "fe-note campaign-leaders__note", card, "campaign-leaders-note");

            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "campaign-leaders-list" };
            scroll.AddToClassList("campaign-journal");
            card.Add(scroll);
            var list = scroll.contentContainer;
            var offers = game.Offers;
            for (int k = 0; k < offers.Count; k++)
            {
                int index = k;
                var o = offers[k];
                var row = MenuUi.Box("campaign-leader campaign-offer", list, "campaign-offer-" + k);
                MenuUi.Text(Sentence(F(o.From) + " offers " + OfferText(o) + "."), "fe-body", row);
                var buttons = MenuUi.Box("menu-row", row);
                buttons.Add(FrontendUi.Button("campaign-offer-yes-" + k, "Accept", () => Talk(game.AcceptOffer(index), o.From, "Agreed."), true));
                buttons.Add(FrontendUi.Button("campaign-offer-no-" + k, "Decline", () => Talk(game.DeclineOffer(index), o.From, "Declined."), false));
            }

            for (int f = 0; f < defs.Factions.Count; f++)
            {
                if (f == p || game.IsElder(f)) continue;
                int who = f;
                var info = text.Faction(defs.Factions[f].Id);
                var row = MenuUi.Box("campaign-leader", list, "campaign-leader-" + defs.Factions[f].Id);
                var top = MenuUi.Box("campaign-leader__top", row);
                var swatch = MenuUi.Box("campaign-leader__swatch", top);
                swatch.style.backgroundColor = FactionArt.Of(defs.Factions[f].Id).Primary;
                MenuUi.Text(info.Name, "campaign-leader__name", top);
                if (!game.Alive(f)) { MenuUi.Text("Driven off the map.", "fe-sub", row); continue; }
                var stance = game.StanceOf(p, f);
                int rel = game.Relation(p, f);
                MenuUi.Text((info.Leader.Length > 0 ? info.Leader + ", " : "") + StanceWord(stance) + ", " + (Can("liking") ? RelationWord(rel) + " (" + rel + "), " : "") + "holds " + game.Held(f) + (game.Held(f) == 1 ? " region" : " regions"),
                    "fe-sub", row, "campaign-leader-state-" + defs.Factions[f].Id);
                var buttons = MenuUi.Box("menu-row campaign-leader__buttons", row);
                bool free = game.State.Phase == CampaignPhase.PlayerTurn && game.State.Factions[f].DealtTurn != game.State.Turn;
                if (stance == Stance.Peace && Can("pact")) Add(buttons, "campaign-pact-" + who, "Propose a pact", () => Talk(game.ProposePact(who), who, "The pact is signed."), free);
                if (stance == Stance.War && lesson == null) Add(buttons, "campaign-peace-" + who, "Sue for peace", () => Talk(game.ProposePeace(who), who, "Peace is made."), free);
                if (stance == Stance.Pact && Can("help"))
                {
                    Add(buttons, "campaign-help-" + who, "Ask for help", () => Talk(game.AskHelp(who), who, "They ride with you in your next battle."), free && game.State.Factions[p].Helper < 0);
                    if (lesson == null) Add(buttons, "campaign-break-" + who, "End the pact", () => Talk(game.BreakPact(who), who, "The pact is over."), game.State.Phase == CampaignPhase.PlayerTurn);
                }
                if (stance != Stance.War && Can("trade"))
                {
                    if (lesson == null || lesson.Chapter.Id == "own") Add(buttons, "campaign-sell-food-" + who, "Sell 50 food for 50 gold", () => Talk(game.OfferTrade(who, new TradeDeal { GiveFood = 50, AskGold = 50 }), who, "The trade is made."), free && game.Food(p) >= 50);
                    Add(buttons, "campaign-buy-food-" + who, "Buy 50 food for 50 gold", () => Talk(game.OfferTrade(who, new TradeDeal { GiveGold = 50, AskFood = 50 }), who, "The trade is made."), free && game.Gold(p) >= 50);
                }
            }
            var foot = MenuUi.Box("menu-row menu-row--end", card);
            foot.Add(FrontendUi.Button("campaign-card-close", "Close", CloseByButton, true));
        }

        static void Add(VisualElement row, string name, string label, Action onClick, bool enabled)
        {
            var b = FrontendUi.Button(name, label, onClick, false, "campaign-small");
            b.SetEnabled(enabled);
            row.Add(b);
        }

        void Talk(ActionResult r, int faction, string ok)
        {
            leadersNote = F(faction) + ": " + (r == ActionResult.Ok ? ok : Words(r));
            AfterAction();
        }

        string OfferText(Offer o)
        {
            if (o.Kind != OfferKind.Trade || o.Deal == null) return OfferWord(o.Kind);
            var d = o.Deal;
            var give = new List<string>();
            var ask = new List<string>();
            if (d.GiveGold > 0) give.Add(d.GiveGold + " gold");
            if (d.GiveFood > 0) give.Add(d.GiveFood + " food");
            if (d.GiveSpecial >= 0) give.Add("the use of " + T(d.GiveSpecial));
            if (d.AskGold > 0) ask.Add(d.AskGold + " gold");
            if (d.AskFood > 0) ask.Add(d.AskFood + " food");
            if (d.AskSpecial >= 0) ask.Add("the use of " + T(d.AskSpecial));
            return (give.Count > 0 ? string.Join(" and ", give) : "nothing") + " for " + (ask.Count > 0 ? string.Join(" and ", ask) : "nothing");
        }

        static string StanceWord(Stance s) { return s == Stance.War ? "at war" : s == Stance.Pact ? "in a pact" : "at peace"; }

        string RelationWord(int r)
        {
            return r >= 50 ? "warm" : r >= game.Rules.FriendlyRelation ? "friendly" : r > -15 ? "wary" : r > -50 ? "cold" : "bitter";
        }

        // ---------------- Supplies ----------------

        void SuppliesCard(VisualElement card)
        {
            var fs = game.State.Factions[game.Player];
            var r = game.Rules;
            Head(card, "Supplies", "Bought once, used in your next battle. " + (lesson == null ? "Each also adds " + r.SettlePerSupply + " in 100 if you settle it. " : "") + " Gold: " + fs.Gold);
            Supply(card, BuyKind.StartGold, "War chest", "Start the battle with " + r.BuyGoldAmount + " more gold, " + r.BuyWoodAmount + " more wood and " + r.BuyStoneAmount + " more stone.", fs.BuyGold);
            Supply(card, BuyKind.FirstWave, "Picked men", "Your first " + MatchDefs().houseRules.stream.firstSoldiers + " soldiers are " + r.BuyWavePercent + "% stronger.", fs.BuyWave);
            Supply(card, BuyKind.FreeBuilding, "A tower raised ahead", "A " + r.BuyBuilding + " stands ready beside your hall.", fs.BuyBuilding);
            RelicsList(card);
            var foot = MenuUi.Box("menu-row menu-row--end", card);
            foot.Add(FrontendUi.Button("campaign-card-close", "Close", CloseByButton, true));
        }

        void Supply(VisualElement card, BuyKind kind, string title, string what, int owned)
        {
            if (!Can("buy:" + kind)) return;
            var row = MenuUi.Box("campaign-leader", card, "campaign-supply-" + kind);
            MenuUi.Text(title + ", " + owned + " of " + game.Rules.BuyMaxSteps, "campaign-leader__name", row);
            MenuUi.Text(what, "fe-sub", row);
            var buttons = MenuUi.Box("menu-row", row);
            bool can = game.State.Phase == CampaignPhase.PlayerTurn && owned < game.Rules.BuyMaxSteps && game.Gold(game.Player) >= game.Price(kind);
            Add(buttons, "campaign-buy-" + kind, "Buy  (" + game.Price(kind) + " gold)", () => Buy(kind), can);
        }

        /// <summary>Buys a step of a battle bonus.</summary>
        public ActionResult Buy(BuyKind kind)
        {
            var r = game.Buy(kind);
            if (r != ActionResult.Ok) AddNews("Not bought: " + Words(r));
            AfterAction();
            return r;
        }

        // ---------------- Journal ----------------

        void JournalCard(VisualElement card)
        {
            int max = game.MaxSpine;
            Head(card, "The journal", game.Story ? ActName() + ".  The story so far, then what has been found, in the order it was found."
                : "What has been found in the white lands, in the order it was found.");
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "campaign-journal" };
            scroll.AddToClassList("campaign-journal");
            card.Add(scroll);
            if (news.Count > 0)
            {
                var all = MenuUi.Box("campaign-leader", scroll.contentContainer, "campaign-journal-news");
                MenuUi.Text("The news", "campaign-leader__name", all);
                for (int i = news.Count - 1, n = 0; i >= 0 && n < 60; i--, n++)
                {
                    bool turn = news[i].StartsWith("-  Turn", System.StringComparison.Ordinal);
                    MenuUi.Text(turn ? news[i].Trim('-', ' ') : Coloured(news[i]), turn ? "campaign-news__turn" : "campaign-news__line", all);
                }
            }
            foreach (int beat in game.Beats)
            {
                var words = text.StoryBeat(BeatKey(beat));
                var entry = MenuUi.Box("campaign-leader campaign-beat", scroll.contentContainer, "campaign-beat-" + BeatKey(beat));
                MenuUi.Text(words.Title, "campaign-leader__name", entry);
                if (words.Act.Length > 0) MenuUi.Text(words.Act, "fe-sub", entry);
                if (words.Text.Length > 0) MenuUi.Text(words.Text, "fe-body fe-body--small", entry);
            }
            var list = game.Discoveries;
            if (list.Count == 0) MenuUi.Text("Nothing yet. The unknown lands lie south-west and far to the east.", "fe-body", scroll.contentContainer, "campaign-journal-empty");
            for (int k = 0; k < list.Count; k++)
            {
                var t = defs.Territories[list[k]];
                var d = text.Discovery(t.Id);
                var entry = MenuUi.Box("campaign-leader", scroll.contentContainer, "campaign-journal-" + t.Id);
                MenuUi.Text(d.Title + (t.Spine > 0 ? ", the trail, " + t.Spine + " of " + max : ""), "campaign-leader__name", entry);
                MenuUi.Text(Sentence(T(list[k]) + ", found by " + F(game.DiscoveredBy(list[k]))), "fe-sub", entry);
                var relic = defs.TreasureAt(list[k]);
                if (relic != null && game.TreasureHolder(list[k]) >= 0)
                {
                    int carrier = game.TreasureHolder(list[k]);
                    var rw = text.Treasure(relic.Id);
                    MenuUi.Text(Sentence("Relic: " + rw.Name + ", carried by " + (carrier == game.Player ? "you" : F(carrier)) + ".") + (carrier == game.Player && rw.Text.Length > 0 ? "  " + rw.Text : ""),
                        "fe-body fe-body--small", entry, "campaign-journal-relic-" + t.Id);
                }
                if (game.DiscoveredBy(list[k]) == game.Player && !string.IsNullOrEmpty(d.Text)) MenuUi.Text(d.Text, "fe-body fe-body--small", entry);
            }
            for (int k = 1; k <= max; k++)
            {
                int t = game.SpineTerritory(k);
                if (t < 0 || game.IsDiscovered(t)) continue;
                MenuUi.Text(Sentence("The trail leads on to " + T(t) + "."), "fe-sub", scroll.contentContainer, "campaign-journal-next");
                break;
            }
            var foot = MenuUi.Box("menu-row menu-row--end", card);
            foot.Add(FrontendUi.Button("campaign-card-close", "Close", CloseByButton, true));
        }
    }
}
