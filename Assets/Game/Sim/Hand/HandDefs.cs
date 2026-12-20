using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The Sheriff's Hand: the "hand" block of defs.json, the four powers a player aims with the mouse. A missing block
    /// turns them off. Prices are whole units, ticks are match ticks (ten a second), distances and radii are milli-tiles.
    /// Every number is a first guess, to be tuned by batch.
    /// </summary>
    [Serializable]
    public sealed class HandRules
    {
        public string name;
        /// <summary>Ground counts as seen within this distance of one of the side's living units or finished buildings.</summary>
        public int sightRange;
        public PatchUpRules patchUp;
        public DynamiteRules dynamite;
        public BugleRules bugle;
        public LastRoundRules lastRound;
        /// <summary>What the bot counts by, at every level.</summary>
        public HandBotSense botSense;
        /// <summary>How the bot uses the powers at each of its levels; the entry "normal" stands in for a level with none.</summary>
        public List<HandBotLevel> bots;
    }

    /// <summary>Patch Up: heals the side's heroes in a small circle by a flat amount and a percent of their full health.</summary>
    [Serializable]
    public sealed class PatchUpRules
    {
        public string name, text;
        public int costFood, cooldownTicks, radius, healFlat, healPercent;
    }

    /// <summary>Dynamite Drop: lands after fuseTicks and hurts the enemy's heroes and fighters in the circle, no building.</summary>
    [Serializable]
    public sealed class DynamiteRules
    {
        public string name, text;
        public int costWood, cooldownTicks, radius, fuseTicks;
        public int heroFlat, heroPercent, fighterFlat, fighterPercent;
        /// <summary>A hero that means to step out starts this many ticks after the mark appears, and walks this far past its edge.</summary>
        public int noticeTicks, stepMargin;
        /// <summary>The chance, in percent, that a hero steps out: by stance (Bold, Steady, Careful), shifted by its
        /// personality and raised when its health is below weakHpPercent.</summary>
        public List<int> stepPercent;
        public List<HandTemper> tempers;
        public int weakHpPercent, weakStepPercent;
    }

    /// <summary>How a personality shifts the chance of stepping out of a Dynamite mark.</summary>
    [Serializable]
    public sealed class HandTemper
    {
        public string id;
        public int percent;
    }

    /// <summary>Bugle: the side's heroes within hearRange of the mark ride to it for rideTicks, past what they were shooting at.</summary>
    [Serializable]
    public sealed class BugleRules
    {
        public string name, text;
        public int cooldownTicks, hearRange, rideTicks;
        /// <summary>A rider this close to the mark has arrived, and fights as usual from there.</summary>
        public int arriveRange;
    }

    /// <summary>Last Round: a dead hero gets up at its Town Hall at once, for gold; its next wait is nextWaitTicks longer.</summary>
    [Serializable]
    public sealed class LastRoundRules
    {
        public string name, text;
        public int costGold, costGoldPerLevel, worthPercent, cooldownTicks, nextWaitTicks;
    }

    /// <summary>What a bot counts by: how near an enemy makes a fight, what a Dynamite mark is worth by whom it catches
    /// (a hero, more when the blast would finish it, more when it stands and fights; a fighter), and how short a wait is
    /// still worth a Last Round while the town is under attack.</summary>
    [Serializable]
    public sealed class HandBotSense
    {
        public int fightRange, heroWorth, finishWorth, standingWorth, fighterWorth, siegeWaitTicks;
    }

    /// <summary>How well a bot of one level plays the powers.</summary>
    [Serializable]
    public sealed class HandBotLevel
    {
        public string id;
        /// <summary>It looks for a use every this many ticks, and takes a good one only this often.</summary>
        public int everyTicks, chancePercent;
        /// <summary>It keeps this much in stock, whole units, when it pays for a power.</summary>
        public int reserveFood, reserveWood, reserveGold;
        /// <summary>Patch Up: for a hero in a fight below this health.</summary>
        public int patchBelowPercent;
        /// <summary>Dynamite: the least a mark must be worth (see <see cref="HandBotSense"/>; standingWorth counts only for
        /// a level that reads it), and how many tiles it misses by.</summary>
        public int dynamiteScore, aimErrorTiles;
        public bool readsStanding;
        /// <summary>Bugle: called when this many more heroes would come to one that is outnumbered (0: never).</summary>
        public int bugleHelpers;
        /// <summary>Last Round: only for a hero with at least this long left to wait, or with the town under attack.</summary>
        public int lastRoundWaitTicks;
    }

    public enum HandPower : byte { PatchUp, Dynamite, Bugle, LastRound }

    /// <summary>Why a power was refused, in the order the rules look.</summary>
    public enum HandResult : byte { Ok, NotHere, Cooling, NoHero, NotDead, CannotAfford, OutOfMap, OutOfSight, NobodyHurt, NobodyHears }

    /// <summary>The player uses a power: at a tile, or (Last Round) on the hero in this slot of its team.</summary>
    public sealed class UseHand : Command
    {
        public HandPower Power;
        public TilePos At;
        public int Hero;
    }

    /// <summary>A stick of dynamite on its way down.</summary>
    public sealed class HandFuse
    {
        public int Owner;
        public Vec2i At;
        public int LitTick, BlowTick;
        /// <summary>Bit i: hero i of <see cref="MatchState.Heroes"/> means to step out of the mark.</summary>
        public int Steppers;
    }

    public enum HandEventKind : byte { Used, Blast }

    /// <summary>One use of a power, or one blast. Heroes: how many it healed, hit or called; Amount: the health given back,
    /// the fighters hit or the gold paid; Killed: heroes the blast finished.</summary>
    public sealed class HandEvent
    {
        public int Tick, Player;
        public HandEventKind Kind;
        public HandPower Power;
        public Vec2i At;
        public int Hero = -1;
        public int Heroes, Amount, Killed;
    }

    /// <summary>What the Sheriff's Hand keeps. Untouched, and out of the checksum, in a match without it.</summary>
    public sealed class HandState
    {
        public const int Powers = 4;

        public bool On;
        /// <summary>Per player and power (player x 4 + power): ticks until it is ready, and times used.</summary>
        public int[] Cooldown = new int[0], Uses = new int[0];
        public List<HandFuse> Fuses = new List<HandFuse>();
        /// <summary>Per player: the bugle's ticks left, where it called, and a bit per hero that heard it.</summary>
        public int[] BugleTicks = new int[0], Riders = new int[0];
        public Vec2i[] BugleAt = new Vec2i[0];
        /// <summary>Per hero: ticks its next wait is longer by.</summary>
        public int[] Owed = new int[0];

        /// <summary>Recent events, bounded: event number n (from the match start) is Events[n - Dropped] while n >= Dropped.</summary>
        public List<HandEvent> Events = new List<HandEvent>();
        public int Dropped;
        public const int Keep = 64;
        public int Total => Dropped + Events.Count;

        public void Add(HandEvent e)
        {
            Events.Add(e);
            if (Events.Count < 2 * Keep) return;
            Events.RemoveRange(0, Events.Count - Keep);
            Dropped += Keep;
        }

        // The blasts of this tick and the heroes each hit, from the damage to the count of the fallen (the same tick).
        [NotSaved] internal List<HandEvent> Blasts = new List<HandEvent>();
        [NotSaved] internal List<int> BlastHeroes = new List<int>();
    }
}
