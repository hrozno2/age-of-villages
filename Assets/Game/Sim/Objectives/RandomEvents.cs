using System;

namespace AgeOfVillages.Sim
{
    public enum RandomEventKind : byte { None, Merchant, Deserters, Drought, GoldStrike, Sandstorm, Wanted, Revival, Homesteaders }

    /// <summary>
    /// The small random events of a match with objectives (see <see cref="ObjectiveSystem"/>): events.count of the
    /// kinds, drawn from the objective's generator at the start, one in each equal stretch of
    /// [events.firstTicks, events.lastTicks), moved clear of the objective rounds so the two never pile up.
    /// <list type="bullet">
    /// <item>Merchant: a travelling merchant stops at a fair spot with one item of his tier; the first side to stand
    /// with him captureTicks with no enemy hero there buys it, free, for its hero nearest him (a full hero takes the
    /// item's price in its purse instead).</item>
    /// <item>Deserters: a squad of count units walks off from a spot and joins the hero nearest it, in its lane.</item>
    /// <item>Drought: a well runs dry in the town ahead (more structure hp): it loses amount food over the duration.</item>
    /// <item>Gold strike: gold shows at a random gold point (else a fair spot): holding it captureTicks pays the town
    /// gold and each hero there purse.</item>
    /// <item>Sandstorm: everyone moves percent slower for the duration.</item>
    /// <item>Wanted: a poster on the hero with the most kills (ties: higher level, lower index): killed within the
    /// duration, the other side's heroes get purse each and its town gold; alive at the end, he collects purse himself.</item>
    /// <item>Revival: a tent meeting: dead heroes of both sides come back twice as fast for the duration.</item>
    /// <item>Homesteaders: a wagon train settles with the town behind: amount food and count people (within housing).</item>
    /// </list>
    /// </summary>
    public static class RandomEvents
    {
        public static RandomEventKind KindOf(string kind)
        {
            switch (kind)
            {
                case "merchant": return RandomEventKind.Merchant;
                case "deserters": return RandomEventKind.Deserters;
                case "drought": return RandomEventKind.Drought;
                case "goldstrike": return RandomEventKind.GoldStrike;
                case "sandstorm": return RandomEventKind.Sandstorm;
                case "wanted": return RandomEventKind.Wanted;
                case "revival": return RandomEventKind.Revival;
                case "homesteaders": return RandomEventKind.Homesteaders;
                default: return RandomEventKind.None;
            }
        }

        public static RandomEventKind KindOf(MatchState s, ObjectiveRandomEvent e)
        {
            var defs = ObjectiveDefs.Shipped;
            if (defs == null || e.Kind < 0 || e.Kind >= defs.events.kinds.Count) return RandomEventKind.None;
            return KindOf(defs.events.kinds[e.Kind].kind);
        }

        /// <summary>The event under way now (started, not done), or null.</summary>
        public static ObjectiveRandomEvent Live(MatchState s)
        {
            if (!ObjectiveSystem.On(s)) return null;
            foreach (var e in s.Objective.Schedule) if (e.Started && !e.Done) return e;
            return null;
        }

        internal static void Plan(MatchState s, GameDefs d, ObjectiveDefs defs)
        {
            var st = s.Objective;
            var r = defs.events;
            int n = Math.Min(r.count, r.kinds.Count);
            var order = new int[r.kinds.Count];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            for (int i = 0; i < n; i++)
            {
                int j = i + st.Next(order.Length - i);
                int tmp = order[i]; order[i] = order[j]; order[j] = tmp;
            }
            int span = Math.Max(n, r.lastTicks - r.firstTicks), slot = span / Math.Max(1, n);
            for (int i = 0; i < n; i++)
            {
                int tick = r.firstTicks + i * slot + st.Next(Math.Max(1, slot * 2 / 3));
                tick = ClearOfRounds(defs, st, tick, defs.events.kinds[order[i]].durationTicks);
                st.Schedule.Add(new ObjectiveRandomEvent { Kind = order[i], Tick = tick });
            }
        }

