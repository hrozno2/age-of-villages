using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim.Campaign
{
    /// <summary>One battle of The Long Winter: who fights whom and where, its goal in campaign.json's own fields, its words, and what winning it brings to the next one.</summary>
    public sealed class LongWinterBattle
    {
        /// <summary>The goal, the clock and the troops; its Territory is the battle's id ("winter1").</summary>
        public BattleDef Battle;
        public int Seed;
        /// <summary>The player's people, the nation across the field and its people (empty: humans).</summary>
        public string People, Against, EnemyPeople;
        public string Layout, Weather;
        public BonusDef Gift;
        public string Title, Voice, Briefing, Goal, Twist, GiftText, After;
    }

    /// <summary>
    /// The bonus campaign from the other side: battles in a row from long-winter.json, no map and no turns. Each one is
    /// an ordinary campaign battle (<see cref="BattleSetup"/>), so it starts, saves and ends like any other.
    /// </summary>
    public sealed class LongWinter
    {
        public string Opening, Ending;
        public readonly List<LongWinterBattle> Battles = new List<LongWinterBattle>();

        public static LongWinter Parse(string json)
        {
            var n = JsonNode.Parse(json);
            var w = new LongWinter { Opening = Need(n, "opening", "the story"), Ending = Need(n, "ending", "the story") };
            var list = n["battles"];
            if (list == null || list.Items.Count == 0) throw new FormatException("long winter: no battles");
            foreach (var b in list.Items)
            {
                string id = Need(b, "territory", "battle " + (w.Battles.Count + 1));
                if (w.IndexOf(id) >= 0) throw new FormatException("long winter: two battles are called " + id);
                w.Battles.Add(new LongWinterBattle
                {
                    Battle = BattleDef.From(b), Seed = b.IntOr("seed", 1), People = Need(b, "people", id), Against = Need(b, "against", id), EnemyPeople = b.StringOr("enemyPeople", ""),
                    Layout = Need(b, "layout", id), Weather = Need(b, "weather", id), Gift = BonusDef.From(b["gift"]),
                    Title = Need(b, "title", id), Voice = Need(b, "voice", id), Briefing = Need(b, "briefing", id), Goal = Need(b, "goalText", id),
                    Twist = Need(b, "twist", id), GiftText = Need(b, "giftText", id), After = Need(b, "after", id),
                });
            }
            return w;
        }

        static string Need(JsonNode n, string key, string where)
        {
            string s = n.StringOr(key, "");
            if (s.Length == 0) throw new FormatException("long winter: " + where + " has no " + key);
            return s;
        }

        /// <summary>The place of the battle with this id in the row, or -1.</summary>
        public int IndexOf(string id) { return Battles.FindIndex(b => b.Battle.Territory == id); }

        /// <summary>Battle k as a match, with the gift of the one before it: k is only open once that is won.</summary>
        public BattleSetup Setup(int k, DifficultyDef difficulty)
        {
            var w = Battles[k];
            var b = new BattleSetup
            {
                Territory = -1, TerritoryId = w.Battle.Territory, Layout = w.Layout, Weather = w.Weather, Seed = w.Seed, Tier = w.Battle.Tier,
                Attacker = -1, AttackerId = "elder", DefenderId = w.Against, PlayerRace = w.People, EnemyRace = w.EnemyPeople,
            };
            CampaignGame.ArmEnemy(b, difficulty);
            if (k > 0) CampaignGame.Add(b.PlayerBonus, Battles[k - 1].Gift);
            b.Mission = CampaignGame.MissionFor(w.Battle, difficulty, true, 0);
            return b;
        }
    }
}
