using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Every waveIntervalTicks each town fields its board: one unit per active slot whose unit is dead or absent,
    /// paid for in food and gold. A standing army: a slot never has more than one living unit.
    /// </summary>
    public static class WaveSystem
    {
        public static void Step(MatchState s, GameDefs d)
        {
            for (int p = 0; p < s.Players.Length; p++)
            {
                if (SeatSystem.IsOut(s, p)) continue;
                Board.AutoEnlist(s, d, p);
                Board.Refresh(s, d, p);
                var player = s.Players[p];
                player.WaveCountdown--;
                if (player.WaveCountdown > 0) continue;
                player.WaveCountdown = d.rules.waveIntervalTicks;
                if (!Bargains.BeastInstead(s, d, p)) SpawnWave(s, d, p);
            }
        }

        /// <summary>
        /// The tile a slot's unit is meant to appear on, before any building in the way is accounted for. The back
        /// row stands just outside the hall's edge (or corner) that faces the map centre, each row in front of it one
        /// tile further out, so the front row is nearest the enemy; columns run sideways along that edge. A town with
        /// several roads of its own (the final battle's city) faces each slot's road instead of the map centre.
        /// </summary>
        public static TilePos SpawnTile(MatchState s, GameDefs d, int player, int slot)
        {
            var origin = s.Map.TownHalls[player];
            var hall = d.buildings[DefIndex.Building(d, Placement.TownHallId)];

            // Hall centre to map centre, in half-tiles so odd sizes stay exact.
            long dx = s.Map.Width - (origin.X * 2L + hall.width);
            long dy = s.Map.Height - (origin.Y * 2L + hall.height);
            bool hub = LaneRoutes.Active(s) && SeatSystem.Active(s) && Lanes.OfSeat(s, player) > 1; // the final battle's city, with a road on every side
            if (hub)
            {
                var gate = LaneStart(s.Map, Lanes.OfSlot(s, d, player, slot), origin, hall);
                dx = gate.X * 2L + 1 - (origin.X * 2L + hall.width);
                dy = gate.Y * 2L + 1 - (origin.Y * 2L + hall.height);
            }
            int fx = Facing(dx, dy), fy = Facing(dy, dx);
            if (fx == 0 && fy == 0) fy = 1; // a hall at the exact centre faces +Y

            int ax = fx > 0 ? origin.X + hall.width : fx < 0 ? origin.X - 1 : origin.X + hall.width / 2;
            int ay = fy > 0 ? origin.Y + hall.height : fy < 0 ? origin.Y - 1 : origin.Y + hall.height / 2;
            int sx = -fy, sy = fx; // sideways: the facing turned a quarter
            // On a map with lanes, columns run from the first lane's side of the hall to the last lane's, so each
            // creep starts on its own lane's side; maps without lanes keep the quarter turn as it is.
            if (!hub && LaneRoutes.Active(s) && s.Map.Lanes.Length > 1)
            {
                var first = LaneStart(s.Map, 0, origin, hall);
                var last = LaneStart(s.Map, s.Map.Lanes.Length - 1, origin, hall);
                if ((long)sx * (last.X - first.X) + (long)sy * (last.Y - first.Y) < 0) { sx = -sx; sy = -sy; }
            }

            int depth = d.rules.boardRows - 1 - Board.Row(d, slot);
            int offset = Board.Col(d, slot) - d.rules.boardCols / 2;
            return new TilePos(ax + fx * depth + sx * offset, ay + fy * depth + sy * offset);
        }

        // The end of a lane's waypoint line nearer this hall's centre (compared in half-tiles); the first on a tie.
        static TilePos LaneStart(MapDef map, int lane, TilePos origin, BuildingDef hall)
        {
            var w = map.Lanes[lane].Waypoints;
            long cx = origin.X * 2L + hall.width, cy = origin.Y * 2L + hall.height;
            TilePos a = w[0], b = w[w.Length - 1];
            long ax = a.X * 2L + 1 - cx, ay = a.Y * 2L + 1 - cy, bx = b.X * 2L + 1 - cx, by = b.Y * 2L + 1 - cy;
            return ax * ax + ay * ay <= bx * bx + by * by ? a : b;
        }

        // -1, 0 or 1 along one axis; 0 when this axis is less than half the other, so facings snap to 8 directions.
        static int Facing(long along, long across)
        {
            long a = along < 0 ? -along : along, b = across < 0 ? -across : across;
            if (along == 0 || a * 2 < b) return 0;
            return along > 0 ? 1 : -1;
        }

        static void SpawnWave(MatchState s, GameDefs d, int p)
        {
            var player = s.Players[p];
            // Board traits are read once: the active set does not change during the wave.
            int hpPercent = Board.TraitPercent(s, d, p, "Hp") + CampaignMatchHook.WavePercent(s, p); // campaign-sim
            int damagePercent = Board.TraitPercent(s, d, p, "Damage") + CampaignMatchHook.WavePercent(s, p); // campaign-sim
            int firstId = s.NextEntityId; // campaign-sim
            int speedPercent = Board.TraitPercent(s, d, p, "AttackSpeed");
            var claimed = new List<TilePos>();

            for (int slot = 0; slot < player.BoardSlots.Length; slot++)
            {
                if (!player.SlotActive[slot] || IsAlive(s, player.SlotUnitId[slot])) continue;
                int defIndex = player.BoardSlots[slot];
                var def = d.units[defIndex];
                int lane = Lanes.OfSlot(s, d, p, slot);
                int star = Board.Star(s, p, slot);
                int costFood = FactionSystem.UnitCost(s, d, p, defIndex, def.costFood * 1000 * Board.Weight(d, star)); // factions round
                int costGold = FactionSystem.UnitCost(s, d, p, defIndex, def.costGold * 1000 * Board.Weight(d, star));
                costFood = Bargains.FighterCost(s, d, p, costFood); costGold = Bargains.FighterCost(s, d, p, costGold); // peoples round, Hag Covens
                if (player.Food < costFood || player.Gold < costGold) continue;
                // A slot with nowhere to stand that leads to the target waits, unpaid, for a later wave.
                if (!Soldiers.FreeTileNear(s, d, p, lane, SpawnTile(s, d, p, slot), claimed, out var tile)) continue;
                player.Food -= costFood;
                player.Gold -= costGold;
                claimed.Add(tile);

                var u = Soldiers.Field(s, d, p, slot, defIndex, lane, star, tile, hpPercent, damagePercent, speedPercent);
                player.SlotUnitId[slot] = u.Id;
            }
            StormAnswers.AfterWave(s, p); // content wave
            CampaignMatchHook.AfterWave(s, p, s.NextEntityId != firstId); // campaign-sim
        }

        static bool IsAlive(MatchState s, int unitId)
        {
            if (unitId == 0) return false;
            for (int i = 0; i < s.Units.Count; i++)
                if (s.Units[i].Id == unitId) return s.Units[i].Hp > 0;
            return false;
        }
    }
}
