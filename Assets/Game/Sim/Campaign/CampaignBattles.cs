using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim.Campaign
{
    /// <summary>Troops a battle sends one of its sides (see <see cref="MissionTroops"/>); Attacker says which.</summary>
    public sealed class BattleTroopsDef
    {
        public bool Attacker;
        public int At, Every, Count = 1, Percent = 100, Lane = -1;
        public string Unit = "deputy";
    }

    /// <summary>
    /// What makes one territory's battle its own: the attacker's goal, how long it has, the people who hold it, troops that come and towers already battered. From campaign.json's "battles"; the words
    /// (why, what, the twist) are campaign-text.json's, under the same territory id. Defending a territory is always
    /// "hold until the attackers give up", on the same ground with the same twist.
    /// </summary>
    public sealed class BattleDef
    {
        public string Territory = "";
        /// <summary>1 the easiest to 5 the final battle: picks the enemy's level and bonus from the difficulty.</summary>
        public int Tier = 1;
        public MissionGoal Goal;
        public int Count = 1, Limit;
        /// <summary>Ticks a defender must hold (0: the rules' DefendTicks).</summary>
        public int Defend;
        public bool Race;
        public Resource Stock = Resource.Wood;
        /// <summary>The race that holds the place while no nation does, or empty (humans).</summary>
        public string Keepers = "";
        /// <summary>The percent of their hit points each side's lane towers start with (0: whole).</summary>
        public int AttackerTowers, DefenderTowers;
        public readonly List<BattleTroopsDef> Troops = new List<BattleTroopsDef>();

        internal static BattleDef From(JsonNode n)
        {
            var b = new BattleDef
            {
                Territory = n.StringOr("territory", ""), Tier = n.IntOr("tier", 1), Goal = BattleMission.GoalOf(n.StringOr("goal", "hall")),
                Count = n.IntOr("count", 1), Limit = n.IntOr("limit", 0), Defend = n.IntOr("defend", 0), Race = n.BoolOr("race", false),
                Stock = BattleMission.StockOf(n.StringOr("stock", "wood")), Keepers = n.StringOr("keepers", ""),
                AttackerTowers = n.IntOr("attackerTowers", 0), DefenderTowers = n.IntOr("defenderTowers", 0),
            };
            var troops = n["troops"];
            if (troops != null && troops.Type == JsonNode.Kind.Array)
                foreach (var t in troops.Items)
                    b.Troops.Add(new BattleTroopsDef
                    {
                        Attacker = t.StringOr("side", "defender") == "attacker", At = t.IntOr("at", 1), Every = t.IntOr("every", 0),
                        Unit = t.StringOr("unit", "deputy"), Count = t.IntOr("count", 1), Percent = t.IntOr("percent", 100), Lane = t.IntOr("lane", -1),
                    });
            if (b.Tier < 1 || b.Tier > 5) throw new FormatException("campaign json: battle " + b.Territory + " has tier " + b.Tier);
            return b;
        }
    }

    /// <summary>
    /// One difficulty of the campaign, chosen when it starts. Every list has five entries, one per battle tier, so the
    /// enemy grows along the road to the Spire and never faster than the data says.
    /// </summary>
    public sealed class DifficultyDef
    {
        public string Id = "";
        /// <summary>Per tier: the enemy bot's level (defs.json's qa levels), and what the enemy's town starts with extra.</summary>
        public string[] Levels = new string[0];
        public int[] EnemyGold = new int[0], EnemyWave = new int[0];
        /// <summary>Strength the enemy gets (or, below 0, lacks) in a battle settled by the book.</summary>
        public int Strength;
        /// <summary>Percent on the player's time limits, on the numbers of troops the battle sends the enemy, and on the Dread's rise.</summary>
        public int TimePercent = 100, TroopsPercent = 100, DreadPercent = 100;
        /// <summary>After a lost attack, what each earlier try there adds to the next one, for at most HelpTries of them.</summary>
        public int HelpGold, HelpWave, HelpTries;
        /// <summary>The old hard ending: the last region can fall and a full Dread without the Banner loses the campaign.</summary>
        public bool Strict;

        internal static DifficultyDef From(JsonNode n)
        {
            var d = new DifficultyDef
            {
                Id = n.StringOr("id", ""), Levels = n.Strings("levels"), EnemyGold = IntsOf(n, "enemyGold"), EnemyWave = IntsOf(n, "enemyWave"),
                Strength = n.IntOr("strength", 0), TimePercent = n.IntOr("timePercent", 100), TroopsPercent = n.IntOr("troopsPercent", 100),
                DreadPercent = n.IntOr("dreadPercent", 100), HelpGold = n.IntOr("helpGold", 0), HelpWave = n.IntOr("helpWave", 0),
                HelpTries = n.IntOr("helpTries", 0), Strict = n.BoolOr("strict", false),
            };
            if (d.Levels.Length != 5 || d.EnemyGold.Length != 5 || d.EnemyWave.Length != 5) throw new FormatException("campaign json: difficulty " + d.Id + " needs five entries a list");
            return d;
        }

        static int[] IntsOf(JsonNode n, string key)
        {
            var a = n[key];
            if (a == null || a.Type != JsonNode.Kind.Array) return new int[0];
            var r = new List<int>();
            foreach (var x in a.Items) r.Add(x.Int);
            return r.ToArray();
        }
    }

    public sealed partial class CampaignGame
    {
        /// <summary>The difficulty this campaign is played on, or null (the rules as they were before it could be chosen).</summary>
        public DifficultyDef Difficulty
        {
            get { return State.Difficulty >= 0 && State.Difficulty < Defs.Difficulties.Count ? Defs.Difficulties[State.Difficulty] : null; }
        }

        /// <summary>Whether a campaign can be lost for good (the last region, or the Dread); see <see cref="DifficultyDef.Strict"/>.</summary>
        public bool Strict { get { var f = Difficulty; return f == null || f.Strict; } }

        /// <summary>How often the player has lost an attack on this territory since it was last won.</summary>
        public int Tries(int territory) { return State.Tries != null && territory >= 0 && territory < State.Tries.Length ? State.Tries[territory] : 0; }

        // Writes the territory's goal, twist and the difficulty's share into a battle.
        void AddMission(BattleSetup b)
        {
            var def = Defs.Battle(b.Territory);
            var dif = Difficulty;
            bool playerIn = b.PlayerAttacks || (b.Defender >= 0 && b.Defender == State.Player);
            int tier = def != null ? def.Tier : 1;
            b.Tier = tier;
            if (dif != null && playerIn)
            {
                ArmEnemy(b, dif);
                if (b.PlayerAttacks)
                {
                    int tries = Math.Min(Tries(b.Territory), dif.HelpTries);
                    b.PlayerBonus.StartGold += tries * dif.HelpGold;
                    b.PlayerBonus.WavePercent += tries * dif.HelpWave;
                }
            }
            SetMission(b);
        }

        // The enemy's level, gold and first soldiers, by the battle's tier.
        internal static void ArmEnemy(BattleSetup b, DifficultyDef dif)
        {
            b.BotLevel = dif.Levels[b.Tier - 1];
            b.EnemyBonus.StartGold += dif.EnemyGold[b.Tier - 1];
            b.EnemyBonus.WavePercent += dif.EnemyWave[b.Tier - 1];
        }

        // The territory's goal and twist, from the data; a loaded campaign asks again, so a waiting battle always has today's.
        void SetMission(BattleSetup b)
        {
            var def = Defs.Battle(b.Territory);
            if (def == null) return;
            var dif = Difficulty;
            bool playerIn = b.PlayerAttacks || (b.Defender >= 0 && b.Defender == State.Player);
            // Who the other town's people are: the place's keepers while no nation holds it; the Pact's own are the Glacians it deceived, and the covens themselves once their lie is out (and always at the Spire).
            if (b.PlayerAttacks && b.Defender < 0) b.EnemyRace = def.Keepers;
            else if (IsElder(b.PlayerAttacks ? b.Defender : b.Attacker)) b.EnemyRace = b.Territory == Spire ? def.Keepers : HasBeat(StoryBeat.Truth) && Defs.Factions[Elder].LateRace.Length > 0 ? Defs.Factions[Elder].LateRace : Defs.Factions[Elder].Race;

            b.Mission = MissionFor(def, dif, b.PlayerAttacks, b.PlayerAttacks || !playerIn ? 0 : def.Defend > 0 ? def.Defend : Rules.DefendTicks);
        }

        // The battle's goal, clock, towers and troops; defend: the ticks the player has to hold as the defender, 0 for the attacker's own goal.
        internal static BattleMission MissionFor(BattleDef def, DifficultyDef dif, bool playerAttacks, int defend)
        {
            int time = dif != null ? dif.TimePercent : 100;
            var m = new BattleMission { TowerPercent = new[] { def.AttackerTowers, def.DefenderTowers } };
            if (defend == 0)
            {
                m.Goal = def.Goal; m.Side = 0; m.Count = def.Count; m.Race = def.Race; m.Stock = def.Stock;
                // More time helps the player except where the goal is to outlast it.
                m.Limit = def.Goal == MissionGoal.Hold ? Percent(def.Limit, 200 - time) : Percent(def.Limit, time);
            }
            else
            {
                m.Goal = MissionGoal.Hold; m.Side = 1;
                m.Limit = Percent(defend, 200 - time);
            }
            foreach (var t in def.Troops)
            {
                bool enemys = t.Attacker != playerAttacks;
                m.Troops.Add(new MissionTroops
                {
                    Player = t.Attacker ? 0 : 1, At = t.At, Every = t.Every, Unit = t.Unit, Lane = t.Lane, Count = t.Count,
                    Percent = enemys && dif != null ? Percent(t.Percent, dif.TroopsPercent) : t.Percent,
                });
            }
            return m;
        }

        static int Percent(int v, int percent) { return (int)((long)v * percent / 100); }

        // A lost battle's price and what it teaches: gold, a little Dread in Act III, and help for the next try.
        void AfterPlayerBattle(BattleSetup b, bool won)
        {
            if (State.Tries == null || Difficulty == null) return;
            int p = State.Player;
            if (won) { if (b.PlayerAttacks) State.Tries[b.Territory] = 0; return; }
            if (b.PlayerAttacks) State.Tries[b.Territory]++;
            var ps = State.Factions[p];
            int gold = Math.Min(ps.Gold, Rules.LossGold);
            if (gold > 0) { ps.Gold -= gold; Add(EventKind.LossPaid, p, -1, b.Territory, gold, "", -1); }
            if (Story && State.ElderEntered && Rules.LossDread > 0 && State.Dread < Rules.DreadCap)
            {
                State.Dread = Math.Min(Rules.DreadCap, State.Dread + Rules.LossDread);
                Add(EventKind.Dread, Elder, -1, -1, State.Dread, "", -1);
            }
        }

        // The player's last region: unless the campaign is strict, the winner takes a toll and goes home instead.
        bool LastStand(BattleSetup b)
        {
            int p = State.Player;
            if (Strict || b.Defender != p || Held(p) > 1) return false;
            var ps = State.Factions[p];
            ps.Gold -= Percent(ps.Gold, Rules.LastStandToll);
            State.Fort[b.Territory] = 0;
            if (!IsElder(b.Attacker)) MakePeace(b.Attacker, p, b.Attacker);
            Add(EventKind.Spared, b.Attacker, p, b.Territory, 0, "", -1);
            return true;
        }

        /// <summary>The Dread is full and the nations are still apart: the road to the Spire lies open for a last march.</summary>
        public bool LastMarch { get { return Story && !Strict && State.ElderEntered && State.Dread >= Rules.DreadCap && !BannerFlying; } }
    }
}
