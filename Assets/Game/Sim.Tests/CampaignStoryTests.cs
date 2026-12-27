using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // "The Race for Kade": relics, the midpoint finds, the Elder Pact and its Dread, the three ways a rival stands
    // toward the Banner, the gate on The Black Spire, the final battle, the endings, and saves old and new.
    public class CampaignStoryTests
    {
        const string CampaignPath = "Assets/Game/Data/Resources/campaign.json";
        const int Dominion = 0, Saints = 1, Compact = 2, Kin = 3, Elder = 4;

        static CampaignDefs Defs() { var d = CampaignDefs.Parse(File.ReadAllText(CampaignPath)); d.Rules.AttackFoodPerTerritory = 0; return d; }
        static int T(CampaignDefs d, string id) { return d.Territory(id); }

        static CampaignGame New(CampaignDefs d, string faction = "compact", int seed = 7)
        {
            var g = CampaignGame.New(d, seed, faction);
            g.State.Factions[g.Player].Food = 5000;
            g.State.Factions[g.Player].Gold = 5000;
            return g;
        }

        static void Win(CampaignGame g) { while (g.State.Phase == CampaignPhase.Battle) g.Resolve(new BattleResult { PlayerWon = true }); }
        static void EndTurn(CampaignGame g) { g.EndTurn(); Win(g); }
        static int Count(CampaignGame g, EventKind k) { return g.Events.Count(e => e.Kind == k); }

        static void Take(CampaignGame g, string id)
        {
            Assert.AreEqual(ActionResult.Ok, g.Attack(T(g.Defs, id)), id);
            g.Resolve(new BattleResult { PlayerWon = true });
        }

        // Act III set down directly: the Elder Pact awake on its four regions, everything on the trail found.
        static void ActThree(CampaignGame g)
        {
            var d = g.Defs;
            for (int s = 1; s < g.MaxSpine; s++) if (g.State.DiscoveredBy[g.SpineTerritory(s)] < 0) g.State.DiscoveredBy[g.SpineTerritory(s)] = g.Player;
            g.State.ElderEntered = true;
            g.State.Factions[Elder].Alive = true;
            foreach (int h in g.Homes(Elder)) g.State.Owner[h] = Elder;
            for (int f = 0; f < 4; f++)
                g.State.Stances[g.State.Pair(f, Elder)] = g.State.Stances[g.State.Pair(Elder, f)] = Stance.War;
        }

        static void Pact(CampaignGame g, int f, int relation = 60)
        {
            int p = g.Player;
            g.State.Stances[g.State.Pair(p, f)] = g.State.Stances[g.State.Pair(f, p)] = Stance.Pact;
            g.State.Relation[g.State.Pair(p, f)] = g.State.Relation[g.State.Pair(f, p)] = relation;
        }

        [Test] public void EveryUnknownRegionHidesARelicAndTheFinderCarriesItIntoBattle()
        {
            var d = Defs();
            for (int i = 0; i < d.Territories.Count; i++)
                Assert.AreEqual(d.Territories[i].Unknown, d.TreasureAt(i) != null, d.Territories[i].Id + ": a relic in every unknown region and nowhere else");
            Assert.AreEqual(13, d.Treasures.Count);
            foreach (var tr in d.Treasures)
                Assert.IsTrue(tr.StartGold > 0 || tr.WavePercent > 0 || tr.FreeBuilding.Length > 0, tr.Id + " gives something");

            var g = New(d);
            int p = g.Player, t20 = T(d, "t20"), t22 = T(d, "t22"), t02 = T(d, "t02");
            g.State.Owner[t02] = p;
            Take(g, "t20");
            Assert.AreEqual(-1, g.TreasureHolder(t20), "its people send that one only to who leaves them in peace");
            EndTurn(g);
            g.State.Owner[t20] = p;
            int before = g.BonusFor(p, t02, true, -1).StartGold;
            int has = g.Treasures(p), told = Count(g, EventKind.Treasure);
            Take(g, "t22");
            Assert.AreEqual(p, g.TreasureHolder(t22));
            Assert.AreEqual(has + 1, g.Treasures(p));
            Assert.AreEqual(told + 1, Count(g, EventKind.Treasure));
            int ruin = d.Special("ruin").StartGold;
            Assert.AreEqual(before + ruin + d.TreasureAt(t22).StartGold, g.BonusFor(p, t02, true, -1).StartGold, "the relic's gold is in every battle");

            // The relic stays with the finder when the region changes hands, and is not found twice.
            g.State.Owner[t22] = Kin;
            Assert.AreEqual(p, g.TreasureHolder(t22));
            EndTurn(g);
            if (g.Owner(t22) != p) { Take(g, "t22"); }
            Assert.AreEqual(has + 1, g.Treasures(p));
        }

        [Test] public void RelicBuildingsAreCappedOnTheirOwn()
        {
            var d = Defs();
            var g = New(d);
            int p = g.Player;
            foreach (var tr in d.Treasures) g.State.Treasure[tr.Index] = p;
            int withRelics = g.BonusFor(p, T(d, "t03"), true, -1).FreeBuildings.Count;
            foreach (var tr in d.Treasures) g.State.Treasure[tr.Index] = -1;
            int without = g.BonusFor(p, T(d, "t03"), true, -1).FreeBuildings.Count;
            Assert.AreEqual(d.Rules.MaxTreasureBuildings, withRelics - without);
        }

        [Test] public void TheMidpointFindsAreToldAndTheElderPactEntersTheRoundAfterTheGlaciansWake()
        {
            var d = Defs();
            var g = New(d);
            int p = g.Player;
            Assert.AreEqual(1, g.Act);
            Assert.IsTrue(g.HasBeat(StoryBeat.Race));
            for (int s = 1; s <= 4; s++) g.State.DiscoveredBy[g.SpineTerritory(s)] = Saints;
            g.State.Owner[T(d, "t28")] = p;

            Take(g, "t29");
            Assert.IsTrue(g.HasBeat(StoryBeat.Elves), "Goldcrown: the ancient elves are thawed");
            Assert.AreEqual(2, g.Act);
            EndTurn(g);
            if (g.Owner(T(d, "t29")) != p) g.State.Owner[T(d, "t29")] = p;
            Take(g, "t30");
            Assert.IsTrue(g.HasBeat(StoryBeat.Hags), "Redbough: the hags' mark");
            Assert.IsFalse(g.ElderEntered);
            EndTurn(g);
            foreach (var id in new[] { "t29", "t30" }) g.State.Owner[T(d, id)] = p;
            Take(g, "t31");
            Assert.IsTrue(g.HasBeat(StoryBeat.Glacians), "Frostvault: the Glacians wake");
            Assert.IsFalse(g.ElderEntered, "the Pact enters when the round ends");
            Assert.AreEqual(ActionResult.NeedsBanner, g.Attack(g.Spire));

            g.EndTurn();
            while (g.State.Phase == CampaignPhase.Battle && !g.IsElder(g.State.Pending.Attacker)) g.Resolve(new BattleResult { PlayerWon = true });
            Assert.IsTrue(g.ElderEntered);
            Assert.AreEqual(3, g.Act);
            Assert.IsTrue(g.HasBeat(StoryBeat.Pact));
            Assert.IsTrue(g.Alive(Elder));
            Assert.AreEqual(Elder, g.Owner(g.Spire), "the empty Spire is simply the Pact's");
            for (int f = 0; f < 4; f++) Assert.AreEqual(Stance.War, g.StanceOf(f, Elder));

            // The player's three regions there are each contested by a battle, not simply taken.
            Assert.AreEqual(CampaignPhase.Battle, g.State.Phase);
            Assert.AreEqual(Elder, g.State.Pending.Attacker);
            Assert.AreEqual(T(d, "t29"), g.State.Pending.Territory);
            Assert.IsFalse(g.HasBeat(StoryBeat.Truth));
            g.Resolve(new BattleResult { PlayerWon = true });
            Assert.IsTrue(g.HasBeat(StoryBeat.Truth), "the first field won from the Pact: the Glacians learn they were lied to");
            Assert.AreEqual(T(d, "t30"), g.State.Pending.Territory);
            g.Resolve(new BattleResult { PlayerWon = false });
            Assert.AreEqual(Elder, g.Owner(T(d, "t30")));
            Assert.AreEqual(T(d, "t31"), g.State.Pending.Territory);
            g.Resolve(new BattleResult { PlayerWon = true });
            Assert.AreEqual(CampaignPhase.PlayerTurn, g.State.Phase);
            Assert.AreEqual(p, g.Owner(T(d, "t29")));
            Assert.AreEqual(p, g.Owner(T(d, "t31")));
        }

        [Test] public void ARivalHoldingAPactRegionSimplyLosesItWhenThePactEnters()
        {
            var d = Defs();
            var g = New(d);
            for (int s = 1; s <= 7; s++) g.State.DiscoveredBy[g.SpineTerritory(s)] = Saints;
            foreach (var id in new[] { "t28", "t29", "t30", "t31" }) g.State.Owner[T(d, id)] = Saints;
            d.Rules.ElderStrikeChance = 0; d.Rules.ElderStrikePerDread = 0;
            EndTurn(g);
            Assert.IsTrue(g.ElderEntered);
            foreach (var id in new[] { "t29", "t30", "t31", "t32" }) Assert.AreEqual(Elder, g.Owner(T(d, id)), id);
            Assert.AreEqual(Saints, g.Owner(T(d, "t28")));
            Assert.AreEqual(4, Count(g, EventKind.ElderRose));
            Assert.AreEqual(d.Rules.ElderStartFort, g.FortLevel(g.Spire));
        }

        [Test] public void ARivalIsApartSwornOrTaken()
        {
            var d = Defs();
            var g = New(d);
            int p = g.Player;
            Assert.AreEqual(UnityState.Apart, g.UnityOf(Kin));
            Assert.AreEqual(UnityState.Apart, g.UnityOf(p), "the player is no rival");
            Assert.AreEqual(UnityState.Apart, g.UnityOf(Elder), "nor is the Elder Pact");
            Assert.AreEqual(3, g.RivalCount);

            // Before the Pact is on the map nobody swears, whatever else is true.
            Pact(g, Kin);
            Assert.AreEqual(SwearBlock.TooEarly, g.CanSwear(Kin));
            Assert.AreEqual(ActionResult.Refused, g.Swear(Kin));
            ActThree(g);
            Assert.AreEqual(SwearBlock.None, g.CanSwear(Kin));

            // No pact, or a cold one, and no oath.
            g.State.Stances[g.State.Pair(p, Kin)] = g.State.Stances[g.State.Pair(Kin, p)] = Stance.Peace;
            Assert.AreEqual(SwearBlock.NoPact, g.CanSwear(Kin));
            Assert.AreEqual(ActionResult.NoPact, g.Swear(Kin));
            Pact(g, Kin, d.Rules.SwornRelation - 1);
            Assert.AreEqual(SwearBlock.Relation, g.CanSwear(Kin));
            Pact(g, Kin);

            int food = g.Food(p), kinFood = g.Food(Kin);
            Assert.AreEqual(ActionResult.Ok, g.Swear(Kin));
            Assert.AreEqual(UnityState.Sworn, g.UnityOf(Kin));
            Assert.AreEqual(food - d.Factions[Kin].Demand.Food, g.Food(p), "the Kin's price is food");
            Assert.AreEqual(kinFood + d.Factions[Kin].Demand.Food, g.Food(Kin));
            Assert.AreEqual(ActionResult.AlreadyActed, g.Swear(Kin));
            Assert.AreEqual(1, g.Events.Count(e => e.Kind == EventKind.Unity && e.Faction == Kin && e.Amount == (int)UnityState.Sworn));

            // The oath stands on the pact: end the pact and the nation is apart again.
            Assert.AreEqual(ActionResult.Ok, g.BreakPact(Kin));
            Assert.AreEqual(UnityState.Apart, g.UnityOf(Kin));

            // Taken: the capital is the player's. A rival that takes it back is apart again.
            g.State.Owner[g.Capital(Saints)] = p;
            Assert.AreEqual(UnityState.Taken, g.UnityOf(Saints));
            Assert.AreEqual(SwearBlock.Taken, g.CanSwear(Saints));
            g.State.Owner[g.Capital(Saints)] = Saints;
            Assert.AreEqual(UnityState.Apart, g.UnityOf(Saints));
        }

        [Test] public void EachNationHasItsOwnDemand()
        {
            var d = Defs();
            var g = New(d);
            int p = g.Player;
            ActThree(g);
            foreach (int f in new[] { Dominion, Saints, Kin }) Pact(g, f);

            // The Dominion: gold, and a relic handed over (the one found last).
            var dom = d.Factions[Dominion].Demand;
            Assert.Greater(dom.Gold, 0); Assert.AreEqual(1, dom.Treasures);
            Assert.AreEqual(SwearBlock.Treasure, g.CanSwear(Dominion));
            Assert.AreEqual(ActionResult.CannotAfford, g.Swear(Dominion));
            int t20 = T(d, "t20"), t22 = T(d, "t22");
            g.State.Treasure[t20] = p; g.State.Treasure[t22] = p;
            g.State.DiscoveredBy[t20] = p; g.State.DiscoveredBy[t22] = p; g.State.DiscoveredOrder.Add(t20); g.State.DiscoveredOrder.Add(t22);
            g.State.Factions[p].Gold = dom.Gold - 1;
            Assert.AreEqual(SwearBlock.Gold, g.CanSwear(Dominion));
            g.State.Factions[p].Gold = dom.Gold + 10;
            Assert.AreEqual(t22, g.TreasureToGive());
            Assert.AreEqual(ActionResult.Ok, g.Swear(Dominion));
            Assert.AreEqual(10, g.Gold(p));
            Assert.AreEqual(Dominion, g.TreasureHolder(t22));
            Assert.AreEqual(p, g.TreasureHolder(t20));
            Assert.AreEqual(1, Count(g, EventKind.TreasureGiven));

            // The Saints: no fort on any ruin the player holds.
            int ruin = T(d, "t06");
            Assert.AreEqual("ruin", d.Territories[ruin].Special);
            g.State.Owner[ruin] = p; g.State.Fort[ruin] = 2;
            Assert.AreEqual(SwearBlock.Fortified, g.CanSwear(Saints));
            Assert.AreEqual(ActionResult.Refused, g.Swear(Saints));
            Assert.AreEqual(ActionResult.Ok, g.Unfortify(ruin));
            Assert.AreEqual(0, g.FortLevel(ruin));
            Assert.AreEqual(ActionResult.Ok, g.Swear(Saints));

            // The Kin: food, and no march on them for six turns.
            g.State.Factions[Kin].AttackedTurn = g.State.Turn;
            Assert.AreEqual(SwearBlock.PeaceTurns, g.CanSwear(Kin));
            Assert.AreEqual(d.Factions[Kin].Demand.PeaceTurns, g.PeaceTurnsLeft(Kin));
            g.State.Turn += d.Factions[Kin].Demand.PeaceTurns;
            Assert.AreEqual(0, g.PeaceTurnsLeft(Kin));
            g.State.Factions[p].Food = d.Factions[Kin].Demand.Food - 1;
            Assert.AreEqual(SwearBlock.Food, g.CanSwear(Kin));
            g.State.Factions[p].Food = 1000;
            Assert.AreEqual(ActionResult.Ok, g.Swear(Kin));
            Assert.IsTrue(g.BannerFlying);
            Assert.AreEqual(Ending.OpenHand, g.EndingNow);

            // The Compact (seen from the Kin's side): a region handed over, and no broken faith on record.
            var h = New(d, "kin");
            ActThree(h);
            Pact(h, Compact);
            int q = h.Player, t06 = T(d, "t06");
            h.State.Owner[t06] = q;
            Assert.AreEqual(t06, h.CedeRegion(Compact), "the poorer of the regions next to the Compact, never the capital");
            h.MemoryOf(Compact, q).Broken = 1;
            Assert.AreEqual(SwearBlock.BrokenFaith, h.CanSwear(Compact));
            h.MemoryOf(Compact, q).Broken = 0;
            Assert.AreEqual(ActionResult.Ok, h.Swear(Compact));
            Assert.AreEqual(Compact, h.Owner(t06));
            Assert.AreEqual(1, Count(h, EventKind.Ceded));
            Assert.AreEqual(UnityState.Sworn, h.UnityOf(Compact));
        }

        [Test] public void AMarchOnARivalIsRememberedForItsDemand()
        {
            var d = Defs();
            var g = New(d, "kin");
            Assert.AreEqual(0, g.State.Factions[Compact].AttackedTurn);
            g.State.Owner[T(d, "t03")] = Compact;
            Assert.AreEqual(ActionResult.Ok, g.Attack(T(d, "t03")));
            Assert.AreEqual(g.State.Turn, g.State.Factions[Compact].AttackedTurn);
        }

        [Test] public void TheBlackSpireCannotBeAttackedWithoutTheBanner()
        {
            var d = Defs();
            var g = New(d);
            int p = g.Player, spire = g.Spire;
            Assert.AreEqual(T(d, "t32"), spire);
            ActThree(g);
            g.State.Owner[T(d, "t31")] = p;
            Assert.IsFalse(g.BannerFlying);
            Assert.AreEqual(ActionResult.NeedsBanner, g.Attack(spire));
            Assert.IsFalse(g.Targets(p).Contains(spire));
            Assert.IsTrue(g.SpireBarred(Saints, spire), "no rival may ever attack it");

            // Two sworn and one taken: mixed is allowed.
            Pact(g, Dominion); Pact(g, Kin);
            g.State.Factions[Dominion].Sworn = true; g.State.Factions[Kin].Sworn = true;
            Assert.IsFalse(g.BannerFlying, "two of three is not the Banner");
            Assert.AreEqual(ActionResult.NeedsBanner, g.Attack(spire));
            g.State.Owner[g.Capital(Saints)] = p;
            Assert.IsTrue(g.BannerFlying);
            Assert.IsTrue(g.Targets(p).Contains(spire));
            Assert.IsTrue(g.SpireBarred(Saints, spire));
            Assert.IsFalse(g.Wins(p), "the Banner alone is not the win");

            Assert.AreEqual(ActionResult.Ok, g.Attack(spire));
            var b = g.State.Pending;
            Assert.IsTrue(b.Final, "the attack on the Spire is the final battle");
            CollectionAssert.AreEqual(new[] { "dominion", "saints", "kin" }, b.Joined);
            CollectionAssert.AreEqual(new[] { true, false, true }, b.JoinedSworn);
            var hags = d.Factions[Elder].Final;
            Assert.GreaterOrEqual(b.DefenderBonus.StartGold, hags.StartGold, "the hags' city starts far ahead");
            Assert.GreaterOrEqual(b.DefenderBonus.WavePercent, hags.WavePercent);
            Assert.GreaterOrEqual(b.DefenderBonus.FreeBuildings.Count, hags.FreeBuildings.Length);

            g.Resolve(new BattleResult { PlayerWon = true });
            Assert.IsTrue(g.Over);
            Assert.IsTrue(g.PlayerWon);
            Assert.AreEqual(Ending.LongTable, g.Ending);
            Assert.AreEqual(p, g.TreasureHolder(spire), "the last relic is won with the Spire");
        }

        [Test] public void ALostFinalBattleLeavesTheCampaignGoingAndTheSpireToTryAgain()
        {
            var d = Defs();
            var g = New(d);
            int p = g.Player, spire = g.Spire;
            ActThree(g);
            g.State.Owner[T(d, "t31")] = p;
            foreach (int f in new[] { Dominion, Kin, Saints }) { Pact(g, f); g.State.Factions[f].Sworn = true; }
            Assert.AreEqual(ActionResult.Ok, g.Attack(spire));
            Assert.IsTrue(g.State.Pending.Final);
            g.Resolve(new BattleResult { PlayerWon = false });
            Assert.IsFalse(g.Over, "a lost siege is not the end");
            Assert.AreEqual(Elder, g.State.Owner[spire]);
            Assert.IsNull(g.State.Pending);
            Assert.IsTrue(g.BannerFlying, "the nations still march");
            g.EndTurn();
            for (int i = 0; i < 20 && g.State.Pending != null; i++) g.Resolve(new BattleResult { PlayerWon = true });
            Assert.IsFalse(g.Over);
            Assert.IsTrue(g.Targets(p).Contains(spire), "and it can be tried again");
        }

        [Test] public void EachNationUnderTheBannerBringsItsBonusToBattlesWithThePact()
        {
            var d = Defs();
            var g = New(d);
            int p = g.Player, t31 = T(d, "t31");
            ActThree(g);
            g.State.Owner[T(d, "t28")] = p;
            int t29 = T(d, "t29");
            var alone = g.MakeBattle(p, t29, 0, -1, -1);
            Assert.AreEqual(0, alone.Joined.Count);
            Assert.IsFalse(alone.Final);

            Pact(g, Kin); g.State.Factions[Kin].Sworn = true;
            g.State.Owner[g.Capital(Dominion)] = p;
            var joined = g.MakeBattle(p, t29, 0, -1, -1);
            CollectionAssert.AreEqual(new[] { "dominion", "kin" }, joined.Joined);
            CollectionAssert.AreEqual(new[] { false, true }, joined.JoinedSworn);
            int wave = d.Factions[Dominion].Taken.WavePercent + d.Factions[Kin].Sworn.WavePercent;
            Assert.Greater(wave, 0);
            Assert.GreaterOrEqual(joined.AttackerBonus.WavePercent - alone.AttackerBonus.WavePercent, wave);
            Assert.Greater(g.AttackChance(joined), g.AttackChance(alone), "allies under the Banner make the rule's odds better");

            // Not against anyone else: a battle with a nation gets nothing from the Banner.
            g.State.Factions[Kin].Sworn = true;
            Assert.AreEqual(0, g.MakeBattle(p, T(d, "t02"), 0, -1, -1).Joined.Count);
            // And when the Pact attacks the player, they stand with the defence.
            g.State.Owner[t31] = p;
            Assert.AreEqual(2, g.MakeBattle(Elder, t31, 0, -1, -1).Joined.Count);
        }

        [Test] public void TheThreeEndings()
        {
            var d = Defs();
            foreach (var want in new[] { Ending.OpenHand, Ending.IronRoad, Ending.LongTable })
            {
                var g = New(d);
                int p = g.Player;
                ActThree(g);
                g.State.Owner[T(d, "t31")] = p;
                foreach (int f in new[] { Dominion, Saints, Kin })
                {
                    bool force = want == Ending.IronRoad || (want == Ending.LongTable && f == Kin);
                    if (force) g.State.Owner[g.Capital(f)] = p;
                    else { Pact(g, f); g.State.Factions[f].Sworn = true; }
                }
                Assert.AreEqual(want, g.EndingNow);
                Assert.AreEqual(ActionResult.Ok, g.Attack(g.Spire));
                g.Resolve(new BattleResult { PlayerWon = true });
                Assert.IsTrue(g.PlayerWon, want.ToString());
                Assert.AreEqual(want, g.Ending);
                Assert.AreEqual(4, Count(g, EventKind.Won), "each rival, and the hags, with a last line");
            }

            // Losing the final battle ends nothing: the Banner still flies and the Spire can be tried again.
            var h = New(d);
            ActThree(h);
            h.State.Owner[T(d, "t31")] = h.Player;
            foreach (int f in new[] { Dominion, Saints, Kin }) h.State.Owner[h.Capital(f)] = h.Player;
            Assert.AreEqual(ActionResult.Ok, h.Attack(h.Spire));
            h.Resolve(new BattleResult { PlayerWon = false });
            Assert.IsFalse(h.Over);
            Assert.AreEqual(Ending.None, h.Ending);
        }

        [Test] public void DreadRisesEachRoundFasterWithNationsTakenAndOpensTheRoadAtItsCap()
        {
            var d = Defs();
            d.Rules.ElderStrikeChance = 0; d.Rules.ElderStrikePerDread = 0;
            var g = New(d);
            int p = g.Player;
            EndTurn(g);
            Assert.AreEqual(0, g.Dread, "no Dread before the Pact is on the map");
            ActThree(g);
            EndTurn(g);
            Assert.AreEqual(d.Rules.DreadPerTurn, g.Dread);
            Assert.AreEqual(1, Count(g, EventKind.Dread));

            // A nation held by force: Dread rises faster, and its home regions cost food each round.
            foreach (int h in g.Homes(Saints)) g.State.Owner[h] = p;
            g.State.Factions[Saints].Alive = false;
            int food = g.Food(p);
            g.Income(p, out _, out int income);
            EndTurn(g);
            Assert.AreEqual(d.Rules.DreadPerTurn * 2 + d.Rules.DreadPerTaken, g.Dread);
            Assert.AreEqual(food + income - d.Rules.UnrestFood * g.Homes(Saints).Count, g.Food(p));
            Assert.AreEqual(1, Count(g, EventKind.Unrest));

            // The Pact is stronger by the rule the higher the Dread.
            g.State.Owner[T(d, "t28")] = p;
            int low = g.AttackChance(g.MakeBattle(p, T(d, "t29"), 0, -1, -1));
            g.State.Dread = d.Rules.DreadCap - d.Rules.DreadPerTurn - d.Rules.DreadPerTaken;
            Assert.Less(g.AttackChance(g.MakeBattle(p, T(d, "t29"), 0, -1, -1)), low);

            EndTurn(g);
            Assert.AreEqual(d.Rules.DreadCap, g.Dread);
            Assert.IsFalse(g.Over, "a full Dread ends nothing by itself");
            Assert.IsTrue(g.LastMarch, "it opens the road to the Spire");

            // Under the Banner a full Dread does not end it.
            var b = New(d);
            ActThree(b);
            foreach (int f in new[] { Dominion, Saints, Kin }) { Pact(b, f); b.State.Factions[f].Sworn = true; }
            b.State.Dread = d.Rules.DreadCap;
            EndTurn(b);
            Assert.IsTrue(b.BannerFlying);
            Assert.IsFalse(b.Over);
        }

        [Test] public void TheElderPactStrikesOutwardAndFortifies()
        {
            var d = Defs();
            d.Rules.ElderStrikeChance = 100; d.Rules.ElderMinChance = 0; d.Rules.ElderFortifyChance = 100;
            var g = New(d);
            ActThree(g);
            g.State.Owner[T(d, "t28")] = Saints;
            g.EndTurn();
            Win(g);
            var strike = g.Events.First(e => e.Kind == EventKind.Attack && e.Faction == Elder);
            Assert.AreEqual(T(d, "t28"), strike.Territory, "Greenharbour is the only way out of the Outer Cabals");
            Assert.IsTrue(g.Events.Any(e => e.Kind == EventKind.Fortified && e.Faction == Elder));
            Assert.AreEqual(ActionResult.Unknown, g.ProposePeace(Elder), "there is no talking to the Pact");
            Assert.IsFalse(g.AcceptsPeace(Elder, g.Player));
        }

        [Test] public void ASwornNationDoesNotTurnOnThePlayer()
        {
            var d = Defs();
            foreach (var t in d.Temperaments) t.Betray = 100;
            var g = New(d);
            ActThree(g);
            foreach (int f in new[] { Dominion, Saints, Kin }) { Pact(g, f); g.State.Factions[f].Sworn = true; }
            for (int i = 6; i < 19; i++) if (g.Owner(i) < 0) g.State.Owner[i] = g.Player; // far ahead, and next to everyone
            for (int turn = 0; turn < 8 && !g.Over; turn++) EndTurn(g);
            foreach (int f in new[] { Dominion, Saints, Kin }) Assert.AreEqual(Stance.Pact, g.StanceOf(g.Player, f), d.Factions[f].Id);
            Assert.IsTrue(g.BannerFlying);
        }

        [Test] public void TheStorySavesAndLoads()
        {
            var d = Defs();
            var g = New(d);
            int p = g.Player;
            for (int s = 1; s <= 6; s++) g.State.DiscoveredBy[g.SpineTerritory(s)] = Saints;
            foreach (var id in new[] { "t28", "t29", "t30" }) g.State.Owner[T(d, id)] = p;
            g.State.Treasure[T(d, "t20")] = p; g.State.Treasure[T(d, "t21")] = Kin;
            Pact(g, Kin);
            Take(g, "t31");
            g.EndTurn();
            while (g.State.Phase == CampaignPhase.Battle && !g.IsElder(g.State.Pending.Attacker)) g.Resolve(new BattleResult { PlayerWon = true });
            Assert.IsTrue(g.ElderEntered);
            Assert.AreEqual(CampaignPhase.Battle, g.State.Phase, "a contest waits");
            Assert.Greater(g.State.Contests.Count, 0, "and more behind it");

            var h = CampaignGame.Load(d, g.Save());
            Assert.AreEqual(g.Save(), h.Save());
            Assert.IsTrue(h.ElderEntered);
            CollectionAssert.AreEqual(g.Beats, h.Beats);
            CollectionAssert.AreEqual(g.State.Contests, h.State.Contests);
            Assert.AreEqual(p, h.TreasureHolder(T(d, "t20")));
            Assert.AreEqual(Kin, h.TreasureHolder(T(d, "t21")));
            Assert.AreEqual(p, h.TreasureHolder(T(d, "t31")));

            // Both play on alike: the contests, an oath, a round of Dread, the final battle pending.
            foreach (var x in new[] { g, h })
            {
                Win(x);
                Assert.AreEqual(ActionResult.Ok, x.Swear(Kin));
                foreach (int f in new[] { Dominion, Saints }) x.State.Owner[x.Capital(f)] = p;
                x.EndTurn(); Win(x);
                if (x.Owner(T(d, "t31")) != p) x.State.Owner[T(d, "t31")] = p;
                Assert.AreEqual(ActionResult.Ok, x.Attack(x.Spire));
            }
            Assert.AreEqual(g.Checksum(), h.Checksum());
            var k = CampaignGame.Load(d, h.Save());
            Assert.AreEqual(h.Save(), k.Save());
            Assert.IsTrue(k.State.Pending.Final);
            CollectionAssert.AreEqual(h.State.Pending.Joined, k.State.Pending.Joined);
            CollectionAssert.AreEqual(h.State.Pending.JoinedSworn, k.State.Pending.JoinedSworn);
            Assert.IsTrue(k.State.Factions[Kin].Sworn);
            Assert.AreEqual(h.Dread, k.Dread);
            Assert.Greater(k.Dread, 0);
            k.Resolve(new BattleResult { PlayerWon = true });
            Assert.AreEqual(Ending.LongTable, k.Ending);
            Assert.AreEqual(Ending.LongTable, CampaignGame.Load(d, k.Save()).Ending);
        }

        // A save written before the story: version 1, four factions, none of the new lines.
        static string OldSave(out int discovered)
        {
            var d = Defs();
            d.Factions.RemoveAt(d.Elder);
            d.Elder = -1;
            var g = CampaignGame.New(d, 11, "compact");
            g.State.Factions[g.Player].Food = 5000;
            g.State.Owner[T(d, "t02")] = g.Player;
            Take(g, "t20");
            for (int turn = 0; turn < 6 && !g.Over; turn++) CampaignAutoPlayer.PlayTurn(g);
            Assert.IsFalse(g.Over);
            discovered = g.DiscoveredCount;
            var lines = new List<string>();
            foreach (var raw in g.Save().Split('\n'))
            {
                if (raw.Length == 0) continue;
                string key = raw.Substring(0, raw.IndexOf('='));
                if (key == "treasure" || key == "story" || key == "beats" || key == "contests") continue;
                if (key == "campaign") { lines.Add("campaign=1"); continue; }
                if (key == "faction") { lines.Add(string.Join(",", raw.Split(',').Take(11))); continue; }
                lines.Add(raw);
            }
            return string.Join("\n", lines) + "\n";
        }

        [Test] public void ASaveFromBeforeTheStoryStillLoadsAndPlaysOn()
        {
            string old = OldSave(out int discovered);
            StringAssert.Contains("factions=4\n", old);
            StringAssert.DoesNotContain("story=", old);
            var d = Defs();
            var g = CampaignGame.Load(d, old);
            Assert.AreEqual(5, g.FactionCount);
            Assert.AreEqual(2, g.Player);
            Assert.IsFalse(g.Alive(Elder));
            Assert.IsFalse(g.ElderEntered);
            Assert.AreEqual(0, g.Dread);
            Assert.AreEqual(discovered, g.DiscoveredCount);
            Assert.GreaterOrEqual(g.Treasures(g.Player), 1, "what was found before the story carries its relic now");
            Assert.AreEqual(g.Player, g.TreasureHolder(T(d, "t20")));
            Assert.IsTrue(g.HasBeat(StoryBeat.Race));
            for (int f = 0; f < 4; f++) Assert.AreEqual(UnityState.Apart, g.UnityOf(f));
            for (int a = 0; a < 4; a++)
                for (int b = 0; b < 4; b++)
                    if (a != b) Assert.That(g.Relation(a, b), Is.InRange(-100, 100));
            Assert.AreEqual(0, g.Relation(0, Elder));

            // It saves in the new form and plays to an ending.
            var again = CampaignGame.Load(d, g.Save());
            Assert.AreEqual(g.Save(), again.Save());
            CampaignAutoPlayer.PlayToEnd(g, 150 + 5);
            Assert.IsTrue(g.Over);
            Assert.AreNotEqual(Ending.None, g.Ending);
        }

        [Test] public void TheAutoPlayerCanWinEachWay()
        {
            var d = CampaignDefs.Parse(File.ReadAllText(CampaignPath));
            var want = new[] { Ending.OpenHand, Ending.IronRoad, Ending.LongTable }; // the last march is the way out when the Dread is full
            var seen = new HashSet<Ending>();
            for (int seed = 1; seed <= 60 && !seen.IsSupersetOf(want); seed++)
            {
                var g = CampaignGame.New(d, seed, d.Factions[seed % 4].Id);
                CampaignAutoPlayer.PlayToEnd(g, 150 + 5);
                if (g.PlayerWon) seen.Add(g.Ending);
            }
            CollectionAssert.IsSubsetOf(want, seen);
        }
    }
}
