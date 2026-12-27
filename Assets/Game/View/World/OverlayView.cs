using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Map overlays: the human's build-zone boundary, capture-point flagpoles that take their owner's colour with a
    /// capture progress ring, health bars over damaged units and buildings (finished or not), a generator's power area
    /// while a generator is selected or being placed, the reach of a radius synergy while placing, outlines of the
    /// human builder's queued sites, and the human's current target: a pulsing marker with a faint dashed line to it
    /// from the town hall. Marks of the ground show only while the player needs them (<see cref="MarkNeeds"/>): the
    /// zone while building, a building's reach while it is selected, hovered, placed or (an enemy's) attacked by the
    /// picked hero, the way to the target when a wave sets out. The capture points and their progress always show.
    /// </summary>
    public sealed class OverlayView : MonoBehaviour
    {
        /// <summary>The building the player has selected (0 for none). A generator shows its power area.</summary>
        public int SelectedBuildingId;
        /// <summary>A building that needs power is being placed: how far the player's Generators reach shows.</summary>
        public bool ShowGenerators;
        /// <summary>The core game: the buildings selected together (see PlacementController.Group), outlined.</summary>
        public System.Collections.Generic.List<int> SelectedGroup;

        // The buildings lit up now (the town board's card under the pointer, the tower asked about), and their pieces.
        readonly List<int> lit = new List<int>();
        readonly List<MeshFilter> litPieces = new List<MeshFilter>();
        Material litMaterial;
        Color litColour;

        /// <summary>The buildings lit up now.</summary>
        public IReadOnlyList<int> Lit { get { return lit; } }

        /// <summary>Lights up these buildings, each washed in gold with its ground marked; null or none puts it out.</summary>
        public void Light(List<int> ids) { Light(ids, new Color(1f, 0.78f, 0.25f)); }

        public void Light(List<int> ids, Color colour)
        {
            litColour = colour;
            bool same = lit.Count == (ids != null ? ids.Count : 0);
            for (int i = 0; same && i < lit.Count; i++) same = lit[i] == ids[i];
            if (same) return;
            lit.Clear();
            litPieces.Clear();
            if (ids == null) return;
            lit.AddRange(ids);
            foreach (int id in lit)
                if (buildings.TryGet(id, out var view) && view != null) litPieces.AddRange(view.GetComponentsInChildren<MeshFilter>());
        }

        void DrawLit(MatchState s, GameDefs d)
        {
            if (lit.Count == 0) return;
            if (litMaterial == null)
            {
                litMaterial = new Material(ViewArt.Require().Overlay) { name = "Lit building (runtime)", renderQueue = 3005 };
                litMaterial.SetFloat("_UseVertexColor", 0f);
                litMaterial.SetFloat("_Cull", (float)CullMode.Back);
            }
            float beat = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f);
            litMaterial.SetColor("_Color", new Color(litColour.r, litColour.g, litColour.b, 0.26f + 0.22f * beat));
            var how = new RenderParams(litMaterial) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
            var nearer = Matrix4x4.Translate(-cam.transform.forward * 0.03f); // before the building itself, not in it
            foreach (var piece in litPieces)
            {
                if (piece == null || piece.sharedMesh == null || !piece.gameObject.activeInHierarchy) continue;
                for (int k = 0; k < piece.sharedMesh.subMeshCount; k++) Graphics.RenderMesh(how, piece.sharedMesh, k, nearer * piece.transform.localToWorldMatrix);
            }
            var edge = (Color32)Color.Lerp(litColour, Color.white, 0.15f);
            foreach (var b in s.Buildings)
            {
                if (!lit.Contains(b.Id)) continue;
                var def = d.buildings[b.Def];
                Outline(b.Origin.X - 0.1f, b.Origin.Y - 0.1f, b.Origin.X + def.width + 0.1f, b.Origin.Y + def.height + 0.1f, 0.07f, 0.16f, edge);
            }
        }

        void OnDestroy() { if (litMaterial != null) Destroy(litMaterial); }

        MatchRunner runner;
        UnitViews units;
        BuildingViews buildings;
        QuadBatch zone, overlay;
        MarkNeeds needs;
        Transform pointRoot;
        MeshFilter[] pointFlags = new MeshFilter[0];
        int[] pointShownOwner = new int[0];
        Camera cam;
        bool previewPower, previewReach;
        TilePos previewOrigin, reachOrigin;
        int previewW, previewH, previewRadius, reachW, reachH, reachRadius;

        void Awake()
        {
            runner = GetComponent<MatchRunner>();
            units = GetComponent<UnitViews>();
            buildings = GetComponent<BuildingViews>();
            needs = MarkNeeds.On(gameObject);
            var art = ViewArt.Require();
            zone = new QuadBatch("Build zone", transform, art.Overlay, MarkNeeds.Layer);
            overlay = new QuadBatch("Overlay", transform, art.Overlay, MarkNeeds.Layer);
            zone.Fade(0f);
        }

        void OnEnable() { runner.MatchStarted += Rebuild; }

        void OnDisable() { runner.MatchStarted -= Rebuild; }

        void Start() { if (pointRoot == null) Rebuild(); }

        /// <summary>Shows the power area a generator of this footprint and radius would have at origin (while placing).</summary>
        public void ShowPowerArea(TilePos origin, int width, int height, int radius)
        {
            previewPower = true;
            previewOrigin = origin; previewW = width; previewH = height; previewRadius = radius;
        }

        public void HidePowerArea() { previewPower = false; }

        /// <summary>Shows how far a radius synergy of a building placed at origin would reach (while placing).</summary>
        public void ShowReachArea(TilePos origin, int width, int height, int radius)
        {
            previewReach = true;
            reachOrigin = origin; reachW = width; reachH = height; reachRadius = radius;
        }

        public void HideReachArea() { previewReach = false; }

        // Town-wall round: the range ring of a tower being placed.
        bool previewRange;
        TilePos rangeOrigin;
        int rangeW, rangeH, rangeMilli;

        /// <summary>Shows the reach of a tower of this footprint and range (milli-tiles) placed at origin (while placing).</summary>
        public void ShowRangeRing(TilePos origin, int width, int height, int range)
        {
            previewRange = true;
            rangeOrigin = origin; rangeW = width; rangeH = height; rangeMilli = range;
        }

        public void HideRangeRing() { previewRange = false; }

        /// <summary>Shows where the Town Wall runs: a building being placed is refused because it would stand on that line.</summary>
        public bool ShowWallLine;
        List<KeyValuePair<TilePos, bool>> wallLine; // the line of a wall not bought yet, worked out when first shown

        /// <summary>Whether a placement range ring is showing (for tests).</summary>
        public bool RangeRingShown { get { return previewRange; } }

        void Rebuild()
        {
            var m = runner.Match;
            if (m == null) return;
            SelectedBuildingId = 0;
            Light(null);
            ShowGenerators = false;
            previewPower = false;
            previewReach = false;
            previewRange = false;
            ShowWallLine = false;
            BuildZone(m, runner.HumanPlayer);
            BuildPoints(m);
        }

        float zoneWidth = 0.075f;
        int zoneShape; // land round: the shape of the town the rope was laid for

        void BuildZone(Match m, int player)
        {
            // The outline follows the zone's tile edges exactly: a rope line where an inside tile meets an outside one,
            // with a survey stake at every few corners.
            var s = m.State;
            var map = s.Map;
            zoneShape = TownGrowth.Shape(s, m.Defs, player);
            wallLine = null;
            var rope = (Color32)WithAlpha(Palette.ZoneRope, 0.85f);
            zone.Begin();
            const float y = 0.035f;
            float w = zoneWidth;
            // No town reaches further from its hall's corner than this.
            var hall = map.TownHalls[player];
            int reach = TownGrowth.Radius(s, m.Defs, player) + 8;
            for (int ty = Mathf.Max(0, hall.Y - reach); ty < Mathf.Min(map.Height, hall.Y + reach + 1); ty++)
                for (int tx = Mathf.Max(0, hall.X - reach); tx < Mathf.Min(map.Width, hall.X + reach + 1); tx++)
                {
                    if (!Placement.InZone(s, m.Defs, player, new TilePos(tx, ty))) continue;
                    if (!Inside(m, player, tx - 1, ty)) Dash(new Vector3(tx, y, ty), new Vector3(tx, y, ty + 1), w, rope);
                    if (!Inside(m, player, tx + 1, ty)) Dash(new Vector3(tx + 1, y, ty), new Vector3(tx + 1, y, ty + 1), w, rope);
                    if (!Inside(m, player, tx, ty - 1)) Dash(new Vector3(tx, y, ty), new Vector3(tx + 1, y, ty), w, rope);
                    if (!Inside(m, player, tx, ty + 1)) Dash(new Vector3(tx, y, ty + 1), new Vector3(tx + 1, y, ty + 1), w, rope);
                }
            zone.End();
        }

        // One dash per tile edge, so the boundary reads as a surveyor's dashed line; from high up one whole line.
        void Dash(Vector3 a, Vector3 b, float width, Color32 color)
        {
            var gap = zoneWidth >= 0.2f ? Vector3.zero : (b - a) * 0.14f;
            zone.GroundLine(a + gap, b - gap, width, color);
        }

        static bool Inside(Match m, int player, int x, int y)
        {
            return m.State.Map.InBounds(x, y) && Placement.InZone(m.State, m.Defs, player, new TilePos(x, y));
        }

        void BuildPoints(Match m)
        {
            if (pointRoot != null) Destroy(pointRoot.gameObject);
            pointRoot = new GameObject("Capture points").transform;
            pointRoot.SetParent(transform, false);
            var points = m.State.Points;
            pointFlags = new MeshFilter[points.Length];
            pointShownOwner = new int[points.Length];
            float radius = m.Defs.rules.capturePointRadius;
            for (int i = 0; i < points.Length; i++)
            {
                var go = PlaceholderModels.CapturePoint(radius);
                go.transform.SetParent(pointRoot, false);
                go.transform.localPosition = WorldSpace.TileCenter(points[i].Pos);
                var parts = go.GetComponent<ModelParts>();
                pointFlags[i] = parts.Flags.Length > 0 ? parts.Flags[0].GetComponent<MeshFilter>() : null;
                pointShownOwner[i] = -1;
            }
        }

        void LateUpdate()
        {
            var m = runner.Match;
            if (m == null) return;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            var s = m.State;
            var d = m.Defs;
            // The higher the camera, the wider the line, so it looks as wide from anywhere.
            float wide = Mathf.Clamp(Mathf.Round(cam.transform.position.y / 8f) * 0.05f, 0.1f, 0.4f);
            if (zoneShape != TownGrowth.Shape(s, d, runner.HumanPlayer) || wide != zoneWidth) { zoneWidth = wide; BuildZone(m, runner.HumanPlayer); }
            var right = cam.transform.right;
            var up = cam.transform.up;
            zone.Fade(needs.Zone);
            overlay.Begin();

            for (int i = 0; i < s.Points.Length && i < pointFlags.Length; i++)
            {
                var c = s.Points[i];
                if (pointFlags[i] != null && pointShownOwner[i] != c.Owner)
                {
                    pointFlags[i].sharedMesh = PlaceholderModels.FlagMeshFor(c.Owner);
                    pointShownOwner[i] = c.Owner;
                }
                var center = WorldSpace.TileCenter(c.Pos) + Vector3.up * 0.05f;
                float r = d.rules.capturePointRadius + 0.6f;
                Arc(center, r, 1f, 0.12f, WithAlpha(c.Owner >= 0 ? Palette.Team(c.Owner) : Palette.ZoneRope, c.Owner >= 0 ? 0.55f : 0.25f));
                if (c.Capturer >= 0 && c.Progress > 0)
                    Arc(center, r + 0.2f, c.Progress / (float)Mathf.Max(1, d.rules.captureTicks), 0.22f, WithAlpha(Palette.Team(c.Capturer), 0.95f));
            }

            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                // Heroes have HeroBars; everyone else's shows once it is hurt, the Thunderbird's (wide) always.
                if (u.IsHero || u.MaxHp <= 0) continue;
                bool boss = Camps.IsBossUnit(s, d, u);
                if (u.Hp >= u.MaxHp && !boss) continue;
                if (!units.TryGet(u.Id, out var v)) continue;
                var top = v.transform.position + Vector3.up * (v.Parts.Height + 0.25f);
                Bar(top, boss ? 1.2f : 0.32f, boss ? 0.1f : 0.05f, u.Hp / (float)u.MaxHp, u.Owner, right, up, boss ? u.MaxHp : 0);
            }

            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                var def = d.buildings[b.Def];
                // An unfinished site is damaged when it has less than the hp its build progress gives it.
                if (FortSystem.IsTownWallSection(s, d, b)) continue; // wall-edge round: one bar for the whole wall, below
                int full = b.Complete ? TownTech.MaxHp(s, d, b) : BuiltHp(def, b.BuildProgress);
                if (b.Hp >= full || b.Hp <= 0) continue;
                if (!buildings.TryGetSeen(b.Id, out var v)) continue;
                var top = v.transform.position + Vector3.up * (v.Parts.Height + 0.35f);
                Bar(top, 0.35f * def.width, 0.08f, b.Hp / (float)full, b.Owner, right, up, full);
            }

            TownWalls(m, right, up);

            Reaches(s, d);

            if (SelectedBuildingId != 0 || ShowGenerators)
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (b.Id != SelectedBuildingId && !(ShowGenerators && b.Owner == runner.HumanPlayer)) continue;
                    var def = d.buildings[b.Def];
                    if (def.powerRadius > 0) PowerArea(b.Origin, def.width, def.height, def.powerRadius);
                    if (b.Id == SelectedBuildingId && BattleFrost.IsFire(d, b.Def)) Square(b.Origin, def.width, def.height, BattleTwists.Rules(d).fireRadius, Palette.Reach, 0.06f);
                }
            // The core game: the buildings selected together, each outlined on the ground.
            if (SelectedGroup != null && SelectedGroup.Count > 1)
            {
                var edge = (Color32)new Color(1f, 0.86f, 0.42f, 0.95f);
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (!SelectedGroup.Contains(b.Id)) continue;
                    var def = d.buildings[b.Def];
                    Outline(b.Origin.X - 0.2f, b.Origin.Y - 0.2f, b.Origin.X + def.width + 0.2f, b.Origin.Y + def.height + 0.2f, 0.07f, 0.16f, edge);
                }
            }
            DrawLit(s, d);
            if (previewPower) PowerArea(previewOrigin, previewW, previewH, previewRadius);
            if (previewReach) Square(reachOrigin, reachW, reachH, reachRadius, Palette.Reach, 0.06f);
            if (previewRange) RangeRing(rangeOrigin, rangeW, rangeH, rangeMilli / (float)Geo.Tile, WithAlpha(Palette.Team(runner.HumanPlayer), 0.7f), false);
            QueuedSites(m, runner.HumanPlayer);
            Target(m, runner.HumanPlayer);

            overlay.End();
        }

        // Whose reach is fading in or out now: a few at most (the selected, the hovered, the attacked).
        struct Shown { public int Id; public float Alpha; }
        readonly Shown[] reaches = new Shown[6];

        /// <summary>How strongly this building's reach shows now, 0 to 1 (for tests).</summary>
        public float ReachShown(int id)
        {
            for (int i = 0; i < reaches.Length; i++) if (reaches[i].Id == id) return reaches[i].Alpha;
            return 0f;
        }

        // A tower's reach shows while the player looks at that tower: it is selected, or the pointer is on it, or the
        // hero the player picked is attacking it. With the marks set to always show, also for a few seconds after every
        // shot, and an Outpost's all the time.
        void Reaches(MatchState s, GameDefs d)
        {
            int target = needs.HeroTarget;
            Want(SelectedBuildingId); Want(needs.HoveredBuilding); Want(target);
            for (int k = 0; k < reaches.Length; k++)
            {
                int id = reaches[k].Id;
                if (id == 0) continue;
                reaches[k].Alpha = MarkNeeds.Fade(reaches[k].Alpha, id == SelectedBuildingId || id == needs.HoveredBuilding || id == target);
                if (reaches[k].Alpha <= 0f) reaches[k].Id = 0;
            }
            for (int i = 0; i < s.Buildings.Count && !LaneSystem.DeathMarch(s, d); i++) // chained towers reach nobody
            {
                var b = s.Buildings[i];
                var def = d.buildings[b.Def];
                if (def.towerDamage <= 0 || def.towerRange <= 0 || !b.Complete) continue;
                if (FogOfWar.On && !buildings.TryGetSeen(b.Id, out _)) continue;
                bool selected = b.Id == SelectedBuildingId;
                float alpha = ReachShown(b.Id) * (selected ? 0.8f : 0.6f);
                if (GroundMarks.Always)
                {
                    float since = buildings.TryGetSeen(b.Id, out var tv) ? ViewClock.Time - tv.LastShot : 99f;
                    if (since < 3f) alpha = Mathf.Max(alpha, 0.6f * (1f - since / 3f));
                    if (b.Def == FortSystem.OutpostDef(d)) alpha = Mathf.Max(alpha, 0.3f);
                }
                if (alpha <= 0.01f) continue;
                float reach = CombatSystem.TowerReach(s, d, b) / (float)Geo.Tile;
                RangeRing(b.Origin, def.width, def.height, reach, WithAlpha(Palette.Team(b.Owner), alpha), selected);
            }
        }

        void Want(int id)
        {
            if (id == 0) return;
            int free = -1;
            for (int i = 0; i < reaches.Length; i++)
            {
                if (reaches[i].Id == id) return;
                if (reaches[i].Id == 0) free = i;
            }
            if (free >= 0) { reaches[free].Id = id; reaches[free].Alpha = 0f; }
        }

        // Wall-edge round: the Town Wall as one structure. One health bar per wall (over the selected part, else over its
        // first gate, while it is hurt); with any part selected, every section outlined and each breach marked; and,
        // while the pointer is on the wall's buy or upgrade button, where the wall stands (or will stand).
        void TownWalls(Match m, Vector3 right, Vector3 up)
        {
            var s = m.State;
            var d = m.Defs;
            if (!FortSystem.Active(s, d)) return;
            Building selected = null;
            if (SelectedBuildingId != 0)
                foreach (var b in s.Buildings) if (b.Id == SelectedBuildingId) { selected = b; break; }
            if (!FortSystem.IsTownWallSection(s, d, selected)) selected = null;
            for (int p = 0; p < s.Players.Length; p++)
            {
                var f = FortSystem.Side(s, p);
                if (f == null || f.Level == 0 || f.Ring.Count == 0) continue;
                FortSystem.WallHealth(s, d, p, out long hp, out long full, out int breaches);
                bool mine = selected != null && selected.Owner == p;
                if (mine)
                {
                    var team = (Color32)WithAlpha(Palette.Team(p), 0.75f);
                    var hole = (Color32)WithAlpha(Palette.GhostBad, 0.55f);
                    for (int i = 0; i < f.Ring.Count; i++)
                    {
                        var t = f.Ring[i];
                        int id = s.Occupancy.BuildingAt(t);
                        if (id == 0 && i < f.Raise) TileQuad(t, 0.07f, hole);
                        else if (Walls.KindAt(s, t.X, t.Y) != Walls.None && Walls.OwnerAt(s, t.X, t.Y) == p) TileOutline(t, team);
                    }
                }
                if (full <= 0 || (!mine && hp >= full)) continue;
                var at = mine ? selected.Origin : f.Ring[0];
                if (FogOfWar.Hides(p, WorldSpace.TileCenter(at))) continue;
                Bar(WorldSpace.TileCenter(at) + Vector3.up * 2.1f, 1.2f, 0.1f, hp / (float)full, p, right, up, 0);
            }
            string hover = HoverCard.AnchorName;
            if (ShowWallLine || (HoverCard.Open && (hover == "cell-buy-town-wall" || hover == BuildBar.WallButton)))
            {
                int me = runner.HumanPlayer;
                var f = FortSystem.Side(s, me);
                var ok = (Color32)WithAlpha(ShowWallLine ? Palette.GhostBad : Palette.GhostOk, 0.5f);
                var gate = ShowWallLine ? ok : (Color32)WithAlpha(Palette.GoldFleck, 0.75f);
                if (f != null && f.Level > 0 && f.NextTier != 0) // land round: the wall on its way out
                    for (int i = 0; i < f.NextRing.Count; i++) TileQuad(f.NextRing[i], 0.08f, f.NextGate[i] ? gate : ok);
                else if (f != null && f.Level > 0 && f.RingTier >= TownGrowth.Step(s, d, me))
                    for (int i = 0; i < f.Ring.Count; i++) TileQuad(f.Ring[i], 0.08f, f.Gate[i] ? gate : ok);
                else
                    foreach (var kv in wallLine ??= BotWalls.TownWallOutline(s, d, me)) TileQuad(kv.Key, 0.08f, kv.Value ? gate : ok);
            }
        }

        void TileQuad(TilePos t, float y, Color32 c)
        {
            float x0 = t.X + 0.08f, z0 = t.Y + 0.08f, x1 = t.X + 0.92f, z1 = t.Y + 0.92f;
            overlay.Quad(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), c);
        }

        void TileOutline(TilePos t, Color32 c)
        {
            const float y = 0.06f, w = 0.08f;
            float x0 = t.X + 0.04f, z0 = t.Y + 0.04f, x1 = t.X + 0.96f, z1 = t.Y + 0.96f;
            overlay.GroundLine(new Vector3(x0, y, z0), new Vector3(x1, y, z0), w, c);
            overlay.GroundLine(new Vector3(x1, y, z0), new Vector3(x1, y, z1), w, c);
            overlay.GroundLine(new Vector3(x1, y, z1), new Vector3(x0, y, z1), w, c);
            overlay.GroundLine(new Vector3(x0, y, z1), new Vector3(x0, y, z0), w, c);
        }

        void Bar(Vector3 at, float halfWidth, float halfHeight, float fill, int owner, Vector3 right, Vector3 up, int maxHp = 0)
        {
            fill = Mathf.Clamp01(fill);
            var toCam = (cam.transform.position - at).normalized * 0.02f;
            overlay.Billboard(at, right * (halfWidth + 0.03f), up * (halfHeight + 0.03f), WithAlpha(Palette.BarBack, 0.85f));
            var left = at - right * halfWidth;
            overlay.Billboard(left + right * (halfWidth * fill) + toCam, right * (halfWidth * fill), up * halfHeight, Palette.Team(owner));
            // HUD v2 segmented bars: a dark tick every 1000 hp on structures and the Thunderbird.
            if (maxHp <= 1000) return;
            var tick = WithAlpha(Palette.BarBack, 0.9f);
            for (int hp = 1000; hp < maxHp && hp < 40000; hp += 1000)
                overlay.Billboard(left + right * (2f * halfWidth * hp / maxHp) + toCam * 2f, right * 0.012f, up * halfHeight, tick);
        }

        void Arc(Vector3 center, float radius, float fraction, float width, Color color)
        {
            const int segments = 48;
            int n = Mathf.CeilToInt(segments * Mathf.Clamp01(fraction));
            float step = Mathf.PI * 2f / segments;
            var col = (Color32)color;
            for (int i = 0; i < n; i++)
            {
                float a0 = Mathf.PI * 0.5f - i * step;
                float a1 = Mathf.PI * 0.5f - Mathf.Min((i + 1) * step, Mathf.PI * 2f * fraction);
                var p0 = center + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * radius;
                var p1 = center + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * radius;
                overlay.GroundLine(p0, p1, width, col);
            }
        }

        // A tower shoots whatever comes within range of the nearest point of its footprint: a rounded square.
        void RangeRing(TilePos origin, int w, int h, float range, Color color, bool fill)
        {
            const float y = 0.06f;
            const int cornerSegments = 8;
            var col = (Color32)color;
            float x0 = origin.X, z0 = origin.Y, x1 = origin.X + w, z1 = origin.Y + h;
            overlay.GroundLine(new Vector3(x0, y, z0 - range), new Vector3(x1, y, z0 - range), 0.14f, col);
            overlay.GroundLine(new Vector3(x1 + range, y, z0), new Vector3(x1 + range, y, z1), 0.14f, col);
            overlay.GroundLine(new Vector3(x1, y, z1 + range), new Vector3(x0, y, z1 + range), 0.14f, col);
            overlay.GroundLine(new Vector3(x0 - range, y, z1), new Vector3(x0 - range, y, z0), 0.14f, col);
            for (int c = 0; c < 4; c++)
            {
                var corner = new Vector3(c == 0 || c == 3 ? x0 : x1, y, c < 2 ? z0 : z1);
                float start = c == 0 ? Mathf.PI : c == 1 ? Mathf.PI * 1.5f : c == 2 ? 0f : Mathf.PI * 0.5f;
                for (int i = 0; i < cornerSegments; i++)
                {
                    float a0 = start + i * Mathf.PI * 0.5f / cornerSegments, a1 = a0 + Mathf.PI * 0.5f / cornerSegments;
                    overlay.GroundLine(corner + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * range,
                        corner + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * range, 0.14f, col);
                }
            }
            if (!fill) return;
            var f = (Color32)WithAlpha(color, color.a * 0.12f);
            overlay.Quad(new Vector3(x0 - range, y, z0), new Vector3(x0 - range, y, z1), new Vector3(x1 + range, y, z1), new Vector3(x1 + range, y, z0), f);
            overlay.Quad(new Vector3(x0, y, z0 - range), new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z0 - range), f);
            overlay.Quad(new Vector3(x0, y, z1), new Vector3(x0, y, z1 + range), new Vector3(x1, y, z1 + range), new Vector3(x1, y, z1), f);
        }

        // Power reaches every tile within powerRadius of the footprint along both axes: a square around it.
        void PowerArea(TilePos origin, int w, int h, int radius)
        {
            Square(origin, w, h, radius, Palette.Electric, 0.08f);
        }

        // The tiles within radius of the footprint along both axes, the way Modifiers and PowerSystem measure reach.
        void Square(TilePos origin, int w, int h, int radius, Color color, float fillAlpha)
        {
            float x0 = origin.X - radius, z0 = origin.Y - radius, x1 = origin.X + w + radius, z1 = origin.Y + h + radius;
            const float y = 0.05f;
            var edge = (Color32)WithAlpha(color, 0.9f);
            var fill = (Color32)WithAlpha(color, fillAlpha);
            overlay.Quad(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), fill);
            Outline(x0, z0, x1, z1, y, 0.12f, edge);
        }

        void Outline(float x0, float z0, float x1, float z1, float y, float width, Color32 edge)
        {
            overlay.GroundLine(new Vector3(x0, y, z0), new Vector3(x1, y, z0), width, edge);
            overlay.GroundLine(new Vector3(x1, y, z0), new Vector3(x1, y, z1), width, edge);
            overlay.GroundLine(new Vector3(x1, y, z1), new Vector3(x0, y, z1), width, edge);
            overlay.GroundLine(new Vector3(x0, y, z1), new Vector3(x0, y, z0), width, edge);
        }

        // A pale outline round each site still in the builder's queue, faint unless the player is building; the HUD numbers them.
        void QueuedSites(Match m, int player)
        {
            if (player < 0 || player >= m.State.Builders.Length) return;
            var queue = m.State.Builders[player].Queue;
            float near = Mathf.Lerp(0.4f, 1f, needs.Zone);
            var edge = (Color32)WithAlpha(Palette.ZoneRope, 0.85f * near);
            var fill = (Color32)WithAlpha(Palette.ZoneRope, 0.12f * near);
            const float y = 0.06f;
            for (int i = 0; i < queue.Count; i++)
            {
                var o = queue[i];
                var def = m.Defs.buildings[o.Def];
                float x0 = o.Origin.X + 0.06f, z0 = o.Origin.Y + 0.06f, x1 = o.Origin.X + def.width - 0.06f, z1 = o.Origin.Y + def.height - 0.06f;
                overlay.Quad(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), fill);
                Outline(x0, z0, x1, z1, y, 0.08f, edge);
            }
        }

        // A faint dashed line from the player's hall to their target, and a pulsing ring with four ticks on it (just
        // the ring, round the player's own hall, when they defend). Only while the way is asked for (MarkNeeds).
        void Target(Match m, int player)
        {
            float way = needs.Way;
            if (way <= 0.01f) return;
            var s = m.State;
            if (player < 0 || player >= s.Players.Length) return;
            int target = s.Players[player].TargetId;
            var hallDef = m.Defs.buildings[DefIndex.Building(m.Defs, Placement.TownHallId)];
            var from = WorldSpace.FootprintCenter(s.Map.TownHalls[player], hallDef.width, hallDef.height);
            Vector3 to;
            float radius;
            if (target >= 0 && target < s.Points.Length)
            {
                to = WorldSpace.TileCenter(s.Points[target].Pos);
                radius = m.Defs.rules.capturePointRadius + 1.3f;
            }
            else if (target == s.Points.Length && s.Map.TownHalls.Length > 1)
            {
                to = WorldSpace.FootprintCenter(s.Map.TownHalls[Sides.Rival(s, player)], hallDef.width, hallDef.height);
                radius = hallDef.width * 0.5f + 1.6f;
            }
            else if (target == Targets.Home(s))
            {
                // Defend town: the ring goes round the player's own hall, with no line.
                to = from;
                radius = hallDef.width * 0.5f + Defence.GuardRingGap + 1f;
            }
            else return;
            from.y = to.y = 0.07f;

            var color = Palette.Team(player);
            var line = (Color32)WithAlpha(color, 0.5f * way);
            var dir = to - from;
            float length = dir.magnitude - radius - hallDef.width * 0.5f;
            if (length > 1f)
            {
                dir.Normalize();
                var start = from + dir * (hallDef.width * 0.5f + 0.5f);
                const float dash = 0.9f, gap = 0.7f;
                for (float d = 0f; d < length; d += dash + gap)
                    overlay.GroundLine(start + dir * d, start + dir * Mathf.Min(d + dash, length), 0.16f, line);
            }

            float pulse = Mathf.Repeat(ViewClock.Time * 0.6f, 1f);
            Arc(to, radius, 1f, 0.2f, WithAlpha(color, 0.9f * way));
            Arc(to, radius + pulse * 1.4f, 1f, 0.12f, WithAlpha(color, 0.7f * way * (1f - pulse)));
            var tick = (Color32)WithAlpha(color, 0.9f * way);
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                overlay.GroundLine(to + outward * (radius - 0.5f), to + outward * (radius + 0.6f), 0.22f, tick);
            }
        }

        // The sim's build curve (BuilderSystem): max(1, hp * progress / buildTicks).
        static int BuiltHp(BuildingDef def, int progress)
        {
            if (def.buildTicks <= 0) return def.hp;
            long hp = (long)def.hp * progress / def.buildTicks;
            return hp < 1 ? 1 : (int)hp;
        }

        static Color WithAlpha(Color c, float a) { c.a = a; return c; }
    }
}
