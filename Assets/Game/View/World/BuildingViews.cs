using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Keeps one <see cref="BuildingView"/> per building in the match: creates views for new buildings, updates
    /// them every tick, collapses the destroyed, and shows watchtower shots.
    /// </summary>
    public sealed class BuildingViews : MonoBehaviour
    {
        MatchRunner runner;
        CombatEffects effects;
        MapView map;
        readonly Dictionary<int, BuildingView> views = new Dictionary<int, BuildingView>();
        readonly Dictionary<int, int> seenAt = new Dictionary<int, int>();
        readonly List<int> stale = new List<int>();
        int stamp;
        // Buildings lane: every view in one list for the per-frame pass (TownLife), and the ruins lying about.
        readonly List<BuildingView> shown = new List<BuildingView>();
        readonly List<BuildingView> ruins = new List<BuildingView>();
        bool shownDirty = true;

        /// <summary>Every building on screen, standing or fallen (rebuilt when one comes or goes; do not keep it).</summary>
        public List<BuildingView> Shown
        {
            get
            {
                if (shownDirty)
                {
                    shown.Clear();
                    foreach (var v in views.Values) if (v != null) shown.Add(v);
                    for (int i = ruins.Count - 1; i >= 0; i--)
                    {
                        if (ruins[i] == null) { ruins.RemoveAt(i); continue; }
                        shown.Add(ruins[i]);
                    }
                    shownDirty = false;
                }
                return shown;
            }
        }

        /// <summary>cine: a player's fallen hall once more, battered, as it stood before its end; the caller lets it fall.
        /// Its rubble takes the place of the old one.</summary>
        public BuildingView StandInHall(int player)
        {
            var s = runner.Match.State; var d = runner.Match.Defs;
            int hall = DefIndex.Building(d, Placement.TownHallId);
            var def = d.buildings[hall];
            var b = new Building { Owner = player, Def = hall, Origin = s.Map.TownHalls[player], Hp = 1, Complete = true };
            var view = Create(b, def, false, 0, 0, 0, TownTech.HallTier(s, player), false);
            view.Apply(b, def, 1, def.hp, true);
            ruins.Add(view);
            shownDirty = true;
            return view;
        }

        /// <summary>How many ruins lie on the map now (for tests).</summary>
        public int Ruins
        {
            get
            {
                int n = 0;
                for (int i = 0; i < ruins.Count; i++) if (ruins[i] != null) n++;
                return n;
            }
        }

        void Awake()
        {
            runner = GetComponent<MatchRunner>();
            effects = GetComponent<CombatEffects>();
            if (GetComponent<TownLife>() == null) gameObject.AddComponent<TownLife>();
            FogOfWar.AddTo(gameObject);
            if (GetComponent<TownClutter>() == null) gameObject.AddComponent<TownClutter>();
        }

        void OnEnable()
        {
            runner.MatchStarted += Rebuild;
            runner.Ticked += Tick;
            FogOfWar.Changed += OnFog;
        }

        void OnDisable()
        {
            runner.MatchStarted -= Rebuild;
            runner.Ticked -= Tick;
            FogOfWar.Changed -= OnFog;
        }

        void Start() { Sync(); }

        /// <summary>The building's view. Fog of war: false for one the viewer has never seen; see
        /// <see cref="BuildingView.InSight"/> for whether it is in sight now.</summary>
        public bool TryGet(int id, out BuildingView view)
        {
            if (!views.TryGetValue(id, out view)) return false;
            if (view == null || view.Known || !FogOfWar.On) return true;
            view = null;
            return false;
        }

        /// <summary>The building's view whatever the fog says (replays and cutscenes, which play without it).</summary>
        public bool TryGetAny(int id, out BuildingView view) { return views.TryGetValue(id, out view); }

        /// <summary>The building's view if it is in the viewer's sight now: for bars, badges and clicks.</summary>
        public bool TryGetSeen(int id, out BuildingView view) { return TryGet(id, out view) && view != null && view.InSight; }

        // Fog of war: buildings that fell out of sight, still standing as the viewer last saw them until somebody looks.
        readonly List<BuildingView> remembered = new List<BuildingView>();

        /// <summary>Enemy buildings that are gone, which the viewer does not know yet (for the minimap).</summary>
        public List<BuildingView> Remembered { get { return remembered; } }

        // The fog went on or off: without it everything shows as it is, and nothing is remembered.
        void OnFog()
        {
            if (!ReferenceEquals(runner.Match, racesOf)) return; // these are the last match's: Rebuild follows
            if (!FogOfWar.On)
            {
                foreach (var v in views.Values) if (v != null) { v.InSight = true; if (!v.gameObject.activeSelf) v.gameObject.SetActive(true); }
                for (int i = 0; i < remembered.Count; i++) if (remembered[i] != null) remembered[i].gameObject.SetActive(false);
            }
            else
            {
                foreach (var v in views.Values) if (v != null && !v.Known) { if (runner.Match.Defs.buildings[v.Def].laneTier > 0) v.Known = true; else v.gameObject.SetActive(false); } // a hall or lane tower is no news
                for (int i = 0; i < remembered.Count; i++) if (remembered[i] != null) remembered[i].gameObject.SetActive(true);
            }
            shownDirty = true;
            Sync();
        }

        // Whether this building is in sight, kept on its view; one seen for the first time appears.
        static bool Look(BuildingView view, Building b, BuildingDef def)
        {
            view.InSight = FogOfWar.SeesBuilding(b, def);
            // What shows while the fog is off (a cutscene) is not known for that once it is back.
            if (view.InSight && FogOfWar.On) { view.Known = view.Scouted = true; FogOfWar.Found.Add(b.Id); }
            if (view.InSight && !view.gameObject.activeSelf) view.gameObject.SetActive(true);
            return view.InSight;
        }

        // As it stood when the match began: finished, sound, at its first level, no lights on.
        static readonly Building startOf = new Building();

        static void StartLook(BuildingView view, Building b, BuildingDef def)
        {
            startOf.Id = b.Id; startOf.Owner = b.Owner; startOf.Def = b.Def; startOf.Origin = b.Origin; startOf.Lane = b.Lane;
            startOf.Hp = def.hp; startOf.Complete = true; startOf.BuildProgress = def.buildTicks;
            view.Level = 1;
            view.Apply(startOf, def, def.hp, def.hp, false);
            view.AsStart = true;
        }

        void Recall()
        {
            for (int i = remembered.Count - 1; i >= 0; i--)
            {
                var r = remembered[i];
                if (r != null && !FogOfWar.SeesAny(r.transform.localPosition, r.Parts.Footprint)) continue;
                if (r != null) Destroy(r.gameObject);
                remembered.RemoveAt(i);
                shownDirty = true;
            }
        }

        /// <summary>Draws every building again (a faction skin was forced, a test).</summary>
        public void Redraw() { Rebuild(); }

        void Rebuild()
        {
            foreach (var v in views.Values) if (v != null) Destroy(v.gameObject);
            orders.Clear();
            views.Clear();
            seenAt.Clear();
            foreach (var r in ruins) if (r != null) r.Clear();
            ruins.Clear();
            foreach (var r in remembered) if (r != null) r.Clear();
            remembered.Clear();
            shownDirty = true;
            Sync();
        }

        // Races round: each side's people, told to the models once per match and before its first building is drawn
        // (this may run before UnitViews does the same; the call is idempotent). Null when the match has no races.
        Match racesOf;

        static string[] RaceIds(Match m)
        {
            var s = m.State;
            if (s.Races == null || s.Races.Length == 0) return null;
            var ids = new string[s.Races.Length];
            for (int p = 0; p < ids.Length; p++) { var def = RaceSystem.Def(s, m.Defs, p); ids[p] = def != null ? def.id : ""; }
            return ids;
        }

        // Which make of models is on the ground (see PlaceholderModels.DrawsCloseUp).
        bool closeUp;

        // Models not made yet, for buildings a player has just begun or changed: made one step a frame, in a frame with no
        // rules tick, and shown a moment later. A finished building with no figure yet does not wait.
        struct Order { public string Id, Skin; public int Owner, Look; }
        readonly List<Order> orders = new List<Order>();
        int tickFrame, ordersWait;

        bool Ordered(Building b, int tier, bool worn)
        {
            var s = runner.Match.State;
            var o = new Order { Id = ModelOf(b, tier, worn), Owner = b.Owner, Skin = FactionLook.Of(s, b.Owner), Look = LookOf(b) };
            if (PlaceholderModels.BuildingMade(o.Id, o.Owner, o.Skin, o.Look)) return false;
            for (int i = 0; i < orders.Count; i++) if (orders[i].Id == o.Id && orders[i].Owner == o.Owner && orders[i].Look == o.Look) return true;
            orders.Add(o);
            return true;
        }

        int LookOf(Building b) { var def = runner.Match.Defs.buildings[b.Def]; return PlaceholderModels.LookAt(b.Origin.X, b.Origin.Y, def.width, def.height); }

        string ModelOf(Building b, int tier, bool worn) { return tier > 0 ? PlaceholderModels.HallModel(tier) : LandView.Look(runner.Match.Defs, b.Def, worn); }

        void LateUpdate()
        {
            if (orders.Count == 0) { ordersWait = 0; return; }
            if (tickFrame == Time.frameCount && ordersWait++ < 3) return;
            ordersWait = 0;
            var o = orders[0];
            if (PlaceholderModels.MakeBuilding(o.Id, o.Owner, o.Skin, o.Look)) orders.RemoveAt(0);
        }

        void Tick()
        {
            tickFrame = Time.frameCount;
            long t0 = PerfProbe.Begin();
            Sync();
            PerfProbe.EndNamed("BuildingViews.Sync", t0);
        }

        void Sync()
        {
            if (closeUp != PlaceholderModels.DrawsCloseUp)
            {
                closeUp = PlaceholderModels.DrawsCloseUp;
                if (views.Count > 0) { Rebuild(); return; }
            }
            var m = runner.Match;
            if (m == null) return;
            var s = m.State;
            var d = m.Defs;
            if (!ReferenceEquals(m, racesOf)) { racesOf = m; PlaceholderModels.SetRaces(RaceIds(m)); }
            // The build board: a town's build dresses its buildings (PlaceholderModels.BoardLooks); a new look orders new models.
            for (int p = 0; p < s.Players.Length; p++) PlaceholderModels.SetBoardLook(p, BuildBoard.Look(s, d, p), TownTech.HallTier(s, p));
            stamp++;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Hp <= 0) continue;
                var def = d.buildings[b.Def];
                int links = 0, gateLinks = 0, wallLevel = 0;
                // Fog of war: out of sight it stands as last seen.
                if (views.TryGetValue(b.Id, out var known) && known != null && !Look(known, b, def) && known.Known)
                {
                    if (!known.Scouted && !known.AsStart) StartLook(known, b, def);
                    seenAt[b.Id] = stamp;
                    continue;
                }
                bool piece = Walls.IsPieceDef(s, b.Def);
                if (piece) links = Links(s, b, out gateLinks, out wallLevel);
                // The hall is rebuilt in boards, then in brick, as its town grows (PlaceholderModels.HallModel).
                int tier = def.id == Placement.TownHallId ? TownTech.HallTier(s, b.Owner) : 0;
                string dress = piece ? null : PlaceholderModels.BoardLookOf(b.Owner);
                int grown = dress == null || tier > 0 ? 1 : PlaceholderModels.BoardLevelOf(b.Owner, def.id);
                if (!piece && (known != null ? known.Def != b.Def || known.Tier != tier || known.BoardLook != dress || known.BoardLevel != grown : !b.Complete) && Ordered(b, tier, known != null && known.Worn))
                {
                    if (known != null) seenAt[b.Id] = stamp; // it stands as it was until the new one is made
                    continue;
                }
                if (views.TryGetValue(b.Id, out var view) && view != null && piece
                    && (view.Links != links || view.GateLinks != gateLinks || view.WallLevel != wallLevel))
                {
                    // Wall-edge round: a neighbour rose or fell, or the wall was upgraded: the section redraws its joins.
                    Destroy(view.gameObject);
                    views.Remove(b.Id);
                    view = null;
                    shownDirty = true;
                }
                if (views.TryGetValue(b.Id, out view) && view != null && view.Def != b.Def)
                {
                    // An upgraded tower: draw the new model.
                    Destroy(view.gameObject);
                    views.Remove(b.Id);
                    view = null;
                    shownDirty = true;
                }
                // A camp whose site is used up is drawn boarded up, a homestead as its field; asked once a second.
                bool worn = view != null ? view.Worn : LandView.Worn(s, d, b);
                if (view != null && s.Tick >= view.WornAt)
                {
                    worn = LandView.Worn(s, d, b);
                    if (worn != view.Worn && Ordered(b, tier, worn)) worn = view.Worn; // asked again next tick
                    else view.WornAt = s.Tick + 10;
                }
                bool rebuilt = view != null && (view.Tier != tier || view.Worn != worn || view.BoardLook != dress || view.BoardLevel != grown);
                if (rebuilt)
                {
                    Destroy(view.gameObject);
                    views.Remove(b.Id);
                    view = null;
                    shownDirty = true;
                }
                if (view == null)
                {
                    views.Remove(b.Id);
                    view = Create(b, def, piece, links, gateLinks, wallLevel, tier, worn);
                    if (rebuilt && effects != null) effects.Dust(view.transform.position, 1.4f, 12);
                    views.Add(b.Id, view);
                    if (!Look(view, b, def))
                    {
                        if (FogOfWar.Found.Contains(b.Id)) view.Known = view.Scouted = true; // found before (a loaded match, new models): it shows as it is now
                        else if (def.laneTier > 0)
                        {
                            // What every match starts with is no news: it stands there, as it did at the start.
                            view.Known = true;
                            StartLook(view, b, def);
                            seenAt[b.Id] = stamp;
                            continue;
                        }
                        else view.gameObject.SetActive(false);
                    }
                    shownDirty = true;
                }
                seenAt[b.Id] = stamp;
                view.AsStart = false;
                // Levels show as a slightly bigger building; a hall's tier is its own model.
                view.Level = tier > 0 ? 1 : TownTech.Level(s, b);
                int left = Demolition.TicksLeft(s, b.Id); // demolish: the building comes down under its scaffold
                view.Teardown = left <= 0 ? 0f : Mathf.Clamp01(1f - left / (float)Demolition.TeardownTicks(d));
                if (view.Apply(b, def, b.Hp, TownTech.MaxHp(s, d, b), TownLife.Detail != GraphicsQuality.Level.Low && TownClutter.Hearth(b, def)) && effects != null)
                    effects.Dust(view.transform.position, 0.9f, 8);
                if (!piece) LayWalk(view, s, d, b, def);
                if (def.towerDamage > 0 && b.Complete)
                {
                    // The gun follows the rule the tower shoots by, every tick, and fires from its muzzle.
                    int target = view.Life != null && view.Life.Turret != null ? CombatSystem.TowerTarget(s, d, b) : -1;
                    if (target >= 0) view.AimAt(WorldGround.On(WorldSpace.FromMilli(s.Units[target].Pos)) + Vector3.up * 0.4f);
                    if (view.Fired(b)) TowerShot(s, d, b, def, view);
                }
            }

            stale.Clear();
            foreach (var kv in seenAt) if (kv.Value != stamp) stale.Add(kv.Key);
            for (int i = 0; i < stale.Count; i++)
            {
                int id = stale[i];
                if (views.TryGetValue(id, out var view) && view != null)
                {
                    if (view.InSight || !FogOfWar.On) { view.Collapse(effects); ruins.Add(view); }
                    // Out of sight: it stands in memory until somebody looks. A lane tower's fall is told to both sides.
                    else if (view.Known && d.buildings[view.Def].id != Placement.TownHallId && d.buildings[view.Def].laneTier > 0) { view.Collapse(null); ruins.Add(view); }
                    else if (view.Known) remembered.Add(view);
                    else Destroy(view.gameObject);
                }
                views.Remove(id);
                seenAt.Remove(id);
                shownDirty = true;
            }
            if (remembered.Count > 0 && FogOfWar.On) Recall();
        }

        // ---- The street between the buildings (PlaceholderModels.Boardwalk): looks only, the rules never hear of it. ----

        // Lays this building's boardwalk again when the town round it has changed: it joins two fronts in line, up to two
        // tiles apart, over open ground.
        void LayWalk(BuildingView view, MatchState s, GameDefs d, Building b, BuildingDef def)
        {
            bool off = !b.Complete || def.towerDamage > 0 || TownLife.Detail == GraphicsQuality.Level.Low;
            int seen = off ? -2 : s.Occupancy.Version * 2 + (s.Buildings.Count & 1);
            if (seen == view.WalkSeen) return;
            view.WalkSeen = seen;
            int walk = -1;
            if (!off)
            {
                int x = b.Origin.X, y = b.Origin.Y;
                for (int gap = 0; gap <= 2; gap++)
                {
                    int nx = x + def.width + gap;
                    int id = s.Map.InBounds(nx, y) ? s.Occupancy.BuildingAt(new TilePos(nx, y)) : 0;
                    if (id == 0) { if (!OpenTile(s, nx, y)) break; continue; }
                    for (int i = 0; i < s.Buildings.Count; i++)
                    {
                        var o = s.Buildings[i];
                        if (o.Id != id) continue;
                        if (o.Owner == b.Owner && o.Origin.Y == y && d.buildings[o.Def].towerDamage <= 0 && !Walls.IsPieceDef(s, o.Def)) walk = gap;
                        break;
                    }
                    break;
                }
            }
            if (walk == view.WalkGap) return;
            view.WalkGap = walk;
            if (view.Walk != null) Destroy(view.Walk);
            view.Walk = walk < 0 ? null : PlaceholderModels.WalkTo(view.transform, new Vector2(def.width, def.height), walk, b.Id, FactionLook.Of(s, b.Owner));
        }

        static bool OpenTile(MatchState s, int x, int y)
        {
            if (!s.Map.InBounds(x, y) || s.Occupancy.BuildingAt(new TilePos(x, y)) != 0) return false;
            var t = s.Map.At(x, y);
            return t == Sim.Terrain.Grass || t == Sim.Terrain.Dirt;
        }

        BuildingView Create(Building b, BuildingDef def, bool piece, int links, int gateLinks, int wallLevel, int tier, bool worn)
        {
            var s = runner.Match.State;
            string skin = FactionLook.Of(s, b.Owner);
            var go = piece ? PlaceholderModels.WallSection(Walls.IsGateDef(s, b.Def), b.Owner, links, gateLinks, wallLevel, skin)
                : PlaceholderModels.Building(ModelOf(b, tier, worn), b.Owner, skin, LookOf(b));
            go.name = def.id + " #" + b.Id;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = WorldSpace.FootprintCenter(b.Origin, def.width, def.height);
            // A new building on the spot clears the rubble lying there.
            var c = go.transform.localPosition;
            for (int i = ruins.Count - 1; i >= 0; i--)
            {
                var r = ruins[i];
                if (r == null) { ruins.RemoveAt(i); continue; }
                var rp = r.transform.localPosition;
                if (Mathf.Abs(rp.x - c.x) * 2f < def.width + r.Parts.Footprint.x && Mathf.Abs(rp.z - c.z) * 2f < def.height + r.Parts.Footprint.y)
                {
                    r.Clear();
                    ruins.RemoveAt(i);
                }
            }
            var view = go.AddComponent<BuildingView>();
            view.Init(b.Id, b.Owner, b.Def, go.GetComponent<ModelParts>());
            view.Links = links; view.GateLinks = gateLinks; view.WallLevel = wallLevel; view.Tier = tier;
            // Nobody in a frontier town built to a line: each house stands a degree or so off it (not towers, whose guns aim).
            if (!piece && def.towerDamage <= 0) view.Turn = (Noise.Hash(b.Id, 7, 71) - 0.5f) * 3f;
            if (!piece) view.KeepEdge();
            view.Worn = worn; view.WornAt = s.Tick + 10 + b.Id % 10;
            view.BoardLook = piece ? null : PlaceholderModels.BoardLookOf(b.Owner);
            view.BoardLevel = view.BoardLook == null || tier > 0 ? 1 : PlaceholderModels.BoardLevelOf(b.Owner, def.id);
            if (map == null) map = FindAnyObjectByType<MapView>();
            if (map != null) map.BuiltOn(b.Origin, def.width, def.height);
            return view;
        }

        // Wall-edge round: the directions a wall or gate joins (PlaceholderModels.WallSection): a neighbouring piece of
        // the same owner, or a building the owner's Town Wall line runs through (a lane tower on it). A diagonal joins
        // only where neither side of that corner does, so the chamfer reads as one run and an L as a corner.
        static readonly int[] LinkX = { 1, 0, -1, 0, 1, -1, -1, 1 }, LinkY = { 0, 1, 0, -1, 1, 1, -1, -1 };
        static readonly int[] DiagA = { 0, 2, 2, 0 }, DiagB = { 1, 1, 3, 3 };
        readonly HashSet<long>[] ringTiles = { new HashSet<long>(), new HashSet<long>(), new HashSet<long>(), new HashSet<long>(), new HashSet<long>() };
        readonly FortSide[] ringSide = new FortSide[Sides.MaxSeats];
        readonly int[] ringCount = { -1, -1, -1, -1, -1 };

        int Links(MatchState s, Building b, out int gateLinks, out int level)
        {
            gateLinks = 0;
            var f = FortSystem.Side(s, b.Owner);
            level = f != null ? f.Level : 0;
            int o = b.Owner;
            bool town = level > 0 && f.Ring.Count > 0 && o >= 0 && o < ringSide.Length;
            if (town && (f != ringSide[o] || f.Ring.Count != ringCount[o]))
            {
                ringTiles[o].Clear();
                foreach (var t in f.Ring) ringTiles[o].Add(((long)t.X << 32) | (uint)t.Y);
                ringSide[o] = f; ringCount[o] = f.Ring.Count;
            }
            int links = 0;
            for (int k = 0; k < 8; k++)
            {
                int x = b.Origin.X + LinkX[k], y = b.Origin.Y + LinkY[k];
                byte kind = Walls.KindAt(s, x, y);
                bool join = kind != Walls.None && Walls.OwnerAt(s, x, y) == b.Owner;
                if (!join && town && s.Map.InBounds(x, y) && s.Occupancy.BuildingAt(new TilePos(x, y)) != 0
                    && ringTiles[o].Contains(((long)x << 32) | (uint)y)) join = true;
                if (join && k >= 4 && ((links & (1 << DiagA[k - 4])) != 0 || (links & (1 << DiagB[k - 4])) != 0)) join = false;
                if (!join) continue;
                links |= 1 << k;
                if (kind == Walls.GatePiece) gateLinks |= 1 << k;
            }
            return links;
        }

        // The sim does not record a tower's target; ask the same rule it shoots by (CombatSystem.TowerTarget).
        void TowerShot(MatchState s, GameDefs d, Building b, BuildingDef def, BuildingView view)
        {
            if (effects == null) return;
            int target = CombatSystem.TowerTarget(s, d, b);
            if (target < 0) return;
            var aim = WorldGround.On(WorldSpace.FromMilli(s.Units[target].Pos)) + Vector3.up * 0.4f;
            view.AimAt(aim);
            bool gun = view.Life != null && view.Life.Turret != null;
            var top = view.Muzzle;
            // A muzzle flash and a puff of powder smoke at the gun's mouth.
            bool leaps = CombatSystem.Splashes(s, d, b);
            effects.Spark(top, gun ? 0.45f : 0.55f, leaps ? Palette.Electric : Palette.Flash);
            if (gun && TownLife.Detail != GraphicsQuality.Level.Low) effects.Dust(top, 0.25f, 2);
            if (leaps) effects.Shot(top + Vector3.up * 0.3f, aim, CombatEffects.Kind.Arc, Palette.Electric);
            else effects.Shot(top, aim, CombatEffects.Kind.Bullet, Palette.Flash);
        }
    }
}
