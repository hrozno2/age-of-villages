using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Content wave: Ironhorse Cut's Night Freight and Switch House, the Wheelhouse's Wheel and Croupier's Post, and the
    /// storm answers, from the "frontier" block of defs.json. A missing half means that mechanic does not exist. Every
    /// number is a first guess, to be tuned by batch.
    /// </summary>
    [Serializable]
    public class FrontierRules
    {
        public NightFreightRules freight;
        public WheelRules wheel;
        public StormAnswerRules storm;
        /// <summary>Buildings a hero walks up to for an effect, which then recharge (see <see cref="WellSystem"/>).</summary>
        public WellRules wells;
    }

    /// <summary>The Night Freight: a train down one of the Cut's lanes on a schedule, hitting like the Badlands train.</summary>
    [Serializable]
    public class NightFreightRules
    {
        public string name;
        /// <summary>Tick the first run starts, ticks between run starts, and the warning before each.</summary>
        public int firstRunTicks, intervalTicks, warningTicks;
        /// <summary>The lane it takes when nobody has thrown a switch.</summary>
        public int lane;
        /// <summary>Milli-tiles a tick, the train's length and half its width in milli-tiles.</summary>
        public int speed, length, halfWidth;
        /// <summary>The share of the train's damage (the "train" block) a hit unit takes, and the share of that the side that threw the switch takes.</summary>
        public int damagePercent, throwerPercent;
        /// <summary>A hero leaves the rails when the train is within this many ticks of it, and waits this many milli-tiles off the edge.</summary>
        public int dodgeLeadTicks, dodgeMargin;
        public SwitchHouseRules switchHouse;
    }

    [Serializable]
    public class SwitchHouseRules
    {
        /// <summary>The Switch House. Added to the defs' buildings; offered only on Ironhorse Cut.</summary>
        public BuildingDef building;
        /// <summary>It must stand within this many tiles of a rail bed; a town may have this many.</summary>
        public int railReach, cap;
        /// <summary>A throw's price, and ticks before the same side may throw again.</summary>
        public int costGold, cooldownTicks;
        /// <summary>The bot builds one from this tick, and throws when the enemy leads a lane by this many fighters.</summary>
        public int botFromTicks, botLead;
    }

    /// <summary>The Wheel: each time the Thunderbird of the Wheelhouse falls, one of six events is drawn for the whole map.</summary>
    [Serializable]
    public class WheelRules
    {
        public string name;
        /// <summary>How long an event lasts, and how long Snake Eyes does.</summary>
        public int eventTicks, snakeEyesTicks;
        /// <summary>The six events in the order of <see cref="WheelEvent"/> (the first entry is event 1).</summary>
        public List<WheelEventDef> events;
        /// <summary>Powder Night: a fallen fighter's burst, in damage and milli-tiles.</summary>
        public int powderDamage, powderRadius;
        /// <summary>Gravecall: the fighter that rises, how many at each ruin, and the share of its health and damage it has.</summary>
        public string graveUnit;
        public int graveCount, graveHpPercent, graveDamagePercent;
        /// <summary>Gold Rain: percent off building costs. Double Stakes: percent of the usual hero purse for a kill.</summary>
        public int goldRainPercent, stakesPercent;
        /// <summary>Dead Calm: every calmEveryTicks, fighters and heroes of both towns mend this percent of their health.</summary>
        public int calmHealPercent, calmEveryTicks;
        public CroupierRules croupier;
    }

    [Serializable]
    public class WheelEventDef
    {
        public string id, name, text;
    }

    [Serializable]
    public class CroupierRules
    {
        /// <summary>The Croupier's Post. Added to the defs' buildings; offered only at the Wheelhouse.</summary>
        public BuildingDef building;
        /// <summary>Posts a town may have; each one complete strikes one event of its town's choice from the Wheel.</summary>
        public int cap;
        public int botFromTicks;
    }

    /// <summary>The storm answers: the Lightning Rod, the Brazier and the Bucket Brigade. Each is offered only under the weather it answers.</summary>
    [Serializable]
    public class StormAnswerRules
    {
        public StormPostRules rod, brazier;
        /// <summary>Lightning Rod: percent more damage for the next wave on the nearest lane after the rod is struck.</summary>
        public int rodWavePercent;
        public BrigadeRules brigade;
        /// <summary>Every emberEveryTicks of an ashfall, and always within lavaReach tiles of lava, a wooden building loses emberDamage health, never below emberFloorPercent of it.</summary>
        public int emberEveryTicks, emberDamage, emberFloorPercent, lavaReach;
        /// <summary>The ids of buildings embers do not harm (stone and iron); lane towers, halls and walls never burn.</summary>
        public List<string> fireproof;
    }

    [Serializable]
    public class StormPostRules
    {
        public BuildingDef building;
        /// <summary>The post works this far, in milli-tiles.</summary>
        public int radius;
        /// <summary>It goes in the town, or within this many tiles of one of the town's standing lane towers.</summary>
        public int towerReach;
        public int cap, botFromTicks, botCount;
    }

    [Serializable]
    public class BrigadeRules
    {
        public string name, text;
        public int costWood, costGold, botFromTicks;
    }

    public static class FrontierDefs
    {
        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = d.frontier;
            if (r == null) return;
            if (r.freight != null) Freight(d, r.freight, errors);
            if (r.wheel != null) Wheel(d, r.wheel, errors);
            if (r.storm != null) Storm(r.storm, errors);
            if (r.wells != null) WellSystem.Validate(r.wells, errors);
        }

        static void Freight(GameDefs d, NightFreightRules f, List<string> errors)
        {
            const string who = "frontier.freight";
            if (string.IsNullOrEmpty(f.name)) errors.Add(who + " has no name");
            if (d.train == null) errors.Add(who + " uses the train's damage, but there is no train block");
            if (f.firstRunTicks < 1 || f.intervalTicks < 1 || f.warningTicks < 1 || f.speed < 1 || f.length < 1 || f.halfWidth < 1)
                errors.Add(who + ": firstRunTicks, intervalTicks, warningTicks, speed, length and halfWidth must be at least 1");
            if (f.lane < 0 || f.lane > 2) errors.Add(who + ".lane is " + f.lane + "; it must be 0 to 2");
            if (f.damagePercent < 1 || f.throwerPercent < 0 || f.throwerPercent > 100) errors.Add(who + ": damagePercent must be at least 1 and throwerPercent 0..100");
            if (f.dodgeLeadTicks < 0 || f.dodgeMargin < 0) errors.Add(who + ": dodgeLeadTicks and dodgeMargin must not be negative");
            var h = f.switchHouse;
            if (h == null) return;
            Building(h.building, who + ".switchHouse", errors);
            if (h.railReach < 1 || h.cap < 1 || h.costGold < 0 || h.cooldownTicks < 1 || h.botFromTicks < 0 || h.botLead < 1)
                errors.Add(who + ".switchHouse: railReach, cap, cooldownTicks and botLead must be at least 1, costGold and botFromTicks 0 or more");
        }

        static void Wheel(GameDefs d, WheelRules w, List<string> errors)
        {
            const string who = "frontier.wheel";
            if (string.IsNullOrEmpty(w.name)) errors.Add(who + " has no name");
            if (w.eventTicks < 1 || w.snakeEyesTicks < 1) errors.Add(who + ": eventTicks and snakeEyesTicks must be at least 1");
            if (w.events == null || w.events.Count != WheelSystem.Events) errors.Add(who + ".events must have " + WheelSystem.Events + " entries");
            else foreach (var e in w.events) if (e == null || string.IsNullOrEmpty(e.name) || string.IsNullOrEmpty(e.text)) errors.Add(who + ".events: an entry has no name or text");
            if (w.powderDamage < 1 || w.powderRadius < 1) errors.Add(who + ": powderDamage and powderRadius must be at least 1");
            if (DefIndex.Unit(d, w.graveUnit) < 0) errors.Add(who + ".graveUnit '" + w.graveUnit + "' is not a unit");
            if (w.graveCount < 1 || w.graveHpPercent < 1 || w.graveDamagePercent < 1) errors.Add(who + ": graveCount, graveHpPercent and graveDamagePercent must be at least 1");
            if (w.goldRainPercent < 1 || w.goldRainPercent > 90) errors.Add(who + ".goldRainPercent must be 1..90");
            if (w.stakesPercent < 100) errors.Add(who + ".stakesPercent must be at least 100");
            if (w.calmHealPercent < 0 || w.calmHealPercent > 100 || w.calmEveryTicks < 1) errors.Add(who + ": calmHealPercent must be 0..100 and calmEveryTicks at least 1");
            var c = w.croupier;
            if (c == null) return;
            Building(c.building, who + ".croupier", errors);
            if (c.cap < 1 || c.cap > WheelSystem.MaxBans) errors.Add(who + ".croupier.cap must be 1.." + WheelSystem.MaxBans);
            if (c.botFromTicks < 0) errors.Add(who + ".croupier.botFromTicks must not be negative");
        }

        static void Storm(StormAnswerRules r, List<string> errors)
        {
            const string who = "frontier.storm";
            Post(r.rod, who + ".rod", errors);
            Post(r.brazier, who + ".brazier", errors);
            if (r.rodWavePercent < 0) errors.Add(who + ".rodWavePercent must not be negative");
            if (r.emberEveryTicks < 1 || r.emberDamage < 0 || r.emberFloorPercent < 1 || r.emberFloorPercent > 100 || r.lavaReach < 0)
                errors.Add(who + ": emberEveryTicks must be at least 1, emberDamage and lavaReach 0 or more, emberFloorPercent 1..100");
            var b = r.brigade;
            if (b != null && (string.IsNullOrEmpty(b.name) || b.costWood < 0 || b.costGold < 0 || b.botFromTicks < 0)) errors.Add(who + ".brigade needs a name and costs of 0 or more");
        }

        static void Post(StormPostRules p, string who, List<string> errors)
        {
            if (p == null) return;
            Building(p.building, who, errors);
            if (p.radius < 1 || p.towerReach < 1 || p.cap < 1 || p.botFromTicks < 0 || p.botCount < 0)
                errors.Add(who + ": radius, towerReach and cap must be at least 1, botFromTicks and botCount 0 or more");
        }

        internal static void Building(BuildingDef b, string who, List<string> errors)
        {
            if (b == null || string.IsNullOrEmpty(b.id) || string.IsNullOrEmpty(b.name)) { errors.Add(who + " has no building"); return; }
            if (b.width < 1 || b.height < 1 || b.hp < 1 || b.buildTicks < 1) errors.Add(who + ".building needs a size, hp and buildTicks of at least 1");
            if (b.prebuilt) errors.Add(who + ".building must be placeable (not prebuilt)");
            bool known = false;
            foreach (var c in DefIndex.Categories) known |= c == b.category;
            if (!known) errors.Add(who + ".building has unknown category '" + b.category + "'");
        }
    }
}
