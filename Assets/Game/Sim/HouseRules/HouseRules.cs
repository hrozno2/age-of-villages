using System.Collections.Generic;
using System.Text;

namespace AgeOfVillages.Sim
{
    /// <summary>The house rules the game knows, as bits: a match can play any mix of them.</summary>
    [System.Flags]
    public enum HouseRule : byte { None = 0, GoldRush = 1, BountyBoard = 2, Eclipse = 4, Stream = 8 }

    public enum HouseRuleEventKind : byte { SackDropped, SackPicked, SackBanked, SackLost, Posted, TornDown, Claimed, FreeStepUsed, HeroArea, TrapBlast, Converted, TrainIn, BoardPicked, Stampede, Revived, Roar, ScrapBlast,
        /// <summary>A hero's item went off by itself (Hero; Gold: the item's index): a burst, a spell shield, stasis or a shield.</summary>
        ItemFired,
        BoardStrike, GalleryOpen, GalleryUp, GalleryRazed, BargainOffered, BargainStruck, BargainDue,
        /// <summary>A pair of good neighbours did something (Gold: the pair): soldiers from its door, a chest of gold or a first hit, At where.</summary>
        Neighbour,
        /// <summary>The Last Stand: a town bought its soldiers' power (Gold 0) or cast its spell (Gold 1), Hero: the trail.</summary>
        LastStand }

    /// <summary>Something a house rule did, for the log and the view. In the checksum by count only.</summary>
    public struct HouseRuleEvent
    {
        public int Tick;
        public HouseRuleEventKind Kind;
        /// <summary>The town it is about: who dropped, picked or banked the sack, whose hero is marked, who claimed. -1 for none.</summary>
        public int Player;
        /// <summary>Index of the hero it is about, or -1.</summary>
        public int Hero;
        /// <summary>Whole gold, for a sack.</summary>
        public int Gold;
        public Vec2i At;
    }

    /// <summary>The house rules' mutable state. Untouched, and out of the checksum, in a match that plays none.</summary>
    public sealed class HouseRuleState
    {
        /// <summary>The <see cref="HouseRule"/> bits this match plays.</summary>
        public int On;

        // Gold Rush Fever
        public List<GoldSack> Sacks = new List<GoldSack>();
        public List<SackErrand> Errands = new List<SackErrand>();
        public int NextSackId = 1;
        /// <summary>Per player: milli-gold its haulers have banked out of sacks.</summary>
        public int[] Banked = new int[2];

        // The Bounty Board
        /// <summary>The tick of the next posting.</summary>
        public int NextPosting;
        /// <summary>Per player: the index of its marked hero, or -1, and the ticks its mark stays up.</summary>
        public int[] Marked = { -1, -1 }, MarkTicks = new int[2];
        /// <summary>Per player: free upgrade steps waiting, and bounties claimed so far.</summary>
        public int[] FreeSteps = new int[2], Claimed = new int[2];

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
        /// <summary>Upgrades: done (player * 1000 + upgrade) and being researched.</summary>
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
        /// <summary>Per player: the id of its free first camp; 0 while it has none.</summary>
        public int[] FreeCamp = new int[2];
        /// <summary>Per hero: ticks until its second ability and its next charge (see StreamHeroes); the charges down.</summary>
        public int[] AreaWait = new int[0], TrapWait = new int[0];
        public List<HeroTrap> Traps = new List<HeroTrap>();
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
        /// <summary>The powers of Death March (see StreamLastStand).</summary>
        public LastStandState LastStand = new LastStandState();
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

        // Eclipse: which tiles are lit, derived from the buildings at the start of each tick (see Eclipse.Step).
        [NotSaved] internal byte[] Lit;
        [NotSaved] internal long LitKey;

        internal void Add(HouseRuleEvent e)
        {
            Events.Add(e);
            if (Events.Count < 2 * Keep) return;
            Events.RemoveRange(0, Events.Count - Keep);
            Dropped += Keep;
        }
    }

    /// <summary>
    /// House rules: optional rules a match is set up with (<see cref="MatchSetup.HouseRules"/>), the same for both towns.
    /// Gold Rush Fever (<see cref="GoldRush"/>), the Bounty Board (<see cref="BountyBoard"/>) and the Eclipse
    /// (<see cref="AgeOfVillages.Sim.Eclipse"/>). A match without any plays exactly as before and adds nothing to the
    /// checksum. The pick travels as text: the rules' ids joined by "+", in the order of the enum.
    /// </summary>
    public static class HouseRules
    {
        public const string GoldRushId = "gold_rush", BountyBoardId = "bounty_board", EclipseId = "eclipse";
        public const char Separator = '+';
        static readonly string[] Ids = { GoldRushId, BountyBoardId, EclipseId, Stream.Id };

