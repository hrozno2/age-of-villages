using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Fighting, in two phases so list order never decides who shoots first. First every living unit picks its target
    /// (written to TargetEntityId, which steers MovementSystem next tick) and, when in range and off cooldown, queues
    /// its damage; every complete tower off cooldown queues a shot (lane towers: creeps before heroes, see TowerTurn). Then all queued
    /// damage is applied at once (a shielded lane structure, see <see cref="LaneShield"/>, takes only
    /// rules.shieldedDamagePercent of it, more from High noon on Badlands), and the dead are removed: units, and every building but a town hall, which stays
    /// at Hp &lt;= 0 for VictorySystem; a fallen lane tower pays the other town rules.towerBountyGold. CombatSystem never
    /// moves a unit. Builders are never targeted. A hero picks its target by its mode, stance and focus (see HeroTargets)
    /// and never fights while it retreats. On Badlands a creep's damage grows each High noon step (LaneSystem.CreepDamage).
    /// </summary>
    public static class CombatSystem
    {
        public static void Step(MatchState s, GameDefs d)
        {
            var scratch = Scratch(s, d);
            int hallDef = DefIndex.Building(d, Placement.TownHallId);
            for (int i = 0; i < s.Units.Count; i++) UnitTurn(s, d, i, hallDef, scratch);
            for (int i = 0; i < s.Buildings.Count; i++) TowerTurn(s, d, i, scratch);

            // What nobody's gun or ability does: in the core game true damage, queued apart so that items see it as one hit.
            bool stats = StreamStats.On(s, d);
            var world = stats ? scratch.World : scratch.UnitDamage;
            TerrainRules.Burn(s, d, world); // hazards round: lava burns whoever stands in it
            StormAnswers.Shock(s, world); // content wave: a ford conducts while it thunders
            SheriffsHand.Blast(s, d, world); // the Sheriff's Hand: dynamite whose fuse has burnt down
            for (int i = 0; stats && i < s.Units.Count; i++) scratch.UnitDamage[i] += StreamStats.Hit(s, d, null, s.Units[i], world[i], HitFrom.World);
            TownPlan.Soften(s, scratch.UnitDamage); // loop-town: heroes' HeroTough
            Signatures.Soften(s, scratch.UnitDamage); // hero paths round: Armor buffs
            ObjectiveSystem.Combat(s, d, scratch.UnitDamage); // objectives lane: the outlaw's shot, hired units leaving
            RuckusSystem.Hurt(s, d, scratch.UnitDamage); // peoples round: the Ruckus rises when its town's units are hurt
            Lattice.Soak(s, scratch.UnitDamage); // Ancient Elves: shields, last
            Bargains.Bleed(s, d, scratch.UnitDamage); // peoples round, Hag Covens: a hero's price in blood
            for (int i = 0; i < s.Units.Count; i++) { s.Units[i].Hp -= scratch.UnitDamage[i]; s.Units[i].StunTicks = System.Math.Max(s.Units[i].StunTicks, scratch.Stun[i]); }
            WheelSystem.Burst(s, d); // content wave: Powder Night
            // Shielding is read from the standing buildings before any of this tick's damage lands.
            for (int i = 0; i < s.Buildings.Count; i++)
                scratch.Shielded[i] = scratch.BuildingDamage[i] > 0 && LaneShield.Shielded(s, d, s.Buildings[i]);
            for (int i = 0; i < s.Buildings.Count; i++)
                s.Buildings[i].Hp -= StructureTakes(s, d, s.Buildings[i], hallDef, scratch.Shielded[i] ? LaneShield.ShieldedDamage(s, d, scratch.BuildingDamage[i]) : scratch.BuildingDamage[i]);

            RemoveDeadUnits(s, d);
            RemoveDeadBuildings(s, d, hallDef);
            TeamComps.ApplyPins(s, d);
        }

        /// <summary>What a building takes of the damage on it: its kind's share, the Town Wall's shield over the hall and inner towers, the final battle's ward over the city, the core game's University.</summary>
        internal static int StructureTakes(MatchState s, GameDefs d, Building b, int hallDef, int damage)
        {
            return StreamPlaces.Taken(s, d, b, Siege.Warded(s, d, b, hallDef, FortSystem.WallShield(s, d, b, LaneSystem.StructureDamage(s, d, b, damage))));
        }

        // Damage queued this tick, by index into s.Units and s.Buildings, which do not change until it is applied.
        internal sealed class CombatScratch
        {
            public int[] UnitDamage = new int[0], BuildingDamage = new int[0], World = new int[0], Stun = new int[0];
            public bool[] Shielded = new bool[0];
            public Footprint[] Ground = new Footprint[0]; // where each building stands
            // The units and the buildings from west to east: how far east (a building's western edge), and which one. Nobody moves while they fight.
            public int[] East = new int[0], Who = new int[0], Edge = new int[0], Which = new int[0];
            public int Widest; // of the buildings
            public readonly List<int> Near = new List<int>(); // see BuildingsNear
        }

        // Grows the buffers only when the lists outgrow them, and zeroes the part in use.
        static CombatScratch Scratch(MatchState s, GameDefs d)
        {
            if (s.Combat == null) s.Combat = new CombatScratch();
            var c = s.Combat;
            if (c.UnitDamage.Length < s.Units.Count) { c.UnitDamage = new int[s.Units.Count * 2]; c.World = new int[s.Units.Count * 2]; c.Stun = new int[s.Units.Count * 2]; c.East = new int[s.Units.Count * 2]; c.Who = new int[s.Units.Count * 2]; }
            if (c.BuildingDamage.Length < s.Buildings.Count) c.BuildingDamage = new int[s.Buildings.Count * 2];
            if (c.Shielded.Length < s.Buildings.Count) { c.Shielded = new bool[s.Buildings.Count * 2]; c.Ground = new Footprint[s.Buildings.Count * 2]; c.Edge = new int[s.Buildings.Count * 2]; c.Which = new int[s.Buildings.Count * 2]; }
            System.Array.Clear(c.UnitDamage, 0, s.Units.Count);
            System.Array.Clear(c.World, 0, s.Units.Count);
            System.Array.Clear(c.Stun, 0, s.Units.Count);
            System.Array.Clear(c.BuildingDamage, 0, s.Buildings.Count);
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                c.Ground[i] = new Footprint(d, s.Buildings[i]);
                c.Edge[i] = c.Ground[i].Left; c.Which[i] = i;
                c.Widest = System.Math.Max(c.Widest, c.Ground[i].Right - c.Ground[i].Left);
            }
            System.Array.Sort(c.Edge, c.Which, 0, s.Buildings.Count);
            for (int i = 0; i < s.Units.Count; i++) { c.East[i] = s.Units[i].Pos.X; c.Who[i] = i; }
            System.Array.Sort(c.East, c.Who, 0, s.Units.Count);
            return c;
        }

        // Picks the target and queues an attack. Priority: an enemy unit within range + aggroExtraRange, less in fog and ash (for a
        // defender: in its build zone, or in range); else the Blocker in the unit's way; else the nearest enemy
        // watchtower within that distance (a defender: within range); else the enemy town hall within it. A unit, watchtower or hall counts only if it is in range already or a straight chase can reach
        // it, so nothing behind a wall is chosen and the unit breaks through its Blocker instead.
        // A hero follows its own rules (see HeroTargets): none of this while it retreats.
        static void UnitTurn(MatchState s, GameDefs d, int index, int hallDef, CombatScratch scratch)
        {
            var u = s.Units[index];
            if (u.Hp <= 0) return;
            if (u.Cooldown > 0) u.Cooldown--;
            if (u.StunTicks > 0 || StreamStats.Shut(s, d, u)) { u.TargetEntityId = 0; return; }
            if (u.Owner == Camps.Neutral) { MonsterTurn(s, d, u, scratch); return; }
            var def = UnitStats.Of(s, d, u);
            long reach = WeatherSystem.Sees(s, (long)def.range + d.rules.aggroExtraRange);
            // A defender takes on any enemy in its build zone and, beyond it, only what it can hit where it stands.
            bool defending = s.Players[u.Owner].TargetId == Targets.Home(s);
            bool wary = false;
            int targetUnit = -1;
            if (u.IsHero && !HeroTargets(s, d, u, def, scratch, ref reach, ref defending, ref wary, ref targetUnit))
            {
                u.TargetEntityId = 0;
                return;
            }

            if (targetUnit < 0 && BuildBoard.HuntsHeroes(s, d, u)) targetUnit = PickUnit(s, d, u, def, System.Math.Max(reach, WeatherSystem.Sees(s, d.rules.heroHuntReach)), defending, wary, true, scratch); // the build board: Posse
            if (targetUnit < 0) targetUnit = PickUnit(s, d, u, def, reach, defending, wary, false, scratch);
            var near = targetUnit < 0 ? BuildingsNear(s, u, Gathering.RaidReach(s, d, u, reach), scratch) : null;
            if (targetUnit < 0 && near.Count == 0 && u.Blocker == 0 && !u.IsHero) { u.TargetEntityId = 0; return; } // a soldier on the trail
            int targetBuilding = targetUnit >= 0 ? -1 : PickBuilding(s, d, u, def, defending ? System.Math.Min(def.range, reach) : reach, hallDef, wary, near);
            if (targetUnit < 0 && targetBuilding < 0) targetBuilding = Gathering.RaidTarget(s, d, u, def, reach, defending, wary, near);
            if (targetUnit < 0 && targetBuilding < 0) targetBuilding = Lattice.SpireTarget(s, d, u, def, reach, defending, wary); // Ancient Elves
            if (targetUnit < 0 && targetBuilding < 0) targetBuilding = StreamElves.GroveTarget(s, d, u, def, reach, defending, wary, near); // the core game's Elves
            if (targetUnit < 0 && targetBuilding < 0) { u.TargetEntityId = 0; return; }

            Vec2i aim;
            if (targetUnit >= 0) { aim = s.Units[targetUnit].Pos; u.TargetEntityId = s.Units[targetUnit].Id; }
            else { var b = s.Buildings[targetBuilding]; aim = MovementSystem.NearestPoint(d, b, u.Pos); u.TargetEntityId = b.Id; }

            if (u.Cooldown > 0 || Geo.DistSq(u.Pos, aim) > (long)def.range * def.range) return;
            u.Cooldown = RuckusSystem.Struck(s, d, u, u.CooldownTicks); // peoples round: the Ruckus rises; a roaring town's fighters are ready sooner
            if (StreamKinds.Helps(s, d, u)) return; // the core game: helpers keep their distance and hurt nobody
            int damage = u.Damage;
            // Stream A: High noon scales damage here
            damage = LaneSystem.CreepDamage(s, d, u, damage);
            //
            // Stream B: bond bonus scales damage here
            damage = (int)((long)damage * (100 + TeamSystem.AttackBonusPercent(s, d, u)) / 100);
            damage = Camps.BuffDamage(s, d, u, damage, targetUnit < 0);
            damage = MoraleSystem.Damage(s, d, u, damage);
            damage = TeamComps.AttackDamage(s, u, damage, targetUnit < 0);
            int feast = EconSystem.FeastDamagePercent(s, d, u); // loss-feedback round: the feast
            if (feast != 0) damage = (int)((long)damage * (100 + feast) / 100);
            damage = Signatures.BuffDamage(s, u, damage); // hero paths round: Damage buffs
            damage = Bargains.Damage(s, d, u, damage); // peoples round, Hag Covens
            damage = ObjectiveSystem.Damage(s, d, u, damage, targetUnit < 0); // objectives lane: rewards and thirst
            damage = WeatherSystem.RangedDamage(s, d, def, damage); // weather mechanics round: wind spoils shots
            damage = TerrainRules.Footing(s, d, u, def, damage); // hazards round: poor footing on ice
            if (targetUnit >= 0) TeamComps.NoteHit(s, u, s.Units[targetUnit]);
            if (targetUnit < 0) damage = ShopSystem.StructureDamage(s, d, u, damage);
            if (targetUnit < 0) damage = LaneSystem.LoneHeroDamage(s, d, u, s.Buildings[targetBuilding], damage); // one road: heroes need their soldiers
            int landed;
            if (targetUnit >= 0)
            {
                var t = s.Units[targetUnit];
                landed = TerrainRules.Cover(s, d, u, def, t, Walls.Cover(s, d, u, def, t, damage)); // maps round: ruins and held bridges
                landed = StreamStats.Hit(s, d, u, t, landed, HitFrom.Attack);
                scratch.UnitDamage[targetUnit] += landed;
                if (u.Gifts != 0) StreamNeighbours.FirstHit(s, d, u, t, scratch.UnitDamage, scratch.Stun);
                StreamDeep.Struck(s, d, u, targetUnit, damage, scratch.UnitDamage); // the core game: cold hits, sparks
            }
            else
            {
                landed = StreamStats.HitBuilding(s, d, u, s.Buildings[targetBuilding], Walls.Siege(s, d, u, def, s.Buildings[targetBuilding], damage), HitFrom.Attack);
                scratch.BuildingDamage[targetBuilding] += landed;
            }
            if (u.IsHero) TeamSystem.NoteDealt(s, u, StreamStats.On(s, d) ? landed : damage);
            if (u.IsHero && targetUnit >= 0 && s.Units[targetUnit].IsHero) MarkForTowers(s, d, u, s.Units[targetUnit]);
            if (def.splashRadius > 0) Splash(s, d, u, u.Owner, aim, def.splashRadius, targetUnit, damage, scratch);
            else if (u.IsHero && targetUnit >= 0 && Stream.On(s)) Splash(s, d, u, u.Owner, aim, d.houseRules.stream.heroSplash, targetUnit, damage * Stream.HeroSplashPercent(s, d, u) / 100, scratch); // the core game: heroes clear soldiers, more with every level
        }

        // A neutral monster (see Camps): attacks the player unit its camp is angry with, never a building.
        static void MonsterTurn(MatchState s, GameDefs d, Unit u, CombatScratch scratch)
        {
            if (StreamLate.GhostTurn(s, d, u, scratch.UnitDamage, scratch.BuildingDamage)) return; // the core game: the Red Ghost's charge
            int target = Camps.Target(s, d, u);
            if (target < 0) { u.TargetEntityId = 0; return; }
            var t = s.Units[target];
            u.TargetEntityId = t.Id;
            var def = UnitStats.Of(s, d, u);
            if (u.Cooldown > 0 || Geo.DistSq(u.Pos, t.Pos) > (long)def.range * def.range) return;
            u.Cooldown = u.CooldownTicks;
            scratch.UnitDamage[target] += StreamStats.Hit(s, d, u, t, u.Damage, HitFrom.Attack);
            if (def.splashRadius > 0) Splash(s, d, u, u.Owner, t.Pos, def.splashRadius, target, u.Damage, scratch);
        }

        // The hero's own targeting, from its HeroState; false while it retreats (no target, no attack). Defending means
        // Mode Defend. A Careful hero never chases: its reach is its range. Steady and Careful keep clear of enemy
        // towers with none of their own creeps under them (wary). On focus Hunt the enemy hero within heroHuntReach
        // (a Careful hero: within range) comes before every other target, picked here into targetUnit.
        static bool HeroTargets(MatchState s, GameDefs d, Unit u, UnitDef def, CombatScratch scratch,
            ref long reach, ref bool defending, ref bool wary, ref int targetUnit)
        {
            var h = Teams.Of(s, u);
            if (h.Mode == HeroMode.Retreat || h.Mode == HeroMode.Recall) return false;
            if (h.Mode == HeroMode.Heal)
            {
                targetUnit = PickUnit(s, d, u, def, WeatherSystem.Aims(s, d, def.range), false, false, false, scratch);
                return targetUnit >= 0;
            }
            defending = h.Mode == HeroMode.Defend;
            bool careful = h.Stance == HeroStance.Careful;
            if (careful) reach = def.range;
            wary = h.Stance != HeroStance.Bold;
            if (h.Focus == HeroFocus.Hunt)
                targetUnit = PickUnit(s, d, u, def, careful ? def.range : d.rules.heroHuntReach, defending, wary, true, scratch);
            else targetUnit = HeroAi.SiegeTarget(s, d, u, reach); // hero-first: town under attack
            if (targetUnit < 0 && !careful && !defending) targetUnit = WantedTarget(s, d, u, def, wary); // house rules: the Bounty Board
            return true;
        }

        // The enemy hero with the bounty on it, when it is within bounty.huntReach and can be got at; else -1.
        static int WantedTarget(MatchState s, GameDefs d, Unit u, UnitDef def, bool wary)
        {
            int quarry = BountyBoard.Quarry(s, u.Owner);
            if (quarry < 0) return -1;
            int id = s.Heroes[quarry].UnitId;
            if (id == 0) return -1;
            long reach = WeatherSystem.Sees(s, System.Math.Max(d.houseRules.bounty.huntReach, def.range)), rangeSq = (long)def.range * def.range;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var e = s.Units[i];
                if (e.Id != id) continue;
                long dist = Geo.DistSq(u.Pos, e.Pos);
                if (e.Hp <= 0 || dist > reach * reach || (wary && HeroAi.UnderTower(s, d, u.Owner, e.Pos))) return -1;
                return dist > rangeSq && !MovementSystem.ClearApproach(s, u.Pos, e.Pos, def.range, 0) ? -1 : i;
            }
            return -1;
        }

        // Index of the enemy unit to attack, or -1. Nearest: the closest. BackLine: the one with the longest def range,
        // then the closest. Ties go to the lowest id. A defender's candidates are the enemies inside its own build zone
        // at any distance and those already in range, instead of those within reach. A hero skips, when wary, any enemy
        // under a tower (see HeroAi.UnderTower) and, hunting, everybody who is no hero (heroesOnly).
        static int PickUnit(MatchState s, GameDefs d, Unit u, UnitDef def, long reach, bool defending, bool wary, bool heroesOnly, CombatScratch scratch)
        {
            bool backLine = def.targeting == "BackLine";
            long rangeSq = (long)def.range * def.range, near = defending ? System.Math.Min(rangeSq, reach * reach) : reach * reach;
            var home = defending ? Defence.Home.Of(s, d, u.Owner) : default(Defence.Home);
            int best = -1, bestRange = 0;
            long bestDist = 0;
            // Neutral monsters are fair game only for a hero in the jungle.
            bool jungle = u.IsHero && Teams.Of(s, u).Mode == HeroMode.Jungle;
            // Only those of like longitude are looked at, for nearly everybody else is too far off; in which order makes no difference.
            long west = defending ? long.MinValue : u.Pos.X - reach, east = defending ? long.MaxValue : u.Pos.X + reach;
            for (int k = First(scratch.East, s.Units.Count, west); k < s.Units.Count && scratch.East[k] <= east; k++)
            {
                int i = scratch.Who[k];
                var e = s.Units[i];
                long dist = Geo.DistSq(u.Pos, e.Pos);
                if (dist > near && !defending) continue;
                if (!Sides.Hostile(s, e.Owner, u.Owner) || e.Hp <= 0 || (heroesOnly && !e.IsHero)) continue;
                if (e.Owner == Camps.Neutral && !jungle && !StreamLate.Charging(s, e)) continue; // the core game: everyone fights the charging Red Ghost
                if (StreamKinds.OutOfReach(s, d, def, e) || StreamStats.Shut(s, d, e)) continue; // the core game: it flies; nobody can touch it
                if (dist > near && !home.Holds(e.Pos)) continue;
                int range = backLine ? UnitStats.Of(s, d, e).range : 0;
                if (best >= 0)
                {
                    var b = s.Units[best];
                    bool better = range != bestRange ? range > bestRange
                        : dist != bestDist ? dist < bestDist
                        : e.Id < b.Id;
                    if (!better) continue;
                }
                if (wary && HeroAi.UnderTower(s, d, u.Owner, e.Pos)) continue;
                if (dist > rangeSq && !MovementSystem.ClearApproach(s, u.Pos, e.Pos, def.range, 0)) continue;
                best = i; bestRange = range; bestDist = dist;
            }
            return best;
        }

        // The first of the sorted places that is no further west.
        static int First(int[] places, int count, long west)
        {
            int from = 0, to = count;
            while (from < to)
            {
                int middle = (from + to) / 2;
                if (places[middle] < west) from = middle + 1; else to = middle;
            }
            return from;
        }

        // The enemy buildings within reach, in list order: found once, for every kind a unit may attack is among these few.
        static List<int> BuildingsNear(MatchState s, Unit u, long reach, CombatScratch scratch)
        {
            scratch.Near.Clear();
            for (int k = First(scratch.Edge, s.Buildings.Count, u.Pos.X - reach - scratch.Widest); k < s.Buildings.Count && scratch.Edge[k] <= u.Pos.X + reach; k++)
            {
                int i = scratch.Which[k];
                if (scratch.Ground[i].DistSq(u.Pos) <= reach * reach && Sides.Hostile(s, s.Buildings[i].Owner, u.Owner)) scratch.Near.Add(i);
            }
            scratch.Near.Sort();
            return scratch.Near;
        }

        // Index of the building to attack, or -1: a standing Blocker, else the nearest reachable enemy watchtower
        // (complete or not) within reach, else the enemy town hall if reachable and within reach. A wary hero skips any of
        // them whose nearest point lies under a tower (see HeroAi.UnderTower).
        static int PickBuilding(MatchState s, GameDefs d, Unit u, UnitDef def, long reach, int hallDef, bool wary, List<int> near)
        {
            if (u.Blocker != 0)
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var blocker = s.Buildings[i];
                    if (blocker.Id != u.Blocker || blocker.Hp <= 0) continue;
                    if (!wary || !HeroAi.UnderTower(s, d, u.Owner, MovementSystem.NearestPoint(d, blocker, u.Pos))) return i;
                }

            long reachSq = reach * reach, rangeSq = (long)def.range * def.range;
            int tower = -1, hall = -1;
            long towerDist = 0;
            foreach (int i in near)
            {
                var b = s.Buildings[i];
                if (b.Hp <= 0) continue;
                bool isTower = d.buildings[b.Def].towerDamage > 0 || StreamGlacians.IsMouth(s, b), isHall = b.Def == hallDef;
                if (!isTower && !isHall) continue;
                var aim = MovementSystem.NearestPoint(d, b, u.Pos);
                long dist = Geo.DistSq(u.Pos, aim);
                if (dist > reachSq) continue;
                if (isTower && tower >= 0 && (dist > towerDist || (dist == towerDist && b.Id > s.Buildings[tower].Id))) continue;
                if (!isTower && hall >= 0) continue;
                if (wary && HeroAi.UnderTower(s, d, u.Owner, aim)) continue;
                if (dist > rangeSq && !MovementSystem.ClearApproach(s, u.Pos, aim, def.range, b.Id)) continue;
                if (isTower) { tower = i; towerDist = dist; }
                else hall = i;
            }
            return tower >= 0 ? tower : hall;
        }

        // A hero hit the enemy hero: while it stands within range of a standing, complete lane tower of the victim's
        // town, it is marked for those towers for rules.towerAggroTicks ticks (HeroState.AggroTicks, counted down by
        // HeroSystem). The mark belongs to the hero who struck, not its team-mates, so every lane tower with it in
        // range prefers it while it lasts.
        internal static void MarkForTowers(MatchState s, GameDefs d, Unit attacker, Unit victim)
        {
            KillCredit.NoteHit(s, attacker, victim); // wiring: kills and assists
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (Sides.Hostile(s, b.Owner, victim.Owner) || b.Hp <= 0 || !b.Complete) continue;
                var def = d.buildings[b.Def];
                if (def.towerDamage <= 0 || def.laneTier <= 0) continue;
                long range = HeroAi.TowerRange(s, d, b), rangeSq = range * range;
                if (Geo.DistSq(MovementSystem.NearestPoint(d, b, attacker.Pos), attacker.Pos) > rangeSq) continue;
                Teams.Of(s, attacker).AggroTicks = d.rules.towerAggroTicks;
                return;
            }
        }

        // A complete tower off cooldown shoots within towerRange of its footprint (ties to the lowest id) for towerDamage
        // scaled by its TowerDamage modifiers; some also hit the enemy units within (see Splashes)
        // rules.poweredTowerSplashRadius of the target. A watchtower shoots the nearest enemy unit. A lane tower
        // (laneTier above 0) shoots, in order: an enemy hero in range that is marked (AggroTicks above 0, see
        // MarkForTowers), else the nearest enemy unit that is no hero, else the nearest enemy hero.
        static void TowerTurn(MatchState s, GameDefs d, int index, CombatScratch scratch)
        {
            var b = s.Buildings[index];
            var def = d.buildings[b.Def];
            if (def.towerDamage <= 0 || !b.Complete || b.Hp <= 0 || Outworks.Stopped(s, d, b)) return; // land round: a Guard post without its Outpost is silent
            if (b.Cooldown > 0) b.Cooldown--;
            if (b.Cooldown > 0 || WheelSystem.Is(s, WheelEvent.SnakeEyes)) return; // content wave: Snake Eyes, no tower fires

            int target = TowerTarget(s, d, b);
            if (target < 0) { b.RampUnit = 0; return; }

            int damage = TownTech.TowerDamage(s, d, b, s.Units[target]);
            damage = TeamComps.TowerShot(s, b, damage);
            damage = Bargains.TowerShot(s, d, b, damage); // peoples round, Hag Covens
            damage = ObjectiveSystem.TowerShot(s, d, b, damage); // objectives lane: the storm blinds towers
            damage = WeatherSystem.TowerDamage(s, damage); // weather mechanics round: wind spoils shots
            b.Cooldown = def.towerCooldownTicks;
            damage = StreamStats.TowerShot(s, d, b, s.Units[target], damage); // the core game: harder at the same hero in a row
            scratch.UnitDamage[target] += StreamStats.Hit(s, d, null, s.Units[target], damage, HitFrom.Attack);
            StreamDeep.TowerStruck(s, d, b, s.Units[target]); // the core game: cold shots
            if (Splashes(s, d, b)) Splash(s, d, null, b.Owner, s.Units[target].Pos, d.rules.poweredTowerSplashRadius, target, damage, scratch);
        }

        /// <summary>Whether the tower's shots leap on to the enemies round the one hit: a powered one; in the core game the trails' own, and one with a Generator beside it.</summary>
        public static bool Splashes(MatchState s, GameDefs d, Building b)
        {
            if (!Stream.On(s)) return b.Powered;
            foreach (var l in StreamNeighbours.Links(s, d)) if (l.A == b.Id && l.Works && StreamNeighbours.Pairs(d)[l.Pair].effect == StreamNeighbours.TowerSplash) return true;
            return d.buildings[b.Def].laneTier > 0;
        }

        /// <summary>How far the tower shoots now: walls, the Ancient Elves' lattice, the core game's University, and dust, rain and fog.</summary>
        public static long TowerReach(MatchState s, GameDefs d, Building b)
        {
            long range = d.buildings[b.Def].towerRange + Walls.TowerRangeBonus(s, d, b) + Lattice.RangeBonus(s, d, b) + StreamPlaces.TowerRangeBonus(s, d, b);
            return WeatherSystem.Aims(s, d, WeatherSystem.TowerRange(s, range));
        }

        /// <summary>
        /// The index in <c>s.Units</c> of the enemy unit tower <paramref name="b"/> shoots next, or -1 for none in range.
        /// Read-only; TowerTurn and the view both use it so they cannot disagree. Ties go to the lowest id.
        /// </summary>
        public static int TowerTarget(MatchState s, GameDefs d, Building b)
        {
            var def = d.buildings[b.Def];
            long range = TowerReach(s, d, b);
            long rangeSq = range * range;
            bool lane = def.laneTier > 0;
            var ground = new Footprint(d, b);
            int target = -1, tier = 0;
            long bestDist = 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var e = s.Units[i];
                long dist = ground.DistSq(e.Pos);
                if (dist > rangeSq) continue;
                if (!Sides.Hostile(s, e.Owner, b.Owner) || (e.Owner == Camps.Neutral && !StreamLate.Charging(s, e)) || e.Hp <= 0 || Bargains.Hidden(s, d, e) || StreamStats.Shut(s, d, e)) continue;
                // Lower tier shoots first: 0 a marked hero, 1 a creep, 2 an unmarked hero. Watchtowers: all 0, except
                // a tower that prefers heroes: 0 a hero, 1 a creep.
                int t = !lane ? (def.towerPrefersHeroes && !e.IsHero ? 1 : 0) : e.IsHero ? (Teams.Of(s, e).AggroTicks > 0 && !TeamComps.Soaked(s, d, b, e) ? 0 : 2) : 1;
                if (target >= 0 && (t > tier || (t == tier && (dist > bestDist || (dist == bestDist && e.Id > s.Units[target].Id))))) continue;
                target = i; bestDist = dist; tier = t;
            }
            return target;
        }

        // Queues damage on every living enemy unit of `attacker` within radius of the point, except the primary target.
        // Never buildings, never the attacker's own side. By: the unit whose hit it is, null for a tower.
        static void Splash(MatchState s, GameDefs d, Unit by, int attacker, Vec2i at, int radius, int except, int damage, CombatScratch scratch)
        {
            long radiusSq = (long)radius * radius;
            // Splash reaches neutral monsters only when it was one that was hit.
            bool neutral = except >= 0 && s.Units[except].Owner == Camps.Neutral;
            var def = by == null || !Stream.On(s) ? null : UnitStats.Of(s, d, by);
            for (int i = 0; i < s.Units.Count; i++)
            {
                var e = s.Units[i];
                if (Geo.DistSq(e.Pos, at) > radiusSq || i == except || !Sides.Hostile(s, e.Owner, attacker) || e.Hp <= 0) continue;
                if (e.Owner == Camps.Neutral && !neutral) continue;
                if (def != null && StreamKinds.OutOfReach(s, d, def, e)) continue; // the core game: it flies
                scratch.UnitDamage[i] += StreamStats.Hit(s, d, by, e, damage, HitFrom.Splash);
            }
        }

        // Units at 0 Hp or below leave the field, keeping the others in list order, and free their board slot
        // so the next wave refills it. HeroRewards sees each one first, while its position is still known.
        static void RemoveDeadUnits(MatchState s, GameDefs d)
        {
            int kept = 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp > 0) { s.Units[kept++] = u; continue; }
                HeroRewards.UnitDied(s, d, u);
                Board.FreeSlot(s, u); // a turned fighter frees its slot on the board it was turned from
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
                // Order: the hero's reward (the building still stands where it fell), the town's bounty, then removal.
                HeroRewards.BuildingDestroyed(s, d, b);
                Lattice.Fell(s, d, b); // Ancient Elves
                if (d.buildings[b.Def].laneTier > 0 && b.Owner >= 0 && b.Owner < s.Players.Length)
                    for (int p = 0; p < s.Players.Length; p++)
                    {
                        // Every enemy town still standing is paid (the one enemy, with two seats).
                        if (!Sides.Hostile(s, p, b.Owner) || SeatSystem.IsOut(s, p)) continue;
                        s.Players[p].Gold += d.rules.towerBountyGold * 1000;
                        HeroRewards.TowerFell(s, d, p);
                    }
                s.Occupancy.Clear(b, d.buildings[b.Def]);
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
