using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>Ancient Elves: every word the player reads about the Lattice, built from the rules' numbers (defs.json
    /// lattice), so a changed number changes the text.</summary>
    public static class LatticeText
    {
        static string Tiles(int n) { return n == 1 ? "1 tile" : n + " tiles"; }
        static string Clock(int ticks) { return HudArt.Clock(HudArt.Seconds(ticks)); }

        // ---------------- Why not ----------------

        public static string SpireReason(MatchState s, GameDefs d, int player, LatticeResult r)
        {
            var g = d.lattice;
            switch (r)
            {
                case LatticeResult.Ok: return "";
                case LatticeResult.OutOfMap: return "Off the edge of the map";
                case LatticeResult.TooFar: return "Too far: in town, or within " + Tiles(g.linkTiles) + " of a finished Spire";
                case LatticeResult.EnemyBase: return "Not inside the enemy's town";
                case LatticeResult.Occupied: return "Something is already built there";
                case LatticeResult.WrongTerrain: return "Can't build on this ground";
                case LatticeResult.Cramped: return "Too cramped: a Spire needs open ground all round it";
                case LatticeResult.UnitInTheWay: return "Someone is standing there";
                case LatticeResult.TooMany: return "All " + g.maxSpires + " Spires are raised";
                case LatticeResult.CannotAfford:
                    var p = s.Players[player];
                    bool wood = p.Wood < g.spire.costWood * 1000, gold = p.Gold < g.spire.costGold * 1000;
                    return wood && gold ? "Not enough wood and gold" : gold ? "Not enough gold" : "Not enough wood";
                default: return "Only a Lattice town can do this";
            }
        }

        public static string RecallReason(GameDefs d, LatticeResult r)
        {
            switch (r)
            {
                case LatticeResult.Ok: return "";
                case LatticeResult.Cooling: return d.lattice.recallName + " is not ready yet";
                case LatticeResult.Open: return "The Lattice is open: link three Spires first";
                case LatticeResult.NothingFell: return "No tower of yours fell here";
                case LatticeResult.TooFar: return "This tower fell outside the Lattice";
                case LatticeResult.Occupied: return "Something is built on its place";
                case LatticeResult.UnitInTheWay: return "Someone is standing there";
                case LatticeResult.CannotAfford: return "Not enough gold";
                default: return "Only a Lattice town can do this";
            }
        }

        public static string SweepReason(GameDefs d, LatticeResult r)
        {
            switch (r)
            {
                case LatticeResult.Ok: return "";
                case LatticeResult.Cooling: return "Not ready yet";
                case LatticeResult.Open: return "The Lattice is open: link three Spires first";
                case LatticeResult.OutOfMap: return "Off the edge of the map";
                case LatticeResult.TooFar: return "Too far: within " + Tiles(d.lattice.sweepReachTiles) + " of one of your Spires";
                case LatticeResult.NoLane: return "Pick a spot on a lane";
                case LatticeResult.CannotAfford: return "Not enough gold";
                default: return "Only a Lattice town can do this";
            }
        }

        // ---------------- While picking ----------------

        /// <summary>What a Spire on the tile would do.</summary>
        public static string SpireNote(GameDefs d, int links, int newTriangles)
        {
            if (newTriangles > 0) return "Raise it here: closes " + (newTriangles == 1 ? "a triangle" : newTriangles + " triangles");
            if (links > 0) return "Raise it here: links to " + (links == 1 ? "1 Spire" : links + " Spires") + ", closes nothing yet";
            return "Raise a Spire here: three within " + Tiles(d.lattice.linkTiles) + " of each other close a triangle";
        }

        public static string RecallNote(GameDefs d, string tower)
        {
            return d.lattice.recallName + " the " + tower + " for " + CardInfo.Time(d.lattice.recallTicks) + ", at " + d.lattice.recallHpPercent + "% health";
        }

        public static string SweepNote(GameDefs d)
        {
            var g = d.lattice;
            return "Sweep here: up to " + g.sweepMax + " enemy fighters fight for you for " + CardInfo.Time(g.sweepTurnTicks);
        }

        // ---------------- Hover cards ----------------

        public static CardInfo LatticeCard(MatchState s, GameDefs d, int player)
        {
            var g = d.lattice;
            var c = new CardInfo { Title = g.name };
            c.Effects.Add("Three Spires within " + Tiles(g.linkTiles) + " of each other close a triangle. Inside it:");
            c.Effects.Add("The ground pays " + g.goldPer100TilesPerMinute + " gold a minute for every 100 tiles (at most " + g.maxGoldPerMinute + ")");
            c.Effects.Add("Buildings regain " + g.mendPercent + "% health every " + CardInfo.Time(g.mendEveryTicks) + "; towers reach " + g.towerRangePercent + "% further");
            c.Effects.Add("Fighters that form up inside march out with a shield of " + g.shieldPercent + "% of their health");
            c.Effects.Add("Now: " + Tiles(Lattice.TilesInside(s, d, player)) + " inside, +" + Lattice.GoldPerMinute(s, d, player) + " gold a minute");
            c.Hint = "Enemies go for your Spires. Lose one and every triangle it held opens";
            return c;
        }

        public static CardInfo SpireCard(MatchState s, GameDefs d, int player)
        {
            var g = d.lattice;
            var c = new CardInfo { Title = "Raise a " + g.spire.name, Wood = g.spire.costWood, Gold = g.spire.costGold, Ticks = g.spire.buildTicks };
            c.Effects.Add("Raises itself, no builder needed; only " + g.spire.hp + " health");
            c.Effects.Add("In your build zone, or within " + Tiles(g.linkTiles) + " of a finished Spire");
            c.Effects.Add("Needs open ground all round it; up to " + g.maxSpires + " Spires");
            if (Lattice.SpireCount(s, d, player) >= g.maxSpires) c.Blocked = "All " + g.maxSpires + " Spires are raised";
            else if (s.Players[player].Wood < g.spire.costWood * 1000 || s.Players[player].Gold < g.spire.costGold * 1000) c.Blocked = "Not enough wood or gold";
            c.Hint = "Click, then pick the ground: the lines show what it links to. Shift keeps raising";
            return c;
        }

        public static CardInfo RecallCard(MatchState s, GameDefs d, int player)
        {
            var g = d.lattice;
            var c = new CardInfo { Title = g.recallName, Gold = g.recallCostGold, Ticks = g.recallCooldownTicks };
            c.Effects.Add("A tower of yours that fell inside the Lattice stands again for " + CardInfo.Time(g.recallTicks) + ", with its old gun and " + g.recallHpPercent + "% of its health");
            c.Effects.Add("The enemy earns no bounty for breaking it again");
            int left = Lattice.RecallTicksLeft(s, player);
            c.Blocked = left > 0 ? "Ready in " + Clock(left) : Lattice.Triangles(s, d, player) == 0 ? RecallReason(d, LatticeResult.Open)
                : FallenInside(s, d, player) == 0 ? "No tower has fallen inside the Lattice" : s.Players[player].Gold < g.recallCostGold * 1000 ? "Not enough gold" : "";
            c.Hint = "Click, then pick a fallen tower (its place lights up)";
            return c;
        }

        public static CardInfo SweepCard(MatchState s, GameDefs d, int player)
        {
            var g = d.lattice;
            var c = new CardInfo { Title = g.sweepName, Gold = g.sweepCostGold, Ticks = g.sweepCooldownTicks };
            c.Effects.Add("A beam crosses " + Tiles(g.sweepLengthTiles) + " of a lane. Up to " + g.sweepMax + " enemy fighters it touches fight for you for " + CardInfo.Time(g.sweepTurnTicks));
            c.Effects.Add("Heroes and hired hands do not turn");
            c.Effects.Add("Within " + Tiles(g.sweepReachTiles) + " of a Spire, while a triangle is closed");
            int left = Lattice.SweepTicksLeft(s, player);
            c.Blocked = left > 0 ? "Ready in " + Clock(left) : Lattice.Triangles(s, d, player) == 0 ? SweepReason(d, LatticeResult.Open) : s.Players[player].Gold < g.sweepCostGold * 1000 ? "Not enough gold" : "";
            c.Hint = "Click, then pick a spot on a lane";
            return c;
        }

        /// <summary>The player's towers that fell inside its closed Lattice and may be called back.</summary>
        public static int FallenInside(MatchState s, GameDefs d, int player)
        {
            int n = 0;
            for (int i = 0; i < s.Lattice.Fallen.Count; i++)
            {
                var f = s.Lattice.Fallen[i];
                if (f.Owner != player || Lattice.EchoDef(d, f.Def) < 0) continue;
                var def = d.buildings[f.Def];
                if (Lattice.Covers(s, d, player, f.At.X + def.width / 2, f.At.Y + def.height / 2)) n++;
            }
            return n;
        }
    }
}
