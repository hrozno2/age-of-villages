using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The Sheriff's Hand: each power, each refusal, what a match without it keeps, saves, replays, LAN, the log and the bot.</summary>
    public class SheriffsHandTests
    {
        static Match NewMatch(int teamSize = 5, bool hand = true, GameDefs defs = null, int seed = 3)
        {
            return new Match(new MatchSetup
            {
                OldGame = true, Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = teamSize, Hand = hand,
                Comps = new[] { TeamComps.Classic, TeamComps.Classic },
            }, defs ?? TestWorld.LoadDefs());
        }

        static MatchSession Session(int seed, bool hand = true, string level = null)
        {
            return new MatchSession(MapLayout.Badlands, seed, 5, 0, TestWorld.LoadDefs(), null, botLevel: level, hand: hand, oldGame: true) { BotPlaysHuman = true };
        }

        static Unit Hero(Match m, int player, int slot) { return HeroSystem.HeroUnit(m.State, Teams.At(m.State, player, slot)); }
        static TilePos TileOf(Unit u) { return new TilePos(u.Pos.X / Geo.Tile, u.Pos.Y / Geo.Tile); }

        static void Use(Match m, int player, HandPower power, TilePos at, int hero = 0)
        {
            m.Enqueue(new UseHand { Player = player, Power = power, At = at, Hero = hero });
            m.Tick();
        }

        // Every hero but the named one is gone, so nothing else shoots, heals or walks into the circle.
        static Match Alone(out Unit mine, out Unit theirs, GameDefs defs = null)
        {
            var m = NewMatch(defs: defs);
            mine = Hero(m, 0, 0); theirs = Hero(m, 1, 0);
            var keep = new HashSet<int> { mine.Id, theirs.Id };
            foreach (var h in m.State.Heroes)
                if (!keep.Contains(h.UnitId)) { h.UnitId = 0; h.Mode = HeroMode.Dead; h.RespawnTicks = 1000000; }
            m.State.Units.RemoveAll(u => !keep.Contains(u.Id));
            TestWorld.Give(m, 0, 1000, 1000, 2000);
            TestWorld.Give(m, 1, 1000, 1000, 2000);
            return m;
        }

        // Stands the enemy hero this many tiles from the player's, on the same row.
        static void Beside(Unit theirs, Unit mine, int tiles) { theirs.Pos = new Vec2i(mine.Pos.X + tiles * Geo.Tile, mine.Pos.Y); }

        static HandResult Check(Match m, int player, HandPower power, TilePos at, int hero = 0) { return SheriffsHand.Check(m.State, m.Defs, player, power, at, hero); }

        static void Fall(Match m, int player, int slot)
        {
            Hero(m, player, slot).Hp = 0;
            m.Tick();
            Assert.AreEqual(HeroMode.Dead, Teams.At(m.State, player, slot).Mode);
        }

        // ---------------- Off ----------------

        [Test]
        public void AMatchThatDoesNotAskForItHasNoPowersAndTheSameChecksum()
        {
            var plain = NewMatch(hand: false);
            var noBlock = TestWorld.LoadDefs(); noBlock.hand = null;
            var before = NewMatch(hand: false, defs: noBlock);
            var at = TileOf(Hero(plain, 0, 0));
            Assert.AreEqual(HandResult.NotHere, Check(plain, 0, HandPower.Bugle, at));
            plain.Enqueue(new UseHand { Power = HandPower.Bugle, At = at });
            for (int i = 0; i < 300; i++) { plain.Tick(); before.Tick(); }
            Assert.AreEqual(before.Checksum(), plain.Checksum(), "silent when off");
            Assert.IsFalse(SheriffsHand.Plays(plain.State));
            Assert.IsTrue(SheriffsHand.Plays(NewMatch().State));
        }

        // ---------------- Patch Up ----------------

        [Test]
        public void PatchUpHealsTheSidesHurtHeroesInTheCircleForFood()
        {
            var m = Alone(out var mine, out var theirs);
            Beside(theirs, mine, 1);
            theirs.StunTicks = mine.StunTicks = 100;
            mine.Hp = mine.MaxHp / 2; theirs.Hp = theirs.MaxHp / 2;
            var r = m.Defs.hand.patchUp;
            int hp = mine.Hp, foe = theirs.Hp, food = m.State.Players[0].Food;
            Use(m, 0, HandPower.PatchUp, TileOf(mine));
            int heal = r.healFlat + mine.MaxHp * r.healPercent / 100;
            Assert.That(mine.Hp, Is.InRange(hp + heal, hp + heal + 5), "healed (and a tick of mending)");
            Assert.That(theirs.Hp, Is.InRange(foe, foe + 5), "the enemy beside it is not");
            Assert.Less(m.State.Players[0].Food, food - r.costFood * 1000 + 1000, "paid in food");
            Assert.AreEqual(1, SheriffsHand.Uses(m.State, 0, HandPower.PatchUp));
        }

        [Test]
        public void PatchUpNeverHealsPastFullAndIsRefusedWithNobodyHurt()
        {
            var m = Alone(out var mine, out _);
            Assert.AreEqual(HandResult.NobodyHurt, Check(m, 0, HandPower.PatchUp, TileOf(mine)));
            mine.Hp = mine.MaxHp - 3;
            Use(m, 0, HandPower.PatchUp, TileOf(mine));
            Assert.AreEqual(mine.MaxHp, mine.Hp);
        }

        // ---------------- Dynamite ----------------

        [Test]
        public void DynamiteLandsAfterItsFuseOnEnemyHeroesAndFightersAndNoBuilding()
        {
            var d = TestWorld.LoadDefs();
            d.hand.dynamite.stepPercent = new List<int> { 0, 0, 0 }; d.hand.dynamite.tempers = null; d.hand.dynamite.weakStepPercent = 0;
            var m = Alone(out var mine, out var theirs, d);
            Beside(theirs, mine, 4);
            theirs.StunTicks = mine.StunTicks = 100;
            var fighter = TestWorld.SpawnUnit(m, 1, d.units[0].id, TileOf(theirs));
            fighter.StunTicks = 100; fighter.Hp = fighter.MaxHp = 2000;
            var own = TestWorld.SpawnUnit(m, 0, d.units[0].id, TileOf(theirs));
            own.StunTicks = 100;
            var far = TestWorld.SpawnUnit(m, 1, d.units[0].id, new TilePos(TileOf(theirs).X + 4, TileOf(theirs).Y));
            far.StunTicks = 100; far.Hp = far.MaxHp = 2000; // a tower may shoot it
            int hp = theirs.Hp, wood = m.State.Players[0].Wood;
            // A building of the enemy's right on the mark.
            var house = m.State.Buildings.Find(b => b.Owner == 1 && b.Complete);
            house.Origin = TileOf(theirs);
            int standing = house.Hp;
            Use(m, 0, HandPower.Dynamite, TileOf(theirs));
            Assert.AreEqual(1, m.State.Hand.Fuses.Count, "the mark is there for both sides to see");
            Assert.LessOrEqual(m.State.Players[0].Wood, wood - d.hand.dynamite.costWood * 1000 + 1000);
            TestWorld.Run(m, d.hand.dynamite.fuseTicks - 1);
            Assert.AreEqual(hp, theirs.Hp, "not before the fuse is out");
            m.Tick();
            Assert.AreEqual(hp - SheriffsHand.BlastDamage(d, theirs), theirs.Hp);
            Assert.AreEqual(2000 - SheriffsHand.BlastDamage(d, fighter), fighter.Hp);
            Assert.AreEqual(own.MaxHp, own.Hp, "not its own side");
            Assert.Greater(far.Hp, far.MaxHp - SheriffsHand.BlastDamage(d, far), "not outside the circle");
            Assert.AreEqual(standing, house.Hp, "a building on the mark is not hurt");
            Assert.AreEqual(0, m.State.Hand.Fuses.Count);
        }

        [Test]
        public void ABlastThatFinishesAHeroIsAnOrdinaryDeathAndIsCounted()
        {
            var d = TestWorld.LoadDefs();
            d.hand.dynamite.stepPercent = new List<int> { 0, 0, 0 }; d.hand.dynamite.tempers = null; d.hand.dynamite.weakStepPercent = 0;
            var m = Alone(out var mine, out var theirs, d);
            Beside(theirs, mine, 4);
            theirs.StunTicks = mine.StunTicks = 100;
            theirs.Hp = 20;
            Use(m, 0, HandPower.Dynamite, TileOf(theirs));
            TestWorld.Run(m, d.hand.dynamite.fuseTicks);
            Assert.AreEqual(HeroMode.Dead, Teams.At(m.State, 1, 0).Mode);
            var e = m.State.Hand.Events[m.State.Hand.Events.Count - 1];
            Assert.AreEqual(HandEventKind.Blast, e.Kind);
            Assert.AreEqual(1, e.Killed);
            Assert.AreEqual(1, e.Heroes);
        }

        [Test]
        public void HeroesStepOutOnlySometimesAndByTheirOwnTemper()
        {
            var d = TestWorld.LoadDefs();
            var m = NewMatch(defs: d);
            var h = Teams.At(m.State, 1, 0);
            var u = Hero(m, 1, 0);
            h.Stance = HeroStance.Bold; int bold = SheriffsHand.StepPercent(m.State, d, h, u);
            h.Stance = HeroStance.Careful; int careful = SheriffsHand.StepPercent(m.State, d, h, u);
            Assert.Greater(careful, bold, "a careful hero more often");
            u.Hp = 1;
            Assert.Greater(SheriffsHand.StepPercent(m.State, d, h, u), careful, "and a hurt one more still");
            var seen = new HashSet<int>();
            u.Hp = u.MaxHp;
            for (int k = 0; k < d.morale.personalities.Count; k++) { m.State.Morale.Heroes[h.Index].Personality = k; seen.Add(SheriffsHand.StepPercent(m.State, d, h, u)); }
            Assert.Greater(seen.Count, 2, "personalities differ");
            foreach (int pct in seen) Assert.That(pct, Is.InRange(1, 99), "never always, never never");
        }

        [Test]
        public void AHeroThatMeansToStepsClearBeforeTheBlast()
        {
            var d = TestWorld.LoadDefs();
            d.hand.dynamite.stepPercent = new List<int> { 100, 100, 100 }; d.hand.dynamite.tempers = null;
            var m = Alone(out var mine, out var theirs, d);
            Beside(theirs, mine, 6);
            mine.StunTicks = 100;
            // The mark lands a tile off its middle, so it has a short way out.
            Use(m, 0, HandPower.Dynamite, new TilePos(TileOf(theirs).X + 1, TileOf(theirs).Y));
            TestWorld.Run(m, d.hand.dynamite.fuseTicks + 1);
            var e = m.State.Hand.Events[m.State.Hand.Events.Count - 1];
            Assert.AreEqual(HandEventKind.Blast, e.Kind);
            Assert.AreEqual(0, e.Heroes, "it was out in time");
        }

        // ---------------- Bugle ----------------

        [Test]
        public void TheBugleBringsTheHeroesInEarshotAndCostsNothing()
        {
            var m = Alone(out var mine, out var theirs);
            theirs.StunTicks = 1000;
            TestWorld.Run(m, 200); // out of the gate
            var at = new TilePos(TileOf(mine).X, TileOf(mine).Y - 7);
            var mark = Geo.TileCenter(at);
            if (SheriffsHand.Check(m.State, m.Defs, 0, HandPower.Bugle, at, 0) != HandResult.Ok) { at = new TilePos(TileOf(mine).X, TileOf(mine).Y + 7); mark = Geo.TileCenter(at); }
            long before = Geo.DistSq(mine.Pos, mark);
            int wood = m.State.Players[0].Wood, gold = m.State.Players[0].Gold;
            Use(m, 0, HandPower.Bugle, at);
            Assert.GreaterOrEqual(m.State.Players[0].Wood, wood);
            Assert.GreaterOrEqual(m.State.Players[0].Gold, gold);
            TestWorld.Run(m, 40);
            Assert.AreEqual(HeroMode.Group, Teams.At(m.State, 0, 0).Mode);
            Assert.Less(Geo.DistSq(mine.Pos, mark), before / 4, "it rode to the mark");
            TestWorld.Run(m, m.Defs.hand.bugle.rideTicks);
            Assert.AreEqual(0, m.State.Hand.Riders[0], "then it goes about its business");
        }

        [Test]
        public void TheBugleIsRefusedWithNobodyInEarshot()
        {
            var m = Alone(out _, out _);
            var tower = m.State.Buildings.Find(b => b.Owner == 0 && m.Defs.buildings[b.Def].laneTier == 1);
            Assert.AreEqual(HandResult.NobodyHears, Check(m, 0, HandPower.Bugle, tower.Origin));
        }

        [Test]
        public void AHeroPullingBackDoesNotAnswerTheBugle()
        {
            var m = Alone(out var mine, out _);
            m.State.Hand.BugleTicks[0] = 50; m.State.Hand.Riders[0] = 1; m.State.Hand.BugleAt[0] = new Vec2i(5000, 5000);
            var h = Teams.At(m.State, 0, 0);
            foreach (var busy in new[] { HeroMode.Retreat, HeroMode.Recall, HeroMode.Heal, HeroMode.Defend })
                Assert.IsFalse(SheriffsHand.Steer(m.State, h, busy, out _, out _), busy.ToString());
            Assert.IsTrue(SheriffsHand.Steer(m.State, h, HeroMode.Lane, out var mode, out var to));
            Assert.AreEqual(HeroMode.Group, mode);
            Assert.AreEqual(5000, to.X);
        }

        // ---------------- Last Round ----------------

        [Test]
        public void LastRoundStandsTheHeroUpAtItsHallForGoldAndItsNextWaitIsLonger()
        {
            var m = Alone(out _, out _);
            Assert.AreEqual(HandResult.NotDead, Check(m, 0, HandPower.LastRound, default(TilePos), 0));
            Fall(m, 0, 0);
            var h = Teams.At(m.State, 0, 0);
            int plain = h.RespawnTicks, price = SheriffsHand.LastRoundPrice(m.Defs, h), gold = m.State.Players[0].Gold;
            Use(m, 0, HandPower.LastRound, default(TilePos), 0);
            var u = Hero(m, 0, 0);
            Assert.IsNotNull(u, "up at once");
            Assert.AreEqual(u.MaxHp, u.Hp);
            Assert.IsTrue(Defence.InZone(m.State, m.Defs, 0, u.Pos), "at its Town Hall");
            Assert.That(m.State.Players[0].Gold, Is.InRange(gold - price * 1000, gold - price * 1000 + 2000));
            Fall(m, 0, 0);
            Assert.AreEqual(plain + m.Defs.hand.lastRound.nextWaitTicks, h.RespawnTicks, "the next wait is longer");
            h.RespawnTicks = 1; m.Tick();
            Fall(m, 0, 0);
            Assert.AreEqual(plain, h.RespawnTicks, "only the next one");
        }

        [Test]
        public void LastRoundCostsMoreTheMoreTheHeroOwns()
        {
            var m = NewMatch();
            var h = Teams.At(m.State, 0, 0);
            int bare = SheriffsHand.LastRoundPrice(m.Defs, h);
            h.Items.Add(m.Defs.shop.items.Count - 1);
            int dressed = SheriffsHand.LastRoundPrice(m.Defs, h);
            Assert.AreEqual(bare + m.Defs.shop.items[m.Defs.shop.items.Count - 1].price * m.Defs.hand.lastRound.worthPercent / 100, dressed);
            h.Level = 5;
            Assert.Greater(SheriffsHand.LastRoundPrice(m.Defs, h), dressed);
        }

        // ---------------- Refusals ----------------

        [Test]
        public void EachRefusalSaysWhyAndCostsNothing()
        {
            var m = Alone(out var mine, out var theirs);
            mine.Hp = mine.MaxHp / 2;
            var at = TileOf(mine);
            TestWorld.Give(m, 0, 0, 0, 0);
            Assert.AreEqual(HandResult.CannotAfford, Check(m, 0, HandPower.PatchUp, at));
            Assert.AreEqual(HandResult.CannotAfford, Check(m, 0, HandPower.Dynamite, at));
            TestWorld.Give(m, 0, 1000, 1000, 0);
            Assert.AreEqual(HandResult.OutOfMap, Check(m, 0, HandPower.Dynamite, new TilePos(-1, 2)));
            Assert.AreEqual(HandResult.OutOfSight, Check(m, 0, HandPower.Dynamite, m.State.Map.TownHalls[1]), "the far town");
            int wood = m.State.Players[0].Wood;
            Use(m, 0, HandPower.Dynamite, m.State.Map.TownHalls[1]);
            Assert.GreaterOrEqual(m.State.Players[0].Wood, wood, "a refused power is not paid for");
            Assert.AreEqual(0, m.State.Hand.Total);
            Use(m, 0, HandPower.Dynamite, at);
            Assert.AreEqual(HandResult.Cooling, Check(m, 0, HandPower.Dynamite, at));
            Assert.AreEqual(HandResult.Ok, Check(m, 0, HandPower.PatchUp, at), "each power has its own wait");
            Assert.AreEqual(HandResult.NoHero, Check(m, 0, HandPower.LastRound, at, 9));
            Fall(m, 0, 0);
            TestWorld.Give(m, 0, 0, 0, 0);
            Assert.AreEqual(HandResult.CannotAfford, Check(m, 0, HandPower.LastRound, at, 0));
            Assert.AreEqual(HandResult.NotHere, Check(m, 2, HandPower.Bugle, at));
        }

        [Test]
        public void TheShippedNumbersPassTheirOwnCheck()
        {
            var d = TestWorld.LoadDefs();
            Assert.IsEmpty(DefIndex.Validate(d).FindAll(e => e.StartsWith("hand")));
            d.hand.dynamite.fuseTicks = 0; d.hand.bots.Clear(); d.hand.bugle.cooldownTicks = 0;
            Assert.AreEqual(3, DefIndex.Validate(d).FindAll(e => e.StartsWith("hand")).Count);
        }

        // ---------------- Save, replay, LAN, log ----------------

        [Test]
        public void ASaveInTheMiddleOfAFuseLoadsAndPlaysOnAlikeBothWays()
        {
            var live = Session(5);
            while (live.Match.State.Tick < 2500 || live.Match.State.Hand.Fuses.Count == 0)
            {
                var s = live.Match.State;
                if (s.Tick >= 2500 && s.Tick % 7 == 0)
                {
                    TestWorld.Give(live.Match, 0, 900, 900, 900);
                    foreach (var u in s.Units) if (u.IsHero && u.Owner == 0) { live.Enqueue(new UseHand { Power = HandPower.Bugle, At = TileOf(u) }); live.Enqueue(new UseHand { Power = HandPower.Dynamite, At = TileOf(u) }); break; }
                }
                live.Step();
                Assert.Less(s.Tick, 6000, "somebody threw one");
            }
            var text = SaveFile.From(live).Write();
            StringAssert.Contains("\nhand=1\n", text);
            StringAssert.Contains("UseHand", text);
            var save = SaveFile.Parse(text);
            var notes = new List<string>();
            var loaded = Snapshot.Restore(save, TestWorld.LoadDefs(), notes);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum(), "as it was saved");
            for (int i = 0; i < 400; i++) { live.Step(); loaded.Step(); }
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum(), "and on from there");
        }

        [Test]
        public void AReplayUsesThePowersOnTheSameTicks()
        {
            var live = Session(6);
            for (int i = 0; i < 3500; i++) live.Step();
            int uses = 0;
            foreach (int n in live.Match.State.Hand.Uses) uses += n;
            Assert.Greater(uses, 0, "the bots used some");
            var replay = new Replay(SaveFile.Parse(SaveFile.From(live).Write()), TestWorld.LoadDefs());
            while (!replay.Advance(500)) { }
            Assert.IsTrue(replay.Matches);
        }

        [Test]
        public void AnOldSaveWithoutTheLineLoadsWithoutThePowers()
        {
            var live = Session(5, hand: false);
            for (int i = 0; i < 50; i++) live.Step();
            var text = SaveFile.From(live).Write();
            StringAssert.DoesNotContain("\nhand=", text);
            Assert.IsFalse(Snapshot.Restore(SaveFile.Parse(text), TestWorld.LoadDefs(), new List<string>()).Match.State.Hand.On);
        }

        [Test]
        public void TwoMachinesOnALanCarryThePowersInTheSameOrder()
        {
            var defs = TestWorld.LoadDefs();
            var all = new MatchSession[2]; var nets = new Lockstep[2];
            for (int i = 0; i < 2; i++)
            {
                all[i] = new MatchSession(MapLayout.Badlands, 8, 5, 0, defs, null, hand: true, oldGame: true) { EnemyBotOff = true };
                nets[i] = new Lockstep(new[] { 0, 1 }, i);
            }
            nets[0].Send = t => nets[1].Receive(0, t);
            nets[1].Send = t => nets[0].Receive(1, t);
            for (int round = 0; round < 900; round++)
                for (int i = 0; i < 2; i++)
                {
                    var s = all[i].Match.State;
                    if (round % 60 == 10)
                    {
                        // Both call on the same ground on the same round.
                        var u = HeroSystem.HeroUnit(s, Teams.At(s, i, 0));
                        if (u != null) { nets[i].Add(new UseHand { Player = i, Power = HandPower.Dynamite, At = TileOf(u) }); nets[i].Add(new UseHand { Player = i, Power = HandPower.Bugle, At = TileOf(u) }); }
                    }
                    nets[i].TryStep(all[i]);
                }
            while (all[0].Match.State.Tick < all[1].Match.State.Tick) if (!nets[0].TryStep(all[0])) break;
            while (all[1].Match.State.Tick < all[0].Match.State.Tick) if (!nets[1].TryStep(all[1])) break;
            Assert.Greater(all[0].Match.State.Tick, 700);
            Assert.AreEqual(all[0].Match.State.Tick, all[1].Match.State.Tick);
            Assert.AreEqual(all[0].Match.Checksum(), all[1].Match.Checksum());
            for (int p = 0; p < 2; p++) Assert.Greater(SheriffsHand.Uses(all[0].Match.State, p, HandPower.Dynamite), 0, "side " + p);
            Assert.AreEqual(-1, nets[0].DesyncPeer); Assert.AreEqual(-1, nets[1].DesyncPeer);
        }

        [Test]
        public void TheLogTellsEachUseAndEachBlast()
        {
            var session = new MatchSession(MapLayout.Badlands, 3, 5, 0, TestWorld.LoadDefs(), null, hand: true, oldGame: true);
            var lines = new List<string>();
            var log = new MatchLog(session, lines.Add);
            var u = Hero(session.Match, 0, 0);
            session.Enqueue(new UseHand { Power = HandPower.Dynamite, At = TileOf(u) });
            for (int i = 0; i < 40; i++) session.Step();
            log.Detach();
            Assert.IsTrue(lines.Exists(l => l.Contains("\"hand\"") && l.Contains("Dynamite")), "the use");
            Assert.IsTrue(lines.Exists(l => l.Contains("hand_blast")), "the blast");
        }

        // ---------------- The bot ----------------

        [Test]
        public void TheBotUsesAllFourAndAHardOneMoreThanAnEasyOne()
        {
            var byPower = new int[4]; int easy = 0, hard = 0;
            for (int seed = 1; seed <= 2; seed++)
            {
                var defs = TestWorld.LoadDefs();
                var m = new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5, Hand = true }, defs);
                var bots = new[] { new BotController(1, seed) { Level = BotLevels.Hard }, new BotController(0, seed + 7919) { Level = BotLevels.Easy } };
                var buffer = new List<Command>();
                while (m.State.Winner == Winner.None && m.State.Tick < 9000)
                {
                    if (m.State.Tick % MatchSession.BotThinkInterval == 0) foreach (var b in bots) { buffer.Clear(); b.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                    m.Tick();
                }
                for (int k = 0; k < 4; k++) { byPower[k] += m.State.Hand.Uses[4 + k]; easy += m.State.Hand.Uses[k]; hard += m.State.Hand.Uses[4 + k]; }
            }
            for (int k = 0; k < 4; k++) Assert.Greater(byPower[k], 0, ((HandPower)k).ToString());
            Assert.Greater(hard, easy * 2, "hard " + hard + ", easy " + easy);
        }
    }
}
