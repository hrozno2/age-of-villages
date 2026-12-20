using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The objectives lane's numbers, read from Assets/Game/Data/Resources/objectives.json (its own file, not defs.json).
    /// The view loads it at start-up and the sim tests from the file; either sets <see cref="Shipped"/>. With no defs
    /// loaded, or a match whose setup names no objective, <see cref="ObjectiveSystem"/> does nothing at all.
    /// </summary>
    [Serializable]
    public class ObjectiveDefs
    {
        /// <summary>The defs every new match reads; null: objectives off everywhere.</summary>
        public static ObjectiveDefs Shipped;

        public ObjectiveTiming timing = new ObjectiveTiming();
        /// <summary>The clock of big fights (setup "fights"); timing is the clock of a match with one objective throughout.</summary>
        public ObjectiveTiming fights = new ObjectiveTiming();
        public ObjectiveContest contest = new ObjectiveContest();
        public List<ObjectiveDef> objectives = new List<ObjectiveDef>();
        public RandomEventRules events = new RandomEventRules();
        /// <summary>Big fights: what differs on one map (an objective left out of its draw, a site moved). None: nothing does.</summary>
        public List<ObjectiveMapDef> maps = new List<ObjectiveMapDef>();

        /// <summary>The map's own entry, or null. Layouts of the Badlands family go by their exact shape.</summary>
        public ObjectiveMapDef MapOf(MapDef map)
        {
            if (maps == null || map == null) return null;
            string name = (map.Features != null ? map.Features.Shape : map.Layout).ToString();
            for (int i = 0; i < maps.Count; i++) if (maps[i] != null && maps[i].layout == name) return maps[i];
            return null;
        }

        /// <summary>Whether this objective may be drawn as a big fight on the map.</summary>
        public bool Fits(MapDef map, int objective)
        {
            var m = MapOf(map);
            return m == null || m.leaveOut == null || !m.leaveOut.Contains(objectives[objective].id);
        }

        /// <summary>Index of the objective with this id, or -1.</summary>
        public int IndexOf(string id)
        {
            if (objectives == null || string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < objectives.Count; i++) if (objectives[i].id == id) return i;
            return -1;
        }

        /// <summary>One message per fault; empty when the defs are sound.</summary>
        public List<string> Validate()
        {
            var e = new List<string>();
            foreach (var (t, name) in new[] { (timing, "timing"), (fights, "fights") })
            {
                if (t.firstStartTicks <= t.warningTicks) e.Add(name + ".firstStartTicks must come after the warning");
                if (t.repeatTicks < 600) e.Add(name + ".repeatTicks must be at least 600");
                if (t.warningTicks < 0) e.Add(name + ".warningTicks must not be negative");
                if (objectives == null) continue;
                foreach (var o in objectives)
                    if (o.activeTicks + t.warningTicks >= t.repeatTicks) e.Add(o.id + ": activeTicks overlaps the next round (" + name + ")");
            }
            if (maps != null)
                foreach (var m in maps)
                {
                    if (!Enum.TryParse(m.layout, out MapLayout _)) e.Add("maps: unknown layout '" + m.layout + "'");
                    if (m.leaveOut != null) foreach (var id in m.leaveOut) if (IndexOf(id) < 0) e.Add("maps " + m.layout + ": unknown objective '" + id + "'");
                }
            if (contest.heroes < 1) e.Add("contest.heroes must be at least 1");
            if (objectives == null || objectives.Count == 0) e.Add("no objectives");
            else
                foreach (var o in objectives)
                {
                    if (ObjectiveSystem.KindOf(o.kind) == ObjectiveKind.None) e.Add(o.id + ": unknown kind '" + o.kind + "'");
                    if (o.sites == null || o.sites.Count == 0) e.Add(o.id + ": needs a site");
                    if (o.activeTicks < 100) e.Add(o.id + ": activeTicks must be at least 100");
                    if (o.radius < 1000) e.Add(o.id + ": radius must be at least one tile (1000)");
                    if (string.IsNullOrEmpty(o.name)) e.Add(o.id + ": needs a name");
                }
            if (events.kinds == null) e.Add("events.kinds missing");
            else
                foreach (var k in events.kinds)
                    if (RandomEvents.KindOf(k.kind) == RandomEventKind.None) e.Add("event " + k.id + ": unknown kind '" + k.kind + "'");
            if (events.count < 0 || (events.kinds != null && events.count > events.kinds.Count)) e.Add("events.count must be 0..the number of kinds");
            return e;
        }
    }

    /// <summary>When rounds come: the first start, the warning before each, the gap between starts, and how the reward grows.</summary>
    [Serializable]
    public class ObjectiveTiming
    {
        /// <summary>Tick the first round starts; the warning (and the announcement) comes warningTicks before it.</summary>
        public int firstStartTicks, warningTicks, repeatTicks;
        /// <summary>No round starts after this tick (0: no limit).</summary>
        public int lastStartTicks;
        /// <summary>Each round after the first raises the reward by this many percent, up to maxRewardPercent in all.</summary>
        public int rewardStepPercent, maxRewardPercent;
        /// <summary>The first round's reward in percent (0: 100).</summary>
        public int firstRewardPercent;
    }

    /// <summary>How the hero AI answers a round.</summary>
    [Serializable]
    public class ObjectiveContest
    {
        /// <summary>Heroes per side sent to the objective (a player may change it with <see cref="SetObjectiveCommit"/>).</summary>
        public int heroes;
        /// <summary>A hero below this hp percent is left to its own business (retreat, heal) instead of going.</summary>
        public int minHpPercent;
        /// <summary>Milli-tiles the heroes spread round the spot they are sent to, so they do not stand on one point.</summary>
        public int spreadMilli;
        /// <summary>Random events: a hero within this many tiles of a merchant or a strike may go for it (one per side).</summary>
        public int eventSeekTiles;
        /// <summary>Big fights, the bot's answer: it rides with at least botRideHeroes heroes on their feet at botRideHpPercent
        /// hp or more, and even then holds its lanes botHoldPercent times in a hundred.</summary>
        public int botRideHeroes, botRideHpPercent, botHoldPercent;
    }

    /// <summary>Big fights: one map's differences. sites moves named points (to fx, fy) for this map only.</summary>
    [Serializable]
    public class ObjectiveMapDef
    {
        /// <summary>A MapLayout name.</summary>
        public string layout;
        /// <summary>Objective ids this map cannot hold.</summary>
        public List<string> leaveOut = new List<string>();
        public List<ObjectiveSiteDef> sites = new List<ObjectiveSiteDef>();
    }

    /// <summary>A place on the map: a named point of the layout when the map has one, else fx, fy in permille of its size.</summary>
    [Serializable]
    public class ObjectiveSiteDef
    {
        public string point;
        public int fx, fy;
        /// <summary>The place in a few words for the player ("the north hideout"); empty: the objective's own.</summary>
        public string place;
    }

    /// <summary>One objective (all six share one shape; each kind reads the numbers it needs).</summary>
    [Serializable]
    public class ObjectiveDef
    {
        public string id, name, kind;
        /// <summary>The announcement, the warning line and the line for the winner (the view puts the side's name in front).</summary>
        public string announce, warn, won;
        /// <summary>Where it is fought and what the winner gets, in a few words each (the line at the top of the screen).</summary>
        public string place, prize;
        public List<ObjectiveSiteDef> sites = new List<ObjectiveSiteDef>();
        /// <summary>Heroes per side sent (0: contest.heroes).</summary>
        public int heroes;
        /// <summary>Milli-tiles a hero must stand within to count at a site, the mover or the outlaw.</summary>
        public int radius;
        /// <summary>The longest a round lasts once started; then it is settled on what stands.</summary>
        public int activeTicks;
        /// <summary>Ticks of uncontested presence to capture a site (wells, beacon), channel the relic or rob the wagon.</summary>
        public int captureTicks;
        /// <summary>Wells: holding both this long ends the round at once. Relic: channel lost per tick while contested.</summary>
        public int holdTicks, decay;
        /// <summary>Wagon and herd: milli-tiles a tick (the herd: per hero of difference, up to three).</summary>
        public int speed;
        /// <summary>Outlaw: his hit points, his shot, its cooldown and its range (milli-tiles), and his names.</summary>
        public int hp, damage, cooldownTicks, range;
        public List<string> names = new List<string>();

        // ---- the reward (each amount and percent grows with the round, see ObjectiveTiming) ----
        /// <summary>How long the timed parts of the reward last.</summary>
        public int rewardTicks;
        /// <summary>The winner's wave creeps: more hp and damage. The loser's: less damage (thirst).</summary>
        public int creepPercent, thirstPercent;
        /// <summary>The loser's towers deal this much less damage (the storm blinds them).</summary>
        public int towerBlindPercent;
        /// <summary>The winner's heroes deal this much more damage.</summary>
        public int heroDamagePercent;
        /// <summary>Town gold and food, and gold and xp for each winning hero (within rewardRadius milli-tiles; 0: all of them).</summary>
        public int gold, food, purse, xp, rewardRadius;
        /// <summary>Relic: the machine's shot at the enemy's front tower, in percent of its max hp, never below floorPercent hp.</summary>
        public int machineDamagePercent, machineFloorPercent;
        /// <summary>Units the winner gets (hired gun, stampede): which unit, how many, how much stronger, how long they last.</summary>
        public string spawnUnit;
        public int spawnCount, spawnHpPercent, spawnDamagePercent, spawnTicks;
    }

    /// <summary>The small random events: how many a match gets and when, and each kind's numbers.</summary>
    [Serializable]
    public class RandomEventRules
    {
        public int count, firstTicks, lastTicks;
        /// <summary>Big fights: an event waits until this many ticks after a fight, needs minRoomTicks before the next one's
        /// warning (or its own length, when shorter) and is cut to end marginTicks before it.</summary>
        public int marginTicks, minRoomTicks;
        public List<RandomEventDef> kinds = new List<RandomEventDef>();
        /// <summary>Fair spots events use when they need a place (the merchant, the deserters, a strike without a resource point).</summary>
        public List<ObjectiveSiteDef> sites = new List<ObjectiveSiteDef>();
    }

    [Serializable]
    public class RandomEventDef
    {
        public string id, name, kind, line;
        public int durationTicks;
        /// <summary>Kind-specific: food, gold, people, purse, the number of units, a percent, and a hold time.</summary>
        public int amount, gold, purse, count, percent, captureTicks, radius;
        public string unit;
        /// <summary>Merchant: the item tier he carries.</summary>
        public int tier;
    }
}
