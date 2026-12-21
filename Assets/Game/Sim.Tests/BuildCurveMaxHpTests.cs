using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Night 20's soak: under rain (buildings -5%) an unfinished site's hp climbed the build curve to its def's hp, past
    // the lower max health, and the invariant check stopped the match (Badlands seed 19: mine 159 at 493 of 475).
    public class BuildCurveMaxHpTests
    {
        [Test]
        public void RainyBadlandsSeed19KeepsEveryBuildingAtOrUnderItsMaxToTick5060()
        {
            var spec = new SoakHarness.Spec
            {
                Layout = MapLayout.Badlands, Seed = 19, TeamSize = 5, Human = 1,
                Races = new[] { "human", "hag" }, Factions = new string[] { null, null }, Weather = "rain",
                MaxTicks = 5061, SaveChecks = 0, TwinTicks = 0, WatchStalls = false,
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
            Assert.GreaterOrEqual(r.Tick, 5060, "the match ended early, so the case was not replayed");
            Assert.IsNull(first, first);
            Assert.IsEmpty(r.Broken, string.Join("\n", r.Broken));
        }
    }
}
