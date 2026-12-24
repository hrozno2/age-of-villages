namespace AgeOfVillages.Sim.Campaign
{
    /// <summary>
    /// The rivals' next marches, told one turn ahead. At the end of each round every living leader settles on the region
    /// it would march on next (the best target it has then); on its turn it goes for that one while it is still worth
    /// going for. What it plans is public, so the player can raise a fort, buy strength or strike first. No dice are
    /// rolled here: whether a leader marches at all is still decided on its turn, and <see cref="IntentChance"/> says
    /// how likely that is. The plans are saved ("intent"); a save without them plans afresh when it is loaded.
    /// </summary>
    public sealed partial class CampaignGame
    {
        /// <summary>The region this faction means to march on next, or -1 (none, or it has stopped being worth it).</summary>
        public int IntentOf(int f)
        {
            if (Over || f < 0 || f >= FactionCount || f == State.Player || State.Intent == null || f >= State.Intent.Length) return -1;
            int t = State.Intent[f];
            return State.Factions[f].Alive && Worth(f, t) && IntentChance(f, t) >= Rules.IntentMinChance ? t : -1;
        }

        /// <summary>How likely the faction is to march on this region on its next turn, in percent.</summary>
        public int IntentChance(int f, int territory)
        {
            if (IsElder(f)) return Rules.ElderStrikeChance + State.Dread * Rules.ElderStrikePerDread / 100;
            var fs = State.Factions[f];
            if (fs.Food < AttackFoodCost(f) || fs.Gold < Rules.AttackGold) return 0;
            var t = Temper(f);
            bool ordinary = TargetScore(f, territory, false, -1, FarAhead()) != int.MinValue;
            return ordinary ? t.Aggression : t.Aggression * t.PeacefulAttack / 100;
        }

        /// <summary>How the march would stand if it came now: the attack, the defence, and its chance to win in tenths of a percent.</summary>
        public int IntentOdds(int f, int territory, out int attack, out int defend)
        {
            var b = MakeBattle(f, territory, 0, State.Factions[f].Helper, -1);
            Strength(b, out attack, out defend);
            return AttackChance(b);
        }

        /// <summary>The strength an attack on this territory meets: the player's own land against a rival, any other against the player.</summary>
        public int DefenceOf(int territory)
        {
            int from = Player;
            if (Owner(territory) == Player) for (int f = 0; f < FactionCount; f++) if (IsRival(f)) { from = f; break; }
            Strength(MakeBattle(from, territory, 0, from == Player ? State.Factions[from].Helper : -1, -1), out _, out int defend);
            return defend;
        }

        bool Worth(int f, int t)
        {
            if (t < 0 || t >= TerritoryCount) return false;
            if (IsElder(f)) return State.Owner[t] != f && Borders(f, t) && AttackChance(MakeBattle(f, t, 0, -1, -1)) >= Rules.ElderMinChance;
            return TargetScore(f, t, true, -1, FarAhead()) != int.MinValue;
        }

        // The end of a round (and a new or old campaign): everyone settles on where to go next.
        void PlanMarches()
        {
            if (State.Intent == null || State.Intent.Length != FactionCount) State.Intent = new int[FactionCount];
            for (int f = 0; f < FactionCount; f++)
            {
                State.Intent[f] = -1;
                if (f == State.Player || !State.Factions[f].Alive) continue;
                if (IsElder(f)) { State.Intent[f] = ElderTarget(f); continue; }
                int t = BestTarget(f, false, -1);
                State.Intent[f] = t >= 0 ? t : BestTarget(f, true, -1);
            }
        }

        // A leader about to march on "picked" goes where it said it would while that still holds. One turning on its
        // pact partner told nobody.
        int KeepWord(int f, int picked, bool betraying)
        {
            if (picked < 0 || betraying || State.Intent == null || f >= State.Intent.Length) return picked;
            int t = State.Intent[f];
            State.Intent[f] = -1; // spent
            return Worth(f, t) ? t : picked;
        }

        // The Elder Pact's best strike: a home region it has lost first, then the best land in reach.
        int ElderTarget(int e)
        {
            var homes = Homes(e);
            int target = -1, top = int.MinValue;
            for (int i = 0; i < TerritoryCount; i++)
            {
                if (State.Owner[i] == e || !Borders(e, i)) continue;
                int chance = AttackChance(MakeBattle(e, i, 0, -1, -1));
                if (chance < Rules.ElderMinChance) continue;
                int score = chance / 10 + Defs.Territories[i].Gold + (homes.Contains(i) ? 100 : 0);
                if (score > top) { top = score; target = i; }
            }
            return target;
        }
    }
}
