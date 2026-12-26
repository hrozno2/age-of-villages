using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The factions to pick before a match (owner, 25 Dec): every people has three, and each brings its own play style, soldier
    /// buildings, shop and perks. The skirmish setup, the LAN lobby and the campaign's own faction show the same cards.
    /// </summary>
    public static class FactionCards
    {
        /// <summary>A people's factions.</summary>
        public static List<BoardBuild> Of(GameDefs d, string race) { return BuildBoard.Rules(d).builds.FindAll(b => BuildBoard.RaceOf(b) == (string.IsNullOrEmpty(race) ? StreamRaces.Human : race)); }

        /// <summary>The faction with this id when it is one of that people's; else null.</summary>
        public static BoardBuild Find(GameDefs d, string race, string id)
        {
            int i = BuildBoard.OfFaction(d, id);
            var b = i < 0 ? null : BuildBoard.Rules(d).builds[i];
            return b != null && Of(d, race).Contains(b) ? b : null;
        }

        /// <summary>That faction, or the one its people starts new players with.</summary>
        public static BoardBuild FindOrFirst(GameDefs d, string race, string id)
        {
            var of = Of(d, race);
            return Find(d, race, id) ?? of.Find(b => b.firstPick) ?? of[0];
        }

        /// <summary>The whole card: emblem and names, how it plays, its own buildings and the perks to come.</summary>
        public static VisualElement Card(string name, GameDefs d, BoardBuild b, bool on, Action pick)
        {
            var card = FrontendUi.Card(name, "fe-race sk-people sk-faction", pick);
            card.EnableInClassList("sk-people--on", on);
            var top = MenuUi.Box("sk-faction__top", card);
            var emblem = new StyleEmblem("sk-faction__emblem");
            emblem.Set(b);
            top.Add(emblem);
            var names = MenuUi.Box("sk-faction__names", top);
            MenuUi.Text(b.faction, "sk-faction__name", names);
            MenuUi.Text(b.name, "sk-faction__style", names);
            MenuUi.Text(b.line, "sk-faction__line", card);
            MenuUi.Text(b.text, "sk-people__line", card);
            MenuUi.Text("Its own buildings", "sk-people__key", card);
            var row = MenuUi.Box("sk-faction__icons", card);
            foreach (var id in b.buildings)
            {
                var def = StreamKinds.Building(d, x => x.id == id);
                if (def != null) Icon(row, name + "-page-" + id, PeopleNames.Icon(d, id, BuildBoard.RaceOf(b)), PeopleNames.Of(d, id, BuildBoard.RaceOf(b)) ?? def.name, () => WikiPopup.Building(card, id, BuildBoard.RaceOf(b)));
            }
            MenuUi.Text("Perks you pick from in the match", "sk-people__key", card);
            Pair(name, card, d, b, b.town);
            Pair(name, card, d, b, b.boomtown);
            // The card itself is the button; only what opens a page of the wiki is one of its own.
            foreach (var e in card.Query<VisualElement>().ToList()) if (e != card && !(e is Button)) e.pickingMode = PickingMode.Ignore;
            return card;
        }

        static void Pair(string name, VisualElement card, GameDefs d, BoardBuild b, List<BoardOption> pair)
        {
            var row = MenuUi.Box("sk-faction__icons", card);
            foreach (var o in pair) Icon(row, name + "-page-" + o.id, PerkIcon(d, o), o.name, () => WikiPopup.Perk(card, b, o));
        }

        // A picture and a name; a click opens its page.
        static void Icon(VisualElement row, string name, string key, string words, Action open)
        {
            var one = FrontendUi.Card(name, "sk-faction__one sk-faction__one--page", open);
            row.Add(one);
            var icon = new DrawnIcon(key);
            icon.AddToClassList("sk-faction__icon");
            one.Add(icon);
            MenuUi.Text(words, "sk-faction__word", one);
        }

        /// <summary>A small button with the emblem and the name.</summary>
        public static VisualElement Chip(string name, BoardBuild b, bool on, Action pick)
        {
            var chip = FrontendUi.Card(name, "fe-rival", pick);
            chip.EnableInClassList("fe-rival--on", on);
            var emblem = new StyleEmblem("sk-chip__emblem");
            emblem.Set(b);
            chip.Add(emblem);
            MenuUi.Text(b.faction, "fe-rival__name", chip);
            return MenuTip.On(chip, b.faction + ": " + b.name, b.line);
        }

        /// <summary>The picture of a perk: the building it opens, the soldier's building it is about, else what it does.</summary>
        public static string PerkIcon(GameDefs d, BoardOption o)
        {
            if (o.buildings != null && o.buildings.Count > 0) return Known(o.buildings[0]);
            if (o.stationFree) return "railstation";
            string unit = new[] { o.faster, o.escort, o.hunter, o.stampedeUnit, o.roarUnit, o.blastUnits != null && o.blastUnits.Count > 0 ? o.blastUnits[0] : null }.FirstNamed();
            if (unit != null)
            {
                var home = StreamKinds.Building(d, x => x.unlocksUnit == unit);
                return home != null ? Known(home.id) : unit == "preacher" ? "chapel" : "hangmanrifle";
            }
            if (o.revive) return "doctorsbag";
            if (o.mendTicks > 0) return "repair";
            if (o.groveMore > 0) return "grove";
            if (o.galleryDaze > 0 || o.galleryTravelLess > 0) return "mine";
            if (o.towerChill > 0) return "watchtower";
            if (o.sparkMore > 0) return "lightningrod";
            if (o.strikeTicks > 0) return o.strikeTurns ? "board" : "lightningcoil";
            if (o.marchPercent > 0) return "spurs";
            if (o.chill > 0) return "snakeoil";
            if (o.turnPoints > 0) return "undertakersflask";
            return o.heroGold > 0 ? "bank" : "upgrade";
        }

        static string FirstNamed(this string[] list) { foreach (var x in list) if (!string.IsNullOrEmpty(x)) return x; return null; }

        static string Known(string id) { return DrawnIcon.Known(id) ? id : "board"; }
    }
}
