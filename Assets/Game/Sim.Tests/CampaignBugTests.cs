using System.IO;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Campaign results and help that went to the wrong place, and battle saves that could not be rebuilt.
    public class CampaignBugTests
    {
        static CampaignDefs Defs() { return CampaignDefs.Parse(File.ReadAllText("Assets/Game/Data/Resources/campaign.json")); }

        [Test] public void ADrawLeavesTheLandWithItsHolder()
        {
            Assert.IsFalse(BattleResult.From(Winner.Draw, 0, true).PlayerWon, "attacking, a draw takes nothing");
            Assert.IsTrue(BattleResult.From(Winner.Draw, 0, false).PlayerWon, "defending, a draw holds the land");
            Assert.IsTrue(BattleResult.From(Winner.Player1, 1, true).PlayerWon);
            Assert.IsFalse(BattleResult.From(Winner.Player1, 0, false).PlayerWon);

            var d = Defs();
            var g = CampaignGame.New(d, 3, "compact");
            int home = d.Territory("t03"), p = g.Player;
            var b = g.MakeBattle(0, home, 11, -1, -1);
            g.State.Pending = b; g.State.Phase = CampaignPhase.Battle;
            g.Resolve(BattleResult.From(Winner.Draw, 0, b.PlayerAttacks));
            Assert.AreEqual(p, g.Owner(home));
        }

        [Test] public void ANationDoesNotHelpAgainstItself()
        {
            var d = Defs();
            d.Rules.AttackFoodPerTerritory = 0;
            var g = CampaignGame.New(d, 3, "compact");
            int p = g.Player, kin = d.Faction("kin"), t = d.Territory("t05");
            g.State.Factions[p].Food = 5000;
            g.State.Stances[g.State.Pair(p, kin)] = g.State.Stances[g.State.Pair(kin, p)] = Stance.Pact;
            g.State.Factions[p].Helper = kin;
            Assert.AreEqual(ActionResult.Ok, g.Attack(t), "an attack through the pact");
            Assert.AreEqual(kin, g.State.Pending.Defender);
            Assert.AreEqual(-1, g.State.Pending.AttackerAlly, "the help ended with the pact");
            Assert.AreNotEqual(kin, g.State.Pending.DefenderAlly);

            var h = CampaignGame.New(d, 3, "compact");
            h.State.Stances[h.State.Pair(p, kin)] = h.State.Stances[h.State.Pair(kin, p)] = Stance.Pact;
            h.State.Factions[p].Helper = kin;
            h.BreakPact(kin);
            Assert.AreEqual(-1, h.State.Factions[p].Helper);
        }

        [Test] public void ADamagedBattleSaveIsRebuiltWithItsBonuses()
        {
            var defs = TestWorld.LoadDefs();
            var bonus = new[] { new MatchBonus { StartGold = 100, FirstWavePercent = 20, FreeBuildings = new[] { "smithy", "saloon" } }, null };
            var session = new MatchSession(MapLayout.Badlands, 4, 5, 0, defs, null, bonus, oldGame: true);
            for (int i = 0; i < 300; i++) session.Step();
            string text = SaveFile.From(session).Write();
            StringAssert.Contains("\nbonuses=100/20/smithy+saloon,*\n", text);

            // Cut short in the snapshot: only the replay is left, and it must start from the same towns.
            var cut = SaveFile.Parse(text.Substring(0, text.IndexOf("\nsnapshot=") + 40));
            var loaded = SaveFile.Load(cut, defs, null, out string error);
            Assert.IsNull(error);
            Assert.AreEqual(SaveFile.LoadPath.ReplayDamaged, cut.LoadedBy);
            Assert.AreEqual(session.Match.Checksum(), loaded.Match.Checksum());

            // A save from before the header had them still loads from its snapshot.
            var old = SaveFile.Parse(SaveFile.Reseal(text.Replace("\nbonuses=100/20/smithy+saloon,*\n", "\n")));
            Assert.AreEqual(session.Match.Checksum(), SaveFile.Load(old, defs, null, out error).Match.Checksum());
            Assert.IsNull(error);
        }
    }
}
