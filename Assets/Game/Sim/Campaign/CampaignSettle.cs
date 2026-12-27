using System;

namespace AgeOfVillages.Sim.Campaign
{
    /// <summary>How close the player's best friend for a battle is: nobody, a friendly nation, a pact partner, or one that rides along.</summary>
    public enum SettleFriend : byte { None, Friendly, Pact, Riding }

    // "Settle it": the player lets a battle be decided without fighting. The chance comes from friends, a little from
    // supplies and forts, and never from strength; battles between other nations keep AttackChance.
    public sealed partial class CampaignGame
    {
        /// <summary>Whether a battle here may be settled: never at a capital, nor on the trail to the Spire. The training's battles always are.</summary>
        public bool CanSettle(int territory)
        {
            var t = Defs.Territories[territory];
            return Lesson || (!t.Capital && t.Spine == 0);
        }

        /// <summary>The player's best friend for this battle; who is its faction, -1 for nobody.</summary>
        public SettleFriend BestFriend(BattleSetup b, out int who)
        {
            int p = State.Player;
            who = b.PlayerAttacks ? b.AttackerAlly : b.DefenderAlly;
            if (who >= 0) return SettleFriend.Riding;
            var best = SettleFriend.None;
            for (int f = 0; f < FactionCount; f++)
            {
                if (!IsRival(f) || !State.Factions[f].Alive || f == b.Attacker || f == b.Defender) continue;
                var st = StanceOf(p, f);
                var is_ = st == Stance.Pact ? SettleFriend.Pact : st == Stance.Peace && Relation(p, f) >= Rules.FriendlyRelation ? SettleFriend.Friendly : SettleFriend.None;
                if (is_ > best) { best = is_; who = f; }
            }
            return best;
        }

        /// <summary>The player's chance to win this battle by settling it, in tenths of a percent.</summary>
        public int SettleChance(BattleSetup b)
        {
            if (Lesson) return b.PlayerAttacks ? AttackChance(b) : 1000 - AttackChance(b);
            if (!CanSettle(b.Territory)) return 0;
            var r = Rules;
            var friend = BestFriend(b, out _);
            int percent = friend == SettleFriend.Riding ? r.SettleRiding : friend == SettleFriend.Pact ? r.SettlePact : friend == SettleFriend.Friendly ? r.SettleFriendly : r.SettleAlone;
            percent += SettleSupplies;
            if (!b.PlayerAttacks) percent += State.Fort[b.Territory] * r.SettlePerFort;
            return Math.Min(percent, 100) * 10;
        }

        /// <summary>What the supplies bought for the next battle add to settling it, in percent.</summary>
        public int SettleSupplies
        {
            get
            {
                var fs = State.Factions[State.Player];
                return Math.Min((fs.BuyGold + fs.BuyWave + fs.BuyBuilding) * Rules.SettlePerSupply, Rules.SettleSupplyMax);
            }
        }

        /// <summary>How the battle ends when the player settles it, from its own seed: asking again gives the same answer.</summary>
        public BattleResult SettleIt(BattleSetup b)
        {
            if (Lesson) return AutoResolve(b);
            uint x = Mix((uint)b.Seed ^ 0x5bd1e995u);
            return new BattleResult { PlayerWon = (int)(Next(ref x) % 1000u) < SettleChance(b) };
        }
    }
}
