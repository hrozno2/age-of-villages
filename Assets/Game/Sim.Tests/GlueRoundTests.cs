using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Glue round: no building on the Town Wall's line, no level on one wall section, and the hint line's moments.
    public class GlueRoundTests
    {
        static Match Badlands(int teamSize = 1)
        {
            var m = TestWorld.NewMatch(TestWorld.LoadDefs(), MapLayout.Badlands, teamSize);
            m.Tick();
            if (teamSize == 1) TestWorld.NoHeroes(m);
            return m;
        }

        // The line runs just outside the round build zone, so most buildings are kept off it by the zone already; those
        // that skip the zone (outposts, camps, windmills) are kept off by the line itself.
        [Test]
        public void NoBuildingCanGoOnTheTownWallLineButWallPiecesCan()
        {
            var m = Badlands();
            var s = m.State; var d = m.Defs;
            TestWorld.Give(m, 0, 9000, 9000, 9000);
            s.Tech.Players[0].HallTier = TownTech.MaxTier(d); // direct test write: every building unlocked
            var outline = BotWalls.TownWallOutline(s, d, 0);
            Assert.Greater(outline.Count, 20);
            int outpost = DefIndex.Building(d, "outpost"), lined = 0;
            foreach (var kv in outline)
            {
                var t = kv.Key;
                if (s.Occupancy.BuildingAt(t) != 0) continue;
                for (int def = 0; def < d.buildings.Count; def++)
                {
                    if (Walls.IsPieceDef(s, def)) continue;
                    var r = Placement.Validate(s, d, 0, def, t);
                    Assert.AreNotEqual(PlacementResult.Ok, r, d.buildings[def].id + " on the wall line at " + t.X + "," + t.Y);
                }
                Assert.AreEqual(PlacementResult.OnWallLine, Placement.Validate(s, d, 0, outpost, t), "an outpost skips the zone, not the line");
                Assert.AreNotEqual(PlacementResult.OnWallLine, Placement.Validate(s, d, 0, Walls.WallDef(s), t), "a wall piece may go on its line");
                lined++;
            }
            Assert.Greater(lined, 20);

            // The sim refuses the command too; a house inside the line is fine.
            int queued = s.Builders[0].Queue.Count;
            m.Enqueue(new PlaceBuilding { Player = 0, Def = outpost, Origin = outline[0].Key });
            m.Tick();
            Assert.AreEqual(queued, s.Builders[0].Queue.Count, "a command for the line is refused");
            int house = DefIndex.Building(d, "house");
            Assert.AreEqual(PlacementResult.Ok, Placement.Validate(s, d, 0, house, InsideSpot(m, house)));
        }

        // A valid house site that does not touch the line.
        static TilePos InsideSpot(Match m, int def)
        {
            var s = m.State; var d = m.Defs;
            var hall = s.Map.TownHalls[0];
            for (int r = 3; r < 20; r++)
                for (int y = hall.Y - r; y <= hall.Y + r; y++)
                    for (int x = hall.X - r; x <= hall.X + r; x++)
                    {
                        var t = new TilePos(x, y);
                        if (Placement.Validate(s, d, 0, def, t) == PlacementResult.Ok) return t;
                    }
            Assert.Fail("no house site");
            return default(TilePos);
        }

        [Test]
        public void TheBotsBuildOrdersNeverPutABuildingOnTheirWallLine()
        {
            var m = TestWorld.NewMatch(TestWorld.LoadDefs(), MapLayout.Badlands, 5);
            var bots = new[] { new BotController(0, 3), new BotController(1, 4) };
            var cmds = new System.Collections.Generic.List<Command>();
            for (int t = 0; t < 600 * 14; t++)
            {
                foreach (var b in bots) { cmds.Clear(); b.Think(m, cmds); foreach (var c in cmds) m.Enqueue(c); }
                m.Tick();
            }
            var s = m.State; var d = m.Defs;
            for (int p = 0; p < 2; p++)
            {
                var line = new System.Collections.Generic.HashSet<TilePos>();
                foreach (var kv in BotWalls.TownWallOutline(s, d, p)) line.Add(kv.Key);
                foreach (var b in s.Buildings)
                {
                    if (b.Owner != p || Walls.IsPieceDef(s, b.Def) || d.buildings[b.Def].laneTier > 0 || d.buildings[b.Def].id == Placement.TownHallId) continue;
                    var bd = d.buildings[b.Def];
                    for (int y = b.Origin.Y; y < b.Origin.Y + bd.height; y++)
                        for (int x = b.Origin.X; x < b.Origin.X + bd.width; x++)
                            Assert.IsFalse(line.Contains(new TilePos(x, y)), "player " + p + "'s " + bd.id + " stands on its wall line at " + x + "," + y);
                }
            }
        }

        [Test]
        public void OneTownWallSectionCannotBeLevelledByCommand()
        {
            var m = Badlands();
            var s = m.State; var d = m.Defs;
            TestWorld.Give(m, 0, 500, 2000, 2000);
            m.Enqueue(new BuyTownWall { Player = 0 });
            m.Tick();
            var f = FortSystem.Side(s, 0);
            for (int i = 0; i < 400 && f.Raise < 3; i++) m.Tick();
            Building section = null;
            foreach (var b in s.Buildings) if (FortSystem.IsTownWallSection(s, d, b) && b.Complete) { section = b; break; }
            Assert.IsNotNull(section, "a section stands");
            s.Tech.Players[0].HallTier = TownTech.MaxTier(d); // direct test write: the tier a level needs
            TestWorld.Give(m, 0, 5000, 5000, 5000);
            Assert.AreEqual(TechResult.NoLevels, TownTech.CheckLevel(s, d, 0, section.Id));
            int wood = s.Players[0].Wood;
            m.Enqueue(new BuyLevel { Player = 0, BuildingId = section.Id });
            m.Tick();
            Assert.AreEqual(1, TownTech.Level(s, section), "the section stays at level 1");
            Assert.AreEqual(wood, s.Players[0].Wood, "nothing is paid");
        }
    }
}
