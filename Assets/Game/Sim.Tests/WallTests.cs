using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Walls round: the rules a player notices. Badlands, teams of one, player 0's standard ring (BotWalls.StandardPlan)
    // stood up complete by test writes unless a test says otherwise.
    public class WallTests
    {
        static Match NewBadlands()
        {
            var m = TestWorld.NewMatch(TestWorld.LoadDefs(), MapLayout.Badlands, 1);
            m.Tick(); // the first step places the Hero Shops; the tests build after it
            return m;
        }

        // Builds the plan's pieces (and, with towers, its watchtowers) for the player, complete; skips tiles already built on.
        static void BuildRing(Match m, int player, bool gates = true, bool towers = false)
        {
            var s = m.State;
            foreach (var kv in BotWalls.StandardPlan(s, m.Defs, player))
            {
                if (s.Occupancy.BuildingAt(kv.Value) != 0) continue;
                bool gate = kv.Key == Walls.GateDef(s), wall = kv.Key == Walls.WallDef(s);
                if (!gate && !wall && !towers) continue;
                string id = gate && !gates ? "wall" : m.Defs.buildings[kv.Key].id;
                TestWorld.CompleteBuilding(m, player, id, kv.Value.X, kv.Value.Y);
            }
        }

        static TilePos GateOnLane(Match m, int player, int lane)
        {
            // The plan lists the gates first, one per lane in lane order.
            var plan = BotWalls.StandardPlan(m.State, m.Defs, player);
            return plan[lane].Value;
        }

        // Lane towers of the player go, so creeps of the other side head straight for its hall.
        static void DropLaneTowers(Match m, int player)
        {
            foreach (var b in m.State.Buildings)
                if (b.Owner == player && (m.Defs.buildings[b.Def].laneTier == 1 || m.Defs.buildings[b.Def].laneTier == 2)) b.Hp = 0;
            m.Tick();
        }

        static bool OnPiece(Match m, Unit u)
        {
            return Walls.KindAt(m.State, u.Pos.X / Geo.Tile, u.Pos.Y / Geo.Tile) != Walls.None;
        }

        [Test]
        public void TheStandardRingClosesTheTownAndOnlyBadlandsHasWalls()
        {
            var m = NewBadlands();
            Assert.IsFalse(Walls.Enclosed(m.State, m.Defs, 0), "open before");
            BuildRing(m, 0);
            Assert.IsTrue(Walls.Enclosed(m.State, m.Defs, 0), "the ring with its gates closes the town");
            Assert.IsTrue(Walls.Behind(m.State, m.Defs, 0, new Vec2i(Defence.HallCentre(m.State, m.Defs, 0).X + 2500, Defence.HallCentre(m.State, m.Defs, 0).Y)));
            Assert.IsFalse(Walls.Enclosed(m.State, m.Defs, 1));

            var one = TestWorld.NewMatch(TestWorld.LoadDefs(), MapLayout.OneLane, 1);
            Assert.IsFalse(Walls.Active(one.State));
            Assert.AreEqual(-1, DefIndex.Building(one.Defs, "wall"), "no wall piece joins the buildings off Badlands");
        }

        [Test]
        public void AGatePassesItsOwnSideAndStopsTheEnemyWhoBreaksIt()
        {
            var m = NewBadlands();
            TestWorld.NoHeroes(m);
            BuildRing(m, 0);
            DropLaneTowers(m, 0);
            var gate = GateOnLane(m, 0, 0);
            // The north trail runs up from the hall: inside is below the gate, outside above it.
            var own = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(gate.X, gate.Y - 2));
            own.Lane = 0;
            bool ownPassed = false;
            for (int t = 0; t < 100 && !ownPassed; t++) { m.Tick(); ownPassed = own.Pos.Y / Geo.Tile > gate.Y; }
            Assert.IsTrue(ownPassed, "the owner's creep walked out through its gate");
            own.Hp = 0;
            m.Tick();
            var enemy = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(gate.X, gate.Y + 4));
            enemy.Lane = 0;
            enemy.Hp = enemy.MaxHp = 100000; // outlives the gate
            int gateId = m.State.Occupancy.BuildingAt(gate);
            bool enemyBlockedByGate = false;
            for (int t = 0; t < 400; t++)
            {
                m.Tick();
                if (m.State.Occupancy.BuildingAt(gate) == gateId)
                {
                    Assert.IsFalse(OnPiece(m, enemy), "tick " + t + ": the enemy never stands on the gate");
                    Assert.Greater(enemy.Pos.Y / Geo.Tile, gate.Y - 1, "tick " + t + ": the enemy stays outside while the gate stands");
                    if (enemy.Blocker == gateId) enemyBlockedByGate = true;
                }
            }
            Assert.IsTrue(enemyBlockedByGate, "the enemy creep took the gate as its blocker");
            Building g = null;
            foreach (var b in m.State.Buildings) if (b.Id == gateId) g = b;
            Assert.IsTrue(g == null || g.Hp < m.Defs.buildings[Walls.GateDef(m.State)].hp, "the enemy creep damaged the gate");
        }

        [Test]
        public void ASealedRouteMakesAttackersBreakTheWallAndNobodyFreezes()
        {
            var m = NewBadlands();
            TestWorld.NoHeroes(m);
            BuildRing(m, 0, gates: false); // walls only, set by test write: no gate anywhere
            DropLaneTowers(m, 0);
            var gate = GateOnLane(m, 0, 0);
            var attackers = new List<Unit>();
            for (int i = 0; i < 3; i++)
            {
                var u = TestWorld.SpawnUnit(m, 1, i == 0 ? "gunslinger" : "deputy", new TilePos(gate.X - 1 + i, gate.Y + 5));
                u.Lane = 0;
                u.Hp = u.MaxHp = 100000;
                attackers.Add(u);
            }
            int version = m.State.Occupancy.Version;
            int breachTick = -1;
            var last = new Vec2i[attackers.Count];
            var still = new int[attackers.Count];
            for (int t = 0; t < 3000 && breachTick < 0; t++)
            {
                for (int i = 0; i < attackers.Count; i++) last[i] = attackers[i].Pos;
                m.Tick();
                for (int i = 0; i < attackers.Count; i++)
                {
                    var u = attackers[i];
                    Assert.IsFalse(OnPiece(m, u), "tick " + t + ": an attacker stands on a wall piece");
                    bool moved = u.Pos.X != last[i].X || u.Pos.Y != last[i].Y;
                    still[i] = moved || u.Blocker != 0 || u.TargetEntityId != 0 ? 0 : still[i] + 1;
                    Assert.Less(still[i], 60, "tick " + t + ": attacker " + i + " froze (no move, no target)");
                }
                if (m.State.Occupancy.Version != version) breachTick = m.State.Tick;
            }
            Assert.Greater(breachTick, 0, "a wall piece fell");
            Assert.IsFalse(Walls.Enclosed(m.State, m.Defs, 0), "the ring is breached");
            // In through the hole.
            bool inside = false;
            for (int t = 0; t < 600 && !inside; t++)
            {
                m.Tick();
                foreach (var u in attackers) if (Walls.Behind(m.State, m.Defs, 0, u.Pos) || Defence.InZone(m.State, m.Defs, 0, u.Pos) && u.Pos.Y / Geo.Tile < gate.Y) inside = true;
            }
            Assert.IsTrue(inside, "an attacker walked through the breach");
        }

        [Test]
        public void TheFlowFieldsRebuildOnlyWhenAPieceIsPlacedOrFalls()
        {
            var m = NewBadlands();
            TestWorld.NoHeroes(m);
            BuildRing(m, 0);
            var s = m.State;
            var field = FlowField.Get(s, m.Defs, 1, Targets.EnemyTown(s));
            int version = s.Occupancy.Version;
            Building wall = null;
            foreach (var b in s.Buildings) if (b.Def == Walls.WallDef(s)) { wall = b; break; }
            wall.Hp -= 500; // damage alone changes no route
            for (int t = 0; t < 50; t++) m.Tick();
            Assert.AreEqual(version, s.Occupancy.Version, "damage did not touch the occupancy");
            Assert.AreSame(field, FlowField.Get(s, m.Defs, 1, Targets.EnemyTown(s)));
            int before = field.Cost(new TilePos(60, 60));
            wall.Hp = 0;
            m.Tick();
            Assert.AreEqual(version + 1, s.Occupancy.Version, "the fallen piece moved the version once");
            FlowField.Get(s, m.Defs, 1, Targets.EnemyTown(s));
            Assert.LessOrEqual(field.Cost(new TilePos(60, 60)), before, "the enemy's route is no dearer with a hole in the wall");
        }

        [Test]
        public void PlacementRefusesASealedTownAndAPieceOnAUnit()
        {
            var m = NewBadlands();
            TestWorld.NoHeroes(m);
            var s = m.State;
            TestWorld.Give(m, 0, 1000, 5000, 5000);
            var plan = BotWalls.StandardPlan(s, m.Defs, 0);
            // Every ring tile a wall but the last: the last wall would seal the town; a gate there is fine.
            TilePos lastTile = default;
            for (int i = 0; i < plan.Count; i++)
            {
                if (plan[i].Key != Walls.GateDef(s) && plan[i].Key != Walls.WallDef(s)) continue;
                lastTile = plan[i].Value;
            }
            foreach (var kv in plan)
            {
                if (kv.Key != Walls.GateDef(s) && kv.Key != Walls.WallDef(s)) continue;
                if (kv.Value.X == lastTile.X && kv.Value.Y == lastTile.Y) continue;
                if (s.Occupancy.BuildingAt(kv.Value) == 0) TestWorld.CompleteBuilding(m, 0, "wall", kv.Value.X, kv.Value.Y);
            }
            // The builder stands beside the hall, inside.
            Assert.AreEqual(PlacementResult.BlocksTownHall, Placement.Validate(s, m.Defs, 0, Walls.WallDef(s), lastTile));
            // Soak round two: nothing else stops the gate, so the one reason left is that pieces come only with the Town Wall.
            Assert.AreEqual(PlacementResult.TownWallOnly, Placement.Validate(s, m.Defs, 0, Walls.GateDef(s), lastTile));
            var u = TestWorld.SpawnUnit(m, 1, "deputy", lastTile);
            Assert.AreEqual(PlacementResult.UnitInTheWay, Placement.Validate(s, m.Defs, 0, Walls.GateDef(s), lastTile));
            u.Hp = 0;
            m.Tick();
            Assert.IsTrue(Walls.WouldClose(s, m.Defs, 0, lastTile), "the preview says the gate closes the ring");
        }

        [Test]
        public void CoverAndTheWatchtowerBonusApplyOnlyInTheirPositions()
        {
            var m = NewBadlands();
            TestWorld.NoHeroes(m);
            var s = m.State;
            var d = m.Defs;
            BuildRing(m, 0);
            var gate = GateOnLane(m, 0, 0);
            var inside = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(gate.X, gate.Y - 1));
            var outside = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(gate.X, gate.Y + 3));
            var shooter = TestWorld.SpawnUnit(m, 1, "gunslinger", new TilePos(gate.X + 1, gate.Y + 2));
            var brawler = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(gate.X + 1, gate.Y + 1));
            var gun = d.units[shooter.Def];
            var fist = d.units[brawler.Def];
            int pct = d.walls.coverDamagePercent;
            Assert.AreEqual(100 * pct / 100, Walls.Cover(s, d, shooter, gun, inside, 100), "ranged fire from outside at a defender inside");
            Assert.AreEqual(100, Walls.Cover(s, d, shooter, gun, outside, 100), "no cover outside the ring");
            Assert.AreEqual(100, Walls.Cover(s, d, brawler, fist, inside, 100), "melee is not reduced");

            // A watchtower beside its wall gains range; one two tiles in does not.
            var near = TestWorld.CompleteBuilding(m, 0, "watchtower", gate.X - 2, gate.Y - 1);
            var far = TestWorld.CompleteBuilding(m, 0, "watchtower", gate.X - 2, gate.Y - 3);
            Assert.AreEqual(d.walls.towerRangeBonus, Walls.TowerRangeBonus(s, d, near));
            Assert.AreEqual(0, Walls.TowerRangeBonus(s, d, far));

            // A breach ends the cover.
            foreach (var b in s.Buildings) if (b.Def == Walls.WallDef(s)) { b.Hp = 0; break; }
            m.Tick();
            Assert.AreEqual(100, Walls.Cover(s, d, shooter, gun, inside, 100), "an open ring gives no cover");
        }

        [Test]
        public void ADefendingRangedHeroHoldsBehindItsWall()
        {
            var m = NewBadlands();
            var s = m.State;
            var d = m.Defs;
            // Player 1's hero is gone; player 0's (the Marshal, range 4) guards home.
            foreach (var h in s.Heroes) if (h.Owner == 1) { s.Units.RemoveAll(u => u.Id == h.UnitId); h.UnitId = 0; h.Mode = HeroMode.Dead; h.RespawnTicks = 1000000000; }
            BuildRing(m, 0);
            DropLaneTowers(m, 0);
            m.Enqueue(new SetHeroFocus { Player = 0, Hero = 0, Focus = HeroFocus.Guard });
            var gate = GateOnLane(m, 0, 0);
            var enemy = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(gate.X, gate.Y + 6));
            enemy.Lane = 0;
            enemy.Hp = enemy.MaxHp = 5000;
            var hero = HeroSystem.HeroUnit(s, s.Heroes[Teams.First(s, 0)]);
            int hurt = 0;
            for (int t = 0; t < 500; t++)
            {
                m.Tick();
                if (hero.Hp <= 0) break;
                if (t > 100) Assert.IsTrue(Walls.Behind(s, d, 0, hero.Pos), "tick " + t + ": the hero stays inside its ring");
                if (enemy.Hp < enemy.MaxHp) hurt++;
            }
            Assert.Greater(hurt, 0, "the hero shot the attacker over the wall");
        }

        [Test]
        public void AWalledBotMatchIsDeterministicAndASaveReplaysIt()
        {
            var defs = TestWorld.LoadDefs();
            // Loop-shop round: seed 5, as on seed 2 a hall now falls before either town walls up. Splitwater: the Badlands are laid out for the core game since 25 December.
            var live = new MatchSession(MapLayout.Splitwater, 5, 5, 0, defs);
            live.BotPlaysHuman = true;
            // Town-wall round: a bot buys its Town Wall (FortSystem); run until one has stood up its ring.
            int steps = 0;
            while (Pieces(live.Match, 0) + Pieces(live.Match, 1) < 20) { live.Step(); steps++; Assert.Less(steps, 20000, "a bot walls its town"); }
            for (int i = 0; i < 600; i++) { live.Step(); steps++; }

            var loaded = Replay.Run(SaveFile.Parse(SaveFile.From(live).Write()), defs, out var error);
            Assert.IsNull(error, error);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());

            var again = new MatchSession(MapLayout.Splitwater, 5, 5, 0, TestWorld.LoadDefs());
            again.BotPlaysHuman = true;
            for (int i = 0; i < steps; i++) again.Step();
            Assert.AreEqual(live.Match.Checksum(), again.Match.Checksum(), "same seed, same match");
        }

        [Test]
        public void ABotBuysTheTownWallByItsFocusAndNeverPlacesPieces()
        {
            var m = NewBadlands();
            var s = m.State;
            var d = m.Defs;
            TestWorld.Give(m, 0, 2000, 2000, 2000);
            var output = new List<Command>();
            var defensive = new BotWalls { Mode = BotWallMode.Default, Focus = d.fort.botFocus, Roll = 99 };
            s.Tick = d.fort.botWallStartTicks - 10;
            defensive.Think(0, m, output);
            Assert.AreEqual(0, output.Count, "not before fort.botWallStartTicks");
            s.Tick = d.fort.botWallStartTicks;
            defensive.Think(0, m, output);
            Assert.IsTrue(output.Exists(c => c is BuyTownWall), "the Defensive town buys its wall at any tier");

            output.Clear();
            var generic = new BotWalls { Mode = BotWallMode.Default, Roll = 99 };
            generic.Think(0, m, output);
            Assert.AreEqual(0, output.Count, "a town that rolled high never walls");
            var lucky = new BotWalls { Mode = BotWallMode.Default, Roll = 0 };
            lucky.Think(0, m, output);
            Assert.AreEqual(0, output.Count, "the others wait for fort.botOtherTier");
            s.Tech.Players[0].HallTier = d.fort.botOtherTier;
            lucky.Think(0, m, output);
            Assert.IsTrue(output.Exists(c => c is BuyTownWall));
            Assert.IsFalse(output.Exists(c => c is PlaceBuilding), "no piece-by-piece walls");

            // Bought: the Defensive town upgrades to fort.botFocusLevel once its hall allows.
            m.Enqueue(new BuyTownWall { Player = 0 });
            m.Tick();
            output.Clear();
            s.Tech.Players[0].HallTier = 3;
            TestWorld.Give(m, 0, 2000, 2000, 2000);
            defensive.Think(0, m, output);
            Assert.IsTrue(output.Exists(c => c is UpgradeTownWall));
            output.Clear();
            lucky.Think(0, m, output);
            Assert.IsFalse(output.Exists(c => c is UpgradeTownWall), "the others keep a palisade");
        }

        static int Pieces(Match m, int player)
        {
            int n = 0;
            foreach (var b in m.State.Buildings) if (b.Owner == player && Walls.IsPieceDef(m.State, b.Def)) n++;
            return n;
        }
    }
}
