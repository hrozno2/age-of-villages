using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The tech stream's mutable state (stream C): one entry per player, and one per building with tech.</summary>
    public sealed class TechState
    {
        /// <summary>One per player, in player order; made by <see cref="TechSystem.Init"/>.</summary>
        public TechPlayer[] Players;
        /// <summary>One per building that has bought a level or run a job, in order of first purchase.</summary>
        public List<BuildingTech> Buildings = new List<BuildingTech>();
        /// <summary>The core game: the town board's line of each building def (-1 for none); null in every other match.</summary>
        [NotSaved] internal int[] LineOf;
    }

    /// <summary>A town's tech: hall tier, research done, a star per board slot and the forge.</summary>
    public sealed class TechPlayer
    {
        public int HallTier = 1;
        /// <summary>The core game: the next hall tier is in line. The shop buys nothing by itself until it is paid.</summary>
        public bool HallWaits;
        /// <summary>Per research def: whether it is done.</summary>
        [SaveByDef(DefList.Research)] public bool[] Done;
        /// <summary>Per board slot: the star of its token, 1..3 (1 for an empty slot).</summary>
        public int[] Stars;
        /// <summary>The board slot whose token is being forged, or -1; ticks done and needed.</summary>
        public int ForgeSlot = -1, ForgeTicks, ForgeTotal;
        /// <summary>Bit per board slot whose token the running forge took (so a cancelled forge can put them back).</summary>
        public int ForgeTaken;
        /// <summary>The core game, per line of the town board: levels above the first, and ticks left of the one being raised (0 for none).</summary>
        [SaveByDef(DefList.Line)] public int[] Raised, RaiseTicks;
        /// <summary>Unit defs with the research done applied; derived from <see cref="Done"/>, so left out of the checksum.</summary>
        [NotSaved] internal UnitDef[] Effective;
    }

    public enum TechJob : byte { None, Level, Research, Upgrade, Tier }

    /// <summary>
    /// A building's level and the job it runs. JobWhat is the target level, research index, target def or target
    /// tier; the job is done on the step where JobTicks reaches JobTotal.
    /// </summary>
    public sealed class BuildingTech
    {
        public int BuildingId, Level = 1;
        public TechJob Job;
        [SaveDef(DefList.Research, When = nameof(Job), Is = (int)TechJob.Research), SaveDef(DefList.Building, When = nameof(Job), Is = (int)TechJob.Upgrade)]
        public int JobWhat;
        public int JobTicks, JobTotal;
    }

    /// <summary>Why a tech purchase was refused; the checks report the first failure.</summary>
    public enum TechResult : byte
    {
        Ok, Unknown, NotOwned, Unfinished, NoLevels, MaxLevel, NeedsTier, NeedsStaff, Busy, CannotAfford, AlreadyDone,
        NeedsResearch, InProgressElsewhere, WrongBuilding, NotATower, NotAnUpgrade, MaxTier, NoToken, MaxStar, TooFew,
        NeedsSmithy, NeedsSmithyLevel, Forging, NoLaneTowers,
    }

    /// <summary>What a purchase costs, in whole units, and how many ticks of work it takes.</summary>
    public struct TechPrice
    {
        public int Wood, Gold, Ticks;
    }

    /// <summary>The tech stream's numbers, read from the "tech" block of defs.json (stream C). A missing block loads as an empty object.</summary>
    [Serializable]
    public class TechRules
    {
        /// <summary>The highest building level; each level above 1 adds the level percents below once.</summary>
        public int maxLevel, levelHpPercent, levelOutputPercent, levelHousingPercent, levelTokens, levelTowerDamagePercent;
        /// <summary>Entry L-1 is the price of level L, in percent of the def's own cost and buildTicks; entry 0 is 0.</summary>
        public List<int> levelCostPercent, levelTicksPercent;
        /// <summary>Tier i+1 is entry i; the first is where every town starts and costs nothing.</summary>
        public List<HallTierDef> hallTiers;
        public List<ResearchDef> research;
        /// <summary>How many tokens of one unit and star fuse into one of the next star.</summary>
        public int fuseCount;
        /// <summary>Per star (index star - 1): the hp and damage percent at spawn, the forge ticks and the Smithy level needed to forge it.</summary>
        public List<int> starPercent, fuseTicks, fuseSmithyLevel;
    }

    /// <summary>
    /// The tech stream's system (stream C), already wired into the tick, the command switch, the checksum and the defs
    /// validation.
    /// </summary>
    public static class TechSystem
    {
        /// <summary>Called at the end of <c>CreateState</c>, once the rest of the match exists.</summary>
        internal static void Init(MatchState s, GameDefs d)
        {
            int research = d.tech == null || d.tech.research == null ? 0 : d.tech.research.Count;
            var t = s.Tech;
            t.Players = new TechPlayer[s.Players.Length];
            for (int p = 0; p < t.Players.Length; p++)
            {
                var stars = new int[s.Players[p].BoardSlots.Length];
                for (int i = 0; i < stars.Length; i++) stars[i] = 1;
                t.Players[p] = new TechPlayer { Done = new bool[research], Stars = stars };
            }
            if (t.Buildings == null) t.Buildings = new List<BuildingTech>();
        }

        /// <summary>Runs once per tick at this system's place in the tick order (see Match.Tick).</summary>
        internal static void Step(MatchState s, GameDefs d)
        {
            TechJobs.Prune(s);
            for (int p = 0; p < s.Tech.Players.Length; p++) if (TownTech.HallWaits(s, p) && TownTech.CheckTier(s, d, p) == TechResult.Ok) TechJobs.StartTier(s, d, p);
            TechJobs.Step(s, d);
            TownLines.Step(s, d);
            Fusion.Step(s, d);
        }

        /// <summary>Applies the command if it is this stream's and returns true; returns false for any other. An invalid command of its own is ignored, never thrown on.</summary>
        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            switch (c)
            {
                case BuyHallTier hall:
                    var can = TownTech.CheckTier(s, d, c.Player);
                    if (can == TechResult.Ok) TechJobs.StartTier(s, d, c.Player);
                    else if (can == TechResult.CannotAfford && hall.Wait && Stream.On(s)) s.Tech.Players[c.Player].HallWaits ^= true;
                    return true;
                case BuyLevel bl:
                    if (TownTech.CheckLevel(s, d, c.Player, bl.BuildingId) == TechResult.Ok) TechJobs.StartLevel(s, d, bl.BuildingId);
                    return true;
                case StartResearch sr:
                    if (TownTech.CheckResearch(s, d, c.Player, sr.BuildingId, sr.Research) == TechResult.Ok)
                        TechJobs.StartResearch(s, d, sr.BuildingId, sr.Research);
                    return true;
                case UpgradeTower ut:
                    if (TownTech.CheckUpgrade(s, d, c.Player, ut.BuildingId, ut.Into) == TechResult.Ok)
                        TechJobs.StartUpgrade(s, d, ut.BuildingId, ut.Into);
                    return true;
                case FuseTokens ft:
                    if (Fusion.Check(s, d, c.Player, ft.Slot) == TechResult.Ok) Fusion.Start(s, d, c.Player, ft.Slot);
                    return true;
                case MoveBoardToken mt:
                    Board.Move(s, d, c.Player, mt.From, mt.To);
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Adds all of this stream's mutable state to the match checksum.</summary>
        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var t = s.Tech;
            h.Add(t.Players.Length);
            foreach (var p in t.Players)
            {
                h.Add(p.HallTier);
                if (p.HallWaits) h.Add(p.HallWaits);
                h.Add(p.Done.Length);
                for (int i = 0; i < p.Done.Length; i++) h.Add(p.Done[i]);
                h.Add(p.Stars.Length);
                for (int i = 0; i < p.Stars.Length; i++) h.Add(p.Stars[i]);
                h.Add(p.ForgeSlot); h.Add(p.ForgeTicks); h.Add(p.ForgeTotal); h.Add(p.ForgeTaken);
            }
            h.Add(t.Buildings.Count);
            foreach (var e in t.Buildings)
            {
                h.Add(e.BuildingId); h.Add(e.Level); h.Add((int)e.Job);
                h.Add(e.JobWhat); h.Add(e.JobTicks); h.Add(e.JobTotal);
            }
            TownLines.Checksum(s, ref h);
            h.Add(s.Units.Count);
            foreach (var u in s.Units) { h.Add(u.PlainMaxHp); h.Add(u.PlainDamage); h.Add(u.Star); }
        }

        /// <summary>Adds one message per fault in <c>d.tech</c>. Errors must start with <c>tech.</c> so a missing block can be told from a real fault.</summary>
        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = d.tech;
            if (r.maxLevel < 1) errors.Add("tech.maxLevel must be at least 1, not " + r.maxLevel);
            LevelPercents(r.levelCostPercent, "levelCostPercent", r.maxLevel, errors);
            LevelPercents(r.levelTicksPercent, "levelTicksPercent", r.maxLevel, errors);
            NotNegative(r.levelHpPercent, "levelHpPercent", errors);
            NotNegative(r.levelOutputPercent, "levelOutputPercent", errors);
            NotNegative(r.levelHousingPercent, "levelHousingPercent", errors);
            NotNegative(r.levelTokens, "levelTokens", errors);
            NotNegative(r.levelTowerDamagePercent, "levelTowerDamagePercent", errors);

            var tiers = r.hallTiers;
            if (tiers == null || tiers.Count == 0) errors.Add("tech.hallTiers is empty");
            else
            {
                var first = tiers[0];
                if (first.costWood != 0 || first.costGold != 0 || first.ticks != 0)
                    errors.Add("tech.hallTiers[0] '" + first.name + "' is where towns start and must cost nothing");
                for (int i = 1; i < tiers.Count; i++)
                    if (tiers[i].costWood < 0 || tiers[i].costGold < 0 || tiers[i].ticks < 1)
                        errors.Add("tech.hallTiers[" + i + "] '" + tiers[i].name + "' needs costs of at least 0 and ticks of at least 1");
            }

            int maxTier = TownTech.MaxTier(d);
            if (d.buildings != null)
                foreach (var b in d.buildings)
                    if (b.hallTier < 0 || b.hallTier > maxTier)
                        errors.Add("tech.building '" + b.id + "' has hallTier " + b.hallTier + ", outside 0.." + maxTier);
            ValidateUpgrades(d, errors);
            ValidateResearch(d, maxTier, errors);
            ValidateFusion(r, errors);
        }

        // fuseCount at least 2; starPercent, fuseTicks and fuseSmithyLevel one entry per star, starPercent[0] 100 (a
        // 1-star is the plain unit), the others at least 1, ticks and levels not negative.
        static void ValidateFusion(TechRules r, List<string> errors)
        {
            if (r.fuseCount < 2) errors.Add("tech.fuseCount must be at least 2, not " + r.fuseCount);
            int stars = r.starPercent == null ? 0 : r.starPercent.Count;
            if (stars < 1) { errors.Add("tech.starPercent is empty"); return; }
            if (r.starPercent[0] != 100) errors.Add("tech.starPercent[0] must be 100, not " + r.starPercent[0]);
            for (int i = 1; i < stars; i++)
                if (r.starPercent[i] < 1) errors.Add("tech.starPercent[" + i + "] must be at least 1");
            PerStar(r.fuseTicks, "fuseTicks", stars, errors);
            PerStar(r.fuseSmithyLevel, "fuseSmithyLevel", stars, errors);
        }

        static void PerStar(List<int> list, string name, int stars, List<string> errors)
        {
            int n = list == null ? 0 : list.Count;
            if (n != stars) { errors.Add("tech." + name + " has " + n + " entries, not one per star (" + stars + ")"); return; }
            for (int i = 0; i < n; i++)
                if (list[i] < 0) errors.Add("tech." + name + "[" + i + "] is negative");
        }

        static readonly string[] ResearchStats =
            { TownTech.CreepHp, TownTech.CreepDamage, TownTech.CreepRange, TownTech.CreepSpeed, TownTech.LaneTowerHp };

        // upgradeOf: empty, or a known def that is no upgrade itself, of the same size; the upgrade must shoot.
        static void ValidateUpgrades(GameDefs d, List<string> errors)
        {
            if (d.buildings == null) return;
            foreach (var b in d.buildings)
            {
                if (string.IsNullOrEmpty(b.upgradeOf)) continue;
                int of = DefIndex.Building(d, b.upgradeOf);
                if (of < 0) { errors.Add("tech.building '" + b.id + "' is an upgrade of unknown building '" + b.upgradeOf + "'"); continue; }
                var from = d.buildings[of];
                if (!string.IsNullOrEmpty(from.upgradeOf))
                    errors.Add("tech.building '" + b.id + "' upgrades '" + from.id + "', which is itself an upgrade");
                else if (from.width != b.width || from.height != b.height)
                    errors.Add("tech.building '" + b.id + "' is " + b.width + "x" + b.height + " but upgrades the " + from.width + "x" + from.height + " '" + from.id + "'");
                if (b.towerDamage <= 0) errors.Add("tech.building '" + b.id + "' is a tower upgrade with towerDamage " + b.towerDamage);
            }
        }

        // Ids unique; building known; requires empty or known; stat in the set; unit empty or known; hallTier
        // 0..MaxTier; ticks and amount not negative.
        static void ValidateResearch(GameDefs d, int maxTier, List<string> errors)
        {
            var list = d.tech.research;
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                string at = "tech.research '" + r.id + "'";
                for (int j = 0; j < i; j++)
                    if (list[j].id == r.id) { errors.Add(at + " is defined twice"); break; }
                if (DefIndex.Building(d, r.building) < 0) errors.Add(at + " is bought at unknown building '" + r.building + "'");
                if (!string.IsNullOrEmpty(r.requires) && TownTech.ResearchIndex(d, r.requires) < 0)
                    errors.Add(at + " requires unknown research '" + r.requires + "'");
                if (Array.IndexOf(ResearchStats, r.stat) < 0) errors.Add(at + " has unknown stat '" + r.stat + "'");
                if (!string.IsNullOrEmpty(r.unit) && DefIndex.Unit(d, r.unit) < 0) errors.Add(at + " names unknown unit '" + r.unit + "'");
                if (r.hallTier < 0 || r.hallTier > maxTier) errors.Add(at + " has hallTier " + r.hallTier + ", outside 0.." + maxTier);
                if (r.ticks < 0) errors.Add(at + " has negative ticks");
                if (r.amount < 0) errors.Add(at + " has a negative amount");
            }
        }

        // maxLevel entries, the first 0 (level 1 is the building itself), none negative.
        static void LevelPercents(List<int> list, string name, int maxLevel, List<string> errors)
        {
            int n = list == null ? 0 : list.Count;
            if (n != maxLevel) { errors.Add("tech." + name + " has " + n + " entries, not maxLevel " + maxLevel); return; }
            if (n > 0 && list[0] != 0) errors.Add("tech." + name + "[0] must be 0, not " + list[0]);
            for (int i = 1; i < n; i++)
                if (list[i] < 0) errors.Add("tech." + name + "[" + i + "] is negative");
        }

        static void NotNegative(int value, string name, List<string> errors)
        {
            if (value < 0) errors.Add("tech." + name + " is negative");
        }
    }
}
