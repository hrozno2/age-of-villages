using System;
using AgeOfVillages.Sim.Campaign;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    // Deals with the people of an unclaimed land, on the picked region and on the battle card; and the card that asks
    // whether to fight for a friend. The rules are CampaignDeals.cs and CampaignRescue.cs, the words campaign-text.json's.
    public sealed partial class CampaignScreen
    {
        /// <summary>A line about this deal with its numbers filled in; empty when none is written.</summary>
        string DealWords(DealDef d, string key)
        {
            return CampaignGoal.Fill(text.Deal(d.Territory, key), d).Replace("{left}", game.GiftTurnsLeft(d).ToString())
                .Replace("{done}", (d.Kind == DealKind.Trust ? game.DealStep(d.Index) : 0).ToString()).Replace("{relic}", RelicName(d.Index)).Replace("{land}", T(d.Index));
        }

        // What the region's people offer, where the deal stands, and its button with the reason it cannot be used yet.
        void ShowDeal(int i)
        {
            var d = lesson == null ? game.DealAt(i) : null;
            if (d == null) return;
            int step = game.DealStep(i);
            bool open = step == 0 || d.Kind == DealKind.Trust;
            MenuUi.Text(DealWords(d, open ? "offer" : step == CampaignGame.DealMade ? "waiting" : step == CampaignGame.DealDone ? "after" : "over"), "fe-sub", regionBox, "campaign-region-deal");
            if (!open || d.Kind == DealKind.Bargain) return;
            string why = DealBlock(d);
            var row = MenuUi.Box("menu-row campaign-region__buttons", regionBox);
            var b = FrontendUi.Button("campaign-deal", DealWords(d, "button"), () => MakeDeal(i), false);
            b.SetEnabled(why == null);
            row.Add(b);
            if (why != null) MenuUi.Text(why, "campaign-reason", regionBox, "campaign-deal-reason");
        }

        /// <summary>Why the player cannot make this deal now, in words; null when they can.</summary>
        public string DealBlock(DealDef d)
        {
            switch (game.CanDeal(d.Index))
            {
                case ActionResult.Ok: return null;
                case ActionResult.NotYourTurn: return "A battle is waiting.";
                case ActionResult.NotNeighbour: return "They only deal with a neighbour. Hold a region next to theirs first.";
                case ActionResult.AlreadyActed: return "You have traded with them this turn.";
                case ActionResult.CannotAfford:
                    return d.Kind == DealKind.Parley ? "Needs " + d.Food + " food. You have " + game.Food(game.Player) + "." : "Needs " + d.Gold + " gold. You have " + game.Gold(game.Player) + ".";
                default: return "That cannot be done.";
            }
        }

        /// <summary>Makes the deal with the people of this region.</summary>
        public ActionResult MakeDeal(int territory)
        {
            var r = game.MakeDeal(territory);
            if (r != ActionResult.Ok) AddNews("No deal: " + Words(r));
            AfterAction();
            return r;
        }

        // On the battle card: the bargain on offer here, and the fighters hired for this battle.
        void BattleDeals(VisualElement card, BattleSetup b)
        {
            if (lesson != null) return;
            var hired = game.HiredFor(b);
            if (hired != null) MenuUi.Text(DealWords(hired, "battle"), "fe-body", card, "campaign-battle-hired");
            var d = game.BargainOffer;
            if (d == null) return;
            MenuUi.Text(DealWords(d, b.Bargain ? "waiting" : "offer"), "fe-body", card, "campaign-battle-bargain");
            Add(MenuUi.Box("menu-row", card), "campaign-bargain", DealWords(d, b.Bargain ? "undo" : "button"), () => TakeBargain(!b.Bargain), true);
        }

        /// <summary>Takes the waiting battle's bargain, or gives it back.</summary>
        public void TakeBargain(bool take)
        {
            game.Bargain(take);
            AfterAction();
        }

        // ---------------- A friend is attacked ----------------

        void RescueCard(VisualElement card, BattleSetup b)
        {
            string friend = F(b.Defender);
            Head(card, text.Rescue("title"), Sentence(T(b.Territory) + ", " + F(b.Attacker) + " against " + friend));
            MenuUi.Text(RescueWords("offer", b.Defender, b.Territory, game.Rules.RescueGain), "fe-body", card, "campaign-rescue-offer");
            Briefing(card, b);
            MenuUi.Text("Their town has: " + Bonus(b.PlayerBonus), "fe-body", card, "campaign-battle-yours");
            MenuUi.Text("The attackers bring: " + Bonus(b.EnemyBonus), "fe-body", card, "campaign-battle-theirs");
            var foot = MenuUi.Box("menu-row menu-row--end", card);
            foot.Add(FrontendUi.Button("campaign-stand-aside", text.Rescue("aside"), StandAside, false));
            foot.Add(FrontendUi.Button("campaign-fight", text.Rescue("fight"), FightBattle, true));
        }

        string RescueWords(string key, int friend, int territory, int gain)
        {
            return Sentence(text.Rescue(key).Replace("{friend}", F(friend)).Replace("{land}", T(territory)).Replace("{gain}", gain.ToString()));
        }

        /// <summary>Stays out of a friend's battle: it is decided without the player.</summary>
        public void StandAside()
        {
            game.StandAside();
            AfterAction();
        }

        string HeroName(HeroGift g)
        {
            var h = g != null ? MatchDefs().heroes.Find(x => x.id == g.Hero) : null;
            return h != null ? h.name : "A new hero";
        }

        // The news of both.
        string DealLine(CampaignEvent e)
        {
            if (e.Kind == EventKind.Rescued) return RescueWords("saved", e.Other, e.Territory, e.Amount);
            var d = defs.Deal(e.Territory);
            return d == null ? "" : DealWords(d, e.Amount == CampaignGame.DealMade ? "newsMade" : e.Amount == CampaignGame.DealDone ? "newsDone" : "newsOff");
        }
    }
}
