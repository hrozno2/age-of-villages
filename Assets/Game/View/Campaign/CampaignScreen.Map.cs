using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using AgeOfVillages.Sim.Campaign;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    // The map screen: the map on the left; the ledger, the picked region and the news on the right; and one card at a
    // time over it (a battle, a discovery, the leaders, the supplies, the journal, the end). Every button calls the
    // campaign rules and then AfterAction, which re-reads everything from them: the screen keeps no state of its own
    // beyond what is picked and which news lines it has already shown.
    public sealed partial class CampaignScreen
    {
        public enum Card { None, Battle, Discovery, Leaders, Supplies, Journal, End, Story, Banner }

        const int NewsMax = 80;

        VisualElement stats, ledger, regionBox, newsList, modal;
        ScrollView newsScroll;
        Label mapSub;
        Button endTurn;
        readonly List<string> news = new List<string>();
        readonly Queue<int> discoveryQueue = new Queue<int>();
        readonly List<CampaignMapView.Move> marches = new List<CampaignMapView.Move>();
        readonly List<WarTable.Beat> beats = new List<WarTable.Beat>();
        bool watchMarches;
        int eventCursor, discoveriesSeen;
        int oldEvents; // events already in the list when the map opened: their marches were shown before
        string leadersNote = "";
        GameDefs matchDefs;

        /// <summary>The card over the map right now (tests read it).</summary>
        public Card CardShown { get; private set; }
        /// <summary>The news lines shown so far, oldest first (tests read them).</summary>
        public IReadOnlyList<string> News { get { return news; } }
        public int SelectedTerritory { get { return selectedTerritory; } }
        /// <summary>The war table itself (tests and screenshots drive its tooltip and zoom).</summary>
        public CampaignMapView Map { get { return mapView; } }

        void ShowMap()
        {
            Showing = View.Map;
            tourLayer = null; TourStop = -1;
            selectedTerritory = -1;
            news.Clear();
            discoveryQueue.Clear();
            storyQueue.Clear();
            storySeen = game.Beats.Count; // what the journal already holds is not told again
            eventCursor = 0;
            leadersNote = "";
            root.Clear();
            var card = MenuUi.Box("menu-card fe-sheet fe-campaign campaign-map-card", root, "campaign-map");
            FrontendArt.Trim(card);
            // The bar across the top: whose campaign this is, the turn and the act on a plaque in the middle, what you own at the right.
            var head = MenuUi.Box("campaign-head", card);
            var words = MenuUi.Box("campaign-head__words", head);
            MenuUi.Text(lesson != null ? "Learning the ropes" : "The Race for Kade", "fe-heading", words);
            MenuUi.Text(F(game.Player), "campaign-head__who", words);
            var plaque = MenuUi.Box("campaign-plaque", head);
            mapSub = MenuUi.Text("", "campaign-plaque__text", plaque, "campaign-map-sub");
            relations = MenuUi.Box("campaign-head__words campaign-relations", head, "campaign-relations");
            relationsTurn = -1;

            // The map fills everything between the two bars; the panel floats on the table to its right.
            var body = MenuUi.Box("campaign-map-body", card);
            var mapCol = MenuUi.Box("campaign-map-col", body, "campaign-map-col");
            marches.Clear(); beats.Clear();
            watchMarches = false;
            mapView = new CampaignMapView(defs, game, SelectRegion, i => text.TerritoryName(defs.Territories[i].Id), lesson != null ? (Func<int, string>)LessonTip : RegionTip, AttackBlock) { Covered = 440f };
            mapView.FactionName = F;
            mapCol.Add(mapView);

            var column = MenuUi.Box("campaign-side", body, "campaign-side");
            FrontendArt.Trim(column);
            var side = MenuUi.Box("campaign-side__top", column, "campaign-side-top");
            stats = MenuUi.Box("campaign-stats", side, "campaign-stats");
            ledger = MenuUi.Box("campaign-ledger", side, "campaign-ledger");
            regionBox = MenuUi.Box("campaign-region", side, "campaign-region");
            MenuUi.Text("News", "fe-label campaign-news__title", side, "campaign-news-title");
            newsScroll = new ScrollView(ScrollViewMode.Vertical) { name = "campaign-news" };
            newsScroll.AddToClassList("campaign-news");
            newsList = newsScroll.contentContainer;
            side.Add(newsScroll);

            var foot = MenuUi.Box("campaign-foot", card);
            foot.Add(FrontendUi.Button("campaign-leaders", "Leaders", () => OpenCard(Card.Leaders), false));
            foot.Add(FrontendUi.Button("campaign-supplies", "Supplies", () => OpenCard(Card.Supplies), false));
            foot.Add(FrontendUi.Button("campaign-journal", "Journal", () => OpenCard(Card.Journal), false));
            if (game.Story) foot.Add(FrontendUi.Button("campaign-banner", "Banner", () => OpenCard(Card.Banner), false));
            if (lesson == null) foot.Add(FrontendUi.Button("campaign-tour-again", "Tour", ShowTour, false));
            MenuUi.Box("menu-grow", foot).pickingMode = PickingMode.Ignore;
            foot.Add(FrontendUi.Button("campaign-back", lesson != null ? "Chapters" : "Back to menu", lesson != null ? (Action)ShowChapters : OnBack, false));
            endTurn = FrontendUi.Button("campaign-end-turn", "End turn", EndTurn, true, "campaign-cta campaign-cta--end");
            foot.Add(endTurn);

            modal = MenuUi.Box("campaign-modal fe-modal hidden", side, "campaign-modal"); // cards stand over the panel: the map stays in view
            FrontendArt.Skin(card);
            LessonLayer();

            discoveriesSeen = game.DiscoveredCount;
            oldEvents = game.Events.Count;
            // Coming back from a battle fought as a match: its winner settles the waiting battle.
            var fought = CampaignBattle.Take(game.State.Pending);
            if (fought != null && game.State.Phase == CampaignPhase.Battle)
            {
                AddNews(fought.PlayerWon ? "You won the fight." : "You lost the fight.");
                game.Resolve(fought);
            }
            else if (lesson != null && game.State.Phase == CampaignPhase.Battle && lesson.Unlocked("settle")) game.Resolve(game.SettleIt(game.State.Pending)); // left half way
            AfterAction();
            watchMarches = true; // from here on a rival's march is drawn on the map as it is reported
        }

        // ---------------- The loop every action ends in ----------------

        void AfterAction()
        {
            if (game == null) return;
            Pump();
            if (lesson != null) { AfterLessonMove(); return; }
            for (; discoveriesSeen < game.DiscoveredCount; discoveriesSeen++)
            {
                int t = game.Discoveries[discoveriesSeen];
                if (game.DiscoveredBy(t) == game.Player) discoveryQueue.Enqueue(t);
            }
            for (; storySeen < game.Beats.Count; storySeen++)
                if (game.Beats[storySeen] != (int)StoryBeat.Race) storyQueue.Enqueue(game.Beats[storySeen]); // the opening is in the journal from the start
            GrantUnlocks();
            if (tourOnly) { }
            else if (game.Over) CampaignSaveSystem.Delete();
            else CampaignSaveSystem.Save(game);
            // The marches of the turn are shown first; what they brought about (a battle, a discovery) comes after.
            bool showing = !game.Over && mapView.Play(beats, () => { if (game != null) { endTurn.SetEnabled(game.State.Phase == CampaignPhase.PlayerTurn); NextCard(); } });
            beats.Clear();
            RefreshMap();
            if (showing) { if (CardShown != Card.None) CloseCard(); endTurn.SetEnabled(false); }
            else NextCard();
        }

        /// <summary>Re-reads everything from the rules (tests and shots, after setting the campaign's state by hand).</summary>
        public void Refresh() { AfterAction(); }

        // What must be answered comes first: a discovery to read, the end, a battle to settle.
        void NextCard()
        {
            if (discoveryQueue.Count > 0) { OpenCard(Card.Discovery); return; }
            if (game.Over) storyQueue.Clear();
            if (storyQueue.Count > 0) { OpenCard(Card.Story); return; }
            if (game.Over) { OpenCard(Card.End); return; }
            if (game.State.Phase == CampaignPhase.Battle && game.State.Pending != null) { OpenCard(Card.Battle); return; }
            if (CardShown == Card.Leaders || CardShown == Card.Supplies || CardShown == Card.Journal || CardShown == Card.Banner) { OpenCard(CardShown); return; }
            CloseCard();
            StoryNotes();
        }

        void RefreshMap()
        {
            int p = game.Player;
            mapSub.text = "Turn " + game.State.Turn + (game.Story ? ", " + ActName() : "");
            mapView.Refresh();
            if (marches.Count > 0) { mapView.AddMoves(marches); marches.Clear(); }
            bool mine = game.State.Phase == CampaignPhase.PlayerTurn;
            endTurn.SetEnabled(mine);

            stats.Clear(); ledger.Clear();
            Stat("gold", "Gold", game.Gold(p).ToString(), "campaign-gold");
            Stat("food", "Food", game.Food(p).ToString(), "campaign-food");
            Stat("regions", "Regions", lesson != null ? game.Held(p).ToString() : game.Held(p) + " of " + (game.Story ? game.TerritoryCount : game.Rules.WinTerritories), "campaign-held");
            int max = game.MaxSpine, found = 0;
            for (int k = 1; k <= max; k++) { int t = game.SpineTerritory(k); if (t >= 0 && game.IsDiscovered(t)) found++; }
            if (lesson == null) Stat("trail", "Trail", found + " of " + max, "campaign-trail");
            StoryLedger(ledger);
            ledger.EnableInClassList("hidden", ledger.childCount == 0);

            ShowRelations();
            ShowRegion();
            ShowNews();
            if (lesson != null) HideUntaught();
        }

        // One of the things you own, in the bar: its sign, its name and the number under it.
        void Stat(string icon, string label, string value, string name)
        {
            var box = MenuUi.Box("campaign-stat", stats);
            box.Add(new CampaignIcon(icon));
            var words = MenuUi.Box("campaign-stat__words", box);
            MenuUi.Text(label, "campaign-stat__label", words);
            MenuUi.Text(value, "campaign-stat__value", words, name);
        }

        // ---------------- How each nation stands with you, always in the bar ----------------

        VisualElement relations;
        int relationsTurn = -1;
        int[] relationsFrom; // as this turn began, so a deal's effect stays in sight until the turn ends

        void ShowRelations()
        {
            int p = game.Player, n = defs.Factions.Count;
            if (relationsTurn != game.State.Turn)
            {
                relationsTurn = game.State.Turn;
                relationsFrom = new int[n];
                for (int f = 0; f < n; f++) relationsFrom[f] = game.Relation(p, f);
            }
            relations.Clear();
            if (!Can("liking")) return;
            for (int f = 0; f < n; f++)
            {
                if (!game.IsRival(f)) continue;
                string id = defs.Factions[f].Id;
                bool alive = game.Alive(f);
                int rel = game.Relation(p, f), change = rel - relationsFrom[f];
                var stance = game.StanceOf(p, f);
                var chip = MenuUi.Box("campaign-relation" + (!alive ? " campaign-relation--gone" : ""), relations, "campaign-relation-" + id);
                var emblem = new FactionEmblem(id) { Alpha = 1f };
                emblem.AddToClassList("campaign-relation__emblem");
                chip.Add(emblem);
                var words = MenuUi.Box("campaign-relation__words", chip);
                MenuUi.Text(text.Faction(id).Name, "campaign-relation__name", words);
                var line = MenuUi.Box("campaign-relation__line", words);
                if (!alive) { MenuUi.Text("Off the map", "campaign-relation__state", line); continue; }
                string mood = stance == Stance.War || rel <= -15 ? "bad" : stance == Stance.Pact || rel >= game.Rules.FriendlyRelation ? "good" : "plain";
                MenuUi.Text((stance == Stance.War ? "War" : stance == Stance.Pact ? "Pact" : "Peace") + ", " + RelationWord(rel) + " " + rel,
                    "campaign-relation__state campaign-relation__state--" + mood, line, "campaign-relation-state-" + id);
                if (change != 0) MenuUi.Text((change > 0 ? "+" : "") + change, "campaign-relation__change campaign-relation__state--" + (change > 0 ? "good" : "bad"), line, "campaign-relation-change-" + id);
                MenuTip.On(chip, text.Faction(id).Name, RelationWhy(f, stance, rel));
                chip.RegisterCallback<ClickEvent>(_ => OpenCard(Card.Leaders));
            }
        }

        // What made a nation feel this way, where it is heading, and what it is worth when a battle is settled.
        string RelationWhy(int f, Stance stance, int rel)
        {
            var r = game.Rules;
            var m = game.MemoryOf(f, game.Player); // what it remembers of you
            var why = new List<string>();
            if (m.Trades > 0) why.Add("Trades with you: " + m.Trades);
            if (game.MemoryOf(game.Player, f).Helped > 0) why.Add("Rode with you: " + game.MemoryOf(game.Player, f).Helped);
            if (m.Helped > 0) why.Add("Battles you fought for them: " + m.Helped);
            if (m.Taken > 0) why.Add("Regions you took from them: " + m.Taken);
            if (m.WarsDeclared > 0) why.Add("Wars you started with them: " + m.WarsDeclared);
            if (m.Broken > 0) why.Add("Pacts you ended: " + m.Broken);
            if (m.Betrayals > 0) why.Add("Pacts you betrayed: " + m.Betrayals);
            if (why.Count == 0) why.Add("Nothing much between you yet.");
            int rest = stance == Stance.Pact ? 30 : stance == Stance.War ? -30 : 0;
            if (rel != rest) why.Add("Moves " + r.RelationDrift + " a turn toward " + rest + " by itself. A trade adds " + r.TradeGain + ".");
            if (stance == Stance.Pact) why.Add("In a pact: settled battles have at least " + r.SettlePact + " in 100, or " + r.SettleRiding + " if they ride with you.");
            else if (stance == Stance.Peace && rel >= r.FriendlyRelation) why.Add("Friendly: settled battles have at least " + r.SettleFriendly + " in 100.");
            else if (stance == Stance.Peace) why.Add("Friendly from " + r.FriendlyRelation + ": settled battles then have at least " + r.SettleFriendly + " in 100.");
            return string.Join("\n", why);
        }

        static void Row(VisualElement parent, string label, string value, string name, string icon)
        {
            var row = MenuUi.Box("campaign-row", parent);
            row.Add(new CampaignIcon(icon));
            MenuUi.Text(label, "campaign-row__label", row);
            MenuUi.Text(value, "campaign-row__value", row, name);
        }

        // ---------------- The picked region ----------------

        /// <summary>Selects a region on the map by index (markers call this).</summary>
        public void SelectRegion(int territory)
        {
            if (game == null || territory < 0 || territory >= game.TerritoryCount) return;
            selectedTerritory = territory;
            if (mapView != null) mapView.Select(territory);
            ShowRegion();
            DealNote(territory);
        }

        void ShowRegion()
        {
            regionBox.Clear();
            int i = selectedTerritory;
            if (i < 0)
            {
                MenuUi.Text("Pick a region on the map.", "fe-body", regionBox, "campaign-region-hint");
                return;
            }
            var t = defs.Territories[i];
            int owner = game.Owner(i), p = game.Player;
            var words = text.Territory(t.Id);
            // The holder's colour as a bar and the holder's crest by the name; the words under it say the same.
            // The region as the table shows it, over its name.
            var view = MenuUi.Box("campaign-region__view", regionBox, "campaign-region-view");
            var picture = new VisualElement { name = "campaign-region-picture", pickingMode = PickingMode.Ignore };
            picture.AddToClassList("fe-bleed"); // the whole map's picture, cut to the box by its parent
            picture.style.position = Position.Absolute;
            view.Add(picture);
            view.RegisterCallback<GeometryChangedEvent>(_ => mapView?.ShowPickedIn(view, picture));
            view.EnableInClassList("hidden", owner != p && lesson == null && game.DealAt(i) != null); // a deal's words need the room
            var title = MenuUi.Box("campaign-region__title", regionBox);
            var accent = owner >= 0 ? (Color)WarTowns.Tint(defs.Factions[owner].Id) : new Color(0.80f, 0.74f, 0.62f);
            title.style.borderLeftColor = accent;
            if (owner >= 0)
            {
                var crest = MenuUi.Box("campaign-region__crest", title, "campaign-region-crest");
                crest.style.backgroundColor = accent;
                crest.Add(new FactionEmblem(defs.Factions[owner].Id));
            }
            else
            {
                // Nobody's land: a plain parchment crest with a map pin on it.
                var crest = MenuUi.Box("campaign-region__crest campaign-region__crest--none", title, "campaign-region-crest");
                crest.Add(new CampaignIcon("regions"));
            }
            var names = MenuUi.Box("campaign-region__names", title);
            MenuUi.Text(words.Name, "campaign-region__name", names, "campaign-region-name");
            string holder = owner < 0 ? (t.Unknown && !game.IsDiscovered(i) ? "Unknown land" : "Unclaimed") : text.FactionName(defs.Factions[owner].Id);
            MenuUi.Text(Sentence(text.TerrainName(t.Terrain) + ", " + holder) + (t.Capital ? ", capital" : ""), "fe-sub", names, "campaign-region-owner");
            // The words scroll when they are long, so what can be done here always stays in sight.
            var about = new ScrollView(ScrollViewMode.Vertical) { name = "campaign-region-about" };
            about.AddToClassList("campaign-region__about");
            regionBox.Add(about);
            if (words.Blurb.Length > 0 && !(t.Unknown && !game.IsDiscovered(i))) MenuUi.Text(words.Blurb, "campaign-region__blurb", about, "campaign-region-blurb");
            string facts = "+" + t.Gold + " gold, +" + t.Food + " food";
            if (game.FortLevel(i) > 0) facts += ", fort " + game.FortLevel(i);
            string weather = WeatherName(t.Weather);
            if (weather.Length > 0 && lesson == null) facts += ", " + weather.ToLowerInvariant();
            if (Can("income")) MenuUi.Text(facts, "campaign-region__facts", about, "campaign-region-facts");
            string special = SpecialWords(t.Special);
            if (special.Length > 0 && Can("special")) MenuUi.Text(special, "fe-sub", about, "campaign-region-special");
            var fight = defs.Battle(i);
            if (owner < 0 && fight != null && lesson == null) MenuUi.Text(HeldBy(fight), "fe-sub", about, "campaign-region-people");
            if (fight != null && owner != p && lesson == null) MenuUi.Text("The battle here: " + text.GoalName(fight.Goal.ToString().ToLowerInvariant()).ToLowerInvariant() + ". " + text.Battle(t.Id).Twist, "fe-sub", about, "campaign-region-battle");
            if (game.IsDiscovered(i)) MenuUi.Text("Found here: " + text.Discovery(t.Id).Title, "fe-sub", about, "campaign-region-found");
            int carrier = game.TreasureHolder(i);
            bool sent = defs.Deal(i) != null && defs.Deal(i).Kind == DealKind.Gift; // its people send it: the deal says how
            if (defs.TreasureAt(i) != null && (carrier >= 0 || !sent))
            {
                MenuUi.Text(carrier < 0 ? "A relic lies here for the first flag to hold the region." : Sentence("Relic: " + RelicName(i) + ", carried by " + (carrier == p ? "you" : F(carrier)) + "."),
                    "fe-sub", about, "campaign-region-relic");
            }

            var gift = lesson == null ? defs.HeroAt(i) : null;
            if (gift != null) MenuUi.Text(game.HasHero(gift) ? HeroName(gift) + " joined you here." : "Win this land and " + HeroName(gift) + " joins your team for good.", "fe-sub", about, "campaign-region-hero");
            if (!Can(owner == p ? "fortify" : "attack")) return;
            if (owner == p)
            {
                var row = MenuUi.Box("menu-row campaign-region__buttons", regionBox);
                string why = FortifyBlock(i);
                var b = FrontendUi.Button("campaign-fortify", "Fortify  (" + game.Rules.FortifyGold + " gold)", () => Fortify(i), false);
                b.SetEnabled(why == null);
                row.Add(b);
                if (game.FortLevel(i) > 0 && lesson == null)
                {
                    var down = FrontendUi.Button("campaign-unfortify", "Pull it down", () => Unfortify(i), false);
                    down.SetEnabled(game.State.Phase == CampaignPhase.PlayerTurn);
                    row.Add(down);
                }
                if (why != null) MenuUi.Text(why, "campaign-reason", regionBox, "campaign-region-reason");
            }
            else
            {
                ShowDeal(i);
                var row = MenuUi.Box("menu-row campaign-region__buttons", regionBox);
                string why = AttackBlock(i);
                bool final = game.Story && i == game.Spire;
                var b = FrontendUi.Button("campaign-attack", (final ? "The final battle" : "Attack") + (Can("food") ? "  (" + game.AttackFoodCost(game.Player) + " food)" : ""), () => Attack(i), true, "campaign-cta campaign-cta--attack");
                b.SetEnabled(why == null);
                row.Add(b);
                if (why != null) MenuUi.Text(why, "campaign-reason", regionBox, "campaign-region-reason");
                else if (Can("odds"))
                {
                    var battle = game.MakeBattle(p, i, 0, game.State.Factions[p].Helper, -1);
                    int chance = game.SettleChance(battle);
                    var odds = new VisualElement { name = "campaign-odds" };
                    odds.AddToClassList("campaign-odds");
                    if (game.CanSettle(i)) regionBox.Insert(regionBox.IndexOf(row), odds); // right above the button it speaks of
                    if (lesson == null || Can("odds")) regionBox.Insert(regionBox.IndexOf(row), MenuUi.Text(game.CanSettle(i) ? SettleWhy(battle) : MustFight + " You have to fight for it.", "fe-sub", regionBox, "campaign-region-settle"));
                    int pct = (chance + 5) / 10;
                    string word = pct < 25 ? "Long shot" : pct < 45 ? "Poor" : pct < 60 ? "Even" : pct < 80 ? "Good" : "Sure";
                    MenuUi.Text((lesson != null ? "Odds: " : "If settled: ") + pct + " in 100,  " + word, "campaign-odds__value", odds, "campaign-region-odds");
                    odds.Add(new OddsCylinder(chance / 1000f) { name = "campaign-odds-meter" });
                    string note = owner >= 0 && game.StanceOf(p, owner) == Stance.Pact ? "This breaks your pact." : owner >= 0 && game.StanceOf(p, owner) == Stance.Peace ? "This starts a war." : null;
                    if (note != null) MenuUi.Text(note, "campaign-reason", regionBox, "campaign-region-note");
                }
            }
        }

        // Who lives on a land no nation holds: a people and its faction, or strangers while the story keeps quiet about them.
        string HeldBy(BattleDef fight)
        {
            bool named = game.Named(fight.Keepers);
            int style = named ? AgeOfVillages.Sim.BuildBoard.OfFaction(MatchDefs(), fight.KeeperFaction) : -1;
            string s = "Held by " + text.People(fight.Keepers, named);
            if (style < 0) return s + ".";
            var build = AgeOfVillages.Sim.BuildBoard.Rules(MatchDefs()).builds[style];
            return Sentence(s + ", " + build.faction) + ". " + build.line;
        }

        /// <summary>Why the player cannot attack this region now, in words; null when they can.</summary>
        public string AttackBlock(int i)
        {
            int p = game.Player;
            if (game.State.Phase != CampaignPhase.PlayerTurn) return "A battle is waiting.";
            if (!game.Reaches(i)) return "Not next to your land.";
            if (game.SpineLocked(i, out int need)) return "Sealed until " + text.TerritoryName(defs.Territories[need].Id) + " is found.";
            if (game.SpireBarred(p, i)) return "No nation takes the Spire alone. Raise the Banner first: every rival sworn or taken.";
            var fs = game.State.Factions[p];
            if (fs.Attacks >= 1) return "You have attacked this turn.";
            if (fs.Food < game.AttackFoodCost(game.Player)) return "Needs " + game.AttackFoodCost(game.Player) + " food. Supply lines cost more with every region you hold.";
            if (fs.Gold < game.Rules.AttackGold) return "Needs " + game.Rules.AttackGold + " gold.";
            return null;
        }

        string FortifyBlock(int i)
        {
            if (game.State.Phase != CampaignPhase.PlayerTurn) return "A battle is waiting.";
            if (game.FortLevel(i) >= game.Rules.FortifyMax) return "The fort is as strong as it gets.";
            if (game.Gold(game.Player) < game.Rules.FortifyGold) return "Needs " + game.Rules.FortifyGold + " gold.";
            return null;
        }

        /// <summary>Attacks a region: on Ok the battle card opens.</summary>
        public ActionResult Attack(int territory)
        {
            var r = game.Attack(territory);
            if (r != ActionResult.Ok) AddNews("Attack refused: " + Words(r));
            AfterAction();
            return r;
        }

        public ActionResult Fortify(int territory)
        {
            var r = game.Fortify(territory);
            if (r != ActionResult.Ok) AddNews("Fortify refused: " + Words(r));
            AfterAction();
            return r;
        }

        /// <summary>Ends the player's turn; the rivals move, and a battle card opens if one of them attacks the player.</summary>
        public void EndTurn()
        {
            if (game == null || game.State.Phase != CampaignPhase.PlayerTurn) return;
            if (mapView != null) { if (mapView.Skip() && CardShown != Card.None) return; mapView.ShowMoves(null); }
            if (lesson != null) lesson.EndTurn(); else game.EndTurn();
            eventCursor = 0; // EndTurn starts the event list afresh
            oldEvents = 0;
            AfterAction();
        }

        static string Words(ActionResult r)
        {
            switch (r)
            {
                case ActionResult.NotYourTurn: return "a battle is waiting.";
                case ActionResult.NotNeighbour: return "it is not next to your land.";
                case ActionResult.OwnTerritory: return "it is already yours.";
                case ActionResult.NotYours: return "it is not yours.";
                case ActionResult.CannotAfford: return "you cannot pay for it.";
                case ActionResult.AtMax: return "there is no more to add.";
                case ActionResult.AlreadyActed: return "you have done that this turn.";
                case ActionResult.Refused: return "they said no.";
                case ActionResult.WrongStance: return "not as things stand between you.";
                case ActionResult.NoPact: return "you have no pact with them.";
                case ActionResult.Locked: return "the way there is sealed.";
                case ActionResult.NeedsBanner: return "the Banner is not flying.";
                default: return "that cannot be done.";
            }
        }

        // The match's data, read once; null when it does not load.
        GameDefs MatchDefs()
        {
            if (matchDefs == null) { try { matchDefs = DefsLoader.Load(); } catch (Exception e) { Debug.LogWarning(e.Message); } }
            return matchDefs;
        }

        string WeatherName(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            MatchDefs();
            if (matchDefs != null && matchDefs.weather != null && matchDefs.weather.weather != null)
                foreach (var w in matchDefs.weather.weather) if (w != null && w.id == id) return w.name ?? id;
            return id;
        }

        // ---------------- News ----------------

        void AddNews(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            news.Add(line);
            if (news.Count > NewsMax) news.RemoveAt(0);
        }

        // Turns the rules' new events into news lines.
        void Pump()
        {
            var events = game.Events;
            if (eventCursor > events.Count) eventCursor = 0;
            for (; eventCursor < events.Count; eventCursor++)
            {
                var e = events[eventCursor];
                AddNews(Line(e));
                if (eventCursor >= oldEvents) BeatFor(e);
                if (e.Kind == EventKind.Story && e.Amount == (int)StoryBeat.Race) AddNews("Every unknown region hides a relic. The first flag to hold the region carries it off.");
                if (watchMarches && e.Kind == EventKind.Attack && e.Faction >= 0 && e.Faction != game.Player && e.Territory >= 0)
                    marches.Add(new CampaignMapView.Move { From = MarchFrom(e.Faction, e.Territory), To = e.Territory, Faction = e.Faction });
            }
        }

        // The map's show of the turn: an attack is a march that waits for its outcome, which turns it into a conquest or
        // a retreat. The player's own attack is shown once its battle is settled.
        void BeatFor(CampaignEvent e)
        {
            if (e.Territory < 0) return;
            int army = e.Kind == EventKind.Attack || e.Kind == EventKind.Captured ? e.Faction : e.Kind == EventKind.Defended ? e.Other : -1;
            if (army < 0 || e.Kind == EventKind.Attack && army == game.Player) return;
            string who = F(army), where = T(e.Territory);
            var b = new WarTable.Beat { From = MarchFrom(army, e.Territory), To = e.Territory, Faction = army, Before = -1 };
            int at = -1;
            if (e.Kind != EventKind.Attack) for (int i = beats.Count - 1; i >= 0 && at < 0; i--) if (beats[i].To == e.Territory && beats[i].Faction == army && beats[i].Waits) at = i;
            if (at >= 0) b = beats[at];
            b.Waits = e.Kind == EventKind.Attack; b.Won = e.Kind == EventKind.Captured;
            if (b.Won) b.Before = e.Other;
            b.Caption = Sentence(b.Waits ? who + (army == game.Elder ? " comes for " : " on the march to ") + where
                : b.Won ? who + (army == game.Player ? " won " : " took ") + where : where + " threw back " + who) + "    (click or Esc to skip)";
            if (at >= 0) beats[at] = b; else beats.Add(b);
        }

        /// <summary>Esc while the marches are on show skips them instead of leaving the map. True when it did.</summary>
        public bool TakesBack() { return mapView != null && mapView.Skip(); }

        // What threatens a region: each rival that has set its eyes on it, and the hags' blight.
        string Threats(int i)
        {
            string s = "";
            for (int f = 0; f < defs.Factions.Count; f++)
            {
                if (game.IntentOf(f) != i) continue;
                // Its odds against another nation; against the player it is a battle to fight or to settle.
                string odds = game.Owner(i) != game.Player ? "odds " + (game.IntentOdds(f, i, out _, out _) + 5) / 10 + " in 100"
                    : !game.CanSettle(i) ? "you would have to fight" : "settled, you hold it " + (game.SettleChance(game.MakeBattle(f, i, 0, -1, game.State.Factions[game.Player].Helper)) + 5) / 10 + " times in 100";
                s += "\n" + F(f) + " may march here next (" + odds + ")";
            }
            int blight = game.BlightOf(i);
            if (blight <= 0 || game.IsElder(game.Owner(i))) return s;
            int rounds = game.BlightRounds(i), step = game.BlightStep(i);
            s += "\nBlight " + blight + " of 100, " + (rounds > 0 ? "lost in " + rounds + (rounds == 1 ? " turn" : " turns") : step > 0 ? "growing" : step == 0 ? "held back" : "fading");
            return s;
        }

        // Where a rival's march on a region set out from: its land next to the region, else its capital.
        int MarchFrom(int faction, int target)
        {
            var links = defs.Territories[target].Links;
            for (int k = 0; k < links.Length; k++) if (game.Owner(links[k]) == faction) return links[k];
            int capital = game.Capital(faction);
            return capital == target ? -1 : capital;
        }

        /// <summary>The map tooltip's lines for a region: holder, land and weather, income, defence, and whether it can be attacked.</summary>
        public string RegionTip(int i)
        {
            if (game == null || i < 0 || i >= game.TerritoryCount) return "";
            return RegionFacts(i); // short: the panel has the rest
        }

        string RegionFacts(int i)
        {
            var t = defs.Territories[i];
            int owner = game.Owner(i), p = game.Player;
            bool hidden = owner < 0 && t.Unknown && !game.IsDiscovered(i);
            string s = (owner == p ? "Yours" : owner < 0 ? (hidden ? "Unknown land" : "Unclaimed") : Sentence("Held by " + F(owner))) + (t.Capital ? ", capital" : "");
            string weather = WeatherName(t.Weather);
            s += "\n" + text.TerrainName(t.Terrain) + (weather.Length > 0 ? ", " + weather.ToLowerInvariant() : "");
            s += "\n+" + t.Gold + " gold, +" + t.Food + " food";
            var battle = game.MakeBattle(p, i, 0, game.State.Factions[p].Helper, -1);
            if (owner < 0 && defs.Battle(i) != null) s += "\nHeld by " + text.People(defs.Battle(i).Keepers, game.Named(defs.Battle(i).Keepers));
            s += "\nDefence: " + game.DefenceOf(i) + (game.FortLevel(i) > 0 ? "  (fort " + game.FortLevel(i) + ")" : "");
            s += Threats(i);
            if (owner == p || game.Over) return s;
            string why = AttackBlock(i);
            if (why != null) return s + "\nCannot attack: " + why;
            return s + "\nAttack: " + game.AttackFoodCost(p) + " food, " + (game.CanSettle(i) ? "settled " + (game.SettleChance(battle) + 5) / 10 + " in 100" : "must be fought");
        }

        void ShowNews()
        {
            newsList.Clear();
            // The newest three, newest first; the Journal keeps the rest.
            int shown = 0;
            for (int i = news.Count - 1; i >= 0 && shown < 3; i--)
            {
                if (news[i].StartsWith("-  Turn", System.StringComparison.Ordinal)) continue;
                var row = MenuUi.Box("campaign-news__row", newsList);
                int who = FirstNation(news[i]);
                var dot = MenuUi.Box("campaign-news__dot" + (who >= 0 ? " campaign-news__dot--crest" : ""), row);
                dot.style.backgroundColor = who >= 0 ? (Color)WarTowns.Tint(defs.Factions[who].Id) : new Color(0.72f, 0.62f, 0.42f);
                if (who >= 0) dot.Add(new FactionEmblem(defs.Factions[who].Id));
                MenuUi.Text(Coloured(news[i]), "campaign-news__line", row);
                shown++;
            }
            if (news.Count > shown) newsList.Add(FrontendUi.Button("campaign-more-news", "More news", () => OpenCard(Card.Journal), false, "campaign-more-news"));
        }

        // The peoples' names in a light shade of their colour, and bold, so that they are found by shape too.
        string Coloured(string line)
        {
            for (int f = 0; f < defs.Factions.Count; f++)
            {
                string who = F(f);
                if (who.StartsWith("The ", System.StringComparison.Ordinal)) who = who.Substring(4);
                if (who.Length < 3 || line.IndexOf(who, System.StringComparison.Ordinal) < 0) continue;
                string hex = ColorUtility.ToHtmlStringRGB(Color.Lerp(WarTowns.Tint(defs.Factions[f].Id), Color.white, 0.45f));
                line = line.Replace(who, "<b><color=#" + hex + ">" + who + "</color></b>");
            }
            return line;
        }

        int FirstNation(string line)
        {
            int best = -1, at = int.MaxValue;
            for (int f = 0; f < defs.Factions.Count; f++)
            {
                string who = F(f);
                if (who.StartsWith("The ", System.StringComparison.Ordinal)) who = who.Substring(4);
                int k = who.Length < 3 ? -1 : line.IndexOf(who, System.StringComparison.Ordinal);
                if (k >= 0 && k < at) { at = k; best = f; }
            }
            return best;
        }

        string F(int f) { return f < 0 || f >= defs.Factions.Count ? "no one" : text.FactionName(defs.Factions[f].Id); }
        string T(int t) { return t < 0 || t >= defs.Territories.Count ? "" : text.TerritoryName(defs.Territories[t].Id); }

        // Names begin with "The"; inside a sentence it is "the": "Frostfoot threw back the Dune Kin."
        static string Sentence(string s) { return s.Replace(" The ", " the ").Replace(". the ", ". The ").Replace(": the ", ": The "); }

        string Line(CampaignEvent e)
        {
            string s;
            switch (e.Kind)
            {
                case EventKind.TurnStart: return "-  Turn " + e.Amount + "  -";
                case EventKind.Greet: s = F(e.Faction) + " sent word."; break;
                case EventKind.Income: s = "Income: " + e.Amount + " gold."; break;
                case EventKind.Attack: s = F(e.Faction) + " marched on " + T(e.Territory) + "."; break;
                case EventKind.Captured: s = F(e.Faction) + " took " + T(e.Territory) + (e.Other >= 0 ? " from " + F(e.Other) : "") + "."; break;
                case EventKind.Defended: s = e.Faction >= 0 ? F(e.Faction) + " held " + T(e.Territory) + " against " + F(e.Other) + "." : T(e.Territory) + " threw back " + F(e.Other) + "."; break;
                case EventKind.Fortified: s = F(e.Faction) + (e.Amount == 0 ? " pulled down the fort at " : " fortified ") + T(e.Territory) + "."; break;
                case EventKind.TradeAccepted: s = F(e.Faction) + " and " + F(e.Other) + " made a trade."; break;
                case EventKind.TradeRefused: s = F(e.Other) + " turned the trade down."; break;
                case EventKind.PactMade: s = F(e.Faction) + " and " + F(e.Other) + " signed a pact."; break;
                case EventKind.PactRefused: s = F(e.Other) + (e.Amount == 1 ? " would not make peace." : " would not sign a pact."); break;
                case EventKind.PactBroken: s = F(e.Faction) + " ended the pact with " + F(e.Other) + "."; break;
                case EventKind.Betrayed: s = F(e.Faction) + " attacked " + F(e.Other) + " through their pact."; break;
                case EventKind.WarDeclared: s = F(e.Faction) + " went to war with " + F(e.Other) + "."; break;
                case EventKind.PeaceMade: s = F(e.Faction) + " and " + F(e.Other) + " made peace."; break;
                case EventKind.HelpGiven: s = F(e.Faction) + " sent help to " + F(e.Other) + "."; break;
                case EventKind.HelpRefused: s = F(e.Faction) + " would not send help."; break;
                case EventKind.Offer: s = F(e.Faction) + " sent you an offer: " + OfferWord((OfferKind)e.Amount) + ". See Leaders."; break;
                case EventKind.Eliminated: s = F(e.Faction) + " was driven off the map."; break;
                case EventKind.GangUp: s = F(e.Faction) + " turned on " + F(e.Other) + ", grown too strong."; break;
                case EventKind.Won: return "";
                case EventKind.Lost: return "";
                case EventKind.Discovered: s = F(e.Faction) + " found " + text.Discovery(defs.Territories[e.Territory].Id).Title + " in " + T(e.Territory) + "."; break;
                case EventKind.Blight:
                    s = e.Amount == CampaignGame.BlightSeen ? "The hags' blight has reached " + T(e.Territory) + ". Forts slow it; taking their land next door drives it back."
                        : e.Amount == CampaignGame.BlightDeep ? T(e.Territory) + " is rotting. It will be lost if nothing is done."
                        : e.Amount == CampaignGame.BlightLost ? T(e.Territory) + " is lost to the blight" + (e.Other >= 0 ? ". " + F(e.Other) + " had to leave it." : ".")
                        : "The blight on " + T(e.Territory) + " is broken.";
                    break;
                case EventKind.HeroJoined: s = HeroName(defs.HeroAt(e.Territory)) + " joins you, and rides in your team from now on."; break;
                case EventKind.Deal: case EventKind.Rescued: s = DealLine(e); break;
                default: s = StoryLine(e); if (s == null) return ""; break;
            }
            s = Sentence(s);
            if (!string.IsNullOrEmpty(e.Quote) && e.Speaker >= 0 && e.Kind != EventKind.Discovered)
            {
                var who = text.Faction(defs.Factions[e.Speaker].Id);
                string said = text.Quote(who.Id, e.Quote, e.Turn * 31 + e.Faction * 7 + (int)e.Kind);
                if (said.Length > 0) s += "  " + (who.Leader.Length > 0 ? who.Leader : who.Name) + ": \"" + said + "\"";
            }
            return s;
        }

        static string OfferWord(OfferKind k)
        {
            return k == OfferKind.Pact ? "a pact" : k == OfferKind.Peace ? "peace" : k == OfferKind.Trade ? "a trade" : "help";
        }
    }
}
