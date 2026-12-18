using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using AgeOfVillages.Sim.Campaign;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Slice 7: events and discoveries panel.
    /// Shows a log of this turn's Events, a card when the player makes a discovery,
    /// and a journal listing discoveries made so far in order.
    /// </summary>
    public sealed class CampaignEventsPanel : VisualElement
    {
        readonly CampaignGame game;
        readonly VisualElement eventsContainer;
        readonly VisualElement discoveryCard;
        readonly VisualElement journalList;
        readonly VisualElement root;
        VisualElement discoveryBlock;
        Label discoveryTitle;

        public CampaignEventsPanel(CampaignGame game)
        {
            this.game = game;
            Build();
        }

        void Build()
        {
            root = this;
            root.AddToClassList("campaign-events-panel");

            // Events section
            root.Add(new Label("EVENTS") { name = "events-title" });
            eventsContainer = new VisualElement { name = "events-list" };
            eventsContainer.AddToClassList("campaign-events__list");
            root.Add(eventsContainer);

            // Discovery card
            discoveryCard = new VisualElement { name = "discovery-card" };
            discoveryCard.AddToClassList("campaign-events__discovery");
            discoveryCard.style.display = DisplayStyle.None;
            discoveryBlock = new VisualElement { name = "discovery-inner" };
            discoveryBlock.AddToClassList("campaign-events__discovery-inner");
            discoveryTitle = MenuUi.Text("", "fe-heading--small", discoveryBlock);
            discoveryCard.Add(discoveryBlock);
            root.Add(discoveryCard);

            // Journal section
            root.Add(new Label("JOURNAL") { name = "journal-title" });
            journalList = new VisualElement { name = "journal-list" };
            journalList.AddToClassList("campaign-events__journal");
            root.Add(journalList);

            FrontendArt.Skin(root);
        }

        public void ShowEvents(IReadOnlyList<CampaignEvent> events)
        {
            eventsContainer.Clear();
            foreach (var evt in events)
            {
                var block = new VisualElement();
                block.AddToClassList("campaign-events__event");
                var text = FormatEvent(evt);
                block.Add(new Label(text) { name = "event-text" });
                eventsContainer.Add(block);
            }
        }

        string FormatEvent(CampaignEvent evt)
        {
            var kind = evt.Kind;
            FactionDef faction = null, other = null;
            TerritoryDef territory = null;

            if (evt.Faction >= 0 && evt.Faction < game.Defs.Factions.Count)
                faction = game.Defs.Factions[evt.Faction];
            if (evt.Other >= 0 && evt.Other < game.Defs.Factions.Count)
                other = game.Defs.Factions[evt.Other];
            if (evt.Territory >= 0 && evt.Territory < game.Defs.Territories.Count)
                territory = game.Defs.Territories[evt.Territory];

            // Build text from event kind
            return kind switch
            {
                EventKind.Greet => faction?.Id + " greets you.",
                EventKind.Income => faction?.Id + " gains " + evt.Amount + " gold.",
                EventKind.Attack => faction?.Id + " attacks " + (territory?.Id ?? "?") + ".",
                EventKind.Captured => faction?.Id + " captures " + (territory?.Id ?? "?") + ".",
                EventKind.Defended => faction?.Id + " defends " + (territory?.Id ?? "?") + ".",
                EventKind.Fortified => faction?.Id + " fortifies " + (territory?.Id ?? "?") + ".",
                EventKind.TradeAccepted => faction?.Id + " accepts a trade.",
                EventKind.TradeRefused => faction?.Id + " refuses a trade.",
                EventKind.PactMade => faction?.Id + " makes a pact.",
                EventKind.PactRefused => faction?.Id + " refuses a pact.",
                EventKind.PactBroken => faction?.Id + " breaks a pact.",
                EventKind.Betrayed => faction?.Id + " betrays you.",
                EventKind.WarDeclared => faction?.Id + " declares war.",
                EventKind.PeaceMade => faction?.Id + " makes peace.",
                EventKind.HelpGiven => faction?.Id + " provides help.",
                EventKind.HelpRefused => faction?.Id + " refuses to help.",
                EventKind.Offer => faction?.Id + " makes an offer.",
                EventKind.Eliminated => faction?.Id + " is eliminated!",
                EventKind.GangUp => "Factions gang up on " + (other?.Id ?? "?") + ".",
                EventKind.Won => faction?.Id + " wins a battle.",
                EventKind.Lost => faction?.Id + " loses a battle.",
                EventKind.TurnStart => "Turn " + evt.Turn + " begins.",
                EventKind.Discovered => "Territory " + (territory?.Id ?? "?") + " is discovered.",
                _ => "Something happened.",
            };
        }

        public void ShowDiscovery(int territoryIndex)
        {
            discoveryCard.style.display = DisplayStyle.Flex;
            var t = game.Defs.Territories[territoryIndex];
            var special = game.Defs.Special(t.Special);
            discoveryTitle.text = "Discovery: " + special.Name;
        }

        public void HideDiscovery()
        {
            discoveryCard.style.display = DisplayStyle.None;
        }

        public void UpdateJournal()
        {
            journalList.Clear();
            var disc = game.Discoveries;
            for (int i = 0; i < disc.Count; i++)
            {
                var t = game.Defs.Territories[disc[i]];
                var special = game.Defs.Special(t.Special);
                var entry = new VisualElement { name = "journal-entry" };
                entry.AddToClassList("campaign-events__journal-entry");
                entry.Add(new Label(special.Name));
                journalList.Add(entry);
            }
        }
    }
}
