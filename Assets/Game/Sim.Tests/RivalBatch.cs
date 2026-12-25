using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// Throw-away: what the computer's towns do in the core game, one line a side and match. BAL_SEEDS matches on Badlands and
    /// the first of them on Splitwater: Tools/cloud-rules.sh BRANCH --filter "FullyQualifiedName~RivalBatch" --parts 16 --set
    /// "BAL_RULES=stream BAL_SEEDS=4 BAL_SWAP=1".
    /// </summary>
    public class RivalBatch
    {
        static readonly int[] Minutes = { 5, 8, 10, 12, 15, 20 };
        static readonly string[] Turned = { "gatlingtower", "sharpshootertower" }, Shops = { "smithy", "conjurer" }, Houses = { "apothecary", "clocktower", "livery" };

        sealed class Side
        {
            public int WallAt = -1, Wall2At = -1, Wall3At = -1, Wall, Repairs, Broken, MasonryAt = -1, TurnedAt = -1, Turned, Watch, ShopAt = -1, ShopLevels, Shops, Houses, HousesAt = -1, NoMine, NoMineEnd, Late;
            public readonly int[] People = new int[Minutes.Length], Idle = new int[Minutes.Length], Camps = new int[Minutes.Length], Soldiers = new int[Minutes.Length], Gold = new int[Minutes.Length], Wood = new int[Minutes.Length], Food = new int[Minutes.Length], Hall = new int[Minutes.Length], Buildings = new int[Minutes.Length];
            // While the Town Hall is losing health, and while the last tower of a trail is: seconds, own soldiers there, all own, enemies there, seconds with nobody there.
            public int HallHp, HallHit = -9999, Storm, StormHome, StormAll, StormFoes, StormNobody, StormFull;
            public int Tower, TowerHome, TowerAll, TowerFoes, TowerNobody;
            public readonly Dictionary<int, int> Hp = new Dictionary<int, int>(), Hit = new Dictionary<int, int>();
            // From High noon on, with nothing of the last line attacked: soldiers in the own town of all, and how far all have come, in percent of the way.
            public int Quiet, QuietHome, QuietAll; public long Way;
            // From minute 5: seconds, and those in which every soldier building (three or more) sends down one trail.
            public int Seconds, One;
            // From minute 5: seconds the builder has a job, and those in which it is a camp or Depot; buildings that went up and that fell.
            public int Work, WorkCamp, Up, Down;
            public HashSet<int> Stand = new HashSet<int>();
        }

        static string Id(GameDefs d, Building b) { return d.buildings[b.Def].id; }

        static void Look(Match m, Side[] sides)
        {
            var s = m.State; var d = m.Defs;
            if (s.Tick % 10 != 0) return;
            for (int p = 0; p < 2; p++)
            {
                var x = sides[p];
                var own = s.Buildings.Where(b => b.Owner == p && b.Hp > 0).ToList();
                var men = s.Units.Where(u => u.Owner == p && !u.IsHero && u.Hp > 0).ToList();
                x.Wall = FortSystem.WallLevel(s, p);
                if (x.WallAt < 0 && x.Wall > 0) x.WallAt = s.Tick;
                if (x.Wall2At < 0 && x.Wall > 1) x.Wall2At = s.Tick;
                if (x.Wall3At < 0 && x.Wall > 2) x.Wall3At = s.Tick;
                var made = d.houseRules.stream.upgrades.FindIndex(u => u.stat == "wallHp");
                if (x.MasonryAt < 0 && StreamUpgrades.Done(s, p, made)) x.MasonryAt = s.Tick;
                x.Turned = own.Count(b => Turned.Contains(Id(d, b)));
                x.Watch = own.Count(b => Id(d, b) == "watchtower");
                if (x.TurnedAt < 0 && x.Turned > 0) x.TurnedAt = s.Tick;
                x.Shops = own.Count(b => b.Complete && Shops.Contains(Id(d, b)));
                x.ShopLevels = own.Where(b => b.Complete && Shops.Contains(Id(d, b))).Sum(b => TownTech.Level(s, b) - 1);
                if (x.ShopAt < 0 && x.ShopLevels > 0) x.ShopAt = s.Tick;
                x.Houses = own.Where(b => b.Complete && Houses.Contains(Id(d, b))).Select(b => b.Def).Distinct().Count();
                if (x.HousesAt < 0 && x.Houses == 3) x.HousesAt = s.Tick;
                bool mine = own.Any(b => b.Complete && Gathering.CampResource(d, b.Def) == Resource.Gold);
                x.NoMineEnd = mine ? 0 : 1;
                if (s.Tick >= 6000) { x.Late++; if (!mine) x.NoMine++; }
                for (int k = 0; k < Minutes.Length; k++)
                {
                    if (s.Tick > Minutes[k] * 600) continue; // a match that ends sooner keeps its last count
                    x.People[k] = s.Players[p].Population; x.Idle[k] = EconomySystem.FreeWorkers(s, d, p);
                    x.Camps[k] = own.Count(b => b.Complete && Gathering.CampResource(d, b.Def) != Resource.None && !Land.Idle(s, d, b));
                    x.Soldiers[k] = men.Count; x.Gold[k] = s.Players[p].Gold / 1000; x.Wood[k] = s.Players[p].Wood / 1000; x.Food[k] = s.Players[p].Food / 1000;
                    x.Hall[k] = TownTech.HallTier(s, p); x.Buildings[k] = own.Count(b => b.Complete && !Walls.IsPieceDef(s, b.Def));
                }
                if (s.Tick >= 3000)
                {
                    var to = s.HouseRules.Posts.Where(q => own.Exists(b => b.Id == q.Building)).Select(q => q.Lane).ToList();
                    var job = s.Builders[p].Queue.Count > 0 ? own.Find(b => b.Id == s.Builders[p].Queue[0].BuildingId) : null;
                    if (job != null) { x.Work++; if (Gathering.IsGatherBuilding(d, job.Def)) x.WorkCamp++; }
                    var stand = new HashSet<int>(own.Where(b => b.Complete && !Walls.IsPieceDef(s, b.Def)).Select(b => b.Id));
                    if (x.Stand.Count > 0) { x.Up += stand.Count(i => !x.Stand.Contains(i)); x.Down += x.Stand.Count(i => !stand.Contains(i)); }
                    x.Stand = stand;
                    x.Seconds++; if (to.Count > 2 && to[0] < Lanes.Count(s.Map) && to.Distinct().Count() == 1) x.One++;
                }
                var hall = own.Find(b => Id(d, b) == Placement.TownHallId);
                if (hall == null) continue;
                bool foes = Defence.EnemyInZone(s, d, p, out _);
                if (hall.Hp < x.HallHp && foes) x.HallHit = s.Tick;
                x.HallHp = hall.Hp;
                int home = men.Count(u => Defence.InZone(s, d, p, u.Pos));
                bool storm = s.Tick - x.HallHit <= 100, last = false;
                if (storm) { x.Storm++; x.StormHome += home; x.StormAll += men.Count; x.StormFoes += s.Units.Count(u => u.Owner == 1 - p && u.Hp > 0 && Defence.InZone(s, d, p, u.Pos)); if (home == 0) x.StormNobody++;
                    // Full: no room for another soldier.
                    if (men.Count >= own.Where(b => s.HouseRules.Posts.Exists(q => q.Building == b.Id) && Stream.Works(d, b)).Sum(b => Stream.Room(d, b))) x.StormFull++; }
                for (int lane = 0; lane < Lanes.Count(s.Map); lane++)
                {
                    var up = own.Where(b => b.Lane == lane && (d.buildings[b.Def].laneTier == 1 || d.buildings[b.Def].laneTier == 2)).ToList();
                    if (up.Count != 1) continue;
                    var t = up[0];
                    if (x.Hp.TryGetValue(t.Id, out int was) && t.Hp < was) x.Hit[t.Id] = s.Tick;
                    x.Hp[t.Id] = t.Hp;
                    if (!x.Hit.TryGetValue(t.Id, out int hit) || s.Tick - hit > 100) continue;
                    last = true;
                    var at = Geo.TileCenter(t.Origin); long near = 16L * Geo.Tile * 16L * Geo.Tile;
                    int there = men.Count(u => Geo.DistSq(u.Pos, at) <= near);
                    x.Tower++; x.TowerHome += there; x.TowerAll += men.Count; x.TowerFoes += s.Units.Count(u => u.Owner == 1 - p && u.Hp > 0 && Geo.DistSq(u.Pos, at) <= near); if (there == 0) x.TowerNobody++;
                }
                if (storm || last || s.Tick < 4800 || men.Count == 0) continue;
                x.Quiet++; x.QuietHome += home; x.QuietAll += men.Count;
                Vec2i a = Defence.HallCentre(s, d, p), z = Defence.HallCentre(s, d, 1 - p);
                x.Way += (long)men.Average(u => { double i = Math.Sqrt(Geo.DistSq(u.Pos, a)), o = Math.Sqrt(Geo.DistSq(u.Pos, z)); return 100 * i / Math.Max(1, i + o); });
            }
            foreach (var x in sides) { x.Repairs = 0; x.Broken = 0; }
            if (s.Fort == null) return;
            foreach (var e in s.Fort.Events) { if (e.Kind == FortEventKind.WallRepaired) sides[e.Player].Repairs++; if (e.Kind == FortEventKind.WallBreached) sides[e.Player].Broken++; }
        }

        static string Heads()
        {
            return string.Join("\t", new[] { "map", "seed", "p", "level", "won", "ticks", "sundown", "ahead8", "changes", "firstTower", "towersLeft", "hallLeft", "wallAt", "wall2At", "wall3At", "wall", "repairs", "broken", "masonryAt", "turnedAt", "turned", "watch", "shopAt", "shopLevels", "shops", "houses", "housesAt", "noMine", "noMineEnd", "late", "storm", "stormHome", "stormAll", "stormFoes", "stormNobody", "stormFull", "seconds", "one", "work", "workCamp", "up", "down", "tower", "towerHome", "towerAll", "towerFoes", "towerNobody", "quiet", "quietHome", "quietAll", "way" }
                .Concat(new[] { "people", "idle", "camps", "soldiers", "gold", "wood", "food", "hall", "buildings" }.SelectMany(n => Minutes.Select(k => n + k))));
        }

        static string Line(string map, BalanceHarness.Match1 r, int p, Side x)
        {
            return string.Join("\t", new object[] { map, r.Seed, p, r.Levels[p], r.WinnerSide == p ? 1 : 0, r.Tick, r.Sundown ? 1 : 0, BalanceHarness.Ahead(r, BalanceHarness.EarlyMinute) == p ? 1 : 0, BalanceHarness.LeadChanges(r), r.FirstTower, r.TowersLeft[p], r.HallLeft[p],
                x.WallAt, x.Wall2At, x.Wall3At, x.Wall, x.Repairs, x.Broken, x.MasonryAt, x.TurnedAt, x.Turned, x.Watch, x.ShopAt, x.ShopLevels, x.Shops, x.Houses, x.HousesAt, x.NoMine, x.NoMineEnd, x.Late, x.Storm, x.StormHome, x.StormAll, x.StormFoes, x.StormNobody, x.StormFull, x.Seconds, x.One, x.Work, x.WorkCamp, x.Up, x.Down, x.Tower, x.TowerHome, x.TowerAll, x.TowerFoes, x.TowerNobody, x.Quiet, x.QuietHome, x.QuietAll, x.Way }
                .Concat(new[] { x.People, x.Idle, x.Camps, x.Soldiers, x.Gold, x.Wood, x.Food, x.Hall, x.Buildings }.SelectMany(a => a.Cast<object>())));
        }

        [Test, Explicit("long: bot matches, see the class")]
        public void Play()
        {
            string text = Heads() + "\n";
            int errors = 0;
            // BAL_PAIRS=easy:normal,hard:normal: levels against each other on Badlands afterwards, half as many matches each.
            var pairs = (Environment.GetEnvironmentVariable("BAL_PAIRS") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var what in new[] { "Badlands", "Splitwater" }.Concat(pairs))
            {
                var spec = BalanceHarness.FromEnv();
                spec.Layout = what == "Splitwater" ? MapLayout.Splitwater : MapLayout.Badlands;
                if (what == "Splitwater") spec.Seeds = (spec.Seeds + 3) / 4;
                if (what.Contains(":")) { spec.Seeds = (spec.Seeds + 1) / 2; spec.Level0 = what.Split(':')[0]; spec.Level1 = what.Split(':')[1]; }
                var sides = Enumerable.Range(0, spec.Seeds).Select(_ => new[] { new Side(), new Side() }).ToArray();
                spec.Watch = (m, seed) => Look(m, sides[seed - spec.From]);
                foreach (var r in BalanceHarness.Run(spec))
                {
                    if (r.Error != null) { errors++; text += "ERROR\t" + what + "\t" + r.Seed + "\t" + r.Error + "\n"; continue; }
                    for (int p = 0; p < 2; p++) text += Line(what, r, p, sides[r.Seed - spec.From][p]) + "\n";
                }
            }
            string file = Environment.GetEnvironmentVariable("BAL_OUT");
            if (!string.IsNullOrEmpty(file)) File.AppendAllText(file, text); else TestContext.Progress.WriteLine(text);
            Assert.AreEqual(0, errors, "matches threw");
        }

        /// <summary>The rules switched off one at a time (BAL_ZZ=0,1,2...), on BAL_LAYOUT; undecided at BAL_TICKS counts as no end.</summary>
        [Test, Explicit("throw-away")]
        public void Switches()
        {
            var sets = Environment.GetEnvironmentVariable("BAL_ZZ").Split(',');
            var lines = new string[sets.Length]; int errors = 0;
            System.Threading.Tasks.Parallel.For(0, sets.Length, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 2 }, i =>
            {
                var spec = BalanceHarness.FromEnv(); spec.Threads = 2; var e = sets[i].Split('@'); var z = e[0].Split(':');
                spec.Set = "houseRules.stream.zz=" + z[1] + (z.Length > 2 && z[2] == "noon" ? ";houseRules.stream.noonSpeedPercent=16;houseRules.stream.noonSpeedMost=120" : ""); if (e.Length > 2) { spec.Layout = (MapLayout)Enum.Parse(typeof(MapLayout), e[1]); spec.Seeds = int.Parse(e[2]); }
                var sides = Enumerable.Range(0, spec.Seeds).Select(_ => new[] { new Side(), new Side() }).ToArray();
                spec.Watch = (m, seed) => Look(m, sides[seed - spec.From]);
                foreach (var r in BalanceHarness.Run(spec))
                {
                    if (r.Error != null) { errors++; lines[i] += "ERROR\t" + r.Seed + "\t" + r.Error + "\n"; continue; }
                    for (int p = 0; p < 2; p++) lines[i] += Line(e.Length > 2 ? z[0] + "@" + e[1] : "zz" + z[0], r, p, sides[r.Seed - spec.From][p]) + "\n";
                }
            });
            File.AppendAllText(Environment.GetEnvironmentVariable("BAL_OUT"), Heads() + "\n" + string.Concat(lines));
            Assert.AreEqual(0, errors, "matches threw");
        }

        /// <summary>What each town orders in its first minutes, and what it has at every minute (BAL_FROM, BAL_SEEDS).</summary>
        [Test, Explicit("throw-away")]
        public void Opening()
        {
            var env = BalanceHarness.FromEnv();
            var text = new System.Text.StringBuilder();
            // The new tests with their messages, for a log that hides them.
            foreach (var test in typeof(StreamRivalTests).GetMethods().Where(x => x.IsDefined(typeof(TestAttribute), false)))
                try { using (new NUnit.Framework.Internal.TestExecutionContext.IsolatedContext()) test.Invoke(new StreamRivalTests(), null); text.Append("PASS ").Append(test.Name).Append('\n'); }
                catch (System.Reflection.TargetInvocationException e) { text.Append("FAIL ").Append(test.Name).Append(": ").Append(e.InnerException.GetType().Name).Append(' ').Append(e.InnerException.Message.Replace("\n", " / ")).Append('\n').Append(string.Join("\n", e.InnerException.StackTrace.Split('\n').Where(l => l.Contains("StreamRivalTests")).Take(2))).Append('\n'); }
            foreach (var order in (Environment.GetEnvironmentVariable("BAL_ORDERS") ?? "").Split('|'))
            for (int seed = env.From; seed < env.From + env.Seeds; seed++)
            {
                var d = TestWorld.LoadDefs();
                if (order == "nocamps") d.houseRules.stream.botOrder.RemoveAll(id => id == "homestead" || id == "lumbercamp" || id == "mine");
                if (order.Length > 0) text.Append("order ").Append(order).Append(": ");
                var m = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5, HouseRules = Stream.Id }, d);
                var bots = new[] { new BotController(1, seed), new BotController(0, seed + 7919) };
                var log = new[] { new System.Text.StringBuilder(), new System.Text.StringBuilder() };
                var orders = new List<Command>();
                while (m.State.Tick < 6000 && m.State.Winner == Winner.None)
                {
                    if (m.State.Tick % 10 == 0)
                        foreach (var bot in bots)
                        {
                            orders.Clear(); bot.Think(m, orders);
                            foreach (var c in orders)
                            {
                                m.Enqueue(c);
                                string what = c is PlaceBuilding pb ? d.buildings[pb.Def].id : c is BuyHallTier ? "HALL" : c is BuyTownWall ? "WALL" : c is UpgradeTownWall ? "WALL+" : c is BuyLevel bl ? "level:" + d.buildings[TownTech.Find(m.State, bl.BuildingId).Def].id : c is BuyUpgrade bu ? "upgrade:" + d.houseRules.stream.upgrades[bu.Upgrade].id : c is UpgradeTower ut ? "turn:" + d.buildings[ut.Into].id : null;
                                if (what != null) log[c.Player].Append(' ').Append(m.State.Tick / 600).Append(':').Append((m.State.Tick / 10 % 60).ToString("00")).Append(' ').Append(what);
                            }
                        }
                    m.Tick();
                    if (m.State.Tick % 600 != 0) continue;
                    for (int p = 0; p < 2; p++)
                    {
                        var s = m.State; var x = s.Players[p];
                        log[p].Append("\n    == minute ").Append(s.Tick / 600).Append(": people ").Append(x.Population).Append('/').Append(x.PopulationCap).Append(" idle ").Append(EconomySystem.FreeWorkers(s, d, p)).Append(" wood ").Append(x.Wood / 1000).Append(" gold ").Append(x.Gold / 1000).Append(" food ").Append(x.Food / 1000)
                            .Append(" jobs ").Append(s.Builders[p].Queue.Count).Append(" soldiers ").Append(s.Units.Count(u => u.Owner == p && !u.IsHero && u.Hp > 0)).Append(" buildings ").Append(s.Buildings.Count(b => b.Owner == p && b.Complete && !Walls.IsPieceDef(s, b.Def))).Append(" hall ").Append(TownTech.HallTier(s, p)).Append('\n').Append("   ");
                    }
                }
                for (int p = 0; p < 2; p++) text.Append("seed ").Append(seed).Append(" town ").Append(p).Append('\n').Append("   ").Append(log[p]).Append('\n');
            }
            string file = Environment.GetEnvironmentVariable("BAL_OUT");
            if (!string.IsNullOrEmpty(file)) File.AppendAllText(file, text.ToString()); else TestContext.Progress.WriteLine(text.ToString());
        }
    }
}
