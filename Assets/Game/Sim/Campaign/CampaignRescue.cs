namespace AgeOfVillages.Sim.Campaign
{
    // A friendly nation is attacked by another: before the battle is decided by rule, the player may fight it as its
    // defender. The town, its people and its supplies are the friend's; what the player bought waits for a battle of
    // its own. The battle waits in State.Pending with BattleSetup.Rescue set, until Resolve (fought) or StandAside.
    public sealed partial class CampaignGame
    {
        /// <summary>Whether this nation is the player's friend: in a pact, or at peace and friendly.</summary>
        public bool IsFriend(int f)
        {
            if (!IsRival(f) || !State.Factions[f].Alive) return false;
            var st = StanceOf(State.Player, f);
            return st == Stance.Pact || (st == Stance.Peace && Relation(State.Player, f) >= Rules.FriendlyRelation);
        }

        // Nobody fights its own pact partner for another.
        bool CanRescue(BattleSetup b)
        {
            return !Lesson && State.Factions[State.Player].Alive && IsFriend(b.Defender) && StanceOf(State.Player, b.Attacker) != Stance.Pact;
        }

        void OfferRescue(BattleSetup b)
        {
            b.Rescue = true;
            AddMission(b); // again, now as a battle of the player's
            State.Pending = b;
            State.Phase = CampaignPhase.Battle;
        }

        /// <summary>The player stays out of a friend's battle: it is decided by rule, exactly as if nobody had asked.</summary>
        public ActionResult StandAside()
        {
            var b = State.Pending;
            if (State.Phase != CampaignPhase.Battle || b == null || !b.Rescue) return ActionResult.NotYourTurn;
            var plain = MakeBattle(b.Attacker, b.Territory, b.Seed, b.AttackerAlly, b.DefenderAlly);
            return Conclude(plain, !AutoResolve(plain).PlayerWon);
        }

        // The player held a friend's land for it.
        void Rescued(BattleSetup b)
        {
            MemoryOf(b.Defender, State.Player).Helped++;
            Shift(b.Defender, State.Player, Rules.RescueGain);
            Add(EventKind.Rescued, State.Player, b.Defender, b.Territory, Rules.RescueGain, "", -1);
        }
    }
}
