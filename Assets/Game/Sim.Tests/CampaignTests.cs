using System.Collections.Generic;
using System.IO;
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

        static int T(CampaignDefs d, string id) { return d.Territory(id); }

        [Test] public void TheMapHas24TerritoriesJoinedIntoOneContinent()
        {
            var d = Defs();
            Assert.AreEqual(24, d.Territories.Count);
            for (int i = 0; i < 24; i++)
            {
                var t = d.Territories[i];
                Assert.AreEqual("t" + (i + 1).ToString("00"), t.Id);
                Assert.That(t.X, Is.InRange(0, 1000), t.Id);
                Assert.That(t.Y, Is.InRange(0, 700), t.Id);
                Assert.IsTrue(d.Terrains.Exists(x => x.Id == t.Terrain), t.Id + " terrain " + t.Terrain);
                Assert.IsTrue(d.Specials.Exists(x => x.Id == t.Special), t.Id + " special " + t.Special);
                Assert.IsTrue(new BattleSetup { Layout = t.Layout }.TryLayout(out _), t.Id + " layout " + t.Layout + " exists today");
                foreach (var m in t.Modifiers) Assert.IsNotNull(d.Modifier(m), t.Id + " modifier " + m);
                Assert.Greater(t.Links.Length, 0, t.Id);
                foreach (int k in t.Links) Assert.IsTrue(d.Adjacent(k, i), "links go both ways");
            }
            foreach (var te in d.Terrains) foreach (var m in te.Modifiers) Assert.IsNotNull(d.Modifier(m), te.Id + " modifier " + m);
            var seen = new bool[24];
            var queue = new Queue<int>();
            queue.Enqueue(0); seen[0] = true;
            while (queue.Count > 0) foreach (int k in d.Territories[queue.Dequeue()].Links) if (!seen[k]) { seen[k] = true; queue.Enqueue(k); }
            Assert.IsTrue(System.Array.TrueForAll(seen, x => x), "every territory is reachable");
            var specials = new HashSet<string>();
            foreach (var t in d.Territories) specials.Add(t.Special);
            Assert.IsTrue(specials.SetEquals(new[] { "river", "ruin", "railhead", "well" }));
        }

        [Test] public void FourFactionsStartInTheCornersWithFourTemperaments()
        {
            var d = Defs();
            CollectionAssert.AreEqual(new[] { "dominion", "saints", "compact", "kin" }, d.Factions.ConvertAll(f => f.Id));
            var temps = new HashSet<string>();
            foreach (var f in d.Factions)
            {
                var cap = d.Territories[d.Territory(f.Capital)];
                Assert.IsTrue(cap.Capital, f.Id);
                Assert.IsTrue((cap.X < 200 || cap.X > 800) && (cap.Y < 150 || cap.Y > 550), f.Id + " capital in a corner");
                temps.Add(f.Temperament);
                Assert.IsNotNull(d.Temperaments.Find(t => t.Id == f.Temperament), f.Temperament);
            }
            Assert.AreEqual(4, temps.Count, "four distinct temperaments");
            var g = CampaignGame.New(d, 1, "compact");
            Assert.AreEqual(2, g.Player);
            for (int f = 0; f < 4; f++) Assert.AreEqual(3, g.Held(f));
            Assert.AreEqual(12, g.Held(-1), "half the land starts unclaimed");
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
            Assert.AreEqual(ActionResult.NotNeighbour, g.Attack(T(d, "t09")));
            Assert.AreEqual(ActionResult.OwnTerritory, g.Attack(T(d, "t13")));
            int food = g.Food(2);
            Assert.AreEqual(ActionResult.Ok, g.Attack(T(d, "t14")));
            Assert.AreEqual(CampaignPhase.Battle, g.State.Phase);
            Assert.AreEqual(food - d.Rules.AttackFood, g.Food(2));
            var b = g.State.Pending;
            Assert.AreEqual("t14", b.TerritoryId);
            Assert.AreEqual("compact", b.AttackerId);
            Assert.AreEqual("", b.DefenderId, "unclaimed land");
            Assert.IsTrue(b.PlayerAttacks);
            // compact holds a river (wave +10), a well (free saloon) and a railhead (gold +150).
            Assert.AreEqual(150, b.PlayerBonus.StartGold);
            Assert.AreEqual(10, b.PlayerBonus.WavePercent);
            CollectionAssert.AreEqual(new[] { "saloon" }, b.PlayerBonus.FreeBuildings);
            Assert.AreEqual("Badlands", b.Layout);
            CollectionAssert.Contains(b.Modifiers, "highGround");
            Assert.AreEqual(10, b.EnemyBonus.WavePercent, "the mesa's high ground helps the defender");
            Assert.AreEqual(ActionResult.NotYourTurn, g.EndTurn(), "the battle must be fought first");
            g.Resolve(new BattleResult { PlayerWon = true });
            Assert.AreEqual(2, g.Owner(T(d, "t14")));
            Assert.AreEqual(ActionResult.AlreadyActed, g.Attack(T(d, "t15")), "one attack a turn");
        }

        [Test] public void BuyingAndFortifyingSpendGoldAndShowInTheNextBattle()
        {
            var d = Defs();
            var g = CampaignGame.New(d, 3, "compact");
            int gold = g.Gold(2);
            Assert.AreEqual(ActionResult.Ok, g.Fortify(T(d, "t19")));
            Assert.AreEqual(1, g.FortLevel(T(d, "t19")));
            Assert.AreEqual(ActionResult.NotYours, g.Fortify(T(d, "t01")));
            g.State.Factions[2].Gold = 1000;
            Assert.AreEqual(ActionResult.Ok, g.Buy(BuyKind.FirstWave));
            Assert.AreEqual(ActionResult.Ok, g.Buy(BuyKind.FreeBuilding));
            Assert.AreEqual(1000 - d.Rules.BuyWavePrice - d.Rules.BuyBuildingPrice, g.Gold(2));
            Assert.Less(g.Gold(2), gold + 1000);
            g.Attack(T(d, "t14"));
            var b = g.State.Pending.PlayerBonus;
            Assert.AreEqual(10 + d.Rules.BuyWavePercent, b.WavePercent);
            CollectionAssert.Contains(b.FreeBuildings, d.Rules.BuyBuilding);
            g.Resolve(new BattleResult { PlayerWon = false });
            Assert.AreEqual(-1, g.Owner(T(d, "t14")), "a lost battle takes nothing");
            Assert.AreEqual(0, g.State.Factions[2].BuyWave, "bought bonuses are spent on the battle");
        }

        [Test] public void AttackingAPactPartnerIsABetrayalItsLeaderRemembers()
        {
            var d = Defs();
            var g = CampaignGame.New(d, 5, "compact");
            int kin = 3;
            // Make kin a neighbour with a pact.
            g.State.Owner[T(d, "t17")] = 2;
            g.State.Relation[g.State.Pair(2, kin)] = g.State.Relation[g.State.Pair(kin, 2)] = 60;
            Assert.AreEqual(ActionResult.Ok, g.ProposePact(kin));
            Assert.AreEqual(Stance.Pact, g.StanceOf(2, kin));
            Assert.AreEqual(ActionResult.Ok, g.Attack(T(d, "t18")));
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
            foreach (var id in new[] { "t14", "t15", "t16", "t21", "t22", "t08", "t09" }) g.State.Owner[T(d, id)] = 2;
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
            // kin lose two of three territories to the player.
            g.State.Owner[T(d, "t23")] = 2; g.State.Owner[T(d, "t18")] = 2; g.State.Owner[T(d, "t22")] = 2;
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
            var d = Defs();
            var g = CampaignGame.New(d, 13, "compact");
            g.State.Owner[T(d, "t01")] = 2; g.State.Owner[T(d, "t06")] = 2;
            g.State.Owner[T(d, "t18")] = 2; g.State.Owner[T(d, "t23")] = 2; g.State.Owner[T(d, "t17")] = 2;
            Assert.IsFalse(g.Wins(2));
            Assert.AreEqual(ActionResult.Ok, g.Attack(T(d, "t24")));
            g.Resolve(new BattleResult { PlayerWon = true });
            Assert.IsTrue(g.Over);
            Assert.IsTrue(g.PlayerWon);
            Assert.AreEqual(3, CountEvents(g, EventKind.Won), "each rival concedes with a line");
        }

        [Test] public void Holding18TerritoriesWinsAndLosingAllLoses()
        {
            var d = Defs();
            var g = CampaignGame.New(d, 13, "kin");
            for (int i = 6; i < 24; i++) g.State.Owner[i] = 3;
            Assert.AreEqual(18, g.Held(3));
            Assert.IsTrue(g.Wins(3));
            var h = CampaignGame.New(d, 13, "kin");
            foreach (var id in new[] { "t18", "t23" }) h.State.Owner[T(d, id)] = 2;
            h.State.Owner[T(d, "t17")] = 2;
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

        // The soak: 50 seeded campaigns, the player rotating through the factions, played to an end by the auto-player.
        [Test] public void FiftyCampaignsPlayToAnEnd()
        {
            var d = Defs();
            var wins = new int[4];
            int playerWins = 0, timeUps = 0, minTurns = int.MaxValue, maxTurns = 0, total = 0;
            for (int seed = 1; seed <= 50; seed++)
            {
                string faction = d.Factions[seed % 4].Id;
                var g = CampaignGame.New(d, seed, faction);
                CampaignAutoPlayer.PlayToEnd(g, d.Rules.MaxTurns + 5);
                Assert.IsTrue(g.Over, "seed " + seed + " ended");
                int turns = g.State.Turn;
                if (turns > d.Rules.MaxTurns) timeUps++;
                if (g.State.Winner >= 0) wins[g.State.Winner]++;
                if (g.PlayerWon) playerWins++;
                minTurns = turns < minTurns ? turns : minTurns;
                maxTurns = turns > maxTurns ? turns : maxTurns;
                total += turns;
            }
            TestContext.Out.WriteLine("campaign soak: wins dominion " + wins[0] + ", saints " + wins[1] + ", compact " + wins[2] + ", kin " + wins[3]
                + "; player won " + playerWins + "/50; turns min " + minTurns + ", mean " + total / 50 + ", max " + maxTurns + "; time-ups " + timeUps);
            for (int f = 0; f < 4; f++) Assert.Greater(wins[f], 0, d.Factions[f].Id + " wins some");
            Assert.That(total / 50, Is.InRange(15, 100), "a campaign lasts a sensible number of turns");
            Assert.LessOrEqual(timeUps, 5, "few campaigns run to the turn limit");
        }

        // ---- the match hook -----------------------------------------------------------------------------------

        [Test] public void ABattleSetupStartsAMatchWithItsBonuses()
        {
            var defs = TestWorld.LoadDefs();
            var d = Defs();
            var g = CampaignGame.New(d, 3, "compact");
            g.Attack(T(d, "t14"));
            var setup = g.State.Pending.ToMatchSetup(0);
            var plain = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, setup.Seed), Seed = setup.Seed, TeamSize = setup.TeamSize }, defs);
            var m = new Match(setup, defs);
            Assert.AreEqual(plain.State.Players[0].Gold + 150 * 1000, m.State.Players[0].Gold, "extra starting gold");
            int saloon = TestWorld.Def(m, "saloon");
            int Count(Match x, int p) { int c = 0; foreach (var b in x.State.Buildings) if (b.Owner == p && b.Def == saloon && b.Complete) c++; return c; }
            Assert.AreEqual(Count(plain, 0) + 1, Count(m, 0), "a free saloon, complete");
            Assert.AreEqual(10, CampaignMatchHook.WavePercent(m.State, 0));
            Assert.AreEqual(10, CampaignMatchHook.WavePercent(m.State, 1), "the mesa's defender gets its wave bonus");
            Assert.AreNotEqual(plain.Checksum(), m.Checksum());
            var none = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, setup.Seed), Seed = setup.Seed, TeamSize = setup.TeamSize, Bonuses = new MatchBonus[2] }, defs);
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
    }
}
