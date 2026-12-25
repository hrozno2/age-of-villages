using System;

namespace AgeOfVillages.Sim.Campaign
{
    /// <summary>
    /// Plays the player's side headless, for tests and soak runs: answers offers, makes pacts away from its front,
    /// fortifies a threatened capital, buys a bonus when rich, asks an ally for help, attacks the best target and
    /// settles every battle by the rule (<see cref="CampaignGame.AutoResolve"/>), or as "fight" says. Uses only the public actions.
    /// </summary>
    public static class CampaignAutoPlayer
    {
        /// <summary>One full player turn: actions, the attack's battle, end of turn and any defence the AI forces.</summary>
        public static void PlayTurn(CampaignGame g, Func<BattleSetup, BattleResult> fight = null)
        {
            ResolvePending(g, fight);
            if (g.Over || g.State.Phase != CampaignPhase.PlayerTurn) return;
            int p = g.Player;
            int target = StoryTarget(g);
            if (target < 0) target = g.BestTarget(p, false, -1);
            if (target < 0) target = g.BestTarget(p, true, -1);
            int enemy = target >= 0 ? g.Owner(target) : -1;

            for (int i = g.Offers.Count - 1; i >= 0; i--)
            {
                var o = g.Offers[i];
                bool take = o.From != enemy && (o.Kind != OfferKind.Trade || Fair(g, o.Deal));
                if (take) g.AcceptOffer(i); else g.DeclineOffer(i);
            }

            // Peace with everyone but the target; pacts only with leaders it does not border (its back stays safe).
            for (int f = 0; f < g.FactionCount; f++)
            {
                if (f == p || f == enemy || !g.Alive(f)) continue;
                if (g.StanceOf(p, f) == Stance.War) g.ProposePeace(f);
                else if (g.StanceOf(p, f) == Stance.Peace && (!g.Neighbours(p, f) || (g.ElderEntered && g.IsRival(f)))) g.ProposePact(f);
            }
            SeekOaths(g, enemy);

            // Boxed in by pacts: break the one with the weakest neighbour, to march on it next turn.
            if (target < 0)
            {
                int weakest = -1;
                for (int f = 0; f < g.FactionCount; f++)
                    if (f != p && g.Alive(f) && g.StanceOf(p, f) == Stance.Pact && g.Neighbours(p, f) && (weakest < 0 || g.Held(f) < g.Held(weakest)))
                        weakest = f;
                if (weakest >= 0) g.BreakPact(weakest);
            }

            int cap = g.Capital(p);
            if (g.Owner(cap) == p && Threatened(g, p, cap) && g.Gold(p) >= g.Rules.FortifyGold + 100) g.Fortify(cap);

            if (target >= 0)
            {
                if (g.Gold(p) >= g.Price(BuyKind.FirstWave) + 150) g.Buy(BuyKind.FirstWave);
                if (g.Gold(p) >= g.Price(BuyKind.StartGold) + 200) g.Buy(BuyKind.StartGold);
                for (int f = 0; f < g.FactionCount; f++)
                    if (f != p && f != enemy && g.Alive(f) && g.StanceOf(p, f) == Stance.Pact && g.AskHelp(f) == ActionResult.Ok) break;
                if (g.Attack(target) == ActionResult.Ok) ResolvePending(g, fight);
            }
            else if (g.Food(p) < g.AttackFoodCost(p))
            {
                for (int f = 0; f < g.FactionCount; f++)
                {
                    if (f == p || !g.Alive(f) || g.StanceOf(p, f) == Stance.War) continue;
                    // The flat price buys one attack's food; with a price that grows with land, the shortfall.
                    int need = g.Rules.AttackFoodPerTerritory > 0 ? g.AttackFoodCost(p) - g.Food(p) : g.Rules.AttackFood;
                    if (g.OfferTrade(f, new TradeDeal { GiveGold = need * 2, AskFood = need }) == ActionResult.Ok) break;
                }
            }
            if (g.Over) return;
            g.EndTurn();
            ResolvePending(g, fight);
        }

