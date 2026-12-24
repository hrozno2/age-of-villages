using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>Owner, 24 Dec: the game picks each side's five heroes. All eight turn up, on every offered map, in mixed squads.</summary>
    public class StreamSquadsTests
    {
        [Test]
        public void EveryHeroTurnsUpOnEveryOfferedMapInAMixedSquad()
        {
            var d = TestWorld.LoadDefs();
            foreach (var name in d.maps.offered)
            {
                var layout = (MapLayout)System.Enum.Parse(typeof(MapLayout), name);
                var seen = new HashSet<string>();
                for (int seed = 1; seed <= 12; seed++)
                {
                    var m = new Match(new MatchSetup { Map = MapGenerator.Create(layout, seed), Seed = seed, TeamSize = 5, HouseRules = "stream" }, TestWorld.LoadDefs());
                    int lanes = Lanes.Count(m.State.Map);
                    for (int p = 0; p < 2; p++)
                    {
                        var mine = m.State.Heroes.Where(h => h.Owner == p).ToList();
                        var roles = mine.Select(h => m.Defs.heroes[h.Def].role).ToList();
                        Assert.AreEqual(5, mine.Select(h => h.Def).Distinct().Count(), layout + ": five different heroes");
                        Assert.IsTrue(roles.Contains("tank") || roles.Contains("diver"), layout + ": somebody in front");
                        Assert.IsTrue(roles.Contains("support") || roles.Contains("healer"), layout + ": somebody who heals");
                        Assert.AreEqual(lanes, mine.Select(h => h.Lane).Distinct().Count(), layout + ": a hero on every trail");
                        foreach (var h in mine) seen.Add(m.Defs.heroes[h.Def].id);
                    }
                }
                Assert.AreEqual(d.heroes.Count, seen.Count, layout + ": all heroes turn up; seen " + string.Join(", ", seen));
            }
        }
    }
}
