using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Loop-town round: the town plan on Badlands (likes, sidequests, sets, pairs) and creeps following their hero.
    public class TownPlanTests
    {
        static Match Badlands(int seed = 1)
        {
            return TestWorld.NewMatch(TestWorld.LoadDefs(), MapLayout.Badlands, 5, seed, TeamComps.Classic, TeamComps.Classic);
        }

        // A finished building on free dirt in the player's zone (first fit in row-major order).
        static Building Put(Match m, int player, string id)
        {
            var s = m.State;
            var def = m.Defs.buildings[TestWorld.Def(m, id)];
            for (int y = 0; y < s.Map.Height - def.height; y++)
                for (int x = 0; x < s.Map.Width - def.width; x++)
                {
                    bool fits = true;
                    for (int dy = 0; dy < def.height && fits; dy++)
                        for (int dx = 0; dx < def.width && fits; dx++)
                        {
                            var t = new TilePos(x + dx, y + dy);
                            fits = s.Occupancy.BuildingAt(t) == 0 && Placement.InZone(s, m.Defs, player, t);
                        }
                    if (fits) return TestWorld.CompleteBuilding(m, player, id, x, y);
                }
            throw new System.InvalidOperationException("no room for " + id);
        }

        static HeroState Hero(Match m, int player, string id)
        {
            foreach (var h in m.State.Heroes) if (h.Owner == player && m.Defs.heroes[h.Def].id == id) return h;
            throw new System.InvalidOperationException(id);
        }

        static Unit UnitOf(Match m, HeroState h)
        {
            foreach (var u in m.State.Units) if (u.Id == h.UnitId) return u;
            return null;
        }

        [Test]
        public void ALikedBuildingGivesItsHeroItsPassive()
        {
            var m = Badlands();
            Assert.IsTrue(TownPlan.Active(m.State, m.Defs));
            var marshal = Hero(m, 0, "marshal");
            var hu = UnitOf(m, marshal);
            Assert.AreEqual(100, TeamComps.AttackDamage(m.State, hu, 100, false), "no likes owned yet");
            Put(m, 0, "sheriff");
            TownPlan.Step(m.State, m.Defs);
            Assert.AreEqual(6, TownPlan.HeroPercent(m.State, marshal, TownPlan.HeroDamage));
            Assert.IsTrue(TownPlan.Of(m.State, marshal).Likes[0]);
            Assert.AreEqual(106, TeamComps.AttackDamage(m.State, hu, 100, false), "Sheriff's Office: +6% attack");
            var enemy = Hero(m, 1, "marshal");
            Assert.AreEqual(0, TownPlan.HeroPercent(m.State, enemy, TownPlan.HeroDamage), "the other town's marshal gains nothing");
        }

        [Test]
        public void ASidequestDoneStaysDoneAndPaysForGood()
        {
            var m = Badlands();
            var s = m.State;
            var marshal = Hero(m, 0, "marshal");
            var office = Put(m, 0, "sheriff");
            int deputy = DefIndex.Unit(m.Defs, "deputy");
            for (int i = 0; i < 2; i++) s.Players[0].BoardSlots[i] = deputy;
            TownPlan.Step(s, m.Defs);
            Assert.IsFalse(TownPlan.Of(s, marshal).Done, "2 Deputies of 3");
            Assert.AreEqual(1, TownPlan.PartsMet(s, m.Defs, marshal, out int total));
            Assert.AreEqual(2, total);
            s.Players[0].BoardSlots[2] = deputy;
            m.Tick();
            var ph = TownPlan.Of(s, marshal);
            Assert.IsTrue(ph.Done);
            Assert.That(ph.DoneTick, Is.InRange(s.Tick - 1, s.Tick));
            Assert.AreEqual(6 + 15, TownPlan.HeroPercent(s, marshal, TownPlan.HeroDamage), "like and sidequest");
            office.Hp = 0;
            for (int i = 0; i < 3; i++) s.Players[0].BoardSlots[i] = -1;
            TownPlan.Step(s, m.Defs);
            Assert.IsTrue(ph.Done, "done for good");
            Assert.AreEqual(15, TownPlan.HeroPercent(s, marshal, TownPlan.HeroDamage), "the like goes with the building, the reward stays");
        }

        [Test]
        public void ASetHoldsWhileAllItsBuildingsStand()
        {
            var m = Badlands();
            var s = m.State;
            int garrison = m.Defs.plan.sets.FindIndex(x => x.id == "garrison");
            Put(m, 0, "sheriff");
            Put(m, 0, "range");
            TownPlan.Step(s, m.Defs);
            Assert.IsFalse(TownPlan.Side(s, 0).Sets[garrison]);
            var stable = Put(m, 0, "stable");
            TownPlan.Step(s, m.Defs);
            Assert.IsTrue(TownPlan.Side(s, 0).Sets[garrison]);
            Assert.AreEqual(10, TownPlan.TeamPercent(s, 0, TownPlan.CreepDamage, -1));
            Assert.AreEqual(10, TeamComps.Percent(s, 0, TeamComps.CreepDamage), "reaches the creeps through the comps' percent");
            stable.Hp = 0;
            TownPlan.Step(s, m.Defs);
            Assert.IsFalse(TownPlan.Side(s, 0).Sets[garrison], "the Stable burnt: the set is off");
            Assert.AreEqual(0, TownPlan.TeamPercent(s, 0, TownPlan.CreepDamage, -1));
        }

        [Test]
        public void TheTownPlanIsInTheChecksumAndOffOtherMaps()
        {
            var m = Badlands();
            ulong before = m.Checksum();
            m.State.Plan.Heroes[0].Held = 7;
            Assert.AreNotEqual(before, m.Checksum());
            var three = TestWorld.NewMatch(TestWorld.LoadDefs(), MapLayout.ThreeLanes, 5, 1);
            Assert.IsFalse(TownPlan.Active(three.State, three.Defs));
            Assert.AreEqual(0, three.State.Plan.Heroes.Length);
        }

        [Test]
        public void FormationPlacesFollowTheStyle()
        {
            var d = TestWorld.LoadDefs();
            PlanStyle Style(string id) => d.plan.styles.Find(x => x.id == id);
            for (int k = 0; k < 6; k++)
            {
                Formations.Offset(Style("firingline"), k, 6, out long f, out long l);
                Assert.Greater(f, 0, "a firing line walks ahead of its hero");
                Formations.Offset(Style("wagonring"), k, 6, out f, out l);
                long r = Style("wagonring").radius;
                Assert.That(f * f + l * l, Is.InRange(r * r * 98 / 100, r * r * 102 / 100), "a ring round its hero");
            }
            Formations.Offset(Style("pointriders"), 0, 5, out long f0, out _);
            Formations.Offset(Style("pointriders"), 3, 5, out long f3, out _);
            Assert.Greater(f0, f3, "the wedge's point leads");
        }

        // Bots on both sides, the same seed twice: the same creeps take the same places on the same ticks, and some do.
        [Test]
        public void CreepsFollowTheirHeroTheSameWayEveryRun()
        {
            ulong Play(out int placed)
            {
                var m = Badlands(3);
                var bots = new[] { new BotController(0, 3), new BotController(1, 4) };
                var buffer = new System.Collections.Generic.List<Command>();
                placed = 0;
                ulong h = 0;
                for (int t = 0; t < 4800; t++)
                {
                    if (m.State.Tick % MatchSession.BotThinkInterval == 0)
                        for (int b = 0; b < 2; b++) { buffer.Clear(); bots[b].Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                    m.Tick();
                    foreach (var u in m.State.Units)
                        if (Formations.PlaceOf(m.State, u, out var p)) { placed++; h = h * 31 + (ulong)(p.X * 7 + p.Y + u.Id); }
                }
                return h ^ m.Checksum();
            }
            ulong a = Play(out int na), b2 = Play(out int nb);
            Assert.AreEqual(a, b2);
            Assert.AreEqual(na, nb);
            Assert.Greater(na, 0, "some creeps walked in formation");
        }
    }
}
