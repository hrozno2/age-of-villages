using System;

namespace AgeOfVillages.Sim.Campaign
{
    /// <summary>
    /// What the people of an unclaimed land offer instead of (or beside) a fight. Bargain: gold for the battle there, more
    /// of it taken back later in that battle. Parley: food for the land. Gift: a relic for leaving them in peace. Hire:
    /// gold for fighters in the player's next battle. Trust: enough trades and the land joins the player.
    /// </summary>
    public enum DealKind : byte { Bargain, Parley, Gift, Hire, Trust }

    /// <summary>One land's deal, from campaign.json's "deals"; the words are campaign-text.json's, under the same territory id.</summary>
    public sealed class DealDef
    {
        public string Territory = "";
        public int Index = -1;
        public DealKind Kind;
        /// <summary>The price in campaign gold and food (Parley, Hire), what one trade gives and brings (Trust: gold for food), or the gold of the battle (Bargain).</summary>
        public int Gold, Food;
        /// <summary>Bargain: the gold taken back. Gift: the turns until the relic. Trust: the trades it takes.</summary>
        public int Back, Turns, Trades;
        /// <summary>The battle's tick the gold is taken back at (Bargain) or the fighters first come at (Hire), and the ticks between later groups.</summary>
        public int At, Every;
        /// <summary>Hire: the unit, and how many come down each lane.</summary>
        public string Unit = "deputy";
        public int Count = 1;

        internal static DealDef From(JsonNode n)
        {
            var d = new DealDef
            {
                Territory = n.StringOr("territory", ""), Gold = n.IntOr("gold", 0), Food = n.IntOr("food", 0), Back = n.IntOr("back", 0),
                Turns = n.IntOr("turns", 0), Trades = n.IntOr("trades", 0), At = n.IntOr("at", 1), Every = n.IntOr("every", 0),
                Unit = n.StringOr("unit", "deputy"), Count = n.IntOr("count", 1),
            };
            if (!Enum.TryParse(n.StringOr("kind", ""), true, out d.Kind)) throw new FormatException("campaign json: deal " + d.Territory + " has an unknown kind");
            return d;
        }
    }

    // The deals with a land's keepers. Only the player makes them, only while no nation holds the land, and only from
    // next door. None of them is the turn's attack.
    public sealed partial class CampaignGame
    {
        /// <summary>What a deal's step says, except for Trust, where it counts the trades. Hire: Made until the next battle.</summary>
        public const int DealMade = 1, DealDone = 2, DealOff = 3;

        /// <summary>The deal the people of this land offer the player now, or null: none here, or a nation holds it.</summary>
        public DealDef DealAt(int territory)
        {
            var d = Lesson || State.Owner[territory] >= 0 ? null : Defs.Deal(territory);
            // A relic somebody has already carried off cannot be promised.
            return d != null && d.Kind == DealKind.Gift && DealStep(territory) == 0 && TreasureHolder(territory) >= 0 ? null : d;
        }

        public int DealStep(int territory) { return State.DealSteps == null ? 0 : State.DealSteps[territory]; }

        /// <summary>Gift: the turns until the relic comes.</summary>
        public int GiftTurnsLeft(DealDef d) { return State.DealTurns == null ? d.Turns : State.DealTurns[d.Index] + d.Turns - State.Turn; }

        /// <summary>Whether the player can make this land's deal now. A bargain is made at its battle instead (<see cref="Bargain"/>).</summary>
        public ActionResult CanDeal(int territory)
        {
            if (!PlayerTurn) return ActionResult.NotYourTurn;
            var d = territory >= 0 && territory < TerritoryCount ? DealAt(territory) : null;
            if (d == null || d.Kind == DealKind.Bargain) return ActionResult.Unknown;
            if (!Reaches(territory)) return ActionResult.NotNeighbour;
            int step = DealStep(territory);
            if (d.Kind == DealKind.Trust ? step > 0 && State.DealTurns[territory] == State.Turn : step != 0) return ActionResult.AlreadyActed;
            var ps = State.Factions[State.Player];
            bool pays = d.Kind == DealKind.Parley ? ps.Food >= d.Food : d.Kind == DealKind.Gift || ps.Gold >= d.Gold;
            return pays ? ActionResult.Ok : ActionResult.CannotAfford;
        }

