using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Units walk off in the tick they spawn (MovementSystem runs after WaveSystem), so tests about where they appear
    // zero every unit's speed. Nothing fights yet: CombatSystem only clears the dead.
    public class WaveTests
    {
        const int Wave = 450; // rules.waveIntervalTicks in the shipped defs

        static void Parked(GameDefs d) { foreach (var u in d.units) u.speed = 0; }

        static Match NewMatchWith(System.Action<GameDefs> tweak)
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.creepPercent = 100; // these tests are about traits and modifiers on the def's own numbers
            if (tweak != null) tweak(defs);
            var m = new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.ThreeLanes, 1), Seed = 1 }, defs);
            TestWorld.NoHeroes(m);
            return m;
        }

        // Direct test write: a finished building for the player on free ground, found fresh each call.
        static Building Military(Match m, string id, int player = 0)
        {
            var o = TestWorld.Spot(m, player, Terrain.Grass);
            return TestWorld.CompleteBuilding(m, player, id, o.X, o.Y);
        }

        static int UnitDef(Match m, string id) { return DefIndex.Unit(m.Defs, id); }

        static void SetSlot(Match m, int slot, string unit, int player = 0)
        {
            m.Enqueue(new SetBoardSlot { Player = player, Slot = slot, UnitDef = unit == null ? -1 : UnitDef(m, unit) });
        }

        // One sheriff and deputies in slots 0..2.
        static Match ThreeDeputies(System.Action<GameDefs> tweak = null)
        {
            var m = NewMatchWith(tweak);
            Military(m, "sheriff");
            for (int i = 0; i < 3; i++) SetSlot(m, i, "deputy");
            return m;
        }

        static List<Unit> UnitsOf(Match m, int player)
        {
            var list = new List<Unit>();
            foreach (var u in m.State.Units) if (u.Owner == player) list.Add(u);
            return list;
        }

        static TilePos TileOf(Unit u) { return new TilePos(u.Pos.X / Geo.Tile, u.Pos.Y / Geo.Tile); }

        [Test] public void CreepsFieldAtCreepPercent()
        {
            var full = ThreeDeputies();
            TestWorld.Run(full, Wave);
            var scaled = ThreeDeputies(d => d.rules.creepPercent = 60);
            TestWorld.Run(scaled, Wave);
            var before = UnitsOf(full, 0);
            var after = UnitsOf(scaled, 0);
            Assert.AreEqual(3, before.Count);
            Assert.AreEqual(3, after.Count);
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(before[i].MaxHp * 60 / 100, after[i].MaxHp);
                Assert.AreEqual(after[i].MaxHp, after[i].Hp);
                Assert.AreEqual(before[i].Damage * 60 / 100, after[i].Damage);
            }
            var shipped = TestWorld.NewMatch();
            Assert.AreEqual(60, shipped.Defs.rules.creepPercent);
        }

        [Test] public void WaveSpawnsOneUnitPerActiveSlot()
        {
            var m = ThreeDeputies();
            TestWorld.Run(m, Wave - 1);
            Assert.AreEqual(0, m.State.Units.Count, "not before the countdown runs out");
            m.Tick();
            var units = UnitsOf(m, 0);
            Assert.AreEqual(3, units.Count);
            Assert.AreEqual(3, m.State.Units.Count, "player 1 has an empty board");
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(i, units[i].Slot, "spawned in slot order");
                Assert.AreEqual(UnitDef(m, "deputy"), units[i].Def);
                Assert.AreEqual(units[i].MaxHp, units[i].Hp);
                Assert.AreEqual(units[i].Id, m.State.Players[0].SlotUnitId[i]);
            }
            Assert.AreEqual(Wave, m.State.Players[0].WaveCountdown, "countdown resets");
        }

        [Test] public void InactiveSlotSpawnsNothing()
        {
            var m = NewMatchWith(null);
            Military(m, "sheriff");
            Military(m, "sheriff");
            for (int i = 0; i < 4; i++) SetSlot(m, i, "deputy");
            m.State.Players[0].Population = 3; // slot 3 inactive; growth needs 600 ticks per person, so it stays 3
            TestWorld.Run(m, Wave);
            Assert.AreEqual(3, UnitsOf(m, 0).Count);
            Assert.AreEqual(0, m.State.Players[0].SlotUnitId[3]);
        }

        [Test] public void SpawnCostsFoodAndGold()
        {
            var m = ThreeDeputies(d => d.rules.foodPerPersonPerMinute = 0); // nothing else moves food or gold
            var p = m.State.Players[0];
            int food0 = p.Food, gold0 = p.Gold;
            TestWorld.Run(m, Wave - 1);
            Assert.AreEqual(food0, p.Food, "flows are zeroed");
            Assert.AreEqual(gold0, p.Gold, "flows are zeroed");
            m.Tick();
            var deputy = m.Defs.units[UnitDef(m, "deputy")];
            Assert.AreEqual(3 * deputy.costFood * 1000, food0 - p.Food); // three deputies
            Assert.AreEqual(3 * deputy.costGold * 1000, gold0 - p.Gold);
        }

        [Test] public void CannotPaySlotStaysEmpty()
        {
            var m = ThreeDeputies(d => d.rules.foodPerPersonPerMinute = 0);
            TestWorld.Give(m, 0, 200, 250, 0);
            TestWorld.Run(m, Wave);
            Assert.AreEqual(0, m.State.Units.Count);
            Assert.AreEqual(200_000, m.State.Players[0].Food, "nothing is paid for a unit that is not spawned");
            for (int i = 0; i < 3; i++) Assert.AreEqual(0, m.State.Players[0].SlotUnitId[i]);

            TestWorld.Give(m, 0, 200, 250, 100); // gold arrives: the next wave fills the slots
            TestWorld.Run(m, Wave);
            Assert.AreEqual(3, UnitsOf(m, 0).Count);
        }

        [Test] public void LaterSlotIsStillTriedAfterOneCannotBePaid()
        {
            var m = NewMatchWith(null);
            Military(m, "range");
            Military(m, "sheriff");
            SetSlot(m, 0, "gunslinger");
            SetSlot(m, 1, "deputy");
            int deputyGold = m.Defs.units[UnitDef(m, "deputy")].costGold;
            Assert.Less(deputyGold, m.Defs.units[UnitDef(m, "gunslinger")].costGold, "the test needs a dearer gunslinger");
            TestWorld.Give(m, 0, 200, 250, deputyGold); // enough for the deputy, not the gunslinger
            TestWorld.Run(m, Wave);
            var units = UnitsOf(m, 0);
            Assert.AreEqual(1, units.Count);
            Assert.AreEqual(1, units[0].Slot);
            Assert.AreEqual(UnitDef(m, "deputy"), units[0].Def);
        }

        [Test] public void LivingUnitIsNotDuplicated()
        {
            var m = ThreeDeputies();
            TestWorld.Run(m, Wave);
            var first = new List<int>();
            foreach (var u in m.State.Units) first.Add(u.Id);
            int gold = m.State.Players[0].Gold;

            TestWorld.Run(m, Wave); // second wave, all three still alive
            Assert.AreEqual(3, m.State.Units.Count);
            for (int i = 0; i < 3; i++) Assert.AreEqual(first[i], m.State.Units[i].Id);
            Assert.AreEqual(gold, m.State.Players[0].Gold, "a skipped slot costs nothing");
        }

        [Test] public void DeadUnitIsReplacedNextWave()
        {
            var m = ThreeDeputies();
            TestWorld.Run(m, Wave);
            var dead = m.State.Units[1];
            dead.Hp = 0; // direct test write: killed
            m.Tick();
            Assert.AreEqual(2, m.State.Units.Count, "the dead unit is removed");
            Assert.AreEqual(0, m.State.Players[0].SlotUnitId[dead.Slot]);

            TestWorld.Run(m, Wave - 1); // to the next wave
            Assert.AreEqual(3, m.State.Units.Count);
            int replacement = m.State.Players[0].SlotUnitId[dead.Slot];
            Assert.AreNotEqual(0, replacement);
            Assert.AreNotEqual(dead.Id, replacement);
        }

        // The cleared slot's soldier is still on the field, so its person stays enlisted (BoardTests covers why).
        [Test] public void ClearingASlotKeepsItsUnit()
        {
            var m = ThreeDeputies();
            TestWorld.Run(m, Wave);
            SetSlot(m, 0, null);
            m.Tick();
            Assert.AreEqual(3, m.State.Units.Count);
            Assert.AreEqual(3, m.State.Players[0].Enlisted);
        }

        // The smithy's bonus belongs to the building beside it, not to whichever unlocker comes first in the list.
        [Test] public void SmithyBonusAppliesThroughAnyUnlocker()
        {
            var m = NewMatchWith(null);
            var first = Military(m, "sheriff");
            var second = Military(m, "sheriff");
            var at = new TilePos(second.Origin.X + 2, second.Origin.Y);
            for (int dy = 0; dy < 2; dy++)
                for (int dx = 0; dx < 2; dx++)
                    Assert.AreEqual(0, m.State.Occupancy.BuildingAt(new TilePos(at.X + dx, at.Y + dy)), "the smithy's ground is free");
            TestWorld.CompleteBuilding(m, 0, "smithy", at.X, at.Y);
            Assert.AreEqual(0, Modifiers.Percent(m.State, m.Defs, first, Stat.UnitDamage), "no smithy beside the first sheriff");
            Assert.AreEqual(20, Modifiers.Percent(m.State, m.Defs, second, Stat.UnitDamage), "the smithy is beside the second");

            SetSlot(m, 0, "deputy");
            TestWorld.Run(m, Wave);
            Assert.AreEqual(1, m.State.Units.Count);
            Assert.AreEqual(10 * 120 / 100, m.State.Units[0].Damage);
        }

        // A Tesla Workshop out of power trains nothing, so its smithy gives nothing either. Here the unpowered one comes
        // first in the building list and has the smithy; the powered one, which supplies the tokens, has none.
        [Test] public void UnpoweredUnlockerGivesNoSmithyBonus()
        {
            var m = NewMatchWith(null);
            var s = m.State;
            var hotAt = TestWorld.Spot(m, 0, Terrain.Grass);
            var generatorAt = new TilePos(hotAt.X + 2, hotAt.Y);
            int radius = m.Defs.buildings[TestWorld.Def(m, "generator")].powerRadius;
            var coldAt = FarFreeRow(m, generatorAt, radius);
            var cold = TestWorld.CompleteBuilding(m, 0, "teslaworkshop", coldAt.X, coldAt.Y);
            TestWorld.CompleteBuilding(m, 0, "smithy", coldAt.X + 2, coldAt.Y);
            var hot = TestWorld.CompleteBuilding(m, 0, "teslaworkshop", hotAt.X, hotAt.Y);
            TestWorld.CompleteBuilding(m, 0, "generator", generatorAt.X, generatorAt.Y);
            TestWorld.Run(m, 2);
            Assert.IsTrue(hot.Powered, "the workshop beside the generator is powered");
            Assert.IsFalse(cold.Powered, "the workshop with the smithy is not");
            Assert.AreEqual(20, Modifiers.Percent(s, m.Defs, cold, Stat.UnitDamage), "the smithy is beside the cold workshop");

            SetSlot(m, 0, "sparker");
            TestWorld.Run(m, Wave - 2);
            Assert.AreEqual(1, s.Units.Count);
            Assert.AreEqual(m.Defs.units[UnitDef(m, "sparker")].damage, s.Units[0].Damage);
        }

        // First origin, in row-major order, of four free tiles by two (a workshop and its smithy) more than radius
        // tiles from the 2x2 at other along some axis.
        static TilePos FarFreeRow(Match m, TilePos other, int radius)
        {
            var s = m.State;
            for (int y = 0; y < s.Map.Height - 1; y++)
                for (int x = 0; x < s.Map.Width - 3; x++)
                {
                    if (Gap(x, 4, other.X, 2) <= radius && Gap(y, 2, other.Y, 2) <= radius) continue;
                    bool free = true;
                    for (int dy = 0; dy < 2 && free; dy++)
                        for (int dx = 0; dx < 4 && free; dx++)
                            free = s.Occupancy.BuildingAt(new TilePos(x + dx, y + dy)) == 0;
                    if (free) return new TilePos(x, y);
                }
            throw new System.InvalidOperationException("no free 4x2 far enough away");
        }

        // Whole tiles between two spans [a, a + aSize) and [b, b + bSize) on one axis; 0 when they touch or overlap.
        static int Gap(int a, int aSize, int b, int bSize)
        {
            int gap = b - (a + aSize);
            int other = a - (b + bSize);
            if (other > gap) gap = other;
            return gap > 0 ? gap : 0;
        }

        // Own buildings are impassable, so 1x1 watchtowers on every free tile of the 3x3 around centre (and on centre
        // itself when asked) shut it off from the rest of the map.
        static void WallIn(Match m, TilePos centre, bool coverCentre)
        {
            for (int y = centre.Y - 1; y <= centre.Y + 1; y++)
                for (int x = centre.X - 1; x <= centre.X + 1; x++)
                {
                    if (x == centre.X && y == centre.Y && !coverCentre) continue;
                    if (!m.State.Map.InBounds(x, y) || m.State.Occupancy.BuildingAt(new TilePos(x, y)) != 0) continue;
                    TestWorld.CompleteBuilding(m, 0, "watchtower", x, y);
                }
        }

        [Test] public void SealedPocketIsSkippedForATileWithARoute()
        {
            var m = NewMatchWith(Parked);
            Military(m, "sheriff");
            SetSlot(m, 0, "deputy");
            var ideal = WaveSystem.SpawnTile(m.State, m.Defs, 0, 0);
            Assert.AreEqual(0, m.State.Occupancy.BuildingAt(ideal), "the slot's own tile is open");
            WallIn(m, ideal, false);
            TestWorld.Run(m, Wave);

            var units = UnitsOf(m, 0);
            Assert.AreEqual(1, units.Count);
            var tile = TileOf(units[0]);
            Assert.AreNotEqual(ideal, tile, "not inside the pocket");
            var field = FlowField.Get(m.State, m.Defs, 0, m.State.Players[0].TargetId);
            Assert.AreNotEqual(FlowField.Unreachable, field.Cost(tile), "the unit has a route to its target");
        }

        [Test] public void NoTileWithARouteSkipsTheSpawnAndCostsNothing()
        {
            var m = NewMatchWith(d => { Parked(d); d.rules.foodPerPersonPerMinute = 0; });
            Military(m, "sheriff");
            SetSlot(m, 0, "deputy");
            // Aim at capture point 0 and cover it and its ring with towers: no open tile anywhere leads there.
            m.Enqueue(new SetTarget { Player = 0, TargetId = 0 });
            var point = m.State.Points[0].Pos;
            Assert.AreEqual(0, m.State.Occupancy.BuildingAt(point), "the point is open ground");
            WallIn(m, point, true);
            var p = m.State.Players[0];
            int food = p.Food, gold = p.Gold;
            TestWorld.Run(m, Wave);
            Assert.AreEqual(0, UnitsOf(m, 0).Count, "nothing spawns");
            Assert.AreEqual(0, p.SlotUnitId[0]);
            Assert.AreEqual(food, p.Food, "no food is paid");
            Assert.AreEqual(gold, p.Gold, "no gold is paid");
        }

        [Test] public void NoBonusesGiveBaseStats()
        {
            var m = NewMatchWith(null);
            Military(m, "sheriff");
            SetSlot(m, 0, "deputy");
            TestWorld.Run(m, Wave);
            var u = m.State.Units[0];
            Assert.AreEqual(160, u.MaxHp);
            Assert.AreEqual(160, u.Hp);
            Assert.AreEqual(10, u.Damage);
            Assert.AreEqual(10, u.CooldownTicks);
        }

        [Test] public void TraitAndSmithyBonusesApplyAtSpawn()
        {
            var m = NewMatchWith(null);
            var sheriff = Military(m, "sheriff");
            TestWorld.CompleteBuilding(m, 0, "smithy", sheriff.Origin.X + 2, sheriff.Origin.Y); // adjacent
            SetSlot(m, 0, "deputy");
            SetSlot(m, 1, "deputy"); // 2 lawmen: Hp +15
            TestWorld.Run(m, Wave);
            foreach (var u in m.State.Units)
            {
                Assert.AreEqual(160 * 115 / 100, u.MaxHp);
                Assert.AreEqual(u.MaxHp, u.Hp);
                Assert.AreEqual(10 * 120 / 100, u.Damage);
                Assert.AreEqual(10, u.CooldownTicks, "no AttackSpeed trait");
            }
            Assert.AreEqual(2, m.State.Units.Count);
        }

        // Spec success criterion: a board synergy wins a fight you can see. Four deputies fielded from a board (four
        // lawmen: the trait's top threshold) meet four deputies with base stats on open ground; the board's side wins.
        // The control arm runs the same fight with the lawman bonus set to zero: then the board's side does not win.
        [Test] public void TraitBonusWinsAnEvenFight()
        {
            int mine, theirs;
            EvenFight(null, out mine, out theirs, true);
            Assert.AreEqual(0, theirs, "the side without the bonus is wiped out");
            Assert.Greater(mine, 0, "the side with the bonus has survivors");

            EvenFight(d => { var t = d.traits[DefIndex.Trait(d, "lawman")]; for (int i = 0; i < t.percents.Count; i++) t.percents[i] = 0; },
                out mine, out theirs, false);
            Assert.IsFalse(theirs == 0 && mine > 0, "without the bonus the board's side does not win (" + mine + " vs " + theirs + ")");
        }

        static void EvenFight(System.Action<GameDefs> tweak, out int mineLeft, out int theirsLeft, bool expectBonus)
        {
            var m = NewMatchWith(tweak);
            Military(m, "sheriff");
            Military(m, "sheriff");
            for (int i = 0; i < 4; i++) SetSlot(m, i, "deputy");
            TestWorld.Run(m, Wave);
            var mine = UnitsOf(m, 0);
            Assert.AreEqual(4, mine.Count);
            int baseHp = m.Defs.units[UnitDef(m, "deputy")].hp;
            if (expectBonus) Assert.Greater(mine[0].MaxHp, baseHp, "the lawman bonus applied");
            else Assert.AreEqual(baseHp, mine[0].MaxHp, "no lawman bonus");

            // Empty the board so no later wave reinforces either side (the fielded units stay).
            for (int i = 0; i < 4; i++) SetSlot(m, i, null);
            // Direct test writes: both lines on open ground in the middle of the map, four tiles apart.
            var theirs = new List<Unit>();
            for (int i = 0; i < 4; i++)
            {
                mine[i].Pos = Geo.TileCenter(new TilePos(44 + i, 40));
                theirs.Add(TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(44 + i, 44)));
            }
            for (int t = 0; t < 1200 && Living(mine) > 0 && Living(theirs) > 0; t++) m.Tick();
            mineLeft = Living(mine);
            theirsLeft = Living(theirs);
        }

        static int Living(List<Unit> units)
        {
            int n = 0;
            foreach (var u in units) if (u.Hp > 0) n++;
            return n;
        }

        [Test] public void MaverickShortensCooldown()
        {
            var m = NewMatchWith(null);
            Military(m, "stable");
            SetSlot(m, 0, "rider");
            SetSlot(m, 1, "rider"); // 2 mavericks: AttackSpeed +15
            TestWorld.Run(m, Wave);
            Assert.AreEqual(2, m.State.Units.Count);
            foreach (var u in m.State.Units) Assert.AreEqual(9 * 100 / 115, u.CooldownTicks);
        }

        [Test] public void CooldownNeverDropsBelowOne()
        {
            var m = NewMatchWith(d => d.traits[DefIndex.Trait(d, "maverick")].percents[0] = 10_000);
            Military(m, "stable");
            SetSlot(m, 0, "rider");
            SetSlot(m, 1, "rider");
            TestWorld.Run(m, Wave);
            foreach (var u in m.State.Units) Assert.AreEqual(1, u.CooldownTicks);
        }

        [Test] public void FrontRowSpawnsNearerTheEnemy()
        {
            var m = NewMatchWith(Parked);
            Military(m, "sheriff", 0);
            Military(m, "sheriff", 1);
            for (int player = 0; player < 2; player++)
            {
                SetSlot(m, 0, "deputy", player);  // row 0
                SetSlot(m, 12, "deputy", player); // row 2
            }
            TestWorld.Run(m, Wave);
            var centre = new Vec2i(m.State.Map.Width * Geo.Tile / 2, m.State.Map.Height * Geo.Tile / 2);
            for (int player = 0; player < 2; player++)
            {
                var units = UnitsOf(m, player);
                Assert.AreEqual(2, units.Count);
                Assert.AreEqual(0, units[0].Slot);
                Assert.AreEqual(12, units[1].Slot);
                Assert.Less(Geo.DistSq(units[0].Pos, centre), Geo.DistSq(units[1].Pos, centre), "player " + player);
            }
        }

        [Test] public void UnitsSpawnOnTheirSlotTileAtItsCentre()
        {
            var m = ThreeDeputies(Parked);
            TestWorld.Run(m, Wave);
            foreach (var u in m.State.Units)
            {
                var ideal = WaveSystem.SpawnTile(m.State, m.Defs, 0, u.Slot);
                Assert.AreEqual(Geo.TileCenter(ideal), u.Pos, "slot " + u.Slot);
            }
        }

        [Test] public void BlockedSpawnTileFallsBackToAFreeDistinctTile()
        {
            var m = ThreeDeputies(Parked);
            var blocked = WaveSystem.SpawnTile(m.State, m.Defs, 0, 0);
            TestWorld.CompleteBuilding(m, 0, "watchtower", blocked.X, blocked.Y); // 1x1 on slot 0's tile
            TestWorld.Run(m, Wave);
            Assert.AreEqual(3, m.State.Units.Count);
            var seen = new List<TilePos>();
            foreach (var u in m.State.Units)
            {
                var t = TileOf(u);
                Assert.AreEqual(Geo.TileCenter(t), u.Pos, "on a tile centre");
                Assert.AreEqual(0, m.State.Occupancy.BuildingAt(t), "slot " + u.Slot + " on a building");
                Assert.IsFalse(seen.Contains(t), "slot " + u.Slot + " shares a tile");
                seen.Add(t);
            }
            var fallback = TileOf(m.State.Units[0]);
            Assert.LessOrEqual(System.Math.Abs(fallback.X - blocked.X), 1, "nearest free tile");
            Assert.LessOrEqual(System.Math.Abs(fallback.Y - blocked.Y), 1, "nearest free tile");
        }
    }
}
