using System.Collections.Generic;
using System.Text;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Walls round: five-against-five Badlands bot matches with each side's wall mode set, measured. Per match: end tick
    // and how it ended, the final siege (first enemy unit in the loser's zone after its first inner tower fell, to its
    // hall falling), when each ring first closed, breaches (closed ring opened), wall pieces lost, hero deaths inside the
    // own zone, and stock at minute 15. The arms compare the same attacker against an open, a walled and a "spent" town.
    public class WallMeasureTests
    {
        const int ThinkInterval = 10;

        public sealed class Result
        {
            public int Tick, SiegeTicks = -1, Loser = -1;
            public Winner Winner;
            public bool Sundown;
            public int[] Sealed = { -1, -1 }, Breaches = new int[2], PiecesLost = new int[2], HomeDeaths = new int[2];
            public int[] Wood15 = new int[2], Gold15 = new int[2];
            public string Text;
        }

        public static Result Run(int seed, int bot0Seed, int bot1Seed, BotWallMode mode0, BotWallMode mode1)
        {
            var setup = new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5 };
            var m = new Match(setup, TestWorld.LoadDefs());
            var s = m.State;
            var d = m.Defs;
            var bots = new[] { new BotController(0, bot0Seed), new BotController(1, bot1Seed) };
            bots[0].Walls.Mode = mode0;
            bots[1].Walls.Mode = mode1;
            var r = new Result();
            var buffer = new List<Command>();
            var closed = new bool[2];
            var innerFell = new bool[2];
            var siegeStart = new[] { -1, -1 };
            var wasDead = new bool[s.Heroes.Length];
            var pieces = new int[2];
            int sundown = d.lane.sundownTicks;
            while (s.Winner == Winner.None && s.Tick <= sundown + 10)
            {
                if (s.Tick % ThinkInterval == 0)
                    foreach (var bot in bots)
                    {
                        buffer.Clear();
                        bot.Think(m, buffer);
                        foreach (var c in buffer) m.Enqueue(c);
                    }
                int before0 = Pieces(m, 0), before1 = Pieces(m, 1);
                m.Tick();
                if (s.Tick == 9000)
                    for (int p = 0; p < 2; p++) { r.Wood15[p] = s.Players[p].Wood / 1000; r.Gold15[p] = s.Players[p].Gold / 1000; }
                int after0 = Pieces(m, 0), after1 = Pieces(m, 1);
                // Only losses count (a piece placed and another destroyed in one tick is rare and ignored).
                if (after0 < before0) r.PiecesLost[0] += before0 - after0;
                if (after1 < before1) r.PiecesLost[1] += before1 - after1;
                for (int p = 0; p < 2; p++)
                {
                    bool now = Walls.Enclosed(s, d, p);
                    if (now && r.Sealed[p] < 0) r.Sealed[p] = s.Tick;
                    if (closed[p] && !now) r.Breaches[p]++;
                    closed[p] = now;
                    if (!innerFell[p]) innerFell[p] = InnerTowers(m, p) < 3;
                    if (innerFell[p] && siegeStart[p] < 0 && Defence.EnemyInZone(s, d, p, out _)) siegeStart[p] = s.Tick;
                }
                for (int i = 0; i < s.Heroes.Length; i++)
                {
                    var h = s.Heroes[i];
                    bool dead = h.Mode == HeroMode.Dead;
                    if (dead && !wasDead[i] && LastPos.TryGetValue(i, out var at) && Defence.InZone(s, d, h.Owner, at)) r.HomeDeaths[h.Owner]++;
                    wasDead[i] = dead;
                    var hu = HeroSystem.HeroUnit(s, h);
                    if (hu != null) LastPos[i] = hu.Pos;
                }
            }
            LastPos.Clear();
            r.Tick = s.Tick;
            r.Winner = s.Winner;
            r.Sundown = s.Lane.Sundown;
            if (!r.Sundown && (s.Winner == Winner.Player0 || s.Winner == Winner.Player1))
            {
                r.Loser = s.Winner == Winner.Player0 ? 1 : 0;
                if (siegeStart[r.Loser] >= 0) r.SiegeTicks = s.Tick - siegeStart[r.Loser];
            }
            r.Text = "seed " + seed + " bots " + bot0Seed + "/" + bot1Seed + " modes " + mode0 + "/" + mode1 + ": min " + Min(r.Tick) + " "
                + r.Winner + (r.Sundown ? " by Sundown" : r.Loser >= 0 ? " (p" + r.Loser + " hall fell)" : "")
                + "; siege " + (r.SiegeTicks < 0 ? "-" : Min(r.SiegeTicks) + " min")
                + "; sealed p0 " + (r.Sealed[0] < 0 ? "-" : Min(r.Sealed[0])) + " p1 " + (r.Sealed[1] < 0 ? "-" : Min(r.Sealed[1]))
                + "; breaches " + r.Breaches[0] + "/" + r.Breaches[1] + "; pieces lost " + r.PiecesLost[0] + "/" + r.PiecesLost[1]
                + "; hero deaths at home " + r.HomeDeaths[0] + "/" + r.HomeDeaths[1]
                + "; stock@15 p0 " + r.Wood15[0] + "w " + r.Gold15[0] + "g, p1 " + r.Wood15[1] + "w " + r.Gold15[1] + "g\n";
            return r;
        }

        static readonly Dictionary<int, Vec2i> LastPos = new Dictionary<int, Vec2i>();

        static string Min(int ticks) { return (ticks / 60 / 10.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture); }

        static int Pieces(Match m, int player)
        {
            int n = 0;
            foreach (var b in m.State.Buildings)
                if (b.Owner == player && b.Hp > 0 && Walls.IsPieceDef(m.State, b.Def)) n++;
            return n;
        }

        static int InnerTowers(Match m, int player)
        {
            int n = 0;
            foreach (var b in m.State.Buildings)
                if (b.Owner == player && b.Hp > 0 && m.Defs.buildings[b.Def].laneTier == 2) n++;
            return n;
        }

        static readonly (int seed, int a, int b)[] Runs = { (1, 1, 2), (2, 2, 3), (3, 3, 4), (4, 4, 5), (5, 5, 6), (1, 2, 1) };

        // The main deliverable's table. Slow (about 24 matches): run on its own with
        // Tools/sim-test.sh --filter "FullyQualifiedName~WallMeasureTests" --logger "console;verbosity=detailed".
        [Test, Explicit("slow measuring harness")]
        public void WalledTownsAreMeasured()
        {
            var arms = new[]
            {
                (BotWallMode.Off, BotWallMode.Off),
                (BotWallMode.Ring, BotWallMode.Off),
                (BotWallMode.Spend, BotWallMode.Off),
                (BotWallMode.Ring, BotWallMode.Ring),
            };
            var sb = new StringBuilder();
            foreach (var (m0, m1) in arms)
            {
                int wins0 = 0, ended = 0, hallFalls = 0;
                long length = 0, siege = 0; int sieges = 0;
                foreach (var (seed, a, b) in Runs)
                {
                    var r = Run(seed, a, b, m0, m1);
                    TestContext.Out.Write(r.Text);
                    Assert.AreNotEqual(Winner.None, r.Winner, "seed " + seed + " did not finish");
                    if (r.Winner == Winner.Player0) wins0++;
                    if (r.Loser >= 0) hallFalls++;
                    ended++;
                    length += r.Tick;
                    if (r.SiegeTicks >= 0) { siege += r.SiegeTicks; sieges++; }
                }
                sb.Append("ARM " + m0 + "/" + m1 + ": p0 wins " + wins0 + "/" + ended + ", halls fell " + hallFalls
                    + ", mean length " + Min((int)(length / ended)) + " min, mean final siege "
                    + (sieges > 0 ? Min((int)(siege / sieges)) : "-") + " min\n");
            }
            TestContext.Out.Write(sb.ToString());
        }

        [Test]
        public void ABotWithWallsClosesItsRingOnBadlands()
        {
            var setup = new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5 };
            var m = new Match(setup, TestWorld.LoadDefs());
            var bots = new[] { new BotController(0, 1), new BotController(1, 2) };
            bots[0].Walls.Mode = BotWallMode.Ring;
            bots[1].Walls.Mode = BotWallMode.Ring;
            var buffer = new List<Command>();
            int sealed0 = -1, sealed1 = -1;
            while (m.State.Winner == Winner.None && m.State.Tick < 12000 && (sealed0 < 0 || sealed1 < 0))
            {
                if (m.State.Tick % ThinkInterval == 0)
                    foreach (var bot in bots)
                    {
                        buffer.Clear();
                        bot.Think(m, buffer);
                        foreach (var c in buffer) m.Enqueue(c);
                    }
                m.Tick();
                if (sealed0 < 0 && Walls.Enclosed(m.State, m.Defs, 0)) sealed0 = m.State.Tick;
                if (sealed1 < 0 && Walls.Enclosed(m.State, m.Defs, 1)) sealed1 = m.State.Tick;
            }
            TestContext.Out.WriteLine("sealed at " + sealed0 + " / " + sealed1);
            TestContext.Out.Write(Picture(m, 0));
            Assert.GreaterOrEqual(sealed0, 0, "player 0's ring closed");
            Assert.GreaterOrEqual(sealed1, 0, "player 1's ring closed");
        }

        // The player's corner of the map: # wall, G gate, T watchtower, H hall, b other building, i inside, . open.
        public static string Picture(Match m, int player)
        {
            var s = m.State;
            var sb = new StringBuilder();
            var o = s.Map.TownHalls[player];
            for (int y = o.Y + 16; y >= o.Y - 14; y--)
            {
                for (int x = o.X - 14; x <= o.X + 16; x++)
                {
                    if (!s.Map.InBounds(x, y)) { sb.Append(' '); continue; }
                    var kind = Walls.KindAt(s, x, y);
                    int id = s.Occupancy.BuildingAt(new TilePos(x, y));
                    char c = '.';
                    if (kind == Walls.WallPiece) c = '#';
                    else if (kind == Walls.GatePiece) c = 'G';
                    else if (id != 0)
                    {
                        string def = "";
                        foreach (var b in s.Buildings) if (b.Id == id) def = m.Defs.buildings[b.Def].id;
                        c = def == "townhall" ? 'H' : def == "watchtower" ? 'T' : 'b';
                    }
                    else if (Walls.Behind(s, m.Defs, player, Geo.TileCenter(new TilePos(x, y)))) c = 'i';
                    sb.Append(c);
                }
                sb.Append('\n');
            }
            return sb.ToString();
        }
    }
}
