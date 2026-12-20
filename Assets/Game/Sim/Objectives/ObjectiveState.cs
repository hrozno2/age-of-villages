using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    public enum ObjectiveKind : byte { None, Wells, Wagon, Storm, Outlaw, Relic, Herd }

    /// <summary>Idle: between rounds. Warning: announced, heroes on their way. Active: being fought over.</summary>
    public enum ObjectivePhase : byte { Off, Idle, Warning, Active }

    /// <summary>What the view hears about (see <see cref="ObjectiveState.Events"/>).</summary>
    public enum ObjectiveEventKind : byte
    {
        /// <summary>A round is coming (the warning starts). Value: ticks to its start.</summary>
        Announce,
        /// <summary>The round has started.</summary>
        Start,
        /// <summary>Something changed hands or passed a mark: Player gained it, Value is the site (or the permille reached).</summary>
        Progress,
        /// <summary>The round is settled: Player won it (-1: nobody). Value: the reward percent.</summary>
        Won,
        /// <summary>A reward landed: the relic's shot (Value damage, Target building id), units joined (Value count), and so on.</summary>
        Reward,
        /// <summary>A random event began (Value: index into events.kinds; Player: the side it is about, -1 both).</summary>
        EventStart,
        /// <summary>A random event ended (Value: its kind; Player: who came out of it ahead, -1 nobody).</summary>
        EventEnd,
    }

    /// <summary>One thing the objectives did, for the HUD and the cinematics. In the checksum.</summary>
    public struct ObjectiveEvent
    {
        public int Tick;
        public ObjectiveEventKind Kind;
        /// <summary>Index into the objectives (or, for events, into events.kinds).</summary>
        public int Objective;
        public int Round, Player, Value;
        /// <summary>Where it happened (milli-tiles).</summary>
        public Vec2i Pos;
        /// <summary>A unit, hero index or building id it concerns; 0 / -1 for none.</summary>
        public int Target;
    }

    /// <summary>
    /// A place being fought over: a well, the beacon, the dig site, the payroll wagon, the outlaw or the herd. One shape
    /// for all; each kind uses the fields it needs.
    /// </summary>
    public sealed class ObjectiveZone
    {
        public Vec2i Pos;
        /// <summary>The side that holds it, or -1.</summary>
        public int Owner = -1;
        /// <summary>Capture: ticks of uncontested presence toward Capturer.</summary>
        public int Progress;
        public int Capturer = -1;
        /// <summary>The outlaw: hit points, the shot's cooldown and the hero that hit him last (index, -1 none).</summary>
        public int Hp, MaxHp, Cooldown, LastHit = -1;
        /// <summary>A mover (wagon, herd): milli-tiles along its path, and the path's ends.</summary>
        public int Along, Length;
        public Vec2i From, To;
        /// <summary>Living heroes of each side within the radius, last tick (for the view and the AI).</summary>
        public int Present0, Present1;
    }

    /// <summary>A timed effect of a reward or an event.</summary>
    public enum ObjectiveEffectKind : byte { CreepBoost, Thirst, TowerBlind, HeroDamage, Slow, FastRespawn, Drought, Wanted }

    public sealed class ObjectiveEffect
    {
        public ObjectiveEffectKind Kind;
        /// <summary>The side it is about (-1: everyone).</summary>
        public int Player;
        public int Ticks, Percent;
        /// <summary>Wanted: the hero index; Drought: food still to drain (milli).</summary>
        public int Target;
        /// <summary>Wanted: the deaths the hero had when the poster went up.</summary>
        public int Mark;
        /// <summary>Wanted: the bounty (gold) paid on him.</summary>
        public int Amount;
    }

    /// <summary>A unit an objective gave a side, and when it leaves.</summary>
    public sealed class ObjectiveSpawn
    {
        public int UnitId, Ticks;
    }

    /// <summary>A random event of this match: which kind, when, and how it stands.</summary>
    public sealed class ObjectiveRandomEvent
    {
        /// <summary>Index into events.kinds.</summary>
        public int Kind;
        public int Tick;
        public bool Started, Done;
        public int Ticks;
        /// <summary>The side it is about, the hero it is about (index), the item the merchant carries.</summary>
        public int Player = -1, Hero = -1, Item = -1;
        /// <summary>A place (merchant, strike, deserters) and capture there.</summary>
        public Vec2i Pos;
        public int Progress, Capturer = -1;
    }

    /// <summary>
    /// The objectives lane's whole state (see <see cref="ObjectiveSystem"/>); a plain-data part of MatchState, saved by
    /// the snapshot and in the checksum while On. Off (the default) for every match whose setup names no objective.
    /// </summary>
    public sealed class ObjectiveState
    {
        public bool On;
        /// <summary>Index into the objectives; -1 for an events-only match.</summary>
        public int Objective = -1;
        public bool EventsOn;
        public ObjectivePhase Phase;
        /// <summary>Rounds started so far; the current one while Warning or Active.</summary>
        public int Round;
        /// <summary>Tick the next (or current) round starts, and the tick it ends at the latest.</summary>
        public int NextStart, EndsAt;
        /// <summary>The objective's own generator (seeded from the match seed); the match's Rng is never touched.</summary>
        public uint Rng = 1;
        /// <summary>Per side: heroes the player sends (-1: the defs' number), rounds won, and the slots sent this round (bits).</summary>
        public int[] Commit = { -1, -1 }, Wins = new int[2], Sent = new int[2];
        /// <summary>Per side: how near it is to winning the round, 0..1000 (for the bars).</summary>
        public int[] Bar = new int[2];
        /// <summary>Per side, kind-specific score: water held (wells), channel (relic), damage dealt (outlaw).</summary>
        public int[] Score = new int[2];
        /// <summary>Wagon: the side escorting it. Outlaw: his name's index. Wells: ticks both wells have been one side's.</summary>
        public int Escort = -1, Name = -1, BothHeld;
        public int LastWinner = -1;
        /// <summary>
        /// Big fights (setup "fights"): every round draws its own objective from the map's fitting ones, each once before any
        /// comes again. Objective is then the next (or current) round's, Bag the ones still to come, NextSite the site the next
        /// one takes (-1: its first), Last and LastPercent the round settled last and what share of its reward it paid, SettledAt
        /// when. A side's Commit is for one round. All of it is in the checksum while Rotates.
        /// </summary>
        public bool Rotates;
        public List<int> Bag = new List<int>();
        public int NextSite = -1, Last = -1, LastPercent, SettledAt = -1;
        public List<ObjectiveZone> Zones = new List<ObjectiveZone>();
        public List<ObjectiveEffect> Effects = new List<ObjectiveEffect>();
        public List<ObjectiveSpawn> Spawned = new List<ObjectiveSpawn>();
        public List<ObjectiveRandomEvent> Schedule = new List<ObjectiveRandomEvent>();
        /// <summary>Per hero (index in s.Heroes): ticks until it may hit the outlaw again.</summary>
        public int[] HeroCooldown = new int[0];
        /// <summary>The last unit id looked at for wave boosts.</summary>
        public int SeenUnitId;
        /// <summary>Bounded like the train's: event n is Events[n - Dropped] while n >= Dropped.</summary>
        public List<ObjectiveEvent> Events = new List<ObjectiveEvent>();
        public int Dropped;

        // Each hero's living unit, cached once a tick (rebuilt from Units, so neither saved nor checksummed).
        [NotSaved] internal Unit[] HeroUnits;
        [NotSaved] internal int HeroUnitsTick = -1;

        internal const int MaxEvents = 64;

        internal void Add(ObjectiveEvent e)
        {
            Events.Add(e);
            if (Events.Count > MaxEvents) { Events.RemoveAt(0); Dropped++; }
        }

        internal int Next(int max)
        {
            uint x = Rng == 0 ? 1u : Rng;
            x ^= x << 13; x ^= x >> 17; x ^= x << 5;
            Rng = x;
            return max <= 1 ? 0 : (int)(x % (uint)max);
        }
    }
}
