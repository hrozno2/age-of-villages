using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Hag Covens: one Bargain in the ledger: a boon and its price, both for the rest of the match. Every number is a
    /// percent added unless it says otherwise; 0 changes nothing. With needsHero the xp, respawn, damage and bleed
    /// numbers are the one signing hero's, else the whole team's.
    /// </summary>
    [Serializable]
    public sealed class BargainDef
    {
        public string id, name;
        /// <summary>What the town gets and what it pays, in plain words with every number in them.</summary>
        public string boon, price;
        public bool needsHero;
        public int heroDamagePercent;
        /// <summary>Percent of its max health a hero in a fight loses each second; it never takes the last point.</summary>
        public int heroBleedPercent;
        public int heroXpPercent, heroRespawnPercent;
        /// <summary>Fighters more in every wave: each 100 gathered is one more fighter, free.</summary>
        public int wavePercent;
        public int fighterHpPercent, fighterDamagePercent, fighterCostPercent;
        /// <summary>Gold the town gets when one of its wave fighters falls, on top of the race's own.</summary>
        public int fallenGold;
        public int towerDamagePercent, haulerSpeedPercent;
        /// <summary>Gold paid out on signing.</summary>
        public int goldNow;
        /// <summary>A beast walks a lane for the town, and each time one sets out that wave stays home.</summary>
        public bool beast;
        /// <summary>How much the bot wants it; 0 never. Plus bargains.botFocusBonus when its team's focus is one of botFocuses.</summary>
        public int botRank;
        public List<string> botFocuses;
    }

    /// <summary>Hag Covens: the "bargains" block of defs.json. A missing block turns the mechanic off.</summary>
    [Serializable]
    public sealed class BargainRules
    {
        public string race, name, cardText;
        /// <summary>The Ledger House, where Bargains are read and signed; it joins the building defs at match start.</summary>
        public BuildingDef ledger;
        public int maxBargains, offers;
        /// <summary>Ticks after a signing before the ledger opens again, and ticks an unsigned page lies open before it turns.</summary>
        public int signWaitTicks, pageTicks;
        public List<BargainDef> list;

        // The beast.
        public string beastUnit;
        public int beastHp, beastDamage;
        /// <summary>Ticks after a beast falls before the next may set out (with the first wave due after that).</summary>
        public int beastReturnTicks;

        // Black water: a ford, a pond or the ground by the Ledger House turns to bog.
        public string blackWaterName;
        public int blackWaterRadius, blackWaterTicks, blackWaterCooldownTicks, blackWaterCostGold, blackWaterSpeedPercent;
        /// <summary>Tiles from the aim to water or a ford; from it to the Ledger House on dry ground; and from it to one of the town's units.</summary>
        public int blackWaterShoreTiles, blackWaterLedgerTiles, blackWaterReachTiles;

        // Called In: the richest hurt enemy hero is dragged to the hall's doorstep.
        public string calledInName;
        public int calledInHpPercent, calledInCostGold, calledInCooldownTicks, calledInStunTicks;

        // The bot.
        public int botLedgerFromTicks, botReserveGold, botFocusBonus, botPoolUnits;
        /// <summary>Hero roles, best first, that the bot lets sign a hero's Bargain. The carry never does.</summary>
        public List<string> botSigners;
    }

    public sealed class SignedBargain
    {
        public int Owner;
        /// <summary>Index into bargains.list.</summary>
        public int Bargain;
        /// <summary>The signing hero's team slot, or -1.</summary>
        public int Hero = -1;
        public int Tick;
    }

    public sealed class BlackPool
    {
        public int Owner;
        public TilePos At;
        public int TicksLeft;
    }

    /// <summary>Hag Covens: what the ledger keeps. Empty in a match without the race.</summary>
    public sealed class BargainState
    {
        /// <summary>Per player: plays the Bargain. Empty when nobody does.</summary>
        public bool[] Plays = new bool[0];
        /// <summary>bargains.offers per player: indexes into bargains.list, or -1.</summary>
        public int[] Offer = new int[0];
        public int[] PageTicks = new int[0], SignWait = new int[0], WaterWait = new int[0], CallWait = new int[0];
        /// <summary>Per player: hundredths of a free fighter gathered so far.</summary>
        public int[] Extra = new int[0];
        /// <summary>Per player: the living beast's unit id or 0, ticks before another may set out, heroes called in so far.</summary>
        public int[] BeastId = new int[0], BeastWait = new int[0], Called = new int[0];
        public List<SignedBargain> Signed = new List<SignedBargain>();
        public List<BlackPool> Pools = new List<BlackPool>();

        // Caches.
        /// <summary>Per map tile: 0, or 1 + the player whose black water it is.</summary>
        [NotSaved] internal byte[] PoolAt;
        [NotSaved] public int PoolsDrawn = -1;
        [NotSaved] internal int LedgerDef = -2;
    }

    /// <summary>Why a signing, Black water or Called In was refused.</summary>
    public enum BargainResult { Ok, NotYours, NoLedger, NotOffered, AllSigned, NeedsHero, Cooling, OutOfMap, NoWater, TooFar, NoTarget, CannotAfford }

    /// <summary>Hag Covens: signs an offered Bargain for good (see <see cref="Bargains.CheckSign"/>). Hero is the signing hero's team slot, for a Bargain that needs one.</summary>
    public sealed class SignBargain : Command
    {
        public int Bargain;
        public int Hero = -1;
    }

    /// <summary>Hag Covens: turns the water round the tile black (see <see cref="Bargains.CheckWater"/>).</summary>
    public sealed class BlackWater : Command
    {
        public TilePos At;
    }

    /// <summary>Hag Covens: calls the debt of the richest hurt enemy hero (see <see cref="Bargains.CheckCall"/>).</summary>
    public sealed class CallIn : Command
    {
    }
}