        /// <summary>The rule with this id, or None.</summary>
        public static HouseRule Parse(string id)
        {
            for (int i = 0; i < Ids.Length; i++) if (Ids[i] == id) return (HouseRule)(1 << i);
            return HouseRule.None;
        }

        /// <summary>The rules a pick names, as bits; ids nobody knows (or that the defs do not have) are left out.</summary>
        public static HouseRule Read(GameDefs d, string pick)
        {
            var on = HouseRule.None;
            if (string.IsNullOrEmpty(pick) || d == null || d.houseRules == null) return on;
            foreach (var part in pick.Split(Separator))
            {
                var rule = Parse(part.Trim());
                if (rule != HouseRule.None && Def(d, rule) != null) on |= rule;
            }
            return on;
        }

        /// <summary>The bits as a pick ("gold_rush+eclipse"); null for none.</summary>
        public static string Write(HouseRule on)
        {
            string text = null;
            for (int i = 0; i < Ids.Length; i++)
                if (((int)on & (1 << i)) != 0) text = text == null ? Ids[i] : text + Separator + Ids[i];
            return text;
        }

        /// <summary>The pick as this game writes it (known ids once each, in order); null for none.</summary>
        public static string Canonical(GameDefs d, string pick) { return Write(Read(d, pick)); }

        /// <summary>The rule's entry in the data, or null when the data does not have the rule or its numbers.</summary>
        public static HouseRuleDef Def(GameDefs d, HouseRule rule)
        {
            var r = d == null ? null : d.houseRules;
            if (r == null || r.rules == null) return null;
            if (rule == HouseRule.GoldRush && r.goldRush == null) return null;
            if (rule == HouseRule.BountyBoard && r.bounty == null) return null;
            if (rule == HouseRule.Eclipse && r.eclipse == null) return null;
            if (rule == HouseRule.Stream && r.stream == null) return null;
            for (int i = 0; i < r.rules.Count; i++) if (r.rules[i] != null && Parse(r.rules[i].id) == rule) return r.rules[i];
            return null;
        }

        /// <summary>Whether the match plays this rule.</summary>
        public static bool On(MatchState s, HouseRule rule) { return (s.HouseRules.On & (int)rule) != 0; }

        /// <summary>Whether the match plays any.</summary>
        public static bool Any(MatchState s) { return s.HouseRules.On != 0; }

        /// <summary>Called at the end of CreateState.</summary>
        internal static void Init(MatchState s, GameDefs d, MatchSetup setup)
        {
            s.HouseRules = new HouseRuleState { On = (int)Read(d, setup != null ? setup.HouseRules : null) };
            int n = s.Players.Length;
            if (n > 2)
            {
                var st = s.HouseRules;
                st.Banked = new int[n]; st.Marked = new int[n]; st.MarkTicks = new int[n]; st.FreeSteps = new int[n]; st.Claimed = new int[n];
                for (int p = 0; p < n; p++) st.Marked[p] = -1;
            }
            if (On(s, HouseRule.Stream)) Stream.Init(s, d);
            if (On(s, HouseRule.BountyBoard)) s.HouseRules.NextPosting = d.houseRules.bounty.firstTick;
        }

        /// <summary>At the start of every tick, right after the commands.</summary>
        internal static void Step(MatchState s, GameDefs d)
        {
            if (s.HouseRules.On == 0) return;
            if (On(s, HouseRule.Eclipse)) Eclipse.Step(s, d);
            if (On(s, HouseRule.Stream)) StreamNeighbours.Refresh(s, d);
            if (On(s, HouseRule.GoldRush)) GoldRush.Step(s, d);
            if (On(s, HouseRule.BountyBoard)) BountyBoard.Step(s, d);
        }

        /// <summary>At the end of every tick: what the next tick's commands and bots read is up to date (and the same after a load).</summary>
        internal static void EndStep(MatchState s, GameDefs d)
        {
            if (On(s, HouseRule.Eclipse)) Eclipse.Step(s, d);
            if (On(s, HouseRule.Stream)) StreamNeighbours.Refresh(s, d);
        }

        /// <summary>A hero was killed in a fight (its killer is credited already): it leaves gold, and its bounty is paid.</summary>
        internal static void HeroDown(MatchState s, GameDefs d, HeroState h, Vec2i at)
        {
            if (s.HouseRules.On == 0) return;
            if (On(s, HouseRule.GoldRush)) GoldRush.HeroDown(s, d, h, at);
            if (On(s, HouseRule.BountyBoard)) BountyBoard.HeroDown(s, d, h, at);
            if (On(s, HouseRule.Stream)) BuildBoard.HeroDown(s, d, h); // the core game: the board's bounties
        }

