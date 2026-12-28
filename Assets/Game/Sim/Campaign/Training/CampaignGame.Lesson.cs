namespace AgeOfVillages.Sim.Campaign
{
    // The few hooks the training section needs in the campaign's rules. All off (and nothing changes) in a campaign.
    public sealed partial class CampaignGame
    {
        /// <summary>A training chapter: it is never won or lost by the campaign's own rules.</summary>
        public bool Lesson;
        /// <summary>The seed every battle of the step is settled by, so a scene played again is the same scene; 0 for the campaign's own.</summary>
        public int LessonSeed;
        /// <summary>The other nations wait: they neither march nor make offers.</summary>
        public bool Asleep;

        /// <summary>A rival marches on this region now, settled by the rules from this seed. True when it was taken.</summary>
        internal bool Raid(int faction, int territory, int seed)
        {
            int d = State.Owner[territory];
            Add(EventKind.Attack, faction, d, territory, 0, "", -1);
            var b = MakeBattle(faction, territory, seed, -1, d >= 0 ? State.Factions[d].Helper : -1);
            var r = SettleIt(b); // the same odds as the real campaign: a friend first, five in a hundred for each fort level
            bool taken = r.PlayerWon == b.PlayerAttacks;
            Settle(b, taken);
            return taken;
        }

        internal void SetLand(int territory, int faction, int fort)
        {
            State.Owner[territory] = faction;
            State.Fort[territory] = fort;
            if (faction == State.Player && Defs.Territories[territory].Unknown && State.DiscoveredBy[territory] < 0)
            {
                State.DiscoveredBy[territory] = faction;
                State.DiscoveredOrder.Add(territory);
            }
        }

        internal void SetBond(int faction, Stance stance, int relation)
        {
            int p = State.Player;
            State.Stances[State.Pair(p, faction)] = State.Stances[State.Pair(faction, p)] = stance;
            State.Relation[State.Pair(p, faction)] = State.Relation[State.Pair(faction, p)] = relation;
            State.Memories[State.Pair(faction, p)] = new Memory();
        }

        /// <summary>A new morning without a round: every side may act again.</summary>
        internal void Freshen()
        {
            foreach (var f in State.Factions) { f.Attacks = 0; f.DealtTurn = -1; f.Helper = -1; f.BuyGold = f.BuyWave = f.BuyBuilding = 0; }
        }
    }
}
