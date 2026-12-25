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
        // but only with an error that starts with its prefix; any other error is a real fault. The stone
        // prices name the Town Hall's levels, which are in "tech".
        [Test]
        public void DefsWithoutTheNewBlocksStillLoad()
        {
            string json = File.ReadAllText("Assets/Game/Data/Resources/defs.json");
            string stripped = json;
            foreach (var key in new[] { "lane", "team", "tech" })
                stripped = RemoveBlock(stripped, key);
            foreach (var key in new[] { "lane", "team", "tech" })
                Assert.AreEqual(-1, TopLevelKeyAt(stripped, key), "the top-level " + key + " block is gone from the stripped text");

            GameDefs d = null;
            Assert.DoesNotThrow(() => d = JsonUtility.FromJson<GameDefs>(stripped));
            Assert.IsNotNull(d.lane);
            Assert.IsNotNull(d.team);
            Assert.IsNotNull(d.tech);

            foreach (var e in DefIndex.Validate(d))
                Assert.IsTrue(e.StartsWith("lane.") || e.StartsWith("team.") || e.StartsWith("tech.") || e.Contains("stone.prices: 'hall"), "unexpected error: " + e);
        }

        // The index of the quote that opens the top-level "key" (brace depth 1), or -1. Keys of the same name nested
        // deeper (a roster entry's "lane", say) do not count. Strings are skipped so a brace in one cannot confuse the depth.
        static int TopLevelKeyAt(string json, string key)
        {
            string quoted = "\"" + key + "\"";
            int depth = 0;
            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '"')
                {
                    if (depth == 1 && string.CompareOrdinal(json, i, quoted, 0, quoted.Length) == 0)
                    {
                        int after = i + quoted.Length;
                        while (after < json.Length && char.IsWhiteSpace(json[after])) after++;
                        if (after < json.Length && json[after] == ':') return i;
                    }
                    for (i++; i < json.Length && json[i] != '"'; i++) if (json[i] == '\\') i++;
                }
                else if (c == '{' || c == '[') depth++;
                else if (c == '}' || c == ']') depth--;
            }
            return -1;
        }

        // Removes the top-level "key": { ... } member, matching braces so nested objects go too, with its trailing comma.
        static string RemoveBlock(string json, string key)
        {
            int at = TopLevelKeyAt(json, key);
            Assert.GreaterOrEqual(at, 0, "the shipped defs have the " + key + " block");
            int open = json.IndexOf('{', at);
            int depth = 0, end = open;
            for (; end < json.Length; end++)
            {
                if (json[end] == '{') depth++;
                else if (json[end] == '}' && --depth == 0) break;
            }
            end++;
            while (end < json.Length && (json[end] == ',' || char.IsWhiteSpace(json[end]))) end++;
            return json.Substring(0, at) + json.Substring(end);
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
