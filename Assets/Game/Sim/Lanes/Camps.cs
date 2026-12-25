using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>One neutral camp on the map (a small or large camp, or the Thunderbird). In the checksum.</summary>
    public sealed class Camp
    {
        /// <summary>Index into lane.campKinds.</summary>
        [SaveDef(DefList.CampKind)] public int Kind;
        public TilePos Pos;
        /// <summary>True while its monsters stand; false while it waits RespawnTicks to come back.</summary>
        public bool Up;
        public int RespawnTicks;
        /// <summary>Entity id of its first monster; the others follow on (ids are handed out in a row).</summary>
        public int FirstId;
    }

    /// <summary>A kind of neutral camp, from lane.campKinds.</summary>
    [Serializable]
    public class CampKind
    {
        public string id;
        /// <summary>Id of the monster in lane.campUnits, and how many stand in the camp.</summary>
        public string unit;
        public int count;
        /// <summary>Paid to every hero of the clearing side within campRewardRadius tiles: xp, and purse in gold.</summary>
        public int xp, purse;
        /// <summary>Ticks from the start to the first spawn, and from a clear to the next.</summary>
        public int firstSpawnTicks, respawnTicks;
        /// <summary>The boss: killing it gives the side lane.bossBuffTicks of buff.</summary>
        public bool boss;
    }

    /// <summary>
    /// Neutral camps and the Thunderbird on maps with lanes (stream A). Their monsters are units of a third owner,
    /// <see cref="Neutral"/>, which no player is: nothing of a player's targets them (towers and creeps never; a hero only
    /// in Jungle mode), they never touch buildings, and they never count for victory or Sundown. A camp is angry while
    /// any of its monsters is hurt: its monsters then attack the nearest player unit within lane.campLeash of the camp's
    /// centre; with no player unit left there they walk home and heal in full. A camp's Slot is its index in
    /// LaneState.Camps. The side of the hero nearest the last monster to fall clears the camp: its heroes near by get the
    /// kind's xp and purse, and for the boss the whole side's heroes and creeps get the Thunderbird's buff.
    /// </summary>
    public static class Camps
    {
        /// <summary>The owner of every neutral unit: above every seat (<see cref="Sides.MaxSeats"/>).</summary>
        public const int Neutral = 7;
        /// <summary>What saves and checksums from before the five-seat maps have for <see cref="Neutral"/>.</summary>
        internal const int OldNeutral = 2;

        /// <summary>An owner as the checksum counts it: the neutral one under its old number, so no checksum moved with it.</summary>
        internal static int InSum(int owner) { return owner == Neutral ? OldNeutral : owner; }

        /// <summary>A two-seat match read from an older save: its monsters get today's neutral owner.</summary>
        internal static void RenumberNeutral(MatchState s)
        {
            if (s.Players.Length > OldNeutral) return;
            foreach (var u in s.Units) if (u.Owner == OldNeutral) u.Owner = Neutral;
            if (s.Lane == null) return;
            var train = s.Lane.Train.Events;
            for (int i = 0; i < train.Count; i++) if (train[i].Owner == OldNeutral) { var e = train[i]; e.Owner = Neutral; train[i] = e; }
            var events = s.Lane.Events.Events;
            for (int i = 0; i < events.Count; i++) if (events[i].Owner == OldNeutral) { var e = events[i]; e.Owner = Neutral; events[i] = e; }
        }

        public static bool IsNeutral(Unit u) { return u != null && u.Owner == Neutral; }

        /// <summary>The neutral unit with this id, or null.</summary>
        public static Unit NeutralById(MatchState s, int id)
        {
            if (id == 0) return null;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Id == id) return u.Owner == Neutral ? u : null;
            }
            return null;
        }

        /// <summary>A monster's stats: its def in lane.campUnits.</summary>
        public static UnitDef DefOf(GameDefs d, Unit u) { return d.lane.campUnits[u.Def]; }

        static bool Configured(GameDefs d)
        {
            return d.lane != null && d.lane.campKinds != null && d.lane.campKinds.Count > 0 && d.lane.campUnits != null;
        }

        internal static void Init(MatchState s, GameDefs d)
        {
            var l = s.Lane;
            l.BuffTicks = new int[s.Players.Length];
            l.CampsCleared = new int[s.Players.Length];
            l.BossKills = new int[s.Players.Length];
            var sites = s.Map.Camps;
            if (sites == null || !Configured(d) || !LaneRoutes.Active(s)) { l.Camps = new Camp[0]; return; }
            var list = new List<Camp>();
            foreach (var site in sites)
            {
                int kind = KindIndex(d, site.Kind);
                if (kind < 0 || UnitIndex(d, d.lane.campKinds[kind].unit) < 0) continue;
                list.Add(new Camp { Kind = kind, Pos = site.Pos, RespawnTicks = Math.Max(1, d.lane.campKinds[kind].firstSpawnTicks) });
            }
            l.Camps = list.ToArray();
        }

        /// <summary>Respawn timers, resets of camps nobody fights any more, and the buff timers. Runs in LaneSystem.Step.</summary>
        internal static void Step(MatchState s, GameDefs d)
        {
            var l = s.Lane;
            for (int p = 0; p < l.BuffTicks.Length; p++) if (l.BuffTicks[p] > 0) l.BuffTicks[p]--;
            for (int c = 0; c < l.Camps.Length; c++)
            {
                var camp = l.Camps[c];
                if (!camp.Up)
                {
                    if (--camp.RespawnTicks <= 0) Spawn(s, d, c);
                    continue;
                }
                if (PlayerUnitNear(s, d, camp) >= 0) continue;
                // Nobody left to fight: every monster at home heals in full.
                for (int i = 0; i < s.Units.Count; i++)
                {
                    var u = s.Units[i];
                    if (u.Owner == Neutral && u.Slot == c && u.Hp > 0 && Geo.DistSq(u.Pos, Home(s, u)) <= 250L * 250) u.Hp = u.MaxHp;
                }
            }
        }

        static void Spawn(MatchState s, GameDefs d, int c)
        {
            var camp = s.Lane.Camps[c];
            var kind = d.lane.campKinds[camp.Kind];
            int def = UnitIndex(d, kind.unit);
            var ud = d.lane.campUnits[def];
            camp.Up = true;
            camp.RespawnTicks = 0;
            camp.FirstId = s.NextEntityId;
            for (int k = 0; k < Math.Max(1, kind.count); k++)
            {
                var u = new Unit
                {
                    Id = s.NextEntityId++,
                    Owner = Neutral,
                    Def = def,
                    Slot = c,
                    Hp = ud.hp,
                    MaxHp = ud.hp,
                    Damage = ud.damage,
                    CooldownTicks = Math.Max(1, ud.cooldownTicks),
                };
                u.Pos = HomeOf(camp, k);
                s.Units.Add(u);
            }
        }

        static readonly int[] OffX = { 0, 900, -900, 0, 0 };
        static readonly int[] OffY = { 0, 0, 0, 900, -900 };

        static Vec2i HomeOf(Camp camp, int k)
        {
            var c = Geo.TileCenter(camp.Pos);
            k %= OffX.Length;
            return new Vec2i(c.X + OffX[k], c.Y + OffY[k]);
        }

        /// <summary>Where a monster stands while its camp is calm.</summary>
        public static Vec2i Home(MatchState s, Unit u)
        {
            var camp = s.Lane.Camps[u.Slot];
            return HomeOf(camp, Math.Max(0, u.Id - camp.FirstId));
        }

        public static Vec2i Centre(MatchState s, int camp) { return Geo.TileCenter(s.Lane.Camps[camp].Pos); }

        /// <summary>Whether the unit is the Thunderbird (or another boss monster).</summary>
        public static bool IsBossUnit(MatchState s, GameDefs d, Unit u)
        {
            return u != null && u.Owner == Neutral && u.Slot >= 0 && u.Slot < s.Lane.Camps.Length && IsBoss(s, d, u.Slot);
        }

        public static bool IsBoss(MatchState s, GameDefs d, int camp) { return d.lane.campKinds[s.Lane.Camps[camp].Kind].boss; }

        /// <summary>Index of the player's unit nearest the camp's centre within campLeash, or -1.</summary>
        static int PlayerUnitNear(MatchState s, GameDefs d, Camp camp)
        {
            var at = Geo.TileCenter(camp.Pos);
            long leash = d.lane.campLeash, best = leash * leash;
            int pick = -1;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var e = s.Units[i];
                if (e.Owner == Neutral || e.Hp <= 0) continue;
                long dist = Geo.DistSq(e.Pos, at);
                if (dist > best || (dist == best && pick >= 0 && e.Id > s.Units[pick].Id)) continue;
                best = dist; pick = i;
            }
            return pick;
        }

        static bool Angry(MatchState s, int c)
        {
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Owner == Neutral && u.Slot == c && u.Hp > 0 && u.Hp < u.MaxHp) return true;
            }
            return false;
        }

        /// <summary>
        /// The index in s.Units of the player unit a monster attacks, or -1: while its camp is angry, the player unit
        /// nearest the monster among those within campLeash of the camp's centre (ties to the lowest id).
        /// </summary>
        internal static int Target(MatchState s, GameDefs d, Unit u)
        {
            if (u.Slot < 0 || u.Slot >= s.Lane.Camps.Length || !Angry(s, u.Slot)) return -1;
            var at = Geo.TileCenter(s.Lane.Camps[u.Slot].Pos);
            long leash = d.lane.campLeash, leashSq = leash * leash;
            int pick = -1;
            long best = 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var e = s.Units[i];
                if (e.Owner == Neutral || e.Hp <= 0 || Geo.DistSq(e.Pos, at) > leashSq) continue;
                long dist = Geo.DistSq(e.Pos, u.Pos);
                if (pick >= 0 && (dist > best || (dist == best && e.Id > s.Units[pick].Id))) continue;
                best = dist; pick = i;
            }
            return pick;
        }

        /// <summary>
        /// A monster has died (CombatSystem, before removal). When it was its camp's last, the camp is cleared: the side
        /// of the living hero nearest it within campRewardRadius tiles earns the reward, and the camp starts its respawn.
        /// </summary>
        internal static void MonsterDied(MatchState s, GameDefs d, Unit dead) { MonsterDied(s, d, dead, true); }

        /// <summary>QA 2 M1: without reward (the train's kill), the camp still falls and respawns but pays nobody.</summary>
        internal static void MonsterDied(MatchState s, GameDefs d, Unit dead, bool reward)
        {
            if (dead.Slot < 0 || dead.Slot >= s.Lane.Camps.Length) return;
            var camp = s.Lane.Camps[dead.Slot];
            if (!camp.Up) return;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u != dead && u.Owner == Neutral && u.Slot == dead.Slot && u.Hp > 0) return;
            }
            var kind = d.lane.campKinds[camp.Kind];
            camp.Up = false;
            camp.RespawnTicks = Math.Max(1, kind.respawnTicks);
            if (!reward) return;
            long r = (long)d.lane.campRewardRadius * Geo.Tile, rSq = r * r;
            // The nearest living hero of each side; soak round two: when both sides' nearest stand exactly as far, the
            // tie goes to side (tick + camp slot) % 2 rather than always to player 0 (s.Heroes lists player 0 first).
            // With more than two seats the tie goes to the lower seat.
            long near0 = long.MaxValue, near1 = long.MaxValue;
            int side = -1;
            foreach (var h in s.Heroes)
            {
                var hu = HeroSystem.HeroUnit(s, h);
                if (hu == null || hu.Hp <= 0) continue;
                long dist = Geo.DistSq(hu.Pos, dead.Pos);
                if (dist > rSq) continue;
                if (h.Owner == 0) near0 = Math.Min(near0, dist);
                else if (dist < near1) { near1 = dist; side = h.Owner; }
            }
            if (near0 == long.MaxValue && near1 == long.MaxValue) { side = StreamLate.Killer(s, d, dead); if (side < 0) return; } // the core game: the charging Red Ghost always pays someone
            else if (near0 < near1) side = 0;
            else if (near0 == near1) side = s.Players.Length > 2 ? 0 : (int)(((long)s.Tick + dead.Slot) & 1);
            s.Lane.CampsCleared[side]++;
            foreach (var h in s.Heroes)
            {
                if (h.Owner != side) continue;
                var hu = HeroSystem.HeroUnit(s, h);
                if (hu == null || hu.Hp <= 0 || (!kind.boss && Geo.DistSq(hu.Pos, dead.Pos) > rSq)) continue;
                h.Purse += WheelSystem.Purse(s, d, TeamComps.CampAmount(s, side, kind.purse)) * 1000;
                HeroRewards.AddXp(s, d, h, TeamComps.CampAmount(s, side, kind.xp));
            }
            if (Stream.On(s)) StreamSpoils.Cleared(s, d, side, camp); // the core game: ingredients and the legend
            if (!kind.boss) return;
            s.Lane.BossKills[side]++;
            if (!Stream.On(s)) s.Lane.BuffTicks[side] = d.lane.bossBuffTicks;
        }

        /// <summary>Whether the player's heroes and creeps carry the Thunderbird's buff now.</summary>
        public static bool Buffed(MatchState s, int player)
        {
            var b = s.Lane.BuffTicks;
            return b != null && player >= 0 && player < b.Length && b[player] > 0;
        }

        /// <summary>An attack's damage after the Thunderbird's buff: +bossBuffDamagePercent, +bossBuffStructurePercent more on a building.</summary>
        public static int BuffDamage(MatchState s, GameDefs d, Unit attacker, int damage, bool building)
        {
            if (!Buffed(s, attacker.Owner) || damage <= 0) return damage;
            long p = 100 + d.lane.bossBuffDamagePercent + (building ? d.lane.bossBuffStructurePercent : 0);
            return (int)((long)damage * p / 100);
        }

        /// <summary>
        /// Whether a hero should be in Jungle mode now, and at which camp (-1: no). The boss when it stands, the hero is
        /// fit for it and at least bossMinHeroes of its side are; else, for a roamer, the nearest standing camp (an
        /// enemy-side camp counts as twice as far). A hero not yet in the jungle needs jungleHpPercent hp.
        /// </summary>
        public static int JungleCamp(MatchState s, GameDefs d, HeroState h, Unit hero, TeamHero t)
        {
            if (!Configured(d) || s.Lane.Camps == null || s.Lane.Camps.Length == 0 || Buffed(s, h.Owner)) return -1;
            var r = d.lane;
            // Already at it (in the jungle, or standing at a camp it was clearing a moment ago): no hp check.
            bool engaged = h.Mode == HeroMode.Jungle || AtCamp(s, d, hero.Pos);
            if (!engaged && (long)hero.Hp * 100 < (long)r.jungleHpPercent * hero.MaxHp) return -1;
            int boss = StreamPace.Opening(s, d) ? -1 : BossCamp(s, d); // it stands in the middle
            if (boss >= 0 && BossFit(s, d, h, hero, t, boss) && BossCalled(s, d, h.Owner, boss)) return boss;
            if (t == null || !t.Roams) return -1;
            var own = Defence.HallCentre(s, d, h.Owner);
            var enemy = Defence.HallCentre(s, d, Sides.Rival(s, h.Owner));
            int pick = -1;
            long best = 0;
            for (int c = 0; c < s.Lane.Camps.Length; c++)
            {
                var camp = s.Lane.Camps[c];
                if (!camp.Up || r.campKinds[camp.Kind].boss) continue;
                var at = Geo.TileCenter(camp.Pos);
                long dist = Geo.DistSq(at, hero.Pos);
                if (Geo.DistSq(at, enemy) < Geo.DistSq(at, own))
                {
                    if (StreamPace.Opening(s, d)) continue;
                    dist *= 4;
                }
                if (pick >= 0 && dist >= best) continue;
                pick = c; best = dist;
            }
            return pick;
        }

        /// <summary>
        /// The lane a buffed side pushes together: the one whose next enemy structure is furthest along (the hall, then
        /// an inner tower), then the one with the least hp on it, then the lowest index.
        /// </summary>
        public static int PushLane(MatchState s, GameDefs d, int owner)
        {
            int best = -1, bestTier = 0, bestHp = 0;
            for (int lane = 0; lane < s.Map.Lanes.Length; lane++)
            {
                var b = Lanes.NextEnemyStructure(s, d, owner, lane);
                if (b == null) continue;
                int tier = d.buildings[b.Def].laneTier;
                if (best >= 0 && (tier < bestTier || (tier == bestTier && b.Hp >= bestHp))) continue;
                best = lane; bestTier = tier; bestHp = b.Hp;
            }
            return best;
        }

        static bool AtCamp(MatchState s, GameDefs d, Vec2i p)
        {
            long leash = d.lane.campLeash, leashSq = leash * leash;
            foreach (var c in s.Lane.Camps)
                if (c.Up && Geo.DistSq(Geo.TileCenter(c.Pos), p) <= leashSq) return true;
            return false;
        }

        static int BossCamp(MatchState s, GameDefs d)
        {
            for (int c = 0; c < s.Lane.Camps.Length; c++)
                if (s.Lane.Camps[c].Up && d.lane.campKinds[s.Lane.Camps[c].Kind].boss && !StreamLate.Away(s, d, c)) return c; // the core game: not while the Red Ghost is off on its charge
            return -1;
        }

        // Fit for the boss: within bossCallRange of it, at bossHpPercent hp (or already on it), and, unless it roams,
        // its own lane quiet (lane need below rotateMinNeedLaner). A battle fought for the beast: any healthy hero goes, from anywhere.
        static bool BossFit(MatchState s, GameDefs d, HeroState h, Unit hero, TeamHero t, int boss)
        {
            var r = d.lane;
            var at = Centre(s, boss);
            long dist = Geo.DistSq(hero.Pos, at), range = r.bossCallRange;
            bool hunt = BattleMissions.On(s) && s.Mission.Spec.Goal == MissionGoal.Beast;
            if (dist > range * range && !hunt) return false;
            long leash = r.campLeash * 2L;
            bool onIt = h.Mode == HeroMode.Jungle && dist <= leash * leash;
            if (!onIt && (long)hero.Hp * 100 < (long)r.bossHpPercent * hero.MaxHp) return false;
            if (hunt || (t != null && t.Roams)) return true;
            int quiet = d.team == null ? 0 : d.team.rotateMinNeedLaner;
            return onIt || TeamSystem.LaneNeed(s, h.Owner, h.Lane) < quiet;
        }

        static bool BossCalled(MatchState s, GameDefs d, int owner, int boss)
        {
            int n = 0, first = Teams.First(s, owner);
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var m = s.Heroes[first + slot];
                var mu = HeroSystem.HeroUnit(s, m);
                if (mu == null || mu.Hp <= 0) continue;
                if (BossFit(s, d, m, mu, TeamSystem.Of(s, m), boss)) n++;
            }
            return n >= Math.Max(1, d.lane.bossMinHeroes);
        }

        static int KindIndex(GameDefs d, string id)
        {
            for (int i = 0; i < d.lane.campKinds.Count; i++) if (d.lane.campKinds[i].id == id) return i;
            return -1;
        }

        static int UnitIndex(GameDefs d, string id)
        {
            if (d.lane.campUnits == null) return -1;
            for (int i = 0; i < d.lane.campUnits.Count; i++) if (d.lane.campUnits[i].id == id) return i;
            return -1;
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var l = s.Lane;
            h.Add(l.Camps.Length);
            foreach (var c in l.Camps)
            {
                h.Add(c.Kind); h.Add(c.Pos.X); h.Add(c.Pos.Y); h.Add(c.Up); h.Add(c.RespawnTicks); h.Add(c.FirstId);
            }
            for (int p = 0; p < l.BuffTicks.Length; p++) { h.Add(l.BuffTicks[p]); h.Add(l.CampsCleared[p]); h.Add(l.BossKills[p]); }
        }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = d.lane;
            if (r.campKinds == null) return;
            foreach (var k in r.campKinds)
            {
                if (UnitIndex(d, k.unit) < 0) errors.Add("lane.campKinds '" + k.id + "' has unknown unit '" + k.unit + "'");
                if (k.count < 1 || k.respawnTicks < 1) errors.Add("lane.campKinds '" + k.id + "' needs count and respawnTicks of at least 1");
            }
            // Hazards round: a family layout's camp of a kind the defs lack would silently not stand.
            if (r.campKinds.Count > 0)
                foreach (var id in BadlandsFamily.CampKinds)
                    if (KindIndex(d, id) < 0) errors.Add("lane.campKinds has no '" + id + "', which a map places");
        }
    }
}
