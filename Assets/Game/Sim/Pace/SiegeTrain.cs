using System;

namespace AgeOfVillages.Sim
{
    /// <summary>Sends the siege train down a lane.</summary>
    public sealed class SendSiegeTrain : Command
    {
        public int Lane;
    }

    public enum TrainResult : byte { Ok, NotHere, NeedsTier, Waiting, OnTheWay, BadLane, CannotAfford, PursesShort }

    /// <summary>
    /// One big engine that rolls down a lane and breaks buildings. Both sides are told before it leaves. It never
    /// shoots at soldiers: its own side rides with it, behind its armour, and the other has to stop it.
    /// </summary>
    public static class SiegeTrain
    {
        public static bool Is(MatchState s, Unit u)
        {
            var side = u.IsHero || u.Slot >= 0 ? null : PaceSystem.Side(s, u.Owner);
            return side != null && side.TrainId == u.Id;
        }

        /// <summary>The side's engine on the field, or null.</summary>
        public static Unit Engine(MatchState s, int player)
        {
            var side = PaceSystem.Side(s, player);
            return side == null || side.TrainId == 0 ? null : Posse.Find(s, side.TrainId);
        }

        public static TrainResult Check(MatchState s, GameDefs d, int player, int lane)
        {
            var side = PaceSystem.Side(s, player);
            if (side == null) return TrainResult.NotHere;
            var r = d.pace.siegeTrain;
            if (TownTech.HallTier(s, player) < r.tier) return TrainResult.NeedsTier;
            if (side.TrainWarn > 0 || side.TrainId != 0) return TrainResult.OnTheWay;
            if (side.TrainWait > 0) return TrainResult.Waiting;
            if (lane < 0 || lane >= s.Map.Lanes.Length) return TrainResult.BadLane;
            var p = s.Players[player];
            if (p.Wood < r.costWood * 1000L || p.Gold < r.costGold * 1000L) return TrainResult.CannotAfford;
            return SparePurses.Total(s, d, player) < r.purseGold * 1000L ? TrainResult.PursesShort : TrainResult.Ok;
        }

        internal static void Send(MatchState s, GameDefs d, int player, int lane)
        {
            if (Check(s, d, player, lane) != TrainResult.Ok) return;
            var r = d.pace.siegeTrain;
            s.Players[player].Wood -= r.costWood * 1000;
            s.Players[player].Gold -= r.costGold * 1000;
            SparePurses.Take(s, d, player, r.purseGold * 1000L);
            s.Pace.Sides[player].TrainWait = r.waitTicks;
            Call(s, d, player, lane);
        }

        static void Call(MatchState s, GameDefs d, int player, int lane)
        {
            var side = s.Pace.Sides[player];
            side.TrainWarn = d.pace.siegeTrain.warnTicks;
            side.TrainLane = lane;
            s.Pace.Add(s.Tick, PaceEventKind.TrainCalled, player, lane);
        }

        internal static void Step(MatchState s, GameDefs d, int player, PaceSide side)
        {
            var r = d.pace.siegeTrain;
            if (side.TrainWait > 0) side.TrainWait--;
            if (side.TrainId != 0)
            {
                var u = Posse.Find(s, side.TrainId);
                if (u == null)
                {
                    side.TrainId = 0;
                    int rival = Sides.Rival(s, player);
                    s.Players[rival].Gold += r.stopGold * 1000;
                    s.Pace.Add(s.Tick, PaceEventKind.TrainStopped, player, side.TrainLane, -1, r.stopGold);
                }
                else if (s.Tick % 10 == 0) Masterworks.Aura(s, u, r.guardRadius, 0, r.guardPercent, 0);
            }
            var mark = TownLandmarks.Of(s, d, player);
            if (mark != null && mark.trainTicks > 0)
            {
                if (side.FreeTrainIn > 0) side.FreeTrainIn--;
                else if (side.TrainId == 0 && side.TrainWarn == 0)
                {
                    side.FreeTrainIn = mark.trainTicks;
                    Call(s, d, player, Math.Max(0, Camps.PushLane(s, d, player)));
                }
            }
            if (side.TrainWarn == 0 || --side.TrainWarn > 0) return;
            var e = new Unit
            {
                Id = s.NextEntityId++, Owner = player, Def = DefIndex.Unit(d, r.looks), Slot = -1, Lane = side.TrainLane,
                Pos = Geo.TileCenter(HeroSystem.SpawnTile(s, d, player)), Hp = r.unit.hp, MaxHp = r.unit.hp, Damage = r.unit.damage,
                CooldownTicks = Math.Max(1, r.unit.cooldownTicks), PlainMaxHp = r.unit.hp, PlainDamage = r.unit.damage,
            };
            s.Units.Add(e);
            side.TrainId = e.Id;
            side.Trains++;
            s.Pace.Add(s.Tick, PaceEventKind.TrainOut, player, side.TrainLane);
        }

        /// <summary>How many creeps a unit counts for when heroes look where they are needed.</summary>
        internal static int Weight(MatchState s, GameDefs d, Unit u) { return Is(s, u) ? d.pace.siegeTrain.weight : 1; }
    }
}
