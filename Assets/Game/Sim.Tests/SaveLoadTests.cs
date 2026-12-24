using System.Diagnostics;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // A save's command log is a replay: the setup plus every human-side command with its tick. Re-running it (old-format
    // saves, the match report) must land on the same state, checked by the checksum. Snapshots: SnapshotSaveTests.
    public class SaveLoadTests
    {
        static MatchSession NewSession(GameDefs defs, int seed = 3)
        {
            return new MatchSession(MapLayout.Badlands, seed, 5, 0, defs, oldGame: true);
        }

        // Scripted human input on top of the human-side bot: a few direct commands on fixed ticks.
        static void Script(MatchSession s)
        {
            int t = s.Match.State.Tick;
            if (t == 5) s.Enqueue(new SetHeroStance { Player = 0, Hero = 1, Stance = HeroStance.Bold });
            if (t == 333) s.Enqueue(new SetHeroFocus { Player = 0, Hero = 2, Focus = HeroFocus.Hunt });
            if (t == 1200) s.Enqueue(new SetTarget { Player = 0, TargetId = Targets.Home(s.Match.State) });
            if (t == 1201) s.Enqueue(new SetTarget { Player = 0, TargetId = Targets.EnemyTown(s.Match.State) });
            if (t % 700 == 13) s.Enqueue(new Trade { Player = 0, MarketId = 999, Give = Resource.Gold, Get = Resource.Wood });
        }

        static MatchSession Load(MatchSession live, GameDefs defs)
        {
            var text = SaveFile.From(live).Write();
            var loaded = Replay.Run(SaveFile.Parse(text), defs, out var error);
            Assert.IsNull(error, error);
            return loaded;
        }

        [Test]
        public void SavedMatchLoadsToTheSameStateAndStaysTheSame()
        {
            var defs = TestWorld.LoadDefs();
            var live = NewSession(defs);
            live.BotPlaysHuman = true;
            for (int i = 0; i < 3000; i++) { Script(live); live.Step(); }
            Assert.Greater(live.Recorded.Count, 20, "the human side gave commands");

            var loaded = Load(live, defs);
            Assert.AreEqual(live.Match.State.Tick, loaded.Match.State.Tick);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());

            // Go on with the same scripted input on both (the human-side bot stays off: its own memory is not saved).
            live.BotPlaysHuman = false;
            for (int i = 0; i < 1500; i++)
            {
                Script(live); Script(loaded);
                if (i == 100) { live.Enqueue(new SetHeroStance { Player = 0, Hero = 0, Stance = HeroStance.Careful }); loaded.Enqueue(new SetHeroStance { Player = 0, Hero = 0, Stance = HeroStance.Careful }); }
                live.Step(); loaded.Step();
            }
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());

            // A save of the loaded match carries the whole history.
            var again = Load(loaded, defs);
            Assert.AreEqual(loaded.Match.Checksum(), again.Match.Checksum());
        }

        [Test]
        public void ACommandQueuedJustBeforeTheSaveIsAppliedAfterLoading()
        {
            var defs = TestWorld.LoadDefs();
            var live = NewSession(defs);
            for (int i = 0; i < 400; i++) live.Step();
            int home = Targets.Home(live.Match.State);
            live.Enqueue(new SetTarget { Player = 0, TargetId = home }); // applied on the next tick, after the save

            var loaded = Load(live, defs);
            Assert.AreNotEqual(home, loaded.Match.State.Players[0].TargetId);
            for (int i = 0; i < 300; i++) { live.Step(); loaded.Step(); }
            Assert.AreEqual(home, loaded.Match.State.Players[0].TargetId);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
        }

        [Test]
        public void ASaveThatDoesNotFitThisBuildIsRefused()
        {
            var defs = TestWorld.LoadDefs();
            var live = NewSession(defs);
            for (int i = 0; i < 200; i++) live.Step();
            var save = SaveFile.Parse(SaveFile.From(live).Write());
            save.Checksum ^= 1;
            Assert.IsNull(Replay.Run(save, defs, out var error));
            Assert.AreEqual(SaveFile.OlderVersionMessage, error);

            var old = SaveFile.Parse(SaveFile.From(live).Write());
            old.Version = SaveFile.CurrentVersion + 1; // a format this build does not know
            Assert.IsNull(Replay.Run(old, defs, out error));
            Assert.AreEqual(SaveFile.OlderVersionMessage, error);
        }

        [Test]
        public void ATwentyMinuteMatchReplaysInSeconds()
        {
            var defs = TestWorld.LoadDefs();
            var live = NewSession(defs, 5);
            live.BotPlaysHuman = true;
            var playing = Stopwatch.StartNew();
            while (live.Match.State.Tick < 12000 && live.Match.State.Winner == Winner.None) live.Step();
            playing.Stop();
            var save = SaveFile.Parse(SaveFile.From(live).Write());
            var clock = Stopwatch.StartNew();
            var loaded = Replay.Run(save, defs, out var error);
            clock.Stop();
            Assert.IsNull(error);
            TestContext.Progress.WriteLine("Replayed " + save.Tick + " ticks (" + save.Commands.Count + " commands) in " + clock.ElapsedMilliseconds + " ms");
            // QA round: the bound follows the machine's load (the replay does the live match's work again, so it may take
            // up to three times as long as playing it did, and never fails under 20 s); a fixed bound failed on a busy box.
            Assert.Less(clock.ElapsedMilliseconds, System.Math.Max(20000, playing.ElapsedMilliseconds * 3));
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
        }
    }
}
