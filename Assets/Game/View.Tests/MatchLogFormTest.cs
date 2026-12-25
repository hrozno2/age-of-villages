using System;
using System.Collections.Generic;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;

namespace AgeOfVillages.View.Tests
{
    // Wish 340: a sent match log arrives by itself: the form's text says how the match went, stays short enough for
    // GitHub's sign-in page and holds nothing private.
    public class MatchLogFormTest
    {
        static MatchSession Core(MapLayout map, int seed, string mine, string theirs, GameDefs defs)
        {
            return new MatchSession(map, seed, MatchSession.DefaultTeamSize(map), 0, defs, races: new[] { mine, theirs }, houseRules: Stream.Id) { BotPlaysHuman = true };
        }

        static string Body(string url) { return Uri.UnescapeDataString(url.Substring(url.IndexOf("&body=", StringComparison.Ordinal) + 6)); }

        [Test, Timeout(300000)]
        public void TheFormTellsHowTheMatchWentFromEitherSide()
        {
            var session = Core(MapLayout.Badlands, 30765, "human", "orc", DefsLoader.Load());
            var log = new MatchLog(session, line => { });
            while (session.Match.State.Winner == Winner.None && session.Match.State.Tick < 7300) session.Step();
            log.LastError = BugReport.ErrorLine(7000, "NullReferenceException: Object reference not set", "AgeOfVillages.View.HudController.Update () (at <0>:0)");
            string mine = Body(BugReport.LogUrl(session, "match-x.jsonl", "0.4.0", "Windows 11  (10.0.26100) 64bit", log, 0));
            string theirs = Body(BugReport.LogUrl(session, "match-x.jsonl", "0.4.0", "Mac OS X 27.2.1", log, 1));
            TestContext.WriteLine(mine + "\n==========\n" + theirs);

            StringAssert.Contains("Version: 0.4.0\nSystem: Windows 11  (10.0.26100) 64bit\nMap: Badlands, seed 30765\nYou: Humans, play style ", mine);
            StringAssert.Contains("The other side: Orcs, play style ", mine);
            StringAssert.Contains("You: Orcs, play style ", theirs);
            StringAssert.Contains("Last error: NullReferenceException at 11:40 in View.HudController.Update\n", mine);
            StringAssert.Contains("\n3:00 gold ", mine);
            StringAssert.Contains("\n6:00 gold ", mine);
            var s = session.Match.State;
            var now = MatchPoint.Of(s, session.Match.Defs);
            StringAssert.Contains(", towers " + now.Towers[0] + " / " + now.Towers[1] + ", heroes killed " + now.Kills[0] + " / " + now.Kills[1] + "\n", mine);
            Assert.AreEqual(MatchStats.Of(s, 1).HeroDeaths, now.Kills[0], "my kills are the other side's fallen heroes");
            Assert.Greater(now.Towers[0] + now.Towers[1], 0);
        }

        [Test]
        public void WhoWonIsSaidFromThePlayersOwnSide()
        {
            var session = Core(MapLayout.Badlands, 7, "human", "orc", DefsLoader.Load());
            var log = new MatchLog(session, line => { });
            session.Enqueue(new Resign { Player = 0 });
            for (int i = 0; i < 20; i++) session.Step();
            StringAssert.Contains(", you gave up\n", Body(BugReport.LogUrl(session, "m", "1", "x", log, 0)));
            StringAssert.Contains(", you won\n", Body(BugReport.LogUrl(session, "m", "1", "x", log, 1)));
        }

        [Test]
        public void TheFinalBattleOfFiveTownsIsToldAsYouAgainstTheCity()
        {
            var defs = DefsLoader.Load();
            var session = new MatchSession(MapLayout.BlackSpire, 3, defs.siege.teamSize, 0, defs, houseRules: Stream.Id) { BotPlaysHuman = true };
            var log = new MatchLog(session, line => { });
            for (int i = 0; i < 20; i++) session.Step();
            string body = Body(BugReport.LogUrl(session, "m", "1", "x", log));
            StringAssert.Contains("Map: The Black Spire, seed 3\nYou: Humans, ", body);
            StringAssert.Contains("Length: 0:02, not finished\nHow it went (you / the other side):\n0:02 gold ", body);
        }

