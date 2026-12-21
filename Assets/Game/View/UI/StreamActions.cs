using System.Collections.Generic;
using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's buttons on a soldier building's card (see <see cref="Stream"/>): which trail it sends to, and the
    /// whole town down that trail for a while.
    /// </summary>
    public static class StreamActions
    {
        static readonly string[] Icons = { "up", "even", "down" };

        public static string LaneName(int lane) { return lane >= 0 && lane < PlayHints.LaneNames.Length ? PlayHints.LaneNames[lane] : "Trail " + (lane + 1); }

        public static void Source(ActionContext c, List<BuildingAction> into)
        {
            if (!Stream.On(c.S)) return;
            Upgrades(c, into);
            if (Stream.LaneOf(c.S, c.B.Id) < 0) return;
            var r = c.D.houseRules.stream;
            for (int l = 0; l < Lanes.Count(c.S.Map); l++)
            {
                int lane = l;
                into.Add(new BuildingAction
                {
                    Name = "send-lane-" + lane, Icon = Icons[lane % Icons.Length], Group = "Sends soldiers down", What = LaneName(lane),
                    Title = () => "Send this building's soldiers down the " + LaneName(lane),
                    Cost = () => Stream.LaneOf(c.S, c.B.Id) == lane ? "on" : LaneName(lane).Split(' ')[0],
                    Blocked = () => Stream.LaneOf(c.S, c.B.Id) == lane ? "Done" : "",
                    Run = () => c.Send(new SetBuildingLane { Player = c.Player, BuildingId = c.B.Id, Lane = lane }),
                });
            }
            int every = Lanes.Count(c.S.Map);
            into.Add(new BuildingAction
            {
                Name = "send-split", Icon = "set", Group = "Sends soldiers down", What = "all trails",
                Title = () => "Split this building's soldiers over all trails, one after the other",
                Cost = () => Stream.LaneOf(c.S, c.B.Id) == every ? "on" : "Split",
                Blocked = () => Stream.LaneOf(c.S, c.B.Id) == every ? "Done" : "",
                Run = () => c.Send(new SetBuildingLane { Player = c.Player, BuildingId = c.B.Id, Lane = every }),
            });
            into.Add(new BuildingAction
            {
                Name = "send-all", Icon = "bugle", What = "everything onto one trail",
                Title = () => "Everything onto the " + LaneName(Target(c)) + ": for " + r.allTicks / 10 + " s every new soldier of the town goes there, none to the other trails",
                Cost = () => Wait(c) > 0 ? (Wait(c) + 9) / 10 + " s" : "All here",
                Blocked = () => Wait(c) > 0 ? "Again in " + (Wait(c) + 9) / 10 + " s" : "",
                Progress = () => c.S.HouseRules.AllTicks[c.Player] > 0 ? 1f - c.S.HouseRules.AllTicks[c.Player] / (float)r.allTicks : -1f,
                Run = () => c.Send(new SendAll { Player = c.Player, Lane = Target(c) }),
            });
        }

        // The building's soldier upgrades not yet done, each after the one before it.
        static void Upgrades(ActionContext c, List<BuildingAction> into)
        {
            var list = c.D.houseRules.stream.upgrades;
            if (list == null || c.B.Owner != c.Player) return;
            for (int i = 0; i < list.Count; i++)
            {
                var u = list[i];
                if (u.building != c.Def.id || StreamUpgrades.Done(c.S, c.Player, i)) continue;
                int before = string.IsNullOrEmpty(u.after) ? -1 : list.FindIndex(x => x.id == u.after);
                if (before >= 0 && !StreamUpgrades.Done(c.S, c.Player, before)) continue;
                int k = i;
                into.Add(new BuildingAction
                {
                    Name = "upgrade-" + u.id, Icon = u.stat == "hp" ? "stat-armor" : "stat-damage", Group = "Upgrades", What = u.name,
                    Title = () => u.name + ": " + u.text + " - " + u.costWood + " wood, " + u.costGold + " gold",
                    Cost = () => u.costWood + "w " + u.costGold + "g",
                    Blocked = () => Why(StreamUpgrades.Check(c.S, c.D, c.Player, c.B.Id, k), u),
                    Progress = () => { var j = StreamUpgrades.Job(c.S, c.B.Id); return j != null && j.Upgrade == k ? 1f - j.Ticks / (float)u.ticks : -1f; },
                    Price = () => new TechPrice { Wood = u.costWood, Gold = u.costGold },
                    Run = () => c.Send(new BuyUpgrade { Player = c.Player, BuildingId = c.B.Id, Upgrade = k }),
                    Card = () => { var card = new CardInfo { Title = u.name, Icon = u.stat == "hp" ? "stat-armor" : "stat-damage", Wood = u.costWood, Gold = u.costGold, Ticks = u.ticks }; card.Effects.Add(u.text); if (u.needsLevel > 1) card.Needs.Add("Building level " + u.needsLevel); card.Blocked = Why(StreamUpgrades.Check(c.S, c.D, c.Player, c.B.Id, k), u); return card; },
                });
            }
        }

        static string Why(UpgradeResult r, StreamUpgrade u)
        {
            switch (r)
            {
                case UpgradeResult.Ok: return "";
                case UpgradeResult.Busy: return "Another upgrade is under way here";
                case UpgradeResult.Done: return "Under way";
                case UpgradeResult.NeedsLevel: return "Needs building level " + u.needsLevel;
                case UpgradeResult.NeedsEarlier: return "Needs the one before it";
                case UpgradeResult.Unfinished: return "Not finished yet";
                case UpgradeResult.CannotAfford: return "Not enough wood or gold";
                default: return "Not here";
            }
        }

        // The trail "everything here" means: this building's own, or the weakest one for a building that splits.
        static int Target(ActionContext c) { int l = Stream.LaneOf(c.S, c.B.Id); return l < Lanes.Count(c.S.Map) ? l : System.Math.Max(0, Stream.WeakTrail(c.S, c.D, c.Player)); }

        static int Wait(ActionContext c) { return c.S.HouseRules.AllWait[c.Player]; }
    }
}
