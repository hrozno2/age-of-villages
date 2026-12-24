using System;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// What a round's winner gets (see <see cref="ObjectiveDef"/>'s reward fields), every amount scaled by the round's
    /// reward percent. All of it helps the heroes and the push; none of it can end the match by itself: the relic's
    /// shot leaves a tower at machineFloorPercent of its hp at least and never touches the hall while a tower stands.
    /// </summary>
    internal static class ObjectiveRewards
    {
        internal static void Give(MatchState s, GameDefs d, ObjectiveDef o, int w, int percent, Vec2i at)
        {
            int ticks = o.rewardTicks;
            if (o.creepPercent > 0) ObjectiveSystem.AddEffect(s, ObjectiveEffectKind.CreepBoost, w, ticks, ObjectiveSystem.Scale(o.creepPercent, percent));
            if (o.thirstPercent > 0) ObjectiveSystem.AddEffect(s, ObjectiveEffectKind.Thirst, 1 - w, ticks, Math.Min(60, ObjectiveSystem.Scale(o.thirstPercent, percent)));
            if (o.towerBlindPercent > 0) ObjectiveSystem.AddEffect(s, ObjectiveEffectKind.TowerBlind, 1 - w, ticks, Math.Min(80, ObjectiveSystem.Scale(o.towerBlindPercent, percent)));
            if (o.heroDamagePercent > 0) ObjectiveSystem.AddEffect(s, ObjectiveEffectKind.HeroDamage, w, ticks, ObjectiveSystem.Scale(o.heroDamagePercent, percent));
            var town = s.Players[w];
            town.Gold += ObjectiveSystem.Scale(o.gold, percent) * 1000;
            town.Food += ObjectiveSystem.Scale(o.food, percent) * 1000;
            if (o.purse > 0 || o.xp > 0) PayHeroes(s, d, w, at, o.rewardRadius, ObjectiveSystem.Scale(o.purse, percent), ObjectiveSystem.Scale(o.xp, percent));
            if (o.machineDamagePercent > 0) Machine(s, d, o, w, percent);
            if (!string.IsNullOrEmpty(o.spawnUnit) && o.spawnCount > 0) Spawn(s, d, o, w, at);
        }

        /// <summary>Gold to the purse and xp of each living hero of the side (within radius of the spot; 0: all of them).</summary>
        internal static void PayHeroes(MatchState s, GameDefs d, int side, Vec2i at, int radius, int purse, int xp)
        {
            long r = (long)radius * radius;
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                if (h.Owner != side) continue;
                var u = ObjectiveSystem.HeroAt(s, i);
                if (u == null || (radius > 0 && Geo.DistSq(u.Pos, at) > r)) continue;
                h.Purse += purse * 1000;
                HeroRewards.AddXp(s, d, h, xp);
            }
        }

        // The old machine fires at the loser's weakest front tower (the lowest-tier tower of a lane, least hp first, ties
        // to the lowest lane); with no tower standing it fires at the hall, which keeps three times the floor.
        static void Machine(MatchState s, GameDefs d, ObjectiveDef o, int w, int percent)
        {
            Building target = null;
            int lanes = Lanes.Count(s.Map);
            for (int lane = 0; lane < lanes; lane++)
            {
                var b = Lanes.NextEnemyStructure(s, d, w, lane);
                if (b == null || d.buildings[b.Def].laneTier >= 3 || d.buildings[b.Def].laneTier <= 0) continue;
                if (target == null || b.Hp < target.Hp) target = b;
            }
            int floorPercent = Math.Max(1, o.machineFloorPercent);
            if (target == null)
            {
                target = Lanes.NextEnemyStructure(s, d, w, 0);
                floorPercent = Math.Min(90, floorPercent * 3);
            }
            if (target == null) return;
            int max = d.buildings[target.Def].hp;
            int hit = (int)((long)max * Math.Min(90, ObjectiveSystem.Scale(o.machineDamagePercent, percent)) / 100);
            int floor = Math.Max(1, (int)((long)max * floorPercent / 100));
            int dealt = Math.Max(0, Math.Min(hit, target.Hp - floor));
            target.Hp -= dealt;
            ObjectiveSystem.Emit(s, ObjectiveEventKind.Reward, w, dealt, MovementSystem.NearestPoint(d, target, Defence.HallCentre(s, d, w)), target.Id);
        }

        // The hired gun (to the killer's lane) or the stampede (to the lane the side pushes best): strong units of the
        // side that walk their lane and leave after spawnTicks.
        static void Spawn(MatchState s, GameDefs d, ObjectiveDef o, int w, Vec2i at)
        {
            int lane = -1;
            var z = s.Objective.Zones.Count > 0 ? s.Objective.Zones[0] : null;
            if (z != null && z.LastHit >= 0 && s.Heroes[z.LastHit].Owner == w) lane = s.Heroes[z.LastHit].Lane;
            if (lane < 0) lane = Camps.PushLane(s, d, w);
            if (lane < 0) lane = 0;
            int n = SpawnUnits(s, d, w, lane, at, o.spawnUnit, o.spawnCount, o.spawnHpPercent, o.spawnDamagePercent, o.spawnTicks);
            if (n > 0) ObjectiveSystem.Emit(s, ObjectiveEventKind.Reward, w, n, at, lane);
        }

        /// <summary>Troops that leave again after these ticks; returns how many came.</summary>
        internal static int SpawnUnits(MatchState s, GameDefs d, int side, int lane, Vec2i at, string unit, int count, int hpPercent, int damagePercent, int ticks)
        {
            int made = BattleMissions.Spawn(s, d, side, lane, at, unit, count, hpPercent, damagePercent);
            for (int i = s.Units.Count - made; i < s.Units.Count; i++) s.Objective.Spawned.Add(new ObjectiveSpawn { UnitId = s.Units[i].Id, Ticks = Math.Max(1, ticks) });
            return made;
        }
    }
}
