using System;
using System.Text;
using AgeOfVillages.Sim.Campaign;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Slice 8: diplomacy panel. Shows faction info, active offers, and buy buttons.
    /// </summary>
    public sealed class CampaignDiplomacyPanel : VisualElement
    {
        readonly CampaignGame game;
        readonly Action onRefresh;
        VisualElement factionsContainer, offersContainer, buyButtons;
        VisualElement root;

        public CampaignDiplomacyPanel(CampaignGame game, Action onRefresh)
        {
            this.game = game;
            this.onRefresh = onRefresh;
            Build();
        }

        void Build()
        {
            root = this;
            root.AddToClassList("campaign-diplomacy-panel");

            // Faction info section
            root.Add(new Label("FACTIONS") { name = "diplomacy-title" });
            factionsContainer = new VisualElement { name = "faction-list" };
            factionsContainer.AddToClassList("campaign-diplomacy__factions");
            root.Add(factionsContainer);

            // Offers section
            root.Add(new Label("OFFERS") { name = "offers-title" });
            offersContainer = new VisualElement { name = "offer-list" };
            offersContainer.AddToClassList("campaign-diplomacy__offers");
            root.Add(offersContainer);

            // Buy buttons
            root.Add(new Label("BUY") { name = "buy-title" });
            buyButtons = new VisualElement { name = "buy-buttons" };
            buyButtons.AddToClassList("campaign-diplomacy__buys");
            root.Add(buyButtons);

            FrontendArt.Skin(root);
        }

        public void Refresh()
        {
            RefreshFactions();
            RefreshOffers();
            RefreshBuys();
        }

        void RefreshFactions()
        {
            factionsContainer.Clear();
            var playerFaction = game.Defs.Factions[game.Player].Id;

            for (int i = 0; i < game.FactionCount; i++)
            {
                if (i == game.Player) continue;
                var fd = game.Defs.Factions[i];
                var block = new VisualElement();
                block.AddToClassList("campaign-diplomacy__faction");

                var stance = game.StanceOf(game.Player, i);
                var relation = game.Relation(game.Player, i);
                var memory = game.MemoryOf(game.Player, i);
                var alive = game.Alive(i);
                var gold = game.Gold(i);
                var food = game.Food(i);
                var weak = game.Weak(i);
                var held = game.Held(i);
                var name = fd.Name;
                var leader = fd.Leader;

                var sb = new StringBuilder();
                sb.Append(fd.Id);
                sb.Append(" (");
                sb.Append(alive ? "alive" : "dead");
                if (!alive) { sb.Append(", "); sb.Append(fd.Fate); }
                sb.Append(")");
                sb.Append(" — ");
                sb.Append(stance == Stance.Pact ? "Pact" : stance == Stance.War ? "War" : "Peace");
                sb.Append(", ");
                sb.Append(relation);
                sb.Append(", ");
                sb.Append(weak ? "weak" : "strong");
                sb.Append(", ");
                sb.Append(held + " territories");
                sb.Append(", ");
                sb.Append(gold + " gold, ");
                sb.Append(food + " food");

                block.Add(new Label(sb.ToString()));
                factionsContainer.Add(block);
            }
        }

        void RefreshOffers()
        {
            offersContainer.Clear();
            var offers = game.Offers;
            if (offers.Count == 0)
            {
                offersContainer.Add(new Label("No offers.") { name = "no-offers" });
                return;
            }

            for (int i = 0; i < offers.Count; i++)
            {
                var offer = offers[i];
                var block = new VisualElement();
                block.AddToClassList("campaign-diplomacy__offer");

                var faction = game.Defs.Factions[offer.From].Id;
                var kind = offer.Kind;
                var deal = offer.Deal;
                var expiresTurn = offer.Expires;
                var expired = expiresTurn <= game.State.Turn;
                var sb = new StringBuilder();

                sb.Append(faction);
                sb.Append(": ");

                // Format deal text
                var kindStr = kind switch
                {
                    OfferKind.Pact => "pact",
                    OfferKind.Peace => "peace",
                    OfferKind.Trade => "trade",
                    OfferKind.Help => "help",
                    _ => "offer"
                };
                sb.Append(kindStr);

                if (kind == OfferKind.Trade)
                {
                    if (deal.GiveGold > 0) sb.Append(" " + deal.GiveGold + " gold");
                    if (deal.GiveFood > 0) sb.Append(" " + deal.GiveFood + " food");
                    if (deal.GiveSpecial >= 0) sb.Append(" " + game.Defs.Territories[deal.GiveSpecial].Id);
                    sb.Append(" for ");
                    if (deal.AskGold > 0) sb.Append(deal.AskGold + " gold");
                    if (deal.AskFood > 0) sb.Append(deal.AskFood + " food");
                    if (deal.AskSpecial >= 0) sb.Append(game.Defs.Territories[deal.AskSpecial].Id);
                }

                sb.Append(" (");
                sb.Append(expired ? "expired" : "expires turn " + expiresTurn);
                sb.Append(")");

                block.Add(new Label(sb.ToString()));

                if (!expired)
                {
                    // Accept button
                    block.Add(FrontendUi.Button("offer-accept-" + i, "Accept",
                        () => { game.AcceptOffer(i); onRefresh?.Invoke(); }, false));

                    // Decline button
                    block.Add(FrontendUi.Button("offer-decline-" + i, "Decline",
                        () => { game.DeclineOffer(i); onRefresh?.Invoke(); }, false));
                }
                else
                {
                    block.Add(new Label("(expired)") { style = { color = new Color(0.5f, 0.5f, 0.5f) } });
                }

                offersContainer.Add(block);
            }
        }

        void RefreshBuys()
        {
            buyButtons.Clear();
            var player = game.Player;

            // Starting Gold
            var startGoldPrice = game.Price(BuyKind.StartGold);
            if (game.Gold(player) < startGoldPrice)
            {
                buyButtons.Add(FrontendUi.Button("buy-gold", "Buy " + startGoldPrice + " Gold (" + startGoldPrice + "g)",
                    () => { game.Buy(BuyKind.StartGold); onRefresh?.Invoke(); }, false));
            }

            // First Wave
            var firstWavePrice = game.Price(BuyKind.FirstWave);
            var firstWaveCost = game.Defs.Factions[player].FirstWaveCost;
            if (firstWaveCost <= 0 || game.Gold(player) >= firstWavePrice)
            {
                buyButtons.Add(FrontendUi.Button("buy-wave", "Buy First Wave (" + firstWavePrice + "g)",
                    () => { game.Buy(BuyKind.FirstWave); onRefresh?.Invoke(); }, false));
            }

            // Free Building
            var freeBuildingPrice = game.Price(BuyKind.FreeBuilding);
            buyButtons.Add(FrontendUi.Button("buy-building", "Buy Free Building (" + freeBuildingPrice + "g)",
                () => { game.Buy(BuyKind.FreeBuilding); onRefresh?.Invoke(); }, false));
        }
    }
}
