using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    // Factions round: how the bot plays its faction (its numbers are the faction's "bot" block in factions.json).
    public sealed partial class BotController
    {
        // With its builder idle, the bot puts down its faction's unique building from bot.uniqueFromTick (up to
        // bot.uniqueCount), then from bot.extraFromTick tops up the buildings its bonus favours (bot.extra: a building
        // listed n times is kept at n). It pays the faction's price and keeps bot.reserveWood/reserveGold in stock; a
        // building it cannot afford yet or finds no site for lets the rest of its plan go on. True when it placed one.
        bool FactionBuild(MatchState s, GameDefs d, List<Command> output)
        {
            var f = FactionSystem.Def(s, d, player);
            var bot = f == null ? null : f.bot;
            if (bot == null || s.Builders[player].Queue.Count > 0) return false;
            int want = -1;
            int unique = f.unique == null ? -1 : DefIndex.Building(d, f.unique.id);
            if (unique >= 0 && s.Tick >= bot.uniqueFromTick && FactionSystem.CountUnique(s, d, player, f, false) < System.Math.Max(1, bot.uniqueCount) && MaySite(s, unique))
                want = unique;
            if (want < 0 && bot.extra != null && s.Tick >= bot.extraFromTick)
                for (int i = 0; i < bot.extra.Count && want < 0; i++)
                {
                    int def = DefIndex.Building(d, bot.extra[i]);
                    if (def < 0 || !MaySite(s, def)) continue;
                    int listed = 0;
                    foreach (var id in bot.extra) if (id == bot.extra[i]) listed++;
                    if (Owned(s, def) < listed) want = PowerFirst(s, d, def);
                }
            if (want < 0 || !MaySite(s, want)) return false;
            FactionSystem.BuildingCost(s, d, player, want, out int wood, out int gold);
            var p = s.Players[player];
            if (p.Wood < (wood + bot.reserveWood) * 1000L || p.Gold < (gold + bot.reserveGold) * 1000L) return false;
            if (!FindSite(s, d, want, out TilePos at)) { noSiteVersion[want] = s.Occupancy.Version; return false; }
            output.Add(new PlaceBuilding { Player = player, Def = want, Origin = at });
            return true;
        }

        // The player's standing buildings of this def, sites included.
        int Owned(MatchState s, int def)
        {
            int n = 0;
            for (int i = 0; i < s.Buildings.Count; i++) { var b = s.Buildings[i]; if (b.Owner == player && b.Def == def && b.Hp > 0) n++; }
            return n;
        }
    }
}
