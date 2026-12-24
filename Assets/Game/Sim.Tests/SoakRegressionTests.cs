using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Bugs the overnight soak (SoakTests, Tools/soak.sh) found, each pinned by a short test. The seed and tick the
    // harness first saw it at are in each test's comment.
    public class SoakRegressionTests
    {
        static Match Badlands(int seed = 1)
        {
            return TestWorld.NewMatch(TestWorld.LoadDefs(), MapLayout.Badlands, 5, seed);
        }

        // Soak: Badlands seed 3, human p1, comps revival/classic, tick 8540: the shelf held 7 of 5. The shop crafted into
        // the slots the supply wagon had emptied, then the wagon came home (or was lost) and put its load back.
        [Test]
        public void TheShelfNeverOverfillsWhenTheWagonBringsItsLoadBack()
        {
            var m = Badlands();
            TestWorld.NoHeroes(m);
            m.Tick(); // the shops are put down
            var s = m.State;
            var sp = ShopSystem.Of(s, 0);
            int slots = m.Defs.shop.shelfSlots;
            sp.Shelf.Clear(); sp.ShelfIdle.Clear(); sp.ShelfFor.Clear(); sp.ShelfAt.Clear();
            for (int i = 0; i < slots - 2; i++) { sp.Shelf.Add(0); sp.ShelfIdle.Add(0); sp.ShelfFor.Add(-1); sp.ShelfAt.Add(0); }
            sp.Queue.Clear(); sp.QueueFor.Clear();
            sp.Queue.Add(0); sp.QueueFor.Add(-1);
            sp.Progress = 1000000; // the head craft is done and only waits for a free slot
            var home = Defence.HallCentre(s, m.Defs, 0);
            var cart = new Wagon { Id = s.NextEntityId++, Pos = home, Hp = 100, MaxHp = 100, Leg = WagonLeg.Home };
            cart.Items.Add(0); cart.For.Add(0);
            cart.Items.Add(0); cart.For.Add(1);
            sp.Wagon.Cart = cart;
            for (int t = 0; t < 5; t++)
            {
                m.Tick();
                Assert.LessOrEqual(sp.Shelf.Count, slots, "tick " + s.Tick);
            }
            Assert.IsNull(sp.Wagon.Cart, "the wagon came home");
            Assert.AreEqual(slots, sp.Shelf.Count, "its load is back on the shelf");
            Assert.AreEqual(1, sp.Queue.Count, "the finished craft waits for a slot");
        }

        // Wild fuzz: Badlands seeds 18, 21 and 26: the Town Wall's RaiseTimer went to -1. Once every section stands, the
        // raise step leaves the timer at 0; a repair restarts the raise from the first section and the next step counted
        // it below zero.
        [Test]
        public void TheTownWallRaiseTimerNeverGoesNegativeAfterRepairs()
        {
            var m = Badlands();
            TestWorld.NoHeroes(m);
            var s = m.State;
            var f = FortSystem.Side(s, 0);
            TestWorld.Give(m, 0, 5000, 5000, 5000);
            m.Enqueue(new BuyTownWall { Player = 0 });
            for (int t = 0; t < 3000 && (f.Level == 0 || f.Raise < f.Ring.Count); t++) m.Tick();
            Assert.Greater(f.Ring.Count, 0, "the wall was bought");
            Assert.AreEqual(f.Ring.Count, f.Raise, "the wall is up");
            for (int round = 0; round < 3; round++)
            {
                foreach (var b in s.Buildings) if (b.Owner == 0 && Walls.IsPieceDef(s, b.Def)) { b.Hp -= 10; break; }
                TestWorld.Give(m, 0, 5000, 5000, 5000);
                m.Enqueue(new RepairTownWall { Player = 0 });
                for (int t = 0; t < 60; t++)
                {
                    m.Tick();
                    Assert.GreaterOrEqual(f.RaiseTimer, 0, "round " + round + " tick " + s.Tick);
                }
            }
        }

        // ---- Round two: hostile saves (SoakTests.HostileSaves). Before the fixes 244 of 605 broken files either loaded
        // a match that broke the invariants or threw once played; a file nested a million deep overflowed the stack.

        static string BadlandsSave(int tick)
        {
            var s = new MatchSession(MapLayout.Badlands, 1, 2, 1, TestWorld.LoadDefs(), oldGame: true) { BotPlaysHuman = true };
            while (s.Match.State.Tick < tick) s.Step();
            return SaveFile.From(s).Write();
        }

        static void LoadsWholeOrRefuses(string label, string text)
        {
            var o = SoakTests.TryLoad(text, 50);
            Assert.IsNull(o.Problem, label);
            Assert.IsTrue(o.Loaded || o.Refused, label);
        }

        // Hostile, badlands2 s1, truncated at 2/50 to 41/50: loaded with buildings whose ids were past NextEntityId.
        [Test]
        public void ATruncatedSaveIsRefusedOrLoadsWhole()
        {
            string text = BadlandsSave(3000);
            for (int k = 1; k < 50; k += 6) LoadsWholeOrRefuses("truncated at " + k + "/50", text.Substring(0, text.Length * k / 50));
            var whole = SoakTests.TryLoad(text, 50);
            Assert.IsTrue(whole.Loaded && whole.Problem == null, "the whole file loads");
        }

        // Hostile: a hero's UnitId pointing at nothing, a board slot's unit gone, a player's target out of range,
        // a shelf item for slot -2147483648: each loaded as it stood.
        [Test]
        public void ASaveWithIdsPointingAtNothingIsRefused()
        {
            string text = BadlandsSave(3000);
            var lines = text.Split('\n');
            int edits = 0;
            for (int i = 0; i < lines.Length && edits < 3; i++)
            {
                string t = lines[i].Trim();
                if (!t.StartsWith("UnitId=", StringComparison.Ordinal) && !t.StartsWith("TargetId=", StringComparison.Ordinal)) continue;
                var copy = (string[])lines.Clone();
                copy[i] = lines[i].Substring(0, lines[i].IndexOf('=') + 1) + "900123";
                // Same defs: the snapshot is refused and the commands replay the match instead (it loads whole).
                LoadsWholeOrRefuses(t, string.Join("\n", copy));
                // Changed defs: no replay fits, so the file is refused.
                var o = SoakTests.TryLoad(string.Join("\n", copy), 20, true);
                Assert.IsNull(o.Problem, t);
                Assert.IsTrue(o.Refused, t + " is refused under changed defs");
                edits++;
            }
            Assert.Greater(edits, 0);
        }

        // Hostile: "10 MB of nested objects" overflowed the stack (the process died); a repeat count of 2000000000
        // allocated gigabytes; a header tick of 2147483647 with no snapshot replayed for ever; teamSize=0 loaded a
        // match that threw on its first tick.
        [Test]
        public void HostileFilesAreRefusedQuickly()
        {
            var nested = new System.Text.StringBuilder("version=2\nlayout=Badlands\nseed=1\nteamSize=5\nhuman=0\ntick=10\nsnapshot=1\n");
            for (int i = 0; i < 200000; i++) nested.Append("state {\n");
            LoadsWholeOrRefuses("nested", nested.ToString());
            string text = BadlandsSave(1500);
            int at = text.IndexOf("*", text.IndexOf("\nsnapshot=", StringComparison.Ordinal), StringComparison.Ordinal);
            int end = at + 1;
            while (end < text.Length && char.IsDigit(text[end])) end++;
            var huge = SoakTests.TryLoad(text.Substring(0, at + 1) + "2000000000" + text.Substring(end), 20);
            Assert.IsNull(huge.Problem, "a huge repeat count");
            Assert.Less(huge.Bytes, 1L << 30);
            string head = text.Substring(0, text.IndexOf("\nsnapshot=", StringComparison.Ordinal) + 1);
            var forever = SoakTests.TryLoad(head.Replace("tick=1500", "tick=2147483647"), 20);
            Assert.IsTrue(forever.Refused, "a replay longer than any match is not started");
            Assert.Less(forever.Millis, 20000);
            LoadsWholeOrRefuses("team of 0", text.Replace("teamSize=2", "teamSize=0"));
            LoadsWholeOrRefuses("team of 0, no snapshot", head.Replace("teamSize=2", "teamSize=0"));
        }

        // Hostile, badlands2 s1, "Stun=[0*0]" and "DepthPct=[100*0]": scratch lists of the wrong length in a loaded save
        // threw on the first tick; and a hero's item removed by changed defs left the shop's Sold above what the heroes
        // own (loaded, it broke the invariants).
        [Test]
        public void ScratchListsOfTheWrongLengthDoNotBreakALoadedMatch()
        {
            string text = BadlandsSave(3000);
            foreach (var key in new[] { "Stun=", "DepthPct=", "Level=" })
            {
                var lines = text.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                    if (lines[i].Trim().StartsWith(key, StringComparison.Ordinal)) { lines[i] = lines[i].Substring(0, lines[i].IndexOf('=') + 1) + "[]"; break; }
                LoadsWholeOrRefuses(key, string.Join("\n", lines));
                var o = SoakTests.TryLoad(string.Join("\n", lines), 30, true);
                Assert.IsNull(o.Problem, key + " under changed defs");
            }
        }

        // Soak round two (view bug hunt): a snapshot cut short parsed, and Restore left the fields after the cut at a
        // new match's values, so a truncated file could load half saved, half fresh; the view only caught a cut that
        // lost the tick. A save is now sealed (a line count and hash as its last line): a cut or changed file is
        // Damaged, is not restored from, and Load says which way it went. A complete file without a seal (from before
        // seals) still loads from its snapshot.
        [Test]
        public void ASaveCutShortIsNotRestoredHalfFreshAndLoadSaysWhichWayItWent()
        {
            string text = BadlandsSave(1500);
            var whole = SaveFile.Parse(text);
            Assert.AreEqual(SaveFile.Seal.Whole, whole.Integrity);
            Assert.AreEqual(SaveFile.LoadPath.Snapshot, whole.ExpectedPath);
            Assert.IsNotNull(SaveFile.Load(whole, TestWorld.LoadDefs(), out _));
            Assert.AreEqual(SaveFile.LoadPath.Snapshot, whole.LoadedBy, whole.LoadReason);

            // Cut in the middle of the state: the tick line stays, the tail is gone.
            var lines = text.Split('\n');
            string cut = string.Join("\n", lines, 0, lines.Length * 2 / 3) + "\n";
            var damaged = SaveFile.Parse(cut);
            Assert.AreEqual(1500, damaged.Tick, "the cut kept the tick");
            Assert.AreEqual(SaveFile.Seal.Damaged, damaged.Integrity);
            Assert.AreEqual(SaveFile.LoadPath.ReplayDamaged, damaged.ExpectedPath);
            var notes = new List<string>();
            var loaded = SaveFile.Load(damaged, TestWorld.LoadDefs(), null, out var error, notes);
            Assert.IsTrue(damaged.LoadedBy == SaveFile.LoadPath.ReplayDamaged || damaged.LoadedBy == SaveFile.LoadPath.Refused, damaged.LoadedBy + ": " + damaged.LoadReason);
            if (loaded != null)
            {
                // The replay is checked against the save's checksum, so what loads is the whole match.
                Assert.AreEqual(damaged.Checksum, loaded.Match.Checksum());
                Assert.AreEqual(SaveFile.LoadPath.ReplayDamaged, damaged.LoadedBy);
            }
            else Assert.IsNotNull(error);

            // One changed digit anywhere is damage too.
            int at = text.IndexOf("Gold=", text.IndexOf("state {", StringComparison.Ordinal), StringComparison.Ordinal) + 5;
            string changed = text.Substring(0, at) + (text[at] == '9' ? '8' : '9') + text.Substring(at + 1);
            Assert.AreEqual(SaveFile.Seal.Damaged, SaveFile.Parse(changed).Integrity);

            // A complete file from before seals: no seal lines, loads from its snapshot as before.
            var old = new List<string>(text.Split('\n'));
            old.RemoveAll(l => l == "sealed=1" || l.StartsWith("end=", StringComparison.Ordinal));
            var unsealed = SaveFile.Parse(string.Join("\n", old));
            Assert.AreEqual(SaveFile.Seal.Unsealed, unsealed.Integrity);
            Assert.IsNotNull(SaveFile.Load(unsealed, TestWorld.LoadDefs(), out _));
            Assert.AreEqual(SaveFile.LoadPath.Snapshot, unsealed.LoadedBy);

            // A sealed file that lost only its end line is damaged, not taken for an old one.
            var noEnd = new List<string>(text.Split('\n'));
            noEnd.RemoveAll(l => l.StartsWith("end=", StringComparison.Ordinal));
            Assert.AreEqual(SaveFile.Seal.Damaged, SaveFile.Parse(string.Join("\n", noEnd)).Integrity);

            // Written again, a save is the same file (the seal included).
            Assert.AreEqual(text, SaveFile.Parse(text).Write());
        }

        // Soak round one: Badlands seed 10, team of 2, human p1 (bots both sides): hero 0, in Group mode and blocked by
        // the unguarded enemy outer tower of lane 0, stood at tile 37,104 from tick ~7700 to past 11399 waiting for its
        // lane's creeps, which the enemy's lane-0 hero killed further up the lane. With team.blockedWaitTicks it now
        // gives the tower up and goes to meet them (or takes a lane with creeps, or goes home when there are none).
        [Test]
        public void ABlockedHeroDoesNotWaitForeverForCreepsThatNeverCome()
        {
            var defs = TestWorld.LoadDefs();
            Assert.Greater(defs.team.blockedWaitTicks, 0);
            var session = new MatchSession(MapLayout.Badlands, 10, 2, 1, defs, oldGame: true) { BotPlaysHuman = true };
            var s = session.Match.State;
            int longest = 0, since = 0;
            Vec2i at = default(Vec2i);
            while (s.Tick < 11400 && s.Winner == Winner.None)
            {
                session.Step();
                var u = HeroSystem.HeroUnit(s, s.Heroes[0]);
                bool still = u != null && u.Pos.X == at.X && u.Pos.Y == at.Y && !Defence.InZone(s, defs, 0, u.Pos);
                if (!still) { since = s.Tick; if (u != null) at = u.Pos; }
                if (s.Tick >= 6000 && s.Tick - since > longest) longest = s.Tick - since;
            }
            Assert.Less(longest, defs.team.blockedWaitTicks + 600, "hero 0 stood still outside its town for " + longest + " ticks");
        }

        // Soak round one, plausible fuzz, Badlands seed 5, team 5, human p0, t12145: "building 267 (gate, p0) hp 1749 above
        // max 1500". A hand-built gate rose to its def's hp (2000) while its max was the Town Wall's section hp, an
        // upgrade added on top, and every owned piece counted as a section (55 > a ring of 54). Now Badlands refuses
        // hand-built pieces, a piece already standing is clamped to the section hp on buy and upgrade, and only pieces on
        // the ring count.
        [Test]
        public void HandBuiltWallPiecesAreRefusedOnBadlandsAndNeverPassTheSectionHp()
        {
            var m = TestWorld.NewMatch(TestWorld.LoadDefs(), MapLayout.Badlands, 1);
            m.Tick();
            TestWorld.NoHeroes(m);
            var s = m.State; var d = m.Defs;
            TestWorld.Give(m, 0, 5000, 9000, 9000);
            s.Tech.Players[0].HallTier = TownTech.MaxTier(d); // direct test write: every building unlocked

            // The command is refused with its reason, inside the town where nothing else stops it.
            var spot = new TilePos(s.Map.TownHalls[0].X + 5, s.Map.TownHalls[0].Y + 5);
            Assert.AreEqual(PlacementResult.TownWallOnly, Placement.Validate(s, d, 0, Walls.GateDef(s), spot));
            int queued = s.Builders[0].Queue.Count;
            m.Enqueue(new PlaceBuilding { Player = 0, Def = Walls.GateDef(s), Origin = spot });
            m.Tick();
            Assert.AreEqual(queued, s.Builders[0].Queue.Count, "a hand-built gate is refused");

            // An older save's hand-built gate at its def's full hp, off the ring.
            var old = TestWorld.CompleteBuilding(m, 0, "gate", spot.X, spot.Y);
            old.Hp = d.buildings[old.Def].hp;
            m.Enqueue(new BuyTownWall { Player = 0 });
            m.Tick();
            var f = FortSystem.Side(s, 0);
            for (int i = 0; i < 3000 && f.Raise < f.Ring.Count; i++) m.Tick();
            Assert.AreEqual(f.Ring.Count, f.Raise, "the ring is up");
            Assert.LessOrEqual(old.Hp, TownTech.MaxHp(s, d, old), "the old gate is clamped when the wall is bought");
            Assert.LessOrEqual(f.Sections, f.Ring.Count, "the gate off the ring is no section");

            TestWorld.Give(m, 0, 5000, 9000, 9000);
            m.Enqueue(new UpgradeTownWall { Player = 0 });
            TestWorld.Run(m, d.fort.wallLevels[1].ticks + 2);
            Assert.AreEqual(2, f.Level);
            foreach (var b in s.Buildings)
                if (Walls.IsPieceDef(s, b.Def)) Assert.LessOrEqual(b.Hp, TownTech.MaxHp(s, d, b), "building " + b.Id + " after the upgrade");
            Assert.IsEmpty(Invariants.Check(s, d));
        }

        // Soak round one: a camp's reward went to the side of the nearest hero, and when one hero of each side stood
        // exactly as near, always to player 0 (s.Heroes lists it first). Now the tie goes by (tick + camp slot) % 2.
        [Test]
        public void ATiedCampRewardIsNotAlwaysPlayerZeros()
        {
            var m = TestWorld.NewMatch(TestWorld.LoadDefs(), MapLayout.Badlands, 1);
            m.Tick();
            var s = m.State; var d = m.Defs;
            Assert.Greater(s.Lane.Camps.Length, 0);
            TestWorld.Run(m, d.lane.campKinds[0].firstSpawnTicks + 1);
            var won = new int[2];
            for (int round = 0; round < 2; round++)
            {
                Unit last = s.Units.Find(u => u.Owner == Camps.Neutral && u.Hp > 0);
                Assert.IsNotNull(last, "a camp is up");
                int slot = last.Slot;
                if (((s.Tick + slot) & 1) != round) m.Tick(); // one tie of each parity
                s.Units.RemoveAll(u => u.Owner == Camps.Neutral && u.Slot == slot && u != last);
                var h0 = HeroSystem.HeroUnit(s, Teams.At(s, 0, 0));
                var h1 = HeroSystem.HeroUnit(s, Teams.At(s, 1, 0));
                h0.Pos = new Vec2i(last.Pos.X + 1000, last.Pos.Y);
                h1.Pos = new Vec2i(last.Pos.X - 1000, last.Pos.Y);
                int before0 = s.Lane.CampsCleared[0], before1 = s.Lane.CampsCleared[1];
                last.Hp = 0;
                HeroRewards.UnitDied(s, d, last);
                s.Units.Remove(last);
                won[0] += s.Lane.CampsCleared[0] - before0;
                won[1] += s.Lane.CampsCleared[1] - before1;
            }
            Assert.AreEqual(1, won[0], "player 0 wins one tie");
            Assert.AreEqual(1, won[1], "player 1 wins the other");
        }

        // Soak: Badlands seed 19, human p1, comps classic/powdergang, from tick ~3450: a stable was put down over a hero
        // healing beside the hall, and with the hall and another building on its other sides the hero stood inside the
        // stable for the rest of the match. A unit caught on a new site could only step onto a free tile next to its
        // own, and the flow field never routes through a building, so with no free neighbour it never moved again.
        [Test]
        public void AUnitCaughtInsideANewBuildingWalksOutThroughIt()
        {
            var m = TestWorld.NewMatch(1, MapLayout.ThreeLanes);
            TestWorld.NoHeroes(m);
            var s = m.State;
            // A clear 7x7 away from both towns.
            int ox = -1, oy = -1;
            for (int y = s.Map.Height / 2 - 10; y < s.Map.Height / 2 + 10 && ox < 0; y++)
                for (int x = 2; x < s.Map.Width - 9 && ox < 0; x++)
                {
                    bool clear = true;
                    for (int dy = 0; dy < 7 && clear; dy++)
                        for (int dx = 0; dx < 7 && clear; dx++) clear = s.Occupancy.BuildingAt(new TilePos(x + dx, y + dy)) == 0;
                    if (clear) { ox = x; oy = y; }
                }
            Assert.GreaterOrEqual(ox, 0, "a clear spot");
            int cx = ox + 3, cy = oy + 3;
            var unit = TestWorld.SpawnUnit(m, 0, m.Defs.units[0].id, new TilePos(cx, cy));
            // The unit's tile is in the first house; its other three sides are two more houses; diagonals cut corners.
            TestWorld.CompleteBuilding(m, 0, "house", cx - 1, cy - 1);
            TestWorld.CompleteBuilding(m, 0, "house", cx + 1, cy - 1);
            TestWorld.CompleteBuilding(m, 0, "house", cx - 1, cy + 1);
            for (int t = 0; t < 120; t++) m.Tick();
            Assert.AreEqual(0, s.Occupancy.BuildingAt(new TilePos(unit.Pos.X / Geo.Tile, unit.Pos.Y / Geo.Tile)), "the unit walked out of the house");
        }

        // Plausible fuzz: ThreeLanes seed 8, human p1 (no human bot), comps hardriders/classic, tick 2919: p1 put a
        // chapel down over p0's hero, which stood beside p1's hall hitting it, and the hero stood inside the chapel for
        // the rest of the match. Only a unit with nowhere to walk stepped off a site; one in range of its target stood.
        [Test]
        public void AUnitHittingItsTargetFromInsideANewEnemyBuildingWalksOut()
        {
            var m = TestWorld.NewMatch(1, MapLayout.ThreeLanes);
            TestWorld.NoHeroes(m);
            var s = m.State;
            var hall = s.Map.TownHalls[1];
            int hx = hall.X - 2, hy = hall.Y; // a 2x2 house just left of p1's hall
            for (int dy = 0; dy < 2; dy++)
                for (int dx = 0; dx < 2; dx++) Assert.AreEqual(0, s.Occupancy.BuildingAt(new TilePos(hx + dx, hy + dy)), "a clear spot by the hall");
            var unit = TestWorld.SpawnUnit(m, 0, m.Defs.units[0].id, new TilePos(hall.X - 1, hall.Y + 1));
            unit.Hp = unit.MaxHp = 1000000; // the hall's defence must not kill it first
            for (int t = 0; t < 5; t++) m.Tick();
            Assert.AreNotEqual(0, unit.TargetEntityId, "the unit hits something from beside the hall");
            TestWorld.CompleteBuilding(m, 1, "house", hx, hy);
            Assert.AreNotEqual(0, s.Occupancy.BuildingAt(new TilePos(unit.Pos.X / Geo.Tile, unit.Pos.Y / Geo.Tile)), "the house is over the unit");
            for (int t = 0; t < 60; t++) m.Tick();
            Assert.IsTrue(s.Units.Contains(unit), "the unit is still alive");
            Assert.AreEqual(0, s.Occupancy.BuildingAt(new TilePos(unit.Pos.X / Geo.Tile, unit.Pos.Y / Geo.Tile)), "the unit walked out of the enemy house");
        }

        // QA round: the same with the unit's OWN new building put down over it while it hit its target in range: it stood
        // inside for good, as only an enemy's site made a unit walk off first.
        [Test]
        public void AUnitHittingItsTargetFromInsideItsOwnNewBuildingWalksOut()
        {
            var m = TestWorld.NewMatch(1, MapLayout.ThreeLanes);
            TestWorld.NoHeroes(m);
            var s = m.State;
            var hall = s.Map.TownHalls[1];
            int hx = hall.X - 2, hy = hall.Y;
            var unit = TestWorld.SpawnUnit(m, 0, m.Defs.units[0].id, new TilePos(hall.X - 1, hall.Y + 1));
            unit.Hp = unit.MaxHp = 1000000;
            for (int t = 0; t < 5; t++) m.Tick();
            Assert.AreNotEqual(0, unit.TargetEntityId, "the unit hits something from beside the hall");
            TestWorld.CompleteBuilding(m, 0, "house", hx, hy);
            Assert.AreNotEqual(0, s.Occupancy.BuildingAt(new TilePos(unit.Pos.X / Geo.Tile, unit.Pos.Y / Geo.Tile)), "its own house is over the unit");
            for (int t = 0; t < 60; t++) m.Tick();
            Assert.IsTrue(s.Units.Contains(unit), "the unit is still alive");
            Assert.AreEqual(0, s.Occupancy.BuildingAt(new TilePos(unit.Pos.X / Geo.Tile, unit.Pos.Y / Geo.Tile)), "the unit walked out of its own house");
        }
    }
}
