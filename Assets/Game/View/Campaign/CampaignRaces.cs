using AgeOfVillages.Sim;
using AgeOfVillages.Sim.Campaign;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The peoples of a campaign battle's match. The Elder Pact's side, and whoever holds the final battle, are the Hag
    /// Covens; the player's side keeps the plain town it always had. The lock on the race is the skirmish setup's
    /// alone (<see cref="RaceUnlocks"/>), so the covens fight here whether or not the player may play them.
    /// </summary>
    public static class CampaignRaces
    {
        public const string ElderFaction = "elder", Hags = "hag";

        /// <summary>The races by player for this battle (the human is humanPlayer); null when nobody needs one.</summary>
        public static string[] For(BattleSetup b, GameDefs defs, int humanPlayer)
        {
            if (b == null || !(b.Final || b.EnemyFaction == ElderFaction) || RaceSystem.Index(defs, Hags) < 0) return null;
            var r = new string[2];
            r[humanPlayer == 1 ? 0 : 1] = Hags;
            return r;
        }
    }
}
