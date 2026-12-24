using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>Loads the shipped objectives.json into <see cref="ObjectiveDefs.Shipped"/> for the objective tests.</summary>
    public static class ObjectiveKit
    {
        public const string Path = "Assets/Game/Data/Resources/objectives.json";

        public static ObjectiveDefs Load()
        {
            var defs = JsonUtility.FromJson<ObjectiveDefs>(File.ReadAllText(Path));
            ObjectiveDefs.Shipped = defs;
            return defs;
        }

        /// <summary>A Badlands five-a-side session, both sides played by the bots, with this objective.</summary>
        public static MatchSession Session(int seed, string objective)
        {
            return new MatchSession(MapLayout.Badlands, seed, 5, 0, TestWorld.LoadDefs(), null, objective: objective, oldGame: true) { BotPlaysHuman = true };
        }

        public static List<ObjectiveEvent> Run(MatchSession m, int untilTick)
        {
            var seen = new List<ObjectiveEvent>();
            int next = 0;
            var st = m.Match.State.Objective;
            while (m.Match.State.Tick < untilTick && m.Match.State.Winner == Winner.None)
            {
                m.Step();
                for (int n = System.Math.Max(next, st.Dropped); n < st.Dropped + st.Events.Count; n++) seen.Add(st.Events[n - st.Dropped]);
                next = st.Dropped + st.Events.Count;
            }
            return seen;
        }
    }

    public class ObjectiveTests
    {
        ObjectiveDefs defs;

        [SetUp] public void Load() { defs = ObjectiveKit.Load(); }
        [TearDown] public void Unload() { ObjectiveDefs.Shipped = null; }

        [Test]
        public void TheShippedObjectivesAreSixKindsAndEightEvents()
        {
            Assert.IsEmpty(defs.Validate(), string.Join("\n", defs.Validate()));
            Assert.AreEqual(6, defs.objectives.Count);
            Assert.AreEqual(6, defs.objectives.Select(o => ObjectiveSystem.KindOf(o.kind)).Distinct().Count(), "each objective is its own kind of fight");
            Assert.AreEqual(8, defs.events.kinds.Count);
            Assert.AreEqual(8, defs.events.kinds.Select(k => RandomEvents.KindOf(k.kind)).Distinct().Count());
        }

        [Test]
        public void AMatchThatNamesNoObjectivePlaysExactlyAsWithoutTheLane()
        {
            var with = new MatchSession(MapLayout.Badlands, 5, 5, 0, TestWorld.LoadDefs(), oldGame: true) { BotPlaysHuman = true };
            ObjectiveDefs.Shipped = null;
            var without = new MatchSession(MapLayout.Badlands, 5, 5, 0, TestWorld.LoadDefs(), oldGame: true) { BotPlaysHuman = true };
            ObjectiveDefs.Shipped = defs;
            Assert.IsFalse(with.Match.State.Objective.On);
            for (int i = 0; i < 4500; i++)
            {
                with.Step(); without.Step();
                if (i % 500 == 499) Assert.AreEqual(without.Match.Checksum(), with.Match.Checksum(), "tick " + i);
            }
        }

        [Test]
        public void TheOldLayoutsIgnoreAnObjective()
        {
            var m = new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.ThreeLanes, 1), Seed = 1, TeamSize = 1, Objective = "dust_storm" }, TestWorld.LoadDefs());
            var plain = new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.ThreeLanes, 1), Seed = 1, TeamSize = 1 }, TestWorld.LoadDefs());
            Assert.IsFalse(m.State.Objective.On);
            TestWorld.Run(m, 300); TestWorld.Run(plain, 300);
            Assert.AreEqual(plain.Checksum(), m.Checksum());
        }

        [Test]
        public void RandomRollsAnObjectiveFromTheSeed()
        {
            var picked = new HashSet<int>();
            for (int seed = 1; seed <= 40; seed++)
            {
                var a = ObjectiveKit.Session(seed, ObjectiveSystem.Random);
                var b = ObjectiveKit.Session(seed, ObjectiveSystem.Random);
                Assert.IsTrue(a.Match.State.Objective.On);
                Assert.AreEqual(a.Match.State.Objective.Objective, b.Match.State.Objective.Objective, "same seed, same objective");
                picked.Add(a.Match.State.Objective.Objective);
            }
            Assert.GreaterOrEqual(picked.Count, 5, "forty seeds roll most of the six");
        }

        [Test]
        public void ARoundIsAnnouncedStartedAndSettledOnTime()
        {
            var t = defs.timing;
            foreach (var o in defs.objectives)
            {
                var m = ObjectiveKit.Session(3, o.id);
                var events = ObjectiveKit.Run(m, t.firstStartTicks + o.activeTicks + 5);
                var announce = events.First(e => e.Kind == ObjectiveEventKind.Announce);
                Assert.AreEqual(t.firstStartTicks - t.warningTicks, announce.Tick, o.id + " announced on time");
                Assert.AreEqual(t.firstStartTicks, events.First(e => e.Kind == ObjectiveEventKind.Start).Tick, o.id + " started on time");
                var won = events.Where(e => e.Kind == ObjectiveEventKind.Won).ToList();
                Assert.AreEqual(1, won.Count, o.id + " settled once");
                Assert.LessOrEqual(won[0].Tick, t.firstStartTicks + o.activeTicks, o.id + " settled within its time");
                Assert.AreEqual(ObjectivePhase.Idle, m.Match.State.Objective.Phase);
                Assert.AreEqual(t.firstStartTicks + t.repeatTicks, m.Match.State.Objective.NextStart, o.id + " repeats");
                TestContext.WriteLine(o.id + ": won by " + won[0].Player + " at " + won[0].Tick);
            }
        }

        [Test]
        public void EachSideSendsItsHeroesAndAPlayerCanKeepThemHome()
        {
            var m = ObjectiveKit.Session(2, "first_landing_relic");
            m.Enqueue(new SetObjectiveCommit { Player = 0, Heroes = 0 });
            ObjectiveKit.Run(m, defs.timing.firstStartTicks - defs.timing.warningTicks + 1);
            var st = m.Match.State.Objective;
            Assert.AreEqual(ObjectivePhase.Warning, st.Phase);
            Assert.AreEqual(0, st.Sent[0], "player 0 sent nobody");
            Assert.AreEqual(defs.contest.heroes, System.Convert.ToString(st.Sent[1], 2).Count(c => c == '1'), "player 1 sent its three");
            ObjectiveKit.Run(m, defs.timing.firstStartTicks + 300);
            Assert.Greater(st.Score[1], 0, "player 1's heroes channel the relic");
        }

        [Test]
        public void TheHeroesSentReachTheSiteByTheStart()
        {
            var m = ObjectiveKit.Session(4, "dust_storm");
            ObjectiveKit.Run(m, defs.timing.firstStartTicks + 2);
            var st = m.Match.State.Objective;
            Assert.AreEqual(ObjectivePhase.Active, st.Phase);
            int most = 0;
            for (int i = 0; i < 900 && st.Phase == ObjectivePhase.Active; i += 10)
            {
                ObjectiveKit.Run(m, m.Match.State.Tick + 10);
                if (st.Zones.Count > 0) most = System.Math.Max(most, st.Zones[0].Present0 + st.Zones[0].Present1);
            }
            Assert.Greater(most + st.Wins[0] + st.Wins[1], 0, "heroes came to the beacon and someone took it");
            TestContext.WriteLine("most at the beacon: " + most + ", wins " + st.Wins[0] + "/" + st.Wins[1]);
        }

        [Test]
        public void TheRelicsShotNeverDestroysAStructure()
        {
            for (int seed = 1; seed <= 1; seed++)
            {
                var m = ObjectiveKit.Session(seed, "first_landing_relic");
                var events = new List<ObjectiveEvent>();
                var st = m.Match.State.Objective;
                int next = 0;
                while (m.Match.State.Tick < defs.timing.firstStartTicks + 2 * defs.timing.repeatTicks && m.Match.State.Winner == Winner.None)
                {
                    m.Step();
                    for (int n = System.Math.Max(next, st.Dropped); n < st.Dropped + st.Events.Count; n++)
                    {
                        var e = st.Events[n - st.Dropped];
                        if (e.Kind != ObjectiveEventKind.Reward) continue;
                        var b = m.Match.State.Buildings.FirstOrDefault(x => x.Id == e.Target);
                        Assert.IsNotNull(b, "the target still stands");
                        Assert.Greater(b.Hp, 0);
                        events.Add(e);
                    }
                    next = st.Dropped + st.Events.Count;
                }
                TestContext.WriteLine("seed " + seed + ": " + events.Count + " shots, " + string.Join(",", events.Select(e => e.Value)));
            }
        }

        [Test]
        public void TheRewardGrowsEachRound()
        {
            Assert.AreEqual(100, ObjectiveSystem.RewardPercent(defs, 1));
            Assert.AreEqual(100 + defs.timing.rewardStepPercent, ObjectiveSystem.RewardPercent(defs, 2));
            Assert.AreEqual(defs.timing.maxRewardPercent, ObjectiveSystem.RewardPercent(defs, 99));
        }

        [Test]
        public void FourRandomEventsComeAndGoClearOfTheRounds()
        {
            var m = ObjectiveKit.Session(7, "water_rights");
            var st = m.Match.State.Objective;
            Assert.AreEqual(defs.events.count, st.Schedule.Count);
            Assert.AreEqual(st.Schedule.Count, st.Schedule.Select(e => e.Kind).Distinct().Count(), "no event twice");
            var t = defs.timing;
            var o = defs.objectives[st.Objective];
            foreach (var e in st.Schedule)
                for (int start = t.firstStartTicks; start <= t.lastStartTicks; start += t.repeatTicks)
                    Assert.IsFalse(e.Tick + defs.events.kinds[e.Kind].durationTicks > start - t.warningTicks && e.Tick < start + o.activeTicks,
                        defs.events.kinds[e.Kind].id + " at " + e.Tick + " overlaps the round at " + start);
            var other = ObjectiveKit.Session(8, "water_rights").Match.State.Objective.Schedule;
            Assert.IsFalse(other.Select(e => e.Kind * 100000 + e.Tick).SequenceEqual(st.Schedule.Select(e => e.Kind * 100000 + e.Tick)), "another seed, other events");
            var first = st.Schedule.Min(e => e.Tick);
            var events = ObjectiveKit.Run(m, first + 1300);
            Assert.GreaterOrEqual(events.Count(e => e.Kind == ObjectiveEventKind.EventEnd), 1, "the first event came and went");
        }

        [Test]
        public void EveryEventKindRuns()
        {
            // Events only, every kind: the defs' count raised to all eight.
            defs.events.count = defs.events.kinds.Count;
            defs.events.firstTicks = 300; defs.events.lastTicks = 300 + 8 * 1300;
            var m = ObjectiveKit.Session(11, ObjectiveSystem.EventsOnly);
            var st = m.Match.State.Objective;
            Assert.AreEqual(-1, st.Objective);
            Assert.AreEqual(8, st.Schedule.Count);
            var events = ObjectiveKit.Run(m, defs.events.lastTicks + 1300);
            foreach (var k in Enumerable.Range(0, 8))
                Assert.IsTrue(events.Any(e => e.Kind == ObjectiveEventKind.EventEnd && e.Objective == k), defs.events.kinds[k].id + " ended");
        }

        [Test]
        public void TheSameSeedPlaysTheSameAndASaveGoesOnExactly()
        {
            var a = ObjectiveKit.Session(9, "bounty_board");
            var b = ObjectiveKit.Session(9, "bounty_board");
            ObjectiveKit.Run(a, defs.timing.firstStartTicks + 200);
            ObjectiveKit.Run(b, defs.timing.firstStartTicks + 200);
            Assert.AreEqual(a.Match.Checksum(), b.Match.Checksum());
            // Mid-round: the outlaw is up.
            Assert.AreEqual(ObjectivePhase.Active, a.Match.State.Objective.Phase);
            var text = SaveFile.From(a).Write();
            var loaded = SaveFile.Load(SaveFile.Parse(text), TestWorld.LoadDefs(), null, out var error, null);
            Assert.IsNull(error, error);
            Assert.AreEqual(a.Match.Checksum(), loaded.Match.Checksum(), "loads as it was");
            for (int i = 0; i < 1500; i++)
            {
                a.Step(); loaded.Step();
                if (i % 100 == 99) Assert.AreEqual(a.Match.Checksum(), loaded.Match.Checksum(), "diverged by tick " + a.Match.State.Tick);
            }
        }
    
        [Test]
        public void TheObjectiveIsKeptInASaveAndItsReplay()
        {
            var defs = TestWorld.LoadDefs();
            var live = new MatchSession(MapLayout.Badlands, 3, 5, 0, defs, null, objective: "random", oldGame: true) { BotPlaysHuman = true };
            for (int i = 0; i < 400; i++) live.Step();
            var text = SaveFile.From(live).Write();
            var save = SaveFile.Parse(text);
            Assert.AreEqual("random", save.Objective);
            var loaded = SaveFile.Load(save, TestWorld.LoadDefs(), null, out var error, null);
            Assert.IsNull(error, error);
            Assert.AreEqual("random", loaded.Objective);
            var replayed = Replay.Run(SaveFile.Parse(text), TestWorld.LoadDefs(), out error);
            Assert.IsNull(error, error);
            Assert.AreEqual(live.Match.Checksum(), replayed.Match.Checksum());
            Assert.IsFalse(SaveFile.From(new MatchSession(MapLayout.Badlands, 3, 5, 0, defs, oldGame: true)).Write().Contains("objective="), "no objective, no line");
        }
    }
}
