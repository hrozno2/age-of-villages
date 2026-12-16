using System.Collections.Generic;
using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Meeting House round: the boons in the Meeting House's panel. While a pick is unspent the boons not yet taken
    /// are a pick-one set (<see cref="BuildingAction.Group"/>); the taken ones show after it, marked done. Each has its
    /// support icon and a hover card with its effect in numbers at the house's level.
    /// </summary>
    public static class BoonActions
    {
        /// <summary>The DrawnIcon key of each boon: the old support building's icon.</summary>
        public static string Icon(int k) { return k >= 0 && k < SupportSystem.Ids.Length ? SupportSystem.Ids[k] : "boon"; }

        public static void Source(ActionContext c, List<BuildingAction> into)
        {
            var d = c.D;
            if (!SupportSystem.HouseOn(c.S, d) || c.B.Def != SupportSystem.HouseDef(d)) return;
            int unspent = SupportSystem.Unspent(c.S, d, c.Player);
            var picks = SupportSystem.Picks(c.S, c.Player);
            if (unspent > 0)
            {
                string group = "Pick a boon";
                for (int k0 = 0; k0 < SupportSystem.Ids.Length; k0++)
                {
                    int k = k0;
                    if (picks.Contains(k)) continue;
                    var info = SupportSystem.BoonInfo(d, k);
                    into.Add(new BuildingAction
                    {
                        Name = "pick-boon-" + SupportSystem.Ids[k], Icon = Icon(k), Group = group, What = info.name,
                        Title = () => "Pick " + info.name + " — " + info.text,
                        Cost = () => "pick",
                        Blocked = () => Reason(SupportSystem.CheckPick(c.S, d, c.Player, c.B.Id, (Boon)k)),
                        Run = () => c.Send(new PickBoon { Player = c.Player, BuildingId = c.B.Id, Boon = (Boon)k }),
                        Card = () => Card(c.S, d, c.Player, c.B, k, false),
                    });
                }
            }
            foreach (int k0 in picks)
            {
                int k = k0;
                var info = SupportSystem.BoonInfo(d, k);
                into.Add(new BuildingAction
                {
                    Name = "boon-" + SupportSystem.Ids[k], Icon = Icon(k), What = info.name,
                    Title = () => info.name + " — " + info.text,
                    Cost = () => SupportSystem.BoonLevel(c.S, d, c.Player, k) > 0 ? "on" : "off",
                    Blocked = () => "Done",
                    Card = () => Card(c.S, d, c.Player, c.B, k, true),
                });
            }
        }

        static string Reason(BoonResult r)
        {
            switch (r)
            {
                case BoonResult.Ok: return "";
                case BoonResult.Taken: return "Done";
                case BoonResult.NoPick: return "Buy the next level for another pick";
                case BoonResult.Unfinished: return "Not finished yet";
                default: return "Can't pick that";
            }
        }

        /// <summary>The boon's hover card: what it does at the house's level (and at the top level), its focus, its state.</summary>
        public static CardInfo Card(MatchState s, GameDefs d, int player, Building house, int k, bool taken)
        {
            var info = SupportSystem.BoonInfo(d, k);
            var c = new CardInfo { Title = info.name, Icon = Icon(k) };
            int level = house != null ? TownTech.Level(s, house) : 1;
            int max = d.tech != null ? d.tech.maxLevel : 1;
            int depth = DepthIfTaken(s, d, player, k);
            c.Effects.Add(Effect(d, k, level, depth));
            if (level < max) c.Effects.Add("At house level " + max + ": " + Effect(d, k, max, depth));
            string focus = Focus(d, k);
            if (focus.Length > 0) c.Needs.Add(focus + " boon: each other " + focus.ToLowerInvariant() + " boon taken makes it +" + SupportSystem.Rules(d).focusDepthPercent + "%");
            if (taken)
            {
                if (SupportSystem.BoonLevel(s, d, player, k) <= 0) c.Blocked = "Off: the house needs a worker, or this level again";
                else c.Hint = "Taken (picks are permanent)";
            }
            else
            {
                c.Hint = "One pick per house level; picks are permanent";
                var r = SupportSystem.CheckPick(s, d, player, house != null ? house.Id : 0, (Boon)k);
                c.Blocked = r == BoonResult.Ok ? "" : Reason(r);
            }
            return c;
        }

        /// <summary>The boon's focus name ("Healer"), or "".</summary>
        public static string Focus(GameDefs d, int k)
        {
            int def = DefIndex.Building(d, SupportSystem.Ids[k]);
            string tag = def >= 0 ? d.buildings[def].focus : null;
            if (string.IsNullOrEmpty(tag)) return "";
            return char.ToUpperInvariant(tag[0]) + tag.Substring(1);
        }

        // The depth percent the boon would have with the player's current boons (itself counted as taken).
        static int DepthIfTaken(MatchState s, GameDefs d, int player, int k)
        {
            string focus = Focus(d, k);
            int pct = 100;
            if (focus.Length == 0) return pct;
            foreach (int o in SupportSystem.Picks(s, player))
                if (o != k && Focus(d, o) == focus) pct += SupportSystem.Rules(d).focusDepthPercent;
            return pct;
        }

        /// <summary>What boon k does at this level and depth percent, in numbers.</summary>
        public static string Effect(GameDefs d, int k, int level, int depth)
        {
            var r = SupportSystem.Rules(d);
            int P(List<int> list)
            {
                if (list == null || list.Count == 0 || level <= 0) return 0;
                return (int)((long)list[System.Math.Min(level, list.Count) - 1] * depth / 100);
            }
            switch (SupportSystem.Ids[k])
            {
                case SupportSystem.DocsOffice:
                    return "Dead heroes respawn " + P(r.docRespawnSpeedPercent) + "% faster; +" + P(r.docFieldRegenPercentPerMinute) + "% hp a minute in the field";
                case SupportSystem.Chapel:
                    return "Heroes in town regain " + P(r.chapelGritPerMinute) + " grit a minute; +" + P(r.chapelRegenPercent)
                        + "% grit regen everywhere" + (level > 1 ? "; grit pool +" + r.chapelPoolPercentPerLevel * (level - 1) + "%" : "");
                case SupportSystem.TrainingYard:
                    return "Heroes behind the team's best gain " + P(r.trainingBehindXpPerMinute) + " xp a minute, the rest " + P(r.trainingAllXpPerMinute);
                case SupportSystem.Stagecoach:
                    return "Heroes leaving town ride " + P(r.stagecoachSpeedPercent) + "% faster for " + r.stagecoachGallopTicks / 10 + " s";
                case SupportSystem.Telegraph:
                {
                    var list = r.telegraphCooldownPercent;
                    int pct = list != null && list.Count > 0 ? list[System.Math.Min(level, list.Count) - 1] : 100;
                    return "Team calls (Group up, Back off, Thunderbird) at " + pct + "% cooldown; the Thunderbird's timer on the map";
                }
                case SupportSystem.Bank:
                {
                    var caps = r.bankPurseInterestCapGold;
                    int cap = caps != null && caps.Count > 0 ? caps[System.Math.Min(level, caps.Count) - 1] : 0;
                    return "Hero purses earn " + P(r.bankPurseInterestPercent) + "% a minute (up to " + cap + " gold); " + P(r.bankCampPurse) + " gold per camp to heroes in the jungle";
                }
                default: return "";
            }
        }
    }
}
