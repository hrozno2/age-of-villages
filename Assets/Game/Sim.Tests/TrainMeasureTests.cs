using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // The railway's measuring harness: the same Badlands bot matches with the train and without it. Writes each pair
    // and a summary (end minute, winner, hits per run, hero deaths to the train, creeps killed per side) to the test
    // output. Explicit: run it by name (Tools/sim-test.sh --filter "FullyQualifiedName~TrainMeasureTests" --logger "console;verbosity=detailed").
    public class TrainMeasureTests
    {
        [Test, Explicit]
        public void TheTrainIsMeasuredAgainstNoTrain()
        {
            var runs = new[] { (1, 1, 2), (2, 2, 3), (3, 3, 4), (4, 4, 5), (5, 5, 6), (1, 2, 1), (6, 6, 7), (7, 7, 8) };
            int sameWinner = 0, minutesOn = 0, minutesOff = 0, hits = 0, trainRuns = 0, heroDeaths = 0, heroHits = 0, swing = 0, creeps = 0;
            int wins0On = 0, wins0Off = 0;
            foreach (var (seed, a, b) in runs)
            {
                var on = BadlandsTeamMeasureTests.Run(seed, a, b);
                var off = TestWorld.LoadDefs();
                off.train.enabled = false;
                var no = BadlandsTeamMeasureTests.Run(seed, a, b, defs: off);
                TestContext.Out.Write("TRAIN  " + on.Text + "NO TRAIN  " + no.Text + "\n");
                Assert.AreNotEqual(Winner.None, on.Winner);
                if (on.Winner == no.Winner) sameWinner++;
                if (on.Winner == Winner.Player0) wins0On++;
                if (no.Winner == Winner.Player0) wins0Off++;
                minutesOn += on.Tick; minutesOff += no.Tick;
                hits += on.TrainHits; trainRuns += on.TrainRuns; heroDeaths += on.TrainHeroDeaths; heroHits += on.TrainHeroHits;
                swing += on.TrainSwing; creeps += on.TrainCreeps0 + on.TrainCreeps1;
            }
            int n = runs.Length;
            TestContext.Out.WriteLine("SUMMARY " + n + " matches: same winner " + sameWinner + "/" + n + "; p0 wins with train " + wins0On + ", without " + wins0Off
                + "; mean length " + minutesOn / n / 60 / 10.0 + " min with train, " + minutesOff / n / 60 / 10.0 + " without"
                + "; hits/run " + hits * 10 / System.Math.Max(1, trainRuns) / 10.0 + "; heroes hit " + heroHits + " (" + heroHits * 10 / System.Math.Max(1, trainRuns) / 10.0 + "/run), killed " + heroDeaths
                + " (" + heroDeaths * 10 / n / 10.0 + "/match); creeps killed " + creeps + ", swing " + swing * 10 / System.Math.Max(1, trainRuns) / 10.0 + " creeps/run");
        }
    }
}