        // Moves an event that would overlap a round (its warning to its longest end, with a margin) to just after it.
        static int ClearOfRounds(ObjectiveDefs defs, ObjectiveState st, int tick, int duration)
        {
            if (st.Objective < 0 || st.Rotates) return tick; // big fights: Start waits for room instead
            var t = defs.timing;
            var o = defs.objectives[st.Objective];
            const int margin = 200;
            for (int start = t.firstStartTicks; start < tick + duration + t.warningTicks + margin + t.repeatTicks; start += t.repeatTicks)
            {
                if (t.lastStartTicks > 0 && start > t.lastStartTicks) break;
                int from = start - t.warningTicks - margin, to = start + o.activeTicks + margin;
                if (tick + duration > from && tick < to) tick = to;
            }
            return tick;
        }

        internal static void Step(MatchState s, GameDefs d, ObjectiveDefs defs)
        {
            var st = s.Objective;
            for (int i = 0; i < st.Schedule.Count; i++)
            {
                var e = st.Schedule[i];
                if (e.Done) continue;
                var def = defs.events.kinds[e.Kind];
                if (!e.Started)
                {
                    if (s.Tick < e.Tick || (st.Rotates && !Room(s, defs, def))) continue;
                    Start(s, d, defs, e, def, i);
                    if (st.Rotates && !e.Done) e.Ticks = Math.Min(e.Ticks, TicksFree(s, defs));
                    continue;
                }
                Run(s, d, e, def, i);
            }
        }

        // Big fights: ticks until the next fight's warning, less the margin (a match with no more fights: plenty).
        static int TicksFree(MatchState s, ObjectiveDefs defs)
        {
            if (!ObjectiveSystem.MoreToCome(s)) return int.MaxValue;
            return Math.Max(1, s.Objective.NextStart - ObjectiveSystem.Timing(s).warningTicks - defs.events.marginTicks - s.Tick);
        }

        // Big fights: one small event at a time, only between fights and with enough time before the next.
        static bool Room(MatchState s, ObjectiveDefs defs, RandomEventDef def)
        {
            var st = s.Objective;
            if (st.Phase == ObjectivePhase.Warning || st.Phase == ObjectivePhase.Active || Live(s) != null) return false;
            if (st.SettledAt >= 0 && s.Tick < st.SettledAt + defs.events.marginTicks) return false;
            return TicksFree(s, defs) >= Math.Max(1, Math.Min(def.durationTicks, defs.events.minRoomTicks));
        }