        /// <summary>Adds the house rules' state to the checksum; nothing in a match that plays none.</summary>
        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = s.HouseRules;
            if (st.On == 0) return;
            h.Add(st.On); h.Add(st.Total);
            h.Add(st.NextSackId);
            h.Add(st.Sacks.Count);
            for (int i = 0; i < st.Sacks.Count; i++)
            {
                var k = st.Sacks[i];
                h.Add(k.Id); h.Add(k.Gold); h.Add(k.Ticks); h.Add(k.Hero); h.Add(k.Pos.X); h.Add(k.Pos.Y);
            }
            h.Add(st.Errands.Count);
            for (int i = 0; i < st.Errands.Count; i++)
            {
                var e = st.Errands[i];
                h.Add(e.Hauler); h.Add(e.Owner); h.Add(e.Sack); h.Add(e.Carry); h.Add(e.Hero); h.Add(e.At.X); h.Add(e.At.Y);
            }
            h.Add(st.NextPosting);
            if (On(s, HouseRule.Stream)) Stream.Checksum(s, ref h);
            for (int p = 0; p < st.Marked.Length; p++)
            {
                h.Add(st.Marked[p]); h.Add(st.MarkTicks[p]); h.Add(st.FreeSteps[p]); h.Add(st.Claimed[p]); h.Add(st.Banked[p]);
            }
        }

        /// <summary>The short names of the rules in a pick, joined by ", "; "None" for none.</summary>
        public static string Names(GameDefs d, string pick)
        {
            var on = Read(d, pick);
            string text = null;
            for (int i = 0; i < Ids.Length; i++)
                if (((int)on & (1 << i)) != 0) text = (text == null ? "" : text + ", ") + Def(d, (HouseRule)(1 << i)).shortName;
            return text ?? "None";
        }

        /// <summary>
        /// What a rule does in plain words with the data's numbers, changes apart by "; ": the menu, the HUD and the
        /// rules read the same fields, so they cannot disagree. Empty for a rule the data does not have.
        /// </summary>
        public static string Effects(GameDefs d, HouseRule rule)
        {
            if (Def(d, rule) == null) return "";
            var sb = new StringBuilder();
            var r = d.houseRules;
            switch (rule)
            {
                case HouseRule.GoldRush:
                    sb.Append("town gold ").Append(Signed(r.goldRush.townGoldPercent)).Append("; hero pay ").Append(Signed(r.goldRush.purseGoldPercent))
                        .Append("; a fallen hero leaves ").Append(r.goldRush.sackPursePercent).Append("% of its purse in a sack; either town's haulers can fetch it");
                    break;
                case HouseRule.BountyBoard:
                    sb.Append("from ").Append(Clock(r.bounty.firstTick)).Append(", every ").Append(Clock(r.bounty.everyTicks))
                        .Append(", each side's richest hero is Wanted; the kill pays a free upgrade");
                    break;
                case HouseRule.Eclipse:
                    sb.Append("night all match; ranged fighters and heroes ").Append(Signed(r.eclipse.rangedRangePercent))
                        .Append(" range in the dark; full range within ").Append(r.eclipse.litTiles).Append(" tiles of a working building");
                    break;
                case HouseRule.Stream:
                    sb.Append("no waves; each soldier building sends one soldier every ").Append(r.stream.everyTicks / WeatherSystem.TicksPerSecond)
                        .Append(" seconds down the trail you pick; the first one is free; a higher level sends stronger ones, and so does each enemy tower down on the trail");
                    break;
            }
            return sb.ToString();
        }

        static string Signed(int percent) { return (percent > 0 ? "+" : "") + percent + "%"; }

        static string Clock(int ticks)
        {
            int sec = ticks / WeatherSystem.TicksPerSecond;
            return sec / 60 + ":" + (sec % 60).ToString("00");
        }

