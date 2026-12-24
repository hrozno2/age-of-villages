using System;
using System.Text;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The one place a chat line's text comes from. The scripted voice is the only one now; a later voice could
    /// rewrite the scripted line in character and fall back to it.
    /// </summary>
    public interface IChatVoice
    {
        string Text(MatchState s, GameDefs d, ChatEntry e);
    }

    /// <summary>
    /// Lines written in advance in defs.json ("morale.lines"), keyed by event, personality and an optional condition
    /// (winning or losing), with slots {hero} {item} {building} {unit} {lane} {other} {number}.
    /// </summary>
    public sealed class ScriptedChatVoice : IChatVoice
    {
        public static readonly ScriptedChatVoice Instance = new ScriptedChatVoice();

        /// <summary>
        /// Picks the group and line for this hero and event: the groups for its personality whose condition holds
        /// (any personality when it has none), one line by a hash of tick, hero and event, never the hero's last line
        /// when there is another. False when no line fits.
        /// </summary>
        public static bool Pick(MatchState s, GameDefs d, HeroState h, ChatEvent e, int last, out int group, out int line)
        {
            group = line = -1;
            var groups = d.morale != null ? d.morale.lines : null;
            if (groups == null) return false;
            var p = MoraleSystem.PersonalityOf(s, d, h);
            string who = p != null ? p.id : "";
            string name = e.ToString();
            string mood = Mood(s, d, h.Owner);
            int total = Count(groups, name, who, mood);
            if (total == 0) { who = ""; total = Count(groups, name, who, mood); }
            if (total == 0) return false;
            int pick = (int)(MoraleSystem.Mix((uint)s.Tick * 2654435761u + (uint)h.Index, (uint)e + 101u) % (uint)total);
            for (int attempt = 0; attempt < 2; attempt++)
            {
                int k = pick;
                group = line = -1;
                for (int g = 0; g < groups.Count; g++)
                {
                    if (!Fits(groups[g], name, who, mood)) continue;
                    int n = groups[g].lines.Count;
                    if (k < n) { group = g; line = k; break; }
                    k -= n;
                }
                if (group * 256 + line != last || total == 1) return true;
                pick = (pick + 1) % total;
            }
            return true;
        }

        static int Count(System.Collections.Generic.List<ChatLineGroup> groups, string e, string who, string mood)
        {
            int n = 0;
            foreach (var g in groups) if (Fits(g, e, who, mood)) n += g.lines.Count;
            return n;
        }

        static bool Fits(ChatLineGroup g, string e, string who, string mood)
        {
            return g.lines != null && g.lines.Count > 0 && g.@event == e && (g.personality ?? "") == who
                && (string.IsNullOrEmpty(g.when) || g.when == mood);
        }

        // "winning" or "losing" by structure health left, "" when level.
        static string Mood(MatchState s, GameDefs d, int player)
        {
            if (s.Players.Length < 2) return "";
            int mine = LaneSystem.StructureHealth(s, player, d), theirs = LaneSystem.StructureHealth(s, Sides.Rival(s, player), d);
            return mine > theirs ? "winning" : mine < theirs ? "losing" : "";
        }

        public string Text(MatchState s, GameDefs d, ChatEntry e)
        {
            var groups = d.morale != null ? d.morale.lines : null;
            if (groups == null || e.Group < 0 || e.Group >= groups.Count) return "";
            var lines = groups[e.Group].lines;
            if (lines == null || e.Line < 0 || e.Line >= lines.Count) return "";
            var sb = new StringBuilder(lines[e.Line]);
            var h = Teams.At(s, e.Player, e.Hero);
            sb.Replace("{hero}", HeroName(d, h));
            sb.Replace("{item}", e.Item >= 0 && d.shop != null && d.shop.items != null && e.Item < d.shop.items.Count ? d.shop.items[e.Item].Label : "the next piece");
            sb.Replace("{building}", e.Building >= 0 && e.Building < d.buildings.Count ? d.buildings[e.Building].name : "that building");
            sb.Replace("{unit}", BondText(d, h, e.Unit));
            sb.Replace("{lane}", LaneName(d, e.Lane));
            sb.Replace("{other}", e.Other >= 0 && e.Other < s.Heroes.Length ? HeroName(d, s.Heroes[e.Other]) : "partner");
            var path = h != null && e.Number >= 0 ? BuildPaths.Get(d, h.Def, e.Number) : null; // hero paths round
            sb.Replace("{path}", path != null ? path.name : "my own road");
            sb.Replace("{number}", e.Number.ToString(System.Globalization.CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        /// <summary>The hero's name without "The ": "Marshal".</summary>
        public static string HeroName(GameDefs d, HeroState h)
        {
            if (h == null || d.heroes == null || h.Def < 0 || h.Def >= d.heroes.Count) return "";
            string n = d.heroes[h.Def].name ?? "";
            return n.StartsWith("The ", StringComparison.Ordinal) ? n.Substring(4) : n;
        }

        public static string LaneName(GameDefs d, int lane)
        {
            var names = d.morale != null ? d.morale.laneNames : null;
            if (lane < 0 || names == null || lane >= names.Count) return "any trail";
            return names[lane];
        }

        // How the hero's bonded creeps are named: "Lawman creeps", "Sparkers", "front-row creeps".
        static string BondText(GameDefs d, HeroState h, int unit)
        {
            var hero = h != null && d.heroes != null && h.Def >= 0 && h.Def < d.heroes.Count ? d.heroes[h.Def] : null;
            var bond = hero != null ? hero.bond : null;
            if (bond == null) return unit >= 0 && unit < d.units.Count ? d.units[unit].name + "s" : "creeps";
            switch (bond.kind)
            {
                case "Trait":
                    int t = DefIndex.Trait(d, bond.id);
                    return (t >= 0 ? d.traits[t].name : bond.id) + " creeps";
                case "Row":
                    return bond.id.ToLowerInvariant() + "-row creeps";
                default:
                    int u = DefIndex.Unit(d, bond.id);
                    return (u >= 0 ? d.units[u].name : bond.id) + "s";
            }
        }
    }
}
