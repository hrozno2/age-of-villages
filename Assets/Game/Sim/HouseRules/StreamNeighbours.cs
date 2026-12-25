using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>One line of houseRules.stream.neighbours: two kinds of buildings that help each other when they touch.</summary>
    [Serializable]
    public class NeighbourPair
    {
        public string id, name, text;
        // In the text {amount}, {count}, {every} and {seconds} are this pair's numbers (see StreamNeighbours.Says).
        /// <summary>The buildings that gain (a) and their friends (b), by id; "@soldiers" is every soldier building.</summary>
        public List<string> a, b;
        /// <summary>What it does: one of <see cref="StreamNeighbours.Effects"/>. For extraSoldiers, when: one of <see cref="StreamNeighbours.Moments"/>.</summary>
        public string effect, when;
        /// <summary>Percent, damage or gold; how many soldiers; every so many soldiers (when "sent") or ticks; the first hit's reach (0: only the one it hits) and stun.</summary>
        public int amount, count, every, radius, ticks;
        /// <summary>How many more soldiers the town may have alive, so the extra ones never hold up the others.</summary>
        public int room;
        /// <summary>What a spot with this pair is worth to the bot.</summary>
        public int worth;
        /// <summary>The people it is for; empty: everyone.</summary>
        public string race;
        /// <summary>The small thing the view puts between the two.</summary>
        public string prop;
    }

    /// <summary>What a building makes in the core game, in place of its def's number; 0 leaves that one.</summary>
    [Serializable]
    public class StreamNumber
    {
        public string id;
        public int towerDamage, outputPerMinute;
    }

    /// <summary>Two buildings that touch: A gains from B (ids; 0 is the building being placed). Works: both finished, and a Generator runs.</summary>
    public struct NeighbourLink
    {
        public int Pair, A, B;
        public bool Works;
    }

    /// <summary>
    /// Good neighbours, the core game's one rule for buildings side by side: if two friends touch wall to wall, they help
    /// each other. Corners and gaps do not count, a second copy of the same friend adds nothing, and no neighbour hurts.
    /// The pairs are data; each effect is read at one place in the rules through <see cref="Percent"/>, <see cref="Extra"/>
    /// or <see cref="FirstHit"/>.
    /// </summary>
    public static class StreamNeighbours
    {
        public const string Growth = "growth", Mill = "mill", SoldierDamage = "soldierDamage", TowerDamage = "towerDamage", TowerSplash = "towerSplash",
            ExtraSoldiers = "extraSoldiers", FirstBlast = "firstBlast", FirstStun = "firstStun", Gold = "gold", Mend = "mend", Awake = "awake", PriceLater = "priceLater";
        public static readonly string[] Effects = { Growth, Mill, SoldierDamage, TowerDamage, TowerSplash, ExtraSoldiers, FirstBlast, FirstStun, Gold, Mend, Awake, PriceLater };
        public const string Sent = "sent", Train = "train", Jail = "jail", Raid = "raid", Roar = "roar";
        public static readonly string[] Moments = { Sent, Train, Jail, Raid, Roar };
        const string Soldiers = "@soldiers";

        static readonly List<NeighbourLink> None = new List<NeighbourLink>();

        public static List<NeighbourPair> Pairs(GameDefs d) { return d.houseRules.stream.neighbours; }

        /// <summary>The core game's own copy of the defs: the pairs replace what buildings had from each other and from power, and the numbers hold what power always gave.</summary>
        internal static void Extend(GameDefs d)
        {
            var r = d.houseRules.stream;
            foreach (var b in d.buildings) if (b.modifiers != null) b.modifiers.RemoveAll(m => m.source != "TerrainInRadius");
            foreach (var n in r.numbers)
            {
                var b = d.buildings[DefIndex.Building(d, n.id)];
                if (n.towerDamage > 0) b.towerDamage = n.towerDamage;
                if (n.outputPerMinute > 0) b.outputPerMinute = n.outputPerMinute;
            }
        }

        // ---- Who touches whom ----

        static bool In(GameDefs d, List<string> list, int def) { return list.Contains(d.buildings[def].id) || (list.Contains(Soldiers) && !string.IsNullOrEmpty(d.buildings[def].unlocksUnit)); }

        // Which building defs are in the list.
        static bool[] Kinds(GameDefs d, List<string> list)
        {
            var kinds = new bool[d.buildings.Count];
            for (int def = 0; def < kinds.Length; def++) kinds[def] = In(d, list, def);
            return kinds;
        }

        static bool Touch(BuildingDef a, int ax, int ay, BuildingDef b, TilePos at)
        {
            int x = Modifiers.Gap(ax, a.width, at.X, b.width), y = Modifiers.Gap(ay, a.height, at.Y, b.height);
            return x + y == 1;
        }

        static bool ForRace(MatchState s, GameDefs d, int player, NeighbourPair p) { return string.IsNullOrEmpty(p.race) || StreamRaces.Is(s, d, player, p.race); }

        /// <summary>Every pair of friends that touch now, sites too; at most one friend for each building and pair.</summary>
        public static List<NeighbourLink> Links(MatchState s, GameDefs d)
        {
            if (!Stream.On(s)) return None;
            if (s.HouseRules.Links == null) Refresh(s, d);
            return s.HouseRules.Links;
        }

        /// <summary>At the start and the end of every tick: looks again only when a building came, went, was finished or changed, or a Generator started or stopped.</summary>
        public static void Refresh(MatchState s, GameDefs d)
        {
            var key = Match.Fnv.Start();
            foreach (var b in s.Buildings) { key.Add(b.Id); key.Add(b.Def); key.Add(b.Hp > 0); key.Add(Ready(s, d, b)); }
            if (s.HouseRules.Links != null && s.HouseRules.LinksKey == key.Value) return;
            s.HouseRules.LinksKey = key.Value;
            var links = s.HouseRules.Links = new List<NeighbourLink>();
            var pairs = Pairs(d);
            var friends = new List<Building>();
            for (int k = 0; k < pairs.Count; k++)
            {
                bool[] gains = Kinds(d, pairs[k].a), helps = Kinds(d, pairs[k].b);
                friends.Clear(); // first the few buildings that can be a friend, for there are hundreds to find one for
                foreach (var b in s.Buildings) if (helps[b.Def] && b.Hp > 0) friends.Add(b);
                foreach (var a in s.Buildings)
                {
                    if (!gains[a.Def] || a.Hp <= 0 || a.Owner < 0 || a.Owner >= s.Players.Length || !ForRace(s, d, a.Owner, pairs[k])) continue;
                    Building friend = null;
                    foreach (var b in friends)
                    {
                        if (b.Owner != a.Owner || b.Def == a.Def || !Touch(d.buildings[a.Def], a.Origin.X, a.Origin.Y, d.buildings[b.Def], b.Origin)) continue;
                        if (pairs[k].effect == Mill && Mills.FieldOf(s, d, b) != a) continue; // a mill grinds for one field
                        if (friend == null || (!Ready(s, d, friend) && Ready(s, d, b))) friend = b;
                    }
                    if (friend != null) links.Add(new NeighbourLink { Pair = k, A = a.Id, B = friend.Id, Works = Ready(s, d, a) && Ready(s, d, friend) });
                }
            }
        }

        /// <summary>Whether this link is an earlier one the other way round: two soldier buildings that help each other touch once, so the view shows it once.</summary>
        public static bool Again(List<NeighbourLink> links, int i)
        {
            for (int k = 0; k < i; k++) if (links[k].Pair == links[i].Pair && links[k].A == links[i].B && links[k].B == links[i].A) return true;
            return false;
        }

        static bool Ready(MatchState s, GameDefs d, Building b) { return b.Complete && (d.buildings[b.Def].powerRadius <= 0 || PowerSystem.IsRunning(s, d, b)); }

        // ---- What it gives ----

        /// <summary>The pair's sentence with its numbers in.</summary>
        public static string Says(NeighbourPair p)
        {
            return p.text.Replace("{amount}", p.amount.ToString()).Replace("{count}", p.count.ToString()).Replace("{every}", p.every.ToString())
                .Replace("{seconds}", ((p.every > 0 ? p.every : p.ticks) / WeatherSystem.TicksPerSecond).ToString());
        }

        /// <summary>The amount of this effect the building has from a friend, 0 for none (the best one counts).</summary>
        public static int Percent(MatchState s, GameDefs d, Building b, string effect)
        {
            int best = 0;
            foreach (var l in Links(s, d)) if (l.A == b.Id && l.Works && Pairs(d)[l.Pair].effect == effect) best = Math.Max(best, Pairs(d)[l.Pair].amount);
            return best;
        }

        /// <summary>How many more soldiers the player's pairs let it have alive.</summary>
        public static int Room(MatchState s, GameDefs d, int player)
        {
            int room = 0;
            foreach (var l in Links(s, d)) if (l.Works && Pairs(d)[l.Pair].room > 0 && PeoplesSystem.Find(s, l.A)?.Owner == player) room += Pairs(d)[l.Pair].room;
            return room;
        }

        /// <summary>
        /// A moment came for the player (for one building only, if given): its pairs of extra soldiers send theirs the way
        /// A's own go, or out of A's door when it trains nobody; for "sent" with every p.every-th soldier (nth).
        /// </summary>
        internal static void Extra(MatchState s, GameDefs d, int player, string when, Building only = null, int nth = 0)
        {
            foreach (var l in Links(s, d))
            {
                var p = Pairs(d)[l.Pair];
                if (!l.Works || p.effect != ExtraSoldiers || p.when != when || (only != null && l.A != only.Id) || (when == Sent && nth % p.every != 0)) continue;
                var a = PeoplesSystem.Find(s, l.A);
                if (a == null || a.Owner != player) continue;
                var home = string.IsNullOrEmpty(d.buildings[a.Def].unlocksUnit) ? PeoplesSystem.Find(s, l.B) : a; // A's own soldiers, or its friend's when A trains nobody
                if (home == null || !Stream.Works(d, home)) continue;
                var taken = new List<TilePos>();
                for (int i = 0; i < p.count; i++)
                {
                    var u = Stream.Field(s, d, home, Stream.LaneNow(s, home), DefIndex.Unit(d, d.buildings[home.Def].unlocksUnit), home == a ? (TilePos?)null : Stream.Door(s, d, a), taken);
                    if (u != null) StreamRaces.Sent(s, d, home, u);
                }
                Tell(s, d, l.Pair, a);
            }
        }

        /// <summary>The building beside the player's Station whose soldiers join its train, and how many; null for none.</summary>
        internal static Building OnTrain(MatchState s, GameDefs d, Building station, out int count)
        {
            count = 0;
            foreach (var l in Links(s, d))
            {
                var home = l.Works && l.A == station.Id && Pairs(d)[l.Pair].when == Train ? PeoplesSystem.Find(s, l.B) : null;
                if (home == null || !Stream.Works(d, home)) continue;
                count = Pairs(d)[l.Pair].count;
                return home;
            }
            return null;
        }

        /// <summary>Ticks later that the price of a bargain struck now comes due.</summary>
        internal static int PriceWait(MatchState s, GameDefs d, int player)
        {
            foreach (var l in Links(s, d)) if (l.Works && Pairs(d)[l.Pair].effect == PriceLater && PeoplesSystem.Find(s, l.A)?.Owner == player) return Pairs(d)[l.Pair].ticks;
            return 0;
        }

        /// <summary>What a soldier from this door carries: a bit for each pair that makes it hit harder, gives it a first hit or keeps it awake under the ice.</summary>
        public static int Gifts(MatchState s, GameDefs d, Building b)
        {
            int gifts = 0;
            foreach (var l in Links(s, d))
            {
                string e = Pairs(d)[l.Pair].effect;
                if (l.A == b.Id && l.Works && (e == SoldierDamage || e == FirstBlast || e == FirstStun || e == Awake)) gifts |= 1 << l.Pair;
            }
            return gifts;
        }

        /// <summary>Whether the soldier comes up from the ice awake; that uses it up.</summary>
        internal static bool WakesUp(GameDefs d, Unit u)
        {
            for (int k = 0; k < Pairs(d).Count; k++)
            {
                if ((u.Gifts & 1 << k) == 0 || Pairs(d)[k].effect != Awake) continue;
                u.Gifts &= ~(1 << k);
                return true;
            }
            return false;
        }

        /// <summary>The soldier hits a unit: a first hit it still carries goes off, a blast or a stun. A stun waits for a soldier and never holds a hero or a monster.</summary>
        public static void FirstHit(MatchState s, GameDefs d, Unit by, Unit target, int[] damage, int[] stun)
        {
            for (int k = 0; k < Pairs(d).Count; k++)
            {
                var p = Pairs(d)[k];
                bool blast = p.effect == FirstBlast;
                if ((by.Gifts & 1 << k) == 0 || (!blast && (p.effect != FirstStun || target.IsHero || target.Owner == Camps.Neutral))) continue;
                by.Gifts &= ~(1 << k);
                long reach = (long)p.radius * p.radius;
                for (int i = 0; i < s.Units.Count; i++)
                {
                    var e = s.Units[i];
                    if (e != target && (e.Hp <= 0 || !Sides.Hostile(s, e.Owner, by.Owner) || e.Owner == Camps.Neutral || Geo.DistSq(e.Pos, target.Pos) > reach)) continue;
                    if (blast) damage[i] += StreamStats.Hit(s, d, by, e, p.amount, HitFrom.Splash);
                    else if (!e.IsHero) stun[i] = Math.Max(stun[i], p.ticks);
                }
                s.HouseRules.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.Neighbour, Player = by.Owner, Hero = -1, Gold = k, At = target.Pos });
            }
        }

        static void Tell(MatchState s, GameDefs d, int pair, Building at)
        {
            s.HouseRules.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.Neighbour, Player = at.Owner, Hero = -1, Gold = pair, At = StreamElves.Middle(d, at.Def, at.Origin) });
        }

        /// <summary>Every tick: the peddler's chest (one a town, however many pairs), towers a friend mends, and houses that answer enemies in town.</summary>
        internal static void Step(MatchState s, GameDefs d)
        {
            var links = Links(s, d);
            for (int i = 0; i < links.Count; i++)
            {
                var p = Pairs(d)[links[i].Pair];
                if (!links[i].Works || p.every < 1 || s.Tick % p.every != 0 || (p.effect != Gold && p.effect != Mend)) continue;
                var a = PeoplesSystem.Find(s, links[i].A);
                if (a == null || a.Hp <= 0) continue;
                if (p.effect == Mend) { a.Hp = Math.Min(TownTech.MaxHp(s, d, a), a.Hp + TownTech.MaxHp(s, d, a) * p.amount / 100); continue; }
                bool paid = false;
                for (int k = 0; k < i && !paid; k++) paid = links[k].Works && links[k].Pair == links[i].Pair && PeoplesSystem.Find(s, links[k].A)?.Owner == a.Owner;
                if (paid) continue;
                s.Players[a.Owner].Gold += p.amount * 1000;
                Tell(s, d, links[i].Pair, a);
            }
            var wait = s.HouseRules.RaidWait;
            for (int p = 0; p < wait.Length; p++)
            {
                if (wait[p] > 0) { wait[p]--; continue; }
                if (s.Tick % 10 != 0) continue;
                NeighbourPair raid = null;
                foreach (var x in Pairs(d)) if (raid == null && x.when == Raid && ForRace(s, d, p, x)) raid = x; // no lambda: it would be made anew every tick
                if (raid == null || !Defence.EnemyInZone(s, d, p, out _)) continue;
                wait[p] = raid.every;
                Extra(s, d, p, Raid);
            }
        }

        // ---- What a spot would give ----

        /// <summary>The other kinds of buildings this one is good beside, for a card: only pairs the player's people has, and friends it can build now or has.</summary>
        public static List<int> Friends(MatchState s, GameDefs d, int player, int def)
        {
            var list = new List<int>();
            if (!Stream.On(s)) return list;
            foreach (var p in Pairs(d))
            {
                if (!ForRace(s, d, player, p)) continue;
                for (int o = 0; o < d.buildings.Count; o++)
                    if (o != def && !list.Contains(o) && ((In(d, p.a, def) && In(d, p.b, o)) || (In(d, p.b, def) && In(d, p.a, o)))
                        && (s.Buildings.Exists(b => b.Owner == player && b.Def == o) || (Stream.Offered(s, d, o, player) && BuildBoard.HallTierFor(s, d, player, o) <= TownTech.HallTier(s, player)))) list.Add(o);
            }
            return list;
        }

        /// <summary>Whether one of the player's pairs takes every soldier building as this one's friend.</summary>
        public static bool AnySoldiers(MatchState s, GameDefs d, int player, int def)
        {
            return Stream.On(s) && Pairs(d).Exists(p => ForRace(s, d, player, p) && ((In(d, p.a, def) && p.b.Contains(Soldiers)) || (In(d, p.b, def) && p.a.Contains(Soldiers))));
        }

        /// <summary>The friends of one building def in a town, looked up once, and what each spot would give: for the placing preview and the bot.</summary>
        public sealed class Sites
        {
            struct Friend { public int Pair; public Building With; public bool Gains; } // Gains: the new building is the one that gains
            readonly List<Friend> friends = new List<Friend>();
            GameDefs d;
            int def;

            public void Prepare(MatchState s, GameDefs d, int player, int def)
            {
                this.d = d; this.def = def;
                friends.Clear();
                if (!Stream.On(s)) return;
                var links = Links(s, d);
                for (int k = 0; k < Pairs(d).Count; k++)
                {
                    var p = Pairs(d)[k];
                    if (!ForRace(s, d, player, p)) continue;
                    foreach (var b in s.Buildings)
                    {
                        if (b.Owner != player || b.Hp <= 0 || b.Def == def) continue;
                        if (In(d, p.a, def) && In(d, p.b, b.Def) && (p.effect != Mill || Mills.FieldOf(s, d, b) == null)) friends.Add(new Friend { Pair = k, With = b, Gains = true });
                        if (In(d, p.b, def) && In(d, p.a, b.Def) && !Helped(links, k, b.Id)) friends.Add(new Friend { Pair = k, With = b });
                    }
                }
            }

            // Whether the building has this pair's friend already.
            static bool Helped(List<NeighbourLink> links, int pair, int id)
            {
                foreach (var l in links) if (l.Pair == pair && l.A == id) return true;
                return false;
            }

            /// <summary>The standing buildings a spot could link to.</summary>
            public void Buildings(List<Building> into) { into.Clear(); foreach (var f in friends) if (!into.Contains(f.With)) into.Add(f.With); }

            /// <summary>What the bot gives this spot: the worth of every pair it makes; the pairs themselves go into the list, if there is one.</summary>
            public int At(int x, int y, List<NeighbourLink> into = null)
            {
                int worth = 0, had = -1;
                Building by = null;
                foreach (var f in friends)
                {
                    var p = Pairs(d)[f.Pair];
                    bool once = f.Gains || p.effect == Mill; // one friend is enough, and a mill has one field
                    if ((had == f.Pair && (once || by == f.With)) || !Touch(d.buildings[def], x, y, d.buildings[f.With.Def], f.With.Origin)) continue; // two that help each other touch once
                    if (once) { had = f.Pair; by = f.With; }
                    worth += p.worth;
                    if (into != null) into.Add(new NeighbourLink { Pair = f.Pair, A = f.Gains ? 0 : f.With.Id, B = f.Gains ? f.With.Id : 0, Works = f.With.Complete });
                }
                return worth;
            }
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            foreach (int w in s.HouseRules.RaidWait) h.Add(w);
            foreach (var u in s.Units) h.Add(u.Gifts);
        }

        // Some buildings are added only as a match starts: the core game's own and the wells.
        static bool Known(GameDefs d, string id)
        {
            return id == Soldiers || DefIndex.Building(d, id) >= 0 || StreamKinds.Own(d, id) || (d.frontier != null && d.frontier.wells != null && d.frontier.wells.kinds.Exists(k => k.building.id == id));
        }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = d.houseRules.stream;
            if (r.campPercent < 0) errors.Add("houseRules.stream.campPercent must not be negative");
            if (r.numbers == null) errors.Add("houseRules.stream.numbers is missing");
            else foreach (var n in r.numbers) if (DefIndex.Building(d, n.id) < 0) errors.Add("houseRules.stream.numbers: '" + n.id + "' is not a building");
            if (r.neighbours == null) { errors.Add("houseRules.stream.neighbours is missing"); return; }
            if (r.neighbours.Count > 31) errors.Add("houseRules.stream.neighbours: at most 31 pairs");
            foreach (var p in r.neighbours)
            {
                string who = "houseRules.stream.neighbours '" + p.id + "'";
                if (string.IsNullOrEmpty(p.id) || r.neighbours.FindAll(x => x.id == p.id).Count > 1) errors.Add(who + ": every pair needs an id of its own");
                if (string.IsNullOrEmpty(p.name) || string.IsNullOrEmpty(p.text) || string.IsNullOrEmpty(p.prop)) errors.Add(who + " needs a name, a text and a prop");
                else if (Says(p).Contains("{")) errors.Add(who + ": its text has an unknown " + Says(p).Substring(Says(p).IndexOf('{')).Split(' ')[0]);
                foreach (var side in new[] { p.a, p.b })
                {
                    if (side == null || side.Count == 0) { errors.Add(who + " needs buildings on both sides (a, b)"); continue; }
                    foreach (var id in side) if (!Known(d, id)) errors.Add(who + ": '" + id + "' is not a building");
                }
                if (Array.IndexOf(Effects, p.effect) < 0) errors.Add(who + " has unknown effect '" + p.effect + "'");
                bool extra = p.effect == ExtraSoldiers, timed = p.effect == Gold || p.effect == Mend || (extra && (p.when == Sent || p.when == Raid));
                if (extra != !string.IsNullOrEmpty(p.when) || (extra && Array.IndexOf(Moments, p.when) < 0)) errors.Add(who + ": when '" + p.when + "' goes with extraSoldiers and is one of " + string.Join(", ", Moments));
                if (extra ? p.count < 1 : p.effect == FirstStun || p.effect == PriceLater ? p.ticks < 1 : p.effect != Mill && p.effect != TowerSplash && p.effect != Awake && p.amount < 1) errors.Add(who + " does nothing: it needs an amount, a count or ticks");
                if (timed && p.every < 1) errors.Add(who + ": every must be at least 1");
                if (p.radius < 0 || p.room < 0 || p.worth < 0) errors.Add(who + ": radius, room and worth must not be negative");
                if (!string.IsNullOrEmpty(p.race) && (d.races == null || !d.races.races.Exists(x => x.id == p.race))) errors.Add(who + ": '" + p.race + "' is no people");
            }
        }
    }
}
