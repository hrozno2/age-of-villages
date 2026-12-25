using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Draws one building: while it is built, a staked site, then its timber frame rising inside the scaffolding, then
    /// the walls going up; the finished model with its spinning and smoking parts once it works, and the electric-blue
    /// glow while powered; damage as loose boards, then a lean (smoke and fire are drawn by <see cref="TownLife"/>);
    /// and when destroyed a shuddering fall into its own dust that leaves rubble lying for a while.
    /// </summary>
    public sealed class BuildingView : MonoBehaviour
    {
        public int EntityId;
        public int Owner;
        public int Def;
        /// <summary>Wall-edge round: a wall or gate's joins and the Town Wall level its model was drawn for.</summary>
        public int Links, GateLinks, WallLevel;
        /// <summary>The town hall's tier this model was built for; 0 for any other building.</summary>
        public int Tier;
        /// <summary>The build board's look this model was made in (PlaceholderModels.BoardLooks), or null.</summary>
        public string BoardLook;
        /// <summary>How far the town had grown when it was made, for a soldier building in a look (PlaceholderModels.BoardLevelOf).</summary>
        public int BoardLevel = 1;
        /// <summary>Whether a camp's site is used up (<see cref="LandView.Worn"/>), and the tick it is asked again.</summary>
        public bool Worn;
        public int WornAt;

        public ModelParts Parts { get; private set; }
        /// <summary>Buildings lane: the model's live parts (signs, turret, lamps, frame, rubble), or null.</summary>
        public BuildingLife Life { get; private set; }
        public bool Complete { get; private set; }
        public bool Powered { get; private set; }
        /// <summary>True while it is finished and has its people at work (or needs none).</summary>
        public bool Working { get; private set; }
        /// <summary>0 sound, 1 hurt (loose boards, smoke), 2 badly hurt (fire, a lean).</summary>
        public int Damage { get; private set; }
        /// <summary>Health left, 0..1.</summary>
        public float Health { get; private set; } = 1f;
        /// <summary>Build progress 0..1 as last shown.</summary>
        public float Progress { get { return shownProgress; } }
        /// <summary>True once the collapse has ended and only rubble is left.</summary>
        public bool Ruined { get; private set; }

        /// <summary>Aim point for shots at this building.</summary>
        public Vector3 Center { get { return transform.position + Vector3.up * (Parts.Height * 0.35f); } }

        /// <summary>The point on this building's walls nearest to from, where a hit lands and can be seen.</summary>
        public Vector3 SurfaceToward(Vector3 from)
        {
            var c = transform.position;
            float hx = Parts.Footprint.x * 0.5f, hz = Parts.Footprint.y * 0.5f;
            return new Vector3(Mathf.Clamp(from.x, c.x - hx, c.x + hx), c.y + Mathf.Min(0.8f, Parts.Height * 0.5f),
                Mathf.Clamp(from.z, c.z - hz, c.z + hz));
        }

        /// <summary>The building's level (or the hall's tier); each one above the first draws it 6% taller.</summary>
        public int Level = 1;

        /// <summary>Fog of war: the viewer has had it in sight once (its model shows from then on), and has it in sight
        /// now. Out of sight it stands as last seen: no update, no smoke, no bar, no click.</summary>
        public bool Known, InSight = true;
        /// <summary>One every match starts with (a hall, a lane tower): shown from the start, in its starting look until
        /// the viewer has had it in sight (Scouted). AsStart: it wears that look now.</summary>
        public bool Scouted, AsStart;

        /// <summary>The boardwalk to the next building on its right, the gap it spans (-1 none), and the town it was laid out for.</summary>
        public GameObject Walk;
        public int WalkGap = -1, WalkSeen = -1;

        /// <summary>Degrees the model stands off the street's line.</summary>
        public float Turn;

        // How much narrower than its model the building is drawn, along x and z, and where its middle goes.
        Vector2 slim = Vector2.one;
        Vector3 middle;

        /// <summary>Draws the model narrow enough, and in the middle, that a strip of ground stays free all round inside its
        /// plot: two buildings that touch have a lane between them.</summary>
        public void KeepEdge()
        {
            const float edge = 0.1f;
            var box = Parts.Body.GetComponent<MeshFilter>().sharedMesh.bounds;
            float lean = Mathf.Sin(Mathf.Abs(Turn) * Mathf.Deg2Rad), x = Parts.Footprint.x * 0.5f - edge, z = Parts.Footprint.y * 0.5f - edge;
            slim = new Vector2(Mathf.Min(1f, (x - z * lean) / box.extents.x), Mathf.Min(1f, (z - x * lean) / box.extents.z));
            middle = Quaternion.Euler(0f, Turn, 0f) * new Vector3(-box.center.x * slim.x, 0f, -box.center.z * slim.y);
            Parts.Body.localPosition = middle;
        }

        /// <summary>Seconds rubble lies before it sinks away.</summary>
        public const float RubbleSeconds = 45f;

        float shownProgress = -1f;
        int shownLevel = -1, shownDamage = -1;
        CombatEffects effects;
        int collapseStep;
        bool shownComplete, shownPowered, initialised, smokeOn;
        int lastCooldown;
        float collapseStart = -1f, ruinedAt, nextWisp;

        public void Init(int id, int owner, int def, ModelParts parts)
        {
            EntityId = id; Owner = owner; Def = def; Parts = parts;
            Life = parts.GetComponent<BuildingLife>();
        }

        /// <summary>Brings the drawing up to date with the building's state. Returns true when it just finished.</summary>
        public bool Apply(Building b, BuildingDef def) { return Apply(b, def, b.Hp, def.hp, true); }

        /// <summary>Demolish: 0 while it stands, then rising towards 1 as its teardown runs (set before Apply).</summary>
        public float Teardown;
        float shownTeardown;

        public bool Apply(Building b, BuildingDef def, int hp, int maxHp, bool smokeAllowed)
        {
            if (Teardown > 0f || shownTeardown > 0f) { ShowTeardown(); if (Teardown > 0f) return false; }
            Complete = b.Complete;
            Powered = b.Powered;
            Working = b.Complete && (def.workers <= 0 || b.Workers > 0);
            float progress = b.Complete ? 1f : def.buildTicks <= 0 ? 1f : Mathf.Clamp01(b.BuildProgress / (float)def.buildTicks);
            bool justFinished = initialised && b.Complete && !shownComplete;
            bool smoke = b.Complete && smokeAllowed;
            if (!initialised || b.Complete != shownComplete || smoke != smokeOn)
            {
                if (Parts.Scaffold != null) Parts.Scaffold.SetActive(!b.Complete);
                if (Life != null && Life.Frame != null && b.Complete) Life.Frame.SetActive(false);
                Parts.Spinning = b.Complete;
                Parts.SetSmoking(smoke);
                smokeOn = smoke;
                shownComplete = b.Complete;
            }
            if (!Mathf.Approximately(progress, shownProgress) || Level != shownLevel)
            {
                Stage(progress);
                shownProgress = progress;
                shownLevel = Level;
            }
            bool glow = b.Complete && b.Powered;
            if (!initialised || glow != shownPowered)
            {
                if (Parts.Glow != null) Parts.Glow.SetActive(glow);
                shownPowered = glow;
            }
            Health = maxHp > 0 ? Mathf.Clamp01(hp / (float)maxHp) : 1f;
            int damage = !b.Complete ? 0 : Health < 0.35f ? 2 : Health < 0.7f ? 1 : 0;
            if (damage != shownDamage)
            {
                Damage = damage;
                shownDamage = damage;
                if (Life != null && Life.Boards != null) Life.Boards.SetActive(damage >= 1);
                if (shownProgress >= 1f) Stage(1f);
            }
            initialised = true;
            return justFinished;
        }

        // The building's look at this much progress: a staked site and the frame rising first, then the walls inside
        // the scaffolding. Damage leans the finished body.
        void Stage(float progress)
        {
            float grow = 1f + 0.06f * Mathf.Clamp(Level - 1, 0, 5);
            var stands = Quaternion.Euler(0f, Turn, 0f);
            if (collapseStart < 0f) Parts.Body.localRotation = stands;
            bool staged = Life != null && Life.Frame != null && progress < 1f;
            if (staged)
            {
                const float frameEnd = 0.35f;
                float frame = Mathf.Clamp01(progress / frameEnd);
                Life.Frame.SetActive(progress < 0.6f); // then the walls have closed round it
                Life.Frame.transform.localScale = new Vector3(slim.x, Mathf.Lerp(0.08f, 1f, frame) * grow, slim.y);
                bool walls = progress >= frameEnd;
                Parts.Body.gameObject.SetActive(walls);
                if (walls) Parts.Body.localScale = new Vector3(slim.x, Mathf.Lerp(0.3f, 1f, (progress - frameEnd) / (1f - frameEnd)) * grow, slim.y);
                if (Parts.Scaffold != null) Parts.Scaffold.transform.localScale = new Vector3(1f, Mathf.Lerp(0.35f, 1f, frame), 1f);
                return;
            }
            Parts.Body.gameObject.SetActive(true);
            if (Life == null)
            {
                Parts.Body.localScale = new Vector3(slim.x, Mathf.Lerp(0.06f, 1f, progress) * grow, slim.y);
                return;
            }
            Parts.Body.localScale = new Vector3(slim.x, grow, slim.y);
            if (Parts.Scaffold != null) Parts.Scaffold.transform.localScale = Vector3.one;
            if (collapseStart < 0f)
                Parts.Body.localRotation = Damage >= 2 ? Quaternion.Euler(2.5f, Turn, -3.5f) : stands;
        }

        // Demolish: the scaffold goes back up, the smoke stops and the body sinks and leans as it is taken apart.
        void ShowTeardown()
        {
            if (Mathf.Approximately(Teardown, shownTeardown)) return;
            bool on = Teardown > 0f;
            if (Parts.Scaffold != null) { Parts.Scaffold.SetActive(on); Parts.Scaffold.transform.localScale = Vector3.one; }
            Parts.Spinning = !on;
            Parts.SetSmoking(false);
            smokeOn = false;
            float grow = 1f + 0.06f * Mathf.Clamp(Level - 1, 0, 5);
            Parts.Body.gameObject.SetActive(true);
            Parts.Body.localScale = new Vector3(slim.x, Mathf.Lerp(1f, 0.15f, Teardown) * grow, slim.y);
            if (collapseStart < 0f) Parts.Body.localRotation = Quaternion.Euler(4f * Teardown, Turn, -6f * Teardown);
            shownTeardown = Teardown;
            if (!on) { initialised = false; shownProgress = -1f; } // back to normal: redraw everything
        }

        /// <summary>True on the tick a tower's cooldown restarts, which is the tick it fired.</summary>
        public bool Fired(Building b)
        {
            bool fired = b.Cooldown > lastCooldown;
            lastCooldown = b.Cooldown;
            if (fired)
            {
                LastShot = ViewClock.Time;
                if (Life != null) Life.Recoil = 1f;
            }
            return fired;
        }

        GameObject chains;

        /// <summary>Death March: a tower stands wrapped in chains and holds its fire.</summary>
        public void Chain(bool on)
        {
            if (on && chains == null) chains = PlaceholderModels.Chains(Parts);
            if (chains != null && chains.activeSelf != on) chains.SetActive(on);
        }

        /// <summary>Turns the tower's gun toward a point (from the next frames on).</summary>
        public void AimAt(Vector3 world)
        {
            if (Life == null || Life.Turret == null) return;
            var d = world - Life.Turret.position;
            if (d.x * d.x + d.z * d.z < 1e-4f) return;
            Life.AimYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            Life.Aiming = true;
        }

        /// <summary>Where shots leave the tower: its gun's muzzle, or the top of the model.</summary>
        public Vector3 Muzzle
        {
            get
            {
                if (Life != null && Life.Turret != null) return Life.Turret.TransformPoint(Life.Muzzle);
                return transform.position + Vector3.up * (Parts.Height * 0.8f);
            }
        }

        /// <summary>When this tower last fired (ViewClock.Time), or -1: its range ring shows for a while after.</summary>
        public float LastShot { get; private set; } = -100f;

        /// <summary>Starts the fall: the building shudders, tilts and sinks into its own dust, throwing up debris.</summary>
        public void Collapse() { Collapse(null); }

        public void Collapse(CombatEffects fx)
        {
            effects = fx;
            collapseStart = ViewClock.Time;
            gameObject.name = "Ruin of " + gameObject.name;
            collapseStep = 0;
            if (effects != null)
            {
                float size = Mathf.Max(Parts.Footprint.x, Parts.Footprint.y);
                effects.Dust(transform.position, 1.1f * size, 10 + (int)(size * 6f));
                effects.Debris(transform.position + Vector3.up * Parts.Height * 0.5f, size, 10 + (int)(size * 8f));
                effects.Ring(transform.position, size * 1.4f, Palette.Dust, 0.8f);
            }
            if (Walk != null) { Destroy(Walk); Walk = null; }
            Parts.SetSmoking(false);
            Parts.Spinning = false;
            if (Parts.Glow != null) Parts.Glow.SetActive(false);
            if (Parts.Scaffold != null) Parts.Scaffold.SetActive(false);
            if (Life != null && Life.Frame != null) Life.Frame.SetActive(false);
            Parts.Body.gameObject.SetActive(true);
        }

        /// <summary>True while it is falling or lying in ruins (it is no longer a building in the match).</summary>
        public bool Fallen { get { return collapseStart >= 0f; } }

        /// <summary>Clears the rubble at once (a new building on the spot, a new match).</summary>
        public void Clear() { Destroy(gameObject); }

        void Update()
        {
            if (collapseStart < 0f) return;
            if (Ruined)
            {
                // The rubble lies, then settles into the ground and is gone.
                float left = ruinedAt + RubbleSeconds - ViewClock.Time;
                // Thin smoke off the ashes for the first half minute.
                if (effects != null && left > 15f && ViewClock.Time >= nextWisp && TownLife.Detail != GraphicsQuality.Level.Low)
                {
                    nextWisp = ViewClock.Time + 0.7f;
                    effects.Puff(transform.position + new Vector3(Mathf.Sin(ViewClock.Time * 3f) * 0.3f, 0.4f, 0.1f), 0.2f, 1, Palette.Smoke);
                }
                if (left <= 0f) { Destroy(gameObject); return; }
                if (left < 3f && Life != null && Life.Rubble != null) Life.Rubble.transform.localPosition = new Vector3(0f, -(3f - left) * 0.12f, 0f);
                return;
            }
            float t = (ViewClock.Time - collapseStart) / 1.6f;
            if (t >= 1f)
            {
                if (Life == null || Life.Rubble == null) { Destroy(gameObject); return; }
                Ruined = true;
                ruinedAt = ViewClock.Time;
                Parts.Body.gameObject.SetActive(false);
                Life.Rubble.SetActive(true);
                if (effects != null) effects.Dust(transform.position, Mathf.Max(Parts.Footprint.x, Parts.Footprint.y), 6);
                return;
            }
            // Two more billows of dust as it goes down.
            if (effects != null && collapseStep < 2 && t > 0.3f + collapseStep * 0.3f)
            {
                collapseStep++;
                float size = Mathf.Max(Parts.Footprint.x, Parts.Footprint.y);
                effects.Dust(transform.position + Vector3.up * 0.3f, 1.3f * size, 8 + (int)(size * 4f));
            }
            float shake = t < 0.35f ? Mathf.Sin(ViewClock.Time * 70f) * 0.05f * (1f - t / 0.35f) : 0f;
            float sink = Mathf.Max(0f, t - 0.15f) / 0.85f;
            Parts.Body.localPosition = middle + new Vector3(shake, -sink * sink * Parts.Height, 0f);
            Parts.Body.localRotation = Quaternion.Euler(sink * 11f, Turn, sink * 7f);
            if (Life != null && Life.Rubble != null && t > 0.5f)
            {
                // The heap shows under the falling walls for the last half.
                if (!Life.Rubble.activeSelf) Life.Rubble.SetActive(true);
                Life.Rubble.transform.localScale = new Vector3(1f, Mathf.Clamp01((t - 0.5f) * 2f), 1f);
            }
        }
    }
}
