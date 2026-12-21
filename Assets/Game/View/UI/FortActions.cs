using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The defence actions in the building panel: at the town hall the Town Wall (buy, then each level), its repair and
    /// the hauler escorts; on a camp or Depot, Fortify. The Defence tab of the build bar offers the same four.
    /// </summary>
    public static class FortActions
    {
        public static void Source(ActionContext c, List<BuildingAction> into)
        {
            var d = c.D;
            if (d.fort == null || !FortSystem.Active(c.S, d) || FortSystem.Side(c.S, c.Player) == null) return;
            if (c.Def.id == Sim.Placement.TownHallId) { Wall(c, into); Repair(c, into); Escorts(c, into); }
            // Wall-edge round: any part of the Town Wall stands for the whole wall: its one set of upgrades and its repair.
            else if (FortSystem.IsTownWallSection(c.S, d, c.B)) { if (c.B.Owner == c.Player) { Wall(c, into); Repair(c, into); } }
            else if (FortSystem.CheckFortify(c.S, d, c.Player, c.B.Id) != FortResult.NotACamp) Fortify(c, into);
        }

        // The level the wall button would buy next (1-based), or 0 when the wall is at its best.
        static int Next(ActionContext c)
        {
            var f = FortSystem.Side(c.S, c.Player);
            int level = f.Pending != 0 ? f.Pending : f.Level + 1;
            return level > FortSystem.MaxLevel(c.D) ? 0 : level;
        }

        static void Wall(ActionContext c, List<BuildingAction> into)
        {
            var d = c.D;
            into.Add(new BuildingAction
            {
                Name = "buy-town-wall", Icon = "wall", What = "the Town Wall",
                Title = () =>
                {
                    int n = Next(c);
                    if (n == 0) return "Town Wall: " + d.fort.wallLevels[FortSystem.MaxLevel(d) - 1].name + " (top)";
                    return (n == 1 ? "Buy the Town Wall: " : "Upgrade to ") + d.fort.wallLevels[n - 1].name + " — " + BuyPanel.Price(FortSystem.LevelPrice(d, n));
                },
                Cost = () => BuildingActions.Short(FortSystem.LevelPrice(d, Mathf.Max(1, Next(c))), Next(c) == 0),
                Price = () => FortSystem.LevelPrice(d, Mathf.Max(1, Next(c))),
                Blocked = () => Reason(c, WallCheck(c), FortSystem.LevelPrice(d, Mathf.Max(1, Next(c))), Mathf.Max(1, Next(c))),
                Progress = () =>
                {
                    var f = FortSystem.Side(c.S, c.Player);
                    if (f.Pending == 0) return -1f;
                    int total = d.fort.wallLevels[f.Pending - 1].ticks;
                    return total <= 0 ? -1f : Mathf.Clamp01(1f - f.JobTicks / (float)total);
                },
                Run = () => c.Send(FortSystem.WallLevel(c.S, c.Player) == 0 ? (Command)new BuyTownWall { Player = c.Player } : new UpgradeTownWall { Player = c.Player }),
                Card = () =>
                {
                    int n = Next(c);
                    var card = new CardInfo { Title = "Town Wall", Icon = "wall" };
                    card.Effects.Add(EdgeLine(c));
                    for (int i = 0; i < d.fort.wallLevels.Count; i++)
                        card.Effects.Add((i + 1 == n ? "Next: " : i + 1 < n || n == 0 ? "Have: " : "Later: ") + d.fort.wallLevels[i].name + " — " + d.fort.wallLevels[i].text);
                    if (n > 0)
                    {
                        var p = FortSystem.LevelPrice(d, n);
                        card.Wood = p.Wood; card.Gold = p.Gold; card.Ticks = d.fort.wallLevels[n - 1].ticks;
                        if (d.fort.wallLevels[n - 1].hallTier > 1) card.Needs.Add("Hall tier " + d.fort.wallLevels[n - 1].hallTier);
                    }
                    card.Blocked = Reason(c, WallCheck(c), FortSystem.LevelPrice(d, Mathf.Max(1, n)), Mathf.Max(1, n));
                    return card;
                },
            });
        }

        /// <summary>Wall-edge round: where the wall stands, for its card (the hover also shows the line on the map).</summary>
        public static string EdgeLine(ActionContext c)
        {
            var f = FortSystem.Side(c.S, c.Player);
            int sections = f != null && f.Level > 0 ? f.Ring.Count : BotWalls.TownWallOutline(c.S, c.D, c.Player).Count;
            return "Runs along the town's outer edge, one wall of " + sections + " sections with gates on the lanes and the roads out";
        }

        static FortResult WallCheck(ActionContext c)
        {
            return FortSystem.WallLevel(c.S, c.Player) == 0 ? FortSystem.CheckBuy(c.S, c.D, c.Player) : FortSystem.CheckUpgrade(c.S, c.D, c.Player);
        }

        static void Repair(ActionContext c, List<BuildingAction> into)
        {
            var d = c.D;
            into.Add(new BuildingAction
            {
                Name = "repair-town-wall", Icon = "repair", What = "the wall repair",
                Title = () => "Repair the Town Wall — " + BuyPanel.Price(FortSystem.RepairPrice(c.S, d, c.Player)),
                Cost = () => { var r = FortSystem.CheckRepair(c.S, d, c.Player); return r == FortResult.Ok || r == FortResult.CannotAfford ? BuildingActions.Short(FortSystem.RepairPrice(c.S, d, c.Player), false) : "-"; },
                Price = () => FortSystem.RepairPrice(c.S, d, c.Player),
                Blocked = () => Reason(c, FortSystem.CheckRepair(c.S, d, c.Player), FortSystem.RepairPrice(c.S, d, c.Player), 1),
                Progress = () => -1f,
                Run = () => c.Send(new RepairTownWall { Player = c.Player }),
                Card = () =>
                {
                    var p = FortSystem.RepairPrice(c.S, d, c.Player);
                    var card = new CardInfo { Title = "Repair the Town Wall", Icon = "repair", Wood = p.Wood, Gold = p.Gold };
                    card.Effects.Add("Heals every section and rebuilds the fallen ones");
                    card.Effects.Add("Costs " + d.fort.repairPercent + "% of what is missing");
                    card.Blocked = Reason(c, FortSystem.CheckRepair(c.S, d, c.Player), p, 1);
                    return card;
                },
            });
        }

        // Pace: why the town's act does not take escorts yet, or null.
        static string EscortHeld(ActionContext c) { string why = PaceHud.Why(c.S, c.D, new SetHaulerEscort { Player = c.Player, On = !FortSystem.Side(c.S, c.Player).Escorts }); return why.Length > 0 ? why : null; }

        static void Escorts(ActionContext c, List<BuildingAction> into)
        {
            var d = c.D;
            into.Add(new BuildingAction
            {
                Name = "hauler-escorts", Icon = "escort", What = "the escorts",
                Title = () => FortSystem.Side(c.S, c.Player).Escorts ? "Escorts are on — click to send them home" : "Escorts for the haulers — " + d.fort.escortGoldPerMinute + " gold a minute",
                Cost = () => FortSystem.Side(c.S, c.Player).Escorts ? "on" : d.fort.escortGoldPerMinute + "g/min",
                Blocked = () => EscortHeld(c) ?? (FortSystem.Side(c.S, c.Player).Escorts ? "" : Reason(c, FortSystem.CheckEscort(c.S, d, c.Player, true), new TechPrice(), 1)),
                Progress = () => -1f,
                Run = () => c.Send(new SetHaulerEscort { Player = c.Player, On = !FortSystem.Side(c.S, c.Player).Escorts }),
                Card = () =>
                {
                    var card = new CardInfo { Title = "Hauler escorts", Icon = "escort", CostNote = d.fort.escortGoldPerMinute + " gold a minute while on" };
                    card.Effects.Add("A deputy rides with your haulers and shoots raiders");
                    card.Effects.Add("Raided haulers are back on the road sooner");
                    card.Needs.Add("A Sheriff's Office");
                    card.Blocked = EscortHeld(c) ?? (FortSystem.Side(c.S, c.Player).Escorts ? "" : Reason(c, FortSystem.CheckEscort(c.S, d, c.Player, true), new TechPrice(), 1));
                    return card;
                },
            });
        }

        static void Fortify(ActionContext c, List<BuildingAction> into)
        {
            var d = c.D;
            var price = new TechPrice { Wood = d.fort.fortifyCostWood, Gold = d.fort.fortifyCostGold };
            into.Add(new BuildingAction
            {
                Name = "fortify", Icon = "fortify", What = "fortifying this camp",
                Title = () => FortSystem.IsFortified(c.S, c.B.Id) ? "Fortified" : "Fortify — " + BuyPanel.Price(price),
                Cost = () => FortSystem.IsFortified(c.S, c.B.Id) ? "done" : BuildingActions.Short(price, false),
                Price = () => price,
                Blocked = () => Reason(c, FortSystem.CheckFortify(c.S, d, c.Player, c.B.Id), price, 1),
                Progress = () => -1f,
                Run = () => c.Send(new FortifyBuilding { Player = c.Player, BuildingId = c.B.Id }),
                Card = () =>
                {
                    var card = new CardInfo { Title = "Fortify", Icon = "fortify", Wood = price.Wood, Gold = price.Gold };
                    card.Effects.Add("+" + d.fort.fortifyHpPercent + "% health for this building");
                    card.Effects.Add("A guard post beside it that shoots raiders");
                    card.Blocked = Reason(c, FortSystem.CheckFortify(c.S, d, c.Player, c.B.Id), price, 1);
                    return card;
                },
            });
        }

        /// <summary>Why a defence action cannot be done now, in the player's words; "" when it can.</summary>
        public static string Reason(ActionContext c, FortResult r, TechPrice price, int level)
        {
            switch (r)
            {
                case FortResult.Ok: return "";
                case FortResult.CannotAfford:
                {
                    var p = c.S.Players[c.Player];
                    int w = price.Wood - p.Wood / 1000, g = price.Gold - p.Gold / 1000;
                    if (w > 0 && g > 0) return "Needs " + w + " more wood and " + g + " more gold";
                    return w > 0 ? "Needs " + w + " more wood" : "Needs " + g + " more gold";
                }
                case FortResult.NeedsTier: return "Needs hall tier " + c.D.fort.wallLevels[Mathf.Clamp(level, 1, c.D.fort.wallLevels.Count) - 1].hallTier;
                case FortResult.Busy: return "The wall is being built";
                case FortResult.MaxLevel: return "The Town Wall is at its best";
                case FortResult.HasWall: return "You already have the Town Wall";
                case FortResult.NoWall: return "Buy the Town Wall first";
                case FortResult.NothingToRepair: return "Nothing to repair";
                case FortResult.Fortified: return "Already fortified";
                case FortResult.NoRoom: return "No room for a guard post beside it";
                case FortResult.NeedsBuilding: return "Needs a Sheriff's Office";
                case FortResult.NotACamp: return "Only camps and Depots can be fortified";
                default: return "Not available";
            }
        }
    }
}
