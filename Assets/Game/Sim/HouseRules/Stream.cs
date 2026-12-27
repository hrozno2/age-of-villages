using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The soldier stream's numbers (see <see cref="Stream"/>).</summary>
    [Serializable]
    public class StreamRules
    {
        /// <summary>Ticks between two soldiers of one building, and how many soldiers a town may have alive for each of its soldier buildings.</summary>
        public int everyTicks, perBuilding;
        /// <summary>A Generator stops burning when the town is down to this much wood, so it can always build its way out.</summary>
        public int generatorKeepsWood;
        /// <summary>The fives a side may play with; the seed picks one for each side (see TeamComps.DrawSquad).</summary>
        public List<StreamSquad> squads;
        /// <summary>The fighting stats: Armor, Magic Resist, mana and the rest (see StreamStats).</summary>
        public StatRules stats;
        /// <summary>The core game's items, in place of the shop's (see StreamItems). The leanings a build can sell, and
        /// what each hero role buys, best first: its starter, spurs, boots, then completed items.</summary>
        public List<ShopItemDef> items;
        public List<ItemListDef> itemLists;
        public List<ShopWishList> itemWishes;
        /// <summary>Completed items a hero needs for the first mark of its signature, and for all of it.</summary>
        public int markItems, fullItems;
        /// <summary>The only buildings a town may place in this mode.</summary>
        public List<string> buildings;
        /// <summary>What each building does and when to use it, for its card.</summary>
        public List<StreamAbout> about = new List<StreamAbout>();
        /// <summary>Percent of the usual xp and purse a fallen soldier pays: there are many more of them.</summary>
        public int rewardPercent;
        /// <summary>Percent more health and damage of a building's soldiers for each level above its first.</summary>
        public int levelPercent;
        /// <summary>How many of a town's first soldiers a campaign's bonus makes stronger (see CampaignMatchHook).</summary>
        public int firstSoldiers;
        /// <summary>Everything onto one trail: how long, and the wait from its start to the next.</summary>
        public int allTicks, allWaitTicks;
        /// <summary>The bot throws everything onto one trail from this tick on.</summary>
        public int botAllFromTick;
        /// <summary>The soldier buildings the bot places before it raises its Town Hall, by the hall level it has.</summary>
        public List<int> botHallPosts;
        // The kinds of soldiers and their helpers (see StreamKinds).
        public List<StreamKind> kinds;
        public List<StreamUpgrade> upgrades;
        [NonSerialized] internal StreamKind[] byUnit;
        public List<StreamWorkshop> workshops;
        /// <summary>Range from which a shot reaches what flies; how often helpers help, how far, what each gives a hero (percent damage) and the most.</summary>
        public int shootsUp, helpEveryTicks, helpReach, helpPercent, ammoPercent, helpMost, gritMilli;
        public int hawkApart, hawkSight;
        /// <summary>The core game's weathers: the same ids as the old game's, each doing one thing and saying it.</summary>
        public List<WeatherDef> weather;
        // The monsters and what they leave (see StreamSpoils).
        public List<UnitDef> monsterUnits;
        public List<CampKind> monsters;
        public string dragon, ghost;
        public int ghostTick;
        /// <summary>Ticks the risen Red Ghost stands unfought before it charges; from High noon soldiers march noonSpeedPercent faster each step, at most noonSpeedMost (see StreamLate).</summary>
        public int ghostChargeTicks, noonSpeedPercent, noonSpeedMost;
        public List<StreamBrew> brews;
        public StreamLegend legend;
        /// <summary>The carrier that takes finished items to the front by itself; what it carries is lost with it.</summary>
        public WagonRules carrier;
        /// <summary>The powers of Death March (see StreamLastStand).</summary>
        public LastStandRules lastStand;
        /// <summary>Ticks a broken town wall cannot be rebuilt, and the town's building ground by hall tier.</summary>
        public int brokenWallTicks, towerCap, structurePercent, hallPercent;
        /// <summary>Soldiers (see StreamSoldiers): how many go into an enemy town together and how near they count (0: each alone); 1 when they attack the enemy's soldier buildings; 1 when they shoot the most hurt in range.</summary>
        public int gatherCount, gatherReach, hitPosts, finishWeak;
        /// <summary>Soldier buildings and workshops: at most kindCap of each, and each further copy copyPercent dearer than the one before.</summary>
        public int kindCap, copyPercent;
        /// <summary>Heroes: how far and how much their shots hit the soldiers round the target, the percent their abilities do more, and how near a hero leads soldiers and by how much.</summary>
        public int heroSplash, heroSplashPercent, heroSplashPerLevel, heroSplashPerItem, abilityPercent, captainReach, captainPercent;
        /// <summary>No hero gold (see StreamItems): percent of what a hero earns that goes to its town.</summary>
        public int heroGoldHomePercent;
        /// <summary>Gold the town keeps for its buildings: the shop starts an item only with this much left over (0: the shop's own).</summary>
        public int itemReserveGold;
        [NonSerialized] internal bool boosted, ownItems;
        public List<int> townRadius;
        /// <summary>The bot's build order in this mode.</summary>
        public List<string> botOrder;
        /// <summary>The tick High noon begins in this mode, and the steps (a minute each) it takes to its full strength, where it stays.</summary>
        public int noonTicks, noonSteps;
        /// <summary>What each step adds: percent to a soldier's damage, and percent points to what a protected tower, hall or wall lets through.</summary>
        public int noonDamagePercent, noonShieldPercent;
        /// <summary>Death March: from this tick every protection and resist is gone and all damage is this percent of itself, growPercent
        /// points more with every minute until a hall falls (LaneSystem.DeathMarchPercent).</summary>
        public int deathMarchTicks, deathMarchPercent, deathMarchGrowPercent;
        /// <summary>What a gold vein and a food field hold here, by the site's tier (0: at home), so a town needs a second one by
        /// about minute 15; and what a load of wood takes off its tree, in percent of the load. Stone never runs out.</summary>
        public List<int> veinGold, fieldFood;
        public int treePercent;
        /// <summary>The heroes' phases, as in a MOBA: until groupTicks each holds its trail and the roamer farms the camps; then all of
        /// them go for a trail that lies open; from lateTicks they push one trail together, open or not.</summary>
        public int groupTicks, lateTicks;
        /// <summary>From lateTicks a hero at home sets out only while this many of its side live, so that they go together; 0: at once.</summary>
        public int groupHeroes;
        /// <summary>Heroes' second abilities, one per hero (see StreamHeroes), and the one hero's hidden charges.</summary>
        public List<StreamArea> heroAreas;
        public StreamTrapRules heroTrap;
        /// <summary>The Railroad Station, the Grove and the Preacher (see StreamPlaces).</summary>
        public StreamPlaceRules places;
        /// <summary>The squad's one hero path pick (see StreamSquadPath).</summary>
        public SquadPathRules squad;
        /// <summary>The build board (see BuildBoard).</summary>
        public BoardRules board;
        /// <summary>The Orcs' Ruckus and the Elves' Groves (see StreamOrcs, StreamElves).</summary>
        public RuckusRules ruckus;
        public StreamGroveRules groves;
        /// <summary>Good neighbours: the buildings that help each other when they touch (see StreamNeighbours).</summary>
        public List<NeighbourPair> neighbours;
        /// <summary>What towers do here, in place of their defs' numbers.</summary>
        public List<StreamNumber> numbers;
        /// <summary>Percent more a camp's hauler brings home than it takes from the ground, as levels and mills add it.</summary>
        public int campPercent;
        /// <summary>Stone, the Quarry, the camps' helpers and all prices (see StreamStone).</summary>
        public StoneRules stone;
        /// <summary>Glacians, Ancient Elves and Hag Covens (see StreamDeep).</summary>
        public DeepRules deep;
        /// <summary>What campaign battles do differently (see <see cref="BattleTwists"/>).</summary>
        public TwistRules twists;
    }

    /// <summary>A soldier building's place in the stream: the trail it sends to and the ticks until its next soldier.</summary>
    public sealed class StreamPost
    {
        /// <summary>Lane: a trail, or the number of trails for "all of them in turn"; Turn: how many went out that way.</summary>
        public int Building, Lane, Wait, Turn;
    }

    /// <summary>Sends the soldiers of one building down this trail from now on, or down every trail in turn (Lane: the number of trails).</summary>
    public sealed class SetBuildingLane : Command
    {
        public int BuildingId, Lane;
    }

    [Serializable]
    public class StreamAbout { public string id, does, use; }

    /// <summary>Five heroes that play together, each with its trail.</summary>
    [Serializable]
    public class StreamSquad
    {
        public string id;
        public List<RosterSlot> heroes;
    }

    /// <summary>The core game: marks one of the player's buildings that take workers as Priority, or clears the mark.</summary>
    public sealed class SetPriority : Command
    {
        public int BuildingId;
        public bool On;
    }

    /// <summary>Sends every new soldier of the town down one trail for a while.</summary>
    public sealed class SendAll : Command
    {
        public int Lane;
    }

    /// <summary>
    /// The core game's soldier stream, as a house rule: no waves and no board. Every working soldier building sends one
    /// soldier of its kind every stream.everyTicks, for nothing, out of its own door and down the trail it is set to.
    /// The town's first soldier building is free. For stream.allTicks the whole town can send down one trail.
    /// </summary>
    public static class Stream
    {
        public const string Id = "stream";

        public static bool On(MatchState s) { return HouseRules.On(s, HouseRule.Stream); }

        /// <summary>
        /// Fair corners: the map is the same turned half round, so of two towns the one past its middle looks for places the
        /// other way round (-1) and both find the same ones. 1 for the other town, with more towns and in the older game.
        /// </summary>
        internal static int Turn(MatchState s, GameDefs d, int player) { return On(s) && s.Players.Length == 2 ? Land.SideOf(s, d, player) : 1; }

        /// <summary>The middle tile of the owner's building; where two are in the middle, the one towards the enemy.</summary>
        internal static TilePos Middle(MatchState s, GameDefs d, int owner, TilePos origin, int width, int height)
        {
            int less = Turn(s, d, owner) < 0 ? 1 : 0;
            return new TilePos(origin.X + (width - less) / 2, origin.Y + (height - less) / 2);
        }

        static bool Trains(GameDefs d, int def) { return !string.IsNullOrEmpty(d.buildings[def].unlocksUnit); }

        /// <summary>Faults in stream.squads: every squad has five different heroes of the defs.</summary>
        internal static void ValidateSquads(GameDefs d, List<string> errors)
        {
            var squads = d.houseRules.stream.squads;
            if (squads == null) return;
            foreach (var q in squads)
                if (q.heroes == null || q.heroes.Count != Teams.MaxSize || q.heroes.Exists(h => q.heroes.FindAll(o => o.hero == h.hero).Count > 1 || !d.heroes.Exists(o => o.id == h.hero)))
                    errors.Add("houseRules.stream.squads '" + q.id + "': needs " + Teams.MaxSize + " different heroes from the hero list");
        }

        internal static void Extend(GameDefs d, MatchSetup setup)
        {
            if ((HouseRules.Read(d, setup.HouseRules) & HouseRule.Stream) == 0) return;
            StreamKinds.Extend(d);
            StreamSpoils.Extend(d);
            BattleThird.Extend(d);
            StreamPlaces.Extend(d);
            StreamItems.Extend(d);
            StreamStone.Extend(d, setup.Map); // the prices of all of them
            StreamNeighbours.Extend(d); // last: it changes the buildings the others added
        }

        internal static void Init(MatchState s, GameDefs d)
        {
            int n = s.Players.Length;
            var st = s.HouseRules;
            StreamSpoils.Init(s, d);
            StreamHeroes.Init(s);
            st.HeroHurt = new int[n * 2];
            st.RaidWait = new int[n];
            StreamPlaces.Init(s, d);
            st.WallWait = new int[n];
            st.Squad = new int[n]; st.SquadAsked = new int[n];
            for (int p = 0; p < n; p++) st.Squad[p] = st.SquadAsked[p] = -1;
            st.AllLane = new int[n]; st.AllTicks = new int[n]; st.AllWait = new int[n]; st.FreeBuilding = new int[n]; st.FreeCamp = new int[n];
            BuildBoard.Init(s);
            StreamStats.Init(s, d);
            StreamRaces.Init(s);
            StreamLastStand.Init(s);
        }

        /// <summary>The trail the building sends to when nothing overrides it, or -1 for a building outside the stream.</summary>
        public static int LaneOf(MatchState s, int buildingId)
        {
            var post = Post(s, buildingId);
            return post == null ? -1 : post.Lane;
        }

        /// <summary>The trail the soldier building's next soldier goes down.</summary>
        internal static int LaneNow(MatchState s, Building b)
        {
            var post = Post(s, b.Id);
            if (post == null) return Lanes.Count(s.Map) / 2;
            return BattleTwists.SoldierTrail(s, s.HouseRules.AllTicks[b.Owner] > 0 ? s.HouseRules.AllLane[b.Owner] : post.Lane < Lanes.Count(s.Map) ? post.Lane : post.Turn % post.Lane, post.Turn);
        }

        internal static StreamPost Post(MatchState s, int buildingId)
        {
            foreach (var p in s.HouseRules.Posts) if (p.Building == buildingId) return p;
            return null;
        }

        /// <summary>Whether the match offers this building: everything outside the core game, its own few within; for a
        /// player (not -1), only those its picks on the build board open of the ones the board holds back.</summary>
        public static bool Offered(MatchState s, GameDefs d, int def, int player = -1)
        {
            string id = d.buildings[def].id;
            if (!On(s)) return !StreamKinds.Own(d, id);
            if (BattleFrost.IsFire(d, def) && !BattleFrost.On(s) || d.houseRules.stream.twists != null && id == d.houseRules.stream.twists.falseTower) return false; // the Campfire: only where the town is frozen
            if (player >= 0 && ((StreamElves.IsGrove(d, def) && !StreamRaces.Is(s, d, player, StreamRaces.Elf)) || StreamGlacians.Without(s, d, player, id))) return false;
            return (d.houseRules.stream.buildings.Contains(id) || StreamKinds.Own(d, id)) && (player < 0 || BuildBoard.Opens(s, d, player, id));
        }

        /// <summary>
        /// Owner, 24 Dec: no workers by hand in the core game, only a Priority mark. Every marked building that can work
        /// is filled first, from the free people or, with none left, one at a time from the unmarked workplace that has
        /// the most. A food, wood or gold place keeps its last worker, so a mark never starves the town.
        /// </summary>
        internal static void Prioritise(MatchState s, GameDefs d, int[] assigned, int[] available)
        {
            foreach (var b in s.Buildings)
            {
                if (!b.Priority || b.HandSet || !b.Complete || b.Owner < 0 || b.Owner >= available.Length || !EconomySystem.CanWork(s, d, d.buildings[b.Def], b)) continue;
                b.Opened = true;
                while (b.Assigned < d.buildings[b.Def].workers)
                {
                    if (available[b.Owner] <= assigned[b.Owner])
                    {
                        Building from = null;
                        foreach (var o in s.Buildings)
                            if (o.Owner == b.Owner && !o.Priority && !o.HandSet && o.Assigned > (Gathers(d, o.Def) ? 1 : 0) && (from == null || o.Assigned > from.Assigned)) from = o;
                        if (from == null) break;
                        from.Assigned--;
                        assigned[b.Owner]--;
                    }
                    b.Assigned++;
                    assigned[b.Owner]++;
                }
            }
        }

        /// <summary>
        /// The first worker of every place nobody has set by hand, before anything else is staffed: first the food, wood and
        /// gold places, so a town full of soldier buildings never starves or runs dry; then the Generators, so an electric building does not wait for one; then
        /// the soldier buildings. From the free people or, with none left, from the workplace that has the most.
        /// </summary>
        internal static void Staff(MatchState s, GameDefs d, int[] assigned, int[] available)
        {
            foreach (var b in s.Buildings) if (Gathers(d, b.Def)) FirstWorker(s, d, b, assigned, available);
            foreach (var b in s.Buildings) if (d.buildings[b.Def].powerRadius > 0) FirstWorker(s, d, b, assigned, available);
            foreach (var post in s.HouseRules.Posts)
            {
                var b = TownTech.Find(s, post.Building);
                if (b != null) FirstWorker(s, d, b, assigned, available);
            }
        }

        static bool Gathers(GameDefs d, int def) { return d.buildings[def].produces == "Food" || Gathering.IsCamp(d, def); }

        static void FirstWorker(MatchState s, GameDefs d, Building b, int[] assigned, int[] available)
        {
            var def = d.buildings[b.Def];
            if (!b.Complete || b.HandSet || b.Assigned > 0 || def.workers < 1 || b.Owner < 0 || b.Owner >= s.Players.Length || (def.requiresPower && !b.Powered)) return;
            if (available[b.Owner] <= assigned[b.Owner])
            {
                int least = Gathers(d, b.Def) ? 0 : 1; // a gathering place may take the only worker of another
                Building from = null;
                foreach (var o in s.Buildings)
                    if (o.Owner == b.Owner && !o.HandSet && !o.Priority && o.Assigned > least && !(least == 0 && o.Assigned == 1 && Gathers(d, o.Def)) && (from == null || o.Assigned > from.Assigned)) from = o;
                if (from == null) return;
                from.Assigned--;
                assigned[b.Owner]--;
            }
            b.Assigned = 1;
            b.Opened = true;
            assigned[b.Owner]++;
        }

        // A soldier building or a workshop: the kinds a town should mix rather than copy.
        static bool Counted(GameDefs d, int def)
        {
            if (Trains(d, def)) return true;
            foreach (var w in d.houseRules.stream.workshops) if (w.id == d.buildings[def].id) return true;
            return false;
        }

        // How many of this building the player has, finished or going up.
        static int Copies(MatchState s, int player, int def)
        {
            int n = 0;
            foreach (var b in s.Buildings) if (b.Owner == player && b.Def == def) n++;
            return n;
        }

        /// <summary>Percent more the next copy of this building costs: copyPercent for every one the town already has.</summary>
        public static int CopyPercent(MatchState s, GameDefs d, int player, int def)
        {
            if (!On(s) || player < 0 || !Counted(d, def)) return 0;
            return d.houseRules.stream.copyPercent * Copies(s, player, def);
        }

        /// <summary>Whether the town has as many of this building as it may.</summary>
        public static bool AtCap(MatchState s, GameDefs d, int player, int def)
        {
            return On(s) && ((Counted(d, def) && Copies(s, player, def) >= d.houseRules.stream.kindCap) || StreamPlaces.AtCap(s, d, player, def) || (StreamElves.IsGrove(d, def) && StreamElves.Count(s, d, player) >= StreamElves.Most(s, d, player)));
        }

        /// <summary>Whether this building costs the player nothing now: the first soldier building, and the first camp (food, wood, gold or stone).</summary>
        public static bool NextIsFree(MatchState s, GameDefs d, int player, int def)
        {
            if (!On(s)) return false;
            if (Trains(d, def)) return s.HouseRules.FreeBuilding[player] == 0;
            if (!Gathering.IsCamp(d, def) || s.HouseRules.FreeCamp[player] != 0) return false;
            foreach (var b in s.Buildings) if (b.Owner == player && Gathering.IsCamp(d, b.Def)) return false; // an older save may have camps already
            return true;
        }

        /// <summary>A building was placed: a soldier building gets its trail, the middle one first, then the others in turn.</summary>
        public static void Placed(MatchState s, GameDefs d, Building b)
        {
            if (!On(s)) return;
            if (StreamElves.IsGrove(d, b.Def)) s.HouseRules.GrovesPlanted[b.Owner]++;
            if (Gathering.IsCamp(d, b.Def) && s.HouseRules.FreeCamp[b.Owner] == 0) s.HouseRules.FreeCamp[b.Owner] = b.Id;
            if (!Trains(d, b.Def)) return;
            if (s.HouseRules.FreeBuilding[b.Owner] == 0) s.HouseRules.FreeBuilding[b.Owner] = b.Id;
            int before = 0;
            foreach (var other in s.Buildings) if (other != b && other.Owner == b.Owner && Post(s, other.Id) != null) before++;
            int lanes = Lanes.Count(s.Map), turn = before % lanes, middle = lanes / 2;
            int lane = Lanes.Nth(s, b.Owner, turn == 0 ? middle : turn <= middle ? turn - 1 : turn); // with more than two towns: one of its own roads
            // The player keeps all the others on one trail: this one goes there too. (A lone one in the middle is where the game put it.)
            int shared = StreamOrders.SharedLane(s, StreamOrders.SoldierBuildings(s, b.Owner));
            if (shared >= 0 && (before > 1 || shared != Lanes.Nth(s, b.Owner, middle))) lane = shared;
            if (lane == BattleTwists.HeroTrail(s)) lane = lanes; // over all the trails soldiers may use
            s.HouseRules.Posts.Add(new StreamPost { Building = b.Id, Lane = lane });
        }

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            if (c is SetBuildingLane lane)
            {
                var b = On(s) && lane.Lane >= 0 && lane.Lane <= Lanes.Count(s.Map) && lane.Lane != BattleTwists.HeroTrail(s) ? TownTech.Find(s, lane.BuildingId) : null;
                if (b != null && b.Owner == lane.Player && Post(s, b.Id) != null) Post(s, b.Id).Lane = lane.Lane;
                return true;
            }
            if (c is SetPriority mark)
            {
                var b = On(s) ? TownTech.Find(s, mark.BuildingId) : null;
                if (b == null || b.Owner != mark.Player || d.buildings[b.Def].workers <= 0) return true;
                if (mark.On && s.Demolish != null && s.Demolish.Ids.Contains(b.Id)) return true; // coming down: nobody goes back
                b.Priority = mark.On;
                if (mark.On) b.HandSet = false; // an unstaffed shop marked Priority takes its people now
                return true;
            }
            if (StreamSpoils.Apply(s, d, c) || StreamUpgrades.Apply(s, d, c) || StreamPlaces.Apply(s, d, c) || StreamSquadPath.Apply(s, d, c) || BuildBoard.Apply(s, d, c) || StreamRaces.Apply(s, d, c) || StreamLastStand.Apply(s, d, c) || BattleTwists.Apply(s, d, c)) return true;
            if (!(c is SendAll all)) return false;
            if (!On(s) || all.Lane < 0 || all.Lane >= Lanes.Count(s.Map) || all.Lane == BattleTwists.HeroTrail(s) || s.HouseRules.AllWait[all.Player] > 0) return true;
            s.HouseRules.AllLane[all.Player] = all.Lane;
            s.HouseRules.AllTicks[all.Player] = d.houseRules.stream.allTicks;
            s.HouseRules.AllWait[all.Player] = d.houseRules.stream.allWaitTicks;
            return true;
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            var st = s.HouseRules;
            var r = d.houseRules.stream;
            var alive = new int[s.Players.Length];
            foreach (var u in s.Units) if (!u.IsHero && u.Hp > 0 && u.Owner >= 0 && u.Owner < alive.Length) alive[u.Owner]++;
            for (int p = 0; p < st.Deep.Sides.Length; p++) alive[p] += st.Deep.Sides[p].Under.Count; // under the ice
            for (int p = 0; p < s.Players.Length; p++)
            {
                if (st.AllTicks[p] > 0) st.AllTicks[p]--;
                if (st.AllWait[p] > 0) st.AllWait[p]--;
                if (st.WallWait[p] > 0) st.WallWait[p]--;
                if (s.Tick % 10 == 0 && SupplyWagons.Check(s, d, p) == WagonResult.Ok) SupplyWagons.Send(s, d, p); // the carrier leaves by itself
            }
            for (int i = st.Posts.Count - 1; i >= 0; i--)
                if (TownTech.Find(s, st.Posts[i].Building) == null) st.Posts.RemoveAt(i);
            var most = new int[s.Players.Length];
            foreach (var post in st.Posts)
            {
                var b = TownTech.Find(s, post.Building);
                if (Works(d, b)) most[b.Owner] += Room(d, b);
            }
            for (int p = 0; p < most.Length; p++) most[p] += StreamNeighbours.Room(s, d, p);
            StreamKinds.Step(s, d);
            StreamUpgrades.Step(s);
            StreamSpoils.Step(s, d);
            StreamLate.Step(s, d);
            StreamHeroes.Step(s, d);
            StreamPlaces.Step(s, d);
            StreamSquadPath.Step(s, d);
            StreamItems.Step(s, d);
            StreamStats.Step(s, d);
            StreamItemEffects.Step(s, d);
            StreamRaces.Step(s, d);
            StreamLastStand.Count(s, alive);
            BattleDead.Count(s, alive);
            StreamLastStand.Step(s, d);
            BuildBoard.Step(s, d);
            StreamNeighbours.Step(s, d);
            foreach (var post in st.Posts)
            {
                var b = TownTech.Find(s, post.Building);
                if (SeatSystem.IsOut(s, b.Owner) || !Works(d, b) || StreamHags.Idle(s, d, b.Owner) || StreamLastStand.Frozen(s, b.Owner)) continue;
                if (post.Wait > 0) { post.Wait = Math.Max(0, post.Wait - BattleFrost.Steps(s, d, b)); continue; }
                int lane = LaneNow(s, b);
                int unit = DefIndex.Unit(d, d.buildings[b.Def].unlocksUnit);
                if (alive[b.Owner] >= most[b.Owner] || !(Field(s, d, b, lane, unit) is Unit sent)) continue;
                StreamRaces.Sent(s, d, b, sent);
                post.Turn++;
                alive[b.Owner]++;
                post.Wait = StreamRaces.Wait(s, d, b.Owner, unit, BuildBoard.Wait(s, d, b.Owner, unit, Every(d, r, b))) - 1;
                BuildBoard.Sent(s, d, b, lane, unit); // the board's escorts go along with every squad
                StreamNeighbours.Extra(s, d, b.Owner, StreamNeighbours.Sent, b, post.Turn);
            }
        }

        /// <summary>How many of the enemy's towers on this trail are down.</summary>
        public static int FallenTowers(MatchState s, GameDefs d, int player, int lane)
        {
            int n = 0;
            foreach (var t in s.Map.LaneTowers) if (t.Lane == lane && Sides.Hostile(s, t.Owner, player)) n++;
            foreach (var b in s.Buildings)
            {
                int tier = d.buildings[b.Def].laneTier;
                if ((tier == 1 || tier == 2) && b.Lane == lane && b.Hp > 0 && Sides.Hostile(s, b.Owner, player)) n--;
            }
            return n < 0 ? 0 : n;
        }

        /// <summary>
        /// The own tower the player's soldiers for this trail start from; null: their building in town. Each enemy tower down
        /// on the trail moves the start one own tower forward, at most to the outer one; where that one has fallen, the next behind it.
        /// </summary>
        public static Building StartTower(MatchState s, GameDefs d, int player, int lane)
        {
            int down = FallenTowers(s, d, player, lane), farthest = 0;
            Building start = null;
            foreach (var b in s.Buildings)
            {
                int tier = d.buildings[b.Def].laneTier, place = 0; // 1: the tower next to the town (the higher tier), 2: the one before it
                if (b.Owner != player || b.Lane != lane || b.Hp <= 0 || (tier != 1 && tier != 2)) continue;
                foreach (var t in s.Map.LaneTowers) if (t.Owner == player && t.Lane == lane && t.Tier >= tier) place++;
                if (place <= down && place > farthest) { start = b; farthest = place; }
            }
            return start;
        }

        /// <summary>Whether the building sends soldiers now: finished, staffed, and powered if it needs that.</summary>
        public static bool Works(GameDefs d, Building b)
        {
            var def = d.buildings[b.Def];
            return b.Complete && b.Hp > 0 && (def.workers == 0 || b.Workers > 0) && (!def.requiresPower || b.Powered);
        }

        // Ticks between two of the building's soldiers.
        static int Every(GameDefs d, StreamRules r, Building b)
        {
            var k = StreamKinds.Of(d, DefIndex.Unit(d, d.buildings[b.Def].unlocksUnit));
            return k != null && k.everyTicks > 0 ? k.everyTicks : r.everyTicks;
        }

        /// <summary>Percent more of this stat ("hp" or "damage") the building's own soldiers leave with: its level, the workshops, the upgrades and a friend beside it.</summary>
        public static int Better(MatchState s, GameDefs d, Building b, int unit, string stat)
        {
            int better = d.houseRules.stream.levelPercent * (TownTech.Level(s, b) - 1);
            var kind = StreamKinds.Of(d, unit);
            if (stat == "damage") better += StreamNeighbours.Percent(s, d, b, StreamNeighbours.SoldierDamage);
            return kind == null ? better : better + StreamKinds.SchoolPercent(s, d, b.Owner, kind.school) + StreamUpgrades.Percent(s, d, b.Owner, kind, stat);
        }

        internal static TilePos Door(MatchState s, GameDefs d, Building b) { return Middle(s, d, b.Owner, b.Origin, d.buildings[b.Def].width, d.buildings[b.Def].height); }

        /// <summary>
        /// A soldier of this kind down this trail, as strong as the building makes it; null with no room. It comes out of the
        /// building's door, or up beside the tower this trail starts from, or stands where at says; several at once keep off
        /// each other's tiles (taken).
        /// </summary>
        public static Unit Field(MatchState s, GameDefs d, Building b, int lane, int unit, TilePos? at = null, List<TilePos> taken = null)
        {
            taken = taken ?? new List<TilePos>();
            lane = BattleTwists.SoldierTrail(s, lane, s.NextEntityId);
            var from = at ?? Door(s, d, StartTower(s, d, b.Owner, lane) ?? b);
            if (!WaveSystem.FreeTileNear(s, d, b.Owner, lane, from, taken, out var tile)) return null;
            taken.Add(tile);
            // A place in the old board's shape, so heroes' bonds and the lanes' formations know the soldier's row and trail.
            string row = d.units[unit].preferredRow;
            int line = row == "Back" ? d.rules.boardRows - 1 : row == "Middle" ? d.rules.boardRows / 2 : 0;
            int wide = Math.Max(1, d.rules.boardCols / Lanes.Count(s.Map));
            int extra = CampaignMatchHook.FirstSoldiers(s, d, b.Owner);
            int hpBetter = extra + Better(s, d, b, unit, "hp"), dmgBetter = extra + Better(s, d, b, unit, "damage");
            var u = WaveSystem.Field(s, d, b.Owner, line * d.rules.boardCols + lane * wide + s.NextEntityId % wide, unit, lane, 1, tile, hpBetter, dmgBetter, 0);
            u.Gifts = StreamNeighbours.Gifts(s, d, b);
            return u;
        }

        /// <summary>
        /// The small step that takes a marching soldier to its own place across the trail, so a stream fills the trail
        /// instead of walking in single file. False for a hero, a fighter with a target, one far off its trail, one that
        /// has to get off a new building's site first, and where the way does not lead on along the trail: before a
        /// building that stands on it the way goes across, and a step back to its place would undo that for good.
        /// </summary>
        internal static bool Side(MatchState s, GameDefs d, Unit u, out Vec2i step)
        {
            step = default(Vec2i);
            if (u.IsHero || u.Owner < 0 || u.Owner >= s.Players.Length || u.TargetEntityId != 0 || u.Lane < 0 || u.Lane >= s.Map.Lanes.Length) return false;
            if (s.Occupancy.BuildingAt(new TilePos(u.Pos.X / Geo.Tile, u.Pos.Y / Geo.Tile)) != 0) return false;
            var w = s.Map.Lanes[u.Lane].Waypoints;
            long best = 6L * Geo.Tile, bx = 0, by = 0; // farther off than this it only walks back
            bool found = false;
            for (int k = 0; k + 1 < w.Length; k++)
            {
                var a = Geo.TileCenter(w[k]);
                var b = Geo.TileCenter(w[k + 1]);
                long dx = b.X - a.X, dy = b.Y - a.Y, px = u.Pos.X - a.X, py = u.Pos.Y - a.Y, l2 = dx * dx + dy * dy;
                long t = px * dx + py * dy;
                if (l2 == 0 || t <= 0 || t >= l2) continue;
                long len = Geo.ISqrt(l2), off = (dx * py - dy * px) / len;
                if ((off < 0 ? -off : off) >= (best < 0 ? -best : best)) continue;
                best = off; bx = -dy * 1000 / len; by = dx * 1000 / len; found = true;
            }
            if (!found) return false;
            long go = (u.Id * 7 % 5 - 2) * 700 - best;
            go = go > 90 ? 90 : go < -90 ? -90 : go;
            step = new Vec2i((int)(bx * go / 1000), (int)(by * go / 1000));
            // The way on from there, to the middle of the field's next tile, has to lead along the trail and not straight
            // across it. On open ground even a soldier on an outer place goes one part along for three across: ask for more
            // and it weaves.
            var way = LaneRoutes.Field(s, d, u.Owner, u.Lane, s.Players[u.Owner].TargetId);
            if (way == null) return false;
            var there = new Vec2i(u.Pos.X + step.X, u.Pos.Y + step.Y);
            var next = Geo.TileCenter(way.Next(new TilePos(there.X / Geo.Tile, there.Y / Geo.Tile)));
            long nx = next.X - there.X, ny = next.Y - there.Y, along = nx * by - ny * bx, across = nx * bx + ny * by;
            return 3 * (Lanes.Backwards(s, u.Lane, u.Owner) ? -along : along) >= Math.Abs(across);
        }

        /// <summary>The share of a hero's hit the soldiers round its target take: grows with its level, so a grown hero holds a crowd and only a bigger one overwhelms it.</summary>
        public static int HeroSplashPercent(MatchState s, GameDefs d, Unit hero)
        {
            var r = d.houseRules.stream;
            var h = Teams.Of(s, hero);
            return r.heroSplashPercent + r.heroSplashPerLevel * (h.Level - 1) + r.heroSplashPerItem * h.Items.Count;
        }

        /// <summary>The trail whose next enemy building has the least health left, or -1.</summary>
        public static int WeakTrail(MatchState s, GameDefs d, int player)
        {
            int best = -1, bestHp = int.MaxValue;
            for (int lane = 0; lane < Lanes.Count(s.Map); lane++)
            {
                var next = Lanes.NextEnemyStructure(s, d, player, lane);
                if (next != null && next.Hp < bestHp && lane != BattleTwists.HeroTrail(s)) { best = lane; bestHp = next.Hp; }
            }
            return best;
        }

        /// <summary>The bot raises its Town Hall behind enough soldier buildings; before that a town which held them back had the gold for it after two and a half minutes.</summary>
        internal static bool ReadyForHall(MatchState s, GameDefs d, int player)
        {
            if (!On(s)) return true;
            var need = d.houseRules.stream.botHallPosts;
            int tier = TownTech.HallTier(s, player);
            if (need == null || tier > need.Count) return true;
            return StreamOrders.SoldierBuildings(s, player).Count >= need[tier - 1];
        }

        // The trail where the enemy has the most soldiers near the bot's own next tower, if that is more than its own there; -1 for none.
        internal static int Pushed(MatchState s, GameDefs d, int player)
        {
            int best = -1, bestGap = 0;
            long near = 16L * Geo.Tile * 16L * Geo.Tile;
            for (int lane = 0; lane < Lanes.Count(s.Map); lane++)
            {
                Building own = null;
                foreach (var b in s.Buildings) if (b.Owner == player && b.Lane == lane && b.Hp > 0 && d.buildings[b.Def].laneTier > 0 && (own == null || d.buildings[b.Def].laneTier < d.buildings[own.Def].laneTier)) own = b;
                if (own == null) continue;
                var at = Geo.TileCenter(own.Origin);
                int theirs = 0, ours = 0;
                foreach (var u in s.Units)
                {
                    if (u.IsHero || u.Hp <= 0 || u.Owner == Camps.Neutral || Geo.DistSq(u.Pos, at) > near) continue;
                    if (u.Owner == player) ours++; else if (Sides.Hostile(s, u.Owner, player)) theirs++;
                }
                if (theirs - ours > bestGap + 4) { best = lane; bestGap = theirs - ours; }
            }
            return best;
        }

        /// <summary>
        /// The bot's next building once its build order is done: a turret while it has fewer than half as many as soldier
        /// buildings, else a kind of soldier building or workshop it lacks, else another copy of the cheapest, else nothing.
        /// </summary>
        public static int BotNextBuilding(MatchState s, GameDefs d, int player, Func<int, bool> hasSite)
        {
            var r = d.houseRules.stream;
            int place = StreamPlaces.BotNext(s, d, player, hasSite); // the Station, once
            if (place >= 0) return place;
            int posts = 0, towers = 0;
            foreach (var b in s.Buildings)
                if (b.Owner == player)
                {
                    if (Trains(d, b.Def)) posts++;
                    else if (d.buildings[b.Def].towerDamage > 0 && d.buildings[b.Def].laneTier == 0) towers++;
                }
            int tower = DefIndex.Building(d, "watchtower");
            bool rich = s.Players[player].Gold > 1500000 && s.Players[player].Wood > 1000000;
            if (tower >= 0 && hasSite(tower) && (towers < posts / 2 || rich) && towers < FortSystem.TowerCap(s, d)) return tower;
            int best = -1, bestCost = int.MaxValue;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int def = 0; def < d.buildings.Count; def++)
                {
                    if (!Counted(d, def) || !hasSite(def) || !Offered(s, d, def, player) || AtCap(s, d, player, def) || BuildBoard.HallTierFor(s, d, player, def) > TownTech.HallTier(s, player)) continue;
                    if (pass == 0 && Copies(s, player, def) > 0) continue; // first the kinds it lacks
                    FactionSystem.BuildingCost(s, d, player, def, out int wood, out int gold, out int stone);
                    if (wood + gold + stone < bestCost) { best = def; bestCost = wood + gold + stone; }
                }
                if (best >= 0) return best;
            }
            return -1;
        }

        /// <summary>How many living soldiers the building keeps going.</summary>
        public static int Room(GameDefs d, Building b) { var r = d.houseRules.stream; return Math.Max(1, r.perBuilding * r.everyTicks / Every(d, r, b)); }

        /// <summary>The bot, now and then: everything onto the trail where the enemy has the fewest buildings left standing.</summary>
        internal static void Bot(MatchState s, GameDefs d, int player, List<Command> output)
        {
            if (!On(s)) return;
            BuildBoard.Bot(s, d, player, output); // the build board: a build at once, the rest as it opens
            StreamRaces.Bot(s, d, player, output);
            StreamLastStand.Bot(s, d, player, output);
            StreamSpoils.Bot(s, d, player, output);
            StreamUpgrades.Bot(s, d, player, output);
            StreamSquadPath.Bot(s, d, player, output);
            // One main trail gets every other building: where the most enemy towers are down, else one that changes every
            // three minutes and is not the other town's.
            {
                int lanes = Lanes.Count(s.Map), main = (s.Tick / 1800 + player) % lanes, n = 0;
                for (int lane = 0; lane < lanes; lane++) if (FallenTowers(s, d, player, lane) > FallenTowers(s, d, player, main)) main = lane;
                int pushed = Pushed(s, d, player); // a trail where the enemy pushes against its own tower comes first
                if (pushed >= 0) main = pushed;
                foreach (var post in s.HouseRules.Posts)
                {
                    var b = TownTech.Find(s, post.Building);
                    if (b == null || b.Owner != player) continue;
                    int want = n % 4 == 3 ? lanes : Lanes.Nth(s, player, n % 2 == 0 ? main : (main + 1 + n / 2) % lanes); // every fourth one splits
                    n++;
                    if (want == BattleTwists.HeroTrail(s)) want = lanes;
                    if (post.Lane == want) continue;
                    output.Add(new SetBuildingLane { Player = player, BuildingId = b.Id, Lane = want });
                }
            }
            // Spare gold and wood become stronger soldiers.
            foreach (var post in s.HouseRules.Posts)
                {
                    var b = TownTech.Find(s, post.Building);
                    if (b == null || b.Owner != player || TownTech.CheckLevel(s, d, player, b.Id) != TechResult.Ok) continue;
                    output.Add(new BuyLevel { Player = player, BuildingId = b.Id });
                    break;
                }
            BotLevelTown(s, d, player, output);
            if (s.Tick < d.houseRules.stream.botAllFromTick || s.HouseRules.AllWait[player] > 0) return;
            int best = WeakTrail(s, d, player);
            if (best >= 0) output.Add(new SendAll { Player = player, Lane = best });
        }

        // A rich town also raises the rest: first what brings goods in, then the shops and mills, last its houses. Before
        // this a bot whose soldier buildings were all at the top sat on its gold for the rest of the match.
        static void BotLevelTown(MatchState s, GameDefs d, int player, List<Command> output)
        {
            var p = s.Players[player];
            if (p.Gold < 1000000 || p.Wood < 800000) return;
            int house = DefIndex.Building(d, BotBuildOrders.House);
            for (int pass = 0; pass < 3; pass++)
                foreach (var b in s.Buildings)
                {
                    if (b.Owner != player || pass != (Gathers(d, b.Def) ? 0 : b.Def == house ? 2 : 1) || Trains(d, b.Def)) continue;
                    if (TownTech.CheckLevel(s, d, player, b.Id) != TechResult.Ok) continue;
                    output.Add(new BuyLevel { Player = player, BuildingId = b.Id });
                    return;
                }
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = s.HouseRules;
            StreamSpoils.Checksum(s, ref h);
            StreamLate.Checksum(s, ref h);
            StreamUpgrades.Checksum(s, ref h);
            StreamHeroes.Checksum(s, ref h);
            StreamItemEffects.Checksum(s, ref h);
            StreamPlaces.Checksum(s, ref h);
            StreamStats.Checksum(s, ref h);
            StreamSquadPath.Checksum(s, ref h);
            BuildBoard.Checksum(s, ref h);
            StreamRaces.Checksum(s, ref h);
            StreamNeighbours.Checksum(s, ref h);
            StreamDeep.Checksum(s, ref h);
            StreamLastStand.Checksum(s, ref h);
            foreach (int w in st.WallWait) h.Add(w);
            foreach (var b in s.Buildings) { h.Add(b.PaidWood); h.Add(b.PaidGold); h.Add(b.PaidStone); }
            h.Add(st.Posts.Count);
            foreach (var p in st.Posts) { h.Add(p.Building); h.Add(p.Lane); h.Add(p.Wait); h.Add(p.Turn); }
            for (int p = 0; p < st.AllLane.Length; p++) { h.Add(st.AllLane[p]); h.Add(st.AllTicks[p]); h.Add(st.AllWait[p]); h.Add(st.FreeBuilding[p]); h.Add(st.FreeCamp[p]); }
        }
    }
}
