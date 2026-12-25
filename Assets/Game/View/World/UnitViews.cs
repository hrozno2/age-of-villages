using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Keeps one <see cref="UnitView"/> per living unit and one per master builder. Samples positions every tick
    /// so movement can be smoothed with TickAlpha, spots attacks from each unit's cooldown restarting and hits from its
    /// health dropping, tells each view how soon its next blow comes (for the wind-up), and fires the shot effect of
    /// the unit's weapon: rifle and pistol tracers with a muzzle flash, a shotgun's spread, a melee sweep, a zap, a
    /// lobbed stick of dynamite or tonic.
    /// </summary>
    public sealed class UnitViews : MonoBehaviour
    {
        MatchRunner runner;
        BuildingViews buildings;
        CombatEffects effects;
        readonly Dictionary<int, UnitView> views = new Dictionary<int, UnitView>();
        readonly Dictionary<int, int> seenAt = new Dictionary<int, int>();
        readonly List<int> stale = new List<int>();
        readonly List<UnitView> dying = new List<UnitView>();
        readonly List<UnitView> live = new List<UnitView>();
        UnitView[] builders = new UnitView[0];
        int stamp;
        MarkNeeds needs;
        byte[] near = new byte[0];
        int[] many = new int[0];
        readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();

        /// <summary>Milliseconds spent animating the figures last frame (for the frame-time test).</summary>
        public double LastRenderMs { get; private set; }

        /// <summary>Bytes the figures' animation allocated last frame (should stay 0).</summary>
        public long LastRenderBytes { get; private set; }

        /// <summary>Milliseconds spent in the last tick's sync.</summary>
        public double LastSyncMs { get; private set; }

        static readonly Color Pellet = new Color(1f, 0.8f, 0.45f);
        static readonly Color Tracer = new Color(1f, 0.86f, 0.55f);

        void Awake()
        {
            runner = GetComponent<MatchRunner>();
            buildings = GetComponent<BuildingViews>();
            effects = GetComponent<CombatEffects>();
            needs = MarkNeeds.On(gameObject);
            if (GetComponent<UnitMarks>() == null) gameObject.AddComponent<UnitMarks>();
            FogOfWar.AddTo(gameObject);
        }

        void OnEnable()
        {
            runner.MatchStarted += Rebuild;
            runner.Ticked += Sync;
            FogOfWar.Changed += OnFog;
        }

        void OnDisable()
        {
            runner.MatchStarted -= Rebuild;
            runner.Ticked -= Sync;
            FogOfWar.Changed -= OnFog;
        }

        void Start() { if (builders.Length == 0) Rebuild(); }

        /// <summary>The figure of a unit the viewer may see: false for one out of sight in the fog of war.</summary>
        public bool TryGet(int id, out UnitView view)
        {
            if (!views.TryGetValue(id, out view)) return false;
            if (view == null || !view.Fogged) return true;
            view = null;
            return false;
        }

        /// <summary>The figure of a unit whatever the fog says (replays and cutscenes, which play without it).</summary>
        public bool TryGetAny(int id, out UnitView view) { return views.TryGetValue(id, out view); }

        // The fog went on or off: every figure shows or goes at once.
        void OnFog()
        {
            foreach (var v in views.Values) if (v != null) { v.Look(!FogOfWar.Hides(v.Owner, v.Current), true); Show(v); }
            for (int i = 0; i < builders.Length; i++) if (builders[i] != null) { builders[i].Look(!FogOfWar.Hides(i, builders[i].Current), true); Show(builders[i]); }
        }

        void Show(UnitView v)
        {
            bool to = !hidden && !v.Fogged;
            if (v.gameObject.activeSelf != to) v.gameObject.SetActive(to);
        }

        bool hidden;

        /// <summary>cine: while a replay plays, the live figures are out of sight (the replay's stand-ins show the
        /// past in their place). They go on taking their ticks, so they are right the moment they show again; they
        /// are not animated and fire no effects meanwhile.</summary>
        public bool Hidden
        {
            get { return hidden; }
            set
            {
                if (hidden == value) return;
                hidden = value;
                foreach (var v in views.Values) if (v != null) Show(v);
                for (int i = 0; i < builders.Length; i++) if (builders[i] != null) Show(builders[i]);
                for (int i = 0; i < dying.Count; i++) if (dying[i] != null) dying[i].gameObject.SetActive(!value);
            }
        }

        public UnitView Builder(int player) { return player >= 0 && player < builders.Length ? builders[player] : null; }

        /// <summary>How many unit views are drawn (living units, not counting builders and the dying).</summary>
        public int Count { get { return views.Count; } }

        /// <summary>Each player's race id for the look of its figures, or null when the match has no races.</summary>
        static string[] RaceIds(Match m)
        {
            var s = m.State;
            if (s.Races == null || s.Races.Length == 0) return null;
            var ids = new string[s.Races.Length];
            for (int p = 0; p < ids.Length; p++) { var def = RaceSystem.Def(s, m.Defs, p); ids[p] = def != null ? def.id : ""; }
            return ids;
        }

        void Rebuild()
        {
            foreach (var v in views.Values) if (v != null) Destroy(v.gameObject);
            for (int i = 0; i < builders.Length; i++) if (builders[i] != null) Destroy(builders[i].gameObject);
            for (int i = 0; i < dying.Count; i++) if (dying[i] != null) Destroy(dying[i].gameObject);
            views.Clear();
            seenAt.Clear();
            dying.Clear();
            live.Clear();
            var m = runner.Match;
            if (m == null) return;
            var s = m.State;
            PlaceholderModels.SetRaces(RaceIds(m)); // races round: before any figure of this match is made
            // The heroes in the saddle, while the match is still loading: each takes 10 ms and more.
            foreach (var h in s.Heroes) if (h.Def >= 0) PlaceholderModels.MakeUnit(PlaceholderModels.Mounted(m.Defs.heroes[h.Def].unit.id), h.Owner);
            builders = new UnitView[s.Builders.Length];
            for (int p = 0; p < s.Builders.Length; p++)
            {
                var go = PlaceholderModels.Unit(PlaceholderModels.BuilderId, p);
                go.name = "Builder " + p;
                go.transform.SetParent(transform, false);
                var view = go.AddComponent<UnitView>();
                view.Init(-1 - p, p, -1, go.GetComponent<ModelParts>(), WorldSpace.FromMilli(s.Builders[p].Pos), 0);
                view.Setup(PlaceholderModels.BuilderId, !FigureStyle.Low);
                view.Fx = effects;
                view.Look(!FogOfWar.Hides(p, view.Current), true);
                Show(view);
                builders[p] = view;
            }
            Sync();
        }

        void Sync()
        {
            var m = runner.Match;
            if (m == null) return;
            clock.Restart();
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
                v.Look(!FogOfWar.Hides(p, at));
                Show(v);
            }

            bool changed = false;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                var at = WorldSpace.FromMilli(u.Pos);
                if (views.TryGetValue(u.Id, out var other) && other != null && other.Owner != u.Owner) { Destroy(other.gameObject); views.Remove(u.Id); } // Ancient Elves: the Sweep turned it, or it went back
                if (!views.TryGetValue(u.Id, out var view))
                {
                    view = Create(u, BargainsText.Figure(s, u, UnitStats.Of(s, d, u).id), at);
                    views.Add(u.Id, view);
                    changed = true;
                }
                view.Step(at);
                view.Look(!FogOfWar.Hides(u.Owner, at));
                Show(view);
                var hero = view.Bars != null ? Teams.Of(s, u) : null;
                if (hero != null)
                {
                    view.Bars.Refresh(hero.Level, u.Hp, u.MaxHp);
                    if (Sim.Stream.On(s) && CoreStats.Mana(s, d, hero, out int mana, out int most)) view.Bars.SetMana(mana / (float)most);
                    view.Bars.Stack(StackOf(s, i));
                    // What it has from the town's buildings: a fresh horse, fresh powder, a bottle for the road.
                    var well = WellSystem.Hero(s, hero);
                    view.Show(WellSystem.MountPercent(s, hero) > 0, WellSystem.DamagePercent(s, hero) > 0, well != null && well.Bottle > 0);
                }
                if (u.Gifts != view.Gifts) view.ShowGifts(u.Gifts, NeighbourView.Gift(d, u.Gifts));
                seenAt[u.Id] = stamp;
                if (u.Cooldown > view.LastCooldown) Attack(u, UnitStats.Of(s, d, u), view);
                view.LastCooldown = u.Cooldown;
                view.WindUp(u.TargetEntityId != 0 ? u.Cooldown * MatchRunner.TickSeconds : -1f);
                // Where its target is now, so a figure standing to fight turns to the target it holds (see UnitView.Aim).
                if (u.TargetEntityId != 0 && TargetPoint(u, view, out var aim)) view.Aim(aim);
                view.Stunned = u.StunTicks > 0;
                if (view.LastHp >= 0 && u.Hp < view.LastHp) Hurt(view, u);
                view.LastHp = u.Hp;
            }

            stale.Clear();
            foreach (var kv in seenAt) if (kv.Value != stamp) stale.Add(kv.Key);
            for (int i = 0; i < stale.Count; i++)
            {
                int id = stale[i];
                if (views.TryGetValue(id, out var view) && view != null)
                {
                    if (view.Fogged) Destroy(view.gameObject); // nobody saw it fall
                    else
                    {
                        view.Die();
                        dying.Add(view);
                    }
                }
                views.Remove(id);
                seenAt.Remove(id);
                changed = true;
            }
            if (changed)
            {
                live.Clear();
                foreach (var v in views.Values) live.Add(v);
            }
            Mark(s);
            clock.Stop();
            LastSyncMs = clock.Elapsed.TotalMilliseconds;
        }

        // Whose marks stand out: figures with someone of another side within a few tiles (so a mixed fight reads by shape
        // and colour), and the one under the pointer. Sides present are noted per square of the map, so it costs one
        // pass over the units.
        const int Square = 3 * Geo.Tile;

        /// <summary>More fighters than this within about 7 tiles are a crowd: only the bars that count show there (<see cref="OverlayView"/>).</summary>
        public const int Crowd = 12;

        /// <summary>Whether a crowd stands round this place.</summary>
        public bool Crowded(MatchState s, Vec2i at)
        {
            int w = s.Map.Width * Geo.Tile / Square + 3, h = s.Map.Height * Geo.Tile / Square + 3;
            if (many.Length != w * h) return false;
            int c = Cell(at, w, h), n = 0;
            for (int y = Mathf.Max(0, c / w - 2); y <= Mathf.Min(h - 1, c / w + 2); y++)
                for (int x = Mathf.Max(0, c % w - 2); x <= Mathf.Min(w - 1, c % w + 2); x++) n += many[y * w + x];
            return n > Crowd;
        }

        void Mark(MatchState s)
        {
            int w = s.Map.Width * Geo.Tile / Square + 3, h = s.Map.Height * Geo.Tile / Square + 3;
            if (near.Length != w * h) { near = new byte[w * h]; many = new int[w * h]; }
            System.Array.Clear(near, 0, near.Length);
            System.Array.Clear(many, 0, many.Length);
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp <= 0) continue;
                int c = Cell(u.Pos, w, h);
                near[c] |= (byte)(1 << (u.Owner & 7));
                many[c]++;
            }
            int hovered = 0;
            float best = 0.8f;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (!views.TryGetValue(u.Id, out var v) || v == null) continue;
                int c = Cell(u.Pos, w, h), sides = 0;
                for (int dy = -w; dy <= w; dy += w) sides |= near[c + dy - 1] | near[c + dy] | near[c + dy + 1];
                v.MarkStrong = GroundMarks.Always || (sides & ~(1 << (u.Owner & 7))) != 0;
                if (!needs.OnGround) continue;
                // The pointer's ray meets the ground behind a figure's feet, so its whole height counts.
                var off = needs.Ground - v.Current;
                off.z -= Mathf.Clamp(off.z, 0f, v.Parts.Height * 0.7f);
                off.y = 0f;
                float far = off.magnitude;
                if (far < best) { best = far; hovered = u.Id; }
            }
            needs.HoveredUnit = hovered;
            if (hovered != 0) views[hovered].MarkStrong = true;
            for (int p = 0; p < builders.Length; p++) if (builders[p] != null) builders[p].MarkStrong = GroundMarks.Always;
        }

        static int Cell(Vec2i at, int w, int h)
        {
            return Mathf.Clamp(at.Y / Square + 1, 1, h - 2) * w + Mathf.Clamp(at.X / Square + 1, 1, w - 2);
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
            if (!u.IsHero) defId = PlaceholderModels.SoldierFigure(defId);
            var go = PlaceholderModels.Unit(defId, u.Owner);
            go.name = defId + " #" + u.Id;
            go.transform.SetParent(transform, false);
            var view = go.AddComponent<UnitView>();
            view.Init(u.Id, u.Owner, u.Def, go.GetComponent<ModelParts>(), at, u.Cooldown);
            view.Setup(defId, !FigureStyle.Low);
            view.Fx = effects;
            view.LastHp = u.Hp;
            if (!u.IsHero && u.Star > 1) go.transform.localScale = Vector3.one * (u.Star >= 3 ? 1.4f : 1.2f);
            if (defId == "grizzly" && u.Owner != Camps.Neutral) go.transform.localScale = Vector3.one * 1.6f; // Hag Covens: the beast on a string is a great one
            if (u.IsHero) view.Bars = HeroBars.Attach(view);
            view.Look(!FogOfWar.Hides(u.Owner, at), true);
            Show(view);
            return view;
        }

        // A hit: the figure flinches and flashes white for a moment.
        void Hurt(UnitView view, Unit u)
        {
            if (view.SinceHit < CombatEffects.HitEvery) return;
            view.Hit();
            if (effects == null || hidden) return;
            float h = view.Parts.Height;
            effects.Flash(view.Chest, h * (u.IsHero ? 0.42f : 0.36f), CombatEffects.HitFlash);
        }

        void Attack(Unit u, UnitDef def, UnitView view)
        {
            if (!TargetPoint(u, view, out var target)) return;
            view.Attacked(target, !FigureStyle.IsRanged(view.Weapon));
            if (effects == null || hidden) return;
            Fire(effects, view, target, def.splashRadius / (float)Geo.Tile, u.Owner == Camps.Neutral);
        }

        // Where the unit's target is for its figure: the middle of a figure, or the nearest face of a building.
        bool TargetPoint(Unit u, UnitView view, out Vector3 target)
        {
            if (views.TryGetValue(u.TargetEntityId, out var tv) && tv != null) { target = tv.Current + Vector3.up * (tv.Parts.Height * 0.5f); return true; }
            if (buildings != null && buildings.TryGet(u.TargetEntityId, out var bv) && bv != null) { target = bv.SurfaceToward(view.Current); return true; }
            target = default;
            return false;
        }

        static readonly Color Daze = new Color(1f, 0.9f, 0.35f);

        /// <summary>Stun stars in a replay: small sparks circling over a stunned figure's head, a few each tick (one on
        /// Low). In the match <see cref="HeroEffects"/> draws them.</summary>
        public static void Dazed(CombatEffects effects, UnitView view, int tick)
        {
            var top = view.transform.position + Vector3.up * (view.Parts.Height + 0.15f);
            int n = FigureStyle.Low ? 1 : 3;
            float r = 0.22f + view.Parts.Height * 0.08f;
            for (int k = 0; k < n; k++)
            {
                float a = tick * 0.9f + k * (Mathf.PI * 2f / 3f);
                effects.Spark(top + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a * 2f) * 0.05f, Mathf.Sin(a) * r), 0.16f, Daze, k * 0.03f);
            }
        }

        /// <summary>
        /// The shot effect of a view's weapon toward a target point: a splash (in tiles, above 0) of its own kind, a melee
        /// sweep, a shotgun spread, a zap, a lobbed stick of dynamite or tonic, or a rifle or pistol tracer.
        /// </summary>
        public static void Fire(CombatEffects effects, UnitView view, Vector3 target, float splash, bool neutral)
        {
            if (view.Gait == Gait.Wheels) { effects.Gun(view.Weapon, view.Muzzle, target, view.Shots); return; }
            var from = view.Muzzle;
            bool low = FigureStyle.Low;
            int smoke = view.Bars != null ? CombatEffects.HeroSmoke : CombatEffects.SoldierSmoke;
            if (splash > 0f)
            {
                // Splash: the shot, and the area it hits marked on the ground. Only an electric weapon throws a bolt; fists,
                // bullets and shells raise dust.
                bool bolt = view.Weapon == Weapon.Zap || view.Weapon == Weapon.Flyer;
                effects.Shot(from + Vector3.up * 0.15f, target, bolt ? CombatEffects.Kind.Arc : FigureStyle.IsRanged(view.Weapon) ? CombatEffects.Kind.Bullet : CombatEffects.Kind.Melee, bolt ? Palette.Electric : Palette.Flash);
                var ground = target;
                ground.y = WorldGround.Height(ground.x, ground.z);
                effects.Ring(ground, splash, bolt ? Palette.Electric : Palette.Dust, 0.4f);
                if (!low && bolt) effects.Scorch(ground, 0.45f, 0.05f);
                return;
            }
            switch (view.Weapon)
            {
                case Weapon.Melee:
                case Weapon.Bite:
                    effects.Shot(view.Chest, target, CombatEffects.Kind.Melee, neutral ? Palette.Dust : Palette.Flash, 0.06f);
                    break;
                case Weapon.Shotgun:
                {
                    // A short spread of pellets and a big flash.
                    effects.Muzzle(from, target, 0.4f, Pellet, 0f, smoke);
                    var side = Vector3.Cross(Vector3.up, target - from).normalized;
                    int n = low ? 2 : 3;
                    for (int k = 0; k < n; k++)
                    {
                        float off = (k - (n - 1) * 0.5f) * 0.22f;
                        effects.Shot(from, target + side * off + Vector3.up * (off * 0.4f), CombatEffects.Kind.Bullet, Pellet, k * 0.012f, k == n / 2);
                    }
                    break;
                }
                case Weapon.Zap:
                case Weapon.Flyer:
                    effects.Shot(from, target, CombatEffects.Kind.Arc, Palette.Electric);
                    break;
                case Weapon.Thrown:
                    if (IsSawbones(view)) effects.Vial(from + Vector3.up * 0.2f, target, 0.38f);
                    else effects.Stick(from + Vector3.up * 0.25f, target, 0.4f);
                    break;
                case Weapon.None: break; // the Ammo Mule carries bullets, it fires none
                default:
                {
                    // Rifles and pistols: a muzzle flash and a tracer.
                    bool rifle = view.Weapon == Weapon.Rifle;
                    effects.Muzzle(from, target, rifle ? 0.36f : 0.28f, Tracer, 0f, smoke);
                    // Races round: an orc's pistol throws a fist, not a bullet.
                    bool fist = !rifle && !neutral && PlaceholderModels.RaceOf(view.Owner) == "orc";
                    effects.Shot(from, target, fist ? CombatEffects.Kind.Fist : CombatEffects.Kind.Bullet, fist ? Palette.SkinOrc : Palette.Flash);
                    break;
                }
            }
        }

        static bool IsSawbones(UnitView v) { return v.DefId == PlaceholderModels.SawbonesId; }

        void LateUpdate()
        {
            if (hidden) { LastRenderMs = 0; LastRenderBytes = 0; return; }
            clock.Restart();
            long bytes = System.GC.GetAllocatedBytesForCurrentThread();
            float alpha = runner.TickAlpha, dt = ViewClock.Delta;
            for (int i = 0; i < builders.Length; i++) if (builders[i] != null && !builders[i].Fogged) builders[i].Render(alpha, dt);
            for (int i = 0; i < live.Count; i++) if (live[i] != null && !live[i].Fogged) live[i].Render(alpha, dt);
            Contacts();
            for (int i = dying.Count - 1; i >= 0; i--)
            {
                if (dying[i] == null) { dying.RemoveAt(i); continue; }
                dying[i].Render(alpha, dt);
            }
            LastRenderBytes = System.GC.GetAllocatedBytesForCurrentThread() - bytes;
            clock.Stop();
            LastRenderMs = clock.Elapsed.TotalMilliseconds;
        }

        QuadBatch contact;

        // A soft dark patch under every figure on screen, longer the way it faces for a horse or a beast: it stands on the
        // ground also where the sun's shadow is thin or falls on something dark. One draw for all of them.
        void Contacts()
        {
            if (contact == null) contact = new QuadBatch("Contact shade", transform, ViewArt.Require().Soft);
            contact.Begin();
            for (int i = 0; i < live.Count; i++) if (live[i] != null) Shade(live[i]);
            for (int i = 0; i < builders.Length; i++) if (builders[i] != null) Shade(builders[i]);
            contact.End();
        }

        void Shade(UnitView v)
        {
            if (!v.IsVisible || v.Fogged || v.Weapon == Weapon.Flyer) return;
            var t = v.transform;
            float h = v.Parts.Height;
            bool legs4 = v.Gait != Gait.Biped;
            var ahead = t.forward * (legs4 ? h * 0.42f : 0.27f);
            var side = t.right * (legs4 ? h * 0.2f : 0.23f);
            ahead.y = side.y = 0f;
            var at = t.position + Vector3.up * 0.025f;
            contact.Quad(at - side - ahead, at - side + ahead, at + side + ahead, at + side - ahead, ContactTone);
        }

        static readonly Color32 ContactTone = new Color32(42, 30, 20, 150);
    }
}
