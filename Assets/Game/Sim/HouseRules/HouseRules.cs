using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The "houseRules" block of defs.json: the core game's numbers. (Its name, like the ones below, is from when
    /// the core game was one of several rules a match could be set up with; old saves have them.)</summary>
    [System.Serializable]
    public class HouseRulesDef
    {
        public StreamRules stream;
    }

    public enum HouseRuleEventKind : byte { HeroArea, TrapBlast, RelicTaken, RelicHome, Converted, TrainIn, InJail, PrisonBreak, BoardPicked, Stampede, Revived, Roar, ScrapBlast,
        /// <summary>A hero's item went off by itself (Hero; Gold: the item's index): a burst, a spell shield, stasis or a shield.</summary>
        ItemFired,
        BoardStrike, GalleryOpen, GalleryUp, GalleryRazed, BargainOffered, BargainStruck, BargainDue,
        /// <summary>A pair of good neighbours did something (Gold: the pair): soldiers from its door, a chest of gold or a first hit, At where.</summary>
        Neighbour }

    /// <summary>Something the core game did, for the log and the view. In the checksum by count only.</summary>
    public struct HouseRuleEvent
    {
        public int Tick;
        public HouseRuleEventKind Kind;
        /// <summary>The town it is about.</summary>
        public int Player;
        /// <summary>Index of the hero it is about (for some kinds the trail), or -1.</summary>
        public int Hero;
        /// <summary>A number that goes with the kind: how many came, which item, bargain, pick or pair of neighbours.</summary>
        public int Gold;
        public Vec2i At;
    }

    /// <summary>What the core game keeps (see <see cref="Stream"/>). Untouched, and out of the checksum, in a match of the old game.</summary>
    public sealed class HouseRuleState
    {
        /// <summary>This match plays the core game (see <see cref="Stream.On(MatchState)"/>); known from its setup, also after a load.</summary>
        [NotSaved] public bool Core;

        /// <summary>Recent events, bounded like StormState.Events: event number n is Events[n - Dropped] while n >= Dropped.</summary>
        public List<HouseRuleEvent> Events = new List<HouseRuleEvent>();
        public int Dropped;
        public const int Keep = 64;
        public int Total { get { return Dropped + Events.Count; } }

        // The soldier stream (see Stream)
        public List<StreamPost> Posts = new List<StreamPost>();
        /// <summary>Per player: the trail everything goes down, the ticks that lasts and the wait for the next time.</summary>
        public int[] AllLane = new int[2], AllTicks = new int[2], AllWait = new int[2];
        public List<Hawk> Hawks = new List<Hawk>();
        /// <summary>Soldier upgrades: done (player * 1000 + upgrade) and being researched.</summary>
        [SaveDef(DefList.Upgrade)] public List<int> Upgraded = new List<int>();
        public List<UpgradeJob> Researching = new List<UpgradeJob>();
        /// <summary>Per hero: the percent the soldiers beside it add, its buff (-1 none) and the ticks that lasts.</summary>
        public int[] HeroHelp = new int[0], BuffOf = new int[0], BuffTicks = new int[0];
        public SpoilSide[] Spoils = new SpoilSide[0];
        public bool GhostCame;
        /// <summary>The risen Red Ghost: its unit id (0 none), the ticks it has stood unfought, the trail it charges down (-1 not yet) and whose town it charges.</summary>
        public int GhostId, GhostStill, GhostLane = -1, GhostFoe = -1;
        // Soldiers' quicker march from High noon: copies of their defs (see StreamLate.Hasty).
        [NotSaved] internal Dictionary<UnitDef, UnitDef> Haste;
        [NotSaved] internal int HastePercent;
        /// <summary>Per player: ticks until its broken wall can be rebuilt.</summary>
        public int[] WallWait = new int[2];
        /// <summary>Per player: the id of its free soldier building; 0 while it has none.</summary>
        public int[] FreeBuilding = new int[2];
        /// <summary>Per hero: ticks until its second ability and its next charge (see StreamHeroes); the charges down.</summary>
        public int[] AreaWait = new int[0], TrapWait = new int[0];
        public List<HeroTrap> Traps = new List<HeroTrap>();
        // The core game's University, Monastery, Railroad Station and Jail (see StreamPlaces)
        public List<Relic> Relics = new List<Relic>();
        public List<Jailed> Jailed = new List<Jailed>();
        /// <summary>Per player: the trail its train goes down (-1 the weakest) and the ticks to the next train.</summary>
        public int[] TrainLane = new int[2], TrainWait = new int[2];
        /// <summary>Per player: the squad path card (-1 none yet) and the tick the squad asked for it (see StreamSquadPath).</summary>
        public int[] Squad = { -1, -1 }, SquadAsked = { -1, -1 };
        /// <summary>The build board (see BuildBoard), per player: the build, the Town and Boomtown sides (-1 none yet), the
        /// points earned, the soldiers sent (for squads) and the ticks toward the next stampede.</summary>
        [SaveDef(DefList.Build)] public int[] BoardPick = { -1, -1 };
        public int[] BoardTown = { -1, -1 }, BoardBoom = { -1, -1 }, BoardEarned = new int[2], BoardSent = new int[2], BoardStampede = new int[2];
        /// <summary>Perks bought (player * 1000 + perk); soldiers that came back once (unit ids) and those waiting to.</summary>
        [SaveDef(DefList.Perk)] public List<int> BoardPerks = new List<int>();
        public List<int> BoardRevived = new List<int>();
        public List<Revival> BoardRevivals = new List<Revival>();
        /// <summary>The Glacians' galleries and the Hag Covens' bargains (see StreamDeep).</summary>
        public DeepState Deep = new DeepState();
        /// <summary>Per player, for the balance report: machines that went off (Orcs), Groves planted and lost and the health they gave back (Elves).</summary>
        public int[] Blown = new int[2], GrovesPlanted = new int[2], GrovesFelled = new int[2], GroveHealed = new int[2];

        /// <summary>What items put on units, the hits they deal (see StreamItemEffects), and per player the physical and the magic damage its heroes took.</summary>
        public List<ItemMark> ItemMarks = new List<ItemMark>();
        public List<ItemHit> ItemHits = new List<ItemHit>();
        public int[] HeroHurt = new int[4];

        /// <summary>Good neighbours (see StreamNeighbours), per player: ticks until its houses answer enemies in town again. The links are found again from the buildings.</summary>
        public int[] RaidWait = new int[2];
        [NotSaved] internal List<NeighbourLink> Links;
        [NotSaved] internal ulong LinksKey;

        internal void Add(HouseRuleEvent e)
        {
            Events.Add(e);
            if (Events.Count < 2 * Keep) return;
            Events.RemoveRange(0, Events.Count - Keep);
            Dropped += Keep;
        }
    }
}
