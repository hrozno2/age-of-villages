using System;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The landmark: one great building a town, from four. Heroes with gold to spare pay to have it raised faster; the
    /// rival can burn it before it stands, and its effect ends when it falls.
    /// </summary>
    public static class TownLandmarks
    {
        /// <summary>The effect of the landmark the side has standing, or null.</summary>
        public static LandmarkDef Of(MatchState s, GameDefs d, int player)
        {
            var side = PaceSystem.Side(s, player);
            return side == null || side.Landmark < 0 ? null : d.pace.landmarks.list[side.Landmark];
        }

        /// <summary>Index into pace.landmarks.list of this building def, or -1.</summary>
        public static int IndexOf(GameDefs d, int def)
        {
            if (d.pace == null || !d.pace.on || d.pace.landmarks == null || def < 0 || def >= d.buildings.Count) return -1;
            var list = d.pace.landmarks.list;
            for (int k = 0; k < list.Count; k++) if (ReferenceEquals(list[k].building, d.buildings[def])) return k;
            return -1;
        }

        internal static bool AddDefs(GameDefs d)
        {
            bool added = false;
            foreach (var l in d.pace.landmarks.list)
                if (DefIndex.Building(d, l.building.id) < 0) { d.buildings.Add(l.building); added = true; }
            return added;
        }

        public static PlacementResult CheckPlace(MatchState s, GameDefs d, int player, int def)
        {
            if (IndexOf(d, def) < 0) return PlacementResult.Ok;
            if (!PaceSystem.On(s)) return PlacementResult.UnknownBuilding;
            foreach (var b in s.Buildings) if (b.Owner == player && b.Hp > 0 && IndexOf(d, b.Def) >= 0) return PlacementResult.PostCap;
            return PlacementResult.Ok;
        }

        internal static void Step(MatchState s, GameDefs d, int player, PaceSide side)
        {
            int up = -1, rising = -1;
            Building site = null;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || b.Hp <= 0) continue;
                int k = IndexOf(d, b.Def);
                if (k < 0) continue;
                if (b.Complete) up = k; else { rising = k; site = b; }
            }
            if (rising >= 0 && side.Rising < 0) s.Pace.Add(s.Tick, PaceEventKind.LandmarkBegun, player, rising);
            if (up >= 0 && side.Landmark < 0) { side.LandmarkAt = s.Tick; side.FreeTrainIn = 0; s.Pace.Add(s.Tick, PaceEventKind.LandmarkUp, player, up); }
            if (up < 0 && (side.Landmark >= 0 || (side.Rising >= 0 && rising < 0))) s.Pace.Add(s.Tick, PaceEventKind.LandmarkLost, player, Math.Max(side.Landmark, side.Rising));
            side.Landmark = up;
            side.Rising = rising;
            if (s.Tick % 10 == 0 && site != null && site.BuildProgress > 0) Gift(s, d, player, site);
            var l = Of(s, d, player);
            if (l == null || s.Tick % 100 != 0) return;
            if (l.healPercent > 0)
                foreach (var h in s.Heroes)
                {
                    var u = h.Owner == player ? HeroSystem.HeroUnit(s, h) : null;
                    if (u != null && u.Hp < u.MaxHp) u.Hp = Math.Min(u.MaxHp, u.Hp + (int)((long)u.MaxHp * l.healPercent / 100));
                }
            if (l.mendPercent > 0)
                foreach (var b in s.Buildings)
                {
                    if (b.Owner != player || b.Hp <= 0 || !b.Complete || d.buildings[b.Def].laneTier < 1) continue;
                    int max = TownTech.MaxHp(s, d, b);
                    if (b.Hp < max) b.Hp = Math.Min(max, b.Hp + (int)((long)max * l.mendPercent / 100));
                }
        }

        // Each hero with gold to spare pays for some of the work. The builder still has to finish it.
        static void Gift(MatchState s, GameDefs d, int player, Building b)
        {
            var r = d.pace.landmarks;
            var def = d.buildings[b.Def];
            foreach (var h in s.Heroes)
            {
                if (h.Owner != player || SparePurses.Of(s, d, h) < r.giftGold * 1000 || b.BuildProgress + r.giftTicks >= def.buildTicks) continue;
                h.Purse -= r.giftGold * 1000;
                s.Pace.Sides[player].PursePaid += r.giftGold * 1000;
                int top = BuilderSystem.CurveTop(s, d, b, def); // rain or ash: the build curve rises to the lower max
                long was = (long)top * b.BuildProgress / def.buildTicks;
                b.BuildProgress += r.giftTicks;
                b.Hp += (int)((long)top * b.BuildProgress / def.buildTicks - was);
                if (b.Hp > top) b.Hp = top;
            }
        }

        /// <summary>A hero fell: a hospital has it back sooner.</summary>
        internal static void HeroDown(MatchState s, GameDefs d, HeroState h)
        {
            var l = Of(s, d, h.Owner);
            if (l != null && l.respawnPercent > 0) h.RespawnTicks = Math.Max(1, (int)((long)h.RespawnTicks * (100 - l.respawnPercent) / 100));
        }

        /// <summary>Damage queued for buildings this tick, lowered for a town with a citadel.</summary>
        internal static void Guard(MatchState s, GameDefs d, int[] damage)
        {
            if (!PaceSystem.On(s)) return;
            for (int i = 0; i < s.Buildings.Count && i < damage.Length; i++)
            {
                if (damage[i] <= 0) continue;
                var l = Of(s, d, s.Buildings[i].Owner);
                if (l != null && l.guardPercent > 0) damage[i] = (int)((long)damage[i] * (100 - l.guardPercent) / 100);
            }
        }
    }
}
