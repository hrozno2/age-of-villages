using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class MatchLogTests
    {
        [Test]
        public void TheLogRegeneratedFromASaveEqualsTheLiveLog()
        {
            var defs = TestWorld.LoadDefs();
            var live = new MatchSession(MapLayout.Badlands, 4, 5, 0, defs, oldGame: true);
            live.BotPlaysHuman = true;
            var liveLines = new List<string>();
            new MatchLog(live, liveLines.Add);
            while (live.Match.State.Winner == Winner.None && live.Match.State.Tick < 30000)
            {
                if (live.Match.State.Tick == 77) live.Enqueue(new SetHeroStance { Player = 0, Hero = 3, Stance = HeroStance.Bold });
                live.Step();
            }

            var replayLines = new List<string>();
            var loaded = Replay.Run(SaveFile.Parse(SaveFile.From(live).Write()), defs, s => new MatchLog(s, replayLines.Add), out var error);
            Assert.IsNull(error);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
            Assert.AreEqual(liveLines.Count, replayLines.Count);
            for (int i = 0; i < liveLines.Count; i++) Assert.AreEqual(liveLines[i], replayLines[i], "line " + i);

            var kinds = new Dictionary<string, int>();
            foreach (var l in liveLines)
            {
                int a = l.IndexOf("\"e\":\"") + 5;
                string k = l.Substring(a, l.IndexOf('"', a) - a);
                kinds[k] = kinds.TryGetValue(k, out var n) ? n + 1 : 1;
            }
            foreach (var kind in new[] { "start", "cmd", "built", "wave", "snapshot", "hero_died", "hero_level", "end" })
                Assert.IsTrue(kinds.ContainsKey(kind), "the log has " + kind + " events");
            var summary = "";
            foreach (var kv in kinds) summary += kv.Key + "=" + kv.Value + " ";
            TestContext.Progress.WriteLine(summary);
        }
    }
}
