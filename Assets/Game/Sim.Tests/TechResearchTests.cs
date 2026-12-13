using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Research (stream C, task 2): bought at a building, paid up front, done after a number of ticks while the
    // building is complete and staffed. It raises creep hp, damage, range and speed, and lane tower hp, for the
    // creeps already on the field too. With nothing bought every number is what it was before.
    public class TechResearchTests
    {
        static Match NewMatch(GameDefs defs = null, bool heroes = false)
        {
            var m = defs == null ? TestWorld.NewMatch(1, MapLayout.OneLane) : TestWorld.NewMatch(defs, MapLayout.OneLane, 1);
            if (!heroes) TestWorld.NoHeroes(m);
            for (int p = 0; p < 2; p++)
            {
                m.State.Players[p].Population = 30; // direct test write: people to work and to enlist
                m.State.Players[p].PopulationCap = 40;
                m.State.Players[p].WaveCountdown = 1000000; // direct test write: waves only when a test calls Wave
                TestWorld.Give(m, p, 1000, 1000, 1000);
            }
            return m;
        }

        // Direct test write: a finished building on free grass in the player's zone, with an empty tile all round, so
        // no two test buildings touch (a smithy next to a military building would add its UnitDamage synergy).
        static Building Place(Match m, string id, int player = 0)
        {
            var s = m.State;
            var def = m.Defs.buildings[DefIndex.Building(m.Defs, id)];
            for (int y = 1; y + def.height < s.Map.Height; y++)
                for (int x = 1; x + def.width < s.Map.Width; x++)
                    if (Fits(m, player, def, x, y)) return TestWorld.CompleteBuilding(m, player, id, x, y);
            throw new System.InvalidOperationException("no room for " + id);
        }

        // Direct test write: as Place, but within a few tiles of `near` (a generator within its powerRadius).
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

        static int R(Match m, string id)
        {
            int i = TownTech.ResearchIndex(m.Defs, id);
            Assert.GreaterOrEqual(i, 0, "research '" + id + "' is defined");
            return i;
        }

        static TechPlayer Tech(Match m, int player) { return m.State.Tech.Players[player]; }

        static void Research(Match m, Building at, string id, int player = 0)
        {
            m.Enqueue(new StartResearch { Player = player, BuildingId = at.Id, Research = R(m, id) });
        }

        // Clears every board slot holding this unit but the first, so one creep spawns with no trait bonus.
        static void Lone(Match m, int player, string unitId)
        {
            int u = DefIndex.Unit(m.Defs, unitId);
            var slots = m.State.Players[player].BoardSlots;
            bool first = true;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] != u) continue;
                if (first) { first = false; continue; }
                m.Enqueue(new SetBoardSlot { Player = player, Slot = i, UnitDef = -1 });
            }
            Assert.IsFalse(first, "the player has a " + unitId + " on the board");
            m.Tick();
        }

        // Direct test write: the next tick fields the player's wave. Returns the units it spawned.
        static List<Unit> Wave(Match m, int player)
        {
            int before = m.State.NextEntityId;
            m.State.Players[player].WaveCountdown = 1;
            m.Tick();
            m.State.Players[player].WaveCountdown = 1000000;
            return m.State.Units.FindAll(u => u.Owner == player && !u.IsHero && u.Id >= before);
        }

        static void AssertUnchanged(Match m, int player, int wood, int gold, string why)
        {
            Assert.AreEqual(wood * 1000, m.State.Players[player].Wood, why + ": wood unchanged");
            Assert.AreEqual(gold * 1000, m.State.Players[player].Gold, why + ": gold unchanged");
        }

        [Test]
        public void ResearchIsPaidUpFrontAndTakesTime()
        {
            var m = NewMatch();
            var smithy = Place(m, "smithy");
            m.Tick();
            Assert.AreEqual(2, smithy.Workers);
            int w1 = R(m, "weapons1");
            Assert.IsFalse(TownTech.Done(m.State, 0, w1));
            int wood = m.State.Players[0].Wood, gold = m.State.Players[0].Gold;
            Research(m, smithy, "weapons1");
            m.Tick();
            Assert.AreEqual(60000, wood - m.State.Players[0].Wood);
            Assert.AreEqual(80000, gold - m.State.Players[0].Gold);
            var e = TownTech.Entry(m.State, smithy.Id);
            Assert.AreEqual(TechJob.Research, e.Job);
            Assert.AreEqual(w1, e.JobWhat);
            Assert.AreEqual(300, e.JobTotal);
            TestWorld.Run(m, 298);
            Assert.IsFalse(TownTech.Done(m.State, 0, w1), "299 ticks: not yet");
            m.Tick();
            Assert.IsTrue(TownTech.Done(m.State, 0, w1), "300 ticks: done");
            Assert.AreEqual(TechJob.None, e.Job);
            Assert.IsFalse(TownTech.Done(m.State, 1, w1), "the other town has not researched it");
        }

        [Test]
        public void ResearchRefusals()
        {
            Match Town(out Building smithy)
            {
                var m = NewMatch();
                smithy = Place(m, "smithy");
                m.Tick();
                TestWorld.Give(m, 0, 1000, 1000, 1000);
                return m;
            }

            void Refused(Match m, int buildingId, int research, TechResult expected, int wood = 1000, int gold = 1000)
            {
                Assert.AreEqual(expected, TownTech.CheckResearch(m.State, m.Defs, 0, buildingId, research), expected.ToString());
                m.Enqueue(new StartResearch { Player = 0, BuildingId = buildingId, Research = research });
                m.Tick();
                AssertUnchanged(m, 0, wood, gold, expected.ToString());
            }

            var a = Town(out var sa);
            Refused(a, sa.Id, -1, TechResult.Unknown);
            Refused(a, sa.Id, a.Defs.tech.research.Count, TechResult.Unknown);
            Refused(a, 9999, R(a, "weapons1"), TechResult.Unknown);

            var b = Town(out _);
            var theirs = Place(b, "smithy", 1);
            Refused(b, theirs.Id, R(b, "weapons1"), TechResult.NotOwned);

            var c = Town(out var site);
            site.Complete = false; // direct test write: still a site
            site.BuildProgress = 0;
            Refused(c, site.Id, R(c, "weapons1"), TechResult.Unfinished);

            var d = Town(out _);
            var sheriff = Place(d, "sheriff");
            d.Tick();
            TestWorld.Give(d, 0, 1000, 1000, 1000);
            Refused(d, sheriff.Id, R(d, "weapons1"), TechResult.WrongBuilding);

            var e = Town(out var se);
            Tech(e, 0).Done[R(e, "weapons1")] = true; // direct test write
            Refused(e, se.Id, R(e, "weapons1"), TechResult.AlreadyDone);

            var f = Town(out var first);
            var second = Place(f, "smithy");
            f.Tick();
            TestWorld.Give(f, 0, 1000, 1000, 1000);
            Research(f, first, "weapons1");
            f.Tick();
            AssertUnchanged(f, 0, 940, 920, "the first is paid");
            Refused(f, second.Id, R(f, "weapons1"), TechResult.InProgressElsewhere, 940, 920);

            var g = Town(out var sg);
            Tech(g, 0).HallTier = 2; // direct test write: Town
            Refused(g, sg.Id, R(g, "weapons2"), TechResult.NeedsResearch);

            var h = Town(out var sh);
            Tech(h, 0).Done[R(h, "weapons1")] = true; // direct test write
            Refused(h, sh.Id, R(h, "weapons2"), TechResult.NeedsTier);

            var i = Town(out var si);
            i.Enqueue(new SetWorkers { Player = 0, BuildingId = si.Id, Count = 0 });
            i.Tick();
            Assert.AreEqual(0, si.Workers);
            Refused(i, si.Id, R(i, "weapons1"), TechResult.NeedsStaff);

            var j = Town(out var sj);
            Tech(j, 0).HallTier = 2; // direct test write: Town
            j.Enqueue(new BuyLevel { Player = 0, BuildingId = sj.Id });
            j.Tick();
            AssertUnchanged(j, 0, 925, 940, "the level is paid");
            Refused(j, sj.Id, R(j, "weapons1"), TechResult.Busy, 925, 940);

            var k = Town(out var sk);
            TestWorld.Give(k, 0, 1000, 59, 1000);
            Refused(k, sk.Id, R(k, "weapons1"), TechResult.CannotAfford, 59);
            TestWorld.Give(k, 0, 1000, 1000, 79);
            Refused(k, sk.Id, R(k, "weapons1"), TechResult.CannotAfford, 1000, 79);
        }

        [Test]
        public void ASecondJobOnABusyBuildingIsRefused()
        {
            var m = NewMatch();
            var smithy = Place(m, "smithy");
            m.Tick();
            TestWorld.Give(m, 0, 1000, 1000, 1000);
            Research(m, smithy, "weapons1");
            Research(m, smithy, "coats1");
            m.Tick();
            AssertUnchanged(m, 0, 940, 920, "only Weapons I is paid");
            var e = TownTech.Entry(m.State, smithy.Id);
            Assert.AreEqual(TechJob.Research, e.Job);
            Assert.AreEqual(R(m, "weapons1"), e.JobWhat);
        }

        // A lone deputy fielded after `setup` runs on a staffed town with a sheriff.
        static Unit LoneDeputy(System.Action<Match> setup)
        {
            var m = NewMatch();
            Place(m, "sheriff");
            m.Tick();
            Lone(m, 0, "deputy");
            setup(m);
            var units = Wave(m, 0);
            Assert.AreEqual(1, units.Count);
            return units[0];
        }

        [Test]
        public void CoatsRaiseNewDeputies()
        {
            var plain = LoneDeputy(m => { });
            Assert.AreEqual(96, plain.MaxHp, "160 x 60%");
            Assert.AreEqual(96, plain.Hp);
            Assert.AreEqual(96, plain.PlainMaxHp);
            Assert.AreEqual(6, plain.PlainDamage, "10 x 60%");

            var coats = LoneDeputy(m => Tech(m, 0).Done[R(m, "coats1")] = true); // direct test write
            Assert.AreEqual(110, coats.MaxHp, "96 x 115%");
            Assert.AreEqual(110, coats.Hp);
            Assert.AreEqual(96, coats.PlainMaxHp);

            var both = LoneDeputy(m =>
            {
                Tech(m, 0).Done[R(m, "coats1")] = true; // direct test write
                Tech(m, 0).Done[R(m, "tinstars")] = true;
            });
            Assert.AreEqual(134, both.MaxHp, "96 x 140%");
            Assert.AreEqual(96, both.PlainMaxHp);
        }

        [Test]
        public void ResearchReachesLivingCreeps()
        {
            var m = NewMatch();
            var smithy = Place(m, "smithy");
            Place(m, "sheriff");
            Place(m, "sheriff", 1);
            m.Tick();
            Lone(m, 0, "deputy");
            Lone(m, 1, "deputy");
            Research(m, smithy, "coats1");
            m.Tick();
            TestWorld.Run(m, 289);

            var ours = Wave(m, 0)[0];
            var enemy = Wave(m, 1)[0];
            Assert.AreEqual(96, ours.MaxHp);
            Assert.AreEqual(96, enemy.MaxHp);
            ours.Hp = 50; // direct test write: wounded
            var bare = TestWorld.SpawnUnit(m, 0, "deputy", m.State.Map.TownHalls[0]);
            Assert.AreEqual(0, bare.PlainMaxHp, "a test-spawned unit has no plain stats");
            Assert.AreEqual(160, bare.MaxHp);
            TestWorld.Run(m, 7);
            Assert.IsFalse(TownTech.Done(m.State, 0, R(m, "coats1")), "299 ticks");
            Assert.AreEqual(96, ours.MaxHp);
            m.Tick();
            Assert.IsTrue(TownTech.Done(m.State, 0, R(m, "coats1")));

            Assert.AreEqual(110, ours.MaxHp);
            Assert.AreEqual(64, ours.Hp, "gains the same 14");
            Assert.AreEqual(96, ours.PlainMaxHp);
            Assert.AreEqual(96, enemy.MaxHp, "the enemy's deputy is unchanged");
            Assert.AreEqual(96, enemy.Hp);
            Assert.AreEqual(184, bare.MaxHp, "rescaled from its own 160");
            Assert.AreEqual(184, bare.Hp);
            Assert.AreEqual(160, bare.PlainMaxHp);
            Assert.AreEqual(10, bare.PlainDamage);
            Assert.AreEqual(10, bare.Damage, "no damage research");
        }

        [Test]
        public void ResearchLeavesHeroesAlone()
        {
            var m = NewMatch(null, heroes: true);
            var smithy = Place(m, "smithy");
            m.Tick();
            Research(m, smithy, "coats1");
            Research(m, smithy, "weapons1"); // refused as Busy; Coats I is enough
            m.Tick();
            TestWorld.Run(m, 298);
            var heroes = m.State.Units.FindAll(u => u.IsHero);
            Assert.AreEqual(2, heroes.Count);
            var maxHp = new int[2];
            var damage = new int[2];
            for (int i = 0; i < 2; i++) { maxHp[i] = heroes[i].MaxHp; damage[i] = heroes[i].Damage; }
            m.Tick();
            Assert.IsTrue(TownTech.Done(m.State, 0, R(m, "coats1")));
            for (int i = 0; i < 2; i++)
            {
                Assert.AreEqual(maxHp[i], heroes[i].MaxHp, "hero " + i);
                Assert.AreEqual(damage[i], heroes[i].Damage, "hero " + i);
                Assert.AreEqual(0, heroes[i].PlainMaxHp, "hero " + i);
            }
        }

        [Test]
        public void WeaponsRaiseDamage()
        {
            var m = NewMatch();
            var smithy = Place(m, "smithy");
            Place(m, "range");
            m.Tick();
            Lone(m, 0, "gunslinger");
            Research(m, smithy, "weapons1");
            m.Tick();
            TestWorld.Run(m, 289);
            var living = Wave(m, 0)[0];
            Assert.AreEqual(8, living.Damage, "14 x 60%");
            TestWorld.Run(m, 8);
            Assert.AreEqual(8, living.Damage, "299 ticks");
            m.Tick();
            Assert.AreEqual(9, living.Damage, "8 x 115%");
            Assert.AreEqual(8, living.PlainDamage);

            living.Hp = 0; // direct test write: killed, so the slot fields again
            m.Tick();
            var next = Wave(m, 0);
            Assert.AreEqual(1, next.Count);
            Assert.AreEqual(9, next[0].Damage);
            Assert.AreEqual(8, next[0].PlainDamage);
        }

        [Test]
        public void LongBarrelsLengthenGunslingerRange()
        {
            var m = NewMatch();
            var range = Place(m, "range");
            int g = DefIndex.Unit(m.Defs, "gunslinger");
            var ours = TestWorld.SpawnUnit(m, 0, "gunslinger", m.State.Map.TownHalls[0]);
            var theirs = TestWorld.SpawnUnit(m, 1, "gunslinger", m.State.Map.TownHalls[1]);
            Assert.AreSame(m.Defs.units[g], UnitStats.Of(m.State, m.Defs, ours), "nothing bought: the def itself");
            m.Tick();
            Research(m, range, "longbarrels");
            TestWorld.Run(m, 400);
            Assert.IsTrue(TownTech.Done(m.State, 0, R(m, "longbarrels")));

            Assert.AreEqual(5000, UnitStats.Of(m.State, m.Defs, ours).range);
            Assert.AreEqual(m.Defs.units[g].speed, UnitStats.Of(m.State, m.Defs, ours).speed);
            Assert.AreEqual("gunslinger", UnitStats.Of(m.State, m.Defs, ours).id, "the copy keeps the def's id");
            Assert.AreEqual(4000, UnitStats.Of(m.State, m.Defs, theirs).range);
            Assert.AreEqual(4000, m.Defs.units[g].range, "the def is untouched");
            int deputy = DefIndex.Unit(m.Defs, "deputy");
            Assert.AreSame(m.Defs.units[deputy], TownTech.UnitDefOf(m.State, m.Defs, 0, deputy), "other units keep the def");
        }

        [Test]
        public void FreshHorsesSpeedUpRiders()
        {
            var m = NewMatch();
            var stable = Place(m, "stable");
            m.Tick();
            Assert.AreEqual(2, stable.Workers);
            int rider = DefIndex.Unit(m.Defs, "rider");
            Research(m, stable, "freshhorses");
            TestWorld.Run(m, 400);
            Assert.IsTrue(TownTech.Done(m.State, 0, R(m, "freshhorses")));
            Assert.AreEqual(275, TownTech.UnitDefOf(m.State, m.Defs, 0, rider).speed, "220 x 125%");
            Assert.AreEqual(220, TownTech.UnitDefOf(m.State, m.Defs, 1, rider).speed);
            Assert.AreEqual(220, m.Defs.units[rider].speed);
        }

        [Test]
        public void OverchargeNeedsAPoweredWorkshop()
        {
            var m = NewMatch();
            Tech(m, 0).HallTier = 2; // direct test write: Town
            var workshop = Place(m, "teslaworkshop");
            m.Tick();
            Assert.IsFalse(workshop.Powered);
            Assert.AreEqual(0, workshop.Workers, "an unpowered workshop has no workers");
            Assert.AreEqual(TechResult.NeedsStaff, TownTech.CheckResearch(m.State, m.Defs, 0, workshop.Id, R(m, "overcharge")));

            PlaceNear(m, "generator", workshop);
            TestWorld.Run(m, 3);
            Assert.IsTrue(workshop.Powered);
            Assert.Greater(workshop.Workers, 0);
            Lone(m, 0, "sparker");
            Assert.AreEqual(TechResult.Ok, TownTech.CheckResearch(m.State, m.Defs, 0, workshop.Id, R(m, "overcharge")));
            Research(m, workshop, "overcharge");
            m.Tick();
            TestWorld.Run(m, 489);
            var sparker = Wave(m, 0)[0];
            Assert.AreEqual(9, sparker.Damage, "16 x 60%");
            TestWorld.Run(m, 10);
            Assert.IsTrue(TownTech.Done(m.State, 0, R(m, "overcharge")));
            Assert.AreEqual(11, sparker.Damage, "9 x 125%");
        }

        // Integration pass: on a map with no lane towers the research would do nothing, so it is refused.
        [Test]
        public void ReinforcedLaneTowersIsRefusedWithoutLaneTowers()
        {
            var m = TestWorld.NewMatch(1, MapLayout.ThreeLanes);
            TestWorld.NoHeroes(m);
            TestWorld.Give(m, 0, 1000, 1000, 1000);
            Tech(m, 0).HallTier = 2; // direct test write: Town
            var hallId = m.State.Occupancy.BuildingAt(m.State.Map.TownHalls[0]);
            Assert.IsFalse(TownTech.HasLaneTower(m.State, m.Defs, 0));
            Assert.AreEqual(TechResult.NoLaneTowers, TownTech.CheckResearch(m.State, m.Defs, 0, hallId, R(m, "reinforcedtowers")));
        }

        [Test]
        public void ReinforcedLaneTowers()
        {
            var m = NewMatch();
            Tech(m, 0).HallTier = 2; // direct test write: Town
            var hallId = m.State.Occupancy.BuildingAt(m.State.Map.TownHalls[0]);
            var towers = m.State.Buildings.FindAll(b => m.Defs.buildings[b.Def].laneTier == 1 || m.Defs.buildings[b.Def].laneTier == 2);
            Assert.AreEqual(4, towers.Count, "OneLane: an outer and an inner tower each");
            var hp = new int[towers.Count];
            for (int i = 0; i < towers.Count; i++) hp[i] = towers[i].Hp;
            m.Enqueue(new StartResearch { Player = 0, BuildingId = hallId, Research = R(m, "reinforcedtowers") });
            TestWorld.Run(m, 600);
            Assert.IsTrue(TownTech.Done(m.State, 0, R(m, "reinforcedtowers")));
            for (int i = 0; i < towers.Count; i++)
            {
                var t = towers[i];
                int tier = m.Defs.buildings[t.Def].laneTier;
                if (t.Owner == 0)
                {
                    Assert.AreEqual(hp[i] + (tier == 1 ? 2000 : 2800), t.Hp, "player 0's tier " + tier);
                    Assert.AreEqual(tier == 1 ? 7000 : 9800, TownTech.MaxHp(m.State, m.Defs, t));
                }
                else
                {
                    Assert.AreEqual(hp[i], t.Hp, "player 1's tier " + tier);
                    Assert.AreEqual(tier == 1 ? 5000 : 7000, TownTech.MaxHp(m.State, m.Defs, t));
                }
            }
        }

        [Test]
        public void ResearchPercentSumsTheMatchingDoneResearch()
        {
            var m = NewMatch();
            int deputy = DefIndex.Unit(m.Defs, "deputy"), rider = DefIndex.Unit(m.Defs, "rider");
            Assert.AreEqual(0, TownTech.ResearchPercent(m.State, m.Defs, 0, "CreepHp", deputy));
            Tech(m, 0).Done[R(m, "coats1")] = true; // direct test write
            Tech(m, 0).Done[R(m, "coats2")] = true;
            Tech(m, 0).Done[R(m, "tinstars")] = true;
            Assert.AreEqual(55, TownTech.ResearchPercent(m.State, m.Defs, 0, "CreepHp", deputy));
            Assert.AreEqual(30, TownTech.ResearchPercent(m.State, m.Defs, 0, "CreepHp", rider));
            Assert.AreEqual(0, TownTech.ResearchPercent(m.State, m.Defs, 0, "CreepDamage", deputy));
            Assert.AreEqual(0, TownTech.ResearchPercent(m.State, m.Defs, 1, "CreepHp", deputy));
            var price = TownTech.ResearchPrice(m.Defs, R(m, "weapons2"));
            Assert.AreEqual(100, price.Wood);
            Assert.AreEqual(160, price.Gold);
            Assert.AreEqual(450, price.Ticks);
            var sold = new List<int>();
            TownTech.ResearchSoldBy(m.Defs, DefIndex.Building(m.Defs, "smithy"), sold);
            Assert.AreEqual(6, sold.Count, "Weapons and Coats I to III");
            TownTech.ResearchSoldBy(m.Defs, DefIndex.Building(m.Defs, "sheriff"), sold);
            CollectionAssert.AreEqual(new[] { R(m, "tinstars") }, sold);
            Assert.AreEqual(-1, TownTech.ResearchIndex(m.Defs, "ghost"));
        }

        [Test]
        public void ResearchIsInTheChecksum()
        {
            Match Pair(out Unit unit)
            {
                var m = NewMatch();
                unit = TestWorld.SpawnUnit(m, 0, "deputy", m.State.Map.TownHalls[0]);
                return m;
            }
            var a = Pair(out _);
            var b = Pair(out var ub);
            Assert.AreEqual(a.Checksum(), b.Checksum(), "identical matches agree");

            Tech(b, 0).Done[R(b, "weapons1")] = true;
            Assert.AreNotEqual(a.Checksum(), b.Checksum(), "Done");
            Tech(b, 0).Done[R(b, "weapons1")] = false;
            Assert.AreEqual(a.Checksum(), b.Checksum());

            ub.PlainMaxHp = 5;
            Assert.AreNotEqual(a.Checksum(), b.Checksum(), "PlainMaxHp");
            ub.PlainMaxHp = 0;
            Assert.AreEqual(a.Checksum(), b.Checksum());

            ub.PlainDamage = 5;
            Assert.AreNotEqual(a.Checksum(), b.Checksum(), "PlainDamage");
        }
    }
}
