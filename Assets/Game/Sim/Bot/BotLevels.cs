using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>QA round: the bot's levels (defs.json "qa"): how it plays, never what its numbers are.</summary>
    [Serializable]
    public class QaRules
    {
        public List<BotLevelDef> levels;
    }

    /// <summary>
    /// QA round: one bot level. Every field changes the bot's timing or its mistakes; none changes a stat, a price or an
    /// income. All zero / false-by-default values mean "as the plain bot plays" (the level "normal" is all defaults).
    /// </summary>
    [Serializable]
    public class BotLevelDef
    {
        public string id;
        /// <summary>The bot thinks only every n-th time it is asked (1 or less: every time, as today).</summary>
        public int thinkEvery;
        /// <summary>No soldier building (one that unlocks a unit) is placed before this tick.</summary>
        public int soldiersFromTicks;
        /// <summary>Gold, in whole units, the bot never spends below: it sits idle in the bank.</summary>
        public int idleGold;
        /// <summary>Ticks added to the bot's path-pick time (negative: earlier, not before the hero asks).</summary>
        public int pickDelayTicks;
        /// <summary>True: the bot never holds a Feast.</summary>
        public bool forgetsFeast;
        /// <summary>True: the bot does not answer its heroes' asks for items, tiers and buildings.</summary>
        public bool ignoresAsks;
        /// <summary>True: no supply wagon (the heroes walk home for their items).</summary>
        public bool noWagon;
        /// <summary>True: no hall tiers, research or levels before soldiersFromTicks (a new player does not open the tech).</summary>
        public bool lateTech;
        /// <summary>Wood and gold, whole units, kept back from tech on top of the plain reserve (negative: less kept back).</summary>
        public int techReserve;
    }

    /// <summary>QA round: the level ids the game knows, and lookups.</summary>
    public static class BotLevels
    {
        public const string Easy = "easy", Normal = "normal", Hard = "hard", NewPlayer = "newplayer";

        /// <summary>The level by id, or null (plays as the plain bot) for null, "normal" with no entry, or an unknown id.</summary>
        public static BotLevelDef Get(GameDefs d, string id)
        {
            if (string.IsNullOrEmpty(id) || d == null || d.qa == null || d.qa.levels == null) return null;
            foreach (var l in d.qa.levels) if (l != null && l.id == id) return l;
            return null;
        }

        /// <summary>The gold, milli-units, a spending command takes (0 for one that spends none).</summary>
        public static long GoldOf(MatchState s, GameDefs d, int player, Command c)
        {
            switch (c)
            {
                case PlaceBuilding pb:
                    if (pb.Def < 0 || pb.Def >= d.buildings.Count) return 0;
                    if (!Stream.On(s)) return d.buildings[pb.Def].costGold * 1000L;
                    FactionSystem.BuildingCost(s, d, player, pb.Def, out _, out int gold);
                    return gold * 1000L;
                case BuyHallTier _: return TownTech.TierPrice(d, TownTech.HallTier(s, player) + 1).Gold * 1000L;
                case StartResearch sr: return TownTech.ResearchPrice(d, sr.Research).Gold * 1000L;
                case BuyLevel bl:
                    foreach (var b in s.Buildings) if (b.Id == bl.BuildingId) return TownTech.LevelPrice(d, b.Def, TownTech.Level(s, b) + 1).Gold * 1000L;
                    return 0;
                case QueueCraft q: return d.shop != null && d.shop.items != null && q.Item >= 0 && q.Item < d.shop.items.Count ? d.shop.items[q.Item].costGold * 1000L : 0;
                case UpgradeTower ut: return TownTech.UpgradePrice(d, ut.Into).Gold * 1000L;
                case BuyTownWall _: return FortSystem.LevelPrice(d, 1).Gold * 1000L;
                case UpgradeTownWall _: return FortSystem.LevelPrice(d, FortSystem.WallLevel(s, player) + 1).Gold * 1000L;
                case RepairTownWall _: return FortSystem.RepairPrice(s, d, player).Gold * 1000L;
                case BuyUpgrade u: return d.houseRules.stream.upgrades[u.Upgrade].costGold * 1000L;
                case SendSupplyWagon _: return d.shopLoop != null && d.shopLoop.wagon != null ? d.shopLoop.wagon.costGold * 1000L : 0;
                case ThrowSwitch _: return d.frontier != null && d.frontier.freight != null && d.frontier.freight.switchHouse != null ? d.frontier.freight.switchHouse.costGold * 1000L : 0; // content wave
                case HireBrigade _: return d.frontier != null && d.frontier.storm != null && d.frontier.storm.brigade != null ? d.frontier.storm.brigade.costGold * 1000L : 0;
                case UseHand u when u.Power == HandPower.LastRound && d.hand != null: // the Sheriff's Hand
                    var fallen = Teams.At(s, player, u.Hero);
                    return fallen != null ? SheriffsHand.LastRoundPrice(d, fallen) * 1000L : 0;
                default: return 0;
            }
        }

        static bool IsTech(Command c) { return c is BuyHallTier || c is StartResearch || c is BuyLevel || c is UpgradeTower; }

        /// <summary>Whether this def is a soldier building (it unlocks a unit).</summary>
        public static bool IsSoldierBuilding(GameDefs d, int def)
        {
            return def >= 0 && def < d.buildings.Count && !string.IsNullOrEmpty(d.buildings[def].unlocksUnit);
        }

        /// <summary>
        /// Drops from the bot's commands of this think what the level would not do: soldier buildings too early, gold
        /// spent below the idle reserve, a feast it forgets, a wagon, tech too early. Order of the rest is kept.
        /// </summary>
        public static void Filter(MatchState s, GameDefs d, int player, BotLevelDef l, List<Command> output, int from)
        {
            if (l == null) return;
            long gold = s.Players[player].Gold;
            int keep = from;
            for (int i = from; i < output.Count; i++)
            {
                var c = output[i];
                bool drop = false;
                if (l.forgetsFeast && c is Feast) drop = true;
                if (l.noWagon && c is SendSupplyWagon) drop = true;
                if (c is PlaceBuilding pb && s.Tick < l.soldiersFromTicks && IsSoldierBuilding(d, pb.Def)) drop = true;
                if (l.lateTech && s.Tick < l.soldiersFromTicks && IsTech(c)) drop = true;
                if (!drop)
                {
                    long cost = GoldOf(s, d, player, c);
                    if (cost > 0 && l.idleGold > 0 && gold - cost < l.idleGold * 1000L) drop = true;
                    else gold -= cost;
                }
                if (!drop) output[keep++] = c;
            }
            output.RemoveRange(keep, output.Count - keep);
        }
    }
}
