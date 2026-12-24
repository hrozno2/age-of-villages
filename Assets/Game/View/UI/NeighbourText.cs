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
            var lines = new List<string>();
            foreach (var g in links.GroupBy(l => l.Pair))
            {
                var p = StreamNeighbours.Pairs(d)[g.Key];
                lines.Add("<b>" + p.name + (g.Count() > 1 ? " x" + g.Count() : "") + "</b>: " + p.text + (g.Any(l => l.Works) ? "" : " When both are finished."));
            }
            return lines.Count > 0 ? string.Join("\n", lines) : "No neighbour here";
        }

        /// <summary>The kinds a building is good beside, as names; many soldier buildings together are "any soldier building".</summary>
        public static string Beside(GameDefs d, List<int> friends)
        {
            var trains = friends.FindAll(f => !string.IsNullOrEmpty(d.buildings[f].unlocksUnit));
            var names = friends.Where(f => trains.Count < 4 || !trains.Contains(f)).Select(f => d.buildings[f].name).ToList();
            if (trains.Count >= 4) names.Insert(0, "any soldier building");
            return names.Count > 0 ? "Good beside: " + string.Join(", ", names) : "";
        }

        /// <summary>The links a standing building is in, one line each; "" for none.</summary>
        public static string Now(MatchState s, GameDefs d, Building b)
        {
            var lines = new List<string>();
            foreach (var l in StreamNeighbours.Links(s, d))
            {
                if (l.A != b.Id && l.B != b.Id) continue;
                var p = StreamNeighbours.Pairs(d)[l.Pair];
                var other = s.Buildings.Find(x => x.Id == (l.A == b.Id ? l.B : l.A));
                if (other == null) continue; // it fell this very tick
                lines.Add("<b>" + p.name + "</b>" + (l.A == b.Id ? ": " + p.text : " helps the " + d.buildings[other.Def].name) + (l.Works ? "" : " (not working yet)"));
            }
            return string.Join("\n", lines);
        }
    }
}
