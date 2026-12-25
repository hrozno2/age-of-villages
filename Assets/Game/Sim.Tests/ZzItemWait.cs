using System.Linq;
using NUnit.Framework;
namespace AgeOfVillages.Sim.Tests
{
    public class ZzItemWait
    {
        // trip wait, trip items, wagon wait
        [Test]
        public void One()
        {
            switch (System.Environment.GetEnvironmentVariable("PART"))
            {
                case "0": Run(900, 2, 450); break;
                case "1": Run(300, 2, 450); break;
                case "2": Run(900, 2, 100); break;
                case "3": Run(300, 2, 100); break;
                default: Run(0, 1, 450); break;
            }
        }

        static void Run(int tripWait, int tripItems, int wagonWait)
        {
            var lines = new System.Collections.Concurrent.ConcurrentBag<int[]>();
            System.Threading.Tasks.Parallel.For(0, 24, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
            {
                int a = 3 + i * 7;
                var d = TestWorld.LoadDefs();
                d.shopLoop.tripWaitTicks = tripWait; d.shopLoop.tripMinItems = tripItems; d.shopLoop.botWagonWaitTicks = wagonWait;
                var s = new MatchSession(i % 2 == 0 ? MapLayout.Badlands : MapLayout.Splitwater, a, a + 2, 0, d, houseRules: "stream") { BotPlaysHuman = true };
                var st = s.Match.State; var items = s.Match.Defs.shop.items;
                int done = 99999, sold10 = 0, wait = 0, looks = 0, down = 0, home = 0, n = 0;
                while (st.Winner == Winner.None && st.Tick < 14000)
                {
                    s.Step();
                    if (done == 99999 && st.Heroes.Any(h => h.Items.Any(x => items[x].tier == 3))) done = st.Tick;
                    if (st.Tick == 6000) sold10 = st.Shop.Players.Sum(p => p.Sold);
                    if (st.Tick % 50 != 0 || st.Tick < 1200) continue;
                    foreach (var p in st.Shop.Players) for (int k = 0; k < p.Shelf.Count; k++) if (p.ShelfFor[k] >= 0) wait++;
                    foreach (var h in st.Heroes) { n++; if (h.Mode == HeroMode.Dead) down++; else if (h.Mode == HeroMode.Recall || h.Mode == HeroMode.Heal) home++; }
                    looks++;
                }
                lines.Add(new[] { done, sold10, st.Shop.Players.Sum(p => p.Sold) * 10000 / st.Tick, wait * 100 / System.Math.Max(1, looks), home * 1000 / System.Math.Max(1, n), down * 1000 / System.Math.Max(1, n), st.Shop.Players.Sum(p => p.Trips.Sum()), st.Shop.Players.Sum(p => p.Wagon.Delivered), st.Tick });
            });
            string[] names = { "first top item", "sold by 10:00", "sold per 10000 ticks", "items waiting x100", "going home per 1000", "dead per 1000", "trips", "wagon deliveries", "end" };
            var all = lines.ToArray();
            Assert.Fail("trip " + tripWait + "/" + tripItems + " wagon " + wagonWait + ": " + string.Join("; ", names.Select((x, k) => x + " " + all.Select(r => r[k]).OrderBy(v => v).ElementAt(12) + " (mean " + (int)all.Average(r => r[k]) + ")")));
        }
    }
}
