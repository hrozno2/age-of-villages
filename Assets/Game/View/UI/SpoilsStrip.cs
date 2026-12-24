using System.Text;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's part of the Hero Shop: the legendary item and the buffs there are ingredients for, each with a
    /// button for every hero, and what is brewing; hidden while there is nothing (see StreamSpoils).
    /// </summary>
    public sealed class SpoilsStrip
    {
        readonly MatchRunner runner;
        readonly VisualElement box;
        string shown;

        public SpoilsStrip(VisualElement into, MatchRunner matchRunner)
        {
            runner = matchRunner;
            box = HudArt.Box("pn-well", into, "shop-spoils");
            box.style.flexShrink = 0;
            box.style.paddingLeft = box.style.paddingRight = 8; box.style.paddingTop = box.style.paddingBottom = 6;
        }

        public void Refresh(MatchState s, GameDefs d, int player)
        {
            var r = d.houseRules.stream;
            var side = s.HouseRules.Spoils[player];
            var key = new StringBuilder();
            key.Append(side.LegendWon).Append(side.LegendFor).Append(side.LegendHero).Append(side.Brew).Append('|');
            foreach (int n in side.Stock) key.Append(n).Append(',');
            for (int h = 0; h < s.TeamSize; h++)
            {
                key.Append((char)StreamSpoils.CheckLegend(s, d, player, h)); // a char, as a number makes a string each
                for (int b = 0; b < r.brews.Count; b++) key.Append((char)StreamSpoils.CheckBrew(s, d, player, b, h));
            }
            string now = key.ToString();
            if (now == shown) return;
            shown = now;
            box.Clear();
            if (side.LegendWon && NoneOldEnough(s, d, player)) Line(r.legend.name + ": " + r.legend.text + ". A hero of level " + r.legend.heroLevel + " can wear it.");
            else if (side.LegendWon) Row(s, d, player, r.legend.name + ": " + r.legend.text, -1);
            else if (side.LegendFor >= 0) Line(r.legend.name + " is being made for " + Name(s, d, player, side.LegendFor));
            else if (side.LegendHero >= 0) Line(Name(s, d, player, side.LegendHero) + " wears " + r.legend.name);
            if (side.Brew >= 0) Line(r.brews[side.Brew].name + " is brewing for " + Name(s, d, player, side.BrewFor));
            for (int b = r.brews.Count - 1; b >= 0; b--)
                if (side.Stock[b] > 0) Row(s, d, player, r.brews[b].name + " (" + side.Stock[b] + "): " + r.brews[b].text, b);
            box.EnableInClassList("hidden", box.childCount == 0);
        }

        void Line(string words)
        {
            var l = new Label(words) { pickingMode = PickingMode.Ignore };
            l.style.color = HudArt.Cream; l.style.fontSize = 14; l.style.whiteSpace = WhiteSpace.Normal;
            box.Add(l);
        }

        // One prize and a button for each hero; brew -1 is the legendary item.
        void Row(MatchState s, GameDefs d, int player, string words, int brew)
        {
            Line(words + (ShopSystem.Shut(s, d, player) ? ". " + ShopPanel.Reason(ShopResult.Shut, s, d, player, null) + "." : ""));
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row; row.style.flexWrap = Wrap.Wrap; row.style.marginBottom = 4;
            for (int h = 0; h < s.TeamSize; h++)
            {
                int slot = h;
                var result = brew < 0 ? StreamSpoils.CheckLegend(s, d, player, slot) : StreamSpoils.CheckBrew(s, d, player, brew, slot);
                var b = new Button(() => runner.Enqueue(brew < 0 ? (Command)new ForgeLegend { Player = player, Hero = slot } : new BrewBuff { Player = player, Brew = brew, Hero = slot }))
                    { name = (brew < 0 ? "legend-" : "brew-" + brew + "-") + slot, focusable = false };
                b.ClearClassList();
                b.AddToClassList("trade-button");
                b.style.marginRight = 4; b.style.marginTop = 3;
                var l = new Label(Name(s, d, player, slot) + (result == SpoilResult.HasBuff ? " (has one)" : result == SpoilResult.HeroTooYoung ? " (level " + d.houseRules.stream.legend.heroLevel + ")" : "")) { pickingMode = PickingMode.Ignore };
                l.AddToClassList("trade-button__text");
                b.Add(l);
                b.SetEnabled(result == SpoilResult.Ok);
                row.Add(b);
            }
            box.Add(row);
        }

        // Whether no hero is old enough for the legendary item yet: then one line says so, not a row of grey buttons.
        static bool NoneOldEnough(MatchState s, GameDefs d, int player)
        {
            for (int h = 0; h < s.TeamSize; h++) if (StreamSpoils.CheckLegend(s, d, player, h) != SpoilResult.HeroTooYoung) return false;
            return true;
        }

        static string Name(MatchState s, GameDefs d, int player, int slot) { return d.heroes[Teams.At(s, player, slot).Def].name.Replace("The ", ""); }
    }
}
