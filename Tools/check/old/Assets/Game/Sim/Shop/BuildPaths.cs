using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>One named build path of a hero: the items it owns in the end, in the order the shop makes them.</summary>
    [Serializable]
    public class BuildPathDef
    {
        public string hero, id, name, kind;
        public List<string> items;
        /// <summary>Hero paths round: the building the capstone (the last item) needs, and the path's signature.</summary>
        public string home;
        public SignatureDef signature;
    }

    /// <summary>The supply wagon's numbers: cost, cooldown, health, speed (milli-tiles a tick), hand-over reach
    /// (milli-tiles) and the ticks it looks for heroes before it turns home.</summary>
    [Serializable]
    public class WagonRules
    {
        public int costWood, costGold, cooldownTicks, hp, speed, reach, maxTicks;
        /// <summary>Balance3: an enemy hero not pulling back goes for a wagon within seekRange of it (a raider hero,
        /// on Hunt or the jungler: raidSeekRange), milli-tiles, at or above seekHpPercent health. With hauler escorts
        /// on, the wagon takes escortPercent of the damage and its deputy shoots back (fort.escortDamage).</summary>
        public int seekRange, raidSeekRange, seekHpPercent, escortPercent;
    }

    /// <summary>
    /// Loop-shop round: per hero two or three build paths; the shop crafts along each hero's chosen path by itself
    /// (craftAheadPercent: a craft starts once the hero's purse, less what its waiting items will cost, holds that
    /// percent of the price). Crafted items wait on the shelf for their hero: handed out to every hero in town at once,
    /// or by the supply wagon. A hero recalls home for its items once tripMinItems wait for it or the oldest has waited
    /// tripWaitTicks. The bot sends the wagon once botWagonMinItems wait for heroes in the field (or one has waited
    /// botWagonWaitTicks) and it keeps botWagonReserveGold after paying; it moves a hero that has died botSurvivalDeaths
    /// times, early in its path, onto its Survival path.
    /// </summary>
    [Serializable]
    public class ShopLoopRules
    {
        public int craftAheadPercent, tripMinItems, tripWaitTicks;
        public WagonRules wagon;
        public int botWagonMinItems, botWagonWaitTicks, botWagonReserveGold, botSurvivalDeaths;
        /// <summary>Hero paths round: the pick's timing and the item counts for the lock and the first mark.</summary>
        public PathPickRules pick;
        public List<BuildPathDef> paths;
    }

    /// <summary>Read-only lookups over the build paths and each hero's chosen one.</summary>
    public static class BuildPaths
    {
        /// <summary>Whether the defs carry build paths.</summary>
        public static bool Active(GameDefs d) { return d != null && d.shopLoop != null && d.shopLoop.paths != null && d.shopLoop.paths.Count > 0; }

        /// <summary>How many paths the hero def has.</summary>
        public static int Count(GameDefs d, int heroDef)
        {
            if (!Active(d) || d.heroes == null || heroDef < 0 || heroDef >= d.heroes.Count) return 0;
            string id = d.heroes[heroDef].id;
            int n = 0;
            foreach (var p in d.shopLoop.paths) if (p.hero == id) n++;
            return n;
        }

        /// <summary>The hero def's k-th path (defs order), or null.</summary>
        public static BuildPathDef Get(GameDefs d, int heroDef, int k)
        {
            int at = GlobalIndex(d, heroDef, k);
            return at < 0 ? null : d.shopLoop.paths[at];
        }

        static int GlobalIndex(GameDefs d, int heroDef, int k)
        {
            if (!Active(d) || d.heroes == null || heroDef < 0 || heroDef >= d.heroes.Count || k < 0) return -1;
            string id = d.heroes[heroDef].id;
            for (int i = 0; i < d.shopLoop.paths.Count; i++)
                if (d.shopLoop.paths[i].hero == id && k-- == 0) return i;
            return -1;
        }

        /// <summary>The path's items as shop item indexes (unknown ids left out); cached per match.</summary>
        public static int[] Items(MatchState s, GameDefs d, int heroDef, int k)
        {
            int at = GlobalIndex(d, heroDef, k);
            if (at < 0) return null;
            var sh = s.Shop;
            if (sh.PathItems == null || sh.PathItems.Length != d.shopLoop.paths.Count) sh.PathItems = new int[d.shopLoop.paths.Count][];
            var list = sh.PathItems[at];
            if (list != null) return list;
            var ids = d.shopLoop.paths[at].items;
            var tmp = new List<int>();
            if (ids != null) foreach (var x in ids) { int it = ShopSystem.ItemIndex(d, x); if (it >= 0) tmp.Add(it); }
            return sh.PathItems[at] = tmp.ToArray();
        }

        /// <summary>The path index the hero follows, or -1 when it has none (no paths, or no shop).</summary>
        public static int ChosenIndex(MatchState s, GameDefs d, HeroState h)
        {
            if (h == null || !Active(d)) return -1;
            // Before the shop goes down on the first step too, so nothing reads the hero's old wish list then.
            var all = s.Shop != null ? s.Shop.Players : null;
            var sp = all != null && h.Owner >= 0 && h.Owner < all.Length ? all[h.Owner] : null;
            if (sp == null || sp.Path == null || h.Slot < 0 || h.Slot >= sp.Path.Length) return -1;
            int k = sp.Path[h.Slot];
            return k >= 0 && k < Count(d, h.Def) ? k : -1;
        }

        /// <summary>The items of the hero's chosen path, or null when it follows none.</summary>
        public static int[] ChosenItems(MatchState s, GameDefs d, HeroState h)
        {
            int k = ChosenIndex(s, d, h);
            return k < 0 ? null : Items(s, d, h.Def, k);
        }

        /// <summary>
        /// The path a hero starts on: the one sharing the most items with its comp's list (the comp's town wants
        /// them), ties to the first (each hero's first path is its role's old wish list).
        /// </summary>
        public static int DefaultFor(MatchState s, GameDefs d, HeroState h)
        {
            int n = Count(d, h.Def);
            if (n == 0) return -1;
            var comp = TeamComps.CompOf(s, d, h.Owner);
            int best = 0, bestScore = -1;
            for (int k = 0; k < n; k++)
            {
                int score = 0;
                var items = Get(d, h.Def, k).items;
                if (comp != null && comp.items != null && items != null)
                    foreach (var x in comp.items) if (items.Contains(x)) score++;
                if (score > bestScore) { best = k; bestScore = score; }
            }
            return best;
        }

        /// <summary>Faults in d.shopLoop that would crash the shop; each starts with "shopLoop.".</summary>
        internal static void Validate(GameDefs d, List<string> errors)
        {
            if (!Active(d)) return;
            if (d.shopLoop.wagon == null || d.shopLoop.wagon.speed <= 0 || d.shopLoop.wagon.hp <= 0) errors.Add("shopLoop.wagon needs a speed and hp above 0");
            foreach (var p in d.shopLoop.paths)
            {
                if (p.items == null || p.items.Count == 0) { errors.Add("shopLoop.paths '" + p.id + "' has no items"); continue; }
                foreach (var x in p.items) if (ShopSystem.ItemIndex(d, x) < 0) errors.Add("shopLoop.paths '" + p.id + "' wants unknown item '" + x + "'");
            }
            Signatures.Validate(d, errors);
        }
    }
}
