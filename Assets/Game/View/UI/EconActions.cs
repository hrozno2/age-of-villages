using System.Collections.Generic;
using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The economy catch-up round's actions in the building panel (Badlands): at the town hall the three ways a rich
    /// town helps its heroes (provisions in food, bounty posters in gold, hired hands in food); on a lane tower its
    /// repair in wood. Each card says what it costs, what it does and for how long.
    /// </summary>
    public static class EconActions
    {
        public static void Source(ActionContext c, List<BuildingAction> into)
        {
            var d = c.D;
            if (!EconSystem.Active(c.S, d) || d.econ.helps == null) return;
            if (c.Def.id == Sim.Placement.TownHallId) { Provisions(c, into); Bounty(c, into); Hire(c, into); FeastAction(c, into); }
            else if (c.B.Owner == c.Player && EconSystem.IsLaneTower(d, c.B)) Repair(c, into);
        }

        // Pace: why the town's act does not take this order yet, or null.
        static string Held(ActionContext c, Command order) { string why = PaceHud.Why(c.S, c.D, order); return why.Length > 0 ? why : null; }

        static string Seconds(int ticks) { return (ticks / 10) + " s"; }
        static string Minutes(int ticks) { return ticks % 600 == 0 ? (ticks / 600) + " min" : Seconds(ticks); }

        static void Provisions(ActionContext c, List<BuildingAction> into)
        {
            var r = c.D.econ.helps;
            into.Add(new BuildingAction
            {
                Name = "econ-provisions", Icon = "chapel", What = "provisions",
                Title = () => "Provisions: " + (EconSystem.Side(c.S, c.Player).Provisions ? "ON" : "OFF") + " — " + r.provisionFood + " food a hero",
                Cost = () => EconSystem.Side(c.S, c.Player).Provisions ? "on" : "off",
                Blocked = () => PaceHud.Why(c.S, c.D, new SetProvisions { Player = c.Player, On = !EconSystem.Side(c.S, c.Player).Provisions }),
                Run = () => c.Send(new SetProvisions { Player = c.Player, On = !EconSystem.Side(c.S, c.Player).Provisions }),
                Card = () =>
                {
                    var card = new CardInfo { Title = "Provisions", Icon = "chapel", Food = r.provisionFood };
                    card.Effects.Add("While on, each hero leaving town takes " + r.provisionFood + " food");
                    card.Effects.Add("and heals " + r.provisionRegenPercent + "% of its health a minute for " + Seconds(r.provisionTicks));
                    card.Effects.Add("At most once a hero every " + Seconds(r.provisionCooldownTicks) + "; none when the town is out of food");
                    card.Blocked = PaceHud.Why(c.S, c.D, new SetProvisions { Player = c.Player, On = !EconSystem.Side(c.S, c.Player).Provisions });
                    if (card.Blocked.Length == 0) card.Hint = "Now " + (EconSystem.Side(c.S, c.Player).Provisions ? "ON" : "OFF") + ": click to switch";
                    return card;
                },
            });
        }

        static void Bounty(ActionContext c, List<BuildingAction> into)
        {
            var r = c.D.econ.helps;
            var price = new TechPrice { Gold = r.bountyGold };
            into.Add(new BuildingAction
            {
                Name = "econ-bounty", Icon = "bank", What = "the bounty posters",
                Title = () => "Post bounties — " + r.bountyGold + " gold: heroes earn +" + r.bountyPercent + "% for kills for " + Minutes(r.bountyTicks),
                Cost = () => r.bountyGold + "g",
                Price = () => price,
                Blocked = () => Held(c, new PostBounty { Player = c.Player }) ?? Why(c, EconSystem.CheckBounty(c.S, c.D, c.Player), price, EconSystem.Side(c.S, c.Player).BountyTicks, EconSystem.Side(c.S, c.Player).BountyCooldown),
                Progress = () =>
                {
                    int left = EconSystem.Side(c.S, c.Player).BountyTicks;
                    return left <= 0 ? -1f : 1f - left / (float)r.bountyTicks;
                },
                Run = () => c.Send(new PostBounty { Player = c.Player }),
                Card = () =>
                {
                    var card = new CardInfo { Title = "Bounty posters", Icon = "bank", Gold = r.bountyGold };
                    card.Effects.Add("Your heroes earn +" + r.bountyPercent + "% gold for kills and towers");
                    card.Effects.Add("Lasts " + Minutes(r.bountyTicks) + "; then a " + Minutes(r.bountyCooldownTicks) + " wait before the next");
                    card.Blocked = Held(c, new PostBounty { Player = c.Player }) ?? Why(c, EconSystem.CheckBounty(c.S, c.D, c.Player), price, EconSystem.Side(c.S, c.Player).BountyTicks, EconSystem.Side(c.S, c.Player).BountyCooldown);
                    return card;
                },
            });
        }

        static void Hire(ActionContext c, List<BuildingAction> into)
        {
            var d = c.D;
            var r = d.econ.helps;
            int u = DefIndex.Unit(d, r.hireUnit);
            string unit = u >= 0 ? d.units[u].name : r.hireUnit;
            into.Add(new BuildingAction
            {
                Name = "econ-hire", Icon = "board", What = "the hired hands",
                Title = () => "Hire hands — " + r.hireFood + " food: +" + r.hireTokens + " " + unit + " tokens on the board for " + Minutes(r.hireTicks),
                Cost = () => r.hireFood + "f",
                Blocked = () => Held(c, new HireHands { Player = c.Player }) ?? Why(c, EconSystem.CheckHire(c.S, d, c.Player), new TechPrice(), EconSystem.Side(c.S, c.Player).HireTicks, EconSystem.Side(c.S, c.Player).HireCooldown),
                Progress = () =>
                {
                    int left = EconSystem.Side(c.S, c.Player).HireTicks;
                    return left <= 0 ? -1f : 1f - left / (float)r.hireTicks;
                },
                Run = () => c.Send(new HireHands { Player = c.Player }),
                Card = () =>
                {
                    var card = new CardInfo { Title = "Hired hands", Icon = "board", Food = r.hireFood };
                    card.Effects.Add("+" + r.hireTokens + " " + unit + " tokens for " + Minutes(r.hireTicks) + ": more creeps walk your lanes");
                    card.Effects.Add("Place them on the board like any token; each creep still costs its spawn price");
                    card.Effects.Add("Then a " + Minutes(r.hireCooldownTicks) + " wait before hiring again");
                    card.Blocked = Held(c, new HireHands { Player = c.Player }) ?? Why(c, EconSystem.CheckHire(c.S, d, c.Player), new TechPrice(), EconSystem.Side(c.S, c.Player).HireTicks, EconSystem.Side(c.S, c.Player).HireCooldown);
                    return card;
                },
            });
        }

        // Loss-feedback round: the feast, for food.
        static void FeastAction(ActionContext c, List<BuildingAction> into)
        {
            var d = c.D;
            var r = d.econ.helps;
            if (r.feastTicks <= 0) return;
            into.Add(new BuildingAction
            {
                Name = "econ-feast", Icon = "chapel", What = "the feast",
                Title = () => "Feast — " + r.feastFood + " food: heroes +" + r.feastDamagePercent + "% damage for " + Seconds(r.feastTicks),
                Cost = () => r.feastFood + "f",
                Blocked = () => FeastWhy(c),
                Progress = () =>
                {
                    int left = EconSystem.Side(c.S, c.Player).FeastTicks;
                    return left <= 0 ? -1f : 1f - left / (float)r.feastTicks;
                },
                Run = () => c.Send(new Feast { Player = c.Player }),
                Card = () => FeastCard(c.S, d, c.Player),
            });
        }

        /// <summary>Why the feast cannot start now ("" when it can).</summary>
        public static string FeastWhy(MatchState s, GameDefs d, int player)
        {
            var side = EconSystem.Side(s, player);
            switch (EconSystem.CheckFeast(s, d, player))
            {
                case EconResult.Ok: return "";
                case EconResult.Active: return "Feasting, " + Seconds(side.FeastTicks) + " left";
                case EconResult.Cooldown: return "Next feast in " + Seconds(side.FeastCooldown);
                case EconResult.CannotAfford: return "Needs " + (d.econ.helps.feastFood - s.Players[player].Food / 1000) + " more food";
                default: return "Not available";
            }
        }

        static string FeastWhy(ActionContext c) { return FeastWhy(c.S, c.D, c.Player); }

        /// <summary>The feast's hover card: what it costs and does, and why it cannot start now.</summary>
        public static CardInfo FeastCard(MatchState s, GameDefs d, int player)
        {
            var r = d.econ.helps;
            var card = new CardInfo { Title = "Feast", Icon = "chapel", Food = r.feastFood };
            card.Effects.Add("Your heroes deal +" + r.feastDamagePercent + "% damage and heal " + r.feastRegenPercentPerMinute + "% of their health a minute for " + Seconds(r.feastTicks));
            card.Effects.Add("Dead heroes come back " + r.feastRespawnCutPercent + "% sooner");
            card.Effects.Add("One feast every " + Minutes(r.feastCooldownTicks));
            card.Blocked = FeastWhy(s, d, player);
            if (card.Blocked.Length == 0) card.Hint = "Best just before a big fight.";
            return card;
        }

        static void Repair(ActionContext c, List<BuildingAction> into)
        {
            var r = c.D.econ.helps;
            var price = new TechPrice { Wood = r.repairWood };
            into.Add(new BuildingAction
            {
                Name = "econ-repair-tower", Icon = "repair", What = "the tower repair",
                Title = () => "Repair tower — " + r.repairWood + " wood: +" + r.repairPercent + "% health",
                Cost = () => r.repairWood + "w",
                Price = () => price,
                Blocked = () => Why(c, EconSystem.CheckRepair(c.S, c.D, c.Player, c.B.Id), price, 0, EconSystem.RepairWait(c.S, c.B.Id)),
                Run = () => c.Send(new RepairLaneTower { Player = c.Player, BuildingId = c.B.Id }),
                Card = () =>
                {
                    var card = new CardInfo { Title = "Repair tower", Icon = "repair", Wood = r.repairWood };
                    card.Effects.Add("Heals the tower " + r.repairPercent + "% of its health at once");
                    card.Effects.Add("Once every " + Minutes(r.repairCooldownTicks) + " a tower");
                    card.Blocked = Why(c, EconSystem.CheckRepair(c.S, c.D, c.Player, c.B.Id), price, 0, EconSystem.RepairWait(c.S, c.B.Id));
                    return card;
                },
            });
        }

        static string Why(ActionContext c, EconResult result, TechPrice price, int activeTicks, int waitTicks)
        {
            switch (result)
            {
                case EconResult.Ok: return "";
                case EconResult.Active: return "Running, " + Seconds(activeTicks) + " left";
                case EconResult.Cooldown: return "Ready again in " + Seconds(waitTicks);
                case EconResult.Healthy: return "The tower is at full health";
                case EconResult.CannotAfford:
                {
                    var p = c.S.Players[c.Player];
                    if (price.Wood > 0) return "Needs " + (price.Wood - p.Wood / 1000) + " more wood";
                    if (price.Gold > 0) return "Needs " + (price.Gold - p.Gold / 1000) + " more gold";
                    return "Needs " + (c.D.econ.helps.hireFood - p.Food / 1000) + " more food";
                }
                default: return "Not available";
            }
        }
    }
}
