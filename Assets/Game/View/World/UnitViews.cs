using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Keeps one <see cref="UnitView"/> per living unit and one per master builder. Samples positions every tick
    /// so movement can be smoothed with TickAlpha, and spots attacks from each unit's cooldown restarting.
    /// </summary>
    public sealed class UnitViews : MonoBehaviour
    {
        const int MeleeRange = 1500;

        MatchRunner runner;
        BuildingViews buildings;
        CombatEffects effects;
        readonly Dictionary<int, UnitView> views = new Dictionary<int, UnitView>();
        readonly Dictionary<int, int> seenAt = new Dictionary<int, int>();
        readonly List<int> stale = new List<int>();
        readonly List<UnitView> dying = new List<UnitView>();
        UnitView[] builders = new UnitView[0];
        int stamp;

        void Awake()
        {
            runner = GetComponent<MatchRunner>();
            buildings = GetComponent<BuildingViews>();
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

        void Start() { if (builders.Length == 0) Rebuild(); }

        public bool TryGet(int id, out UnitView view) { return views.TryGetValue(id, out view); }

        public UnitView Builder(int player) { return player >= 0 && player < builders.Length ? builders[player] : null; }

        void Rebuild()
        {
            foreach (var v in views.Values) if (v != null) Destroy(v.gameObject);
            for (int i = 0; i < builders.Length; i++) if (builders[i] != null) Destroy(builders[i].gameObject);
            for (int i = 0; i < dying.Count; i++) if (dying[i] != null) Destroy(dying[i].gameObject);
            views.Clear();
            seenAt.Clear();
            dying.Clear();
            var m = runner.Match;
            if (m == null) return;
            var s = m.State;
            builders = new UnitView[s.Builders.Length];
            for (int p = 0; p < s.Builders.Length; p++)
            {
                var go = PlaceholderModels.Unit(PlaceholderModels.BuilderId, p);
                go.name = "Builder " + p;
                go.transform.SetParent(transform, false);
                var view = go.AddComponent<UnitView>();
                view.Init(-1 - p, p, -1, go.GetComponent<ModelParts>(), WorldSpace.FromMilli(s.Builders[p].Pos), 0);
                builders[p] = view;
            }
            Sync();
        }

        void Sync()
        {
            var m = runner.Match;
            if (m == null) return;
            var s = m.State;
            var d = m.Defs;
            stamp++;

            for (int p = 0; p < builders.Length && p < s.Builders.Length; p++)
            {
                var b = s.Builders[p];
                var v = builders[p];
                var at = WorldSpace.FromMilli(b.Pos);
                v.Working = b.Queue.Count > 0 && (at - v.Current).sqrMagnitude < 1e-6f;
                v.Step(at);
            }

            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                var at = WorldSpace.FromMilli(u.Pos);
                if (!views.TryGetValue(u.Id, out var view))
                {
                    view = Create(u, UnitStats.Of(s, d, u).id, at);
                    views.Add(u.Id, view);
                }
                view.Step(at);
                var hero = view.Bars != null ? Teams.Of(s, u) : null;
                if (hero != null)
                {
                    view.Bars.Refresh(hero.Level, u.Hp, u.MaxHp);
                    view.Bars.Stack(StackOf(s, i));
                }
                seenAt[u.Id] = stamp;
                if (u.Cooldown > view.LastCooldown) Attack(u, UnitStats.Of(s, d, u), view);
                view.LastCooldown = u.Cooldown;
            }

            stale.Clear();
            foreach (var kv in seenAt) if (kv.Value != stamp) stale.Add(kv.Key);
            for (int i = 0; i < stale.Count; i++)
            {
                int id = stale[i];
                if (views.TryGetValue(id, out var view) && view != null)
                {
                    view.Die();
                    dying.Add(view);
                    if (effects != null) effects.Dust(view.Current, 0.6f, 5);
                }
                views.Remove(id);
                seenAt.Remove(id);
            }
        }

        // QA 2: heroes standing together each get their level label and bar a row higher than the hero before them
        // (in unit order) within StackRange, so the labels never sit on top of each other in a fight.
        const long StackRange = 1500;

        static int StackOf(MatchState s, int index)
        {
            var u = s.Units[index];
            int k = 0;
            for (int j = 0; j < index; j++)
            {
                var o = s.Units[j];
                if (o.IsHero && o.Hp > 0 && Geo.DistSq(o.Pos, u.Pos) <= StackRange * StackRange) k++;
            }
            return k;
        }

        UnitView Create(Unit u, string defId, Vector3 at)
        {
            var go = PlaceholderModels.Unit(defId, u.Owner);
            go.name = defId + " #" + u.Id;
            go.transform.SetParent(transform, false);
            var view = go.AddComponent<UnitView>();
            view.Init(u.Id, u.Owner, u.Def, go.GetComponent<ModelParts>(), at, u.Cooldown);
            if (!u.IsHero && u.Star > 1) go.transform.localScale = Vector3.one * (u.Star >= 3 ? 1.4f : 1.2f);
            if (u.IsHero) view.Bars = HeroBars.Attach(view);
            return view;
        }

        void Attack(Unit u, UnitDef def, UnitView view)
        {
            Vector3 target;
            if (views.TryGetValue(u.TargetEntityId, out var tv)) target = tv.Current + Vector3.up * (tv.Parts.Height * 0.5f);
            else if (buildings != null && buildings.TryGet(u.TargetEntityId, out var bv)) target = bv.SurfaceToward(view.Current);
            else return;
            bool melee = def.range <= MeleeRange && def.splashRadius <= 0;
            view.Attacked(target, melee);
            if (effects == null) return;
            var from = view.Current + Vector3.up * (view.Parts.Height * 0.55f);
            if (def.splashRadius > 0)
            {
                // Splash: the bolt, and the area it hits marked on the ground.
                effects.Shot(from + Vector3.up * 0.2f, target, CombatEffects.Kind.Arc, Palette.Electric);
                var ground = target;
                ground.y = WorldGround.Height(ground.x, ground.z);
                effects.Ring(ground, def.splashRadius / (float)Geo.Tile, Palette.Electric, 0.4f);
            }
            else if (melee) effects.Shot(from, target, CombatEffects.Kind.Melee, Palette.Flash);
            else effects.Shot(from, target, CombatEffects.Kind.Bullet, Palette.Flash);
        }

        void LateUpdate()
        {
            float alpha = runner.TickAlpha, dt = Time.deltaTime;
            for (int i = 0; i < builders.Length; i++) if (builders[i] != null) builders[i].Render(alpha, dt);
            foreach (var v in views.Values) v.Render(alpha, dt);
            for (int i = dying.Count - 1; i >= 0; i--)
            {
                if (dying[i] == null) { dying.RemoveAt(i); continue; }
                dying[i].Render(alpha, dt);
            }
        }
    }
}
