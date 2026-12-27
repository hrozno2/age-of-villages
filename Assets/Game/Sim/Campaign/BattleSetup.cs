using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim.Campaign
{
    /// <summary>What one side brings to a battle from the campaign.</summary>
    public sealed class BattleBonus
    {
        /// <summary>Whole gold added to the town's starting gold.</summary>
        public int StartGold;
        /// <summary>Whole wood and stone added to the start: a war chest's.</summary>
        public int StartWood, StartStone;
        /// <summary>Percent added to the hp and damage of the town's first soldiers (defs.json houseRules.stream.firstSoldiers).</summary>
        public int WavePercent;
        /// <summary>Building def ids the town starts with, complete.</summary>
        public readonly List<string> FreeBuildings = new List<string>();

        public MatchBonus ToMatch()
        {
            return new MatchBonus { StartGold = StartGold, Wood = StartWood, Stone = StartStone, FirstWavePercent = WavePercent, FreeBuildings = FreeBuildings.ToArray() };
        }
    }

    /// <summary>
    /// A battle of the player's: where, on which layout and seed, who attacks and who defends (faction ids; empty for
    /// unclaimed land), their allies, and the bonuses each side brings. Turn it into a match with
    /// <see cref="ToMatchSetup"/>; report the outcome to <see cref="CampaignGame.Resolve"/>.
    /// </summary>
    public sealed class BattleSetup
    {
        public int Territory;
        public string TerritoryId = "";
        /// <summary>A <see cref="MapLayout"/> name from campaign.json ("Badlands", "ThreeLanes", ...).</summary>
        public string Layout = "Badlands";
        /// <summary>Weather id from the territory's terrain (defs.json), or null for none.</summary>
        public string Weather;
        public int Seed;
        /// <summary>Faction indexes; Defender is -1 for unclaimed land.</summary>
        public int Attacker, Defender = -1;
        public string AttackerId = "", DefenderId = "";
        /// <summary>Whether the player is the attacker (else the defender).</summary>
        public bool PlayerAttacks = true;
        /// <summary>The faction index of each side's ally, or -1.</summary>
        public int AttackerAlly = -1, DefenderAlly = -1;
        public readonly BattleBonus AttackerBonus = new BattleBonus(), DefenderBonus = new BattleBonus();
        /// <summary>Ids of the match modifiers in play there (terrain and territory).</summary>
        public readonly List<string> Modifiers = new List<string>();
        /// <summary>
        /// The final battle: the player's Banner against the hags' city at The Black Spire. Until the five-seat map
        /// exists it is fought on this setup (the Spire's own layout, with the city's bonus on the defender's side);
        /// the lane that builds that map swaps it in through the view's CampaignBattle.FinalBattleLauncher.
        /// </summary>
        public bool Final;
        /// <summary>Faction ids of the rival nations that march with the player in this battle (sworn or taken), in faction order.</summary>
        public readonly List<string> Joined = new List<string>();
        /// <summary>For each of <see cref="Joined"/>: true when it came by oath (sworn), false when by force (taken).</summary>
        public readonly List<bool> JoinedSworn = new List<bool>();

        /// <summary>The player took the gold the keepers offer for this battle (CampaignDeals.cs).</summary>
        public bool Bargain;
        /// <summary>The defender is a friend of the player's, who may fight in its place (CampaignRescue.cs).</summary>
        public bool Rescue;

        /// <summary>The battle's goal and twist with the attacker as player 0 and the defender as player 1; null for an ordinary match.</summary>
        public BattleMission Mission;
        /// <summary>The player's race, and the play style of a faction of their own (empty: their nation's).</summary>
        public string PlayerRace = "", PlayerStyle = "";
        /// <summary>The enemy town's race; empty for humans.</summary>
        public string EnemyRace = "";
        /// <summary>The faction the enemy town plays where no nation holds the land; empty for the nation's own.</summary>
        public string EnemyStyle = "";
        /// <summary>The story has not said yet who they are (<see cref="CampaignGame.Named"/>): the screens call them strangers.</summary>
        public bool Strangers;
        /// <summary>The enemy bot's level id, or empty (the plain bot).</summary>
        public string BotLevel = "";
        /// <summary>1 to 5: how far along the road the battle is (see <see cref="BattleDef.Tier"/>).</summary>
        public int Tier = 1;

        public BattleBonus PlayerBonus { get { return PlayerAttacks ? AttackerBonus : DefenderBonus; } }
        public BattleBonus EnemyBonus { get { return PlayerAttacks ? DefenderBonus : AttackerBonus; } }
        public string PlayerFaction { get { return PlayerAttacks ? AttackerId : DefenderId; } }
        public string EnemyFaction { get { return PlayerAttacks ? DefenderId : AttackerId; } }

        /// <summary>The layout as the match knows it; false (and Badlands) for a name this build lacks.</summary>
        public bool TryLayout(out MapLayout layout)
        {
            if (Enum.TryParse(Layout, out layout) && Enum.IsDefined(typeof(MapLayout), layout)) return true;
            layout = MapLayout.Badlands;
            return false;
        }

        /// <summary>
        /// The match to fight, with the human as humanPlayer (0 or 1): the map, the seed, the default team size and
        /// each town's campaign bonus (see <see cref="MatchBonus"/>).
        /// </summary>
        public MatchSetup ToMatchSetup(int humanPlayer = 0)
        {
            TryLayout(out var layout);
            return new MatchSetup
            {
                Map = MapGenerator.Create(layout, Seed), Seed = Seed, TeamSize = MatchSession.DefaultTeamSize(layout), Bonuses = MatchBonuses(humanPlayer),
                Weather = Weather, HouseRules = Stream.Id, Races = MatchRaces(humanPlayer), BotLevel = MatchBotLevel,
                Mission = MatchMission(humanPlayer),
            };
        }

        // What a MatchSession takes: null where the battle has nothing to say.
        public string MatchBotLevel { get { return None(BotLevel); } }
        static string None(string s) { return string.IsNullOrEmpty(s) ? null : s; }

        /// <summary>Per match player, its race; null when both are human.</summary>
        public string[] MatchRaces(int humanPlayer = 0)
        {
            if (string.IsNullOrEmpty(EnemyRace) && string.IsNullOrEmpty(PlayerRace)) return null;
            var r = new string[2];
            r[humanPlayer & 1] = None(PlayerRace);
            r[1 - (humanPlayer & 1)] = None(EnemyRace);
            return r;
        }

        /// <summary>The mission as the match's setup takes it, with attacker and defender turned into its two players.</summary>
        public string MatchMission(int humanPlayer = 0)
        {
            if (Mission == null) return null;
            var m = BattleMission.Parse(Mission.ToString());
            int attacker = PlayerAttacks ? humanPlayer & 1 : 1 - (humanPlayer & 1);
            if (attacker == 1)
            {
                m.Side = 1 - m.Side;
                m.Foe = 1 - m.Foe;
                m.LoanPlayer = 1 - m.LoanPlayer;
                m.HeroSide = 1 - m.HeroSide;
                int t = m.TowerPercent[0]; m.TowerPercent[0] = m.TowerPercent[1]; m.TowerPercent[1] = t;
                foreach (var x in m.Troops) x.Player = 1 - x.Player;
            }
            return m.ToString();
        }

        /// <summary>The match to fight with its bots, as the game starts it.</summary>
        public MatchSession ToSession(GameDefs defs, int humanPlayer = 0, string[] factions = null, string[] comps = null)
        {
            TryLayout(out var layout);
            return new MatchSession(layout, Seed, MatchSession.DefaultTeamSize(layout), humanPlayer, defs, comps, MatchBonuses(humanPlayer),
                factions, MatchBotLevel, MatchRaces(humanPlayer), Weather, Stream.Id, mission: MatchMission(humanPlayer));
        }

        /// <summary>Per match player, the bonus to hand a <see cref="MatchSession"/>.</summary>
        public MatchBonus[] MatchBonuses(int humanPlayer = 0)
        {
            var bonuses = new MatchBonus[2];
            bonuses[humanPlayer & 1] = PlayerBonus.ToMatch();
            bonuses[1 - (humanPlayer & 1)] = EnemyBonus.ToMatch();
            return bonuses;
        }
    }

    /// <summary>The outcome of a player's battle.</summary>
    public sealed class BattleResult
    {
        public bool PlayerWon;
        /// <summary>It was fought on the field, so the land keeps its ruins; not settled.</summary>
        public bool Fought;

        /// <summary>
        /// The result from a finished match's winner, the human playing as humanPlayer. A draw leaves the land with
        /// whoever held it: the defender's win, so playerAttacks must say which side the player was on.
        /// </summary>
        public static BattleResult From(Winner w, int humanPlayer, bool playerAttacks)
        {
            if (w == AgeOfVillages.Sim.Winner.Draw) return new BattleResult { Fought = true, PlayerWon = !playerAttacks };
            return new BattleResult { Fought = true, PlayerWon = w == (humanPlayer == 0 ? AgeOfVillages.Sim.Winner.Player0 : AgeOfVillages.Sim.Winner.Player1) };
        }
    }
}
