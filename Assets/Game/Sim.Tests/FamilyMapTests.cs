using System.Collections.Generic;
using System.Text;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Maps round: the Badlands-family layouts (Splitwater, Sawtooth Gorge, Bitter Flats, Crown Mesa) as maps, and the
    // weather maps round's four (Hoarfrost Pass, Thunderhead Strand, Windscour Prairie, Ashfall Caldera), and the
    // hazards round's two (Longwinter Hollow, Hangmoss Bayou).
    public class FamilyMapTests
    {
        static IEnumerable<MapLayout> Family() { return BadlandsFamily.Layouts; }

        [Test]
        public void TheFamilyIsTwelveLayoutsAndBadlandsIsNotOne()
        {
            Assert.AreEqual(12, BadlandsFamily.Layouts.Length);
            foreach (var l in Family()) Assert.IsTrue(BadlandsFamily.Owns(l), l + " is the family's");
            Assert.IsFalse(BadlandsFamily.Owns(MapLayout.Badlands));
            Assert.IsFalse(BadlandsFamily.Owns(MapLayout.OneLane));
            Assert.IsFalse(BadlandsFamily.Owns(MapLayout.ThreeLanes));
            Assert.IsNull(MapGenerator.Create(MapLayout.Badlands, 7).Features, "Badlands itself gets no features");
            foreach (var l in Family()) Assert.IsNotNull(MapCatalog.Info(l), l + " has a name and a line");
        }

        [TestCaseSource(nameof(Family))]
        public void APlainMapIsSound(MapLayout layout)
        {
            var m = BadlandsFamily.Build(layout, 1, -1);
            Assert.IsTrue(MapCheck.Sound(m, out var why), layout + " plain: " + why + "\n" + Picture(m));
        }

        [TestCaseSource(nameof(Family))]
        public void TheFirstAttemptIsUsuallySound(MapLayout layout)
        {
            int good = 0;
            var fails = new List<string>();
            for (int seed = 1; seed <= 40; seed++)
            {
                var m = BadlandsFamily.Build(layout, seed, 0);
                if (MapCheck.Sound(m, out var why)) good++;
                else fails.Add(seed + ": " + why);
            }
            TestContext.Out.WriteLine(layout + ": " + good + "/40 first attempts sound. " + string.Join("; ", fails));
            Assert.GreaterOrEqual(good, 30, string.Join("\n", fails));
        }

        [TestCaseSource(nameof(Family))]
        public void SameSeedSameMap(MapLayout layout)
        {
            var a = MapGenerator.Create(layout, 42);
            var b = MapGenerator.Create(layout, 42);
            CollectionAssert.AreEqual(a.Tiles, b.Tiles);
            Assert.AreEqual(a.Camps.Length, b.Camps.Length);
            for (int i = 0; i < a.Camps.Length; i++) Assert.AreEqual(a.Camps[i].Pos, b.Camps[i].Pos);
            for (int i = 0; i < a.ResourcePoints.Length; i++) Assert.AreEqual(a.ResourcePoints[i].Pos, b.ResourcePoints[i].Pos);
            Assert.AreEqual(MapLayout.Badlands, a.Layout, "plays by the Badlands rules");
            Assert.AreEqual(layout, a.Features.Shape);
        }

        [Test, Explicit("prints the maps")]
        public void PrintMaps()
        {
            string only = System.Environment.GetEnvironmentVariable("MAP_PRINT");
            int seed = int.TryParse(System.Environment.GetEnvironmentVariable("MAP_SEED"), out int n) ? n : 3;
            foreach (var l in Family())
                if (string.IsNullOrEmpty(only) || only.Contains(l.ToString()))
                    TestContext.Out.WriteLine(l + "\n" + Picture(MapGenerator.Create(l, seed)));
        }

        /// <summary>The map as text, top row first: . grass, , dirt, T forest, f fertile, $ gold, ~ water, = ford, # bridge,
        /// M mesa, : dune, r ruins, _ salt, I ice, ^ lava; camps C (L large, B a guard), boss X, towers a/b, resource
        /// points o, halls H.</summary>
        public static string Picture(MapDef m)
        {
            var g = new char[m.Height][];
            for (int y = 0; y < m.Height; y++)
            {
                g[y] = new char[m.Width];
                for (int x = 0; x < m.Width; x++) g[y][x] = ".,Tf$~=#M:r_I^"[(int)m.At(x, y)];
            }
            void Put(int x, int y, char c) { if (m.InBounds(x, y)) g[y][x] = c; }
            foreach (var t in m.LaneTowers) { Put(t.Origin.X, t.Origin.Y, t.Owner == 0 ? 'a' : 'b'); Put(t.Origin.X + 1, t.Origin.Y + 1, t.Owner == 0 ? 'a' : 'b'); }
            if (m.Camps != null) foreach (var c in m.Camps) Put(c.Pos.X, c.Pos.Y, c.Kind == "thunderbird" ? 'X' : c.Kind == "large" || c.Kind == "lurker" ? 'L' : c.Kind == "hollowback" ? 'B' : 'C');
            if (m.ResourcePoints != null) foreach (var p in m.ResourcePoints) Put(p.Pos.X, p.Pos.Y, 'o');
            foreach (var h in m.TownHalls) Put(h.X + 1, h.Y + 1, 'H');
            var sb = new StringBuilder();
            for (int y = m.Height - 1; y >= 0; y--) sb.Append(g[y]).Append('\n');
            return sb.ToString();
        }
    }
}
