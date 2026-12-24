using System;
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
        /// <summary>Balance3: the lane it drives along (-1 not yet on one), the next waypoint of that lane in the owner's
        /// walking order it heads for, and whether it set out with hauler escorts.</summary>
        public int Lane = -1, Way;
        public bool Escorted;
        [SaveDef(DefList.Item)] public List<int> Items = new List<int>();
        public List<int> For = new List<int>();
    }

    /// <summary>A town's supply wagon: the one on the road (or null), the cooldown and the tallies.</summary>
    public sealed class WagonSide
    {
        public Wagon Cart;
        public int Cooldown, Sent, Lost, Delivered;
        /// <summary>Balance3: of those, sent and lost with hauler escorts on.</summary>
        public int SentEscorted, LostEscorted;
    }

    public enum WagonResult : byte { Ok, NoShop, Out, Cooldown, Nothing, CannotAfford }

    /// <summary>
    /// The supply wagon (loop-shop round). SendSupplyWagon pays shopLoop.wagon's cost and loads every shelved item for
    /// a living hero outside the town (whose purse covers it); the wagon leaves the hall, drives along the lane
    /// nearest the nearest of those heroes (balance3: on the road, not through buildings), hands each its items within
    /// reach, and drives home the same way after the last or after maxTicks. Enemy heroes near its road go for it.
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

        static WagonRules Rules(MatchState s, GameDefs d) { return Stream.On(s) ? d.houseRules.stream.carrier : d.shopLoop != null ? d.shopLoop.wagon : null; }

        /// <summary>Whether the wagon can be sent now.</summary>
        public static WagonResult Check(MatchState s, GameDefs d, int player)
        {
            var sp = ShopSystem.Of(s, player);
            var r = Rules(s, d);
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
            var r = Rules(s, d);
            var p = s.Players[player];
            p.Wood -= r.costWood * 1000;
            p.Gold -= r.costGold * 1000;
            var fort = FortSystem.Side(s, player);
            int hp = FactionSystem.WagonHp(s, d, player, r.hp); // factions round
            var cart = new Wagon { Id = s.NextEntityId++, Pos = Defence.HallCentre(s, d, player), Hp = hp, MaxHp = hp, Escorted = fort != null && fort.Escorts };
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
            if (cart.Escorted) sp.Wagon.SentEscorted++;
            s.Shop.Add(new ShopEvent { Tick = s.Tick, Kind = ShopEventKind.WagonSent, Player = player, Hero = -1, Item = -1, Count = cart.Items.Count });
        }

        /// <summary>The wagon's tick: raids on it, then a step of its drive and hand-overs.</summary>
        internal static void Step(MatchState s, GameDefs d, int player, ShopPlayer sp)
        {
            var side = sp.Wagon;
            if (side.Cooldown > 0) side.Cooldown--;
            var cart = side.Cart;
            var r = Rules(s, d);
            if (cart == null || r == null) return;
            if (Raided(s, d, player, cart))
            {
                if (!Stream.On(s)) Unload(s, sp, cart); // the core game: the load is lost with its carrier
                side.Cart = null;
                side.Lost++;
                if (cart.Escorted) side.LostEscorted++;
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
                    else if (DriveOut(s, d, player, cart, target.Pos, r))
                    {
                        int handed = 0, mask = 0;
                        var h = s.Heroes[target.HeroIndex];
                        EconSystem.WagonReached(s, d, target); // economy catch-up round: the wagon heals the hero it reaches
                        for (int i = 0; i < cart.Items.Count; i++)
                        {
                            if (cart.For[i] != h.Slot || (long)h.Purse < ShopSystem.Price(d, sp, cart.Items[i])) continue;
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
            if (DriveHome(s, d, player, cart, r))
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

        // Balance3: the wagon keeps to the roads. Out, it drives from the hall along the lane nearest its hero, waypoint
        // by waypoint, to the stretch beside the hero and only then straight to it; true once within reach. A hero now
        // nearer another lane turns it back along its lane to the town end first.
        static bool DriveOut(MatchState s, GameDefs d, int player, Wagon cart, Vec2i to, WagonRules r)
        {
            var lanes = s.Map.Lanes;
            if (lanes == null || lanes.Length == 0) return Drive(cart, to, r);
            int lane = NearestLane(s, player, to, out int seg);
            if (cart.Lane < 0) { cart.Lane = lane; cart.Way = 0; }
            if (lane != cart.Lane)
            {
                if (cart.Way <= 0) { cart.Lane = lane; cart.Way = 0; }
                else
                {
                    // Back toward the town along the old lane, then out along the new one.
                    if (Drive(cart, LanePoint(s, player, cart.Lane, cart.Way - 1), r, 0)) cart.Way--;
                    return false;
                }
            }
            if (cart.Way <= seg)
            {
                if (Drive(cart, LanePoint(s, player, cart.Lane, cart.Way), r, 0)) cart.Way++;
                return false;
            }
            return Drive(cart, to, r);
        }

        // Home: back to the last waypoint passed and along the lane to the town end, then to the hall.
        static bool DriveHome(MatchState s, GameDefs d, int player, Wagon cart, WagonRules r)
        {
            if (cart.Lane >= 0 && cart.Way > 0 && s.Map.Lanes != null && cart.Lane < s.Map.Lanes.Length)
            {
                if (Drive(cart, LanePoint(s, player, cart.Lane, cart.Way - 1), r, 0)) cart.Way--;
                return false;
            }
            return Drive(cart, Defence.HallCentre(s, d, player), r);
        }

        // The k-th waypoint of the lane in the player's walking order (player 1 walks it backwards).
        static Vec2i LanePoint(MatchState s, int player, int lane, int k)
        {
            var wp = s.Map.Lanes[lane].Waypoints;
            if (k < 0) k = 0;
            if (k >= wp.Length) k = wp.Length - 1;
            return Geo.TileCenter(Lanes.Backwards(s, lane, player) ? wp[wp.Length - 1 - k] : wp[k]);
        }

        // The lane whose polyline passes nearest the point (ties to the lower lane), and the index of its nearest
        // segment's start in the player's walking order.
        static int NearestLane(MatchState s, int player, Vec2i p, out int seg)
        {
            int best = 0; seg = 0;
            long bestD = long.MaxValue;
            var lanes = s.Map.Lanes;
            for (int lane = 0; lane < lanes.Length; lane++)
            {
                int n = lanes[lane].Waypoints.Length;
                for (int k = 0; k + 1 < n; k++)
                {
                    long dist = SegDistSq(LanePoint(s, player, lane, k), LanePoint(s, player, lane, k + 1), p);
                    if (dist < bestD) { bestD = dist; best = lane; seg = k; }
                }
                if (n == 1)
                {
                    long dist = Geo.DistSq(LanePoint(s, player, lane, 0), p);
                    if (dist < bestD) { bestD = dist; best = lane; seg = 0; }
                }
            }
            return best;
        }

        static long SegDistSq(Vec2i a, Vec2i b, Vec2i p)
        {
            long dx = b.X - a.X, dy = b.Y - a.Y, len2 = dx * dx + dy * dy;
            long dot = (long)(p.X - a.X) * dx + (long)(p.Y - a.Y) * dy;
            if (dot < 0 || len2 == 0) dot = 0;
            if (dot > len2) dot = len2;
            var near = len2 == 0 ? a : new Vec2i((int)(a.X + dx * dot / len2), (int)(a.Y + dy * dot / len2));
            return Geo.DistSq(near, p);
        }

        /// <summary>Balance3: the enemy's wagon on the road within range of the point for a hero of this owner, or null.</summary>
        public static Wagon EnemyCartNear(MatchState s, int owner, Vec2i p, long range)
        {
            if (owner < 0 || owner >= s.Players.Length) return null;
            for (int q = 0; q < s.Players.Length; q++)
            {
                if (!Sides.Hostile(s, q, owner)) continue;
                var w = Of(s, q);
                var c = w != null ? w.Cart : null;
                if (c != null && Geo.DistSq(c.Pos, p) <= range * range) return c;
            }
            return null;
        }

        // One tick's drive straight toward the point; true once within reach (a waypoint: within one step).
        static bool Drive(Wagon cart, Vec2i to, WagonRules r) { return Drive(cart, to, r, r.reach); }

        static bool Drive(Wagon cart, Vec2i to, WagonRules r, int reach)
        {
            long dist = Gathering.Sqrt(Geo.DistSq(cart.Pos, to));
            if (dist <= reach) return true;
            long step = dist - reach;
            if (step > r.speed) step = r.speed;
            cart.Pos = new Vec2i(cart.Pos.X + (int)((to.X - cart.Pos.X) * step / dist), cart.Pos.Y + (int)((to.Y - cart.Pos.Y) * step / dist));
            return dist - step <= reach;
        }

        // Enemy units off cooldown with the wagon in range shoot it; true when it is destroyed.
        static bool Raided(MatchState s, GameDefs d, int player, Wagon cart)
        {
            for (int k = 0; k < s.Units.Count; k++)
            {
                var u = s.Units[k];
                if (u.Owner == Camps.Neutral || !Sides.Hostile(s, u.Owner, player) || u.Hp <= 0 || u.Cooldown > 0 || u.StunTicks > 0) continue;
                if (u.IsHero)
                {
                    var hs = Teams.Of(s, u);
                    if (hs == null || hs.Mode == HeroMode.Retreat || hs.Mode == HeroMode.Recall || hs.Mode == HeroMode.Heal) continue;
                }
                long range = WeatherSystem.Aims(s, d, UnitStats.Of(s, d, u).range);
                if (Geo.DistSq(u.Pos, cart.Pos) > range * range) continue;
                u.Cooldown = u.CooldownTicks;
                int dmg = u.Damage > 0 ? u.Damage : 1;
                // Balance3: hauler escorts ride with the wagon: it takes part of the damage and the deputy shoots back.
                var r = Rules(s, d);
                if (cart.Escorted && r != null && r.escortPercent > 0)
                {
                    dmg = Math.Max(1, dmg * r.escortPercent / 100);
                    FortSystem.EscortHit(s, d, player, u, 0);
                }
                cart.Hp -= dmg;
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
            h.Add(w.Cooldown); h.Add(w.Sent); h.Add(w.Lost); h.Add(w.Delivered); h.Add(w.SentEscorted); h.Add(w.LostEscorted);
            var c = w.Cart;
            h.Add(c != null);
            if (c == null) return;
            h.Add(c.Id); h.Add(c.Pos.X); h.Add(c.Pos.Y); h.Add(c.Hp); h.Add(c.MaxHp); h.Add(c.Ticks); h.Add((int)c.Leg); h.Add(c.Target);
            h.Add(c.Lane); h.Add(c.Way); h.Add(c.Escorted);
            h.Add(c.Items.Count);
            for (int i = 0; i < c.Items.Count; i++) { h.Add(c.Items[i]); h.Add(c.For[i]); }
        }
    }
}
