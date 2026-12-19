using System.Collections.Generic;

namespace AgeOfVillages.Sim.Campaign
{
    public enum CampaignPhase : byte
    {
        /// <summary>The player may act, then ends the turn.</summary>
        PlayerTurn,
        /// <summary>A battle of the player's waits for its result (see <see cref="CampaignState.Pending"/>).</summary>
        Battle,
        Over,
    }

    public enum Stance : byte { Peace, War, Pact }

    /// <summary>Everything that changes during a campaign. Plain data; only <see cref="CampaignGame"/> writes it.</summary>
    public sealed class CampaignState
    {
        public int Turn = 1;
        public CampaignPhase Phase;
        /// <summary>Index of the player's faction in the defs' factions.</summary>
        public int Player;
        public uint Rng = 1;
        /// <summary>While the AI factions take their turns, the next one to move (an index into factions); -1 otherwise.</summary>
        public int AiCursor = -1;
        /// <summary>The faction that won, or -1; with Phase Over and -1 nobody did.</summary>
        public int Winner = -1;
        /// <summary>Per territory: the holder's faction index, or -1 for unclaimed land.</summary>
        public int[] Owner;
        public int[] Fort;
        /// <summary>Per territory: the faction index that first discovered it, or -1 if undiscovered.</summary>
        public int[] DiscoveredBy;
        /// <summary>Territory indexes in the exact order they were discovered.</summary>
        public readonly List<int> DiscoveredOrder = new List<int>();
        public FactionState[] Factions;
        /// <summary>[a * n + b]: how a stands with b (symmetric).</summary>
        public int[] Relation;
        public Stance[] Stances;
        /// <summary>[a * n + b]: the turn a and b last changed stance (a peace holds for a while).</summary>
        public int[] StanceTurn;
        /// <summary>[a * n + b]: what b has done to a, as a remembers it.</summary>
        public Memory[] Memories;
        /// <summary>Deals an AI leader offered the player this turn.</summary>
        public readonly List<Offer> Offers = new List<Offer>();
        /// <summary>Specials lent by trade: the holder of Territory lends its special to Faction until Until.</summary>
        public readonly List<Lease> Leases = new List<Lease>();
        /// <summary>The player's battle waiting for its result, or null.</summary>
        public BattleSetup Pending;
        public readonly List<CampaignEvent> Events = new List<CampaignEvent>();

        public int N { get { return Factions.Length; } }
        public int Pair(int a, int b) { return a * Factions.Length + b; }
    }

    public sealed class FactionState
    {
        public int Gold, Food;
        public bool Alive = true;
        /// <summary>Bonus steps bought for the next battle (start gold, first wave, a free building).</summary>
        public int BuyGold, BuyWave, BuyBuilding;
        /// <summary>The ally (faction index) who agreed to help in the next battle, or -1.</summary>
        public int Helper = -1;
        /// <summary>Territories lost in the last turn, so a leader knows it is under pressure.</summary>
        public int LostLately;
        /// <summary>Attacks made this turn.</summary>
        public int Attacks;
        /// <summary>The turn the player last put a proposal to this leader (one a turn), or 0.</summary>
        public int DealtTurn;
    }

    /// <summary>
    /// What one leader remembers of another's doings: betrayals (an attack while in a pact), pacts broken, wars
    /// declared on it, territories taken from it, trades made, help given to it and help refused it.
    /// </summary>
    public sealed class Memory
    {
        public int Betrayals, Broken, WarsDeclared, Taken, Trades, Helped, Refused, LastBetrayal;
    }

    /// <summary>
    /// The quote keys a <see cref="CampaignEvent"/> carries, matching campaign-text.json's "quotes". "win" and "lose" are
    /// the speaking leader's own result; "betray" is the player breaking faith with the speaker (a leader who breaks
    /// faith with the player says "taunt").
    /// </summary>
    public static class CampaignEvents
    {
        public const string Greet = "greet", Trade = "trade", Pact = "pact", Betray = "betray", War = "war", Win = "win",
            Lose = "lose", Taunt = "taunt";
    }

    public enum OfferKind : byte { Pact, Peace, Trade, Help }

    public sealed class Offer
    {
        public OfferKind Kind;
        public int From;
        public TradeDeal Deal;
        public int Expires;
    }

    /// <summary>A trade: what the proposer gives and asks. Specials are lent for <see cref="CampaignRules.LeaseTurns"/>.</summary>
    public sealed class TradeDeal
    {
        public int GiveGold, GiveFood, AskGold, AskFood;
        /// <summary>Territory index whose special is lent, or -1.</summary>
        public int GiveSpecial = -1, AskSpecial = -1;
    }

    public sealed class Lease
    {
        public int Territory, Faction, Until;
    }

    public enum EventKind : byte
    {
        Greet, Income, Attack, Captured, Defended, Fortified, TradeAccepted, TradeRefused, PactMade, PactRefused,
        PactBroken, Betrayed, WarDeclared, PeaceMade, HelpGiven, HelpRefused, Offer, Eliminated, GangUp, Won, Lost, TurnStart,
        Discovered,
    }

    /// <summary>
    /// One thing that happened, for the campaign screen: who did it (Faction), to whom (Other, -1 for none or
    /// unclaimed land), where (Territory, -1 for none), an amount, and the key of the leader's line to show
    /// ("greet", "trade", "pact", "betray", "war", "win", "lose", "taunt"; empty for none), spoken by Speaker.
    /// </summary>
    public struct CampaignEvent
    {
        public int Turn;
        public EventKind Kind;
        public int Faction, Other, Territory, Amount;
        public string Quote;
        public int Speaker;
    }
}
