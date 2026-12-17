using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// Rules the match state must keep after every tick, whatever was played: no negative stock or timers, health in
    /// range, nothing outside the map or on a blocked tile, no reference to an entity that is gone, no duplicate ids,
    /// worker counts that add up, buildings on their own footprint, the Town Wall's ring consistent. Public members only
    /// (the Unity test assembly has no InternalsVisibleTo). Check returns the broken rules as plain lines; empty is good.
    /// </summary>
    public static class Invariants
    {
        public static List<string> Check(MatchState s, GameDefs d)
        {
            var bad = new List<string>();
            try { CheckAll(s, d, bad); }
            catch (Exception e) { bad.Add("invariant check threw: " + e.GetType().Name + " " + e.Message + "\n" + e.StackTrace); }
            return bad;
        }

        /// <summary>Throws with every broken rule when any is broken.</summary>
        public static void Assert(MatchState s, GameDefs d, string where = "")
        {
            var bad = Check(s, d);
            if (bad.Count > 0) throw new InvalidOperationException("tick " + s.Tick + " " + where + ": " + string.Join("; ", bad));
        }

        static void CheckAll(MatchState s, GameDefs d, List<string> bad)
        {
            var map = s.Map;
            int w = map.Width * Geo.Tile, h = map.Height * Geo.Tile;

            // Ids: unique across buildings and units, all below NextEntityId.
            var ids = new HashSet<int>();
            var buildings = new Dictionary<int, Building>();
            var units = new Dictionary<int, Unit>();
            foreach (var b in s.Buildings)
            {
                if (b.Id <= 0 || b.Id >= s.NextEntityId) bad.Add("building id " + b.Id + " out of range");
                if (!ids.Add(b.Id)) bad.Add("duplicate id " + b.Id + " (building)");
                buildings[b.Id] = b;
            }
            foreach (var u in s.Units)
            {
                if (u.Id <= 0 || u.Id >= s.NextEntityId) bad.Add("unit id " + u.Id + " out of range");
                if (!ids.Add(u.Id)) bad.Add("duplicate id " + u.Id + " (unit)");
                units[u.Id] = u;
            }

            // Players.
            for (int p = 0; p < s.Players.Length; p++)
            {
                var pl = s.Players[p];
                if (pl.Food < 0 || pl.Wood < 0 || pl.Gold < 0) bad.Add("p" + p + " negative stock " + pl.Food + "/" + pl.Wood + "/" + pl.Gold);
                if (pl.Population < 0 || pl.Enlisted < 0 || pl.PopulationCap < 0) bad.Add("p" + p + " negative population " + pl.Population + "/" + pl.Enlisted + "/" + pl.PopulationCap);
                if (pl.WaveCountdown < 0) bad.Add("p" + p + " negative wave countdown");
                if (pl.TargetId < 0 || pl.TargetId >= Targets.Count(s)) bad.Add("p" + p + " target " + pl.TargetId + " out of range");
                int assigned = 0;
                foreach (var b in s.Buildings) if (b.Owner == p) assigned += b.Assigned;
                // Enlisting or starving later in a tick can leave more assigned than free until the next economy step
                // trims it: see StaleRefs.
                for (int i = 0; i < pl.BoardSlots.Length; i++)
                {
                    int def = pl.BoardSlots[i];
                    if (def < -1 || (d.units != null && def >= d.units.Count)) bad.Add("p" + p + " board slot " + i + " holds def " + def);
                    int uid = pl.SlotUnitId[i];
                    if (uid != 0 && !units.ContainsKey(uid)) bad.Add("p" + p + " board slot " + i + " points at gone unit " + uid);
                }
                for (int i = 0; i < pl.HeldBack.Length; i++) if (pl.HeldBack[i] < 0 || pl.TokensSeen[i] < 0) bad.Add("p" + p + " negative token count, def " + i);
            }

            // Buildings: footprint on the map and in the occupancy grid, health and workers in range.
            foreach (var b in s.Buildings)
            {
                var def = d.buildings[b.Def];
                string tag = "building " + b.Id + " (" + def.id + ", p" + b.Owner + ")";
                if (b.Owner < 0 || b.Owner >= s.Players.Length) bad.Add(tag + " has owner " + b.Owner);
                // A fallen hall stays listed on the tick that decides the match.
                if (b.Hp <= 0 && !(def.id == Placement.TownHallId && s.Winner != Winner.None)) bad.Add(tag + " still listed at hp " + b.Hp);
                int max = TownTech.MaxHp(s, d, b);
                if (b.Hp > max) bad.Add(tag + " hp " + b.Hp + " above max " + max);
                if (b.Assigned < 0 || b.Assigned > def.workers) bad.Add(tag + " assigned " + b.Assigned + " of " + def.workers);
                if (b.Workers < 0 || b.Workers > b.Assigned) bad.Add(tag + " workers " + b.Workers + " vs assigned " + b.Assigned);
                if (!b.Complete && b.Assigned > 0) bad.Add(tag + " unfinished but staffed");
                if (b.BuildProgress < 0) bad.Add(tag + " negative build progress");
                if (b.Cooldown < 0) bad.Add(tag + " negative cooldown " + b.Cooldown);
                for (int y = b.Origin.Y; y < b.Origin.Y + def.height; y++)
                    for (int x = b.Origin.X; x < b.Origin.X + def.width; x++)
                    {
                        if (!map.InBounds(x, y)) { bad.Add(tag + " footprint off the map at " + x + "," + y); continue; }
                        int at = s.Occupancy.BuildingAt(new TilePos(x, y));
                        if (at != b.Id) bad.Add(tag + " tile " + x + "," + y + " held by " + at);
                    }
            }
            // Every occupied tile belongs to a listed building whose footprint covers it.
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    int at = s.Occupancy.BuildingAt(new TilePos(x, y));
                    if (at == 0) continue;
                    if (!buildings.TryGetValue(at, out var b)) { bad.Add("tile " + x + "," + y + " held by gone building " + at); continue; }
                    var def = d.buildings[b.Def];
                    if (x < b.Origin.X || y < b.Origin.Y || x >= b.Origin.X + def.width || y >= b.Origin.Y + def.height)
                        bad.Add("tile " + x + "," + y + " held by building " + at + " whose footprint is elsewhere");
                }

            // Units.
            foreach (var u in s.Units)
            {
                string tag = "unit " + u.Id + (u.IsHero ? " (hero " + u.HeroIndex + ")" : " (def " + u.Def + ", p" + u.Owner + ")");
                if (u.Hp <= 0) bad.Add(tag + " still listed at hp " + u.Hp);
                if (u.MaxHp <= 0 || u.Hp > u.MaxHp) bad.Add(tag + " hp " + u.Hp + "/" + u.MaxHp);
                if (u.Pos.X < 0 || u.Pos.Y < 0 || u.Pos.X >= w || u.Pos.Y >= h) bad.Add(tag + " off the map at " + u.Pos.X + "," + u.Pos.Y);
                if (u.Cooldown < 0 || u.StunTicks < 0) bad.Add(tag + " negative cooldown/stun " + u.Cooldown + "/" + u.StunTicks);
                if (u.Owner < 0 || u.Owner > Camps.Neutral) bad.Add(tag + " owner " + u.Owner);
                // A target or blocker that died this tick is cleared on the unit's next combat or movement step: see StaleRefs.
                if (u.IsHero)
                {
                    if (u.HeroIndex < 0 || u.HeroIndex >= s.Heroes.Length || s.Heroes[u.HeroIndex].UnitId != u.Id) bad.Add(tag + " is not its hero's unit");
                }
            }

            // Heroes.
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var e = s.Heroes[i];
                string tag = "hero " + i;
                if (e.Index != i) bad.Add(tag + " index " + e.Index);
                if (e.Level < 1 || e.Xp < 0) bad.Add(tag + " level/xp " + e.Level + "/" + e.Xp);
                if (e.Purse < 0) bad.Add(tag + " negative purse " + e.Purse);
                if (e.RespawnTicks < 0 || e.SaloonCooldown < 0 || e.AggroTicks < 0) bad.Add(tag + " negative timer " + e.RespawnTicks + "/" + e.SaloonCooldown + "/" + e.AggroTicks);
                if (e.Goal < 0 || e.Goal >= Targets.Count(s)) bad.Add(tag + " goal " + e.Goal + " out of range");
                if (e.Lane < 0 || (map.Lanes.Length > 0 && e.Lane >= map.Lanes.Length)) bad.Add(tag + " lane " + e.Lane);
                if (e.UnitId != 0)
                {
                    if (!units.TryGetValue(e.UnitId, out var u)) bad.Add(tag + " unit " + e.UnitId + " is gone");
                    else if (!u.IsHero || u.HeroIndex != i) bad.Add(tag + " unit " + e.UnitId + " is not a hero unit of it");
                    if (e.Mode == HeroMode.Dead) bad.Add(tag + " dead with a unit");
                }
                else if (e.Mode != HeroMode.Dead && d.heroes != null && d.heroes.Count > 0) bad.Add(tag + " has no unit in mode " + e.Mode);
                if (d.shop != null && d.shop.items != null)
                    foreach (int it in e.Items) if (it < 0 || it >= d.shop.items.Count) bad.Add(tag + " owns item " + it);
            }

            // Builders.
            foreach (var b in s.Builders)
            {
                if (b.Pos.X < 0 || b.Pos.Y < 0 || b.Pos.X >= w || b.Pos.Y >= h) bad.Add("builder " + b.Owner + " off the map");
                foreach (var o in b.Queue)
                    if (!buildings.TryGetValue(o.BuildingId, out var site)) bad.Add("builder " + b.Owner + " queues gone building " + o.BuildingId);
                    else if (site.Owner != b.Owner) bad.Add("builder " + b.Owner + " queues another's building " + o.BuildingId);
            }

            // Capture points.
            foreach (var c in s.Points)
            {
                if (c.Owner < -1 || c.Owner >= s.Players.Length || c.Capturer < -1 || c.Capturer >= s.Players.Length) bad.Add("point " + c.Id + " owner/capturer " + c.Owner + "/" + c.Capturer);
                if (c.Progress < 0) bad.Add("point " + c.Id + " negative progress");
            }

            // Haulers.
            var haulerIds = new HashSet<int>();
            foreach (var hl in s.Gather.Haulers)
            {
                string tag = "hauler " + hl.Id + " (p" + hl.Owner + ")";
                if (!haulerIds.Add(hl.Id)) bad.Add("duplicate " + tag);
                // A gone camp or drop-off is let go on the next gather step: see StaleRefs.
                if (buildings.TryGetValue(hl.CampId, out var camp) && camp.Owner != hl.Owner) bad.Add(tag + " works for another's camp " + hl.CampId);
                if (hl.Carry < 0 || hl.Timer < 0) bad.Add(tag + " carry/timer " + hl.Carry + "/" + hl.Timer);
                if (hl.Pos.X < 0 || hl.Pos.Y < 0 || hl.Pos.X >= w || hl.Pos.Y >= h) bad.Add(tag + " off the map");
            }

            // Hero Shop.
            for (int p = 0; p < s.Shop.Players.Length; p++)
            {
                var sp = s.Shop.Players[p];
                if (sp == null) continue;
                string tag = "shop p" + p;
                // Soak round two (extreme states): a shop that fell stays named, by design (ShopSystem.BuildingOf then
                // finds none and the shop stands idle); a standing one must be the owner's Hero Shop.
                if (sp.BuildingId != 0 && buildings.TryGetValue(sp.BuildingId, out var shopB) && (shopB.Owner != p || shopB.Def < 0 || shopB.Def >= d.buildings.Count || d.buildings[shopB.Def].id != ShopSystem.ShopId))
                    bad.Add(tag + " building " + sp.BuildingId + " is not its shop");
                if (d.shop != null)
                {
                    foreach (int it in sp.Queue) if (it < 0 || it >= d.shop.items.Count) bad.Add(tag + " queues item " + it);
                    foreach (int it in sp.Shelf) if (it < 0 || it >= d.shop.items.Count) bad.Add(tag + " shelves item " + it);
                    if (sp.Shelf.Count > d.shop.shelfSlots) bad.Add(tag + " shelf " + sp.Shelf.Count + " > " + d.shop.shelfSlots);
                }
                if (sp.Shelf.Count != sp.ShelfIdle.Count || sp.Shelf.Count != sp.ShelfFor.Count || sp.Shelf.Count != sp.ShelfAt.Count)
                    bad.Add(tag + " shelf lists differ in length " + sp.Shelf.Count + "/" + sp.ShelfIdle.Count + "/" + sp.ShelfFor.Count + "/" + sp.ShelfAt.Count);
                if (sp.Progress < 0) bad.Add(tag + " negative progress");
                // Heroes get items only by buying them at the shop or from the wagon, and never lose one.
                int owned = 0;
                for (int slot = 0; slot < s.TeamSize; slot++) { var th = Teams.At(s, p, slot); if (th != null) owned += th.Items.Count; }
                if (owned != sp.Sold) bad.Add(tag + " heroes own " + owned + " items but " + sp.Sold + " were sold");
                var seen = new HashSet<int>();
                foreach (int slot in sp.Serving)
                    if (slot < 0 || slot >= s.TeamSize || !seen.Add(slot)) bad.Add(tag + " serving order holds " + slot);
                foreach (int f in sp.ShelfFor) if (f < -1 || f >= s.TeamSize) bad.Add(tag + " shelf item for slot " + f);
                var cart = sp.Wagon != null ? sp.Wagon.Cart : null;
                if (sp.Wagon != null && sp.Wagon.Cooldown < 0) bad.Add(tag + " wagon negative cooldown");
                if (cart != null)
                {
                    if (cart.Items.Count != cart.For.Count) bad.Add(tag + " wagon items/for differ");
                    if (cart.Hp <= 0 || cart.Hp > cart.MaxHp) bad.Add(tag + " wagon hp " + cart.Hp + "/" + cart.MaxHp);
                    if (cart.Pos.X < 0 || cart.Pos.Y < 0 || cart.Pos.X >= w || cart.Pos.Y >= h) bad.Add(tag + " wagon off the map");
                    // For: the team slot, or -2 - slot for a hero it could not pay for (the item rides home).
                    foreach (int f in cart.For) { int slot = f < -1 ? -2 - f : f; if (slot < 0 || slot >= s.TeamSize) bad.Add(tag + " wagon item for slot " + f); }
                }
            }

            // Support: calls and cooldowns.
            for (int p = 0; p < s.Support.Sides.Length; p++)
            {
                var side = s.Support.Sides[p];
                if (side.Call < 0 || side.Call > TeamCalls.Kinds) bad.Add("support p" + p + " call " + side.Call);
                if (side.Call == 1 + (int)TeamCallKind.GroupUp && (side.CallLane < 0 || side.CallLane >= Math.Max(1, map.Lanes.Length))) bad.Add("support p" + p + " group-up lane " + side.CallLane);
                foreach (int b in side.Boons) if (b < 0 || b > (int)Boon.Bank) bad.Add("support p" + p + " boon " + b);
            }

            // Town Wall.
            for (int p = 0; p < s.Fort.Sides.Length; p++)
            {
                var f = s.Fort.Sides[p];
                string tag = "wall p" + p;
                if (f.Ring.Count != f.Gate.Count) bad.Add(tag + " ring/gate lists differ");
                if (f.Raise < 0 || f.Raise > f.Ring.Count) bad.Add(tag + " raise index " + f.Raise + " of " + f.Ring.Count);
                if (f.Level < 0 || f.Sections < 0 || f.Lost < 0 || f.Gaps < 0) bad.Add(tag + " negative level/sections/lost/gaps");
                if (f.Pending != 0 && f.Pending != f.Level + 1) bad.Add(tag + " pending " + f.Pending + " at level " + f.Level);
                if (f.Level == 0 && f.Ring.Count > 0 && f.Pending == 0) bad.Add(tag + " has a ring but no level");
                if (f.Sections > f.Ring.Count) bad.Add(tag + " sections " + f.Sections + " above the ring's " + f.Ring.Count);
            }
            if (s.Fort.AlertIds.Count != s.Fort.AlertNext.Count) bad.Add("fort alert lists differ");
            if (s.Econ.RepairIds.Count != s.Econ.RepairReady.Count) bad.Add("econ repair lists differ");

            // Camps.
            foreach (var c in s.Lane.Camps)
                if (c.RespawnTicks < 0) bad.Add("camp at " + c.Pos.X + "," + c.Pos.Y + " negative respawn");

            // Generic: no timer, cooldown or countdown anywhere in the state below zero.
            Timers(s, "s", bad, new HashSet<object>(ReferenceEqualityComparer.Instance), 0);
        }

        /// <summary>
        /// References to entities that are gone: unit targets and blockers. These may stand for a tick (the target died
        /// after the unit picked it); the harness flags one that lasts. Keys are stable across ticks.
        /// </summary>
        public static List<string> StaleRefs(MatchState s)
        {
            var list = new List<string>();
            var ids = new HashSet<int>();
            foreach (var b in s.Buildings) ids.Add(b.Id);
            var buildingIds = new HashSet<int>(ids);
            foreach (var u in s.Units) ids.Add(u.Id);
            foreach (var u in s.Units)
            {
                if (u.TargetEntityId != 0 && !ids.Contains(u.TargetEntityId)) list.Add("unit " + u.Id + (u.IsHero ? " (hero " + u.HeroIndex + ")" : "") + " targets gone entity " + u.TargetEntityId);
                if (u.Blocker != 0 && !buildingIds.Contains(u.Blocker)) list.Add("unit " + u.Id + (u.IsHero ? " (hero " + u.HeroIndex + ")" : "") + " blocked by gone building " + u.Blocker);
            }
            // A unit caught on a new building site walks off it (an own gate is open to its side).
            foreach (var u in s.Units)
            {
                int on = s.Occupancy.BuildingAt(new TilePos(u.Pos.X / Geo.Tile, u.Pos.Y / Geo.Tile));
                if (on == 0) continue;
                Building ob = null;
                foreach (var b in s.Buildings) if (b.Id == on) { ob = b; break; }
                if (ob == null || (ob.Owner == u.Owner && Walls.IsGateDef(s, ob.Def))) continue;
                list.Add("inside: unit " + u.Id + (u.IsHero ? " (hero " + u.HeroIndex + ")" : " (p" + u.Owner + ")") + " stands inside building " + on + " (p" + ob.Owner + ")");
            }
            for (int p = 0; p < s.Players.Length; p++)
            {
                int assigned = 0;
                foreach (var b in s.Buildings) if (b.Owner == p) assigned += b.Assigned;
                int free = Math.Max(0, s.Players[p].Population - s.Players[p].Enlisted);
                if (assigned > free) list.Add("p" + p + " assigned more workers than it has free people");
            }
            foreach (var h in s.Gather.Haulers)
            {
                if (!buildingIds.Contains(h.CampId)) list.Add("hauler " + h.Id + " works for gone camp " + h.CampId);
                if (h.DropId != 0 && !buildingIds.Contains(h.DropId)) list.Add("hauler " + h.Id + " walks to gone drop-off " + h.DropId);
            }
            return list;
        }

        static bool TimerName(string n)
        {
            return n.EndsWith("Ticks", StringComparison.Ordinal) || n.EndsWith("Cooldown", StringComparison.Ordinal)
                || n.EndsWith("Timer", StringComparison.Ordinal) || n.EndsWith("Countdown", StringComparison.Ordinal)
                || n == "Cooldown";
        }

        static void Timers(object o, string path, List<string> bad, HashSet<object> seen, int depth)
        {
            if (o == null || depth > 6 || !seen.Add(o)) return;
            var t = o.GetType();
            if (t.Namespace != typeof(MatchState).Namespace) return;
            if (t == typeof(MapDef) || t == typeof(Occupancy) || t == typeof(GameDefs)) return;
            foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                var v = f.GetValue(o);
                if (v == null) continue;
                if (f.FieldType == typeof(int))
                {
                    if (TimerName(f.Name) && (int)v < 0) bad.Add(path + "." + f.Name + " = " + v);
                }
                else if (f.FieldType == typeof(int[]))
                {
                    if (!TimerName(f.Name)) continue;
                    var a = (int[])v;
                    for (int i = 0; i < a.Length; i++) if (a[i] < 0) bad.Add(path + "." + f.Name + "[" + i + "] = " + a[i]);
                }
                else if (f.FieldType == typeof(List<int>))
                {
                    if (!TimerName(f.Name)) continue;
                    var a = (List<int>)v;
                    for (int i = 0; i < a.Count; i++) if (a[i] < 0) bad.Add(path + "." + f.Name + "[" + i + "] = " + a[i]);
                }
                else if (v is IList list && !(v is string))
                {
                    if (f.Name == "Events") continue; // bounded logs, written once
                    for (int i = 0; i < list.Count; i++) Timers(list[i], path + "." + f.Name + "[" + i + "]", bad, seen, depth + 1);
                }
                else if (!f.FieldType.IsValueType) Timers(v, path + "." + f.Name, bad, seen, depth + 1);
            }
        }

        sealed class ReferenceEqualityComparer : IEqualityComparer<object>
        {
            public static readonly ReferenceEqualityComparer Instance = new ReferenceEqualityComparer();
            public new bool Equals(object a, object b) { return ReferenceEquals(a, b); }
            public int GetHashCode(object o) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o); }
        }
    }
}
