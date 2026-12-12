using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Drives the match HUD (Hud.uxml): the resource and population bar with each stock's net change per minute and
    /// how many people the farms feed, the food warning, the build menu with its hotkeys, the selected building's info card, and the labels anchored to
    /// the world (the placement's synergy preview and refusal reason, and the builder's queue numbers). The card's
    /// workers row, the pips over short-staffed buildings and the free-workers readout are <see cref="WorkersPanel"/>,
    /// <see cref="ShortStaffMarkers"/> and <see cref="FreeWorkersReadout"/>; a marketplace's trades are <see cref="MarketPanel"/>;
    /// the minimap is <see cref="View.Minimap"/>.
    /// It only reads the match; building goes through <see cref="PlacementController"/>.
    /// Strings are rebuilt only when what they show changes; labels are pooled.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(UIDocument))]
    public sealed class HudController : MonoBehaviour
    {
        const int SampleEveryTicks = 10;
        const int RateWindow = 10;
        const int InfoRefreshTicks = 5;
        // Build buttons are at least this wide (panel pixels); with 9 px a letter of the longest name word, fourteen
        // buttons take 1558 of the bar's 1563 at the 1600-wide reference panel (1280 x 720 included).
        const float MinButtonWidth = 90f;

        [Tooltip("The placement controller the build menu starts placements on.")]
        public PlacementController Placement;

        /// <summary>The HUD's root element, for scripts and tests.</summary>
        public VisualElement Root { get; private set; }

        MatchRunner runner;
        BuildingViews buildingViews;
        UIDocument document;
        Camera cam;

        Label foodValue, woodValue, goldValue, foodRate, woodRate, goldRate, populationValue, feedsValue, enlistedValue, starving;
        VisualElement infoCard, worldLabels, buildBar;
        Label infoName, infoStatus, infoHp, infoWorkers, infoOutputKey, infoOutput, infoPower, infoModifiers, infoOutputDetail;
        VisualElement infoWorkersRow;

        // Build menu: one button per building def except the town hall.
        readonly List<Button> buttons = new List<Button>();
        readonly List<int> buttonDefs = new List<int>();
        readonly List<Label> woodCosts = new List<Label>(), goldCosts = new List<Label>();
        int shownPlacingDef = -2;

        // Resource samples every SampleEveryTicks ticks, for the net change per minute of each stock over the last
        // RateWindow samples (10 s of play): a purchase shows as a dip for those 10 s and then drops out.
        readonly int[] sampleTick = new int[RateWindow + 1];
        readonly long[,] samples = new long[3, RateWindow + 1];
        int sampleCount, sampleHead, nextSampleTick;
        readonly int[] shownValue = new int[3], shownRate = new int[3];
        readonly bool[] shownRateVisible = new bool[3];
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

        /// <summary>The minimap in the top-left corner.</summary>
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
            populationValue = root.Q<Label>("population-value");
            feedsValue = root.Q<Label>("feeds-value");
            enlistedValue = root.Q<Label>("enlisted-value");
            starving = root.Q<Label>("starving");
            infoOutputDetail = root.Q<Label>("info-output-detail");
            infoWorkersRow = root.Q("info-workers-row");
            infoCard = root.Q("info-card");
            infoName = root.Q<Label>("info-name"); infoStatus = root.Q<Label>("info-status");
            infoHp = root.Q<Label>("info-hp"); infoWorkers = root.Q<Label>("info-workers");
            infoOutputKey = root.Q<Label>("info-output-key"); infoOutput = root.Q<Label>("info-output");
            infoPower = root.Q<Label>("info-power"); infoModifiers = root.Q<Label>("info-modifiers");
            worldLabels = root.Q("world-labels");
            buildBar = root.Q("build-bar");

            BuildMenu(runner.Match.Defs);
            worldLabels.Clear();
            synergyLabels.Clear(); synergyAnchor.Clear(); synergyStack.Clear(); queueLabels.Clear();
            reasonLabel = NewWorldLabel("reason");
            workersPanel = new WorkersPanel(root.Q("info-workers-panel"), runner, Placement);
            staffMarkers = new ShortStaffMarkers(worldLabels, buildingViews);
            marketPanel = new MarketPanel(root.Q("info-market"), runner, Placement);
            freeReadout = new FreeWorkersReadout(root.Q<Label>("free-value"), root.Q<Label>("free-note"));
            if (minimap != null) minimap.Dispose();
            minimap = new Minimap(root.Q("minimap"), runner);

            ResetSamples();
            for (int i = 0; i < 3; i++) { shownValue[i] = int.MinValue; shownRate[i] = int.MinValue; shownRateVisible[i] = true; }
            shownWorkers = shownPopulation = shownCap = shownEnlisted = -1;
            shownFeeds = -2; feedsTick = -1; shownFeedsBad = false;
            shownSelection = -1;
            shownPlacementVersion = -1;
            shownQueueCount = -1;
            shownPlacingDef = -2;
        }

        // ---------------- Build menu ----------------

        void BuildMenu(GameDefs d)
        {
            buildBar.Clear();
            buttons.Clear(); buttonDefs.Clear(); woodCosts.Clear(); goldCosts.Clear();
            for (int i = 0; i < d.buildings.Count; i++)
            {
                var bd = d.buildings[i];
                if (bd.id == Sim.Placement.TownHallId) continue;
                int defIndex = i;
                var button = new Button(() => OnBuildClicked(defIndex)) { name = "build-" + bd.id, focusable = false };
                button.ClearClassList();
                button.AddToClassList("build-button");

                // The building's colour runs down the button's left edge. Each button starts wide enough for the longest
                // word of its name (a two-word name wraps onto a second line), and at least MinButtonWidth so its
                // description wraps onto no more than two lines; then all share the bar's spare width.
                button.style.borderLeftColor = IconColor(bd.id);
                button.style.flexBasis = Mathf.Max(MinButtonWidth, LongestWord(bd.name) * 9f + 40f);
                button.style.flexGrow = 1f;

                var key = new Label(HotkeyName(buttons.Count));
                key.AddToClassList("build-button__key");
                var title = new Label(bd.name);
                title.AddToClassList("build-button__name");

                var cost = new VisualElement();
                cost.AddToClassList("build-button__cost");
                var wood = CostLabel(cost, bd.costWood, "cost--wood");
                var gold = CostLabel(bd.costGold > 0 ? cost : null, bd.costGold, "cost--gold");

                var desc = new Label(Description(bd.id));
                desc.AddToClassList("build-button__desc");

                button.Add(title); button.Add(cost); button.Add(desc); button.Add(key);
                buildBar.Add(button);
                buttons.Add(button); buttonDefs.Add(i); woodCosts.Add(wood); goldCosts.Add(gold);
            }
        }

        static int LongestWord(string text)
        {
            int longest = 0, run = 0;
            foreach (char c in text)
            {
                run = c == ' ' ? 0 : run + 1;
                if (run > longest) longest = run;
            }
            return longest;
        }

        // A coin of the resource's colour and the amount; added to row unless row is null.
        static Label CostLabel(VisualElement row, int amount, string kind)
        {
            var item = new VisualElement();
            item.AddToClassList("cost");
            item.AddToClassList(kind);
            var coin = new VisualElement();
            coin.AddToClassList("cost__coin");
            var label = new Label(amount.ToString());
            label.AddToClassList("cost__amount");
            item.Add(coin); item.Add(label);
            if (row != null) row.Add(item);
            return label;
        }

        void OnBuildClicked(int defIndex)
        {
            if (Placement == null || Placement.InputBlocked) return;
            if (Placement.Active && Placement.Def == defIndex) Placement.Cancel();
            else Placement.Begin(defIndex);
        }

        // 1-9 and 0 for the first ten buildings, then Z, X, C, V (W, A, S, D pan the camera).
        static string HotkeyName(int slot)
        {
            switch (slot)
            {
                case 9: return "0";
                case 10: return "Z";
                case 11: return "X";
                case 12: return "C";
                case 13: return "V";
                default: return slot < 9 ? ((char)('1' + slot)).ToString() : "";
            }
        }

        static Key HotkeyKey(int slot)
        {
            switch (slot)
            {
                case 9: return Key.Digit0;
                case 10: return Key.Z;
                case 11: return Key.X;
                case 12: return Key.C;
                case 13: return Key.V;
                default: return slot < 9 ? Key.Digit1 + slot : Key.None;
            }
        }

        // A hotkey does what a click on its button does: starts placing, or cancels when that building is already being
        // placed. A building the town cannot afford only flashes its button. Nothing while paused or after the match.
        void ReadHotkeys()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || Placement == null || Placement.InputBlocked) return;
            // Typing into a text field is not a hotkey.
            var focused = Root.panel != null ? Root.panel.focusController.focusedElement : null;
            if (focused is TextField) return;
            for (int i = 0; i < buttons.Count; i++)
            {
                var k = HotkeyKey(i);
                if (k == Key.None || !keyboard[k].wasPressedThisFrame) continue;
                bool placingThis = Placement.Active && Placement.Def == buttonDefs[i];
                if (!buttons[i].enabledSelf && !placingThis) { Flash(buttons[i]); continue; }
                OnBuildClicked(buttonDefs[i]);
            }
        }

        // Briefly marks a button the player tried to use but cannot.
        static void Flash(VisualElement button)
        {
            button.AddToClassList("refused");
            button.schedule.Execute(() => button.RemoveFromClassList("refused")).ExecuteLater(250);
        }

        void UpdateBuildMenu(PlayerState p, GameDefs d)
        {
            for (int i = 0; i < buttons.Count; i++)
            {
                var bd = d.buildings[buttonDefs[i]];
                bool woodShort = p.Wood < bd.costWood * 1000, goldShort = p.Gold < bd.costGold * 1000;
                bool affordable = !woodShort && !goldShort;
                if (buttons[i].enabledSelf != affordable) buttons[i].SetEnabled(affordable);
                woodCosts[i].EnableInClassList("short", woodShort);
                goldCosts[i].EnableInClassList("short", goldShort);
            }
            int placing = Placement != null && Placement.Active ? Placement.Def : -1;
            if (placing != shownPlacingDef)
            {
                for (int i = 0; i < buttons.Count; i++) buttons[i].EnableInClassList("selected", buttonDefs[i] == placing);
                shownPlacingDef = placing;
            }
        }

        // ---------------- Resources ----------------

        void UpdateResources(Match m)
        {
            var s = m.State;
            var p = s.Players[runner.HumanPlayer];
            if (s.Tick < nextSampleTick - SampleEveryTicks) ResetSamples();
            if (s.Tick >= nextSampleTick)
            {
                int slot = sampleHead;
                sampleTick[slot] = s.Tick;
                samples[0, slot] = p.Food; samples[1, slot] = p.Wood; samples[2, slot] = p.Gold;
                sampleHead = (sampleHead + 1) % sampleTick.Length;
                if (sampleCount < sampleTick.Length) sampleCount++;
                nextSampleTick = s.Tick + SampleEveryTicks;
                for (int r = 0; r < 3; r++) ShowRate(r);
            }

            ShowValue(0, p.Food, foodValue);
            ShowValue(1, p.Wood, woodValue);
            ShowValue(2, p.Gold, goldValue);

            int workers = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
                if (s.Buildings[i].Owner == runner.HumanPlayer) workers += s.Buildings[i].Workers;
            if (workers != shownWorkers || p.Population != shownPopulation || p.PopulationCap != shownCap)
            {
                populationValue.text = workers + " / " + p.Population + " / " + p.PopulationCap;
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
            if (noFood) starving.EnableInClassList("flash-on", (int)(Time.unscaledTime * 2.5f) % 2 == 0);
        }

        // "feeds N": the people the town's food buildings feed as staffed now. Growth needs only food in stock, so the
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
            if (feeds >= 0) feedsValue.text = "feeds " + feeds;
            feedsValue.EnableInClassList("bad", bad);
            shownFeeds = feeds; shownFeedsBad = bad;
        }

        void ResetSamples()
        {
            sampleCount = 0; sampleHead = 0; nextSampleTick = 0;
        }

        void ShowValue(int r, int milli, Label label)
        {
            int whole = milli / 1000;
            if (whole == shownValue[r]) return;
            label.text = whole.ToString();
            shownValue[r] = whole;
        }

        // Net change per minute over the samples held (up to the last 10 seconds of play).
        void ShowRate(int r)
        {
            var label = r == 0 ? foodRate : r == 1 ? woodRate : goldRate;
            bool visible = sampleCount >= 3;
            if (visible != shownRateVisible[r]) { label.EnableInClassList("hidden", !visible); shownRateVisible[r] = visible; }
            if (!visible) return;
            int newest = (sampleHead - 1 + sampleTick.Length) % sampleTick.Length;
            int oldest = sampleCount < sampleTick.Length ? 0 : sampleHead;
            int ticks = sampleTick[newest] - sampleTick[oldest];
            if (ticks <= 0) return;
            long perMinute = (samples[r, newest] - samples[r, oldest]) * 600 / ticks / 1000;
            int rate = (int)perMinute;
            if (rate == shownRate[r]) return;
            label.text = rate > 0 ? "+" + rate + "/min" : rate < 0 ? "−" + (-rate) + "/min" : "±0/min";
            label.EnableInClassList("negative", rate < 0);
            shownRate[r] = rate;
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
            FillInfoCard(s, m.Defs, b);
        }

        void FillInfoCard(MatchState s, GameDefs d, Building b)
        {
            var def = d.buildings[b.Def];
            infoName.text = def.name;
            string owner = b.Owner == runner.HumanPlayer ? "Your town" : "Enemy town";
            if (!b.Complete)
            {
                int pct = def.buildTicks > 0 ? b.BuildProgress * 100 / def.buildTicks : 100;
                infoStatus.text = owner + "  •  under construction, " + pct + "%";
            }
            else infoStatus.text = owner;

            infoHp.text = b.Hp + " / " + def.hp;
            infoWorkers.text = def.workers > 0 ? b.Workers + " / " + def.workers : "none needed";

            bool producer = !string.IsNullOrEmpty(def.produces) && def.outputPerMinute > 0;
            infoOutputDetail.EnableInClassList("hidden", !producer);
            if (producer)
            {
                infoOutputKey.text = "Output";
                long perMinute = EconomySystem.BuildingOutputPerMinute(s, d, b) / 1000;
                infoOutput.text = perMinute + " " + def.produces.ToLowerInvariant() + "/min";
                infoOutputDetail.text = OutputText.Explain(s, d, b);
            }
            else if (def.powerRadius > 0)
            {
                infoOutputKey.text = "Burns";
                infoOutput.text = def.woodBurnPerMinute + " wood/min";
            }
            else if (def.housing > 0)
            {
                infoOutputKey.text = "Housing";
                infoOutput.text = def.housing + " people";
            }
            else if (def.towerDamage > 0)
            {
                infoOutputKey.text = "Damage";
                int tower = 100 + Modifiers.Percent(s, d, b, Stat.TowerDamage);
                infoOutput.text = (def.towerDamage * tower / 100) + " per shot";
            }
            else if (def.id == MarketSystem.MarketId)
            {
                infoOutputKey.text = "Trades";
                infoOutput.text = "one every " + (d.rules.marketCooldownTicks / 10) + " s";
            }
            else if (!string.IsNullOrEmpty(def.unlocksUnit))
            {
                infoOutputKey.text = "Trains";
                int u = DefIndex.Unit(d, def.unlocksUnit);
                infoOutput.text = u >= 0 ? d.units[u].name + "s" : def.unlocksUnit;
            }
            else
            {
                infoOutputKey.text = "Output";
                infoOutput.text = "—";
            }

            bool needsPower = def.requiresPower;
            infoPower.text = b.Powered ? "Powered" : needsPower ? "Unpowered (needs power)" : "Unpowered";
            infoPower.EnableInClassList("powered", b.Powered);

            string mods = "";
            for (int k = 0; k < 4; k++)
            {
                var stat = (Stat)k;
                int pct = Modifiers.Percent(s, d, b, stat);
                if (pct == 0) continue;
                mods += (mods.Length > 0 ? "\n" : "") + SignedPercent(pct) + " " + StatName(stat) + " from placement";
            }
            infoModifiers.text = mods.Length > 0 ? mods : "No placement bonuses";
        }

        // ---------------- World labels ----------------

        void LateUpdate()
        {
            if (Root == null) Bind();
            if (Root == null) return;
            var m = runner.Match;
            if (m == null) return;
            if (cam == null) cam = Camera.main;

            ReadHotkeys();
            UpdateResources(m);
            UpdateBuildMenu(m.State.Players[runner.HumanPlayer], m.Defs);
            UpdateInfoCard(m);
            if (cam != null && Root.panel != null)
            {
                UpdatePlacementLabels(m);
                UpdateQueueLabels(m);
                staffMarkers.Update(m, runner.HumanPlayer, cam, Root.panel);
            }
            minimap.Update(m, cam);
        }

        void UpdatePlacementLabels(Match m)
        {
            bool placing = Placement != null && Placement.Active && Placement.HasSpot;
            if (Placement != null && Placement.Version != shownPlacementVersion)
            {
                RebuildPlacementText(m);
                shownPlacementVersion = Placement.Version;
            }

            reasonLabel.EnableInClassList("hidden", !placing || Placement.Result == PlacementResult.Ok);
            if (!placing)
            {
                for (int i = 0; i < synergyLabels.Count; i++) synergyLabels[i].EnableInClassList("hidden", true);
                return;
            }

            if (Placement.Result != PlacementResult.Ok)
            {
                var p = Placement.Pointer;
                var at = RuntimePanelUtils.ScreenToPanel(Root.panel, new Vector2(p.x, Screen.height - p.y));
                reasonLabel.style.left = at.x;
                reasonLabel.style.top = at.y + 28f;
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
                if (!Place(label, world, synergyStack[i] * -30f)) continue;
                label.EnableInClassList("hidden", false);
            }
        }

        void RebuildPlacementText(Match m)
        {
            for (int i = 0; i < synergyLabels.Count; i++) { synergyLabels[i].AddToClassList("unused"); synergyLabels[i].AddToClassList("hidden"); }
            if (Placement == null || !Placement.Active) return;
            if (Placement.Result != PlacementResult.Ok) reasonLabel.text = ReasonText(m, Placement.Result, Placement.Def);

            var preview = Placement.Preview;
            int used = 0;
            for (int i = 0; i < preview.Count; i++)
            {
                var e = preview[i];
                if (e.Percent == 0) continue;
                // Stack entries that share a building upwards, in preview order.
                int stack = 0;
                for (int j = 0; j < used; j++) if (synergyAnchor[j] == e.BuildingId) stack++;
                var label = SynergyLabel(used);
                synergyAnchor[used] = e.BuildingId;
                synergyStack[used] = stack;
                label.text = SignedPercent(e.Percent) + " " + StatName(e.Stat);
                label.RemoveFromClassList("unused");
                label.EnableInClassList("positive", e.Percent > 0);
                label.EnableInClassList("negative", e.Percent < 0);
                label.EnableInClassList("own", e.BuildingId == 0);
                used++;
            }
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

        string ReasonText(Match m, PlacementResult r, int def)
        {
            var bd = m.Defs.buildings[def];
            switch (r)
            {
                case PlacementResult.OutOfMap: return "Off the edge of the map";
                case PlacementResult.OutOfZone: return "Outside your build zone";
                case PlacementResult.Occupied: return "Something is already built there";
                case PlacementResult.WrongTerrain:
                    if (bd.requiresTerrain == "Fertile") return "Needs fertile ground";
                    if (bd.requiresTerrain == "GoldVein") return "Needs a gold vein";
                    return "Can't build in the forest";
                case PlacementResult.CannotAfford:
                    var p = m.State.Players[runner.HumanPlayer];
                    bool wood = p.Wood < bd.costWood * 1000, gold = p.Gold < bd.costGold * 1000;
                    return wood && gold ? "Not enough wood and gold" : gold ? "Not enough gold" : "Not enough wood";
                case PlacementResult.BlocksTownHall: return "Would wall in your town hall";
                case PlacementResult.Unreachable: return "Your builder couldn't reach it";
                default: return "Can't build that";
            }
        }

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

        static string Description(string id)
        {
            switch (id)
            {
                case "house": return "Houses more people";
                case "farm": return "Food, on fertile soil";
                case "windmill": return "Boosts farms beside it";
                case "sawmill": return "Wood. Likes forest";
                case "goldmine": return "Gold. On a gold vein";
                case "saloon": return "Houses nearby grow";
                case "generator": return "Powers nearby, burns wood";
                case "smithy": return "Boosts adjacent military";
                case "sheriff": return "Trains Deputies";
                case "range": return "Trains Gunslingers";
                case "stable": return "Trains Riders";
                case "teslaworkshop": return "Sparkers. Needs power";
                case "watchtower": return "Shoots enemy units";
                case "market": return "Trades for gold";
                default: return "";
            }
        }

        static Color IconColor(string id)
        {
            switch (id)
            {
                case "house": return Palette.TeamRed;
                case "farm": return Palette.Crop;
                case "windmill": return Palette.Canvas;
                case "sawmill": return Palette.Plank;
                case "goldmine": return Palette.GoldFleck;
                case "saloon": return Palette.Brick;
                case "generator": return Palette.Electric;
                case "smithy": return Palette.Iron;
                case "sheriff": return Palette.Brass;
                case "range": return Palette.Copper;
                case "stable": return Palette.Horse;
                case "teslaworkshop": return Palette.TeamBlueDark;
                case "watchtower": return Palette.Stone;
                case "market": return Palette.Hay;
                default: return Palette.Weathered;
            }
        }
    }
}
