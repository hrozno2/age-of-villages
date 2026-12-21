using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game's soldier stream: a steady flow from each building, down the trail it is set to, the first building free.</summary>
    public class StreamTests
    {
        static Match New(bool stream = true, int seed = 1)
        {
            return new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5, HouseRules = stream ? "stream" : null }, TestWorld.LoadDefs());
        }

        static void Run(Match m, int ticks) { for (int i = 0; i < ticks; i++) m.Tick(); }

        static void Rich(Match m) { foreach (var p in m.State.Players) { p.Wood = p.Gold = p.Food = 5000000; } }

        // Places the building at the first tile round the hall that takes it, and finishes and staffs it.
        static Building Put(Match m, int player, string id)
        {
            int def = DefIndex.Building(m.Defs, id);
            var hall = m.State.Map.TownHalls[player];
            for (int r = 4; r < 14; r++)
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x++)
                    {
                        var at = new TilePos(hall.X + x, hall.Y + y);
                        if (Placement.Validate(m.State, m.Defs, player, def, at) != PlacementResult.Ok) continue;
                        m.Enqueue(new PlaceBuilding { Player = player, Def = def, Origin = at });
                        m.Tick();
                        var b = m.State.Buildings.Last(x => x.Owner == player && x.Def == def);
                        b.BuildProgress = m.Defs.buildings[def].buildTicks;
                        return b;
                    }
            Assert.Fail("no room for " + id);
            return null;
        }

        static int Count(Match m, int player, int lane = -1) { return m.State.Units.Count(u => u.Owner == player && !u.IsHero && (lane < 0 || u.Lane == lane)); }

        [Test]
        public void ABuildingSendsASoldierEveryThreeSecondsForNothing()
        {
            var m = New();
            var b = Put(m, 0, "sheriff");
            for (int i = 0; i < 600 && Count(m, 0) == 0; i++) m.Tick();
            Assert.AreEqual(1, Count(m, 0), "the first soldier");
            Assert.IsTrue(b.Complete);
            Run(m, 90);
            Assert.AreEqual(4, Count(m, 0), "one more every 30 ticks");
            Assert.AreEqual(0, Count(m, 1), "the other town has no soldier building");
        }

        [Test]
        public void OnlyTheFirstSoldierBuildingIsFree()
        {
            var m = New();
            var p = m.State.Players[0];
            int def = DefIndex.Building(m.Defs, "sheriff");
            FactionSystem.BuildingCost(m.State, m.Defs, 0, def, out int wood, out int gold);
            Assert.AreEqual(0, wood + gold);
            Put(m, 0, "sheriff");
            FactionSystem.BuildingCost(m.State, m.Defs, 0, def, out wood, out gold);
            Assert.AreEqual(m.Defs.buildings[def].costWood, wood);
            Assert.AreEqual(m.Defs.buildings[def].costGold, gold);
            Demolition.DemolishRefund(m.State, m.Defs, m.State.Buildings.Last(x => x.Def == def), out wood, out gold);
            Assert.AreEqual(0, wood + gold, "what cost nothing gives nothing back");
            Assert.AreEqual(0, m.State.HouseRules.FreeBuilding[1], "the other town still has its own");
        }

        [Test]
        public void ABuildingSendsDownTheTrailItIsSetTo()
        {
            var m = New();
            var b = Put(m, 0, "sheriff");
            Assert.AreEqual(1, Stream.LaneOf(m.State, b.Id), "the middle trail first");
            m.Enqueue(new SetBuildingLane { Player = 1, BuildingId = b.Id, Lane = 0 });
            m.Enqueue(new SetBuildingLane { Player = 0, BuildingId = b.Id, Lane = 9 });
            m.Tick();
            Assert.AreEqual(1, Stream.LaneOf(m.State, b.Id), "not for the other town, and not to a trail there is none of");
            m.Enqueue(new SetBuildingLane { Player = 0, BuildingId = b.Id, Lane = 2 });
            Run(m, 300);
            Assert.Greater(Count(m, 0, 2), 2);
            Assert.AreEqual(Count(m, 0), Count(m, 0, 2));
        }

        [Test]
        public void AHigherLevelSendsStrongerSoldiers()
        {
            var m = New();
            var b = Put(m, 0, "sheriff");
            Run(m, 200);
            var plain = m.State.Units.Last(u => u.Owner == 0 && !u.IsHero);
            m.State.Tech.Buildings.Add(new BuildingTech { BuildingId = b.Id, Level = 3 });
            Run(m, 40);
            var better = m.State.Units.Last(u => u.Owner == 0 && !u.IsHero);
            Assert.AreEqual(plain.MaxHp * 180 / 100, better.MaxHp, 1);
            Assert.AreEqual(plain.Damage * 180 / 100, better.Damage, 1);
        }

        [Test]
        public void EverythingGoesDownOneTrailForAWhileAndThenBack()
        {
            var m = New();
            Rich(m);
            Put(m, 0, "sheriff"); Put(m, 0, "sheriff"); Put(m, 0, "sheriff");
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2 }, m.State.HouseRules.Posts.Select(p => p.Lane), "three buildings, three trails");
            m.Enqueue(new SendAll { Player = 0, Lane = 0 });
            m.Tick();
            int last = m.State.Units.Count == 0 ? 0 : m.State.Units.Max(u => u.Id);
            Run(m, m.Defs.houseRules.stream.allTicks - 5);
            var sent = m.State.Units.Where(u => u.Owner == 0 && !u.IsHero && u.Id > last).ToList();
            Assert.IsNotEmpty(sent);
            Assert.IsTrue(sent.All(u => u.Lane == 0));
            m.Enqueue(new SendAll { Player = 0, Lane = 2 });
            Run(m, 10);
            Assert.AreEqual(0, m.State.HouseRules.AllTicks[0], "not again before the wait is over");
            Run(m, 60);
            Assert.Greater(m.State.Units.Where(u => u.Owner == 0 && !u.IsHero).Select(u => u.Lane).Distinct().Count(), 1, "back to their own trails");
        }

        [Test]
        public void AFallenTowerMakesTheAttackersOnThatTrailStronger()
        {
            var m = New();
            Assert.AreEqual(0, Stream.FallenTowers(m.State, m.Defs, 0, 1));
            m.State.Buildings.First(b => b.Owner == 1 && b.Lane == 1 && m.Defs.buildings[b.Def].laneTier == 1).Hp = 0;
            m.Tick();
            Assert.AreEqual(1, Stream.FallenTowers(m.State, m.Defs, 0, 1));
            Assert.AreEqual(0, Stream.FallenTowers(m.State, m.Defs, 0, 0), "not on the other trails");
            Assert.AreEqual(0, Stream.FallenTowers(m.State, m.Defs, 1, 1), "not for the side that lost it");
        }

        [Test]
        public void SoldiersFillTheTrailInsteadOfWalkingInFile()
        {
            var m = New();
            var b = Put(m, 0, "sheriff");
            m.Enqueue(new SetBuildingLane { Player = 0, BuildingId = b.Id, Lane = 0 });
            Run(m, 700);
            int half = m.State.Map.Height / 2;
            var x = m.State.Units.Where(u => u.Owner == 0 && !u.IsHero && u.TargetEntityId == 0 && System.Math.Abs(u.Pos.Y / 1000 - half) < 22).Select(u => u.Pos.X).ToList();
            Assert.Greater(x.Count, 5);
            Assert.Greater(x.Max() - x.Min(), 1500, "across the trail");
            Assert.Less(x.Max() - x.Min(), 5000, "and on it");
        }

        [Test]
        public void ASaveOfACoreGamePlaysOnTheSame()
        {
            var s = new MatchSession(MapLayout.Badlands, 5, 5, 0, TestWorld.LoadDefs(), houseRules: "stream") { BotPlaysHuman = true };
            for (int i = 0; i < 2500; i++) s.Step();
            Assert.IsNotEmpty(s.Match.State.HouseRules.Posts);
            var back = SaveFile.Load(SaveFile.Parse(SaveFile.From(s).Write()), TestWorld.LoadDefs(), out string error);
            Assert.IsNotNull(back, error);
            Assert.AreEqual(s.Match.Checksum(), back.Match.Checksum());
        }

        // How many soldiers a match carries and what a tick costs then: run it by name.
        [Test, Explicit]
