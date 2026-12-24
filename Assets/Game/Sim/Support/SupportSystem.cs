using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The support round's mutable state: grit and perk timers per hero, team calls per side. All checksummed.</summary>
    public sealed class SupportState
    {
        /// <summary>Parallel to <see cref="MatchState.Heroes"/>; never null.</summary>
        public SupportHero[] Heroes = new SupportHero[0];
        /// <summary>One per player.</summary>
        public SupportSide[] Sides = new SupportSide[0];
        /// <summary>Team calls work without a Telegraph Office (from <see cref="MatchSetup.OpenCalls"/>); in the checksum only when on.</summary>
        public bool OpenCalls;
        // Galloping copies of the hero defs, rebuilt from GallopPercent; derived, left out of the checksum.
        [NotSaved] internal UnitDef[] GallopDefs = new UnitDef[0];
        [NotSaved] internal int[] GallopDefPercent = new int[0];
        [NotSaved] internal UnitDef[] GallopBase = new UnitDef[0];
        // Per player and support id (SupportSystem.Ids): active level and depth percent, refreshed at the start of each
        // Step; derived, left out of the checksum.
        [SaveDerived] internal int[] Level = new int[0], DepthPct = new int[0];
    }

    public sealed class SupportHero
    {
        /// <summary>Grit (hero mana) in milli-grit, and the regeneration carried between ticks.</summary>
        public int Grit, GritRemainder;
        /// <summary>Doc's Office and Training Yard carries.</summary>
        public int RespawnRemainder, XpRemainder;
        /// <summary>Ticks of Stagecoach gallop left, and its speed bonus percent.</summary>
        public int Gallop, GallopPercent;
        /// <summary>Times a Chapel topped this hero's grit up to full (for the log).</summary>
        public int Refills;
        /// <summary>True while the hero answers its side's current team call.</summary>
        public bool Answering;
    }

    public sealed class SupportSide
    {
        /// <summary>The call running now (see <see cref="TeamCallKind"/>, +1), 0 for none; its ticks left and lane.</summary>
        public int Call, CallTicks, CallLane;
        /// <summary>Ticks until each call kind may be used again, and until any call may.</summary>
        public int[] Cooldown = new int[TeamCalls.Kinds];
        public int Shared;
        /// <summary>Calls made so far and how many heroes answered the last one (for the log).</summary>
        public int CallsIssued, LastAnswered;
        /// <summary>The side's camps cleared count last seen (for the Bank's camp bounty).</summary>
        public int CampsSeen;
        /// <summary>Meeting House round: the boons picked, in pick order (each a <see cref="Boon"/>); permanent.</summary>
        public List<int> Boons = new List<int>();
    }

    /// <summary>The six support boons, in the order of <see cref="SupportSystem.Ids"/> (each is an old support building's perk).</summary>
    public enum Boon : byte { DocsOffice, Chapel, TrainingYard, Stagecoach, Telegraph, Bank }

    public enum BoonResult : byte { Ok, Unavailable, Unknown, NotOwned, Unfinished, NoPick, Taken }

    /// <summary>A boon's words: id is the support id it carries (an old building id), name and short text for the HUD.</summary>
    [Serializable]
    public class BoonDef
    {
        public string id, name, text;
    }

    /// <summary>The "support" block of defs.json. A missing block loads with zeros: every perk and grit off.</summary>
    [Serializable]
    public class SupportRules
    {
        /// <summary>Grit: pool, cost per ability, regeneration as a percent of one cast per ability cooldown.</summary>
        public int gritMax, gritCost, gritRegenPercent;
        /// <summary>Chapel: grit per minute to heroes in the own build zone, per level; pool percent per level above 1.</summary>
        public List<int> chapelGritPerMinute;
        public int chapelPoolPercentPerLevel;
        /// <summary>Chapel: grit regeneration everywhere raised by this many percent points, per level.</summary>
        public List<int> chapelRegenPercent;
        /// <summary>Doc's Office: extra respawn countdown, percent per tick, per level.</summary>
        public List<int> docRespawnSpeedPercent;
        /// <summary>Doc's Office: extra hp regeneration in the field (percent of max hp a minute), per level.</summary>
        public List<int> docFieldRegenPercentPerMinute;
        /// <summary>Training Yard: xp per minute for heroes behind the team's best level, and for the rest, per level.</summary>
        public List<int> trainingBehindXpPerMinute, trainingAllXpPerMinute;
        /// <summary>Stagecoach: speed percent per level, kept this many ticks after leaving the build zone.</summary>
        public List<int> stagecoachSpeedPercent;
        public int stagecoachGallopTicks;
        /// <summary>
        /// Bank: each minute every hero's purse earns this percent (capped per hero, whole gold), so heroes reach their
        /// Hero Shop items sooner; and per camp the side clears, gold into the purse of each of its heroes in the jungle.
        /// </summary>
        public List<int> bankPurseInterestPercent, bankPurseInterestCapGold, bankCampPurse;
        /// <summary>Each other active support building of the same focus makes a perk this much stronger.</summary>
        public int focusDepthPercent;
        /// <summary>Team calls, indexed by <see cref="TeamCallKind"/>: how long they last and their cooldowns.</summary>
        public List<int> callTicks, callCooldownTicks;
        public int callSharedTicks;
        /// <summary>Telegraph Office: call cooldowns in percent, per level.</summary>
        public List<int> telegraphCooldownPercent;
        /// <summary>Open calls: the cooldowns in percent while the side has no Telegraph Office.</summary>
        public int openCallCooldownPercent;
        /// <summary>A hero answers Group up or Take the Thunderbird at this hp percent or more, by stance (Bold, Steady, Careful).</summary>
        public List<int> callAnswerHpPercent;
        /// <summary>A Bold hero at this hp percent or more ignores Back off.</summary>
        public int backOffBoldStayPercent;
        /// <summary>Backing off, a hero retreats until within this range of its lane's front structure, then holds there.</summary>
        public int backOffHoldRange;
        /// <summary>QA 2 I1: a hero holding after Back off backs off again only this far beyond backOffHoldRange.</summary>
        public int backOffBufferRange;
        /// <summary>The bot: support buildings from this tick; levels kept above this reserve.</summary>
        public int botStartTick, botReserveWood, botReserveGold, botTradeAboveGold;
        /// <summary>The bot calls: Thunderbird with this many fit heroes; Group up at this lane need; Back off with this many heroes under botBackOffHpPercent.</summary>
        public int botBossHeroes, botGroupNeed, botBackOffHeroes, botBackOffHpPercent;
        /// <summary>
        /// Meeting House round (Badlands): the one support building, added to the buildings on Badlands. Each of its
        /// levels gives one boon pick; a boon works at the house's level. Levels 2 and 3 cost houseLevelWood/Gold and
        /// take houseLevelTicks (index = level - 1). The boons' words, one per support id.
        /// </summary>
        public BuildingDef house;
        public List<int> houseLevelWood, houseLevelGold, houseLevelTicks;
        public List<BoonDef> boons;
        /// <summary>The bot buys the hall tier a house level needs from this tick (0: never itself).</summary>
        public int botHouseTierTick;
    }

    /// <summary>
    /// Support buildings, grit and team calls (support round). Each support building has a focus tag (healer,
    /// aggressive, jungle) and works while it is the owner's, complete, standing and has a worker; its level and each
    /// other active building of its focus make the perk stronger. Grit exists on Badlands only.
    /// </summary>
    public static class SupportSystem
    {
        public const string DocsOffice = "docsoffice", Chapel = "chapel", TrainingYard = "trainingyard",
            Stagecoach = "stagecoach", Telegraph = "telegraph", Bank = "bank";
        const int TicksPerMinute = 600;

        static readonly SupportRules None = new SupportRules();
        /// <summary>The support building ids, in the order of the per-step cache.</summary>
        public static readonly string[] Ids = { DocsOffice, Chapel, TrainingYard, Stagecoach, Telegraph, Bank };
        const int Doc = 0, Chap = 1, Yard = 2, Coach = 3, Tele = 4, BankK = 5;

        public static SupportRules Rules(GameDefs d) { return d.support ?? None; }

        /// <summary>
        /// Whether building def <paramref name="def"/> is one of the six support buildings. Not "has a focus": the
        /// gathering round's economy buildings carry a town-focus tag too.
        /// </summary>
        public static bool IsSupport(GameDefs d, int def)
        {
            return def >= 0 && def < d.buildings.Count && Array.IndexOf(Ids, d.buildings[def].id) >= 0;
        }

        internal static void Init(MatchState s, GameDefs d)
        {
            var st = s.Support;
            st.Heroes = new SupportHero[s.Heroes.Length];
            for (int i = 0; i < st.Heroes.Length; i++) st.Heroes[i] = new SupportHero();
            st.Sides = new SupportSide[s.Players.Length];
            for (int p = 0; p < st.Sides.Length; p++) st.Sides[p] = new SupportSide();
            for (int i = 0; i < s.Heroes.Length; i++) st.Heroes[i].Grit = GritMax(s, d, s.Heroes[i]);
            var house = Rules(d).house;
            if (s.Map.Layout == MapLayout.Badlands && house != null && !string.IsNullOrEmpty(house.id) && DefIndex.Building(d, house.id) < 0)
                d.buildings.Add(house);
        }

        // ---- The Meeting House (Badlands) ----

        /// <summary>Whether this match has the Meeting House in place of the six support buildings: Badlands with a house def.</summary>
        public static bool HouseOn(MatchState s, GameDefs d) { return s.Map.Layout == MapLayout.Badlands && HouseDef(d) >= 0; }

        /// <summary>The Meeting House's building def index, or -1 (it is added on a Badlands match's start).</summary>
        public static int HouseDef(GameDefs d)
        {
            var h = Rules(d).house;
            return h == null || string.IsNullOrEmpty(h.id) ? -1 : DefIndex.Building(d, h.id);
        }

        /// <summary>The owner's standing Meeting House (finished or not), or null.</summary>
        public static Building House(MatchState s, GameDefs d, int owner)
        {
            int def = HouseDef(d);
            if (def < 0) return null;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner == owner && b.Def == def && b.Hp > 0) return b;
            }
            return null;
        }

        /// <summary>The boons the owner has picked, in pick order (empty for none).</summary>
        public static List<int> Picks(MatchState s, int owner)
        {
            var side = Side(s, owner);
            return side == null ? Empty : side.Boons;
        }

        static readonly List<int> Empty = new List<int>();

        /// <summary>
        /// The level boon k works at for the owner: the house's level while the house is finished, standing and
        /// staffed and k is among its first (level) picks; else 0. Picks belong to the player: a rebuilt house starts
        /// at level 1 with the first pick working, and each level bought again brings the next old pick back.
        /// </summary>
        public static int BoonLevel(MatchState s, GameDefs d, int owner, int k)
        {
            if (k < 0 || !HouseOn(s, d)) return 0;
            var picks = Picks(s, owner);
            int at = picks.IndexOf(k);
            if (at < 0) return 0;
            var b = House(s, d, owner);
            if (b == null || !b.Complete || b.Workers < 1) return 0;
            int level = TownTech.Level(s, b);
            return at < level ? level : 0;
        }

        /// <summary>Picks the owner may still make: the house's level less the picks made (0 without a finished house).</summary>
        public static int Unspent(MatchState s, GameDefs d, int owner)
        {
            var b = House(s, d, owner);
            if (b == null || !b.Complete) return 0;
            return Math.Max(0, TownTech.Level(s, b) - Picks(s, owner).Count);
        }

        /// <summary>Whether the player may pick this boon at this Meeting House now.</summary>
        public static BoonResult CheckPick(MatchState s, GameDefs d, int player, int buildingId, Boon boon)
        {
            if (!HouseOn(s, d) || Side(s, player) == null) return BoonResult.Unavailable;
            if ((int)boon >= Ids.Length) return BoonResult.Unknown;
            Building b = null;
            for (int i = 0; i < s.Buildings.Count; i++) if (s.Buildings[i].Id == buildingId) { b = s.Buildings[i]; break; }
            if (b == null || b.Def != HouseDef(d) || b.Hp <= 0) return BoonResult.Unknown;
            if (b.Owner != player) return BoonResult.NotOwned;
            if (!b.Complete) return BoonResult.Unfinished;
            if (Picks(s, player).Contains((int)boon)) return BoonResult.Taken;
            if (Unspent(s, d, player) <= 0) return BoonResult.NoPick;
            return BoonResult.Ok;
        }

        /// <summary>The boon's words from the defs (name, text), or the support id when the defs have none.</summary>
        public static BoonDef BoonInfo(GameDefs d, int k)
        {
            var list = Rules(d).boons;
            if (list != null)
                foreach (var bd in list) if (bd != null && k >= 0 && k < Ids.Length && bd.id == Ids[k]) return bd;
            return new BoonDef { id = k >= 0 && k < Ids.Length ? Ids[k] : "", name = k >= 0 && k < Ids.Length ? Ids[k] : "", text = "" };
        }

        /// <summary>An old support building, on a map with the Meeting House.</summary>
        internal static bool RetiredHere(MatchState s, GameDefs d, int def) { return HouseOn(s, d) && IsSupport(d, def); }

        /// <summary>The Placement checks of the round: one Meeting House per player, and no old support building, on Badlands.</summary>
        public static PlacementResult CheckPlace(MatchState s, GameDefs d, int player, int def)
        {
            if (!HouseOn(s, d)) return PlacementResult.Ok;
            if (RetiredHere(s, d, def)) return PlacementResult.Retired;
            if (def != HouseDef(d)) return PlacementResult.Ok;
            if (House(s, d, player) != null) return PlacementResult.HouseCap;
            if (s.Builders != null && player < s.Builders.Length && s.Builders[player].Queue != null)
                foreach (var o in s.Builders[player].Queue) if (o.Def == def) return PlacementResult.HouseCap;
            return PlacementResult.Ok;
        }

        /// <summary>A Meeting House level's price from the house's own lists; null for any other building or level 1.</summary>
        public static TechPrice? HouseLevelPrice(GameDefs d, int buildingDef, int level)
        {
            var r = Rules(d);
            if (r.house == null || string.IsNullOrEmpty(r.house.id) || buildingDef < 0 || buildingDef >= d.buildings.Count
                || d.buildings[buildingDef].id != r.house.id || r.houseLevelWood == null || r.houseLevelWood.Count == 0) return null;
            int i = level - 1;
            return new TechPrice { Wood = At(r.houseLevelWood, i), Gold = At(r.houseLevelGold, i), Ticks = At(r.houseLevelTicks, i) };
        }

        static int At(List<int> list, int i) { return list == null || i < 0 || i >= list.Count ? 0 : list[i]; }

        public static SupportHero Of(MatchState s, HeroState h)
        {
            if (h == null || s.Support == null) return null;
            var all = s.Support.Heroes;
            return h.Index >= 0 && h.Index < all.Length ? all[h.Index] : null;
        }

        public static SupportSide Side(MatchState s, int player)
        {
            if (s.Support == null || player < 0 || player >= s.Support.Sides.Length) return null;
            return s.Support.Sides[player];
        }

        // ---- Buildings ----

        /// <summary>The owner's best active building of this id (complete, standing, staffed), or null.</summary>
        public static Building Active(MatchState s, GameDefs d, int owner, string id)
        {
            Building best = null;
            int bestLevel = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != owner || !b.Complete || b.Hp <= 0 || b.Workers < 1 || d.buildings[b.Def].id != id) continue;
                int level = TownTech.Level(s, b);
                if (best == null || level > bestLevel) { best = b; bestLevel = level; }
            }
            return best;
        }

        /// <summary>
        /// The level (1..) the owner has this support perk at: its best active old support building of this id, or
        /// the Meeting House's level when the house is active and carries this boon; 0 when neither.
        /// </summary>
        public static int LevelOf(MatchState s, GameDefs d, int owner, string id)
        {
            var b = Active(s, d, owner, id);
            int level = b == null ? 0 : TownTech.Level(s, b);
            return Math.Max(level, BoonLevel(s, d, owner, Array.IndexOf(Ids, id)));
        }

        /// <summary>Whether the owner has this support perk working (an old building or a Meeting House boon).</summary>
        public static bool Has(MatchState s, GameDefs d, int owner, string id) { return LevelOf(s, d, owner, id) > 0; }

        /// <summary>
        /// Percent strength of a perk from the owner's building of this id: 100 plus focusDepthPercent for each other
        /// support building id of the same focus the owner has active. 0 when the building is not active.
        /// </summary>
        public static int Depth(MatchState s, GameDefs d, int owner, string id)
        {
            if (!Has(s, d, owner, id)) return 0;
            int def = DefIndex.Building(d, id);
            string focus = def >= 0 ? d.buildings[def].focus : null;
            int pct = 100;
            if (string.IsNullOrEmpty(focus)) return pct;
            for (int i = 0; i < d.buildings.Count; i++)
            {
                var other = d.buildings[i];
                if (other.id == id || other.focus != focus) continue;
                if (Array.IndexOf(Ids, other.id) >= 0 && Has(s, d, owner, other.id)) pct += Rules(d).focusDepthPercent;
            }
            return pct;
        }

        /// <summary>The perk number for this level from a per-level list, scaled by <see cref="Depth"/>; 0 when inactive.</summary>
        public static int Perk(MatchState s, GameDefs d, int owner, string id, List<int> perLevel)
        {
            int level = LevelOf(s, d, owner, id);
            if (level <= 0 || perLevel == null || perLevel.Count == 0) return 0;
            int v = perLevel[Math.Min(level, perLevel.Count) - 1];
            return (int)((long)v * Depth(s, d, owner, id) / 100);
        }

        // The cached level and perk of support id k for the owner, valid inside Step.
        static int CLevel(MatchState s, int owner, int k) { return s.Support.Level[owner * Ids.Length + k]; }

        static int CPerk(MatchState s, int owner, int k, List<int> perLevel)
        {
            int level = CLevel(s, owner, k);
            if (level <= 0 || perLevel == null || perLevel.Count == 0) return 0;
            int v = perLevel[Math.Min(level, perLevel.Count) - 1];
            return (int)((long)v * s.Support.DepthPct[owner * Ids.Length + k] / 100);
        }

        /// <summary>A loaded save: the cached levels are kept (they are last tick's), unless their lists do not fit.</summary>
        internal static void FitCache(MatchState s, GameDefs d)
        {
            var st = s.Support;
            int n = s.Players.Length * Ids.Length;
            if (st.Level == null || st.DepthPct == null || st.Level.Length != n || st.DepthPct.Length != n) RefreshCache(s, d);
        }

        static void RefreshCache(MatchState s, GameDefs d)
        {
            var st = s.Support;
            int n = s.Players.Length * Ids.Length;
            if (st.Level == null || st.DepthPct == null || st.Level.Length != n || st.DepthPct.Length != n) { st.Level = new int[n]; st.DepthPct = new int[n]; }
            Array.Clear(st.Level, 0, n);
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner < 0 || b.Owner >= s.Players.Length || !b.Complete || b.Hp <= 0 || b.Workers < 1) continue;
                int k = Array.IndexOf(Ids, d.buildings[b.Def].id);
                if (k < 0) continue;
                int level = TownTech.Level(s, b);
                if (level > st.Level[b.Owner * Ids.Length + k]) st.Level[b.Owner * Ids.Length + k] = level;
            }
            for (int p = 0; p < s.Players.Length; p++)
                for (int k = 0; k < Ids.Length; k++)
                {
                    int level = BoonLevel(s, d, p, k);
                    if (level > st.Level[p * Ids.Length + k]) st.Level[p * Ids.Length + k] = level;
                }
            int depth = Rules(d).focusDepthPercent;
            for (int p = 0; p < s.Players.Length; p++)
                for (int k = 0; k < Ids.Length; k++)
                {
                    int def = DefIndex.Building(d, Ids[k]);
                    string focus = def >= 0 ? d.buildings[def].focus : null;
                    int pct = 100;
                    for (int o = 0; o < Ids.Length && !string.IsNullOrEmpty(focus); o++)
                    {
                        if (o == k || st.Level[p * Ids.Length + o] <= 0) continue;
                        int od = DefIndex.Building(d, Ids[o]);
                        if (od >= 0 && d.buildings[od].focus == focus) pct += depth;
                    }
                    st.DepthPct[p * Ids.Length + k] = pct;
                }
        }

        // ---- Grit ----

        /// <summary>Whether heroes use grit in this match: Badlands with a grit pool in the defs; in the core game it is their mana, on every map.</summary>
        public static bool GritOn(MatchState s, GameDefs d)
        {
            if (StreamStats.On(s, d)) return true;
            return s.Map.Layout == MapLayout.Badlands && Rules(d).gritMax > 0;
        }

        /// <summary>The hero's grit pool in milli-grit: gritMax, plus chapelPoolPercentPerLevel per Chapel level above 1.</summary>
        public static int GritMax(MatchState s, GameDefs d, HeroState h)
        {
            if (StreamStats.On(s, d)) return StreamStats.ManaMax(d, h) * 1000;
            var r = Rules(d);
            int level = s.Support.Level.Length == s.Players.Length * Ids.Length ? CLevel(s, h.Owner, Chap) : LevelOf(s, d, h.Owner, Chapel);
            int pct = 100 + (level > 1 ? r.chapelPoolPercentPerLevel * (level - 1) : 0);
            return (int)((long)r.gritMax * 1000 * pct / 100);
        }

        /// <summary>What the hero's ability costs, in milli-grit.</summary>
        public static int GritCost(MatchState s, GameDefs d, HeroState h) { return (StreamStats.On(s, d) ? StreamStats.AbilityMana(d, h) : Rules(d).gritCost) * 1000; }

        /// <summary>Whether the hero has the grit for its ability and this many milli-grit more (always, where grit is off).</summary>
        public static bool HasGrit(MatchState s, GameDefs d, HeroState h, int more = 0)
        {
            if (!GritOn(s, d)) return true;
            var g = Of(s, h);
            return g == null || g.Grit >= GritCost(s, d, h) + more;
        }

        /// <summary>Takes one ability's grit from the hero (nothing where grit is off).</summary>
        public static void SpendGrit(MatchState s, GameDefs d, HeroState h)
        {
            if (!GritOn(s, d)) return;
            var g = Of(s, h);
            if (g != null) g.Grit = Math.Max(0, g.Grit - GritCost(s, d, h));
        }

        // Regeneration (one cast per ability cooldown x gritRegenPercent) plus the Chapel's refill inside the own build
        // zone, both as a fraction over one common divisor so the carry is exact.
        static void Grit(MatchState s, GameDefs d, HeroState h, SupportHero g, Unit hero)
        {
            var r = Rules(d);
            int max = GritMax(s, d, h);
            if (g.Grit > max) g.Grit = max;
            if (g.Grit >= max) { g.GritRemainder = 0; return; }
            if (StreamStats.On(s, d))
            {
                int sum = StreamStats.ManaRegen(d, h) * 1000 + g.GritRemainder;
                g.Grit = Math.Min(max, g.Grit + sum / TicksPerMinute);
                g.GritRemainder = sum % TicksPerMinute;
                return;
            }
            var a = h.Def >= 0 && h.Def < d.heroes.Count ? d.heroes[h.Def].ability : null;
            int cooldown = a != null && a.cooldownTicks > 0 ? a.cooldownTicks : TicksPerMinute;
            long divisor = 100L * cooldown * TicksPerMinute;
            int regen = r.gritRegenPercent + CPerk(s, h.Owner, Chap, r.chapelRegenPercent);
            long numerator = (long)r.gritCost * 1000 * regen * TicksPerMinute;
            int chapel = Defence.InZone(s, d, h.Owner, hero.Pos) ? CPerk(s, h.Owner, Chap, r.chapelGritPerMinute) : 0;
            numerator += (long)chapel * 1000 * 100 * cooldown;
            numerator += g.GritRemainder;
            long grit = g.Grit + numerator / divisor;
            g.GritRemainder = (int)(numerator % divisor);
            if (grit >= max)
            {
                grit = max;
                g.GritRemainder = 0;
                if (chapel > 0) g.Refills++;
            }
            g.Grit = (int)grit;
        }

        // ---- The tick ----

        /// <summary>Runs right after HeroSystem.Step: perks, grit, gallop, calls.</summary>
        public static void Step(MatchState s, GameDefs d)
        {
            if (d.heroes == null || d.heroes.Count == 0 || s.Support.Heroes.Length != s.Heroes.Length) return;
            var r = Rules(d);
            RefreshCache(s, d);
            bool grit = GritOn(s, d);
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                var g = s.Support.Heroes[i];
                var hero = HeroSystem.HeroUnit(s, h);
                if (hero == null)
                {
                    g.Gallop = 0;
                    if (StreamStats.On(s, d)) g.Grit = GritMax(s, d, h); // it comes back with full mana
                    Respawn(s, d, h, g);
                    continue;
                }
                if (grit) Grit(s, d, h, g, hero);
                Train(s, d, h, g);
                int speed = CPerk(s, h.Owner, Coach, r.stagecoachSpeedPercent);
                if (speed <= 0) g.Gallop = 0;
                else if (Defence.InZone(s, d, h.Owner, hero.Pos)) g.Gallop = r.stagecoachGallopTicks;
                else if (g.Gallop > 0 && !Outworks.OnRoad(s, d, h.Owner, hero.Pos)) g.Gallop--; // land round: the Relay station
                g.GallopPercent = Math.Max(g.Gallop > 0 ? speed : 0, WellSystem.MountPercent(s, h)); // the Livery's fresh horse
            }
            for (int p = 0; p < s.Players.Length; p++) BankStep(s, d, p);
            TeamCalls.Step(s, d);
        }

        // Doc's Office: the dead hero's wait runs down faster; it never reaches 0 here, so HeroSystem still respawns it.
        static void Respawn(MatchState s, GameDefs d, HeroState h, SupportHero g)
        {
            if (h.Mode != HeroMode.Dead || h.RespawnTicks <= 1) { g.RespawnRemainder = 0; return; }
            int pct = CPerk(s, h.Owner, Doc, Rules(d).docRespawnSpeedPercent);
            if (pct <= 0) return;
            int sum = g.RespawnRemainder + pct;
            int extra = sum / 100;
            g.RespawnRemainder = sum % 100;
            h.RespawnTicks = Math.Max(1, h.RespawnTicks - extra);
        }

        // Training Yard: xp by the minute, more for a hero below the team's best level.
        static void Train(MatchState s, GameDefs d, HeroState h, SupportHero g)
        {
            var r = Rules(d);
            if (CLevel(s, h.Owner, Yard) <= 0) { g.XpRemainder = 0; return; }
            int best = 0, first = Teams.First(s, h.Owner);
            for (int slot = 0; slot < s.TeamSize; slot++) best = Math.Max(best, s.Heroes[first + slot].Level);
            var list = h.Level < best ? r.trainingBehindXpPerMinute : r.trainingAllXpPerMinute;
            int perMinute = CPerk(s, h.Owner, Yard, list);
            if (perMinute <= 0) return;
            int sum = g.XpRemainder + perMinute;
            g.XpRemainder = sum % TicksPerMinute;
            int xp = sum / TicksPerMinute;
            if (xp > 0) HeroRewards.AddXp(s, d, h, xp);
        }

        // Bank: for every camp the side clears, gold into the purses of its heroes in the jungle; once a minute, interest
        // on each hero's purse (capped per hero).
        static void BankStep(MatchState s, GameDefs d, int p)
        {
            var r = Rules(d);
            var side = s.Support.Sides[p];
            var cleared = s.Lane != null ? s.Lane.CampsCleared : null;
            int now = cleared != null && p < cleared.Length ? cleared[p] : 0;
            int newCamps = now - side.CampsSeen;
            side.CampsSeen = now;
            int level = CLevel(s, p, BankK);
            if (level <= 0) return;
            int first = Teams.First(s, p);
            if (newCamps > 0)
            {
                long bounty = (long)CPerk(s, p, BankK, r.bankCampPurse) * 1000 * newCamps;
                for (int slot = 0; slot < s.TeamSize; slot++)
                {
                    var h = s.Heroes[first + slot];
                    if (h.Mode == HeroMode.Jungle && HeroSystem.HeroUnit(s, h) != null) h.Purse += (int)bounty;
                }
            }
            if (s.Tick <= 0 || s.Tick % TicksPerMinute != 0) return;
            int pct = CPerk(s, p, BankK, r.bankPurseInterestPercent);
            var caps = r.bankPurseInterestCapGold;
            long cap = caps == null || caps.Count == 0 ? 0 : caps[Math.Min(level, caps.Count) - 1] * 1000L;
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = s.Heroes[first + slot];
                long interest = Math.Min(cap, (long)h.Purse * pct / 100);
                if (interest > 0) h.Purse += (int)interest;
            }
        }

        /// <summary>
        /// Doc's Office: extra hp regeneration (percent of max hp a minute) for a hero outside its build zone. Read by
        /// HeroSystem before this step runs, so it uses the levels cached on the previous tick.
        /// </summary>
        public static int FieldRegenPercent(MatchState s, GameDefs d, HeroState h, bool inZone)
        {
            if (inZone || s.Support == null || s.Support.Level.Length != s.Players.Length * Ids.Length) return 0;
            return CPerk(s, h.Owner, Doc, Rules(d).docFieldRegenPercentPerMinute);
        }

        /// <summary>
        /// The def a hero moves and fights with: the given def (its hero def with its items), or while it gallops a
        /// copy at the Stagecoach's speed.
        /// </summary>
        public static UnitDef HeroDef(MatchState s, GameDefs d, HeroState h, UnitDef plain)
        {
            var g = Of(s, h);
            if (g == null || g.GallopPercent <= 0) return plain;
            var st = s.Support;
            if (st.GallopDefs.Length != s.Heroes.Length)
            {
                st.GallopDefs = new UnitDef[s.Heroes.Length];
                st.GallopDefPercent = new int[s.Heroes.Length];
                st.GallopBase = new UnitDef[s.Heroes.Length];
            }
            int i = h.Index;
            if (st.GallopDefs[i] == null || st.GallopDefPercent[i] != g.GallopPercent || st.GallopBase[i] != plain)
            {
                st.GallopDefs[i] = new UnitDef
                {
                    id = plain.id, name = plain.name, hp = plain.hp, damage = plain.damage, range = plain.range,
                    cooldownTicks = plain.cooldownTicks,
                    speed = (int)((long)plain.speed * (100 + g.GallopPercent) / 100),
                    splashRadius = plain.splashRadius, costFood = plain.costFood, costGold = plain.costGold,
                    targeting = plain.targeting, preferredRow = plain.preferredRow, traits = plain.traits,
                };
                st.GallopDefPercent[i] = g.GallopPercent;
                st.GallopBase[i] = plain;
            }
            return st.GallopDefs[i];
        }

        /// <summary>Applies a team call if the command is one; false for any other command.</summary>
        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            if (c is PickBoon pick)
            {
                if (CheckPick(s, d, c.Player, pick.BuildingId, pick.Boon) == BoonResult.Ok) Side(s, c.Player).Boons.Add((int)pick.Boon);
                return true;
            }
            if (!(c is TeamCall call)) return false;
            TeamCalls.Issue(s, d, c.Player, call.Call, call.Lane);
            return true;
        }

        /// <summary>Adds all of this round's mutable state to the match checksum.</summary>
        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = s.Support;
            h.Add(st.Heroes.Length);
            foreach (var g in st.Heroes)
            {
                h.Add(g.Grit); h.Add(g.GritRemainder); h.Add(g.RespawnRemainder); h.Add(g.XpRemainder);
                h.Add(g.Gallop); h.Add(g.GallopPercent); h.Add(g.Refills); h.Add(g.Answering);
            }
            if (st.OpenCalls) h.Add(true);
            h.Add(st.Sides.Length);
            foreach (var side in st.Sides)
            {
                h.Add(side.Call); h.Add(side.CallTicks); h.Add(side.CallLane); h.Add(side.Shared);
                foreach (int cd in side.Cooldown) h.Add(cd);
                h.Add(side.CallsIssued); h.Add(side.LastAnswered); h.Add(side.CampsSeen);
                h.Add(side.Boons.Count);
                foreach (int k in side.Boons) h.Add(k);
            }
        }
    }
}
