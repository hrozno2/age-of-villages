using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The Ruckus's mutable state; every field is in <see cref="RuckusSystem.Checksum"/>. Empty arrays when no town has the meter.</summary>
    public sealed class RuckusState
    {
        /// <summary>Per player: the meter in milli-points (0 for a town without it).</summary>
        public int[] Meter = new int[0];
        /// <summary>Per player: whether the town is roaring.</summary>
        public bool[] Roar = new bool[0];
        /// <summary>Per player: build speed carried between ticks, in percent of a tick of work.</summary>
        public int[] BuildCarry = new int[0];
        /// <summary>Per player: roars started and posts slung, for the log and the tests.</summary>
        public int[] Roars = new int[0], Slings = new int[0];
        /// <summary>Per player: ticks until the next Scrap-Sling.</summary>
        public int[] SlingCooldown = new int[0];
        /// <summary>The slung posts standing (building ids) and the tick each falls apart.</summary>
        public List<int> PostIds = new List<int>(), PostEnds = new List<int>();
    }

    /// <summary>
    /// The Ruckus (Orcs). A town meter, 0 to ruckus.max: every attack one of the town's fighters or heroes lands adds
    /// gainPerHit, every tick one of them is hurt adds gainPerHurt, and every tick takes decayPerTick away. From
    /// buildAt the builder works buildPercent faster. At roarAt the town roars, and keeps roaring until the meter
    /// falls below roarEndsBelow: its wave fighters attack attackSpeedPercent faster and its heroes' low-health
    /// retreat threshold is roarRetreatPercent of the usual. Town ability, Scrap-Sling: a ready-built guard post
    /// placed (through the ordinary PlaceBuilding command) on a free tile by a neutral camp that one of the town's
    /// units can see; it stands sling.lifeTicks, then falls apart with no reward to anyone.
    /// </summary>
    public static class RuckusSystem
    {
        /// <summary>The meter's numbers: the core game has its own.</summary>
        public static RuckusRules Rules(MatchState s, GameDefs d) { return Stream.On(s) ? d.houseRules.stream.ruckus : d.peoples != null ? d.peoples.ruckus : null; }

        internal static void Init(MatchState s, GameDefs d)
        {
            var st = s.Peoples.Ruckus;
            bool any = false;
            for (int p = 0; p < s.Peoples.Kind.Length; p++) any |= s.Peoples.Kind[p] == (int)PeopleKind.Ruckus;
            if (!any || d.peoples.ruckus == null) return;
            int n = s.Players.Length;
            st.Meter = new int[n]; st.Roar = new bool[n]; st.BuildCarry = new int[n];
            st.Roars = new int[n]; st.Slings = new int[n]; st.SlingCooldown = new int[n];
        }

        /// <summary>Whether any town in the match has the meter.</summary>
        public static bool Active(MatchState s) { return s.Peoples.Ruckus.Meter.Length > 0; }

        /// <summary>Whether this player's town has the meter.</summary>
        public static bool Has(MatchState s, int player)
        {
            return Active(s) && player >= 0 && player < s.Peoples.Kind.Length && s.Peoples.Kind[player] == (int)PeopleKind.Ruckus;
        }

        /// <summary>The player's meter in whole points.</summary>
        public static int Points(MatchState s, int player) { return Has(s, player) ? s.Peoples.Ruckus.Meter[player] / 1000 : 0; }

        /// <summary>Whether the player's town is roaring.</summary>
        public static bool Roaring(MatchState s, int player) { return Has(s, player) && s.Peoples.Ruckus.Roar[player]; }

        /// <summary>Whether the player's builder has the meter's build bonus now.</summary>
        public static bool BuildsFaster(MatchState s, GameDefs d, int player)
        {
            return Has(s, player) && Rules(s, d).buildPercent > 0 && s.Peoples.Ruckus.Meter[player] >= Rules(s, d).buildAt * 1000;
        }

        static void Gain(MatchState s, GameDefs d, int player, int milli)
        {
            var st = s.Peoples.Ruckus;
            if (st.Roar[player] && Rules(s, d).roarTicks > 0) return; // the core game: a roar never feeds itself
            int top = Rules(s, d).max * 1000;
            int v = st.Meter[player] + milli;
            st.Meter[player] = v > top ? top : v;
        }

        /// <summary>A unit just attacked: its town's meter rises, and a roaring town's wave fighter is ready again sooner. Returns the cooldown to set.</summary>
        public static int Struck(MatchState s, GameDefs d, Unit u, int cooldown)
        {
            if (!Has(s, u.Owner) || StreamKinds.Helps(s, d, u)) return cooldown;
            var r = Rules(s, d);
            Gain(s, d, u.Owner, r.gainPerHit);
            if (u.IsHero || !s.Peoples.Ruckus.Roar[u.Owner] || r.attackSpeedPercent <= 0) return cooldown;
            int faster = (int)((long)cooldown * 100 / (100 + r.attackSpeedPercent));
            return faster < 1 ? 1 : faster;
        }

        /// <summary>This tick's queued damage, by index into s.Units, before it lands: each hurt unit of a Ruckus town adds to its meter.</summary>
        public static void Hurt(MatchState s, GameDefs d, int[] unitDamage)
        {
            if (!Active(s)) return;
            int gain = Rules(s, d).gainPerHurt;
            if (gain <= 0) return;
            for (int i = 0; i < s.Units.Count; i++)
                if (unitDamage[i] > 0 && Has(s, s.Units[i].Owner)) Gain(s, d, s.Units[i].Owner, gain);
        }

        /// <summary>Extra ticks of work the builder does this tick (0 or 1): buildPercent of a tick, carried until it makes a whole one.</summary>
        public static int ExtraWork(MatchState s, GameDefs d, int player)
        {
            if (!BuildsFaster(s, d, player)) return 0;
            var st = s.Peoples.Ruckus;
            st.BuildCarry[player] += Rules(s, d).buildPercent;
            if (st.BuildCarry[player] < 100) return 0;
            st.BuildCarry[player] -= 100;
            return 1;
        }

        /// <summary>A hero's low-health retreat threshold (a percent of its health): cut for a roaring town's hero.</summary>
        public static int RetreatPercent(MatchState s, GameDefs d, HeroState h, int percent)
        {
            return Roaring(s, h.Owner) ? percent * Rules(s, d).roarRetreatPercent / 100 : percent;
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            if (!Active(s)) return;
            var st = s.Peoples.Ruckus;
            var r = Rules(s, d);
            for (int p = 0; p < st.Meter.Length; p++)
            {
                if (s.Peoples.Kind[p] != (int)PeopleKind.Ruckus) continue;
                // The roar starts on what this tick's fighting brought the meter to, before the tick's drain.
                if (!st.Roar[p] && st.Meter[p] >= r.roarAt * 1000) { st.Roar[p] = true; st.Roars[p]++; StreamOrcs.RoarBegins(s, d, p); }
                int v = st.Meter[p] - (st.Roar[p] && r.roarTicks > 0 ? Math.Max(1, r.max * 1000 / r.roarTicks) : r.decayPerTick);
                st.Meter[p] = v < 0 ? 0 : v;
                if (st.Roar[p] && (r.roarTicks > 0 ? st.Meter[p] == 0 : st.Meter[p] < r.roarEndsBelow * 1000)) st.Roar[p] = false;
                if (st.SlingCooldown[p] > 0) st.SlingCooldown[p]--;
            }
            for (int i = st.PostIds.Count - 1; i >= 0; i--)
            {
                if (s.Tick < st.PostEnds[i]) continue;
                Crumble(s, d, st.PostIds[i]);
                st.PostIds.RemoveAt(i); st.PostEnds.RemoveAt(i);
            }
        }

        // The post falls apart: it leaves the field and frees its tile, and nobody is paid for it.
        static void Crumble(MatchState s, GameDefs d, int id)
        {
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Id != id) continue;
                s.Occupancy.Clear(b, d.buildings[b.Def]);
                s.Buildings.RemoveAt(i);
                return;
            }
        }

        // ---- Scrap-Sling ----

        /// <summary>Ticks until the player may sling again (0: ready).</summary>
        public static int SlingWait(MatchState s, int player) { return Has(s, player) ? s.Peoples.Ruckus.SlingCooldown[player] : 0; }

        /// <summary>Ticks a slung post still stands, or 0 when the building is not one.</summary>
        public static int PostTicksLeft(MatchState s, int buildingId)
        {
            var st = s.Peoples.Ruckus;
            for (int i = 0; i < st.PostIds.Count; i++) if (st.PostIds[i] == buildingId) return Math.Max(0, st.PostEnds[i] - s.Tick);
            return 0;
        }

        /// <summary>Whether the tile lies within sling.campReach tiles of a neutral camp.</summary>
        public static bool NearCamp(MatchState s, GameDefs d, TilePos t)
        {
            int reach = Rules(s, d).sling.campReach;
            var camps = s.Lane.Camps;
            for (int i = 0; i < camps.Length; i++)
                if (Math.Abs(camps[i].Pos.X - t.X) <= reach && Math.Abs(camps[i].Pos.Y - t.Y) <= reach) return true;
            return false;
        }

        /// <summary>Whether one of the player's living fighters or heroes stands within sling.sightRange of the tile.</summary>
        public static bool InSight(MatchState s, GameDefs d, int player, TilePos t)
        {
            long r = Rules(s, d).sling.sightRange, rSq = r * r;
            var at = Geo.TileCenter(t);
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Owner == player && u.Hp > 0 && Geo.DistSq(u.Pos, at) <= rSq) return true;
            }
            return false;
        }

        /// <summary>Whether the player may sling a post onto the tile now (the ordinary placement rules, free tile and price, come after).</summary>
        internal static PlacementResult CheckSling(MatchState s, GameDefs d, int player, TilePos origin)
        {
            if (!Has(s, player) || Rules(s, d).sling == null) return PlacementResult.UnknownBuilding;
            if (s.Peoples.Ruckus.SlingCooldown[player] > 0) return PlacementResult.SlingCooldown;
            if (!NearCamp(s, d, origin)) return PlacementResult.NeedsCamp;
            if (Match.UnitOn(s, origin)) return PlacementResult.UnitInTheWay;
            if (!InSight(s, d, player, origin)) return PlacementResult.OutOfSight;
            return PlacementResult.Ok;
        }

        // The post lands finished: full health, shooting from the next tick, and on the clock.
        internal static void Slung(MatchState s, GameDefs d, Building b)
        {
            var st = s.Peoples.Ruckus;
            var sling = Rules(s, d).sling;
            var def = d.buildings[b.Def];
            b.BuildProgress = def.buildTicks;
            b.Complete = true;
            b.Hp = TownTech.MaxHp(s, d, b);
            st.PostIds.Add(b.Id); st.PostEnds.Add(s.Tick + sling.lifeTicks);
            st.SlingCooldown[b.Owner] = sling.cooldownTicks;
            st.Slings[b.Owner]++;
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            if (!Active(s)) return;
            var st = s.Peoples.Ruckus;
            h.Add(st.Meter.Length);
            for (int p = 0; p < st.Meter.Length; p++)
            {
                h.Add(st.Meter[p]); h.Add(st.Roar[p]); h.Add(st.BuildCarry[p]); h.Add(st.Roars[p]); h.Add(st.Slings[p]); h.Add(st.SlingCooldown[p]);
            }
            PeoplesSystem.Add(ref h, st.PostIds);
            PeoplesSystem.Add(ref h, st.PostEnds);
        }
    }
}
