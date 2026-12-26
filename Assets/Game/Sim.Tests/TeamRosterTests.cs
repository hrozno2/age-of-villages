using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // The five heroes, the Badlands slot table and the team state (stream B, task 1).
    public class TeamRosterTests
    {
        static readonly string[] Ids = { "marshal", "preacher", "tinkerer", "prospector", "outlaw" };

        static Match Badlands5() { return TestWorld.NewMatch(1, MapLayout.Badlands, 5); }

        [Test]
        public void FiveHeroDefsShip()
        {
            var d = TestWorld.LoadDefs();
            Assert.AreEqual(13, d.heroes.Count);
            string[] kinds = { "Burst", "Hymn", "Chain", "Stun", "Ambush" };
            string[] names = { "Fan the hammer", "Hymn", "Chain lightning", "Dynamite", "Ambush" };
            string[] bondKinds = { "Trait", "Row", "Unit", "Trait", "Unit" };
            string[] bondIds = { "lawman", "Front", "sparker", "sharpshooter", "rider" };
            for (int i = 0; i < 5; i++)
            {
                Assert.AreEqual(Ids[i], d.heroes[i].id);
                Assert.AreEqual(kinds[i], d.heroes[i].ability.kind, Ids[i]);
                Assert.AreEqual(names[i], d.heroes[i].ability.name, Ids[i]);
                Assert.AreEqual(bondKinds[i], d.heroes[i].bond.kind, Ids[i]);
                Assert.AreEqual(bondIds[i], d.heroes[i].bond.id, Ids[i]);
            }
        }

        [Test]
        public void BadlandsTeamOfFiveFollowsTheTable()
        {
            var m = Badlands5();
            var s = m.State;
            int[] lanes = { 2, 2, 1, 0, 1 };
            int[] hp = { 900, 850, 700, 1300, 850 };
            for (int owner = 0; owner < 2; owner++)
                for (int slot = 0; slot < 5; slot++)
                {
                    var h = Teams.At(s, owner, slot);
                    string label = "owner " + owner + " slot " + slot;
                    Assert.AreEqual(Ids[slot], m.Defs.heroes[h.Def].id, label);
                    Assert.AreEqual(lanes[slot], h.Lane, label);
                    Assert.AreEqual(slot == 4, TeamSystem.Of(s, h).Roams, label);
                    var u = HeroSystem.HeroUnit(s, h);
                    Assert.IsNotNull(u, label);
                    Assert.AreEqual(h.Lane, u.Lane, label);
                    Assert.AreEqual(hp[slot], u.MaxHp, label);
                    Assert.AreEqual(u.MaxHp, u.Hp, label);
                    Assert.AreEqual(u.Hp, TeamSystem.Of(s, h).LastHp, label);
                    Assert.AreEqual(m.Defs.team.recallQuietTicks, TeamSystem.Of(s, h).QuietTicks, label);
                }
        }

        [Test]
        public void OtherSizesKeepTheSimpleRule()
        {
            var three = TestWorld.NewMatch(1, MapLayout.Badlands, 3);
            string[] ids = { "marshal", "preacher", "tinkerer" };
            for (int owner = 0; owner < 2; owner++)
                for (int slot = 0; slot < 3; slot++)
                {
                    var h = Teams.At(three.State, owner, slot);
                    Assert.AreEqual(ids[slot], three.Defs.heroes[h.Def].id);
                    Assert.AreEqual(slot, h.Lane);
                    Assert.IsFalse(TeamSystem.Of(three.State, h).Roams);
                }

            var one = TestWorld.NewMatch(1, MapLayout.ThreeLanes, 1);
            var hero = Teams.First(one.State, 0) == 0 ? one.State.Heroes[0] : null;
            Assert.AreEqual("marshal", one.Defs.heroes[hero.Def].id);
            Assert.AreEqual(0, hero.Lane);
            Assert.AreEqual(900, HeroSystem.HeroUnit(one.State, hero).MaxHp);
        }

        [Test]
        public void RespawnKeepsTheDefAndLane()
        {
            var m = Badlands5();
            var s = m.State;
            var h = Teams.At(s, 0, 3);
            var old = HeroSystem.HeroUnit(s, h);
            old.Hp = 0;
            m.Tick();
            Assert.AreEqual(HeroMode.Dead, h.Mode);
            Assert.Greater(h.RespawnTicks, 0);
            TestWorld.Run(m, h.RespawnTicks + 1);
            var u = HeroSystem.HeroUnit(s, h);
            Assert.IsNotNull(u, "the hero is back");
            Assert.AreNotEqual(old.Id, u.Id);
            Assert.AreEqual(1300, u.MaxHp);
            Assert.AreEqual(0, u.Lane);
            Assert.AreEqual(0, TeamSystem.Of(s, h).RecallTicks);
        }

        [Test]
        public void TeamStateIsInTheChecksum()
        {
            var changes = new (string, System.Action<Match>)[]
            {
                ("AbilityCooldown", m => m.State.Team.Heroes[2].AbilityCooldown = 5),
                ("RecallTicks", m => m.State.Team.Heroes[2].RecallTicks = 5),
                ("QuietTicks", m => m.State.Team.Heroes[2].QuietTicks++),
                ("WalkTo.X", m => m.State.Team.Heroes[2].WalkTo = new Vec2i(7, 0)),
                ("Dealt", m => m.State.Team.Heroes[2].Dealt = 9),
                ("Roams", m => m.State.Team.Heroes[2].Roams = !m.State.Team.Heroes[2].Roams),
                ("StunTicks", m => m.State.Units[m.State.Units.Count - 1].StunTicks = 3),
            };
            foreach (var (name, change) in changes)
            {
                var a = Badlands5();
                var b = Badlands5();
                Assert.AreEqual(a.Checksum(), b.Checksum(), "identical matches agree");
                change(b);
                Assert.AreNotEqual(a.Checksum(), b.Checksum(), name);
            }
        }

        [Test]
        public void TeamDefsValidate()
        {
            Assert.IsEmpty(DefIndex.Validate(TestWorld.LoadDefs()));

            var d = TestWorld.LoadDefs();
            d.team.badlandsRoster[0].hero = "nobody";
            Assert.AreEqual(1, DefIndex.Validate(d).Count, "unknown roster hero");

            d = TestWorld.LoadDefs();
            d.heroes[0].ability.kind = "Fireball";
            Assert.AreEqual(1, DefIndex.Validate(d).Count, "unknown ability kind");

            d = TestWorld.LoadDefs();
            d.heroes[0].bond.id = "cowboy";
            Assert.AreEqual(1, DefIndex.Validate(d).Count, "unknown bond id");

            d = TestWorld.LoadDefs();
            d.team.optionScores.RemoveAt(8);
            Assert.AreEqual(1, DefIndex.Validate(d).Count, "optionScores of 8");

            d = TestWorld.LoadDefs();
            d.team.rotateScoreCap = 600;
            Assert.AreEqual(1, DefIndex.Validate(d).Count, "rotateScoreCap not below Fight");
        }

        [Test]
        public void PointsFocusIsIgnoredWithoutPoints()
        {
            var m = Badlands5();
            m.Enqueue(new SetHeroFocus { Player = 0, Hero = 1, Focus = HeroFocus.Points });
            m.Tick();
            Assert.AreEqual(HeroFocus.Push, Teams.At(m.State, 0, 1).Focus);

            var t = TestWorld.NewMatch(1, MapLayout.ThreeLanes, 1);
            t.Enqueue(new SetHeroFocus { Player = 0, Hero = 0, Focus = HeroFocus.Points });
            t.Tick();
            Assert.AreEqual(HeroFocus.Points, Teams.At(t.State, 0, 0).Focus);
        }
    }
}
