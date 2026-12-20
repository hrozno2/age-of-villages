using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// A player's say in the next rounds: how many of its heroes the objective pulls out of lane (0..team size; -1 goes
    /// back to the defs' number). Ignored when the match has no objective.
    /// </summary>
    public sealed class SetObjectiveCommit : Command
    {
        public int Heroes;
    }

    /// <summary>
    /// Map objectives and small random events (objectives lane). Off unless the match setup names an objective
    /// (<see cref="MatchSetup.Objective"/>: an id from objectives.json, "random" to roll one from the seed, or "events"
    /// for the random events alone) and <see cref="ObjectiveDefs.Shipped"/> is loaded, and only on a map with lanes.
    /// A match that is off plays, checksums and saves exactly as before.
    /// <para>Rounds: the first starts at timing.firstStartTicks, announced warningTicks before it, then one every
    /// repeatTicks. While a round is warned or fought, contest.heroes heroes a side (the nearest when it is announced)
    /// leave their lanes for it (see <see cref="ObjectiveAi"/>). The winner's reward grows rewardStepPercent a round. A
    /// reward always serves the heroes and the push (stronger waves, blinded towers, gold, a hired gun, a stampede, the
    /// relic's shot, which never takes a structure below machineFloorPercent): no round ends the game by itself.</para>
    /// <para>Its own generator (seeded from the match seed) draws everything, so the match's Rng is never touched.</para>
    /// </summary>
    public static class ObjectiveSystem
    {
        /// <summary>The setup value that rolls an objective from the seed.</summary>
        public const string Random = "random";
        /// <summary>The setup value for random events with no objective.</summary>
        public const string EventsOnly = "events";
        /// <summary>The setup value for big fights: a different objective each round (see <see cref="ObjectiveState.Rotates"/>).</summary>
        public const string Fights = "fights";

        public static ObjectiveKind KindOf(string kind)
        {
            switch (kind)
            {
                case "wells": return ObjectiveKind.Wells;
                case "wagon": return ObjectiveKind.Wagon;
                case "storm": return ObjectiveKind.Storm;
                case "outlaw": return ObjectiveKind.Outlaw;
                case "relic": return ObjectiveKind.Relic;
                case "herd": return ObjectiveKind.Herd;
                default: return ObjectiveKind.None;
            }
        }

        /// <summary>Called at the end of CreateState.</summary>
        internal static void Init(MatchState s, GameDefs d, MatchSetup setup)
        {
            var st = s.Objective;
            var defs = ObjectiveDefs.Shipped;
            string id = setup != null ? setup.Objective : null;
            if (defs == null || string.IsNullOrEmpty(id) || !LaneRoutes.Active(s) || SeatSystem.Active(s)) return; // the rounds are for two towns
            st.Rng = ((uint)setup.Seed * 2654435761u) ^ 0x0B1EC7u;
            if (st.Rng == 0) st.Rng = 1;
            int index;
            bool rotates = id == Fights;
            if (rotates) index = -1;
            else if (id == Random) index = defs.objectives.Count > 0 ? st.Next(defs.objectives.Count) : -1;
            else if (id == EventsOnly) index = -1;
            else { index = defs.IndexOf(id); if (index < 0) return; }
            st.On = true;
            st.Objective = index;
            st.Rotates = rotates;
            if (rotates) { Draw(s, defs); index = st.Objective; }
            st.Phase = index >= 0 ? ObjectivePhase.Idle : ObjectivePhase.Off;
            st.NextStart = Timing(s).firstStartTicks;
            st.HeroCooldown = new int[s.Heroes.Length];
            st.SeenUnitId = s.NextEntityId - 1;
            st.EventsOn = defs.events != null && defs.events.count > 0 && defs.events.kinds != null && defs.events.kinds.Count > 0;
            if (st.EventsOn) RandomEvents.Plan(s, d, defs);
        }

        // Big fights: the next round's objective and site. A fresh bag holds every objective the map fits, shuffled, and never
        // starts with the one just fought.
        internal static void Draw(MatchState s, ObjectiveDefs defs)
        {
            var st = s.Objective;
            if (st.Bag.Count == 0)
            {
                for (int i = 0; i < defs.objectives.Count; i++) if (defs.Fits(s.Map, i)) st.Bag.Add(i);
                for (int i = 0; i < st.Bag.Count; i++)
                {
                    int j = i + st.Next(st.Bag.Count - i);
                    int t = st.Bag[i]; st.Bag[i] = st.Bag[j]; st.Bag[j] = t;
                }
                if (st.Bag.Count > 1 && st.Bag[0] == st.Last) { st.Bag.RemoveAt(0); st.Bag.Add(st.Last); }
            }
            st.Objective = st.Bag.Count > 0 ? st.Bag[0] : -1;
            if (st.Bag.Count > 0) st.Bag.RemoveAt(0);
            st.NextSite = -1;
            if (st.Objective >= 0 && KindOf(defs.objectives[st.Objective].kind) == ObjectiveKind.Outlaw) st.NextSite = st.Next(defs.objectives[st.Objective].sites.Count);
        }

        /// <summary>Whether a round is still to come, being warned of or being fought.</summary>
        public static bool MoreToCome(MatchState s)
        {
            if (Current(s) == null || s.Objective.Phase == ObjectivePhase.Off) return false;
            int last = Timing(s).lastStartTicks;
            return s.Objective.Phase != ObjectivePhase.Idle || last <= 0 || s.Objective.NextStart <= last;
        }

        /// <summary>
        /// Big fights: whether the next ticks are clear of a fight, from its warning until it is settled. The map's own events
        /// and trains ask before they start, so nothing else lands on a fight. Always true in a match without big fights.
        /// </summary>
        public static bool Clear(MatchState s, int ticks)
        {
            var st = s.Objective;
            if (!st.On || !st.Rotates || ObjectiveDefs.Shipped == null || !MoreToCome(s)) return true;
            return st.Phase == ObjectivePhase.Idle && s.Tick + ticks < st.NextStart - Timing(s).warningTicks;
        }

        /// <summary>Where the round is, or where the next one will be (the middle of its way for the wagon and the herd).</summary>
        public static Vec2i Place(MatchState s)
        {
            var o = Current(s);
            if (o == null) return default(Vec2i);
            var st = s.Objective;
            if (st.Zones.Count > 0 && (st.Phase == ObjectivePhase.Warning || st.Phase == ObjectivePhase.Active)) return st.Zones[0].Pos;
            if (KindOf(o.kind) != ObjectiveKind.Wagon) return ObjectiveSites.At(s.Map, SiteAhead(s, o));
            var a = ObjectiveSites.At(s.Map, o.sites[0]);
            var b = ObjectiveSites.At(s.Map, o.sites[Math.Min(1, o.sites.Count - 1)]);
            return new Vec2i((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        }

        static ObjectiveSiteDef SiteAhead(MatchState s, ObjectiveDef o) { int k = s.Objective.NextSite; return o.sites[k >= 0 && k < o.sites.Count ? k : 0]; }

        /// <summary>The place of the current or next round in words.</summary>
        public static string PlaceName(MatchState s)
        {
            var o = Current(s);
            if (o == null) return "";
            var site = SiteAhead(s, o);
            return !string.IsNullOrEmpty(site.place) ? site.place : o.place ?? "";
        }

        /// <summary>The slots (bits) a side sends when it rides with n heroes: the nearest to the place, those on Guard last, ties to the lower slot.</summary>
        public static int Riders(MatchState s, int player, int n)
        {
            var at = Place(s);
            int sent = 0, first = Teams.First(s, player);
            for (int k = 0; k < n; k++)
            {
                int pick = -1;
                long best = 0;
                for (int slot = 0; slot < s.TeamSize; slot++)
                {
                    if ((sent & (1 << slot)) != 0) continue;
                    var h = s.Heroes[first + slot];
                    var u = HeroAt(s, h.Index);
                    // A dead hero counts as at home: it joins when it is back.
                    long dist = u != null ? Geo.DistSq(u.Pos, at) : Geo.DistSq(Geo.TileCenter(s.Map.TownHalls[player]), at);
                    if (s.Objective.Rotates && h.Focus == HeroFocus.Guard) dist += long.MaxValue / 4;
                    if (pick >= 0 && dist >= best) continue;
                    pick = slot; best = dist;
                }
                if (pick >= 0) sent |= 1 << pick;
            }
            return sent;
        }

        /// <summary>Whether this match has objectives or events at all.</summary>
        public static bool On(MatchState s) { return s.Objective != null && s.Objective.On && ObjectiveDefs.Shipped != null; }

        /// <summary>The match's objective, or null (off, or events only).</summary>
        public static ObjectiveDef Current(MatchState s)
        {
            if (!On(s) || s.Objective.Objective < 0 || s.Objective.Objective >= ObjectiveDefs.Shipped.objectives.Count) return null;
            return ObjectiveDefs.Shipped.objectives[s.Objective.Objective];
        }

        public static ObjectiveKind CurrentKind(MatchState s)
        {
            var o = Current(s);
            return o == null ? ObjectiveKind.None : KindOf(o.kind);
        }

        /// <summary>Ticks until the next round starts (0 while one is on, or none is coming).</summary>
        public static int TicksToNext(MatchState s)
        {
            if (Current(s) == null || s.Objective.Phase == ObjectivePhase.Active || s.Objective.Phase == ObjectivePhase.Off) return 0;
            return Math.Max(0, s.Objective.NextStart - s.Tick);
        }

        /// <summary>Ticks the current round may still run (0 unless one is on).</summary>
        public static int TicksLeft(MatchState s)
        {
            if (Current(s) == null || s.Objective.Phase != ObjectivePhase.Active) return 0;
            return Math.Max(0, s.Objective.EndsAt - s.Tick);
        }

        /// <summary>The reward percent of round n (1 first): 100 plus rewardStepPercent a round after the first, capped.</summary>
        public static int RewardPercent(ObjectiveDefs defs, int round) { return RewardPercent(defs.timing, round); }

        /// <summary>The reward percent of the match's round n on its own clock.</summary>
        public static int RewardPercent(MatchState s, int round) { return RewardPercent(Timing(s), round); }

        /// <summary>The clock this match's rounds run on.</summary>
        public static ObjectiveTiming Timing(MatchState s) { return s.Objective.Rotates ? ObjectiveDefs.Shipped.fights : ObjectiveDefs.Shipped.timing; }

        public static int RewardPercent(ObjectiveTiming t, int round)
        {
            int p = (t.firstRewardPercent > 0 ? t.firstRewardPercent : 100) + t.rewardStepPercent * Math.Max(0, round - 1);
            return t.maxRewardPercent > 0 ? Math.Min(p, t.maxRewardPercent) : p;
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            var st = s.Objective;
            if (!st.On) return;
            var defs = ObjectiveDefs.Shipped;
            if (defs == null) return;
            CacheHeroes(s);
            for (int i = 0; i < st.HeroCooldown.Length; i++) if (st.HeroCooldown[i] > 0) st.HeroCooldown[i]--;
            BoostNewCreeps(s);
            StepEffects(s, d);
            for (int i = 0; i < st.Spawned.Count; i++) if (st.Spawned[i].Ticks > 0) st.Spawned[i].Ticks--;
            if (st.Objective >= 0) ObjectiveRounds.Step(s, d, defs);
            if (st.EventsOn) RandomEvents.Step(s, d, defs);
            for (int i = st.Spawned.Count - 1; i >= 0; i--)
                if (UnitById(s, st.Spawned[i].UnitId) == null) st.Spawned.RemoveAt(i); // dead, or its time ran out
        }

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            if (!(c is SetObjectiveCommit oc)) return false;
            var st = s.Objective;
            if (!st.On || c.Player < 0 || c.Player > 1) return true;
            if (oc.Heroes < -1 || oc.Heroes > s.TeamSize) return true;
            if (st.Rotates && st.Phase == ObjectivePhase.Active) return true; // who rides is settled when the fight begins
            st.Commit[c.Player] = oc.Heroes;
            // Big fights: the answer to "ride or hold?" counts for the fight being warned of.
            if (st.Rotates && st.Phase == ObjectivePhase.Warning) st.Sent[c.Player] = Riders(s, c.Player, HeroesSent(s, c.Player));
            return true;
        }

        /// <summary>Heroes the side sends to a round: its player's choice, else the objective's number, else contest.heroes.</summary>
        public static int HeroesSent(MatchState s, int player)
        {
            var o = Current(s);
            if (o == null) return 0;
            int commit = s.Objective.Commit[player];
            if (commit >= 0) return Math.Min(commit, s.TeamSize);
            return Riding(s);
        }

        /// <summary>Heroes a side sends when it rides and its player named no number: the objective's, else contest.heroes.</summary>
        public static int Riding(MatchState s)
        {
            var o = Current(s);
            return o == null ? 0 : Math.Min(o.heroes > 0 ? o.heroes : ObjectiveDefs.Shipped.contest.heroes, s.TeamSize);
        }

        // ---------------- hooks the shared systems call ----------------

        /// <summary>CombatSystem: an attack's damage after the objectives' effects (stronger or thirsty waves, a paid posse).</summary>
        public static int Damage(MatchState s, GameDefs d, Unit u, int damage, bool building)
        {
            var st = s.Objective;
            if (!st.On || damage <= 0 || st.Effects.Count == 0 || u.Owner < 0 || u.Owner > 1) return damage;
            int sum = 0;
            for (int i = 0; i < st.Effects.Count; i++)
            {
                var e = st.Effects[i];
                if (e.Player != u.Owner) continue;
                if (e.Kind == ObjectiveEffectKind.CreepBoost && !u.IsHero) sum += e.Percent;
                else if (e.Kind == ObjectiveEffectKind.Thirst && !u.IsHero) sum -= e.Percent;
                else if (e.Kind == ObjectiveEffectKind.HeroDamage && u.IsHero) sum += e.Percent;
            }
            if (sum == 0) return damage;
            if (sum < -90) sum = -90;
            return Math.Max(1, (int)((long)damage * (100 + sum) / 100));
        }

        /// <summary>CombatSystem: a tower's shot after the storm (the blinded side's towers hit less).</summary>
        public static int TowerShot(MatchState s, GameDefs d, Building b, int damage)
        {
            var st = s.Objective;
            if (!st.On || damage <= 0 || st.Effects.Count == 0) return damage;
            int blind = 0;
            for (int i = 0; i < st.Effects.Count; i++)
            {
                var e = st.Effects[i];
                if (e.Kind == ObjectiveEffectKind.TowerBlind && e.Player == b.Owner) blind = Math.Max(blind, e.Percent);
            }
            if (blind == 0) return damage;
            return Math.Max(1, (int)((long)damage * (100 - Math.Min(90, blind)) / 100));
        }

        /// <summary>Whether the player's towers are blinded now (for the view).</summary>
        public static bool Blinded(MatchState s, int player)
        {
            if (!On(s)) return false;
            foreach (var e in s.Objective.Effects) if (e.Kind == ObjectiveEffectKind.TowerBlind && e.Player == player) return true;
            return false;
        }

        /// <summary>CombatSystem, before the queued damage lands: the outlaw's shot and the units whose time is up.</summary>
        internal static void Combat(MatchState s, GameDefs d, int[] unitDamage)
        {
            var st = s.Objective;
            if (!st.On) return;
            if (st.Phase == ObjectivePhase.Active && CurrentKind(s) == ObjectiveKind.Outlaw) ObjectiveRounds.OutlawShoots(s, d, unitDamage);
            for (int k = 0; k < st.Spawned.Count; k++)
            {
                if (st.Spawned[k].Ticks > 0) continue;
                for (int i = 0; i < s.Units.Count; i++)
                    if (s.Units[i].Id == st.Spawned[k].UnitId && s.Units[i].Hp > 0) { unitDamage[i] += s.Units[i].Hp; break; }
            }
        }

        /// <summary>MovementSystem, after each unit's move: a sandstorm keeps only part of the step.</summary>
        public static void Drag(MatchState s, Unit u, Vec2i was)
        {
            var st = s.Objective;
            if (!st.On || st.Effects.Count == 0) return;
            int slow = 0;
            for (int i = 0; i < st.Effects.Count; i++)
                if (st.Effects[i].Kind == ObjectiveEffectKind.Slow) slow = Math.Max(slow, st.Effects[i].Percent);
            if (slow <= 0) return;
            int keep = 100 - Math.Min(90, slow);
            u.Pos = new Vec2i(was.X + (int)((long)(u.Pos.X - was.X) * keep / 100), was.Y + (int)((long)(u.Pos.Y - was.Y) * keep / 100));
        }

        // ---------------- effects ----------------

        internal static void AddEffect(MatchState s, ObjectiveEffectKind kind, int player, int ticks, int percent)
        {
            if (ticks <= 0) return;
            s.Objective.Effects.Add(new ObjectiveEffect { Kind = kind, Player = player, Ticks = ticks, Percent = percent });
        }

        static void StepEffects(MatchState s, GameDefs d)
        {
            var st = s.Objective;
            for (int i = 0; i < st.Effects.Count; i++)
            {
                var e = st.Effects[i];
                if (e.Kind == ObjectiveEffectKind.FastRespawn)
                    foreach (var h in s.Heroes)
                        if (h.Mode == HeroMode.Dead && h.RespawnTicks > 1 && (e.Player < 0 || e.Player == h.Owner)) h.RespawnTicks--;
                if (e.Kind == ObjectiveEffectKind.Drought && e.Player >= 0 && e.Ticks > 0)
                {
                    int take = e.Target / e.Ticks;
                    var p = s.Players[e.Player];
                    take = Math.Min(take, Math.Max(0, p.Food));
                    p.Food -= take;
                    e.Target -= e.Target / e.Ticks;
                }
                if (e.Ticks > 0) e.Ticks--;
            }
            st.Effects.RemoveAll(e => e.Ticks <= 0 && e.Kind != ObjectiveEffectKind.Wanted);
        }

        // A wave creep the boosted side fields while the boost lasts comes on with more hp.
        static void BoostNewCreeps(MatchState s)
        {
            var st = s.Objective;
            int seen = st.SeenUnitId;
            if (s.NextEntityId - 1 <= seen) return;
            st.SeenUnitId = s.NextEntityId - 1;
            if (st.Effects.Count == 0) return;
            for (int i = s.Units.Count - 1; i >= 0; i--)
            {
                var u = s.Units[i];
                if (u.Id <= seen) break;
                if (u.IsHero || u.Owner < 0 || u.Owner > 1 || u.Slot < 0) continue;
                int p = 0;
                foreach (var e in st.Effects) if (e.Kind == ObjectiveEffectKind.CreepBoost && e.Player == u.Owner) p = Math.Max(p, e.Percent);
                if (p <= 0) continue;
                if (u.PlainMaxHp == 0) { u.PlainMaxHp = u.MaxHp; u.PlainDamage = u.Damage; }
                u.PlainMaxHp = (int)((long)u.PlainMaxHp * (100 + p) / 100);
                int max = (int)((long)u.MaxHp * (100 + p) / 100);
                u.Hp += max - u.MaxHp;
                u.MaxHp = max;
            }
        }

        // ---------------- helpers ----------------

        // The living hero unit of each hero, read once a tick into the state's cache (not saved, not checksummed).
        static void CacheHeroes(MatchState s)
        {
            var st = s.Objective;
            if (st.HeroUnits == null || st.HeroUnits.Length != s.Heroes.Length) st.HeroUnits = new Unit[s.Heroes.Length];
            var cache = st.HeroUnits;
            for (int i = 0; i < cache.Length; i++) cache[i] = null;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.IsHero && u.Hp > 0 && u.HeroIndex >= 0 && u.HeroIndex < cache.Length && s.Heroes[u.HeroIndex].UnitId == u.Id) cache[u.HeroIndex] = u;
            }
            st.HeroUnitsTick = s.Tick;
        }

        /// <summary>The hero's living unit, from a cache rebuilt once a tick.</summary>
        internal static Unit HeroAt(MatchState s, int index)
        {
            var st = s.Objective;
            if (st.HeroUnits == null || st.HeroUnitsTick != s.Tick || st.HeroUnits.Length != s.Heroes.Length) CacheHeroes(s);
            var u = st.HeroUnits[index];
            return u != null && u.Hp > 0 ? u : null;
        }

        internal static Unit UnitById(MatchState s, int id)
        {
            for (int i = 0; i < s.Units.Count; i++) if (s.Units[i].Id == id) return s.Units[i];
            return null;
        }

        /// <summary>Living heroes of each side within radius (milli-tiles) of the point.</summary>
        internal static void Count(MatchState s, Vec2i at, int radius, out int p0, out int p1)
        {
            p0 = p1 = 0;
            long r = (long)radius * radius;
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var u = HeroAt(s, i);
                if (u == null || Geo.DistSq(u.Pos, at) > r) continue;
                if (u.Owner == 0) p0++; else if (u.Owner == 1) p1++;
            }
        }

        internal static void Emit(MatchState s, ObjectiveEventKind kind, int player, int value, Vec2i pos, int target = -1, int objective = int.MinValue)
        {
            var st = s.Objective;
            st.Add(new ObjectiveEvent
            {
                Tick = s.Tick, Kind = kind, Objective = objective == int.MinValue ? st.Objective : objective,
                Round = st.Round, Player = player, Value = value, Pos = pos, Target = target,
            });
        }

        internal static int Scale(int value, int percent) { return (int)((long)value * percent / 100); }

        internal static long ISqrt(long v)
        {
            if (v <= 0) return 0;
            long r = (long)Math.Sqrt(v);
            while (r * r > v) r--;
            while ((r + 1) * (r + 1) <= v) r++;
            return r;
        }

        internal static Vec2i Lerp(Vec2i a, Vec2i b, int along, int length)
        {
            if (length <= 0) return a;
            return new Vec2i(a.X + (int)((long)(b.X - a.X) * along / length), a.Y + (int)((long)(b.Y - a.Y) * along / length));
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = s.Objective;
            if (!st.On) return;
            h.Add(st.Objective); h.Add(st.EventsOn); h.Add((int)st.Phase); h.Add(st.Round); h.Add(st.NextStart); h.Add(st.EndsAt);
            h.Add((int)st.Rng); h.Add(st.Escort); h.Add(st.Name); h.Add(st.BothHeld); h.Add(st.LastWinner); h.Add(st.SeenUnitId);
            for (int p = 0; p < 2; p++) { h.Add(st.Commit[p]); h.Add(st.Wins[p]); h.Add(st.Sent[p]); h.Add(st.Bar[p]); h.Add(st.Score[p]); }
            if (st.Rotates)
            {
                h.Add(st.Bag.Count); foreach (int b in st.Bag) h.Add(b);
                h.Add(st.NextSite); h.Add(st.Last); h.Add(st.LastPercent); h.Add(st.SettledAt);
            }
            h.Add(st.Zones.Count);
            foreach (var z in st.Zones)
            {
                h.Add(z.Pos.X); h.Add(z.Pos.Y); h.Add(z.Owner); h.Add(z.Progress); h.Add(z.Capturer); h.Add(z.Hp); h.Add(z.MaxHp);
                h.Add(z.Cooldown); h.Add(z.LastHit); h.Add(z.Along); h.Add(z.Length); h.Add(z.From.X); h.Add(z.From.Y); h.Add(z.To.X); h.Add(z.To.Y);
                h.Add(z.Present0); h.Add(z.Present1);
            }
            h.Add(st.Effects.Count);
            foreach (var e in st.Effects) { h.Add((int)e.Kind); h.Add(e.Player); h.Add(e.Ticks); h.Add(e.Percent); h.Add(e.Target); h.Add(e.Mark); h.Add(e.Amount); }
            h.Add(st.Spawned.Count);
            foreach (var x in st.Spawned) { h.Add(x.UnitId); h.Add(x.Ticks); }
            h.Add(st.Schedule.Count);
            foreach (var r in st.Schedule)
            {
                h.Add(r.Kind); h.Add(r.Tick); h.Add(r.Started); h.Add(r.Done); h.Add(r.Ticks); h.Add(r.Player); h.Add(r.Hero); h.Add(r.Item);
                h.Add(r.Pos.X); h.Add(r.Pos.Y); h.Add(r.Progress); h.Add(r.Capturer);
            }
            h.Add(st.HeroCooldown.Length);
            foreach (var c in st.HeroCooldown) h.Add(c);
            h.Add(st.Events.Count); h.Add(st.Dropped);
            foreach (var e in st.Events) { h.Add(e.Tick); h.Add((int)e.Kind); h.Add(e.Objective); h.Add(e.Round); h.Add(e.Player); h.Add(e.Value); h.Add(e.Target); }
        }
    }
}
