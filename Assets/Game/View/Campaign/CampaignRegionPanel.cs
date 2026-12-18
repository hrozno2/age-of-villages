using System;
using UnityEngine;
using UnityEngine.UIElements;
using AgeOfVillages.Sim.Campaign;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Slice 4: region panel. Shown when a map marker is clicked.
    /// Displays territory name, terrain, owner, gold/food income, fort level, and
    /// Attack/Fortify buttons (disabled with reason from ActionResult when rules refuse).
    /// </summary>
    public sealed class CampaignRegionPanel : VisualElement
    {
        readonly Sim.Campaign.CampaignGame game;
        readonly Label nameLabel, terrainLabel, ownerLabel, goldLabel, foodLabel, fortLabel, priceAttackLabel, priceFortifyLabel;
        readonly Button attackBtn, fortifyBtn;
        readonly Label attackReason, fortifyReason;
        readonly VisualElement attackBtnRow, fortifyBtnRow;
        VisualElement root;
        Action backToMap;
        bool visible;

        public bool Visible => visible;

        public CampaignRegionPanel(Sim.Campaign.CampaignGame game, Action backToMap)
        {
            this.game = game;
            this.backToMap = backToMap;
            visible = false;
            Build();
        }

        void Build()
        {
            root = this;
            root.AddToClassList("campaign-region-panel");
            root.style.display = DisplayStyle.None;

            // Header row with name + close
            var header = new VisualElement { name = "region-panel__header" };
            header.AddToClassList("menu-row");
            nameLabel = MenuUi.Text("", "fe-heading--small", header);
            var closeBtn = FrontendUi.Button("region-close", "", () => Hide(), true);
            closeBtn.AddToClassList("region-close-btn");
            header.Add(closeBtn);
            root.Add(header);

            // Info grid
            var grid = new VisualElement { name = "region-grid" };
            grid.AddToClassList("campaign-region__grid");
            root.Add(grid);

            // Row helpers
            void AddRow(string label, ref Label valLabel, VisualElement parent, string valClass = "fe-body")
            {
                parent.Add(new Label(label) { name = "region-label" });
                valLabel = MenuUi.Text("", valClass, parent);
            }

            AddRow("Territory", nameLabel, grid);
            AddRow("Terrain", terrainLabel, grid);
            AddRow("Owner", ownerLabel, grid);
            AddRow("Gold", goldLabel, grid);
            AddRow("Food", foodLabel, grid);
            AddRow("Fort", fortLabel, grid);

            // Divider
            var divider = new VisualElement { name = "region-divider" };
            divider.AddToClassList("region-divider");
            root.Add(divider);

            // Attack row
            attackBtnRow = new VisualElement { name = "attack-row" };
            attackBtnRow.AddToClassList("menu-row");
            attackBtn = FrontendUi.Button("campaign-attack", "Attack", OnAttack, false);
            attackReason = MenuUi.Text("", "fe-note", attackBtnRow);
            attackBtnRow.Add(attackBtn);
            root.Add(attackBtnRow);

            // Fortify row
            fortifyBtnRow = new VisualElement { name = "fortify-row" };
            fortifyBtnRow.AddToClassList("menu-row");
            fortifyBtn = FrontendUi.Button("campaign-fortify", "Fortify", OnFortify, false);
            fortifyReason = MenuUi.Text("", "fe-note", fortifyBtnRow);
            fortifyBtnRow.Add(fortifyBtn);
            root.Add(fortifyBtnRow);

            FrontendArt.Skin(root);
        }

        public void ShowFor(int territoryIndex)
        {
            if (game == null) return;
            visible = true;
            root.style.display = DisplayStyle.Flex;

            var t = game.Defs.Territories[territoryIndex];
            nameLabel.text = t.Name;
            terrainLabel.text = game.Defs.Terrain(t.Terrain).Name;
            int owner = game.Owner(territoryIndex);
            ownerLabel.text = owner >= 0 ? game.Defs.Factions[owner].Name : "—";

            game.Income(game.Player, out int gold, out int food);
            goldLabel.text = gold.ToString();
            foodLabel.text = food.ToString();

            int fort = game.FortLevel(territoryIndex);
            fortLabel.text = fort > 0 ? fort.ToString() : "—";

            UpdateButtons(territoryIndex);
        }

        void UpdateButtons(int territoryIndex)
        {
            var player = game.Player;
            bool owns = game.Owner(territoryIndex) == game.Player;
            bool borders = game.Borders(game.Player, territoryIndex);
            bool locked = IsSpineLocked(territoryIndex);

            // Attack button
            attackBtn.SetEnabled(owns && borders && !locked);
            if (owns && borders && !locked)
            {
                attackReason.text = "";
            }
            else
            {
                attackReason.text = ReasonForAttack(territoryIndex);
            }

            // Fortify button
            fortifyBtn.SetEnabled(owns && !locked);
            if (owns && !locked)
            {
                fortifyReason.text = "";
            }
            else
            {
                fortifyReason.text = ReasonForFortify(territoryIndex);
            }
        }

        bool IsSpineLocked(int territoryIndex)
        {
            return game.Defs.Territories[territoryIndex].Spine > 0 &&
                   game.Defs.Territories[territoryIndex].Spine > game.Player;
        }

        string ReasonForAttack(int territoryIndex)
        {
            if (!game.Borders(game.Player, territoryIndex))
                return "not adjacent";
            if (IsSpineLocked(territoryIndex))
                return "spine locked";
            return "not yours";
        }

        string ReasonForFortify(int territoryIndex)
        {
            if (game.Owner(territoryIndex) != game.Player)
                return "not yours";
            if (IsSpineLocked(territoryIndex))
                return "spine locked";
            return "";
        }

        void OnAttack()
        {
            MenuSounds.Press();
            backToMap(); // hide panel, trigger attack in caller
        }

        void OnFortify()
        {
            MenuSounds.Press();
            backToMap(); // hide panel, trigger fortify in caller
        }

        public void Hide()
        {
            visible = false;
            root.style.display = DisplayStyle.None;
        }
    }
}
