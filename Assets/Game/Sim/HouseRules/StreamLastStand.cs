using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>Buys the soldiers' power of the player's people for the rest of the match.</summary>
    public sealed class BuyLastStand : Command { }

    /// <summary>Casts the spell of the player's people; Lane: the trail, where it wants one (StandPower.trail).</summary>
    public sealed class CastLastStand : Command
    {
        public int Lane;
    }

    [Serializable]
    public class StandCost { public int gold, wood, stone, food; }

    /// <summary>One power. The percents are of a thing's full health: soldiers, heroes, buildings, Town Halls.</summary>
    [Serializable]
    public class StandPower
    {
        public string name, text;
        public int radius, unitPercent, heroPercent, buildingPercent, hallPercent;
        /// <summary>Ticks it lasts; milli-tiles a tick it moves; how many things it reaches; whether the player picks a trail.</summary>
        public int ticks, speed, count;
        public bool trail;
    }

    [Serializable]
    public class StandRace { public string race; public StandPower buff, spell; }

    /// <summary>houseRules.stream.lastStand. Each cast doubles the spell's price.</summary>
    [Serializable]
    public class LastStandRules
    {
        public StandCost buffCost, spellCost;
        public int waitTicks;
        public List<StandRace> races;
    }

    public sealed class StandSide
    {
        public bool Buff;
        /// <summary>Spells cast; ticks to the next; ticks its soldier buildings stay frozen.</summary>
        public int Casts, Wait, Frozen;
    }

    /// <summary>Something of a spell on the move: the train, a herd, a walking tree, the storm. Hit: what it struck already.</summary>
    public sealed class StandMover
    {
        public int Id, Owner, Lane, Left;
        public Vec2i Pos;
        public List<int> Hit = new List<int>();
    }

    public sealed class StandFire { public int Building, Left; }
    public sealed class StandBurst { public int Owner; public Vec2i At; }
    public sealed class StandTurned { public int Unit, Owner, Left; }
    public sealed class StandRising { public int Owner, Lane; [SaveDef(DefList.Unit)] public int Def; public Vec2i At; public int MaxHp, Damage, Cooldown; }

    /// <summary>A burst for the view only.</summary>
    public struct StandFlash { public int Tick, Owner; public Vec2i At; }

    public sealed class LastStandState
    {
        public StandSide[] Sides = new StandSide[0];
        public int NextId = 1;
        public List<StandMover> Movers = new List<StandMover>();
        public List<StandFire> Fires = new List<StandFire>();
        public List<StandBurst> Bursts = new List<StandBurst>();
        public List<StandTurned> Turned = new List<StandTurned>();
        public List<StandRising> Rising = new List<StandRising>();
        /// <summary>Unit ids of the soldiers that got up as ghosts.</summary>
        public List<int> Ghosts = new List<int>();
        [NotSaved] public List<StandFlash> Flashes = new List<StandFlash>();
    }

    /// <summary>
    /// The Last Stand (owner, 26 Dec 2026): from Death March on every people has one power for its soldiers, bought once, and
    /// one spell, twice as dear each time. All of them only attack, so that a match ends.
    /// </summary>
    public static class StreamLastStand
    {
        const int Second = 10;

        public static LastStandRules Rules(GameDefs d) { return d.houseRules.stream.lastStand; }
        static LastStandState State(MatchState s) { return s.HouseRules.LastStand; }

        /// <summary>Whether this town may use its powers: everybody from Death March on, the final battle's city from the start.</summary>
        public static bool Open(MatchState s, GameDefs d, int player) { return State(s).Sides.Length > 0 && (LaneSystem.DeathMarch(s, d) || Siege.StandWait(s, d, player) > 0); }

        /// <summary>Whether anybody may.</summary>
        public static bool Open(MatchState s, GameDefs d)
        {
            for (int p = 0; p < State(s).Sides.Length; p++) if (Open(s, d, p)) return true;
            return false;
        }

        public static StandRace Of(MatchState s, GameDefs d, int player)
        {
            string race = StreamRaces.Of(s, d, player);
            return Rules(d).races.Find(r => r.race == race);
        }

        public static StandSide Side(MatchState s, int player) { return player >= 0 && player < State(s).Sides.Length ? State(s).Sides[player] : null; }

        /// <summary>The spell's price now: twice the last one's.</summary>
        public static StandCost SpellCost(MatchState s, GameDefs d, int player)
        {
            if (Siege.StandWait(s, d, player) > 0) return new StandCost();
            var c = Rules(d).spellCost;
            int times = 1 << Math.Min(10, Side(s, player).Casts);
            return new StandCost { gold = c.gold * times, wood = c.wood * times, stone = c.stone * times, food = c.food * times };
        }

        public static bool CanPay(MatchState s, int player, StandCost c)
        {
            var p = s.Players[player];
            return p.Gold / 1000 >= c.gold && p.Wood / 1000 >= c.wood && p.Stone / 1000 >= c.stone && p.Food / 1000 >= c.food;
        }

        public static bool CanBuy(MatchState s, GameDefs d, int player) { return Open(s, d, player) && !SeatSystem.IsOut(s, player) && !Side(s, player).Buff && Siege.StandWait(s, d, player) == 0 && CanPay(s, player, Rules(d).buffCost); }

        /// <summary>The Hag Covens' spell turns soldiers, and on a trail for heroes only there are none.</summary>
        public static bool Useless(MatchState s, GameDefs d, int player, int lane) { return lane == BattleTwists.HeroTrail(s) && StreamRaces.Is(s, d, player, StreamRaces.Hag); }

        public static bool CanCast(MatchState s, GameDefs d, int player) { return Open(s, d, player) && !SeatSystem.IsOut(s, player) && Side(s, player).Wait == 0 && s.Tick >= Siege.StandWait(s, d, player) && CanPay(s, player, SpellCost(s, d, player)); }

        static bool Has(MatchState s, GameDefs d, int player, string race) { var x = Side(s, player); return x != null && x.Buff && StreamRaces.Is(s, d, player, race); }

        internal static void Init(MatchState s)
        {
            State(s).Sides = new StandSide[s.Players.Length];
            for (int p = 0; p < s.Players.Length; p++) State(s).Sides[p] = new StandSide();
        }

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            if (c is BuyLastStand)
            {
                if (!CanBuy(s, d, c.Player)) return true;
                Pay(s, c.Player, Rules(d).buffCost);
                Side(s, c.Player).Buff = true;
                Tell(s, c.Player, 0, 0);
                return true;
            }
            if (!(c is CastLastStand k)) return false;
            if (k.Lane < 0 || k.Lane >= Lanes.Count(s.Map) || Useless(s, d, k.Player, k.Lane) || !CanCast(s, d, k.Player)) return true;
            Pay(s, k.Player, SpellCost(s, d, k.Player));
            Side(s, k.Player).Casts++;
            Side(s, k.Player).Wait = Math.Max(Rules(d).waitTicks, Siege.StandWait(s, d, k.Player));
            Tell(s, k.Player, 1, k.Lane);
            Cast(s, d, k.Player, k.Lane);
            return true;
        }

        static void Pay(MatchState s, int player, StandCost c)
        {
            var p = s.Players[player];
            p.Gold -= c.gold * 1000; p.Wood -= c.wood * 1000; p.Stone -= c.stone * 1000; p.Food -= c.food * 1000;
        }

        static void Tell(MatchState s, int player, int spell, int lane)
        {
            s.HouseRules.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.LastStand, Player = player, Hero = lane, Gold = spell });
        }

        // ---- The spells ----

        static void Cast(MatchState s, GameDefs d, int player, int lane)
        {
            var spell = Of(s, d, player).spell;
            var home = Defence.HallCentre(s, d, player);
            switch (StreamRaces.Of(s, d, player))
            {
                case StreamRaces.Orc:
                    for (int i = 0; i < Lanes.Count(s.Map); i++) Send(s, player, i, home, spell.ticks);
                    return;
                case StreamRaces.Elf:
                    int trees = 0;
                    foreach (var b in s.Buildings)
                    {
                        if (b.Owner != player || b.Hp <= 0 || !b.Complete || !StreamElves.IsGrove(d, b.Def)) continue;
                        var at = StreamElves.Middle(d, b.Def, b.Origin);
                        Send(s, player, StreamLate.NearestTrail(s, at), at, spell.ticks);
                        trees++;
                    }
                    if (trees == 0) Send(s, player, lane, home, spell.ticks); // no Grove left: one tree from the town
                    return;
                case StreamRaces.Glacian:
                    for (int p = 0; p < s.Players.Length; p++) if (Sides.Hostile(s, p, player)) Side(s, p).Frozen = spell.ticks;
                    return;
                case StreamRaces.AncientElf:
                    var hall = Hall(s, d, player, home);
                    Send(s, player, lane, Toward(hall, home, spell.speed * spell.ticks * 2 / 3), spell.ticks); // it arrives with a third of its time left
                    return;
                case StreamRaces.Hag:
                    foreach (var u in s.Units)
                    {
                        if (u.IsHero || u.Hp <= 0 || u.Lane != lane || u.Owner < 0 || u.Owner >= s.Players.Length || !Sides.Hostile(s, u.Owner, player)) continue;
                        if (State(s).Turned.Exists(t => t.Unit == u.Id)) continue;
                        State(s).Turned.Add(new StandTurned { Unit = u.Id, Owner = u.Owner, Left = spell.ticks });
                        Turn(u, player);
                    }
                    return;
                default:
                    Send(s, player, lane, home, spell.ticks);
                    return;
            }
        }

        static void Turn(Unit u, int owner) { u.Owner = owner; u.TargetEntityId = 0; u.Blocker = 0; }

        static void Send(MatchState s, int player, int lane, Vec2i from, int ticks)
        {
            State(s).Movers.Add(new StandMover { Id = State(s).NextId++, Owner = player, Lane = lane, Pos = from, Left = ticks });
        }

        // The middle of the nearest enemy Town Hall still in the match.
        static Vec2i Hall(MatchState s, GameDefs d, int player, Vec2i from)
        {
            var best = from;
            long bestDist = long.MaxValue;
            for (int p = 0; p < s.Players.Length; p++)
            {
                if (!Sides.Hostile(s, p, player) || SeatSystem.IsOut(s, p)) continue;
                var at = Defence.HallCentre(s, d, p);
                long dist = Geo.DistSq(at, from);
                if (dist < bestDist) { bestDist = dist; best = at; }
            }
            return best;
        }

        // The point this far from `from` on the way to `to`, or `to` itself when that is nearer.
        static Vec2i Toward(Vec2i from, Vec2i to, long far)
        {
            long dx = to.X - from.X, dy = to.Y - from.Y, dist = Geo.ISqrt(dx * dx + dy * dy);
            return dist <= far ? to : new Vec2i((int)(from.X + dx * far / dist), (int)(from.Y + dy * far / dist));
        }

        // ---- Every tick ----

        internal static void Step(MatchState s, GameDefs d)
        {
            var st = State(s);
            st.Flashes.RemoveAll(f => f.Tick < s.Tick - Second);
            if (!Open(s, d)) return;
            for (int p = 0; p < st.Sides.Length; p++)
            {
                if (st.Sides[p].Buff || Siege.StandWait(s, d, p) == 0 || s.Tick < d.siege.standSoldiersTicks) continue;
                st.Sides[p].Buff = true; // the final battle's city is given it
                Tell(s, p, 0, 0);
            }
            foreach (var x in st.Sides) { if (x.Wait > 0) x.Wait--; if (x.Frozen > 0) x.Frozen--; }
            for (int i = st.Turned.Count - 1; i >= 0; i--)
            {
                var t = st.Turned[i];
                var u = s.Units.Find(x => x.Id == t.Unit);
                if (u != null && --t.Left > 0) continue;
                if (u != null) Turn(u, t.Owner);
                st.Turned.RemoveAt(i);
            }
            foreach (var r in st.Rising)
            {
                var u = new Unit { Id = s.NextEntityId++, Owner = r.Owner, Def = r.Def, Slot = -1, Lane = r.Lane, Pos = r.At, MaxHp = r.MaxHp, Damage = r.Damage, CooldownTicks = r.Cooldown };
                u.Hp = Math.Max(1, r.MaxHp * Of(s, d, r.Owner).buff.unitPercent / 100);
                s.Units.Add(u);
                st.Ghosts.Add(u.Id);
            }
            st.Rising.Clear();
            if (s.Tick % Second == 0) st.Ghosts.RemoveAll(id => !s.Units.Exists(u => u.Id == id));
            if (s.Tick % Second == 0) Kindle(s, d);
            foreach (var m in st.Movers)
            {
                var spell = Of(s, d, m.Owner).spell;
                var hall = Hall(s, d, m.Owner, m.Pos);
                bool near = StreamRaces.Is(s, d, m.Owner, StreamRaces.AncientElf) || Geo.DistSq(m.Pos, hall) < 10000L * 10000;
                m.Pos = Toward(m.Pos, near ? hall : HeroRoute.LanePoint(s, d, m.Owner, m.Lane, m.Pos, null), spell.speed);
                m.Left--;
            }
        }

        // Burning Boots: once a second every enemy building beside a soldier of the town catches fire.
        static void Kindle(MatchState s, GameDefs d)
        {
            for (int p = 0; p < s.Players.Length; p++)
            {
                if (!Has(s, d, p, StreamRaces.Orc)) continue;
                var buff = Of(s, d, p).buff;
                long reach = (long)buff.radius * buff.radius;
                foreach (var b in s.Buildings)
                {
                    if (b.Hp <= 0 || !Sides.Hostile(s, b.Owner, p)) continue;
                    if (!s.Units.Exists(u => u.Owner == p && !u.IsHero && u.Hp > 0 && Geo.DistSq(MovementSystem.NearestPoint(d, b, u.Pos), u.Pos) <= reach)) continue;
                    var fire = State(s).Fires.Find(f => f.Building == b.Id);
                    if (fire == null) State(s).Fires.Add(fire = new StandFire { Building = b.Id });
                    fire.Left = buff.ticks;
                }
            }
        }

        /// <summary>Within the fight's own step, before the fallen are taken away: fires, bursts and whatever is on the move.</summary>
        internal static void Strike(MatchState s, GameDefs d)
        {
            var st = State(s);
            if (!Open(s, d)) return;
            for (int i = st.Fires.Count - 1; i >= 0; i--)
            {
                var f = st.Fires[i];
                var b = s.Buildings.Find(x => x.Id == f.Building);
                if (b != null && s.Tick % Second == 0)
                    for (int p = 0; p < s.Players.Length; p++)
                        if (Sides.Hostile(s, p, b.Owner) && Has(s, d, p, StreamRaces.Orc)) { Burn(s, d, b, Of(s, d, p).buff); break; }
                if (b == null || --f.Left <= 0) st.Fires.RemoveAt(i);
            }
            foreach (var x in st.Bursts)
            {
                Blast(s, d, x.Owner, x.At, Of(s, d, x.Owner).buff, null);
                st.Flashes.Add(new StandFlash { Tick = s.Tick, Owner = x.Owner, At = x.At });
            }
            st.Bursts.Clear();
            for (int i = st.Movers.Count - 1; i >= 0; i--)
            {
                var m = st.Movers[i];
                var spell = Of(s, d, m.Owner).spell;
                bool storm = StreamRaces.Is(s, d, m.Owner, StreamRaces.AncientElf);
                if (!storm) Blast(s, d, m.Owner, m.Pos, spell, m.Hit); // everything on its way once
                else if (s.Tick % Second == 0) Blast(s, d, m.Owner, m.Pos, spell, null); // the storm: again every second
                if (m.Left <= 0 || (!storm && Geo.DistSq(m.Pos, Hall(s, d, m.Owner, m.Pos)) < 100)) st.Movers.RemoveAt(i);
            }
        }

        static int Share(int full, int percent) { return percent <= 0 ? 0 : Math.Max(1, (int)((long)full * percent / 100)); }

        static void Burn(MatchState s, GameDefs d, Building b, StandPower by)
        {
            b.Hp -= Share(TownTech.MaxHp(s, d, b), d.buildings[b.Def].id == Placement.TownHallId ? by.hallPercent : by.buildingPercent);
        }

        // Hurts every enemy unit and building within the power's reach; with a list, only what is not on it yet.
        static void Blast(MatchState s, GameDefs d, int owner, Vec2i at, StandPower by, List<int> hit)
        {
            long reach = (long)by.radius * by.radius;
            foreach (var u in s.Units)
            {
                if (u.Hp <= 0 || u.Owner == Camps.Neutral || !Sides.Hostile(s, u.Owner, owner) || Geo.DistSq(u.Pos, at) > reach || (hit != null && hit.Contains(u.Id))) continue;
                u.Hp -= Share(u.MaxHp, u.IsHero ? by.heroPercent : by.unitPercent);
                if (hit != null) hit.Add(u.Id);
            }
            if (by.buildingPercent <= 0) return;
            foreach (var b in s.Buildings)
            {
                if (b.Hp <= 0 || !Sides.Hostile(s, b.Owner, owner) || (hit != null && hit.Contains(b.Id)) || Geo.DistSq(MovementSystem.NearestPoint(d, b, at), at) > reach) continue;
                Burn(s, d, b, by);
                if (hit != null) hit.Add(b.Id);
            }
        }

        // ---- The soldiers' powers ----

        /// <summary>A soldier fell: Dynamite Belts go off, thorns or ice burst out of it, or it gets up as a ghost.</summary>
        internal static void UnitDied(MatchState s, GameDefs d, Unit dead)
        {
            if (dead.IsHero || dead.Owner < 0 || dead.Owner >= s.Players.Length || !Open(s, d)) return;
            var st = State(s);
            if (Has(s, d, dead.Owner, StreamRaces.Human)) st.Bursts.Add(new StandBurst { Owner = dead.Owner, At = dead.Pos });
            if (Has(s, d, dead.Owner, StreamRaces.Hag) && !st.Ghosts.Contains(dead.Id) && !st.Turned.Exists(t => t.Unit == dead.Id))
                st.Rising.Add(new StandRising { Owner = dead.Owner, Lane = dead.Lane, Def = dead.Def, At = dead.Pos, MaxHp = dead.MaxHp, Damage = dead.Damage, Cooldown = dead.CooldownTicks });
            for (int p = 0; p < s.Players.Length; p++)
                if (Sides.Hostile(s, p, dead.Owner) && (Has(s, d, p, StreamRaces.Elf) || Has(s, d, p, StreamRaces.Glacian))) st.Bursts.Add(new StandBurst { Owner = p, At = dead.Pos });
        }

        /// <summary>Whether this soldier got up as a ghost: it goes through walls and buildings.</summary>
        public static bool Ghost(MatchState s, Unit u) { return State(s).Ghosts.Count > 0 && State(s).Ghosts.Contains(u.Id); }

        /// <summary>Whether the player's soldier buildings are frozen shut.</summary>
        public static bool Frozen(MatchState s, int player) { var x = Side(s, player); return x != null && x.Frozen > 0; }

        /// <summary>Soldiers fighting for the other side still count for the town that sent them.</summary>
        internal static void Count(MatchState s, int[] alive)
        {
            foreach (var t in State(s).Turned)
            {
                var u = s.Units.Find(x => x.Id == t.Unit);
                if (u == null || u.Hp <= 0) continue;
                alive[u.Owner]--; alive[t.Owner]++;
            }
        }

        /// <summary>Storm Rounds: a ranged soldier's hit jumps on to the nearest other enemies and to one building.</summary>
        internal static void Shot(MatchState s, GameDefs d, Unit by, UnitDef def, Vec2i at, int hitUnit, int hitBuilding, int damage, int[] unitDamage, int[] buildingDamage)
        {
            if (by.IsHero || def.range < 2 * Geo.Tile || !Has(s, d, by.Owner, StreamRaces.AncientElf) || !Open(s, d)) return;
            var buff = Of(s, d, by.Owner).buff;
            long reach = (long)buff.radius * buff.radius;
            int part = Math.Max(1, damage * buff.unitPercent / 100), left = buff.count;
            for (int i = 0; i < s.Units.Count && left > 0; i++)
            {
                var e = s.Units[i];
                if (i == hitUnit || e.Hp <= 0 || e.Owner == Camps.Neutral || !Sides.Hostile(s, e.Owner, by.Owner) || Geo.DistSq(e.Pos, at) > reach) continue;
                unitDamage[i] += StreamStats.Hit(s, d, by, e, part, HitFrom.Splash);
                s.HouseRules.Deep.Zaps.Add(new Zap { Tick = s.Tick, From = at, To = e.Pos });
                left--;
            }
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (i == hitBuilding || b.Hp <= 0 || !Sides.Hostile(s, b.Owner, by.Owner)) continue;
                var side = MovementSystem.NearestPoint(d, b, at);
                if (Geo.DistSq(side, at) > reach) continue;
                buildingDamage[i] += StreamStats.HitBuilding(s, d, by, b, part, HitFrom.Splash);
                s.HouseRules.Deep.Zaps.Add(new Zap { Tick = s.Tick, From = at, To = side });
                return;
            }
        }

        /// <summary>The bot saves nothing now: the soldiers' power first, then the spell as often as it can, down the trail with the most enemies.</summary>
        internal static void Bot(MatchState s, GameDefs d, int player, List<Command> output)
        {
            if (!Open(s, d, player)) return;
            if (!Side(s, player).Buff && Siege.StandWait(s, d, player) == 0) { if (CanBuy(s, d, player)) output.Add(new BuyLastStand { Player = player }); return; }
            if (!CanCast(s, d, player)) return;
            var foes = new int[Lanes.Count(s.Map)];
            foreach (var u in s.Units) if (!u.IsHero && u.Hp > 0 && u.Lane >= 0 && u.Lane < foes.Length && BuildBoard.IsFoe(s, u, player)) foes[u.Lane]++;
            int lane = 0;
            for (int i = 1; i < foes.Length; i++) if (foes[i] > foes[lane]) lane = i;
            output.Add(new CastLastStand { Player = player, Lane = lane });
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = State(s);
            if (!Array.Exists(st.Sides, x => x.Buff || x.Casts > 0)) return; // nothing before Death March
            foreach (var x in st.Sides) { h.Add(x.Buff ? 1 : 0); h.Add(x.Casts); h.Add(x.Wait); h.Add(x.Frozen); }
            foreach (var m in st.Movers) { h.Add(m.Id); h.Add(m.Pos.X); h.Add(m.Pos.Y); h.Add(m.Left); h.Add(m.Hit.Count); }
            foreach (var f in st.Fires) { h.Add(f.Building); h.Add(f.Left); }
            foreach (var t in st.Turned) { h.Add(t.Unit); h.Add(t.Left); }
            h.Add(st.Bursts.Count); h.Add(st.Rising.Count); h.Add(st.Ghosts.Count);
        }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            const string at = "houseRules.stream.lastStand";
            var r = Rules(d);
            if (r == null || r.buffCost == null || r.spellCost == null || r.waitTicks < 1 || r.races == null || d.races == null) { errors.Add(at + " needs buffCost, spellCost, waitTicks and races"); return; }
            foreach (var race in d.races.races)
            {
                var x = r.races.Find(k => k.race == race.id);
                if (x == null || x.buff == null || x.spell == null || string.IsNullOrEmpty(x.buff.name) || string.IsNullOrEmpty(x.spell.name) || x.spell.ticks < 1) errors.Add(at + ": '" + race.id + "' needs a named buff and a named spell with ticks");
            }
        }
    }
}