        /// <summary>Makes the deal with the people of this land.</summary>
        public ActionResult MakeDeal(int territory)
        {
            var can = CanDeal(territory);
            if (can != ActionResult.Ok) return can;
            var d = DealAt(territory);
            var ps = State.Factions[State.Player];
            bool joins = false;
            switch (d.Kind)
            {
                case DealKind.Parley: ps.Food -= d.Food; joins = true; break;
                case DealKind.Hire: ps.Gold -= d.Gold; SetDeal(territory, DealMade, DealMade); break;
                case DealKind.Gift: SetDeal(territory, DealMade, DealMade); break;
                case DealKind.Trust:
                    ps.Gold -= d.Gold; ps.Food += d.Food;
                    joins = DealStep(territory) + 1 >= d.Trades;
                    if (!joins) SetDeal(territory, DealStep(territory) + 1, DealMade);
                    break;
            }
            if (!joins) return ActionResult.Ok;
            SetDeal(territory, 0, DealDone); // back to the start, should the land ever be unclaimed again
            Capture(territory, State.Player);
            CheckEnd();
            return ActionResult.Ok;
        }

        // Writes a deal's step and the turn, and tells it (news: DealMade, DealDone or DealOff).
        void SetDeal(int territory, int step, int news)
        {
            if (State.DealSteps == null) { State.DealSteps = new int[TerritoryCount]; State.DealTurns = new int[TerritoryCount]; }
            State.DealSteps[territory] = step;
            State.DealTurns[territory] = State.Turn;
            Add(EventKind.Deal, State.Player, -1, territory, news, "", -1);
        }

        // The player marches on people it had a deal with: the relic will not come, the hired fighters go home.
        void BreakDeal(int territory)
        {
            var d = Defs.Deal(territory);
            if (d == null || DealStep(territory) != DealMade) return;
            if (d.Kind == DealKind.Gift) SetDeal(territory, DealOff, DealOff);
            else if (d.Kind == DealKind.Hire) SetDeal(territory, 0, DealOff);
        }

        // The end of a round, before the turn counts up: a relic that is due arrives, unless a nation took the land first.
        void DealRound()
        {
            foreach (var d in Defs.Deals)
            {
                if (d.Kind != DealKind.Gift || DealStep(d.Index) != DealMade) continue;
                if (State.Owner[d.Index] >= 0) SetDeal(d.Index, DealOff, DealOff);
                else if (GiftTurnsLeft(d) <= 1) { State.Treasure[d.Index] = State.Player; SetDeal(d.Index, DealDone, DealDone); }
            }
        }

        // ---- the battle's side of it ---------------------------------------------------------------------------

        /// <summary>The bargain offered for the battle that waits, or null.</summary>
        public DealDef BargainOffer
        {
            get
            {
                var b = State.Pending;
                var d = b != null && b.PlayerAttacks && b.Defender < 0 ? DealAt(b.Territory) : null;
                return d != null && d.Kind == DealKind.Bargain ? d : null;
            }
        }

        /// <summary>Takes the waiting battle's bargain, or gives it back before the fight.</summary>
        public ActionResult Bargain(bool take)
        {
            if (BargainOffer == null) return ActionResult.Unknown;
            State.Pending.Bargain = take;
            SetMission(State.Pending);
            return ActionResult.Ok;
        }

        /// <summary>The hired fighters who ride in this battle of the player's, or null.</summary>
        public DealDef HiredFor(BattleSetup b)
        {
            if (!b.PlayerAttacks && b.Defender != State.Player) return null;
            foreach (var d in Defs.Deals) if (d.Kind == DealKind.Hire && DealStep(d.Index) == DealMade) return d;
            return null;
        }

        // Writes the bargain and the hired fighters into the battle's mission.
        void AddDeals(BattleSetup b, BattleMission m)
        {
            var hired = HiredFor(b);
            if (hired != null)
                m.Troops.Add(new MissionTroops { Player = b.PlayerAttacks ? 0 : 1, At = hired.At, Every = hired.Every, Unit = hired.Unit, Count = hired.Count });
            var loan = b.Bargain ? Defs.Deal(b.Territory) : null;
            if (loan == null) return;
            m.LoanPlayer = b.PlayerAttacks ? 0 : 1; m.LoanGold = loan.Gold; m.LoanBack = loan.Back; m.LoanAt = loan.At;
        }

        // The player's battle is over: those hired for it go home.
        void HiredGoHome()
        {
            if (State.DealSteps == null) return;
            foreach (var d in Defs.Deals) if (d.Kind == DealKind.Hire) State.DealSteps[d.Index] = 0;
        }
    }
}
