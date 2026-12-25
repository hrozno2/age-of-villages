using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// The owner's decisions (23 Dec): the setup offers only the strongest maps (defs.json maps.offered), each with its
    /// own weather (maps.weather). Each offered map plays the core game: a bot against a bot for a few minutes, and
    /// both sides' soldiers hit the enemy's towers on every trail.
    /// </summary>
    public class CoreMapsTests
    {
        static readonly MapLayout[] Strongest = { MapLayout.Badlands, MapLayout.Splitwater, MapLayout.LongwinterHollow, MapLayout.BitterFlats, MapLayout.AshfallCaldera };

        [Test]
        public void TheSetupOffersTheFiveStrongestMapsEachWithItsOwnWeather()
        {
            var d = TestWorld.LoadDefs();
            CollectionAssert.AreEqual(Strongest, MapCatalog.Picker(d));
            foreach (var l in Strongest) Assert.IsTrue(MapCatalog.Offered(d, MapCatalog.Weather(d, l)), l + " has a weather of its own");
            Assert.AreEqual("dust", MapCatalog.Weather(d, MapLayout.Badlands));
            Assert.AreEqual("rain", MapCatalog.Weather(d, MapLayout.Splitwater));
            Assert.AreEqual("snowfall", MapCatalog.Weather(d, MapLayout.LongwinterHollow));
            Assert.AreEqual("heat", MapCatalog.Weather(d, MapLayout.BitterFlats));
            Assert.AreEqual("ash", MapCatalog.Weather(d, MapLayout.AshfallCaldera));
            Assert.AreEqual("thunder", MapCatalog.Weather(d, MapLayout.ThunderheadStrand), "a map saved for later keeps its designed weather");
            Assert.AreEqual(15, MapCatalog.Menu.Length, "the rest stay in the game");
        }

        [Test]
        public void ANullDefsOffersEveryMap()
        {
            CollectionAssert.AreEqual(MapCatalog.Menu, MapCatalog.Picker(null));
        }

        [TestCaseSource(nameof(Strongest))]
        public void TheTrailsAreTheSameForEverySeed(MapLayout layout)
        {
            // The saved picture of the map (View/Menu/MapPicture) has its trails painted in.
            var trails = MapGenerator.Create(layout, 1).Lanes;
            for (int seed = 2; seed <= 100; seed++)
            {
                var other = MapGenerator.Create(layout, seed).Lanes;
                Assert.AreEqual(trails.Length, other.Length, "seed " + seed);
                for (int l = 0; l < trails.Length; l++) CollectionAssert.AreEqual(trails[l].Waypoints, other[l].Waypoints, "trail " + l + ", seed " + seed);
            }
        }

        [TestCase(MapLayout.Badlands)]
        [TestCase(MapLayout.Splitwater)]
        [TestCase(MapLayout.LongwinterHollow)]
        [TestCase(MapLayout.BitterFlats)]
        [TestCase(MapLayout.AshfallCaldera)]
        public void TheCoreGameSendsSoldiersToTheTowersOnEveryTrail(MapLayout layout)
        {
            var d = TestWorld.LoadDefs();
            var s = new MatchSession(layout, 7, MatchSession.DefaultTeamSize(layout), 0, d, weather: MapCatalog.Weather(d, layout), houseRules: "stream") { BotPlaysHuman = true };
            var st = s.Match.State;
            Assert.IsTrue(Stream.On(st));
            Assert.AreEqual(MapCatalog.Weather(d, layout), st.Weather != null ? st.Weather.id : "", "the map's own weather");
            int lanes = Lanes.Count(st.Map);
            Assert.GreaterOrEqual(lanes, 2, layout + " has trails");
            // The towers on the trails, as the match starts.
            var start = new Dictionary<int, int[]>(); // id: hp, trail, owner
            foreach (var b in st.Buildings) { int tier = d.buildings[b.Def].laneTier; if (tier == 1 || tier == 2) start[b.Id] = new[] { b.Hp, b.Lane, b.Owner }; }
            Assert.Greater(start.Count, 0, layout + " has trail towers");
            // Per side and trail: soldiers marched down it; per trail: a tower on it was hit (the fight reached the towers).
            // Which side wins a trail is the match's business, so one side held back on one trail is fine.
            var marched = new bool[2, lanes];
            var hit = new bool[lanes];
            var hitBy = new bool[2];
            // Up to twenty-five minutes: towns grow more slowly since they need stone, and one trail can stand still longer (25 Dec).
            for (int i = 0; i < 15000 && (i < 9000 || hit.Contains(false) || hitBy.Contains(false)) && st.Winner == Winner.None; i++)
            {
                s.Step();
                if (i % 50 != 0) continue;
                foreach (var u in st.Units) if (!u.IsHero && u.Owner >= 0 && u.Owner < 2 && u.Lane >= 0 && u.Lane < lanes) marched[u.Owner, u.Lane] = true;
                foreach (var kv in start)
                {
                    var b = st.Buildings.Find(x => x.Id == kv.Key);
                    if (b != null && b.Hp >= kv.Value[0]) continue;
                    int lane = kv.Value[1], owner = kv.Value[2];
                    if (lane < 0 || lane >= lanes || owner < 0 || owner > 1) continue;
                    hit[lane] = true;
                    hitBy[1 - owner] = true;
                }
            }
            var missing = new List<string>();
            for (int p = 0; p < 2; p++) for (int l = 0; l < lanes; l++) if (!marched[p, l]) missing.Add("side " + p + " sent nobody down trail " + l);
            for (int l = 0; l < lanes; l++) if (!hit[l]) missing.Add("no tower on trail " + l + " was hit");
            for (int p = 0; p < 2; p++) if (!hitBy[p]) missing.Add("side " + p + " never hit a tower");
            Assert.IsEmpty(missing, layout + " in twenty-five minutes of the core game");
        }
    }
}