        // Act III: take the oath of every rival that will give it, and clear what stands in the way where that is cheap
        // (a fort a nation wants pulled down).
        static void SeekOaths(CampaignGame g, int enemy)
        {
            if (!g.Story || !g.ElderEntered) return;
            for (int f = 0; f < g.FactionCount; f++)
            {
                if (!g.IsRival(f) || f == enemy || g.UnityOf(f) != UnityState.Apart || !g.Alive(f)) continue;
                var blocks = g.SwearBlocks(f);
                if (blocks.Contains(SwearBlock.Fortified) && blocks.Count == 1)
                {
                    string special = g.Defs.Factions[f].Demand.Unfortified;
                    for (int i = 0; i < g.TerritoryCount; i++)
                        if (g.Owner(i) == g.Player && g.FortLevel(i) > 0 && g.Defs.Territories[i].Special == special) g.Unfortify(i);
                }
                if (g.CanSwear(f) == SwearBlock.None) g.Swear(f);
            }
        }

        // Whether this rival is better won by oath than by force: nothing stands in the way that waiting, saving or
        // asking again cannot clear.
        static bool Courting(CampaignGame g, int f)
        {
            if (!g.Alive(f) || g.StanceOf(g.Player, f) == Stance.War) return false;
            foreach (var b in g.SwearBlocks(f))
                if (b == SwearBlock.BrokenFaith || b == SwearBlock.Region || b == SwearBlock.Treasure) return false;
            return true;
        }

        // Act III's own aims, ahead of the general best target: the last march once the Dread is full, whatever the odds
        // (waiting only makes them worse, and nothing else ends the campaign); under the Banner, The Black Spire, or the Elder Pact's
        // land on the way to it; before that, the capital of a rival that will not be won by oath. -1 for none in reach.
        static int StoryTarget(CampaignGame g)
        {
            if (!g.Story || !g.ElderEntered) return -1;
            int p = g.Player, best = -1, bestScore = 0;
            if (g.LastMarch) return g.Spire;
            foreach (int i in g.Targets(p))
            {
                int o = g.Owner(i), score = 0;
                int chance = g.AttackChance(g.MakeBattle(p, i, 0, g.State.Factions[p].Helper, -1));
                if (chance < 300) continue;
                if (g.BannerFlying)
                {
                    if (i == g.Spire) score = 5000 + chance;
                    else if (g.IsElder(o)) score = (g.Defs.Adjacent(i, g.Spire) ? 3000 : 1000) + chance;
                }
                else if (g.IsRival(o) && i == g.Capital(o) && g.UnityOf(o) == UnityState.Apart && !Courting(g, o)) score = 2000 + chance;
                else if (g.IsElder(o) && g.Homes(g.Elder).Contains(i)) score = 500 + chance;
                if (score > bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        /// <summary>Plays until the campaign ends or maxTurns pass; returns the turn reached.</summary>
        public static int PlayToEnd(CampaignGame g, int maxTurns = 1000)
        {
            int guard = 0;
            while (!g.Over && g.State.Turn <= maxTurns && guard++ < maxTurns * 4) PlayTurn(g);
            return g.State.Turn;
        }

        static void ResolvePending(CampaignGame g, Func<BattleSetup, BattleResult> fight)
        {
            while (!g.Over && g.State.Phase == CampaignPhase.Battle && g.State.Pending != null)
                g.Resolve(fight == null ? g.AutoResolve(g.State.Pending) : fight(g.State.Pending));
        }

        static bool Fair(CampaignGame g, TradeDeal d)
        {
            if (d == null) return false;
            int p = g.Player;
            if (g.Gold(p) < d.AskGold || g.Food(p) < d.AskFood) return false;
            return d.GiveGold + d.GiveFood >= (d.AskGold + d.AskFood) * 3 / 4;
        }

        static bool Threatened(CampaignGame g, int p, int territory)
        {
            foreach (int k in g.Defs.Territories[territory].Links)
            {
                int o = g.Owner(k);
                if (o >= 0 && o != p && g.StanceOf(p, o) == Stance.War) return true;
            }
            return false;
        }
    }
}