        static void Start(MatchState s, GameDefs d, ObjectiveDefs defs, ObjectiveRandomEvent e, RandomEventDef def, int index)
        {
            var st = s.Objective;
            e.Started = true;
            e.Ticks = Math.Max(1, def.durationTicks);
            var kind = KindOf(def.kind);
            switch (kind)
            {
                case RandomEventKind.Merchant:
                    e.Pos = Site(s, defs);
                    e.Item = RareItem(s, d, def.tier);
                    break;
                case RandomEventKind.GoldStrike:
                    e.Pos = GoldPoint(s, defs);
                    break;
                case RandomEventKind.Deserters:
                {
                    e.Pos = Site(s, defs);
                    int hero = NearestHero(s, e.Pos, -1);
                    ObjectiveSystem.Emit(s, ObjectiveEventKind.EventStart, hero >= 0 ? s.Heroes[hero].Owner : -1, e.Kind, e.Pos, hero, e.Kind);
                    if (hero >= 0)
                    {
                        var h = s.Heroes[hero];
                        var u = ObjectiveSystem.HeroAt(s, hero);
                        e.Player = h.Owner; e.Hero = hero;
                        int n = ObjectiveRewards.SpawnUnits(s, d, h.Owner, h.Lane, u.Pos, def.unit, def.count, def.percent, def.percent, def.durationTicks);
                        ObjectiveSystem.Emit(s, ObjectiveEventKind.Reward, h.Owner, n, u.Pos, h.Lane, -1);
                    }
                    End(s, e, e.Player);
                    return;
                }
                case RandomEventKind.Drought:
                {
                    e.Player = Ahead(s, d, true);
                    if (e.Player < 0) e.Player = st.Next(2);
                    var fx = new ObjectiveEffect { Kind = ObjectiveEffectKind.Drought, Player = e.Player, Ticks = e.Ticks, Target = def.amount * 1000 };
                    st.Effects.Add(fx);
                    break;
                }
                case RandomEventKind.Sandstorm:
                    ObjectiveSystem.AddEffect(s, ObjectiveEffectKind.Slow, -1, e.Ticks, def.percent);
                    break;
                case RandomEventKind.Revival:
                    ObjectiveSystem.AddEffect(s, ObjectiveEffectKind.FastRespawn, -1, e.Ticks, 100);
                    break;
                case RandomEventKind.Wanted:
                {
                    int pick = -1, kills = -1;
                    for (int i = 0; i < s.Heroes.Length; i++)
                    {
                        var h = s.Heroes[i];
                        if (ObjectiveSystem.HeroAt(s, i) == null) continue;
                        int k = KillCredit.Kills(s, h);
                        if (pick >= 0 && (k < kills || (k == kills && h.Level <= s.Heroes[pick].Level))) continue;
                        pick = i; kills = k;
                    }
                    if (pick < 0) { e.Started = true; End(s, e, -1); return; }
                    e.Hero = pick; e.Player = s.Heroes[pick].Owner;
                    e.Progress = KillCredit.Deaths(s, s.Heroes[pick]);
                    break;
                }
                case RandomEventKind.Homesteaders:
                {
                    int behind = Ahead(s, d, false);
                    ObjectiveSystem.Emit(s, ObjectiveEventKind.EventStart, behind, e.Kind, default(Vec2i), -1, e.Kind);
                    for (int p = 0; p < 2; p++)
                    {
                        if (behind >= 0 && p != behind) continue;
                        int share = behind >= 0 ? 1 : 2;
                        var town = s.Players[p];
                        town.Food += def.amount * 1000 / share;
                        town.Population = Math.Min(town.PopulationCap, town.Population + def.count / share);
                    }
                    e.Player = behind;
                    End(s, e, behind);
                    return;
                }
            }
            int about = kind == RandomEventKind.Drought || kind == RandomEventKind.Wanted ? e.Player : -1;
            ObjectiveSystem.Emit(s, ObjectiveEventKind.EventStart, about, e.Kind, e.Pos, e.Hero, e.Kind);
        }

        static void Run(MatchState s, GameDefs d, ObjectiveRandomEvent e, RandomEventDef def, int index)
        {
            var kind = KindOf(def.kind);
            if (kind == RandomEventKind.Merchant || kind == RandomEventKind.GoldStrike)
            {
                ObjectiveSystem.Count(s, e.Pos, Math.Max(1000, def.radius), out int p0, out int p1);
                int side = p0 > 0 && p1 == 0 ? 0 : p1 > 0 && p0 == 0 ? 1 : -1;
                if (side >= 0)
                {
                    if (e.Capturer != side) { e.Capturer = side; e.Progress = 0; }
                    if (++e.Progress >= Math.Max(1, def.captureTicks))
                    {
                        if (kind == RandomEventKind.Merchant) Sell(s, d, e, side);
                        else
                        {
                            s.Players[side].Gold += def.gold * 1000;
                            ObjectiveRewards.PayHeroes(s, d, side, e.Pos, Math.Max(1000, def.radius), def.purse, 0);
                        }
                        End(s, e, side);
                        return;
                    }
                }
                else if (p0 == 0 && p1 == 0 && e.Progress > 0) e.Progress--;
            }
            if (kind == RandomEventKind.Wanted)
            {
                var h = s.Heroes[e.Hero];
                if (KillCredit.Deaths(s, h) > e.Progress || (KillCredit.Deaths(s, h) == 0 && ObjectiveSystem.HeroAt(s, e.Hero) == null))
                {
                    int other = Sides.Rival(s, h.Owner);
                    s.Players[other].Gold += def.gold * 1000;
                    ObjectiveRewards.PayHeroes(s, d, other, default(Vec2i), 0, def.purse, 0);
                    End(s, e, other);
                    return;
                }
            }
            if (--e.Ticks > 0) return;
            if (kind == RandomEventKind.Wanted)
            {
                var h = s.Heroes[e.Hero];
                h.Purse += def.purse * 1000;
                End(s, e, h.Owner);
                return;
            }
            End(s, e, kind == RandomEventKind.Drought ? Sides.Rival(s, e.Player) : -1);
        }

