using System.Collections.Generic;
using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>What a hero's one open need is, and what the town would do about it.</summary>
    public enum NeedKind { None, Building, Item, Tier, Bond }

    /// <summary>One hero's most useful open need: kind, subject (building def, item, unit def), the item it is for.</summary>
    public struct HeroNeed
    {
        public NeedKind Kind;
        public int Subject, Item, Lane;
        /// <summary>The hero's player, for its town's prices (economy catch-up round), and its team slot; 0 when not set.</summary>
        public int Owner, Slot;
        /// <summary>A key that changes when the need does (for the met flash).</summary>
        public int Key { get { return Kind == NeedKind.None ? 0 : MoraleSystem.AskKey(HeroNeeds.AskOf(Kind), Subject, Item); } }
    }

    /// <summary>
    /// Read-only: the one thing each hero needs from its town now (hero-first round), the same rule the heroes ask by
    /// in chat (MoraleSystem.FindNeed), without the asking: the next wanted item when the purse covers it and the town
    /// has none made or coming; else what locks it (the building or the hall tier); else its bonded creeps on its lane.
    /// While the hero has an open chat request, that request is its need. Also the plain words, the icon and the one
    /// button that answers it, shared by the hero cards and the hover cards ("The Outlaw wants this").
    /// </summary>
    public static class HeroNeeds
    {
        /// <summary>The need kind of a chat ask. The two enums list Item and Building in opposite orders, so a plain
        /// cast named the wrong thing (an ask for Silver Spurs read as a building, a building ask as some item).</summary>
        public static NeedKind KindOf(AskKind a)
        {
            switch (a)
            {
                case AskKind.Item: return NeedKind.Item;
                case AskKind.Building: return NeedKind.Building;
                case AskKind.Tier: return NeedKind.Tier;
                case AskKind.Bond: return NeedKind.Bond;
                default: return NeedKind.None;
            }
        }

        /// <summary>The chat ask kind of a need kind (the inverse of KindOf).</summary>
        public static AskKind AskOf(NeedKind k)
        {
            switch (k)
            {
                case NeedKind.Item: return AskKind.Item;
                case NeedKind.Building: return AskKind.Building;
                case NeedKind.Tier: return AskKind.Tier;
                case NeedKind.Bond: return AskKind.Bond;
                default: return AskKind.None;
            }
        }

        public static HeroNeed Of(MatchState s, GameDefs d, HeroState h)
        {
            var need = new HeroNeed { Kind = NeedKind.None, Subject = -1, Item = -1, Lane = -1 };
            if (h == null) return need;
            need.Owner = h.Owner; need.Slot = h.Slot;
            var sp = ShopSystem.Of(s, h.Owner);
            if (StreamItems.On(d) && sp != null && ShopSystem.Pending(sp, h.Slot) > 0) return need; // one item at a time: see Coming
            var m = MoraleSystem.Of(s, h);
            // Loop-shop round: an item the hero asked for in chat that is not its path's next item no longer is its need,
            // so the card and the shop row both name the chosen path's next item.
            // (A building or tier asked for to unlock some other item is stale the same way.)
            int next = ShopSystem.NextWanted(s, d, h, false);
            // The core game: a hero wants nothing but his next item, so what he said in chat adds nothing.
            bool staleAsk = m != null && (Stream.On(s) || (BuildPaths.ChosenIndex(s, d, h) >= 0
                && ((m.Ask == AskKind.Item && m.AskSubject != next) || ((m.Ask == AskKind.Building || m.Ask == AskKind.Tier) && m.AskItem >= 0 && m.AskItem != next))));
            if (m != null && m.Ask != AskKind.None && !staleAsk)
            {
                need.Kind = KindOf(m.Ask); need.Subject = m.AskSubject; need.Item = m.AskItem; need.Lane = m.AskLane;
                return need;
            }
            if (next >= 0 && d.shop != null)
            {
                var it = d.shop.items[next];
                if (ShopSystem.BuildingOf(s, h.Owner) == null)
                {
                    int shop = d.shop.building != null ? DefIndex.Building(d, d.shop.building.id) : -1;
                    if (shop >= 0) { need.Kind = NeedKind.Building; need.Subject = shop; need.Item = next; return need; }
                }
                else if (sp != null)
                {
                    int blocker = sp.Shelf.Contains(next) ? -1 : ShopSystem.Blocker(s, d, h.Owner, next);
                    var locked = blocker < 0 ? ShopResult.Ok : ShopSystem.Locked(s, d, h.Owner, blocker);
                    if (locked == ShopResult.NeedsBuilding)
                    {
                        int b = DefIndex.Building(d, ShopSystem.FamilyBuilding(d, d.shop.items[blocker].family));
                        if (b >= 0 && !Has(s, h.Owner, b, false)) { need.Kind = NeedKind.Building; need.Subject = b; need.Item = next; return need; }
                    }
                    else if (locked == ShopResult.NeedsTier)
                    {
                        need.Kind = NeedKind.Tier; need.Subject = blocker; need.Item = next; return need;
                    }
                    else if (StreamItems.On(d) || (!sp.Shelf.Contains(next) && !sp.Queue.Contains(next))) // the core game: that one is another hero's
                    {
                        need.Kind = NeedKind.Item; need.Subject = next; return need;
                    }
                }
            }
            if (s.Map.Lanes.Length == 0 || Stream.On(s) || MoraleSystem.BondOnBoard(s, d, h)) return need;
            int unit = BondUnit(s, d, h, out bool owned);
            if (unit < 0) return need;
            var plan = TeamSystem.Of(s, h);
            if (owned) { need.Kind = NeedKind.Bond; need.Subject = unit; need.Lane = plan != null && plan.Roams ? -1 : h.Lane; return need; }
            int maker = -1;
            for (int i = 0; i < d.buildings.Count; i++) if (d.buildings[i].unlocksUnit == d.units[unit].id) { maker = i; break; }
            if (maker >= 0 && !Has(s, h.Owner, maker, false)) { need.Kind = NeedKind.Building; need.Subject = maker; }
            return need;
        }

        /// <summary>The core game: what the hero has coming, "Being made: Silver Spurs" or "On its way: Silver Spurs", and the item; empty and -1 when nothing.</summary>
        public static string Coming(MatchState s, GameDefs d, HeroState h, out int item)
        {
            item = -1;
            var sp = StreamItems.On(d) && h != null ? ShopSystem.Of(s, h.Owner) : null;
            if (sp == null || ShopSystem.Pending(sp, h.Slot) == 0) return "";
            int at = sp.QueueFor.IndexOf(h.Slot);
            if (at >= 0) { item = sp.Queue[at]; return "Being made: " + d.shop.items[item].Label; }
            at = sp.ShelfFor.IndexOf(h.Slot);
            if (at >= 0) item = sp.Shelf[at];
            else item = sp.Wagon.Cart.Items[sp.Wagon.Cart.For.FindIndex(x => x == h.Slot || x == -2 - h.Slot)];
            return "On its way: " + d.shop.items[item].Label;
        }

        const string Nobody = "Nobody needs this now";

        /// <summary>The core game: whose item an order is, "For the Outlaw", or that nobody needs it.</summary>
        public static string WhoGets(MatchState s, GameDefs d, int player, int item)
        {
            StreamItems.Price(s, d, player, item, out int slot);
            return For(s, d, player, slot);
        }

        /// <summary>The same by the hero's team slot; -1: nobody.</summary>
        public static string For(MatchState s, GameDefs d, int player, int slot)
        {
            return slot < 0 ? Nobody : "For the " + Name(s, d, player, slot);
        }

        /// <summary>A hero's short name by its team slot: "Outlaw".</summary>
        public static string Name(MatchState s, GameDefs d, int player, int slot) { return HudArt.ShortName(d.heroes[Teams.At(s, player, slot).Def].name); }

        /// <summary>The card's short label: "needs Smithy", "wants Buffalo Coat - 240", "wants Town Hall level 2 (Town)",
        /// "wants Deputies on south trail".</summary>
        public static string Label(MatchState s, GameDefs d, HeroNeed n)
        {
            switch (n.Kind)
            {
                case NeedKind.Building: return "needs " + d.buildings[n.Subject].name;
                case NeedKind.Item: return "wants " + d.shop.items[n.Subject].Label + (Stream.On(s) ? "" : " - " + ShopSystem.PriceGold(d, ShopSystem.Of(s, n.Owner), n.Subject)); // the core game: the town pays
                case NeedKind.Tier:
                    int tier = n.Subject >= 0 ? d.shop.items[n.Subject].tier : TownTech.HallTier(s, n.Owner) + 1;
                    return "wants " + TownTech.TierName(d, tier);
                case NeedKind.Bond:
                    return "wants " + d.units[n.Subject].name + "s on " + ScriptedChatVoice.LaneName(d, n.Lane);
                default: return "";
            }
        }

        /// <summary>The DrawnIcon key, or an icon class (item and unit needs use the shared icon set).</summary>
        public static string Icon(GameDefs d, HeroNeed n, out string iconClass)
        {
            iconClass = null;
            switch (n.Kind)
            {
                case NeedKind.Building: return BuildingIcons.Key(d, n.Subject);
                case NeedKind.Item: return CoreShop.Glyph(d.shop.items[n.Subject]);
                case NeedKind.Tier: return "tier";
                case NeedKind.Bond: return "board";
                default: return "";
            }
        }

        /// <summary>The button's word: Build, Make, Raise, Board.</summary>
        public static string Verb(NeedKind k)
        {
            switch (k)
            {
                case NeedKind.Building: return "Build";
                case NeedKind.Item: return "Make";
                case NeedKind.Tier: return "Raise";
                case NeedKind.Bond: return "Board";
                default: return "";
            }
        }

        /// <summary>Why the town cannot answer now ("" when the button works): the cost it lacks, the tier, a busy hall.</summary>
        public static string Blocked(MatchState s, GameDefs d, int player, HeroNeed n)
        {
            var p = s.Players[player];
            switch (n.Kind)
            {
                case NeedKind.Building:
                {
                    var bd = d.buildings[n.Subject];
                    if (Has(s, player, n.Subject, false)) return "Being built";
                    if (bd.hallTier > TownTech.HallTier(s, player)) return "Needs " + TownTech.TierName(d, bd.hallTier);
                    return Short(p, bd.costWood, bd.costGold);
                }
                case NeedKind.Item:
                {
                    int item = CraftStep(s, d, player, n.Subject);
                    if (item < 0) return "Parts not ready";
                    var r = ShopSystem.CheckCraft(s, d, player, item);
                    if (r != ShopResult.Ok) return ShopPanel.Reason(r, s, d, player, d.shop.items[item]);
                    if (!StreamItems.On(d)) return "";
                    StreamItems.Price(s, d, player, item, out int slot); // two want the same: the button must not make it for the other
                    return slot == n.Slot ? "" : slot < 0 ? Nobody : "The next one is for the " + Name(s, d, player, slot);
                }
                case NeedKind.Tier:
                {
                    var r = TownTech.CheckTier(s, d, player);
                    if (r == TechResult.Ok) return "";
                    var price = TownTech.TierPrice(d, TownTech.HallTier(s, player) + 1);
                    return BuyPanel.Reason(r, s, d, player, 0, price);
                }
                default: return "";
            }
        }

        /// <summary>The piece to queue toward this item: the first of its parts that is neither on the shelf nor
        /// queued, else the item itself; -1 when every part is coming but not here yet. In the core game the item itself:
        /// what a hero wants next is always one piece (see <see cref="StreamItems.Next"/>).</summary>
        public static int CraftStep(MatchState s, GameDefs d, int player, int item)
        {
            if (StreamItems.On(d)) return item;
            var sp = ShopSystem.Of(s, player);
            var it = d.shop.items[item];
            bool waiting = false;
            if (it.parts != null && sp != null)
                foreach (var id in it.parts)
                {
                    int part = ShopSystem.ItemIndex(d, id);
                    if (part < 0 || sp.Shelf.Contains(part)) continue;
                    if (sp.Queue.Contains(part)) { waiting = true; continue; }
                    return CraftStep(s, d, player, part);
                }
            return waiting ? -1 : item;
        }

        /// <summary>The heroes of the player who want this item next (their next wanted item, or what it builds from; the core
        /// game: that item only, and nobody with one on its way).</summary>
        public static List<HeroState> WantItem(MatchState s, GameDefs d, int player, int item)
        {
            var list = new List<HeroState>();
            var sp = StreamItems.On(d) ? ShopSystem.Of(s, player) : null;
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = Teams.At(s, player, slot);
                if (h == null) continue;
                int next = ShopSystem.NextWanted(s, d, h, false);
                if (next < 0 || (sp != null && ShopSystem.Pending(sp, slot) > 0)) continue;
                if (next == item || (sp == null && PartOf(d, item, next, 0))) list.Add(h);
            }
            return list;
        }

        /// <summary>The heroes whose one need this building, or the hall tier (building = -2), answers.</summary>
        public static List<HeroState> WantBuilding(MatchState s, GameDefs d, int player, int buildingDef)
        {
            var list = new List<HeroState>();
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = Teams.At(s, player, slot);
                if (h == null) continue;
                var n = Of(s, d, h);
                if ((n.Kind == NeedKind.Building && n.Subject == buildingDef) || (buildingDef == -2 && n.Kind == NeedKind.Tier)) list.Add(h);
            }
            return list;
        }

        /// <summary>"The Outlaw wants this" / "The Outlaw and the Marshal want this".</summary>
        public static string WantLine(GameDefs d, List<HeroState> heroes)
        {
            if (heroes.Count == 0) return null;
            var names = new List<string>();
            foreach (var h in heroes) names.Add(d.heroes[h.Def].name);
            string who = names.Count == 1 ? names[0] : string.Join(", ", names.GetRange(0, names.Count - 1)) + " and " + names[names.Count - 1];
            return who + (names.Count == 1 ? " wants this" : " want this");
        }

        /// <summary>Whether part is in item's recipe (two levels down).</summary>
        public static bool PartOf(GameDefs d, int part, int item, int depth)
        {
            var it = d.shop.items[item];
            if (it.parts == null || depth > 2) return false;
            foreach (var id in it.parts)
            {
                int p = ShopSystem.ItemIndex(d, id);
                if (p == part || (p >= 0 && PartOf(d, part, p, depth + 1))) return true;
            }
            return false;
        }

        static string Short(PlayerState p, int wood, int gold)
        {
            int w = wood - p.Wood / 1000, g = gold - p.Gold / 1000;
            if (w > 0 && g > 0) return "Needs " + w + " wood, " + g + " gold";
            if (w > 0) return "Needs " + w + " more wood";
            if (g > 0) return "Needs " + g + " more gold";
            return "";
        }

        static bool Has(MatchState s, int player, int def, bool complete)
        {
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner == player && b.Def == def && b.Hp > 0 && (!complete || b.Complete)) return true;
            }
            return s.Builders != null && player < s.Builders.Length && QueueHas(s.Builders[player], def);
        }

        static bool QueueHas(Builder q, int def)
        {
            foreach (var o in q.Queue) if (o.Def == def) return true;
            return false;
        }

        // A unit def the hero is bonded to: one the town has tokens of if any (owned), else the first.
        static int BondUnit(MatchState s, GameDefs d, HeroState h, out bool owned)
        {
            owned = false;
            var hero = d.heroes[h.Def];
            if (hero.bond == null) return -1;
            int first = -1;
            int rowSlot = -1;
            if (hero.bond.kind == "Row")
            {
                int r = hero.bond.id == "Front" ? 0 : hero.bond.id == "Middle" ? d.rules.boardRows / 2 : d.rules.boardRows - 1;
                rowSlot = r * d.rules.boardCols;
            }
            for (int u = 0; u < d.units.Count; u++)
            {
                if (!Bonds.IsBonded(d, hero, new Unit { Def = u, Slot = rowSlot })) continue;
                if (first < 0) first = u;
                if (Board.TokensOwned(s, d, h.Owner, u) > 0) { owned = true; return u; }
            }
            return first;
        }
    }
}
