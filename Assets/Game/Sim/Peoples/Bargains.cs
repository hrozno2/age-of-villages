using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Hag Covens: the Bargain. While a hag town's Ledger House stands, its ledger lies open at bargains.offers
    /// Bargains drawn by the match's own generator: each a strong boon with a price, both for the rest of the match.
    /// The town may sign bargains.maxBargains of them, one at a time, and none can be undone, not even by losing the
    /// house. Black water turns a ford, a pond or the ground by the Ledger House into a bog that slows the enemy and
    /// hides the town's units from towers; Called In drags the richest badly hurt enemy hero to the hall's doorstep.
    /// Ints only; nothing here runs, or adds to the checksum, in a match without the race.
    /// </summary>
    public static class Bargains
    {
        const int PageEvery = 10, BleedEvery = 10;

        enum Effect { WavePercent, FighterHp, FighterDamage, FighterCost, FallenGold, Tower, Hauler }

        public static bool Plays(MatchState s, int player)
        {
            var b = s.Bargains;
            return player >= 0 && player < b.Plays.Length && b.Plays[player];
        }

        public static bool Any(MatchState s) { return s.Bargains.Plays.Length > 0; }

        /// <summary>The Ledger House's index in the building defs, or -1.</summary>
        public static int LedgerDef(MatchState s, GameDefs d)
        {
            var b = s.Bargains;
            if (b.LedgerDef == -2) b.LedgerDef = d.bargains != null && d.bargains.ledger != null ? DefIndex.Building(d, d.bargains.ledger.id) : -1;
            return b.LedgerDef;
        }

        internal static void Init(MatchState s, GameDefs d)
        {
            var b = s.Bargains = new BargainState();
            var r = d.bargains;
            if (r == null || r.ledger == null || string.IsNullOrEmpty(r.race)) return;
            if (DefIndex.Building(d, r.ledger.id) < 0) d.buildings.Add(r.ledger);
            // The town plan counted the buildings before the house joined them: a save and a new match must agree on the tally's length.
            if (s.Plan != null && s.Plan.Owned != null && s.Plan.Owned.Length > 0 && s.Plan.Owned.Length != d.buildings.Count) s.Plan.Owned = new int[d.buildings.Count];
            int n = s.Players.Length;
            bool any = false;
            var plays = new bool[n];
            for (int p = 0; p < n; p++)
            {
                var race = RaceSystem.Def(s, d, p);
                plays[p] = race != null && race.id == r.race;
                any |= plays[p];
            }
            if (!any) return;
            b.Plays = plays;
            b.Offer = new int[n * r.offers];
            for (int i = 0; i < b.Offer.Length; i++) b.Offer[i] = -1;
            b.PageTicks = new int[n]; b.SignWait = new int[n]; b.WaterWait = new int[n]; b.CallWait = new int[n];
            b.Extra = new int[n]; b.BeastId = new int[n]; b.BeastWait = new int[n]; b.Called = new int[n];
        }

        // ---------------- What the view and the bot read ----------------

        /// <summary>The player's complete, standing Ledger House, or null.</summary>
        public static Building Ledger(MatchState s, GameDefs d, int player)
        {
            int def = LedgerDef(s, d);
            if (def < 0) return null;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Def == def && b.Owner == player && b.Complete && b.Hp > 0) return b;
            }
            return null;
        }

        /// <summary>Whether the player has a Ledger House standing or on the way.</summary>
        public static bool HasLedger(MatchState s, GameDefs d, int player)
        {
            int def = LedgerDef(s, d);
            for (int i = 0; i < s.Buildings.Count; i++) if (s.Buildings[i].Def == def && s.Buildings[i].Owner == player && s.Buildings[i].Hp > 0) return true;
            return false;
        }

        public static int SignedCount(MatchState s, int player)
        {
            int n = 0;
            var list = s.Bargains.Signed;
            for (int i = 0; i < list.Count; i++) if (list[i].Owner == player) n++;
            return n;
        }

        public static bool IsSigned(MatchState s, int player, int bargain)
        {
            var list = s.Bargains.Signed;
            for (int i = 0; i < list.Count; i++) if (list[i].Owner == player && list[i].Bargain == bargain) return true;
            return false;
        }

        /// <summary>The Bargain on the page's place k (an index into bargains.list), or -1.</summary>
        public static int Offered(MatchState s, GameDefs d, int player, int k)
        {
            if (!Plays(s, player) || k < 0 || k >= d.bargains.offers) return -1;
            return s.Bargains.Offer[player * d.bargains.offers + k];
        }

        public static int SignTicksLeft(MatchState s, int player) { return Plays(s, player) ? s.Bargains.SignWait[player] : 0; }
        public static int PageTicksLeft(MatchState s, int player) { return Plays(s, player) ? s.Bargains.PageTicks[player] : 0; }
        public static int WaterTicksLeft(MatchState s, int player) { return Plays(s, player) ? s.Bargains.WaterWait[player] : 0; }
        public static int CallTicksLeft(MatchState s, int player) { return Plays(s, player) ? s.Bargains.CallWait[player] : 0; }

        /// <summary>Whether the unit is a hag town's beast.</summary>
        public static bool IsBeast(MatchState s, Unit u)
        {
            return u.Owner >= 0 && u.Owner < s.Bargains.BeastId.Length && u.Id != 0 && s.Bargains.BeastId[u.Owner] == u.Id;
        }

        // ---------------- Step ----------------

        internal static void Step(MatchState s, GameDefs d)
        {
            var b = s.Bargains;
            if (b.Plays.Length == 0) return;
            for (int p = 0; p < b.Plays.Length; p++)
            {
                if (!b.Plays[p]) continue;
                if (b.SignWait[p] > 0) b.SignWait[p]--;
                if (b.WaterWait[p] > 0) b.WaterWait[p]--;
                if (b.CallWait[p] > 0) b.CallWait[p]--;
                if (b.BeastWait[p] > 0) b.BeastWait[p]--;
                if (b.BeastId[p] != 0 && Alive(s, b.BeastId[p]) == null) { b.BeastId[p] = 0; b.BeastWait[p] = Math.Max(0, d.bargains.beastReturnTicks); }
                if (s.Tick % PageEvery == 0) Page(s, d, p);
            }
            for (int i = b.Pools.Count - 1; i >= 0; i--) if (--b.Pools[i].TicksLeft <= 0) { b.Pools.RemoveAt(i); b.PoolsDrawn = -1; }
        }

        static Unit Alive(MatchState s, int id)
        {
            for (int i = 0; i < s.Units.Count; i++) if (s.Units[i].Id == id) return s.Units[i].Hp > 0 ? s.Units[i] : null;
            return null;
        }

        // Opens the ledger at a fresh page when it is due, and turns a page left lying too long.
        static void Page(MatchState s, GameDefs d, int p)
        {
            var b = s.Bargains;
            var r = d.bargains;
            if (b.SignWait[p] > 0 || SignedCount(s, p) >= r.maxBargains || Ledger(s, d, p) == null) return;
            int first = p * r.offers;
            if (b.Offer[first] >= 0 && (b.PageTicks[p] -= PageEvery) > 0) return;
            b.PageTicks[p] = r.pageTicks;
            int left = 0;
            for (int i = 0; i < r.list.Count; i++) if (!IsSigned(s, p, i)) left++;
            for (int k = 0; k < r.offers; k++) b.Offer[first + k] = -1;
            for (int k = 0; k < r.offers && left > 0; k++, left--)
            {
                // The pick-th Bargain not signed and not yet on this page.
                int pick = s.Rng.Next(left);
                for (int i = 0; i < r.list.Count; i++)
                {
                    if (IsSigned(s, p, i) || OnPage(b, first, k, i) || pick-- > 0) continue;
                    b.Offer[first + k] = i;
                    break;
                }
            }
        }

        static bool OnPage(BargainState b, int first, int count, int bargain)
        {
            for (int k = 0; k < count; k++) if (b.Offer[first + k] == bargain) return true;
            return false;
        }

        // ---------------- Signing ----------------

        /// <summary>Whether the player may sign this Bargain now: a hag town with its Ledger House standing, the
        /// Bargain on the open page, fewer than bargains.maxBargains signed, and a hero of the team named for one that needs it.</summary>
        public static BargainResult CheckSign(MatchState s, GameDefs d, int player, int bargain, int hero)
        {
            if (!Plays(s, player)) return BargainResult.NotYours;
            var r = d.bargains;
            if (SignedCount(s, player) >= r.maxBargains) return BargainResult.AllSigned;
            if (Ledger(s, d, player) == null) return BargainResult.NoLedger;
            if (s.Bargains.SignWait[player] > 0) return BargainResult.Cooling;
            if (bargain < 0 || bargain >= r.list.Count || !OnPage(s.Bargains, player * r.offers, r.offers, bargain)) return BargainResult.NotOffered;
            if (r.list[bargain].needsHero && (hero < 0 || Teams.At(s, player, hero) == null)) return BargainResult.NeedsHero;
            return BargainResult.Ok;
        }

        static void ApplySign(MatchState s, GameDefs d, int player, int bargain, int hero)
        {
            if (CheckSign(s, d, player, bargain, hero) != BargainResult.Ok) return;
            var r = d.bargains;
            var b = s.Bargains;
            var def = r.list[bargain];
            b.Signed.Add(new SignedBargain { Owner = player, Bargain = bargain, Hero = def.needsHero ? hero : -1, Tick = s.Tick });
            for (int k = 0; k < r.offers; k++) b.Offer[player * r.offers + k] = -1;
            b.PageTicks[player] = 0;
            b.SignWait[player] = Math.Max(0, r.signWaitTicks);
            s.Players[player].Gold += def.goldNow * 1000;
        }

        // ---------------- What the signed Bargains do ----------------

        static int Of(BargainDef b, Effect e)
        {
            switch (e)
            {
                case Effect.WavePercent: return b.wavePercent;
                case Effect.FighterHp: return b.fighterHpPercent;
                case Effect.FighterDamage: return b.fighterDamagePercent;
                case Effect.FighterCost: return b.fighterCostPercent;
                case Effect.FallenGold: return b.fallenGold;
                case Effect.Tower: return b.towerDamagePercent;
                default: return b.haulerSpeedPercent;
            }
        }

        static int Sum(MatchState s, GameDefs d, int player, Effect e)
        {
            int total = 0;
            var list = s.Bargains.Signed;
            for (int i = 0; i < list.Count; i++) if (list[i].Owner == player) total += Of(d.bargains.list[list[i].Bargain], e);
            return total;
        }

        static bool Binds(SignedBargain g, HeroState h) { return g.Owner == h.Owner && (g.Hero < 0 || g.Hero == h.Slot); }

        static int Scale(int value, int percent)
        {
            if (percent == 0) return value;
            return percent <= -100 ? 0 : (int)((long)value * (100 + percent) / 100);
        }

        /// <summary>A blow's damage with the hero's Bargains in it.</summary>
        public static int Damage(MatchState s, GameDefs d, Unit u, int damage)
        {
            var list = s.Bargains.Signed;
            if (list.Count == 0 || !u.IsHero) return damage;
            var h = Teams.Of(s, u);
            int pct = 0;
            for (int i = 0; i < list.Count; i++) if (Binds(list[i], h)) pct += d.bargains.list[list[i].Bargain].heroDamagePercent;
            return Scale(damage, pct);
        }

        /// <summary>Once a second, what a bleeding hero in a fight pays; never its last point of health.</summary>
        public static void Bleed(MatchState s, GameDefs d, int[] hurt)
        {
            var list = s.Bargains.Signed;
            if (list.Count == 0 || s.Tick % BleedEvery != 0) return;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (!u.IsHero || u.Hp <= 0 || u.TargetEntityId == 0) continue;
                var h = Teams.Of(s, u);
                int pct = 0;
                for (int k = 0; k < list.Count; k++) if (Binds(list[k], h)) pct += d.bargains.list[list[k].Bargain].heroBleedPercent;
                if (pct > 0) hurt[i] += Math.Max(0, Math.Min((int)((long)u.MaxHp * pct / 100), u.Hp - hurt[i] - 1));
            }
        }

        public static int Xp(MatchState s, GameDefs d, HeroState h, int xp)
        {
            var list = s.Bargains.Signed;
            if (list.Count == 0) return xp;
            int pct = 0;
            for (int i = 0; i < list.Count; i++) if (Binds(list[i], h)) pct += d.bargains.list[list[i].Bargain].heroXpPercent;
            return Scale(xp, pct);
        }

        /// <summary>A hero has just died: its wait with its Bargains in it.</summary>
        public static void HeroDown(MatchState s, GameDefs d, HeroState h)
        {
            var list = s.Bargains.Signed;
            if (list.Count == 0) return;
            int pct = 0;
            for (int i = 0; i < list.Count; i++) if (Binds(list[i], h)) pct += d.bargains.list[list[i].Bargain].heroRespawnPercent;
            h.RespawnTicks = Math.Max(1, Scale(h.RespawnTicks, pct));
        }

        public static int TowerShot(MatchState s, GameDefs d, Building b, int damage)
        {
            return s.Bargains.Signed.Count == 0 ? damage : Scale(damage, Sum(s, d, b.Owner, Effect.Tower));
        }

        public static int FighterCost(MatchState s, GameDefs d, int player, int cost)
        {
            return s.Bargains.Signed.Count == 0 ? cost : Scale(cost, Sum(s, d, player, Effect.FighterCost));
        }

        public static int HaulerSpeed(MatchState s, GameDefs d, int owner, int speed)
        {
            return s.Bargains.Signed.Count == 0 ? speed : Math.Max(1, Scale(speed, Sum(s, d, owner, Effect.Hauler)));
        }

        /// <summary>A wave fighter about to join the field: its health and damage with the town's Bargains in them, and
        /// the free fighters a longer wave brings, a step behind it.</summary>
        public static void Spawned(MatchState s, GameDefs d, Unit u)
        {
            var b = s.Bargains;
            if (b.Signed.Count == 0 || !Plays(s, u.Owner)) return;
            int hp = Sum(s, d, u.Owner, Effect.FighterHp), dmg = Sum(s, d, u.Owner, Effect.FighterDamage);
            u.PlainMaxHp = Math.Max(1, Scale(u.PlainMaxHp, hp));
            u.MaxHp = Math.Max(1, Scale(u.MaxHp, hp));
            u.Hp = u.MaxHp;
            u.PlainDamage = Math.Max(1, Scale(u.PlainDamage, dmg));
            u.Damage = Math.Max(1, Scale(u.Damage, dmg));
            b.Extra[u.Owner] += Math.Max(0, Sum(s, d, u.Owner, Effect.WavePercent));
            while (b.Extra[u.Owner] >= 100)
            {
                b.Extra[u.Owner] -= 100;
                var at = new Vec2i(u.Pos.X + 400, u.Pos.Y + 400);
                if (!Placement.Walkable(s, at.X / Geo.Tile, at.Y / Geo.Tile)) at = u.Pos;
                s.Units.Add(new Unit
                {
                    Id = s.NextEntityId++, Owner = u.Owner, Def = u.Def, Slot = -1, Lane = u.Lane, Pos = at,
                    Hp = u.MaxHp, MaxHp = u.MaxHp, Damage = u.Damage, CooldownTicks = u.CooldownTicks,
                    PlainMaxHp = u.PlainMaxHp, PlainDamage = u.PlainDamage, Star = u.Star,
                });
            }
        }

        /// <summary>A unit has died: a wave fighter of a hag town pays its debt, the race's gold and its Bargains'.</summary>
        public static void UnitDied(MatchState s, GameDefs d, Unit dead)
        {
            if (dead.IsHero || dead.Slot < 0 || !Plays(s, dead.Owner)) return;
            int gold = RaceSystem.Def(s, d, dead.Owner).fallenGold + Sum(s, d, dead.Owner, Effect.FallenGold);
            if (gold > 0) s.Players[dead.Owner].Gold += gold * 1000;
        }

        /// <summary>The town's wave is due. True when a beast sets out instead, and the wave stays home.</summary>
        public static bool BeastInstead(MatchState s, GameDefs d, int player)
        {
            var b = s.Bargains;
            if (b.Signed.Count == 0 || !Plays(s, player) || b.BeastId[player] != 0 || b.BeastWait[player] > 0) return false;
            bool due = false;
            for (int i = 0; i < b.Signed.Count; i++) due |= b.Signed[i].Owner == player && d.bargains.list[b.Signed[i].Bargain].beast;
            if (!due) return false;
            int def = DefIndex.Unit(d, d.bargains.beastUnit);
            if (def < 0) return false;
            int lane = Math.Max(0, Camps.PushLane(s, d, player));
            if (!WaveSystem.FreeTileNear(s, d, player, lane, WaveSystem.SpawnTile(s, d, player, 0), NoTiles, out var tile)) return false;
            var ud = d.units[def];
            int hp = Math.Max(1, d.bargains.beastHp), dmg = Math.Max(1, d.bargains.beastDamage);
            var u = new Unit
            {
                Id = s.NextEntityId++, Owner = player, Def = def, Slot = -1, Lane = lane, Pos = Geo.TileCenter(tile),
                Hp = hp, MaxHp = hp, Damage = dmg, CooldownTicks = Math.Max(1, ud.cooldownTicks), PlainMaxHp = hp, PlainDamage = dmg,
            };
            s.Units.Add(u);
            b.BeastId[player] = u.Id;
            return true;
        }

        static readonly List<TilePos> NoTiles = new List<TilePos>();

        // ---------------- Black water ----------------

        /// <summary>Whether the player may turn the water round the tile black: ready, the gold in stock, water or a
        /// ford within bargains.blackWaterShoreTiles (or its own Ledger House within blackWaterLedgerTiles), and one of
        /// its units (or that house) near enough.</summary>
        public static BargainResult CheckWater(MatchState s, GameDefs d, int player, TilePos at)
        {
            if (!Plays(s, player)) return BargainResult.NotYours;
            var r = d.bargains;
            if (s.Bargains.WaterWait[player] > 0) return BargainResult.Cooling;
            if (!s.Map.InBounds(at.X, at.Y)) return BargainResult.OutOfMap;
            if (s.Players[player].Gold < r.blackWaterCostGold * 1000) return BargainResult.CannotAfford;
            var house = Ledger(s, d, player);
            if (house != null && Math.Abs(house.Origin.X - at.X) <= r.blackWaterLedgerTiles && Math.Abs(house.Origin.Y - at.Y) <= r.blackWaterLedgerTiles) return BargainResult.Ok;
            if (!ByWater(s, at, r.blackWaterShoreTiles)) return BargainResult.NoWater;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Owner == player && u.Hp > 0 && Math.Abs(u.Pos.X / Geo.Tile - at.X) <= r.blackWaterReachTiles && Math.Abs(u.Pos.Y / Geo.Tile - at.Y) <= r.blackWaterReachTiles) return BargainResult.Ok;
            }
            return BargainResult.TooFar;
        }

        static bool ByWater(MatchState s, TilePos at, int within)
        {
            for (int y = at.Y - within; y <= at.Y + within; y++)
                for (int x = at.X - within; x <= at.X + within; x++)
                {
                    if (!s.Map.InBounds(x, y)) continue;
                    var t = s.Map.At(x, y);
                    if (t == Terrain.Water || t == Terrain.Ford) return true;
                }
            return false;
        }

        static void ApplyWater(MatchState s, GameDefs d, int player, TilePos at)
        {
            if (CheckWater(s, d, player, at) != BargainResult.Ok) return;
            var r = d.bargains;
            s.Players[player].Gold -= r.blackWaterCostGold * 1000;
            s.Bargains.WaterWait[player] = r.blackWaterCooldownTicks;
            s.Bargains.Pools.Add(new BlackPool { Owner = player, At = at, TicksLeft = r.blackWaterTicks });
            s.Bargains.PoolsDrawn = -1;
        }

        // The owner of the black water under the tile, or -1.
        static int PoolOwner(MatchState s, GameDefs d, int tile)
        {
            var b = s.Bargains;
            if (b.PoolsDrawn != b.Pools.Count || b.PoolAt == null)
            {
                int len = s.Map.Tiles.Length, w = s.Map.Width, rad = d.bargains.blackWaterRadius;
                if (b.PoolAt == null || b.PoolAt.Length != len) b.PoolAt = new byte[len];
                else Array.Clear(b.PoolAt, 0, len);
                for (int i = 0; i < b.Pools.Count; i++)
                {
                    var c = b.Pools[i];
                    for (int y = c.At.Y - rad; y <= c.At.Y + rad; y++)
                        for (int x = c.At.X - rad; x <= c.At.X + rad; x++)
                            if (s.Map.InBounds(x, y) && Galleries.InDisc(x - c.At.X, y - c.At.Y, rad)) b.PoolAt[y * w + x] = (byte)(c.Owner + 1);
                }
                b.PoolsDrawn = b.Pools.Count;
            }
            return b.PoolAt[tile] - 1;
        }

        /// <summary>The percent of its speed a unit keeps on the tile (100 but in an enemy's black water).</summary>
        internal static int SpeedPercent(MatchState s, GameDefs d, Unit u, int tile)
        {
            if (s.Bargains.Pools.Count == 0) return 100;
            int owner = PoolOwner(s, d, tile);
            return owner >= 0 && Sides.Hostile(s, owner, u.Owner) ? d.bargains.blackWaterSpeedPercent : 100;
        }

        /// <summary>Whether the unit stands in its own side's black water, where no tower sees it.</summary>
        public static bool Hidden(MatchState s, GameDefs d, Unit u)
        {
            if (s.Bargains.Pools.Count == 0) return false;
            int x = u.Pos.X / Geo.Tile, y = u.Pos.Y / Geo.Tile;
            return s.Map.InBounds(x, y) && PoolOwner(s, d, y * s.Map.Width + x) == u.Owner;
        }

        // ---------------- Called In ----------------

        /// <summary>The hero Called In would drag: of the living enemy heroes under bargains.calledInHpPercent health and
        /// outside their own town, the one with the fullest purse (first in hero order on ties); null for none.</summary>
        public static HeroState Debtor(MatchState s, GameDefs d, int player)
        {
            HeroState best = null;
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                if (!Sides.Hostile(s, h.Owner, player) || (best != null && h.Purse <= best.Purse)) continue;
                var u = HeroSystem.HeroUnit(s, h);
                if (u == null || (long)u.Hp * 100 >= (long)u.MaxHp * d.bargains.calledInHpPercent) continue;
                if (Placement.InZone(s, d, h.Owner, new TilePos(u.Pos.X / Geo.Tile, u.Pos.Y / Geo.Tile))) continue;
                best = h;
            }
            return best;
        }

        public static BargainResult CheckCall(MatchState s, GameDefs d, int player)
        {
            if (!Plays(s, player)) return BargainResult.NotYours;
            if (s.Bargains.CallWait[player] > 0) return BargainResult.Cooling;
            if (s.Players[player].Gold < d.bargains.calledInCostGold * 1000) return BargainResult.CannotAfford;
            return Debtor(s, d, player) == null ? BargainResult.NoTarget : BargainResult.Ok;
        }

        static void ApplyCall(MatchState s, GameDefs d, int player)
        {
            if (CheckCall(s, d, player) != BargainResult.Ok) return;
            var h = Debtor(s, d, player);
            var u = HeroSystem.HeroUnit(s, h);
            if (!WaveSystem.FreeTileNear(s, d, player, Math.Max(0, h.Lane), WaveSystem.SpawnTile(s, d, player, 0), NoTiles, out var tile)) return;
            var r = d.bargains;
            s.Players[player].Gold -= r.calledInCostGold * 1000;
            s.Bargains.CallWait[player] = r.calledInCooldownTicks;
            s.Bargains.Called[player]++;
            u.Pos = Geo.TileCenter(tile);
            u.TargetEntityId = 0;
            u.Blocker = 0;
            u.StunTicks = Math.Max(u.StunTicks, r.calledInStunTicks);
        }

        // ---------------- Shared hooks ----------------

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            switch (c)
            {
                case SignBargain g: ApplySign(s, d, c.Player, g.Bargain, g.Hero); return true;
                case BlackWater w: ApplyWater(s, d, c.Player, w.At); return true;
                case CallIn _: ApplyCall(s, d, c.Player); return true;
            }
            return false;
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var b = s.Bargains;
            if (b.Plays.Length == 0) return;
            h.Add(b.Plays.Length);
            for (int p = 0; p < b.Plays.Length; p++)
            {
                h.Add(b.Plays[p]); h.Add(b.PageTicks[p]); h.Add(b.SignWait[p]); h.Add(b.WaterWait[p]); h.Add(b.CallWait[p]);
                h.Add(b.Extra[p]); h.Add(b.BeastId[p]); h.Add(b.BeastWait[p]); h.Add(b.Called[p]);
            }
            h.Add(b.Offer.Length);
            for (int i = 0; i < b.Offer.Length; i++) h.Add(b.Offer[i]);
            h.Add(b.Signed.Count);
            for (int i = 0; i < b.Signed.Count; i++) { var g = b.Signed[i]; h.Add(g.Owner); h.Add(g.Bargain); h.Add(g.Hero); h.Add(g.Tick); }
            h.Add(b.Pools.Count);
            for (int i = 0; i < b.Pools.Count; i++) { var w = b.Pools[i]; h.Add(w.Owner); h.Add(w.At.X); h.Add(w.At.Y); h.Add(w.TicksLeft); }
        }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = d.bargains;
            if (r == null) return;
            if (string.IsNullOrEmpty(r.race) || RaceSystem.Index(d, r.race) < 0) errors.Add("bargains.race '" + r.race + "' is not a race");
            if (string.IsNullOrEmpty(r.name) || string.IsNullOrEmpty(r.cardText) || string.IsNullOrEmpty(r.blackWaterName) || string.IsNullOrEmpty(r.calledInName)) errors.Add("bargains needs a name, a cardText and a name for each ability");
            if (r.ledger == null || string.IsNullOrEmpty(r.ledger.id)) { errors.Add("bargains.ledger is missing"); return; }
            if (r.ledger.width < 1 || r.ledger.height < 1 || r.ledger.hp < 1 || r.ledger.buildTicks < 1 || r.ledger.costWood < 0 || r.ledger.costGold < 0)
                errors.Add("bargains.ledger needs a size, health and build ticks, and no negative cost");
            if (d.buildings != null)
                for (int i = 0; i < d.buildings.Count; i++)
                    if (d.buildings[i] != null && d.buildings[i].id == r.ledger.id && !ReferenceEquals(d.buildings[i], r.ledger)) errors.Add("bargains.ledger id '" + r.ledger.id + "' is already a building");
            if (r.maxBargains < 1 || r.offers < 1 || r.offers > 4 || r.signWaitTicks < 0 || r.pageTicks < PageEvery) errors.Add("bargains: at least 1 to sign, 1 to 4 offers, pages of at least " + PageEvery + " ticks");
            if (r.list == null || r.list.Count < r.maxBargains - 1 + r.offers) { errors.Add("bargains.list is too short for a full page every time"); return; }
            bool beast = false;
            for (int i = 0; i < r.list.Count; i++)
            {
                var b = r.list[i];
                string at = "bargains.list[" + i + "]";
                if (b == null || string.IsNullOrEmpty(b.id)) { errors.Add(at + " has no id"); continue; }
                for (int k = 0; k < i; k++) if (r.list[k] != null && r.list[k].id == b.id) errors.Add(at + " repeats the id '" + b.id + "'");
                if (string.IsNullOrEmpty(b.name) || string.IsNullOrEmpty(b.boon) || string.IsNullOrEmpty(b.price)) errors.Add(at + " needs a name, a boon and a price");
                if (b.heroDamagePercent < -90 || b.heroXpPercent < -90 || b.heroRespawnPercent < -90 || b.fighterHpPercent < -90 || b.fighterDamagePercent < -90 || b.fighterCostPercent < -90
                    || b.towerDamagePercent < -90 || b.haulerSpeedPercent < -90) errors.Add(at + " takes more than 90 percent of something");
                if (b.wavePercent < 0 || b.wavePercent > 100 || b.heroBleedPercent < 0 || b.heroBleedPercent > 20 || b.goldNow < 0 || b.botRank < 0) errors.Add(at + ": wave 0..100, bleed 0..20, gold and bot rank not negative");
                beast |= b.beast;
            }
            if (beast && (DefIndex.Unit(d, r.beastUnit) < 0 || r.beastHp < 1 || r.beastDamage < 1 || r.beastReturnTicks < 0)) errors.Add("bargains beast needs a unit, health and damage");
            if (r.blackWaterRadius < 1 || r.blackWaterRadius > 6 || r.blackWaterTicks < 1 || r.blackWaterCooldownTicks < 1 || r.blackWaterCostGold < 0 || r.blackWaterSpeedPercent < 1 || r.blackWaterSpeedPercent > 100
                || r.blackWaterShoreTiles < 0 || r.blackWaterLedgerTiles < 0 || r.blackWaterReachTiles < 1) errors.Add("bargains black water: radius 1..6, ticks, cooldown and reach at least 1, speed percent 1..100, no negative cost");
            if (r.calledInHpPercent < 1 || r.calledInHpPercent > 100 || r.calledInCostGold < 0 || r.calledInCooldownTicks < 1 || r.calledInStunTicks < 0) errors.Add("bargains called in: health percent 1..100, cooldown at least 1, no negative cost");
            if (r.botLedgerFromTicks < 0 || r.botReserveGold < 0 || r.botPoolUnits < 1) errors.Add("bargains bot numbers must not be negative (botPoolUnits at least 1)");
        }
    }
}
