using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>One running match: owns the state, queues commands and advances in fixed ticks.</summary>
    public sealed class Match
    {

        readonly List<Command> pending = new List<Command>();

        public MatchState State { get; }
        public GameDefs Defs { get; }

        /// <summary>Commands queued for the next tick, in order (a save keeps them).</summary>
        internal List<Command> Pending { get { return pending; } }

        public Match(MatchSetup setup, GameDefs defs)
        {
            Defs = defs;
            State = CreateState(setup, defs);
        }

        /// <summary>Queues a command; it is applied at the start of the next Tick, in enqueue order.</summary>
        public void Enqueue(Command c)
        {
            if (c == null || State.Winner != Winner.None) return;
            pending.Add(c);
        }

        public void Tick()
        {
            var s = State;
            if (s.Winner != Winner.None) return;

            for (int i = 0; i < pending.Count; i++) Apply(pending[i]);
            pending.Clear();

            HouseRules.Step(s, Defs); // house rules: nothing in a match without any
            BuilderSystem.Step(s, Defs);
            PowerSystem.Step(s, Defs);
            EconomySystem.Step(s, Defs);
            MarketSystem.Step(s, Defs);
            PopulationSystem.Step(s, Defs);
            TechSystem.Step(s, Defs);
            FortSystem.Step(s, Defs);
            WaveSystem.Step(s, Defs);
            HeroSystem.Step(s, Defs);
            SupportSystem.Step(s, Defs);
            ShopSystem.Step(s, Defs);
            EconSystem.Step(s, Defs); // economy catch-up round
            TownPlan.Step(s, Defs); // loop-town
            TeamSystem.Step(s, Defs);
            MovementSystem.Step(s, Defs);
            Land.Step(s, Defs); // land round: felled trees become open ground
            GatherSystem.Step(s, Defs);
            CombatSystem.Step(s, Defs);
            CaptureSystem.Step(s, Defs);
            LaneSystem.Step(s, Defs);
            MoraleSystem.Step(s, Defs);
            SeatSystem.Step(s, Defs); // nothing with two seats
            VictorySystem.Step(s, Defs);
            MatchStats.Step(s, Defs); // loss-feedback round: watches only
            ObjectiveSystem.Step(s, Defs); // objectives lane: off unless the setup names an objective
            FactionSystem.Step(s, Defs); // factions round
            PeoplesSystem.Step(s, Defs); // peoples round: the Ruckus and the Supply Line; nothing without an orc town or a Depot
            GrovesAndGalleries.Step(s, Defs); // peoples round, Elves and Glacians: nothing unless the race plays
            Lattice.Step(s, Defs); // Ancient Elves
            PaceSystem.Step(s, Defs); // pace: acts, openings, masterworks, siege trains, landmarks
            FrontierSystem.Step(s, Defs); // content wave: the Night Freight, the Wheel and the storm answers; nothing unless the map or the weather has them
            SheriffsHand.Step(s, Defs); // the Sheriff's Hand: cooldowns, the bugle, who a blast finished
            Bargains.Step(s, Defs); // peoples round, Hag Covens
            WeatherSystem.AdvanceTick(s, Defs); // weather round: rescale buildings when the weather flips
            HouseRules.EndStep(s, Defs); // house rules: the Eclipse's lit ground
            BattleMissions.Step(s, Defs); // campaign: the battle's goal and its arriving troops
            TrainingSystem.Step(s, Defs); // tutorial: nothing in a match without a mission
            Demolition.Step(s, Defs); // demolish: nothing unless a teardown runs
            s.Tick++;
        }

        // Validates and applies one command; anything invalid is dropped silently.
        void Apply(Command c)
        {
            var s = State;
            if (c.Player < 0 || c.Player >= s.Players.Length) return;
            if (!TrainingSystem.Allows(s, Defs, c)) return; // tutorial: only what the mission has shown
            var p = s.Players[c.Player];
            if (PaceSystem.Held(s, Defs, c)) return; // pace: the town's act has not opened this order yet
            if (Demolition.Blocks(s, c)) return; // demolish: nothing more is ordered at a building coming down

            switch (c)
            {
                case SetTarget t:
                    if (Stream.On(s) || t.TargetId < 0 || t.TargetId >= Targets.Count(s)) return; // the core game: soldiers always go forward
                    p.TargetId = t.TargetId;
                    break;
                case SetBoardSlot b:
                    SetSlot(c.Player, b.Slot, b.UnitDef);
                    break;
                case PlaceBuilding pb:
                    Place(c.Player, pb.Def, pb.Origin);
                    break;
                case GatherByHand gh:
                    HandGather.Order(s, Defs, c.Player, gh.Point);
                    break;
                case SetWorkers sw:
                    AssignByHand(c.Player, sw.BuildingId, sw.Count);
                    break;
                case AutoWorkers aw:
                    AssignAutomatically(c.Player, aw.BuildingId);
                    break;
                case Trade t:
                    MarketSystem.Trade(s, Defs, c.Player, t.MarketId, t.Give, t.Get);
                    break;
                case SetHeroStance hs:
                {
                    var hero = Teams.At(s, c.Player, hs.Hero);
                    if (hero == null || hs.Stance > HeroStance.Careful) return;
                    hero.Stance = hs.Stance;
                    break;
                }
                case SetHeroFocus hf:
                {
                    var hero = Teams.At(s, c.Player, hf.Hero);
                    if (hero == null || hf.Focus > HeroFocus.Guard) return;
                    if (hf.Focus == HeroFocus.Points && s.Points.Length == 0) return;
                    hero.Focus = hf.Focus;
                    break;
                }
                case Resign _:
                    p.Resigned = true;
                    break;
                default:
                    // Not one of the shared commands: each stream takes its own; anything else is ignored.
                    if (Demolition.Apply(s, Defs, c)) break; // demolish: cancelling and tearing down (bots never send these)
                    if (PaceSystem.Apply(s, Defs, c)) break; // pace: buying food, masterworks, the siege train
                    if (PeoplesSystem.Apply(s, Defs, c)) break; // peoples round
                    if (FrontierSystem.Apply(s, Defs, c)) break; // content wave
                    if (Stream.Apply(s, Defs, c)) break; // the soldier stream
                    if (SheriffsHand.Apply(s, Defs, c)) break; // the Sheriff's Hand
                    if (EconSystem.Apply(s, Defs, c)) break; // economy catch-up round
                    if (GrovesAndGalleries.Apply(s, Defs, c)) break; // peoples round, Elves and Glacians
                    if (Lattice.Apply(s, Defs, c)) break; // Ancient Elves
                    if (Bargains.Apply(s, Defs, c)) break; // peoples round, Hag Covens
                    if (ObjectiveSystem.Apply(s, Defs, c)) break; // objectives lane
                    if (SupportSystem.Apply(s, Defs, c)) break;
                    if (FortSystem.Apply(s, Defs, c)) break;
                    if (!TechSystem.Apply(s, Defs, c) && !TeamSystem.Apply(s, Defs, c) && !ShopSystem.Apply(s, Defs, c) && !MoraleSystem.Apply(s, Defs, c)) LaneSystem.Apply(s, Defs, c);
                    break;
            }
        }

        // -1 always clears (a living unit from the slot stays on the field); a unit def needs a free token of its type.
        void SetSlot(int player, int slot, int unitDef)
        {
            Board.Place(State, Defs, player, slot, unitDef);
        }

        // The player's own complete building that takes workers, 0..its def's workers; raising it needs that many
        // free people. Marks it hand-set, so it no longer fills itself, and marks the player as setting workers by hand.
        void AssignByHand(int player, int buildingId, int count)
        {
            if (Stream.On(State)) return; // owner, 24 Dec: the core game has no workers by hand, only Priority
            var b = OwnWorkplace(player, buildingId);
            if (b == null) return;
            var s = State;
            if (count < 0 || count > Defs.buildings[b.Def].workers) return;
            if (count > b.Assigned && count - b.Assigned > EconomySystem.FreeWorkers(s, Defs, player)) return;
            b.Assigned = count;
            b.HandSet = true;
            s.Players[player].WorkersSetByHand = true;
        }

        // The player's own complete building that takes workers goes back to filling itself, from the free workers at
        // once (it opens again) and then as untouched buildings do.
        void AssignAutomatically(int player, int buildingId)
        {
            var b = OwnWorkplace(player, buildingId);
            if (b == null) return;
            b.HandSet = false;
            b.Opened = false;
        }

        // The building with this id if it is the player's, complete and takes workers; else null.
        Building OwnWorkplace(int player, int buildingId)
        {
            var s = State;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Id != buildingId) continue;
                return b.Owner == player && b.Complete && Defs.buildings[b.Def].workers > 0 ? b : null;
            }
            return null;
        }

        // Pays for the building, adds it unfinished so it holds its tiles at once, and queues it for the builder.
        void Place(int player, int defIndex, TilePos origin)
        {
            var s = State;
            if (Placement.Validate(s, Defs, player, defIndex, origin) != PlacementResult.Ok) return;
            var def = Defs.buildings[defIndex];
            var p = s.Players[player];
            FactionSystem.BuildingCost(s, Defs, player, defIndex, out int costWood, out int costGold); // factions round
            p.Wood -= costWood * 1000;
            p.Gold -= costGold * 1000;

            var b = new Building { Id = s.NextEntityId++, Owner = player, Def = defIndex, Origin = origin, Hp = 1, PaidWood = costWood, PaidGold = costGold };
            Stream.Placed(s, Defs, b); // the soldier stream: its trail, and the free first one
            FactionSystem.Placed(s, Defs, b); // factions round: a head start for a faster builder
            bool finished = PeoplesSystem.Placed(s, Defs, b) || StreamElves.IsGrove(Defs, defIndex); // peoples round: a Depot is counted; a slung post lands ready-built; the core game's Grove grows by itself
            s.Buildings.Add(b);
            s.Occupancy.Set(b, def);
            if (finished) return;
            s.Builders[player].Queue.Add(new BuildOrder { Def = defIndex, Origin = origin, BuildingId = b.Id });
        }

        static MatchState CreateState(MatchSetup setup, GameDefs defs)
        {
            Stream.Extend(defs, setup); // the core game's own soldiers and buildings, before anything counts them
            Walls.AddPieces(defs, setup.Map);
            var r = defs.rules;
            var map = Land.Own(setup.Map, defs); // land round: its own tiles, as trees fall
            int teamSize = Teams.Clamp(setup.TeamSize);
            int PlayerCount = map.TownHalls.Length; // a seat per town hall on the map
            var roster = new HeroState[PlayerCount * teamSize];
            var s = new MatchState
            {
                TeamSize = teamSize,
                Players = new PlayerState[PlayerCount],
                Buildings = new List<Building>(),
                Units = new List<Unit>(),
                Points = new CapturePoint[map.Points.Length],
                Builders = new Builder[PlayerCount],
                Heroes = roster,
                Lane = new LaneState(),
                Team = new TeamState(),
                Tech = new TechState(),
                Support = new SupportState(),
                Shop = new ShopState(),
                Morale = new MoraleState(),
                Winner = Winner.None,
                NextEntityId = 1,
                Map = map,
                Occupancy = new Occupancy(map.Width, map.Height),
                Rng = new SimRandom((uint)setup.Seed),
            };

            TrainingSystem.Enter(s, defs, setup); // tutorial: the systems below know a mission plays

            for (int i = 0; i < s.Points.Length; i++)
                s.Points[i] = new CapturePoint { Id = i, Pos = map.Points[i], Owner = -1, Capturer = -1 };

            int hallDef = DefIndex.Building(defs, Placement.TownHallId);
            var hall = defs.buildings[hallDef];
            int slots = r.boardRows * r.boardCols;

            for (int p = 0; p < PlayerCount; p++)
            {
                var board = new int[slots];
                for (int i = 0; i < slots; i++) board[i] = -1;
                s.Players[p] = new PlayerState
                {
                    Food = r.startFood * 1000,
                    Wood = r.startWood * 1000,
                    Gold = r.startGold * 1000,
                    Population = r.startPopulation,
                    PopulationCap = hall.housing,
                    TargetId = s.Points.Length,
                    BoardSlots = board,
                    SlotActive = new bool[slots],
                    SlotUnitId = new int[slots],
                    WaveCountdown = r.waveIntervalTicks,
                    TokensSeen = new int[defs.units == null ? 0 : defs.units.Count],
                    HeldBack = new int[defs.units == null ? 0 : defs.units.Count],
                };

                var b = new Building
                {
                    Id = s.NextEntityId++,
                    Owner = p,
                    Def = hallDef,
                    Origin = map.TownHalls[p],
                    Hp = hall.hp,
                    BuildProgress = hall.buildTicks,
                    Complete = true,
                };
                s.Buildings.Add(b);
                s.Occupancy.Set(b, hall);
            }

            foreach (var site in map.LaneTowers)
            {
                int towerDef = DefIndex.LaneTower(defs, site.Tier);
                if (towerDef < 0) continue;
                var td = defs.buildings[towerDef];
                var tower = new Building
                {
                    Id = s.NextEntityId++,
                    Owner = site.Owner,
                    Lane = site.Lane,
                    Def = towerDef,
                    Origin = site.Origin,
                    Hp = td.hp,
                    BuildProgress = td.buildTicks,
                    Complete = true,
                };
                s.Buildings.Add(tower);
                s.Occupancy.Set(tower, td);
            }

            for (int p = 0; p < PlayerCount; p++)
                s.Builders[p] = new Builder
                {
                    Owner = p,
                    Pos = Geo.TileCenter(BuilderStart(s, map.TownHalls[p], hall)),
                    Queue = new List<BuildOrder>(),
                };

            SeatSystem.Init(s, defs, setup.Teams ?? map.Teams); // nothing with two seats
            // Each town fields its team, slot by slot: the hero in slot i uses hero def i (wrapping round the defs)
            // and lane i (wrapping round the lanes), and stands on a free tile beside the hall, slot 0 on the
            // builder's start tile. With no hero def there are hero states but no hero units.
            bool heroes = defs.heroes != null && defs.heroes.Count > 0;
            for (int p = 0; p < PlayerCount; p++)
                for (int slot = 0; slot < teamSize; slot++)
                {
                    int index = p * teamSize + slot;
                    var h = roster[index] = new HeroState
                    {
                        Owner = p,
                        Index = index,
                        Slot = slot,
                        Lane = Lanes.Nth(s, p, slot),
                        Def = heroes ? slot % defs.heroes.Count : 0,
                        Goal = Targets.EnemyTown(s),
                        Mode = heroes ? HeroMode.Lane : HeroMode.Dead,
                    };
                    if (heroes) HeroSystem.Spawn(s, defs, h);
                }

            LaneSystem.Init(s, defs);
            TeamComps.Init(s, defs, setup);
            TeamSystem.Init(s, defs);
            TechSystem.Init(s, defs);
            SupportSystem.Init(s, defs);
            s.Support.OpenCalls = setup.OpenCalls;
            ShopSystem.Init(s, defs);
            Walls.Init(s, defs);
            FortSystem.Init(s, defs);
            Land.Init(s, defs); // land round (before the economy: woods have no yield of their own)
            MoraleSystem.Init(s, defs);
            TownPlan.Init(s, defs); // loop-town
            EconSystem.Init(s, defs); // economy catch-up round
            MatchStats.Init(s, defs); // loss-feedback round
            bool core = (HouseRules.Read(defs, setup.HouseRules) & HouseRule.Stream) != 0;
            if (!core) CampaignMatchHook.Init(s, defs, setup); // campaign-sim
            ObjectiveSystem.Init(s, defs, setup); // objectives lane
            FactionSystem.Init(s, defs, setup); // factions round
            RaceSystem.Init(s, defs, setup); // races round
            GrovesAndGalleries.Init(s, defs); // peoples round, Elves and Glacians (after the races are known)
            Lattice.Init(s, defs); // Ancient Elves
            WeatherSystem.Init(s, defs, setup); // weather round
            PeoplesSystem.Init(s, defs, setup); // peoples round
            HouseRules.Init(s, defs, setup); // house rules: nothing unless the setup names one
            if (core) CampaignMatchHook.Init(s, defs, setup); // once the match knows its own buildings and ground
            FrontierSystem.Init(s, defs); // content wave (after the weather is known)
            SheriffsHand.Init(s, defs, setup); // the Sheriff's Hand: nothing unless the setup asks for it
            Outworks.Init(s, defs); // land round: the Outposts' buildings, last of all
            Bargains.Init(s, defs); // peoples round, Hag Covens: after the Outposts' buildings, so none of theirs moves
            StreamDeep.Init(s, defs); // the core game: Glacians, Ancient Elves and Hag Covens play their own way there
            PaceSystem.Init(s, defs); // pace: last, once every building is known
            BattleMissions.Init(s, defs, setup); // campaign: nothing unless the setup names a mission
            TrainingSystem.Init(s, defs); // tutorial: the mission's town and first scene
            return s;
        }

        // The free tile in the ring around the hall closest to the map centre; first in scan order on ties. The hall's
        // origin when no ring tile is free.
        internal static TilePos BuilderStart(MatchState s, TilePos origin, BuildingDef hall)
        {
            NearestRingTile(s, origin, hall, false, out var best);
            return best;
        }

        /// <summary>
        /// The ring scan behind <see cref="BuilderStart"/>: the in-bounds tile next to the hall with no building on it
        /// that lies closest to the map centre, first in scan order on ties (in the core game a hall past the centre
        /// scans the other way round, so both halls find the same tiles). With skipUnits, a tile a living unit
        /// stands on is not free either. False, with best left at the hall's origin, when no ring tile is free.
        /// </summary>
        internal static bool NearestRingTile(MatchState s, TilePos origin, BuildingDef hall, bool skipUnits, out TilePos best)
        {
            var map = s.Map;
            long cx = map.Width, cy = map.Height; // centre, in half-tiles
            best = origin;
            long bestDist = long.MaxValue;
            bool back = Stream.On(s) && origin.Y * 2 + hall.height > cy;
            for (int j = -1; j <= hall.height; j++)
                for (int i = -1; i <= hall.width; i++)
                {
                    int x = origin.X + (back ? hall.width - 1 - i : i), y = origin.Y + (back ? hall.height - 1 - j : j);
                    var t = new TilePos(x, y);
                    if (!map.InBounds(x, y) || s.Occupancy.BuildingAt(t) != 0 || (skipUnits && UnitOn(s, t))) continue;
                    long dx = x * 2 + 1 - cx, dy = y * 2 + 1 - cy;
                    long dist = dx * dx + dy * dy;
                    if (dist < bestDist) { bestDist = dist; best = t; }
                }
            return bestDist != long.MaxValue;
        }

        /// <summary>Whether a living unit stands on the tile.</summary>
        internal static bool UnitOn(MatchState s, TilePos t)
        {
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp > 0 && u.Pos.X / Geo.Tile == t.X && u.Pos.Y / Geo.Tile == t.Y) return true;
            }
            return false;
        }

        /// <summary>FNV-1a 64 over every piece of mutable state, in list order. Equal inputs give equal checksums.</summary>
        public ulong Checksum()
        {
            var s = State;
            var h = Fnv.Start();
            h.Add(s.Tick);
            h.Add((int)s.Winner);
            h.Add(s.NextEntityId);
            h.Add(s.Occupancy.Version);
            h.Add((int)s.Rng.State);

            h.Add(s.Players.Length);
            foreach (var p in s.Players)
            {
                h.Add(p.Food); h.Add(p.Wood); h.Add(p.Gold);
                h.Add(p.Population); h.Add(p.PopulationCap); h.Add(p.Enlisted);
                h.Add(p.GrowthProgress); h.Add(p.StarveProgress); h.Add(p.FoodRemainder);
                h.Add(p.TargetId);
                h.Add(p.MarketWood); h.Add(p.MarketFood);
                h.Add(p.BoardSlots.Length);
                for (int i = 0; i < p.BoardSlots.Length; i++)
                {
                    h.Add(p.BoardSlots[i]); h.Add(p.SlotActive[i]); h.Add(p.SlotUnitId[i]);
                }
                h.Add(p.WaveCountdown);
                h.Add(p.Resigned);
                h.Add(p.TokensSeen.Length);
                for (int i = 0; i < p.TokensSeen.Length; i++) { h.Add(p.TokensSeen[i]); h.Add(p.HeldBack[i]); }
                h.Add(p.WorkersSetByHand); h.Add(p.WorkersSeen);
            }

            h.Add(s.TeamSize);
            h.Add(s.Heroes.Length);
            foreach (var e in s.Heroes)
            {
                h.Add(e.Owner); h.Add(e.Index); h.Add(e.Slot); h.Add(e.Lane); h.Add(e.Def); h.Add(e.UnitId); h.Add(e.Level); h.Add(e.Xp);
                h.Add(e.Purse); h.Add(e.PurseRemainder); h.Add(e.RespawnTicks); h.Add(e.RegenRemainder);
                h.Add(e.SaloonCooldown); h.Add(e.AggroTicks); h.Add(e.Goal);
                h.Add((int)e.Mode); h.Add((int)e.Stance); h.Add((int)e.Focus);
            }

            h.Add(s.Buildings.Count);
            foreach (var b in s.Buildings)
            {
                h.Add(b.Id); h.Add(b.Owner); h.Add(b.Def);
                h.Add(b.Origin.X); h.Add(b.Origin.Y);
                h.Add(b.Hp); h.Add(b.BuildProgress); h.Add(b.Complete);
                h.Add(b.Workers); h.Add(b.Assigned); h.Add(b.HandSet); h.Add(b.Opened); h.Add(b.Powered); h.Add(b.Cooldown); h.Add(b.OutputRemainder); h.Add(b.BurnRemainder);
                if (b.Priority) h.Add(b.Id); // the core game's mark; nothing when unmarked, so the old checksums stand
                h.Add(b.Lane);
            }

            h.Add(s.Units.Count);
            foreach (var u in s.Units)
            {
                h.Add(u.Id); h.Add(Camps.InSum(u.Owner)); h.Add(u.Def); h.Add(u.Slot);
                h.Add(u.Pos.X); h.Add(u.Pos.Y);
                h.Add(u.Hp); h.Add(u.MaxHp); h.Add(u.Damage); h.Add(u.CooldownTicks); h.Add(u.Cooldown);
                h.Add(u.TargetEntityId); h.Add(u.Blocker); h.Add(u.IsHero); h.Add(u.HeroIndex); h.Add(u.Lane);
            }

            h.Add(s.Points.Length);
            foreach (var c in s.Points)
            {
                h.Add(c.Id); h.Add(c.Pos.X); h.Add(c.Pos.Y);
                h.Add(c.Owner); h.Add(c.Progress); h.Add(c.Capturer); h.Add(c.GoldRemainder);
            }

            h.Add(s.Builders.Length);
            foreach (var b in s.Builders)
            {
                h.Add(b.Owner); h.Add(b.Pos.X); h.Add(b.Pos.Y);
                h.Add(b.Queue.Count);
                foreach (var o in b.Queue)
                {
                    h.Add(o.Def); h.Add(o.Origin.X); h.Add(o.Origin.Y); h.Add(o.BuildingId);
                }
                // Only a builder sent to gather by hand adds anything, so matches without that order keep their checksum.
                if (b.HandPoint != 0 || b.HandCarry != 0) { h.Add(b.HandPoint); h.Add(b.HandCarry); h.Add(b.HandTimer); h.Add((int)b.HandKind); }
            }

            LaneSystem.Checksum(s, ref h);
            TeamSystem.Checksum(s, ref h);
            TechSystem.Checksum(s, ref h);
            GatherSystem.Checksum(s, ref h);
            SupportSystem.Checksum(s, ref h);
            ShopSystem.Checksum(s, ref h);
            MoraleSystem.Checksum(s, ref h);
            FortSystem.Checksum(s, ref h);
            TownPlan.Checksum(s, ref h); // loop-town
            EconSystem.Checksum(s, ref h); // economy catch-up round
            CampaignMatchHook.Checksum(s, ref h); // campaign-sim
            ObjectiveSystem.Checksum(s, ref h); // objectives lane: adds nothing while off
            Demolition.Checksum(s, ref h); // demolish: adds nothing while no teardown runs
            FactionSystem.Checksum(s, ref h); // factions round: nothing without factions
            RaceSystem.Checksum(s, ref h); // races round: nothing when nobody's race has a trait
            GrovesAndGalleries.Checksum(s, ref h); // peoples round, Elves and Glacians: nothing unless the race plays
            Lattice.Checksum(s, ref h); // Ancient Elves
            WeatherSystem.Checksum(s, ref h); // weather round: adds weather id when set
            SeatSystem.Checksum(s, ref h); // nothing with two seats
            PeoplesSystem.Checksum(s, ref h); // peoples round: nothing without an orc town or a Depot
            HouseRules.Checksum(s, ref h); // house rules: nothing unless the setup names one
            Land.Checksum(s, ref h); // land round: nothing unless the map's sites run out
            FrontierSystem.Checksum(s, ref h); // content wave: nothing until a freight map, the Wheel or a storm answer is in play
            SheriffsHand.Checksum(s, ref h); // the Sheriff's Hand: nothing in a match without it
            PaceSystem.Checksum(s, ref h); // pace: nothing while off
            BattleMissions.Checksum(s, ref h); // campaign: nothing without a mission
            TrainingSystem.Checksum(s, ref h); // tutorial: nothing without a mission
            Bargains.Checksum(s, ref h); // peoples round, Hag Covens: nothing unless the race plays
            return h.Value;
        }

        internal struct Fnv
        {
            const ulong Offset = 14695981039346656037UL;
            const ulong Prime = 1099511628211UL;
            ulong value;

            public static Fnv Start() { return new Fnv { value = Offset }; }

            public ulong Value { get { return value; } }

            public void Add(bool b) { Add(b ? 1 : 0); }

            public void Add(int v)
            {
                ulong x = value;
                uint u = (uint)v;
                for (int i = 0; i < 4; i++)
                {
                    x ^= (u >> (i * 8)) & 0xFF;
                    x *= Prime;
                }
                value = x;
            }
        }
    }
}
