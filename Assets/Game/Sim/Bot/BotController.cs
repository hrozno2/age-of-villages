using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The scripted opponent. It plays through the same commands as a person and gets no cheats: each Think reads the
    /// match as that player could see it (its own stock, queue and board; every building and unit on the map; the
    /// capture points; never the opponent's stock, queue or board) and appends commands for the caller to enqueue.
    /// It never writes to the state. Meant to be called once every 10 ticks.
    ///
    /// Building: when the builder's queue is empty it picks the next building and, once affordable, places it on the
    /// best valid site. The next building is a farm while food production (from complete farms as staffed now) is
    /// short of what the people plus one more house of them eat, with a margin for the army, and every farm is
    /// staffed; else a house when at the population cap and food is not short; else the next step of its build order
    /// (a house step is skipped while food is short, and any step it finds no valid site for). Sites are scored by the
    /// sum of the placement's synergy preview, ties to the one nearest the hall, then lowest (y, x) as seen from the
    /// bot's own side of the point-symmetric map (so both seats lay out the same town, mirrored). The bot keeps the
    /// corridor from its hall toward the map centre clear, so its own spawn area and exit stay open, and keeps
    /// fertile soil and gold veins for the buildings that need them.
    ///
    /// Board: every token it owns but has not placed goes to the lowest empty slot, melee units from the front row,
    /// the rest from the back row. Target: the nearest point it does not own; the enemy town once it owns two points
    /// or from <see cref="AttackTownTick"/>.
    ///
    /// Hero: it sets the hero's focus to Guard while an enemy unit is in its zone, else Push, and its stance to Steady.
    ///
    /// Market: with a staffed marketplace off cooldown, under <see cref="SellWoodBelowGold"/> gold and over
    /// <see cref="SellWoodAboveWood"/> wood, it sells wood.
    ///
    /// Tech (when <see cref="BuysTechOn"/>): after the board, it fuses the lowest slot whose token has two matches
    /// and can be forged, then buys at most one thing, the first of: the next hall tier; Weapons I, Coats I, Weapons
    /// II, Coats II, Weapons III, Coats III at its first complete Smithy; a level on a military building (lowest
    /// level first, then earliest built). A purchase must leave <see cref="TechReserveWood"/> wood and
    /// <see cref="TechReserveGold"/> gold. It buys no other research, no other levels and no tower upgrades.
    ///
    /// Hero Shop (where the map has one): it turns on "Craft what the team wants" and staffs the shop once it has
    /// enough people (see UseShop).
    /// </summary>
    public sealed partial class BotController
    {
        /// <summary>From this tick on the bot's waves march on the enemy town.</summary>
        public const int AttackTownTick = 9000;
        // Tiles either side of the line from the hall centre toward the map centre that the bot never builds on.
        const int CorridorHalfWidth = 4;
        // Units with a shorter range than this fill the board from the front row.
        const int MeleeRange = 2 * Geo.Tile;
        // Food production the bot wants, in percent of what its people and one more house of them would eat.
        const int FoodMarginPercent = 130;
        /// <summary>The bot sells wood at a marketplace while it has less gold than this and more wood than the next.</summary>
        public const int SellWoodBelowGold = 100, SellWoodAboveWood = 400;

        /// <summary>The wood and gold, in whole units, a tech purchase must leave in stock.</summary>
        public const int TechReserveWood = 100, TechReserveGold = 100;
        // The research the bot buys at its Smithy, in the order it buys them.
        static readonly string[] SmithyResearch = { "weapons1", "coats1", "weapons2", "coats2", "weapons3", "coats3" };

        /// <summary>Whether this bot buys tech: true or false forces it; null (the default) buys on maps with lanes only.</summary>
        public bool? BuysTech;

        /// <summary>Walls round: the bot's town wall (see <see cref="BotWalls"/>); set Walls.Mode to force a mode.</summary>
        public readonly BotWalls Walls = new BotWalls();
        /// <summary>Town-wall round: fortify, outposts and escorts for what the town gathers outside (see <see cref="BotHoldings"/>).</summary>
        public readonly BotHoldings Holdings = new BotHoldings();
        /// <summary>Town-wall round: whether the bot guards its outlying camps at all (the harness turns it off). On by default.</summary>
        public bool GuardsHoldings = true;
        /// <summary>
        /// The town focus this bot builds: null (the default) builds its comp's best focus when it has a comp, else
        /// today's generic way; <see cref="Generic"/> always builds the generic way; a focus id builds that focus.
        /// </summary>
        public string Focus;
        public const string Generic = "generic";

        readonly int player;
        string[] order;
        [SaveDef(DefList.Focus)] FocusDef focus;
        bool focusResolved;
        int step;

        // Per building def, the Occupancy.Version at which a scan found no valid site; -1 when none failed. A def is
        // not rescanned until the map's buildings change.
        [SaveByDef(DefList.Building)] int[] noSiteVersion;
        [NotSaved] readonly List<Candidate> candidates = new List<Candidate>();
        [SaveDerived] bool[] slotTaken;
        // Badlands: per hero slot, the tick of the bot's last focus command for it.
        int[] focusSetTick;

        /// <summary>QA round: the level this bot plays at (see <see cref="BotLevels"/>); null plays as today.</summary>
        public string Level;
        [NotSaved] BotLevelDef level;
        [NotSaved] bool levelResolved;
        int thinks; // QA round: thinks asked for, for the level's thinkEvery

        public BotController(int player, int seed)
        {
            this.player = player;
            var rng = new SimRandom(unchecked((uint)seed * 2654435761u + 12345u));
            OrderIndex = rng.Next(BotBuildOrders.All.Length);
            order = BotBuildOrders.All[OrderIndex];
            Walls.Roll = (int)rng.Next(100); // town-wall round: whether a town without the wall focus walls too
            pickRoll = (int)rng.Next(1 << 30); // hero paths round: the draw behind the bot's build picks
        }

        public int Player { get { return player; } }

        /// <summary>Index into <see cref="BotBuildOrders.All"/> of the order this bot follows.</summary>
        public int OrderIndex { get; }

        /// <summary>Appends this tick's commands for the bot's player to output. Reads m.State; never writes it.</summary>
        public void Think(Match m, List<Command> output)
        {
            if (m == null || output == null) return;
            var s = m.State;
            var d = m.Defs;
            if (s.Winner != Winner.None || player < 0 || player >= s.Players.Length) return;
            if (noSiteVersion == null || noSiteVersion.Length != d.buildings.Count)
            {
                noSiteVersion = new int[d.buildings.Count];
                for (int i = 0; i < noSiteVersion.Length; i++) noSiteVersion[i] = -1;
            }

            if (!levelResolved) { level = BotLevels.Get(d, Level); levelResolved = true; }
            if (level != null && level.thinkEvery > 1 && thinks++ % level.thinkEvery != 0) return;
            int firstOut = output.Count;
            if (!focusResolved) { ResolveFocus(s, d); PaceOrder(s, d); }
            PaceThink(s, d, output); // pace: the late things, food for gold (Pace/BotPace.cs)
            Walls.Focus = focus != null ? focus.id : null;
            Walls.Think(player, m, output);
            if (GuardsHoldings) Holdings.Think(player, m, output);
            bool placedAsk = OpeningBuild(s, d, output); // pace: its founding buildings first
            if (!placedAsk) placedAsk = AnswersAsks && (level == null || !level.ignoresAsks) && AnswerAsks(s, d, output); // wiring: the heroes' chat requests first
            if (!placedAsk) placedAsk = PlanBuild(s, d, output); // loop-town: the heroes' likes, sidequests and sets (BotTownPlan.cs)
            if (!placedAsk) placedAsk = FactionBuild(s, d, output); // factions round (Faction/BotFaction.cs)
            if (!placedAsk) placedAsk = PeoplesBuild(s, d, output); // peoples round: the Humans' Depot (BotPeoples.cs)
            if (!placedAsk) placedAsk = EclipseBuild(s, d, output); // house rules (HouseRules/BotHouseRules.cs)
            if (!placedAsk) placedAsk = FrontierBuild(s, d, output); // content wave (BotFrontier.cs)
            if (!placedAsk) placedAsk = LedgerBuild(s, d, output); // peoples round: the Hag Covens' Ledger House (BotBargains.cs)
            if (!placedAsk && !Gather(s, d, output)) Build(s, d, output);
            SellWood(s, d, output);
            MarketSystem.BotThink(s, d, player, output); // market round: banked gold buys wood or food (Badlands)
            FillBoard(s, d, output);
            if (AnswersAsks) AnswerBondAsks(s, d, output);
            Retarget(s, d, output);
            SetHero(s, d, output);
            if (!SpendFreeStep(s, d, output)) BuyTech(s, d, output); // house rules: a bounty's free step first
            Support(s, d, output); // support round (BotSupport.cs)
            RideOrHold(s, d, output); // big fights (BotFights.cs)
            UseShop(s, d, output);
            BotEcon.Think(s, d, player, output); // economy catch-up round
            Peoples(s, d, output); // peoples round: the freight and the sling (BotPeoples.cs)
            Frontier(s, d, output); // content wave: the switch, the Wheel, the brigade (BotFrontier.cs)
            BotGrovesGalleries.Think(s, d, player, output); // peoples round, Elves and Glacians
            BotLattice.Think(s, d, player, output); // Ancient Elves
            BotHand.Think(s, d, player, Level, output); // the Sheriff's Hand
            if (UsesPeoples) BotBargains.Think(s, d, player, output); // peoples round, Hag Covens
            BotLevels.Filter(s, d, player, level, output, firstOut); // QA round
            DropHeld(s, d, output, firstOut); // pace
        }

        /// <summary>wiring: whether the bot answers its heroes' chat requests (Badlands with morale only). On by default.</summary>
        public bool AnswersAsks = true;

        // wiring: a hero asking for an item, a hall tier or a building gets it as soon as the town can pay: the item is
        // queued at the shop, the tier bought, the building placed ahead of the build order. True when it placed one or,
        // after morale.botAnswerFromTicks, is saving for one: the build order waits this think.
        bool AnswerAsks(MatchState s, GameDefs d, List<Command> output)
        {
            if (!MoraleSystem.Active(s) || s.Heroes == null) return false;
            var p = s.Players[player];
            var sp = ShopSystem.Of(s, player);
            bool tier = false, placed = false;
            long wood = p.Wood, gold = p.Gold;
            int first = Teams.First(s, player);
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = s.Heroes[first + slot];
                var m = MoraleSystem.Of(s, h);
                if (m == null) continue;
                switch (m.Ask)
                {
                    case AskKind.Item:
                        if (sp == null || sp.Queue.Contains(m.AskSubject) || sp.Shelf.Contains(m.AskSubject)) break;
                        if (ShopSystem.CheckCraft(s, d, player, m.AskSubject) != ShopResult.Ok) break;
                        var it = d.shop.items[m.AskSubject];
                        if (wood < it.costWood * 1000L || gold < it.costGold * 1000L) break;
                        wood -= it.costWood * 1000L; gold -= it.costGold * 1000L;
                        output.Add(new QueueCraft { Player = player, Item = m.AskSubject });
                        break;
                    case AskKind.Tier:
                        if (tier || TownTech.CheckTier(s, d, player) != TechResult.Ok) break;
                        tier = true;
                        output.Add(new BuyHallTier { Player = player });
                        break;
                    case AskKind.Building:
                        // The opening's build order comes first: a town that spends its first wood on a workshop starves.
                        if (placed || s.Tick < d.morale.botAnswerFromTicks || s.Builders[player].Queue.Count > 0 || HasBuilding(s, m.AskSubject)) break;
                        int want = PowerFirst(s, d, m.AskSubject); // economy round: a generator before a building that needs power
                        if (want != m.AskSubject)
                        {
                            var g = d.buildings[want];
                            if (wood < g.costWood * 1000L || gold < g.costGold * 1000L) { placed = true; break; }
                            if (noSiteVersion[want] != s.Occupancy.Version && FindSite(s, d, want, out TilePos at))
                            {
                                output.Add(new PlaceBuilding { Player = player, Def = want, Origin = at });
                                wood -= g.costWood * 1000L; gold -= g.costGold * 1000L;
                                placed = true;
                            }
                            else noSiteVersion[want] = s.Occupancy.Version;
                            break;
                        }
                        var b = d.buildings[m.AskSubject];
                        if (PaceSystem.On(s) && b.hallTier > TownTech.HallTier(s, player)) break; // pace: not open yet, so not saved for
                        if (wood < b.costWood * 1000L || gold < b.costGold * 1000L)
                        {
                            // Past the opening, the build order waits while the town saves up for the first asked building.
                            if (noSiteVersion[m.AskSubject] != s.Occupancy.Version) placed = true;
                            break;
                        }
                        if (noSiteVersion[m.AskSubject] == s.Occupancy.Version) break;
                        if (FindSite(s, d, m.AskSubject, out TilePos origin))
                        {
                            output.Add(new PlaceBuilding { Player = player, Def = m.AskSubject, Origin = origin });
                            wood -= b.costWood * 1000L; gold -= b.costGold * 1000L;
                            placed = true;
                        }
                        else noSiteVersion[m.AskSubject] = s.Occupancy.Version;
                        break;
                }
            }
            return placed;
        }

        // A hero asking for its bonded creeps in its lane: a token of that unit from another lane's column moves into the
        // hero's lane (an empty slot there first, else the lowest one holding another unit).
        void AnswerBondAsks(MatchState s, GameDefs d, List<Command> output)
        {
            if (!MoraleSystem.Active(s) || s.Heroes == null || s.Map.Lanes.Length == 0) return;
            var board = s.Players[player].BoardSlots;
            int first = Teams.First(s, player);
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var m = MoraleSystem.Of(s, s.Heroes[first + slot]);
                if (m == null || m.Ask != AskKind.Bond || m.AskLane < 0) continue;
                int unit = m.AskSubject, from = -1, to = -1, toBusy = -1;
                for (int i = 0; i < board.Length; i++)
                {
                    bool inLane = Lanes.OfSlot(s, d, player, i) == m.AskLane;
                    if (!inLane && from < 0 && board[i] == unit) from = i;
                    if (inLane && to < 0 && board[i] == -1) to = i;
                    if (inLane && toBusy < 0 && board[i] != -1 && board[i] != unit) toBusy = i;
                }
                if (to < 0) to = toBusy;
                if (from < 0 || to < 0) continue;
                output.Add(new MoveBoardToken { Player = player, From = from, To = to });
                return; // one move a think: the board changes under the next ask
            }
        }

        /// <summary>
        /// Economy round (Badlands): the building to place for an asked or planned one. A building that needs power is
        /// asked for a generator first when the town has none (built or a site), as it can be placed nowhere else; the
        /// def itself otherwise.
        /// </summary>
        internal int PowerFirst(MatchState s, GameDefs d, int def)
        {
            if (def < 0 || s.Map.Layout != MapLayout.Badlands || !d.buildings[def].requiresPower) return def;
            int gen = -1;
            for (int i = 0; i < d.buildings.Count; i++) if (d.buildings[i].powerRadius > 0) { gen = i; break; }
            if (gen < 0) return def;
            for (int i = 0; i < s.Buildings.Count; i++) { var b = s.Buildings[i]; if (b.Owner == player && b.Hp > 0 && d.buildings[b.Def].powerRadius > 0) return def; }
            return gen;
        }

        bool HasBuilding(MatchState s, int def)
        {
            for (int i = 0; i < s.Buildings.Count; i++) { var b = s.Buildings[i]; if (b.Owner == player && b.Def == def && b.Hp > 0) return true; }
            return false;
        }

        // Hero Shop (where the map has one): "Craft what the team wants" on from the start, and the shop staffed (left
        // to fill itself, like the bot's other buildings) once the town has shop.botStaffPopulation people.
        void UseShop(MatchState s, GameDefs d, List<Command> output)
        {
            var sp = ShopSystem.Of(s, player);
            var b = ShopSystem.BuildingOf(s, player);
            if (sp == null || b == null || d.shop == null) return;
            if (!sp.Auto) output.Add(new SetShopAuto { Player = player, On = true });
            ShopLoop(s, d, sp, output); // loop-shop round (BotShop.cs)
            if (b.HandSet && b.Assigned == 0 && s.Players[player].Population >= d.shop.botStaffPopulation)
                output.Add(new AutoWorkers { Player = player, BuildingId = b.Id });
        }

        /// <summary>Whether this bot buys tech on this match: <see cref="BuysTech"/>, else when the map has lanes.</summary>
        public bool BuysTechOn(MatchState s)
        {
            if (BuysTech.HasValue) return BuysTech.Value;
            return s.Map != null && s.Map.Lanes != null && s.Map.Lanes.Length > 0;
        }

        /// <summary>The focus this bot builds in this match, or null for the generic way (known after the first Think).</summary>
        public FocusDef FocusPlayed { get { return focus; } }

        // Once per match: the focus to build, from Focus and the side's comp; its build order replaces the generic one.
        void ResolveFocus(MatchState s, GameDefs d)
        {
            focusResolved = true;
            string id = Focus;
            if (id == null)
            {
                var comp = TeamComps.CompOf(s, d, player);
                id = comp == null ? Generic : comp.best;
            }
            int f = id == Generic ? -1 : TeamComps.FocusIndex(d, id);
            if (f < 0) return;
            focus = d.comps.focuses[f];
            if (focus.botOrder != null && focus.botOrder.Count > 0) order = focus.botOrder.ToArray();
        }

        // ---- Building ----

        void Build(MatchState s, GameDefs d, List<Command> output)
        {
            if (s.Builders[player].Queue.Count > 0) return;
            bool fromOrder;
            int def = NextBuilding(s, d, out fromOrder);
            if (def < 0) return;

            var b = d.buildings[def];
            var p = s.Players[player];
            var save = BotGathering.Saving(s, d, player); // Badlands: the next hall tier's price stays in stock
            if (level != null && s.Tick < level.soldiersFromTicks && BotLevels.IsSoldierBuilding(d, def)) return; // QA round: late soldiers
            int idle = level != null && b.costGold > 0 ? level.idleGold : 0; // QA round: gold left idle
            if (p.Wood < (b.costWood + save.Wood) * 1000L || p.Gold < (b.costGold + save.Gold + idle) * 1000L) return; // wait for it

            TilePos origin;
            if (FindSite(s, d, def, out origin))
                output.Add(new PlaceBuilding { Player = player, Def = def, Origin = origin });
            else
                noSiteVersion[def] = s.Occupancy.Version;
            // Placed, or nowhere to put it: either way the order moves on rather than stall.
            if (fromOrder) step++;
        }

        // The building to place next, or -1 when the order is done. fromOrder is false for a farm or house the bot
        // inserted ahead of its order.
        int NextBuilding(MatchState s, GameDefs d, out bool fromOrder)
        {
            fromOrder = false;
            var p = s.Players[player];
            int farm = DefIndex.Building(d, BotBuildOrders.Farm);
            int house = DefIndex.Building(d, BotBuildOrders.House);

            // Food enough for everyone plus the people one more house would bring, with FoodMarginPercent on top to
            // pay for the army. A town that grows to exactly what it can eat keeps no food, and fields no units.
            int moreMouths = house >= 0 ? d.buildings[house].housing : 0;
            long wanted = (long)(p.Population + moreMouths) * d.rules.foodPerPersonPerMinute * 1000 * FoodMarginPercent / 100;
            bool shortOfFood = EconomySystem.OutputPerMinute(s, d, player, "Food") < wanted;
            if (shortOfFood && farm >= 0 && FoodBuildingsStaffed(s, d) && MaySite(s, farm)) return farm;
            if (!shortOfFood && p.Population >= p.PopulationCap && house >= 0 && MaySite(s, house)) return house;

            fromOrder = true;
            while (step < order.Length)
            {
                int def = DefIndex.Building(d, order[step]);
                if (def >= 0 && PaceSystem.On(s) && d.buildings[def].hallTier > TownTech.HallTier(s, player)) return -1; // pace: waits for the next act
                if (def >= 0 && def < d.buildings.Count && d.buildings[def].id != Placement.TownHallId && MaySite(s, def)
                    && !(def == house && shortOfFood))
                    return def;
                step++;
            }
            return -1;
        }

        bool MaySite(MatchState s, int def)
        {
            return noSiteVersion[def] != s.Occupancy.Version;
        }

        // A farm short of workers means the town lacks people, not farms.
        bool FoodBuildingsStaffed(MatchState s, GameDefs d)
        {
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                var def = d.buildings[b.Def];
                if (b.Owner == player && b.Complete && def.produces == "Food" && b.Workers < def.workers) return false;
            }
            return true;
        }

        struct Candidate
        {
            public int X, Y, Score;
            public long Dist;
            // (y, x) as seen from the bot's side: equal to (Y, X), or negated for a hall in the far half of the map.
            public int SideY, SideX;
        }

        // Best score first, then nearest the hall, then lowest (y, x) from the bot's side: a total order, so the sort
        // is deterministic.
        static readonly Comparison<Candidate> Better = (a, b) =>
        {
            if (a.Score != b.Score) return a.Score > b.Score ? -1 : 1;
            if (a.Dist != b.Dist) return a.Dist < b.Dist ? -1 : 1;
            if (a.SideY != b.SideY) return a.SideY < b.SideY ? -1 : 1;
            return a.SideX.CompareTo(b.SideX);
        };

        // Cheap filters first (zone, free tiles, terrain, corridor, power), then scores what is left and validates in
        // best-first order, so Placement.Validate runs only until the first site that passes.
        bool FindSite(MatchState s, GameDefs d, int def, out TilePos origin)
        {
            origin = default(TilePos);
            if (Mills.SkipsZone(s, d, def)) return Mills.Spot(s, d, player, out origin); // D2: a windmill goes on a field
            var b = d.buildings[def];
            var map = s.Map;
            var hallOrigin = map.TownHalls[player];
            var hall = d.buildings[DefIndex.Building(d, Placement.TownHallId)];
            // Hall centre in half-tiles.
            long hx = hallOrigin.X * 2L + hall.width, hy = hallOrigin.Y * 2L + hall.height;

            bool needsTerrain = !string.IsNullOrEmpty(b.requiresTerrain);
            Terrain required = Terrain.Dirt;
            if (needsTerrain && !Enum.TryParse(b.requiresTerrain, out required)) return false;

            // The map is point-symmetric, so for a hall past the map centre lowest (y, x) mirrors to highest (y, x).
            bool farSide = hy > map.Height || (hy == map.Height && hx > map.Width);
            int side = farSide ? -1 : 1;

            int reach = TownGrowth.Radius(s, d, player) + 1;
            int cx = (int)(hx / 2), cy = (int)(hy / 2);
            candidates.Clear();
            for (int y = cy - reach - b.height; y <= cy + reach; y++)
                for (int x = cx - reach - b.width; x <= cx + reach; x++)
                {
                    if (!Fits(s, d, b, needsTerrain, required, x, y)) continue;
                    if (b.requiresPower && !NearOwnGenerator(s, d, b, x, y)) continue;
                    var at = new TilePos(x, y);
                    var preview = Modifiers.Preview(s, d, player, def, at);
                    int score = 0;
                    for (int i = 0; i < preview.Count; i++) score += preview[i].Percent;
                    score += PairSiteScore(s, d, def, at); // loop-town: neighbour pairs
                    score += SupplyLine.SiteScore(s, d, player, def, x, y); // peoples round: within road reach of the Depot
                    long dx = x * 2L + b.width - hx, dy = y * 2L + b.height - hy;
                    candidates.Add(new Candidate
                    {
                        X = x, Y = y, Score = score, Dist = dx * dx + dy * dy, SideY = y * side, SideX = x * side,
                    });
                }

            candidates.Sort(Better);
            for (int i = 0; i < candidates.Count; i++)
            {
                var at = new TilePos(candidates[i].X, candidates[i].Y);
                if (Placement.Validate(s, d, player, def, at) != PlacementResult.Ok) continue;
                origin = at;
                return true;
            }
            return false;
        }

        // On the map, in the zone, on free tiles of the right terrain, off the corridor. Buildings that need no
        // terrain stay off fertile soil and gold veins; buildings that do are let into the corridor, as their
        // ground is where it is.
        bool Fits(MatchState s, GameDefs d, BuildingDef b, bool needsTerrain, Terrain required, int x, int y)
        {
            var map = s.Map;
            if (x < 0 || y < 0 || x > map.Width - b.width || y > map.Height - b.height) return false;
            for (int ty = y; ty < y + b.height; ty++)
                for (int tx = x; tx < x + b.width; tx++)
                {
                    var t = new TilePos(tx, ty);
                    if (s.Occupancy.BuildingAt(t) != 0 || !Placement.InZone(s, d, player, t)) return false;
                    var terrain = map.At(tx, ty);
                    if (terrain == Terrain.Forest) return false;
                    if (needsTerrain) { if (terrain != required) return false; }
                    else if (terrain == Terrain.Fertile || terrain == Terrain.GoldVein) return false;
                    if (!needsTerrain && InCorridor(s, d, tx, ty)) return false;
                }
            return true;
        }

        // Ahead of the hall centre toward the map centre, and within CorridorHalfWidth tiles of that line.
        bool InCorridor(MatchState s, GameDefs d, int x, int y)
        {
            var map = s.Map;
            var origin = map.TownHalls[player];
            var hall = d.buildings[DefIndex.Building(d, Placement.TownHallId)];
            // All in half-tiles from the hall centre.
            long vx = map.Width - (origin.X * 2L + hall.width), vy = map.Height - (origin.Y * 2L + hall.height);
            long tx = x * 2L + 1 - (origin.X * 2L + hall.width), ty = y * 2L + 1 - (origin.Y * 2L + hall.height);
            if (tx * vx + ty * vy <= 0) return false;
            long cross = tx * vy - ty * vx;
            long half = CorridorHalfWidth * 2L;
            return cross * cross <= half * half * (vx * vx + vy * vy);
        }

        // Within power range of one of the player's generators, built or still a site.
        bool NearOwnGenerator(MatchState s, GameDefs d, BuildingDef b, int x, int y)
        {
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var g = s.Buildings[i];
                var gd = d.buildings[g.Def];
                if (g.Owner != player || gd.powerRadius <= 0) continue;
                if (Modifiers.Gap(x, b.width, g.Origin.X, gd.width) <= gd.powerRadius
                    && Modifiers.Gap(y, b.height, g.Origin.Y, gd.height) <= gd.powerRadius) return true;
            }
            return false;
        }

        // ---- Gathering (Badlands) ----

        // Camps on resource points and Depots, ahead of the build order (see BotGathering); true when it placed one or
        // is saving up for a first camp, and the build order waits.
        bool Gather(MatchState s, GameDefs d, List<Command> output)
        {
            return BotGathering.Think(s, d, player, FoodMarginPercent, output);
        }

        // ---- Market ----

        // One trade per think, at the first of its marketplaces that can make it.
        void SellWood(MatchState s, GameDefs d, List<Command> output)
        {
            var p = s.Players[player];
            if (p.Gold >= SellWoodBelowGold * 1000 || p.Wood <= SellWoodAboveWood * 1000) return;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player) continue;
                if (MarketSystem.Check(s, d, player, b.Id, Resource.Wood, Resource.Gold) != TradeResult.Ok) continue;
                output.Add(new Trade { Player = player, MarketId = b.Id, Give = Resource.Wood, Get = Resource.Gold });
                return;
            }
        }

        // ---- Board ----

        void FillBoard(MatchState s, GameDefs d, List<Command> output)
        {
            if (d.units == null) return;
            var p = s.Players[player];
            if (slotTaken == null || slotTaken.Length != p.BoardSlots.Length) slotTaken = new bool[p.BoardSlots.Length];
            for (int i = 0; i < slotTaken.Length; i++) slotTaken[i] = p.BoardSlots[i] != -1;

            for (int u = 0; u < d.units.Count; u++)
            {
                int spare = Board.TokensOwned(s, d, player, u) - Board.TokensPlaced(s, d, player, u);
                bool melee = d.units[u].range < MeleeRange;
                for (; spare > 0; spare--)
                {
                    int slot = EmptySlot(d, melee);
                    if (slot < 0) return;
                    slotTaken[slot] = true;
                    output.Add(new SetBoardSlot { Player = player, Slot = slot, UnitDef = u });
                }
            }
        }

        // The lowest empty slot, searching rows from the front (melee) or from the back; -1 when the board is full.
        int EmptySlot(GameDefs d, bool fromFront)
        {
            int rows = d.rules.boardRows, cols = d.rules.boardCols;
            for (int r = 0; r < rows; r++)
            {
                int row = fromFront ? r : rows - 1 - r;
                for (int c = 0; c < cols; c++)
                {
                    int slot = row * cols + c;
                    if (slot < slotTaken.Length && !slotTaken[slot]) return slot;
                }
            }
            return -1;
        }

        // ---- Tech ----

        void BuyTech(MatchState s, GameDefs d, List<Command> output)
        {
            if (!BuysTechOn(s) || s.Tech == null || d.tech == null) return;
            var p = s.Players[player];
            if (level != null && level.techReserve != 0) // QA round: the level keeps more (or less) back from tech
                p = new PlayerState { Wood = p.Wood - level.techReserve * 1000, Gold = p.Gold - level.techReserve * 1000, BoardSlots = p.BoardSlots };

            // Fusing costs nothing, so it is not the purchase.
            for (int slot = 0; slot < p.BoardSlots.Length; slot++)
            {
                if (p.BoardSlots[slot] == -1 || Board.Matches(s, player, slot) < 2) continue;
                if (focus != null && focus.noFuse != null && focus.noFuse.Contains(d.units[p.BoardSlots[slot]].id)) continue;
                if (Fusion.Check(s, d, player, slot) != TechResult.Ok) continue;
                output.Add(new FuseTokens { Player = player, Slot = slot });
                break;
            }

            if (TownTech.CheckTier(s, d, player) == TechResult.Ok
                && KeepsReserve(p, TownTech.TierPrice(d, TownTech.HallTier(s, player) + 1)))
            {
                output.Add(new BuyHallTier { Player = player });
                return;
            }
            var save = BotGathering.Saving(s, d, player); // Badlands: research and levels leave the next tier's price
            if (save.Wood > 0 || save.Gold > 0) p = new PlayerState { Wood = p.Wood - save.Wood * 1000, Gold = p.Gold - save.Gold * 1000 };

            if (focus != null && BuyFocusTech(s, d, p, output)) return;

            var smithy = FirstComplete(s, d, Fusion.SmithyId);
            if (smithy != null)
                for (int i = 0; i < SmithyResearch.Length; i++)
                {
                    int research = TownTech.ResearchIndex(d, SmithyResearch[i]);
                    if (research < 0 || TownTech.CheckResearch(s, d, player, smithy.Id, research) != TechResult.Ok) continue;
                    if (!KeepsReserve(p, TownTech.ResearchPrice(d, research))) continue;
                    output.Add(new StartResearch { Player = player, BuildingId = smithy.Id, Research = research });
                    return;
                }

            for (int level = 1; level < d.tech.maxLevel; level++)
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (b.Owner != player || !b.Complete || string.IsNullOrEmpty(d.buildings[b.Def].unlocksUnit)) continue;
                    if (TownTech.Level(s, b) != level || TownTech.CheckLevel(s, d, player, b.Id) != TechResult.Ok) continue;
                    if (!KeepsReserve(p, TownTech.LevelPrice(d, b.Def, level + 1))) continue;
                    output.Add(new BuyLevel { Player = player, BuildingId = b.Id });
                    return;
                }
        }

        // The focus's research in its order, then its tower upgrade, then a level on its building; true if one was bought.
        bool BuyFocusTech(MatchState s, GameDefs d, PlayerState p, List<Command> output)
        {
            if (focus.botResearch != null)
                foreach (var id in focus.botResearch)
                {
                    int research = TownTech.ResearchIndex(d, id);
                    if (research < 0) continue;
                    var at = FirstComplete(s, d, d.tech.research[research].building);
                    if (at == null || TownTech.CheckResearch(s, d, player, at.Id, research) != TechResult.Ok) continue;
                    if (!FocusReserve(d, p, TownTech.ResearchPrice(d, research))) continue;
                    output.Add(new StartResearch { Player = player, BuildingId = at.Id, Research = research });
                    return true;
                }
            int into = DefIndex.Building(d, focus.botUpgrade);
            if (into >= 0)
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (b.Owner != player || TownTech.CheckUpgrade(s, d, player, b.Id, into) != TechResult.Ok) continue;
                    if (!FocusReserve(d, p, TownTech.UpgradePrice(d, into))) continue;
                    output.Add(new UpgradeTower { Player = player, BuildingId = b.Id, Into = into });
                    return true;
                }
            if (!string.IsNullOrEmpty(focus.botLevel))
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (b.Owner != player || !b.Complete || d.buildings[b.Def].id != focus.botLevel) continue;
                    if (TownTech.CheckLevel(s, d, player, b.Id) != TechResult.Ok) continue;
                    if (!FocusReserve(d, p, TownTech.LevelPrice(d, b.Def, TownTech.Level(s, b) + 1))) continue;
                    output.Add(new BuyLevel { Player = player, BuildingId = b.Id });
                    return true;
                }
            return false;
        }

        // A focus bot's purchases keep the smaller reserve from comps.botReserveWood/Gold.
        static bool FocusReserve(GameDefs d, PlayerState p, TechPrice price)
        {
            return p.Wood >= (price.Wood + d.comps.botReserveWood) * 1000L && p.Gold >= (price.Gold + d.comps.botReserveGold) * 1000L;
        }

        // Whether paying this price leaves the reserve in stock (the price is in whole units, the stock in milli-units).
        static bool KeepsReserve(PlayerState p, TechPrice price)
        {
            return p.Wood >= (price.Wood + TechReserveWood) * 1000L && p.Gold >= (price.Gold + TechReserveGold) * 1000L;
        }

        // The player's first complete building of this def id, in building order; null when there is none.
        Building FirstComplete(MatchState s, GameDefs d, string id)
        {
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner == player && b.Complete && d.buildings[b.Def].id == id) return b;
            }
            return null;
        }

        // ---- Hero ----

        // Every hero of the team pushes its lane and fights steady; all guard home while an enemy unit stands in the
        // bot's zone. A command goes out only when the wanted setting differs from the hero's current one.
        void SetHero(MatchState s, GameDefs d, List<Command> output)
        {
            if (s.Heroes == null) return;
            Vec2i at;
            bool intruder = Defence.EnemyInZone(s, d, player, out at);
            var focus = intruder ? HeroFocus.Guard : HeroFocus.Push;
            // Badlands (QA I7): only the botGuardHeroes living heroes nearest the intruder guard (ties to the lower
            // slot), and a hero's focus is not changed again within botFocusHoldTicks of the bot's last change.
            bool few = s.Map.Layout == MapLayout.Badlands && d.team != null && d.team.botGuardHeroes > 0;
            if (few && (focusSetTick == null || focusSetTick.Length != s.TeamSize))
            {
                focusSetTick = new int[s.TeamSize];
                for (int i = 0; i < focusSetTick.Length; i++) focusSetTick[i] = int.MinValue / 2;
            }
            // Hero-first: on Badlands the heroes' own brain picks who defends (HeroAi), so the bot sends no focus.
            if (few && s.Map.Layout != MapLayout.Badlands) FocusNearest(s, d, intruder, at, output);
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var hero = Teams.At(s, player, slot);
                if (hero == null) return;
                if (!few && focus != hero.Focus) output.Add(new SetHeroFocus { Player = player, Hero = slot, Focus = focus });
                if (hero.Stance != HeroStance.Steady) output.Add(new SetHeroStance { Player = player, Hero = slot, Stance = HeroStance.Steady });
            }
        }

        // Badlands (QA I7): only the botGuardHeroes living heroes nearest the intruder guard (ties to the lower slot), a
        // hero's focus is not changed again within botFocusHoldTicks of the bot's last change, and a hero still held on
        // Guard counts toward botGuardHeroes, so no more than that many guard at once.
        void FocusNearest(MatchState s, GameDefs d, bool intruder, Vec2i at, List<Command> output)
        {
            int n = s.TeamSize, guarding = 0;
            var want = new HeroFocus[n];
            var free = new bool[n];
            for (int slot = 0; slot < n; slot++)
            {
                var hero = Teams.At(s, player, slot);
                var unit = hero == null ? null : HeroSystem.HeroUnit(s, hero);
                if (hero == null) continue;
                // A dead hero on Guard still counts (it comes back on Guard) and goes back to Push like any other.
                if (hero.Focus == HeroFocus.Guard) guarding++;
                free[slot] = s.Tick - focusSetTick[slot] >= d.team.botFocusHoldTicks;
                want[slot] = HeroFocus.Push;
                if (!intruder || unit == null) continue;
                long dist = Geo.DistSq(unit.Pos, at);
                int closer = 0;
                for (int other = 0; other < n; other++)
                {
                    if (other == slot) continue;
                    var oh = Teams.At(s, player, other);
                    var ou = oh == null ? null : HeroSystem.HeroUnit(s, oh);
                    if (ou == null) continue;
                    long od = Geo.DistSq(ou.Pos, at);
                    if (od < dist || (od == dist && other < slot)) closer++;
                }
                if (closer < d.team.botGuardHeroes) want[slot] = HeroFocus.Guard;
                // wiring: a living guard stays on while the intruder is there, not swapped as others walk nearer.
                if (hero.Focus == HeroFocus.Guard) want[slot] = HeroFocus.Guard;
            }
            // Releases first, so their places can go to the new nearest in the same think.
            for (int pass = 0; pass < 2; pass++)
                for (int slot = 0; slot < n; slot++)
                {
                    var hero = Teams.At(s, player, slot);
                    if (hero == null || !free[slot] || want[slot] == hero.Focus) continue;
                    bool toGuard = want[slot] == HeroFocus.Guard;
                    if (toGuard != (pass == 1)) continue;
                    if (toGuard && guarding >= d.team.botGuardHeroes) continue;
                    if (hero.Focus == HeroFocus.Guard) guarding--;
                    if (toGuard) guarding++;
                    output.Add(new SetHeroFocus { Player = player, Hero = slot, Focus = want[slot] });
                    focusSetTick[slot] = s.Tick;
                }
        }

        // ---- Target ----

        void Retarget(MatchState s, GameDefs d, List<Command> output)
        {
            int target = ChooseTarget(s, d);
            if (target != s.Players[player].TargetId) output.Add(new SetTarget { Player = player, TargetId = target });
        }

        // Distances are from the hall's centre tile; ties go to the lowest point id.
        int ChooseTarget(MatchState s, GameDefs d)
        {
            int town = s.Points.Length, owned = 0;
            for (int i = 0; i < s.Points.Length; i++) if (!Sides.Hostile(s, s.Points[i].Owner, player)) owned++;
            if (owned >= 2 || s.Tick >= AttackTownTick) return town;

            var origin = s.Map.TownHalls[player];
            var hallDef = d.buildings[DefIndex.Building(d, Placement.TownHallId)];
            var hall = Geo.TileCenter(new TilePos(origin.X + hallDef.width / 2, origin.Y + hallDef.height / 2));
            int best = town;
            long bestDist = long.MaxValue;
            for (int i = 0; i < s.Points.Length; i++)
            {
                if (!Sides.Hostile(s, s.Points[i].Owner, player)) continue;
                long dist = Geo.DistSq(hall, Geo.TileCenter(s.Points[i].Pos));
                if (dist < bestDist) { bestDist = dist; best = i; }
            }
            return best;
        }
    }
}
