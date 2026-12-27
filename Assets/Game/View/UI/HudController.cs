using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Drives the match HUD (Hud.uxml): the resource and population bar with each stock's net change per minute and
    /// how many people the farms feed, the food warning, the selected building's info card, and the labels anchored to
    /// the world (the placement's synergy preview and refusal reason, and the builder's queue numbers). The card's
    /// workers row, the pips over short-staffed buildings and the free-workers readout are <see cref="WorkersPanel"/>,
    /// <see cref="ShortStaffMarkers"/> and <see cref="FreeWorkersReadout"/>; a marketplace's trades are <see cref="MarketPanel"/>;
    /// the minimap is <see cref="View.Minimap"/>; the build bar is <see cref="View.BuildBar"/>; the rates under the
    /// stocks are <see cref="ResourceRates"/>.
    /// It only reads the match; building goes through <see cref="PlacementController"/>.
    /// Strings are rebuilt only when what they show changes; labels are pooled.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(UIDocument))]
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class HudController : MonoBehaviour
    {
        const int InfoRefreshTicks = 5;

        [Tooltip("The placement controller the build menu starts placements on.")]
        public PlacementController Placement;

        /// <summary>The HUD's root element, for scripts and tests.</summary>
        public VisualElement Root { get; private set; }

        MatchRunner runner;
        BuildingViews buildingViews;
        UIDocument document;
        Camera cam;

        Label foodValue, woodValue, goldValue, stoneValue, foodRate, woodRate, goldRate, stoneRate, populationValue, feedsValue, enlistedValue, starving;
        VisualElement infoCard, worldLabels, buildBar;
        Label infoStyle; // the play style a pick of the build board gave or changed the selected building with
        int infoStyleOwner, infoStyleDef;
        Label infoName, infoStatus, infoHp, infoWorkers, infoOutputKey, infoOutput, infoPower, infoModifiers, infoOutputDetail;
        VisualElement infoWorkersRow;

        BuildBar buildMenu;

        /// <summary>The build bar with its category tabs.</summary>
        public BuildBar BuildBar { get { return buildMenu; } }

        VisualElement stoneStat;
        readonly int[] shownValue = new int[4];
        ResourceRates rates;

        /// <summary>The per-minute rates under the stocks.</summary>
        public ResourceRates Rates { get { return rates; } }
        int shownWorkers = -1, shownPopulation = -1, shownCap = -1, shownEnlisted = -1;
        int shownFeeds = -2, feedsTick = -1;
        bool shownFeedsBad;

        // Info card.
        int shownSelection = -1, infoTick;
        WorkersPanel workersPanel;
        ShortStaffMarkers staffMarkers;
        FreeWorkersReadout freeReadout;
        MarketPanel marketPanel;
        Minimap minimap;

        // The parts the work streams own, built in one place (CreateParts) and refreshed with the HUD.
        IHudPart[] parts = new IHudPart[0];

        readonly HudState state = new HudState();

        /// <summary>The HUD's modes (builder collapsed, Hero Shop, scoreboard, what the selection slot shows).</summary>
        public HudState State { get { return state; } }

        /// <summary>The minimap (bottom left in HUD v2).</summary>
        public Minimap Minimap { get { return minimap; } }

        // World labels.
        readonly List<Label> synergyLabels = new List<Label>();
        readonly List<int> synergyAnchor = new List<int>();   // building id, 0 for the ghost
        readonly List<int> synergyStack = new List<int>();    // 0 nearest the anchor, then upwards
        readonly List<Label> queueLabels = new List<Label>();
        Label reasonLabel;
        int shownPlacementVersion = -1, shownQueueCount = -1;

        void Awake()
        {
            document = GetComponent<UIDocument>();
            runner = FindAnyObjectByType<MatchRunner>();
            if (runner != null) buildingViews = runner.GetComponent<BuildingViews>();
            if (Placement == null) Placement = FindAnyObjectByType<PlacementController>();
        }

        void OnEnable()
        {
            if (runner != null) runner.MatchStarted += OnMatchStarted;
            Bind();
        }

        void OnDisable()
        {
            if (runner != null) runner.MatchStarted -= OnMatchStarted;
            Root = null;
        }

        void Start()
        {
            if (Root == null) Bind();
        }

        void OnDestroy()
        {
            if (minimap != null) minimap.Dispose();
        }

        void OnMatchStarted()
        {
            Bind();
        }

        // Queries the document and builds the parts that depend on the defs. Safe to call again (after a restart or
        // when the document rebuilt its tree).
        void Bind()
        {
            var root = document != null ? document.rootVisualElement : null;
            if (root == null || runner == null || runner.Match == null) return;
            Root = root;

            foodValue = root.Q<Label>("food-value"); foodRate = root.Q<Label>("food-rate");
            woodValue = root.Q<Label>("wood-value"); woodRate = root.Q<Label>("wood-rate");
            goldValue = root.Q<Label>("gold-value"); goldRate = root.Q<Label>("gold-rate");
            stoneStat = root.Q("stone-stat"); stoneValue = root.Q<Label>("stone-value"); stoneRate = root.Q<Label>("stone-rate");
            populationValue = root.Q<Label>("population-value");
            feedsValue = root.Q<Label>("feeds-value");
            enlistedValue = root.Q<Label>("enlisted-value");
            starving = root.Q<Label>("starving");
            infoOutputDetail = root.Q<Label>("info-output-detail");
            infoWorkersRow = root.Q("info-workers-row");
            infoCard = root.Q("info-card");
            infoName = root.Q<Label>("info-name"); infoStatus = root.Q<Label>("info-status");
            infoStyle = infoStatus.parent.Q<Label>("info-style");
            if (infoStyle == null)
            {
                infoStyle = StyleTag.Make(null, "info-card__style");
                infoStyle.name = "info-style";
                infoStyle.pickingMode = PickingMode.Position;
                infoStatus.parent.Insert(infoStatus.parent.IndexOf(infoStatus), infoStyle);
                HoverCard.Attach(infoStyle, () => runner.Match != null ? StyleTag.Why(runner.Match.State, runner.Match.Defs, infoStyleOwner, infoStyleDef) : null);
            }
            infoHp = root.Q<Label>("info-hp"); infoWorkers = root.Q<Label>("info-workers");
            infoOutputKey = root.Q<Label>("info-output-key"); infoOutput = root.Q<Label>("info-output");
            infoPower = root.Q<Label>("info-power"); infoModifiers = root.Q<Label>("info-modifiers");
            worldLabels = root.Q("world-labels");
            buildBar = root.Q("build-bar");

            buildMenu = new BuildBar(buildBar, runner.Match.Defs, Placement, runner.Match.State);
            worldLabels.Clear();
            synergyLabels.Clear(); synergyAnchor.Clear(); synergyStack.Clear(); queueLabels.Clear();
            if (reasonLabel != null) reasonLabel.RemoveFromHierarchy();
            reasonLabel = NewWorldLabel("reason");
            reasonLabel.name = "placement-reason";
            worldLabels.parent.Insert(worldLabels.parent.IndexOf(root.Q("build-dock")) + 1, reasonLabel); // under the bottom bar nobody can read it
            workersPanel = new WorkersPanel(root.Q("info-workers-panel"), runner, Placement);
            staffMarkers = new ShortStaffMarkers(worldLabels, buildingViews);
            marketPanel = new MarketPanel(root.Q("info-market"), runner, Placement);
            freeReadout = new FreeWorkersReadout(root.Q<Label>("free-value"), root.Q<Label>("free-note"));
            if (minimap != null) minimap.Dispose();
            minimap = new Minimap(root.Q("minimap"), runner);

            state.Bind(root);
            WatchWidth(root.Q("hud"));
            HoverCard.Bind(root); // hero-first round: the one hover card, before the parts attach theirs
            if (parts.Length == 0) parts = CreateParts(); // created once; Build runs again on the same instances
            for (int i = 0; i < parts.Length; i++) parts[i].Build(root, runner);
            HudSkin.Apply(root); // HUD theme round: the frames' trim and the Low preset's stillness, after the parts

            rates = new ResourceRates(foodRate, woodRate, goldRate, stoneRate);
            for (int i = 0; i < 4; i++) shownValue[i] = int.MinValue;
            shownWorkers = shownPopulation = shownCap = shownEnlisted = -1;
            shownFeeds = -2; feedsTick = -1; shownFeedsBad = false;
            shownSelection = -1;
            shownPlacementVersion = -1;
            shownQueueCount = -1;
        }

        /// <summary>The panel width (reference pixels) from which the HUD counts as ultrawide: its centre parts
        /// (resource strip, build bar, banner, boards, warning lines) then keep their 16:9 width (936) around the
        /// screen's centre instead of stretching between the side columns. 936 centred clears the right column
        /// (400) from 1736 on; a 16:9 or narrower screen is always 1600 wide.</summary>
        public const float WideFrom = 1760f;
        public const string WideClass = "hud--wide";

        VisualElement watched;

        // Once per size change (never per frame): the class HudLayout.uss hangs its ultrawide boxes on.
        void WatchWidth(VisualElement hud)
        {
            if (hud == null || hud == watched) return;
            if (watched != null) watched.UnregisterCallback<GeometryChangedEvent>(OnHudResized);
            watched = hud;
            hud.RegisterCallback<GeometryChangedEvent>(OnHudResized);
            float w = hud.layout.width;
            if (!float.IsNaN(w) && w > 0f) hud.EnableInClassList(WideClass, w >= WideFrom);
        }

        void OnHudResized(GeometryChangedEvent e)
        {
            if (watched != null && e.target == watched) watched.EnableInClassList(WideClass, e.newRect.width >= WideFrom);
        }

        // The one place the streams add their HUD parts, each on its own line.
        IHudPart[] CreateParts()
        {
            return new IHudPart[]
            {
                // HUD v2: the match diff first (the feed and banner listen to it), the score header before the clock
                new MatchEvents(), new ScoreHeader(), new EventFeed(), new Announcer(), new Scoreboard(),
                new CompReadout(), new EnemyRoster(), new TeamCalls(),
                // end HUD v2
                // stream A (map and lanes) adds its parts here
                new EndingClock(),
                // end stream A
                // stream B (hero team) adds its parts here
                new RosterStrip(), new CompPanel(),
                // end stream B
                // stream C (town tech) adds its parts here
                new BuyPanel(), new LevelPips(), new StarBadges(),
                // end stream C
                new GatherHud(), // gathering round
                new GritBars(), new HeroStatBlock(), new StrongerMarks(), new SupportCard(), // support round (its team calls are the TeamCalls buttons)
                // Hero Shop
                new ShopPanel(),
                // end Hero Shop
                // Morale
                new ChatStrip(),
                // end Morale
                // Hero-first HUD
                new ResourceWarning(), new HeroPrompt(), new CompareStrip(), // loss-feedback round: the prompt
                // end hero-first HUD
                new StorageMarks(), new HelpChips(), // glue round: the storage limit on the bar, the helps' timers
                new TownPlanPanel(), // loop-town: the Town plan checklist
                new SupplyMoment(), // loop-shop round: the batch hand-out banner, flash and glow
                new PathPicker(), // hero paths round: the three-card pick
                new SiegeHud(), // the final battle: the five towns and the city's ward
                new GoalHud(), // a campaign battle's goal, always there
                new BattleNewsHud(), // what is new in a campaign battle, explained once before it starts
                new WeatherHud(), // weather round: the weather's line, in a match that has weather
                new RuckusHud(), // the core game: the Orcs' meter, and each people's one tip (before the next steps, so it gets its turn)
                new StreamHud(), // the core game: the next step, with a button
                new GuideHud(), // the tutorial: the deputy's tips in a guided core-game match
                new LessonHud(), new InfoMode(), // the tutorial's list of goals; the round i beside the small map
                new StreamControls(), new StreamBoard(), // the core game: one trail for all, a group's card, the town board
                new TestHud(), // the testing map: change its people, faction and map, and its debug log
                new BuildBoardHud(), // the core game: the build board and its glowing button (owner, 24 Dec)
                new DeepRacesHud(), // the core game: the Glacians' gallery, the Hag Covens' bargains
                new LastStandHud(), // and the powers of Death March
                new PriorityMarks(), // the core game: a star over the buildings marked Priority (owner, 24 Dec)
                new SoundSign(), // M, - and =: the sound is off, or the new volume
                new HouseRulesHud(), // house rules: their row, the marks and sacks in the world; hidden without any
                new FrontierHud(), // content wave: the Night Freight, the Wheel and the Bucket Brigade
                new PeoplesHud(), // peoples round: the Ruckus meter or the Supply Line's count and freight
                new GrovesGalleriesHud(), // peoples round, Elves and Glacians: the grove's income, the gallery's mouths, their abilities
                new LatticeHud(), // Ancient Elves: the Spires, what the Lattice pays, Recall and the Sweep
                new HandHud(), // the Sheriff's Hand: the four powers along the build bar's foot
                new BargainsHud(), new BargainsPicker(), // peoples round, Hag Covens: the book, its abilities, and the three cards
                new ResourceTicker(), // HUD theme round: income beside the stocks, +/- pops on a change
                new AdvancedStats(), // UI declutter round: last, as it moves other parts' elements into its board
                new Cine.CineAlertChips(), // cine: clickable Watch cards for big moments
                new Cine.CineNoonBanner(), // cine: High noon declared
                // Match screen redesign: the wells beside the build tabs, hero chat over their heads, every message in the
                // one list, and last the part that arranges what all the others built.
                new WellsBar(), new HeroSpeech(), new MatchNews(), new MatchScreen(),
                new CoreScreen(), // the core game: its screen in three places (owner, 23 Dec), after what it moves
                new DemolishTool(), // the core game: Demolish in the bottom bar
            };
        }

        // ---------------- Resources ----------------

        void UpdateResources(Match m)
        {
            var s = m.State;
            var p = s.Players[runner.HumanPlayer];
            rates.Update(m, runner.HumanPlayer);
            ShowValue(0, p.Food, foodValue);
            ShowValue(1, p.Wood, woodValue);
            ShowValue(2, p.Gold, goldValue);
            ShowValue(3, p.Stone, stoneValue);
            stoneStat.EnableInClassList("hidden", !StreamStone.On(s, m.Defs));

            int workers = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
                if (s.Buildings[i].Owner == runner.HumanPlayer) workers += s.Buildings[i].Workers;
            if (workers != shownWorkers || p.Population != shownPopulation || p.PopulationCap != shownCap)
            {
                populationValue.text = p.Population + " / " + p.PopulationCap; // who works, is enlisted or is free: the stock's hover
                if (Stream.On(s)) // no room for more people: as loud as a full stock
                {
                    bool full = p.Population >= p.PopulationCap;
                    populationValue.EnableInClassList("stat__value--crowded", full);
                }
                shownWorkers = workers; shownPopulation = p.Population; shownCap = p.PopulationCap;
            }
            if (p.Enlisted != shownEnlisted)
            {
                enlistedValue.text = p.Enlisted.ToString();
                shownEnlisted = p.Enlisted;
            }
            if (s.Tick != feedsTick)
            {
                feedsTick = s.Tick;
                ShowFeeds(m, p);
                freeReadout.Update(m, runner.HumanPlayer);
            }

            bool noFood = p.Food < 1000;
            starving.EnableInClassList("hidden", !noFood);
            if (noFood) starving.EnableInClassList("flash-on", (int)(ViewClock.Time * 2.5f) % 2 == 0);
        }

        // The people the town's food buildings feed as staffed now. Growth needs only food in stock, so the
        // town grows until the farms just feed it and the stock hovers at 0, too little to pay any wave; red marks
        // housing that allows more people than that. Hidden when people eat nothing.
        void ShowFeeds(Match m, PlayerState p)
        {
            long perPerson = (long)m.Defs.rules.foodPerPersonPerMinute * 1000;
            int feeds = perPerson > 0
                ? (int)(EconomySystem.OutputPerMinute(m.State, m.Defs, runner.HumanPlayer, "Food") / perPerson)
                : -1;
            bool bad = feeds >= 0 && p.PopulationCap > feeds;
            if (feeds == shownFeeds && bad == shownFeedsBad) return;
            feedsValue.EnableInClassList("hidden", feeds < 0);
            if (feeds >= 0) feedsValue.text = feeds.ToString();
            feedsValue.EnableInClassList("bad", bad);
            shownFeeds = feeds; shownFeedsBad = bad;
        }

        // The camp a helper works for, by name ("Homestead" for the Windmill).
        static string MillField(Match m, int def)
        {
            for (int i = 0; i < m.Defs.buildings.Count; i++)
                if (Gathering.IsCamp(m.Defs, i) && Mills.Fits(m.Defs, def, i)) return m.Defs.buildings[i].name;
            return "camp";
        }

        void ShowValue(int r, int milli, Label label)
        {
            int whole = milli / 1000;
            if (whole == shownValue[r]) return;
            label.text = whole.ToString();
            shownValue[r] = whole;
        }

        // ---------------- Info card ----------------

        void UpdateInfoCard(Match m)
        {
            int id = Placement != null ? Placement.SelectedBuildingId : 0;
            var s = m.State;
            if (id != shownSelection)
            {
                infoCard.EnableInClassList("hidden", id == 0);
                shownSelection = id;
                infoTick = int.MinValue;
            }
            Building b = null;
            if (id != 0)
                for (int i = 0; i < s.Buildings.Count; i++) if (s.Buildings[i].Id == id) { b = s.Buildings[i]; break; }
            workersPanel.Show(m, b);
            marketPanel.Show(m, b);
            infoWorkersRow.EnableInClassList("hidden", workersPanel.Visible);
            if (b == null || (s.Tick < infoTick + InfoRefreshTicks && s.Tick >= infoTick)) return;
            infoTick = s.Tick;
            FillInfoCard(s, m.Defs, BattleFalseTowers.Shown(s, m.Defs, b));
        }

        void FillInfoCard(MatchState s, GameDefs d, Building b)
        {
            var def = d.buildings[b.Def];
            if (FortSystem.IsTownWallSection(s, d, b)) { FillWallCard(s, d, b); return; }
            infoName.text = b.Owner == runner.HumanPlayer ? def.name : PeopleNames.Of(d, def.id, StreamRaces.Of(s, d, b.Owner)) ?? def.name;
            string owner = b.Owner == runner.HumanPlayer ? "Your town" : HudArt.Friend(b.Owner, runner.HumanPlayer) ? "Allied town" : "Enemy town";
            if (!b.Complete)
            {
                int pct = def.buildTicks > 0 ? b.BuildProgress * 100 / def.buildTicks : 100;
                infoStatus.text = owner + "  •  under construction, " + pct + "%";
            }
            else infoStatus.text = owner;
            if (b.Complete && def.laneTier > 0 && LaneShield.Shielded(s, d, b))
                infoStatus.text += "  •  shielded, takes " + (100 - LaneSystem.ShieldedDamagePercent(s, d)) + "% less damage";

            if (Stream.On(s)) infoStatus.text += CoreCard(d, def);
            infoStyleOwner = b.Owner; infoStyleDef = b.Def;
            BoardBuild styleFrom = null;
            string style = CampaignBattle.IsStranger(b.Owner, runner.HumanPlayer) ? null : StyleTag.Of(s, d, b.Owner, b.Def, true, out styleFrom);
            StyleTag.Set(infoStyle, style, styleFrom);

            infoHp.text = b.Hp + " / " + (b.Complete ? TownTech.MaxHp(s, d, b) : def.hp);
            infoWorkers.text = def.workers > 0 ? b.Workers + " / " + def.workers : "none needed";

            bool producer = !string.IsNullOrEmpty(def.produces) && def.outputPerMinute > 0;
            bool gathers = Gathering.Active(s, d) && Gathering.IsGatherBuilding(d, b.Def);
            infoOutputDetail.EnableInClassList("hidden", !producer && !gathers);
            if (producer)
            {
                infoOutputKey.text = "Output";
                long perMinute = EconomySystem.BuildingOutputPerMinute(s, d, b) / 1000;
                infoOutput.text = perMinute + " " + def.produces.ToLowerInvariant() + "/min";
                infoOutputDetail.text = OutputText.Explain(s, d, b);
            }
            else if (gathers)
            {
                var kind = Gathering.CampResource(d, b.Def);
                infoOutputKey.text = kind == Resource.None ? "Drop-off" : "Output";
                infoOutput.text = kind == Resource.None ? "for camps nearby" : Gathering.PerMinute(s, d, b) / 1000 + " " + kind.ToString().ToLowerInvariant() + "/min";
                infoOutputDetail.text = GatherHud.Text(s, d, b);
            }
            else if (def.powerRadius > 0)
            {
                infoOutputKey.text = "Burns";
                infoOutput.text = def.woodBurnPerMinute + " wood/min";
            }
            else if (def.housing > 0)
            {
                infoOutputKey.text = "Housing";
                infoOutput.text = TownTech.Housing(s, d, b) + " people";
            }
            else if (def.towerDamage > 0)
            {
                infoOutputKey.text = "Damage";
                int creep = TownTech.TowerDamage(s, d, b, CreepProbe), hero = TownTech.TowerDamage(s, d, b, HeroProbe);
                infoOutput.text = LaneSystem.DeathMarch(s, d) ? "none, chained up" : creep + " per shot" + (hero != creep ? ", vs heroes " + hero : "");
            }
            else if (def.id == MarketSystem.MarketId)
            {
                infoOutputKey.text = "Trades";
                infoOutput.text = MarketSystem.Live(s, d) ? "at the going price" : "one every " + (d.rules.marketCooldownTicks / 10) + " s";
            }
            else if (!string.IsNullOrEmpty(def.unlocksUnit))
            {
                infoOutputKey.text = "Trains";
                int u = DefIndex.Unit(d, def.unlocksUnit);
                infoOutput.text = u >= 0 ? Plural(d.units[u].name) : def.unlocksUnit;
            }
            else
            {
                infoOutputKey.text = "Output";
                infoOutput.text = "—";
            }

            infoOutput.parent.EnableInClassList("hidden", infoOutput.text == "—"); // nothing to say, no row
            infoPower.text = PowerText.Of(s, d, b);
            infoPower.EnableInClassList("powered", b.Powered);

            string mods = "";
            for (int k = 0; k < 4; k++)
            {
                var stat = (Stat)k;
                int pct = Modifiers.Percent(s, d, b, stat);
                if (pct == 0) continue;
                mods += (mods.Length > 0 ? "\n" : "") + SignedPercent(pct) + " " + StatName(stat) + " from placement";
            }
            if (Stream.On(s)) mods = NeighbourText.Now(s, d, b);
            infoModifiers.text = mods.Length > 0 ? mods : "No placement bonuses";
            infoModifiers.EnableInClassList("neighbours", Stream.On(s) && mods.Length > 0);
        }

        // The core game: a tower's armor and magic resist, and those of the soldier a building sends, under its name.
        static string CoreCard(GameDefs d, BuildingDef def)
        {
            var own = CoreStats.Building(d, def.id);
            string text = own != null ? "\n" + CoreStats.Resists(own) : "";
            int u = string.IsNullOrEmpty(def.unlocksUnit) ? -1 : DefIndex.Unit(d, def.unlocksUnit);
            if (u < 0) return text;
            var unit = d.units[u];
            var st = CoreStats.Soldier(d, unit.id);
            return text + "\n" + unit.name + "\n" + unit.hp + " health, " + unit.damage + (st != null ? " " + StreamStats.Kind(st.attack).ToString().ToLowerInvariant() + " damage\n" + CoreStats.Resists(st) : " damage");
        }

        /// <summary>"Deputies", "Riders".</summary>
        public static string Plural(string name) { return name.EndsWith("y") ? name.Substring(0, name.Length - 1) + "ies" : name + "s"; }

        // Wall-edge round: a click on any part of the Town Wall shows the whole wall: its level, one health for every
        // section, its gates and breaches.
        void FillWallCard(MatchState s, GameDefs d, Building b)
        {
            var f = FortSystem.Side(s, b.Owner);
            FortSystem.WallHealth(s, d, b.Owner, out long hp, out long full, out int breaches);
            int gates = 0;
            foreach (bool g in f.Gate) if (g) gates++;
            StyleTag.Set(infoStyle, null);
            infoName.text = "Town Wall: " + d.fort.wallLevels[Mathf.Clamp(f.Level, 1, d.fort.wallLevels.Count) - 1].name;
            string owner = b.Owner == runner.HumanPlayer ? "Your town" : HudArt.Friend(b.Owner, runner.HumanPlayer) ? "Allied town" : "Enemy town";
            string state = f.NextTier != 0 ? "moving out to the new edge, " + f.NextRaise + " of " + f.NextRing.Count + " sections up" // land round
                : f.Raise < f.Ring.Count ? "rising, " + f.Sections + " of " + f.Ring.Count + " sections up"
                : breaches > 0 ? breaches + (breaches == 1 ? " breach" : " breaches") : "whole";
            infoStatus.text = owner + "  •  " + state;
            infoHp.text = hp + " / " + full;
            infoWorkers.text = "none needed";
            infoOutputDetail.EnableInClassList("hidden", true);
            infoOutputKey.text = "Wall";
            infoOutput.text = f.Ring.Count + " sections along the town's edge, " + gates + " of them gates";
            infoPower.text = "Unpowered";
            infoPower.EnableInClassList("powered", false);
            infoModifiers.text = "One wall: upgrade and repair it here or at the town hall";
            infoModifiers.RemoveFromClassList("neighbours");
        }

        // ---------------- World labels ----------------

        void LateUpdate()
        {
            if (Root == null) Bind();
            if (Root == null) return;
            var m = runner.Match;
            if (m == null) return;
            if (cam == null) cam = Camera.main;
            long t0 = PerfProbe.Begin();

            long ts = PerfProbe.Begin();
            state.Update(runner, Placement);
            buildMenu.ReadHotkeys();
            PerfProbe.EndNamed("hud.state", ts); ts = PerfProbe.Begin();
            UpdateResources(m);
            PerfProbe.EndNamed("hud.resources", ts); ts = PerfProbe.Begin();
            buildMenu.Update(m.State.Players[runner.HumanPlayer], m.Defs);
            PerfProbe.EndNamed("hud.buildMenu", ts); ts = PerfProbe.Begin();
            UpdateInfoCard(m);
            PerfProbe.EndNamed("hud.infoCard", ts); ts = PerfProbe.Begin();
            if (cam != null && Root.panel != null)
            {
                UpdatePlacementLabels(m);
                UpdateQueueLabels(m);
                PerfProbe.EndNamed("hud.labels", ts); ts = PerfProbe.Begin();
                staffMarkers.Update(m, runner.HumanPlayer, cam, Root.panel);
                PerfProbe.EndNamed("hud.staffMarkers", ts);
            }
            long t1 = PerfProbe.Begin();
            minimap.Update(m, cam);
            PerfProbe.EndNamed("hud.minimap", t1);
            long t2 = PerfProbe.Begin();
            PerfProbe.End(PerfProbe.Section.Minimap, t1);
            for (int i = 0; i < parts.Length; i++) { long tp = PerfProbe.Begin(); parts[i].Refresh(); PerfProbe.EndNamed(parts[i], tp); }
            ts = PerfProbe.Begin();
            HoverCard.Refresh();
            PerfProbe.EndNamed("hud.hoverCard", ts);
            PerfProbe.End(PerfProbe.Section.HudParts, t2);
            PerfProbe.End(PerfProbe.Section.Hud, t0);
        }

        void UpdatePlacementLabels(Match m)
        {
            bool placing = Placement != null && Placement.Active && Placement.HasSpot;
            if (Placement != null && Placement.Version != shownPlacementVersion)
            {
                RebuildPlacementText(m);
                shownPlacementVersion = Placement.Version;
            }

            bool fine = placing && (Placement.JustPlaced || Placement.Result == PlacementResult.Ok);
            bool says = placing && (!fine || Placement.JustPlaced || !string.IsNullOrEmpty(Placement.Note));
            reasonLabel.EnableInClassList("note", fine);
            reasonLabel.EnableInClassList("hidden", !says);
            if (!placing)
            {
                for (int i = 0; i < synergyLabels.Count; i++) synergyLabels[i].EnableInClassList("hidden", true);
                return;
            }

            if (says)
            {
                var p = Placement.Pointer;
                var at = RuntimePanelUtils.ScreenToPanel(Root.panel, new Vector2(p.x, Screen.height - p.y));
                // In full: its middle keeps half its width from the screen's sides, and some for the jump of a refused click.
                float half = reasonLabel.layout.width * 0.6f;
                reasonLabel.style.left = Mathf.Clamp(at.x, half, worldLabels.layout.width - half);
                reasonLabel.style.top = at.y + 28f;
                reasonLabel.EnableInClassList("refused", Time.unscaledTime - Placement.RefusedAt < 0.3f);
            }

            var views = buildingViews;
            for (int i = 0; i < synergyLabels.Count; i++)
            {
                var label = synergyLabels[i];
                if (label.ClassListContains("unused")) continue;
                Vector3 world;
                int id = synergyAnchor[i];
                if (id == 0) world = Placement.GhostTop;
                else if (views != null && views.TryGet(id, out var v) && v != null)
                    world = v.transform.position + Vector3.up * (v.Parts.Height * v.Parts.Body.localScale.y + 0.5f);
                else { label.EnableInClassList("hidden", true); continue; }
                if (!Place(label, world, synergyStack[i] * -30f - (id == 0 ? 0f : 28f))) continue; // above the badge for missing workers
                label.EnableInClassList("hidden", false);
            }
        }

        void RebuildPlacementText(Match m)
        {
            for (int i = 0; i < synergyLabels.Count; i++) { synergyLabels[i].AddToClassList("unused"); synergyLabels[i].AddToClassList("hidden"); }
            if (Placement == null || !Placement.Active) return;
            if (Placement.JustPlaced) { reasonLabel.text = "Placed. Shift and click for another, right-click when done"; return; }
            if (Placement.Result != PlacementResult.Ok) reasonLabel.text = ReasonText(m, Placement.Result, Placement.Def);
            else reasonLabel.text = Placement.Note; // town-wall round D: "Camp 2 of 3"

            var preview = Placement.Preview;
            int used = 0;
            for (int i = 0; i < preview.Count; i++)
            {
                var e = preview[i];
                if (e.Percent == 0) continue;
                ShowSynergy(used++, e.BuildingId, SignedPercent(e.Percent) + " " + StatName(e.Stat), e.Percent > 0);
            }
            if (Placement.Result != PlacementResult.Ok) return;
            foreach (var l in Placement.Links) ShowSynergy(used++, l.A != 0 ? l.A : l.B, StreamNeighbours.Pairs(m.Defs)[l.Pair].name, true); // over each friend, the pair's name
        }

        void ShowSynergy(int index, int building, string words, bool good)
        {
            // Stack entries that share a building upwards, in order.
            int stack = 0;
            for (int j = 0; j < index; j++) if (synergyAnchor[j] == building) stack++;
            var label = SynergyLabel(index);
            synergyAnchor[index] = building;
            synergyStack[index] = stack;
            label.text = words;
            label.RemoveFromClassList("unused");
            label.EnableInClassList("positive", good);
            label.EnableInClassList("negative", !good);
            label.EnableInClassList("own", building == 0);
        }

        Label SynergyLabel(int index)
        {
            while (synergyLabels.Count <= index)
            {
                var l = NewWorldLabel("synergy");
                l.AddToClassList("unused");
                synergyLabels.Add(l);
                synergyAnchor.Add(0);
                synergyStack.Add(0);
            }
            return synergyLabels[index];
        }

        void UpdateQueueLabels(Match m)
        {
            var queue = m.State.Builders[runner.HumanPlayer].Queue;
            if (queue.Count != shownQueueCount)
            {
                while (queueLabels.Count < queue.Count) queueLabels.Add(NewWorldLabel("queue-number"));
                for (int i = 0; i < queueLabels.Count; i++)
                {
                    queueLabels[i].EnableInClassList("hidden", i >= queue.Count);
                    if (i < queue.Count) queueLabels[i].text = (i + 1).ToString();
                }
                shownQueueCount = queue.Count;
            }
            for (int i = 0; i < queue.Count; i++)
            {
                var o = queue[i];
                var def = m.Defs.buildings[o.Def];
                var world = WorldSpace.FootprintCenter(o.Origin, def.width, def.height) + Vector3.up * 0.15f;
                queueLabels[i].EnableInClassList("hidden", !Place(queueLabels[i], world, 0f));
            }
        }

        // Positions an absolutely placed label at a world point (offset in panel pixels). False when behind the camera.
        bool Place(VisualElement label, Vector3 world, float offsetY)
        {
            if (Vector3.Dot(world - cam.transform.position, cam.transform.forward) <= 0f) return false;
            var at = RuntimePanelUtils.CameraTransformWorldToPanel(Root.panel, world, cam);
            label.style.left = at.x;
            label.style.top = at.y + offsetY;
            return true;
        }

        Label NewWorldLabel(string kind)
        {
            var l = new Label { pickingMode = PickingMode.Ignore };
            l.AddToClassList("world-label");
            l.AddToClassList(kind);
            l.AddToClassList("hidden");
            worldLabels.Add(l);
            return l;
        }

        // ---------------- Text ----------------

        // The first building of the town's or anybody's that the ghost would stand on.
        string StandsThere(Match m, BuildingDef bd)
        {
            Building there = null;
            OnTiles(bd, t => { int id = m.State.Occupancy.BuildingAt(t); there = id != 0 ? m.State.Buildings.Find(b => b.Id == id) : null; return there != null; });
            return there == null ? "Something already stands here" : "Too close to the " + m.Defs.buildings[there.Def].name;
        }

        bool OnTiles(BuildingDef bd, System.Func<TilePos, bool> test)
        {
            for (int y = 0; y < bd.height; y++)
                for (int x = 0; x < bd.width; x++)
                    if (test(new TilePos(Placement.Origin.X + x, Placement.Origin.Y + y))) return true;
            return false;
        }

        string ReasonText(Match m, PlacementResult r, int def)
        {
            var bd = m.Defs.buildings[def];
            switch (r)
            {
                case PlacementResult.OutOfMap: return "Off the edge of the map";
                case PlacementResult.OutOfZone: return "Outside your town: stay inside the line";
                case PlacementResult.Occupied: return StandsThere(m, bd);
                case PlacementResult.WrongTerrain:
                    if (bd.requiresTerrain == "Fertile") return "Needs fertile ground";
                    if (bd.requiresTerrain == "GoldVein") return "Needs a gold vein";
                    return OnTiles(bd, t => Land.WoodAt(m.State, t.X, t.Y) > 0) ? "Trees are in the way" : "Nothing can stand on this ground";
                case PlacementResult.CannotAfford:
                    var p = m.State.Players[runner.HumanPlayer];
                    FactionSystem.BuildingCost(m.State, m.Defs, runner.HumanPlayer, def, out int needWood, out int needGold, out int needStone);
                    return "Not enough: " + GameCards.Lacks(p, needWood, needGold, needStone, " ") + " to go";
                case PlacementResult.BlocksTownHall: return "Would wall in your town hall";
                case PlacementResult.Unreachable: return "Your builder couldn't reach it";
                case PlacementResult.NeedsTier: return "Needs " + TownTech.TierName(m.Defs, BuildBoard.HallTierFor(m.State, m.Defs, runner.HumanPlayer, def));
                // Gathering round
                case PlacementResult.NeedsPoint:
                    var kind = Gathering.CampResource(m.Defs, def);
                    return kind == Resource.Food ? "A " + bd.name + " goes on a field: the green ground" : kind == Resource.Gold ? "A " + bd.name + " goes on a gold vein: the green ground" : kind == Resource.Stone ? "A " + bd.name + " goes on a big grey rock: one stands in your town, more out in the country" : "Build it inside one of the rings";
                case PlacementResult.PointTaken: return "That point is already claimed";
                case PlacementResult.EnemyBase: return "Inside the enemy's base";
                case PlacementResult.ReplacedByCamps: return "Here you gather from camps on resource points";
                case PlacementResult.UnitInTheWay: return "Someone is standing there";
                // peoples round: the Scrap-Sling
                case PlacementResult.SlingCooldown: return "The sling is not ready: " + HudArt.Clock(HudArt.Seconds(RuckusSystem.SlingWait(m.State, runner.HumanPlayer)));
                case PlacementResult.NeedsCamp: return "Throw it within " + m.Defs.peoples.ruckus.sling.campReach + " tiles of a camp";
                case PlacementResult.OutOfSight: return "None of your fighters can see that spot";
                case PlacementResult.LedgerCap: return "One " + m.Defs.bargains.ledger.name + " per town"; // Hag Covens
                // town-wall round
                case PlacementResult.NeedsTrail: return "By a trail, on your own side of the map"; // Elves: a Grove
                case PlacementResult.OnTrail: return "Too close to the trail: leave it free";
                case PlacementResult.KindCap: return StreamElves.IsGrove(m.Defs, def) ? "You have all " + StreamElves.Most(m.State, m.Defs, runner.HumanPlayer) + " Groves" : StreamPlaces.AtCap(m.State, m.Defs, runner.HumanPlayer, def) ? "A town has only one" : "You have " + m.Defs.houseRules.stream.kindCap + " of these already: build another kind";
                case PlacementResult.TowerCap: return "Tower limit reached (" + FortSystem.TowerCap(m.State, m.Defs) + "): upgrade a tower instead";
                case PlacementResult.OutpostCap: return "Outpost limit reached (" + Outworks.Cap(m.State, m.Defs, runner.HumanPlayer) + "): raise the town hall for more";
                case PlacementResult.OutpostInTown: return "Outposts go out by the resource points";
                case PlacementResult.PointFull: return "This place is full (" + m.Defs.gather.homeCampCap + " of " + m.Defs.gather.homeCampCap + ")";
                case PlacementResult.NeedsField: return "Put the " + bd.name + " wall to wall with your " + MillField(m, def);
                case PlacementResult.FieldHasMill: return "That " + MillField(m, def) + " already has its " + bd.name;
                case PlacementResult.RockKept: return "The rock is kept for your Quarry";
                case PlacementResult.HouseCap: return "One Meeting House per town: raise its level for more boons";
                case PlacementResult.Retired: return "Here this is a boon of the Meeting House";
                case PlacementResult.OnWallLine: return "On the Town Wall's line: build inside or outside it";
                case PlacementResult.TownWallOnly: return "Here the Town Wall is bought and upgraded as one piece (Defence tab)";
                // content wave
                case PlacementResult.NeedsRail: return "Build it within " + m.Defs.frontier.freight.switchHouse.railReach + " tiles of the rails";
                case PlacementResult.NeedsLaneTower: return "Build it by one of your trail towers";
                case PlacementResult.PostCap: return "No more of these: the town has its fill";
                case PlacementResult.StreetFull: return "No place for another hero stop: a bigger Town Hall gives one more";
                case PlacementResult.NeedsOutpost: return "Build it within " + m.Defs.land.outworks.reachTiles + " tiles of one of your Outposts"; // land round
                case PlacementResult.OutpostFull: return "This Outpost has no place left (" + m.Defs.land.outworks.places + " of " + m.Defs.land.outworks.places + ")";
                case PlacementResult.NeedsTrees: return "Too far from the trees: put it beside them";
                case PlacementResult.TowerPostsFull: return "This tower has no room for another post";
                default: return "Can't build that";
            }
        }

        // Stand-in targets for the info card's tower damage line.
        static readonly Unit CreepProbe = new Unit(), HeroProbe = new Unit { IsHero = true };

        static string SignedPercent(int pct)
        {
            return pct > 0 ? "+" + pct + "%" : "−" + (-pct) + "%";
        }

        static string StatName(Stat s)
        {
            switch (s)
            {
                case Stat.Output: return "output";
                case Stat.Growth: return "growth";
                case Stat.UnitDamage: return "unit damage";
                default: return "tower damage";
            }
        }
    }
}
