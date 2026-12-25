using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The building panel's Cancel (a planned or unfinished building) and Demolish (a finished one) buttons. Demolish asks
    /// first: the first click turns the button to "Click again" for <see cref="ConfirmSeconds"/>, the second sends the order.
    /// The Delete key and a right-click on a planned building use the same paths (see <see cref="PlacementController"/>).
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class DemolishActions
    {
        public const float ConfirmSeconds = 3f;
        public const string CancelName = "cancel-building", DemolishName = "demolish-building";

        static int armedId;
        static float armedUntil = -1f;

        /// <summary>Whether the Demolish button of this building is showing "Click again".</summary>
        public static bool Armed(int buildingId) { return buildingId != 0 && armedId == buildingId && Time.unscaledTime < armedUntil; }

        public static void Source(ActionContext c, List<BuildingAction> into)
        {
            if (c.B == null || c.B.Owner != c.Player) return;
            if (!c.B.Complete) Cancel(c, into);
            else if (Demolition.CheckDemolish(c.S, c.D, c.Player, c.B.Id) != DemolishResult.Fixed) Demolish(c, into);
        }

        static string Refund(int wood, int stone, int gold)
        {
            if (wood <= 0 && stone <= 0 && gold <= 0) return "nothing";
            string s = wood > 0 ? wood + " wood" : "";
            if (stone > 0) s += (s.Length > 0 ? ", " : "") + stone + " stone";
            if (gold > 0) s += (s.Length > 0 ? ", " : "") + gold + " gold";
            return s;
        }

        static string CancelRefundText(ActionContext c)
        {
            Demolition.CancelRefund(c.S, c.D, c.B, out int w, out int g, out int st);
            return Refund(w, st, g) + " (" + Demolition.CancelPercent(c.S, c.D, c.B) + "%)";
        }

        static string DemolishRefundText(ActionContext c)
        {
            Demolition.DemolishRefund(c.S, c.D, c.B, out int w, out int g, out int st);
            return Refund(w, st, g);
        }

        static string Why(DemolishResult r)
        {
            switch (r)
            {
                case DemolishResult.Ok: return "";
                case DemolishResult.Fixed: return "This building stays";
                case DemolishResult.TearingDown: return "Coming down";
                case DemolishResult.NotYours: return "Not yours";
                default: return "Can't do that";
            }
        }

        static void Cancel(ActionContext c, List<BuildingAction> into)
        {
            into.Add(new BuildingAction
            {
                Name = CancelName, Icon = "down", What = "cancelling",
                Title = () => "Cancel — refunds " + CancelRefundText(c),
                Cost = () => "Cancel",
                Blocked = () => Why(Demolition.CheckCancel(c.S, c.D, c.Player, c.B.Id)),
                Run = () => c.Send(new CancelBuilding { Player = c.Player, BuildingId = c.B.Id }),
                Card = () =>
                {
                    var card = new CardInfo { Title = "Cancel " + c.Def.name, Icon = "down" };
                    card.Effects.Add("Takes it off the plan and frees the ground at once");
                    card.Effects.Add("Refunds " + CancelRefundText(c));
                    card.Hint = "Right-click the planned building or press Delete";
                    return card;
                },
            });
        }

        static void Demolish(ActionContext c, List<BuildingAction> into)
        {
            int ticks = Demolition.TeardownTicks(c.D);
            into.Add(new BuildingAction
            {
                Name = DemolishName, Icon = "down", What = "demolishing",
                Title = () => Armed(c.B.Id) ? "Sure? Click again to demolish" : "Demolish — refunds " + DemolishRefundText(c) + " · " + (ticks + 9) / 10 + " s",
                Cost = () => Demolition.TearingDown(c.S, c.B.Id) ? "Down" : Armed(c.B.Id) ? "Click\nagain" : "Demolish",
                Blocked = () => Why(Demolition.CheckDemolish(c.S, c.D, c.Player, c.B.Id)),
                Progress = () =>
                {
                    int left = Demolition.TicksLeft(c.S, c.B.Id);
                    return left <= 0 ? -1f : Mathf.Clamp01(1f - left / (float)ticks);
                },
                Run = () => Press(c.Runner, c.S, c.D, c.Player, c.B.Id),
                Card = () =>
                {
                    var card = new CardInfo { Title = "Demolish " + c.Def.name, Icon = "down" };
                    card.Effects.Add("Workers go home; it comes down in " + (ticks + 9) / 10 + " s and frees its ground");
                    card.Effects.Add("Refunds " + DemolishRefundText(c));
                    var e = TownTech.Entry(c.S, c.B.Id);
                    if (e != null && e.Job != TechJob.None) card.Effects.Add("Stops the job under way here (paid back)");
                    card.Hint = "Click twice, or press Delete twice";
                    return card;
                },
            });
        }

        /// <summary>One press of Demolish (button or Delete key) on a finished building: arms it, or sends the order when armed.</summary>
        public static bool Press(MatchRunner runner, MatchState s, GameDefs d, int player, int buildingId)
        {
            if (Demolition.CheckDemolish(s, d, player, buildingId) != DemolishResult.Ok) return false;
            if (!Armed(buildingId))
            {
                armedId = buildingId;
                armedUntil = Time.unscaledTime + ConfirmSeconds;
                return false;
            }
            armedId = 0;
            armedUntil = -1f;
            if (runner != null) runner.Enqueue(new DemolishBuilding { Player = player, BuildingId = buildingId });
            return true;
        }

        /// <summary>Whether the player can take this building down now, planned or finished.</summary>
        public static bool May(MatchState s, GameDefs d, int player, int buildingId)
        {
            return Demolition.CheckCancel(s, d, player, buildingId) == DemolishResult.Ok || Demolition.CheckDemolish(s, d, player, buildingId) == DemolishResult.Ok;
        }

        /// <summary>"20 wood, 10 gold": what the player gets back for it.</summary>
        public static string GivesBack(MatchState s, GameDefs d, Building b)
        {
            int w, g, st;
            if (b.Complete) Demolition.DemolishRefund(s, d, b, out w, out g, out st); else Demolition.CancelRefund(s, d, b, out w, out g, out st);
            return Refund(w, st, g);
        }

        /// <summary>The Demolish tool's click: cancels a planned building, takes a finished one down. False when it has to stay.</summary>
        public static bool TearDown(MatchRunner runner, MatchState s, GameDefs d, int player, int buildingId)
        {
            if (RightClick(runner, s, d, player, buildingId)) return true;
            if (Demolition.CheckDemolish(s, d, player, buildingId) != DemolishResult.Ok) return false;
            runner.Enqueue(new DemolishBuilding { Player = player, BuildingId = buildingId });
            return true;
        }

        /// <summary>The Delete key on the selected building: cancels a planned one, or presses Demolish on a finished one.</summary>
        public static bool DeleteKey(MatchRunner runner, MatchState s, GameDefs d, int player, int buildingId)
        {
            if (Demolition.CheckCancel(s, d, player, buildingId) == DemolishResult.Ok)
            {
                if (runner != null) runner.Enqueue(new CancelBuilding { Player = player, BuildingId = buildingId });
                return true;
            }
            return Press(runner, s, d, player, buildingId);
        }

        /// <summary>A right-click on one of the player's planned or unfinished buildings cancels it; false when it is not one.</summary>
        public static bool RightClick(MatchRunner runner, MatchState s, GameDefs d, int player, int buildingId)
        {
            if (buildingId == 0 || Demolition.CheckCancel(s, d, player, buildingId) != DemolishResult.Ok) return false;
            if (runner != null) runner.Enqueue(new CancelBuilding { Player = player, BuildingId = buildingId });
            return true;
        }
    }
}
