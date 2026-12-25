using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// What moves at the stocks. The number itself is always the stock and flashes on a change of at least
    /// <see cref="JumpAt"/> at once. Its gain a minute stands on its hover card, with what the stock is for; under it,
    /// in red, only while the stock falls. A gift of gold shows under it too, with its reason, for a few seconds.
    /// </summary>
    public sealed class ResourceTicker : IHudPart
    {
        public const int JumpAt = 10;
        const int GiftSeconds = 4, SameMoment = 3;
        static readonly string[] Resources = { "Food", "Wood", "Gold" };
        static readonly string[] For = { "Feeds people. Surplus pays for things.", "Pays for buildings and their levels.", "Pays for buildings, upgrades and gear." };

        static ResourceTicker Current; // the card outlives the part that made it
        MatchRunner runner;
        HudController hudc;
        readonly Label[] values = new Label[3], incomes = new Label[3];
        readonly int[] lastStock = new int[3], shownIncome = new int[3];
        Label gift;
        string reason;
        int shownTick = int.MinValue, beaten, towers, gained, gainedTick, reasonTick;
        Match boundTo;
        readonly GoldTakers takers = new GoldTakers();

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            Current = this;
            hudc = Object.FindAnyObjectByType<HudController>();
            for (int i = 0; i < 3; i++)
            {
                string word = Resources[i].ToLowerInvariant();
                var old = root.Q(word + "-under");
                if (old != null) old.RemoveFromHierarchy();
                values[i] = root.Q<Label>(word + "-value");
                shownIncome[i] = int.MinValue;
                VisualElement stat = values[i];
                while (!stat.ClassListContains("stat")) stat = stat.parent;
                var under = HudArt.Box("stat__under", stat, word + "-under");
                incomes[i] = HudArt.Text("", "stat__income", under, word + "-income");
                if (i == 2) gift = HudArt.Text("", "stat__gift", under, "gold-gift");
                var max = root.Q("storage-max-" + word);
                if (max != null) under.Add(max); // hangs too: beside the number it pushed the other stocks aside
                if (stat.ClassListContains("carded")) continue; // the stock outlives a new build of the parts
                stat.AddToClassList("carded");
                int k = i;
                HoverCard.Attach(stat, () =>
                {
                    var c = PanelKit.Words(Resources[k], null, HudSkin.Signed(hudc.Rates.Shown(Resources[k])) + " a minute", For[k]);
                    c.IconClass = "icon-i-" + Resources[k].ToLowerInvariant();
                    if (StorageMarks.ShownFull[k]) c.Blocked = StorageMarks.StorageFullLine;
                    if (k != 2) return c;
                    var by = GoldTakers.Now(runner.Match.State, runner.Match.Defs, runner.HumanPlayer);
                    if (by.Count > 0) c.Effects.Add("Takes gold by itself:");
                    c.Effects.AddRange(by);
                    if (Current.takers.Last != null) c.Effects.Add("Paid last: " + Current.takers.Last);
                    return c;
                });
            }
            shownTick = int.MinValue;
            boundTo = null;
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            var ev = MatchEvents.Current;
            if (m == null || ev == null) return;
            var s = m.State;
            if (s.Tick == shownTick) return;
            shownTick = s.Tick;
            var p = s.Players[runner.HumanPlayer];
            bool fresh = boundTo != m;
            boundTo = m;
            for (int i = 0; i < 3; i++)
            {
                int stock = (i == 0 ? p.Food : i == 1 ? p.Wood : p.Gold) / 1000, jump = fresh ? 0 : stock - lastStock[i];
                lastStock[i] = stock;
                if (Mathf.Abs(jump) >= JumpAt && !HudSkin.Still) HudSkin.Pulse(values[i], jump < 0 ? "stat__value--spent" : "stat__value--gained", 420);
                if (i == 2) takers.Look(s, m.Defs, runner.HumanPlayer, -jump, fresh);
                if (i == 2 && jump >= JumpAt) { gained = jump; gainedTick = s.Tick; }
                int rate = hudc.Rates.Shown(Resources[i]); // worked out this tick already
                if (rate == shownIncome[i]) continue;
                shownIncome[i] = rate;
                incomes[i].EnableInClassList("stat__income--falling", rate < 0);
                if (rate < 0) incomes[i].text = HudSkin.Signed(rate) + " a minute";
            }
            // The gold and the news of what it is for may come a tick apart.
            int kills = ev.Kills(runner.HumanPlayer), standing = ev.TowersStanding(Sides.Rival(s, runner.HumanPlayer));
            if (!fresh && kills > beaten) { reason = "for a beaten hero"; reasonTick = s.Tick; }
            else if (!fresh && standing < towers) { reason = "for a fallen tower"; reasonTick = s.Tick; }
            beaten = kills; towers = standing;
            if (reason == null || gained == 0 || Mathf.Abs(gainedTick - reasonTick) > SameMoment) return;
            gift.text = "+" + gained + " " + reason;
            gift.AddToClassList("stat__gift--show");
            gift.schedule.Execute(() => gift.RemoveFromClassList("stat__gift--show")).StartingIn(GiftSeconds * 1000);
            reason = null; gained = 0;
        }
    }
}
