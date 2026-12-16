using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    public enum WagonLeg : byte { Out, Home }

    /// <summary>A supply wagon on the road: where it is, its health, the items it carries and for whom (team slots).</summary>
    public sealed class Wagon
    {
        public int Id;
        public Vec2i Pos;
        public int Hp, MaxHp, Ticks;
        public WagonLeg Leg;
        /// <summary>The team slot it drives to now, or -1.</summary>
        public int Target = -1;
        public List<int> Items = new List<int>(), For = new List<int>();
    }

    /// <summary>A town's supply wagon: the one on the road (or null), the cooldown and the tallies.</summary>
    public sealed class WagonSide
    {
        public Wagon Cart;
        public int Cooldown, Sent, Lost, Delivered;
    }

    public enum WagonResult : byte { Ok, NoShop, Out, Cooldown, Nothing, CannotAfford }

    /// <summary>
    /// The supply wagon (loop-shop round). SendSupplyWagon pays shopLoop.wagon's cost and loads every shelved item for
    /// a living hero outside the town (whose purse covers it); the wagon leaves the hall, drives straight to the
    /// nearest of those heroes, hands each its items within reach, and drives home after the last or after maxTicks.
    /// Items it brings back go on the shelf again. Enemy units off cooldown with the wagon in range spend their shot on
    /// it (a hero only while out fighting, as with haulers); at 0 health it is lost: it drops nothing, and its items
    /// return to the shelf. Then the cooldown runs from the moment it was sent.
    /// </summary>
    public static class SupplyWagons
    {
        /// <summary>The player's wagon side, or null without a shop.</summary>
        public static WagonSide Of(MatchState s, int player)
        {
            var sp = ShopSystem.Of(s, player);
            return sp == null ? null : sp.Wagon;
        }

        static WagonRules Rules(GameDefs d) { return d.shopLoop != null ? d.shopLoop.wagon : null; }

        /// <summary>Whether the wagon can be sent now.</summary>
        public static WagonResult Check(MatchState s, GameDefs d, int player)
        {
            var sp = ShopSystem.Of(s, player);
            var r = Rules(d);
            if (sp == null || r == null || ShopSystem.BuildingOf(s, player) == null) return WagonResult.NoShop;
            if (sp.Wagon.Cart != null) return WagonResult.Out;
            if (sp.Wagon.Cooldown > 0) return WagonResult.Cooldown;
            if (Loadable(s, d, player, sp) == 0) return WagonResult.Nothing;
            var p = s.Players[player];
            if (p.Wood < r.costWood * 1000L || p.Gold < r.costGold * 1000L) return WagonResult.CannotAfford;
            return WagonResult.Ok;
        }

        /// <summary>Shelved items the wagon would load now: for living heroes outside the town whose purse covers them.</summary>
        public static int Loadable(MatchState s, GameDefs d, int player, ShopPlayer sp)
        {
            int n = 0;
            for (int slot = 0; slot < sp.Path.Length; slot++)
            {
                var h = Teams.At(s, player, slot);
                var u = HeroSystem.HeroUnit(s, h);
                if (u == null || Defence.InZone(s, d, player, u.Pos)) continue;
                n += ShopSystem.Deliverable(s, d, sp, h, null);
            }
            return n;
        }

        internal static void Send(MatchState s, GameDefs d, int player)
        {
            if (Check(s, d, player) != WagonResult.Ok) return;
            var sp = ShopSystem.Of(s, player);
            var r = Rules(d);
            var p = s.Players[player];
            p.Wood -= r.costWood * 1000;
            p.Gold -= r.costGold * 1000;
            var cart = new Wagon { Id = s.NextEntityId++, Pos = Defence.HallCentre(s, d, player), Hp = r.hp, MaxHp = r.hp };
            var take = new List<int>();
            for (int slot = 0; slot < sp.Path.Length; slot++)
            {
                var h = Teams.At(s, player, slot);
                var u = HeroSystem.HeroUnit(s, h);
                if (u == null || Defence.InZone(s, d, player, u.Pos)) continue;
                take.Clear();
                ShopSystem.Deliverable(s, d, sp, h, take);
                // Highest shelf index first, so the indexes below stay right.
                take.Sort();
                for (int i = take.Count - 1; i >= 0; i--)
                {
                    int at = take[i];
                    cart.Items.Add(sp.Shelf[at]);
                    cart.For.Add(slot);
                    ShopSystem.RemoveShelfAt(sp, at);
                }
            }
            sp.Wagon.Cart = cart;
            sp.Wagon.Cooldown = r.cooldownTicks;
            sp.Wagon.Sent++;
            s.Shop.Add(new ShopEvent { Tick = s.Tick, Kind = ShopEventKind.WagonSent, Player = player, Hero = -1, Item = -1, Count = cart.Items.Count });
        }

        /// <summary>The wagon's tick: raids on it, then a step of its drive and hand-overs.</summary>
        internal static void Step(MatchState s, GameDefs d, int player, ShopPlayer sp)
        {
            var side = sp.Wagon;
            if (side.Cooldown > 0) side.Cooldown--;
            var cart = side.Cart;
            var r = Rules(d);
            if (cart == null || r == null) return;
            if (Raided(s, d, player, cart))
            {
                Unload(s, sp, cart);
                side.Cart = null;
                side.Lost++;
                s.Shop.Add(new ShopEvent { Tick = s.Tick, Kind = ShopEventKind.WagonLost, Player = player, Hero = -1, Item = -1, Count = 0 });
                return;
            }
            cart.Ticks++;
            if (cart.Leg == WagonLeg.Out)
            {
                if (cart.Ticks > r.maxTicks) cart.Leg = WagonLeg.Home;
                else
                {
                    Unit target = Nearest(s, player, cart);
                    if (target == null) cart.Leg = WagonLeg.Home;
                    else if (Drive(cart, target.Pos, r))
                    {
                        int handed = 0, mask = 0;
                        var h = s.Heroes[target.HeroIndex];
                        for (int i = 0; i < cart.Items.Count; i++)
                        {
                            if (cart.For[i] != h.Slot || (long)h.Purse < d.shop.items[cart.Items[i]].price * 1000L) continue;
                            ShopSystem.HandOver(s, d, player, sp, h, target, cart.Items[i]);
                            cart.Items.RemoveAt(i); cart.For.RemoveAt(i); i--;
                            handed++;
                        }
                        // A hero it cannot pay for is skipped: its items ride home.
                        for (int i = 0; i < cart.For.Count; i++) if (cart.For[i] == h.Slot) { cart.For[i] = -2 - h.Slot; }
                        if (handed > 0)
                        {
                            mask |= 1 << h.Slot;
                            side.Delivered += handed;
                            s.Shop.Add(new ShopEvent { Tick = s.Tick, Kind = ShopEventKind.Delivered, Player = player, Hero = h.Slot, Item = -1, Count = handed, HeroMask = mask, ByWagon = true });
                        }
                        cart.Target = -1;
                    }
                }
                return;
            }
            if (Drive(cart, Defence.HallCentre(s, d, player), r))
            {
                Unload(s, sp, cart);
                side.Cart = null;
                s.Shop.Add(new ShopEvent { Tick = s.Tick, Kind = ShopEventKind.WagonHome, Player = player, Hero = -1, Item = -1, Count = 0 });
            }
        }

        // The nearest living hero outside the town that it still carries items for (skipped heroes left out).
        static Unit Nearest(MatchState s, int player, Wagon cart)
        {
            Unit best = null;
            long bestD = long.MaxValue;
            int bestSlot = -1;
            for (int i = 0; i < cart.For.Count; i++)
            {
                int slot = cart.For[i];
                if (slot < 0 || slot == bestSlot) continue;
                var u = HeroSystem.HeroUnit(s, Teams.At(s, player, slot));
                if (u == null) continue;
                long dist = Geo.DistSq(u.Pos, cart.Pos);
                if (dist < bestD) { best = u; bestD = dist; bestSlot = slot; }
            }
            cart.Target = bestSlot;
            return best;
        }

        // One tick's drive straight toward the point; true once within reach.
        static bool Drive(Wagon cart, Vec2i to, WagonRules r)
        {
            long dist = Gathering.Sqrt(Geo.DistSq(cart.Pos, to));
            if (dist <= r.reach) return true;
            long step = dist - r.reach;
            if (step > r.speed) step = r.speed;
            cart.Pos = new Vec2i(cart.Pos.X + (int)((to.X - cart.Pos.X) * step / dist), cart.Pos.Y + (int)((to.Y - cart.Pos.Y) * step / dist));
            return dist - step <= r.reach;
        }

        // Enemy units off cooldown with the wagon in range shoot it; true when it is destroyed.
        static bool Raided(MatchState s, GameDefs d, int player, Wagon cart)
        {
            for (int k = 0; k < s.Units.Count; k++)
            {
                var u = s.Units[k];
                if (u.Owner != 1 - player || u.Hp <= 0 || u.Cooldown > 0 || u.StunTicks > 0) continue;
                if (u.IsHero)
                {
                    var hs = Teams.Of(s, u);
                    if (hs == null || hs.Mode == HeroMode.Retreat || hs.Mode == HeroMode.Recall || hs.Mode == HeroMode.Heal) continue;
                }
                long range = UnitStats.Of(s, d, u).range;
                if (Geo.DistSq(u.Pos, cart.Pos) > range * range) continue;
                u.Cooldown = u.CooldownTicks;
                cart.Hp -= u.Damage > 0 ? u.Damage : 1;
                if (cart.Hp <= 0) return true;
            }
            return false;
        }

        // What the wagon still carries goes back on the shelf for the same heroes.
        static void Unload(MatchState s, ShopPlayer sp, Wagon cart)
        {
            for (int i = 0; i < cart.Items.Count; i++)
            {
                int slot = cart.For[i];
                if (slot < -1) slot = -2 - slot;
                ShopSystem.AddShelf(sp, cart.Items[i], slot, s.Tick);
            }
            cart.Items.Clear(); cart.For.Clear();
        }

        internal static void Checksum(WagonSide w, ref Match.Fnv h)
        {
            h.Add(w.Cooldown); h.Add(w.Sent); h.Add(w.Lost); h.Add(w.Delivered);
            var c = w.Cart;
            h.Add(c != null);
            if (c == null) return;
            h.Add(c.Id); h.Add(c.Pos.X); h.Add(c.Pos.Y); h.Add(c.Hp); h.Add(c.MaxHp); h.Add(c.Ticks); h.Add((int)c.Leg); h.Add(c.Target);
            h.Add(c.Items.Count);
            for (int i = 0; i < c.Items.Count; i++) { h.Add(c.Items[i]); h.Add(c.For[i]); }
        }
    }
}
