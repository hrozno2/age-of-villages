using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// What heroes do, made visible: a distinct effect per ability kind when one is cast, a gold pillar on a level-up,
    /// a pale one on a respawn, floating numbers for the damage and healing heroes take, the Thunderbird's buff as an electric aura on the buffed team's heroes, stars circling stunned
    /// units, and a thunderclap when the Thunderbird falls. Reads the match each tick; draws into fixed batches.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class HeroEffects : MonoBehaviour
    {
        const int NumberCapacity = 64;
        static readonly Color Gold = new Color(1f, 0.82f, 0.36f);
        static readonly Color Hymn = new Color(1f, 0.9f, 0.55f);
        static readonly Color Blast = new Color(1f, 0.55f, 0.18f);
        static readonly Color Shadow = new Color(0.62f, 0.32f, 0.95f);
        static readonly Color Respawn = new Color(0.85f, 0.92f, 1f);
        static readonly Color Hurt = new Color(1f, 0.86f, 0.72f);
        static readonly Color Healed = new Color(0.55f, 1f, 0.55f);

        struct Number
        {
            public Vector3 At;
            public int Value;
            public float Born;
            public Color32 Color;
        }

        MatchRunner runner;
        UnitViews units;
        CombatEffects effects;
        QuadBatch glow, marks, text;
        Material textMaterial;
        Font font;
        Camera cam;

        int[] lastLevel = new int[0], lastCooldown = new int[0], lastUnit = new int[0], lastHp = new int[0];
        // Units round: where each hero last stood, for its fall when its unit is gone.
        Vector3[] lastAt = new Vector3[0];
        // wiring: per hero, the number slot it last wrote (+1; 0 none), so hits close together add up in one number.
        int[] lastNumber = new int[0];
        const float MergeSeconds = 0.45f;
        int bossId = -1;
        Vector3 bossAt;
        readonly Number[] numbers = new Number[NumberCapacity];
        int nextNumber, usedNumbers;
        readonly int[] picked = new int[4];
        readonly float[] pickedDist = new float[4];
        readonly CharacterInfo[] glyphs = new CharacterInfo[12];
        const string Glyphs = "0123456789+-";
        readonly char[] digits = new char[12];

        /// <summary>Number slots ever used (at most the fixed capacity).</summary>
        public int NumberPoolSize { get { return usedNumbers; } }

        public const int NumberPoolCapacity = NumberCapacity;

        /// <summary>The settings key for the floating damage and healing numbers over heroes (1 shown, 0 hidden).</summary>
        public const string NumbersKey = "video.damageNumbers";

        static int numbersRead = -1000;
        static bool numbersShown = true;

        /// <summary>Whether floating damage and healing numbers are shown over heroes (a player setting, on by default).</summary>
        public static bool ShowNumbers
        {
            get
            {
                if (Time.frameCount - numbersRead > 60 || Time.frameCount < numbersRead)
                {
                    numbersRead = Time.frameCount;
                    numbersShown = PlayerPrefs.GetInt(NumbersKey, 1) != 0;
                }
                return numbersShown;
            }
            set
            {
                PlayerPrefs.SetInt(NumbersKey, value ? 1 : 0);
                numbersShown = value;
                numbersRead = Time.frameCount;
            }
        }

        MarkNeeds needs;

        void Awake()
        {
            runner = GetComponent<MatchRunner>();
            units = GetComponent<UnitViews>();
            effects = GetComponent<CombatEffects>();
            needs = MarkNeeds.On(gameObject);
            var art = ViewArt.Require();
            glow = new QuadBatch("Hero rings", transform, art.OverlayGlow);
            marks = new QuadBatch("Status marks", transform, art.SoftGlow);
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            textMaterial = new Material(font.material) { name = "Damage numbers", renderQueue = 3100 };
            text = new QuadBatch("Damage numbers", transform, textMaterial);
        }

        void OnDestroy() { if (textMaterial != null) Destroy(textMaterial); }

        void OnEnable()
        {
            runner.MatchStarted += Restart;
            runner.Ticked += Sync;
        }

        void OnDisable()
        {
            runner.MatchStarted -= Restart;
            runner.Ticked -= Sync;
        }

        void Restart()
        {
            lastLevel = new int[0];
            lastNumber = new int[0];
            usedNumbers = 0;
            nextNumber = 0;
            bossId = -1;
        }

        void Sync()
        {
            var m = runner.Match;
            if (m == null || effects == null) return;
            var s = m.State;
            var d = m.Defs;
            if (s.Heroes == null) return;
            if (lastLevel.Length != s.Heroes.Length)
            {
                int n = s.Heroes.Length;
                lastLevel = new int[n]; lastCooldown = new int[n]; lastUnit = new int[n]; lastHp = new int[n]; lastNumber = new int[n];
                lastAt = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    var h0 = s.Heroes[i];
                    var u0 = HeroSystem.HeroUnit(s, h0);
                    var t0 = TeamSystem.Of(s, h0);
                    lastLevel[i] = h0.Level;
                    lastCooldown[i] = t0 != null ? t0.AbilityCooldown : 0;
                    lastUnit[i] = u0 != null ? u0.Id : 0;
                    lastHp[i] = u0 != null ? u0.Hp : 0;
                }
            }

            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                var hu = HeroSystem.HeroUnit(s, h);
                var t = TeamSystem.Of(s, h);
                var at = Vector3.zero;
                if (hu != null) at = units != null && units.TryGet(hu.Id, out var view) ? view.Current : WorldGround.On(WorldSpace.FromMilli(hu.Pos));

                if (h.Level > lastLevel[i] && hu != null)
                {
                    effects.Pillar(at, 3.2f, Gold, 1.3f);
                    effects.Ring(at, 1.6f, Gold, 0.7f);
                    effects.Rays(at, 2.2f, Gold, 0.9f);
                    effects.Spark(at + Vector3.up * 1.6f, 0.8f, Gold);
                    effects.Spark(at + Vector3.up * 2.6f, 0.5f, Color.white, 0.15f);
                }
                lastLevel[i] = h.Level;

                if (hu != null && lastUnit[i] != hu.Id)
                {
                    if (lastUnit[i] != 0 || s.Tick > 5)
                    {
                        effects.Pillar(at, 4f, Respawn, 1.2f);
                        effects.Ring(at, 1.3f, Respawn, 0.8f);
                        effects.Ring(at, 2f, Palette.Team(hu.Owner), 0.6f, 0.15f);
                        effects.Rays(at, 1.6f, Respawn, 0.7f, 0.1f);
                        effects.Dust(at, 0.8f, 8);
                    }
                    lastHp[i] = hu.Hp;
                }
                // Units round: the hero's fall where it stood, the moment its unit is gone.
                if (hu == null && lastUnit[i] != 0) effects.Sink(lastAt[i], 3.6f, Palette.Team(h.Owner));
                if (hu != null) lastAt[i] = at;
                lastUnit[i] = hu != null ? hu.Id : 0;

                if (hu != null)
                {
                    int delta = hu.Hp - lastHp[i];
                    if (delta <= -1) AddNumber(i, at + Vector3.up * 2.1f, -delta, Hurt);
                    else if (delta >= 6) AddNumber(i, at + Vector3.up * 2.1f, delta, Healed);
                    lastHp[i] = hu.Hp;
                }

                int cd = t != null ? t.AbilityCooldown : 0;
                if (hu != null && cd > lastCooldown[i] && h.Def >= 0 && d.heroes != null && h.Def < d.heroes.Count && d.heroes[h.Def].ability != null)
                {
                    Cast(s, hu, at, Signatures.AbilityOf(s, d, h), d.heroes[h.Def].id); // hero paths round: the ability as the signature tunes it
                    SignatureCast(s, h, hu, at);
                }
                lastCooldown[i] = cd;
            }

            // The Thunderbird's fall: a thunderclap where it stood.
            int boss = -1;
            for (int i = 0; i < s.Units.Count; i++)
                if (s.Units[i].Owner == Camps.Neutral && Camps.IsBossUnit(s, d, s.Units[i]))
                {
                    boss = s.Units[i].Id;
                    bossAt = WorldGround.On(WorldSpace.FromMilli(s.Units[i].Pos));
                    break;
                }
            if (bossId >= 0 && boss != bossId)
            {
                effects.Spark(bossAt + Vector3.up * 1.5f, 3f, Palette.Electric);
                effects.Ring(bossAt, 6f, Palette.Electric, 1f);
                effects.Ring(bossAt, 3.5f, Color.white, 0.7f, 0.15f);
                effects.Pillar(bossAt, 7f, Palette.Electric, 1.2f);
                effects.Debris(bossAt + Vector3.up, 1.2f, 30);
                effects.Dust(bossAt, 1.6f, 20);
            }
            bossId = boss;
        }

        // A distinct look per hero's ability: the Marshal's fan of shots, the Preacher's golden hymn, the Sawbones'
        // field surgery, the Tinkerer's forked chain lightning, the Prospector's lobbed dynamite, the Outlaw's shadowed
        // slash, the Wrangler's lasso and the Sapper's powder keg. Targets are the nearest enemies in reach, as the
        // ability itself picks them.
        readonly Vector3[] points = new Vector3[16];

        void Cast(MatchState s, Unit hu, Vector3 at, AbilityDef a, string heroId)
        {
            float range = Mathf.Max(1f, a.range / (float)Geo.Tile);
            float radius = a.radius / (float)Geo.Tile;
            UnitView cv = null;
            if (units != null) units.TryGet(hu.Id, out cv);
            // The targets as the ability picks them: the nearest enemies in reach, or the allies in the hymn's reach.
            int n = 0;
            switch (a.kind)
            {
                case "Burst": n = Nearest(s, hu, at, range, Mathf.Clamp(a.targets, 1, picked.Length)); break;
                case "Chain": n = Nearest(s, hu, at, range + radius, Mathf.Clamp(a.targets, 1, picked.Length)); break;
                case "Ambush": n = Nearest(s, hu, at, range + 0.5f, 1); break;
                case "Hymn": n = 0; break;
                default: n = Nearest(s, hu, at, range, 1); break;
            }
            for (int k = 0; k < n; k++) points[k] = UnitPoint(s.Units[picked[k]]);
            if (a.kind == "Hymn")
                for (int i = 0; i < s.Units.Count && n < points.Length; i++)
                {
                    var u = s.Units[i];
                    if (u.Owner != hu.Owner || u.Id == hu.Id) continue;
                    var p = UnitPoint(u);
                    if ((p - at).sqrMagnitude > radius * radius) continue;
                    points[n++] = p;
                }
            Show(a.kind, heroId, hu.Owner, at, cv, radius, n);
        }

        /// <summary>
        /// Shows a hero's ability as if cast now by the figure standing at at (view optional), at the given target
        /// points (enemies, or for a Hymn the allies it heals): for previews and tests.
        /// </summary>
        public void Preview(string kind, string heroId, int owner, Vector3 at, UnitView view, float radius, Vector3[] targets)
        {
            int n = Mathf.Min(targets.Length, points.Length);
            for (int k = 0; k < n; k++) points[k] = targets[k];
            Show(kind, heroId, owner, at, view, radius, n);
        }

        void Show(string kind, string heroId, int owner, Vector3 at, UnitView cv, float radius, int n)
        {
            var chest = cv != null ? cv.Chest : at + Vector3.up * 1.1f;
            var muzzle = cv != null ? cv.Muzzle : chest;
            // The hero turns to the first target and goes through its own attack motion.
            if (cv != null && n > 0 && kind != "Hymn") cv.Attacked(points[0], !FigureStyle.IsRanged(cv.Weapon));
            switch (kind)
            {
                case "Burst":
                {
                    for (int k = 0; k < n; k++)
                    {
                        var target = points[k];
                        for (int r = 0; r < 2; r++)
                        {
                            float delay = k * 0.07f + r * 0.035f;
                            effects.Muzzle(muzzle, target, 0.34f, Gold, delay);
                            effects.Shot(muzzle, target, CombatEffects.Kind.Bullet, Gold, delay);
                        }
                        effects.Spark(target, 0.45f, Gold, k * 0.07f + 0.1f);
                        effects.Flash(target, 0.5f, Gold, k * 0.07f + 0.1f);
                    }
                    effects.Spark(muzzle, 0.7f, Gold);
                    effects.Rays(at, 1.4f, Gold, 0.45f);
                    break;
                }
                case "Hymn":
                {
                    bool surgery = heroId == PlaceholderModels.SawbonesId;
                    var tone = surgery ? Healed : Hymn;
                    float r = Mathf.Max(1f, radius);
                    if (surgery)
                    {
                        // Field surgery: a green cross over the doctor, a tight ring of stitches, crosses on the patients.
                        effects.Cross(chest + Vector3.up * 0.9f, 0.9f, Healed);
                        effects.Ring(at, r, Healed, 0.8f);
                        effects.Rays(at, r * 0.5f, Healed, 0.6f, 0.1f);
                    }
                    else
                    {
                        effects.Ring(at, r, Hymn, 0.9f);
                        effects.Ring(at, r * 0.6f, Hymn, 0.7f, 0.12f);
                        effects.Pillar(at, 2.6f, Hymn, 0.9f);
                    }
                    for (int i = 0; i < n; i++)
                    {
                        var p = points[i];
                        var feet = p; feet.y = WorldGround.Height(p.x, p.z);
                        effects.Heal(feet, 1.4f, tone, Random.Range(0f, 0.25f));
                    }
                    effects.Heal(at, 1.8f, tone);
                    break;
                }
                case "Chain":
                {
                    var from = chest + Vector3.up * 0.9f;
                    effects.Spark(from, 0.9f, Palette.Electric);
                    effects.Rays(at, 1.2f, Palette.Electric, 0.4f);
                    for (int k = 0; k < n; k++)
                    {
                        var target = points[k];
                        effects.Shot(from, target, CombatEffects.Kind.Arc, Palette.Electric, k * 0.08f);
                        effects.Shot(from, target, CombatEffects.Kind.Arc, Color.white, k * 0.08f + 0.05f);
                        effects.Spark(target, 0.7f, Palette.Electric, k * 0.08f);
                        effects.Flash(target, 0.6f, Palette.Electric, k * 0.08f);
                        var ground = target; ground.y = WorldGround.Height(target.x, target.z);
                        effects.Scorch(ground, 0.4f, k * 0.08f);
                        from = target;
                    }
                    break;
                }
                case "Stun":
                {
                    var target = n > 0 ? Ground(points[0]) : at;
                    float r = Mathf.Max(1f, radius);
                    effects.Dynamite(muzzle + Vector3.up * 0.3f, target, r, 0.55f);
                    effects.Spark(target + Vector3.up * 0.4f, 1.6f, Blast, 0.55f);
                    effects.Ring(target, r * 0.6f, Color.white, 0.4f, 0.58f);
                    effects.Dust(target, 1f, 4);
                    // Stars over the stunned, once the stick lands.
                    for (int k = 0; k < n && k < 1; k++)
                        for (int q = 0; q < 5; q++)
                        {
                            float ang = q * Mathf.PI * 0.4f;
                            effects.Spark(points[k] + new Vector3(Mathf.Cos(ang) * 0.35f, 0.75f, Mathf.Sin(ang) * 0.35f), 0.22f, new Color(1f, 0.9f, 0.35f), 0.6f + q * 0.05f);
                        }
                    break;
                }
                case "Ambush":
                {
                    var target = n > 0 ? points[0] : chest;
                    effects.Puff(at, 0.7f, 6, new Color(0.35f, 0.25f, 0.45f));
                    effects.Shot(at + Vector3.up * 0.3f, target, CombatEffects.Kind.Bullet, Shadow);
                    effects.Slash(target, Shadow, 0.05f);
                    effects.Slash(target + Vector3.up * 0.2f, Color.white, 0.12f);
                    effects.Spark(target, 0.9f, Shadow, 0.05f);
                    effects.Flash(target, 0.7f, Shadow, 0.05f);
                    break;
                }
                case "Lasso":
                {
                    if (n == 0) break;
                    var target = points[0];
                    var ground = Ground(target);
                    effects.Rope(chest + Vector3.up * 0.6f, target, Rope);
                    effects.Ring(ground, 0.7f, Rope, 0.5f, 0.32f);
                    effects.Ring(ground, Mathf.Max(0.8f, radius), Rope, 0.6f, 0.36f);
                    effects.Dust(ground, 0.7f, 6);
                    break;
                }
                case "Demolish":
                {
                    // The powder keg: rolled out on a low arc, a great blast, chunks flying, a wide scorch.
                    var target = n > 0 ? Ground(points[0]) : at + (cv != null ? cv.transform.forward : Vector3.forward) * 2f;
                    float r = Mathf.Max(1.2f, radius);
                    effects.Dynamite(muzzle + Vector3.up * 0.2f, target, r, 0.6f);
                    effects.Ring(target, r * 1.5f, Blast, 0.7f, 0.65f);
                    effects.Pillar(target, 2.4f, Blast, 0.6f);
                    effects.Debris(target + Vector3.up * 0.3f, 0.8f, 14);
                    break;
                }
                default:
                    // A kind this view does not know yet still shows that something was cast.
                    effects.Ring(at, Mathf.Max(1.2f, radius), Palette.Team(owner), 0.7f);
                    effects.Spark(chest, 0.8f, Palette.Team(owner));
                    break;
            }
        }

        static Vector3 Ground(Vector3 p) { p.y = WorldGround.Height(p.x, p.z); return p; }

        static readonly Color Brass = new Color(1f, 0.78f, 0.3f);
        static readonly Color Rope = new Color(1f, 0.85f, 0.5f);

        // Hero paths round: a cast with a signature shows it. At the mark (stage 1) a brass double ring with four brass
        // sparks round it; at full (stage 2) a wider triple ring, brass rays and a column of brass light. A Lasso Hand
        // throws a second rope to its second target.
        void SignatureCast(MatchState s, HeroState h, Unit hu, Vector3 at)
        {
            if (s.Shop == null || s.Shop.Casts == null) return;
            for (int k = 0; k < s.Shop.Casts.Count; k++)
            {
                var c = s.Shop.Casts[k];
                if (c.Hero != h.Index || c.Stage <= 0) continue;
                bool second = false;
                var target = Vector3.zero;
                if (c.Second != 0)
                    for (int i = 0; i < s.Units.Count; i++)
                        if (s.Units[i].Id == c.Second) { target = UnitPoint(s.Units[i]); second = true; break; }
                Signature(at, c.Stage, second, target);
            }
        }

        /// <summary>
        /// Shows a signature stage (1: at the mark, 2: full) at a hero's feet, with a rope and shots out to a second
        /// target when it has one: for the cast above, previews and tests.
        /// </summary>
        public void Signature(Vector3 at, int stage, bool hasSecond, Vector3 second)
        {
            bool full = stage >= 2;
            float r = full ? 2.4f : 1.6f;
            effects.Ring(at, r, Brass, 0.8f);
            effects.Ring(at, r * 0.8f, Brass, 0.6f, 0.1f);
            if (full)
            {
                effects.Ring(at, r * 1.25f, Color.white, 0.5f, 0.2f);
                effects.Rays(at, r * 1.3f, Brass, 0.8f, 0.05f);
                effects.Pillar(at, 2.8f, Brass, 0.8f);
                effects.Spark(at + Vector3.up * 1.8f, 0.9f, Brass);
            }
            else
                for (int q = 0; q < 4; q++)
                {
                    float a = q * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                    effects.Spark(at + new Vector3(Mathf.Cos(a) * r, 0.2f, Mathf.Sin(a) * r), 0.35f, Brass, 0.1f + q * 0.04f);
                }
            if (!hasSecond) return;
            effects.Rope(at + Vector3.up * 1.4f, second, Brass, 0.08f);
            effects.Shot(at + Vector3.up * 1.1f, second, CombatEffects.Kind.Bullet, Brass, 0.05f);
            effects.Shot(at + Vector3.up * 1.0f, second, CombatEffects.Kind.Bullet, Brass, 0.1f);
            effects.Spark(second, 0.8f, Brass, 0.15f);
            effects.Ring(Ground(second), 0.8f, Brass, 0.6f, 0.1f); // the second one roped
        }

        Vector3 UnitPoint(Unit u)
        {
            if (units != null && units.TryGet(u.Id, out var v)) return v.Current + Vector3.up * (v.Parts.Height * 0.55f);
            return WorldGround.On(WorldSpace.FromMilli(u.Pos)) + Vector3.up * 0.6f;
        }

        // The up to count nearest enemies of the caster within range, into picked (nearest first); returns how many.
        int Nearest(MatchState s, Unit caster, Vector3 at, float range, int count)
        {
            int n = 0;
            float r2 = range * range;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Owner == caster.Owner || u.Hp <= 0) continue;
                var p = WorldSpace.FromMilli(u.Pos);
                float dx = p.x - at.x, dz = p.z - at.z, d2 = dx * dx + dz * dz;
                if (d2 > r2) continue;
                if (n == count && d2 >= pickedDist[n - 1]) continue;
                int k = n < count ? n++ : n - 1;
                while (k > 0 && pickedDist[k - 1] > d2)
                {
                    picked[k] = picked[k - 1];
                    pickedDist[k] = pickedDist[k - 1];
                    k--;
                }
                picked[k] = i;
                pickedDist[k] = d2;
            }
            return n;
        }

        void AddNumber(int hero, Vector3 at, int value, Color color)
        {
            if (!ShowNumbers) return;
            Color32 c32 = color;
            int last = hero >= 0 && hero < lastNumber.Length ? lastNumber[hero] - 1 : -1;
            if (last >= 0)
            {
                ref var old = ref numbers[last];
                if (old.Color.r == c32.r && old.Color.g == c32.g && ViewClock.Time - old.Born < MergeSeconds)
                {
                    old.Value += value;
                    return;
                }
            }
            if (hero >= 0 && hero < lastNumber.Length) lastNumber[hero] = nextNumber + 1;
            ref var n = ref numbers[nextNumber];
            n.At = at + new Vector3(Random.Range(-0.25f, 0.25f), 0f, Random.Range(-0.25f, 0.25f));
            n.Value = value;
            n.Born = ViewClock.Time;
            n.Color = color;
            nextNumber = (nextNumber + 1) % NumberCapacity;
            if (usedNumbers < NumberCapacity) usedNumbers++;
        }

        void LateUpdate()
        {
            var m = runner.Match;
            if (m == null) return;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            var s = m.State;
            var right = cam.transform.right;
            var up = cam.transform.up;
            float now = ViewClock.Time;
            glow.Begin();
            marks.Begin();
            text.Begin();
            // cine: no auras, marks or damage numbers of the live match while a replay has its figures out of sight.
            if (units != null && units.Hidden)
            {
                glow.End();
                marks.End();
                text.End();
                return;
            }

            // An electric aura on heroes under the Thunderbird's buff.
            if (s.Heroes != null && units != null)
                for (int i = 0; i < s.Heroes.Length; i++)
                {
                    var hu = HeroSystem.HeroUnit(s, s.Heroes[i]);
                    if (hu == null || !units.TryGet(hu.Id, out var v) || v.Dying) continue;
                    var at = v.transform.position;
                    // The team itself shows in the shaped marker under every unit; this is only the Thunderbird's buff.
                    int owner = hu.Owner;
                    bool buffed = s.Lane != null && s.Lane.BuffTicks != null && owner >= 0 && owner < s.Lane.BuffTicks.Length && s.Lane.BuffTicks[owner] > 0;
                    if (!buffed) continue;
                    float pulse = 0.5f + 0.5f * Mathf.Sin(now * 5f + i);
                    var e = Palette.Electric;
                    e.a = 0.5f + 0.4f * pulse;
                    // Dimmed before the additive glow material brightens it, so it stays blue instead of blooming white.
                    e = new Color(e.r * 0.35f, e.g * 0.35f, e.b * 0.35f, e.a * 0.6f);
                    if (RingOn(hu.Id)) Ring(glow, at, 0.85f + pulse * 0.1f, 0.04f, e, 24);
                    // Crackles climbing the hero.
                    for (int k = 0; k < 3; k++)
                    {
                        float a = now * 2.4f + k * 2.1f + i;
                        float rise = Mathf.Repeat(now * 0.8f + k * 0.33f, 1f);
                        var p = at + new Vector3(Mathf.Cos(a) * 0.55f, 0.3f + rise * (v.Parts.Height + 0.3f), Mathf.Sin(a) * 0.55f);
                        var col = (Color32)new Color(Palette.Electric.r, Palette.Electric.g, Palette.Electric.b, 1f - rise);
                        marks.Billboard(p, right * 0.12f, up * 0.12f, col);
                    }
                }

            // Hero paths round: units a signature buffs have two sparks circling up round them, brass (armor), green (speed)
            // or pink (damage; not the team's red). The ring under them in that colour shows on hover, or always.
            if (s.Shop != null && s.Shop.Buffs != null && units != null)
                for (int i = 0; i < s.Shop.Buffs.Count; i++)
                {
                    var b = s.Shop.Buffs[i];
                    if (!units.TryGet(b.UnitId, out var v) || v.Dying) continue;
                    var c = b.Stat == BuffStat.Armor ? Brass : b.Stat == BuffStat.Speed ? new Color(0.45f, 1f, 0.5f) : new Color(1f, 0.35f, 0.8f);
                    float pulse = 0.5f + 0.5f * Mathf.Sin(now * 4f + i);
                    var feet = v.transform.position;
                    for (int k = 0; k < 2; k++)
                    {
                        float a = now * 1.8f + k * Mathf.PI + i, rise = Mathf.Repeat(now * 0.55f + k * 0.5f + i * 0.27f, 1f);
                        var spark = (Color32)new Color(c.r, c.g, c.b, 0.75f * (1f - rise));
                        marks.Billboard(feet + new Vector3(Mathf.Cos(a) * 0.38f, 0.15f + rise * v.Parts.Height, Mathf.Sin(a) * 0.38f), right * 0.07f, up * 0.07f, spark);
                    }
                    if (!RingOn(b.UnitId)) continue;
                    c = new Color(c.r * 0.45f, c.g * 0.45f, c.b * 0.45f, 0.5f + 0.3f * pulse);
                    Ring(glow, v.transform.position, 0.7f + 0.12f * (int)b.Stat + pulse * 0.06f, 0.05f, c, 20);
                }

            // Stars circling stunned heads.
            if (units != null)
                for (int i = 0; i < s.Units.Count; i++)
                {
                    var u = s.Units[i];
                    if (u.StunTicks <= 0 || !units.TryGet(u.Id, out var v) || v.Dying) continue;
                    var head = v.transform.position + Vector3.up * (v.Parts.Height + 0.2f);
                    for (int k = 0; k < 3; k++)
                    {
                        float a = now * 4f + k * (Mathf.PI * 2f / 3f);
                        var p = head + new Vector3(Mathf.Cos(a) * 0.32f, Mathf.Sin(a * 2f) * 0.04f, Mathf.Sin(a) * 0.32f);
                        var col = (Color32)new Color(1f, 0.92f, 0.35f, 1f);
                        marks.Billboard(p, right * 0.13f, up * 0.04f, col);
                        marks.Billboard(p, right * 0.04f, up * 0.13f, col);
                        marks.Billboard(p, right * 0.07f, up * 0.07f, col);
                    }
                }

            // Damage and healing numbers drift up and fade.
            RefreshGlyphs();
            for (int i = 0; i < usedNumbers; i++)
            {
                ref var n = ref numbers[i];
                float age = (now - n.Born) / 1.1f;
                if (age < 0f || age >= 1f) continue;
                var p = n.At + Vector3.up * (age * 1.1f);
                float size = 0.42f * (age < 0.12f ? 1f + (0.12f - age) * 4f : 1f);
                var c = n.Color;
                c.a = (byte)(255 * Mathf.Clamp01((1f - age) * 2.2f));
                var shadow = new Color32(30, 18, 10, c.a);
                DrawNumber(p - up * 0.03f + right * 0.03f, n.Value, size, shadow, right, up);
                DrawNumber(p, n.Value, size, c, right, up);
            }

            glow.End();
            marks.End();
            text.End();
        }

        bool RingOn(int unit) { return GroundMarks.Always || needs.HoveredUnit == unit; }

        static void Ring(QuadBatch batch, Vector3 center, float radius, float width, Color color, int segments)
        {
            var col = (Color32)color;
            float y = center.y + 0.05f;
            float step = Mathf.PI * 2f / segments;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * step, a1 = a0 + step;
                batch.GroundLine(new Vector3(center.x + Mathf.Cos(a0) * radius, y, center.z + Mathf.Sin(a0) * radius),
                    new Vector3(center.x + Mathf.Cos(a1) * radius, y, center.z + Mathf.Sin(a1) * radius), width, col);
            }
        }

        void RefreshGlyphs()
        {
            // The font's texture is shared and may be rebuilt by other text; fetch the glyphs again every frame.
            font.RequestCharactersInTexture(Glyphs, 48, FontStyle.Bold);
            for (int i = 0; i < Glyphs.Length; i++) font.GetCharacterInfo(Glyphs[i], out glyphs[i], 48, FontStyle.Bold);
        }

        void DrawNumber(Vector3 center, int value, float size, Color32 col, Vector3 right, Vector3 up)
        {
            int count = 0;
            if (value <= 0) digits[count++] = '0';
            while (value > 0 && count < digits.Length) { digits[count++] = (char)('0' + value % 10); value /= 10; }
            float scale = size / 48f;
            float width = 0f;
            for (int i = 0; i < count; i++) width += glyphs[digits[i] - '0'].advance * scale;
            var pen = center - right * (width * 0.5f);
            for (int i = count - 1; i >= 0; i--)
            {
                var g = glyphs[digits[i] - '0'];
                var bl = pen + right * (g.minX * scale) + up * (g.minY * scale);
                var tl = pen + right * (g.minX * scale) + up * (g.maxY * scale);
                var tr = pen + right * (g.maxX * scale) + up * (g.maxY * scale);
                var br = pen + right * (g.maxX * scale) + up * (g.minY * scale);
                text.QuadUv(bl, tl, tr, br, col, g.uvBottomLeft, g.uvTopLeft, g.uvTopRight, g.uvBottomRight);
                pen += right * (g.advance * scale);
            }
        }
    }
}
