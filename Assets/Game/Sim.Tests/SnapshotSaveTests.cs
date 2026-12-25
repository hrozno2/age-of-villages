using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // A save holds the match as it stood (a snapshot), so loading does not replay the past under today's rules: a match
    // loaded from its snapshot goes on exactly as the original (same build), and a save still loads after the defs change.
    public class SnapshotSaveTests
    {
        static string SaveText(MatchSession s) { return SaveFile.From(s).Write(); }

        static MatchSession LoadText(string text, GameDefs defs, List<string> notes = null)
        {
            var loaded = SaveFile.Load(SaveFile.Parse(text), defs, null, out var error, notes);
            Assert.IsNull(error, error);
            Assert.IsNotNull(loaded);
            return loaded;
        }

        // Steps both, both bots on, and checks they agree all along.
        static void StepTogether(MatchSession live, MatchSession loaded, int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                live.Step(); loaded.Step();
                if (i % 50 == 49 || i == ticks - 1)
                    Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum(), "diverged by tick " + live.Match.State.Tick);
            }
        }

        static string Snap(string saveText) { return saveText.Substring(saveText.IndexOf("\nsnapshot=", StringComparison.Ordinal) + 1); }

        // What the state at this tick has going on, for the coverage of the save points.
        static IEnumerable<string> Features(MatchState s)
        {
            if (s.Heroes.Any(h => h.Items.Count > 0)) yield return "hero items";
            if (s.Shop.Players.Any(p => p.Shelf.Count > 0)) yield return "shelf items";
            if (s.Shop.Players.Any(p => p.Wagon != null && p.Wagon.Cart != null)) yield return "wagon out";
            if (s.Fort.Sides.Any(f => f.Level > 0 && f.Gaps > 0)) yield return "town wall with a breach";
            if (s.Players.Any(p => p.MarketWood != 0 || p.MarketFood != 0)) yield return "market trades";
            if (s.Econ.Sides.Any(e => e.DiscountOn)) yield return "discount";
            if (s.Econ.Sides.Any(e => e.BountyTicks > 0 || e.HireTicks > 0) || s.Econ.Heroes.Any(h => h.ProvisionTicks > 0)) yield return "help running";
            if (s.Support.Sides.Any(x => x.Call != 0)) yield return "team call in flight";
            if (s.Econ.Sides.Any(e => e.FeastTicks > 0)) yield return "feast"; // loss-feedback round
            if (s.Stats.Sides.Any(x => x.FirstSoldiersTick >= 0 && x.HeroDeaths > 0 && x.EmptyWaves > 0)) yield return "stats";
            if (s.Shop.Players.Any(p => p.Stage.Any(x => x >= 1))) yield return "signature"; // hero paths round
            if (s.Shop.Buffs.Count > 0) yield return "path buff";
        }

        static readonly string[] AllFeatures =
        {
            "hero items", "shelf items", "wagon out", "town wall with a breach", "market trades", "discount", "help running", "team call in flight", "feast", "stats", "signature", "path buff",
        };

        [Test]
        public void ABadlandsMatchLoadedFromItsSnapshotGoesOnExactlyAsTheOriginal()
        {
            var defs = TestWorld.LoadDefs();
            var covered = new HashSet<string>();
            int points = 0;
            MatchSession live = null;
            // QA round: a feature one seed never shows (a wall breach, after units walk off their own new sites) is
            // looked for on the next seed.
            for (int seed = 3; seed <= 10 && (live == null || !AllFeatures.All(covered.Contains)); seed++)
            {
            live = new MatchSession(MapLayout.Badlands, seed, 5, 0, defs, oldGame: true) { BotPlaysHuman = true };
            while (live.Match.State.Winner == Winner.None && live.Match.State.Tick < 40000)
            {
                live.Step();
                var s = live.Match.State;
                if (s.Tick < 3000 || s.Tick % 250 != 0) continue;
                var now = Features(s).ToList();
                if (now.All(covered.Contains) && s.Tick % 3000 != 0) continue;
                // A save point: load it (with fresh defs, as a new session of the game would) and go on side by side.
                string text = SaveText(live);
                var notes = new List<string>();
                var loaded = LoadText(text, TestWorld.LoadDefs(), notes);
                Assert.IsEmpty(notes, "tick " + s.Tick + ": " + string.Join("; ", notes));
                Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum(), "tick " + s.Tick + " right after loading");
                Assert.AreEqual(Snap(text), Snap(SaveText(loaded)), "the loaded match saves the same snapshot");
                StepTogether(live, loaded, 600);
                foreach (var f in now) covered.Add(f);
                points++;
            }
            }
            TestContext.Progress.WriteLine("checked " + points + " save points; covered: " + string.Join(", ", covered));
            CollectionAssert.IsSubsetOf(AllFeatures, covered, "every feature was live at some save point");
            Assert.AreNotEqual(Winner.None, live.Match.State.Winner, "the match ended");

            // After the winner: the save loads ended, and stays ended.
            var ended = LoadText(SaveText(live), TestWorld.LoadDefs());
            Assert.AreEqual(live.Match.State.Winner, ended.Match.State.Winner);
            Assert.AreEqual(live.Match.Checksum(), ended.Match.Checksum());
            ended.Step();
            Assert.AreEqual(live.Match.Checksum(), ended.Match.Checksum());
        }

        [TestCase(MapLayout.OneLane)]
        [TestCase(MapLayout.ThreeLanes)]
        public void TheOldMapsSaveAndLoadTheirSnapshotToo(MapLayout layout)
        {
            var defs = TestWorld.LoadDefs();
            var live = new MatchSession(layout, 1, MatchSession.DefaultTeamSize(layout), 0, defs, oldGame: true) { BotPlaysHuman = true };
            for (int i = 0; i < 3000; i++) live.Step();
            var loaded = LoadText(SaveText(live), TestWorld.LoadDefs());
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
            StepTogether(live, loaded, 2000);
        }

        [Test]
        public void ACommandQueuedJustBeforeTheSaveIsAppliedAfterLoadingTheSnapshot()
        {
            var defs = TestWorld.LoadDefs();
            var live = new MatchSession(MapLayout.Badlands, 3, 5, 0, defs, oldGame: true);
            for (int i = 0; i < 400; i++) live.Step();
            int home = Targets.Home(live.Match.State);
            live.Enqueue(new SetTarget { Player = 0, TargetId = home });
            var loaded = LoadText(SaveText(live), defs);
            Assert.AreEqual(live.Recorded.Count, loaded.Recorded.Count, "the command log comes along");
            live.Step(); loaded.Step();
            Assert.AreEqual(home, loaded.Match.State.Players[0].TargetId);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
        }

        [Test]
        public void ASnapshotSaveStillReplaysForTheMatchReport()
        {
            var defs = TestWorld.LoadDefs();
            var live = new MatchSession(MapLayout.Badlands, 3, 5, 0, defs, oldGame: true) { BotPlaysHuman = true };
            for (int i = 0; i < 2000; i++) live.Step();
            var save = SaveFile.Parse(SaveText(live));
            Assert.IsTrue(save.HasSnapshot);
            var replayed = Replay.Run(save, defs, out var error);
            Assert.IsNull(error);
            Assert.AreEqual(live.Match.Checksum(), replayed.Match.Checksum());
        }

        [Test]
        public void AnOldFormatSaveLoadsByReplayAndSaysSoWhenItNoLongerFits()
        {
            var defs = TestWorld.LoadDefs();
            var live = new MatchSession(MapLayout.Badlands, 3, 5, 0, defs, oldGame: true) { BotPlaysHuman = true };
            for (int i = 0; i < 1500; i++) live.Step();
            var old = SaveFile.From(live);
            old.Snapshot = null;
            old.Version = 1;
            var parsed = SaveFile.Parse(old.Write());
            Assert.IsFalse(parsed.HasSnapshot);
            var loaded = SaveFile.Load(parsed, defs, out var error);
            Assert.IsNull(error);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());

            parsed.Checksum ^= 1; // what a change of rules does to an old save
            Assert.IsNull(SaveFile.Load(parsed, defs, out error));
            Assert.AreEqual(SaveFile.OlderVersionMessage, error);
            StringAssert.Contains("old-format", error);
        }

        // Today's defs with a building cost and a hero stat changed and one shop item removed (with every reference to
        // its id), as an update might ship them.
        static GameDefs ChangedDefs(string removedItem)
        {
            var d = TestWorld.LoadDefs();
            d.buildings[DefIndex.Building(d, "house")].costWood += 7;
            d.heroes[0].unit.damage += 5;
            d.heroes[1].unit.hp -= 40;
            d.shop.items.RemoveAt(d.shop.items.FindIndex(i => i.id == removedItem));
            StripId(d, removedItem, 0);
            return d;
        }

        // An update may make a building weaker, add a brew, or put an upgrade, a build or a perk in front of the others.
        [Test]
        public void ACoreGameSaveKeepsItsPicksWhenTheListsChange()
        {
            var defs = TestWorld.LoadDefs();
            var live = new MatchSession(MapLayout.Badlands, 3, 5, 0, defs) { BotPlaysHuman = true };
            for (int i = 0; i < 600; i++) live.Step();
            var st = live.Match.State.HouseRules;
            var r = live.Match.Defs.houseRules.stream;
            st.Upgraded.Clear(); st.Upgraded.Add(1); st.Upgraded.Add(1002);
            st.Researching.Clear(); st.Researching.Add(new UpgradeJob { Player = 1, Upgrade = 3, BuildingId = live.Match.State.Buildings[0].Id, Ticks = 50 });
            st.BoardPerks.Clear(); st.BoardPerks.Add(1000);
            int picked = st.BoardPick[1];
            Assert.GreaterOrEqual(picked, 0, "the bot picked a build");

            var changed = TestWorld.LoadDefs();
            var c = changed.houseRules.stream;
            c.upgrades.Insert(0, new StreamUpgrade { id = "new" });
            c.board.perks.Insert(0, new BoardOption { id = "new" });
            c.board.builds.Insert(0, new BoardBuild { id = "new" });
            c.brews.Add(c.brews[0]);
            foreach (var b in changed.buildings) b.hp = Math.Max(1, b.hp - 5);
            var ls = LoadText(SaveText(live), changed).Match.State;
            CollectionAssert.AreEqual(new[] { 2, 1003 }, ls.HouseRules.Upgraded);
            Assert.AreEqual(4, ls.HouseRules.Researching[0].Upgrade);
            CollectionAssert.AreEqual(new[] { 1001 }, ls.HouseRules.BoardPerks);
            Assert.AreEqual(picked + 1, ls.HouseRules.BoardPick[1]);
            Assert.AreEqual(r.brews.Count + 1, ls.HouseRules.Spoils[0].Stock.Count);
        }

        static void StripId(object o, string id, int depth)
        {
            if (o == null || depth > 12 || o is string || o.GetType().IsPrimitive || o.GetType().IsEnum) return;
            if (o is List<string> strings) { strings.RemoveAll(x => x == id); return; }
            if (o is IList list) { foreach (var e in list) StripId(e, id, depth + 1); return; }
            foreach (var f in o.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (f.FieldType == typeof(string) && (string)f.GetValue(o) == id && f.Name != "id") f.SetValue(o, null);
                else StripId(f.GetValue(o), id, depth + 1);
            }
        }

        [Test]
        public void ASaveLoadsAndPlaysOnUnderChangedDefs()
        {
            var defs = TestWorld.LoadDefs();
            var live = new MatchSession(MapLayout.Badlands, 3, 5, 0, defs, oldGame: true) { BotPlaysHuman = true };
            while (live.Match.State.Tick < 5000 || !live.Match.State.Heroes.Any(h => h.Items.Count > 0)) live.Step();
            var s = live.Match.State;
            // Remove an item a hero owns, and one before it in the list too would shift the rest: take the owned one.
            int owned = s.Heroes.First(h => h.Items.Count > 0).Items[0];
            string removed = defs.shop.items[owned].id;
            int heroesWith = s.Heroes.Count(h => h.Items.Contains(owned));
            string text = SaveText(live);

            var changed = ChangedDefs(removed);
            var notes = new List<string>();
            var loaded = LoadText(text, changed, notes);
            TestContext.Progress.WriteLine("notes: " + string.Join("; ", notes));
            Assert.IsTrue(notes.Any(n => n.Contains("'" + removed + "'")), "the removed item is noted");
            var ls = loaded.Match.State;
            Assert.AreEqual(s.Tick, ls.Tick);
            Assert.AreEqual(s.Buildings.Count, ls.Buildings.Count, "every building came along");
            Assert.AreEqual(s.Players[0].Gold, ls.Players[0].Gold);
            foreach (var h in ls.Heroes)
                foreach (int item in h.Items)
                    Assert.That(item, Is.InRange(0, changed.shop.items.Count - 1));
            // The items that stayed keep their ids, though their indexes moved.
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var before = s.Heroes[i].Items.Where(x => x != owned).Select(x => defs.shop.items[x].id).ToList();
                var after = ls.Heroes[i].Items.Select(x => changed.shop.items[x].id).ToList();
                CollectionAssert.AreEqual(before, after, "hero " + i + "'s items");
            }
            Assert.Greater(heroesWith, 0);

            for (int i = 0; i < 3000 && ls.Winner == Winner.None; i++) loaded.Step();
            Assert.Greater(ls.Tick, s.Tick + 1000, "it plays on");

            // Saved again under the new defs, it now loads exactly.
            var again = LoadText(SaveText(loaded), changed);
            Assert.AreEqual(loaded.Match.Checksum(), again.Match.Checksum());
            StepTogether(loaded, again, 300);
        }

        [Test]
        public void ASaveWithAnUnknownKeyAndAMissingKeyLoads()
        {
            var defs = TestWorld.LoadDefs();
            var live = new MatchSession(MapLayout.Badlands, 3, 5, 0, defs, oldGame: true) { BotPlaysHuman = true };
            for (int i = 0; i < 2500; i++) live.Step();
            var lines = SaveText(live).Split('\n').ToList();
            int state = lines.IndexOf("state {");
            Assert.Greater(state, 0);
            lines.Insert(state + 1, " FutureField=12");
            lines.Insert(state + 2, " FutureBlock {");
            lines.Insert(state + 3, "  X=1");
            lines.Insert(state + 4, " }");
            lines.Insert(state + 5, " FutureList [table A B");
            lines.Insert(state + 6, "  1 2");
            lines.Insert(state + 7, " ]");
            // Player 0's food is missing: it takes a new match's value.
            int players = lines.FindIndex(state, l => l == " Players [");
            int food = lines.FindIndex(players, l => l.Trim().StartsWith("Food=", StringComparison.Ordinal));
            lines.RemoveAt(food);
            lines.Insert(0, "someNewTopKey=1");
            lines.Insert(1, "cmd=10 b SomeFutureCommand Player=0 Strength=3");
            Assert.AreEqual(1, SaveFile.Parse(SaveFile.Reseal(string.Join("\n", lines))).SkippedCommands, "a command this build lacks is skipped");

            var notes = new List<string>();
            var loaded = LoadText(SaveFile.Reseal(string.Join("\n", lines)), defs, notes);
            Assert.IsTrue(notes.Any(n => n.Contains("FutureField")), string.Join("; ", notes));
            var fresh = new MatchSession(MapLayout.Badlands, 3, 5, 0, defs, oldGame: true);
            Assert.AreNotEqual(fresh.Match.State.Players[0].Food, live.Match.State.Players[0].Food, "the live town's food has moved");
            Assert.AreEqual(fresh.Match.State.Players[0].Food, loaded.Match.State.Players[0].Food);
            Assert.AreEqual(live.Match.State.Players[1].Food, loaded.Match.State.Players[1].Food);
            Assert.AreEqual(live.Match.State.Players[0].Wood, loaded.Match.State.Players[0].Wood);
            for (int i = 0; i < 500; i++) loaded.Step();
            Assert.AreEqual(3000, loaded.Match.State.Tick);
        }

        // Up to version 2 a save named its rules: the core game was one of them, "stream", and a match without it is of the old game.
        [TestCase("stream", true)]
        [TestCase("eclipse+stream", true)]
        [TestCase("gold_rush", false)]
        [TestCase(null, false)]
        public void ASaveThatNamesItsRulesLoads(string rules, bool core)
        {
            var defs = TestWorld.LoadDefs();
            var live = new MatchSession(MapLayout.OneLane, 3, 1, 0, defs, oldGame: !core) { BotPlaysHuman = true };
            for (int i = 0; i < 1500; i++) live.Step();
            string text = SaveText(live).Replace("oldGame=1\n", "").Replace("version=3\n", "version=2\n" + (rules == null ? "" : "houseRules=" + rules + "\n"));
            StringAssert.StartsWith("version=2\n", text);
            var loaded = LoadText(SaveFile.Reseal(text), defs);
            Assert.AreEqual(core, Stream.On(loaded.Match.State));
            StepTogether(live, loaded, 200);
            Assert.AreEqual(core, Stream.On(LoadText(SaveText(loaded), defs).Match.State), "and saved again");
        }

        [Test]
        public void ASaveIsPlainPortableText()
        {
            var defs = TestWorld.LoadDefs();
            var live = new MatchSession(MapLayout.Badlands, 3, 5, 0, defs, oldGame: true) { BotPlaysHuman = true };
            for (int i = 0; i < 1000; i++) live.Step();
            var save = SaveFile.From(live);
            save.Extras["camera"] = "1.5,2,24";
            string text = save.Write();
            Assert.IsFalse(text.Contains("\r"));
            Assert.IsFalse(text.Contains("/") && text.Contains("Users"), "no paths");
            Assert.AreEqual(text, SaveFile.Parse(text).Write(), "parse and write give the same text");
            Assert.AreEqual(text, SaveFile.Parse(text.Replace("\n", "\r\n")).Write(), "Windows line ends read the same");
            Assert.AreEqual("1.5,2,24", SaveFile.Parse(text).Extra("camera"));
        }
    }
}
