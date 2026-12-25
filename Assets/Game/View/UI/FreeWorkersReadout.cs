using AgeOfVillages.Sim;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// "free N" beside workers / people / housing: people neither enlisted nor assigned, in the warning colour at 0
    /// while one of the town's finished buildings is short.
    /// </summary>
    public sealed class FreeWorkersReadout
    {
        readonly Label value;
        int shownFree = -1;
        bool shownBad;

        public FreeWorkersReadout(Label value) { this.value = value; }

        public void Update(Match m, int player)
        {
            var s = m.State;
            int free = EconomySystem.FreeWorkers(s, m.Defs, player);
            bool anyShort = false;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                int max = m.Defs.buildings[b.Def].workers;
                if (b.Owner != player || !b.Complete || max <= 0 || b.Workers >= max) continue;
                anyShort = true;
            }
            bool bad = free == 0 && anyShort;
            if (free == shownFree && bad == shownBad) return;
            value.text = "free " + free;
            value.EnableInClassList("bad", bad);
            shownFree = free;
            shownBad = bad;
        }
    }
}
