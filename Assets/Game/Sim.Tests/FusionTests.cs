using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Star fusion (stream C, task 3): three matching tokens forge into one of the next star at a staffed Smithy. A
    // k-star token stands for 1, 3 or 9 tokens; it takes one slot and one person, pays its weight in food and gold,
    // spawns with 100%, 180% or 320% hp and damage, and breaks back into pieces when the town loses tokens.
    public class FusionTests
    {
        static Match NewMatch(MapLayout layout = MapLayout.OneLane)
        {
            var m = TestWorld.NewMatch(1, layout);
            TestWorld.NoHeroes(m);
            for (int p = 0; p < 2; p++)
            {
                m.State.Players[p].Population = 40; // direct test write: people to work and to enlist
                m.State.Players[p].PopulationCap = 50;
                m.State.Players[p].WaveCountdown = 1000000; // direct test write: waves only when a test calls Wave
                TestWorld.Give(m, p, 1000, 1000, 1000);
            }
            return m;
        }

        // Direct test write: a finished building on free grass in the player's zone, with an empty tile all round, so
        // no two test buildings touch (a smithy next to a sheriff would add its UnitDamage synergy).
        static Building Place(Match m, string id, int player = 0)
        {
            var s = m.State;
            var def = m.Defs.buildings[DefIndex.Building(m.Defs, id)];
            for (int y = 1; y + def.height < s.Map.Height; y++)
                for (int x = 1; x + def.width < s.Map.Width; x++)
                    if (Fits(m, player, def, x, y)) return TestWorld.CompleteBuilding(m, player, id, x, y);
            throw new System.InvalidOperationException("no room for " + id);
        }

        // Direct test write: as Place, but within a few tiles of `near` (a workshop within a generator's powerRadius).
        static Building PlaceNear(Match m, string id, Building near)
        {
            var def = m.Defs.buildings[DefIndex.Building(m.Defs, id)];
            for (int y = near.Origin.Y - 4; y <= near.Origin.Y + 4; y++)
                for (int x = near.Origin.X - 4; x <= near.Origin.X + 4; x++)
                    if (x >= 1 && y >= 1 && x + def.width < m.State.Map.Width && y + def.height < m.State.Map.Height
                        && Fits(m, near.Owner, def, x, y))
                        return TestWorld.CompleteBuilding(m, near.Owner, id, x, y);
            throw new System.InvalidOperationException("no room for " + id + " near " + near.Id);
        }

        static bool Fits(Match m, int player, BuildingDef def, int x, int y)
        {
            var s = m.State;
            for (int dy = -1; dy <= def.height; dy++)
                for (int dx = -1; dx <= def.width; dx++)
                {
                    var t = new TilePos(x + dx, y + dy);
                    if (s.Occupancy.BuildingAt(t) != 0) return false;
                    bool inside = dx >= 0 && dy >= 0 && dx < def.width && dy < def.height;
                    if (inside && (s.Map.At(t.X, t.Y) != Terrain.Grass || !Placement.InZone(s, m.Defs, player, t))) return false;
                }
            return true;
        }

        static int U(Match m, string id) { return DefIndex.Unit(m.Defs, id); }

        static TechPlayer Tech(Match m, int player = 0) { return m.State.Tech.Players[player]; }

        static int[] Slots(Match m, int player = 0) { return m.State.Players[player].BoardSlots; }

        static int Star(Match m, int slot) { return Board.Star(m.State, 0, slot); }

        static int Placed(Match m, string unit) { return Board.TokensPlaced(m.State, m.Defs, 0, U(m, unit)); }

        // Direct test write: the board holds exactly these tokens (slot, unit id, star); every other slot is empty.
        static void Lay(Match m, params (int slot, string unit, int star)[] tokens)
        {
            var slots = Slots(m);
            var stars = Tech(m).Stars;
            for (int i = 0; i < slots.Length; i++) { slots[i] = -1; stars[i] = 1; }
            foreach (var t in tokens) { slots[t.slot] = U(m, t.unit); stars[t.slot] = t.star; }
        }

        // Direct test write: the building's level, as if bought.
        static void SetLevel(Match m, Building b, int level)
        {
            var e = TownTech.Entry(m.State, b.Id);
            if (e == null) m.State.Tech.Buildings.Add(new BuildingTech { BuildingId = b.Id, Level = level });
            else e.Level = level;
        }

        static void Fuse(Match m, int slot)
        {
            m.Enqueue(new FuseTokens { Player = 0, Slot = slot });
            m.Tick();
        }

        static void Destroy(Match m, Building b)
        {
            b.Hp = 0; // direct test write: destroyed
            TestWorld.Run(m, 2);
            Assert.IsFalse(m.State.Buildings.Contains(b), "removed");
        }

        // Direct test write: the next tick fields the player's wave. Returns the units it spawned.
        static List<Unit> Wave(Match m, int player = 0)
        {
            int before = m.State.NextEntityId;
            m.State.Players[player].WaveCountdown = 1;
            m.Tick();
            m.State.Players[player].WaveCountdown = 1000000;
            return m.State.Units.FindAll(u => u.Owner == player && !u.IsHero && u.Id >= before);
        }

        // What one tick with no wave costs the player in food and gold (the town eats), in milli-units.
        static (int food, int gold) Upkeep(Match m, int player = 0)
        {
            var p = m.State.Players[player];
            int food = p.Food, gold = p.Gold;
            m.Tick();
            return (food - p.Food, gold - p.Gold);
        }

        // A staffed Smithy and one sheriff, whose three deputies have gone onto slots 0 to 2.
        static Match ThreeDeputies(out Building smithy, out Building sheriff)
        {
            var m = NewMatch();
            smithy = Place(m, "smithy");
            sheriff = Place(m, "sheriff");
            m.Tick();
            Assert.Greater(smithy.Workers, 0, "the smithy staffs itself");
            int dep = U(m, "deputy");
            for (int i = 0; i < 3; i++) Assert.AreEqual(dep, Slots(m)[i], "slot " + i);
            return m;
        }

        [Test]
        public void WeightsAreOneThreeNine()
        {
            var d = TestWorld.LoadDefs();
            Assert.AreEqual(1, Board.Weight(d, 1));
            Assert.AreEqual(3, Board.Weight(d, 2));
            Assert.AreEqual(9, Board.Weight(d, 3));
            Assert.AreEqual(100, Fusion.StarPercent(d, 1));
            Assert.AreEqual(180, Fusion.StarPercent(d, 2));
            Assert.AreEqual(320, Fusion.StarPercent(d, 3));
        }

        [Test]
        public void ThreeDeputiesFuseIntoATwoStar()
        {
            var m = ThreeDeputies(out _, out _);
            int dep = U(m, "deputy");
            Assert.AreEqual(2, Board.Matches(m.State, 0, 1));
            Assert.AreEqual(TechResult.Ok, Fusion.Check(m.State, m.Defs, 0, 1));
            Fuse(m, 1);
            Assert.AreEqual(dep, Slots(m)[1]);
            Assert.AreEqual(2, Star(m, 1));
            Assert.IsTrue(Fusion.Forging(m.State, 0, 1));
            Assert.AreEqual(-1, Slots(m)[0]);
            Assert.AreEqual(-1, Slots(m)[2]);
            Assert.AreEqual(3, Placed(m, "deputy"));
            Assert.AreEqual(300, Tech(m).ForgeTotal);
            Assert.AreEqual(1, Tech(m).ForgeTicks, "the tick of the command counts");

            TestWorld.Run(m, 298);
            Assert.AreEqual(1, Tech(m).ForgeSlot, "not done after 299 ticks");
            m.Tick();
            Assert.AreEqual(-1, Tech(m).ForgeSlot, "done after 300");
            Assert.AreEqual(2, Star(m, 1), "the token stays a 2-star");
            Assert.AreEqual(dep, Slots(m)[1]);
        }

        [Test]
        public void FuseTakesTheOtherMatchesFromTheBack()
        {
            var m = NewMatch();
            Place(m, "smithy");
            Place(m, "sheriff");
            Place(m, "sheriff");
            m.Tick();
            Lay(m, (0, "deputy", 1), (1, "deputy", 1), (2, "deputy", 1), (6, "deputy", 1), (7, "deputy", 1));
            m.Tick();
            Fuse(m, 0);
            int dep = U(m, "deputy");
            Assert.AreEqual(2, Star(m, 0));
            Assert.AreEqual(-1, Slots(m)[7]);
            Assert.AreEqual(-1, Slots(m)[6]);
            Assert.AreEqual(dep, Slots(m)[1]);
            Assert.AreEqual(dep, Slots(m)[2]);
            Assert.AreEqual(1, Star(m, 1));
            Assert.AreEqual(1, Star(m, 2));
        }

        // The check gives this result, and the command changes neither the board nor the forge.
        static void Refused(Match m, int slot, TechResult why)
        {
            Assert.AreEqual(why, Fusion.Check(m.State, m.Defs, 0, slot), "slot " + slot);
            var slots = (int[])Slots(m).Clone();
            var stars = (int[])Tech(m).Stars.Clone();
            int forge = Tech(m).ForgeSlot, total = Tech(m).ForgeTotal;
            Fuse(m, slot);
            CollectionAssert.AreEqual(slots, Slots(m), why + ": board unchanged");
            CollectionAssert.AreEqual(stars, Tech(m).Stars, why + ": stars unchanged");
            Assert.AreEqual(forge, Tech(m).ForgeSlot, why + ": forge unchanged");
            Assert.AreEqual(total, Tech(m).ForgeTotal, why + ": forge unchanged");
        }

        [Test]
        public void FuseRefusals()
        {
            var a = ThreeDeputies(out _, out _);
            Refused(a, -1, TechResult.Unknown);
            Refused(a, 18, TechResult.Unknown);
            Refused(a, 17, TechResult.NoToken);
            a.Enqueue(new SetBoardSlot { Player = 0, Slot = 2, UnitDef = -1 });
            a.Tick();
            Refused(a, 0, TechResult.TooFew);

            var b = NewMatch();
            Place(b, "smithy");
            for (int i = 0; i < 3; i++) Place(b, "sheriff");
            b.Tick();
            Lay(b, (0, "deputy", 3));
            b.Tick();
            Refused(b, 0, TechResult.MaxStar);

            var c = NewMatch();
            Place(c, "smithy");
            Place(c, "sheriff");
            Place(c, "sheriff");
            c.Tick();
            Fuse(c, 0);
            Assert.AreEqual(0, Tech(c).ForgeSlot);
            Assert.AreEqual(2, Board.Matches(c.State, 0, 1), "slots 1 to 3 still hold three deputies");
            Refused(c, 1, TechResult.Forging);

            var e = NewMatch();
            Place(e, "sheriff");
            e.Tick();
            Refused(e, 0, TechResult.NeedsSmithy);
            var smithy = Place(e, "smithy");
            e.Tick();
            e.Enqueue(new SetWorkers { Player = 0, BuildingId = smithy.Id, Count = 0 });
            e.Tick();
            Assert.AreEqual(0, smithy.Workers);
            Refused(e, 0, TechResult.NeedsSmithy);

            var f = NewMatch();
            Place(f, "smithy");
            for (int i = 0; i < 3; i++) Place(f, "sheriff");
            f.Tick();
            Lay(f, (0, "deputy", 2), (1, "deputy", 2), (2, "deputy", 2));
            f.Tick();
            Refused(f, 0, TechResult.NeedsSmithyLevel);
        }

        [Test]
        public void AForgingTokenDoesNotFightOrEnlist()
        {
            var m = ThreeDeputies(out _, out _);
            Fuse(m, 0);
            var p = m.State.Players[0];
            Assert.IsFalse(p.SlotActive[0], "a forging slot is inactive");
            Assert.AreEqual(0, p.Enlisted, "and needs no recruit");
            Assert.AreEqual(0, Wave(m).Count, "nothing spawns from it");

            TestWorld.Run(m, 300);
            Assert.AreEqual(-1, Tech(m).ForgeSlot);
            Assert.IsTrue(p.SlotActive[0]);
            Assert.AreEqual(1, p.Enlisted);
            var upkeep = Upkeep(m);
            int food = p.Food, gold = p.Gold;
            var units = Wave(m);
            Assert.AreEqual(1, units.Count);
            var u = units[0];
            Assert.AreEqual(2, u.Star);
            Assert.AreEqual(172, u.MaxHp, "160 x 180% x 60%");
            Assert.AreEqual(10, u.Damage, "10 x 180% x 60%");
            Assert.AreEqual(food - upkeep.food - 12000, p.Food, "three times 4 food");
            Assert.AreEqual(gold - upkeep.gold - 18000, p.Gold, "three times 6 gold");
        }

        [Test]
        public void AThreeStarCostsNineAndHits320()
        {
            var m = NewMatch();
            for (int i = 0; i < 3; i++) Place(m, "sheriff");
            m.Tick();
            Lay(m, (0, "deputy", 3));
            m.Tick();
            var p = m.State.Players[0];
            var upkeep = Upkeep(m);

            // Stocks are set so that, after this tick's upkeep, the wave sees exactly 35 or 36 food and 54 gold.
            p.Food = 35000 + upkeep.food; // direct test write
            p.Gold = 1000000 + upkeep.gold;
            Assert.AreEqual(0, Wave(m).Count, "35 food is short of 36");
            Assert.AreEqual(35000, p.Food, "waiting pays nothing");
            Assert.AreEqual(1000000, p.Gold, "waiting pays nothing");

            p.Food = 36000 + upkeep.food; // direct test write
            p.Gold = 54000 + upkeep.gold;
            var units = Wave(m);
            Assert.AreEqual(1, units.Count);
            Assert.AreEqual(3, units[0].Star);
            Assert.AreEqual(307, units[0].MaxHp, "160 x 320% x 60%");
            Assert.AreEqual(19, units[0].Damage, "10 x 320% x 60%");
            Assert.AreEqual(0, p.Food, "nine times 4 food");
            Assert.AreEqual(0, p.Gold, "nine times 6 gold");
        }

        // Integration pass: a forge that loses its Smithy no longer sits paused with its slot locked; it is undone and
        // the three tokens are back in their slots, nothing lost.
        [Test]
        public void ForgeIsUndoneWithoutAStaffedSmithy()
        {
            var m = ThreeDeputies(out var smithy, out _);
            int dep = U(m, "deputy");
            Fuse(m, 0);
            TestWorld.Run(m, 9);
            Assert.AreEqual(0, Tech(m).ForgeSlot);
            Assert.AreEqual(2, Star(m, 0));

            m.Enqueue(new SetWorkers { Player = 0, BuildingId = smithy.Id, Count = 0 });
            TestWorld.Run(m, 2);
            Assert.AreEqual(0, smithy.Workers);
            Assert.AreEqual(-1, Tech(m).ForgeSlot, "an unstaffed Smithy cancels the forge");
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(dep, Slots(m)[i], "slot " + i + " has its token back");
                Assert.AreEqual(1, Star(m, i));
            }
            Assert.AreEqual(3, Placed(m, "deputy"), "nothing lost");

            m.Enqueue(new AutoWorkers { Player = 0, BuildingId = smithy.Id });
            TestWorld.Run(m, 2);
            Fuse(m, 0);
            TestWorld.Run(m, 2);
            Assert.AreEqual(0, Tech(m).ForgeSlot, "staffed again, it can fuse again");
            Destroy(m, smithy);
            TestWorld.Run(m, 2);
            Assert.AreEqual(-1, Tech(m).ForgeSlot, "a destroyed Smithy cancels it too");
            Assert.AreEqual(3, Placed(m, "deputy"));
        }

        [Test]
        public void AFusedTokenTakesOneSlotAndOnePerson()
        {
            var m = NewMatch();
            Place(m, "sheriff");
            m.Tick();
            Lay(m, (0, "deputy", 2));
            m.Tick();
            Assert.AreEqual(3, Placed(m, "deputy"), "a 2-star stands for three tokens");
            Assert.IsTrue(m.State.Players[0].SlotActive[0]);
            Assert.AreEqual(1, m.State.Players[0].Enlisted);
        }

        [Test]
        public void AFusedUnitCountsOnceForTraits()
        {
            var m = NewMatch();
            Place(m, "range");
            Place(m, "range");
            m.Tick();
            Lay(m, (12, "gunslinger", 2));
            m.Tick();
            Assert.AreEqual(0, Board.TraitPercent(m.State, m.Defs, 0, "Hp"), "one Lawman slot is short of two");
            m.Enqueue(new SetBoardSlot { Player = 0, Slot = 13, UnitDef = U(m, "gunslinger") });
            m.Tick();
            Assert.AreEqual(1, Star(m, 13));
            Assert.AreEqual(15, Board.TraitPercent(m.State, m.Defs, 0, "Hp"), "two Lawman slots");
        }

        [Test]
        public void AutoEnlistAddsOneStars()
        {
            var m = ThreeDeputies(out _, out var sheriff);
            Fuse(m, 2);
            Assert.AreEqual(-1, Slots(m)[0]);
            Assert.AreEqual(-1, Slots(m)[1]);
            SetLevel(m, sheriff, 2);
            m.Tick();
            Assert.AreEqual(U(m, "deputy"), Slots(m)[0], "the level-2 token goes in the first empty front slot");
            Assert.AreEqual(1, Star(m, 0));
            Assert.AreEqual(-1, Slots(m)[1]);
            Assert.AreEqual(4, Placed(m, "deputy"));
        }

        [Test]
        public void HeldBackCountsByWeight()
        {
            var m = NewMatch();
            Place(m, "sheriff");
            Place(m, "sheriff");
            m.Tick();
            Lay(m, (0, "deputy", 2), (1, "deputy", 1), (2, "deputy", 1), (3, "deputy", 1));
            int dep = U(m, "deputy");
            m.State.Players[0].HeldBack[dep] = 2; // direct test write
            m.Tick();
            Assert.AreEqual(6, Board.TokensOwned(m.State, m.Defs, 0, dep));
            Assert.AreEqual(6, Placed(m, "deputy"));
            Assert.AreEqual(0, m.State.Players[0].HeldBack[dep], "no spare token is left to hold back");
        }

        [Test]
        public void LostBuildingTakesLooseOnesFirst()
        {
            var m = NewMatch();
            var one = Place(m, "sheriff");
            Place(m, "sheriff");
            m.Tick();
            Lay(m, (0, "deputy", 2), (1, "deputy", 1), (2, "deputy", 1), (3, "deputy", 1));
            m.Tick();
            Destroy(m, one);
            Assert.AreEqual(-1, Slots(m)[3]);
            Assert.AreEqual(-1, Slots(m)[2]);
            Assert.AreEqual(-1, Slots(m)[1]);
            Assert.AreEqual(U(m, "deputy"), Slots(m)[0]);
            Assert.AreEqual(2, Star(m, 0));
            Assert.AreEqual(3, Placed(m, "deputy"));
        }

        [Test]
        public void AFusedTokenBreaksIntoWhatIsLeft()
        {
            var m = NewMatch();
            var big = Place(m, "sheriff");
            var small = Place(m, "sheriff");
            SetLevel(m, big, 3);
            m.Tick();
            Assert.AreEqual(8, Board.TokensOwned(m.State, m.Defs, 0, U(m, "deputy")));
            Lay(m, (0, "deputy", 2), (1, "deputy", 2), (2, "deputy", 1), (3, "deputy", 1));
            m.Tick();
            Assert.AreEqual(8, Placed(m, "deputy"));

            Destroy(m, small);
            int dep = U(m, "deputy");
            Assert.AreEqual(dep, Slots(m)[0]);
            Assert.AreEqual(2, Star(m, 0));
            Assert.AreEqual(dep, Slots(m)[1]);
            Assert.AreEqual(1, Star(m, 1));
            Assert.AreEqual(dep, Slots(m)[2]);
            Assert.AreEqual(1, Star(m, 2));
            for (int i = 3; i < Slots(m).Length; i++) Assert.AreEqual(-1, Slots(m)[i], "slot " + i);
            Assert.AreEqual(5, Placed(m, "deputy"));
        }

        [Test]
        public void AThreeStarBreaksIntoTwoTwoStars()
        {
            var m = NewMatch();
            var one = Place(m, "sheriff");
            Place(m, "sheriff");
            Place(m, "sheriff");
            m.Tick();
            Lay(m, (0, "deputy", 3));
            m.Tick();
            Destroy(m, one);
            int dep = U(m, "deputy");
            Assert.AreEqual(dep, Slots(m)[0]);
            Assert.AreEqual(2, Star(m, 0));
            Assert.AreEqual(dep, Slots(m)[1]);
            Assert.AreEqual(2, Star(m, 1));
            for (int i = 2; i < Slots(m).Length; i++) Assert.AreEqual(-1, Slots(m)[i], "slot " + i);
            Assert.AreEqual(6, Placed(m, "deputy"));
        }

        [Test]
        public void BreakingTheForgingTokenCancelsTheForge()
        {
            var m = ThreeDeputies(out _, out var sheriff);
            Fuse(m, 0);
            Assert.AreEqual(0, Tech(m).ForgeSlot);
            Destroy(m, sheriff);
            Assert.AreEqual(-1, Tech(m).ForgeSlot);
            Assert.AreEqual(0, Tech(m).ForgeTicks);
            Assert.AreEqual(0, Tech(m).ForgeTotal);
            Assert.AreEqual(-1, Slots(m)[0]);
            Assert.AreEqual(1, Star(m, 0));
        }

        [Test]
        public void UnpoweredWorkshopsTakeBackFusedSparkers()
        {
            var m = NewMatch();
            var generator = Place(m, "generator");
            var shops = new List<Building>();
            for (int i = 0; i < 3; i++) shops.Add(PlaceNear(m, "teslaworkshop", generator));
            TestWorld.Run(m, 3);
            foreach (var w in shops) Assert.IsTrue(w.Powered);
            int sparker = U(m, "sparker");
            Assert.AreEqual(9, Board.TokensOwned(m.State, m.Defs, 0, sparker));
            Lay(m, (12, "sparker", 3));
            m.Tick();
            Assert.AreEqual(9, Placed(m, "sparker"));

            m.State.Players[0].Wood = 0; // direct test write: the generator has nothing to burn
            TestWorld.Run(m, 20);
            foreach (var w in shops) Assert.IsFalse(w.Powered);
            Assert.AreEqual(-1, Slots(m)[12], "the 3-star is taken back");
            Assert.AreEqual(0, Placed(m, "sparker"));

            m.State.Players[0].Wood = 1000000; // direct test write: wood back
            TestWorld.Run(m, 20);
            foreach (var w in shops) Assert.IsTrue(w.Powered);
            Assert.AreEqual(9, Placed(m, "sparker"), "nine sparkers come back by auto-enlist");
            for (int i = 0; i < Slots(m).Length; i++)
                if (Slots(m)[i] == sparker) Assert.AreEqual(1, Star(m, i), "as 1-stars, slot " + i);
        }

        [Test]
        public void FusingLeavesLivingCreepsOnTheField()
        {
            var m = ThreeDeputies(out _, out _);
            var units = Wave(m);
            Assert.AreEqual(3, units.Count);
            Fuse(m, 0);
            foreach (var u in units) Assert.IsTrue(m.State.Units.Contains(u) && u.Hp > 0, "creep " + u.Id + " lives on");
            var p = m.State.Players[0];
            Assert.AreEqual(3, p.Enlisted, "each living creep holds its person");

            foreach (var u in units) u.Hp = 0; // direct test write: killed
            TestWorld.Run(m, 2);
            Assert.AreEqual(0, p.Enlisted, "the forging slot needs no recruit");
            TestWorld.Run(m, 300);
            Assert.AreEqual(-1, Tech(m).ForgeSlot);
            Assert.AreEqual(1, p.Enlisted, "the finished 2-star needs one");
        }

        [Test]
        public void MoveSwapsTokensWithTheirStars()
        {
            var m = NewMatch();
            Place(m, "sheriff");
            Place(m, "stable");
            m.Tick();
            Lay(m, (0, "deputy", 2), (5, "rider", 1));
            var p = m.State.Players[0];
            p.SlotUnitId[0] = 111; // direct test write: ids of creeps no longer on the field
            p.SlotUnitId[5] = 222;
            m.Tick();
            m.Enqueue(new MoveBoardToken { Player = 0, From = 0, To = 5 });
            m.Tick();
            Assert.AreEqual(U(m, "deputy"), Slots(m)[5]);
            Assert.AreEqual(2, Star(m, 5));
            Assert.AreEqual(U(m, "rider"), Slots(m)[0]);
            Assert.AreEqual(1, Star(m, 0));
            Assert.AreEqual(111, p.SlotUnitId[0], "the unit id stays with the slot");
            Assert.AreEqual(222, p.SlotUnitId[5]);

            // Refused, each with no change.
            Assert.IsFalse(Board.Move(m.State, m.Defs, 0, 5, 5));
            Assert.IsFalse(Board.Move(m.State, m.Defs, 0, -1, 5));
            Assert.IsFalse(Board.Move(m.State, m.Defs, 0, 5, 18));
            Assert.IsFalse(Board.Move(m.State, m.Defs, 0, 17, 5), "empty From");
            foreach (var (from, to) in new[] { (5, 5), (-1, 5), (5, 18), (17, 5) })
            {
                m.Enqueue(new MoveBoardToken { Player = 0, From = from, To = to });
                m.Tick();
                Assert.AreEqual(U(m, "deputy"), Slots(m)[5], from + " to " + to);
                Assert.AreEqual(2, Star(m, 5), from + " to " + to);
                Assert.AreEqual(U(m, "rider"), Slots(m)[0], from + " to " + to);
            }

            var f = ThreeDeputies(out _, out _);
            Place(f, "stable");
            f.Tick();
            Fuse(f, 0);
            int rider = U(f, "rider");
            int riderSlot = System.Array.IndexOf(Slots(f), rider);
            Assert.GreaterOrEqual(riderSlot, 1, "a rider is on the board");
            Assert.IsFalse(Board.Move(f.State, f.Defs, 0, 0, riderSlot), "a forging From");
            Assert.IsFalse(Board.Move(f.State, f.Defs, 0, riderSlot, 0), "a forging To");
            f.Enqueue(new MoveBoardToken { Player = 0, From = riderSlot, To = 0 });
            f.Enqueue(new MoveBoardToken { Player = 0, From = 0, To = riderSlot });
            f.Tick();
            Assert.AreEqual(U(f, "deputy"), Slots(f)[0]);
            Assert.AreEqual(2, Star(f, 0));
            Assert.AreEqual(rider, Slots(f)[riderSlot]);
        }

        [Test]
        public void SetBoardSlotOnAFusedSlotUnfuses()
        {
            var m = NewMatch();
            Place(m, "smithy");
            Place(m, "sheriff");
            Place(m, "stable");
            m.Tick();
            Lay(m, (0, "deputy", 2), (3, "rider", 1));
            m.Tick();
            int dep = U(m, "deputy");
            m.Enqueue(new SetBoardSlot { Player = 0, Slot = 0, UnitDef = -1 });
            m.Tick();
            Assert.AreEqual(-1, Slots(m)[0]);
            Assert.AreEqual(0, Placed(m, "deputy"), "the fusion is lost: three spare 1-stars");
            m.Enqueue(new SetBoardSlot { Player = 0, Slot = 0, UnitDef = dep });
            m.Tick();
            Assert.AreEqual(dep, Slots(m)[0]);
            Assert.AreEqual(1, Star(m, 0));
            Assert.AreEqual(1, Placed(m, "deputy"));

            m.Enqueue(new SetBoardSlot { Player = 0, Slot = 1, UnitDef = dep });
            m.Enqueue(new SetBoardSlot { Player = 0, Slot = 2, UnitDef = dep });
            m.Tick();
            Fuse(m, 0);
            Assert.AreEqual(0, Tech(m).ForgeSlot);
            m.Enqueue(new SetBoardSlot { Player = 0, Slot = 0, UnitDef = -1 });
            m.Tick();
            Assert.AreEqual(dep, Slots(m)[0], "a forging slot refuses -1");
            Assert.AreEqual(2, Star(m, 0));

            int rider = U(m, "rider");
            int riderSlot = System.Array.IndexOf(Slots(m), rider);
            Assert.GreaterOrEqual(riderSlot, 0, "a rider is on the board");
            m.Enqueue(new SetBoardSlot { Player = 0, Slot = riderSlot, UnitDef = -1 });
            m.Enqueue(new SetBoardSlot { Player = 0, Slot = 0, UnitDef = rider });
            m.Tick();
            Assert.AreEqual(dep, Slots(m)[0], "a forging slot refuses a unit");
            Assert.AreEqual(2, Star(m, 0));
            Assert.AreEqual(0, Tech(m).ForgeSlot);
            m.Enqueue(new SetBoardSlot { Player = 0, Slot = 17, UnitDef = rider });
            m.Tick();
            Assert.AreEqual(rider, Slots(m)[17], "the spare rider token goes elsewhere");
        }

        [Test]
        public void AFusedCreepTakesItsSlotsLane()
        {
            var m = NewMatch(MapLayout.Badlands);
            Place(m, "sheriff");
            m.Tick();
            Lay(m, (4, "deputy", 2));
            m.Tick();
            Assert.AreEqual(2, Lanes.OfSlot(m.Defs, m.State.Map, 4));
            var units = Wave(m);
            Assert.AreEqual(1, units.Count);
            Assert.AreEqual(2, units[0].Star);
            Assert.AreEqual(4, units[0].Slot);
            Assert.AreEqual(2, units[0].Lane);
        }

        [Test]
        public void FusionIsInTheChecksum()
        {
            var m = ThreeDeputies(out _, out _);
            var units = Wave(m);
            ulong before = m.Checksum();
            Tech(m).Stars[0] = 2;
            Assert.AreNotEqual(before, m.Checksum(), "a star");
            Tech(m).Stars[0] = 1;
            Assert.AreEqual(before, m.Checksum());

            Tech(m).ForgeTicks = 5;
            Assert.AreNotEqual(before, m.Checksum(), "the forge ticks");
            Tech(m).ForgeTicks = 0;

            units[0].Star = 2;
            Assert.AreNotEqual(before, m.Checksum(), "a unit's star");
            units[0].Star = 1;
            Assert.AreEqual(before, m.Checksum());
        }
    }
}
