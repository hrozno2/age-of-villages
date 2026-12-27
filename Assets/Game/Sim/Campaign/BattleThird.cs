using System;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Three sides: a band of outlaws has a camp in the middle of every trail. Now and then a group rides out of one of
    /// them, half of it at each town, and fights whatever stands in its way. They belong to nobody and pay nobody.
    /// </summary>
    public static class BattleThird
    {
        internal static void Extend(GameDefs d)
        {
            var r = d.houseRules.stream.twists;
            if (r == null || r.thirdUnits == null) return;
            foreach (string id in r.thirdUnits)
                if (DefIndex.Unit(d, id) >= 0 && !d.lane.campUnits.Exists(u => u.id == id)) d.lane.campUnits.Add(d.units[DefIndex.Unit(d, id)]);
        }

        internal static Raider Of(MatchState s, Unit u)
        {
            if (s.Mission == null || u.Owner != Camps.Neutral) return null;
            foreach (var x in s.Mission.Twist.Raiders) if (x.Id == u.Id) return x;
            return null;
        }

        /// <summary>Whether this is one of the outlaws.</summary>
        public static bool Is(MatchState s, Unit u) { return Of(s, u) != null; }

        internal static void Init(MatchState s, GameDefs d)
        {
            if (!BattleTwists.Has(s, BattleTwist.Third)) return;
            for (int lane = 0; lane < Lanes.Count(s.Map); lane++)
            {
                var walk = BattleTwists.Walk(s, 0, lane);
                var middle = walk[walk.Count / 2];
                s.Mission.Twist.Camps.Add(Geo.TileCenter(BattleTwists.Site(s, middle, 2, out var at) ? at : middle));
            }
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            if (!BattleTwists.Has(s, BattleTwist.Third)) return;
            var r = BattleTwists.Rules(d);
            var t = s.Mission.Twist;
            if (s.Tick % 10 == 0) t.Raiders.RemoveAll(x => !s.Units.Exists(u => u.Id == x.Id));
            if (s.Tick < r.thirdTicks || s.Tick % r.thirdEveryTicks != 0 || t.Raiders.Count >= r.thirdMost) return;
            int lane = t.Raids % t.Camps.Count, percent = 100 + r.thirdGrowPercent * t.Raids;
            t.Raids++;
            for (int k = 0; k < 2 * r.thirdSoldiers; k++)
            {
                string id = r.thirdUnits[k / 2 % r.thirdUnits.Count];
                int def = d.lane.campUnits.FindIndex(x => x.id == id);
                var ud = d.lane.campUnits[def];
                int hp = (int)Math.Min(1000000L, (long)ud.hp * percent / 100);
                var at = new Vec2i(t.Camps[lane].X + (k / 2 - r.thirdSoldiers / 2) * 450, t.Camps[lane].Y + (k % 2 == 0 ? 450 : -450));
                if (at.X < 0 || at.Y < 0 || !Placement.Walkable(s, at.X / Geo.Tile, at.Y / Geo.Tile)) at = t.Camps[lane];
                var u = new Unit
                {
                    Id = s.NextEntityId++, Owner = Camps.Neutral, Def = def, Slot = -1, Lane = lane, Pos = at, Hp = hp, MaxHp = hp,
                    Damage = (int)Math.Min(100000L, (long)ud.damage * percent / 100), CooldownTicks = Math.Max(1, ud.cooldownTicks),
                };
                s.Units.Add(u);
                t.Raiders.Add(new Raider { Id = u.Id, Lane = lane, Foe = k % 2 });
            }
            BattleTwists.Note(s, BattleTwist.Third, -1, lane, t.Camps[lane]);
        }
    }
}
