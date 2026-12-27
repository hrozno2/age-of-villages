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
    /// What makes one territory's battle its own: the attacker's goal, the people who hold it, troops that come and towers already battered. From campaign.json's "battles"; the words
    /// (why, what, the twist) are campaign-text.json's, under the same territory id. Defending a territory is always
    /// "drive the attackers back" (<see cref="MissionGoal.Drive"/>), on the same ground with the same twist.
    /// </summary>
    public sealed class BattleDef
    {
        public string Territory = "";
        /// <summary>1 the easiest to 5 the final battle: picks the enemy's level and bonus from the difficulty.</summary>
        public int Tier = 1;
        public MissionGoal Goal;
        public int Count = 1, Limit;
        public bool Race;
        public Resource Stock = Resource.Wood;
        /// <summary>The race that holds the place while no nation does, or empty (humans).</summary>
        public string Keepers = "";
        /// <summary>The faction (a build of defs.json's board) those people play, or empty (their computer picks).</summary>
        public string KeeperFaction = "";
        /// <summary>The percent of their hit points each side's lane towers start with (0: whole).</summary>
        public int AttackerTowers, DefenderTowers;
        public readonly List<BattleTroopsDef> Troops = new List<BattleTroopsDef>();
        /// <summary>What the land's keepers do differently, in the player's battle for it.</summary>
        public BattleTwist Twists;

        internal static BattleDef From(JsonNode n)
        {
            var b = new BattleDef
            {
                Territory = n.StringOr("territory", ""), Tier = n.IntOr("tier", 1), Goal = BattleMission.GoalOf(n.StringOr("goal", "hall")),
                Count = n.IntOr("count", 1), Limit = n.IntOr("limit", 0), Race = n.BoolOr("race", false),
                Stock = BattleMission.StockOf(n.StringOr("stock", "wood")), Keepers = n.StringOr("keepers", ""), KeeperFaction = n.StringOr("keeperFaction", ""),
                AttackerTowers = n.IntOr("attackerTowers", 0), DefenderTowers = n.IntOr("defenderTowers", 0),
            };
            foreach (var t in n.Strings("twists")) b.Twists |= BattleTwists.Of(t);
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
        /// <summary>Percent on how long the player must hold where the goal is to outlast something, on the numbers of troops the battle sends the enemy, and on the Dread's rise.</summary>
        public int HoldPercent = 100, TroopsPercent = 100, DreadPercent = 100;
        /// <summary>After a lost attack, what each earlier try there adds to the next one, for at most HelpTries of them.</summary>
        public int HelpGold, HelpWave, HelpTries;
        /// <summary>The hard ending: the player's last region can fall, and with it the campaign.</summary>
        public bool Strict;

        internal static DifficultyDef From(JsonNode n)
        {
            var d = new DifficultyDef
            {
                Id = n.StringOr("id", ""), Levels = n.Strings("levels"), EnemyGold = IntsOf(n, "enemyGold"), EnemyWave = IntsOf(n, "enemyWave"),
                Strength = n.IntOr("strength", 0), HoldPercent = n.IntOr("holdPercent", 100), TroopsPercent = n.IntOr("troopsPercent", 100),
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

        /// <summary>Whether a campaign can be lost for good (the last region); see <see cref="DifficultyDef.Strict"/>.</summary>
        public bool Strict { get { var f = Difficulty; return f == null || f.Strict; } }

        /// <summary>How often the player has lost an attack on this territory since it was last won.</summary>
        public int Tries(int territory) { return State.Tries != null && territory >= 0 && territory < State.Tries.Length ? State.Tries[territory] : 0; }

        // Writes the territory's goal, twist and the difficulty's share into a battle.
        void AddMission(BattleSetup b)
        {
            var def = Defs.Battle(b.Territory);
            var dif = Difficulty;
            bool playerIn = b.PlayerAttacks || (b.Defender >= 0 && b.Defender == State.Player);
            playerIn |= b.Rescue;
            int tier = Math.Min(def != null ? def.Tier : 1, 1 + Held(State.Player) / Rules.LandsPerTier);
            if (b.Territory == Spire && def != null) tier = def.Tier; // the last battle is always itself
            b.Tier = tier;
            if (dif != null && playerIn)
            {
                b.BotLevel = dif.Levels[tier - 1];
                b.EnemyBonus.StartGold += dif.EnemyGold[tier - 1];
                b.EnemyBonus.WavePercent += dif.EnemyWave[tier - 1];
                if (b.PlayerAttacks)
                {
                    int tries = Math.Min(Tries(b.Territory), dif.HelpTries);
                    b.PlayerBonus.StartGold += tries * dif.HelpGold;
                    b.PlayerBonus.WavePercent += tries * dif.HelpWave;
                }
            }
            SetMission(b);
        }

        // The territory's goal and twist, from the data; a loaded campaign asks again, so a waiting battle always has today's.
        void SetMission(BattleSetup b)
        {
            // The two nations' people; the player's own faction brings its people and its play style.
            int foe = b.PlayerAttacks ? b.Defender : b.Attacker;
            b.PlayerStyle = State.OwnStyle;
            b.PlayerRace = State.OwnStyle.Length > 0 ? State.OwnRace : Defs.Factions[State.Player].Race;
            b.EnemyRace = foe >= 0 ? Defs.Factions[foe].Race : "";
            if (b.Rescue) { b.PlayerStyle = ""; b.PlayerRace = Defs.Factions[b.Defender].Race; } // the friend's town, and its people
            var def = Defs.Battle(b.Territory);
            if (def == null) return;
            var dif = Difficulty;
            bool playerIn = b.PlayerAttacks || b.Rescue || (b.Defender >= 0 && b.Defender == State.Player);
            // Who the other town's people are: the place's keepers while no nation holds it; the Pact's own are the Glacians it deceived, and the covens themselves once their lie is out (and always at the Spire).
            if (b.PlayerAttacks && b.Defender < 0) { b.EnemyRace = def.Keepers; b.EnemyStyle = def.KeeperFaction; }
            else if (IsElder(b.PlayerAttacks ? b.Defender : b.Attacker)) b.EnemyRace = b.Territory == Spire ? def.Keepers : HasBeat(StoryBeat.Truth) && Defs.Factions[Elder].LateRace.Length > 0 ? Defs.Factions[Elder].LateRace : Defs.Factions[Elder].Race;

            b.Strangers = !Named(b.EnemyRace);

            var m = new BattleMission { TowerPercent = new[] { def.AttackerTowers, def.DefenderTowers } };
            if (b.PlayerAttacks || !playerIn)
            {
                m.Goal = def.Goal; m.Side = 0; m.Count = def.Count; m.Race = def.Race; m.Stock = def.Stock;
                m.Limit = dif != null ? Percent(def.Limit, dif.HoldPercent) : def.Limit;
            }
            else
            {
                m.Goal = MissionGoal.Drive; m.Side = 1; m.Count = Rules.DefendTowers;
            }
            m.Foe = b.PlayerAttacks ? 1 : 0;
            if (b.PlayerAttacks && b.Defender < 0) m.Twists = def.Twists;
            foreach (var t in def.Troops)
            {
                bool enemys = t.Attacker != b.PlayerAttacks;
                m.Troops.Add(new MissionTroops
                {
                    Player = t.Attacker ? 0 : 1, At = t.At, Every = t.Every, Unit = t.Unit, Lane = t.Lane, Count = t.Count,
                    Percent = enemys && dif != null ? Percent(t.Percent, dif.TroopsPercent) : t.Percent,
                });
            }
            AddDeals(b, m);
            AddHeroes(b, m);
            if (Scarred(b.Territory)) m.Twists |= BattleTwist.Scars;
            b.Mission = m;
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
        public bool LastMarch { get { return Story && State.ElderEntered && State.Dread >= Rules.DreadCap && !BannerFlying; } }
    }
}
