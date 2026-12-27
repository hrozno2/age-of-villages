using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // The Long Dry campaign, headless: the shipped campaign.json, the rules, the AI, save and load, and the hook that
    // starts a match with a battle's bonuses.
    public class CampaignTests
    {
        const string CampaignPath = "Assets/Game/Data/Resources/campaign.json";

        static CampaignDefs Defs() { return CampaignDefs.Parse(File.ReadAllText(CampaignPath)); }
        /// <summary>The shipped data with the flat attack price, for tests that walk several attacks in one turn.</summary>
        static CampaignDefs FlatDefs() { var d = Defs(); d.Rules.AttackFoodPerTerritory = 0; return d; }

        /// <summary>The shipped data without the Elder Pact: the conquest rules alone, as they were before the story.</summary>
        static CampaignDefs NoStoryDefs(bool flat = false)
        {
            var d = flat ? FlatDefs() : Defs();
            d.Factions.RemoveAt(d.Elder);
            d.Elder = -1;
            return d;
        }

        static int T(CampaignDefs d, string id) { return d.Territory(id); }

        [Test] public void TheMapHasVitroseauTerritoriesConnectedAndValid()
        {
            var d = Defs();
            Assert.That(d.Territories.Count, Is.InRange(26, 32));
            for (int i = 0; i < d.Territories.Count; i++)
            {
                var t = d.Territories[i];
                Assert.AreEqual("t" + (i + 1).ToString("00"), t.Id);
                Assert.That(t.X, Is.InRange(0, 100), t.Id);
                Assert.That(t.Y, Is.InRange(0, 100), t.Id);
                Assert.IsTrue(d.Terrains.Exists(x => x.Id == t.Terrain), t.Id + " terrain " + t.Terrain);
                Assert.IsTrue(d.Specials.Exists(x => x.Id == t.Special), t.Id + " special " + t.Special);
                Assert.IsTrue(new BattleSetup { Layout = t.Layout }.TryLayout(out _), t.Id + " layout " + t.Layout + " exists today");
                foreach (var m in t.Modifiers) Assert.IsNotNull(d.Modifier(m), t.Id + " modifier " + m);
                Assert.Greater(t.Links.Length, 0, t.Id);
                foreach (int k in t.Links) Assert.IsTrue(d.Adjacent(k, i), "links go both ways");
            }
            foreach (var te in d.Terrains) foreach (var m in te.Modifiers) Assert.IsNotNull(d.Modifier(m), te.Id + " modifier " + m);
            var seen = new bool[d.Territories.Count];
            var queue = new Queue<int>();
            queue.Enqueue(0); seen[0] = true;
            while (queue.Count > 0) foreach (int k in d.Territories[queue.Dequeue()].Links) if (!seen[k]) { seen[k] = true; queue.Enqueue(k); }
            Assert.IsTrue(System.Array.TrueForAll(seen, x => x), "every territory is reachable");
            var specials = new HashSet<string>();
            foreach (var t in d.Territories) specials.Add(t.Special);
            Assert.IsTrue(specials.SetEquals(new[] { "river", "ruin", "railhead", "well" }));
        }

        [Test] public void FourFactionsStartInHomeNationsWithFourTemperaments()
        {
            var d = Defs();
            CollectionAssert.AreEqual(new[] { "dominion", "saints", "compact", "kin", "elder" }, d.Factions.ConvertAll(f => f.Id));
            Assert.AreEqual(4, d.Elder, "the Elder Pact is listed last, so older saves keep their faction numbers");
            var temps = new HashSet<string>();
            foreach (var f in d.Factions)
            {
                if (f.Elder) continue;
                var cap = d.Territories[d.Territory(f.Capital)];
                Assert.IsTrue(cap.Capital, f.Id);
                foreach (var sid in f.Start) Assert.GreaterOrEqual(d.Territory(sid), 0, f.Id + " start " + sid);
                temps.Add(f.Temperament);
                Assert.IsNotNull(d.Temperaments.Find(t => t.Id == f.Temperament), f.Temperament);
            }
            Assert.AreEqual(4, temps.Count, "four distinct temperaments");
            var g = CampaignGame.New(d, 1, "compact");
            Assert.AreEqual(2, g.Player);
            for (int f = 0; f < 4; f++) Assert.AreEqual(2, g.Held(f));
            Assert.AreEqual(0, g.Held(d.Elder), "the Elder Pact holds nothing until the story wakes it");
            Assert.IsFalse(g.Alive(d.Elder));
            Assert.AreEqual(d.Territories.Count - 8, g.Held(-1), "settled outsiders and unknown lands start neutral");
            Assert.AreEqual(3, CountEvents(g, EventKind.Greet), "every rival leader greets the player");
        }

        static int CountEvents(CampaignGame g, EventKind k)
        {
            int n = 0;
            foreach (var e in g.Events) if (e.Kind == k) n++;
            return n;
        }

        [Test] public void AnAttackStartsABattleWithTheHeldBonusesAndAWinTakesTheTerritory()
        {
            var d = Defs();
            var g = CampaignGame.New(d, 3, "compact");
            Assert.AreEqual(ActionResult.NotNeighbour, g.Attack(T(d, "t15")));
            Assert.AreEqual(ActionResult.OwnTerritory, g.Attack(T(d, "t03")));
            int food = g.Food(2);
            int price = g.AttackFoodCost(2);
            Assert.AreEqual(d.Rules.AttackFood + d.Rules.AttackFoodPerTerritory * 2, price, "an attack costs more food the more land is held");
            Assert.AreEqual(ActionResult.Ok, g.Attack(T(d, "t02")));
            Assert.AreEqual(CampaignPhase.Battle, g.State.Phase);
            Assert.AreEqual(food - price, g.Food(2));
            var b = g.State.Pending;
            Assert.AreEqual("t02", b.TerritoryId);
            Assert.AreEqual("compact", b.AttackerId);
            Assert.AreEqual("", b.DefenderId, "unclaimed land");
            Assert.IsTrue(b.PlayerAttacks);
            // compact holds t01 (well -> free saloon) and t03 (railhead -> gold +150); t02 marsh grants fords (attacker wave +5).
            Assert.AreEqual(150, b.PlayerBonus.StartGold);
            Assert.AreEqual(5, b.PlayerBonus.WavePercent);
            CollectionAssert.AreEqual(new[] { "saloon" }, b.PlayerBonus.FreeBuildings);
            Assert.AreEqual("Splitwater", b.Layout);
            CollectionAssert.Contains(b.Modifiers, "fords");
            Assert.AreEqual(ActionResult.NotYourTurn, g.EndTurn(), "the battle must be fought first");
            g.Resolve(new BattleResult { PlayerWon = true });
            Assert.AreEqual(2, g.Owner(T(d, "t02")));
            Assert.AreEqual(ActionResult.AlreadyActed, g.Attack(T(d, "t06")), "one attack a turn");
        }

        [Test] public void BuyingAndFortifyingSpendGoldAndShowInTheNextBattle()
        {
            var d = Defs();
            var g = CampaignGame.New(d, 3, "compact");
            int gold = g.Gold(2);
            Assert.AreEqual(ActionResult.Ok, g.Fortify(T(d, "t01")));
            Assert.AreEqual(1, g.FortLevel(T(d, "t01")));
            Assert.AreEqual(ActionResult.NotYours, g.Fortify(T(d, "t11")));
            g.State.Factions[2].Gold = 1000;
            Assert.AreEqual(ActionResult.Ok, g.Buy(BuyKind.FirstWave));
            Assert.AreEqual(ActionResult.Ok, g.Buy(BuyKind.FreeBuilding));
            Assert.AreEqual(1000 - d.Rules.BuyWavePrice - d.Rules.BuyBuildingPrice, g.Gold(2));
            Assert.Less(g.Gold(2), gold + 1000);
            g.Attack(T(d, "t02"));
            var b = g.State.Pending.PlayerBonus;
            Assert.AreEqual(5 + d.Rules.BuyWavePercent, b.WavePercent);
            CollectionAssert.Contains(b.FreeBuildings, d.Rules.BuyBuilding);
            g.Resolve(new BattleResult { PlayerWon = false });
            Assert.AreEqual(-1, g.Owner(T(d, "t02")), "a lost battle takes nothing");
            Assert.AreEqual(0, g.State.Factions[2].BuyWave, "bought bonuses are spent on the battle");
        }

        [Test] public void AttackingAPactPartnerIsABetrayalItsLeaderRemembers()
        {
            var d = Defs();
            var g = CampaignGame.New(d, 5, "compact");
            int kin = 3;
            g.State.Relation[g.State.Pair(2, kin)] = g.State.Relation[g.State.Pair(kin, 2)] = 60;
            Assert.AreEqual(ActionResult.Ok, g.ProposePact(kin));
            Assert.AreEqual(Stance.Pact, g.StanceOf(2, kin));
            Assert.AreEqual(ActionResult.Ok, g.Attack(T(d, "t04")));
            Assert.AreEqual(Stance.War, g.StanceOf(2, kin));
            Assert.AreEqual(1, g.MemoryOf(kin, 2).Betrayals);
            Assert.Less(g.Relation(kin, 2), 60 + d.Rules.PactGain - d.Rules.BetrayPenalty / 2, "the fickle kin still feel it");
            Assert.Less(g.Relation(0, 2), 0, "other leaders saw it too");
            bool said = false;
            foreach (var e in g.Events) if (e.Kind == EventKind.Betrayed && e.Speaker == kin && e.Quote == CampaignEvents.Betray) said = true;
            Assert.IsTrue(said, "the betrayed leader has a line");
            Assert.Less(g.Trust(kin, 2), g.Relation(kin, 2), "the betrayal still costs trust beyond the relation");
        }

        [Test] public void TemperamentsWeighTheSameTradeDifferently()
        {
            var d = Defs();
            var g = CampaignGame.New(d, 7, "compact");
            var deal = new TradeDeal { GiveGold = 100, AskFood = 100 };
            Assert.IsTrue(g.AcceptsTrade(3, 2, deal), "the fickle kin take an even deal");
            Assert.IsFalse(g.AcceptsTrade(0, 2, deal), "the calculating dominion want more");
            Assert.IsTrue(g.AcceptsTrade(0, 2, new TradeDeal { GiveGold = 150, AskFood = 100 }));
            g.State.Relation[g.State.Pair(0, 2)] = g.State.Relation[g.State.Pair(2, 0)] = 80;
            Assert.IsTrue(g.AcceptsTrade(0, 2, deal), "good relations soften the price");
            int food = g.Food(2);
            Assert.AreEqual(ActionResult.Ok, g.OfferTrade(3, deal));
            Assert.AreEqual(food + 100, g.Food(2));
            Assert.AreEqual(ActionResult.AlreadyActed, g.OfferTrade(3, deal), "one proposal a leader a turn");
            Assert.AreEqual(ActionResult.CannotAfford, g.OfferTrade(1, new TradeDeal { GiveGold = 99999 }));
        }

        [Test] public void LeadersGangUpOnWhoeverIsFarAhead()
        {
            var d = Defs();
            var g = CampaignGame.New(d, 9, "compact");
            foreach (var id in new[] { "t02", "t06", "t07", "t08", "t09", "t12", "t20", "t21", "t25", "t26" }) g.State.Owner[T(d, id)] = 2;
            Assert.AreEqual(2, g.FarAhead());
            for (int f = 0; f < 4; f++)
                if (f != 2) g.State.Relation[g.State.Pair(f, 2)] = g.State.Relation[g.State.Pair(2, f)] = 50;
            Assert.IsFalse(g.AcceptsPact(0, 2), "nobody signs a pact with the runaway");
            for (int turn = 0; turn < 6 && !g.Over; turn++)
            {
                g.EndTurn();
                while (g.State.Phase == CampaignPhase.Battle) g.Resolve(new BattleResult { PlayerWon = true });
            }
            int wars = 0;
            for (int f = 0; f < 4; f++) if (f != 2 && g.StanceOf(f, 2) == Stance.War) wars++;
            Assert.GreaterOrEqual(wars, 1, "a neighbour turns on the leader");
            for (int f = 0; f < 4; f++) if (f != 2) Assert.Less(g.Relation(f, 2), 50, "relations sour");
        }

        [Test] public void AWeakLeaderOffersThePlayerAPact()
        {
            var d = Defs();
            var g = CampaignGame.New(d, 11, "compact");
            // kin lose t04 to the player, leaving only t05.
            g.State.Owner[T(d, "t04")] = 2;
            g.EndTurn();
            while (g.State.Phase == CampaignPhase.Battle) g.Resolve(new BattleResult { PlayerWon = true });
            bool offered = false;
            foreach (var o in g.Offers) if (o.From == 3 && o.Kind == OfferKind.Pact) offered = true;
            Assert.IsTrue(offered, "kin, down to one territory, seek a pact");
            int i = 0;
            while (i < g.Offers.Count && !(g.Offers[i].From == 3 && g.Offers[i].Kind == OfferKind.Pact)) i++;
            Assert.AreEqual(ActionResult.Ok, g.AcceptOffer(i));
            Assert.AreEqual(Stance.Pact, g.StanceOf(2, 3));
        }

        [Test] public void HoldingEveryRivalCapitalWins()
        {
            var d = NoStoryDefs(true);
            var g = CampaignGame.New(d, 13, "compact");
            g.State.Owner[T(d, "t11")] = 2; g.State.Owner[T(d, "t16")] = 2;
            Assert.IsFalse(g.Wins(2));
            Assert.AreEqual(ActionResult.Ok, g.Attack(T(d, "t05")));
            g.Resolve(new BattleResult { PlayerWon = true });
            Assert.IsTrue(g.Over);
            Assert.IsTrue(g.PlayerWon);
            Assert.AreEqual(3, CountEvents(g, EventKind.Won), "each rival concedes with a line");
        }

        [Test] public void Holding18TerritoriesWinsAndLosingAllLoses()
        {
            var d = NoStoryDefs();
            var g = CampaignGame.New(d, 13, "kin");
            for (int i = 6; i < 24; i++) g.State.Owner[i] = 3;
            Assert.GreaterOrEqual(g.Held(3), d.Rules.WinTerritories);
            Assert.IsFalse(g.Wins(3), "18 territories alone do not win while the final spine discovery is unfound");
            g.State.DiscoveredBy[T(d, "t32")] = 3;
            Assert.IsTrue(g.Wins(3), "holding 18 territories after the final spine discovery wins");
            var h = CampaignGame.New(d, 13, "kin");
            foreach (var id in new[] { "t02", "t06", "t07", "t08" }) h.State.Owner[T(d, id)] = 2;
            h.State.Relation[h.State.Pair(2, 3)] = h.State.Relation[h.State.Pair(3, 2)] = -90;
            h.State.Stances[h.State.Pair(2, 3)] = h.State.Stances[h.State.Pair(3, 2)] = Stance.War;
            // The player fights every defence and loses it; sooner or later the compact take the capital.
            for (int turn = 0; turn < 40 && !h.Over; turn++)
            {
                h.EndTurn();
                while (h.State.Phase == CampaignPhase.Battle) h.Resolve(new BattleResult { PlayerWon = false });
            }
            Assert.IsTrue(h.Over);
            Assert.IsFalse(h.PlayerWon);
            Assert.IsTrue(CountEvents(h, EventKind.Lost) == 1);
        }

        [Test] public void SpineOpensInOrderAndDiscoveriesTriggerOnceAndSave()
        {
            var d = FlatDefs();
            int unknown = 0, spine = 0;
            foreach (var t in d.Territories)
            {
                if (t.Unknown) unknown++;
                if (t.Spine > 0) { spine++; Assert.IsTrue(t.Unknown, t.Id); }
                if (!string.IsNullOrEmpty(t.DiscoveryModifier)) Assert.IsNotNull(d.Modifier(t.DiscoveryModifier), t.Id);
            }
            Assert.AreEqual(13, unknown, "8 Kade + 5 Outer Cabals unknown regions");
            Assert.AreEqual(8, spine, "8 spine discoveries");
            for (int s = 1; s <= 8; s++) Assert.GreaterOrEqual(d.Territories.FindIndex(t => t.Spine == s), 0, "spine " + s);

            var g = CampaignGame.New(d, 21, "compact");
            int t21 = T(d, "t21"), t24 = T(d, "t24"), t25 = T(d, "t25"), t26 = T(d, "t26"), t28 = T(d, "t28");
            // Player borders t25 -> t24 (spine 2) if holding t25, but spine 2 is locked until spine 1 (t21) is found.
            g.State.Owner[t25] = 2;
            Assert.IsTrue(g.SpineLocked(t24, out int req));
            Assert.AreEqual(t21, req);
            Assert.AreEqual(ActionResult.Locked, g.Attack(t24));
            Assert.IsFalse(g.Targets(2).Contains(t24));

            // Discover spine 1 (t21): grants +80 food once and unlocks spine 2.
            int foodBefore = g.Food(2);
            Assert.AreEqual(ActionResult.Ok, g.Attack(t21));
            g.Resolve(new BattleResult { PlayerWon = true });
            Assert.IsTrue(g.IsDiscovered(t21));
            Assert.AreEqual(2, g.DiscoveredBy(t21));
            Assert.AreEqual(foodBefore - d.Rules.AttackFood + d.Territories[t21].DiscoveryFood, g.Food(2));
            Assert.AreEqual(1, CountEvents(g, EventKind.Discovered));
            Assert.IsFalse(g.SpineLocked(t24, out _));
            Assert.IsTrue(g.Targets(2).Contains(t24));

            // Discover a modifier region (t26 -> openGround: attacker +50 startGold) and save/load mid-campaign.
            g.State.Factions[2].Attacks = 0;
            Assert.AreEqual(ActionResult.Ok, g.Attack(t26));
            g.Resolve(new BattleResult { PlayerWon = true });
            Assert.AreEqual(2, g.DiscoveredCount);
            CollectionAssert.AreEqual(new[] { t21, t26 }, g.Discoveries);

            string saved = g.Save();
            var loaded = CampaignGame.Load(d, saved);
            Assert.AreEqual(saved, loaded.Save());
            Assert.AreEqual(g.Checksum(), loaded.Checksum());
            CollectionAssert.AreEqual(new[] { t21, t26 }, loaded.Discoveries);

            // A subsequent battle on t28 uses the discovered openGround attacker bonus (+50 startGold on top of held railheads).
            loaded.State.Owner[T(d, "t14")] = 2;
            loaded.State.Factions[2].Attacks = 0;
            // t28 (spine 4) is still locked while spine 3 (t27) is unfound.
            Assert.AreEqual(ActionResult.Locked, loaded.Attack(t28));
            // Mark spine 2 & 3 found by rival: anyone can now attack t28.
            loaded.State.DiscoveredBy[t24] = 0;
            loaded.State.DiscoveredBy[T(d, "t27")] = 0;
            Assert.AreEqual(ActionResult.Ok, loaded.Attack(t28));
            var b = loaded.State.Pending;
            Assert.GreaterOrEqual(b.PlayerBonus.StartGold, 50, "openGround discovery modifier applies to battles");
            loaded.Resolve(new BattleResult { PlayerWon = true });

            // Losing and retaking t21 never fires its discovery a second time.
            loaded.State.Owner[t21] = 3;
            loaded.State.Factions[2].Attacks = 0;
            Assert.AreEqual(ActionResult.Ok, loaded.Attack(t21));
            int foodAgain = loaded.Food(2);
            loaded.Resolve(new BattleResult { PlayerWon = true });
            Assert.AreEqual(foodAgain, loaded.Food(2), "discovery reward only fires once");
            Assert.AreEqual(3, loaded.DiscoveredCount);
        }

        [Test] public void NonSpineDiscoveryAlsoFiresOnceAndStaysStableWhenRegionChangesHands()
        {
            var d = FlatDefs();
            // Manually set up a game where faction 2 owns t01, t03 (compact start)
            // and borders t21. Then capture t20 (non-spine, +60 food) which
            // is adjacent to t21.
            var g = CampaignGame.New(d, 3, "compact");

            // Capture the spine t21 first so faction 2 borders t20.
            int t21 = T(d, "t21");
            g.State.Factions[2].Attacks = 0;
            Assert.AreEqual(ActionResult.Ok, g.Attack(t21));
            Assert.AreEqual(CampaignPhase.Battle, g.State.Phase);
            g.Resolve(new BattleResult { PlayerWon = true });
            Assert.AreEqual(2, g.Owner(t21));

            // Now capture non-spine t20 (+60 food).
            int t20 = T(d, "t20");
            Assert.IsTrue(g.Borders(g.Player, t20), "Should border t20 via t21");
            g.State.Factions[2].Attacks = 0;
            Assert.AreEqual(ActionResult.Ok, g.Attack(t20));
            Assert.AreEqual(CampaignPhase.Battle, g.State.Phase);
            g.Resolve(new BattleResult { PlayerWon = true });

            Assert.IsTrue(g.IsDiscovered(t20), "t20 discovered on capture");
            Assert.AreEqual(2, g.DiscoveredBy(t20));
            int foodAfterCapture1 = g.Food(2);
            // t21(+80) + t20(+60) both discovered: 100 + 80 + 60 - 30 - 30 = 180
            Assert.AreEqual(180, foodAfterCapture1, "Non-spine discovery bonus applied (after spine capture too)");

            // Now retake t20: set to faction 0, then attack back.
            int foodBeforeRetake = g.Food(2); // 180
            g.State.Owner[t20] = 0;
            g.State.Factions[2].Attacks = 0;
            Assert.IsTrue(g.Borders(g.Player, t20), "Should still border t20 after retake");
            Assert.AreEqual(ActionResult.Ok, g.Attack(t20));
            int foodBeforeResolve = g.Food(2); // before battle resolves
            g.Resolve(new BattleResult { PlayerWon = true });
            int foodAfterCapture2 = g.Food(2);

            // foodBeforeRetake(180) -> before resolve: 180 - 30 = 150 -> after resolve: 150
            Assert.AreEqual(150, foodBeforeResolve, "Attack cost deducted before resolve");
            Assert.AreEqual(150, foodAfterCapture2, "No second discovery bonus on retake");
            Assert.AreEqual(2, g.DiscoveredBy(t20), "Discoverer unchanged after retake");
        }

        [Test] public void SpineOpensForAnyoneOnceTheEarlierSpineIsDiscovered()
        {
            var d = FlatDefs();
            var g = CampaignGame.New(d, 21, "compact");
            int t21 = T(d, "t21"), t24 = T(d, "t24"), t27 = T(d, "t27"), t25 = T(d, "t25"), t26 = T(d, "t26");
            g.State.Owner[t25] = 2;
            g.State.Owner[t26] = 2;

            Assert.IsTrue(g.SpineLocked(t24, out int req), "spine 2 waits on spine 1");
            Assert.AreEqual(t21, req);
            Assert.IsTrue(g.SpineLocked(t27, out req));
            Assert.AreEqual(t24, req, "spine 3 waits on spine 2");

            // A rival, not the player (compact is 2), finds spine 1.
            g.State.DiscoveredBy[t21] = 0;
            Assert.IsFalse(g.SpineLocked(t24, out _), "anyone's discovery unlocks the next spine");
            Assert.IsTrue(g.SpineLocked(t27, out req), "spine 3 still waits on spine 2");
            Assert.AreEqual(t24, req);
            Assert.IsFalse(g.Targets(2).Contains(t27), "locked target is hidden from Targets");
            Assert.IsTrue(g.Targets(2).Contains(t24), "unlocked target is offered");

            // Another rival finds spine 2; the player never found either.
            g.State.DiscoveredBy[t24] = 3;
            Assert.IsFalse(g.SpineLocked(t27, out _));
            Assert.IsTrue(g.Targets(2).Contains(t27));
            Assert.AreEqual(0, g.DiscoveredBy(t21));
            Assert.AreEqual(3, g.DiscoveredBy(t24));
            Assert.AreEqual(ActionResult.Ok, g.Attack(t27));
        }

        [Test] public void DiscoveringIronpassPaysItsGoldOnce()
        {
            var d = FlatDefs();
            var g = CampaignGame.New(d, 3, "compact");
            int t21 = T(d, "t21"), t24 = T(d, "t24"), t25 = T(d, "t25");
            Assert.AreEqual(120, d.Territories[t24].DiscoveryGold, "Ironpass discovery gold");
            g.State.Owner[t25] = 2;
            g.State.DiscoveredBy[t21] = 2;
            int goldBefore = g.Gold(2);
            int foodBefore = g.Food(2);

            Assert.AreEqual(ActionResult.Ok, g.Attack(t24));
            g.Resolve(new BattleResult { PlayerWon = true });
            Assert.IsTrue(g.IsDiscovered(t24));
            Assert.AreEqual(2, g.DiscoveredBy(t24));
            Assert.AreEqual(goldBefore + 120, g.Gold(2), "one-off discovery gold");
            Assert.AreEqual(foodBefore - d.Rules.AttackFood, g.Food(2), "no discovery food");
            Assert.AreEqual(1, CountEvents(g, EventKind.Discovered));

            // Lose and retake it: the reward does not fire a second time.
            g.State.Owner[t24] = 0;
            g.State.Factions[2].Attacks = 0;
            int goldAfterFirst = g.Gold(2);
            Assert.AreEqual(ActionResult.Ok, g.Attack(t24));
            g.Resolve(new BattleResult { PlayerWon = true });
            Assert.AreEqual(2, g.Owner(t24));
            Assert.AreEqual(goldAfterFirst, g.Gold(2), "retake pays no second discovery gold");
            Assert.AreEqual(2, g.DiscoveredBy(t24));
            Assert.AreEqual(1, CountEvents(g, EventKind.Discovered));
        }

        [Test] public void SaveAndLoadPreservesDiscoveryOrder()
        {
            var d = FlatDefs();
            var g = CampaignGame.New(d, 7, "compact");
            int t20 = T(d, "t20"), t21 = T(d, "t21"), t25 = T(d, "t25");
            // Order is deliberately not territory-index order: t21, then t20, then t25.
            int[] order = { t21, t20, t25 };
            foreach (int t in order)
            {
                Assert.AreEqual(ActionResult.Ok, g.Attack(t));
                g.Resolve(new BattleResult { PlayerWon = true });
                g.State.Factions[2].Attacks = 0;
            }
            CollectionAssert.AreEqual(order, g.Discoveries);

            string saved = g.Save();
            StringAssert.Contains("discoveredOrder=", saved);
            var loaded = CampaignGame.Load(d, saved);
            Assert.AreEqual(saved, loaded.Save());
            Assert.AreEqual(g.Checksum(), loaded.Checksum());
            CollectionAssert.AreEqual(order, loaded.Discoveries, "order survives save and load");
            for (int i = 0; i < order.Length; i++)
                Assert.AreEqual(g.DiscoveredBy(order[i]), loaded.DiscoveredBy(order[i]), "discoverer of " + d.Territories[order[i]].Id);

            // A retake after loading still fires nothing and leaves the order alone.
            loaded.State.Owner[t20] = 0;
            loaded.State.Factions[2].Attacks = 0;
            Assert.AreEqual(ActionResult.Ok, loaded.Attack(t20));
            loaded.Resolve(new BattleResult { PlayerWon = true });
            Assert.AreEqual(3, loaded.DiscoveredCount);
            Assert.AreEqual(2, loaded.DiscoveredBy(t20));
            CollectionAssert.AreEqual(order, loaded.Discoveries);
        }

        [Test] public void HoldingEnoughTerritoriesWithoutFinalSpineDoesNotWin()
        {
            var d = NoStoryDefs();
            Assert.AreNotEqual(0, d.Rules.WinNeedsFinalSpine, "the rule is on in campaign.json");
            var g = CampaignGame.New(d, 29, "kin");
            // 18 extra regions, avoiding the rival capitals t01/t11/t16 so only the count condition is in play.
            foreach (var id in new[] { "t02", "t03", "t06", "t07", "t08", "t09", "t10", "t12", "t13", "t14", "t15", "t17", "t18", "t19", "t20", "t21", "t22", "t23" })
                g.State.Owner[T(d, id)] = 3;
            Assert.GreaterOrEqual(g.Held(3), d.Rules.WinTerritories);
            Assert.IsFalse(g.FinalSpineDiscovered());
            Assert.IsFalse(g.Wins(3), "territory count alone cannot win before the final spine");

            // Even every other spine discovery is not enough: it is the last one that is required.
            for (int s = 1; s < g.MaxSpine; s++) g.State.DiscoveredBy[g.SpineTerritory(s)] = 3;
            Assert.IsFalse(g.FinalSpineDiscovered());
            Assert.IsFalse(g.Wins(3));

            g.State.DiscoveredBy[T(d, "t32")] = 3;
            Assert.IsTrue(g.FinalSpineDiscovered());
            Assert.IsTrue(g.Wins(3), "count plus final spine wins");
        }

        [Test] public void SameSeedAndActionsGiveSameDiscoveriesOnSameTurns()
        {
            var d = Defs();
            var a = CampaignGame.New(d, 42, "saints");
            var b = CampaignGame.New(d, 42, "saints");
            var knownA = new HashSet<int>(a.Discoveries);
            var knownB = new HashSet<int>(b.Discoveries);
            var seqA = new List<string>();
            var seqB = new List<string>();
            for (int turn = 0; !a.Over && turn < 40; turn++)
            {
                int turnA = a.State.Turn, turnB = b.State.Turn;
                CampaignAutoPlayer.PlayTurn(a);
                CampaignAutoPlayer.PlayTurn(b);
                Assert.AreEqual(turnA, turnB);
                foreach (int t in a.Discoveries)
                    if (knownA.Add(t)) seqA.Add(d.Territories[t].Id + "@" + turnA);
                foreach (int t in b.Discoveries)
                    if (knownB.Add(t)) seqB.Add(d.Territories[t].Id + "@" + turnB);
                CollectionAssert.AreEqual(seqA, seqB, "turn " + turnA + ": discoveries and their turns match");
                Assert.AreEqual(a.Checksum(), b.Checksum(), "turn " + turnA);
            }
            Assert.Greater(seqA.Count, 0, "the run discovered at least one region");
        }

        [Test] public void EveryTerrainWeatherIsNullOrAKnownWeatherId()
        {
            var d = Defs();
            var gd = TestWorld.LoadDefs();
            var ids = new HashSet<string>();
            Assert.IsNotNull(gd.weather);
            foreach (var w in gd.weather.weather) ids.Add(w.id);
            int withWeather = 0, without = 0;
            foreach (var te in d.Terrains)
            {
                if (te.Weather == null) { without++; continue; }
                Assert.IsTrue(ids.Contains(te.Weather), te.Id + " weather " + te.Weather + " is a defs.json weather id");
                withWeather++;
            }
            Assert.Greater(withWeather, 0, "some terrains name a weather");
            Assert.Greater(without, 0, "some terrains leave weather unset");
        }

        [Test] public void TerrainsWithWeatherCarryItIntoTheirBattles()
        {
            var d = Defs();
            var g = CampaignGame.New(d, 3, "compact");
            int checkedTerrains = 0;
            foreach (var te in d.Terrains)
            {
                if (te.Weather == null) continue;
                int tIdx = d.Territories.FindIndex(t => t.Terrain == te.Id);
                Assert.GreaterOrEqual(tIdx, 0, "a territory uses terrain " + te.Id);
                var b = g.MakeBattle(0, tIdx, 123, -1, -1);
                string own = d.Territories[tIdx].Weather; // a territory may name its own
                Assert.AreEqual(own, b.Weather, te.Id + " battle weather");
                Assert.AreEqual(own, b.ToMatchSetup().Weather, te.Id + " match setup weather");
                checkedTerrains++;
            }
            Assert.Greater(checkedTerrains, 0);

            int snowTerritory = d.Territories.FindIndex(t => t.Terrain == "snowforest");
            Assert.GreaterOrEqual(snowTerritory, 0);
            var snowBattle = g.MakeBattle(0, snowTerritory, 123, -1, -1);
            Assert.AreEqual("snow", snowBattle.Weather);
            var match = new Match(snowBattle.ToMatchSetup(), TestWorld.LoadDefs());
            Assert.IsNotNull(match.State.Weather);
            Assert.AreEqual("snow", match.State.Weather.id, "a snow region battle starts with snow weather");
        }

        [Test] public void TerrainWithoutWeatherLeavesBattleWeatherNull()
        {
            var d = Defs();
            var g = CampaignGame.New(d, 3, "compact");
            int t06 = T(d, "t06"), t15 = T(d, "t15");
            Assert.AreEqual("craters", d.Territories[t06].Terrain);
            Assert.AreEqual("ruins", d.Territories[t15].Terrain);
            Assert.IsNull(d.Terrain("craters").Weather);
            Assert.IsNull(d.Terrain("ruins").Weather);
            foreach (int t in new[] { t06, t15 })
            {
                var b = g.MakeBattle(0, t, 123, -1, -1);
                Assert.IsNull(b.Weather, d.Territories[t].Id + " battle weather");
                Assert.IsNull(b.ToMatchSetup().Weather, d.Territories[t].Id + " match setup weather");
                var m = new Match(b.ToMatchSetup(), TestWorld.LoadDefs());
                Assert.IsNull(m.State.Weather, d.Territories[t].Id + " match starts with no weather");
            }
        }

        [Test] public void CampaignSaveRoundTripKeepsBattleWeather()
        {
            var d = Defs();
            var g = CampaignGame.New(d, 3, "compact");
            int t02 = T(d, "t02");
            Assert.AreEqual(ActionResult.Ok, g.Attack(t02));
            Assert.AreEqual(CampaignPhase.Battle, g.State.Phase);
            Assert.AreEqual("rain", g.State.Pending.Weather);
            Assert.AreEqual("rain", g.State.Pending.ToMatchSetup().Weather);
            string saved = g.Save();
            var loaded = CampaignGame.Load(d, saved);
            Assert.AreEqual(saved, loaded.Save(), "save text shape unchanged");
            Assert.AreEqual(g.Checksum(), loaded.Checksum());
            Assert.AreEqual(CampaignPhase.Battle, loaded.State.Phase);
            Assert.AreEqual("rain", loaded.State.Pending.Weather);
            Assert.AreEqual("rain", loaded.State.Pending.ToMatchSetup().Weather);
        }

        [Test] public void TheSameSeedPlaysTheSameCampaign()
        {
            var d = Defs();
            var a = CampaignGame.New(d, 42, "saints");
            var b = CampaignGame.New(d, 42, "saints");
            for (int i = 0; i < 30 && !a.Over; i++)
            {
                CampaignAutoPlayer.PlayTurn(a);
                CampaignAutoPlayer.PlayTurn(b);
                Assert.AreEqual(a.Checksum(), b.Checksum(), "turn " + a.State.Turn);
            }
            Assert.AreNotEqual(CampaignGame.New(d, 43, "saints").Checksum(), CampaignGame.New(d, 42, "saints").Checksum());
        }

        [Test] public void SaveAndLoadRoundTripMidCampaign()
        {
            var d = Defs();
            var g = CampaignGame.New(d, 77, "dominion");
            for (int i = 0; i < 12 && !g.Over; i++) CampaignAutoPlayer.PlayTurn(g);
            Assert.IsFalse(g.Over);
            // Mid-battle too: start an attack and save before its result.
            int target = g.BestTarget(g.Player, true, -1);
            if (target >= 0) Assert.AreEqual(ActionResult.Ok, g.Attack(target));
            string save = g.Save();
            var h = CampaignGame.Load(d, save);
            Assert.AreEqual(save, h.Save());
            Assert.AreEqual(g.Checksum(), h.Checksum());
            if (target >= 0)
            {
                Assert.AreEqual(CampaignPhase.Battle, h.State.Phase);
                Assert.AreEqual(g.State.Pending.Seed, h.State.Pending.Seed);
                Assert.AreEqual(g.AutoResolve(g.State.Pending).PlayerWon, h.AutoResolve(h.State.Pending).PlayerWon);
                CollectionAssert.AreEqual(g.State.Pending.PlayerBonus.FreeBuildings, h.State.Pending.PlayerBonus.FreeBuildings);
            }
            for (int i = 0; i < 40 && !g.Over; i++)
            {
                CampaignAutoPlayer.PlayTurn(g);
                CampaignAutoPlayer.PlayTurn(h);
                Assert.AreEqual(g.Checksum(), h.Checksum(), "turn " + g.State.Turn);
            }
        }

        // The soak: 100 seeded campaigns of "The Race for Kade", the player rotating through the nations, played to an
        // end by the auto-player. Every one ends; each of the three ways to win turns up.
        [Test] public void OneHundredCampaignsPlayToAnEnd()
        {
            var d = Defs();
            var endings = new int[7];
            int act3 = 0, banner = 0, timeUps = 0, minTurns = int.MaxValue, maxTurns = 0, total = 0, relics = 0, strikes = 0;
            for (int seed = 1; seed <= 100; seed++)
            {
                var g = CampaignGame.New(d, seed, d.Factions[seed % 4].Id);
                int guard = 0;
                while (!g.Over && guard++ < 700)
                {
                    CampaignAutoPlayer.PlayTurn(g);
                    foreach (var e in g.Events) if (e.Kind == EventKind.Attack && e.Faction == d.Elder) strikes++;
                }
                Assert.IsTrue(g.Over, "seed " + seed + " ended");
                Assert.AreNotEqual(Ending.None, g.Ending, "seed " + seed + " has an ending");
                Assert.AreEqual(g.PlayerWon, g.Ending == Ending.OpenHand || g.Ending == Ending.IronRoad || g.Ending == Ending.LongTable || g.Ending == Ending.LastMarch, "seed " + seed);
                if (g.PlayerWon) { Assert.IsTrue(g.BannerFlying || g.Ending == Ending.LastMarch, "seed " + seed); Assert.AreEqual(g.Player, g.Owner(g.Spire), "seed " + seed); }
                int turns = g.State.Turn;
                endings[(int)g.Ending]++;
                if (turns > 150) timeUps++;
                if (g.ElderEntered) act3++;
                if (g.HasBeat(StoryBeat.Banner)) banner++;
                relics += g.Treasures(g.Player);
                minTurns = turns < minTurns ? turns : minTurns;
                maxTurns = turns > maxTurns ? turns : maxTurns;
                total += turns;
            }
            TestContext.Out.WriteLine("campaign soak: The Open Hand " + endings[(int)Ending.OpenHand] + ", The Iron Road " + endings[(int)Ending.IronRoad]
                + ", The Long Table " + endings[(int)Ending.LongTable] + ", the last march " + endings[(int)Ending.LastMarch] + ", fallen " + endings[(int)Ending.Fallen]
                + "; reached Act III " + act3 + "; Banner raised " + banner + "; Elder Pact strikes " + strikes + "; relics carried, mean " + relics / 100
                + "; turns min " + minTurns + ", mean " + total / 100 + ", max " + maxTurns + "; time-ups " + timeUps);
            Assert.Greater(endings[(int)Ending.OpenHand], 0, "some campaigns end with every nation sworn");
            Assert.Greater(endings[(int)Ending.IronRoad], 0, "some end with every nation taken");
            Assert.Greater(endings[(int)Ending.LongTable], 0, "some end mixed");
            Assert.Greater(strikes, 0, "the Elder Pact strikes outward");
            Assert.GreaterOrEqual(act3, 90, "nearly every campaign reaches Act III");
            Assert.That(total / 100, Is.InRange(15, 100), "a campaign lasts a sensible number of turns");
            Assert.LessOrEqual(timeUps, 10, "few campaigns run past 150 turns");
        }

        // Overnight (Tools/overnight.sh): CAMPAIGN_SEEDS campaigns a nation, each played beside a copy that is saved and
        // loaded every fifth turn. Both must reach the same state every turn, and every campaign must end.
        [Test, Explicit("long: run by Tools/overnight.sh")]
        public void CampaignSoak()
        {
            int seeds = int.TryParse(System.Environment.GetEnvironmentVariable("CAMPAIGN_SEEDS"), out var n) ? n : 25;
            var d = Defs();
            var bad = new List<string>();
            var endings = new SortedDictionary<string, int>();
            for (int seed = 1001; seed < 1001 + seeds; seed++)
                for (int f = 0; f < 4; f++)
                {
                    string who = d.Factions[f].Id + " seed " + seed;
                    try
                    {
                        var g = CampaignGame.New(d, seed, d.Factions[f].Id);
                        var h = CampaignGame.New(d, seed, d.Factions[f].Id);
                        int guard = 0;
                        while (!g.Over && guard++ < 700)
                        {
                            CampaignAutoPlayer.PlayTurn(g);
                            if (guard % 5 == 0) h = CampaignGame.Load(d, h.Save());
                            CampaignAutoPlayer.PlayTurn(h);
                            if (g.Checksum() != h.Checksum()) { bad.Add(who + ": the loaded copy went its own way by turn " + g.State.Turn); break; }
                        }
                        if (!g.Over && guard >= 700) bad.Add(who + ": no ending by turn " + g.State.Turn);
                        string key = d.Factions[f].Id + " " + g.Ending;
                        endings.TryGetValue(key, out int c); endings[key] = c + 1;
                    }
                    catch (System.Exception e) { bad.Add(who + " threw: " + e); }
                }
            foreach (var k in endings) TestContext.Out.WriteLine("campaign soak: " + k.Key + " " + k.Value);
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        // Balance report over 200 seeded campaigns.
        [Test, Explicit]
        public void CampaignBalanceReport()
        {
            var d = Defs();
            var wins = new int[4];
            int timeUps = 0, minTurns = int.MaxValue, maxTurns = 0, totalTurns = 0;
            int regionChanges = 0;
            int[] regionCaptures = new int[d.Territories.Count];
            int maxSpine = 0;
            foreach (var t in d.Territories) if (t.Spine > maxSpine) maxSpine = t.Spine;
            var spineCounts = new int[maxSpine + 1];
            var spineTurnSums = new int[maxSpine + 1];
            var spineIntervals = new Dictionary<int, List<int>>();
            for (int s = 1; s <= maxSpine; s++)
                spineIntervals[s] = new List<int>();
            int campaignsWithLastSpine = 0;

            for (int seed = 1; seed <= 200; seed++)
            {
                string faction = d.Factions[seed % 4].Id;
                var g = CampaignGame.New(d, seed, faction);

                // Track discoveries turn-by-turn as the campaign plays.
                var knownBefore = new HashSet<int>(g.Discoveries);
                var prevSpineTurn = new int[maxSpine + 1];
                for (int s = 0; s <= maxSpine; s++) prevSpineTurn[s] = -1;
                bool reachedLast = false;
                var ownerBefore = new int[d.Territories.Count];

                for (int turn = 0; !g.Over && turn < 150 + 5; turn++)
                {
                    // PlayTurn resolves the player's attack before EndTurn clears Events and ends after
                    // EndRound has already advanced the turn, so remember the turn and owners before it.
                    int turnBefore = g.State.Turn;
                    System.Array.Copy(g.State.Owner, ownerBefore, ownerBefore.Length);
                    CampaignAutoPlayer.PlayTurn(g);

                    // Real ownership changes: surviving Captured events (AI moves and any battle settled
                    // after EndTurn cleared Events), plus any hand change hidden by the player's own
                    // attack being cleared before PlayTurn returns.
                    var prev = new int[d.Territories.Count];
                    System.Array.Copy(ownerBefore, prev, prev.Length);
                    foreach (var e in g.Events)
                    {
                        if (e.Kind != EventKind.Captured) continue;
                        int k = e.Territory;
                        if (e.Other != prev[k])
                        {
                            regionCaptures[k]++;
                            regionChanges++;
                            prev[k] = e.Other;
                        }
                        regionCaptures[k]++;
                        regionChanges++;
                        prev[k] = e.Faction;
                    }
                    for (int k = 0; k < prev.Length; k++)
                    {
                        if (g.State.Owner[k] != prev[k])
                        {
                            regionCaptures[k]++;
                            regionChanges++;
                        }
                    }

                    // Track newly discovered territories this turn.
                    var newlyDiscovered = new List<int>();
                    foreach (int tIdx in g.Discoveries)
                    {
                        if (!knownBefore.Contains(tIdx))
                        {
                            newlyDiscovered.Add(tIdx);
                            knownBefore.Add(tIdx);
                        }
                    }

                    // Record spine discovery turns and intervals.
                    foreach (int tIdx in newlyDiscovered)
                    {
                        var terr = d.Territories[tIdx];
                        if (terr.Spine > 0 && terr.Spine <= maxSpine)
                        {
                            int s = terr.Spine;
                            spineCounts[s]++;
                            spineTurnSums[s] += turnBefore;
                            if (s > 1 && prevSpineTurn[s - 1] >= 0)
                            {
                                spineIntervals[s].Add(turnBefore - prevSpineTurn[s - 1]);
                            }
                            prevSpineTurn[s] = turnBefore;
                            if (s == maxSpine) reachedLast = true;
                        }
                    }
                }

                if (reachedLast) campaignsWithLastSpine++;

                if (g.State.Winner >= 0) wins[g.State.Winner]++;
                int turns = g.State.Turn;
                if (turns > 150) timeUps++;
                totalTurns += turns;
                minTurns = turns < minTurns ? turns : minTurns;
                maxTurns = turns > maxTurns ? turns : maxTurns;
            }

            // Build report.
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("=== Campaign Balance Report (200 campaigns) ===\n");

            sb.AppendLine("Wins per faction:");
            for (int f = 0; f < 4; f++) sb.AppendLine("  " + d.Factions[f].Id + ": " + wins[f] + "\n");

            sb.AppendLine("Campaign length (turns):");
            sb.AppendLine("  average: " + (totalTurns / 200));
            sb.AppendLine("  shortest: " + minTurns);
            sb.AppendLine("  longest: " + maxTurns);
            sb.AppendLine("  hit turn limit: " + timeUps + "\n");

            // Load territory names from campaign-text.json.
            var textPath = CampaignPath.Replace("campaign.json", "campaign-text.json");
            var terrNames = new Dictionary<string, string>();
            if (File.Exists(textPath))
            {
                // The project's own reader: Unity has no Newtonsoft, and these tests compile there too.
                var textTerrs = JsonNode.Parse(File.ReadAllText(textPath))["territories"];
                if (textTerrs != null)
                    for (int k = 0; k < textTerrs.Keys.Count; k++)
                    {
                        var name = textTerrs.Items[k].StringOr("name", "");
                        if (!string.IsNullOrEmpty(name)) terrNames[textTerrs.Keys[k]] = name;
                    }
            }
            var sortedRegions = new List<(int idx, int count)>();
            for (int i = 0; i < d.Territories.Count; i++)
                if (regionCaptures[i] > 0)
                    sortedRegions.Add((i, regionCaptures[i]));
            sortedRegions.Sort((a, b) => b.count.CompareTo(a.count));

            sb.AppendLine("Region hand changes (real ownership changes):");
            foreach (var (idx, count) in sortedRegions)
            {
                var terr = d.Territories[idx];
                string label = terrNames.TryGetValue(terr.Id, out var n) ? n : terr.Id;
                sb.AppendLine("  " + label + " (" + terr.Id + "): " + count);
            }

            sb.AppendLine("Spine discoveries:");
            for (int s = 1; s <= maxSpine; s++)
            {
                int t = d.Territories.FindIndex(x => x.Spine == s);
                string name = t >= 0 ? d.Territories[t].Id : "???";
                sb.AppendLine("  spine " + s + " (" + name + "): found in " + spineCounts[s] + " campaigns");
                if (spineCounts[s] > 0)
                    sb.AppendLine("    average turn: " + (spineTurnSums[s] / spineCounts[s]));
            }
            // Average turns between spine steps.
            sb.AppendLine("\nAverage turns between spine steps:");
            for (int s = 2; s <= maxSpine; s++)
            {
                if (spineIntervals[s].Count > 0)
                {
                    int avg = (int)(spineIntervals[s].Average());
                    sb.AppendLine("  spine " + s + " after spine " + (s - 1) + ": avg " + avg + " turns (" + spineIntervals[s].Count + " samples)");
                }
                else
                {
                    sb.AppendLine("  spine " + s + " after spine " + (s - 1) + ": no samples");
                }
            }
            sb.AppendLine("\nLast spine discovery reached: " + campaignsWithLastSpine + "/200");

            string report = sb.ToString();
            TestContext.Out.WriteLine(report);

            // Also write to REPORT_OUT file.
            string outPath = System.Environment.GetEnvironmentVariable("REPORT_OUT");
            if (!string.IsNullOrEmpty(outPath))
            {
                System.IO.File.WriteAllText(outPath, report);
            }
        }

        // ---- the match hook -----------------------------------------------------------------------------------

        [Test] public void ABattleSetupStartsAMatchWithItsBonuses()
        {
            var defs = TestWorld.LoadDefs();
            var d = Defs();
            var g = CampaignGame.New(d, 3, "compact");
            g.Attack(T(d, "t02"));
            var setup = g.State.Pending.ToMatchSetup(0);
            var plain = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Splitwater, setup.Seed), Seed = setup.Seed, TeamSize = setup.TeamSize, HouseRules = Stream.Id }, defs);
            var m = new Match(setup, defs);
            Assert.AreEqual(plain.State.Players[0].Gold + 150 * 1000, m.State.Players[0].Gold, "extra starting gold");
            int saloon = TestWorld.Def(m, "saloon");
            int Count(Match x, int p) { int c = 0; foreach (var b in x.State.Buildings) if (b.Owner == p && b.Def == saloon && b.Complete) c++; return c; }
            Assert.AreEqual(Count(plain, 0) + 1, Count(m, 0), "a free saloon, complete");
            Assert.AreEqual(5, CampaignMatchHook.WavePercent(m.State, 0), "fords gives the attacker a wave bonus");
            Assert.AreNotEqual(plain.Checksum(), m.Checksum());
            var none = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Splitwater, setup.Seed), Seed = setup.Seed, TeamSize = setup.TeamSize, HouseRules = Stream.Id, Bonuses = new MatchBonus[2] }, defs);
            Assert.AreEqual(plain.Checksum(), none.Checksum(), "no bonus changes nothing");
        }

        [Test] public void AMatchWithBonusesSavesAndLoads()
        {
            var defs = TestWorld.LoadDefs();
            var bonus = new[] { new MatchBonus { StartGold = 100, FirstWavePercent = 20, FreeBuildings = new[] { "smithy" } }, null };
            var session = new MatchSession(MapLayout.Badlands, 4, 5, 0, defs, null, bonus);
            for (int i = 0; i < 50; i++) session.Step();
            var file = SaveFile.Parse(SaveFile.From(session).Write());
            var loaded = SaveFile.Load(file, defs, out string error);
            Assert.IsNull(error);
            Assert.AreEqual(session.Match.Checksum(), loaded.Match.Checksum());
            Assert.AreEqual(20, CampaignMatchHook.WavePercent(loaded.Match.State, 0));
        }

        [Test] public void TheFirstWaveIsStrongerAndOnlyTheFirst()
        {
            var defs = TestWorld.LoadDefs();
            var bonus = new[] { new MatchBonus { FirstWavePercent = 50 }, null };
            Unit First(Match m) { foreach (var u in m.State.Units) if (u.Owner == 0 && !u.IsHero && u.Slot >= 0) return u; return null; }
            var plain = TestWorld.NewMatch(1, MapLayout.ThreeLanes);
            var boosted = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.ThreeLanes, 1), Seed = 1, TeamSize = 1, Bonuses = bonus }, defs);
            var buffer = new List<Command>();
            foreach (var m in new[] { plain, boosted })
            {
                var b0 = new BotController(0, 5); var b1 = new BotController(1, 6);
                while (First(m) == null && m.State.Tick < 12000)
                {
                    if (m.State.Tick % 10 == 0)
                    {
                        buffer.Clear(); b0.Think(m, buffer); b1.Think(m, buffer);
                        foreach (var c in buffer) m.Enqueue(c);
                    }
                    m.Tick();
                }
            }
            var a = First(plain);
            var b = First(boosted);
            Assert.IsNotNull(a, "the bot fields a wave");
            Assert.IsNotNull(b);
            Assert.AreEqual(a.Def, b.Def);
            // +50 percent on top of the board's own trait percent: well over a third more, never less.
            Assert.Greater(b.MaxHp * 100, a.MaxHp * 135);
            Assert.Greater(b.Damage * 100, a.Damage * 125);
            Assert.AreEqual(0, CampaignMatchHook.WavePercent(boosted.State, 0), "spent on the first wave");
        }

        [Test] public void InTheCoreGameTheFirstSoldiersAreStrongerAndOnlyThey()
        {
            Match Make(MatchBonus bonus) { return new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5, HouseRules = Stream.Id, Bonuses = new[] { bonus, null } }, TestWorld.LoadDefs()); }
            int Next(Match m, int sent)
            {
                var post = m.State.Buildings.Find(b => m.Defs.buildings[b.Def].id == "sheriff");
                m.State.HouseRules.BoardSent[0] = sent;
                return Stream.Field(m.State, m.Defs, post, 0, DefIndex.Unit(m.Defs, "deputy")).MaxHp;
            }
            var plain = Make(new MatchBonus { FreeBuildings = new[] { "sheriff" } });
            var boosted = Make(new MatchBonus { FreeBuildings = new[] { "sheriff" }, FirstWavePercent = 50 });
            int first = plain.Defs.houseRules.stream.firstSoldiers;
            Assert.AreEqual(Next(plain, 0) * 3 / 2, Next(boosted, 0), 1, "the first");
            Assert.Greater(Next(boosted, first - 1), Next(plain, first - 1), "the last of them");
            Assert.AreEqual(Next(plain, first), Next(boosted, first), "the next is an ordinary one");
        }

        [Test] public void EveryBuildingACampaignGivesStandsInTheCoreGame()
        {
            var ids = new HashSet<string>();
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(System.IO.File.ReadAllText("Assets/Game/Data/Resources/campaign.json"), "\"(?:freeBuilding|buyBuilding)\": \"(\\w+)\"|\"freeBuildings\": \\[([^\\]]*)\\]"))
                foreach (var id in (m.Groups[1].Value + "," + m.Groups[2].Value.Replace("\"", "")).Split(',')) if (id.Trim().Length > 0) ids.Add(id.Trim());
            Assert.Greater(ids.Count, 2);
            foreach (var id in ids)
            {
                var m = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5, HouseRules = Stream.Id, Bonuses = new[] { new MatchBonus { FreeBuildings = new[] { id } }, null } }, TestWorld.LoadDefs());
                Assert.IsTrue(m.State.Buildings.Exists(b => b.Owner == 0 && b.Complete && m.Defs.buildings[b.Def].id == id), id);
            }
        }
    }
}
