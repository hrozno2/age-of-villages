using System.Text;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>More than two seats with teams: the final battle's map, its towns, its rules, and one whole battle.</summary>
    public class NSeatTests
    {
        const int City = BlackSpire.City;
        static readonly int[] Allies = { 0, 2, 3, 4 };

        static MatchSession Final(int seed = 1, string[] joined = null, bool[] sworn = null)
        {
            var d = TestWorld.LoadDefs();
            var plan = SiegeTowns.Plan(d, "dominion", null, joined ?? new[] { "saints", "compact", "kin" }, sworn ?? new[] { true, true, true }, "elder", null);
            return new MatchSession(MapLayout.BlackSpire, seed, d.siege.teamSize, 0, d, bonuses: plan.Bonuses, races: plan.Races, houseRules: Stream.Id) { BotPlaysHuman = true };
        }

        [Test] public void TheSpireIsTheSameForEveryAllyAndItsRoadsAreOpen()
        {
            for (int seed = 1; seed <= 12; seed++)
            {
                var m = MapGenerator.Create(MapLayout.BlackSpire, seed);
                Assert.AreEqual(5, m.TownHalls.Length);
                Assert.AreEqual(4, m.Lanes.Length);
                int n = m.Width;
                // The corners' quarters are the same ground, a quarter turn apart.
                for (int y = 0; y < 48; y++)
                    for (int x = 0; x < 48; x++)
                        Assert.AreEqual(m.At(x, y), m.At(n - 1 - y, x), "seed " + seed + " " + x + "," + y);
                // On foot from the first town to every other.
                var seen = new bool[n * n];
                var queue = new System.Collections.Generic.Queue<TilePos>();
                queue.Enqueue(m.TownHalls[0]); seen[m.TownHalls[0].Y * n + m.TownHalls[0].X] = true;
                while (queue.Count > 0)
                {
                    var t = queue.Dequeue();
                    for (int k = 0; k < 4; k++)
                    {
                        int x = t.X + (k == 0 ? 1 : k == 1 ? -1 : 0), y = t.Y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                        if (!m.InBounds(x, y) || seen[y * n + x] || TerrainRules.IsBlocking(m.At(x, y))) continue;
                        seen[y * n + x] = true; queue.Enqueue(new TilePos(x, y));
                    }
                }
                foreach (var h in m.TownHalls) Assert.IsTrue(seen[h.Y * n + h.X], "seed " + seed + ": no way to " + h.X + "," + h.Y);
                foreach (var t in m.LaneTowers)
                    for (int k = 0; k < 4; k++) Assert.IsFalse(TerrainRules.Unbuildable(m.At(t.Origin.X + k % 2, t.Origin.Y + k / 2)), "seed " + seed + ": tower in the water at " + t.Origin.X + "," + t.Origin.Y);
            }
            var map = MapGenerator.Create(MapLayout.BlackSpire, 1);
            var sb = new StringBuilder();
            for (int y = map.Height - 1; y >= 0; y -= 2) { for (int x = 0; x < map.Width; x++) sb.Append(".,T*$~_=^"[System.Math.Min(8, (int)map.At(x, y))]); sb.Append('\n'); }
            TestContext.Out.WriteLine(sb.ToString());
        }

        [Test] public void FourTownsStandTogetherAgainstABuiltCity()
        {
            var s = Final().Match.State;
            foreach (int p in Allies)
            {
                Assert.IsTrue(Sides.Hostile(s, p, City));
                Assert.IsFalse(Sides.Hostile(s, 0, p));
                Assert.AreEqual(City, Sides.Rival(s, p), "every ally marches on the city");
            }
            var count = new int[5];
            foreach (var b in s.Buildings) count[b.Owner]++;
            TestContext.Out.WriteLine("buildings " + string.Join(" ", count) + ", city wall " + s.Fort.Sides[City].Sections + "/" + s.Fort.Sides[City].Ring.Count);
            Assert.Greater(count[City], 60, "the city is built, wall and all");
            Assert.Less(count[0], 8);
            Assert.AreEqual(s.Fort.Sides[City].Ring.Count, s.Fort.Sides[City].Raise, "the wall stands");
            Assert.AreEqual(3, TownTech.HallTier(s, City));
            Assert.AreEqual(5, Teams.At(s, City, 0).Level);
            Assert.AreEqual(3, Teams.At(s, 4, 0).Level, "the kin's oath brings grown heroes");
        }

        [Test] public void TheWardFallsWithTheLanes()
        {
            var m = Final().Match;
            int last = 0;
            for (int lane = 0; lane <= 4; lane++)
            {
                int now = Siege.WardPercent(m.State, m.Defs, City);
                Assert.GreaterOrEqual(now, last);
                last = now;
                m.State.Buildings.RemoveAll(b => b.Owner == City && b.Lane == lane && m.Defs.buildings[b.Def].laneTier > 0);
            }
            Assert.AreEqual(100, last);
            Assert.AreEqual(100, Siege.WardPercent(m.State, m.Defs, 0), "no ward over a town with one road");
        }

        [Test] public void AFallenTownIsOutAndTheBattleGoesOn()
        {
            var m = Final().Match;
            TestWorld.Run(m, 20);
            m.Enqueue(new Resign { Player = 2 });
            TestWorld.Run(m, 2);
            var s = m.State;
            Assert.IsTrue(SeatSystem.IsOut(s, 2));
            Assert.AreEqual(Winner.None, s.Winner);
            foreach (var u in s.Units) Assert.AreNotEqual(2, u.Owner);
            foreach (var h in s.Heroes) if (h.Owner == City) Assert.AreNotEqual(1, h.Lane, "nobody besieges a ruin");
            TestWorld.Run(m, 900);
            foreach (var p in new[] { 0, 3, 4 }) m.Enqueue(new Resign { Player = p });
            TestWorld.Run(m, 2);
            Assert.AreEqual(Winner.Player1, s.Winner, "the winner is a team");
            Assert.IsTrue(Sides.Won(s, City));
            Assert.IsFalse(Sides.Won(s, 0));
        }

        [Test] public void TheCityFallingWinsItForAllFour()
        {
            var m = Final().Match;
            m.Enqueue(new Resign { Player = City });
            TestWorld.Run(m, 2);
            Assert.AreEqual(Winner.Player0, m.State.Winner);
            foreach (int p in Allies) Assert.IsTrue(Sides.Won(m.State, p));
        }

        // One final battle, every town a bot's: saved and loaded in the middle, and the same to the end.
        [Test] public void ABattleOfBotsIsPlayedToItsEndAndSurvivesASave()
        {
            var a = Final();
            var s = a.Match.State;
            while (s.Tick < 3000 && s.Winner == Winner.None) Step(a);
            Assert.AreEqual(Winner.None, s.Winner, "the battle is not over in five minutes");
            var text = SaveFile.From(a).Write();
            var save = SaveFile.Parse(text);
            var b = SaveFile.Load(save, TestWorld.LoadDefs(), null, out var error);
            Assert.IsNotNull(b, error);
            Assert.AreEqual(SaveFile.LoadPath.Snapshot, save.LoadedBy, save.LoadReason);
            Assert.AreEqual(a.Match.Checksum(), b.Match.Checksum());
            b.BotPlaysHuman = true;
            for (int i = 0; i < 1200 && s.Winner == Winner.None; i++)
            {
                a.Step(); b.Step();
                if (i % 100 == 0) Assert.AreEqual(a.Match.Checksum(), b.Match.Checksum(), "tick " + s.Tick);
            }
            while (s.Winner == Winner.None && s.Tick < 30000) Step(a);
            Report(a);
            TestContext.Out.WriteLine("winner " + s.Winner + " at " + s.Tick);
            Assert.AreNotEqual(Winner.None, s.Winner);
            Assert.AreNotEqual(Winner.Draw, s.Winner);
        }

        static void Step(MatchSession a)
        {
            a.Step();
            if (a.Match.State.Tick % 1500 == 0) Report(a);
        }

        static void Report(MatchSession a)
        {
            var s = a.Match.State; var d = a.Match.Defs;
            var sb = new StringBuilder("t" + s.Tick + " ward " + Siege.WardPercent(s, d, City));
            for (int p = 0; p < 5; p++)
            {
                int hall = 0, towers = 0, all = 0, men = 0, level = 0;
                foreach (var b in s.Buildings) if (b.Owner == p) { all++; if (d.buildings[b.Def].id == "townhall") hall = b.Hp; if (d.buildings[b.Def].laneTier > 0) towers++; }
                foreach (var u in s.Units) if (u.Owner == p && !u.IsHero) men++;
                for (int i = 0; i < s.TeamSize; i++) { level += Teams.At(s, p, i).Level; }
                sb.Append(" | hall " + hall + " tw " + towers + " bld " + all + " men " + men + " lv " + level + " pop " + s.Players[p].Population + " g " + s.Players[p].Gold / 1000);
            }
            TestContext.Out.WriteLine(sb.ToString());
        }
    }
}
