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
            Train(c, into);
            Fire(c, into);
            if (Stream.LaneOf(c.S, c.B.Id) < 0) return;
            var r = c.D.houseRules.stream;
            for (int l = 0; l < Lanes.Count(c.S.Map); l++)
            {
                int lane = l;
                into.Add(new BuildingAction
                {
                    Name = "send-lane-" + lane, Icon = Icons[lane % Icons.Length], Group = "Sends soldiers down", What = LaneName(lane),
                    Title = () => "Send this building's soldiers down the " + LaneName(lane),
                    Cost = () => LaneName(lane).Split(' ')[0],
                    Blocked = () => lane == BattleTwists.HeroTrail(c.S) ? "Heroes only" : Stream.LaneOf(c.S, c.B.Id) == lane ? "Done" : "",
                    Run = () => c.Send(new SetBuildingLane { Player = c.Player, BuildingId = c.B.Id, Lane = lane }),
                });
            }
            int every = Lanes.Count(c.S.Map);
            into.Add(new BuildingAction
            {
                Name = "send-split", Icon = "set", Group = "Sends soldiers down", What = "all trails",
                Title = () => "Share this building's soldiers over all trails, one after the other",
                Cost = () => StreamControls.TrailWord(every, every),
                Blocked = () => Stream.LaneOf(c.S, c.B.Id) == every ? "Done" : "",
                Run = () => c.Send(new SetBuildingLane { Player = c.Player, BuildingId = c.B.Id, Lane = every }),
            });
            into.Add(new BuildingAction
            {
                Name = "send-all", Icon = "bugle", What = "everything onto one trail",
                Title = () => "Everything onto the " + LaneName(Target(c)) + ": for " + r.allTicks / 10 + " s every new soldier of the town goes there, none to the other trails",
                Cost = () => Wait(c) > 0 ? (Wait(c) + 9) / 10 + " s" : "All here",
                Blocked = () => Target(c) == BattleTwists.HeroTrail(c.S) ? "Heroes only" : Wait(c) > 0 ? "Again in " + (Wait(c) + 9) / 10 + " s" : "",
                Progress = () => c.S.HouseRules.AllTicks[c.Player] > 0 ? 1f - c.S.HouseRules.AllTicks[c.Player] / (float)r.allTicks : -1f,
                Run = () => c.Send(new SendAll { Player = c.Player, Lane = Target(c) }),
            });
        }

        // The Campfire of a frozen battle: lit or out.
        static void Fire(ActionContext c, List<BuildingAction> into)
        {
            if (!BattleFrost.On(c.S) || !BattleFrost.IsFire(c.D, c.B.Def) || c.B.Owner != c.Player) return;
            int wood = BattleTwists.Rules(c.D).fireWoodPerMinute;
            into.Add(new BuildingAction
            {
                Name = "campfire", Icon = "campfire", What = "the campfire",
                Title = () => !BattleFrost.Lit(c.S, c.B.Id) ? "Light the fire: it burns " + wood + " wood a minute"
                    : c.S.Mission.Twist.Burning.Contains(c.B.Id) ? "Put the fire out: it burns " + wood + " wood a minute" : "The fire is out: there is too little wood left",
                Cost = () => BattleFrost.Lit(c.S, c.B.Id) ? "Put out" : "Light",
                Blocked = () => "",
                Run = () => c.Send(new SetFire { Player = c.Player, BuildingId = c.B.Id, On = !BattleFrost.Lit(c.S, c.B.Id) }),
            });
        }

        // The Railroad Station: which trail the next train goes down, and when it comes.
        static void Train(ActionContext c, List<BuildingAction> into)
        {
            var places = c.D.houseRules.stream.places;
            if (places == null || c.Def.id != places.station || c.B.Owner != c.Player) return;
            for (int l = -1; l < Lanes.Count(c.S.Map); l++)
            {
                int lane = l;
                int every = BuildBoard.TrainTicks(c.S, c.D, c.Player, places.trainEveryTicks);
                string name = lane < 0 ? "Weakest trail" : LaneName(lane);
                into.Add(new BuildingAction
                {
                    Name = "train-lane-" + lane, Icon = lane < 0 ? "set" : Icons[lane % Icons.Length], Group = "The train goes down", What = name,
                    Title = () => (lane < 0 ? "The train takes the weakest enemy trail" : "The train goes down the " + name) + ": " + places.trainSoldiers + " soldiers every " + HudArt.Clock(HudArt.Seconds(every)) + ", next in " + HudArt.Clock(HudArt.Seconds(c.S.HouseRules.TrainWait[c.Player])),
                    Cost = () => lane < 0 ? "Weakest" : name.Split(' ')[0],
                    Blocked = () => lane >= 0 && lane == BattleTwists.HeroTrail(c.S) ? "Heroes only" : c.S.HouseRules.TrainLane[c.Player] == lane ? "Done" : "",
                    Progress = () => lane == c.S.HouseRules.TrainLane[c.Player] && c.S.HouseRules.TrainWait[c.Player] > 0 ? 1f - c.S.HouseRules.TrainWait[c.Player] / (float)every : -1f,
                    Run = () => c.Send(new SetTrainLane { Player = c.Player, Lane = lane }),
                });
            }
        }

        // The trail "everything here" means: this building's own, or the weakest one for a building that splits.
        static int Target(ActionContext c) { int l = Stream.LaneOf(c.S, c.B.Id); return l < Lanes.Count(c.S.Map) ? l : System.Math.Max(0, Stream.WeakTrail(c.S, c.D, c.Player)); }

        static int Wait(ActionContext c) { return c.S.HouseRules.AllWait[c.Player]; }
    }
}
