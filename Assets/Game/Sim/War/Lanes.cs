namespace AgeOfVillages.Sim
{
    /// <summary>Helpers over lane ids: which lane a board slot feeds, and what the next enemy structure in a lane is.</summary>
    public static class Lanes
    {
        /// <summary>Number of lanes on the map; 1 when it has no lane list.</summary>
        public static int Count(MapDef map)
        {
            return map.Lanes.Length == 0 ? 1 : map.Lanes.Length;
        }

        /// <summary>
        /// The lane a board slot's unit belongs to: its column split evenly across the lanes (with 6 columns and 3
        /// lanes, columns 0-1 are lane 0, 2-3 lane 1, 4-5 lane 2). 0 on a map without lanes.
        /// </summary>
        public static int OfSlot(GameDefs d, MapDef map, int slot)
        {
            if (map.Lanes.Length == 0) return 0;
            int column = slot % d.rules.boardCols;
            return column * map.Lanes.Length / d.rules.boardCols;
        }

        /// <summary>
        /// As above for a seat: on a map with more than two seats the columns are split over the lanes that end at its
        /// town and whose other end still stands, so a town with one lane sends everybody down it.
        /// </summary>
        public static int OfSlot(MatchState s, GameDefs d, int owner, int slot)
        {
            var lanes = s.Map.Lanes;
            if (!SeatSystem.Active(s) || lanes.Length == 0) return OfSlot(d, s.Map, slot);
            int mine = 0;
            for (int l = 0; l < lanes.Length; l++) if (Open(s, l, owner)) mine++;
            if (mine == 0) return First(s, owner);
            int cols = d.rules.boardCols, column = slot % cols;
            // Columns that do not share out evenly (six over the city's four roads) are dealt out row by row instead,
            // or two roads, the first ally's always one of them, would carry twice the others' fighters.
            int nth = cols % mine == 0 ? column * mine / cols : (column + slot / cols * (cols % mine)) % mine;
            for (int l = 0; l < lanes.Length; l++) if (Open(s, l, owner) && nth-- == 0) return l;
            return 0;
        }

        /// <summary>The nth lane that ends at the seat's town (wrapping round); n itself, wrapped, with two seats.</summary>
        public static int Nth(MatchState s, int owner, int n)
        {
            var lanes = s.Map.Lanes;
            int count = Count(s.Map);
            if (!SeatSystem.Active(s)) return n % count;
            int mine = 0;
            for (int l = 0; l < lanes.Length; l++) if (Ends(s, l, owner)) mine++;
            if (mine == 0) return n % count;
            // A town with several roads counts from the far one: the hero left over when every road has one goes there,
            // not always down the first road, which is the player's.
            n = mine > 1 ? (n + mine / 2) % mine : 0;
            for (int l = 0; l < lanes.Length; l++) if (Ends(s, l, owner) && n-- == 0) return l;
            return 0;
        }

        static int First(MatchState s, int owner) { return Nth(s, owner, 0); }

        /// <summary>Whether the lane ends at the seat's town (every lane does with two seats).</summary>
        public static bool Ends(MatchState s, int lane, int owner)
        {
            if (!SeatSystem.Active(s)) return true;
            var l = s.Map.Lanes[lane];
            return l.A == owner || l.B == owner;
        }

        // A lane of the seat with its other end still standing.
        internal static bool Open(MatchState s, int lane, int owner)
        {
            if (!Ends(s, lane, owner)) return false;
            var l = s.Map.Lanes[lane];
            return !SeatSystem.IsOut(s, l.A == owner ? l.B : l.A);
        }

        /// <summary>How many lanes end at the seat's town.</summary>
        internal static int OfSeat(MatchState s, int owner)
        {
            int n = 0;
            for (int i = 0; i < s.Map.Lanes.Length; i++) if (Ends(s, i, owner)) n++;
            return n;
        }

        /// <summary>Whether the owner walks the lane's waypoints backwards: its town, or its team's, is at the far end.</summary>
        public static bool Backwards(MatchState s, int lane, int owner)
        {
            if (!SeatSystem.Active(s)) return owner == 1;
            return !Sides.Hostile(s, owner, s.Map.Lanes[lane].B);
        }

        // The seat at the lane's end that is hostile to the owner, or the owner's focus when that town has fallen.
        static int Foe(MatchState s, int owner, int lane)
        {
            if (lane >= 0 && lane < s.Map.Lanes.Length)
            {
                var l = s.Map.Lanes[lane];
                int foe = Sides.Hostile(s, owner, l.A) ? l.A : l.B;
                if (Sides.Hostile(s, owner, foe) && !SeatSystem.IsOut(s, foe)) return foe;
            }
            return Sides.Rival(s, owner);
        }

        /// <summary>
        /// The owner's own side of the lane: what the enemy attacks there next. With two seats, the enemy's
        /// <see cref="NextEnemyStructure"/>; with more, the first standing tower of the owner's team in the lane, else
        /// the hall of its team at that lane's end; null when that town has fallen.
        /// </summary>
        public static Building Front(MatchState s, GameDefs d, int owner, int lane)
        {
            if (!SeatSystem.Active(s)) return NextEnemyStructure(s, d, Sides.Rival(s, owner), lane);
            if (lane < 0 || lane >= s.Map.Lanes.Length) return null;
            int end = Sides.Hostile(s, owner, s.Map.Lanes[lane].A) ? s.Map.Lanes[lane].B : s.Map.Lanes[lane].A;
            int hallDef = DefIndex.Building(d, Placement.TownHallId);
            Building tower = null, hall = null;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Hp <= 0 || Sides.Hostile(s, b.Owner, owner)) continue;
                if (b.Def == hallDef) { if (b.Owner == end) hall = b; continue; }
                int tier = d.buildings[b.Def].laneTier;
                if (tier <= 0 || b.Lane != lane) continue;
                if (tower == null || tier < d.buildings[tower.Def].laneTier) tower = b;
            }
            return tower ?? hall;
        }

        /// <summary>
        /// What a unit of <paramref name="owner"/> in <paramref name="lane"/> attacks next: the other player's standing
        /// lane tower in that lane with the lowest laneTier; when none stands, the other player's town hall. Null only
        /// when that hall is gone. Heroes ask many times a tick, so it is found once and kept (FlowFieldCache.LaneGoal).
        /// </summary>
        public static Building NextEnemyStructure(MatchState s, GameDefs d, int owner, int lane)
        {
            bool kept = owner >= 0 && owner < s.Players.Length && lane >= 0 && lane < s.Map.Lanes.Length;
            return kept ? FlowFieldCache.Of(s, d).LaneGoal(s, d, owner, lane) : FindNext(s, d, owner, lane);
        }

        internal static Building FindNext(MatchState s, GameDefs d, int owner, int lane)
        {
            int hallDef = DefIndex.Building(d, Placement.TownHallId);
            int foe = SeatSystem.Active(s) ? Foe(s, owner, lane) : -1;
            Building tower = null, hall = null;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (!Sides.Hostile(s, b.Owner, owner) || b.Hp <= 0) continue;
                if (b.Def == hallDef) { if (hall == null || b.Owner == foe) hall = b; continue; }
                int tier = d.buildings[b.Def].laneTier;
                if (tier <= 0 || b.Lane != lane) continue;
                if (tower == null || tier < d.buildings[tower.Def].laneTier) tower = b;
            }
            return tower != null ? tower : hall;
        }
    }
}
