using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game: the one choice made at a building. A plain tower whose Town Hall is far enough shows its two kinds,
    /// each with its picture, one sentence and its price; once one is taken, a button gives the same kind to the town's
    /// other plain towers. The town board's notice leads here. Its look is in TownBoard.uss.
    /// </summary>
    public sealed class TowerChoice : IHudPart
    {
        public const string BoxName = "tower-choice";
        const int RefreshTicks = 5;
        static readonly string[] Kinds = { "gatlingtower", "sharpshootertower" };

        MatchRunner runner;
        PlacementController placement;
        VisualElement box, two;
        Label caption;
        Button same;
        readonly Button[] picks = new Button[2];
        readonly PriceTag[] prices = new PriceTag[2];
        readonly List<Building> waiting = new List<Building>();
        int shownTick = int.MinValue, shownId;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            placement = Object.FindAnyObjectByType<PlacementController>();
            var old = root.Q(BoxName);
            if (old != null) old.RemoveFromHierarchy();
            box = null;
            var card = root.Q("info-card");
            if (card == null || !Stream.On(runner.Match.State)) return;
            var d = runner.Match.Defs;
            box = HudArt.Box("tower-choice", null, BoxName);
            two = HudArt.Box("tower-choice__two", box);
            for (int i = 0; i < Kinds.Length; i++)
            {
                int def = DefIndex.Building(d, Kinds[i]);
                var b = picks[i] = new Button(() => Take(def, false)) { name = "choose-" + Kinds[i], focusable = false };
                b.ClearClassList();
                b.AddToClassList("tower-choice__pick");
                b.Add(new DrawnIcon(Kinds[i], HudArt.Cream));
                BuildingPictures.Ask(Kinds[i], b);
                var words = HudArt.Box("tower-choice__words", b);
                HudArt.Text(d.buildings[def].name, "tower-choice__name", words);
                HudArt.Text(BuildBoard.About(d, Kinds[i]).does, "tower-choice__text", words);
                words.Add(prices[i] = new PriceTag("tb-price"));
                two.Add(b);
            }
            caption = HudArt.Text("You choose one. It cannot be changed.", "tower-choice__caption", box);
            same = new Button(() => Take(Kind(), true)) { name = "choose-same", text = "The same for my other plain towers", focusable = false };
            same.ClearClassList();
            same.AddToClassList("menu-button"); same.AddToClassList("menu-button--small"); same.AddToClassList("menu-button--primary"); same.AddToClassList("tower-choice__same");
            box.Add(same);
            Show(box, false);
            var rule = card.Q(className: "info-card__rule");
            card.Insert(rule != null ? card.IndexOf(rule) + 1 : 0, box);
            shownTick = int.MinValue;
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (box == null || m == null || placement == null) return;
            var s = m.State; var d = m.Defs;
            int id = placement.SelectedBuildingId;
            if (id == shownId && s.Tick < shownTick + RefreshTicks && s.Tick >= shownTick) return;
            shownId = id; shownTick = s.Tick;
            int me = runner.HumanPlayer;
            var b = Tower();
            bool open = b != null && TownLines.ChoiceOpen(s, d, b);
            int kind = Kind();
            TownLines.OpenChoices(s, d, me, waiting);
            Show(box, open || (kind >= 0 && waiting.Count > 0));
            Show(two, open); Show(caption, open);
            Show(same, !open);
            for (int i = 0; open && i < picks.Length; i++)
            {
                int def = DefIndex.Building(d, Kinds[i]);
                var price = TownTech.UpgradePrice(d, def);
                PanelKit.Runner = runner;
                prices[i].Set(price.Wood, price.Gold);
                var check = TownTech.CheckUpgrade(s, d, me, b.Id, def);
                picks[i].SetEnabled(check == TechResult.Ok && !placement.InputBlocked);
            }
            if (!open && kind >= 0) same.SetEnabled(!placement.InputBlocked && waiting.Exists(x => TownTech.CheckUpgrade(s, d, me, x.Id, kind) == TechResult.Ok));
        }

        // The player's tower that is picked, or null.
        Building Tower()
        {
            var b = TownTech.Find(runner.Match.State, placement.SelectedBuildingId);
            return b != null && b.Owner == runner.HumanPlayer && placement.Group.Count == 0 ? b : null;
        }

        // The kind the picked tower has, or is being given; -1 for a plain one.
        int Kind()
        {
            var b = Tower();
            var d = runner.Match.Defs;
            if (b == null) return -1;
            if (!string.IsNullOrEmpty(d.buildings[b.Def].upgradeOf)) return b.Def;
            var e = TownTech.Entry(runner.Match.State, b.Id);
            return e != null && e.Job == TechJob.Upgrade ? e.JobWhat : -1;
        }

        // Gives this kind to the picked tower, or to every plain one the stock pays for.
        void Take(int kind, bool others)
        {
            var b = Tower();
            if (b == null || kind < 0 || placement.InputBlocked) return;
            int me = runner.HumanPlayer;
            if (!others) runner.Enqueue(new UpgradeTower { Player = me, BuildingId = b.Id, Into = kind });
            else foreach (var x in waiting) runner.Enqueue(new UpgradeTower { Player = me, BuildingId = x.Id, Into = kind });
            shownTick = runner.Match.State.Tick - RefreshTicks + 1;
        }

        static void Show(VisualElement e, bool on) { e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; }
    }
}