        static void End(MatchState s, ObjectiveRandomEvent e, int player)
        {
            e.Done = true;
            e.Ticks = 0;
            ObjectiveSystem.Emit(s, ObjectiveEventKind.EventEnd, player, e.Kind, e.Pos, e.Hero, e.Kind);
        }

        // The merchant's item goes to the side's hero nearest him that has room; with none, its price to the nearest.
        static void Sell(MatchState s, GameDefs d, ObjectiveRandomEvent e, int side)
        {
            int buyer = NearestHero(s, e.Pos, side, d.shop != null ? d.shop.heroSlots : 0);
            if (buyer < 0) buyer = NearestHero(s, e.Pos, side);
            if (buyer < 0) return;
            var h = s.Heroes[buyer];
            var u = ObjectiveSystem.HeroAt(s, buyer);
            e.Hero = buyer;
            if (e.Item >= 0 && d.shop != null && h.Items.Count < d.shop.heroSlots && u != null)
            {
                int before = u.MaxHp;
                h.Items.Add(e.Item);
                HeroSystem.ApplyLevel(d, h, u);
                if (u.MaxHp > before) u.Hp += u.MaxHp - before;
            }
            else if (e.Item >= 0 && d.shop != null) h.Purse += d.shop.items[e.Item].price * 1000;
        }

        // A random item of the tier from the shop's list (-1 with no shop or none of that tier).
        static int RareItem(MatchState s, GameDefs d, int tier)
        {
            if (d.shop == null || d.shop.items == null) return -1;
            int n = 0;
            foreach (var it in d.shop.items) if (it.tier == tier) n++;
            if (n == 0) return -1;
            int pick = s.Objective.Next(n);
            for (int i = 0; i < d.shop.items.Count; i++)
                if (d.shop.items[i].tier == tier && pick-- == 0) return i;
            return -1;
        }

        static Vec2i Site(MatchState s, ObjectiveDefs defs)
        {
            var sites = defs.events.sites;
            if (sites == null || sites.Count == 0) return ObjectiveSites.At(s.Map, null);
            return ObjectiveSites.At(s.Map, sites[s.Objective.Next(sites.Count)]);
        }

        // A random gold resource point outside both build zones, else a fair spot.
        static Vec2i GoldPoint(MatchState s, ObjectiveDefs defs)
        {
            var pts = s.Map.ResourcePoints;
            int n = 0;
            if (pts != null) foreach (var p in pts) if (p.Kind == Resource.Gold) n++;
            if (n == 0) return Site(s, defs);
            int pick = s.Objective.Next(n);
            foreach (var p in pts)
                if (p.Kind == Resource.Gold && pick-- == 0) return Geo.TileCenter(p.Pos);
            return Site(s, defs);
        }

        /// <summary>The living hero nearest the spot (of the side, or either with -1; with fewer than slots items when slots is above 0), ties to the lowest index.</summary>
        internal static int NearestHero(MatchState s, Vec2i at, int side, int slots = 0)
        {
            int pick = -1;
            long best = 0;
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                if (side >= 0 && h.Owner != side) continue;
                var u = ObjectiveSystem.HeroAt(s, i);
                if (u == null) continue;
                if (slots > 0 && h.Items.Count >= slots) continue;
                long dist = Geo.DistSq(u.Pos, at);
                if (pick >= 0 && dist >= best) continue;
                pick = i; best = dist;
            }
            return pick;
        }

        // The side with more structure hp (ahead) or less (behind); -1 on a tie.
        static int Ahead(MatchState s, GameDefs d, bool ahead)
        {
            int h0 = LaneSystem.StructureHealth(s, 0, d), h1 = LaneSystem.StructureHealth(s, 1, d);
            if (h0 == h1) return -1;
            bool zeroAhead = h0 > h1;
            return zeroAhead == ahead ? 0 : 1;
        }
    }
}
