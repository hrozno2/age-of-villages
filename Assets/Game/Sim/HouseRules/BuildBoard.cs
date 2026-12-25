using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    // ============================================================================================================
    // The build board (owner, 24 Dec; docs/superpowers/specs/2026-12-24-build-board-design.md). The core game only.
    //
    // For the view:
    //   BuildBoard.On(s, d)                     the board plays in this match (the core game with a board in its data)
    //   BuildBoard.Rules(d)                     the data: .builds (each a BoardBuild with .town and .boomtown pairs), .perks
    //   BuildBoard.Open(s, d, player)           the choice waiting now (BoardChoice.None: nothing; the button glows otherwise)
    //   BuildBoard.Due(s, d, player)            the same, but the first choice only once the first buildings stand: what glows
    //   BuildBoard.PerkPair(s, d, player)       the two perks to show when a perk is due
    //   BuildBoard.BuildOf(s, player)           index into Rules(d).builds, or -1 before the pick
    //   BuildBoard.BranchOf(s, player, step)    step 0 at Town, 1 at Boomtown: 0 or 1 (A or B), or -1 while open
    //   BuildBoard.HasPerk(s, player, perk)     index into Rules(d).perks; PerkCount(s, player) of PerkMost(d)
    //   BuildBoard.Points(s, d, player)         points to spend now; Earned(s, player) all ever earned
    //   BuildBoard.NextPointAt(s, d, player)    finished buildings counted, and how many the next point needs
    //   BuildBoard.Look(s, d, player)           the build's look id ("ironroofs", "redbarns", "stripedcanvas"), or null
    //   BuildBoard.CanPickBuild / CanPickBranch / CanPickPerk   whether that pick is taken now
    //   BuildBoard.SeesEnemyHeroes(s, d, p)     See Enemy Heroes: show them on the map
    //   Each option has .id, .name and .text for its card; a build also .look and .card (the hero path card's id).
    //   Commands: PickBuild { Build }, PickBranch { Step, Option }, PickPerk { Perk }.
    //   Events: HouseRuleEventKind.BoardPicked (Hero: 0 build, 1 Town, 2 Boomtown, 3 perk; Gold: the option's index),
    //   HouseRuleEventKind.Stampede (Hero: the trail; Gold: riders), HouseRuleEventKind.Revived (At: where).
    // ============================================================================================================

    /// <summary>One pick on the board: its card's words and what it does. Fields left out do nothing.</summary>
    [Serializable]
    public class BoardOption
    {
        public string id, name, text;
        /// <summary>The buildings it opens (soldier buildings and others the board holds back from everyone else).</summary>
        public List<string> buildings;
        /// <summary>Of those, the ones it opens from the first hall tier, so a build has a soldier building of its own from the start.</summary>
        public List<string> early;
        /// <summary>This kind's building waits fasterPercent of its usual ticks between two soldiers.</summary>
        public string faster;
        public int fasterPercent;
        /// <summary>A soldier of this kind goes along with every escortEvery-th squad; extraSoldier: one more of the last one.</summary>
        public string escort;
        public int escortEvery;
        public bool extraSoldier;
        /// <summary>The Railroad Station: free, from this hall tier on (0: its own), its trains every trainPercent of the wait.</summary>
        public bool stationFree;
        public int stationTier, trainPercent;
        /// <summary>Every stampedeTicks, stampedeCount of this kind charge down the trail with the most enemy soldiers.</summary>
        public int stampedeTicks, stampedeCount;
        public string stampedeUnit;
        /// <summary>What each such charge costs the town; without the gold it does not come.</summary>
        public int stampedeGold;
        /// <summary>Soldiers of this kind go for enemy heroes first; gold for every enemy hero that falls.</summary>
        public string hunter;
        public int heroGold;
        /// <summary>A soldier that falls comes back once, at home.</summary>
        public bool revive;
        /// <summary>Enemy heroes show on the map.</summary>
        public bool seeHeroes;
        /// <summary>Every mendTicks each building gets mendPercent of its health back; towers see towerSightPercent further.</summary>
        public int mendTicks, mendPercent, towerSightPercent;
        /// <summary>Every strikeTicks, on the trail with the most enemy soldiers the strikeCount of them that are nearest the town lose strikePercent of their health, stand dazed for strikeDaze ticks, or change sides (strikeTurns).</summary>
        public int strikeTicks, strikeCount, strikePercent, strikeDaze;
        public bool strikeTurns;
        /// <summary>1: this side's soldiers' hits, or its towers' shots, slow whoever they hit. Percent faster its soldiers march.</summary>
        public int chill, towerChill, marchPercent;
        /// <summary>Gold for each of the town's own soldiers that falls; of 100 points, what each fallen enemy soldier adds toward one that gets up on this side.</summary>
        public int fallGold, turnPoints;
        /// <summary>Glacians: percent less wait between galleries and less time under the ice; ticks the enemies round the mouth stand dazed when soldiers come up.</summary>
        public int galleryWaitLess, galleryTravelLess, galleryDaze;
        /// <summary>Ancient Elves, for soldiers with a spark: more sparks, a shield of this percent of their health, and how many tiles they jump to an enemy.</summary>
        public int sparkMore, shieldPercent, jumpTiles;
        /// <summary>Orcs: every roar sends roarCount of this kind charging down the trail with the most enemy soldiers.</summary>
        public string roarUnit;
        public int roarCount;
        /// <summary>Orcs: these kinds go off as they fall and hurt every enemy within blastRadius (the strongest pick counts).</summary>
        public List<string> blastUnits;
        public int blastDamage, blastRadius;
        /// <summary>Elves: this many more Groves.</summary>
        public int groveMore;
    }

    /// <summary>One of the three builds: what it does, its shop, its hero path card, its look and its two pairs.</summary>
    [Serializable]
    public class BoardBuild : BoardOption
    {
        /// <summary>The look id the view dresses the town in; the squad path card's id.</summary>
        public string look, card;
        /// <summary>The people whose board it is on; empty: Humans, and any people without builds of its own.</summary>
        public string race;
        /// <summary>The one build of its people the board recommends to a new player.</summary>
        public bool firstPick;
        /// <summary>The card's words: how hard it is to play, what it is good and bad at, and three things to build first with it.</summary>
        public string forWhom, strong, weak;
        public List<string> firstBuild;
        /// <summary>What the shop sells: a leaning (houseRules.stream.itemLists), or every item by its id (see StreamItems.ListOf).</summary>
        public string itemList;
        public List<string> items;
        /// <summary>The pair at Town and the pair at Boomtown.</summary>
        public List<BoardOption> town, boomtown;
    }

    /// <summary>houseRules.stream.board.</summary>
    [Serializable]
    public class BoardRules
    {
        public List<BoardBuild> builds;
        public List<BoardOption> perks;
        /// <summary>What helps against each build (its id), in half a sentence; words only.</summary>
        public List<BoardOption> answers;
        /// <summary>A point for every pointEvery finished buildings (not these, nor walls); a perk costs perkCost, at most perkMost.</summary>
        public int pointEvery, perkCost, perkMost;
        public List<string> pointSkip;
        /// <summary>Finished buildings a town has before the board asks a player for the first choice; it may be made sooner.</summary>
        public int setupBuildings;
        /// <summary>Soldiers in a squad (what escorts go along with), and the hall tiers that open the two pairs.</summary>
        public int squadSize, townTier, boomtownTier;
    }

    /// <summary>
    /// houseRules.stream.opens: when a building opens. start: at once; basics: for good once all of start stand; town and
    /// boomtown: at Town Hall 2 and 3. Every other one opens with the gates (<see cref="StreamPace.Opening"/> is over): at
    /// once in a battle without that quiet start. A play style's own buildings open no sooner than the gates either.
    /// </summary>
    [Serializable]
    public class StreamOpens
    {
        public List<string> start, basics, town, boomtown;
        /// <summary>The hall tier of the first Town Wall.</summary>
        public int wallTier;
    }

    /// <summary>houseRules.stream.about: the build bar's tab ("makes", "helps", "defends") and the words for a building: what it does, and how best to use it.</summary>
    [Serializable]
    public class BuildingAbout
    {
        public string id, tab, does, use;
    }

    /// <summary>When a building opens (see <see cref="StreamOpens"/>).</summary>
    public enum Moment { Start, Basics, Gates, Town, Boomtown }

    /// <summary>Picks one of the three builds (an index into board.builds). Once a match.</summary>
    public sealed class PickBuild : Command
    {
        public int Build;
    }

    /// <summary>Picks A or B (Option 0 or 1) of the build's pair: Step 0 at Town, Step 1 at Boomtown. Once each.</summary>
    public sealed class PickBranch : Command
    {
        public int Step, Option;
    }

    /// <summary>Buys a minor perk (an index into board.perks) for board.perkCost points.</summary>
    public sealed class PickPerk : Command
    {
        public int Perk;
    }

    /// <summary>The choice the board waits for.</summary>
    public enum BoardChoice : byte { None, Build, Town, Boomtown, Perk }

    /// <summary>A fallen soldier that comes back at home (Revival Tent).</summary>
    public sealed class Revival
    {
        public int Owner, Unit;
    }

    /// <summary>The core game's build board: one big pick, two medium picks at the hall upgrades, two minor ones for points.</summary>
    public static class BuildBoard
    {
        public static BoardRules Rules(GameDefs d)
        {
            return d.houseRules != null && d.houseRules.stream != null ? d.houseRules.stream.board : null;
        }

        /// <summary>Whether this build is on the player's board: its own people's, or the Humans' when its people has none.</summary>
        public static bool Offers(MatchState s, GameDefs d, int player, int build)
        {
            var list = Rules(d).builds;
            if (build < 0 || build >= list.Count) return false;
            string of = string.IsNullOrEmpty(list[build].race) ? StreamRaces.Human : list[build].race, mine = StreamRaces.Of(s, d, player);
            return of == mine || (of == StreamRaces.Human && !list.Exists(b => b.race == mine));
        }

        public static bool On(MatchState s, GameDefs d)
        {
            if (!Stream.On(s)) return false;
            var r = Rules(d);
            return r != null && r.builds != null && r.builds.Count > 0;
        }

        static int At(int[] a, int player) { return a != null && player >= 0 && player < a.Length ? a[player] : -1; }

        public static int BuildOf(MatchState s, int player) { return At(s.HouseRules.BoardPick, player); }

        public static int BranchOf(MatchState s, int player, int step) { return At(step == 0 ? s.HouseRules.BoardTown : s.HouseRules.BoardBoom, player); }

        public static bool HasPerk(MatchState s, int player, int perk) { return s.HouseRules.BoardPerks.Contains(player * 1000 + perk); }

        public static int PerkCount(MatchState s, int player)
        {
            int n = 0;
            foreach (int x in s.HouseRules.BoardPerks) if (x / 1000 == player) n++;
            return n;
        }

        public static int PerkMost(GameDefs d) { return Rules(d).perkMost; }

        public static int Earned(MatchState s, int player) { return Math.Max(0, At(s.HouseRules.BoardEarned, player)); }

        public static int Points(MatchState s, GameDefs d, int player) { return Earned(s, player) - Rules(d).perkCost * PerkCount(s, player); }

        /// <summary>The build's look id for the view, or null before the pick.</summary>
        public static string Look(MatchState s, GameDefs d, int player)
        {
            if (!On(s, d)) return null;
            int b = BuildOf(s, player);
            return b >= 0 ? Rules(d).builds[b].look : null;
        }

        /// <summary>The choice waiting now: the build, then a pair once the hall is high enough, then a perk when the points pay.</summary>
        public static BoardChoice Open(MatchState s, GameDefs d, int player)
        {
            if (!On(s, d) || player < 0 || player >= s.Players.Length) return BoardChoice.None;
            if (BuildOf(s, player) < 0) return BoardChoice.Build;
            if (CanPickBranch(s, d, player, 0)) return BoardChoice.Town;
            if (CanPickBranch(s, d, player, 1)) return BoardChoice.Boomtown;
            return PerkCount(s, player) < PerkMost(d) && Points(s, d, player) >= Rules(d).perkCost ? BoardChoice.Perk : BoardChoice.None;
        }

        /// <summary>The choice to ask a player for now: as <see cref="Open"/>, but the first one only once the first buildings stand.</summary>
        public static BoardChoice Due(MatchState s, GameDefs d, int player)
        {
            var open = Open(s, d, player);
            return open == BoardChoice.Build && Standing(s, d, player, null) < Rules(d).setupBuildings ? BoardChoice.None : open;
        }

        /// <summary>The two perks a player is asked to choose from: the next two they do not own, starting at another one for each build.</summary>
        public static List<int> PerkPair(MatchState s, GameDefs d, int player)
        {
            var pair = new List<int>();
            for (int k = 0, n = Rules(d).perks.Count; k < n && pair.Count < 2; k++)
            {
                int perk = (BuildOf(s, player) + k) % n;
                if (CanPickPerk(s, d, player, perk)) pair.Add(perk);
            }
            return pair;
        }

        public static bool CanPickBuild(MatchState s, GameDefs d, int player)
        {
            return On(s, d) && player >= 0 && player < s.Players.Length && BuildOf(s, player) < 0;
        }

        public static bool CanPickBranch(MatchState s, GameDefs d, int player, int step)
        {
            if (!On(s, d) || player < 0 || player >= s.Players.Length || step < 0 || step > 1 || BuildOf(s, player) < 0 || BranchOf(s, player, step) >= 0) return false;
            var r = Rules(d);
            return TownTech.HallTier(s, player) >= (step == 0 ? r.townTier : r.boomtownTier);
        }

        public static bool CanPickPerk(MatchState s, GameDefs d, int player, int perk)
        {
            if (!On(s, d) || player < 0 || player >= s.Players.Length || perk < 0 || perk >= Rules(d).perks.Count) return false;
            return !HasPerk(s, player, perk) && PerkCount(s, player) < PerkMost(d) && Points(s, d, player) >= Rules(d).perkCost;
        }

        /// <summary>The finished buildings that count toward points, and how many the next point needs in all.</summary>
        public static void NextPointAt(MatchState s, GameDefs d, int player, out int counted, out int needed)
        {
            counted = Counted(s, d, player);
            int every = Math.Max(1, Rules(d).pointEvery);
            needed = (Math.Max(Earned(s, player), counted / every) + 1) * every;
        }

        // The pair's option, or null.
        static BoardOption Branch(GameDefs d, int build, int step, int option)
        {
            var b = Rules(d).builds[build];
            var pair = step == 0 ? b.town : b.boomtown;
            return pair != null && option >= 0 && option < pair.Count ? pair[option] : null;
        }

        /// <summary>The player's k-th pick (0 the build, 1 and 2 the pairs, then its perks in the order bought), or null; past the last, null too.</summary>
        static BoardOption Pick(MatchState s, GameDefs d, int player, int k)
        {
            int build = BuildOf(s, player);
            if (build < 0) return null;
            if (k == 0) return Rules(d).builds[build];
            if (k <= 2) return Branch(d, build, k - 1, BranchOf(s, player, k - 1));
            int n = k - 3;
            foreach (int x in s.HouseRules.BoardPerks)
                if (x / 1000 == player && n-- == 0) return Rules(d).perks[x % 1000];
            return null;
        }

        // How many picks a player can hold: the build, two pairs and the perks.
        static int Slots(GameDefs d) { return 3 + Math.Max(0, Rules(d).perkMost); }

        // ---------------- What the picks do ----------------

        /// <summary>Whether the board holds this building back from those who have not picked it.</summary>
        static bool Gated(GameDefs d, string id)
        {
            foreach (var b in Rules(d).builds)
            {
                if ((b.buildings != null && b.buildings.Contains(id)) || Gives(b.town, id) || Gives(b.boomtown, id)) return true;
            }
            return false;
        }

        static bool Gives(List<BoardOption> pair, string id)
        {
            if (pair != null) foreach (var o in pair) if (o.buildings != null && o.buildings.Contains(id)) return true;
            return false;
        }

        static IEnumerable<BoardOption> Pair(BoardBuild b)
        {
            if (b.town != null) foreach (var o in b.town) yield return o;
            if (b.boomtown != null) foreach (var o in b.boomtown) yield return o;
        }

        /// <summary>The building's words, or null for one the core game does not have.</summary>
        public static BuildingAbout About(GameDefs d, string id) { return d.houseRules.stream.about.Find(a => a.id == id); }

        /// <summary>When this building opens.</summary>
        public static Moment MomentOf(GameDefs d, int def)
        {
            var o = d.houseRules.stream.opens;
            string id = d.buildings[def].id;
            if (o == null || o.start.Contains(id)) return Moment.Start;
            if (o.basics.Contains(id)) return Moment.Basics;
            if (o.town.Contains(id) || d.buildings[def].hallTier == 2) return Moment.Town;
            return o.boomtown.Contains(id) || d.buildings[def].hallTier > 2 ? Moment.Boomtown : Moment.Gates;
        }

        /// <summary>Opens this building for the player for good, whatever the moment (the tutorial's steps; the basics).</summary>
        public static void OpenNow(MatchState s, GameDefs d, int player, string id)
        {
            int def = DefIndex.Building(d, id);
            if (def < 0) return;
            if (def >= s.HouseRules.OpenTo.Length) Array.Resize(ref s.HouseRules.OpenTo, d.buildings.Count);
            s.HouseRules.OpenTo[def] |= 1 << player;
        }

        static bool OpenedTo(MatchState s, int player, int def) { return def < s.HouseRules.OpenTo.Length && (s.HouseRules.OpenTo[def] >> player & 1) != 0; }

        // The first town stands: its next buildings open, and stay open when one of the first burns.
        static void OpenBasics(MatchState s, GameDefs d, int player)
        {
            var o = d.houseRules.stream.opens;
            if (o == null || o.basics.TrueForAll(id => OpenedTo(s, player, DefIndex.Building(d, id)))) return;
            if (o.start.TrueForAll(id => s.Buildings.Exists(b => b.Owner == player && b.Complete && b.Hp > 0 && d.buildings[b.Def].id == id)))
                foreach (var id in o.basics) OpenNow(s, d, player, id);
        }

        /// <summary>When this building opens for the player, whose picks may open it sooner; Start once it is open for good.</summary>
        public static Moment MomentFor(MatchState s, GameDefs d, int player, int def)
        {
            var moment = MomentOf(d, def);
            if (OpenedTo(s, player, def)) return Moment.Start;
            if (moment <= Moment.Basics) return moment;
            int tier = HallTierFor(s, d, player, def);
            return tier <= 1 ? Moment.Gates : tier == 2 ? Moment.Town : Moment.Boomtown;
        }

        /// <summary>Whether the player may have this building: its moment has come (<see cref="HallTierFor"/> says the hall's part), and one the board holds back needs the pick that opens it.</summary>
        public static bool Opens(MatchState s, GameDefs d, int player, int def)
        {
            if (OpenedTo(s, player, def)) return true;
            var moment = MomentFor(s, d, player, def);
            return moment != Moment.Basics && !(moment == Moment.Gates && StreamPace.Opening(s, d)) && Chosen(s, d, player, d.buildings[def].id);
        }

        /// <summary>Whether the board lets the player have this building at all: it holds nothing back of it, or a pick opens it.</summary>
        public static bool Chosen(MatchState s, GameDefs d, int player, string id)
        {
            if (!On(s, d) || !Gated(d, id)) return true;
            for (int k = 0; k < Slots(d); k++)
            {
                var o = Pick(s, d, player, k);
                if (o != null && o.buildings != null && o.buildings.Contains(id)) return true;
            }
            return false;
        }

        /// <summary>Whether the shop does not sell this item to the player: off the build's list, or above tier 1 before a pick.</summary>
        public static bool OffSale(MatchState s, GameDefs d, int player, int item)
        {
            if (!On(s, d) || player < 0 || player >= s.Players.Length) return false;
            int build = BuildOf(s, player);
            var it = d.shop.items[item];
            if (build < 0) return it.tier > 1;
            var list = Rules(d).builds[build].items;
            return list != null && !list.Contains(it.id);
        }

        /// <summary>Ticks this kind's building waits between two soldiers for the player.</summary>
        public static int Wait(MatchState s, GameDefs d, int player, int unit, int ticks)
        {
            if (!On(s, d) || unit < 0) return ticks;
            string id = d.units[unit].id;
            for (int k = 0; k < Slots(d); k++)
            {
                var o = Pick(s, d, player, k);
                if (o != null && o.faster == id && o.fasterPercent > 0) ticks = ticks * o.fasterPercent / 100;
            }
            return Math.Max(1, ticks);
        }

        /// <summary>A soldier left one of the player's buildings: every squadSize of them make a squad, and escorts go along.</summary>
        internal static void Sent(MatchState s, GameDefs d, Building b, int lane, int unit)
        {
            if (!On(s, d)) return;
            var st = s.HouseRules;
            int p = b.Owner, size = Math.Max(1, Rules(d).squadSize);
            if (p < 0 || p >= st.BoardSent.Length || ++st.BoardSent[p] % size != 0) return;
            int squad = st.BoardSent[p] / size;
            for (int k = 0; k < Slots(d); k++)
            {
                var o = Pick(s, d, p, k);
                if (o == null || squad % Math.Max(1, o.escortEvery) != 0) continue;
                int escort = string.IsNullOrEmpty(o.escort) ? -1 : DefIndex.Unit(d, o.escort);
                if (escort >= 0) Along(s, d, b, lane, escort);
                if (o.extraSoldier) Along(s, d, b, lane, unit);
            }
        }

        /// <summary>Everything the player has picked, the build first.</summary>
        internal static IEnumerable<BoardOption> Picks(MatchState s, GameDefs d, int player)
        {
            if (!On(s, d) || player < 0 || player >= s.Players.Length) yield break;
            for (int k = 0; k < Slots(d); k++)
            {
                var o = Pick(s, d, player, k);
                if (o != null) yield return o;
            }
        }

        static void Along(MatchState s, GameDefs d, Building b, int lane, int unit)
        {
            var u = Stream.Field(s, d, b, lane, unit);
            if (u != null) StreamRaces.Sent(s, d, b, u);
        }

        public static BoardOption First(MatchState s, GameDefs d, int player, Func<BoardOption, bool> has)
        {
            if (!On(s, d) || player < 0 || player >= s.Players.Length) return null;
            for (int k = 0; k < Slots(d); k++)
            {
                var o = Pick(s, d, player, k);
                if (o != null && has(o)) return o;
            }
            return null;
        }

        /// <summary>One number of the player's picks, added up.</summary>
        internal static int Sum(MatchState s, GameDefs d, int player, Func<BoardOption, int> of)
        {
            if (!On(s, d) || player < 0 || player >= s.Players.Length) return 0;
            int sum = 0;
            for (int k = 0; k < Slots(d); k++) { var o = Pick(s, d, player, k); if (o != null) sum += of(o); }
            return sum;
        }

        /// <summary>The player's pick that strikes the trail with the most enemy soldiers now and then, or null.</summary>
        public static BoardOption Striker(MatchState s, GameDefs d, int player) { return First(s, d, player, o => o.strikeTicks > 0); }

        static bool IsStation(GameDefs d, int def) { var p = d.houseRules.stream.places; return p != null && d.buildings[def].id == p.station; }

        /// <summary>Rail Raiders: the Railroad Station costs nothing.</summary>
        internal static bool Free(MatchState s, GameDefs d, int player, int def)
        {
            return IsStation(d, def) && First(s, d, player, o => o.stationFree) != null;
        }

        // Whether a pick opens this building from the first hall on. Its own loop: the screens ask it every tick, and First takes a new lambda each time.
        static bool Early(MatchState s, GameDefs d, int player, string id)
        {
            if (!On(s, d) || player < 0 || player >= s.Players.Length) return false;
            for (int k = 0; k < Slots(d); k++)
            {
                var o = Pick(s, d, player, k);
                if (o != null && o.early != null && o.early.Contains(id)) return true;
            }
            return false;
        }

        /// <summary>The hall tier this building needs for the player (Rail Raiders opens the station sooner).</summary>
        public static int HallTierFor(MatchState s, GameDefs d, int player, int def)
        {
            var moment = MomentOf(d, def);
            int tier = moment == Moment.Boomtown ? 3 : moment == Moment.Town ? 2 : d.buildings[def].hallTier;
            if (OpenedTo(s, player, def) || Early(s, d, player, d.buildings[def].id)) return 1;
            if (!IsStation(d, def)) return tier;
            var o = First(s, d, player, x => x.stationTier > 0);
            return o != null ? Math.Min(tier, o.stationTier) : tier;
        }

        /// <summary>Ticks between two of the player's trains.</summary>
        public static int TrainTicks(MatchState s, GameDefs d, int player, int ticks)
        {
            var o = First(s, d, player, x => x.trainPercent > 0);
            return o != null ? Math.Max(1, ticks * o.trainPercent / 100) : ticks;
        }

        /// <summary>Posse: this soldier goes for enemy heroes first.</summary>
        public static bool HuntsHeroes(MatchState s, GameDefs d, Unit u)
        {
            if (!Stream.On(s) || u.IsHero || u.Owner < 0 || u.Owner >= s.Players.Length || u.Def < 0) return false;
            if (!On(s, d)) return false;
            string id = d.units[u.Def].id;
            for (int k = 0; k < Slots(d); k++) // no lambda: this runs for every soldier every tick
            {
                var o = Pick(s, d, u.Owner, k);
                if (o != null && o.hunter == id) return true;
            }
            return false;
        }

        /// <summary>See Enemy Heroes: the player's map shows the enemy heroes.</summary>
        public static bool SeesEnemyHeroes(MatchState s, GameDefs d, int player) { return First(s, d, player, o => o.seeHeroes) != null; }

        /// <summary>Towers See Further: percent further the player's towers see.</summary>
        public static int TowerSightPercent(MatchState s, GameDefs d, int player)
        {
            var o = First(s, d, player, x => x.towerSightPercent > 0);
            return o != null ? o.towerSightPercent : 0;
        }

        /// <summary>An enemy hero fell: Posse and Gold for Hero Kills pay their towns.</summary>
        public static void HeroDown(MatchState s, GameDefs d, HeroState h)
        {
            if (!On(s, d)) return;
            for (int p = 0; p < s.Players.Length; p++)
            {
                if (!Sides.Hostile(s, p, h.Owner)) continue;
                for (int k = 0; k < Slots(d); k++)
                {
                    var o = Pick(s, d, p, k);
                    if (o != null && o.heroGold > 0) s.Players[p].Gold += o.heroGold * 1000;
                }
            }
        }

        /// <summary>A unit died: with Revival Tent a soldier of the stream comes back at home, once.</summary>
        internal static void UnitDied(MatchState s, GameDefs d, Unit dead)
        {
            if (dead.IsHero || dead.Owner < 0 || dead.Owner >= s.Players.Length || StreamKinds.Of(d, dead) == null) return;
            var st = s.HouseRules;
            StreamOrcs.UnitDied(s, d, dead);
            StreamDeep.UnitDied(s, d, dead);
            if (st.BoardRevived.Remove(dead.Id)) return; // it came back once already
            if (First(s, d, dead.Owner, o => o.revive) == null) return;
            st.BoardRevivals.Add(new Revival { Owner = dead.Owner, Unit = dead.Def });
        }

        // ---------------- Every tick ----------------

        internal static void Step(MatchState s, GameDefs d)
        {
            if (!On(s, d)) return;
            var st = s.HouseRules;
            var r = Rules(d);
            for (int p = 0; p < s.Players.Length && p < st.BoardPick.Length; p++)
            {
                if (s.Tick % 10 == 0) { st.BoardEarned[p] = Math.Max(st.BoardEarned[p], Counted(s, d, p) / Math.Max(1, r.pointEvery)); OpenBasics(s, d, p); }
                int build = st.BoardPick[p];
                if (build < 0 || SeatSystem.IsOut(s, p)) continue;
                int card = StreamSquadPath.Active(s, d) ? StreamSquadPath.Cards(d).FindIndex(c => c.id == r.builds[build].card) : -1;
                if (card >= 0 && StreamSquadPath.CardOf(s, p) != card) StreamSquadPath.Set(s, d, p, card); // the build's hero path card
                var herd = First(s, d, p, o => o.stampedeTicks > 0);
                if (herd != null && ++st.BoardStampede[p] >= herd.stampedeTicks)
                {
                    st.BoardStampede[p] = 0;
                    if (s.Players[p].Gold >= herd.stampedeGold * 1000) { s.Players[p].Gold -= herd.stampedeGold * 1000; Charge(s, d, p, herd.stampedeUnit, herd.stampedeCount); }
                }
                var strike = Striker(s, d, p);
                if (strike != null && ++st.BoardStampede[p] >= strike.strikeTicks) { st.BoardStampede[p] = 0; Strike(s, d, p, strike); }
                var mend = First(s, d, p, o => o.mendTicks > 0);
                if (mend != null && s.Tick % mend.mendTicks == 0) Mend(s, d, p, Sum(s, d, p, o => o.mendPercent));
            }
            Revive(s, d);
        }

        // The player's finished buildings that count toward points: not houses, walls, the hall or the trails' own towers.
        static int Counted(MatchState s, GameDefs d, int player) { return Standing(s, d, player, Rules(d).pointSkip); }

        static int Standing(MatchState s, GameDefs d, int player, List<string> skip)
        {
            int n = 0;
            foreach (var b in s.Buildings)
            {
                if (b.Owner != player || !b.Complete || b.Hp <= 0) continue;
                var def = d.buildings[b.Def];
                if (def.laneTier > 0 || def.prebuilt || def.id == Placement.TownHallId || (skip != null && skip.Contains(def.id)) || Walls.IsPieceDef(s, b.Def)) continue;
                n++;
            }
            return n;
        }

        static void Mend(MatchState s, GameDefs d, int player, int percent)
        {
            foreach (var b in s.Buildings)
            {
                if (b.Owner != player || !b.Complete || b.Hp <= 0) continue;
                int max = TownTech.MaxHp(s, d, b);
                if (b.Hp < max) b.Hp = Math.Min(max, b.Hp + Math.Max(1, max * percent / 100));
            }
        }

        // Revival Tent: each fallen soldier waiting comes out of a working building of the town, one of its own kind if it has one.
        static void Revive(MatchState s, GameDefs d)
        {
            var list = s.HouseRules.BoardRevivals;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var r = list[i];
                Building home = null;
                int lane = 0, lanes = Lanes.Count(s.Map);
                foreach (var post in s.HouseRules.Posts)
                {
                    var b = TownTech.Find(s, post.Building);
                    if (b == null || b.Owner != r.Owner || !Stream.Works(d, b)) continue;
                    bool own = DefIndex.Unit(d, d.buildings[b.Def].unlocksUnit) == r.Unit;
                    if (home != null && !own) continue;
                    home = b; lane = post.Lane < lanes ? post.Lane : lanes / 2;
                    if (own) break;
                }
                if (home == null || SeatSystem.IsOut(s, r.Owner)) { list.RemoveAt(i); continue; }
                var u = Stream.Field(s, d, home, lane, r.Unit);
                if (u == null) continue; // no room at the door: next tick
                s.HouseRules.BoardRevived.Add(u.Id);
                s.HouseRules.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.Revived, Player = r.Owner, Hero = -1, At = u.Pos });
                list.RemoveAt(i);
            }
        }

        /// <summary>A living soldier of a town the player fights.</summary>
        internal static bool IsFoe(MatchState s, Unit u, int player)
        {
            return !u.IsHero && u.Hp > 0 && u.Owner >= 0 && u.Owner < s.Players.Length && Sides.Hostile(s, u.Owner, player);
        }

        /// <summary>The trail with the most enemy soldiers on it.</summary>
        internal static int BusiestTrail(MatchState s, int player)
        {
            int lanes = Lanes.Count(s.Map), lane = lanes / 2, most = -1;
            for (int l = 0; l < lanes; l++)
            {
                int n = 0;
                foreach (var u in s.Units) if (u.Lane == l && IsFoe(s, u, player)) n++;
                if (n > most) { most = n; lane = l; }
            }
            return lane;
        }

        // A charge: soldiers of one kind out of the town's end of the trail with the most enemy soldiers on it.
        internal static void Charge(MatchState s, GameDefs d, int p, string kindId, int count)
        {
            int unit = DefIndex.Unit(d, kindId), lane = BusiestTrail(s, p);
            if (unit < 0) return;
            var w = s.Map.Lanes[lane].Waypoints;
            var trail = s.Map.Lanes[lane];
            var at = w[p == trail.B && p != trail.A ? w.Length - 1 : 0];
            var claimed = new List<TilePos>();
            var kind = StreamKinds.Of(d, unit);
            int better = kind != null ? StreamKinds.SchoolPercent(s, d, p, kind.school) : 0;
            int wide = Math.Max(1, d.rules.boardCols / Lanes.Count(s.Map)), sent = 0;
            for (int i = 0; i < count; i++)
            {
                if (!Soldiers.FreeTileNear(s, d, p, lane, at, claimed, out var tile)) break;
                claimed.Add(tile);
                Soldiers.Field(s, d, p, lane * wide + s.NextEntityId % wide, unit, lane, 1, tile, better, better, 0);
                sent++;
            }
            s.HouseRules.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.Stampede, Player = p, Hero = lane, Gold = sent, At = Geo.TileCenter(at) });
        }

        // Lightning, a frost, a summons: it finds the enemy soldiers of the trail with the most of them that came nearest the town. None there: it waits for some.
        static void Strike(MatchState s, GameDefs d, int p, BoardOption o)
        {
            int lane = BusiestTrail(s, p);
            var home = Geo.TileCenter(s.Map.TownHalls[p]);
            var foes = s.Units.FindAll(u => u.Lane == lane && IsFoe(s, u, p) && !Defence.InZone(s, d, u.Owner, u.Pos));
            if (foes.Count == 0) { s.HouseRules.BoardStampede[p] = o.strikeTicks; return; }
            foes.Sort((a, b) => { int c = Geo.DistSq(a.Pos, home).CompareTo(Geo.DistSq(b.Pos, home)); return c != 0 ? c : a.Id.CompareTo(b.Id); });
            int n = Math.Min(foes.Count, o.strikeCount);
            for (int i = 0; i < n; i++)
            {
                var u = foes[i];
                u.Hp = Math.Max(1, u.Hp - StreamStats.Hit(s, d, null, u, (int)((long)u.MaxHp * o.strikePercent / 100), HitFrom.World));
                u.StunTicks = Math.Max(u.StunTicks, o.strikeDaze);
                if (o.strikeTurns) { u.Owner = p; u.TargetEntityId = 0; u.Blocker = 0; }
            }
            s.HouseRules.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.BoardStrike, Player = p, Hero = lane, Gold = n, At = foes[0].Pos });
        }

        // ---------------- Commands ----------------

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            var st = s.HouseRules;
            if (c is PickBuild pb)
            {
                if (!CanPickBuild(s, d, pb.Player) || !Offers(s, d, pb.Player, pb.Build)) return true;
                st.BoardPick[pb.Player] = pb.Build;
                Picked(s, pb.Player, 0, pb.Build);
                return true;
            }
            if (c is PickBranch pr)
            {
                if (!CanPickBranch(s, d, pr.Player, pr.Step) || Branch(d, BuildOf(s, pr.Player), pr.Step, pr.Option) == null) return true;
                (pr.Step == 0 ? st.BoardTown : st.BoardBoom)[pr.Player] = pr.Option;
                Picked(s, pr.Player, 1 + pr.Step, pr.Option);
                return true;
            }
            if (!(c is PickPerk pk)) return false;
            if (!CanPickPerk(s, d, pk.Player, pk.Perk)) return true;
            st.BoardPerks.Add(pk.Player * 1000 + pk.Perk);
            Picked(s, pk.Player, 3, pk.Perk);
            return true;
        }

        static void Picked(MatchState s, int player, int step, int option)
        {
            s.HouseRules.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.BoardPicked, Player = player, Hero = step, Gold = option });
        }

        /// <summary>The bot: a build at once (spread by the match and the seat), a pair's side when it opens, perks when the points pay.</summary>
        internal static void Bot(MatchState s, GameDefs d, int player, List<Command> output)
        {
            if (!On(s, d)) return;
            uint mix = s.Rng.State ^ (uint)(player + 1) * 0x9E3779B9u;
            mix ^= mix >> 16; mix = unchecked(mix * 0x7FEB352Du); mix ^= mix >> 15;
            var r = Rules(d);
            switch (Open(s, d, player))
            {
                case BoardChoice.Build:
                    if (StreamPace.On(s, d) && s.Tick < d.houseRules.stream.pace.botStyleTicks) break;
                    int offered = 0;
                    for (int i = 0; i < r.builds.Count; i++) if (Offers(s, d, player, i)) offered++;
                    if (offered == 0) break;
                    int nth = (int)(mix % (uint)offered);
                    for (int i = 0; i < r.builds.Count; i++)
                        if (Offers(s, d, player, i) && nth-- == 0) output.Add(new PickBuild { Player = player, Build = i });
                    break;
                case BoardChoice.Town: output.Add(new PickBranch { Player = player, Step = 0, Option = (int)(mix >> 3 & 1) }); break;
                case BoardChoice.Boomtown: output.Add(new PickBranch { Player = player, Step = 1, Option = (int)(mix >> 5 & 1) }); break;
                case BoardChoice.Perk:
                    for (int k = 0, n = r.perks.Count, from = (int)(mix % (uint)n); k < n; k++)
                    {
                        int perk = (from + k) % n;
                        if (!CanPickPerk(s, d, player, perk)) continue;
                        output.Add(new PickPerk { Player = player, Perk = perk });
                        break;
                    }
                    break;
            }
        }

        internal static void Init(MatchState s)
        {
            int n = s.Players.Length;
            var st = s.HouseRules;
            st.BoardPick = Filled(n); st.BoardTown = Filled(n); st.BoardBoom = Filled(n);
            st.BoardEarned = new int[n]; st.BoardSent = new int[n]; st.BoardStampede = new int[n];
        }

        static int[] Filled(int n) { var a = new int[n]; for (int i = 0; i < n; i++) a[i] = -1; return a; }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = s.HouseRules;
            for (int p = 0; p < st.BoardPick.Length; p++) { h.Add(st.BoardPick[p]); h.Add(st.BoardTown[p]); h.Add(st.BoardBoom[p]); h.Add(st.BoardEarned[p]); h.Add(st.BoardSent[p]); h.Add(st.BoardStampede[p]); }
            for (int i = 0; i < st.OpenTo.Length; i++) if (st.OpenTo[i] != 0) { h.Add(i); h.Add(st.OpenTo[i]); } // a load makes the list longer
            h.Add(st.BoardPerks.Count);
            foreach (int x in st.BoardPerks) h.Add(x);
            h.Add(st.BoardRevived.Count);
            foreach (int x in st.BoardRevived) h.Add(x);
            h.Add(st.BoardRevivals.Count);
            foreach (var r in st.BoardRevivals) { h.Add(r.Owner); h.Add(r.Unit); }
        }

        /// <summary>Faults in houseRules.stream.board; none when the core game has no board.</summary>
        public static void Validate(GameDefs d, List<string> errors)
        {
            var r = Rules(d);
            if (r == null || r.builds == null || r.builds.Count == 0) return;
            if (r.pointEvery < 1 || r.perkCost < 1 || r.perkMost < 0 || r.squadSize < 1 || r.townTier < 1 || r.boomtownTier < r.townTier) errors.Add("houseRules.stream.board: pointEvery, perkCost and squadSize must be at least 1, perkMost not negative, boomtownTier no lower than townTier");
            var cards = d.houseRules.stream.squad != null ? d.houseRules.stream.squad.cards : null;
            foreach (var b in r.builds)
            {
                string at = "houseRules.stream.board '" + b.id + "'";
                if (r.builds.FindAll(x => x.race == b.race && x.firstPick).Count != 1) errors.Add(at + ": one build of each people is its firstPick");
                if (string.IsNullOrEmpty(b.forWhom) || string.IsNullOrEmpty(b.strong) || string.IsNullOrEmpty(b.weak) || b.firstBuild == null || b.firstBuild.Count != 3) errors.Add(at + ": its card needs forWhom, strong, weak and three firstBuild");
                if (b.town == null || b.town.Count != 2 || b.boomtown == null || b.boomtown.Count != 2) errors.Add(at + ": two options at Town and two at Boomtown");
                foreach (var o in new List<BoardOption>(Pair(b)) { b })
                {
                    if (o.blastDamage > 0 && (o.blastUnits == null || o.blastUnits.Count == 0)) errors.Add(at + ": '" + o.id + "' has blastDamage but no blastUnits");
                    foreach (var unit in new[] { o.faster, o.escort, o.stampedeUnit, o.hunter, o.roarUnit })
                        if (!string.IsNullOrEmpty(unit) && DefIndex.Unit(d, unit) < 0 && !d.houseRules.stream.kinds.Exists(k => k.unit == unit)) errors.Add(at + ": '" + o.id + "' names '" + unit + "', which is no soldier");
                }
                if (cards != null && cards.Count > 0 && !cards.Exists(c => c.id == b.card)) errors.Add(at + ": card '" + b.card + "' is no squad card");
                if (d.houseRules.stream.items == null) continue;
                var sold = StreamItems.ListOf(d, b);
                if (sold == null) continue;
                foreach (var id in sold)
                {
                    var it = d.houseRules.stream.items.Find(x => x.id == id);
                    if (it == null) { errors.Add(at + ": item '" + id + "' is not in the shop"); continue; }
                    if (it.parts != null) foreach (var part in it.parts) if (!sold.Contains(part)) errors.Add(at + ": '" + id + "' needs '" + part + "', which is not on sale");
                }
            }
        }
    }
}
