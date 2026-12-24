using AgeOfVillages.Sim;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// "free N" beside workers / people / housing: people neither enlisted nor assigned, in the warning colour at 0
    /// while one of the town's finished buildings is short. People who come back do not go to buildings set by hand,
    /// so while one of those is short and someone is free, a note under the bar asks the player to place them.
    /// </summary>
    public sealed class FreeWorkersReadout
    {
        readonly Label value, note;
        int shownFree = -1, shownNote = -1;
        bool shownBad;

        public FreeWorkersReadout(Label value, Label note)
        {
            this.value = value;
            this.note = note;
        }

        public void Update(Match m, int player)
        {
            var s = m.State;
            int free = EconomySystem.FreeWorkers(s, m.Defs, player);
            bool anyShort = false, handSetShort = false;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                int max = m.Defs.buildings[b.Def].workers;
                if (b.Owner != player || !b.Complete || max <= 0 || b.Workers >= max) continue;
                anyShort = true;
                if (b.HandSet) handSetShort = true;
            }
            bool bad = free == 0 && anyShort;
            if (free != shownFree || bad != shownBad)
            {
                value.text = "free " + free;
                value.EnableInClassList("bad", bad);
                shownFree = free;
                shownBad = bad;
            }
            int waiting = free > 0 && handSetShort ? free : 0;
            if (waiting == shownNote) return;
            note.EnableInClassList("hidden", waiting == 0);
            note.text = waiting + (waiting == 1 ? " free worker" : " free workers") + (AgeOfVillages.Sim.Stream.On(s) ? " - select a building and mark it Priority" : " - select a building and press +");
            shownNote = waiting;
        }
    }
}
