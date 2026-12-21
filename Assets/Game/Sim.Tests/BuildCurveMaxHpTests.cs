using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Night 20's soak: under rain or ash (buildings -5%) a building's hp passed its lowered max health and the invariant
    // check stopped the match. An unfinished site climbed the build curve to its def's hp (Badlands seed 19: mine 159 at
    // 493 of 475), and a fortify's new guard post started at its def's hp (Thunderhead Strand seed 19: 450 of 427).
    public class BuildCurveMaxHpTests
    {
        [Test]
        public void RainyBadlandsSeed19KeepsEveryBuildingAtOrUnderItsMaxToTick5060()
        {
            Replay(MapLayout.Badlands, 19, new[] { "human", "hag" }, 5060);
        }

        [Test]
        public void RainyThunderheadStrandSeed19GuardPostsStartAtTheirMaxToTick13990()
        {
            Replay(MapLayout.ThunderheadStrand, 19, new[] { "human", "ancient_elf" }, 13990);
        }

        // The soak matrix's spec for that seed (no factions, no fuzz, rain), played to the failing tick, checked every tick.
        static void Replay(MapLayout layout, int seed, string[] races, int until)
        {
            var spec = new SoakHarness.Spec
            {
                Layout = layout, Seed = seed, TeamSize = 5, Human = seed % 2, Fog = false, // the match as it was found, before blind bots
                Races = races, Factions = new string[] { null, null }, Weather = "rain",
                MaxTicks = until + 1, SaveChecks = 0, TwinTicks = 0, WatchStalls = false,
            };
            string first = null;
            var r = SoakHarness.Play(spec, session =>
            {
                if (first != null) return;
                var s = session.Match.State;
                var d = session.Match.Defs;
                foreach (var b in s.Buildings)
                {
                    int max = TownTech.MaxHp(s, d, b);
                    if (b.Hp > max) { first = "t" + s.Tick + " building " + b.Id + " (" + d.buildings[b.Def].id + ") hp " + b.Hp + " above max " + max; return; }
                }
            });
            Assert.IsNull(r.Error, "threw: " + r.Error);
            Assert.GreaterOrEqual(r.Tick, until, "the match ended early, so the case was not replayed");
            Assert.IsNull(first, first);
            Assert.IsEmpty(r.Broken, string.Join("\n", r.Broken));
        }
    }
}
