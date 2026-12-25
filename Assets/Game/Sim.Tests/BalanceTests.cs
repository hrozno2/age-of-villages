using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // QA round: the balance batch (explicit; run with Tools/balance.sh) and the bot levels' rules.
    public class BalanceTests
    {
        [Test, Explicit("long: run with Tools/balance.sh")]
        public void BalanceBatch()
        {
            var spec = BalanceHarness.FromEnv();
            var path = Environment.GetEnvironmentVariable("BAL_OUT");
            int errors = 0;
            foreach (var set in (spec.Set ?? "").Split('|')) // several variants on the same seeds: one table each
            {
                spec.Set = set.Length > 0 ? set : null;
                var table = BalanceHarness.Table(spec, BalanceHarness.Run(spec));
                TestContext.Progress.WriteLine(table.Text);
                if (!string.IsNullOrEmpty(path)) System.IO.File.AppendAllText(path, table.Text + "\n");
                errors += table.Errors;
            }
            Assert.AreEqual(0, errors, "matches threw");
        }

        static (BotController bot, Match m) Badlands(string level, int seed = 3)
        {
            var defs = TestWorld.LoadDefs();
            var m = new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5 }, defs);
            return (new BotController(1, seed) { Level = level }, m);
        }

        [Test]
        public void TheNormalLevelPlaysExactlyAsTheBotWithNoLevel()
        {
            var a = Badlands(null); var b = Badlands(BotLevels.Normal);
            var other = new[] { new BotController(0, 11), new BotController(0, 11) };
            var buf = new List<Command>();
            for (int t = 0; t < 3000; t++)
            {
                if (t % 10 == 0)
                {
                    buf.Clear(); a.bot.Think(a.m, buf); other[0].Think(a.m, buf); foreach (var c in buf) a.m.Enqueue(c);
                    buf.Clear(); b.bot.Think(b.m, buf); other[1].Think(b.m, buf); foreach (var c in buf) b.m.Enqueue(c);
                }
                a.m.Tick(); b.m.Tick();
            }
            Assert.AreEqual(a.m.Checksum(), b.m.Checksum());
        }

        [Test]
        public void TheNewPlayerBuildsSoldiersLateForgetsTheFeastAndLeavesGoldIdle()
        {
            var (bot, m) = Badlands(BotLevels.NewPlayer);
            var l = BotLevels.Get(m.Defs, BotLevels.NewPlayer);
            Assert.IsNotNull(l);
            var buf = new List<Command>();
            int soldiersEarly = 0, feasts = 0, thinksWithCommands = 0, thinks = 0;
            for (int t = 0; t < l.soldiersFromTicks; t++)
            {
                if (t % 10 == 0)
                {
                    long gold = m.State.Players[1].Gold;
                    buf.Clear(); bot.Think(m, buf); thinks++;
                    long spent = buf.Sum(c => BotLevels.GoldOf(m.State, m.Defs, 1, c));
                    if (spent > 0) Assert.GreaterOrEqual(gold - spent, l.idleGold * 1000L, "never spends below its idle gold");
                    if (buf.Count > 0) thinksWithCommands++;
                    foreach (var c in buf)
                    {
                        if (c is PlaceBuilding pb && BotLevels.IsSoldierBuilding(m.Defs, pb.Def)) soldiersEarly++;
                        if (c is Feast) feasts++;
                        Assert.IsFalse(c is SendSupplyWagon, "no wagon");
                        m.Enqueue(c);
                    }
                }
                m.Tick();
            }
            Assert.AreEqual(0, soldiersEarly, "no soldier building before " + l.soldiersFromTicks);
            Assert.AreEqual(0, feasts);
            Assert.Less(thinksWithCommands, thinks / l.thinkEvery + 1, "thinks only every " + l.thinkEvery + "th time");
        }

        [Test]
        public void TheBotLevelIsKeptInASaveAndItsReplay()
        {
            var defs = TestWorld.LoadDefs();
            var live = new MatchSession(MapLayout.Badlands, 3, 5, 0, defs, null, botLevel: BotLevels.Easy, oldGame: true);
            for (int i = 0; i < 400; i++) live.Step();
            var text = SaveFile.From(live).Write();
            var save = SaveFile.Parse(text);
            Assert.AreEqual(BotLevels.Easy, save.BotLevel);
            var loaded = SaveFile.Load(save, TestWorld.LoadDefs(), null, out var error, null);
            Assert.IsNull(error, error);
            Assert.AreEqual(BotLevels.Easy, loaded.BotLevel);
            var replayed = Replay.Run(SaveFile.Parse(text), TestWorld.LoadDefs(), out error);
            Assert.IsNull(error, error);
            Assert.AreEqual(live.Match.Checksum(), replayed.Match.Checksum());
            for (int i = 0; i < 200; i++) { live.Step(); loaded.Step(); }
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum(), "the loaded match plays on as the live one");
            Assert.IsFalse(SaveFile.From(new MatchSession(MapLayout.Badlands, 3, 5, 0, defs, oldGame: true)).Write().Contains("botLevel="), "no level, no line");
        }

        [Test]
        public void DefsOverridesSetFieldsAndListEntriesById()
        {
            var d = TestWorld.LoadDefs();
            BalanceHarness.Override(d, "shopLoop.pick.markItems=2; shopLoop.paths[rawhide].signature.effects[0].full=7");
            Assert.AreEqual(2, d.shopLoop.pick.markItems);
            Assert.AreEqual(7, d.shopLoop.paths.First(p => p.id == "rawhide").signature.effects[0].full);
            Assert.Throws<FormatException>(() => BalanceHarness.Override(d, "shopLoop.nothing=1"));
        }
    }
}
