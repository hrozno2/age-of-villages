using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Night 20's soak: about one match in eight with Ancient Elves stopped on "board slot N points at gone unit X". The
    // Sweep turns an enemy fighter to the elves' side for a while; it keeps its slot on its own town's board. When it died
    // while turned, the dead were taken off and the slot freed on its new owner's board, so its own town's slot still
    // pointed at it.
    // (Fair sides moved every match with lanes: seeds 1 and 2 have the case now, 7 and 5 had it before.)
    public class TurnedFighterSlotTests
    {
        [Test]
        public void SnowySawtoothGorgeSeed1FreesTheSlotOfAFighterThatDiedTurnedToTick5100()
        {
            Replay(MapLayout.SawtoothGorge, 1, new[] { "ancient_elf", "orc" }, "snow", 5100);
        }

        [Test]
        public void WheelhouseSeed2FreesTheSlotOfAFighterThatDiedTurnedToTick6200()
        {
            Replay(MapLayout.Wheelhouse, 2, new[] { "ancient_elf", "ancient_elf" }, null, 6200);
        }

        // The soak matrix's spec for that seed (no factions, no fuzz), played past the failing tick, checked every tick.
        static void Replay(MapLayout layout, int seed, string[] races, string weather, int until)
        {
            var spec = new SoakHarness.Spec
            {
                Layout = layout, Seed = seed, TeamSize = 5, Human = seed % 2,
                Races = races, Factions = new string[] { null, null }, Weather = weather,
                MaxTicks = until + 1, CheckEvery = 1, SaveChecks = 0, TwinTicks = 0, WatchStalls = false,
            };
            // Turned fighters seen last tick, and whether one left the field while still turned (the case replayed).
            var turned = new Dictionary<int, int>();
            bool diedTurned = false;
            var r = SoakHarness.Play(spec, session =>
            {
                var s = session.Match.State;
                var now = new Dictionary<int, int>();
                foreach (var t in s.Lattice.Turned) now[t.UnitId] = t.EndTick;
                foreach (var kv in turned)
                {
                    if (now.ContainsKey(kv.Key) || s.Tick >= kv.Value) continue;
                    bool alive = false;
                    foreach (var u in s.Units) if (u.Id == kv.Key) { alive = true; break; }
                    if (!alive) diedTurned = true;
                }
                foreach (var t in s.Lattice.Turned)
                {
                    bool alive = false;
                    foreach (var u in s.Units) if (u.Id == t.UnitId) { alive = true; break; }
                    if (!alive && s.Tick < t.EndTick) diedTurned = true;
                }
                turned = now;
            });
            Assert.IsNull(r.Error, "threw: " + r.Error);
            Assert.GreaterOrEqual(r.Tick, until, "the match ended early, so the case was not replayed");
            Assert.IsEmpty(r.Broken, string.Join("\n", r.Broken));
            Assert.IsTrue(diedTurned, "no fighter died while turned, so the case was not replayed");
        }
    }
}
