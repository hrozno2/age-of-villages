using System;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Measuring only: BAL_SET variants ("a=1|a=2") on every map of BAL_MAPS ("Badlands:4,Splitwater:2"), the same seeds each.
    public class ZzStepUp
    {
        [Test, Explicit]
        public void Batch()
        {
            var spec = BalanceHarness.FromEnv();
            var sets = (spec.Set ?? "").Split('|');
            int errors = 0;
            foreach (var map in Environment.GetEnvironmentVariable("BAL_MAPS").Split(','))
                foreach (var set in sets)
                {
                    spec.Layout = (MapLayout)Enum.Parse(typeof(MapLayout), map.Split(':')[0]);
                    spec.Seeds = int.Parse(map.Split(':')[1]);
                    spec.Set = set.Length > 0 ? set : null;
                    var table = BalanceHarness.Table(spec, BalanceHarness.Run(spec));
                    System.IO.File.AppendAllText(Environment.GetEnvironmentVariable("BAL_OUT"), table.Text + "\n");
                    errors += table.Errors;
                }
            Assert.AreEqual(0, errors, "matches threw");
        }
    }
}
