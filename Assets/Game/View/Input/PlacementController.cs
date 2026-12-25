using System.Collections;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Turns the mouse into building commands. While placing, a translucent ghost of the chosen building follows the
    /// pointer snapped to the grid, green where <see cref="Placement.Validate"/> allows it and red where not; the tiles
    /// the building needs are highlighted, and its power or synergy reach is outlined. Left click enqueues
    /// <see cref="PlaceBuilding"/> and keeps the building in hand (a soldier building only with Shift); right click, Esc or
    /// its own button puts it away, and so does the last one the town may have or can pay. When not placing, left click
    /// selects a building and Esc or right click clears the selection. Clicks on the HUD never reach the world.
    /// While the match is paused or over, placing stops and the world takes no clicks or keys.
    /// Reads the match only; validation and the synergy preview run when the hovered tile or the building changes,
    /// and twice a second while the town changes under a still pointer.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class PlacementController : MonoBehaviour
    {
        const int ReevaluateTicks = 5;
        const float GhostAlpha = 0.62f;
        // The refused ghost is more opaque, so its red is not washed toward orange by the sand behind it.
        const float GhostBadAlpha = 0.85f;

        [Tooltip("The HUD document, so clicks on it are not treated as clicks on the world.")]
        public UIDocument Ui;

        /// <summary>True while a building is being placed.</summary>
        public bool Active { get { return def >= 0; } }

        /// <summary>The building def being placed, or -1.</summary>
        public int Def { get { return def; } }

        /// <summary>True while placing with the pointer over the map (not over the HUD): the ghost is showing.</summary>
        public bool HasSpot { get; private set; }

        /// <summary>The ghost's lowest corner tile.</summary>
        public TilePos Origin { get; private set; }

        /// <summary>Validate's answer for the ghost's spot.</summary>
        public PlacementResult Result { get; private set; }

        /// <summary>The synergy preview for the ghost's spot: entry 0 ids are the ghost's own totals.</summary>
        public IReadOnlyList<SynergyPreview> Preview { get { return preview; } }

        /// <summary>The core game: the good neighbours the ghost would have here, and what every spot would give.</summary>
        public List<NeighbourLink> Links { get; private set; } = new List<NeighbourLink>();
        public readonly StreamNeighbours.Sites Sites = new StreamNeighbours.Sites();
        /// <summary>Ancient Elves: the buildings the ghost would link with here.</summary>
        public List<Building> GridLinks { get; private set; } = new List<Building>();
        bool hasFriends;

        /// <summary>Changes whenever Active, Def, Origin, Result, Preview or Links changes, so the HUD rebuilds its text only then.</summary>
        public int Version { get; private set; }

        /// <summary>
        /// A line about the spot when it is valid, or empty: on a shared home point "Camp 2 of 3 here, 70% yield"; for a
        /// Windmill on a field the boost it gives. Changes bump Version.
        /// </summary>
        public string Note { get; private set; } = "";

        /// <summary>One was placed and the next is in hand; JustPlaced: the pointer has not left that spot yet.</summary>
        public bool Kept { get; private set; }
        public bool JustPlaced { get { return Kept && Origin.X == placed.X && Origin.Y == placed.Y; } }
        TilePos placed;
        // When it was taken in hand or one was placed last (Time.unscaledTime): forgotten in the hand, it goes by itself.
        float handTime;
        const float IdleSeconds = 8f;
        // When the view moved last, and to where: who still looks for a place has not forgotten the building.
        float movedTime;
        Vector3 seenFrom;
        int keptTick;

        /// <summary>Why the building left the hand by itself, which one, and when (Time.unscaledTime).</summary>
        public PlacementResult Ended { get; private set; }
        public int EndedDef { get; private set; } = -1;
        public float EndedTime { get; private set; } = -10f;

        /// <summary>World point just above the ghost's roof, for its labels.</summary>
        public Vector3 GhostTop { get; private set; }

        /// <summary>Pointer position in screen pixels (origin bottom-left), as the Input System reports it.</summary>
        public Vector2 Pointer { get; private set; }

        /// <summary>True when the pointer is over an interactive part of the HUD.</summary>
        public bool PointerOverUi { get; private set; }

        /// <summary>The selected building's entity id, or 0.</summary>
        public int SelectedBuildingId { get; private set; }

        /// <summary>Time.frameCount of the last frame Esc cancelled a placement or cleared a selection, so later
        /// readers of Esc (the board, the pause menu) leave that press alone.</summary>
        public int EscapeUsedFrame { get; private set; } = -1;

        // What Esc was meant for has just closed by itself: one Esc in the next three seconds leaves the pause menu shut.
        float escapeRestsUntil;
        public void RestEscape() { escapeRestsUntil = Time.unscaledTime + 3f; }

        /// <summary>True for that one Esc; the next one is the pause menu's again.</summary>
        public bool EscapeCameLate()
        {
            bool late = Time.unscaledTime < escapeRestsUntil;
            escapeRestsUntil = 0f;
            return late;
        }

        /// <summary>Time.unscaledTime of the last click on ground the building may not stand on.</summary>
        public float RefusedAt { get; private set; } = -1f;

        /// <summary>True while the match is paused or over, or its menu is open (a LAN match runs on behind it): no placing, selecting or world clicks.</summary>
        public bool InputBlocked
        {
            get
            {
                var m = runner != null ? runner.Match : null;
                return m == null || runner.Paused || runner.MenuUp || m.State.Winner != Winner.None;
            }
        }

        MatchRunner runner;

        /// <summary>The match runner this controller places for (town-wall round: the build bar's wall buttons send through it).</summary>
        public MatchRunner Runner { get { return runner; } }
        OverlayView overlay;
        BuildingViews buildingViews;
        QuadBatch ground;
        Camera cam;
        Material ghostOk, ghostBad;
        readonly Dictionary<int, GameObject> ghosts = new Dictionary<int, GameObject>();
        readonly Dictionary<int, MeshRenderer[]> ghostRenderers = new Dictionary<int, MeshRenderer[]>();
        GameObject ghost;
        MeshRenderer[] ghostParts;
        ModelParts ghostModel;
        List<SynergyPreview> preview = new List<SynergyPreview>();
        int def = -1;
        int reachRadius;
        int evaluatedTick = int.MinValue;
        bool evaluated;
        // Button edges are taken from the state seen last frame, so a press is never missed when the Editor runs
        // extra input updates between the player loop's input step and Update.
        bool leftWasDown, rightWasDown, leftPressed;

        void Awake()
        {
            runner = GetComponent<MatchRunner>();
            overlay = GetComponent<OverlayView>();
            buildingViews = GetComponent<BuildingViews>();
            overlay.SelectedGroup = Group;
            var art = ViewArt.Require();
            ground = new QuadBatch("Placement ground", transform, art.Overlay);
            ghostOk = GhostMaterial(art, Palette.GhostOk, GhostAlpha);
            ghostBad = GhostMaterial(art, Palette.GhostBad, GhostBadAlpha);
        }

        void OnEnable() { runner.MatchStarted += OnMatchStarted; }

        void OnDisable() { runner.MatchStarted -= OnMatchStarted; }

        void OnDestroy()
        {
            if (ghostOk != null) Destroy(ghostOk);
            if (ghostBad != null) Destroy(ghostBad);
        }

        void OnMatchStarted()
        {
            Cancel();
            Select(0);
        }

        /// <summary>Its button or key on the build bar: takes the building in hand, or puts it away again (the second press of a double click does not).</summary>
        public void Press(int buildingDef)
        {
            if (buildingDef != def) Begin(buildingDef);
            else if (Time.unscaledTime - handTime >= DoubleClickSeconds) Cancel();
        }

        /// <summary>Starts placing this building def (the town hall and unknown defs are ignored).</summary>
        public void Begin(int buildingDef)
        {
            var m = runner.Match;
            if (m == null || buildingDef < 0 || buildingDef >= m.Defs.buildings.Count) return;
            if (m.Defs.buildings[buildingDef].id == Placement.TownHallId) return;
            // Where the Town Wall is bought whole, a wall or gate piece is not placed by hand (the sim refuses it).
            if (Walls.IsPieceDef(m.State, buildingDef) && FortSystem.Active(m.State, m.Defs)) return;
            if (!TrainingSystem.Unlocked(m.State, m.Defs, "build:" + m.Defs.buildings[buildingDef].id)) return; // not shown in this lesson yet
            if (buildingDef == def) return;
            Cancel();
            def = buildingDef;
            handTime = Time.unscaledTime;
            EndedTime = -10f;
            Select(0);
            var bd = m.Defs.buildings[def];
            reachRadius = ReachRadius(m.Defs, bd);
            Sites.Prepare(m.State, m.Defs, runner.HumanPlayer, def);
            hasFriends = StreamNeighbours.Friends(m.State, m.Defs, runner.HumanPlayer, def).Count > 0;
            HighlightNeededGround(m, bd);
            ghost = GhostFor(bd);
            ghostParts = ghostRenderers[def];
            ghostModel = ghost.GetComponent<ModelParts>();
            ghost.SetActive(false);
            evaluated = false;
            HasSpot = false;
            Version++;
        }

        /// <summary>Stops placing, if placing.</summary>
        public void Cancel()
        {
            if (!Active) return;
            def = -1;
            Kept = false;
            dragging = false;
            line.Clear();
            if (ghost != null) ghost.SetActive(false);
            ghost = null;
            ghostParts = null;
            ghostModel = null;
            HasSpot = false;
            preview.Clear();
            Links.Clear();
            GridLinks.Clear();
            ground.Begin();
            ground.End();
            overlay.HidePowerArea();
            overlay.HideReachArea();
            overlay.HideRangeRing();
            overlay.ShowWallLine = false;
            Version++;
        }

        /// <summary>Selects a building by entity id (0 clears the selection).</summary>
        public void Select(int buildingId)
        {
            SelectedBuildingId = buildingId;
            overlay.SelectedBuildingId = buildingId;
            Group.Clear();
        }

        // ---- The core game: several buildings at once (a double click on one: all of its kind; a box dragged over the map) ----

        /// <summary>The buildings selected together (two or more), the first of them also SelectedBuildingId; empty otherwise.</summary>
        public readonly List<int> Group = new List<int>();

        /// <summary>True while a selection box is being dragged; Box is its screen rectangle (Input System pixels).</summary>
        public bool Boxing { get; private set; }
        public Rect Box { get; private set; }

        const float DoubleClickSeconds = 0.35f, BoxPixels = 8f;
        Vector2 boxFrom;
        bool boxArmed;
        int lastClickId;
        float lastClickTime = -10f;

        /// <summary>Selects these buildings together (one: plainly; none: nothing).</summary>
        public void SelectGroup(List<int> ids)
        {
            Select(ids.Count > 0 ? ids[0] : 0);
            if (ids.Count > 1) Group.AddRange(ids);
        }

        // Ours, standing, seen, and something an order can reach: a soldier building or one that takes levels (not the
        // Hero Shop, whose selection opens the shop instead of a card).
        bool Groupable(Match m, Building b)
        {
            var shop = ShopSystem.BuildingOf(m.State, runner.HumanPlayer);
            return b.Owner == runner.HumanPlayer && b.Hp > 0 && buildingViews.TryGetSeen(b.Id, out _) && (shop == null || shop.Id != b.Id)
                && (Stream.LaneOf(m.State, b.Id) >= 0 || (TownTech.Levels(m.Defs, b) && !FortSystem.IsTownWallSection(m.State, m.Defs, b)));
        }

        /// <summary>Selects every building of ours of the same kind as this one.</summary>
        public void SelectKind(int buildingId)
        {
            var m = runner.Match;
            var one = m != null ? m.State.Buildings.Find(x => x.Id == buildingId) : null;
            if (one == null || !Groupable(m, one)) { Select(buildingId); return; }
            var ids = new List<int>();
            foreach (var b in m.State.Buildings) if (b.Def == one.Def && Groupable(m, b)) ids.Add(b.Id);
            SelectGroup(ids);
        }

        /// <summary>Selects every building of ours whose middle is inside this screen rectangle (Input System pixels).</summary>
        public void SelectInBox(Rect screen)
        {
            var m = runner.Match;
            if (m == null) return;
            if (cam == null) cam = Camera.main;
            var ids = new List<int>();
            foreach (var b in m.State.Buildings)
            {
                if (!Groupable(m, b)) continue;
                var bd = m.Defs.buildings[b.Def];
                var at = cam.WorldToScreenPoint(WorldSpace.FootprintCenter(b.Origin, bd.width, bd.height));
                if (at.z > 0f && screen.Contains(new Vector2(at.x, at.y))) ids.Add(b.Id);
            }
            if (ids.Count > 0) SelectGroup(ids); // an empty box is a click that slipped: what it picked stays
        }

        // A press on the map arms the box; moving BoxPixels makes it a box; letting go selects what is inside. A second
        // click on the same building soon after the first selects all of its kind.
        void UpdateGroup(Match m, Mouse mouse)
        {
            if (!Stream.On(m.State)) { Boxing = boxArmed = false; return; }
            if (leftPressed && !PointerOverUi)
            {
                boxArmed = true; boxFrom = Pointer;
                int id = SelectedBuildingId;
                if (id != 0 && id == lastClickId && Time.unscaledTime - lastClickTime < DoubleClickSeconds) { SelectKind(id); lastClickId = 0; }
                else { lastClickId = id; lastClickTime = Time.unscaledTime; }
            }
            if (!boxArmed) return;
            if (mouse.leftButton.isPressed)
            {
                var r = Rect.MinMaxRect(Mathf.Min(boxFrom.x, Pointer.x), Mathf.Min(boxFrom.y, Pointer.y), Mathf.Max(boxFrom.x, Pointer.x), Mathf.Max(boxFrom.y, Pointer.y));
                if (r.width > BoxPixels || r.height > BoxPixels) Boxing = true;
                Box = r;
                return;
            }
            boxArmed = false;
            if (!Boxing) return;
            Boxing = false;
            lastClickId = 0;
            SelectInBox(Box);
        }

        void Update()
        {
            var m = runner.Match;
            if (m == null) return;
            if (cam == null) cam = Camera.main;
            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            if (mouse == null || cam == null) return;

            Pointer = mouse.position.ReadValue();
            // A press the HUD took must not reach the world under it. The HUD acts on its own event, which may close the
            // panel that was pressed (a boon is picked, a card goes) before this runs: what was under the pointer a frame
            // ago counts too.
            bool over = IsOverUi(Pointer);
            PointerOverUi = over || wasOverUi;
            wasOverUi = over;
            bool leftDown = mouse.leftButton.isPressed, rightDown = mouse.rightButton.isPressed;
            leftPressed = leftDown && !leftWasDown;
            bool rightPressed = rightDown && !rightWasDown;
            leftWasDown = leftDown;
            rightWasDown = rightDown;

            if (InputBlocked)
            {
                // A paused or finished match takes no building orders; the menu or end screen covers the world.
                Cancel();
                Boxing = boxArmed = false;
                if (m.State.Winner != Winner.None) Select(0);
                return;
            }

            bool escape = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
            // Demolish: a right-click on a planned building of ours cancels it; Delete cancels or demolishes the selected one.
            if (rightPressed && !Active && !PointerOverUi && DemolishActions.RightClick(runner, m.State, m.Defs, runner.HumanPlayer, PickBuilding(m))) rightPressed = false;
            if (!Active && SelectedBuildingId != 0 && keyboard != null && keyboard.deleteKey.wasPressedThisFrame)
                DemolishActions.DeleteKey(runner, m.State, m.Defs, runner.HumanPlayer, SelectedBuildingId);
            if (escape || rightPressed)
            {
                if (escape && (Active || SelectedBuildingId != 0)) EscapeUsedFrame = Time.frameCount;
                if (Active) Cancel();
                else if (!rightPressed || PointerOverUi || SelectedBuildingId != 0) Select(0);
                else if (!GatherAt(m)) StreamControls.NobodyIsSteered(m.State);
            }

            if (Active && leftPressed && MeansSomethingElse(m)) Cancel(); // the click does what it does with empty hands
            if (Active) UpdatePlacing(m, keyboard);
            else if (leftPressed && !PointerOverUi) Select(PickBuilding(m));
            if (!Active) UpdateGroup(m, mouse); else Boxing = boxArmed = false;
            for (int i = Group.Count - 1; i >= 0; i--) if (!Exists(m.State, Group[i])) Group.RemoveAt(i);
            if (Group.Count == 1) Group.Clear();
            if (Group.Count > 0 && !Group.Contains(SelectedBuildingId)) { SelectedBuildingId = Group[0]; overlay.SelectedBuildingId = Group[0]; }

            if (SelectedBuildingId != 0 && (!Exists(m.State, SelectedBuildingId) || (FogOfWar.On && !buildingViews.TryGetSeen(SelectedBuildingId, out _)))) { Select(0); RestEscape(); }
        }

        // Right-click on a food, wood or gold place: the builder gathers there by hand; again on the same place: stops.
        bool GatherAt(Match m)
        {
            if (!GroundPoint(Pointer, out var at)) return false;
            var s = m.State;
            int me = runner.HumanPlayer;
            int point = HandGather.PointAt(s, m.Defs, new TilePos(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.z)));
            if (point < 0 || !HandGather.May(s, m.Defs, me, point)) return false;
            runner.Enqueue(new GatherByHand { Player = me, Point = s.Builders[me].HandPoint == point + 1 ? -1 : point });
            return true;
        }

        // With a building in hand: a press on the HUD, but for the building buttons (Press answers them) and the minimap
        // (the place may be elsewhere). Once one was placed also a press on a figure or on a building that stands.
        bool MeansSomethingElse(Match m)
        {
            if (PointerOverUi)
            {
                var panel = Ui.rootVisualElement.panel;
                for (var e = panel.Pick(RuntimePanelUtils.ScreenToPanel(panel, new Vector2(Pointer.x, Screen.height - Pointer.y))); e != null; e = e.hierarchy.parent)
                    if (e.name == "minimap" || e.ClassListContains(BuildBar.KindClass)) return false;
                return true;
            }
            if (!Kept || Time.unscaledTime - handTime < DoubleClickSeconds) return false;
            return MarkNeeds.On(gameObject).HoveredUnit != 0 || (Result != PlacementResult.Ok && PickBuilding(m) != 0);
        }

        // Why the town cannot have one more of the building just placed, or Ok.
        PlacementResult NoMore(Match m)
        {
            var s = m.State;
            var r = Placement.Validate(s, m.Defs, runner.HumanPlayer, def, placed);
            if (r == PlacementResult.KindCap || r == PlacementResult.TowerCap) return r;
            FactionSystem.BuildingCost(s, m.Defs, runner.HumanPlayer, def, out int wood, out int gold);
            var p = s.Players[runner.HumanPlayer];
            return p.Wood < wood * 1000 || p.Gold < gold * 1000 ? PlacementResult.CannotAfford : PlacementResult.Ok;
        }

        void UpdatePlacing(Match m, Keyboard keyboard)
        {
            var s = m.State;
            var bd = m.Defs.buildings[def];
            if ((cam.transform.position - seenFrom).sqrMagnitude > 0.01f) { seenFrom = cam.transform.position; movedTime = Time.unscaledTime; }
            if (!dragging && Time.unscaledTime - Mathf.Max(handTime, movedTime) >= IdleSeconds) { Cancel(); RestEscape(); return; }
            if (Kept && s.Tick != keptTick)
            {
                keptTick = s.Tick;
                var why = NoMore(m);
                if (why != PlacementResult.Ok)
                {
                    Ended = why; EndedDef = def; EndedTime = Time.unscaledTime;
                    Cancel(); RestEscape();
                    return;
                }
            }
            Vector3 point = default;
            bool hasSpot = !PointerOverUi && GroundPoint(Pointer, out point);
            if (hasSpot)
            {
                // The footprint's centre follows the pointer.
                var origin = new TilePos(Mathf.RoundToInt(point.x - bd.width * 0.5f), Mathf.RoundToInt(point.z - bd.height * 0.5f));
                bool moved = !evaluated || origin.X != Origin.X || origin.Y != Origin.Y;
                if (moved || s.Tick >= evaluatedTick + ReevaluateTicks || s.Tick < evaluatedTick) Evaluate(m, origin);
            }
            if (hasSpot != HasSpot) { HasSpot = hasSpot; Version++; }

            ghost.SetActive(HasSpot && !JustPlaced);
            overlay.ShowWallLine = HasSpot && Result == PlacementResult.OnWallLine;
            if (HasSpot)
            {
                var center = WorldSpace.FootprintCenter(Origin, bd.width, bd.height);
                ghost.transform.localPosition = center;
                GhostTop = center + Vector3.up * (ghostModel.Height + 0.6f);
                if (bd.powerRadius > 0) overlay.ShowPowerArea(Origin, bd.width, bd.height, bd.powerRadius);
                if (reachRadius > 0) overlay.ShowReachArea(Origin, bd.width, bd.height, reachRadius);
                if (bd.towerRange > 0 && bd.towerDamage > 0) overlay.ShowRangeRing(Origin, bd.width, bd.height, bd.towerRange);
                else if (StreamElves.IsGrove(m.Defs, def)) overlay.ShowRangeRing(new TilePos(Origin.X + bd.width / 2, Origin.Y + bd.height / 2), 0, 0, StreamElves.Rules(m.Defs).healReach, true); // as far as it heals, from its middle
                else overlay.HideRangeRing();
            }
            else
            {
                overlay.HidePowerArea();
                overlay.HideReachArea();
                overlay.HideRangeRing();
            }

            // Walls round: a wall or gate is dragged out as a line and placed on release.
            if (Walls.IsPieceDef(s, def)) { UpdateLine(m, keyboard); return; }
            if (!leftPressed || !HasSpot || PointerOverUi) return;
            if (JustPlaced && Time.unscaledTime - handTime < DoubleClickSeconds) return; // a double click is one click
            if (Result != PlacementResult.Ok) { RefusedAt = Time.unscaledTime; Sfx.Play(Sound.UiError); return; }
            runner.Enqueue(new PlaceBuilding { Player = runner.HumanPlayer, Def = def, Origin = Origin });
            // The first soldier building is free: the next one, which is not, is never in hand by itself.
            var place = StreamPlaces.Of(m.Defs, bd.id);
            bool one = !string.IsNullOrEmpty(bd.unlocksUnit) || (place != null && place.single);
            if (one && !(keyboard != null && keyboard.shiftKey.isPressed)) { Cancel(); RestEscape(); return; }
            Kept = true;
            placed = Origin; handTime = Time.unscaledTime; keptTick = s.Tick;
            Version++;
            // The site appears on the next tick; look again then, so the ghost turns red where it now stands.
            evaluatedTick = s.Tick + 1 - ReevaluateTicks;
        }

        // Validates and previews the spot; the HUD is told (Version) and the ghost recoloured only when the answer
        // differs from the last one, so the timed re-check of a still pointer costs nothing downstream.
        void Evaluate(Match m, TilePos origin)
        {
            var s = m.State;
            bool moved = !evaluated || origin.X != Origin.X || origin.Y != Origin.Y;
            var result = Placement.Validate(s, m.Defs, runner.HumanPlayer, def, origin);
            var next = Modifiers.Preview(s, m.Defs, runner.HumanPlayer, def, origin);
            var links = new List<NeighbourLink>();
            Sites.Prepare(s, m.Defs, runner.HumanPlayer, def);
            Sites.At(origin.X, origin.Y, links);
            var grid = result == PlacementResult.Ok ? StreamAncients.LinksAt(s, m.Defs, runner.HumanPlayer, def, origin) : new List<Building>();
            evaluatedTick = s.Tick;
            evaluated = true;
            string note = NoteFor(s, m.Defs, result, origin);
            if (result == PlacementResult.Ok)
            {
                string own = StreamElves.IsGrove(m.Defs, def) ? "Your soldiers heal inside the ring" : NeighbourText.Grid(s, m.Defs, runner.HumanPlayer, def, grid.Count); // the people's own mechanic
                note = NeighbourText.Join(note, links.Count > 0 || (hasFriends && own.Length == 0) ? NeighbourText.Spot(m.Defs, links) : "", own);
            }
            if (!moved && result == Result && note == Note && SamePreview(next, preview)) return;
            Links = links;
            GridLinks = grid;
            bool recolour = moved || result != Result;
            Note = note;
            Origin = origin;
            Result = result;
            preview = next;
            if (recolour) SetGhostMaterial(Result == PlacementResult.Ok ? ghostOk : ghostBad);
            Version++;
        }

        string NoteFor(MatchState s, GameDefs d, PlacementResult result, TilePos origin)
        {
            if (result != PlacementResult.Ok) return "";
            if (d.buildings[def].requiresPower && !PowerSystem.InReach(s, d, runner.HumanPlayer, d.buildings[def], origin)) return "<b>No power here</b>: " + PowerText.Need(d);
            int point = Gathering.PointAt(s, d, def, origin);
            if (point >= 0 && !(Land.On(s) && s.Map.ResourcePoints[point].Kind == Resource.Wood))
            {
                int cap = Gathering.Capacity(s, d, runner.HumanPlayer, point);
                if (cap <= 1) return "";
                int n = Gathering.CampsOn(s, d, point) + 1;
                var list = d.gather.homeYieldPercent;
                int yield = list == null || list.Count == 0 ? 100 : list[Mathf.Min(n, list.Count) - 1];
                return "Camp " + n + " of " + cap + " here, " + yield + "% yield";
            }
            if (!Stream.On(s) && Mills.SkipsZone(s, d, def) && d.mills.boostPercent != null && d.mills.boostPercent.Count > 0)
                return "On this field: +" + d.mills.boostPercent[0] + "% food (more with levels)";
            string pair = TownPlanLines.PairNote(s, d, runner.HumanPlayer, def, origin); // loop-town: neighbour pairs
            if (pair.Length > 0) return pair;
            return "";
        }

        static bool SamePreview(List<SynergyPreview> a, List<SynergyPreview> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
                if (a[i].BuildingId != b[i].BuildingId || a[i].Stat != b[i].Stat || a[i].Percent != b[i].Percent) return false;
            return true;
        }

        bool GroundPoint(Vector2 screen, out Vector3 point)
        {
            var ray = cam.ScreenPointToRay(screen);
            var plane = new Plane(Vector3.up, Vector3.zero);
            if (plane.Raycast(ray, out float dist)) { point = ray.GetPoint(dist); return true; }
            point = default;
            return false;
        }

        // The panels that cover the world whole, gaps and all.
        static readonly string[] SolidPanels =
        {
            "build-dock", "minimap", "hero-panel", "army-column", "shop-panel", "town-drawer", "team-calls", "score-header", "resource-strip",
            "stats-board", TownPlanPanel.PanelName, PathPicker.RegionName, BuildBoardHud.WindowName, DeepRacesHud.WindowName,
        };
        readonly List<VisualElement> solid = new List<VisualElement>();
        VisualElement solidRoot;
        bool wasOverUi;
        float solidAgain;

        void FindSolid(VisualElement root)
        {
            solid.Clear();
            foreach (var n in SolidPanels) { var e = root.Q(n); if (e != null) solid.Add(e); }
            solidRoot = root;
            solidAgain = Time.unscaledTime + 1f; // the HUD's parts may have been built anew
        }

        static bool Shows(VisualElement e)
        {
            for (var p = e.hierarchy.parent; p != null; p = p.hierarchy.parent) if (p.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        /// <summary>True when the HUD takes a pointer at this screen position (Input System coordinates), so a click
        /// there never places, selects or reaches the world.</summary>
        public bool IsOverUi(Vector2 screen)
        {
            if (Ui == null) return false;
            var root = Ui.rootVisualElement;
            var panel = root != null ? root.panel : null;
            if (panel == null) return false;
            // UI Toolkit's screen space has its origin top-left; the Input System's is bottom-left.
            var panelPos = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y));
            var picked = panel.Pick(panelPos);
            if (picked != null) return true;
            // The gaps inside a panel are panel too, though nothing in them takes the pointer.
            if (solidRoot != root || Time.unscaledTime >= solidAgain) FindSolid(root);
            for (int i = 0; i < solid.Count; i++)
            {
                var e = solid[i];
                if (e.panel != null && e.resolvedStyle.display != DisplayStyle.None && e.worldBound.Contains(panelPos) && Shows(e)) return true;
            }
            return false;
        }

        /// <summary>The building under the pointer now (0: none), and the ground there (false: none), for what shows on hover.</summary>
        public int BuildingUnderPointer() { return runner.Match != null && cam != null ? PickBuilding(runner.Match) : 0; }
        public bool PointerGround(out Vector3 at)
        {
            at = default;
            return cam != null && GroundPoint(Pointer, out at);
        }

        // The nearest building whose box (footprint by model height) the pointer's ray passes through.
        int PickBuilding(Match m)
        {
            var ray = cam.ScreenPointToRay(Pointer);
            var s = m.State;
            int best = 0;
            float bestDist = float.MaxValue;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Hp <= 0 || !buildingViews.TryGetSeen(b.Id, out var view)) continue; // fog of war: no click on what is out of sight
                var bd = m.Defs.buildings[b.Def];
                float h = Mathf.Max(0.4f, view.Parts.Height * view.Parts.Body.localScale.y);
                var box = new Bounds(WorldSpace.FootprintCenter(b.Origin, bd.width, bd.height) + Vector3.up * (h * 0.5f),
                    new Vector3(bd.width, h, bd.height));
                if (box.IntersectRay(ray, out float dist) && dist < bestDist) { bestDist = dist; best = b.Id; }
            }
            return best;
        }

        static bool Exists(MatchState s, int id)
        {
            for (int i = 0; i < s.Buildings.Count; i++)
                if (s.Buildings[i].Id == id) return s.Buildings[i].Hp > 0;
            return false;
        }

        // How far a radius synergy reaches from this building: its own (a sawmill's forest, a house's saloon) or the
        // one it gives others (a saloon's houses). 0 when it has none.
        static int ReachRadius(GameDefs d, BuildingDef bd)
        {
            int r = 0;
            if (bd.modifiers != null)
                for (int i = 0; i < bd.modifiers.Count; i++)
                {
                    var mod = bd.modifiers[i];
                    if (mod.source == "BuildingInRadius" || mod.source == "TerrainInRadius") r = Mathf.Max(r, mod.radius);
                }
            for (int k = 0; k < d.buildings.Count; k++)
            {
                var other = d.buildings[k];
                if (other.modifiers == null) continue;
                for (int i = 0; i < other.modifiers.Count; i++)
                {
                    var mod = other.modifiers[i];
                    if (mod.source == "BuildingInRadius" && mod.sourceId == bd.id) r = Mathf.Max(r, mod.radius);
                }
            }
            return r;
        }

        // The strips by the trails where a Grove may stand: every tile it would cover on a spot the rules allow. The whole
        // map takes too long for one frame, so it is asked for 3 ms a frame and shown when it is done.
        IEnumerator GroveGround(Match m, BuildingDef bd)
        {
            const double Slice = 0.003;
            int grove = def;
            var tiles = new HashSet<TilePos>();
            double until = Time.realtimeSinceStartupAsDouble + Slice;
            for (int y = 0; y < m.State.Map.Height; y++)
            {
                for (int x = 0; x < m.State.Map.Width; x++)
                {
                    var at = new TilePos(x, y);
                    if (StreamElves.CheckPlace(m.State, m.Defs, runner.HumanPlayer, grove, at) != PlacementResult.Ok) continue; // the quick look first
                    var r = Placement.Validate(m.State, m.Defs, runner.HumanPlayer, grove, at);
                    if (r != PlacementResult.Ok && r != PlacementResult.CannotAfford) continue;
                    for (int j = 0; j < bd.height; j++) for (int i = 0; i < bd.width; i++) tiles.Add(new TilePos(x + i, y + j));
                }
                if (Time.realtimeSinceStartupAsDouble < until) continue;
                yield return null;
                if (def != grove) yield break; // put away meanwhile
                until = Time.realtimeSinceStartupAsDouble + Slice;
            }
            var fill = (Color32)new Color(Palette.NeededGround.r, Palette.NeededGround.g, Palette.NeededGround.b, 0.3f);
            ground.Begin();
            foreach (var t in tiles) ground.Quad(new Vector3(t.X, 0.045f, t.Y), new Vector3(t.X, 0.045f, t.Y + 1), new Vector3(t.X + 1, 0.045f, t.Y + 1), new Vector3(t.X + 1, 0.045f, t.Y), fill);
            ground.End();
        }

        // Tints every tile of the needed terrain inside the human's build zone.
        void HighlightNeededGround(Match m, BuildingDef bd)
        {
            ground.Begin();
            if (!string.IsNullOrEmpty(bd.requiresTerrain) && System.Enum.TryParse(bd.requiresTerrain, out Sim.Terrain needed))
            {
                var s = m.State;
                var map = s.Map;
                var fill = (Color32)new Color(Palette.NeededGround.r, Palette.NeededGround.g, Palette.NeededGround.b, 0.16f);
                var edge = (Color32)new Color(Palette.NeededGround.r, Palette.NeededGround.g, Palette.NeededGround.b, 0.55f);
                const float y = 0.045f, inset = 0.1f;
                for (int ty = 0; ty < map.Height; ty++)
                    for (int tx = 0; tx < map.Width; tx++)
                    {
                        if (map.At(tx, ty) != needed) continue;
                        if (!Placement.InZone(s, m.Defs, runner.HumanPlayer, new TilePos(tx, ty))) continue;
                        float x0 = tx + inset, z0 = ty + inset, x1 = tx + 1 - inset, z1 = ty + 1 - inset;
                        ground.Quad(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), fill);
                        ground.GroundLine(new Vector3(x0, y, z0), new Vector3(x1, y, z0), 0.05f, edge);
                        ground.GroundLine(new Vector3(x1, y, z0), new Vector3(x1, y, z1), 0.05f, edge);
                        ground.GroundLine(new Vector3(x1, y, z1), new Vector3(x0, y, z1), 0.05f, edge);
                        ground.GroundLine(new Vector3(x0, y, z1), new Vector3(x0, y, z0), 0.05f, edge);
                    }
            }
            ground.End();
            if (StreamElves.IsGrove(m.Defs, def)) StartCoroutine(GroveGround(m, bd));
        }

        GameObject suggestion;

        /// <summary>Tutorial: stands a ghost of this building where the player may put it; -1 takes it away.</summary>
        public void Suggest(int buildingDef, TilePos origin)
        {
            if (suggestion != null) { Destroy(suggestion); suggestion = null; }
            var m = runner.Match;
            if (m == null || buildingDef < 0 || buildingDef >= m.Defs.buildings.Count) return;
            var bd = m.Defs.buildings[buildingDef];
            // A model of its own: the ghost under the pointer may be the same building at the same time.
            ghosts.TryGetValue(buildingDef, out var own);
            ghostRenderers.TryGetValue(buildingDef, out var ownParts);
            ghosts.Remove(buildingDef);
            suggestion = GhostFor(bd);
            suggestion.name = "Suggested " + bd.id;
            if (own != null) { ghosts[buildingDef] = own; ghostRenderers[buildingDef] = ownParts; } else ghosts.Remove(buildingDef);
            suggestion.transform.localPosition = WorldSpace.FootprintCenter(origin, bd.width, bd.height);
            suggestion.SetActive(true);
        }

        GameObject GhostFor(BuildingDef bd)
        {
            int key = DefIndex.Building(runner.Match.Defs, bd.id);
            if (ghosts.TryGetValue(key, out var go) && go != null) return go;
            var art = ViewArt.Require();
            go = PlaceholderModels.Building(LandView.Look(runner.Match.Defs, bd.id), runner.HumanPlayer, FactionLook.Of(runner.Match.State, runner.HumanPlayer)); // the model its card shows, made already
            go.name = "Ghost " + bd.id;
            go.transform.SetParent(transform, false);
            var parts = go.GetComponent<ModelParts>();
            parts.Spinning = false;
            parts.SetSmoking(false);
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) ps.gameObject.SetActive(false);
            var tinted = new List<MeshRenderer>();
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                // The soft contact shadow would read as a dark stain under a translucent ghost.
                if (r.sharedMaterial == art.Soft) { r.enabled = false; continue; }
                r.sharedMaterial = ghostOk;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                tinted.Add(r);
            }
            ghosts[key] = go;
            ghostRenderers[key] = tinted.ToArray();
            return go;
        }

        void SetGhostMaterial(Material mat)
        {
            if (ghostParts == null) return;
            for (int i = 0; i < ghostParts.Length; i++)
                if (ghostParts[i].sharedMaterial != mat) ghostParts[i].sharedMaterial = mat;
        }

        // The model atlas through the alpha-blended overlay shader, tinted: the building keeps its look, washed in the
        // ghost colour. Depth write on, so only the ghost's front faces show.
        static Material GhostMaterial(ViewArt art, Color tint, float alpha)
        {
            var mat = new Material(art.Overlay) { name = "Ghost (runtime)" };
            mat.SetTexture("_MainTex", art.ModelMaterial.GetTexture("_BaseMap"));
            mat.SetFloat("_UseVertexColor", 0f);
            mat.SetFloat("_ZWrite", 1f);
            mat.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
            // Squaring the channels saturates the hue, so the atlas's warm colours cannot pull red towards orange.
            var c = new Color(tint.r * tint.r, tint.g * tint.g, tint.b * tint.b) * 2.2f;
            c.a = alpha;
            mat.SetColor("_Color", c);
            mat.renderQueue = 3010;
            return mat;
        }

        // ---- Walls round: dragging a line of wall pieces ----

        bool dragging;
        TilePos dragStart, lineEnd;
        int lineTick = int.MinValue;
        readonly List<TilePos> line = new List<TilePos>();

        /// <summary>The tiles of the wall line being dragged (empty when not dragging).</summary>
        public IReadOnlyList<TilePos> Line { get { return line; } }

        // Press starts the line at the ghost's tile, the pointer drags its end, release places every tile of it (the
        // simulation drops any it refuses). Tiles are tinted green where the piece may go, gold where it would close the
        // town's ring, red where it is refused.
        void UpdateLine(Match m, Keyboard keyboard)
        {
            var mouse = Mouse.current;
            if (!dragging)
            {
                if (!leftPressed || !HasSpot || PointerOverUi) return;
                dragging = true;
                dragStart = Origin;
                lineEnd = new TilePos(int.MinValue, 0);
            }
            var s = m.State;
            if (lineEnd.X != Origin.X || lineEnd.Y != Origin.Y || s.Tick >= lineTick + ReevaluateTicks)
            {
                lineEnd = Origin;
                lineTick = s.Tick;
                LineTiles(dragStart, lineEnd, line);
                DrawLine(m);
            }
            if (mouse != null && mouse.leftButton.isPressed) return;
            foreach (var t in line) runner.Enqueue(new PlaceBuilding { Player = runner.HumanPlayer, Def = def, Origin = t });
            dragging = false;
            line.Clear();
            ground.Begin();
            ground.End();
            bool keepPlacing = keyboard != null && keyboard.shiftKey.isPressed;
            if (!keepPlacing) { Cancel(); RestEscape(); return; }
            handTime = Time.unscaledTime;
            evaluatedTick = s.Tick + 1 - ReevaluateTicks;
        }

        // The window lost focus (alt-tab) mid-drag: the Input System lets go of the mouse button, which would read as a
        // release and build the whole line. The drag is dropped; the wall stays picked for another one.
        void OnApplicationFocus(bool focused)
        {
            if (focused || !dragging) return;
            dragging = false;
            line.Clear();
            ground.Begin();
            ground.End();
            leftWasDown = false;
            Version++;
        }

        /// <summary>An 8-connected line from a to b (both included): diagonal steps where both axes still need one,
        /// so a dragged diagonal still blocks (no unit cuts between two pieces that touch at a corner).</summary>
        public static void LineTiles(TilePos a, TilePos b, List<TilePos> into)
        {
            into.Clear();
            int dx = Mathf.Abs(b.X - a.X), dy = Mathf.Abs(b.Y - a.Y), sx = b.X >= a.X ? 1 : -1, sy = b.Y >= a.Y ? 1 : -1;
            int n = Mathf.Max(dx, dy);
            for (int i = 0; i <= n; i++)
            {
                int x = a.X + (n == 0 ? 0 : sx * Mathf.RoundToInt(dx * i / (float)n));
                int y = a.Y + (n == 0 ? 0 : sy * Mathf.RoundToInt(dy * i / (float)n));
                into.Add(new TilePos(x, y));
            }
        }

        void DrawLine(Match m)
        {
            var s = m.State;
            ground.Begin();
            const float y = 0.05f, inset = 0.06f;
            foreach (var t in line)
            {
                var result = Placement.Validate(s, m.Defs, runner.HumanPlayer, def, t);
                Color c = result != PlacementResult.Ok ? Palette.GhostBad
                    : Walls.WouldClose(s, m.Defs, runner.HumanPlayer, t) ? Palette.GoldFleck : Palette.GhostOk;
                var fill = (Color32)new Color(c.r, c.g, c.b, 0.45f);
                float x0 = t.X + inset, z0 = t.Y + inset, x1 = t.X + 1 - inset, z1 = t.Y + 1 - inset;
                ground.Quad(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), fill);
            }
            ground.End();
        }
    }
}
