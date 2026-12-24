using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>Big fights (setup "fights"): a different objective each round, on every skirmish map, clear of everything else.</summary>
    public class BigFightTests
    {
        ObjectiveDefs defs;

        [SetUp] public void Load() { defs = ObjectiveKit.Load(); }
        [TearDown] public void Unload() { ObjectiveDefs.Shipped = null; }

        static MatchSession Session(MapLayout map, int seed, bool calls = true, string objective = ObjectiveSystem.Fights)
        {
            return new MatchSession(map, seed, 5, 0, TestWorld.LoadDefs(), null, objective: objective, openCalls: calls, oldGame: true) { BotPlaysHuman = true };
        }

        public static IEnumerable<MapLayout> Maps() { return MapCatalog.Menu.Where(BadlandsFamily.IsFamily); }

        static int Bits(int v) { return System.Convert.ToString(v, 2).Count(c => c == '1'); }

        // ---------------- which fights, where ----------------

        [Test]
        public void EveryRoundIsAnotherFightAndTheSeedDecidesWhich()
        {
            var firsts = new HashSet<int>();
            for (int seed = 1; seed <= 12; seed++)
            {
                var a = Session(MapLayout.Badlands, seed).Match.State;
                var b = Session(MapLayout.Badlands, seed).Match.State;
                Assert.AreEqual(a.Objective.Objective, b.Objective.Objective, "same seed, same fight");
                CollectionAssert.AreEqual(a.Objective.Bag, b.Objective.Bag);
                Assert.IsFalse(a.Objective.Bag.Contains(a.Objective.Objective), "the first is out of the bag");
                firsts.Add(a.Objective.Objective);
            }
            Assert.GreaterOrEqual(firsts.Count, 3);
            var m = Session(MapLayout.Badlands, 3);
            var events = ObjectiveKit.Run(m, 8000);
            var kinds = events.Where(e => e.Kind == ObjectiveEventKind.Start).Select(e => e.Objective).ToList();
            Assert.GreaterOrEqual(kinds.Count, 4, "rounds by 8000");
            Assert.AreEqual(kinds.Count, kinds.Distinct().Count(), "no fight comes twice before the others had their turn: " + string.Join(",", kinds));
        }

        [Test]
        public void FightsComeAtThreeMinutesThenEveryThreeAndTheFirstIsTheSmallest()
        {
            var t = defs.fights;
            Assert.AreEqual(1800, t.firstStartTicks);
            Assert.AreEqual(1800, t.repeatTicks);
            var m = Session(MapLayout.Badlands, 5);
            var events = ObjectiveKit.Run(m, t.firstStartTicks + 2 * t.repeatTicks + 1);
            CollectionAssert.AreEqual(new[] { 1800, 3600, 5400 }, events.Where(e => e.Kind == ObjectiveEventKind.Start).Select(e => e.Tick));
            CollectionAssert.AreEqual(new[] { 1500, 3300, 5100 }, events.Where(e => e.Kind == ObjectiveEventKind.Announce).Select(e => e.Tick));
            Assert.Less(ObjectiveSystem.RewardPercent(t, 1), 100);
            Assert.Less(ObjectiveSystem.RewardPercent(t, 1), ObjectiveSystem.RewardPercent(t, 2));
            Assert.AreEqual(t.maxRewardPercent, ObjectiveSystem.RewardPercent(t, 99));
        }

        [TestCaseSource(nameof(Maps))]
        public void EveryFightOfAMapStandsOnOpenGroundBothTownsReach(MapLayout layout)
        {
            var faults = new StringBuilder();
            int fits = 0;
            for (int i = 0; i < defs.objectives.Count; i++)
            {
                var o = defs.objectives[i];
                if (!defs.Fits(MapGenerator.Create(layout, 1), i)) continue;
                fits++;
                for (int seed = 1; seed <= 6; seed++)
                {
                    var m = MapGenerator.Create(layout, seed);
                    int[] w0 = GroundKit.Walk(m, m.TownHalls[0]), w1 = GroundKit.Walk(m, m.TownHalls[1]);
                    bool herd = ObjectiveSystem.KindOf(o.kind) == ObjectiveKind.Herd;
                    var places = o.sites.Select(s => ObjectiveSites.Tile(m, s)).ToList();
                    for (int k = 0; k < places.Count; k++)
                    {
                        // Heroes fight at the herd, not at its corrals.
                        if (herd && k > 0) continue;
                        var t = places[k];
                        int a = w0[t.Y * m.Width + t.X], b = w1[t.Y * m.Width + t.X], open = GroundKit.OpenPercent(m, w0, t, o.radius / Geo.Tile);
                        if (a < 0 || b < 0) faults.AppendLine(o.id + " " + o.sites[k].point + " seed " + seed + ": blocked at " + t.X + "," + t.Y);
                        else if (GroundKit.NearestCamp(m, t) < GroundKit.CampRoom && ObjectiveSystem.KindOf(o.kind) != ObjectiveKind.Wagon)
                            faults.AppendLine(o.id + " " + o.sites[k].point + " seed " + seed + ": in a camp's lap at " + t.X + "," + t.Y);
                        else if (open < GroundKit.LeastOpen) faults.AppendLine(o.id + " " + o.sites[k].point + " seed " + seed + ": only " + open + "% open at " + t.X + "," + t.Y);
                    }
                    if (ObjectiveSystem.KindOf(o.kind) == ObjectiveKind.Wagon && !GroundKit.WayOpen(m, w0, places[0], places[1], o.radius / Geo.Tile))
                        faults.AppendLine(o.id + " seed " + seed + ": the way is closed somewhere");
                    if (herd && !GroundKit.WayOpen(m, w0, places[1], places[2], o.radius / Geo.Tile))
                        faults.AppendLine(o.id + " seed " + seed + ": the herd's way is closed somewhere");
                }
            }
            Assert.IsEmpty(faults.ToString(), layout + "\n" + faults);
            Assert.GreaterOrEqual(fits, 4, "enough different fights for a match");
        }

        // ---------------- no overlap ----------------

        [TestCaseSource(nameof(Maps))]
        public void NothingElseLandsOnAFightAndTheMapKeepsItsOwnEvents(MapLayout layout)
        {
            // Seed 21 on Sawtooth Gorge ends at 3:10 with or without fights: both teams run past each other down its one lane to the halls.
            var m = Session(layout, layout == MapLayout.SawtoothGorge ? 1 : 21);
            var s = m.Match.State;
            var st = s.Objective;
            int fights = 0, small = 0, own = 0, clash = 0, warned = 0;
            bool wasOwn = false, wasSmall = false;
            while (s.Tick < 7200 && s.Winner == Winner.None)
            {
                m.Step();
                bool fight = st.Phase == ObjectivePhase.Warning || st.Phase == ObjectivePhase.Active;
                bool smallOn = RandomEvents.Live(s) != null, ownOn = GroundKit.MapBusy(s);
                if (fight && (smallOn || ownOn)) clash++;
                if (st.Phase == ObjectivePhase.Active) warned = 1; else if (warned == 1) { fights++; warned = 0; }
                if (smallOn && !wasSmall) small++;
                if (ownOn && !wasOwn) own++;
                wasOwn = ownOn; wasSmall = smallOn;
            }
            TestContext.WriteLine(layout + ": " + fights + " fights, " + small + " small events, " + own + " map events by " + s.Tick);
            Assert.AreEqual(0, clash, "ticks with a small event, train or map event during a fight");
            Assert.GreaterOrEqual(fights, 3);
            Assert.IsTrue(!GroundKit.HasMapEvents(s) || own > 0, "the map's own events still come");
        }

        // ---------------- the choice ----------------

        [Test]
        public void HoldTheLanesKeepsEveryoneAndTheNextFightAsksAgain()
        {
            var t = defs.fights;
            var m = Session(MapLayout.Badlands, 5);
            var st = m.Match.State.Objective;
            m.BotPlaysHuman = false;
            ObjectiveKit.Run(m, t.firstStartTicks - t.warningTicks + 2);
            Assert.AreEqual(ObjectivePhase.Warning, st.Phase);
            Assert.AreEqual(defs.contest.heroes, Bits(st.Sent[0]), "the default is to ride");
            m.Enqueue(new SetObjectiveCommit { Player = 0, Heroes = 0 });
            ObjectiveKit.Run(m, m.Match.State.Tick + 2);
            Assert.AreEqual(0, st.Sent[0], "held, after the heroes were picked");
            m.Enqueue(new SetObjectiveCommit { Player = 0, Heroes = -1 });
            ObjectiveKit.Run(m, m.Match.State.Tick + 2);
            Assert.AreEqual(defs.contest.heroes, Bits(st.Sent[0]), "and changed its mind");
            m.Enqueue(new SetObjectiveCommit { Player = 0, Heroes = 0 });
            ObjectiveKit.Run(m, t.firstStartTicks + 5);
            Assert.AreEqual(ObjectivePhase.Active, st.Phase);
            Assert.AreEqual(0, st.Sent[0]);
            ObjectiveKit.Run(m, t.firstStartTicks + t.repeatTicks - t.warningTicks + 2);
            Assert.AreEqual(2, st.Round);
            Assert.AreEqual(defs.contest.heroes, Bits(st.Sent[0]), "the answer was for one fight");
        }

        [Test]
        public void TheAnswerIsLockedOnceTheFightBegins()
        {
            var t = defs.fights;
            var m = Session(MapLayout.Badlands, 5);
            m.BotPlaysHuman = false;
            var st = m.Match.State.Objective;
            ObjectiveKit.Run(m, t.firstStartTicks + 2);
            Assert.AreEqual(ObjectivePhase.Active, st.Phase);
            int sent = st.Sent[0], commit = st.Commit[0];
            m.Enqueue(new SetObjectiveCommit { Player = 0, Heroes = 0 });
            ObjectiveKit.Run(m, t.firstStartTicks + 4);
            Assert.AreEqual(sent, st.Sent[0]);
            Assert.AreEqual(commit, st.Commit[0]);
        }

        [Test]
        public void TheBotAnswersForItselfAndSometimesHolds()
        {
            var t = defs.fights;
            int rides = 0, holds = 0;
            for (int seed = 1; seed <= 8; seed++)
            {
                var m = Session(MapLayout.Badlands, seed);
                var st = m.Match.State.Objective;
                for (int r = 0; r < 3; r++)
                {
                    ObjectiveKit.Run(m, t.firstStartTicks + r * t.repeatTicks - 2);
                    if (st.Phase != ObjectivePhase.Warning) continue;
                    for (int p = 0; p < 2; p++)
                    {
                        Assert.GreaterOrEqual(st.Commit[p], 0, "answered");
                        if (st.Commit[p] == 0) holds++; else rides++;
                    }
                }
            }
            TestContext.WriteLine("rides " + rides + ", holds " + holds);
            Assert.Greater(rides, holds, "it mostly rides");
            Assert.Greater(holds, 0, "but not always");
        }

        // ---------------- team calls ----------------

        [Test]
        public void OpenCallsWorkFromTheFirstMinuteAndAnOfficeMakesThemQuicker()
        {
            var d = TestWorld.LoadDefs();
            var open = Session(MapLayout.Badlands, 2).Match.State;
            var shut = Session(MapLayout.Badlands, 2, false).Match.State;
            Assert.AreEqual(CallResult.NoTelegraph, TeamCalls.Check(shut, d, 0, TeamCallKind.GroupUp, 0));
            for (int p = 0; p < 2; p++) Assert.AreEqual(CallResult.Ok, TeamCalls.Check(open, d, p, TeamCallKind.GroupUp, 0), "side " + p);
            int bare = TeamCalls.CooldownFor(open, d, 0, TeamCallKind.GroupUp);
            Assert.Greater(bare, d.support.callCooldownTicks[0], "slower than with an office");
        }

        [Test]
        public void TheBotCallsWithoutAnOfficeWhenCallsAreOpen()
        {
            int calls = 0;
            for (int seed = 1; seed <= 3 && calls == 0; seed++)
            {
                var m = Session(MapLayout.Badlands, seed);
                var s = m.Match.State;
                while (s.Tick < 6000 && s.Winner == Winner.None)
                {
                    m.Step();
                    for (int p = 0; p < 2; p++)
                        if (s.Support.Sides[p].CallsIssued > 0 && !SupportSystem.Has(s, m.Match.Defs, p, SupportSystem.Telegraph)) calls++;
                }
            }
            Assert.Greater(calls, 0);
        }

        // ---------------- off, saves, the two machines ----------------

        [Test]
        public void WithoutTheSetupNothingOfItIsOn()
        {
            var s = new MatchSession(MapLayout.Badlands, 5, 5, 0, TestWorld.LoadDefs(), oldGame: true).Match.State;
            Assert.IsFalse(s.Objective.On);
            Assert.IsFalse(s.Objective.Rotates);
            Assert.IsFalse(s.Support.OpenCalls);
            Assert.IsTrue(ObjectiveSystem.Clear(s, 100000), "nothing holds the map's events back");
        }

        [Test]
        public void ASaveAndAReplayOfABigFightGoOnExactly()
        {
            var a = Session(MapLayout.IronhorseCut, 9);
            ObjectiveKit.Run(a, defs.fights.firstStartTicks - 100); // warned of, answered
            var text = SaveFile.From(a).Write();
            var save = SaveFile.Parse(text);
            Assert.AreEqual(ObjectiveSystem.Fights, save.Objective);
            Assert.IsTrue(save.OpenCalls);
            var loaded = SaveFile.Load(save, TestWorld.LoadDefs(), null, out var error, null);
            Assert.IsNull(error, error);
            Assert.AreEqual(a.Match.Checksum(), loaded.Match.Checksum());
            var replayed = Replay.Run(SaveFile.Parse(text), TestWorld.LoadDefs(), out error);
            Assert.IsNull(error, error);
            Assert.AreEqual(a.Match.Checksum(), replayed.Match.Checksum(), "the replay");
            for (int i = 0; i < 3000; i++)
            {
                a.Step(); loaded.Step();
                if (i % 100 == 99) Assert.AreEqual(a.Match.Checksum(), loaded.Match.Checksum(), "diverged by tick " + a.Match.State.Tick);
            }
        }

        [Test]
        public void TheLogTellsOfEachFight()
        {
            var lines = new List<string>();
            var m = Session(MapLayout.Badlands, 5);
            new MatchLog(m, lines.Add);
            while (m.Match.State.Tick < 3300) m.Step();
            Assert.IsTrue(lines.Any(l => l.Contains("big_fight") && l.Contains("Announce")), "announced");
            Assert.IsTrue(lines.Any(l => l.Contains("big_fight") && l.Contains("Start") && l.Contains("sent0")), "started, with who went");
            Assert.IsTrue(lines.Any(l => l.Contains("big_fight") && l.Contains("Won")), "settled");
        }
    }

    /// <summary>What the ground and the map's own events do, for the big fights' tests.</summary>
    static class GroundKit
    {
        /// <summary>Percent of the ground round a site a hero must be able to stand on.</summary>
        public const int LeastOpen = 60;
        /// <summary>The same beside a wagon's or a herd's way, and the tiles between a fight and the nearest camp.</summary>
        public const int LeastBeside = 40, CampRoom = 7;

        public static int[] Walk(MapDef m, TilePos from)
        {
            var dist = Enumerable.Repeat(-1, m.Width * m.Height).ToArray();
            var q = new Queue<int>();
            dist[from.Y * m.Width + from.X] = 0;
            q.Enqueue(from.Y * m.Width + from.X);
            while (q.Count > 0)
            {
                int i = q.Dequeue(), x = i % m.Width, y = i / m.Width;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (!m.InBounds(nx, ny) || TerrainRules.IsBlocking(m.At(nx, ny)) || dist[ny * m.Width + nx] >= 0) continue;
                    dist[ny * m.Width + nx] = dist[i] + 1;
                    q.Enqueue(ny * m.Width + nx);
                }
            }
            return dist;
        }

        /// <summary>A train, the Night Freight or one of the map's events is warned of or running.</summary>
        public static bool MapBusy(MatchState s)
        {
            if (s.Lane.Train.Phase != TrainPhase.Idle || s.Frontier.Freight.Phase != TrainPhase.Idle) return true;
            foreach (var e in s.Lane.Events.Sites) if (e.Phase != MapEventPhase.Idle) return true;
            return false;
        }

        public static bool HasMapEvents(MatchState s) { return s.Lane.Events.Sites.Length > 0; }

        public static int OpenPercent(MapDef m, int[] walk, TilePos t, int r)
        {
            int open = 0, all = 0;
            for (int y = -r; y <= r; y++)
                for (int x = -r; x <= r; x++)
                {
                    if (x * x + y * y > r * r) continue;
                    all++;
                    if (m.InBounds(t.X + x, t.Y + y) && walk[(t.Y + y) * m.Width + t.X + x] >= 0) open++;
                }
            return open * 100 / all;
        }

        /// <summary>Whether the straight way between two places is open: every tile of it walkable, and some room beside it.</summary>
        public static bool WayOpen(MapDef m, int[] walk, TilePos a, TilePos b, int r)
        {
            for (int k = 0; k <= 100; k++)
            {
                var t = new TilePos(a.X + (b.X - a.X) * k / 100, a.Y + (b.Y - a.Y) * k / 100);
                if (walk[t.Y * m.Width + t.X] < 0 || OpenPercent(m, walk, t, r) < LeastBeside) return false;
            }
            return true;
        }

        public static int NearestCamp(MapDef m, TilePos t)
        {
            long best = long.MaxValue;
            foreach (var c in m.Camps) best = System.Math.Min(best, (long)(c.Pos.X - t.X) * (c.Pos.X - t.X) + (long)(c.Pos.Y - t.Y) * (c.Pos.Y - t.Y));
            return best == long.MaxValue ? 999 : (int)System.Math.Sqrt(best);
        }
    }
}
