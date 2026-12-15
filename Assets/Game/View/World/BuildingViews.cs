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
                if (views.TryGetValue(b.Id, out var view) && view != null && view.Def != b.Def)
                {
                    // An upgraded tower: draw the new model.
                    Destroy(view.gameObject);
                    views.Remove(b.Id);
                    view = null;
                }
                if (view == null)
                {
                    views.Remove(b.Id);
                    view = Create(b, def);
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

        BuildingView Create(Building b, BuildingDef def)
        {
            var go = PlaceholderModels.Building(def.id, b.Owner);
            go.name = def.id + " #" + b.Id;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = WorldSpace.FootprintCenter(b.Origin, def.width, def.height);
            var view = go.AddComponent<BuildingView>();
            view.Init(b.Id, b.Owner, b.Def, go.GetComponent<ModelParts>());
            return view;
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
