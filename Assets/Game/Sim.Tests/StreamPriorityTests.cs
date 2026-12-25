using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game has no workers by hand (owner): a building marked Priority is staffed first instead.</summary>
    public class StreamPriorityTests
    {
        static Match New(bool stream = true)
        {
            return new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5, HouseRules = stream ? "stream" : null }, TestWorld.LoadDefs());
        }

        static void Send(Match m, Command c) { m.Enqueue(c); m.Tick(); }

        // Places the building at the first tile round the hall that takes it, and finishes it.
        static Building Put(Match m, int player, string id)
        {
            foreach (var p in m.State.Players) { p.Wood = p.Stone = p.Gold = p.Food = 5000000; }
            int def = DefIndex.Building(m.Defs, id);
            var hall = m.State.Map.TownHalls[player];
            for (int r = 4; r < 16; r++)
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x++)
                    {
                        var at = new TilePos(hall.X + x, hall.Y + y);
                        if (Placement.Validate(m.State, m.Defs, player, def, at) != PlacementResult.Ok) continue;
                        Send(m, new PlaceBuilding { Player = player, Def = def, Origin = at });
                        var b = m.State.Buildings.Last(o => o.Owner == player && o.Def == def);
                        b.BuildProgress = m.Defs.buildings[def].buildTicks;
                        for (int i = 0; i < 600 && !b.Complete; i++) m.Tick();
                        Assert.IsTrue(b.Complete, id + " stands");
                        return b;
                    }
            Assert.Fail("no room for " + id);
            return null;
        }

        // The snapshot as a save from before this field: its column gone from every table that has it.
        static string WithoutColumn(string snapshot, string column)
        {
            var lines = snapshot.Split('\n');
            int drop = -1;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i], trimmed = line.TrimStart();
                string indent = line.Substring(0, line.Length - trimmed.Length);
                int at = trimmed.IndexOf(" [table ");
                if (at >= 0)
                {
                    var cols = trimmed.Substring(at + 8).Split(' ').ToList();
                    drop = cols.IndexOf(column);
                    if (drop >= 0) { cols.RemoveAt(drop); lines[i] = indent + trimmed.Substring(0, at + 8) + string.Join(" ", cols); }
                    continue;
                }
                if (trimmed == "]") { drop = -1; continue; }
                if (drop < 0) continue;
                var cells = trimmed.Split(' ').ToList();
                if (drop < cells.Count) cells.RemoveAt(drop);
                lines[i] = indent + string.Join(" ", cells);
            }
            return string.Join("\n", lines);
        }

        static int Busy(Match m, int player) { return m.State.Buildings.Where(b => b.Owner == player).Sum(b => b.Assigned); }

        [Test]
        public void APriorityBuildingIsStaffedBeforeTheOthersWhenPeopleAreShort()
        {
            var m = New();
            var camp = Put(m, 0, "lumbercamp");
            var mine = Put(m, 0, "mine");
            int full = m.Defs.buildings[mine.Def].workers;
            var p = m.State.Players[0];
            p.Population = p.Enlisted + Busy(m, 0); // direct test write: nobody free
            for (int i = 0; i < 5; i++) m.Tick();
            Assert.Less(mine.Assigned, full, "short of people, the mine is not full: " + mine.Assigned);
            int busy = Busy(m, 0);
            Assert.Greater(busy, full, "enough people in the town for a full mine");

            Send(m, new SetPriority { Player = 0, BuildingId = mine.Id, On = true });
            Assert.IsTrue(mine.Priority);
            for (int i = 0; i < 5; i++) m.Tick();
            Assert.AreEqual(full, mine.Assigned, "the priority mine is full");
            Assert.AreEqual(busy, Busy(m, 0), "its people came from the other buildings");
            for (int i = 0; i < 50; i++) m.Tick();
            Assert.AreEqual(full, mine.Assigned, "and stays full");

            Send(m, new SetPriority { Player = 1, BuildingId = camp.Id, On = true });
            Assert.IsFalse(camp.Priority, "not the other town's to mark");
            Send(m, new SetPriority { Player = 0, BuildingId = mine.Id, On = false });
            Assert.IsFalse(mine.Priority);
        }

        [Test]
        public void APriorityMarkLeavesTheFoodPlaceItsLastWorker()
        {
            var m = New();
            var farm = Put(m, 0, "homestead");
            var mine = Put(m, 0, "mine");
            var p = m.State.Players[0];
            for (int i = 0; i < 5; i++) m.Tick();
            p.Population = p.Enlisted + 2; // direct test write: two people in the whole town
            Send(m, new SetPriority { Player = 0, BuildingId = mine.Id, On = true });
            for (int i = 0; i < 30; i++) m.Tick();
            Assert.AreEqual(1, farm.Assigned, "somebody still brings food");
            Assert.AreEqual(1, mine.Assigned);
        }

        [Test]
        public void TheUnstaffedShopMarkedPriorityTakesItsPeople()
        {
            var m = New();
            for (int i = 0; i < 20; i++) m.Tick();
            var shop = ShopSystem.BuildingOf(m.State, 0);
            Assert.IsNotNull(shop);
            Assert.AreEqual(0, shop.Assigned, "the shop starts unstaffed");
            Send(m, new SetPriority { Player = 0, BuildingId = shop.Id, On = true });
            for (int i = 0; i < 5; i++) m.Tick();
            Assert.AreEqual(m.Defs.buildings[shop.Def].workers, shop.Assigned, "marked Priority, it is filled");
        }

        [Test]
        public void WorkersByHandDoNothingInTheCoreGameButStillWorkInTheOld()
        {
            var m = New();
            var camp = Put(m, 0, "lumbercamp");
            for (int i = 0; i < 20; i++) m.Tick();
            int before = camp.Assigned;
            Send(m, new SetWorkers { Player = 0, BuildingId = camp.Id, Count = 0 });
            Assert.AreEqual(before, camp.Assigned);
            Assert.IsFalse(camp.HandSet);
            Assert.IsFalse(m.State.Players[0].WorkersSetByHand);

            var old = New(false);
            var oc = Put(old, 0, "lumbercamp");
            Send(old, new SetWorkers { Player = 0, BuildingId = oc.Id, Count = 0 });
            Assert.AreEqual(0, oc.Assigned);
            Assert.IsTrue(oc.HandSet);
            Send(old, new SetPriority { Player = 0, BuildingId = oc.Id, On = true });
            Assert.IsFalse(oc.Priority, "no priority in the old game");
        }

        [Test]
        public void TheMarkSurvivesASaveAndOneFromBeforeLoadsWithout()
        {
            var s = new MatchSession(MapLayout.Badlands, 3, 5, 0, TestWorld.LoadDefs(), houseRules: "stream") { BotPlaysHuman = true };
            for (int i = 0; i < 200; i++) s.Step();
            var st = s.Match.State;
            var b = st.Buildings.First(x => x.Owner == 0 && x.Complete && s.Match.Defs.buildings[x.Def].workers > 0);
            s.Match.Enqueue(new SetPriority { Player = 0, BuildingId = b.Id, On = true });
            s.Step();
            Assert.IsTrue(b.Priority);
            var file = SaveFile.Parse(SaveFile.From(s).Write());
            var notes = new List<string>();
            var back = SaveFile.Load(file, TestWorld.LoadDefs(), null, out string error, notes);
            Assert.IsNotNull(back, error + " NOTES " + string.Join("; ", notes));
            Assert.IsTrue(back.Match.State.Buildings.First(x => x.Id == b.Id).Priority);
            Assert.AreEqual(s.Match.Checksum(), back.Match.Checksum());
            for (int i = 0; i < 100; i++) { s.Step(); back.Step(); }
            Assert.AreEqual(s.Match.Checksum(), back.Match.Checksum(), "plays on the same");

            var old = SaveFile.Parse(SaveFile.From(s).Write());
            old.Snapshot = WithoutColumn(old.Snapshot, "Priority");
            Assert.IsFalse(old.Snapshot.Contains("Priority"), "a save from before the mark");
            notes.Clear();
            var before = SaveFile.Load(old, TestWorld.LoadDefs(), null, out error, notes);
            Assert.IsNotNull(before, error + " NOTES " + string.Join("; ", notes));
            Assert.IsFalse(before.Match.State.Buildings.Any(x => x.Priority));
            for (int i = 0; i < 30; i++) before.Step();
        }
    }
}
