namespace AgeOfVillages.Sim.Campaign
{
    /// <summary>
    /// The AI leaders' turn, by rule: gang up on whoever is far ahead, seek pacts and peace when weak, now and then
    /// turn on a weak partner, offer the player deals, fortify a threatened border, then attack the best target in
    /// reach. Each step weighs the leader's temperament; every roll comes from the campaign's seed.
    /// </summary>
    public sealed partial class CampaignGame
    {
        // True when the faction's attack is a battle with the player that now waits.
        bool AiTurn(int f)
        {
            if (IsElder(f)) return ElderTurn(f);
            var t = Temper(f);
            var fs = State.Factions[f];
            int leader = FarAhead();
            int turnOn = -1;

            if (leader >= 0 && leader != f)
            {
                Shift(f, leader, -Rules.GangUpPenalty);
                var st = StanceOf(f, leader);
                if (st == Stance.Pact && !(leader == State.Player && fs.Sworn) && Roll(100) < t.Betray * 4 + 10)
                {
                    DoBreakPact(f, leader);
                    Add(EventKind.GangUp, f, leader, -1, 0, CampaignEvents.Taunt, Speaker(f, leader));
                }
                else if (st == Stance.Peace && Neighbours(f, leader) && Roll(100) < t.Aggression)
                {
                    DeclareWar(f, leader);
                    Add(EventKind.GangUp, f, leader, -1, 0, CampaignEvents.Taunt, Speaker(f, leader));
                }
                for (int g = 0; g < FactionCount; g++)
                {
                    if (g == f || g == leader || !State.Factions[g].Alive) continue;
                    var sg = StanceOf(f, g);
                    if (sg == Stance.War) SeekPeace(f, g);
                    else if (sg == Stance.Peace) SeekPact(f, g);
                }
            }

            if (Weak(f))
                for (int g = 0; g < FactionCount; g++)
                {
                    if (g == f || !State.Factions[g].Alive || !Neighbours(f, g)) continue;
                    var sg = StanceOf(f, g);
                    if (sg == Stance.War) SeekPeace(f, g);
                    else if (sg == Stance.Peace) SeekPact(f, g);
                }

            // A long war that has cooled is ended now and then.
            for (int g = 0; g < FactionCount; g++)
                if (g != f && g != leader && State.Factions[g].Alive && StanceOf(f, g) == Stance.War
                    && State.Turn - State.StanceTurn[State.Pair(f, g)] >= 6 && Roll(100) < 20) SeekPeace(f, g);

            // A pact partner gone weak beside a strong leader is tempting.
            if (!Weak(f))
                for (int g = 0; g < FactionCount && turnOn < 0; g++)
                    if (g != f && State.Factions[g].Alive && !(g == State.Player && fs.Sworn) && StanceOf(f, g) == Stance.Pact && Weak(g) && Neighbours(f, g)
                        && Roll(100) < t.Betray) turnOn = g;

            OfferTradeToPlayer(f);

            // Fortify a border under threat, the capital first.
            if (fs.Gold >= t.Reserve + Rules.FortifyGold && Roll(100) < t.FortifyChance)
            {
                int best = -1, bestScore = 0;
                for (int i = 0; i < TerritoryCount; i++)
                {
                    if (State.Owner[i] != f || State.Fort[i] >= Rules.FortifyMax) continue;
                    int threat = 0;
                    foreach (int k in Defs.Territories[i].Links)
                    {
                        int o = State.Owner[k];
                        if (o >= 0 && o != f && (StanceOf(f, o) == Stance.War || o == leader)) threat++;
                    }
                    if (threat == 0) continue;
                    int score = threat * 10 + (i == Capital(f) ? 30 : 0) + Defs.Territories[i].Gold;
                    if (score > bestScore) { bestScore = score; best = i; }
                }
                if (best >= 0) DoFortify(f, best);
            }

            if (fs.Food < AttackFoodCost(f) || fs.Gold < Rules.AttackGold || Roll(100) >= t.Aggression) return false;
            bool peaceful = Roll(100) < t.PeacefulAttack;
            int target = KeepWord(f, BestTarget(f, peaceful, turnOn), turnOn >= 0); // what it announced (CampaignIntent.cs)
            if (target < 0) return false;
            if (fs.Gold >= t.Reserve + Rules.BuyWavePrice * 2) DoBuy(f, BuyKind.FirstWave);
            if (fs.Gold >= t.Reserve + Rules.BuyGoldPrice * 2) DoBuy(f, BuyKind.StartGold);
            int defender = State.Owner[target];
            for (int a = 0; a < FactionCount && fs.Helper < 0; a++)
            {
                if (a == f || a == State.Player || a == defender || !State.Factions[a].Alive) continue;
                if (defender >= 0 && StanceOf(a, defender) == Stance.Pact) continue;
                if (StanceOf(a, f) == Stance.Pact && AcceptsHelp(a, f)) GiveHelp(a, f);
            }
            return StartAttack(f, target);
        }

