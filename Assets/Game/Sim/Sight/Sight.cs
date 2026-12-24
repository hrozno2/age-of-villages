namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The one place that answers "can this side see this spot?". A side sees round its living units and heroes, its
    /// buildings (a tower further than a house), its master builder and its supply wagon on the road; everybody on a
    /// side shares it. Whole numbers only and nothing kept between calls but the reaches per type, so the rules may ask
    /// it as well as the picture: today only the view does, and no checksum knows about it. Hills and trees do not
    /// block sight.
    /// </summary>
    public sealed class Sight
    {
        readonly GameDefs d;
        readonly SightDefs defs;
        readonly int[] unit, hero, building;

        public Sight(SightDefs sight, GameDefs defs)
        {
            this.defs = sight;
            d = defs;
            unit = new int[d.units.Count];
            for (int i = 0; i < unit.Length; i++) unit[i] = sight.unit;
            if (d.houseRules?.stream?.kinds != null) // the core game: a hawk flies over every hawker
                foreach (var k in d.houseRules.stream.kinds) { int u = DefIndex.Unit(d, k.unit); if (k.help == "hawk" && u >= 0) unit[u] = d.houseRules.stream.hawkSight; }
            if (sight.units != null) foreach (var u in sight.units) unit[DefIndex.Unit(d, u.id)] = u.sight;
            hero = new int[d.heroes != null ? d.heroes.Count : 0];
            for (int i = 0; i < hero.Length; i++) hero[i] = sight.hero;
            if (sight.heroes != null) foreach (var h in sight.heroes) hero[SightDefs.HeroIndex(d, h.id)] = h.sight;
            building = new int[d.buildings.Count];
            for (int i = 0; i < building.Length; i++) building[i] = d.buildings[i].towerDamage > 0 ? sight.tower : sight.building;
            if (sight.buildings != null) foreach (var b in sight.buildings) building[DefIndex.Building(d, b.id)] = b.sight;
        }

        /// <summary>Whether these are still the defs this was made for (a match adds its peoples' buildings to them).</summary>
        public bool Fits(GameDefs defs)
        {
            return ReferenceEquals(d, defs) && unit.Length == d.units.Count && building.Length == d.buildings.Count
                && hero.Length == (d.heroes != null ? d.heroes.Count : 0);
        }

        /// <summary>Something that sees: the rectangle it stands on (a point for anything but a building) and how far.</summary>
        public struct Eye
        {
            public int X0, Y0, X1, Y1, Reach;

            /// <summary>The squared distance from this spot to the nearest point of the rectangle.</summary>
            public long DistSq(int x, int y)
            {
                long dx = x < X0 ? X0 - x : x > X1 ? x - X1 : 0, dy = y < Y0 ? Y0 - y : y > Y1 ? y - Y1 : 0;
                return dx * dx + dy * dy;
            }
        }

        /// <summary>Percent of the clear day's reach everybody sees at now (100 unless a weather shortens it).</summary>
        public int Percent(MatchState s)
        {
            if (Stream.On(s)) return WeatherSystem.Active(s) ? 100 + s.Weather.sightPercent : 100; // its weathers do one thing each
            if (defs.weather == null || s.Weather == null || !WeatherSystem.Active(s)) return 100;
            for (int i = 0; i < defs.weather.Count; i++) if (defs.weather[i].id == s.Weather.id) return defs.weather[i].percent;
            return 100;
        }

        /// <summary>How many places there are to ask <see cref="EyeAt"/> about.</summary>
        public int Places(MatchState s)
        {
            return s.Units.Count + s.Buildings.Count + s.HouseRules.Hawks.Count + 2 * s.Players.Length; // a master builder and a supply wagon for each seat
        }

        /// <summary>The eye at one place (0 to <see cref="Places"/>) if this side has one there.</summary>
        public bool EyeAt(MatchState s, int player, int place, int percent, out Eye eye)
        {
            eye = default;
            if (place < s.Units.Count)
            {
                var u = s.Units[place];
                if (Sides.Hostile(s, u.Owner, player) || u.Hp <= 0) return false;
                int reach = defs.unit;
                if (u.IsHero)
                {
                    int h = u.HeroIndex >= 0 && u.HeroIndex < s.Heroes.Length ? s.Heroes[u.HeroIndex].Def : -1;
                    reach = h >= 0 && h < hero.Length ? hero[h] : defs.hero;
                }
                else if (u.Def >= 0 && u.Def < unit.Length) reach = unit[u.Def];
                return Point(u.Pos, reach, percent, out eye);
            }
            place -= s.Units.Count;
            if (place < s.Buildings.Count)
            {
                var b = s.Buildings[place];
                if (Sides.Hostile(s, b.Owner, player) || b.Hp <= 0) return false;
                var def = d.buildings[b.Def];
                int reach = b.Complete ? building[b.Def] : defs.site;
                if (reach <= 0) return false;
                if (def.towerDamage > 0) reach += reach * BuildBoard.TowerSightPercent(s, d, b.Owner) / 100; // the build board: Lookout
                eye.X0 = b.Origin.X * Geo.Tile; eye.Y0 = b.Origin.Y * Geo.Tile;
                eye.X1 = eye.X0 + def.width * Geo.Tile; eye.Y1 = eye.Y0 + def.height * Geo.Tile;
                eye.Reach = reach * percent / 100;
                return true;
            }
            place -= s.Buildings.Count;
            if (place < s.HouseRules.Hawks.Count) // the core game's hawks
            {
                var hawk = s.HouseRules.Hawks[place];
                return !Sides.Hostile(s, hawk.Owner, player) && Point(hawk.Pos, d.houseRules.stream.hawkSight, percent, out eye);
            }
            place -= s.HouseRules.Hawks.Count;
            int seat = place / 2;
            if (Sides.Hostile(s, seat, player)) return false;
            if (place % 2 == 0) return s.Builders != null && seat < s.Builders.Length && Point(s.Builders[seat].Pos, defs.builder, percent, out eye);
            var cart = s.Shop != null && seat < s.Shop.Players.Length ? s.Shop.Players[seat].Wagon.Cart : null;
            return cart != null && Point(cart.Pos, defs.wagon, percent, out eye);
        }

        static bool Point(Vec2i at, int reach, int percent, out Eye eye)
        {
            eye = new Eye { X0 = at.X, X1 = at.X, Y0 = at.Y, Y1 = at.Y, Reach = reach * percent / 100 };
            return reach > 0;
        }

        /// <summary>Whether a side sees this spot (milli-tiles) now.</summary>
        public bool CanSee(MatchState s, int player, Vec2i at)
        {
            int percent = Percent(s);
            for (int i = 0, n = Places(s); i < n; i++)
                if (EyeAt(s, player, i, percent, out var e) && e.DistSq(at.X, at.Y) <= (long)e.Reach * e.Reach) return true;
            return false;
        }

        /// <summary>Whether a side sees the middle of this tile now.</summary>
        public bool CanSee(MatchState s, int player, TilePos tile) { return CanSee(s, player, Geo.TileCenter(tile)); }
    }
}
