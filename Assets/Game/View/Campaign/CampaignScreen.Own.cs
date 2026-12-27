using AgeOfVillages.Sim;
using AgeOfVillages.Sim.Campaign;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    // The player's own faction (owner, 25 Dec): a name, a people, one of that people's three play styles, and whose place on
    // the map it takes (with that nation's colours).
    public sealed partial class CampaignScreen
    {
        string ownName = "", ownRace = StreamRaces.Human, ownStyle = "", ownPlace = "";

        string OwnFactionName { get { return Banners.NameOr(ownName); } }

        string NameOf(CampaignGame g) { return g.State.OwnName.Length > 0 ? g.State.OwnName : text.Faction(g.Defs.Factions[g.Player].Id).Name; }

        // From here on the map and the news call the player's faction by its own name.
        void Named()
        {
            text.OwnPlace = game.State.OwnName.Length > 0 ? defs.Factions[game.Player].Id : null;
            text.OwnName = game.State.OwnName;
        }

        void Begin(string id)
        {
            int seed = NewSeed();
            if (pendingOwn) StartOwn(OwnFactionName, ownRace, ownStyle, id, seed); else StartNew(id, seed);
            TourOfNewCampaign();
        }

        /// <summary>Starts a fresh campaign with a faction of the player's own, in a nation's place on the map.</summary>
        public void StartOwn(string name, string race, string style, string place, int seed)
        {
            lesson = null;
            game = CampaignGame.New(defs, seed, place, Difficulty);
            game.Found(name, race, style);
            savedGame = null;
            Named();
            ShowMap();
        }

        public void ShowOwn()
        {
            Showing = View.Own;
            root.Clear();
            ownStyle = FactionCards.FindOrFirst(MatchDefs(), ownRace, ownStyle).id;
            if (ownPlace.Length == 0) ownPlace = defs.Factions[0].Id;
            var card = MenuUi.Box("menu-card fe-sheet fe-campaign campaign-pick", root, "campaign-own-card");
            FrontendArt.Trim(card);
            var words = MenuUi.Box("fe-head__words", MenuUi.Box("fe-head", card));
            MenuUi.Text("Your own faction", "fe-heading", words);

            var field = new TextField("Its name") { name = "campaign-own-name", value = ownName.Length > 0 ? ownName : Banners.DefaultName, maxLength = Banners.MaxName };
            field.AddToClassList("fe-lan__field");
            field.RegisterValueChangedCallback(e => ownName = Banners.Clean(e.newValue));
            card.Add(field);

            MenuUi.Text("Its people", "fe-key-label", card);
            var people = MenuUi.Box("fe-rivals sk-rivals", card, "campaign-own-people");
            foreach (var r in MatchDefs().races.races) people.Add(MainMenu.PeopleChip("campaign-own-race-" + r.id, r, r.id == ownRace, () => { ownRace = r.id; ShowOwn(); }));

            MenuUi.Text("How it plays", "fe-key-label sk-raceline", card);
            var styles = MenuUi.Box("sk-posters", card, "campaign-own-styles");
            foreach (var b in FactionCards.Of(MatchDefs(), ownRace)) styles.Add(FactionCards.Card("campaign-own-style-" + b.id, MatchDefs(), b, b.id == ownStyle, () => { ownStyle = b.id; ShowOwn(); }));

            MenuUi.Text("Whose land and colours it takes over", "fe-key-label sk-raceline", card);
            var places = MenuUi.Box("fe-rivals sk-rivals", card, "campaign-own-places");
            foreach (var f in defs.Factions)
            {
                if (f.Elder) continue;
                string id = f.Id;
                var chip = FrontendUi.Card("campaign-own-place-" + id, "fe-rival", () => { ownPlace = id; ShowOwn(); });
                chip.EnableInClassList("fe-rival--on", id == ownPlace);
                var emblem = new FactionEmblem(id) { Alpha = 1f };
                emblem.AddToClassList("sk-chip__emblem");
                chip.Add(emblem);
                MenuUi.Text(text.Faction(id).Name, "fe-rival__name", chip);
                places.Add(chip);
            }

            var foot = MenuUi.Box("menu-row menu-row--end campaign-own__foot", card);
            foot.Add(FrontendUi.Button("campaign-own-back", "Back", ShowPick, false));
            foot.Add(FrontendUi.Button("campaign-own-start", "Start", () => PickFaction(ownPlace), true));
            FrontendArt.Skin(card);
        }
    }
}
