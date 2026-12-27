using System.IO;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Deals with the people of an unclaimed land, and fighting for a friend that is attacked.
    public class CampaignDealsTests
    {
        static CampaignDefs Defs() { return CampaignDefs.Parse(File.ReadAllText("Assets/Game/Data/Resources/campaign.json")); }

        // The player next door to this land, with this much of everything.
        static CampaignGame Beside(string land, int purse, out int t)
        {
            var d = Defs();
            var g = CampaignGame.New(d, 3, "compact", "normal");
            t = d.Territory(land);
            foreach (int k in d.Territories[t].Links) if (!d.Territories[k].Capital) { g.State.Owner[k] = g.Player; break; }
            g.State.Factions[g.Player].Gold = g.State.Factions[g.Player].Food = purse;
            Assert.IsTrue(g.Reaches(t), land);
            return g;
        }

        // The rivals do nothing, so a turn is only a turn.
        static void Turn(CampaignGame g) { g.Asleep = true; g.EndTurn(); g.Asleep = false; }

        static void SameAfterLoading(CampaignGame g) { Assert.AreEqual(g.Save(), CampaignGame.Load(g.Defs, g.Save()).Save()); }

        [Test] public void FoodOpensTheGate()
        {
            var g = Beside("t18", 1000, out int t);
            int price = g.Defs.Deal(t).Food;
            g.State.Factions[g.Player].Food = price - 1;
            Assert.AreEqual(ActionResult.CannotAfford, g.MakeDeal(t));
            g.State.Factions[g.Player].Food = price;
            Assert.AreEqual(ActionResult.Ok, g.MakeDeal(t));
            Assert.AreEqual(g.Player, g.Owner(t));
            Assert.AreEqual(0, g.Food(g.Player));
            Assert.AreEqual(CampaignPhase.PlayerTurn, g.State.Phase, "no battle");
            Assert.IsNull(g.DealAt(t), "nobody left to deal with");
        }

        [Test] public void DealsNeedANeighbourAndUnclaimedLand()
        {
            var d = Defs();
            var g = CampaignGame.New(d, 3, "compact", "normal");
            Assert.AreEqual(ActionResult.NotNeighbour, g.MakeDeal(d.Territory("t18")));
            Assert.AreEqual(ActionResult.Unknown, g.MakeDeal(d.Territory("t02")), "no deal is written for it");
            g = Beside("t18", 1000, out int t);
            g.State.Owner[t] = d.Faction("saints");
            Assert.AreEqual(ActionResult.Unknown, g.MakeDeal(t), "a nation holds it");
        }

        [Test] public void TradesEarnTheLandOneATurn()
        {
            var g = Beside("t08", 1000, out int t);
            var deal = g.Defs.Deal(t);
            for (int k = 1; k <= deal.Trades; k++)
            {
                Assert.AreEqual(-1, g.Owner(t));
                int gold = g.Gold(g.Player), food = g.Food(g.Player);
                Assert.AreEqual(ActionResult.Ok, g.MakeDeal(t));
                Assert.AreEqual(gold - deal.Gold, g.Gold(g.Player));
                Assert.AreEqual(food + deal.Food, g.Food(g.Player));
                if (k == deal.Trades) break;
                Assert.AreEqual(ActionResult.AlreadyActed, g.MakeDeal(t), "once a turn");
                SameAfterLoading(g);
                Turn(g);
            }
            Assert.AreEqual(g.Player, g.Owner(t));
        }

        [Test] public void PeaceBringsTheRelicAndAnAttackDoesNot()
        {
            var g = Beside("t20", 1000, out int t);
            Assert.AreEqual(ActionResult.Ok, g.MakeDeal(t));
            for (int k = g.Defs.Deal(t).Turns; k > 0; k--)
            {
                Assert.AreEqual(k, g.GiftTurnsLeft(g.Defs.Deal(t)));
                Assert.AreEqual(-1, g.TreasureHolder(t));
                SameAfterLoading(g);
                Turn(g);
            }
            Assert.AreEqual(g.Player, g.TreasureHolder(t));
            Assert.AreEqual(-1, g.Owner(t), "the land stays theirs");
            Assert.AreEqual(ActionResult.Ok, g.Attack(t), "and can still be fought for");

            g = Beside("t20", 1000, out t);
            g.MakeDeal(t);
            g.Attack(t);
            g.Resolve(new BattleResult { PlayerWon = false });
            Assert.AreEqual(CampaignGame.DealOff, g.DealStep(t));
            Assert.AreEqual(ActionResult.AlreadyActed, g.MakeDeal(t), "they do not ask twice");
        }

        [Test] public void HiredFightersRideInTheNextBattleOnly()
        {
            var g = Beside("t07", 1000, out int t);
            int p = g.Player, t02 = g.Defs.Territory("t02");
            int plain = g.MakeBattle(p, t02, 7, -1, -1).Mission.Troops.Count;
            Assert.AreEqual(ActionResult.Ok, g.MakeDeal(t));
            Assert.AreEqual(ActionResult.Ok, g.Attack(t02));
            var troops = g.State.Pending.Mission.Troops;
            Assert.AreEqual(plain + 1, troops.Count);
            Assert.AreEqual(0, troops[plain].Player, "on the player's side");
            SameAfterLoading(g);
            Assert.AreEqual(g.State.Pending.Mission.ToString(), CampaignGame.Load(g.Defs, g.Save()).State.Pending.Mission.ToString());
            g.Resolve(new BattleResult { PlayerWon = true });
            Assert.IsNull(g.HiredFor(g.MakeBattle(p, t, 7, -1, -1)), "gone home");

            g = Beside("t07", 1000, out t);
            g.MakeDeal(t);
            g.Attack(t);
            Assert.IsNull(g.HiredFor(g.State.Pending), "they do not fight their own");
        }

        [Test] public void TheBargainIsPaidAndTakenBack()
        {
            var g = Beside("t12", 1000, out int t);
            Assert.AreEqual(ActionResult.Unknown, g.Bargain(true), "no battle yet");
            g.Attack(t);
            string without = g.State.Pending.MatchMission();
            Assert.AreEqual(ActionResult.Ok, g.Bargain(true));
            StringAssert.Contains(";loan:0,600,900,6000", g.State.Pending.MatchMission());
            StringAssert.Contains(";loan:1,600,900,6000", g.State.Pending.MatchMission(1), "the player as the second player");
            SameAfterLoading(g);
            Assert.AreEqual(g.State.Pending.MatchMission(), CampaignGame.Load(g.Defs, g.Save()).State.Pending.MatchMission());
            g.Bargain(false);
            Assert.AreEqual(without, g.State.Pending.MatchMission());

            MatchSession Play(string mission) { return new MatchSession(MapLayout.Badlands, 5, MatchSession.DefaultTeamSize(MapLayout.Badlands), 0, TestWorld.LoadDefs(), houseRules: Stream.Id, mission: mission); }
            const string hall = "goal:hall;side:0;count:1;limit:0", loan = hall + ";loan:0,600,900,20";
            Assert.AreEqual(loan, BattleMission.Parse(loan).ToString());
            var plain = Play(hall);
            var s = Play(loan);
            int Gold(MatchSession x, int who) { return x.Match.State.Players[who].Gold; }
            Assert.AreEqual(Gold(plain, 0) + 600000, Gold(s, 0));
            Assert.AreEqual(Gold(plain, 1), Gold(s, 1));
            while (s.Match.State.Tick < 18) s.Step();
            s.Match.State.Players[0].Gold = 2000000;
            for (int i = 0; i < 4; i++) s.Step();
            Assert.That(Gold(s, 0), Is.InRange(1100000, 1190000), "900 taken once");
            s = Play(loan);
            while (s.Match.State.Tick < 18) s.Step();
            s.Match.State.Players[0].Gold = 100000;
            while (s.Match.State.Tick < 20) s.Step();
            Assert.That(Gold(s, 0), Is.InRange(0, 99999), "never below nothing");
        }

        // Plays idle turns until a friend of the player's is attacked.
        static CampaignGame FriendAttacked()
        {
            for (int seed = 1; seed <= 20; seed++)
            {
                var d = Defs();
                var g = CampaignGame.New(d, seed, "compact", "normal");
                for (int turn = 0; turn < 40 && !g.Over; turn++)
                {
                    int p = g.Player, kin = d.Faction("kin");
                    if (g.Alive(kin) && g.StanceOf(p, kin) == Stance.Peace)
                        g.State.Relation[g.State.Pair(p, kin)] = g.State.Relation[g.State.Pair(kin, p)] = 40;
                    g.EndTurn();
                    while (!g.Over && g.State.Phase == CampaignPhase.Battle)
                    {
                        if (g.State.Pending.Rescue) return g;
                        g.Resolve(new BattleResult { PlayerWon = true });
                    }
                }
            }
            Assert.Fail("no friend was ever attacked");
            return null;
        }

        [Test] public void AFriendCanBeFoughtFor()
        {
            var g = FriendAttacked();
            var b = g.State.Pending;
            int friend = b.Defender, land = b.Territory, helped = g.MemoryOf(friend, g.Player).Helped, before = g.Relation(friend, g.Player);
            Assert.IsFalse(b.PlayerAttacks);
            Assert.AreEqual(MissionGoal.Drive, b.Mission.Goal);
            Assert.AreEqual(g.Defs.Factions[friend].Id, b.PlayerFaction);
            Assert.IsNotEmpty(b.BotLevel);
            SameAfterLoading(g);
            string save = g.Save();

            g.State.AiCursor = g.FactionCount; // nobody else moves, so only the battle counts
            g.Resolve(new BattleResult { PlayerWon = true });
            Assert.AreEqual(friend, g.Owner(land));
            Assert.AreEqual(helped + 1, g.MemoryOf(friend, g.Player).Helped);
            Assert.Greater(g.Relation(friend, g.Player), before);

            // Staying out: the rule decides, with the battle as it is between two nations.
            var h = CampaignGame.Load(g.Defs, save);
            var plain = h.MakeBattle(b.Attacker, land, b.Seed, b.AttackerAlly, b.DefenderAlly);
            Assert.IsFalse(plain.Rescue);
            bool holds = h.AutoResolve(plain).PlayerWon;
            h.State.AiCursor = h.FactionCount;
            Assert.AreEqual(ActionResult.Ok, h.StandAside());
            Assert.AreEqual(holds ? friend : b.Attacker, h.Owner(land));
            Assert.AreEqual(helped, h.MemoryOf(friend, h.Player).Helped);
        }

        [Test] public void EveryDealHasWordsAndRealFighters()
        {
            var d = Defs();
            var defs = TestWorld.LoadDefs();
            string words = File.ReadAllText("Assets/Game/Data/Resources/campaign-text.json");
            string deals = words.Substring(words.IndexOf("\"deals\": {"));
            Assert.AreEqual(5, d.Deals.Count);
            foreach (var x in d.Deals)
            {
                StringAssert.Contains("\"" + x.Territory + "\": {\n      \"offer\"", deals);
                Assert.IsNotEmpty(d.Battle(x.Index).Keepers, x.Territory + " has people to deal with");
                if (x.Kind == DealKind.Hire) Assert.IsTrue(defs.units.Exists(u => u.id == x.Unit));
                if (x.Kind == DealKind.Gift) Assert.IsNotNull(d.TreasureAt(x.Index));
            }
        }
    }
}
