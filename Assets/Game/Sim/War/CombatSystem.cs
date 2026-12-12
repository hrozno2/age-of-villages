namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Fighting, in two phases so list order never decides who shoots first. First every living unit picks its target
    /// (written to TargetEntityId, which steers MovementSystem next tick) and, when in range and off cooldown, queues
    /// its damage; every complete watchtower off cooldown queues a shot at the nearest enemy unit. Then all queued
    /// damage is applied at once (a shielded lane structure, see <see cref="LaneShield"/>, takes only
    /// rules.shieldedDamagePercent of it), and the dead are removed: units, and every building but a town hall, which stays
    /// at Hp &lt;= 0 for VictorySystem; a fallen lane tower pays the other town rules.towerBountyGold. CombatSystem never moves a unit. Builders are never targeted.
    /// </summary>
    public static class CombatSystem
    {
        public static void Step(MatchState s, GameDefs d)
        {
            var scratch = Scratch(s);
            int hallDef = DefIndex.Building(d, Placement.TownHallId);
            for (int i = 0; i < s.Units.Count; i++) UnitTurn(s, d, i, hallDef, scratch);
            for (int i = 0; i < s.Buildings.Count; i++) TowerTurn(s, d, i, scratch);

            for (int i = 0; i < s.Units.Count; i++) s.Units[i].Hp -= scratch.UnitDamage[i];
            // Shielding is read from the standing buildings before any of this tick's damage lands.
            for (int i = 0; i < s.Buildings.Count; i++)
                scratch.Shielded[i] = scratch.BuildingDamage[i] > 0 && LaneShield.Shielded(s, d, s.Buildings[i]);
            for (int i = 0; i < s.Buildings.Count; i++)
                s.Buildings[i].Hp -= scratch.Shielded[i] ? LaneShield.ShieldedDamage(d, scratch.BuildingDamage[i]) : scratch.BuildingDamage[i];

            RemoveDeadUnits(s);
            RemoveDeadBuildings(s, d, hallDef);
        }

        // Damage queued this tick, by index into s.Units and s.Buildings, which do not change until it is applied.
        internal sealed class CombatScratch
        {
            public int[] UnitDamage = new int[0], BuildingDamage = new int[0];
            public bool[] Shielded = new bool[0];
        }

        // Grows the buffers only when the lists outgrow them, and zeroes the part in use.
        static CombatScratch Scratch(MatchState s)
        {
            if (s.Combat == null) s.Combat = new CombatScratch();
            var c = s.Combat;
            if (c.UnitDamage.Length < s.Units.Count) c.UnitDamage = new int[s.Units.Count * 2];
            if (c.BuildingDamage.Length < s.Buildings.Count) c.BuildingDamage = new int[s.Buildings.Count * 2];
            if (c.Shielded.Length < s.Buildings.Count) c.Shielded = new bool[s.Buildings.Count * 2];
            System.Array.Clear(c.UnitDamage, 0, s.Units.Count);
            System.Array.Clear(c.BuildingDamage, 0, s.Buildings.Count);
            return c;
        }

        // Picks the target and queues an attack. Priority: an enemy unit within range + aggroExtraRange (for a
        // defender: in its build zone, or in range); else the Blocker in the unit's way; else the nearest enemy
        // watchtower within that distance (a defender: within range); else the enemy town hall within it. A unit, watchtower or hall counts only if it is in range already or a straight chase can reach
        // it, so nothing behind a wall is chosen and the unit breaks through its Blocker instead.
        static void UnitTurn(MatchState s, GameDefs d, int index, int hallDef, CombatScratch scratch)
        {
            var u = s.Units[index];
            if (u.Hp <= 0) return;
            if (u.Cooldown > 0) u.Cooldown--;
            var def = d.units[u.Def];
            long reach = (long)def.range + d.rules.aggroExtraRange;
            // A defender takes on any enemy in its build zone and, beyond it, only what it can hit where it stands.
            bool defending = s.Players[u.Owner].TargetId == Targets.Home(s);

            int targetUnit = PickUnit(s, d, u, def, reach, defending);
            int targetBuilding = targetUnit >= 0 ? -1 : PickBuilding(s, d, u, def, defending ? def.range : reach, hallDef);
            if (targetUnit < 0 && targetBuilding < 0) { u.TargetEntityId = 0; return; }

            Vec2i aim;
            if (targetUnit >= 0) { aim = s.Units[targetUnit].Pos; u.TargetEntityId = s.Units[targetUnit].Id; }
            else { var b = s.Buildings[targetBuilding]; aim = MovementSystem.NearestPoint(d, b, u.Pos); u.TargetEntityId = b.Id; }

            if (u.Cooldown > 0 || Geo.DistSq(u.Pos, aim) > (long)def.range * def.range) return;
            u.Cooldown = u.CooldownTicks;
            if (targetUnit >= 0) scratch.UnitDamage[targetUnit] += u.Damage;
            else scratch.BuildingDamage[targetBuilding] += u.Damage;
            if (def.splashRadius > 0) Splash(s, u.Owner, aim, def.splashRadius, targetUnit, u.Damage, scratch);
        }

        // Index of the enemy unit to attack, or -1. Nearest: the closest. BackLine: the one with the longest def range,
        // then the closest. Ties go to the lowest id. A defender's candidates are the enemies inside its own build zone
        // at any distance and those already in range, instead of those within reach.
        static int PickUnit(MatchState s, GameDefs d, Unit u, UnitDef def, long reach, bool defending)
        {
            bool backLine = def.targeting == "BackLine";
            long reachSq = reach * reach, rangeSq = (long)def.range * def.range;
            int best = -1, bestRange = 0;
            long bestDist = 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var e = s.Units[i];
                if (e.Owner == u.Owner || e.Hp <= 0) continue;
                long dist = Geo.DistSq(u.Pos, e.Pos);
                if (defending ? dist > rangeSq && !Defence.InZone(s, d, u.Owner, e.Pos) : dist > reachSq) continue;
                int range = backLine ? d.units[e.Def].range : 0;
                if (best >= 0)
                {
                    var b = s.Units[best];
                    bool better = range != bestRange ? range > bestRange
                        : dist != bestDist ? dist < bestDist
                        : e.Id < b.Id;
                    if (!better) continue;
                }
                if (dist > rangeSq && !MovementSystem.ClearApproach(s, u.Pos, e.Pos, def.range, 0)) continue;
                best = i; bestRange = range; bestDist = dist;
            }
            return best;
        }

        // Index of the building to attack, or -1: a standing Blocker, else the nearest reachable enemy watchtower
        // (complete or not) within reach, else the enemy town hall if reachable and within reach.
        static int PickBuilding(MatchState s, GameDefs d, Unit u, UnitDef def, long reach, int hallDef)
        {
            if (u.Blocker != 0)
                for (int i = 0; i < s.Buildings.Count; i++)
                    if (s.Buildings[i].Id == u.Blocker && s.Buildings[i].Hp > 0) return i;

            long reachSq = reach * reach, rangeSq = (long)def.range * def.range;
            int tower = -1, hall = -1;
            long towerDist = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner == u.Owner || b.Hp <= 0) continue;
                bool isTower = d.buildings[b.Def].towerDamage > 0, isHall = b.Def == hallDef;
                if (!isTower && !isHall) continue;
                var aim = MovementSystem.NearestPoint(d, b, u.Pos);
                long dist = Geo.DistSq(u.Pos, aim);
                if (dist > reachSq) continue;
                if (isTower && tower >= 0 && (dist > towerDist || (dist == towerDist && b.Id > s.Buildings[tower].Id))) continue;
                if (!isTower && hall >= 0) continue;
                if (dist > rangeSq && !MovementSystem.ClearApproach(s, u.Pos, aim, def.range, b.Id)) continue;
                if (isTower) { tower = i; towerDist = dist; }
                else hall = i;
            }
            return tower >= 0 ? tower : hall;
        }

        // A complete watchtower off cooldown shoots the nearest enemy unit within towerRange of its footprint (ties to
        // the lowest id) for towerDamage scaled by its TowerDamage modifiers; powered, it also hits the enemy units
        // within rules.poweredTowerSplashRadius of the target.
        static void TowerTurn(MatchState s, GameDefs d, int index, CombatScratch scratch)
        {
            var b = s.Buildings[index];
            var def = d.buildings[b.Def];
            if (def.towerDamage <= 0 || !b.Complete || b.Hp <= 0) return;
            if (b.Cooldown > 0) b.Cooldown--;
            if (b.Cooldown > 0) return;

            long rangeSq = (long)def.towerRange * def.towerRange;
            int target = -1;
            long bestDist = 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var e = s.Units[i];
                if (e.Owner == b.Owner || e.Hp <= 0) continue;
                long dist = Geo.DistSq(MovementSystem.NearestPoint(d, b, e.Pos), e.Pos);
                if (dist > rangeSq) continue;
                if (target >= 0 && (dist > bestDist || (dist == bestDist && e.Id > s.Units[target].Id))) continue;
                target = i; bestDist = dist;
            }
            if (target < 0) return;

            int percent = 100 + Modifiers.Percent(s, d, b, Stat.TowerDamage);
            int damage = percent <= 0 ? 0 : (int)((long)def.towerDamage * percent / 100);
            b.Cooldown = def.towerCooldownTicks;
            scratch.UnitDamage[target] += damage;
            if (b.Powered) Splash(s, b.Owner, s.Units[target].Pos, d.rules.poweredTowerSplashRadius, target, damage, scratch);
        }

        // Queues damage on every living enemy unit of `attacker` within radius of the point, except the primary target.
        // Never buildings, never the attacker's own side.
        static void Splash(MatchState s, int attacker, Vec2i at, int radius, int except, int damage, CombatScratch scratch)
        {
            long radiusSq = (long)radius * radius;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var e = s.Units[i];
                if (i == except || e.Owner == attacker || e.Hp <= 0) continue;
                if (Geo.DistSq(e.Pos, at) <= radiusSq) scratch.UnitDamage[i] += damage;
            }
        }

        // Units at 0 Hp or below leave the field, keeping the others in list order, and free their board slot
        // so the next wave refills it.
        static void RemoveDeadUnits(MatchState s)
        {
            int kept = 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp > 0) { s.Units[kept++] = u; continue; }
                if (u.Owner < 0 || u.Owner >= s.Players.Length) continue;
                var slots = s.Players[u.Owner].SlotUnitId;
                if (u.Slot >= 0 && u.Slot < slots.Length && slots[u.Slot] == u.Id) slots[u.Slot] = 0;
            }
            s.Units.RemoveRange(kept, s.Units.Count - kept);
        }

        // Buildings at 0 Hp or below, except town halls, free their tiles and leave the list (in order), and any build
        // order for them is dropped. A lane tower (laneTier above 0) that falls pays the other player's town
        // rules.towerBountyGold. Housing, power and board tokens follow from the systems that recompute them.
        static void RemoveDeadBuildings(MatchState s, GameDefs d, int hallDef)
        {
            int kept = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Hp > 0 || b.Def == hallDef) { s.Buildings[kept++] = b; continue; }
                s.Occupancy.Clear(b, d.buildings[b.Def]);
                if (d.buildings[b.Def].laneTier > 0 && (b.Owner == 0 || b.Owner == 1))
                    s.Players[1 - b.Owner].Gold += d.rules.towerBountyGold * 1000;
                for (int k = 0; k < s.Builders.Length; k++)
                {
                    var queue = s.Builders[k].Queue;
                    for (int q = queue.Count - 1; q >= 0; q--)
                        if (queue[q].BuildingId == b.Id) queue.RemoveAt(q);
                }
            }
            s.Buildings.RemoveRange(kept, s.Buildings.Count - kept);
        }
    }
}
