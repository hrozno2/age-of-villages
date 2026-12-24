using System.Collections.Generic;
using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>The Railroad Station's train, heard with <see cref="StationTrainView"/>: the whistle in the haze, then the
    /// wheels until it stands.</summary>
    public sealed partial class AudioEvents
    {
        const int WhistleAt = 44, RollsAt = 38;

        void StationTrain(MatchState s, GameDefs d, List<AudioEvent> into)
        {
            if (!Stream.On(s)) return;
            for (int p = 0; p < s.Players.Length; p++)
            {
                int wait = s.HouseRules.TrainWait[p];
                if (wait != WhistleAt && wait != RollsAt) continue;
                if (!StationTrainView.StationStands(s, d, p)) continue; // the countdown stands still once the Station has fallen
                var stop = WorldSpace.FromMilli(StreamPlaces.Stop(s, d, p, StreamPlaces.TrainLane(s, d, p)));
                if (FogOfWar.Hides(p, stop)) continue;
                Add(into, wait == WhistleAt ? Sound.TrainWhistle : Sound.TrainRumble, stop, wait == WhistleAt, 3700 + p);
            }
        }
    }
}
