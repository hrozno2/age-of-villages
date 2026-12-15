using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The Hero Shop's mutable state: one entry per player (empty on maps without the shop).</summary>
    public sealed class ShopState
    {
        public ShopPlayer[] Players = new ShopPlayer[0];
        /// <summary>The shops have been put down (on the match's first step).</summary>
        public bool Placed;
        /// <summary>
        /// What the shop did lately, in order, for the match log and morale. Written by the same deterministic steps as
        /// the rest of the state, so it is left out of the checksum (Dropped is in it). QA 2: bounded; the oldest are
        /// dropped once it holds 2 x <see cref="Keep"/>, so event number n (counted from the match start) is
        /// Events[n - Dropped] while n >= Dropped; readers keep counts of events, not indices.
        /// </summary>
        public List<ShopEvent> Events = new List<ShopEvent>();
        /// <summary>Events dropped from the front of Events so far.</summary>
        public int Dropped;
        /// <summary>Events kept after a trim.</summary>
        public const int Keep = 256;
        /// <summary>Events written since the match started (Dropped + Events.Count).</summary>
        public int Total => Dropped + Events.Count;

        public void Add(ShopEvent e)
        {
            Events.Add(e);
            if (Events.Count < 2 * Keep) return;
            Events.RemoveRange(0, Events.Count - Keep);
            Dropped += Keep;
        }
        // Per-item counts the shop reuses each step; rewritten before use, so left out of the checksum.
        internal int[] Count, Claimed;
        // Per hero index: a copy of the hero's unit def with its item speed, and the item count it was made for.
        internal UnitDef[] Moving;
        internal int[] MovingItems;
    }

    /// <summary>A town's Hero Shop: its building, the craft queue, the shelf, the toggle and the serving order.</summary>
    public sealed class ShopPlayer
    {
        /// <summary>Entity id of the shop building; 0 when the town has none.</summary>
        public int BuildingId;
        /// <summary>Item indexes waiting to be crafted; the head is being worked on.</summary>
        public List<int> Queue = new List<int>();
        /// <summary>Work done on the queue's head, in percent-ticks (the item needs ticks x 100).</summary>
        public int Progress;
        /// <summary>Finished items waiting for a hero, at most shelfSlots.</summary>
        public List<int> Shelf = new List<int>();
        /// <summary>QA 2 C1: per shelf item, ticks it has sat with no hero wanting it (scrapped at shop.scrapTicks).</summary>
        public List<int> ShelfIdle = new List<int>();
        /// <summary>Items finished and items scrapped (the event list keeps only the recent ones).</summary>
        public int Finished, Scrapped;
        /// <summary>"Craft what the team wants": the shop queues the heroes' next wanted items by itself.</summary>
        public bool Auto;
        /// <summary>Team slots, first served first.</summary>
        public int[] Serving = new int[0];
        /// <summary>Per team slot: the item (index + 1) the hero last went without, so it says so once; 0 for none.</summary>
        public int[] WentWithout = new int[0];
        /// <summary>Per team slot: the hero is recalling home to shop.</summary>
        public bool[] Trip = new bool[0];
        /// <summary>Per team slot: ticks spent channelling a shopping recall, and shopping recalls started.</summary>
        public int[] TripTicks = new int[0], Trips = new int[0];
        /// <summary>Milli-gold the town has been paid by its heroes, and items sold.</summary>
        public int Paid, Sold;
        /// <summary>Per team slot: the shelf item the hero may buy this tick (serving order applied), or -1. Recomputed
        /// every step before the heroes decide, so left out of the checksum.</summary>
        public int[] Reserved = new int[0];
    }

    public enum ShopEventKind : byte { Queued, Finished, Bought, WentWithout, Scrapped }

    public struct ShopEvent
    {
        public int Tick, Player, Hero, Item, Gold;
        public ShopEventKind Kind;
        /// <summary>For Queued: queued by the "craft what the team wants" toggle rather than by hand.</summary>
        public bool Auto;
    }

    /// <summary>Why a craft was refused; the check reports the first failure.</summary>
    public enum ShopResult : byte { Ok, Unknown, NoShop, NeedsTier, NeedsBuilding, NeedsParts, QueueFull, CannotAfford }

    [Serializable]
    public class ShopFamilyDef
    {
        public string id;
        /// <summary>The building whose complete copy the town needs to craft this family; "" for none.</summary>
        public string building;
    }

    /// <summary>
    /// A recipe and the item it makes. tier (1 basic, 2 mid, 3 big) is also the hall tier it needs. Costs are whole
    /// units of town stock; price is whole gold a hero pays. Effects: flat damage, hp and speed (milli-tiles a tick),
    /// percents of attack speed, regeneration (of max hp a minute), ability cooldown cut and damage against buildings.
    /// </summary>
    [Serializable]
    public class ShopItemDef
    {
        public string id, name, family;
        public int tier, costWood, costGold, ticks, price;
        public List<string> parts;
        public int damage, hp, speed, attackSpeedPercent, regenPercent, cooldownPercent, towerDamagePercent;
    }

    [Serializable]
    public class ShopWishList
    {
        public string role;
        public List<string> items;
    }

    [Serializable]
    public class ShopRules
    {
        /// <summary>The shop building's def. It is added to the end of the defs' buildings when a match with a shop is made
        /// (so the buildings list in defs.json, and every index into it, stays as it was).</summary>
        public BuildingDef building;
        /// <summary>Where the shop stands, from the first player's hall origin; the second player's is its point mirror.</summary>
        public int siteOffsetX, siteOffsetY;
        /// <summary>Craft speed by crafters (index = workers): percent-ticks of work a tick.</summary>
        public List<int> craftSpeedPercent;
        public int queueSlots, shelfSlots, heroSlots;
        /// <summary>The toggle queues only while the queue is shorter than this and the town keeps the reserve after paying.</summary>
        public int autoQueueLimit, autoReserveWood, autoReserveGold;
        public int maxCooldownPercent;
        /// <summary>QA 2 C1: a shelf item no hero wants for scrapTicks is scrapped, the town getting scrapRefundPercent of
        /// its wood and gold back (0 ticks: never).</summary>
        public int scrapTicks, scrapRefundPercent;
        /// <summary>Heroes recall home to buy (else they buy only when they are home anyway); only for items of tripMinPrice or more.</summary>
        public bool shopTrips;
        public int tripMinPrice;
        /// <summary>The bot staffs its shop once it has this many people.</summary>
        public int botStaffPopulation;
        public List<ShopFamilyDef> families;
        public List<ShopItemDef> items;
        public List<ShopWishList> wishLists;
    }

    /// <summary>
    /// The Hero Shop (design section 9), on maps with lanes that place one (Badlands). The town crafts items from its
    /// stock into a queue; finished items wait on a limited shelf; a hero at home buys its next wanted item from the
    /// shelf when its purse covers the price, the gold going to the town; the serving order settles who gets a
    /// contested item. Item stats are applied through <see cref="HeroSystem.ApplyLevel"/> and the lookups below, so a
    /// hero with no items has exactly the stats it had before the shop.
    /// </summary>
    public static class ShopSystem
    {
        public const string ShopId = "heroshop";

        static ShopRules Rules(GameDefs d) { return d.shop; }

        static int ItemCount(GameDefs d) { return d.shop == null || d.shop.items == null ? 0 : d.shop.items.Count; }

        /// <summary>The player's shop, or null when the player has none.</summary>
        public static ShopPlayer Of(MatchState s, int player)
        {
            var all = s.Shop == null ? null : s.Shop.Players;
            if (all == null || player < 0 || player >= all.Length) return null;
            return all[player].BuildingId != 0 ? all[player] : null;
        }

        /// <summary>The standing shop building of the player, or null.</summary>
        public static Building BuildingOf(MatchState s, int player)
        {
            var sp = Of(s, player);
            if (sp == null) return null;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Id == sp.BuildingId) return b.Hp > 0 ? b : null;
            }
            return null;
        }

        public static int ItemIndex(GameDefs d, string id)
        {
            int n = ItemCount(d);
            for (int i = 0; i < n; i++) if (d.shop.items[i].id == id) return i;
            return -1;
        }

        // ---------------- Setup ----------------

        internal static void Init(MatchState s, GameDefs d)
        {
            s.Shop = new ShopState();
            if (s.Map.Layout != MapLayout.Badlands || ItemCount(d) == 0 || d.shop.building == null) return;
            if (DefIndex.Building(d, ShopId) < 0) d.buildings.Add(d.shop.building);
            s.Shop.Players = new ShopPlayer[s.Players.Length];
            for (int p = 0; p < s.Players.Length; p++)
            {
                var sp = s.Shop.Players[p] = new ShopPlayer();
                int team = s.TeamSize;
                sp.Serving = new int[team];
                for (int i = 0; i < team; i++) sp.Serving[i] = i;
                sp.WentWithout = new int[team]; sp.Trip = new bool[team]; sp.TripTicks = new int[team]; sp.Trips = new int[team];
                sp.Reserved = new int[team];
                for (int i = 0; i < team; i++) sp.Reserved[i] = -1;
            }
        }

        // The shops go down beside the halls on the first step (so the match as created holds only halls and lane
        // structures, as before the shop): siteOffset from the first hall, the point mirror for the second.
        static void PlaceShops(MatchState s, GameDefs d)
        {
            s.Shop.Placed = true;
            int def = DefIndex.Building(d, ShopId);
            if (def < 0) return;
            var bd = d.buildings[def];
            var r = Rules(d);
            for (int p = 0; p < s.Shop.Players.Length; p++)
            {
                var hall = s.Map.TownHalls[0];
                var origin = new TilePos(hall.X + r.siteOffsetX, hall.Y + r.siteOffsetY);
                if (p == 1) origin = new TilePos(s.Map.Width - origin.X - bd.width, s.Map.Height - origin.Y - bd.height);
                if (!Free(s, origin, bd)) continue;
                // Unstaffed until the player (or the bot) puts people on it: set by hand to 0, so it never takes the
                // town's first workers by itself.
                var b = new Building
                {
                    Id = s.NextEntityId++, Owner = p, Def = def, Origin = origin, Hp = bd.hp,
                    BuildProgress = bd.buildTicks, Complete = true, HandSet = true,
                };
                s.Buildings.Add(b);
                s.Occupancy.Set(b, bd);
                s.Shop.Players[p].BuildingId = b.Id;
            }
        }

        static bool Free(MatchState s, TilePos o, BuildingDef bd)
        {
            for (int y = o.Y; y < o.Y + bd.height; y++)
                for (int x = o.X; x < o.X + bd.width; x++)
                    if (!s.Map.InBounds(x, y) || s.Occupancy.BuildingAt(new TilePos(x, y)) != 0) return false;
            return true;
        }

        // ---------------- Commands ----------------

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            switch (c)
            {
                case QueueCraft q:
                    if (CheckCraft(s, d, c.Player, q.Item) == ShopResult.Ok) Queue(s, d, c.Player, q.Item, false);
                    return true;
                case SetShopAuto a:
                {
                    var sp = Of(s, c.Player);
                    if (sp != null) sp.Auto = a.On;
                    return true;
                }
                case MoveServing m:
                {
                    var sp = Of(s, c.Player);
                    if (sp == null) return true;
                    int at = Array.IndexOf(sp.Serving, m.Hero);
                    int to = m.Up ? at - 1 : at + 1;
                    if (at < 0 || to < 0 || to >= sp.Serving.Length) return true;
                    sp.Serving[at] = sp.Serving[to];
                    sp.Serving[to] = m.Hero;
                    return true;
                }
                default:
                    return false;
            }
        }

        /// <summary>
        /// Whether the player can queue this item now: a shop, the hall tier, the family's building (complete), the
        /// parts on the shelf, a free queue slot and the stock. Workers are not needed to queue: an unstaffed shop just
        /// does not work.
        /// </summary>
        public static ShopResult CheckCraft(MatchState s, GameDefs d, int player, int item)
        {
            if (item < 0 || item >= ItemCount(d) || player < 0 || player >= s.Players.Length) return ShopResult.Unknown;
            var sp = Of(s, player);
            if (sp == null || BuildingOf(s, player) == null) return ShopResult.NoShop;
            var it = d.shop.items[item];
            var lockedBy = Locked(s, d, player, item);
            if (lockedBy != ShopResult.Ok) return lockedBy;
            if (!PartsOnShelf(d, sp, it)) return ShopResult.NeedsParts;
            if (sp.Queue.Count >= d.shop.queueSlots) return ShopResult.QueueFull;
            var p = s.Players[player];
            if (p.Wood < it.costWood * 1000 || p.Gold < it.costGold * 1000) return ShopResult.CannotAfford;
            return ShopResult.Ok;
        }

        /// <summary>NeedsTier or NeedsBuilding when the town cannot make this item at all yet; else Ok.</summary>
        public static ShopResult Locked(MatchState s, GameDefs d, int player, int item)
        {
            var it = d.shop.items[item];
            if (TownTech.HallTier(s, player) < it.tier) return ShopResult.NeedsTier;
            string building = FamilyBuilding(d, it.family);
            if (!string.IsNullOrEmpty(building) && !HasComplete(s, d, player, building)) return ShopResult.NeedsBuilding;
            return ShopResult.Ok;
        }

        /// <summary>The building id the item's family needs, or "" for none.</summary>
        public static string FamilyBuilding(GameDefs d, string family)
        {
            var list = d.shop.families;
            if (list != null)
                for (int i = 0; i < list.Count; i++)
                    if (list[i].id == family) return list[i].building ?? "";
            return "";
        }

        static bool HasComplete(MatchState s, GameDefs d, int player, string id)
        {
            int def = DefIndex.Building(d, id);
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner == player && b.Def == def && b.Complete && b.Hp > 0) return true;
            }
            return false;
        }

        static bool PartsOnShelf(GameDefs d, ShopPlayer sp, ShopItemDef it)
        {
            if (it.parts == null || it.parts.Count == 0) return true;
            for (int i = 0; i < it.parts.Count; i++)
            {
                int part = ItemIndex(d, it.parts[i]);
                int need = 0, have = 0;
                for (int j = 0; j < it.parts.Count; j++) if (it.parts[j] == it.parts[i]) need++;
                for (int j = 0; j < sp.Shelf.Count; j++) if (sp.Shelf[j] == part) have++;
                if (part < 0 || have < need) return false;
            }
            return true;
        }

        // Pays the cost once and takes the parts off the shelf; the item joins the end of the queue.
        static void Queue(MatchState s, GameDefs d, int player, int item, bool auto)
        {
            var sp = s.Shop.Players[player];
            var it = d.shop.items[item];
            var p = s.Players[player];
            p.Wood -= it.costWood * 1000;
            p.Gold -= it.costGold * 1000;
            if (it.parts != null)
                for (int i = 0; i < it.parts.Count; i++) Take(sp, ItemIndex(d, it.parts[i]));
            sp.Queue.Add(item);
            s.Shop.Add(new ShopEvent { Tick = s.Tick, Kind = ShopEventKind.Queued, Player = player, Hero = -1, Item = item, Auto = auto });
        }

        // Takes one copy of the item off the shelf, with its idle count.
        static void Take(ShopPlayer sp, int item)
        {
            SyncIdle(sp);
            int at = sp.Shelf.IndexOf(item);
            if (at < 0) return;
            sp.Shelf.RemoveAt(at);
            sp.ShelfIdle.RemoveAt(at);
        }

        // The idle counts follow the shelf (a test or an old path may have written the shelf alone).
        static void SyncIdle(ShopPlayer sp)
        {
            while (sp.ShelfIdle.Count < sp.Shelf.Count) sp.ShelfIdle.Add(0);
            if (sp.ShelfIdle.Count > sp.Shelf.Count) sp.ShelfIdle.RemoveRange(sp.Shelf.Count, sp.ShelfIdle.Count - sp.Shelf.Count);
        }

        // ---------------- Step ----------------

        /// <summary>Crafting, the toggle, then buying, for each town; runs after HeroSystem and before the heroes decide.</summary>
        internal static void Step(MatchState s, GameDefs d)
        {
            var all = s.Shop.Players;
            if (all.Length == 0) return;
            if (!s.Shop.Placed) PlaceShops(s, d);
            int n = ItemCount(d);
            if (s.Shop.Count == null || s.Shop.Count.Length != n) { s.Shop.Count = new int[n]; s.Shop.Claimed = new int[n]; }
            for (int p = 0; p < all.Length; p++)
            {
                var sp = all[p];
                if (sp.BuildingId == 0) continue;
                var b = BuildingOf(s, p);
                for (int slot = 0; slot < sp.Trip.Length; slot++)
                {
                    var h = Teams.At(s, p, slot);
                    if (h == null || h.Mode != HeroMode.Recall) sp.Trip[slot] = false;
                    if (sp.Trip[slot]) sp.TripTicks[slot]++;
                }
                if (b == null) { for (int i = 0; i < sp.Reserved.Length; i++) sp.Reserved[i] = -1; continue; }
                SyncIdle(sp);
                Craft(s, d, p, sp, b);
                Scrap(s, d, p, sp);
                if (sp.Auto) AutoQueue(s, d, p, sp);
                Serve(s, d, p, sp);
            }
        }

        static void Craft(MatchState s, GameDefs d, int player, ShopPlayer sp, Building b)
        {
            if (sp.Queue.Count == 0) { sp.Progress = 0; return; }
            var it = d.shop.items[sp.Queue[0]];
            int need = Math.Max(1, it.ticks) * 100;
            if (sp.Progress < need)
            {
                sp.Progress += SpeedPercent(d, b.Workers);
                if (sp.Progress > need) sp.Progress = need;
            }
            // Finished: onto the shelf when a slot is free, else it waits at the head of the queue, which holds.
            if (sp.Progress < need || sp.Shelf.Count >= d.shop.shelfSlots) return;
            int item = sp.Queue[0];
            sp.Queue.RemoveAt(0);
            sp.Shelf.Add(item);
            sp.ShelfIdle.Add(0);
            sp.Progress = 0;
            sp.Finished++;
            s.Shop.Add(new ShopEvent { Tick = s.Tick, Kind = ShopEventKind.Finished, Player = player, Hero = -1, Item = item });
        }

        // A shelf item no hero is buying now (nor needs as a part of what it is buying) ages; one that has sat unwanted
        // for scrapTicks is scrapped for part of its cost, so a stale shelf never blocks the queue.
        static void Scrap(MatchState s, GameDefs d, int player, ShopPlayer sp)
        {
            if (d.shop.scrapTicks <= 0 || sp.Shelf.Count == 0) return;
            var want = s.Shop.Count;
            Array.Clear(want, 0, want.Length);
            for (int k = 0; k < sp.Serving.Length; k++)
            {
                int next = NextBuy(s, d, Teams.At(s, player, sp.Serving[k]));
                if (next >= 0) MarkWanted(d, want, next, 0);
            }
            int scrap = -1;
            for (int i = 0; i < sp.Shelf.Count; i++)
            {
                int item = sp.Shelf[i];
                if (want[item] > 0) { want[item]--; sp.ShelfIdle[i] = 0; continue; }
                sp.ShelfIdle[i]++;
                if (scrap < 0 && sp.ShelfIdle[i] >= d.shop.scrapTicks) scrap = i;
            }
            if (scrap < 0) return;
            int it = sp.Shelf[scrap];
            var def = d.shop.items[it];
            sp.Shelf.RemoveAt(scrap);
            sp.ShelfIdle.RemoveAt(scrap);
            sp.Scrapped++;
            var p = s.Players[player];
            p.Wood += def.costWood * 10 * d.shop.scrapRefundPercent;
            p.Gold += def.costGold * 10 * d.shop.scrapRefundPercent;
            s.Shop.Add(new ShopEvent { Tick = s.Tick, Kind = ShopEventKind.Scrapped, Player = player, Hero = -1, Item = it });
        }

        // The item and, below it, the parts it is made of (each copy counted).
        static void MarkWanted(GameDefs d, int[] want, int item, int depth)
        {
            want[item]++;
            var it = d.shop.items[item];
            if (it.parts == null || depth > 2) return;
            for (int i = 0; i < it.parts.Count; i++)
            {
                int part = ItemIndex(d, it.parts[i]);
                if (part >= 0) MarkWanted(d, want, part, depth + 1);
            }
        }

        /// <summary>Percent-ticks of craft work a tick with this many crafters.</summary>
        public static int SpeedPercent(GameDefs d, int workers)
        {
            var list = d.shop.craftSpeedPercent;
            if (list == null || list.Count == 0 || workers <= 0) return 0;
            return list[Math.Min(workers, list.Count - 1)];
        }

        // "Craft what the team wants": in serving order, the first hero whose item to buy (NextBuy, the same rule serving
        // uses) is neither on the shelf nor queued (each counted once per hero) gets it queued, or its first missing part;
        // one craft a tick, and only while the queue is short and the town keeps its reserve.
        static void AutoQueue(MatchState s, GameDefs d, int player, ShopPlayer sp)
        {
            var r = d.shop;
            if (sp.Queue.Count >= Math.Min(r.queueSlots, r.autoQueueLimit)) return;
            var supply = s.Shop.Count;
            Array.Clear(supply, 0, supply.Length);
            for (int i = 0; i < sp.Shelf.Count; i++) supply[sp.Shelf[i]]++;
            for (int i = 0; i < sp.Queue.Count; i++) supply[sp.Queue[i]]++;
            for (int k = 0; k < sp.Serving.Length; k++)
            {
                var h = Teams.At(s, player, sp.Serving[k]);
                int next = NextBuy(s, d, h);
                if (next < 0) continue;
                if (supply[next] > 0) { supply[next]--; continue; }
                if (TryAuto(s, d, player, sp, next, supply, 0)) return;
            }
        }

        static bool TryAuto(MatchState s, GameDefs d, int player, ShopPlayer sp, int item, int[] supply, int depth)
        {
            var result = CheckCraft(s, d, player, item);
            var it = d.shop.items[item];
            if (result == ShopResult.Ok)
            {
                var p = s.Players[player];
                if (p.Wood < (it.costWood + d.shop.autoReserveWood) * 1000L || p.Gold < (it.costGold + d.shop.autoReserveGold) * 1000L) return false;
                Queue(s, d, player, item, true);
                return true;
            }
            if (result != ShopResult.NeedsParts || depth > 2 || it.parts == null) return false;
            for (int i = 0; i < it.parts.Count; i++)
            {
                int part = ItemIndex(d, it.parts[i]);
                if (part < 0) return false;
                if (supply[part] > 0) { supply[part]--; continue; }
                return TryAuto(s, d, player, sp, part, supply, depth + 1);
            }
            return false;
        }

        // Reserves shelf items in serving order (a hero gets its next wanted item when the purse covers the price and no
        // higher hero has taken that copy), then every reserved hero at home buys; a hero at home who could pay but
        // finds nothing says so once per item.
        static void Serve(MatchState s, GameDefs d, int player, ShopPlayer sp)
        {
            var claimed = s.Shop.Claimed;
            Array.Clear(claimed, 0, claimed.Length);
            for (int k = 0; k < sp.Serving.Length; k++)
            {
                int slot = sp.Serving[k];
                sp.Reserved[slot] = -1;
                var h = Teams.At(s, player, slot);
                int next = NextBuy(s, d, h);
                if (next < 0 || (long)h.Purse < d.shop.items[next].price * 1000L) continue;
                int have = 0;
                for (int i = 0; i < sp.Shelf.Count; i++) if (sp.Shelf[i] == next) have++;
                if (have - claimed[next] <= 0) continue;
                claimed[next]++;
                sp.Reserved[slot] = next;
            }
            for (int k = 0; k < sp.Serving.Length; k++)
            {
                int slot = sp.Serving[k];
                var h = Teams.At(s, player, slot);
                var u = HeroSystem.HeroUnit(s, h);
                if (u == null || !Defence.InZone(s, d, player, u.Pos)) continue;
                int item = sp.Reserved[slot];
                if (item >= 0) { Buy(s, d, player, sp, h, u, item); continue; }
                int next = NextBuy(s, d, h);
                if (next < 0 || (long)h.Purse < d.shop.items[next].price * 1000L || sp.WentWithout[slot] == next + 1) continue;
                sp.WentWithout[slot] = next + 1;
                s.Shop.Add(new ShopEvent { Tick = s.Tick, Kind = ShopEventKind.WentWithout, Player = player, Hero = slot, Item = next });
            }
        }

        static void Buy(MatchState s, GameDefs d, int player, ShopPlayer sp, HeroState h, Unit u, int item)
        {
            int price = d.shop.items[item].price * 1000;
            Take(sp, item);
            sp.Reserved[h.Slot] = -1;
            h.Purse -= price;
            s.Players[player].Gold += price;
            sp.Paid += price;
            sp.Sold++;
            sp.WentWithout[h.Slot] = 0;
            int before = u.MaxHp;
            h.Items.Add(item);
            HeroSystem.ApplyLevel(d, h, u);
            if (u.MaxHp > before) u.Hp += u.MaxHp - before;
            s.Shop.Add(new ShopEvent { Tick = s.Tick, Kind = ShopEventKind.Bought, Player = player, Hero = h.Slot, Item = item, Gold = price / 1000 });
        }

        /// <summary>
        /// The next item on the hero's wish list (by its def's role) that it does not own; -1 when its slots are full or
        /// the list is done. With unlockedOnly, items the town cannot make yet are passed over unless one is on the shelf.
        /// </summary>
        public static int NextWanted(MatchState s, GameDefs d, HeroState h, bool unlockedOnly)
        {
            if (h == null || d.shop == null || d.shop.wishLists == null || d.heroes == null || h.Def < 0 || h.Def >= d.heroes.Count) return -1;
            if (h.Items.Count >= d.shop.heroSlots) return -1;
            string role = d.heroes[h.Def].role;
            ShopWishList list = null;
            for (int i = 0; i < d.shop.wishLists.Count; i++) if (d.shop.wishLists[i].role == role) { list = d.shop.wishLists[i]; break; }
            var sp = Of(s, h.Owner);
            // Team comps: the comp's items come first for every hero in it, then the role's list.
            var comp = TeamComps.CompOf(s, d, h.Owner);
            int found = Wanted(s, d, h, sp, comp != null ? comp.items : null, unlockedOnly);
            if (found >= 0) return found;
            return list == null ? -1 : Wanted(s, d, h, sp, list.items, unlockedOnly);
        }

        /// <summary>
        /// QA 2 C1: the one rule for what the shop crafts and a hero buys. The hero's next wanted item when the town can
        /// make it (it and its parts unlocked) or has one on the shelf; else, in the meantime, the best such item on its
        /// lists that it does not own (highest tier, then list order); -1 when there is none.
        /// </summary>
        public static int NextBuy(MatchState s, GameDefs d, HeroState h)
        {
            int next = NextWanted(s, d, h, false);
            if (next < 0) return -1;
            var sp = Of(s, h.Owner);
            if (Available(s, d, h.Owner, sp, next)) return next;
            string role = d.heroes[h.Def].role;
            ShopWishList list = null;
            for (int i = 0; i < d.shop.wishLists.Count; i++) if (d.shop.wishLists[i].role == role) { list = d.shop.wishLists[i]; break; }
            var comp = TeamComps.CompOf(s, d, h.Owner);
            int best = Best(s, d, h, sp, comp != null ? comp.items : null, -1);
            return Best(s, d, h, sp, list != null ? list.items : null, best);
        }

        static int Best(MatchState s, GameDefs d, HeroState h, ShopPlayer sp, List<string> items, int best)
        {
            if (items == null) return best;
            for (int i = 0; i < items.Count; i++)
            {
                int item = ItemIndex(d, items[i]);
                if (item < 0 || h.Items.Contains(item) || !Available(s, d, h.Owner, sp, item)) continue;
                if (best < 0 || d.shop.items[item].tier > d.shop.items[best].tier) best = item;
            }
            return best;
        }

        static bool Available(MatchState s, GameDefs d, int player, ShopPlayer sp, int item)
        {
            return (sp != null && sp.Shelf.Contains(item)) || Blocker(s, d, player, item) < 0;
        }

        /// <summary>
        /// The item that keeps the town from making this one: the item itself when it is locked (hall tier or workshop),
        /// else the first locked part down its recipe; -1 when the town can make it all.
        /// </summary>
        public static int Blocker(MatchState s, GameDefs d, int player, int item) { return Blocker(s, d, player, item, 0); }

        static int Blocker(MatchState s, GameDefs d, int player, int item, int depth)
        {
            if (Locked(s, d, player, item) != ShopResult.Ok) return item;
            var it = d.shop.items[item];
            if (it.parts == null || depth > 2) return -1;
            for (int i = 0; i < it.parts.Count; i++)
            {
                int part = ItemIndex(d, it.parts[i]);
                if (part < 0) continue;
                int b = Blocker(s, d, player, part, depth + 1);
                if (b >= 0) return b;
            }
            return -1;
        }

        static int Wanted(MatchState s, GameDefs d, HeroState h, ShopPlayer sp, List<string> items, bool unlockedOnly)
        {
            if (items == null) return -1;
            for (int i = 0; i < items.Count; i++)
            {
                int item = ItemIndex(d, items[i]);
                if (item < 0 || h.Items.Contains(item)) continue;
                if (!unlockedOnly || Locked(s, d, h.Owner, item) == ShopResult.Ok || (sp != null && sp.Shelf.Contains(item))) return item;
            }
            return -1;
        }

        // ---------------- Heroes ----------------

        /// <summary>Whether the hero should recall home to buy: its reserved item is on the shelf and trips are on.</summary>
        public static bool WantsTrip(MatchState s, GameDefs d, HeroState h)
        {
            var sp = Of(s, h.Owner);
            if (sp == null || d.shop == null || !d.shop.shopTrips || h.Slot < 0 || h.Slot >= sp.Reserved.Length) return false;
            int item = sp.Reserved[h.Slot];
            return item >= 0 && d.shop.items[item].price >= d.shop.tripMinPrice;
        }

        /// <summary>The hero started a recall; shopping marks it as a shopping trip (for the measure).</summary>
        internal static void NoteRecall(MatchState s, HeroState h, bool shopping)
        {
            var sp = Of(s, h.Owner);
            if (sp == null || h.Slot < 0 || h.Slot >= sp.Trip.Length) return;
            sp.Trip[h.Slot] = shopping;
            if (shopping) sp.Trips[h.Slot]++;
        }

        /// <summary>The sum of one effect over the hero's items.</summary>
        public static int Sum(GameDefs d, HeroState h, Func<ShopItemDef, int> effect)
        {
            if (h == null || h.Items.Count == 0 || d.shop == null || d.shop.items == null) return 0;
            int sum = 0;
            for (int i = 0; i < h.Items.Count; i++)
            {
                int item = h.Items[i];
                if (item >= 0 && item < d.shop.items.Count) sum += effect(d.shop.items[item]);
            }
            return sum;
        }

        static readonly Func<ShopItemDef, int> Hp = x => x.hp, Damage = x => x.damage, Speed = x => x.speed,
            AttackSpeed = x => x.attackSpeedPercent, Regen = x => x.regenPercent, Cooldown = x => x.cooldownPercent,
            TowerDamage = x => x.towerDamagePercent;

        public static int HpBonus(GameDefs d, HeroState h) { return Sum(d, h, Hp); }
        public static int DamageBonus(GameDefs d, HeroState h) { return Sum(d, h, Damage); }
        public static int SpeedBonus(GameDefs d, HeroState h) { return Sum(d, h, Speed); }
        public static int AttackSpeedPercent(GameDefs d, HeroState h) { return Sum(d, h, AttackSpeed); }
        public static int RegenPercent(GameDefs d, HeroState h) { return Sum(d, h, Regen); }
        public static int TowerDamagePercent(GameDefs d, HeroState h) { return Sum(d, h, TowerDamage); }

        /// <summary>The ability cooldown cut, in percent, capped at maxCooldownPercent.</summary>
        public static int CooldownPercent(GameDefs d, HeroState h)
        {
            int pct = Sum(d, h, Cooldown);
            int cap = d.shop == null ? 0 : d.shop.maxCooldownPercent;
            return pct > cap ? cap : pct;
        }

        /// <summary>The attack cooldown for a base cooldown with the hero's attack speed: base x 100 / (100 + percent), at least 1.</summary>
        public static int AttackCooldown(GameDefs d, HeroState h, int baseTicks)
        {
            int b = baseTicks > 1 ? baseTicks : 1;
            int pct = AttackSpeedPercent(d, h);
            if (pct <= 0) return b;
            int t = (int)((long)b * 100 / (100 + pct));
            return t > 1 ? t : 1;
        }

        /// <summary>An ability's cooldown for this hero.</summary>
        public static int AbilityCooldown(GameDefs d, HeroState h, int baseTicks)
        {
            int pct = CooldownPercent(d, h);
            if (pct <= 0) return baseTicks;
            int t = (int)((long)baseTicks * (100 - pct) / 100);
            return t > 1 ? t : 1;
        }

        /// <summary>A hero's hit on a building, raised by its items' tower damage; any other hit unchanged.</summary>
        public static int StructureDamage(MatchState s, GameDefs d, Unit attacker, int damage)
        {
            if (!attacker.IsHero) return damage;
            int pct = TowerDamagePercent(d, Teams.Of(s, attacker));
            return pct <= 0 ? damage : (int)((long)damage * (100 + pct) / 100);
        }

        /// <summary>The hero's unit def with its items' speed: the def itself when the items add none.</summary>
        public static UnitDef MovingDef(MatchState s, GameDefs d, HeroState h)
        {
            var def = d.heroes[h.Def].unit;
            int speed = SpeedBonus(d, h);
            if (speed == 0 || s.Shop == null) return def;
            var sh = s.Shop;
            if (sh.Moving == null || sh.Moving.Length != s.Heroes.Length) { sh.Moving = new UnitDef[s.Heroes.Length]; sh.MovingItems = new int[s.Heroes.Length]; }
            var copy = sh.Moving[h.Index];
            if (copy == null || sh.MovingItems[h.Index] != h.Items.Count || copy.id != def.id)
            {
                copy = sh.Moving[h.Index] = new UnitDef
                {
                    id = def.id, name = def.name, hp = def.hp, damage = def.damage, range = def.range,
                    cooldownTicks = def.cooldownTicks, speed = def.speed + speed, splashRadius = def.splashRadius,
                    costFood = def.costFood, costGold = def.costGold, targeting = def.targeting,
                    preferredRow = def.preferredRow, traits = def.traits,
                };
                sh.MovingItems[h.Index] = h.Items.Count;
            }
            return copy;
        }

        // ---------------- Checksum and validation ----------------

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var all = s.Shop.Players;
            h.Add(s.Shop.Placed);
            h.Add(s.Shop.Dropped);
            h.Add(all.Length);
            foreach (var p in all)
            {
                h.Add(p.BuildingId); h.Add(p.Progress); h.Add(p.Auto); h.Add(p.Paid); h.Add(p.Sold);
                h.Add(p.Queue.Count); foreach (var x in p.Queue) h.Add(x);
                h.Add(p.Shelf.Count); foreach (var x in p.Shelf) h.Add(x);
                h.Add(p.ShelfIdle.Count); foreach (var x in p.ShelfIdle) h.Add(x);
                h.Add(p.Finished); h.Add(p.Scrapped);
                h.Add(p.Serving.Length);
                for (int i = 0; i < p.Serving.Length; i++)
                {
                    h.Add(p.Serving[i]); h.Add(p.WentWithout[i]); h.Add(p.Trip[i]); h.Add(p.TripTicks[i]); h.Add(p.Trips[i]);
                }
            }
            foreach (var e in s.Heroes)
            {
                h.Add(e.Items.Count);
                foreach (var x in e.Items) h.Add(x);
            }
        }

        /// <summary>Faults in d.shop that would crash the shop; each starts with "shop.".</summary>
        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = d.shop;
            if (r.items == null || r.items.Count == 0) return; // no shop
            if (r.craftSpeedPercent == null || r.craftSpeedPercent.Count == 0) errors.Add("shop.craftSpeedPercent is empty");
            if (r.queueSlots < 1 || r.shelfSlots < 1 || r.heroSlots < 1) errors.Add("shop.queueSlots, shelfSlots and heroSlots must be at least 1");
            if (r.building == null || r.building.id != ShopId || !r.building.prebuilt)
                errors.Add("shop.building must be the prebuilt '" + ShopId + "'");
            for (int i = 0; i < r.items.Count; i++)
            {
                var it = r.items[i];
                string at = "shop.items '" + it.id + "'";
                for (int j = 0; j < i; j++) if (r.items[j].id == it.id) errors.Add(at + " is defined twice");
                bool family = false;
                if (r.families != null) foreach (var f in r.families) if (f.id == it.family) family = true;
                if (!family) errors.Add(at + " has unknown family '" + it.family + "'");
                if (it.parts != null)
                    foreach (var part in it.parts)
                        if (ItemIndex(d, part) < 0 || part == it.id) errors.Add(at + " needs unknown part '" + part + "'");
                if (it.ticks < 1 || it.price < 0 || it.costWood < 0 || it.costGold < 0) errors.Add(at + " needs ticks of at least 1 and no negative cost");
            }
            if (r.families != null)
                foreach (var f in r.families)
                    if (!string.IsNullOrEmpty(f.building) && DefIndex.Building(d, f.building) < 0)
                        errors.Add("shop.families '" + f.id + "' needs unknown building '" + f.building + "'");
            if (r.wishLists != null)
                foreach (var w in r.wishLists)
                    if (w.items != null)
                        foreach (var x in w.items)
                            if (ItemIndex(d, x) < 0) errors.Add("shop.wishLists '" + w.role + "' wants unknown item '" + x + "'");
        }
    }
}