        /// <summary>
        /// The territory faction f would attack: joined to its land, not a pact partner's (unless turnOn names it), not
        /// a peaceful neighbour's unless peaceful or it is far ahead, with a fair chance to win; best by worth (income,
        /// special, rival capitals, the leader's land), first on ties. -1 for none.
        /// </summary>
        public int BestTarget(int f, bool peaceful, int turnOn)
        {
            int leader = FarAhead();
            int best = -1, bestScore = int.MinValue;
            for (int i = 0; i < TerritoryCount; i++)
            {
                int score = TargetScore(f, i, peaceful, turnOn, leader);
                if (score > bestScore) { bestScore = score; best = i; }
            }
            return bestScore == int.MinValue ? -1 : best;
        }

        int TargetScore(int f, int i, bool peaceful, int turnOn, int leader)
        {
            int o = State.Owner[i];
            if (o == f || !(f == State.Player ? Reaches(i) : Borders(f, i)) || SpineLocked(i, out _) || SpireBarred(f, i)) return int.MinValue;
            if (o >= 0)
            {
                var st = StanceOf(f, o);
                if (st == Stance.Pact && o != turnOn) return int.MinValue;
                if (st == Stance.Peace && o != leader && o != turnOn
                    && (!peaceful || State.Turn - State.StanceTurn[State.Pair(f, o)] < Rules.PeaceTurns)) return int.MinValue;
            }
            var t = Defs.Territories[i];
            int chance = AttackChance(MakeBattle(f, i, 0, State.Factions[f].Helper, -1));
            if (chance < Rules.AiMinChance) return int.MinValue;
            int score = 20 + t.Gold + t.Food / 2 + Defs.Special(t.Special).Value / 2 + chance / 10;
            if (t.Spine > 0 && !IsDiscovered(i)) score += Rules.SpineTargetBonus;
            if (!IsDiscovered(i) && Defs.TreasureAt(i) != null) score += Rules.TreasureTargetBonus;
            if (Story && i == Spire) score += Rules.SpineTargetBonus * 2; // only the player under the Banner gets this far
            if (o < 0) score += 10;
            if (o >= 0 && o == leader) score += 40;
            if (o >= 0 && i == Capital(o))
            {
                score += 30;
                int others = 0;
                for (int g = 0; g < FactionCount; g++) if (g != f && g != o && State.Owner[Capital(g)] == f) others++;
                score += others * 40;
            }
            return score;
        }

        void SeekPact(int f, int g)
        {
            if (IsElder(f) || IsElder(g)) return;
            if (g == State.Player) { MakeOffer(f, OfferKind.Pact, null); return; }
            if (AcceptsPact(g, f) && AcceptsPact(f, g)) MakePact(f, g, f);
        }

        void SeekPeace(int f, int g)
        {
            if (IsElder(f) || IsElder(g)) return;
            if (g == State.Player) { MakeOffer(f, OfferKind.Peace, null); return; }
            if (AcceptsPeace(g, f)) MakePeace(f, g, f);
        }

        // Now and then a leader at peace with the player offers its spare food for gold, or gold for food it lacks.
        void OfferTradeToPlayer(int f)
        {
            int p = State.Player;
            if (!State.Factions[p].Alive || StanceOf(f, p) == Stance.War || Trust(f, p) < 0) return;
            var fs = State.Factions[f];
            var ps = State.Factions[p];
            if (fs.Food >= Rules.AttackFood * 4 && ps.Gold >= 80 && Roll(100) < 12)
                MakeOffer(f, OfferKind.Trade, new TradeDeal { GiveFood = Rules.AttackFood * 2, AskGold = Rules.AttackFood * 2 * Rules.FoodValuePercent / 100 * Temper(f).Greed / 100 });
            else if (fs.Food < Rules.AttackFood && fs.Gold >= 150 && ps.Food >= Rules.AttackFood * 2 && Roll(100) < 25)
                MakeOffer(f, OfferKind.Trade, new TradeDeal { GiveGold = Rules.AttackFood * 2 * Temper(f).Greed / 100, AskFood = Rules.AttackFood * 2 });
        }

        void MakeOffer(int f, OfferKind kind, TradeDeal deal)
        {
            foreach (var o in State.Offers) if (o.From == f && o.Kind == kind) return;
            State.Offers.Add(new Offer { Kind = kind, From = f, Deal = deal, Expires = State.Turn + Rules.OfferTurns });
            string quote = kind == OfferKind.Trade ? CampaignEvents.Trade : CampaignEvents.Pact;
            Add(EventKind.Offer, f, State.Player, -1, (int)kind, quote, f);
        }
    }
}
