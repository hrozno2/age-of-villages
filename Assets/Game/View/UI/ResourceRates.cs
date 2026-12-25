using AgeOfVillages.Sim;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The "+N/min" under each stock in the resource bar (Hud.uxml "food-rate", "wood-rate", "gold-rate"): the passive
    /// rate from <see cref="EconomySystem.RatePerMinute"/> (production and capture-point gold, less food eaten and wood
    /// burnt), so buying a building or a recruit never shows as a dip. Re-read once per tick.
    /// </summary>
    public sealed class ResourceRates
    {
        static readonly string[] Resources = { "Food", "Wood", "Gold", "Stone" };

        readonly Label[] labels;
        readonly int[] shown = new int[4];
        int shownTick = -1;

        public ResourceRates(Label food, Label wood, Label gold, Label stone)
        {
            labels = new[] { food, wood, gold, stone };
            for (int r = 0; r < 4; r++)
            {
                labels[r].RemoveFromClassList("hidden");
                shown[r] = int.MinValue;
            }
        }

        /// <summary>The rate shown for "Food", "Wood", "Gold" or "Stone", in whole units a minute.</summary>
        public int Shown(string resource)
        {
            int r = System.Array.IndexOf(Resources, resource);
            return r >= 0 ? shown[r] : 0;
        }

        public void Update(Match m, int player)
        {
            if (m.State.Tick == shownTick) return;
            shownTick = m.State.Tick;
            for (int r = 0; r < 4; r++)
            {
                int rate = (int)(EconomySystem.RatePerMinute(m.State, m.Defs, player, Resources[r]) / 1000);
                if (rate == shown[r]) continue;
                labels[r].text = rate > 0 ? "+" + rate + "/min" : rate < 0 ? "−" + (-rate) + "/min" : "±0/min";
                labels[r].EnableInClassList("negative", rate < 0);
                shown[r] = rate;
            }
        }
    }
}
