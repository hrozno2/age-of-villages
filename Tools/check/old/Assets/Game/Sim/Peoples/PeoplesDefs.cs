using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Peoples round: each people's signature mechanic, from the "peoples" block of defs.json. A missing block (or a
    /// missing half) means that mechanic does not exist. Every number here is a first guess, to be tuned by batch.
    /// </summary>
    [Serializable]
    public class PeoplesRules
    {
        public RuckusRules ruckus;
        public SupplyRules supply;
    }

    /// <summary>The Ruckus (Orcs): a town meter that fighting fills and quiet drains.</summary>
    [Serializable]
    public class RuckusRules
    {
        /// <summary>The race id that has the meter, and the mechanic's name on the HUD and the race card.</summary>
        public string race, name, cardText;
        /// <summary>The meter's top, in points.</summary>
        public int max;
        /// <summary>Milli-points gained for each attack one of the town's fighters or heroes lands, and for each tick one of them is hurt.</summary>
        public int gainPerHit, gainPerHurt;
        /// <summary>Milli-points lost every tick.</summary>
        public int decayPerTick;
        /// <summary>At this many points and above the town's builder works buildPercent faster.</summary>
        public int buildAt, buildPercent;
        /// <summary>The roar starts when the meter reaches roarAt points and holds until it falls below roarEndsBelow.</summary>
        public int roarAt, roarEndsBelow;
        /// <summary>While the roar holds: wave fighters attack this much faster, and a hero's retreat threshold is this percent of its usual one (0: it never turns back for low health).</summary>
        public int attackSpeedPercent, roarRetreatPercent;
        public SlingRules sling;
        public RuckusBotRules bot;
        /// <summary>The core game (houseRules.stream.ruckus): a full meter roars for this many ticks, draining evenly and fed by nothing
        /// (0: the old rule, decay against gains), and every soldier building waits roarWaitPercent of its usual ticks meanwhile.</summary>
        public int roarTicks, roarWaitPercent;
    }

    /// <summary>Scrap-Sling (the Orcs' town ability): a ready-built guard post thrown onto a spot by a camp; it falls apart after a while.</summary>
    [Serializable]
    public class SlingRules
    {
        public string name;
        /// <summary>The post: a prebuilt-style tower def (its cost is the sling's price). Added to the defs' buildings.</summary>
        public BuildingDef building;
        /// <summary>Ticks between slings, and ticks a slung post stands.</summary>
        public int cooldownTicks, lifeTicks;
        /// <summary>The spot must lie within this many tiles of a neutral camp, and within sightRange milli-tiles of one of the town's own fighters or heroes.</summary>
        public int campReach, sightRange;
    }

    [Serializable]
    public class RuckusBotRules
    {
        /// <summary>The bot slings at a camp where one of its heroes and an enemy hero are both within this many milli-tiles, with at least this much wood banked.</summary>
        public int slingContestRange, slingAboveWood;
    }

    /// <summary>The Supply Line (Humans): a Freight Depot joins training and hero buildings to it by road.</summary>
    [Serializable]
    public class SupplyRules
    {
        /// <summary>The race id that may build the Depot (players with no race are this race), and the mechanic's name.</summary>
        public string race, name, cardText;
        /// <summary>The Depot. Added to the defs' buildings.</summary>
        public BuildingDef building;
        /// <summary>A road is at most this many tiles long.</summary>
        public int roadReach;
        /// <summary>Fighters trained by a supplied building take the field with this much more health and damage; with a supplied hero building, heroes come back this much sooner.</summary>
        public int fighterPercent, respawnPercent;
        /// <summary>Hero buildings: every building of this category, and these ids.</summary>
        public string heroCategory;
        public List<string> heroBuildings;
        /// <summary>Every cutCheckTicks the roads are looked over; an enemy standing on one cuts it for cutTicks.</summary>
        public int cutCheckTicks, cutTicks;
        public FreightRules freight;
        public SupplyBotRules bot;
    }

    /// <summary>Armoured Freight (the Humans' town ability): a freight run down one lane, hitting the enemy on it with a share of the train's damage.</summary>
    [Serializable]
    public class FreightRules
    {
        public string name;
        public int costGold, cooldownTicks;
        /// <summary>Ticks between the call and the freight setting off.</summary>
        public int warningTicks;
        /// <summary>Milli-tiles a tick, the freight's length and half its width in milli-tiles.</summary>
        public int speed, length, halfWidth;
        /// <summary>The share of the train's damage (train.damageFlat + train.damagePercent of max health) a hit unit takes.</summary>
        public int trainDamagePercent;
    }

    [Serializable]
    public class SupplyBotRules
    {
        /// <summary>The bot builds its Depot from this tick on, once it has this many training buildings.</summary>
        public int depotFromTicks, depotMinTraining;
        /// <summary>Added to a site's score when a training or hero building placed there would be within road reach.</summary>
        public int siteScore;
        /// <summary>The bot calls the freight down a lane where the enemy has this many more fighters than it has.</summary>
        public int freightLead;
    }

    public static class PeoplesDefs
    {
        internal static void Validate(GameDefs d, List<string> errors)
        {
            var p = d.peoples;
            if (p == null) return;
            if (p.ruckus != null) Validate(d, p.ruckus, errors);
            if (p.supply != null) Validate(d, p.supply, errors);
        }

        static void Validate(GameDefs d, RuckusRules r, List<string> errors)
        {
            const string who = "peoples.ruckus";
            Race(d, r.race, who, errors);
            if (string.IsNullOrEmpty(r.name)) errors.Add(who + " has no name");
            if (r.max < 1) errors.Add(who + ".max is " + r.max + "; it must be at least 1");
            if (r.gainPerHit < 0 || r.gainPerHurt < 0 || r.gainPerHit + r.gainPerHurt < 1) errors.Add(who + " gains nothing: gainPerHit and gainPerHurt must be 0 or more and not both 0");
            if (r.decayPerTick < 1) errors.Add(who + ".decayPerTick is " + r.decayPerTick + "; it must be at least 1 (the meter must fall in a quiet game)");
            if (r.buildAt < 1 || r.buildAt > r.max) errors.Add(who + ".buildAt must be 1.." + r.max);
            if (r.buildPercent < 0 || r.buildPercent > 100) errors.Add(who + ".buildPercent must be 0..100");
            if (r.roarAt < 1 || r.roarAt > r.max) errors.Add(who + ".roarAt must be 1.." + r.max);
            if (r.roarEndsBelow < 1 || r.roarEndsBelow > r.roarAt) errors.Add(who + ".roarEndsBelow must be 1..roarAt");
            if (r.attackSpeedPercent < 0) errors.Add(who + ".attackSpeedPercent must be 0 or more");
            if (r.roarRetreatPercent < 0 || r.roarRetreatPercent > 100) errors.Add(who + ".roarRetreatPercent must be 0..100");
            var sl = r.sling;
            if (sl != null)
            {
                if (string.IsNullOrEmpty(sl.name)) errors.Add(who + ".sling has no name");
                var b = sl.building;
                if (b == null || string.IsNullOrEmpty(b.id)) errors.Add(who + ".sling has no building");
                else
                {
                    if (b.width != 1 || b.height != 1) errors.Add(who + ".sling.building must be 1 x 1");
                    if (b.towerDamage < 1 || b.towerRange < 1 || b.towerCooldownTicks < 1) errors.Add(who + ".sling.building must be a tower (towerDamage, towerRange, towerCooldownTicks)");
                    if (b.hp < 1) errors.Add(who + ".sling.building.hp must be at least 1");
                    Category(b, who + ".sling.building", errors);
                }
                if (sl.cooldownTicks < 1) errors.Add(who + ".sling.cooldownTicks must be at least 1");
                if (sl.lifeTicks < 1) errors.Add(who + ".sling.lifeTicks must be at least 1");
                if (sl.campReach < 1) errors.Add(who + ".sling.campReach must be at least 1");
                if (sl.sightRange < 1) errors.Add(who + ".sling.sightRange must be at least 1");
                if (r.bot != null && (r.bot.slingContestRange < 1 || r.bot.slingAboveWood < 0)) errors.Add(who + ".bot: slingContestRange must be at least 1 and slingAboveWood 0 or more");
            }
        }

        static void Validate(GameDefs d, SupplyRules r, List<string> errors)
        {
            const string who = "peoples.supply";
            Race(d, r.race, who, errors);
            if (string.IsNullOrEmpty(r.name)) errors.Add(who + " has no name");
            var b = r.building;
            if (b == null || string.IsNullOrEmpty(b.id)) errors.Add(who + " has no building");
            else
            {
                if (b.width < 1 || b.height < 1 || b.hp < 1 || b.buildTicks < 1) errors.Add(who + ".building needs a size, hp and buildTicks of at least 1");
                if (b.prebuilt) errors.Add(who + ".building must be placeable (not prebuilt)");
                Category(b, who + ".building", errors);
            }
            if (r.roadReach < 1) errors.Add(who + ".roadReach must be at least 1");
            if (r.fighterPercent < 0 || r.respawnPercent < 0 || r.respawnPercent > 90) errors.Add(who + ": fighterPercent must be 0 or more and respawnPercent 0..90");
            if (!string.IsNullOrEmpty(r.heroCategory))
            {
                bool known = false;
                foreach (var c in DefIndex.Categories) known |= c == r.heroCategory;
                if (!known) errors.Add(who + ".heroCategory '" + r.heroCategory + "' is not a building category");
            }
            if (r.cutCheckTicks < 1 || r.cutTicks < 1) errors.Add(who + ": cutCheckTicks and cutTicks must be at least 1");
            var f = r.freight;
            if (f != null)
            {
                if (string.IsNullOrEmpty(f.name)) errors.Add(who + ".freight has no name");
                if (f.costGold < 0) errors.Add(who + ".freight.costGold must be 0 or more");
                if (f.cooldownTicks < 1) errors.Add(who + ".freight.cooldownTicks must be at least 1");
                if (f.warningTicks < 0) errors.Add(who + ".freight.warningTicks must be 0 or more");
                if (f.speed < 1 || f.length < 1 || f.halfWidth < 1) errors.Add(who + ".freight: speed, length and halfWidth must be at least 1");
                if (f.trainDamagePercent < 1) errors.Add(who + ".freight.trainDamagePercent must be at least 1");
                if (d.train == null) errors.Add(who + ".freight uses the train's damage, but there is no train block");
            }
            var bot = r.bot;
            if (bot != null && (bot.depotFromTicks < 0 || bot.depotMinTraining < 0 || bot.siteScore < 0 || bot.freightLead < 1))
                errors.Add(who + ".bot: depotFromTicks, depotMinTraining and siteScore must be 0 or more and freightLead at least 1");
        }

        static void Race(GameDefs d, string id, string who, List<string> errors)
        {
            if (string.IsNullOrEmpty(id)) { errors.Add(who + " names no race"); return; }
            if (d.races != null && d.races.races != null && RaceSystem.Index(d, id) < 0) errors.Add(who + " names unknown race '" + id + "'");
        }

        static void Category(BuildingDef b, string who, List<string> errors)
        {
            bool known = false;
            foreach (var c in DefIndex.Categories) known |= c == b.category;
            if (!known) errors.Add(who + " has unknown category '" + b.category + "'");
        }
    }
}
