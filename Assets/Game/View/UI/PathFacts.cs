using System.Collections.Generic;
using System.Text;
using AgeOfVillages.Sim;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// HUD theme round: what tells a hero's build paths apart at a glance, shared by the pick (<see cref="PathPicker"/>)
    /// and the Hero Shop's rows: the path's kind as an icon and word, the next item along it for this hero with its
    /// price, and, for the whole posse, the home buildings its builds need (the town's build list for this team).
    /// </summary>
    public static class PathFacts
    {
        /// <summary>The icon class for a path kind (Damage, Survival, Mobility, Utility).</summary>
        public static string KindIcon(string kind)
        {
            switch (kind)
            {
                case "Damage": return "icon-t-knife";
                case "Survival": return "icon-t-coat";
                case "Mobility": return "icon-t-spur";
                default: return "icon-t-coil";
            }
        }

        /// <summary>"path-kind--damage" and so on: the tag's class.</summary>
        public static string KindClass(string kind)
        {
            return "path-kind--" + (string.IsNullOrEmpty(kind) ? "utility" : kind.ToLowerInvariant());
        }

        /// <summary>The first item of path k the hero does not own yet, or -1 when it owns them all.</summary>
        public static int NextItem(MatchState s, GameDefs d, HeroState h, int k)
        {
            var items = h != null ? BuildPaths.Items(s, d, h.Def, k) : null;
            if (items == null) return -1;
            foreach (int it in items) if (!h.Items.Contains(it)) return it;
            return -1;
        }

        /// <summary>
        /// "Next: Brass Spyglass, 70 gold" (or "Complete: all six items"). When the next item is one every path of the
        /// hero starts with, the line names what this path takes after it, the first item it does not share
        /// ("Next: Silver Spurs, then Pearl Grips"), so the three lines differ.
        /// </summary>
        public static string NextLine(MatchState s, GameDefs d, HeroState h, int k)
        {
            int it = NextItem(s, d, h, k);
            if (it < 0) return "Complete: all six items";
            if (Shared(s, d, h, it))
            {
                int own = FirstOwn(s, d, h, k);
                if (own >= 0) return "Next: " + d.shop.items[it].name + ", then " + d.shop.items[own].name;
            }
            var sp = s.Shop != null && h.Owner >= 0 && h.Owner < s.Shop.Players.Length ? s.Shop.Players[h.Owner] : null;
            return "Next: " + d.shop.items[it].name + ", " + ShopPanel.PriceText(d, sp, it) + " gold";
        }

        // True when every path of the hero has the item.
        static bool Shared(MatchState s, GameDefs d, HeroState h, int item)
        {
            int n = BuildPaths.Count(d, h.Def);
            if (n < 2) return false;
            for (int k = 0; k < n; k++)
                if (System.Array.IndexOf(BuildPaths.Items(s, d, h.Def, k), item) < 0) return false;
            return true;
        }

        // The first item of path k the hero does not own and not every path has, or -1.
        static int FirstOwn(MatchState s, GameDefs d, HeroState h, int k)
        {
            foreach (int it in BuildPaths.Items(s, d, h.Def, k))
                if (!h.Items.Contains(it) && !Shared(s, d, h, it)) return it;
            return -1;
        }

        /// <summary>The path each hero follows, or the one it would start on when it has none yet.</summary>
        public static int PathOrDefault(MatchState s, GameDefs d, HeroState h)
        {
            int k = BuildPaths.ChosenIndex(s, d, h);
            return k >= 0 ? k : BuildPaths.DefaultFor(s, d, h);
        }

        /// <summary>
        /// The town's build list for this posse: each home building its heroes' builds need (picked, or the default
        /// while unpicked), with who needs it and whether the town has one. "" without paths.
        /// </summary>
        public static string TownLine(MatchState s, GameDefs d, int player, out int missing)
        {
            missing = 0;
            if (!BuildPaths.Active(d) || s.TeamSize <= 0) return "";
            var homes = new List<int>();
            var who = new List<string>();
            for (int k = 0; k < s.TeamSize; k++)
            {
                var h = Teams.At(s, player, k);
                if (h == null) continue;
                int path = PathOrDefault(s, d, h);
                var p = path >= 0 ? BuildPaths.Get(d, h.Def, path) : null;
                int home = p != null ? Signatures.HomeDef(d, p) : -1;
                if (home < 0) continue;
                string name = HudArt.ShortName(MatchEvents.HeroName(d, h.Def));
                int at = homes.IndexOf(home);
                if (at < 0) { homes.Add(home); who.Add(name); }
                else who[at] += ", " + name;
            }
            if (homes.Count == 0) return "";
            var sb = new StringBuilder("Town builds for this posse:  ");
            for (int i = 0; i < homes.Count; i++)
            {
                bool has = Signatures.HasComplete(s, player, homes[i]);
                if (!has) missing++;
                if (i > 0) sb.Append("   ·   ");
                sb.Append(d.buildings[homes[i]].name).Append(has ? " ✔" : "").Append(" (").Append(who[i]).Append(')');
            }
            return sb.ToString();
        }

        /// <summary>The hover card of one build path: what it does, what it needs, what comes next, and when it locks.</summary>
        public static CardInfo Card(MatchState s, GameDefs d, int player, HeroState h, int k)
        {
            var p = BuildPaths.Get(d, h.Def, k);
            if (p == null) return null;
            var c = new CardInfo { Title = p.name, IconClass = KindIcon(p.kind) };
            if (p.signature != null && !string.IsNullOrEmpty(p.signature.text)) c.Effects.Add(p.signature.text);
            if (Signatures.Active(d)) c.Effects.Add("Half of it at " + Signatures.Rules(d).markItems + " items of this build, all of it at 6");
            string home = PathPicker.HomeText(s, d, player, p, out bool has);
            if (home.Length > 0) c.Needs.Add(home);
            c.Needs.Add(NextLine(s, d, h, k));
            bool mine = BuildPaths.ChosenIndex(s, d, h) == k;
            if (Signatures.Active(d) && Signatures.Locked(s, d, h)) c.Blocked = mine ? "" : "This hero's build is locked";
            else c.Hint = mine ? "This hero's build" : "Click to pick it. It locks at " + Signatures.Rules(d).lockItems + " items";
            return c;
        }

        /// <summary>A small kind tag: the kind's icon and its word, for a card or a shop row.</summary>
        public static VisualElement KindTag(string kind, VisualElement parent, string name = null)
        {
            var tag = HudArt.Box("path-kind " + KindClass(kind), parent, name);
            tag.Add(HudArt.Icon(KindIcon(kind), "path-kind__icon"));
            HudArt.Text(string.IsNullOrEmpty(kind) ? "Utility" : kind, "path-kind__word", tag);
            return tag;
        }

    }
}
