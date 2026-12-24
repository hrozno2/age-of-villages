using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game's switch between groups that set off together and soldiers that never stop.</summary>
    public class StreamGroupsTests
    {
        static Match Grouped(string people = "human")
        {
            var m = StreamPeoplesKit.New(people);
            StreamPeoplesKit.Send(m, new SetGroups { Player = 0, On = true });
            return m;
        }

        static List<Unit> Mine(Match m) { return m.State.Units.FindAll(u => u.Owner == 0 && !u.IsHero && u.Hp > 0); }
        static bool Waits(Match m, Unit u) { return StreamGroups.Waits(m.State, m.Defs, u); }
        static int Every(Match m) { return m.Defs.houseRules.stream.groupTicks; }
        static void ToTheClock(Match m, int before) { while (m.State.Tick % Every(m) != Every(m) - before) m.Tick(); }
        static Building Tower(Match m, int owner, int lane, int tier) { return m.State.Buildings.First(b => b.Owner == owner && b.Lane == lane && b.Hp > 0 && m.Defs.buildings[b.Def].laneTier == tier); }
        static long ToHall(Match m, Vec2i p, int player = 0) { return Geo.DistSq(p, Geo.TileCenter(m.State.Map.TownHalls[player])); }

        // Soldiers on every trail, the first of them waiting.
        static Match Waiting()
        {
            var m = Grouped();
            foreach (string id in new[] { "sheriff", "range", "stable" }) StreamPeoplesKit.Put(m, id);
            for (int i = 0; i < 1500 && Mine(m).Count(u => Waits(m, u)) < 6; i++) m.Tick();
            Assert.GreaterOrEqual(Mine(m).Count(u => Waits(m, u)), 6, "some have come to the front");
            return m;
        }

        [Test]
        public void SoldiersWaitAtTheTowerAndSetOffTogetherOnTheClock()
        {
            var m = Waiting();
            var d = m.Defs;
            ToTheClock(m, 1);
            var there = Mine(m).FindAll(u => Waits(m, u));
            var onTheWay = Mine(m).FindAll(u => u.Waits && Geo.DistSq(u.Pos, StreamGroups.Front(m.State, d, 0, u.Lane)) > 12L * 12 * Geo.Tile * Geo.Tile);
            Assert.Greater(there.Count, 2);
            Assert.Greater(onTheWay.Count, 0);
            foreach (var u in there.Where(u => u.TargetEntityId == 0))
            {
                var tower = Tower(m, 0, u.Lane, 1);
                Assert.Less(Geo.DistSq(u.Pos, Geo.TileCenter(tower.Origin)), 11L * 11 * Geo.Tile * Geo.Tile, "by its trail's foremost tower");
            }
            Assert.AreEqual(1, StreamGroups.SecondsLeft(m.State, d));
            m.Tick(); m.Tick();
            Assert.AreEqual(d.houseRules.stream.groupTicks / 10, StreamGroups.SecondsLeft(m.State, d));
            foreach (var u in there) Assert.IsFalse(u.Waits, "all who waited set off");
            foreach (var u in onTheWay) Assert.IsTrue(u.Waits, "who is still walking goes with the next group");
            var from = there.ToDictionary(u => u.Id, u => ToHall(m, u.Pos));
            StreamPeoplesKit.Run(m, 60);
            foreach (var u in there.Where(u => u.Hp > 0 && u.TargetEntityId == 0)) Assert.Greater(ToHall(m, u.Pos), from[u.Id], "and marches on");
        }

        [Test]
        public void ATownIsNonstopUntilItSaysOtherwise()
        {
            var m = StreamPeoplesKit.New("human");
            StreamPeoplesKit.Put(m, "sheriff");
            StreamPeoplesKit.Run(m, 200);
            Assert.Greater(Mine(m).Count, 2);
            Assert.IsFalse(Mine(m).Any(u => u.Waits));
            var early = Mine(m);
            StreamPeoplesKit.Send(m, new SetGroups { Player = 0, On = true });
            StreamPeoplesKit.Run(m, 100);
            Assert.IsFalse(early.Any(u => u.Waits), "nobody on the way is called back");
            Assert.IsTrue(Mine(m).Any(u => u.Waits), "the new ones wait");
            Assert.IsFalse(StreamGroups.On(m.State, 1), "the other town has its own switch");
        }

        [Test]
        public void NonstopSendsEveryoneWhoWaitsAtOnce()
        {
            var m = Waiting();
            StreamPeoplesKit.Send(m, new SetGroups { Player = 0, On = false });
            Assert.IsFalse(Mine(m).Any(u => u.Waits));
        }

        [Test]
        public void EverythingOntoOneTrailGoesAtOnce()
        {
            var m = Grouped();
            StreamPeoplesKit.Put(m, "sheriff");
            StreamPeoplesKit.Send(m, new SendAll { Player = 0, Lane = 2 });
            int last = m.State.NextEntityId;
            StreamPeoplesKit.Run(m, 100);
            var sent = Mine(m).FindAll(u => u.Id >= last);
            Assert.Greater(sent.Count, 0);
            Assert.IsFalse(sent.Any(u => u.Waits));
        }

        [Test]
        public void ThePlaceFollowsTheFront()
        {
            for (int lane = 0; lane < 3; lane++)
                for (int player = 0; player < 2; player++)
                {
                    var m = StreamPeoplesKit.New("human");
                    long At() { return ToHall(m, StreamGroups.Front(m.State, m.Defs, player, lane), player); }
                    long outer = At();
                    Assert.Less(outer, ToHall(m, Geo.TileCenter(Tower(m, player, lane, 1).Origin), player), "on the town's side of its tower");
                    Tower(m, player, lane, 1).Hp = 0; m.Tick();
                    long inner = At();
                    Assert.Less(inner, outer, "a fallen tower moves it back");
                    Tower(m, player, lane, 2).Hp = 0; m.Tick();
                    var last = StreamGroups.Front(m.State, m.Defs, player, lane);
                    Assert.Less(At(), inner);
                    Assert.IsFalse(Placement.Reserved(m.State, m.Defs, player, new TilePos(last.X / Geo.Tile, last.Y / Geo.Tile)), "outside the town");
                    Assert.Less(At(), 45L * 45 * Geo.Tile * Geo.Tile, "but just outside");
                    var theirs = Tower(m, 1 - player, lane, 1);
                    var spot = theirs.Origin;
                    theirs.Hp = 0; m.Tick();
                    Assert.AreEqual(Geo.TileCenter(spot), StreamGroups.Front(m.State, m.Defs, player, lane), "a won spot moves it forward");
                }
        }

        [Test]
        public void OnEveryMapThePlaceIsByTheTower()
        {
            var layouts = new List<MapLayout>(BadlandsFamily.Layouts) { MapLayout.Badlands };
            foreach (var layout in layouts)
            {
                var m = StreamPeoplesKit.New("human", layout: layout);
                for (int p = 0; p < 2; p++)
                    for (int lane = 0; lane < Lanes.Count(m.State.Map); lane++)
                        Assert.Less(Geo.DistSq(StreamGroups.Front(m.State, m.Defs, p, lane), Geo.TileCenter(Tower(m, p, lane, 1).Origin)), 9L * 9 * Geo.Tile * Geo.Tile, layout + ", player " + p + ", trail " + lane);
            }
        }

        [Test]
        public void AfterATowerFallsTheyWaitFartherBackAndStillSetOff()
        {
            var m = Waiting();
            ToTheClock(m, 250);
            StreamPeoplesKit.Run(m, 100);
            var u = Mine(m).First(x => Waits(m, x) && x.TargetEntityId == 0);
            long was = ToHall(m, u.Pos);
            Tower(m, 0, u.Lane, 1).Hp = 0;
            StreamPeoplesKit.Run(m, 60);
            Assert.IsTrue(u.Waits);
            Assert.Less(ToHall(m, u.Pos), was, "it falls back");
            ToTheClock(m, 1);
            m.Tick(); m.Tick();
            Assert.IsFalse(u.Waits, "and leaves on the clock wherever it has got to");
        }

        [Test]
        public void WhoWaitsFightsAtItsPlaceButDoesNotRunAfterAnyone()
        {
            var m = Waiting();
            ToTheClock(m, 290);
            var at = StreamGroups.Front(m.State, m.Defs, 0, 1);
            var u = StreamPeoplesKit.Soldier(m, 0, "deputy", at);
            u.Lane = 1; u.Waits = true; u.Hp = u.MaxHp = 100000;
            var hall = Geo.TileCenter(m.State.Map.TownHalls[1]);
            var bait = StreamPeoplesKit.Soldier(m, 1, "deputy", u.Pos);
            long far = 0, reach = m.Defs.houseRules.stream.groupReach;
            bool fought = false;
            for (int i = 0; i < 250; i++)
            {
                // Always a step ahead of it, toward the enemy.
                long dx = hall.X - u.Pos.X, dy = hall.Y - u.Pos.Y, len = MovementSystem.CeilSqrt(dx * dx + dy * dy);
                bait.Pos = new Vec2i(u.Pos.X + (int)(dx * 3500 / len), u.Pos.Y + (int)(dy * 3500 / len));
                bait.Hp = bait.MaxHp = 100000;
                m.Tick();
                fought |= u.TargetEntityId == bait.Id;
                far = System.Math.Max(far, Geo.DistSq(u.Pos, at));
            }
            Assert.IsTrue(fought, "it takes on who comes near");
            Assert.LessOrEqual(far, (reach + 200) * (reach + 200), "and stays by its tower");
        }

        [Test]
        public void AirshipsWaitToo()
        {
            var m = Grouped();
            var ship = StreamPeoplesKit.Soldier(m, 0, "airship", Geo.TileCenter(new TilePos(m.State.Map.TownHalls[0].X + 12, m.State.Map.TownHalls[0].Y)));
            ship.Lane = 1; ship.Waits = true; ship.Hp = ship.MaxHp = 1000000;
            for (int i = 0; i < 2000 && !Waits(m, ship); i++) m.Tick();
            Assert.IsTrue(Waits(m, ship));
            ToTheClock(m, 1);
            m.Tick(); m.Tick();
            Assert.IsFalse(ship.Waits);
        }

        [Test]
        public void WhoChangesSidesWaitsWithItsPreacherAndNoOneElse()
        {
            var m = Grouped();
            var at = StreamGroups.Front(m.State, m.Defs, 0, 1);
            ToTheClock(m, 290);
            var preacher = StreamPeoplesKit.Soldier(m, 0, "preacher", at);
            preacher.Lane = 1; preacher.Waits = true;
            var foe = StreamPeoplesKit.Soldier(m, 1, "deputy", new Vec2i(at.X + 2000, at.Y));
            preacher.Hp = foe.Hp = 100000;
            for (int i = 0; i < 280 && foe.Owner == 1; i++) m.Tick();
            Assert.AreEqual(0, foe.Owner);
            Assert.IsTrue(foe.Waits);
        }

        [Test]
        public void TheSwitchAndWhoWaitsAreSavedAndReplayed()
        {
            var s = new MatchSession(MapLayout.Badlands, 3, 5, 0, TestWorld.LoadDefs(), houseRules: Stream.Id) { BotPlaysHuman = true };
            for (int i = 0; i < 20; i++) s.Step();
            s.Enqueue(new SetGroups { Player = 0, On = true });
            for (int i = 0; i < 1500; i++) s.Step();
            Assert.IsTrue(s.Match.State.Units.Any(u => u.Owner == 0 && u.Waits), "some wait as it is saved");
            StreamPeoplesKit.SavesAndPlaysOn(s);
            var save = SaveFile.From(s);
            save.Snapshot = null; save.Version = 1;
            var replayed = SaveFile.Load(SaveFile.Parse(save.Write()), TestWorld.LoadDefs(), out var error);
            Assert.IsNull(error);
            Assert.AreEqual(s.Match.Checksum(), replayed.Match.Checksum(), "a replay plays the same match");
            Assert.IsTrue(StreamGroups.On(replayed.Match.State, 0));
        }

        [Test]
        public void ASaveFromBeforeTheSwitchGoesOnAsNonstop()
        {
            var s = new MatchSession(MapLayout.Badlands, 3, 5, 0, TestWorld.LoadDefs(), houseRules: Stream.Id) { BotPlaysHuman = true };
            for (int i = 0; i < 1200; i++) s.Step();
            string text = SaveFile.From(s).Write();
            string old = Regex.Replace(Regex.Replace(text, @"(?m)^\s*Groups=.*\n", ""), @" Waits=\S+", "");
            var back = SaveFile.Load(SaveFile.Parse(SaveFile.Reseal(old)), TestWorld.LoadDefs(), out var error);
            Assert.IsNotNull(back, error);
            for (int i = 0; i < 300; i++) back.Step();
            for (int p = 0; p < 2; p++) Assert.IsFalse(StreamGroups.On(back.Match.State, p));
            Assert.IsFalse(back.Match.State.Units.Any(u => u.Waits));
        }

        [Test]
        public void ZzProbe()
        {
            foreach (bool on in new[] { false, true })
            {
                var d = TestWorld.LoadDefs();
                var s = new MatchSession(MapLayout.Badlands, 1, 5, 0, d, houseRules: Stream.Id) { BotPlaysHuman = true };
                var st = s.Match.State;
                for (int p = 0; p < 2; p++) s.Enqueue(new SetGroups { Player = p, On = on });
                var from = new Dictionary<int, Vec2i>();
                var kinds = new Dictionary<string, int>();
                int left = 0, stood = 0;
                for (int i = 0; i < 4000; i++)
                {
                    s.Step();
                    if (st.Tick % 100 != 0) continue;
                    foreach (var u in st.Units)
                    {
                        if (u.IsHero || u.Owner < 0 || u.Hp <= 0) continue;
                        if (u.Waits || u.TargetEntityId != 0 || u.Blocker != 0 || u.StunTicks > 0) { from.Remove(u.Id); continue; }
                        if (from.TryGetValue(u.Id, out var was)) { left++; if (Geo.DistSq(was, u.Pos) < 1000L * 1000)
                        {
                            stood++;
                            bool hero = st.Units.Exists(h => h.IsHero && h.Owner == u.Owner && Geo.DistSq(h.Pos, u.Pos) < 36L * 1000 * 1000);
                            bool foe = st.Units.Exists(h => h.Owner == 1 - u.Owner && Geo.DistSq(h.Pos, u.Pos) < 64L * 1000 * 1000);
                            string k = "p" + u.Owner + " lane " + u.Lane + " " + d.units[u.Def].id + (hero ? " by a hero" : " alone") + (foe ? " foe near" : "") + " t" + st.Tick / 1000 + " at " + u.Pos.X / 8000 * 8 + "," + u.Pos.Y / 8000 * 8;
                            kinds[k] = kinds.TryGetValue(k, out int n) ? n + 1 : 1;
                        } }
                        from[u.Id] = u.Pos;
                    }
                }
                TestContext.Out.WriteLine("groups " + on + ": " + stood + " of " + left);
                foreach (var k in kinds.OrderByDescending(x => x.Value).Take(40)) TestContext.Out.WriteLine("  " + k.Value + " " + k.Key);
            }
        }

        // Two computer towns in Groups: nobody waits on a gate or on the rails, and nobody who has left stands still.
        [TestCase(1)]
        [TestCase(2)]
        public void AWaitingGroupIsInNobodysWay(int seed)
        {
            var d = TestWorld.LoadDefs();
            var s = new MatchSession(MapLayout.Badlands, seed, 5, 0, d, houseRules: Stream.Id) { BotPlaysHuman = true };
            var st = s.Match.State;
            for (int p = 0; p < 2; p++) s.Enqueue(new SetGroups { Player = p, On = true });
            var from = new Dictionary<int, Vec2i>();
            int left = 0, stood = 0;
            for (int i = 0; i < 4000 && st.Winner == Winner.None; i++)
            {
                s.Step();
                if (st.Tick % 100 != 0) continue;
                foreach (var u in st.Units)
                {
                    if (u.IsHero || u.Owner < 0 || u.Hp <= 0) continue;
                    if (StreamGroups.Waits(st, d, u) && u.TargetEntityId == 0)
                        Assert.IsFalse(Walls.IsGateAt(st, u.Pos.X / Geo.Tile, u.Pos.Y / Geo.Tile), "a waiting soldier in a gate at tick " + st.Tick);
                    if (u.Waits || u.TargetEntityId != 0 || u.Blocker != 0 || u.StunTicks > 0) { from.Remove(u.Id); continue; }
                    if (from.TryGetValue(u.Id, out var was)) { left++; if (Geo.DistSq(was, u.Pos) < 1000L * 1000) stood++; }
                    from[u.Id] = u.Pos;
                }
            }
            Assert.Greater(left, 100);
            Assert.Less(stood * 100, left, stood + " of " + left + " looks at a marching soldier found it standing");
        }

        [Test]
        public void ThePlacesAreClearOfTheRailsAndOfEveryGate()
        {
            for (int seed = 1; seed <= 6; seed++)
            {
                var m = StreamPeoplesKit.New("human", seed: seed);
                for (int p = 0; p < 2; p++)
                    for (int lane = 0; lane < 3; lane++)
                    {
                        var at = StreamGroups.Front(m.State, m.Defs, p, lane);
                        TrainSystem.Project(m.State, at, out _, out long across);
                        Assert.Greater(System.Math.Abs(across), 4 * Geo.Tile, "seed " + seed + " player " + p + " trail " + lane + ": the group stands on the rails");
                    }
            }
        }
    }
}
