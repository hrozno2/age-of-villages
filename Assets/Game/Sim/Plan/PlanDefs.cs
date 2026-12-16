using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The "plan" block of defs.json (loop-town round): what each hero likes and its one sidequest, the named sets,
    /// the neighbour pairs, the formation styles creeps take round a hero, and the bot's numbers. A missing block turns
    /// the town plan off.
    /// </summary>
    [Serializable]
    public class PlanRules
    {
        public List<PlanHero> heroes;
        public List<PlanSet> sets;
        public List<PlanPair> pairs;
        public List<PlanStyle> styles;
        /// <summary>Formation: creeps within leash (milli-tiles) of their hero follow it while it walks at least minWalk
        /// toward its lane goal and has at least minBonded liked creeps near; a creep more than slack ahead of its place
        /// keeps walking its lane; a creep within hold of its place stands there.</summary>
        public int leash, minWalk, slack, minBonded, hold;
        /// <summary>Balance3: a lane hero ahead of all its lane's creeps waits for its wave when the nearest of them
        /// behind it is within waitReach (milli-tiles; 0 off); leading a formation forward it walks no faster than
        /// pacePercent of its slowest creep's speed (0 off). minBonded 0: any creeps form up.</summary>
        public int waitReach, pacePercent;
        /// <summary>Bot: from this tick it builds toward its heroes' likes, sets and sidequests, at most one such
        /// building per botGapTicks, keeping botReserveWood and botReserveGold.</summary>
        public int botFromTicks, botGapTicks, botReserveWood, botReserveGold;
    }

    /// <summary>
    /// One bonus. kind: HeroDamage, HeroStructure, AbilityPower, AbilityHaste, HeroTough, HeroRegen (a hero's own) or
    /// TowerDamage, CreepDamage, CreepStructure, CampReward (the team's, as the comps' bonuses).
    /// </summary>
    [Serializable]
    public class PlanBonus
    {
        public string kind;
        public int percent;
    }

    /// <summary>A building (or a Meeting House boon, by its support id) a hero likes, and what each one owned gives it.</summary>
    [Serializable]
    public class PlanLike
    {
        public string id, kind;
        public int percent;
    }

    /// <summary>
    /// One checkable fact. Building: at least count complete buildings with an id in ids. Tokens: at least count board
    /// slots holding unit id. TownWall: the Town Wall at level or higher. HouseLevel: a finished Meeting House at level
    /// or higher. Outlying: at least count own camps standing on resource points outside the own build zone.
    /// </summary>
    [Serializable]
    public class PlanPart
    {
        public string kind, id, text;
        public List<string> ids;
        public int count, level;
    }

    /// <summary>A hero's one sidequest: all parts at once (for holdTicks ticks in all, when set), then reward for good.</summary>
    [Serializable]
    public class PlanQuest
    {
        public string name, text;
        public List<PlanPart> parts;
        public int holdTicks;
        public PlanBonus reward;
    }

    /// <summary>One hero's entry: its formation style, its liked buildings and its sidequest.</summary>
    [Serializable]
    public class PlanHero
    {
        public string hero, style;
        public List<PlanLike> likes;
        public PlanQuest quest;
    }

    /// <summary>A named set: one complete building of each id in ids switches the team bonus on.</summary>
    [Serializable]
    public class PlanSet
    {
        public string id, name;
        public List<string> ids;
        public PlanBonus bonus;
    }

    /// <summary>
    /// A neighbour pair: a complete building with an id in a within gap tiles (1: touching) of one with an id in b, or with
    /// onField, a windmill on a field. text says what it does; an old pair works through the buildings' own modifiers
    /// (bonus kind empty), a new one switches bonus on for the team.
    /// </summary>
    [Serializable]
    public class PlanPair
    {
        public string id, name, text;
        public List<string> a, b;
        public int gap;
        public bool onField;
        public PlanBonus bonus;
    }

    /// <summary>
    /// How a lane's creeps arrange round a hero. shape: Line (rows of perRow, spacing apart, the first forward of the
    /// hero, each next rowGap nearer), Wedge (a point forward, each pair behind rowGap further back and spacing wider),
    /// Ring (radius round the hero), Flanks (both sides, side out, each next spacing further back). Milli-tiles.
    /// </summary>
    [Serializable]
    public class PlanStyle
    {
        public string id, name, text, shape;
        public int forward, spacing, perRow, rowGap, radius, side;
    }
}