        /// <summary>Checks the houseRules block's numbers; a missing block is fine (the game then has no house rules).</summary>
        public static void Validate(GameDefs d, List<string> errors)
        {
            var r = d.houseRules;
            if (r == null || r.rules == null || r.rules.Count == 0) return;
            int seen = 0;
            foreach (var x in r.rules)
            {
                var rule = x == null ? HouseRule.None : Parse(x.id);
                if (rule == HouseRule.None) { errors.Add("houseRules: '" + (x == null ? "" : x.id) + "' is no house rule the game knows"); continue; }
                if ((seen & (int)rule) != 0) errors.Add("houseRules '" + x.id + "' is listed twice");
                seen |= (int)rule;
                if (string.IsNullOrEmpty(x.name) || string.IsNullOrEmpty(x.shortName) || string.IsNullOrEmpty(x.blurb)) errors.Add("houseRules '" + x.id + "' needs a name, a shortName and a blurb");
            }
            var g = r.goldRush;
            if ((seen & (int)HouseRule.GoldRush) != 0)
            {
                if (g == null) errors.Add("houseRules.goldRush is missing");
                else
                {
                    if (g.townGoldPercent < 0 || g.townGoldPercent > 300 || g.purseGoldPercent < 0 || g.purseGoldPercent > 300) errors.Add("houseRules.goldRush: the gold percents must be 0 to 300");
                    if (g.sackPursePercent < 0 || g.sackPursePercent > 100 || g.sackMinGold < 1) errors.Add("houseRules.goldRush: sackPursePercent must be 0 to 100 and sackMinGold at least 1");
                    if (g.sackLifeTicks < 1 || g.maxSacks < 1) errors.Add("houseRules.goldRush: sackLifeTicks and maxSacks must be at least 1");
                    if (g.fetchTiles < 1 || g.fetchDangerTiles < 0) errors.Add("houseRules.goldRush: fetchTiles must be at least 1 and fetchDangerTiles not negative");
                }
            }
            var b = r.bounty;
            if ((seen & (int)HouseRule.BountyBoard) != 0)
            {
                if (b == null) errors.Add("houseRules.bounty is missing");
                else
                {
                    if (b.firstTick < 0 || b.everyTicks < 1 || b.markTicks < 1 || b.markTicks > b.everyTicks) errors.Add("houseRules.bounty: markTicks must be 1 to everyTicks, and firstTick not negative");
                    if (b.maxFreeSteps < 1 || b.huntReach < 0) errors.Add("houseRules.bounty: maxFreeSteps must be at least 1 and huntReach not negative");
                }
            }
            if ((seen & (int)HouseRule.Stream) != 0)
            {
                var t = r.stream;
                if (t == null) errors.Add("houseRules.stream is missing");
                else if (t.buildings == null || t.buildings.Count == 0) errors.Add("houseRules.stream.buildings must not be empty"); // some are added only when a match starts (wells, camps)
                else if (t.everyTicks < 1 || t.hawkApart < 1 || t.perBuilding < 1 || t.rewardPercent < 0 || t.gatherCount < 0 || t.gatherReach < 0 || t.allTicks < 1 || t.allWaitTicks < t.allTicks || t.noonTicks < 1 || t.noonSteps < 1 || t.noonDamagePercent < 0 || t.noonShieldPercent < 0 || t.deathMarchTicks <= t.noonTicks || t.deathMarchPercent < 100 || t.deathMarchGrowPercent < 0 || t.veinGold == null || t.veinGold.Count == 0 || t.fieldFood == null || t.fieldFood.Count == 0 || t.treePercent < 1 || t.groupTicks < 0 || t.lateTicks < t.groupTicks || (d.lane != null && d.lane.sundownTicks > 0 && t.noonTicks >= d.lane.sundownTicks)) errors.Add("houseRules.stream: everyTicks, hawkApart, perBuilding and allTicks must be at least 1, allWaitTicks no less than allTicks, rewardPercent not negative, noonTicks before sundown, noonSteps at least 1, noonDamagePercent and noonShieldPercent not negative, deathMarchTicks after noonTicks, deathMarchPercent at least 100, deathMarchGrowPercent not negative, veinGold and fieldFood an amount each, treePercent at least 1, lateTicks no less than groupTicks");
                if (t != null) { Stream.ValidateSquads(d, errors); BuildBoard.Validate(d, errors); BattleTwists.Validate(d, errors); StreamStats.Validate(d, errors); StreamItems.Validate(d, errors); StreamOrcs.Validate(d, errors); StreamElves.Validate(d, errors); StreamDeep.Validate(d, errors); StreamNeighbours.Validate(d, errors); StreamStone.Validate(d, errors); StreamLastStand.Validate(d, errors); } // the build board, the stats, the items and the peoples
            }
            var c = r.eclipse;
            if ((seen & (int)HouseRule.Eclipse) != 0)
            {
                if (c == null) errors.Add("houseRules.eclipse is missing");
                else
                {
                    if (c.rangedRangePercent > 0 || c.rangedRangePercent <= -90) errors.Add("houseRules.eclipse: rangedRangePercent must be above -90 and at most 0");
                    if (c.litTiles < 0 || c.litTiles > 20) errors.Add("houseRules.eclipse: litTiles must be 0 to 20");
                    if (c.botLamps < 0 || c.botLampFromTick < 0 || c.botReserveWood < 0 || c.botReserveGold < 0) errors.Add("houseRules.eclipse: the bot's numbers must not be negative");
                    if (c.botLamps > 0 && DefIndex.Building(d, c.botLamp) < 0) errors.Add("houseRules.eclipse.botLamp '" + c.botLamp + "' is not a building");
                }
            }
        }
    }
}
