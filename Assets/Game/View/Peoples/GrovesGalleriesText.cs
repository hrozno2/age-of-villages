using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Peoples round, Elves and Glacians: every word the player reads about the Standing Groves and the Ice Galleries,
    /// built from the rules' numbers (defs.json groves and galleries), so a changed number changes the text.
    /// </summary>
    public static class GrovesGalleriesText
    {
        static string Tiles(int n) { return n == 1 ? "1 tile" : n + " tiles"; }
        static string Clock(int ticks) { return HudArt.Clock(HudArt.Seconds(ticks)); }

        // ---------------- Why not ----------------

        public static string Reason(GameDefs d, RegrowResult r)
        {
            switch (r)
            {
                case RegrowResult.Ok: return "";
                case RegrowResult.Cooling: return d.groves.regrowName + " is not ready yet";
                case RegrowResult.OutOfMap: return "Off the edge of the map";
                case RegrowResult.TooFar: return "Too far: within " + Tiles(d.groves.regrowReachTiles) + " of one of your buildings";
                case RegrowResult.EnemyBase: return "Not inside the enemy's town";
                case RegrowResult.NoGround: return "No open ground here for trees";
                default: return "Only a grove town can do this";
            }
        }

        public static string Reason(GameDefs d, StrikeResult r, PlacementResult site)
        {
            switch (r)
            {
                case StrikeResult.Ok: return "";
                case StrikeResult.NotMovable: return "This building cannot strike camp";
                case StrikeResult.Busy: return "It is already on the road or still being built";
                case StrikeResult.CannotAfford: return "Not enough wood (" + d.groves.strikeCostWood + ")";
                case StrikeResult.SameSite: return "It already stands here";
                case StrikeResult.UnitInTheWay: return "Someone is standing there";
                case StrikeResult.BadSite:
                    switch (site)
                    {
                        case PlacementResult.OutOfMap: return "Off the edge of the map";
                        case PlacementResult.OutOfZone: return "Outside your build zone";
                        case PlacementResult.Occupied: return "Something is already built there";
                        case PlacementResult.WrongTerrain: return "Can't set up on this ground";
                        case PlacementResult.BlocksTownHall: return "Would wall in your town hall";
                        default: return "Can't set up there";
                    }
                default: return "Only a grove town can do this";
            }
        }

        public static string Reason(MatchState s, GameDefs d, int player, GalleryResult r, bool mouth)
        {
            var g = d.galleries;
            switch (r)
            {
                case GalleryResult.Ok: return "";
                case GalleryResult.OutOfMap: return "Off the edge of the map";
                case GalleryResult.NotSurveyed: return "Not surveyed: dig in town, or within " + Tiles(g.surveyRadius) + " of where a hero held its ground for " + CardInfo.Time(g.surveyTicks);
                case GalleryResult.EnemyBase: return "Not inside the enemy's town";
                case GalleryResult.Occupied: return "Something is already built there";
                case GalleryResult.WrongTerrain: return "Can't dig through this ground";
                case GalleryResult.Cramped: return "Too cramped: a mouth needs open ground all round it";
                case GalleryResult.UnitInTheWay: return "Someone is standing there";
                case GalleryResult.TooMany: return "All " + g.maxMouths + " mouths are dug";
                case GalleryResult.CannotAfford:
                    if (!mouth) return "Not enough gold";
                    var p = s.Players[player];
                    bool wood = p.Wood < g.mouth.costWood * 1000, gold = p.Gold < g.mouth.costGold * 1000;
                    return wood && gold ? "Not enough wood and gold" : gold ? "Not enough gold" : "Not enough wood";
                case GalleryResult.Cooling: return "Not ready yet";
                case GalleryResult.TooFar: return Galleries.MouthCount(s, d, player) == 0 ? "Needs a Gallery Mouth first" : "Too far: within " + Tiles(g.sinkholeReachTiles) + " of one of your mouths";
                default: return "Only a gallery town can do this";
            }
        }

        // ---------------- While picking ----------------

        public static string RegrowNote(GameDefs d)
        {
            int side = 2 * d.groves.regrowRadius + 1;
            return "Plant forest here (" + side + " by " + side + "): enemies cross it at " + d.groves.thicketSpeedPercent + "% speed";
        }

        public static string StrikeNote(MatchState s, GameDefs d, int buildingId, TilePos origin)
        {
            for (int i = 0; i < s.Buildings.Count; i++)
                if (s.Buildings[i].Id == buildingId)
                    return "Roll here: " + CardInfo.Time(Groves.RollTicks(d, s.Buildings[i].Origin, origin)) + " on the road, " + d.groves.strikeCostWood + " wood, then your builder sets it up";
            return "";
        }

        public static string MouthNote(MatchState s, GameDefs d, int player)
        {
            int have = Galleries.MouthCount(s, d, player);
            return have == 0 ? "Dig the first mouth here: a second one links them" : "Dig here: linked to your other " + (have == 1 ? "mouth" : have + " mouths");
        }

        public static string SinkholeNote(GameDefs d)
        {
            var g = d.galleries;
            return "Collapse the ground here: enemies at " + g.sinkholeSpeedPercent + "% speed for " + CardInfo.Time(g.sinkholeTicks) + ", enemy wall sections fall";
        }

        // ---------------- Hover cards ----------------

        public static CardInfo GroveCard(MatchState s, GameDefs d, int player)
        {
            var g = d.groves;
            var c = new CardInfo { Title = g.name };
            c.Effects.Add("A sawmill or lumber camp with no workers rests: each forest tile within " + Tiles(g.groveRadius) + " of it pays " + g.woodPerTilePerMinute + " wood a minute (up to " + g.maxTiles + " tiles)");
            c.Effects.Add("Now: " + Tiles(Groves.StandingTiles(s, player)) + " of forest, +" + Groves.WoodPerMinute(s, d, player) + " wood a minute");
            if (g.foodPerWaterTilePerMinute > 0)
                c.Effects.Add("Water within " + Tiles(g.waterRadius) + " of the town hall: " + g.foodPerWaterTilePerMinute + " food a minute a tile (up to " + g.maxWaterTiles + "). Now: +" + Groves.FoodPerMinute(s, d, player) + " food a minute");
            c.Hint = "Take the workers off a sawmill (select it) to rest it; working it earns its usual wood instead";
            return c;
        }

        public static CardInfo RegrowCard(MatchState s, GameDefs d, int player)
        {
            var g = d.groves;
            int side = 2 * g.regrowRadius + 1;
            var c = new CardInfo { Title = g.regrowName, CostNote = "Free", Ticks = g.regrowCooldownTicks };
            c.Effects.Add("Plants forest on open ground, " + side + " by " + side + " tiles, within " + Tiles(g.regrowReachTiles) + " of one of your buildings");
            c.Effects.Add("Enemies cross it at " + g.thicketSpeedPercent + "% speed; nothing can be built on it");
            c.Effects.Add("Near a resting sawmill it adds to the grove's wood");
            int left = Groves.RegrowTicksLeft(s, player);
            if (left > 0) c.Blocked = "Ready in " + Clock(left);
            c.Hint = "Click, then pick the ground";
            return c;
        }

        public static CardInfo StrikeCard(MatchState s, GameDefs d, Building b)
        {
            var g = d.groves;
            var c = new CardInfo { Title = g.strikeName, Wood = g.strikeCostWood };
            c.Effects.Add("The building packs up (" + CardInfo.Time(g.strikePackTicks) + ") and rolls to a new site in your build zone, " + CardInfo.Time(g.strikeTicksPerTile * 10) + " for every 10 tiles");
            c.Effects.Add("It gives nothing on the road and arrives at " + g.strikeHealthPercent + "% health: your builder sets it up again");
            if (Groves.MoveOf(s, b.Id) != null) c.Blocked = "On the road";
            else if (!b.Complete) c.Blocked = "Still being built";
            else if (s.Players[b.Owner].Wood < g.strikeCostWood * 1000) c.Blocked = "Not enough wood";
            c.Hint = "Click, then pick the new site";
            return c;
        }

        public static CardInfo GalleryCard(MatchState s, GameDefs d, int player)
        {
            var g = d.galleries;
            var c = new CardInfo { Title = g.name };
            c.Effects.Add("All your Gallery Mouths are joined: a retreating hero or a loaded hauler within " + Tiles(g.enterReachTiles) + " of one goes in and comes up at the mouth nearest home, " + CardInfo.Time(g.travelTicks) + " later");
            c.Effects.Add("Only taken when it saves " + Tiles(g.minGainTiles) + " or more of walking");
            c.Effects.Add("Now: " + Galleries.MouthCount(s, d, player) + " of " + g.maxMouths + " mouths, " + Galleries.TripCount(s, player) + " trips made");
            c.Hint = "A mouth that is destroyed drops out of the galleries";
            return c;
        }

        public static CardInfo MouthCard(MatchState s, GameDefs d, int player)
        {
            var g = d.galleries;
            var c = new CardInfo { Title = "Dig a " + g.mouth.name, Wood = g.mouth.costWood, Gold = g.mouth.costGold, Ticks = g.mouth.buildTicks };
            c.Effects.Add("Digs itself, no builder needed; " + g.mouth.hp + " health");
            c.Effects.Add("In your build zone, or within " + Tiles(g.surveyRadius) + " of ground a hero of yours held for " + CardInfo.Time(g.surveyTicks));
            c.Effects.Add("Needs open ground all round it; up to " + g.maxMouths + " mouths");
            if (Galleries.MouthCount(s, d, player) >= g.maxMouths) c.Blocked = "All " + g.maxMouths + " mouths are dug";
            else if (s.Players[player].Wood < g.mouth.costWood * 1000 || s.Players[player].Gold < g.mouth.costGold * 1000) c.Blocked = "Not enough wood or gold";
            c.Hint = "Click, then pick the ground (surveyed ground lights up). Shift keeps digging";
            return c;
        }

        public static CardInfo SinkholeCard(MatchState s, GameDefs d, int player)
        {
            var g = d.galleries;
            var c = new CardInfo { Title = g.sinkholeName, Gold = g.sinkholeCostGold, Ticks = g.sinkholeCooldownTicks };
            c.Effects.Add("Collapses the ground within " + Tiles(g.sinkholeRadius) + " of a spot at most " + Tiles(g.sinkholeReachTiles) + " from one of your mouths");
            c.Effects.Add("Enemies in the crater move at " + g.sinkholeSpeedPercent + "% speed for " + CardInfo.Time(g.sinkholeTicks));
            c.Effects.Add("Enemy wall sections and gates in it fall at once");
            c.Blocked = Reason(s, d, player, Galleries.SinkholeTicksLeft(s, player) > 0 ? GalleryResult.Cooling : Galleries.MouthCount(s, d, player) == 0 ? GalleryResult.TooFar
                : s.Players[player].Gold < g.sinkholeCostGold * 1000 ? GalleryResult.CannotAfford : GalleryResult.Ok, false);
            if (Galleries.SinkholeTicksLeft(s, player) > 0) c.Blocked = "Ready in " + Clock(Galleries.SinkholeTicksLeft(s, player));
            c.Hint = "Click, then pick the ground";
            return c;
        }

        public static CardInfo WinterCard(MatchState s, GameDefs d, int player)
        {
            var g = d.galleries;
            var w = Galleries.WinterWeather(d);
            var c = new CardInfo { Title = g.deepWinterName, Gold = g.deepWinterCostGold, Ticks = g.deepWinterCooldownTicks };
            c.Effects.Add("Snows the enemy in for " + CardInfo.Time(g.deepWinterTicks) + ": on their half of the map their heroes and fighters move " + Percent(w != null ? w.moveSpeedPercent : 0));
            c.Effects.Add("Their haulers work " + Percent(w != null ? w.workSpeedPercent : 0) + " everywhere");
            int left = Galleries.WinterTicksLeft(s, player);
            if (Galleries.WinterOn(s, player) > 0) c.Blocked = "Snowing: " + Clock(Galleries.WinterOn(s, player)) + " left";
            else if (left > 0) c.Blocked = "Ready in " + Clock(left);
            else if (s.Players[player].Gold < g.deepWinterCostGold * 1000) c.Blocked = "Not enough gold";
            return c;
        }

        static string Percent(int p) { return p == 0 ? "as ever" : p < 0 ? -p + "% slower" : p + "% faster"; }

        // ---------------- Skirmish race card ----------------

        /// <summary>The line a race's card adds in the skirmish setup: its mechanic's name and what it does; "" for a race without one.</summary>
        public static string CardLine(GameDefs d, string raceId)
        {
            if (d == null || string.IsNullOrEmpty(raceId)) return "";
            if (d.groves != null && d.groves.race == raceId && !string.IsNullOrEmpty(d.groves.cardText)) return d.groves.name + ": " + d.groves.cardText;
            if (d.galleries != null && d.galleries.race == raceId && !string.IsNullOrEmpty(d.galleries.cardText)) return d.galleries.name + ": " + d.galleries.cardText;
            return "";
        }
    }
}
