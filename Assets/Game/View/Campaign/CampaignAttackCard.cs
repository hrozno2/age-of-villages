using System;
using UnityEngine;
using UnityEngine.UIElements;
using AgeOfVillages.Sim.Campaign;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Slice 6: attack card. Shows BattleSetup and AttackChance.
    /// "Settle it" calls AutoResolve then Resolve with the result.
    /// "Fight it" is a disabled button labelled "Fight it (not built yet)".
    /// </summary>
    public sealed class CampaignAttackCard : VisualElement
    {
        readonly CampaignGame game;
        readonly Action<BattleResult> onResult;
        readonly Label attackChanceLabel;
        readonly VisualElement territoryLabel;
        int pendingTerritory;
        VisualElement root;

        public CampaignAttackCard(CampaignGame game, Action<BattleResult> onResult)
        {
            this.game = game;
            this.onResult = onResult;
            Build();
        }

        void Build()
        {
            root = this;
            root.AddToClassList("campaign-attack-card");
            root.style.display = DisplayStyle.None;

            var inner = new VisualElement();
            inner.AddToClassList("campaign-attack-card__inner");
            root.Add(inner);

            inner.Add(new Label("BATTLE") { name = "battle-title" });

            territoryLabel = inner.Add(new Label());
            territoryLabel.AddToClassList("fe-heading--small");
            inner.Add(new Label("Attack chance:"));
            attackChanceLabel = MenuUi.Text("", "fe-heading--small", inner);

            var settleBtn = FrontendUi.Button("campaign-settle", "Settle it", OnSettle, false);
            inner.Add(settleBtn);

            var fightBtn = FrontendUi.Button("campaign-fight", "Fight it (not built yet)", () => { }, false);
            fightBtn.SetEnabled(false);
            inner.Add(fightBtn);

            FrontendArt.Skin(root);
        }

        public void ShowFor(int territoryIndex)
        {
            pendingTerritory = territoryIndex;
            var seed = (int)(game.State.Rng & 0x7fffffff);
            var setup = game.MakeBattle(game.Player, territoryIndex, seed, -1, -1);
            var chance = game.AttackChance(setup);

            territoryLabel.text = game.Defs.Territories[territoryIndex].Name;
            attackChanceLabel.text = (chance / 10) + "." + (chance % 10) + "%";

            root.style.display = DisplayStyle.Flex;
        }

        void OnSettle()
        {
            MenuSounds.Press();
            root.style.display = DisplayStyle.None;

            var seed = (int)(game.State.Rng & 0x7fffffff);
            var setup = game.MakeBattle(game.Player, pendingTerritory, seed, -1, -1);
            var result = game.AutoResolve(setup);
            game.Resolve(result);
            onResult(result);
        }
    }
}
