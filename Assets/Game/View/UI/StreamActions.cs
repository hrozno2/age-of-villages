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
            if (c.Def.id == ShopSystem.ShopId) Spoils(c, into);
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

        // At the shop: a buff for one hero out of each ingredient in stock, and the legendary item once it is won.
        static void Spoils(ActionContext c, List<BuildingAction> into)
        {
            var r = c.D.houseRules.stream;
            var side = c.S.HouseRules.Spoils[c.Player];
            if (side.LegendWon)
                for (int h = 0; h < c.S.TeamSize; h++)
                {
                    int slot = h;
                    into.Add(new BuildingAction
                    {
                        Name = "legend-" + slot, Icon = "boon", Group = r.legend.name + ": who wears it?", What = r.legend.name,
                        Title = () => r.legend.name + " for " + HeroName(c, slot) + ": " + r.legend.text,
                        Cost = () => HeroName(c, slot),
                        Blocked = () => Why(StreamSpoils.CheckLegend(c.S, c.D, c.Player, slot), r),
                        Run = () => c.Send(new ForgeLegend { Player = c.Player, Hero = slot }),
                    });
                }
            for (int i = r.brews.Count - 1; i >= 0; i--)
            {
                if (side.Stock[i] < 1) continue;
                int brew = i;
                for (int h = 0; h < c.S.TeamSize; h++)
                {
                    int slot = h;
                    into.Add(new BuildingAction
                    {
                        Name = "brew-" + brew + "-" + slot, Icon = "apothecary", Group = r.brews[brew].name + " (" + side.Stock[brew] + "): for whom?", What = r.brews[brew].name,
                        Title = () => r.brews[brew].name + " for " + HeroName(c, slot) + ": " + r.brews[brew].text,
                        Cost = () => HeroName(c, slot),
                        Blocked = () => Why(StreamSpoils.CheckBrew(c.S, c.D, c.Player, brew, slot), r),
                        Run = () => c.Send(new BrewBuff { Player = c.Player, Brew = brew, Hero = slot }),
                    });
                }
                break; // the best one first: one row at a time
            }
        }

        static string HeroName(ActionContext c, int slot) { return c.D.heroes[Teams.At(c.S, c.Player, slot).Def].name.Replace("The ", ""); }

        static string Why(SpoilResult r, StreamRules rules)
        {
            switch (r)
            {
                case SpoilResult.Ok: return "";
                case SpoilResult.Busy: return "Another buff is brewing";
                case SpoilResult.HasBuff: return "Has a buff already";
                case SpoilResult.HeroTooYoung: return "From level " + rules.legend.heroLevel;
                case SpoilResult.NoShop: return "The Hero Shop has to stand";
                default: return "Not now";
            }
        }

        // The trail "everything here" means: this building's own, or the weakest one for a building that splits.
        static int Target(ActionContext c) { int l = Stream.LaneOf(c.S, c.B.Id); return l < Lanes.Count(c.S.Map) ? l : System.Math.Max(0, Stream.WeakTrail(c.S, c.D, c.Player)); }

        static int Wait(ActionContext c) { return c.S.HouseRules.AllWait[c.Player]; }
    }
}
