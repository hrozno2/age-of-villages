using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Big fights: the bot's own answer to "ride for it, or hold the lanes?", given once while a fight is being warned of,
    /// with the same command a player uses. It holds when too few of its heroes are fit or its town is under attack, and
    /// now and then for no reason a rival could know (contest.bot* in objectives.json).
    /// </summary>
    public sealed partial class BotController
    {
        void RideOrHold(MatchState s, GameDefs d, List<Command> output)
        {
            var st = s.Objective;
            if (!ObjectiveSystem.On(s) || !st.Rotates || player > 1 || st.Phase != ObjectivePhase.Warning || st.Commit[player] >= 0) return;
            var c = ObjectiveDefs.Shipped.contest;
            int fit = 0, first = Teams.First(s, player);
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var u = HeroSystem.HeroUnit(s, s.Heroes[first + slot]);
                if (u != null && (long)u.Hp * 100 >= (long)u.MaxHp * c.botRideHpPercent) fit++;
            }
            // The whim: from the objective's own seed, the round and the side, so a replay and both LAN machines agree.
            uint x = (st.Rng ^ (uint)(st.Round * 31 + player + 1)) * 2654435761u;
            bool hold = fit < c.botRideHeroes || (int)((x >> 16) % 100) < c.botHoldPercent || HeroAi.UnderSiege(s, d, player, out _)
                || BlindGuess.TooStrong(s, d); // blind bots: as far as it can tell
            output.Add(new SetObjectiveCommit { Player = player, Heroes = hold ? 0 : ObjectiveSystem.Riding(s) });
        }
    }
}
