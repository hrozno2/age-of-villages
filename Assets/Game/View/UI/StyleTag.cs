using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game: one violet label with the play style's name on everything a pick on the build board gave or changed
    /// (owner, 25 Dec): buildings, soldiers, shop items, the heroes' bonus and the messages.
    /// </summary>
    public static class StyleTag
    {
        /// <summary>The label's colour, for words inside a line.</summary>
        const string Violet = "#CDA8F5";

        public static Label Make(VisualElement parent, string cls)
        {
            return HudArt.Text("", "style-tag hidden " + cls, parent);
        }

        /// <summary>Writes the label; no words, no label.</summary>
        public static void Set(Label tag, string text)
        {
            PanelKit.Set(tag, text ?? "");
            tag.EnableInClassList("hidden", string.IsNullOrEmpty(text));
        }

        /// <summary>The name in the label's colour, for the middle of a line.</summary>
        public static string Coloured(string name) { return "<color=" + Violet + ">" + name + "</color>"; }

        /// <summary>The player's play style by name, or null before the pick.</summary>
        public static string Mine(MatchState s, GameDefs d, int player)
        {
            int build = BuildBoard.On(s, d) ? BuildBoard.BuildOf(s, player) : -1;
            return build >= 0 ? BuildBoard.Rules(d).builds[build].name : null;
        }

        static bool Has(BoardOption o, string id) { return o.buildings != null && o.buildings.Contains(id); }

        static bool Brings(BoardBuild b, string id)
        {
            return Has(b, id) || (b.town != null && b.town.Exists(o => Has(o, id))) || (b.boomtown != null && b.boomtown.Exists(o => Has(o, id)));
        }

        /// <summary>The play style this building comes with: the player's own when it opened it, else (a testing map) the first that would, its own people's before the others'. Null for a building every town has.</summary>
        public static string Opens(MatchState s, GameDefs d, int player, int def)
        {
            if (!BuildBoard.On(s, d)) return null;
            string id = d.buildings[def].id;
            if (BuildBoard.First(s, d, player, o => Has(o, id)) != null) return Mine(s, d, player);
            var builds = BuildBoard.Rules(d).builds;
            for (int i = 0; i < builds.Count; i++) if (BuildBoard.Offers(s, d, player, i) && Brings(builds[i], id)) return builds[i].name;
            var other = builds.Find(b => Brings(b, id));
            return other != null ? other.name : null;
        }

        /// <summary>A pick with where it comes from: "Big Guns", "Big Guns, Gatling Line", "Perk, Self-Repair".</summary>
        static string Name(MatchState s, GameDefs d, int player, BoardOption o)
        {
            string style = Mine(s, d, player);
            return BuildBoard.Rules(d).perks.Contains(o) ? "Perk, " + o.name : o.name == style ? style : style + ", " + o.name;
        }

        /// <summary>Everything the player picked, a line each with what it does.</summary>
        public static List<string> All(MatchState s, GameDefs d, int player)
        {
            var lines = new List<string>();
            foreach (var o in BuildBoard.Picks(s, d, player)) lines.Add(Name(s, d, player, o) + ": " + o.text);
            return lines;
        }

        // Whether a pick opened this building, or changes what it does or whom it sends; squads: also who walks along with everybody's squads.
        static bool Changes(GameDefs d, BoardOption o, BuildingDef def, int index, bool squads)
        {
            string unit = def.unlocksUnit;
            if (Has(o, def.id)) return true;
            var places = d.houseRules.stream.places;
            if (places != null && def.id == places.station && (o.stationFree || o.trainPercent > 0)) return true;
            if (def.towerDamage > 0 && (o.towerSightPercent > 0 || o.towerChill > 0)) return true;
            if (o.groveMore > 0 && StreamElves.IsGrove(d, index)) return true;
            if (string.IsNullOrEmpty(unit)) return false;
            return o.faster == unit || o.hunter == unit || (o.blastUnits != null && o.blastUnits.Contains(unit))
                || (squads && (!string.IsNullOrEmpty(o.escort) || o.extraSoldier));
        }

        /// <summary>The label of a standing building: its owner's play style when a pick opened or changes it, "Perk" when only a perk does, else null.</summary>
        public static string Of(MatchState s, GameDefs d, int player, int def, bool squads)
        {
            if (!BuildBoard.On(s, d)) return null;
            string tag = null;
            foreach (var o in BuildBoard.Picks(s, d, player))
            {
                if (!Changes(d, o, d.buildings[def], def, squads)) continue;
                if (!BuildBoard.Rules(d).perks.Contains(o)) return Mine(s, d, player);
                tag = "Perk";
            }
            return tag ?? Opens(s, d, player, def);
        }

        /// <summary>The hover card of that label: each pick that has to do with the building, and what it does.</summary>
        public static CardInfo Why(MatchState s, GameDefs d, int player, int def)
        {
            var c = new CardInfo { Title = "From the play style", Icon = "board" };
            foreach (var o in BuildBoard.Picks(s, d, player))
                if (Changes(d, o, d.buildings[def], def, true)) c.Effects.Add(Name(s, d, player, o) + ": " + o.text);
            if (c.Effects.Count == 0) c.Effects.Add("This building comes with the play style " + Opens(s, d, player, def) + ".");
            return c;
        }

        /// <summary>The play style that brings this item to the player's shop: only completed items differ from style to style; null for the rest.</summary>
        public static string Item(MatchState s, GameDefs d, int player, int item)
        {
            string style = Mine(s, d, player);
            return style != null && d.shop.items[item].tier == 3 && BuildBoard.Rules(d).builds[BuildBoard.BuildOf(s, player)].items != null && !BuildBoard.OffSale(s, d, player, item) ? style : null;
        }

        /// <summary>For the end of a message: whose pick made it happen; "" when none did.</summary>
        public static string Because(MatchState s, GameDefs d, int player, Func<BoardOption, bool> pick)
        {
            return BuildBoard.First(s, d, player, pick) != null ? " (" + Coloured("play style " + Mine(s, d, player)) + ")" : "";
        }
    }
}
