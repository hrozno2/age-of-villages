using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Support round: support buildings, grit and team calls (prototype mode: the rules a player would notice).
    public class SupportTests
    {
        const int Marshal = 0, Preacher = 1, Tinkerer = 2;

        // A Badlands team-of-five match with no waves; with still set, nobody moves.
        static Match Badlands(bool still = false, System.Action<GameDefs> tweak = null)
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            if (still)
            {
                foreach (var u in defs.units) u.speed = 0;
                foreach (var h in defs.heroes) h.unit.speed = 0;
            }
            tweak?.Invoke(defs);
            return TestWorld.NewMatch(defs, MapLayout.Badlands, 5);
        }

        // A finished, staffed support building of the player's, on the first free dirt spot in its zone.
        static Building Support(Match m, int player, string id)
        {
            var at = TestWorld.Spot(m, player, Terrain.Dirt);
            var b = TestWorld.CompleteBuilding(m, player, id, at.X, at.Y);
            b.Assigned = m.Defs.buildings[b.Def].workers;
            b.HandSet = true;
            b.Opened = true;
            m.Tick();
            Assert.Greater(b.Workers, 0, id + " is staffed");
            return b;
        }

        static void Unstaff(Building b) { b.Assigned = 0; b.HandSet = true; }

        static void Kill(Match m, HeroState h, int wait)
        {
            var u = HeroSystem.HeroUnit(m.State, h);
            if (u != null) m.State.Units.Remove(u);
            h.UnitId = 0; h.Mode = HeroMode.Dead; h.RespawnTicks = wait;
        }

        [Test]
        public void DocsOfficeShortensRespawnUntilItIsUnstaffed()
        {
            var m = Badlands();
            var doc = Support(m, 0, SupportSystem.DocsOffice);
            var h = Teams.At(m.State, 0, Marshal);
            Kill(m, h, 1000);
            TestWorld.Run(m, 100);
            // 100 ticks plus docRespawnSpeedPercent[0] percent of them.
            Assert.AreEqual(1000 - 100 - m.Defs.support.docRespawnSpeedPercent[0], h.RespawnTicks);
            Unstaff(doc);
            m.Tick();
            int before = h.RespawnTicks;
            TestWorld.Run(m, 100);
            Assert.AreEqual(before - 100, h.RespawnTicks, "an unstaffed Doc's Office does nothing");
        }

        [Test]
        public void ChapelRefillsGritAtHomeAndItsLevelRaisesThePool()
        {
            var with = Badlands(still: true);
            var without = Badlands(still: true);
            var chapel = Support(with, 0, SupportSystem.Chapel);
            without.Tick();
            var hw = Teams.At(with.State, 0, Marshal);
            var ho = Teams.At(without.State, 0, Marshal);
            SupportSystem.Of(with.State, hw).Grit = 0;
            SupportSystem.Of(without.State, ho).Grit = 0;
            TestWorld.Run(with, 60);
            TestWorld.Run(without, 60);
            int gainWith = SupportSystem.Of(with.State, hw).Grit, gainWithout = SupportSystem.Of(without.State, ho).Grit;
            // The Chapel adds chapelGritPerMinute[0] a minute at home, plus its regeneration bonus everywhere.
            Assert.Greater(gainWith - gainWithout, m0(with) * 1000 / 10 - 1, "the Chapel's refill at home");
            Assert.Greater(gainWithout, 0, "grit regenerates without a Chapel too");

            Assert.AreEqual(100000, SupportSystem.GritMax(with.State, with.Defs, hw));
            TestWorld.Give(with, 0, 1000, 1000, 1000);
            with.State.Tech.Players[0].HallTier = 2; // direct test write: levels above 1 need the hall tier
            with.Enqueue(new BuyLevel { Player = 0, BuildingId = chapel.Id });
            TestWorld.Run(with, 400);
            Assert.AreEqual(2, TownTech.Level(with.State, chapel), "the Chapel reached level 2");
            Assert.AreEqual(140000, SupportSystem.GritMax(with.State, with.Defs, hw), "level 2 raises the pool by 40%");

            Unstaff(chapel);
            TestWorld.Run(with, 2);
            Assert.AreEqual(100000, SupportSystem.GritMax(with.State, with.Defs, hw), "the pool falls back without the Chapel");
        }

        static int m0(Match m) { return m.Defs.support.chapelGritPerMinute[0]; }

        [Test]
        public void DocsOfficeHealsHeroesInTheField()
        {
            long Gain(bool doc)
            {
                var m = Badlands(still: true);
                if (doc) Support(m, 0, SupportSystem.DocsOffice);
                else m.Tick();
                // The Marshal on the middle lane, out of town, hurt but not enough to go home.
                var h = Teams.At(m.State, 0, Marshal);
                var u = HeroSystem.HeroUnit(m.State, h);
                u.Pos = TeamSystem.FightAt(m.State, 0, 1);
                Assert.IsFalse(Defence.InZone(m.State, m.Defs, 0, u.Pos));
                u.Hp = u.MaxHp * 7 / 10;
                int before = u.Hp;
                TestWorld.Run(m, 200);
                Assert.AreNotEqual(HeroMode.Recall, h.Mode);
                return u.Hp - before;
            }
            long with = Gain(true), without = Gain(false);
            TestContext.Out.WriteLine("hp regained in the field in a minute: " + with + " with a Doc's Office, " + without + " without");
            Assert.Greater(with, without * 2, "the Doc's Office more than doubles field regeneration");
        }

        [Test]
        public void AnAbilitySpendsGritAndDoesNotFireWithoutIt()
        {
            var m = Badlands(still: true);
            var s = m.State;
            var tinkerer = Teams.At(s, 0, Tinkerer);
            var me = HeroSystem.HeroUnit(s, tinkerer);
            var enemy = HeroSystem.HeroUnit(s, Teams.At(s, 1, Marshal));
            enemy.Pos = me.Pos;
            var g = SupportSystem.Of(s, tinkerer);
            var t = TeamSystem.Of(s, tinkerer);
            g.Grit = 1000;
            m.Tick();
            Assert.AreEqual(0, t.AbilityCooldown, "too little grit: the ability does not fire");
            g.Grit = 100000;
            m.Tick();
            Assert.Greater(t.AbilityCooldown, 0, "with grit it fires");
            Assert.Less(g.Grit, 100000 - 34000, "and spends gritCost");
        }

        [Test]
        public void GritIsOnlyOnBadlands()
        {
            var m = TestWorld.NewMatch(1, MapLayout.ThreeLanes);
            Assert.IsFalse(SupportSystem.GritOn(m.State, m.Defs));
            Assert.IsTrue(SupportSystem.HasGrit(m.State, m.Defs, m.State.Heroes[0]));
            Assert.IsTrue(SupportSystem.GritOn(Badlands().State, m.Defs));
        }

        [Test]
        public void TrainingYardGivesMoreXpToAHeroBehindTheTeamsBest()
        {
            var m = Badlands(still: true);
            Support(m, 0, SupportSystem.TrainingYard);
            var best = Teams.At(m.State, 0, Marshal);
            var behind = Teams.At(m.State, 0, Preacher);
            HeroRewards.AddXp(m.State, m.Defs, best, 300); // level 3
            int bestXp = best.Xp, behindXp = behind.Xp;
            TestWorld.Run(m, 600);
            Assert.AreEqual(120, behind.Xp - behindXp, "trainingBehindXpPerMinute");
            Assert.AreEqual(20, best.Xp - bestXp, "trainingAllXpPerMinute");
        }

        [Test]
        public void StagecoachMakesHeroesLeaveTownAtAGallop()
        {
            var m = Badlands(still: true);
            var coach = Support(m, 0, SupportSystem.Stagecoach);
            var h = Teams.At(m.State, 0, Marshal);
            var u = HeroSystem.HeroUnit(m.State, h);
            int plain = m.Defs.heroes[h.Def].unit.speed;
            m.Tick();
            Assert.AreEqual(plain * 150 / 100, UnitStats.Of(m.State, m.Defs, u).speed, "+50% in town");
            Unstaff(coach);
            TestWorld.Run(m, 2);
            Assert.AreEqual(plain, UnitStats.Of(m.State, m.Defs, u).speed, "no gallop without the Stagecoach");
        }

        [Test]
        public void BankPaysCappedInterestOnHeroPursesEachMinute()
        {
            var with = Badlands(still: true);
            var without = Badlands(still: true);
            with.State.Tech.Players[0].HallTier = 2; // direct test write: the Bank is a tier II building
            Support(with, 0, SupportSystem.Bank);
            without.Tick();
            var hw = Teams.At(with.State, 0, Marshal);
            var ho = Teams.At(without.State, 0, Marshal);
            var pw = Teams.At(with.State, 0, Preacher);
            var po = Teams.At(without.State, 0, Preacher);
            hw.Purse = ho.Purse = 1000 * 1000; // a big purse: capped
            pw.Purse = po.Purse = 100 * 1000;  // a small one: the percent
            while (with.State.Tick <= 600) { with.Tick(); without.Tick(); }
            var r = with.Defs.support;
            Assert.AreEqual(r.bankPurseInterestCapGold[0] * 1000, hw.Purse - ho.Purse, "capped per hero");
            Assert.AreEqual((long)po.Purse * r.bankPurseInterestPercent[0] / 100, pw.Purse - po.Purse, "percent of the purse");
            Assert.AreEqual(without.State.Players[0].Gold, with.State.Players[0].Gold, "the town's own gold earns nothing");
        }

        [Test]
        public void ATeamCallNeedsATelegraphAndKeepsItsCooldown()
        {
            var m = Badlands();
            var s = m.State;
            var side = SupportSystem.Side(s, 0);
            m.Enqueue(new TeamCall { Player = 0, Call = TeamCallKind.GroupUp, Lane = 0 });
            m.Tick();
            Assert.AreEqual(0, side.CallsIssued, "no Telegraph Office, no call");

            Support(m, 0, SupportSystem.Telegraph);
            m.Enqueue(new TeamCall { Player = 0, Call = TeamCallKind.GroupUp, Lane = 0 });
            m.Tick();
            Assert.AreEqual(1, side.CallsIssued);
            Assert.AreEqual(5, side.LastAnswered, "healthy heroes all answer");
            int grouped = 0;
            for (int slot = 0; slot < 5; slot++) if (Teams.At(s, 0, slot).Mode == HeroMode.Group) grouped++;
            Assert.GreaterOrEqual(grouped, 4, "the heroes group up");

            m.Enqueue(new TeamCall { Player = 0, Call = TeamCallKind.BackOff });
            m.Tick();
            Assert.AreEqual(1, side.CallsIssued, "the shared cooldown refuses a second call at once");
            TestWorld.Run(m, m.Defs.support.callSharedTicks);
            Assert.AreEqual(CallResult.Cooldown, TeamCalls.Check(s, m.Defs, 0, TeamCallKind.GroupUp, 0), "Group up keeps its own cooldown");
            Assert.AreEqual(CallResult.Ok, TeamCalls.Check(s, m.Defs, 0, TeamCallKind.BackOff, 0));
        }

        [Test]
        public void OpenCallsNeedNoTelegraphOnlyMoreTimeAndTheBotsUseThem()
        {
            int calls = 0;
            for (int seed = 1; seed <= 3 && calls == 0; seed++)
            {
                var m = new MatchSession(MapLayout.Badlands, seed, 5, 0, TestWorld.LoadDefs(), oldGame: true, openCalls: true) { BotPlaysHuman = true };
                var s = m.Match.State; var d = m.Match.Defs;
                for (int p = 0; p < 2; p++) Assert.AreEqual(CallResult.Ok, TeamCalls.Check(s, d, p, TeamCallKind.GroupUp, 0), "side " + p);
                Assert.Greater(TeamCalls.CooldownFor(s, d, 0, TeamCallKind.GroupUp), d.support.callCooldownTicks[0], "slower than with an office");
                Assert.IsTrue(SaveFile.Parse(SaveFile.From(m).Write()).OpenCalls, "a save keeps it");
                while (s.Tick < 6000 && s.Winner == Winner.None && calls == 0)
                {
                    m.Step();
                    for (int p = 0; p < 2; p++)
                        if (s.Support.Sides[p].CallsIssued > 0 && !SupportSystem.Has(s, d, p, SupportSystem.Telegraph)) calls++;
                }
            }
            Assert.Greater(calls, 0, "a bot called without an office");
        }

        [Test]
        public void GroupUpBringsTheTeamToTheLane()
        {
            // Measured: the lane-2 pair (Marshal, Preacher) ends far nearer lane 0's front with the call than without.
            long Distance(bool call)
            {
                var m = Badlands();
                Support(m, 0, SupportSystem.Telegraph);
                if (call) m.Enqueue(new TeamCall { Player = 0, Call = TeamCallKind.GroupUp, Lane = 0 });
                TestWorld.Run(m, 400);
                var at = TeamSystem.FightAt(m.State, 0, 0);
                var u = HeroSystem.HeroUnit(m.State, Teams.At(m.State, 0, Marshal));
                return (long)System.Math.Sqrt(Geo.DistSq(u.Pos, at));
            }
            long with = Distance(true), without = Distance(false);
            TestContext.Out.WriteLine("Marshal to lane 0's front after 40 s: " + with + " with Group up, " + without + " without");
            Assert.Less(with * 2, without);
        }

        [Test]
        public void TakeTheThunderbirdSendsTheTeamToTheBoss()
        {
            var m = Badlands(tweak: d => { foreach (var k in d.lane.campKinds) if (k.boss) k.firstSpawnTicks = 5; });
            Support(m, 0, SupportSystem.Telegraph);
            TestWorld.Run(m, 10);
            Assert.GreaterOrEqual(TeamCalls.BossCamp(m.State, m.Defs), 0, "the boss is up");
            m.Enqueue(new TeamCall { Player = 0, Call = TeamCallKind.Thunderbird });
            m.Tick();
            int jungle = 0;
            for (int slot = 0; slot < 5; slot++) if (Teams.At(m.State, 0, slot).Mode == HeroMode.Jungle) jungle++;
            Assert.GreaterOrEqual(jungle, 4);
        }

        [Test]
        public void SupportMatchesAreDeterministicAndReplay()
        {
            var defs = TestWorld.LoadDefs();
            var session = new MatchSession(MapLayout.Badlands, 3, 5, 0, defs, oldGame: true) { BotPlaysHuman = true };
            // long enough for the bots' tier II buildings (loop-town: or until a hall falls, so it cannot spin)
            while (session.Match.State.Tick < 9000 && session.Match.State.Winner == Winner.None)
            {
                if (session.Match.State.Tick % 1500 == 0)
                    session.Enqueue(new TeamCall { Player = 0, Call = TeamCallKind.GroupUp, Lane = 1 });
                session.Step();
            }
            var save = SaveFile.Parse(SaveFile.From(session).Write());
            var replayed = Replay.Run(save, defs, out var error);
            Assert.IsNotNull(replayed, error);
            Assert.AreEqual(session.Match.Checksum(), replayed.Match.Checksum());
            // Meeting House round: on Badlands the support buildings are one Meeting House with boons.
            int built = 0;
            foreach (var b in session.Match.State.Buildings) if (b.Def == SupportSystem.HouseDef(defs)) built++;
            Assert.Greater(built, 0, "the bots built a Meeting House");
            Assert.Greater(SupportSystem.Picks(session.Match.State, 0).Count + SupportSystem.Picks(session.Match.State, 1).Count, 0, "and picked boons");
        }

        // The point of the building's footprint nearest p.
        static Vec2i Nearest(Match m, Building b, Vec2i p)
        {
            var def = m.Defs.buildings[b.Def];
            int x0 = b.Origin.X * Geo.Tile, y0 = b.Origin.Y * Geo.Tile;
            return new Vec2i(System.Math.Min(System.Math.Max(p.X, x0), x0 + def.width * Geo.Tile),
                System.Math.Min(System.Math.Max(p.Y, y0), y0 + def.height * Geo.Tile));
        }

        static Vec2i Toward(Vec2i from, Vec2i to, long milli)
        {
            long dx = to.X - from.X, dy = to.Y - from.Y;
            long len = (long)System.Math.Sqrt((double)(dx * dx + dy * dy));
            return new Vec2i(from.X + (int)(dx * milli / len), from.Y + (int)(dy * milli / len));
        }

        // I1: a hero backing off with an enemy just outside the hold range flipped Group/Retreat every tick and froze.
        [Test]
        public void BackingOffAHeroHoldsAtItsTowerWithoutFlipping()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            foreach (var ud in defs.units) ud.speed = 0;
            var m = TestWorld.NewMatch(defs, MapLayout.Badlands, 5, 1, TeamComps.Classic, TeamComps.Classic);
            var s = m.State;
            Support(m, 0, SupportSystem.Telegraph);
            var h = Teams.At(s, 0, 4);
            var hu = HeroSystem.HeroUnit(s, h);
            var front = Lanes.NextEnemyStructure(s, m.Defs, 1, h.Lane);
            var enemyHall = Defence.HallCentre(s, m.Defs, 1);
            var post = Nearest(m, front, enemyHall);
            long hold = m.Defs.support.backOffHoldRange;
            hu.Pos = Toward(post, enemyHall, hold * 3);
            var creep = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(0, 0));
            creep.Pos = Toward(post, enemyHall, hold + 2500); // stands just outside the hold range
            creep.Hp = creep.MaxHp = 100000;
            m.Enqueue(new TeamCall { Player = 0, Call = TeamCallKind.BackOff });
            m.Tick();
            Assert.IsTrue(SupportSystem.Of(s, h).Answering, "the Outlaw answers");
            int flips = 0;
            var last = h.Mode;
            int ticks = m.Defs.support.callTicks[(int)TeamCallKind.BackOff] - 5;
            for (int i = 0; i < ticks; i++)
            {
                m.Tick();
                if (h.Mode != last && (h.Mode == HeroMode.Retreat || h.Mode == HeroMode.Group) && (last == HeroMode.Retreat || last == HeroMode.Group)) flips++;
                last = h.Mode;
            }
            TestContext.Out.WriteLine("Group/Retreat flips during Back off: " + flips);
            Assert.LessOrEqual(flips, 2, "it walks back once and holds");
            long buffer = 2000;
            Assert.LessOrEqual(Geo.DistSq(Nearest(m, front, hu.Pos), hu.Pos), (hold + buffer) * (hold + buffer), "it holds at its tower");
        }
    }
}
