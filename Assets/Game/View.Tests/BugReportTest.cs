using AgeOfVillages.Sim;
using NUnit.Framework;

namespace AgeOfVillages.View.Tests
{
    // Playtest 4: the bug report is a filled-in GitHub issue form; it carries facts about the match and nothing private.
    public class BugReportTest
    {
        [Test]
        public void TheReportCarriesTheMatchAndNoFilePath()
        {
            var defs = DefsLoader.Load();
            var session = new MatchSession(MapLayout.Badlands, 85260, 5, 0, defs, oldGame: true);
            string url = BugReport.Url(session, "0.2.0", "OSXPlayer");
            StringAssert.StartsWith("https://github.com/hrozno2/age-of-villages/issues/new?", url);
            StringAssert.Contains("seed%2085260", url);
            StringAssert.Contains("0.2.0", url);
            StringAssert.DoesNotContain("Users", url);
            Assert.Less(url.Length, 2000, "short enough for any browser");
        }

        [Test]
        public void AMatchLogFormNamesTheFileAndSaysAnUnfinishedMatchIsUnfinished()
        {
            var session = new MatchSession(MapLayout.Badlands, 7, 5, 0, DefsLoader.Load(), oldGame: true);
            string url = BugReport.LogUrl(session, "match-x-seed7.jsonl", "0.2.0", "OSXPlayer");
            StringAssert.Contains("match-x-seed7.jsonl", url);
            StringAssert.Contains("not%20finished", url);
            StringAssert.DoesNotContain("Users", url);
        }

        [Test]
        public void TheReportWorksFromTheTitleScreen()
        {
            StringAssert.Contains("Version%3A%201", BugReport.Url(null, "1", "x"));
        }
    }
}
