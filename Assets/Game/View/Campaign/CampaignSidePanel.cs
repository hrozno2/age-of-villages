using System;
using UnityEngine;
using UnityEngine.UIElements;
using AgeOfVillages.Sim.Campaign;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Slice 5: side panel. Shows gold, food, turn number, and End turn button.
    /// Refreshes on every End Turn call.
    /// </summary>
    public sealed class CampaignSidePanel : VisualElement
    {
        readonly CampaignGame game;
        readonly Action onEndTurn;
        readonly Label goldLabel, foodLabel, turnLabel;
        VisualElement root;

        public CampaignSidePanel(CampaignGame game, Action onEndTurn)
        {
            this.game = game;
            this.onEndTurn = onEndTurn;
            Build();
        }

        void Build()
        {
            root = this;
            root.AddToClassList("campaign-side-panel");
            root.AddToClassList("fe-campaign__words");

            var inner = new VisualElement();
            inner.AddToClassList("campaign-side-panel__inner");
            root.Add(inner);

            // Title
            inner.Add(new Label("STATUS") { name = "status-title" });

            // Gold
            var goldRow = new VisualElement { name = "gold-row" };
            goldRow.AddToClassList("menu-row");
            goldRow.Add(new Label("Gold"));
            goldLabel = MenuUi.Text("0", "fe-heading--small", goldRow);
            inner.Add(goldRow);

            // Food
            var foodRow = new VisualElement { name = "food-row" };
            foodRow.AddToClassList("menu-row");
            foodRow.Add(new Label("Food"));
            foodLabel = MenuUi.Text("0", "fe-heading--small", foodRow);
            inner.Add(foodRow);

            // Turn
            var turnRow = new VisualElement { name = "turn-row" };
            turnRow.AddToClassList("menu-row");
            turnRow.Add(new Label("Turn"));
            turnLabel = MenuUi.Text("1", "fe-heading--small", turnRow);
            inner.Add(turnRow);

            // End turn button
            var endBtn = FrontendUi.Button("campaign-end-turn", "End turn", OnEndTurn, false);
            inner.Add(endBtn);

            UpdateLabels();
            FrontendArt.Skin(root);
        }

        public void UpdateLabels()
        {
            game.Income(game.Player, out int gold, out int food);
            goldLabel.text = gold.ToString();
            foodLabel.text = food.ToString();
            turnLabel.text = game.State.Turn.ToString();
        }

        void OnEndTurn()
        {
            MenuSounds.Press();
            onEndTurn();
        }
    }
}
