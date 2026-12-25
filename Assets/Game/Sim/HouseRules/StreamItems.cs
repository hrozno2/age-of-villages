using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>A leaning of the shop (houseRules.stream.itemLists): the completed items a build with this itemList sells.
    /// Every starter, part and pair of boots is on sale beside them.</summary>
    [Serializable]
    public class ItemListDef
    {
        public string id;
        public List<string> items;
    }

    /// <summary>
    /// The core game's items (houseRules.stream.items; docs/superpowers/specs/2026-12-24-moba-stats-design.md), in place of
    /// the shop's. A hero buys down its role's wish list, one item at a time: first the parts, then the item itself, which
    /// takes its parts' place in the hero's slots and costs only what those parts have not paid yet. The town pays it all
    /// (there is no hero gold: what a hero earns goes home, heroGoldHomePercent of it).
    /// For the view: <see cref="Goals"/>, <see cref="Has"/>, <see cref="Price"/>, <see cref="Total"/>, <see cref="ListOf"/>, <see cref="HallTier"/>.
    /// </summary>
    public static class StreamItems
    {
        /// <summary>Whether this match plays with the core game's own items.</summary>
        public static bool On(GameDefs d) { return d.houseRules != null && d.houseRules.stream != null && d.houseRules.stream.ownItems; }

        /// <summary>The ids of the items this build sells, also before a match starts; null for all of them.</summary>
        public static List<string> ListOf(GameDefs d, BoardBuild b)
        {
            var lists = d.houseRules.stream.itemLists;
            var list = string.IsNullOrEmpty(b.itemList) || lists == null ? null : lists.Find(x => x.id == b.itemList);
            if (list == null) return b.items != null && b.items.Count > 0 ? b.items : null;
            var ids = new List<string>();
            foreach (var it in d.houseRules.stream.items) if (it.tier < 3 || list.items.Contains(it.id)) ids.Add(it.id);
            return ids;
        }

        /// <summary>Only for a match that plays the core game: these defs are its own copy.</summary>
        internal static void Extend(GameDefs d)
        {
            var r = d.houseRules.stream;
            if (r.ownItems || d.shop == null || r.items == null || r.items.Count == 0) return; // once for these defs
            r.ownItems = true;
            if (r.itemReserveGold > 0) d.shop.autoReserveGold = r.itemReserveGold; // the shop leaves the town this much for its buildings
            if (d.shopLoop != null) d.shopLoop.tripWaitTicks = r.itemWaitTicks;
            d.shop.items = r.items;
            d.shop.wishLists = r.itemWishes;
            d.shop.autoReserveWood = 0; // items cost gold only
            d.shop.families = new List<ShopFamilyDef>(); // and need no workshop
            if (d.shopLoop != null && d.shopLoop.paths != null)
                foreach (var p in d.shopLoop.paths) p.items = r.itemWishes.Find(w => w.role == d.heroes.Find(h => h.id == p.hero).role).items;
            if (r.board != null && r.board.builds != null) foreach (var b in r.board.builds) b.items = ListOf(d, b);
        }

        /// <summary>Every tick: each hero's purse goes home to its town.</summary>
        internal static void Step(MatchState s, GameDefs d)
        {
            int pct = d.houseRules.stream.heroGoldHomePercent;
            foreach (var h in s.Heroes)
            {
                if (h.Purse <= 0) continue;
                if (h.Owner >= 0 && h.Owner < s.Players.Length) s.Players[h.Owner].Gold += (int)((long)h.Purse * pct / 100);
                h.Purse = 0;
            }
        }

        // ---------------- The recipe tree ----------------

        /// <summary>The hall tier an item needs: in the core game parts and boots are made from the start, completed items from Town on.</summary>
        public static int HallTier(GameDefs d, ShopItemDef it) { return On(d) ? Math.Max(1, it.tier - 1) : it.tier; }

        /// <summary>What an item costs with all its parts, in gold.</summary>
        public static int Total(GameDefs d, int item) { return Left(d, null, item); }

        /// <summary>What this hero's town pays for an item now: the parts the hero carries are taken off.</summary>
        public static int LeftFor(GameDefs d, HeroState h, int item) { return Left(d, new List<int>(h.Items), item); }

        // What is left to pay for an item; the parts found in have (null: none) are taken out of it.
        static int Left(GameDefs d, List<int> have, int item)
        {
            int sum = d.shop.items[item].costGold;
            foreach (var id in d.shop.items[item].parts)
            {
                int part = ShopSystem.ItemIndex(d, id);
                if (have == null || !have.Remove(part)) sum += Left(d, have, part);
            }
            return sum;
        }

        /// <summary>How far the hero's signature is: 1 at markItems completed items, 2 at fullItems.</summary>
        internal static int Stage(GameDefs d, HeroState h)
        {
            int big = 0;
            foreach (int x in h.Items) if (d.shop.items[x].tier == 3) big++;
            return big >= d.houseRules.stream.fullItems ? 2 : big >= d.houseRules.stream.markItems ? 1 : 0;
        }

        /// <summary>Whether the hero carries this item, or one made out of it.</summary>
        public static bool Has(GameDefs d, HeroState h, int item)
        {
            foreach (int x in h.Items) if (MadeOf(d, x, item)) return true;
            return false;
        }

        static bool MadeOf(GameDefs d, int item, int part)
        {
            if (item == part) return true;
            foreach (var id in d.shop.items[item].parts) if (MadeOf(d, ShopSystem.ItemIndex(d, id), part)) return true;
            return false;
        }

        // ---------------- What a hero buys ----------------

        /// <summary>Whether the player's heroes have taken more magic than physical damage so far.</summary>
        public static bool MostlyMagic(MatchState s, int player) { return s.HouseRules.HeroHurt[player * 2 + 1] > s.HouseRules.HeroHurt[player * 2]; }

        /// <summary>
        /// What the hero buys toward, in order: its role's wish list as far as its town sells it, one pair of boots and as
        /// many completed items as fit beside them. Of two twins (armor or magic resist) the one that fits the enemy.
        /// </summary>
        public static List<int> Goals(MatchState s, GameDefs d, HeroState h)
        {
            List<string> wish = null; // no lambdas here or in Has: heroes, shop and screens ask this all the time
            foreach (var w in d.shop.wishLists) if (w.role == d.heroes[h.Def].role) { wish = w.items; break; }
            var goals = new List<int>(wish.Count);
            int big = 0;
            foreach (var id in wish)
            {
                int item = Fitting(s, d, h, wish, goals, ShopSystem.ItemIndex(d, id));
                if (goals.Contains(item) || BuildBoard.OffSale(s, d, h.Owner, item)) continue;
                if (d.shop.items[item].tier == 3 && ++big >= d.shop.heroSlots) break;
                goals.Add(item);
            }
            return goals;
        }

        // The item or its twin (armor or magic resist): the one that fits what hurts the player's heroes comes first. A list
        // with only one of them wants one, and keeps the one the hero has.
        static int Fitting(MatchState s, GameDefs d, HeroState h, List<string> wish, List<int> goals, int item)
        {
            var it = d.shop.items[item];
            if (string.IsNullOrEmpty(it.twin)) return item;
            int twin = ShopSystem.ItemIndex(d, it.twin);
            bool both = wish.Contains(it.twin);
            if (!both && Has(d, h, item)) return item;
            if (!both && Has(d, h, twin)) return twin;
            int fits = it.magicResist > 0 == MostlyMagic(s, h.Owner) ? item : twin;
            return goals.Contains(fits) || BuildBoard.OffSale(s, d, h.Owner, fits) ? item + twin - fits : fits;
        }

        /// <summary>
        /// The item the hero buys next: the first missing part of the first goal it does not have, or the goal itself once
        /// its parts are there or no slot is free for them; -1 when it has everything. The list's first item is its starter,
        /// bought only by a hero with nothing.
        /// </summary>
        public static int Next(MatchState s, GameDefs d, HeroState h)
        {
            var have = new List<int>(h.Items);
            var goals = Goals(s, d, h);
            for (int i = 0; i < goals.Count; i++)
            {
                if (i == 0 ? h.Items.Count > 0 : Has(d, h, goals[i])) continue;
                int next = h.Items.Count < d.shop.heroSlots ? Missing(d, have, goals[i]) : goals[i];
                if (ShopSystem.Locked(s, d, h.Owner, next) == ShopResult.Ok) return next; // else: parts for the one after it
            }
            return -1;
        }

        // The first part the item still lacks (deepest first), or the item itself; parts found in have are taken out of it.
        static int Missing(GameDefs d, List<int> have, int item)
        {
            foreach (var id in d.shop.items[item].parts)
            {
                int part = ShopSystem.ItemIndex(d, id);
                if (!have.Remove(part)) return Missing(d, have, part);
            }
            return item;
        }

        // ---------------- The shop's side ----------------

        /// <summary>
        /// What the town pays for this item now, in gold, and the team slot of the hero it is for: of those with nothing on
        /// their way the poorest whose next buy it is, else the poorest who needs it in the end; -1 and the whole price when
        /// nobody does.
        /// </summary>
        public static int Price(MatchState s, GameDefs d, int player, int item, out int slot)
        {
            slot = -1;
            foreach (int k in Poorest(s, d, player))
            {
                var h = Teams.At(s, player, k);
                if (Next(s, d, h) == item) { slot = k; break; }
                if (slot < 0 && !Has(d, h, item) && Goals(s, d, h).Contains(item)) slot = k;
            }
            return slot < 0 ? Total(d, item) : LeftFor(d, Teams.At(s, player, slot), item);
        }

        /// <summary>What <see cref="Price"/> says of every item, each hero asked once instead of once an item (the shop's page);
        /// who: the team slot each is for, -1 for nobody.</summary>
        public static void Prices(MatchState s, GameDefs d, int player, int[] into, int[] who)
        {
            for (int i = 0; i < into.Length; i++) { into[i] = Total(d, i); who[i] = -1; }
            var heroes = Poorest(s, d, player);
            heroes.Reverse(); // the poorest last: its price stands
            foreach (int k in heroes)
            {
                var h = Teams.At(s, player, k);
                foreach (int item in Goals(s, d, h)) if (!Has(d, h, item)) { into[item] = LeftFor(d, h, item); who[item] = k; }
            }
            foreach (int k in heroes) // whoever needs it next goes before whoever needs it in the end
            {
                var h = Teams.At(s, player, k);
                int next = Next(s, d, h);
                if (next >= 0) { into[next] = LeftFor(d, h, next); who[next] = k; }
            }
        }

        // The team slots with nothing on the way, by what their items cost, cheapest first.
        static List<int> Poorest(MatchState s, GameDefs d, int player)
        {
            var sp = s.Shop.Players[player];
            var slots = new List<int>();
            var worth = new int[s.TeamSize];
            for (int k = 0; k < s.TeamSize; k++)
            {
                if (ShopSystem.Pending(sp, k) > 0) continue;
                foreach (int x in Teams.At(s, player, k).Items) worth[k] += Total(d, x);
                slots.Add(k);
            }
            slots.Sort((a, b) => worth[a] != worth[b] ? worth[a].CompareTo(worth[b]) : a.CompareTo(b));
            return slots;
        }

        /// <summary>The shop's own pick: the poorest hero's next item, and whether the town is still saving up for it; -1 for none.</summary>
        internal static int Pick(MatchState s, GameDefs d, int player, out int slot, out bool saving)
        {
            slot = -1; saving = false;
            foreach (int k in Poorest(s, d, player))
            {
                var h = Teams.At(s, player, k);
                int next = Next(s, d, h);
                if (next < 0) continue;
                slot = k;
                saving = s.Players[player].Gold < (LeftFor(d, h, next) + d.shop.autoReserveGold) * 1000L;
                return next;
            }
            return -1;
        }

        /// <summary>The item reaches the hero: its parts leave the slots; with none free, the cheapest item does.</summary>
        public static void MakeRoom(GameDefs d, ShopPlayer sp, HeroState h, Unit u, int item)
        {
            int before = h.Items.Count;
            Left(d, h.Items, item);
            if (h.Items.Count >= d.shop.heroSlots)
            {
                int least = 0;
                for (int i = 1; i < h.Items.Count; i++) if (Total(d, h.Items[i]) < Total(d, h.Items[least])) least = i;
                h.Items.RemoveAt(least);
            }
            sp.Sold -= before - h.Items.Count;
            u.CooldownTicks = Math.Max(1, d.heroes[h.Def].unit.cooldownTicks); // ApplyLevel puts back the attack speed of what is left
        }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = d.houseRules.stream;
            const string at = "houseRules.stream.";
            if (r.items == null || r.items.Count == 0 || r.itemLists == null || r.itemWishes == null) { errors.Add(at + "items, itemLists and itemWishes must not be empty"); return; }
            void Known(string id, string where) { if (!r.items.Exists(x => x.id == id)) errors.Add(at + where + " names unknown item '" + id + "'"); }
            foreach (var it in r.items)
            {
                string me = "items '" + it.id + "'";
                if (r.items.FindAll(x => x.id == it.id).Count > 1) errors.Add(at + me + " is defined twice");
                if (it.tier < 1 || it.tier > 3 || it.ticks < 1 || it.costGold < 0 || it.parts == null) { errors.Add(at + me + " needs a tier of 1 to 3, ticks, a cost and parts (or [])"); continue; }
                int words = (it.job ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
                if (words < 1 || words > 4) errors.Add(at + me + " needs a job of one to four words: what it is for");
                if (!string.IsNullOrEmpty(it.twin)) Known(it.twin, me);
                if (!string.IsNullOrEmpty(it.effect) && Array.IndexOf(StreamItemEffects.All, it.effect) < 0) errors.Add(at + me + " has unknown effect '" + it.effect + "'");
                foreach (var p in it.parts)
                {
                    Known(p, me);
                    if (r.items.Exists(x => x.id == p && x.tier >= it.tier)) errors.Add(at + me + ": its part '" + p + "' must be of a lower tier");
                }
            }
            foreach (var l in r.itemLists) foreach (var x in l.items) Known(x, "itemLists '" + l.id + "'");
            foreach (var l in r.itemWishes) foreach (var x in l.items) Known(x, "itemWishes '" + l.role + "'");
            foreach (var h in d.heroes) if (!r.itemWishes.Exists(w => w.role == h.role)) errors.Add(at + "itemWishes has no list for the role '" + h.role + "'");
            if (r.board != null && r.board.builds != null)
                foreach (var b in r.board.builds)
                {
                    string me = "board '" + b.id + "'";
                    if (!string.IsNullOrEmpty(b.itemList) && !r.itemLists.Exists(l => l.id == b.itemList)) errors.Add(at + me + " names unknown itemList '" + b.itemList + "'");
                    var sold = (ListOf(d, b) ?? r.items.ConvertAll(x => x.id)).FindAll(id => r.items.Exists(x => x.id == id && x.tier == 3));
                    foreach (var w in r.itemWishes) if (sold.FindAll(w.items.Contains).Count < d.shop.heroSlots - 1) errors.Add(at + me + " sells too few completed items for the role '" + w.role + "' to fill its slots");
                    foreach (var id in sold) if (!r.itemWishes.Exists(w => w.items.Contains(id))) errors.Add(at + me + " sells '" + id + "', which no role wants");
                }
        }
    }
}
