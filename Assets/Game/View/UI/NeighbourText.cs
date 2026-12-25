using System.Collections.Generic;
using System.Linq;
using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>The words for good neighbours: what a spot would give, whom a building is good beside, and what one has now.</summary>
    public static class NeighbourText
    {
        /// <summary>While placing: one line for each pair the spot makes, or that there is none here.</summary>
        public static string Spot(GameDefs d, List<NeighbourLink> links)
        {
            return links.Count > 0 ? Lines(d, links, " When both are finished.", (p, g) => Times(g.Count()) + ": " + StreamNeighbours.Says(p)) : "No bonus here. That is fine.";
        }

        /// <summary>The links a standing building is in, one line for each pair, and its links in an Ancient Elf grid; "" for none.</summary>
        public static string Now(MatchState s, GameDefs d, Building b)
        {
            string Name(int id) { var x = s.Buildings.Find(o => o.Id == id); return x == null ? "" : d.buildings[x.Def].name; }
            return Join(Lines(d, StreamNeighbours.Links(s, d).Where(l => l.A == b.Id || l.B == b.Id), " (not working yet)", (p, g) => g.Any(l => l.A == b.Id)
                ? ": " + StreamNeighbours.Says(p)
                : " helps the " + string.Join(", ", g.GroupBy(l => Name(l.A)).Select(n => n.Key + Times(n.Count())))),
                Grid(s, d, b.Owner, b.Def, StreamAncients.LinksAt(s, d, b.Owner, b.Def, b.Origin).Count));
        }

        /// <summary>Ancient Elves: a building of this kind with this many links, and the sparks its soldiers carry for them; "" for another people.</summary>
        public static string Grid(MatchState s, GameDefs d, int player, int def, int links)
        {
            if (!StreamAncients.Plays(s, d, player)) return "";
            if (!StreamAncients.Links(s, d, def)) return "Never links";
            string line = links == 0 ? "No link here" : "Links with " + links + (links == 1 ? " building" : " buildings");
            return string.IsNullOrEmpty(d.buildings[def].unlocksUnit) ? line : line + ": its soldiers carry " + Sparks(StreamAncients.Sparks(s, d, player, links));
        }

        public static string Sparks(int n) { return (n == 0 ? "no" : n.ToString()) + (n == 1 ? " spark" : " sparks"); }

        /// <summary>These lines under each other, without the empty ones.</summary>
        public static string Join(params string[] lines) { return string.Join("\n", lines.Where(l => l.Length > 0)); }

        static string Lines(GameDefs d, IEnumerable<NeighbourLink> links, string idle, System.Func<NeighbourPair, IEnumerable<NeighbourLink>, string> says)
        {
            return string.Join("\n", links.GroupBy(l => l.Pair).Select(g => "<b>" + StreamNeighbours.Pairs(d)[g.Key].name + "</b>" + says(StreamNeighbours.Pairs(d)[g.Key], g) + (g.Any(l => l.Works) ? "" : idle)));
        }

        static string Times(int n) { return n > 1 ? " x" + n : ""; }

        /// <summary>Two kinds a building is good beside, by name; "any soldier building" where a pair takes them all.</summary>
        public static string Beside(MatchState s, GameDefs d, int player, int def, List<int> friends)
        {
            bool all = StreamNeighbours.AnySoldiers(s, d, player, def);
            var names = friends.Where(f => !all || string.IsNullOrEmpty(d.buildings[f].unlocksUnit)).Select(f => d.buildings[f].name).ToList();
            if (all) names.Insert(0, string.IsNullOrEmpty(d.buildings[def].unlocksUnit) ? "any soldier building" : "any other soldier building");
            return names.Count > 0 ? "Good beside: " + string.Join(", ", names.Take(2)) : "";
        }
    }
}
