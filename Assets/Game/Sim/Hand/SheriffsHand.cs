using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The Sheriff's Hand: four powers a side uses by hand, each an ordinary command (<see cref="UseHand"/>), so saves,
    /// replays and LAN carry them. Patch Up heals its heroes in a circle; Dynamite Drop lands after a fuse both sides
    /// can see; Bugle has the heroes near ride to a mark; Last Round gets a dead hero up at once. It plays only when the
    /// match's setup says so (<see cref="MatchSetup.Hand"/>) on a map with lanes; otherwise nothing here runs and the
    /// checksum is as it was. Ints only; every number is in defs.json's "hand" block.
    /// </summary>
    public static class SheriffsHand
    {
        public static bool Plays(MatchState s) { return s.Hand.On; }

        internal static void Init(MatchState s, GameDefs d, MatchSetup setup)
        {
            if (!setup.Hand || d.hand == null || s.Map.Lanes.Length == 0 || d.heroes == null || d.heroes.Count == 0) return;
            var h = s.Hand;
            int n = s.Players.Length;
            h.On = true;
            h.Cooldown = new int[n * HandState.Powers]; h.Uses = new int[n * HandState.Powers];
            h.BugleTicks = new int[n]; h.Riders = new int[n]; h.BugleAt = new Vec2i[n];
            h.Owed = new int[s.Heroes.Length];
        }

        // ---------------- Read-outs ----------------

        static int Slot(int player, HandPower power) { return player * HandState.Powers + (int)power; }

        static bool Seat(MatchState s, int player) { return s.Hand.On && player >= 0 && player < s.Players.Length; }

        public static int CooldownLeft(MatchState s, int player, HandPower power) { return Seat(s, player) ? s.Hand.Cooldown[Slot(player, power)] : 0; }
        public static int Uses(MatchState s, int player, HandPower power) { return Seat(s, player) ? s.Hand.Uses[Slot(player, power)] : 0; }

        public static int CooldownOf(GameDefs d, HandPower power)
        {
            switch (power)
            {
                case HandPower.PatchUp: return d.hand.patchUp.cooldownTicks;
                case HandPower.Dynamite: return d.hand.dynamite.cooldownTicks;
                case HandPower.Bugle: return d.hand.bugle.cooldownTicks;
                default: return d.hand.lastRound.cooldownTicks;
            }
        }

        /// <summary>The circle the power is aimed with, in milli-tiles (the Bugle's is how far it is heard; Last Round has none).</summary>
        public static int RadiusOf(GameDefs d, HandPower power)
        {
            switch (power)
            {
                case HandPower.PatchUp: return d.hand.patchUp.radius;
                case HandPower.Dynamite: return d.hand.dynamite.radius;
                case HandPower.Bugle: return d.hand.bugle.hearRange;
                default: return 0;
            }
        }

        /// <summary>What Last Round asks for this hero now, whole gold: a base, some a level, and a share of what its items cost.</summary>
        public static int LastRoundPrice(GameDefs d, HeroState h)
        {
            var r = d.hand.lastRound;
            long worth = 0;
            if (d.shop != null && d.shop.items != null)
                for (int i = 0; i < h.Items.Count; i++)
                    if (h.Items[i] >= 0 && h.Items[i] < d.shop.items.Count) worth += d.shop.items[h.Items[i]].price;
            return (int)(r.costGold + (long)r.costGoldPerLevel * h.Level + worth * r.worthPercent / 100);
        }

        /// <summary>Whether the side can see the tile: near one of its living units or its finished, standing buildings.</summary>
        public static bool CanSee(MatchState s, GameDefs d, int player, TilePos t)
        {
            long r = d.hand.sightRange, rSq = r * r;
            var at = Geo.TileCenter(t);
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Owner == player && u.Hp > 0 && Geo.DistSq(u.Pos, at) <= rSq) return true;
            }
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner == player && b.Complete && b.Hp > 0 && Geo.DistSq(MovementSystem.NearestPoint(d, b, at), at) <= rSq) return true;
            }
            return false;
        }

        /// <summary>The dead hero of the player's that would wait longest, or -1: the one Last Round offers first.</summary>
        public static int LongestWait(MatchState s, int player)
        {
            int best = -1, ticks = 0;
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = Teams.At(s, player, slot);
                if (h == null || h.Mode != HeroMode.Dead || h.RespawnTicks <= ticks) continue;
                ticks = h.RespawnTicks; best = slot;
            }
            return best;
        }

        // ---------------- The check every use passes ----------------

        /// <summary>Whether the player may use the power now, at the tile or on the hero in this slot, and if not, why.</summary>
        public static HandResult Check(MatchState s, GameDefs d, int player, HandPower power, TilePos at, int hero)
        {
            if (!Seat(s, player) || power > HandPower.LastRound) return HandResult.NotHere;
            if (s.Hand.Cooldown[Slot(player, power)] > 0) return HandResult.Cooling;
            var p = s.Players[player];
            if (power == HandPower.LastRound)
            {
                var h = Teams.At(s, player, hero);
                if (h == null) return HandResult.NoHero;
                if (h.Mode != HeroMode.Dead || h.UnitId != 0 || h.RespawnTicks <= 0) return HandResult.NotDead;
                return p.Gold < LastRoundPrice(d, h) * 1000L ? HandResult.CannotAfford : HandResult.Ok;
            }
            if (power == HandPower.PatchUp && p.Food < d.hand.patchUp.costFood * 1000L) return HandResult.CannotAfford;
            if (power == HandPower.Dynamite && p.Wood < d.hand.dynamite.costWood * 1000L) return HandResult.CannotAfford;
            if (!s.Map.InBounds(at.X, at.Y)) return HandResult.OutOfMap;
            if (!CanSee(s, d, player, at)) return HandResult.OutOfSight;
            var c = Geo.TileCenter(at);
            if (power == HandPower.PatchUp && !AnyHero(s, player, c, d.hand.patchUp.radius, true)) return HandResult.NobodyHurt;
            if (power == HandPower.Bugle && !AnyHero(s, player, c, d.hand.bugle.hearRange, false)) return HandResult.NobodyHears;
            return HandResult.Ok;
        }

        static bool AnyHero(MatchState s, int player, Vec2i at, long radius, bool hurt)
        {
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.IsHero && u.Owner == player && u.Hp > 0 && (!hurt || u.Hp < u.MaxHp) && Geo.DistSq(u.Pos, at) <= radius * radius) return true;
            }
            return false;
        }

        // ---------------- Using a power ----------------

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            if (!(c is UseHand use)) return false;
            if (Check(s, d, c.Player, use.Power, use.At, use.Hero) != HandResult.Ok) return true;
            var e = new HandEvent { Tick = s.Tick, Player = c.Player, Power = use.Power, At = Geo.TileCenter(use.At) };
            switch (use.Power)
            {
                case HandPower.PatchUp: PatchUp(s, d, e); break;
                case HandPower.Dynamite: Light(s, d, e); break;
                case HandPower.Bugle: Blow(s, d, e); break;
                case HandPower.LastRound: StandUp(s, d, use.Hero, e); break;
            }
            s.Hand.Cooldown[Slot(c.Player, use.Power)] = CooldownOf(d, use.Power);
            s.Hand.Uses[Slot(c.Player, use.Power)]++;
            s.Hand.Add(e);
            return true;
        }

        static void PatchUp(MatchState s, GameDefs d, HandEvent e)
        {
            var r = d.hand.patchUp;
            s.Players[e.Player].Food -= r.costFood * 1000;
            long rSq = (long)r.radius * r.radius;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (!u.IsHero || u.Owner != e.Player || u.Hp <= 0 || u.Hp >= u.MaxHp || Geo.DistSq(u.Pos, e.At) > rSq) continue;
                int heal = (int)Math.Min(u.MaxHp - u.Hp, r.healFlat + (long)u.MaxHp * r.healPercent / 100);
                u.Hp += heal;
                e.Heroes++; e.Amount += heal;
            }
        }

        // The stick leaves the hand: each enemy hero in the mark makes up its mind once, by its own temper.
        static void Light(MatchState s, GameDefs d, HandEvent e)
        {
            var r = d.hand.dynamite;
            s.Players[e.Player].Wood -= r.costWood * 1000;
            var f = new HandFuse { Owner = e.Player, At = e.At, LitTick = s.Tick, BlowTick = s.Tick + r.fuseTicks };
            long rSq = (long)r.radius * r.radius;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (!Target(s, u, e.Player) || !u.IsHero || Geo.DistSq(u.Pos, e.At) > rSq) continue;
                var h = Teams.Of(s, u);
                if (h != null && s.Rng.Next(100) < StepPercent(s, d, h, u)) f.Steppers |= 1 << h.Index;
                e.Heroes++;
            }
            s.Hand.Fuses.Add(f);
        }

        /// <summary>The chance, in percent, that this hero steps out of a Dynamite mark it stands in.</summary>
        public static int StepPercent(MatchState s, GameDefs d, HeroState h, Unit u)
        {
            var r = d.hand.dynamite;
            int pct = r.stepPercent != null && (int)h.Stance < r.stepPercent.Count ? r.stepPercent[(int)h.Stance] : 0;
            var person = MoraleSystem.PersonalityOf(s, d, h);
            if (person != null && r.tempers != null)
                for (int i = 0; i < r.tempers.Count; i++) if (r.tempers[i].id == person.id) pct += r.tempers[i].percent;
            if ((long)u.Hp * 100 < (long)r.weakHpPercent * u.MaxHp) pct += r.weakStepPercent;
            return pct < 0 ? 0 : pct > 100 ? 100 : pct;
        }

        static void Blow(MatchState s, GameDefs d, HandEvent e)
        {
            var r = d.hand.bugle;
            var st = s.Hand;
            long rSq = (long)r.hearRange * r.hearRange;
            int riders = 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (!u.IsHero || u.Owner != e.Player || u.Hp <= 0 || Geo.DistSq(u.Pos, e.At) > rSq) continue;
                riders |= 1 << u.HeroIndex;
                e.Heroes++;
            }
            st.BugleTicks[e.Player] = r.rideTicks;
            st.BugleAt[e.Player] = e.At;
            st.Riders[e.Player] = riders;
        }

        static void StandUp(MatchState s, GameDefs d, int slot, HandEvent e)
        {
            var h = Teams.At(s, e.Player, slot);
            e.Amount = LastRoundPrice(d, h);
            s.Players[e.Player].Gold -= e.Amount * 1000;
            h.RespawnTicks = 0;
            HeroSystem.Spawn(s, d, h);
            s.Hand.Owed[h.Index] = d.hand.lastRound.nextWaitTicks;
            e.Hero = h.Index; e.Heroes = 1;
            var u = HeroSystem.HeroUnit(s, h);
            if (u != null) e.At = u.Pos;
        }

        // ---------------- The tick ----------------

        internal static void Step(MatchState s, GameDefs d)
        {
            var h = s.Hand;
            if (!h.On) return;
            for (int i = 0; i < h.Cooldown.Length; i++) if (h.Cooldown[i] > 0) h.Cooldown[i]--;
            for (int p = 0; p < h.BugleTicks.Length; p++)
                if (h.BugleTicks[p] > 0 && --h.BugleTicks[p] == 0) h.Riders[p] = 0;
            for (int i = 0; i < h.Blasts.Count; i++) h.Add(h.Blasts[i]);
            for (int i = 0; i < h.BlastHeroes.Count; i += 2)
                if (s.Heroes[h.BlastHeroes[i]].Mode == HeroMode.Dead) h.Blasts[h.BlastHeroes[i + 1]].Killed++;
            h.Blasts.Clear();
            h.BlastHeroes.Clear();
        }

        // A unit the player's dynamite hurts: the other side's heroes and fighters, never a wild monster.
        static bool Target(MatchState s, Unit u, int player)
        {
            return u.Hp > 0 && u.Owner >= 0 && u.Owner < s.Players.Length && Sides.Hostile(s, u.Owner, player);
        }

        /// <summary>The health the blast takes from this unit.</summary>
        public static int BlastDamage(GameDefs d, Unit u)
        {
            var r = d.hand.dynamite;
            return (int)(u.IsHero ? r.heroFlat + (long)u.MaxHp * r.heroPercent / 100 : r.fighterFlat + (long)u.MaxHp * r.fighterPercent / 100);
        }

        /// <summary>Called by CombatSystem with the tick's damage by unit: every fuse that has burnt down adds its blast.</summary>
        internal static void Blast(MatchState s, GameDefs d, int[] damage)
        {
            var h = s.Hand;
            if (h.Fuses.Count == 0) return;
            long rSq = (long)d.hand.dynamite.radius * d.hand.dynamite.radius;
            for (int f = 0; f < h.Fuses.Count; f++)
            {
                var fuse = h.Fuses[f];
                if (s.Tick < fuse.BlowTick) continue;
                var e = new HandEvent { Tick = s.Tick, Player = fuse.Owner, Kind = HandEventKind.Blast, Power = HandPower.Dynamite, At = fuse.At };
                for (int i = 0; i < s.Units.Count; i++)
                {
                    var u = s.Units[i];
                    if (!Target(s, u, fuse.Owner) || Geo.DistSq(u.Pos, fuse.At) > rSq) continue;
                    damage[i] += BlastDamage(d, u);
                    if (!u.IsHero) { e.Amount++; continue; }
                    e.Heroes++;
                    h.BlastHeroes.Add(u.HeroIndex); h.BlastHeroes.Add(h.Blasts.Count);
                }
                h.Blasts.Add(e);
                h.Fuses.RemoveAt(f--);
            }
        }

        // ---------------- The heroes ----------------

        /// <summary>A hero that made up its mind to step out of a Dynamite mark, once it has noticed it: the way out.</summary>
        internal static bool StepOut(MatchState s, GameDefs d, Unit u, HeroState h, out Vec2i to)
        {
            to = u.Pos;
            var fuses = s.Hand.Fuses;
            if (fuses.Count == 0 || h.Mode == HeroMode.Recall) return false;
            var r = d.hand.dynamite;
            long edge = (long)r.radius + r.stepMargin;
            for (int i = 0; i < fuses.Count; i++)
            {
                var f = fuses[i];
                if ((f.Steppers & (1 << h.Index)) == 0 || s.Tick < f.LitTick + r.noticeTicks || Geo.DistSq(u.Pos, f.At) >= edge * edge) continue;
                // Straight away from the middle; from the very middle, toward its own hall.
                long dx = u.Pos.X - f.At.X, dy = u.Pos.Y - f.At.Y;
                if (dx == 0 && dy == 0) { var hall = Defence.HallCentre(s, d, u.Owner); dx = hall.X - u.Pos.X; dy = hall.Y - u.Pos.Y; }
                long far = Math.Max(1, Math.Max(Math.Abs(dx), Math.Abs(dy)));
                to = new Vec2i((int)(f.At.X + dx * 2 * edge / far), (int)(f.At.Y + dy * 2 * edge / far));
                return true;
            }
            return false;
        }

        /// <summary>Whether a bugle has this hero on the road and not there yet: it rides past what it could shoot at.</summary>
        internal static bool Riding(MatchState s, GameDefs d, HeroState h, Unit u)
        {
            if (!Hears(s, h)) return false;
            long r = d.hand.bugle.arriveRange;
            return Geo.DistSq(u.Pos, s.Hand.BugleAt[h.Owner]) > r * r;
        }

        static bool Hears(MatchState s, HeroState h)
        {
            return s.Hand.On && s.Hand.BugleTicks[h.Owner] > 0 && (s.Hand.Riders[h.Owner] & (1 << h.Index)) != 0;
        }

        /// <summary>
        /// Whether a bugle steers this hero now and toward which point; never over the scorer's Retreat, Recall, Heal or
        /// Defend, as a team call.
        /// </summary>
        public static bool Steer(MatchState s, HeroState h, HeroMode picked, out HeroMode mode, out Vec2i to)
        {
            mode = picked;
            to = default(Vec2i);
            if (!Hears(s, h) || picked == HeroMode.Retreat || picked == HeroMode.Recall || picked == HeroMode.Heal || picked == HeroMode.Defend) return false;
            mode = HeroMode.Group;
            to = s.Hand.BugleAt[h.Owner];
            return true;
        }

        /// <summary>A hero fell: the wait it owes for its Last Round is added to this one.</summary>
        internal static void HeroDown(MatchState s, HeroState h)
        {
            if (!s.Hand.On || s.Hand.Owed[h.Index] <= 0) return;
            h.RespawnTicks += s.Hand.Owed[h.Index];
            s.Hand.Owed[h.Index] = 0;
        }

        // ---------------- Checksum, defs ----------------

        internal static void Checksum(MatchState s, ref Match.Fnv c)
        {
            var h = s.Hand;
            if (!h.On) return;
            for (int i = 0; i < h.Cooldown.Length; i++) { c.Add(h.Cooldown[i]); c.Add(h.Uses[i]); }
            for (int p = 0; p < h.BugleTicks.Length; p++) { c.Add(h.BugleTicks[p]); c.Add(h.Riders[p]); c.Add(h.BugleAt[p].X); c.Add(h.BugleAt[p].Y); }
            for (int i = 0; i < h.Owed.Length; i++) c.Add(h.Owed[i]);
            c.Add(h.Fuses.Count);
            for (int i = 0; i < h.Fuses.Count; i++)
            {
                var f = h.Fuses[i];
                c.Add(f.Owner); c.Add(f.At.X); c.Add(f.At.Y); c.Add(f.LitTick); c.Add(f.BlowTick); c.Add(f.Steppers);
            }
            c.Add(h.Total);
        }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = d.hand;
            if (r == null) return;
            if (r.patchUp == null || r.dynamite == null || r.bugle == null || r.lastRound == null) { errors.Add("hand needs patchUp, dynamite, bugle and lastRound"); return; }
            Words(errors, "patchUp", r.patchUp.name, r.patchUp.text); Words(errors, "dynamite", r.dynamite.name, r.dynamite.text);
            Words(errors, "bugle", r.bugle.name, r.bugle.text); Words(errors, "lastRound", r.lastRound.name, r.lastRound.text);
            if (r.sightRange < Geo.Tile) errors.Add("hand.sightRange must be at least a tile (1000)");
            for (int k = 0; k < HandState.Powers; k++) if (CooldownOf(d, (HandPower)k) < 1) errors.Add("hand: the " + (HandPower)k + " cooldown must be at least 1 tick");
            for (int k = 0; k < 3; k++) if (RadiusOf(d, (HandPower)k) < 500) errors.Add("hand: the " + (HandPower)k + " circle must be at least half a tile (500)");
            var p = r.patchUp; var y = r.dynamite; var l = r.lastRound;
            if (p.costFood < 0 || p.healFlat < 0 || p.healPercent < 0 || p.healPercent > 100 || p.healFlat + p.healPercent == 0) errors.Add("hand.patchUp: cost and healing must not be negative, percent 0..100, and it must heal something");
            if (y.costWood < 0 || y.fuseTicks < 1 || y.heroFlat < 0 || y.heroPercent < 0 || y.fighterFlat < 0 || y.fighterPercent < 0 || y.noticeTicks < 0 || y.stepMargin < 0) errors.Add("hand.dynamite: numbers must not be negative, the fuse at least 1 tick");
            if (y.stepPercent == null || y.stepPercent.Count != 3) errors.Add("hand.dynamite.stepPercent needs one number a stance (3)");
            if (y.tempers != null && d.morale != null && d.morale.personalities != null)
                foreach (var t in y.tempers)
                    if (!d.morale.personalities.Exists(x => x.id == t.id)) errors.Add("hand.dynamite.tempers: no personality '" + t.id + "'");
            if (r.bugle.rideTicks < 1 || r.bugle.arriveRange < (d.team != null ? d.team.followGap : 0)) errors.Add("hand.bugle: rideTicks at least 1, arriveRange at least team.followGap");
            if (l.costGold < 0 || l.costGoldPerLevel < 0 || l.worthPercent < 0 || l.nextWaitTicks < 0) errors.Add("hand.lastRound: numbers must not be negative");
            if (r.botSense == null || r.botSense.fightRange < Geo.Tile) errors.Add("hand.botSense is missing, or its fightRange is under a tile (1000)");
            if (r.bots == null || !r.bots.Exists(b => b.id == BotLevels.Normal)) errors.Add("hand.bots needs a '" + BotLevels.Normal + "' entry");
            else foreach (var b in r.bots) if (b.everyTicks < 1 || b.chancePercent < 0 || b.chancePercent > 100) errors.Add("hand.bots '" + b.id + "': everyTicks at least 1, chancePercent 0..100");
        }

        static void Words(List<string> errors, string id, string name, string text)
        {
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(text)) errors.Add("hand." + id + " needs a name and a text");
        }
    }
}
