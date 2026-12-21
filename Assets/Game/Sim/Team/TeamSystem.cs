using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The team stream's mutable state (stream B).</summary>
    public sealed class TeamState
    {
        /// <summary>One entry per hero, parallel to <see cref="MatchState.Heroes"/>; never null.</summary>
        public TeamHero[] Heroes = new TeamHero[0];
        /// <summary>Scratch for <see cref="Abilities"/>, empty between ticks and left out of the checksum.</summary>
        [SaveDerived] internal Abilities.Scratch Abilities;
        /// <summary>Lane needs, measured each tick before the scorer; derived, left out of the checksum.</summary>
        [SaveDerived] internal LanePressure.Table Pressure;
        /// <summary>Team comps and town focuses (see <see cref="TeamComps"/>); never null.</summary>
        public CompState Comp = new CompState();
    }

    /// <summary>
    /// What the team stream tracks for one hero beyond its <see cref="HeroState"/>: ability and recall timers, the
    /// last hp reading, and the plan (follow target, walk target). All of it is in the checksum.
    /// </summary>
    public sealed class TeamHero
    {
        public int AbilityCooldown, RecallTicks, LastHp, QuietTicks, PlazaRemainder, PlazaPause, FollowId, Dealt;
        /// <summary>The unguarded enemy tower that blocked the hero's lane walk (0 for none); it stays until guarded.</summary>
        public int BlockedBy;
        /// <summary>Soak round two (Badlands): ticks the hero has waited at BlockedBy with no creep of its lane to follow,
        /// capped at team.blockedWaitTicks (at the cap it has given the tower up for now).</summary>
        public int BlockedWait;
        /// <summary>Ticks since the hero's mode last changed (scorer, Badlands dwell), capped at 10000.</summary>
        public int ModeTicks;
        public bool RecallArrive, HasWalk, Roams;
        public Vec2i WalkTo;
        /// <summary>wiring (see <see cref="KillCredit"/>): heroes killed and assisted, the hero index credited with its
        /// last death (-1 none), and per enemy hero index the last tick it hit this hero (-1 never).</summary>
        public int Kills, Assists, LastKiller = -1;
        public int[] HitTick = new int[0];
        /// <summary>QA 2 M5: times the hero has died (fight or train), so a loaded match's scoreboard starts right.</summary>
        public int Deaths;
    }

    /// <summary>The team stream's numbers, read from the "team" block of defs.json (stream B). A missing block loads as an empty object.</summary>
    [Serializable]
    public class TeamRules
    {
        /// <summary>Which hero stands in which team slot and lane on Badlands with a team of five.</summary>
        public List<RosterSlot> badlandsRoster;
        public int bondDamagePercent, bondRadius;
        public int recallChannelTicks, recallQuietTicks, recallSafeRange;
        /// <summary>plazaRadius is in tiles.</summary>
        public int plazaRadius, plazaHealPercentPerMinute, plazaHealPauseTicks;
        public int threatRange, rotateRange, rotateMinNeedRoamer, rotateMinNeedLaner, huntSeekRange, defendReachTiles,
            towerLookAhead, walkLookAhead, followGap;
        /// <summary>Score of each <see cref="HeroMode"/>, indexed by its number.</summary>
        public List<int> optionScores;
        public int rotateNeedScore, rotateScoreCap;
        /// <summary>Badlands: ticks a hero stays in a calm mode (Lane, Rotate, Group, Jungle) before another calm one; 0: off.</summary>
        public int modeDwellTicks;
        /// <summary>Soak round two, Badlands: ticks a hero blocked by an unguarded tower waits without a creep to follow
        /// before it gives the tower up for now (walks back to meet its lane's creeps, takes a lane that has some, or
        /// goes home when no lane has any); 0: off.</summary>
        public int blockedWaitTicks;
        /// <summary>Badlands bot: the nearest this many heroes guard an intruder (0: all, as before); a hero's focus then
        /// stays botFocusHoldTicks before the bot changes it again.</summary>
        public int botGuardHeroes, botFocusHoldTicks;
        /// <summary>wiring: a hero hit by an enemy hero within this many ticks before it dies credits that hero (see KillCredit).</summary>
        public int assistWindowTicks;
        /// <summary>Integration pass: this many healthy heroes within a tower's range + diveReach guard it like a creep (0: off).</summary>
        public int diveHeroes, diveReach, diveHpPercent;
        /// <summary>Balance 2, Badlands: from siegeStartTicks, once siegeTowersDown of the enemy's towers in one lane have
        /// fallen, the side's laning heroes push that lane together (see HeroAi.SiegeLane); 0: off.</summary>
        public int siegeTowersDown, siegeStartTicks;
        /// <summary>Hero-first, Badlands: a lane needs at least rotateNeedFloor before any hero rotates to it, whatever its
        /// temperament (0: off). A hero whose enemy heroes within dangerRange outweigh its own side's there by
        /// dangerPercent (each hero weighs hp x (dangerLevelWeight + level)) withdraws below outmatchRetreatPercent hp.
        /// With an intruder in the town, the defendNearest living heroes nearest it defend (those already defending
        /// first); 0: off.</summary>
        public int rotateNeedFloor, dangerRange, dangerLevelWeight, dangerPercent, outmatchRetreatPercent, defendNearest;
        /// <summary>Hero-first pressure (see HeroAi.UnderSiege, Behind): the town area in tiles, a hero's weight there,
        /// the weight that makes an attack (0: off), the level gap and fallen outer towers that make a side behind
        /// (0: off), how far out a hero recalls home, how many heroes gather before they go for the attackers, and the fewest that answer (one more than the enemy heroes in the town).</summary>
        public int pressureTownTiles, pressureHeroWeight, pressureCreepWeight, pressureTownWeight, pressureLevelGap, pressureLanesDown, pressureRecallTiles, pressureRallyHeroes, pressureMinDefenders, pressureFinish;
    }

    /// <summary>
    /// The team stream's system (stream B), wired into the tick, the command switch, the checksum and the defs
    /// validation.
    /// </summary>
    public static class TeamSystem
    {
        const int RosterSize = 5;
        const int OptionCount = 10;

        /// <summary>The team stream's record of this hero, or null for a null hero or one outside the roster.</summary>
        public static TeamHero Of(MatchState s, HeroState h)
        {
            if (h == null || s.Team == null) return null;
            var all = s.Team.Heroes;
            return h.Index >= 0 && h.Index < all.Length ? all[h.Index] : null;
        }

        /// <summary>
        /// A hero has died: whatever it was channelling or following is gone, so the respawned hero starts clean.
        /// </summary>
        internal static void HeroDied(MatchState s, HeroState h)
        {
            var t = Of(s, h);
            if (t == null) return;
            t.Deaths++;
            t.RecallTicks = 0;
            t.RecallArrive = false;
            t.HasWalk = false;
            t.FollowId = 0;
            t.BlockedBy = 0;
            t.BlockedWait = 0;
            t.PlazaPause = 0;
            t.LastHp = 0;
            KillCredit.Forget(t); // wiring: a train death credits nobody; a fight death was credited first
        }

        /// <summary>Called at the end of <c>CreateState</c>, once the rest of the match exists.</summary>
        internal static void Init(MatchState s, GameDefs d)
        {
            var rules = d.team ?? new TeamRules();
            var roster = rules.badlandsRoster;
            bool table = s.Map.Layout == MapLayout.Badlands && s.TeamSize == RosterSize
                && roster != null && roster.Count == RosterSize && d.heroes != null && d.heroes.Count > 0;

            var all = new TeamHero[s.Heroes.Length];
            for (int i = 0; i < all.Length; i++)
            {
                var h = s.Heroes[i];
                var t = all[i] = new TeamHero { ModeTicks = 10000 };
                var unit = HeroSystem.HeroUnit(s, h);
                var slot = TeamComps.SlotFor(s, d, h.Owner, h.Slot) ?? (table ? roster[h.Slot] : null);
                if (slot != null)
                {
                    int def = HeroDefIndex(d, slot.hero);
                    if (def >= 0)
                    {
                        h.Def = def;
                        h.Lane = SeatSystem.Active(s) ? Lanes.Nth(s, h.Owner, h.Slot) : LaneRoles.OnMap(s.Map, slot.lane, h.Slot); // maps round: layouts with fewer lanes
                        t.Roams = slot.roams;
                        if (unit != null)
                        {
                            var u = d.heroes[def].unit;
                            unit.Lane = h.Lane;
                            unit.CooldownTicks = u.cooldownTicks > 1 ? u.cooldownTicks : 1;
                            HeroSystem.ApplyLevel(d, h, unit);
                            unit.Hp = unit.MaxHp;
                        }
                    }
                }
                t.LastHp = unit == null ? 0 : unit.Hp;
                t.QuietTicks = rules.recallQuietTicks;
            }
            s.Team.Heroes = all;
        }

        /// <summary>Runs once per tick at this system's place in the tick order (see Match.Tick).</summary>
        internal static void Step(MatchState s, GameDefs d)
        {
            TeamComps.Step(s, d);
            Abilities.CountDown(s);
            TrackHits(s, d);
            bool lanes = s.Map.Lanes.Length > 0;
            if (Blind.On(s)) DecideBlind(s, d);
            else
            {
                if (lanes) LanePressure.Measure(s, d);
                foreach (var h in s.Heroes) HeroAi.Decide(s, d, h);
            }
            TrainingSystem.Steer(s, d); // tutorial: heroes stay in the scene
            if (lanes) CountDownRecalls(s);
            if (lanes) PlazaHeal(s, d);
            Abilities.Fire(s, d);
            for (int i = 0; i < s.Heroes.Length && i < s.Team.Heroes.Length; i++)
            {
                var u = HeroSystem.HeroUnit(s, s.Heroes[i]);
                if (u != null) s.Team.Heroes[i].LastHp = u.Hp;
            }
        }

        // Blind bots: every hero, whoever's side it is on, decides on what its side knows. The lanes' needs others read
        // (the heroes' chat) are then what each side knows of them too.
        static void DecideBlind(MatchState s, GameDefs d)
        {
            foreach (var side in s.Blind.Sides)
            {
                var v = Blind.For(s, d, side.Seat);
                Blind.MeasureLanes(v, d);
                LanePressure.Take(s, v, side.Seat);
            }
            foreach (var h in s.Heroes) HeroAi.Decide(Blind.Last(s, d, h.Owner), d, h);
        }

        // A hit is a drop in hp since the last reading: it ends the hero's quiet, pauses the plaza heal and breaks a
        // recall channel.
        static void TrackHits(MatchState s, GameDefs d)
        {
            int pause = d.team == null ? 0 : d.team.plazaHealPauseTicks;
            for (int i = 0; i < s.Heroes.Length && i < s.Team.Heroes.Length; i++)
            {
                var t = s.Team.Heroes[i];
                var u = HeroSystem.HeroUnit(s, s.Heroes[i]);
                if (u == null) continue;
                if (u.Hp < t.LastHp)
                {
                    t.QuietTicks = 0;
                    if (s.Map.Lanes.Length > 0) { t.PlazaPause = pause; t.RecallTicks = 0; }
                }
                else if (t.QuietTicks < 10000) t.QuietTicks++;
            }
        }

        // The recall channel: a hero in Recall counts down; at 0 MovementSystem moves it to HeroRoute.ArrivalPoint this
        // tick.
        static void CountDownRecalls(MatchState s)
        {
            for (int i = 0; i < s.Heroes.Length && i < s.Team.Heroes.Length; i++)
            {
                var t = s.Team.Heroes[i];
                if (s.Heroes[i].Mode != HeroMode.Recall || t.RecallTicks <= 0) continue;
                if (--t.RecallTicks == 0) t.RecallArrive = true;
            }
        }

        // A hero in Heal on its plaza gains plazaHealPercentPerMinute of max hp a minute (remainder carried), on top of
        // regeneration; after a hit it waits plazaHealPauseTicks first.
        static void PlazaHeal(MatchState s, GameDefs d)
        {
            if (d.team == null) return;
            for (int i = 0; i < s.Heroes.Length && i < s.Team.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                var t = s.Team.Heroes[i];
                if (t.PlazaPause > 0) { t.PlazaPause--; continue; }
                var u = HeroSystem.HeroUnit(s, h);
                if (u == null || h.Mode != HeroMode.Heal || !HeroRoute.OnPlaza(s, d, h.Owner, u.Pos)) continue;
                if (u.Hp >= u.MaxHp) { t.PlazaRemainder = 0; continue; }
                long numerator = (long)u.MaxHp * d.team.plazaHealPercentPerMinute + t.PlazaRemainder;
                const long divisor = 100 * 600;
                long hp = u.Hp + numerator / divisor;
                t.PlazaRemainder = (int)(numerator % divisor);
                if (hp >= u.MaxHp) { hp = u.MaxHp; t.PlazaRemainder = 0; }
                u.Hp = (int)hp;
            }
        }

        /// <summary>How much the owner's lane needs help this tick (see <see cref="LanePressure"/>); 0 off the table.</summary>
        public static int LaneNeed(MatchState s, int owner, int lane) { return LanePressure.Need(s, owner, lane); }

        /// <summary>Where the lane's fight is this tick: the counted enemy nearest the owner's front structure.</summary>
        public static Vec2i FightAt(MatchState s, int owner, int lane) { return LanePressure.FightAt(s, owner, lane); }

        /// <summary>
        /// Extra damage percent for this attacker: 0 for a hero; for a creep, bondDamagePercent if any living hero of
        /// its team counts it as bonded and near, else 0. It never stacks.
        /// </summary>
        public static int AttackBonusPercent(MatchState s, GameDefs d, Unit attacker)
        {
            if (attacker == null || attacker.IsHero || d.team == null || d.team.bondDamagePercent <= 0) return 0;
            if (attacker.Owner < 0 || attacker.Owner >= s.Players.Length) return 0;
            int first = Teams.First(s, attacker.Owner);
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = s.Heroes[first + slot];
                var hu = HeroSystem.HeroUnit(s, h);
                if (hu != null && Bonds.Counts(s, d, h, hu, attacker)) return d.team.bondDamagePercent;
            }
            return 0;
        }

        /// <summary>Adds a hit's damage to that hero's Dealt, saturating at int.MaxValue.</summary>
        internal static void NoteDealt(MatchState s, Unit hero, int damage)
        {
            var t = Of(s, Teams.Of(s, hero));
            if (t == null || damage <= 0) return;
            long sum = (long)t.Dealt + damage;
            t.Dealt = sum > int.MaxValue ? int.MaxValue : (int)sum;
        }

        /// <summary>Applies the command if it is this stream's and returns true; returns false for any other. An invalid command of its own is ignored, never thrown on.</summary>
        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            return false;
        }

        /// <summary>Adds all of this stream's mutable state to the match checksum.</summary>
        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var all = s.Team.Heroes;
            h.Add(all.Length);
            foreach (var t in all)
            {
                h.Add(t.AbilityCooldown); h.Add(t.RecallTicks); h.Add(t.LastHp); h.Add(t.QuietTicks);
                h.Add(t.PlazaRemainder); h.Add(t.PlazaPause); h.Add(t.FollowId); h.Add(t.Dealt); h.Add(t.BlockedBy); h.Add(t.BlockedWait);
                h.Add(t.ModeTicks);
                h.Add(t.RecallArrive); h.Add(t.HasWalk); h.Add(t.Roams);
                h.Add(t.WalkTo.X); h.Add(t.WalkTo.Y);
                h.Add(t.Kills); h.Add(t.Assists); h.Add(t.LastKiller);
                h.Add(t.HitTick.Length); foreach (int k in t.HitTick) h.Add(k);
                h.Add(t.Deaths);
            }
            foreach (var u in s.Units) h.Add(u.StunTicks);
            TeamComps.Checksum(s, ref h);
        }

        static readonly string[] AbilityKinds = { "Burst", "Hymn", "Chain", "Stun", "Ambush", "Lasso", "Demolish" };
        static readonly string[] BondKinds = { "Trait", "Row", "Unit" };
        static readonly string[] Rows = { "Front", "Middle", "Back" };

        /// <summary>Adds one message per fault in <c>d.team</c>. Errors must start with <c>team.</c> so a missing block can be told from a real fault.</summary>
        internal static void Validate(GameDefs d, List<string> errors)
        {
            var t = d.team;
            var roster = t.badlandsRoster;
            if (roster != null && roster.Count != 0)
            {
                if (roster.Count != RosterSize)
                    errors.Add("team.badlandsRoster has " + roster.Count + " slots; it needs " + RosterSize + " or none");
                for (int i = 0; i < roster.Count; i++)
                {
                    var r = roster[i];
                    if (HeroDefIndex(d, r.hero) < 0)
                        errors.Add("team.badlandsRoster[" + i + "].hero '" + r.hero + "' is not a hero");
                    if (r.lane < 0 || r.lane > 2)
                        errors.Add("team.badlandsRoster[" + i + "].lane is " + r.lane + "; it must be 0..2");
                }
            }

            var scores = t.optionScores;
            if (scores == null || scores.Count != OptionCount)
                errors.Add("team.optionScores needs exactly " + OptionCount + " values");
            else
            {
                foreach (int v in scores) if (v < 0) { errors.Add("team.optionScores must not be negative"); break; }
                if (t.rotateScoreCap >= scores[(int)HeroMode.Fight])
                    errors.Add("team.rotateScoreCap " + t.rotateScoreCap + " must be below the Fight score " + scores[(int)HeroMode.Fight]);
            }

            NotNegative(t.bondDamagePercent, "bondDamagePercent", errors);
            NotNegative(t.bondRadius, "bondRadius", errors);
            NotNegative(t.recallChannelTicks, "recallChannelTicks", errors);
            NotNegative(t.recallQuietTicks, "recallQuietTicks", errors);
            NotNegative(t.recallSafeRange, "recallSafeRange", errors);
            NotNegative(t.plazaRadius, "plazaRadius", errors);
            NotNegative(t.plazaHealPercentPerMinute, "plazaHealPercentPerMinute", errors);
            NotNegative(t.plazaHealPauseTicks, "plazaHealPauseTicks", errors);
            NotNegative(t.threatRange, "threatRange", errors);
            NotNegative(t.rotateRange, "rotateRange", errors);
            NotNegative(t.rotateMinNeedRoamer, "rotateMinNeedRoamer", errors);
            NotNegative(t.rotateMinNeedLaner, "rotateMinNeedLaner", errors);
            NotNegative(t.huntSeekRange, "huntSeekRange", errors);
            NotNegative(t.defendReachTiles, "defendReachTiles", errors);
            NotNegative(t.towerLookAhead, "towerLookAhead", errors);
            NotNegative(t.walkLookAhead, "walkLookAhead", errors);
            NotNegative(t.followGap, "followGap", errors);
            NotNegative(t.rotateNeedScore, "rotateNeedScore", errors);
            NotNegative(t.rotateScoreCap, "rotateScoreCap", errors);
            NotNegative(t.diveHeroes, "diveHeroes", errors);
            NotNegative(t.diveReach, "diveReach", errors);
            NotNegative(t.diveHpPercent, "diveHpPercent", errors);

            var heroes = d.heroes ?? new List<HeroDef>();
            foreach (var h in heroes)
            {
                var a = h.ability;
                if (a == null || string.IsNullOrEmpty(a.kind))
                    errors.Add("team.hero '" + h.id + "' has no ability");
                else
                {
                    if (Array.IndexOf(AbilityKinds, a.kind) < 0)
                        errors.Add("team.hero '" + h.id + "' ability has unknown kind '" + a.kind + "'");
                    if (a.cooldownTicks < 1)
                        errors.Add("team.hero '" + h.id + "' ability cooldownTicks is " + a.cooldownTicks + "; it must be at least 1");
                    if (a.range < 0 || a.radius < 0 || a.targets < 0 || a.damage < 0 || a.heal < 0 || a.stunTicks < 0
                        || a.belowPercent < 0 || a.quietTicks < 0 || a.bondPercent < 0 || a.bondExtraTargets < 0 || a.bondCap < 0)
                        errors.Add("team.hero '" + h.id + "' ability has a negative number");
                }

                var b = h.bond;
                if (b == null || string.IsNullOrEmpty(b.kind))
                    errors.Add("team.hero '" + h.id + "' has no bond");
                else if (Array.IndexOf(BondKinds, b.kind) < 0)
                    errors.Add("team.hero '" + h.id + "' bond has unknown kind '" + b.kind + "'");
                else if (b.kind == "Trait" && DefIndex.Trait(d, b.id) < 0)
                    errors.Add("team.hero '" + h.id + "' bond has unknown trait '" + b.id + "'");
                else if (b.kind == "Unit" && DefIndex.Unit(d, b.id) < 0)
                    errors.Add("team.hero '" + h.id + "' bond has unknown unit '" + b.id + "'");
                else if (b.kind == "Row" && Array.IndexOf(Rows, b.id) < 0)
                    errors.Add("team.hero '" + h.id + "' bond has unknown row '" + b.id + "'");
            }
        }

        static void NotNegative(int value, string field, List<string> errors)
        {
            if (value < 0) errors.Add("team." + field + " is " + value + "; it must not be negative");
        }

        static int HeroDefIndex(GameDefs d, string id)
        {
            if (d.heroes == null || string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < d.heroes.Count; i++)
                if (d.heroes[i].id == id) return i;
            return -1;
        }
    }
}
