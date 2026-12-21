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
            if (!Stream.On(c.S) || Stream.LaneOf(c.S, c.B.Id) < 0) return;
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
            into.Add(new BuildingAction
            {
                Name = "send-all", Icon = "bugle", What = "everything onto one trail",
                Title = () => "Everything onto the " + LaneName(Stream.LaneOf(c.S, c.B.Id)) + ": for " + r.allTicks / 10 + " s every new soldier of the town goes there, none to the other trails",
                Cost = () => Wait(c) > 0 ? (Wait(c) + 9) / 10 + " s" : "All here",
                Blocked = () => Wait(c) > 0 ? "Again in " + (Wait(c) + 9) / 10 + " s" : "",
                Progress = () => c.S.HouseRules.AllTicks[c.Player] > 0 ? 1f - c.S.HouseRules.AllTicks[c.Player] / (float)r.allTicks : -1f,
                Run = () => c.Send(new SendAll { Player = c.Player, Lane = Stream.LaneOf(c.S, c.B.Id) }),
            });
        }

        static int Wait(ActionContext c) { return c.S.HouseRules.AllWait[c.Player]; }
    }
}
