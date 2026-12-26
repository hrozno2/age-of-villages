using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// HUD theme round: the resource bar's motion. Beside each stock its income a minute in the stock's own colour
    /// ("+120", red when it falls), and on a change of at least <see cref="PopAt"/> at once (a trade, a purchase, a
    /// bounty) a "+25" or "−100" in the income's place for a moment while the number flashes gold or red. The stock
    /// labels themselves always show the exact amount (tests and the save check read them). Off on the Low preset
    /// (the income stays, the pops do not).
    /// </summary>
    public sealed class ResourceTicker : IHudPart
    {
        public const int PopAt = 10;
        static readonly string[] Words = { "food", "wood", "gold", "stone" };
        static readonly string[] Resources = { "Food", "Wood", "Gold", "Stone" };

        MatchRunner runner;
        HudController hudc;
        readonly Label[] values = new Label[4], incomes = new Label[4], pops = new Label[4];
        readonly int[] lastStock = new int[4], shownIncome = new int[4];
        int shownTick = int.MinValue;
        Match boundTo;
        VisualElement hud;
        /// <summary>Below this logical width (a 4:3 screen) the income labels hide ("hud--narrow" on #hud).</summary>
        public const float NarrowBelow = 1450f;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            hudc = Object.FindAnyObjectByType<HudController>();
            hud = root.Q("hud") ?? root;
            for (int i = 0; i < 4; i++)
            {
                foreach (var n in new[] { Words[i] + "-income", Words[i] + "-pop" })
                {
                    var old = root.Q(n);
                    if (old != null) old.RemoveFromHierarchy();
                }
                values[i] = root.Q<Label>(Words[i] + "-value");
                incomes[i] = pops[i] = null;
                lastStock[i] = int.MinValue; shownIncome[i] = int.MinValue;
                if (values[i] == null) continue;
                var row = values[i].parent;
                incomes[i] = HudArt.Text("", "stat__income stat__income--" + Words[i], null, Words[i] + "-income");
                row.Insert(row.IndexOf(values[i]) + 1, incomes[i]);
                // The pop takes the income's place for a moment (inside the strip, over nothing).
                pops[i] = HudArt.Text("", "stat__pop", null, Words[i] + "-pop");
                row.Insert(row.IndexOf(incomes[i]) + 1, pops[i]);
            }
            shownTick = int.MinValue;
            boundTo = null;
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            float w = hud.layout.width; // every frame, cheap: a resize applies at once, paused or not
            if (w > 0f && (w < NarrowBelow) != hud.ClassListContains("hud--narrow")) hud.EnableInClassList("hud--narrow", w < NarrowBelow);
            var s = m.State;
            if (s.Tick == shownTick) return;
            shownTick = s.Tick;
            var p = s.Players[runner.HumanPlayer];
            bool fresh = boundTo != m;
            boundTo = m;
            for (int i = 0; i < 4; i++)
            {
                if (values[i] == null) continue;
                int stock = (i == 0 ? p.Food : i == 1 ? p.Wood : i == 2 ? p.Gold : p.Stone) / 1000;
                int was = lastStock[i];
                lastStock[i] = stock;
                if (!fresh && was != int.MinValue && Mathf.Abs(stock - was) >= PopAt && !HudSkin.Still) Pop(i, stock - was, Stream.On(s));
                int rate = hudc.Rates.Shown(Resources[i]); // worked out this tick already
                if (rate == shownIncome[i]) continue;
                shownIncome[i] = rate;
                incomes[i].text = rate == 0 ? "±0" : HudSkin.Signed(rate);
                incomes[i].EnableInClassList("stat__income--falling", rate < 0);
            }
        }

        void Pop(int i, int delta, bool core)
        {
            HudSkin.Pulse(values[i], delta < 0 ? "stat__value--spent" : "stat__value--gained", 420);
            if (core) return; // the small number is what comes in a minute and nothing else (owner, 26 Dec)
            var pop = pops[i];
            var income = incomes[i];
            pop.text = HudSkin.Signed(delta);
            pop.EnableInClassList("stat__pop--down", delta < 0);
            pop.AddToClassList("stat__pop--show");
            income.AddToClassList("stat__income--away");
            pop.schedule.Execute(() => { pop.RemoveFromClassList("stat__pop--show"); income.RemoveFromClassList("stat__income--away"); }).StartingIn(900);
        }
    }
}
