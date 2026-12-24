using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>An upgrade a building researches for soldiers: a whole school, or one kind.</summary>
    [Serializable]
    public class StreamUpgrade
    {
        public string id, name, building, school, unit, text;
        /// <summary>damage or hp, and by how many percent.</summary>
        public string stat;
        public int percent, costWood, costGold, ticks;
        /// <summary>The building's level it needs, and the upgrade that comes before it (empty for none).</summary>
        public int needsLevel;
        public string after;
    }

    /// <summary>An upgrade being researched.</summary>
    public sealed class UpgradeJob
    {
        public int Player, BuildingId, Ticks;
        [SaveDef(DefList.Upgrade)] public int Upgrade;
    }

    /// <summary>Researches an upgrade at the player's building.</summary>
    public sealed class BuyUpgrade : Command
    {
        public int BuildingId, Upgrade;
    }

    public enum UpgradeResult : byte { Ok, Unknown, Done, Busy, Unfinished, NeedsLevel, NeedsEarlier, CannotAfford }

    /// <summary>The core game's soldier upgrades, bought at the workshops and the soldier buildings.</summary>
    public static class StreamUpgrades
    {
        static List<StreamUpgrade> List(GameDefs d) { return d.houseRules.stream.upgrades; }

        public static bool Done(MatchState s, int player, int upgrade) { return s.HouseRules.Upgraded.Contains(player * 1000 + upgrade); }

        /// <summary>The job running at this building, or null.</summary>
        public static UpgradeJob Job(MatchState s, int buildingId) { return s.HouseRules.Researching.Find(j => j.BuildingId == buildingId); }

        public static UpgradeResult Check(MatchState s, GameDefs d, int player, int buildingId, int upgrade)
        {
            if (!Stream.On(s) || upgrade < 0 || upgrade >= List(d).Count) return UpgradeResult.Unknown;
            var u = List(d)[upgrade];
            var b = TownTech.Find(s, buildingId);
            if (b == null || b.Owner != player || d.buildings[b.Def].id != u.building) return UpgradeResult.Unknown;
            if (Done(s, player, upgrade) || s.HouseRules.Researching.Exists(j => j.Player == player && j.Upgrade == upgrade)) return UpgradeResult.Done;
            if (!b.Complete) return UpgradeResult.Unfinished;
            if (Job(s, buildingId) != null) return UpgradeResult.Busy;
            if (TownTech.Level(s, b) < u.needsLevel) return UpgradeResult.NeedsLevel;
            if (!string.IsNullOrEmpty(u.after))
            {
                int before = List(d).FindIndex(x => x.id == u.after);
                if (before >= 0 && !Done(s, player, before)) return UpgradeResult.NeedsEarlier;
            }
            var p = s.Players[player];
            return p.Wood < u.costWood * 1000L || p.Gold < u.costGold * 1000L ? UpgradeResult.CannotAfford : UpgradeResult.Ok;
        }

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            if (!(c is BuyUpgrade buy)) return false;
            if (Check(s, d, buy.Player, buy.BuildingId, buy.Upgrade) != UpgradeResult.Ok) return true;
            var u = List(d)[buy.Upgrade];
            var p = s.Players[buy.Player];
            p.Wood -= u.costWood * 1000; p.Gold -= u.costGold * 1000;
            s.HouseRules.Researching.Add(new UpgradeJob { Player = buy.Player, Upgrade = buy.Upgrade, BuildingId = buy.BuildingId, Ticks = u.ticks });
            return true;
        }

        /// <summary>The building comes down: the upgrade it works on stops, paid back in full.</summary>
        internal static void Stop(MatchState s, GameDefs d, int buildingId)
        {
            var j = Job(s, buildingId);
            if (j == null) return;
            var u = List(d)[j.Upgrade];
            s.Players[j.Player].Wood += u.costWood * 1000;
            s.Players[j.Player].Gold += u.costGold * 1000;
            s.HouseRules.Researching.Remove(j);
        }

        internal static void Step(MatchState s)
        {
            var jobs = s.HouseRules.Researching;
            for (int i = jobs.Count - 1; i >= 0; i--)
            {
                var j = jobs[i];
                if (TownTech.Find(s, j.BuildingId) == null) { jobs.RemoveAt(i); continue; }
                if (--j.Ticks > 0) continue;
                s.HouseRules.Upgraded.Add(j.Player * 1000 + j.Upgrade);
                jobs.RemoveAt(i);
            }
        }

        /// <summary>Percent the player's finished upgrades add to this stat of this kind.</summary>
        public static int Percent(MatchState s, GameDefs d, int player, StreamKind kind, string stat)
        {
            if (kind == null) return 0;
            int sum = 0;
            for (int i = 0; i < List(d).Count; i++)
            {
                var u = List(d)[i];
                if (u.stat != stat || !Done(s, player, i)) continue;
                if (u.unit == kind.unit || (!string.IsNullOrEmpty(u.school) && u.school == kind.school)) sum += u.percent;
            }
            return sum;
        }

        /// <summary>The bot: the first upgrade it can pay with something to spare, where it has the building, else a better Watchtower.</summary>
        internal static void Bot(MatchState s, GameDefs d, int player, int top, List<Command> output)
        {
            var p = s.Players[player];
            if (p.Gold < 150000 || p.Wood < 120000) return;
            int n = List(d).Count, start = n == 0 ? 0 : (s.Tick / 100) % n; // a different building's upgrades first each time
            for (int k = 0; k < n; k++)
                foreach (var b in s.Buildings)
                {
                    int i = (start + k) % n;
                    if (b.Owner != player || d.buildings[b.Def].id != List(d)[i].building) continue;
                    if (!BotLevelDef.Buys(top, string.IsNullOrEmpty(List(d)[i].after) ? 2 : 3)) continue; // the first of a row counts as level 2
                    if (List(d)[i].stat == "wallHp" && FortSystem.WallLevel(s, player) == 0) continue;
                    if (Check(s, d, player, b.Id, i) != UpgradeResult.Ok) continue;
                    output.Add(new BuyUpgrade { Player = player, BuildingId = b.Id, Upgrade = i });
                    return;
                }
            TurnTower(s, d, player, output);
        }

        // One Watchtower after another becomes a Gatling or a Sharpshooter Tower, whichever the town has fewer of, with gold the next Town Hall level does not need.
        static void TurnTower(MatchState s, GameDefs d, int player, List<Command> output)
        {
            if (s.Tech.Buildings.Exists(t => t.Job == TechJob.Upgrade && TownTech.Find(s, t.BuildingId)?.Owner == player)) return;
            var kinds = new List<int>();
            TownTech.UpgradesOf(d, DefIndex.Building(d, "watchtower"), kinds);
            int Has(int def) { return s.Buildings.FindAll(b => b.Owner == player && b.Def == def).Count; }
            int into = -1;
            foreach (int k in kinds) if (into < 0 || Has(k) < Has(into)) into = k;
            var tower = s.Buildings.Find(b => TownTech.CheckUpgrade(s, d, player, b.Id, into) == TechResult.Ok);
            TechPrice price = TownTech.UpgradePrice(d, into), save = BotGathering.Saving(s, d, player);
            var p = s.Players[player];
            if (tower == null || p.Wood < (price.Wood + save.Wood) * 1000L || p.Gold < (price.Gold + save.Gold) * 1000L) return;
            output.Add(new UpgradeTower { Player = player, BuildingId = tower.Id, Into = into });
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = s.HouseRules;
            h.Add(st.Upgraded.Count);
            foreach (int u in st.Upgraded) h.Add(u);
            foreach (var j in st.Researching) { h.Add(j.Player); h.Add(j.Upgrade); h.Add(j.BuildingId); h.Add(j.Ticks); }
        }
    }
}
