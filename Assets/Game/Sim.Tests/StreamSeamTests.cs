using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The seams the three parallel streams (lanes, team, tech) plug into: state, rules, tick, commands, checksum, validation.</summary>
    public class StreamSeamTests
    {
        sealed class UnknownCommand : Command { }

        [Test]
        public void EveryStreamHasItsStateAndRules()
        {
            var m = TestWorld.NewMatch();
            Assert.IsNotNull(m.State.Lane);
            Assert.IsNotNull(m.State.Team);
            Assert.IsNotNull(m.State.Tech);
            Assert.IsNotNull(m.Defs.lane);
            Assert.IsNotNull(m.Defs.team);
            Assert.IsNotNull(m.Defs.tech);
        }

        // A stream fills its block with numbers that must not be zero, so a missing block may fail its own validation,
        // but only with an error that starts with its prefix; any other error is a real fault.
        [Test]
        public void DefsWithoutTheNewBlocksStillLoad()
        {
            string json = File.ReadAllText("Assets/Game/Data/Resources/defs.json");
            string stripped = System.Text.RegularExpressions.Regex.Replace(json, "\"(lane|team|tech)\"\\s*:\\s*\\{[^{}]*\\}\\s*,?", "");
            Assert.AreNotEqual(json, stripped, "the shipped defs have the three blocks");

            GameDefs d = null;
            Assert.DoesNotThrow(() => d = JsonUtility.FromJson<GameDefs>(stripped));
            Assert.IsNotNull(d.lane);
            Assert.IsNotNull(d.team);
            Assert.IsNotNull(d.tech);

            foreach (var e in DefIndex.Validate(d))
                Assert.IsTrue(e.StartsWith("lane.") || e.StartsWith("team.") || e.StartsWith("tech."), "unexpected error: " + e);
        }

        [Test]
        public void AnUnknownCommandIsStillIgnored()
        {
            var with = TestWorld.NewMatch(seed: 3);
            var without = TestWorld.NewMatch(seed: 3);
            with.Enqueue(new UnknownCommand { Player = 0 });
            Assert.DoesNotThrow(() => TestWorld.Run(with, 5));
            TestWorld.Run(without, 5);
            Assert.AreEqual(without.Checksum(), with.Checksum());
        }

        [Test]
        public void TheShippedDefsValidate()
        {
            CollectionAssert.IsEmpty(DefIndex.Validate(TestWorld.LoadDefs()));
        }
    }
}