        // Two hours of match with a town full of gold, the longest names there are, umlauts and quotes, on every map.
        [Test]
        public void TheLongestTextStillFitsGitHubsSignInPage()
        {
            var defs = DefsLoader.Load();
            var race = defs.races.races.OrderByDescending(r => r.name.Length).First();
            race.name = "Äöü \"" + race.name + "\" ß";
            var style = BuildBoard.Rules(defs).builds.OrderByDescending(b => b.name.Length).First();
            style.name = "Äöü \"" + style.name + "\" ß";
            string longest = "";
            foreach (MapLayout map in Enum.GetValues(typeof(MapLayout)))
            {
                if (MapGenerator.Seats(map) > 2) continue;
                var session = Core(map, int.MaxValue, race.id, race.id, defs);
                var log = new MatchLog(session, line => { });
                var s = session.Match.State;
                s.HouseRules.BoardPick = new[] { BuildBoard.Rules(defs).builds.IndexOf(style), BuildBoard.Rules(defs).builds.IndexOf(style) };
                s.Tick = 72000 + 599;
                for (int t = 600; t < s.Tick; t += 600) log.Run.Add(new MatchPoint { Tick = t, Gold = new[] { 99999, 99999 }, Towers = new[] { 12, 12 }, Kills = new[] { 199, 199 } });
                log.LastError = BugReport.ErrorLine(s.Tick, "System.Collections.Generic.KeyNotFoundException: x", "AgeOfVillages.View.Peoples.GrovesGalleriesView+<>c__DisplayClass30_0.<ContinueSomethingLong>b__0 ()");
                string url = BugReport.LogUrl(session, "match-20261224-235959-seed2147483647-2.jsonl", "10.20.30", "Windows 11  (10.0.26100) 64bit", log);
                if (url.Length > longest.Length) longest = url;
                Assert.LessOrEqual(Uri.EscapeDataString(url).Length, BugReport.MostPacked, map.ToString());
                StringAssert.Contains("Äöü \"", Body(url));
                StringAssert.Contains("\n120:59 gold ", Body(url), "nothing had to stay out on " + map);
            }
            TestContext.WriteLine("longest: " + longest.Length + ", packed: " + Uri.EscapeDataString(longest).Length + "\n" + longest);
        }

        [Test]
        public void TextThatDoesNotFitLosesItsLastLinesAndKeepsTheFacts()
        {
            var session = Core(MapLayout.Badlands, 7, "human", "orc", DefsLoader.Load());
            var log = new MatchLog(session, line => { }) { LastError = new string('ä', 700) };
            string url = BugReport.LogUrl(session, "m", "1", "x", log);
            Assert.LessOrEqual(Uri.EscapeDataString(url).Length, BugReport.MostPacked);
            StringAssert.Contains("Length: 0:00, not finished", Body(url));
            StringAssert.DoesNotContain("ä", Body(url));
        }

        // A log full of private things: the town's name, a folder, the user, the computer, an address, a chat line.
        [Test]
        public void NothingPrivateGoesIntoEitherForm()
        {
            var secrets = new List<string> { "Zzfirst", "Zzlast", "Kitchen-iMac", "192.168.4.77", "fe80::1c", "zzfirst@example.org", "Zzfirsts Ranch", "meet me at the mill", "/Users", "\\Users", "/home" };
            Banners.Set(0, "Zzfirsts Ranch", null, "Zzfirsts Ranch", null);
            try
            {
                var session = Core(MapLayout.Badlands, 7, "human", "orc", DefsLoader.Load());
                var log = new MatchLog(session, line => { });
                foreach (var x in secrets) log.Note("chat", "text", x);
                string[] messages =
                {
                    "IOException: Sharing violation on path /Users/Zzfirst Zzlast/Library/logs/a.jsonl",
                    "C:\\Users\\Zzfirst Zzlast\\AppData\\x: UnauthorizedAccessException",
                    "Kitchen-iMac (192.168.4.77, fe80::1c) said: meet me at the mill, zzfirst@example.org",
                    "Zzfirsts Ranch", "", null,
                };
                string[] stacks =
                {
                    "System.IO.File.Open (System.String path) (at /Users/Zzfirst/x.cs:1)\nAgeOfVillages.View.SaveSlots.Write (System.String path) (at /home/Zzfirst/AgeOfVillages.View/SaveSlots.cs:4)",
                    "at C:\\Users\\Zzfirst Zzlast\\AgeOfVillages.Zzfirst\\a.cs", "", null,
                };
                foreach (var message in messages)
                    foreach (var stack in stacks)
                    {
                        log.LastError = BugReport.ErrorLine(session.Match.State.Tick, message, stack);
                        foreach (var url in new[] { BugReport.LogUrl(session, "match-7.jsonl", "1", "x", log), BugReport.Url(session, "1", "x", log) })
                            foreach (var x in secrets) StringAssert.DoesNotContain(x.ToLowerInvariant(), Uri.UnescapeDataString(url).ToLowerInvariant());
                    }
                Assert.AreEqual("Error at 0:00 in View.Foo+Runb__0", BugReport.ErrorLine(0, "", "UnityEngine.Debug:LogError (object)\nAgeOfVillages.View.Foo+<Run>b__0 ()"));
                Assert.AreEqual("IOException at 0:00 in View.SaveSlots.Write", BugReport.ErrorLine(0, messages[0], stacks[0]));
            }
            finally { Banners.Clear(); }
        }
    }
}
