using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>Puts a town's soldiers on the field, each on a free tile of its own.</summary>
    public static class Soldiers
    {
        /// <summary>Puts one soldier on the field with everything its town gives it; the percents are the board's.</summary>
        public static Unit Field(MatchState s, GameDefs d, int p, int slot, int defIndex, int lane, int star, TilePos tile, int hpPercent, int damagePercent, int speedPercent)
        {
            var def = d.units[defIndex];
            int starPercent = Fusion.StarPercent(d, star);
            int plainHp = Scale(Scale(Scale(def.hp, 100 + hpPercent), starPercent), d.rules.creepPercent);
            if (plainHp < 1) plainHp = 1;
            plainHp = SeatSystem.Guarded(s, p, plainHp); // the final battle's city
            int maxHp = Scale(plainHp, 100 + TownTech.ResearchPercent(s, d, p, "CreepHp", defIndex));
            if (maxHp < 1) maxHp = 1;
            int speed = 100 + speedPercent;
            int cooldown = (int)((long)def.cooldownTicks * 100 / (speed > 1 ? speed : 1));
            int plainDamage = Scale(Scale(Scale(def.damage, 100 + damagePercent + UnlockerDamagePercent(s, d, p, def.id)), starPercent), d.rules.creepPercent);
            if (plainDamage < 1) plainDamage = 1;
            plainDamage = SeatSystem.Guarded(s, p, plainDamage);
            int damage = Scale(plainDamage, 100 + TownTech.ResearchPercent(s, d, p, "CreepDamage", defIndex));
            if (damage < 1) damage = 1;
            var u = new Unit
            {
                Id = s.NextEntityId++,
                Owner = p,
                Def = defIndex,
                Slot = slot,
                Lane = lane,
                Pos = Geo.TileCenter(tile),
                Hp = maxHp,
                MaxHp = maxHp,
                Damage = damage,
                CooldownTicks = cooldown > 1 ? cooldown : 1,
                PlainMaxHp = plainHp,
                PlainDamage = plainDamage,
                Star = star,
            };
            FactionSystem.Spawned(s, d, u); // factions round
            RaceSystem.Spawned(s, d, u); // races round
            SupplyLine.Spawned(s, d, u); // peoples round: a supplied training building's fighters
            Lattice.Spawned(s, d, u); // Ancient Elves
            Bargains.Spawned(s, d, u); // peoples round, Hag Covens
            WeatherSystem.Spawned(s, u); // weather round
            StormAnswers.Spawned(s, u); // content wave: a struck Lightning Rod charged this lane's wave
            s.Units.Add(u);
            return u;
        }

        // value * percent / 100, with a negative percent treated as 0.
        static int Scale(int value, int percent)
        {
            return percent <= 0 ? 0 : (int)((long)value * percent / 100);
        }

        // The best UnitDamage synergy among the player's complete buildings that unlock this unit; one that needs
        // power counts only while powered, as it gives tokens only then.
        static int UnlockerDamagePercent(MatchState s, GameDefs d, int player, string unitId)
        {
            bool any = false;
            int best = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || !b.Complete) continue;
                var def = d.buildings[b.Def];
                if (string.IsNullOrEmpty(def.unlocksUnit) || def.unlocksUnit != unitId) continue;
                if (def.requiresPower && !b.Powered) continue;
                int percent = Modifiers.Percent(s, d, b, Stat.UnitDamage);
                if (!any || percent > best) { best = percent; any = true; }
            }
            return best;
        }

        // The walkable tile nearest the ideal one that no unit of this wave has taken and from which the player's
        // flow field reaches its current target (a pocket the town's own buildings seal off is skipped); on a map with
        // lanes that field is the slot lane's (see LaneRoutes). Ties go to the first in row-major order within the
        // smallest square ring. Rings widen until no farther ring can be
        // nearer; in the core game the far town looks the other way round. False when no tile qualifies.
        internal static bool FreeTileNear(MatchState s, GameDefs d, int player, int lane, TilePos ideal, List<TilePos> claimed, out TilePos best)
        {
            var map = s.Map;
            var field = LaneRoutes.Field(s, d, player, lane, s.Players[player].TargetId);
            int maxRing = map.Width > map.Height ? map.Width : map.Height, turn = Stream.Turn(s, d, player);
            bool found = false;
            best = ideal;
            long bestDist = long.MaxValue;
            for (int r = 0; r <= maxRing; r++)
            {
                if (found && (long)r * r > bestDist) break;
                for (int ey = -r; ey <= r; ey++)
                    for (int ex = -r; ex <= r; ex++)
                    {
                        if ((ex < 0 ? -ex : ex) != r && (ey < 0 ? -ey : ey) != r) continue; // only the ring
                        int x = ideal.X + ex * turn, y = ideal.Y + ey * turn;
                        if (!Placement.Walkable(s, x, y) || Claimed(claimed, x, y)) continue;
                        if (field != null && field.Cost(new TilePos(x, y)) == FlowField.Unreachable) continue;
                        long dist = (long)ex * ex + (long)ey * ey;
                        if (dist < bestDist) { bestDist = dist; best = new TilePos(x, y); found = true; }
                    }
            }
            return found;
        }

        static bool Claimed(List<TilePos> claimed, int x, int y)
        {
            for (int i = 0; i < claimed.Count; i++)
                if (claimed[i].X == x && claimed[i].Y == y) return true;
            return false;
        }
    }
}
