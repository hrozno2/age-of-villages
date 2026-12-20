using System.IO;
using System.Linq;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // The two signs the war table shows ahead of time: the rivals' announced marches and the hags' blight.
    public class CampaignSignsTests
    {
        const string CampaignPath = "Assets/Game/Data/Resources/campaign.json";
        const int Elder = 4;

        static CampaignDefs Defs() { return CampaignDefs.Parse(File.ReadAllText(CampaignPath)); }
        static int T(CampaignGame g, string id) { return g.Defs.Territory(id); }

        static void Awake(CampaignGame g)
        {
            g.State.ElderEntered = true;
            g.State.Factions[Elder].Alive = true;
            foreach (int h in g.Homes(Elder)) g.State.Owner[h] = Elder;
        }

        static void EndTurn(CampaignGame g)
        {
            g.EndTurn();
            while (g.State.Phase == CampaignPhase.Battle) g.Resolve(new BattleResult { PlayerWon = true });
        }

        [Test] public void RivalsKeepToTheMarchTheyAnnounced()
        {
            int told = 0, kept = 0, marches = 0;
            for (int seed = 1; seed <= 12; seed++)
            {
                var g = CampaignGame.New(Defs(), seed, "compact");
                for (int turn = 0; turn < 25 && !g.Over; turn++)
                {
                    var plan = Enumerable.Range(0, g.FactionCount).Select(g.IntentOf).ToArray();
                    for (int f = 0; f < plan.Length; f++)
                    {
                        if (plan[f] < 0) continue;
                        told++;
                        Assert.AreNotEqual(f, g.Owner(plan[f]), "nobody announces a march on its own land");
                        Assert.IsTrue(g.Borders(f, plan[f]));
                        int odds = g.IntentOdds(f, plan[f], out int a, out int d);
                        Assert.IsTrue(a > 0 && d > 0 && odds > 0 && odds < 1000);
                    }
                    Assert.AreEqual(-1, plan[g.Player]);
                    EndTurn(g);
                    foreach (var e in g.Events.Where(e => e.Kind == EventKind.Attack && e.Faction != g.Player))
                    {
                        marches++;
                        if (plan[e.Faction] == e.Territory) kept++;
                    }
                }
            }
            TestContext.Out.WriteLine("announced " + told + ", marches " + marches + ", as announced " + kept);
            Assert.Greater(told, 100);
            Assert.Greater(kept * 100, marches * 65, "most marches were seen coming");
        }

        [Test] public void LookingAtThePlansChangesNothing()
        {
            var a = CampaignGame.New(Defs(), 5, "kin");
            var b = CampaignGame.New(Defs(), 5, "kin");
            for (int i = 0; i < 20 && !a.Over; i++)
            {
                for (int f = 0; f < a.FactionCount; f++) { int t = a.IntentOf(f); if (t >= 0) a.IntentOdds(f, t, out _, out _); }
                for (int t = 0; t < a.TerritoryCount; t++) { a.BlightStep(t); a.BlightRounds(t); }
                Assert.AreEqual(a.Checksum(), b.Checksum());
                CampaignAutoPlayer.PlayTurn(a); CampaignAutoPlayer.PlayTurn(b);
            }
        }

        [Test] public void BlightCreepsFromTheHagsAndAFortHoldsIt()
        {
            var g = CampaignGame.New(Defs(), 3, "compact");
            g.Rules.ElderStrikeChance = -1000; // only the blight moves here
            Awake(g);
            int p = g.Player, t28 = T(g, "t28"), t14 = T(g, "t14");
            foreach (var id in new[] { "t02", "t03", "t04", "t06" }) g.State.Owner[T(g, id)] = p;
            g.State.Owner[t28] = p;
            Assert.AreEqual(g.Rules.BlightSpread, g.BlightStep(t28));
            Assert.AreEqual(20, g.BlightRounds(t28));
            g.State.Fort[t28] = 3;
            Assert.AreEqual(0, g.BlightStep(t28), "a full fort stops it");
            Assert.AreEqual(-1, g.BlightRounds(t28));
            g.State.Fort[t28] = 0;
            g.State.Blight = new int[g.TerritoryCount];
            g.State.Blight[t28] = 96; g.State.Blight[t14] = 30;
            g.EndTurn();
            if (g.State.Phase != CampaignPhase.PlayerTurn || g.Owner(t28) == p) Assert.Fail("the region should have been lost");
            Assert.AreEqual(-1, g.Owner(t28), "lost to nobody: it can be taken back");
            Assert.AreEqual(20, g.BlightOf(t14), "land away from the hags heals");
            Assert.AreEqual(1, g.Events.Count(e => e.Kind == EventKind.Blight && e.Amount == CampaignGame.BlightLost));
            Assert.AreEqual(g.Rules.BlightAfterLoss, g.BlightOf(t28));
        }

        [Test] public void ACapitalAndAFactionsLastRegionsAreNeverLost()
        {
            var g = CampaignGame.New(Defs(), 3, "compact");
            Awake(g);
            int t28 = T(g, "t28");
            g.State.Owner[t28] = g.Player;
            Assert.AreEqual(3, g.Held(g.Player));
            Assert.AreEqual(-1, g.BlightRounds(t28));
            g.State.Owner[g.Capital(g.Player)] = -1;
            Assert.AreEqual(-1, g.BlightRounds(g.Capital(1)));
        }

        [Test] public void TakingASourceBreaksItsBlight()
        {
            var g = CampaignGame.New(Defs(), 3, "compact");
            Awake(g);
            int t28 = T(g, "t28"), t29 = T(g, "t29");
            g.State.Owner[t28] = g.Player;
            for (int s = 1; s < g.MaxSpine; s++) g.State.DiscoveredBy[g.SpineTerritory(s)] = g.Player;
            g.State.Blight = new int[g.TerritoryCount];
            g.State.Blight[t29] = 100;
            g.State.Factions[g.Player].Food = 999;
            Assert.AreEqual(ActionResult.Ok, g.Attack(t29));
            g.Resolve(new BattleResult { PlayerWon = true });
            Assert.AreEqual(g.Player, g.Owner(t29));
            Assert.AreEqual(g.Rules.BlightFreedPercent, g.BlightOf(t29));
            Assert.AreEqual(1, g.Events.Count(e => e.Kind == EventKind.Blight && e.Amount == CampaignGame.BlightBroken));
        }

        [Test] public void SignsAreSavedAndAnOlderSaveStillLoads()
        {
            var g = CampaignGame.New(Defs(), 11, "saints");
            for (int i = 0; i < 6; i++) CampaignAutoPlayer.PlayTurn(g);
            g.State.Blight[T(g, "t13")] = 33;
            string text = g.Save();
            var back = CampaignGame.Load(Defs(), text);
            Assert.AreEqual(g.Checksum(), back.Checksum());
            Assert.AreEqual(33, back.BlightOf(T(g, "t13")));
            string old = string.Join("\n", text.Split('\n').Where(l => !l.StartsWith("intent=") && !l.StartsWith("blight=")));
            var older = CampaignGame.Load(Defs(), old);
            Assert.AreEqual(0, older.BlightOf(T(g, "t13")));
            Assert.IsNotNull(older.State.Intent, "the rivals plan afresh");
            for (int i = 0; i < 6 && !older.Over; i++) CampaignAutoPlayer.PlayTurn(older);
        }

        // Gentle: an ordinary player loses no more campaigns with the blight than without it.
        [Test] public void TheBlightLocksNobodyOut()
        {
            int with = 0, without = 0, lost = 0, games = 0;
            foreach (var who in new[] { "compact", "kin", "saints", "dominion" })
                for (int seed = 1; seed <= 20; seed++)
                {
                    games++;
                    var g = CampaignGame.New(Defs(), seed, who);
                    int guard = 0;
                    while (!g.Over && guard++ < 400)
                    {
                        CampaignAutoPlayer.PlayTurn(g);
                        lost += g.Events.Count(e => e.Kind == EventKind.Blight && e.Amount == CampaignGame.BlightLost && e.Other == g.Player);
                    }
                    if (g.PlayerWon) with++;
                    var d = Defs();
                    d.Rules.BlightHome = d.Rules.BlightSpread = 0;
                    var h = CampaignGame.New(d, seed, who);
                    CampaignAutoPlayer.PlayToEnd(h);
                    if (h.PlayerWon) without++;
                }
            TestContext.Out.WriteLine(games + " campaigns: won " + with + " with the blight, " + without + " without; regions lost to it " + lost);
            Assert.GreaterOrEqual(with, without - games / 10);
            Assert.LessOrEqual(lost, games * 2);
        }
    }
}
