using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Draws one unit (or a builder) and moves it like a character: glides between its last two tick positions, turns
    /// smoothly toward where it walks or what it fights, and swings its jointed limbs from what the sim says it is doing:
    /// a walk or run cycle paced to the ground it covers (a gallop for riders, a trot on four legs), breathing and
    /// looking about while idle, a wind-up and a strike or recoil per weapon, a flinch when hit, a wobble when stunned,
    /// hammering for the builder, and a fall, a short linger and a sink into the dust when it dies.
    /// Pure math on cached transforms each frame: nothing allocates. On the Low graphics level (or off screen) the
    /// figure is one mesh that only bobs and leans.
    /// </summary>
    public sealed partial class UnitView : MonoBehaviour
    {
        public int EntityId;
        public int Owner;
        public int Def;

        public ModelParts Parts { get; private set; }
        public Vector3 Previous { get; private set; }
        public Vector3 Current { get; private set; }
        /// <summary>Where shots arrive at.</summary>
        public Vector3 Chest { get { return transform.position + Vector3.up * (Parts.Height * 0.55f); } }

        /// <summary>Where this figure's shots leave from: the weapon in its hand, roughly.</summary>
        public Vector3 Muzzle
        {
            get
            {
                float h = Parts.Height;
                if (style.Gait == Gait.Wheels) return transform.position + transform.rotation * Mouth;
                if (style.Gait == Gait.Rider) return transform.position + transform.rotation * new Vector3(0.2f * h, 0.85f * h, 0.3f * h);
                float side = style.Weapon == Weapon.TwoPistols && (shots & 1) == 1 ? -1f : 1f;
                return transform.position + transform.rotation * new Vector3(0.17f * h * side, 0.5f * h, 0.42f * h);
            }
        }

        public int LastCooldown;
        /// <summary>Health at the last tick, to spot hits.</summary>
        public int LastHp = -1;
        /// <summary>The level label and health bar; only on a hero.</summary>
        public HeroBars Bars { get; set; }
        /// <summary>Set by the "working" builder: swings its hammer instead of walking.</summary>
        public bool Working;
        /// <summary>Set while the unit is stunned: it reels.</summary>
        public bool Stunned;
        /// <summary>Set while the mark under the figure should stand out: in a mixed fight, under the pointer, or always.</summary>
        public bool MarkStrong;
        float mark;
        int markStep;
        MeshFilter markShape;

        /// <summary>How strong the mark under the figure is now, 0 (quiet) to 1; always 0 on a hero, whose ring is its own.</summary>
        public float Mark { get { return mark; } }

        // The mark goes from quiet to strong in a few steps of shared meshes, so all marks of a step still draw together.
        void StepMark()
        {
            if (mark == (MarkStrong ? 1f : 0f) || Bars != null) return;
            mark = MarkNeeds.Fade(mark, MarkStrong);
            int step = Mathf.RoundToInt(mark * (PlaceholderModels.MarkSteps - 1));
            if (step == markStep) return;
            if (markShape == null)
            {
                var m = transform.Find("Marker");
                if (m == null) { mark = MarkStrong ? 1f : 0f; return; }
                markShape = m.GetComponent<MeshFilter>();
            }
            markStep = step;
            markShape.sharedMesh = PlaceholderModels.TeamMarker(Owner, Parts.Height, false, step);
        }

        /// <summary>Where landing dust goes when the figure hits the ground (optional).</summary>
        public CombatEffects Fx;

        public Weapon Weapon { get { return style.Weapon; } }
        /// <summary>The figure's def id (as given to <see cref="Setup"/>).</summary>
        public string DefId { get; private set; }
        public Gait Gait { get { return style.Gait; } }
        /// <summary>Whether the figure is drawn in jointed pieces (Medium and High).</summary>
        public bool Rigged { get { return limbs != null; } }
        /// <summary>The jointed limb transforms (by <see cref="PlaceholderModels.Limb"/>), or null when not rigged.</summary>
        public Transform[] Limbs { get { return limbs; } }

        FigureStyle.Style style = FigureStyle.Of("");
        Transform[] limbs;
        Transform upper, head, armL, armR, legL, legR, legFL, legFR, legBL, legBR, neck;
        Transform shinL, shinR, shinFL, shinFR, shinBL, shinBR;
        Vector3 legLRest, legRRest;
        Renderer cull;

        /// <summary>Fog of war: an enemy's (or a camp's) figure out of the viewer's sight. It is not drawn, animated or
        /// found by <see cref="UnitViews.TryGet"/>; it goes on taking its ticks.</summary>
        public bool Fogged { get; private set; }
        int unseenTicks;
        const int LingerTicks = 3;

        /// <summary>Told once a tick whether the viewer sees where it stands; it goes a moment after it was lost, so a
        /// figure walking along the edge of sight does not flicker. at once: no such moment.</summary>
        public void Look(bool seen, bool atOnce = false)
        {
            unseenTicks = seen ? 0 : unseenTicks + 1;
            Fogged = !seen && (atOnce || Fogged || unseenTicks > LingerTicks);
        }

        /// <summary>The figure is on screen (or cannot tell).</summary>
        public bool IsVisible { get { return cull == null || cull.isVisible; } }

        float yaw, yawVel, phase, speed, seed;
        float attackAt = -10f, hitAt = -10f, dyingSince = -1f, nextAttackAt = -1f, combatUntil = -10f, aim;
        bool attackMelee, landed, hasFace;
        int shots;
        Vector3 faceTarget, lastPos, windLean;
        float fallPitch, fallRoll;

        public void Init(int id, int owner, int def, ModelParts parts, Vector3 at, int cooldown)
        {
            EntityId = id; Owner = owner; Def = def; Parts = parts;
            at = WorldGround.On(at);
            Previous = Current = lastPos = at;
            LastCooldown = cooldown;
            seed = Mathf.Abs(id * 0.618f) % 1f * 10f;
            phase = seed;
            // Fresh recruits face the enemy's side of the map.
            yaw = owner == 0 ? 45f : 225f;
            transform.localPosition = at;
            transform.localRotation = Quaternion.Euler(0, yaw, 0);
        }

        /// <summary>
        /// Picks the figure's weapon and gait by its def id and, when rig is set, swaps the one-mesh body for its
        /// jointed limbs (see <see cref="PlaceholderModels.RigUnit"/>).
        /// </summary>
        public void Setup(string id, bool rig)
        {
            DefId = id;
            style = FigureStyle.Of(id);
            onFoot = Parts;
            if (!rig)
            {
                if (PlaceholderModels.IsHeroId(id)) PlaceholderModels.AddRim(gameObject, Owner);
                return;
            }
            footLimbs = PlaceholderModels.RigUnit(gameObject, id, Owner);
            if (PlaceholderModels.IsHeroId(id)) PlaceholderModels.AddRim(gameObject, Owner);
            rigged = footLimbs != null;
            if (!rigged) return;
            Use(footLimbs);
            if (legR != null) { legLRest = legL.localPosition; legRRest = legR.localPosition; } // an animal's left one is its tail
            if (style.Gait == Gait.Wheels) FindWheels();
        }

        // Moves the limbs of this set from now on (the figure on foot, or the one in the saddle).
        void Use(Transform[] set)
        {
            limbs = set;
            upper = Limb(PlaceholderModels.Limb.Upper); head = Limb(PlaceholderModels.Limb.Head);
            armL = Limb(PlaceholderModels.Limb.ArmL); armR = Limb(PlaceholderModels.Limb.ArmR);
            legL = Limb(PlaceholderModels.Limb.LegL); legR = Limb(PlaceholderModels.Limb.LegR);
            legFL = Limb(PlaceholderModels.Limb.LegFL); legFR = Limb(PlaceholderModels.Limb.LegFR);
            legBL = Limb(PlaceholderModels.Limb.LegBL); legBR = Limb(PlaceholderModels.Limb.LegBR);
            neck = Limb(PlaceholderModels.Limb.Neck);
            shinL = Limb(PlaceholderModels.Limb.ShinL); shinR = Limb(PlaceholderModels.Limb.ShinR);
            shinFL = Limb(PlaceholderModels.Limb.ShinFL); shinFR = Limb(PlaceholderModels.Limb.ShinFR);
            shinBL = Limb(PlaceholderModels.Limb.ShinBL); shinBR = Limb(PlaceholderModels.Limb.ShinBR);
            var probe = upper != null ? upper : legFL != null ? legFL : null;
            cull = probe != null ? probe.GetComponent<Renderer>() : null;
            // The rounded figures are one skinned mesh beside the limbs.
            if (cull == null) cull = Parts.Body.GetComponentInChildren<SkinnedMeshRenderer>(true);
        }

        // Bends a knee (people and a horse's forelegs backward, its hocks forward); the simple figures have none.
        static void Knee(Transform shin, float degrees) { if (shin != null) shin.localRotation = Quaternion.Euler(degrees, 0f, 0f); }

        Transform Limb(PlaceholderModels.Limb l) { return limbs[(int)l]; }

        // ---- What a hero has from the town's buildings ----

        ModelParts onFoot, inSaddle;
        Transform[] footLimbs, saddleLimbs;
        bool rigged;
        Transform bottle, powder, gift;

        /// <summary>The hero is drawn riding: it has a fresh horse.</summary>
        public bool Riding { get { return inSaddle != null && Parts == inSaddle; } }
        /// <summary>The hero's weapon glows: it has fresh powder.</summary>
        public bool Powder { get { return powder != null && powder.gameObject.activeSelf; } }
        /// <summary>The hero has a bottle on the belt.</summary>
        public bool Bottle { get { return bottle != null && bottle.gameObject.activeSelf; } }

        /// <summary>Called per tick for a hero: whether it rides, its powder is fresh, it carries a bottle. Cheap when
        /// nothing changed.</summary>
        public void Show(bool ride, bool freshPowder, bool carried)
        {
            if (Dying || onFoot == null) return;
            if (ride != Riding) Ride(ride);
            if (carried != Bottle)
            {
                if (bottle == null) bottle = Sign("Bottle", PlaceholderModels.BeltBottle(), ViewArt.Require().FigureMaterial);
                bottle.gameObject.SetActive(carried);
            }
            if (freshPowder != Powder)
            {
                if (powder == null) powder = Sign("Powder", PlaceholderModels.PowderSpark(), ViewArt.Require().SoftGlow);
                powder.gameObject.SetActive(freshPowder);
            }
            if (Bars != null) Bars.SetPips(freshPowder, carried);
        }

        /// <summary>What the soldier carries from its door's neighbours (Unit.Gifts); anything makes its weapon glow.</summary>
        public int Gifts { get; private set; }

        public void ShowGifts(int gifts, Color glow)
        {
            Gifts = gifts;
            if (gift == null) gift = Sign("Gift", null, ViewArt.Require().SoftGlow);
            gift.GetComponent<MeshFilter>().sharedMesh = PlaceholderModels.Spark(glow);
            gift.gameObject.SetActive(gifts != 0);
        }

        void Ride(bool on)
        {
            if (on && inSaddle == null)
            {
                // The figure in the saddle is made the first time it is needed and kept for the next.
                string id = PlaceholderModels.Mounted(DefId);
                var go = PlaceholderModels.Unit(id, Owner);
                go.name = "In the saddle";
                go.transform.SetParent(transform, false);
                var ring = go.transform.Find("Marker");
                if (ring != null) ring.gameObject.SetActive(false); // the one under the figure on foot stays
                inSaddle = go.GetComponent<ModelParts>();
                saddleLimbs = rigged ? PlaceholderModels.RigUnit(go, id, Owner) : null;
                PlaceholderModels.AddRim(go, Owner);
            }
            onFoot.Body.gameObject.SetActive(!on);
            inSaddle.gameObject.SetActive(on);
            Parts = on ? inSaddle : onFoot;
            style = FigureStyle.Of(DefId);
            if (on) { style.Gait = Gait.Rider; style.Stride = 2.1f; }
            if (rigged) Use(on ? saddleLimbs : footLimbs);
            Hang(bottle); Hang(powder);
            if (Bars != null) Bars.SetHeight(Parts.Height);
            if (Fx != null) Fx.Dust(transform.position, 0.6f, FigureStyle.Low ? 2 : 6);
        }

        Transform Sign(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            Hang(go.transform);
            return go.transform;
        }

        // The bottle on the right hip, the glow at the right hand, on whichever figure is shown.
        void Hang(Transform sign)
        {
            if (sign == null) return;
            bool hip = sign.name == "Bottle";
            var to = !rigged ? Parts.Body : hip ? upper : armR;
            if (to == null) to = Parts.Body;
            sign.SetParent(to, false);
            float seat = Riding ? onFoot.Height * 0.12f : 0f;
            sign.localPosition = style.Gait == Gait.Wheels ? Mouth : !rigged ? new Vector3(0.3f, (hip ? 0.58f : 0.72f) + seat, hip ? -0.06f : 0.2f)
                : hip ? new Vector3(0.26f, 0.02f, -0.09f) : new Vector3(0.05f, -0.12f, 0.2f);
        }

        /// <summary>Called once per tick with the new sim position.</summary>
        public void Step(Vector3 at)
        {
            Previous = Current;
            Current = WorldGround.On(at);
        }

        Vector3 off;
        float offLeft;

        /// <summary>Drawn walking from here to where the rules already have it, after waiting this long (seconds): a soldier off a train.</summary>
        public void ComeFrom(Vector3 at, float wait)
        {
            off = at - Current;
            offLeft = off.magnitude + wait * OffPace;
            lastPos = at;
            yaw = Mathf.Atan2(-off.x, -off.z) * Mathf.Rad2Deg;
        }

        const float OffPace = 3f;

        /// <summary>Called per tick with how long until the unit's next blow (seconds), or a negative value when it has no target.</summary>
        public void WindUp(float seconds)
        {
            nextAttackAt = seconds >= 0f ? ViewClock.Time + seconds : -1f;
            if (seconds >= 0f && seconds < 0.5f) combatUntil = Mathf.Max(combatUntil, ViewClock.Time + 0.6f);
        }

        public void Attacked(Vector3 target) { Attacked(target, false); }

        /// <summary>
        /// Called per tick while the unit holds a target, with where that target is now: what the figure turns to while
        /// it stands and fights (before this it only knew where its last shot went, or nothing before its first).
        /// </summary>
        public void Aim(Vector3 target)
        {
            faceTarget = target;
            hasFace = true;
        }

        /// <summary>The gust this figure leans with now: its direction times 0 to 1; zero when no wind pushes it.</summary>
        public Vector3 WindLean { get { return windLean; } }

        /// <summary>The heading the figure is turned to, in degrees round the up axis (0 is +z).</summary>
        public float Yaw { get { return yaw; } }

        /// <summary>Turns to the target and strikes (melee) or fires (ranged): the motion depends on the weapon.</summary>
        public void Attacked(Vector3 target, bool melee)
        {
            faceTarget = target;
            hasFace = true;
            attackAt = ViewClock.Time;
            combatUntil = ViewClock.Time + 1.6f;
            attackMelee = melee;
            shots++;
        }

        /// <summary>The unit was hurt this tick: a quick flinch.</summary>
        public void Hit() { hitAt = ViewClock.Time; }

        /// <summary>Seconds since the last hit (large when never hit).</summary>
        public float SinceHit { get { return ViewClock.Time - hitAt; } }

        public bool Dying { get { return dyingSince >= 0f; } }

        /// <summary>cine: a stand-in figure of a replay. It is pooled, so when it has fallen it lies there instead of
        /// sinking away and destroying itself, and <see cref="Revive"/> stands it up again for the next replay.</summary>
        public bool Ghost;

        /// <summary>cine: stands a replay's figure at a place as if new: alive, at rest, not mid-blow.</summary>
        public void Revive(Vector3 at)
        {
            dyingSince = -1f;
            landed = false;
            attackAt = hitAt = combatUntil = -10f;
            nextAttackAt = -1f;
            aim = 0f; speed = 0f; yawVel = 0f;
            Stunned = false;
            if (style.Gait == Gait.Wheels) Mend();
            at = WorldGround.On(at);
            Previous = Current = lastPos = at;
            transform.localPosition = at;
            Parts.Body.localPosition = Vector3.zero;
            Parts.Body.localRotation = Quaternion.identity;
            Parts.Body.localScale = Vector3.one;
            if (Bars != null) Bars.gameObject.SetActive(true);
            var marker = transform.Find("Marker");
            if (marker != null) marker.gameObject.SetActive(true);
        }

        public void Die()
        {
            dyingSince = ViewClock.Time;
            if (Bars != null) Bars.gameObject.SetActive(false);
            var marker = transform.Find("Marker");
            if (marker != null) marker.gameObject.SetActive(false);
            // Riders and beasts go over sideways; people fall back, mostly, from the blow.
            bool side = style.Gait != Gait.Biped || (EntityId & 3) == 0;
            float dir = (EntityId & 1) == 0 ? 1f : -1f;
            fallPitch = side ? 0f : -84f;
            fallRoll = side ? 82f * dir : 0f;
        }

        // A quick rise then an exponential fall: recoils, flinches, strikes.
        static float Kick(float t, float rise, float decay)
        {
            if (t < 0f) return 0f;
            if (t < rise) return t / rise;
            return Mathf.Exp(-(t - rise) * decay);
        }

        /// <summary>Per frame: interpolate, turn, animate. alpha is the runner's TickAlpha.</summary>
        public void Render(float alpha, float dt)
        {
            float now = ViewClock.Time;
            if (Dying) { RenderDeath(now); return; }
            StepMark();

            var pos = Vector3.Lerp(Previous, Current, alpha);
            if (offLeft > 0f) { pos += Vector3.ClampMagnitude(off, offLeft); offLeft -= OffPace * dt; }
            float dx = pos.x - lastPos.x, dz = pos.z - lastPos.z;
            float moved = Mathf.Sqrt(dx * dx + dz * dz);
            if (moved > 2f) moved = 0f; // a teleport (respawn), not a stride
            lastPos = pos;
            if (dt > 1e-5f) speed = Mathf.Lerp(speed, Mathf.Min(moved / dt, 6f), 1f - Mathf.Exp(-dt * 10f));
            var move = Current - Previous;
            if (offLeft > 0f) move = -off;
            move.y = 0f;
            bool moving = move.sqrMagnitude > 1e-6f;

            // Playtest ("sometimes heroes walk backwards"): a figure that covers a stride this tick faces the way it
            // walks, whatever it fights; only one that stands (or is merely shoved by its neighbours) turns to its
            // target. Before, a fighting figure faced the point of its last shot unless it walked straight away from
            // it, so a hero closing on a new enemy or rounding a fight walked up to a quarter turn off its heading
            // (and toward the map's corner before its first shot). The rule itself is Sim's Facing, tested there.
            float want = yaw;
            bool engaged = now < combatUntil;
            var toward = faceTarget - pos;
            switch (Sim.Facing.Choose(Milli(move.x), Milli(move.z), engaged && hasFace, Milli(toward.x), Milli(toward.z)))
            {
                case Sim.FacingLook.Move: want = Mathf.Atan2(move.x, move.z) * Mathf.Rad2Deg; break;
                case Sim.FacingLook.Target: want = Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg; break;
            }
            if (dt > 1e-5f) yaw = Mathf.SmoothDampAngle(yaw, want, ref yawVel, 0.1f, 1000f, dt);
            transform.localPosition = pos;
            var facing = Quaternion.Euler(0f, yaw, 0f);
            // Weather: a figure the gust shoves (in the open; camp monsters are not pushed) leans the way it blows.
            var gust = Owner != Sim.Camps.Neutral ? WeatherView.LeanAt(pos) : Vector3.zero;
            if (gust != windLean) windLean = Vector3.MoveTowards(windLean, gust, dt * 2.5f);
            if (windLean.x != 0f || windLean.z != 0f)
            {
                float strength = windLean.magnitude;
                float degrees = strength * WeatherView.MaxLean * (1f + 0.18f * Mathf.Sin(now * 5f + seed));
                facing = Quaternion.AngleAxis(degrees, new Vector3(windLean.z, 0f, -windLean.x) / strength) * facing;
            }
            transform.localRotation = facing;

            // Fresh powder flickers like an ember.
            if (powder != null && powder.gameObject.activeSelf) powder.localScale = Vector3.one * (0.55f + 0.09f * Mathf.Sin(now * 9f + seed) + 0.05f * Mathf.Sin(now * 23f));

            aim = Mathf.MoveTowards(aim, engaged ? 1f : 0f, dt * 5f);
            float walk = Mathf.Clamp01(speed / 0.45f);
            float run = Mathf.Clamp01((speed - 1.7f) / 0.8f);
            float before = phase;
            phase += moved / style.Stride * (Mathf.PI * 2f);
            if (style.Gait == Gait.Wheels) { Roll(now, before, walk); return; }

            if (limbs == null || (cull != null && !cull.isVisible))
            {
                Simple(now, walk, moving, dt);
                return;
            }
            // Dust where a foot or hoof comes down: every beat of a horse, every second step on foot.
            if (Fx != null && walk > 0.5f && (int)(before / (style.Gait == Gait.Biped ? Mathf.PI * 2f : Mathf.PI)) != (int)(phase / (style.Gait == Gait.Biped ? Mathf.PI * 2f : Mathf.PI)))
                Fx.Step(pos - facing * new Vector3(0f, 0f, style.Gait == Gait.Biped ? 0.06f : 0.25f), style.Gait == Gait.Biped ? 0.24f : 0.2f + Parts.Height * 0.28f);
            switch (style.Gait)
            {
                case Gait.Rider: Rider(now, walk, run); break;
                case Gait.Quadruped: Quadruped(now, walk); break;
                default: Biped(now, walk, run); break;
            }
        }

        // World units to the sim's milli-tiles, for Facing.
        static long Milli(float v) { return (long)System.Math.Round(v * 1000.0); }

        // The one-mesh path (Low, off screen, the Thunderbird): bob, lean, rock with the blow.
        void Simple(float now, float walk, bool moving, float dt)
        {
            float since = now - attackAt;
            float strike = since < 0.3f ? Mathf.Sin(Mathf.Clamp01(since / 0.3f) * Mathf.PI) : 0f;
            float hit = Kick(now - hitAt, 0.04f, 9f);
            float bob = walk * Mathf.Abs(Mathf.Sin(phase)) * Parts.Height * (style.Gait == Gait.Rider ? 0.06f : 0.04f);
            float lean = walk * Mathf.Sin(phase) * 3f;
            float work = Working ? Mathf.Max(0f, Mathf.Sin(now * 9f + seed)) * 14f : 0f;
            float pitch = Working ? work : strike * (attackMelee ? 16f : -8f) - hit * 10f;
            Parts.Body.localPosition = new Vector3(0f, bob, strike * (attackMelee ? 0.12f : -0.05f) - hit * 0.05f);
            Parts.Body.localRotation = Quaternion.Euler(pitch, 0f, Working ? 0f : lean + (Stunned ? Mathf.Sin(now * 7f) * 8f : 0f));
            Parts.Body.localScale = Vector3.one;
            if (Parts.Flaps != null)
                for (int i = 0; i < Parts.Flaps.Length; i++)
                {
                    // Slow great beats, faster when it strikes.
                    float beat = Mathf.Sin(now * (strike > 0f ? 9f : 3.2f) + EntityId) * (strike > 0f ? 40f : 22f);
                    Parts.Flaps[i].localRotation = Quaternion.Euler(0f, 0f, beat * Parts.FlapSides[i]);
                }
        }

        void Biped(float now, float walk, float run)
        {
            bool high = FigureStyle.High;
            float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
            float h = Parts.Height;
            float idle = 1f - walk;

            // Legs: a stride swing, wider when running.
            float legA = walk * (28f + run * 18f);
            if (legL != null)
            {
                // Standing to fight, the feet go apart, one ahead of the other, and the weight shifts from one to the other.
                float stance = aim * idle;
                legL.localRotation = Quaternion.Euler(-s * legA - stance * 17f, 0f, -stance * 7f);
                legR.localRotation = Quaternion.Euler(s * legA + stance * 15f, 0f, stance * 7f);
                // The foot that swings forward leaves the ground.
                float step = walk * h * (0.05f + run * 0.03f);
                legL.localPosition = legLRest + new Vector3(0f, Mathf.Max(0f, c) * step, 0f);
                legR.localPosition = legRRest + new Vector3(0f, Mathf.Max(0f, -c) * step, 0f);
                // The knee folds as the foot swings through, and gives a little under the weight.
                float fold = 42f + run * 28f;
                Knee(shinL, walk * (7f + Mathf.Max(0f, c) * fold) + stance * 16f);
                Knee(shinR, walk * (7f + Mathf.Max(0f, -c) * fold) + stance * 9f);
            }

            float since = now - attackAt;
            float hit = Kick(now - hitAt, 0.04f, 8f);
            float wind = nextAttackAt > 0f && aim > 0.5f ? 1f - Mathf.Clamp01((nextAttackAt - now) / 0.35f) : 0f;
            float recoil = Kick(since, 0.04f, 11f);
            float strike = 0f, upperPitch = 0f, upperYaw = 0f, lunge = 0f;
            float rPitch = 0f, lPitch = 0f, rRoll = 0f, lRoll = 0f;

            // Arms swing against the legs; a fighting stance raises the weapon.
            float armA = walk * (24f + run * 20f) * (1f - aim * 0.8f);
            rPitch = -s * armA;
            lPitch = s * armA * (style.SteadyL ? 0.3f : 1f);
            // Heroes round: a left arm that holds its load in a fight takes none of the weapon's left-arm motion.
            float lAim = style.StillL ? 0f : aim;
            // The hero's own stance while standing idle; gone at a walk or once it takes aim.
            float rest = idle * (1f - aim);
            upperPitch += style.IdleLean * rest;
            upperYaw += style.IdleTurn * rest + style.AimTurn * aim;
            switch (style.Weapon)
            {
                case Weapon.Rifle:
                case Weapon.Shotgun:
                    rPitch += aim * (-22f - style.Raise) - recoil * 22f;
                    lPitch += lAim * -28f - recoil * 18f;
                    upperPitch -= recoil * (style.Weapon == Weapon.Shotgun ? 19f : 13f);
                    lunge -= recoil * 0.09f;
                    upperYaw += aim * 10f;
                    break;
                case Weapon.Pistol:
                    rPitch += aim * (-12f - style.Raise) - recoil * 38f;
                    upperYaw += aim * 14f;
                    upperPitch -= recoil * 9f;
                    lunge -= recoil * 0.04f;
                    break;
                case Weapon.TwoPistols:
                {
                    bool left = (shots & 1) == 1;
                    rPitch += aim * (-14f - style.Raise) - (left ? 0f : recoil * 36f);
                    lPitch += aim * (-14f - style.Raise) - (left ? recoil * 36f : 0f);
                    upperYaw += (left ? -6f : 6f) * recoil;
                    break;
                }
                case Weapon.Zap:
                    rPitch += aim * -18f - recoil * 42f;
                    upperPitch += recoil * 7f;
                    lunge += recoil * 0.05f;
                    break;
                case Weapon.Melee:
                {
                    // Raised overhead through the wind-up, brought down hard, back to guard.
                    float swing = since < 0.12f ? since / 0.12f : 1f;
                    float back = since < 0.12f ? 0f : Mathf.Clamp01((since - 0.12f) / 0.35f);
                    // An arm drawn raised (pickaxe, lariat) is drawn further back, then brought down in front.
                    float raised = style.ArmUp ? -35f : -150f, hitPose = style.ArmUp ? 95f : 25f;
                    float down = since >= 0f && since < 0.47f ? Mathf.Lerp(raised, hitPose, swing) * (1f - back) : 0f;
                    strike = since >= 0f && since < 0.47f ? 1f - back : 0f;
                    rPitch = Mathf.Lerp(rPitch, raised, wind * (1f - strike)) + down * strike + aim * -10f * (1f - strike);
                    lPitch += lAim * -20f;
                    upperPitch += -8f * wind * (1f - strike) + 10f * strike * (1f - back);
                    lunge += 0.1f * strike * (1f - back);
                    break;
                }
                case Weapon.Thrown:
                {
                    // Drawn back behind the shoulder, then hurled overhand.
                    float t = Mathf.Clamp01(since / 0.16f);
                    float after = Mathf.Clamp01((since - 0.16f) / 0.35f);
                    bool throwing = since >= 0f && since < 0.51f;
                    float arc = throwing ? Mathf.Lerp(70f, -120f, t) * (1f - after) : 0f;
                    rPitch = Mathf.Lerp(rPitch, 70f, wind * (throwing ? 0f : 1f)) + (throwing ? arc : 0f);
                    upperYaw += -16f * wind * (throwing ? 0f : 1f) + (throwing ? 18f * (1f - after) : 0f);
                    upperPitch += throwing ? 10f * (1f - after) * t : -4f * wind;
                    lPitch += lAim * -30f;
                    break;
                }
                case Weapon.None:
                    if (Working)
                    {
                        // The builder's hammer: a slow lift and a quick blow, the body bending into it.
                        float cyc = Mathf.Repeat(now / 0.7f + seed, 1f);
                        float lift = cyc < 0.65f ? cyc / 0.65f : 1f - (cyc - 0.65f) / 0.1f;
                        if (cyc > 0.75f) lift = 0f;
                        rPitch = Mathf.Lerp(-20f, -140f, Mathf.Clamp01(lift));
                        upperPitch += cyc > 0.65f && cyc < 0.85f ? 14f : 4f;
                        lPitch = -30f;
                    }
                    break;
            }

            if (Stunned)
            {
                rRoll += 18f; lRoll -= 18f;
                rPitch = Mathf.Lerp(rPitch, 10f, 0.7f); lPitch = Mathf.Lerp(lPitch, 10f, 0.7f);
            }
            if (armR != null) armR.localRotation = Quaternion.Euler(rPitch, 0f, rRoll);
            if (armL != null) armL.localRotation = Quaternion.Euler(lPitch, 0f, lRoll);

            float lean = walk * 3f + run * 10f;
            float roll = high ? Mathf.Clamp(-yawVel * 0.01f, -8f, 8f) * walk : 0f;
            if (Stunned) roll += Mathf.Sin(now * 7f + seed) * 9f;
            float bob = walk * Mathf.Abs(c) * h * (0.028f + run * 0.03f) - aim * idle * h * (0.018f + 0.008f * Mathf.Sin(now * 2.6f + seed));
            roll += aim * idle * Mathf.Sin(now * 1.3f + seed) * 3f;
            Parts.Body.localPosition = new Vector3(0f, bob, lunge * h - hit * 0.1f * h);
            Parts.Body.localRotation = Quaternion.identity;
            if (upper != null)
            {
                upper.localRotation = Quaternion.Euler(lean + upperPitch - hit * 27f, upperYaw + (walk * s * 5f), roll);
                float breathe = high ? 1f + Mathf.Sin(now * 2.3f + seed) * 0.014f * idle : 1f;
                upper.localScale = new Vector3(1f, breathe, 1f);
            }
            if (head != null)
            {
                float look = high ? Mathf.Sin(now * 0.43f + seed) * Mathf.Sin(now * 0.17f + seed * 1.7f) * 55f * idle * (1f - aim) : 0f;
                float nod = -hit * 12f + (Stunned ? Mathf.Sin(now * 5f) * 10f : 0f) + walk * c * 2f + style.IdleNod * rest;
                head.localRotation = Quaternion.Euler(nod, look - upperYaw * 0.5f, Stunned ? Mathf.Cos(now * 6f) * 10f : 0f);
            }
        }

        void Rider(float now, float walk, float run)
        {
            float s = Mathf.Sin(phase);
            float h = Parts.Height;
            // A gallop: each leg a step behind the next, the barrel rocking fore and aft.
            float a = walk * (32f + run * 10f);
            if (legFL != null) legFL.localRotation = Quaternion.Euler(-Mathf.Sin(phase) * a, 0f, 0f);
            if (legFR != null) legFR.localRotation = Quaternion.Euler(-Mathf.Sin(phase - 0.7f) * a, 0f, 0f);
            if (legBL != null) legBL.localRotation = Quaternion.Euler(-Mathf.Sin(phase + Mathf.PI) * a, 0f, 0f);
            if (legBR != null) legBR.localRotation = Quaternion.Euler(-Mathf.Sin(phase + Mathf.PI - 0.7f) * a, 0f, 0f);
            Knee(shinFL, Mathf.Max(0f, Mathf.Cos(phase)) * 62f * walk);
            Knee(shinFR, Mathf.Max(0f, Mathf.Cos(phase - 0.7f)) * 62f * walk);
            Knee(shinBL, Mathf.Max(0f, Mathf.Cos(phase + Mathf.PI)) * -38f * walk);
            Knee(shinBR, Mathf.Max(0f, Mathf.Cos(phase + Mathf.PI - 0.7f)) * -38f * walk);
            float rock = Mathf.Sin(phase + 0.6f) * 6f * walk;
            float bob = Mathf.Abs(Mathf.Sin(phase)) * h * 0.05f * walk;
            float hit = Kick(now - hitAt, 0.04f, 8f);
            Parts.Body.localPosition = new Vector3(0f, bob, -hit * 0.04f * h);
            Parts.Body.localRotation = Quaternion.Euler(rock - hit * 6f, 0f, Stunned ? Mathf.Sin(now * 6f) * 6f : 0f);
            if (neck != null)
            {
                float graze = FigureStyle.High ? Mathf.Max(0f, Mathf.Sin(now * 0.3f + seed) - 0.6f) * 60f * (1f - walk) : 0f;
                neck.localRotation = Quaternion.Euler(-s * 10f * walk + graze + hit * 8f, 0f, 0f);
            }

            // The rider sits the rock and swings the saber.
            float since = now - attackAt;
            float wind = nextAttackAt > 0f && aim > 0.5f ? 1f - Mathf.Clamp01((nextAttackAt - now) / 0.35f) : 0f;
            float swing = since < 0.14f ? since / 0.14f : 1f;
            float back = since < 0.14f ? 0f : Mathf.Clamp01((since - 0.14f) / 0.35f);
            float strike = since >= 0f && since < 0.49f ? 1f - back : 0f;
            float rPitch, lPitch = -s * 6f * walk, turn = 0f;
            if (style.Weapon == Weapon.Melee)
            {
                // The saber is carried up at the shoulder (as the pickaxe and the lariat are): back, then down past the horse's neck.
                rPitch = Mathf.Lerp(0f, -55f, wind * (1f - strike)) + Mathf.Lerp(-55f, 70f, swing) * strike;
                turn = strike * 20f;
            }
            else
            {
                // A hero in the saddle fires or throws as it does on foot, sitting still.
                float recoil = Kick(since, 0.04f, 11f);
                bool left = style.Weapon == Weapon.TwoPistols && (shots & 1) == 1;
                bool throws = style.Weapon == Weapon.Thrown;
                strike = throws && since >= 0f && since < 0.4f ? 1f - since / 0.4f : 0f;
                rPitch = aim * (-14f - style.Raise) - (left ? 0f : recoil * 34f) - strike * 90f;
                if (style.Weapon == Weapon.TwoPistols) lPitch = aim * (-14f - style.Raise) - (left ? recoil * 34f : 0f);
                turn = style.AimTurn * aim + strike * 16f;
            }
            if (armR != null) armR.localRotation = Quaternion.Euler(rPitch, 0f, style.Weapon == Weapon.Melee ? strike * -20f : 0f);
            if (armL != null) armL.localRotation = Quaternion.Euler(lPitch, 0f, 0f);
            if (upper != null) upper.localRotation = Quaternion.Euler(-rock * 0.7f + walk * 6f + strike * 12f - hit * 14f, turn, 0f);
            if (head != null) head.localRotation = Quaternion.Euler(-hit * 10f, 0f, 0f);
        }

        void Quadruped(float now, float walk)
        {
            if (upper != null) { Beast(now, walk); return; } // see UnitView.Beast.cs
            float s = Mathf.Sin(phase);
            float h = Parts.Height;
            // A trot: diagonal pairs together.
            float a = walk * 30f;
            if (legFL != null) legFL.localRotation = Quaternion.Euler(-s * a, 0f, 0f);
            if (legBR != null) legBR.localRotation = Quaternion.Euler(-s * a, 0f, 0f);
            if (legFR != null) legFR.localRotation = Quaternion.Euler(s * a, 0f, 0f);
            if (legBL != null) legBL.localRotation = Quaternion.Euler(s * a, 0f, 0f);
            float swingA = Mathf.Max(0f, Mathf.Cos(phase)) * walk, swingB = Mathf.Max(0f, -Mathf.Cos(phase)) * walk;
            Knee(shinFL, swingA * 45f); Knee(shinFR, swingB * 45f);
            Knee(shinBR, swingA * -30f); Knee(shinBL, swingB * -30f);
            float since = now - attackAt;
            float bite = since >= 0f && since < 0.35f ? Mathf.Sin(since / 0.35f * Mathf.PI) : 0f;
            float hit = Kick(now - hitAt, 0.04f, 8f);
            float bob = Mathf.Abs(Mathf.Cos(phase)) * h * 0.05f * walk;
            Parts.Body.localPosition = new Vector3(0f, bob, (bite * 0.12f - hit * 0.05f) * h);
            Parts.Body.localRotation = Quaternion.Euler(bite * 6f - hit * 5f, 0f, Stunned ? Mathf.Sin(now * 6f) * 7f : 0f);
            if (neck != null)
            {
                float sniff = FigureStyle.High ? Mathf.Sin(now * 0.7f + seed) * 10f * (1f - walk) : 0f;
                neck.localRotation = Quaternion.Euler(bite * 22f - s * 5f * walk + hit * 10f, sniff, 0f);
            }
        }

        void RenderDeath(float now)
        {
            if (style.Gait == Gait.Wheels) { RenderWreck(now); return; }
            float t = now - dyingSince;
            if (Ghost) t = Mathf.Min(t, 2.1f); // a replay's figure lies where it fell
            if (t > 3f) { Destroy(gameObject); return; }
            // Over it goes, as if under its own weight, a small bounce on the ground, a while lying there, then down
            // into the dust.
            float fall = Mathf.Clamp01(t / 0.42f);
            float e = fall * fall;
            float bounce = t > 0.42f && t < 0.62f ? Mathf.Sin((t - 0.42f) / 0.2f * Mathf.PI) : 0f;
            float k = e - bounce * 0.07f;
            float gone = Mathf.Clamp01((t - 2.2f) / 0.8f);
            Parts.Body.localRotation = Quaternion.Euler(fallPitch * k, 0f, fallRoll * k);
            Parts.Body.localPosition = new Vector3(0f, -gone * Parts.Height * 0.45f, 0f);
            Parts.Body.localScale = Vector3.one * (1f - gone * 0.4f);
            if (limbs != null && upper != null && style.Gait == Gait.Quadruped) Slump(k);
            else if (limbs != null)
            {
                if (armL != null) armL.localRotation = Quaternion.Euler(-30f * e, 0f, -55f * e);
                if (armR != null) armR.localRotation = Quaternion.Euler(-40f * e, 0f, 60f * e);
                if (legL != null) legL.localRotation = Quaternion.Euler(-12f * e, 0f, -6f * e);
                if (legR != null) legR.localRotation = Quaternion.Euler(-24f * e, 0f, 5f * e);
                Knee(shinL, 18f * e); Knee(shinR, 46f * e);
                Knee(shinFL, 50f * e); Knee(shinFR, 28f * e); Knee(shinBL, -24f * e); Knee(shinBR, -12f * e);
                if (head != null) head.localRotation = Quaternion.Euler(-20f * e, 0f, 0f);
                if (upper != null) upper.localRotation = Quaternion.Euler(-8f * e, 0f, 0f);
                if (legFL != null) { legFL.localRotation = Quaternion.Euler(-25f * e, 0f, 0f); legBR.localRotation = Quaternion.Euler(20f * e, 0f, 0f); }
                if (neck != null) neck.localRotation = Quaternion.Euler(25f * e, 0f, 0f);
            }
            if (!landed && t >= 0.42f)
            {
                landed = true;
                if (Fx != null)
                {
                    var side = transform.rotation * new Vector3(fallRoll > 0f ? -1f : fallRoll < 0f ? 1f : 0f, 0f, fallPitch < 0f ? -1f : 0f);
                    Fx.Dust(transform.position + side * (Parts.Height * 0.55f), 0.65f, FigureStyle.Low ? 3 : 8);
                    // The hat rolls clear of the head.
                    if (Owner >= 0 && style.Gait != Gait.Quadruped) Fx.LeaveHat(transform.position + side * (Parts.Height * 1.25f), Owner, EntityId * 47f);
                }
            }
        }
    }
}
