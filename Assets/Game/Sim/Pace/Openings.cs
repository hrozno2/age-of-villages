using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>Buys one lot of food for gold, for a town founded on a mine.</summary>
    public sealed class BuyFood : Command { }

    /// <summary>
    /// The first of the four founding buildings a town finishes gives it a gift for the whole match, even if the
    /// building is lost later. The other three can still be built, without a gift.
    /// </summary>
    public static class Openings
    {
        public static OpeningDef Of(MatchState s, GameDefs d, int player)
        {
            var side = PaceSystem.Side(s, player);
            return side == null || side.Founding < 0 ? null : d.pace.openings.list[side.Founding];
        }

        internal static void Step(MatchState s, GameDefs d, int player, PaceSide side)
        {
            if (side.FoodWait > 0) side.FoodWait--;
            if (side.Founding >= 0) return;
            var list = d.pace.openings.list;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || !b.Complete || b.Hp <= 0) continue;
                for (int k = 0; k < list.Count; k++)
                {
                    if (d.buildings[b.Def].id != list[k].building) continue;
                    side.Founding = k;
                    side.FoundedAt = s.Tick;
                    if (list[k].heroStake > 0) foreach (var h in s.Heroes) if (h.Owner == player) h.Purse += list[k].heroStake * 1000;
                    s.Pace.Add(s.Tick, PaceEventKind.Founding, player, k);
                    return;
                }
            }
        }

        public static int GrowthPercent(MatchState s, GameDefs d, int player) { var o = Of(s, d, player); return o == null ? 0 : o.growthPercent; }

        public static int CostPercent(MatchState s, GameDefs d, int player) { var o = Of(s, d, player); return o == null ? 0 : o.costPercent; }

        /// <summary>1 on the ticks the builder works twice: workPercent of every hundred, spread evenly.</summary>
        internal static int ExtraWork(MatchState s, GameDefs d, int player)
        {
            var o = Of(s, d, player);
            return o == null || o.workPercent <= 0 ? 0 : s.Tick % 10 * 10 < o.workPercent ? 1 : 0;
        }

        public static bool CanBuyFood(MatchState s, GameDefs d, int player)
        {
            var o = Of(s, d, player);
            return o != null && o.buysFood && s.Pace.Sides[player].FoodWait == 0 && s.Players[player].Gold >= d.pace.openings.foodGold * 1000;
        }

        internal static void Buy(MatchState s, GameDefs d, int player)
        {
            if (!CanBuyFood(s, d, player)) return;
            var r = d.pace.openings;
            s.Players[player].Gold -= r.foodGold * 1000;
            s.Players[player].Food += r.foodLot * 1000;
            s.Pace.Sides[player].FoodWait = r.foodWaitTicks;
            s.Pace.Sides[player].FoodBought++;
            s.Pace.Add(s.Tick, PaceEventKind.FoodBought, player, r.foodLot);
        }
    }

    /// <summary>The Sheriff's posse: riders who clear the monster camps on their side of the map, one after another.</summary>
    public static class Posse
    {
        const int RetryTicks = 50, HomeTiles = 4;

        public static bool Rides(MatchState s, Unit u)
        {
            var side = u.IsHero || u.Slot >= 0 ? null : PaceSystem.Side(s, u.Owner);
            return side != null && side.Posse.Count > 0 && side.Posse.Contains(u.Id);
        }

        internal static void Step(MatchState s, GameDefs d, int player, PaceSide side)
        {
            var o = Openings.Of(s, d, player);
            if (o == null || !o.posse) return;
            var r = d.pace.openings;
            bool had = side.Posse.Count > 0;
            for (int i = side.Posse.Count - 1; i >= 0; i--) if (Find(s, side.Posse[i]) == null) side.Posse.RemoveAt(i);
            if (side.Posse.Count == 0)
            {
                if (had) { side.PosseWait = r.posseBackTicks; side.PosseCamp = -1; }
                if (side.PosseWait > 0) { side.PosseWait--; return; }
                side.PosseCamp = Camp(s, d, player);
                if (side.PosseCamp < 0) { side.PosseWait = RetryTicks; return; }
                RideOut(s, d, player, side);
                return;
            }
            if (side.PosseCamp >= 0 && s.Lane.Camps[side.PosseCamp].Up) return;
            if (s.Tick % 10 != 0) return;
            side.PosseCamp = Camp(s, d, player);
            if (side.PosseCamp >= 0) return;
            // Nothing to hunt: home, and off duty once back. The next ride starts fresh.
            var hall = Defence.HallCentre(s, d, player);
            long near = (long)HomeTiles * Geo.Tile;
            foreach (int id in side.Posse) if (Geo.DistSq(Find(s, id).Pos, hall) > near * near) return;
            foreach (int id in side.Posse) s.Units.Remove(Find(s, id));
            side.Posse.Clear();
            side.PosseWait = RetryTicks;
        }

        // The camp with monsters in it nearest the hall, on this side of the map; never a boss's.
        static int Camp(MatchState s, GameDefs d, int player)
        {
            var camps = s.Lane == null ? null : s.Lane.Camps;
            if (camps == null) return -1;
            var own = Defence.HallCentre(s, d, player);
            var other = Defence.HallCentre(s, d, Sides.Rival(s, player));
            int best = -1;
            long bestDist = 0;
            for (int c = 0; c < camps.Length; c++)
            {
                if (!camps[c].Up || d.lane.campKinds[camps[c].Kind].boss) continue;
                var at = Geo.TileCenter(camps[c].Pos);
                long dist = Geo.DistSq(own, at);
                if (dist > Geo.DistSq(other, at) || (best >= 0 && dist >= bestDist)) continue;
                best = c; bestDist = dist;
            }
            return best;
        }

        static void RideOut(MatchState s, GameDefs d, int player, PaceSide side)
        {
            var r = d.pace.openings;
            var ud = r.posseUnit;
            int looks = DefIndex.Unit(d, r.posseLooks), hp = ud.hp * (100 + r.posseHpPercentPerAct * (side.Act - 1)) / 100, damage = ud.damage * (100 + r.posseHpPercentPerAct * (side.Act - 1)) / 100;
            var at = Geo.TileCenter(HeroSystem.SpawnTile(s, d, player));
            for (int k = 0; k < r.posseCount; k++)
            {
                var u = new Unit
                {
                    Id = s.NextEntityId++, Owner = player, Def = looks, Slot = -1, Pos = at, Hp = hp, MaxHp = hp, Damage = damage,
                    CooldownTicks = Math.Max(1, ud.cooldownTicks), PlainMaxHp = hp, PlainDamage = damage,
                };
                s.Units.Add(u);
                side.Posse.Add(u.Id);
            }
        }

        /// <summary>The riders' way: to their camp, or home. False for any other unit.</summary>
        internal static bool Road(MatchState s, GameDefs d, Unit u, out FlowField field)
        {
            field = null;
            if (!Rides(s, u)) return false;
            int camp = s.Pace.Sides[u.Owner].PosseCamp;
            field = FlowField.GetHaulPoint(s, d, u.Owner, camp >= 0 ? s.Lane.Camps[camp].Pos : HeroSystem.SpawnTile(s, d, u.Owner));
            return true;
        }

        /// <summary>A camp's last monster fell. True when a posse stood by: its town is paid.</summary>
        internal static bool CampFell(MatchState s, GameDefs d, Vec2i at)
        {
            if (!PaceSystem.On(s)) return false;
            long r = (long)d.lane.campRewardRadius * Geo.Tile;
            for (int p = 0; p < s.Pace.Sides.Length; p++)
                foreach (int id in s.Pace.Sides[p].Posse)
                {
                    var u = Find(s, id);
                    if (u == null || u.Hp <= 0 || Geo.DistSq(u.Pos, at) > r * r) continue;
                    Pay(s, d, p);
                    return true;
                }
            return false;
        }

        /// <summary>A hero's side cleared a camp: a Sheriff's town is paid for those too.</summary>
        internal static void Pay(MatchState s, GameDefs d, int player)
        {
            var o = Openings.Of(s, d, player);
            if (o == null || !o.posse) return;
            var r = d.pace.openings;
            s.Players[player].Food += r.campFood * 1000;
            s.Players[player].Gold += r.campGold * 1000;
            s.Pace.Sides[player].CampsPaid++;
            s.Pace.Add(s.Tick, PaceEventKind.CampPaid, player, r.campFood, -1, r.campGold);
        }

        internal static Unit Find(MatchState s, int id)
        {
            for (int i = 0; i < s.Units.Count; i++) if (s.Units[i].Id == id) return s.Units[i];
            return null;
        }
    }
}