public void MeasureTheStream()
        {
            int seed = int.TryParse(System.Environment.GetEnvironmentVariable("CORE_SEED"), out int n) ? n : 4;
            var m = New(true, seed); var st = m.State; var d = m.Defs;
            var bots = new[] { new BotController(1, seed), new BotController(0, seed + 7919) };
            var w = System.Diagnostics.Stopwatch.StartNew();
            var orders = new System.Collections.Generic.List<Command>();
            for (int minute = 1; minute <= 40 && st.Winner == Winner.None && w.ElapsedMilliseconds < 80000; minute++)
            {
                for (int i = 0; i < 600; i++)
                {
                    orders.Clear();
                    foreach (var b in bots) b.Think(m, orders);
                    foreach (var c in orders) m.Enqueue(c);
                    m.Tick();
                }
                if (minute % 3 != 0) continue;
                var sb = new System.Text.StringBuilder("minute " + minute + " (" + w.ElapsedMilliseconds / 1000 + " s)");
                for (int p = 0; p < 2; p++)
                {
                    sb.Append(" | " + p + ":");
                    for (int l = 0; l < 3; l++)
                        sb.Append(" " + Count(m, p, l) + "s" + st.HouseRules.Posts.Count(x => x.Lane == l && st.Buildings.Any(b => b.Id == x.Building && b.Owner == p)) + "b" + (2 - Stream.FallenTowers(st, d, 1 - p, l)) + "t");
                    sb.Append(" hall " + st.Buildings.Where(b => b.Owner == p && d.buildings[b.Def].laneTier >= 3).Sum(b => b.Hp)
                        + " wall " + st.Buildings.Count(b => b.Owner == p && b.Def == DefIndex.Building(d, d.walls.wallId)) + " guns " + st.Buildings.Count(b => b.Owner == p && d.buildings[b.Def].towerDamage > 0 && d.buildings[b.Def].laneTier == 0)
                        + " level " + string.Join(",", st.Heroes.Where(h => h.Owner == p).Select(h => h.Level)));
                }
                System.Console.WriteLine(sb);
            }
            System.Console.WriteLine("winner " + st.Winner);
        }

        // Plays a saved match again and says how its stream went: CORE_SAVE=<file>, run by name.
        [Test, Explicit]
        public void RetellASavedMatch()
        {
            var full = SoakHarness.Defs();
            full.factions = UnityEngine.JsonUtility.FromJson<FactionRules>(System.IO.File.ReadAllText("Assets/Game/Data/Resources/factions.json"));
            var r = new Replay(SaveFile.Parse(System.IO.File.ReadAllText(System.Environment.GetEnvironmentVariable("CORE_SAVE"))), full);
            var st = r.Session.Match.State; var d = r.Session.Match.Defs;
            int next = 0;
            while (st.Tick < r.Save.Tick)
            {
                r.Advance(1);
                if (st.Tick < next) continue;
                next += 300;
                var sb = new System.Text.StringBuilder("at " + st.Tick / 600 + ":" + (st.Tick / 10 % 60).ToString("00"));
                for (int p = 0; p < 2; p++)
                {
                    sb.Append(" | " + p + ":");
                    for (int l = 0; l < 3; l++) sb.Append(" " + Count(r.Session.Match, p, l) + "s/" + (2 - Stream.FallenTowers(st, d, 1 - p, l)) + "t");
                    foreach (var x in st.HouseRules.Posts)
                    {
                        var b = st.Buildings.Find(y => y.Id == x.Building);
                        if (b != null && b.Owner == p) sb.Append(" " + d.buildings[b.Def].id + "@" + x.Lane + "L" + TownTech.Level(st, b) + (Stream.Works(d, b) ? "" : "(off" + (b.Complete ? " w" + b.Workers : "") + ")"));
                    }
                    sb.Append(" stock " + st.Players[p].Food / 1000 + "/" + st.Players[p].Wood / 1000 + "/" + st.Players[p].Gold / 1000 + " free " + (st.Players[p].Population - st.Buildings.Where(b => b.Owner == p).Sum(b => b.Assigned)) + " hero " + string.Join(",", st.Heroes.Where(h => h.Owner == p).Select(h => h.Level)));
                }
                System.Console.WriteLine(sb);
            }
            r.Advance(1);
            System.Console.WriteLine("at same as saved: " + r.Matches);
        }
    }
}
