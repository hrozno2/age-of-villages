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
        readonly Dictionary<int, BuildingView> views = new Dictionary<int, BuildingView>();
        readonly Dictionary<int, int> seenAt = new Dictionary<int, int>();
        readonly List<int> stale = new List<int>();
        int stamp;

        void Awake()
        {
            runner = GetComponent<MatchRunner>();
            effects = GetComponent<CombatEffects>();
        }

        void OnEnable()
        {
            runner.MatchStarted += Rebuild;
            runner.Ticked += Sync;
        }

        void OnDisable()
        {
            runner.MatchStarted -= Rebuild;
            runner.Ticked -= Sync;
        }

        void Start() { Sync(); }

        public bool TryGet(int id, out BuildingView view) { return views.TryGetValue(id, out view); }

        void Rebuild()
        {
            foreach (var v in views.Values) if (v != null) Destroy(v.gameObject);
            views.Clear();
            seenAt.Clear();
            Sync();
        }

        void Sync()
        {
            var m = runner.Match;
            if (m == null) return;
            var s = m.State;
            var d = m.Defs;
            stamp++;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Hp <= 0) continue;
                var def = d.buildings[b.Def];
                int links = 0, gateLinks = 0, wallLevel = 0;
                bool piece = Walls.IsPieceDef(s, b.Def);
                if (piece) links = Links(s, b, out gateLinks, out wallLevel);
                if (views.TryGetValue(b.Id, out var view) && view != null && piece
                    && (view.Links != links || view.GateLinks != gateLinks || view.WallLevel != wallLevel))
                {
                    // Wall-edge round: a neighbour rose or fell, or the wall was upgraded: the section redraws its joins.
                    Destroy(view.gameObject);
                    views.Remove(b.Id);
                    view = null;
                }
                if (views.TryGetValue(b.Id, out view) && view != null && view.Def != b.Def)
                {
                    // An upgraded tower: draw the new model.
                    Destroy(view.gameObject);
                    views.Remove(b.Id);
                    view = null;
                }
                if (view == null)
                {
                    views.Remove(b.Id);
                    view = Create(b, def, piece, links, gateLinks, wallLevel);
                    views.Add(b.Id, view);
                }
                seenAt[b.Id] = stamp;
                // Levels (and the hall's tier) show as a slightly bigger building.
                view.Level = def.id == Placement.TownHallId ? TownTech.HallTier(s, b.Owner) : TownTech.Level(s, b);
                if (view.Apply(b, def) && effects != null) effects.Dust(view.transform.position, 0.9f, 8);
                if (def.towerDamage > 0 && view.Fired(b)) TowerShot(s, d, b, def, view);
            }

            stale.Clear();
            foreach (var kv in seenAt) if (kv.Value != stamp) stale.Add(kv.Key);
            for (int i = 0; i < stale.Count; i++)
            {
                int id = stale[i];
                if (views.TryGetValue(id, out var view) && view != null)
                {
                    view.Collapse(effects);
                }
                views.Remove(id);
                seenAt.Remove(id);
            }
        }

        BuildingView Create(Building b, BuildingDef def, bool piece, int links, int gateLinks, int wallLevel)
        {
            var go = piece ? PlaceholderModels.WallSection(Walls.IsGateDef(runner.Match.State, b.Def), b.Owner, links, gateLinks, wallLevel)
                : PlaceholderModels.Building(def.id, b.Owner);
            go.name = def.id + " #" + b.Id;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = WorldSpace.FootprintCenter(b.Origin, def.width, def.height);
            var view = go.AddComponent<BuildingView>();
            view.Init(b.Id, b.Owner, b.Def, go.GetComponent<ModelParts>());
            view.Links = links; view.GateLinks = gateLinks; view.WallLevel = wallLevel;
            return view;
        }

        // Wall-edge round: the directions a wall or gate joins (PlaceholderModels.WallSection): a neighbouring piece of
        // the same owner, or a building the owner's Town Wall line runs through (a lane tower on it). A diagonal joins
        // only where neither side of that corner does, so the chamfer reads as one run and an L as a corner.
        static readonly int[] LinkX = { 1, 0, -1, 0, 1, -1, -1, 1 }, LinkY = { 0, 1, 0, -1, 1, 1, -1, -1 };
        static readonly int[] DiagA = { 0, 2, 2, 0 }, DiagB = { 1, 1, 3, 3 };
        readonly HashSet<long>[] ringTiles = { new HashSet<long>(), new HashSet<long>() };
        readonly FortSide[] ringSide = new FortSide[2];
        readonly int[] ringCount = { -1, -1 };

        int Links(MatchState s, Building b, out int gateLinks, out int level)
        {
            gateLinks = 0;
            var f = FortSystem.Side(s, b.Owner);
            level = f != null ? f.Level : 0;
            int o = b.Owner;
            bool town = level > 0 && f.Ring.Count > 0 && o >= 0 && o < 2;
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
            var top = view.transform.position + Vector3.up * (view.Parts.Height * 0.8f);
            effects.Spark(top + Vector3.up * 0.2f, 0.55f, b.Powered ? Palette.Electric : Palette.Flash);
            var aim = WorldGround.On(WorldSpace.FromMilli(s.Units[target].Pos)) + Vector3.up * 0.4f;
            if (b.Powered) effects.Shot(top + Vector3.up * 0.5f, aim, CombatEffects.Kind.Arc, Palette.Electric);
            else effects.Shot(top, aim, CombatEffects.Kind.Bullet, Palette.Flash);
        }
    }
}
