namespace AgeOfVillages.Sim
{
    /// <summary>Answers a named point of a map layout (see <see cref="ObjectiveSites.Named"/>).</summary>
    public delegate bool NamedPointLookup(MapDef map, string name, out TilePos at);

    /// <summary>
    /// Where an objective's site lies. A site may name a point ("well_west", "dig_site"...): the maps lane answers it
    /// through <see cref="Named"/> for layouts that have one. Otherwise, and on every map today, the site's fx, fy in
    /// permille of the map's size (0 the first tile, 1000 the last) place it, so a new layout of any size still gets
    /// its objective. The answer must depend only on the map (it is read when a round starts).
    /// </summary>
    public static class ObjectiveSites
    {
        /// <summary>Set by the maps lane to answer named points; null: none, the fallback positions are used.</summary>
        public static NamedPointLookup Named;

        public static TilePos Tile(MapDef map, ObjectiveSiteDef site)
        {
            if (site != null && !string.IsNullOrEmpty(site.point) && Named != null && Named(map, site.point, out var named)
                && map.InBounds(named.X, named.Y)) return named;
            int fx = site != null ? site.fx : 500, fy = site != null ? site.fy : 500;
            var own = site != null && !string.IsNullOrEmpty(site.point) && ObjectiveDefs.Shipped != null ? ObjectiveDefs.Shipped.MapOf(map) : null;
            if (own != null && own.sites != null)
                foreach (var o in own.sites) if (o.point == site.point) { fx = o.fx; fy = o.fy; }
            int x = (fx * (map.Width - 1) + 500) / 1000, y = (fy * (map.Height - 1) + 500) / 1000;
            if (x < 0) x = 0; if (y < 0) y = 0;
            if (x >= map.Width) x = map.Width - 1; if (y >= map.Height) y = map.Height - 1;
            return new TilePos(x, y);
        }

        /// <summary>The site's centre in milli-tiles.</summary>
        public static Vec2i At(MapDef map, ObjectiveSiteDef site) { return Geo.TileCenter(Tile(map, site)); }
    }
}
