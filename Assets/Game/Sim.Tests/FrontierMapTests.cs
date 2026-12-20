using System;
using System.IO;
using System.Text;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Content wave: Ironhorse Cut and the Wheelhouse as maps (their rules are in FrontierTests).
    public class FrontierMapTests
    {
        static readonly MapLayout[] Both = { MapLayout.IronhorseCut, MapLayout.Wheelhouse };

        [TestCaseSource(nameof(Both))]
        public void TwoHundredSeedsAreSoundAndEveryRoadIsOpen(MapLayout layout)
        {
            int plain = 0;
            for (int seed = 1; seed <= 200; seed++)
            {
                var m = MapGenerator.Create(layout, seed);
                Assert.IsTrue(MapCheck.Sound(m, out var why), layout + " seed " + seed + ": " + why);
                if (m.Features.Variant < 0) plain++;
                for (int l = 0; l < m.Lanes.Length; l++)
                {
                    var w = m.Lanes[l].Waypoints;
                    for (int i = 0; i + 1 < w.Length; i++)
                    {
                        int steps = 4 * Math.Max(Math.Abs(w[i + 1].X - w[i].X), Math.Abs(w[i + 1].Y - w[i].Y));
                        for (int k = 0; k <= steps; k++)
                        {
                            var p = new TilePos(w[i].X + (w[i + 1].X - w[i].X) * k / steps, w[i].Y + (w[i + 1].Y - w[i].Y) * k / steps);
                            if (TerrainRules.IsBlocking(m.At(p.X, p.Y))) Assert.Fail(layout + " seed " + seed + ": lane " + l + " is shut at " + p.X + "," + p.Y);
                        }
                    }
                }
            }
            Assert.Less(plain, 10, "seeds that fell back to the plain map");
            Assert.IsTrue(MapCheck.Sound(BadlandsFamily.Build(layout, 1, -1), out var plainWhy), "the plain map: " + plainWhy);
        }

        // AOV_ASCII=<folder> writes each map as text (a drawing aid; does nothing otherwise).
        [TestCaseSource(nameof(Both))]
        public void Draws(MapLayout layout)
        {
            string dir = Environment.GetEnvironmentVariable("AOV_ASCII");
            if (string.IsNullOrEmpty(dir)) Assert.Pass();
            var m = MapGenerator.Create(layout, 7);
            const string mark = "#.f+$~-=M:r_*L";
            var sb = new StringBuilder("variant " + m.Features.Variant + "\n");
            for (int y = 127; y >= 0; y--)
            {
                for (int x = 0; x < 128; x++)
                {
                    char ch = mark[(int)m.At(x, y)];
                    foreach (var c in m.Camps) if (c.Pos.X == x && c.Pos.Y == y) ch = c.Kind == "small" ? 'S' : c.Kind == "large" ? 'G' : 'B';
                    foreach (var r in m.ResourcePoints) if (r.Pos.X == x && r.Pos.Y == y) ch = 'P';
                    foreach (var t in m.LaneTowers) if (t.Origin.X == x && t.Origin.Y == y) ch = 'T';
                    sb.Append(ch);
                }
                sb.Append('\n');
            }
            File.WriteAllText(Path.Combine(dir, layout + ".txt"), sb.ToString());
        }
    }
}
