using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The Sheriff's Hand in the world: Q, W, E and R, the circle under the pointer with the rules' own answer, and
    /// what each use looks like. A Dynamite mark lies on the ground for both sides from the throw to the blast and
    /// fills as the fuse burns; a bugle's mark stays while heroes ride to it. Press to aim, click to use, right click or
    /// Escape drops it. Last Round has no ground to pick: it offers the fallen heroes on the bar (<see cref="HandHud"/>).
    /// Nothing runs or is drawn in a match without the powers. No allocation per frame.
    /// </summary>
    public sealed class HandView : MonoBehaviour
    {
        public static HandView Instance { get; private set; }

        /// <summary>Whether a match started from the game's own menus has the powers (a campaign battle does not).</summary>
        public static bool InNewMatches = true;

        /// <summary>Tests: the real pointer is left alone, so the aim stays where <see cref="Ask"/> put it. The keys still work.</summary>
        public static bool IgnorePointer;

        public bool Aiming { get; private set; }
        public HandPower Power { get; private set; }
        /// <summary>The tile under the pointer, and the rules' answer in words ("" when it can be done).</summary>
        public bool HasSpot { get; private set; }
        public TilePos Tile { get; private set; }
        public string Reason { get; private set; } = "";
        public string Note { get; private set; } = "";
        /// <summary>A refusal said for a moment beside the pointer, "" when none.</summary>
        public string Said { get; private set; } = "";
        public int Version { get; private set; }
        public Vector2 Pointer { get; private set; }

        /// <summary>Uses and blasts shown so far, and Dynamite marks on the ground now (tests).</summary>
        public int Shown { get; private set; }
        public int Marks { get; private set; }

        const float SaidSeconds = 2.2f;
        const int RingParts = 40;

        MatchRunner runner;
        PlacementController placement;
        CombatEffects effects;
        UIDocument ui;
        Camera cam;
        QuadBatch batch;
        Match seenMatch;
        int seen, askedTick = -1000, selected;
        bool leftWasDown, rightWasDown, asked;
        float saidUntil;
        static int escapeFrame = -1;

        static readonly Color32 Good = new Color32(120, 225, 125, 60), GoodEdge = new Color32(150, 245, 150, 220);
        static readonly Color32 Bad = new Color32(230, 80, 60, 60), BadEdge = new Color32(245, 110, 85, 220);
        static readonly Color32 Danger = new Color32(220, 50, 30, 70), DangerEdge = new Color32(255, 90, 55, 235);
        static readonly Color32 Ours = new Color32(230, 150, 40, 60), OursEdge = new Color32(255, 190, 80, 220);
        static readonly Color32 CallEdge = new Color32(250, 215, 120, 200), Path = new Color32(250, 215, 120, 90);
        static readonly Color HealLight = new Color(0.55f, 1f, 0.6f), Brass = new Color(1f, 0.82f, 0.4f), Fire = new Color(1f, 0.6f, 0.25f);

        public static HandView Ensure(MatchRunner runner)
        {
            if (Instance == null) Instance = new GameObject("Sheriff's Hand view").AddComponent<HandView>();
            Instance.runner = runner;
            return Instance;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        static bool Plays(Match m) { return m != null && SheriffsHand.Plays(m.State); }

        /// <summary>Whether the match on screen has the powers, so W is Dynamite Drop and the camera leaves the letters alone.</summary>
        public static bool TakesLetters(MatchRunner r) { return r != null && Plays(r.Match); }

        bool Blocked(Match m)
        {
            if (placement == null) placement = FindAnyObjectByType<PlacementController>();
            return m.State.Winner != Winner.None || runner.Paused || (placement != null && placement.InputBlocked);
        }

        // ---------------- Pressing a power ----------------

        /// <summary>A press of the power's key or button: starts aiming, or says why not; a second press drops the aim
        /// (for Last Round it gets up the first hero offered).</summary>
        public void Press(HandPower p)
        {
            var m = runner != null ? runner.Match : null;
            if (!Plays(m) || Blocked(m)) return;
            if (Aiming && Power == p)
            {
                if (p == HandPower.LastRound) GetUp(SheriffsHand.LongestWait(m.State, runner.HumanPlayer)); else Cancel();
                return;
            }
            Cancel();
            var s = m.State; var d = m.Defs; int me = runner.HumanPlayer;
            int slot = p == HandPower.LastRound ? SheriffsHand.LongestWait(s, me) : 0;
            var r = SheriffsHand.Check(s, d, me, p, s.Map.TownHalls[me], slot);
            bool anywhere = r == HandResult.Cooling || r == HandResult.NotHere || r == HandResult.NoHero || r == HandResult.NotDead || (r == HandResult.CannotAfford && p != HandPower.LastRound);
            if (anywhere) { Say(HandText.Reason(s, d, me, p, r, slot)); return; }
            if (placement != null && placement.Active) placement.Cancel();
            Aiming = true; Power = p; HasSpot = false; asked = false; Reason = ""; Note = ""; Said = "";
            Version++;
        }

        public void Cancel()
        {
            if (!Aiming) return;
            Aiming = false; HasSpot = false; Reason = ""; Note = "";
            Version++;
        }

        /// <summary>Escape on this frame: drops the aim when there is one and says whether it did (the pause menu asks first).</summary>
        public static bool CancelOnEscape(int frame)
        {
            if (escapeFrame == frame) return true;
            if (Instance == null || !Instance.Aiming) return false;
            Instance.Cancel();
            escapeFrame = frame;
            return true;
        }

        void Say(string text)
        {
            if (text.Length == 0) return;
            Said = text; saidUntil = Time.unscaledTime + SaidSeconds;
            Version++;
        }

        /// <summary>Asks the rules about the tile (tests call it without a pointer).</summary>
        public void Ask(Match m, TilePos tile)
        {
            var s = m.State; var d = m.Defs; int me = runner.HumanPlayer;
            string reason = HandText.Reason(s, d, me, Power, SheriffsHand.Check(s, d, me, Power, tile, 0), 0);
            string note = HandText.Note(s, d, me, Power, tile);
            bool same = asked && HasSpot && tile.X == Tile.X && tile.Y == Tile.Y && reason == Reason && note == Note;
            asked = true; askedTick = s.Tick; Tile = tile; HasSpot = true; Reason = reason; Note = note;
            if (!same) Version++;
        }

        /// <summary>Uses the power on the tile last asked about (tests call it without a click).</summary>
        public void Use()
        {
            if (!Aiming || Power == HandPower.LastRound || !HasSpot) return;
            if (Reason.Length > 0) { Say(Reason); return; }
            runner.Enqueue(new UseHand { Player = runner.HumanPlayer, Power = Power, At = Tile });
            Cancel();
        }

        /// <summary>Last Round for the hero in this slot of the viewer's team.</summary>
        public void GetUp(int slot)
        {
            var m = runner != null ? runner.Match : null;
            if (!Plays(m) || Blocked(m)) return;
            var s = m.State; int me = runner.HumanPlayer;
            var r = SheriffsHand.Check(s, m.Defs, me, HandPower.LastRound, default(TilePos), slot);
            if (r != HandResult.Ok) { Say(HandText.Reason(s, m.Defs, me, HandPower.LastRound, r, slot)); return; }
            runner.Enqueue(new UseHand { Player = me, Power = HandPower.LastRound, Hero = slot });
            Cancel();
        }

        // ---------------- The keys and the pointer ----------------

        void Update()
        {
            var m = runner != null ? runner.Match : null;
            if (!Plays(m)) { Cancel(); return; }
            if (Said.Length > 0 && Time.unscaledTime >= saidUntil) { Said = ""; Version++; }
            if (Blocked(m)) { Cancel(); return; }
            if (placement != null && placement.Active) Cancel();
            var mouse = Mouse.current;
            if (mouse != null && !IgnorePointer) Pointer = mouse.position.ReadValue();
            ReadKeys();
            if (Aiming && Power == HandPower.LastRound && SheriffsHand.LongestWait(m.State, runner.HumanPlayer) < 0) Cancel(); // they all got up by themselves
            if (IgnorePointer || mouse == null) return;

            bool leftDown = mouse.leftButton.isPressed, rightDown = mouse.rightButton.isPressed;
            bool leftPressed = leftDown && !leftWasDown, rightPressed = rightDown && !rightWasDown;
            leftWasDown = leftDown; rightWasDown = rightDown;
            if (!Aiming) return;
            if (rightPressed) { PlacementController.AimDroppedFrame = Time.frameCount; Cancel(); return; }
            if (Power == HandPower.LastRound) return;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;

            bool spot = false;
            var tile = Tile;
            if (placement == null || !placement.IsOverUi(Pointer))
            {
                var ray = cam.ScreenPointToRay(Pointer);
                if (Mathf.Abs(ray.direction.y) > 1e-5f)
                {
                    float t = -ray.origin.y / ray.direction.y;
                    if (t > 0f) { var p = ray.GetPoint(t); tile = WorldSpace.ToTile(p); spot = true; }
                }
            }
            if (spot != HasSpot) { HasSpot = spot; asked = false; Version++; }
            if (!spot) return;
            var s = m.State;
            if (!asked || tile.X != Tile.X || tile.Y != Tile.Y || s.Tick >= askedTick + 3 || s.Tick < askedTick) Ask(m, tile);
            if (!leftPressed) return;
            Use();
            // The click belongs to the power: what it selected under the pointer is put back.
            if (placement != null && placement.SelectedBuildingId != selected) placement.Select(selected);
        }

        void ReadKeys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame && CancelOnEscape(Time.frameCount)) return;
            if (kb.ctrlKey.isPressed || kb.altKey.isPressed || kb.leftMetaKey.isPressed || kb.rightMetaKey.isPressed || Typing()) return;
            if (kb.qKey.wasPressedThisFrame) Press(HandPower.PatchUp);
            else if ((GameSettings.Wasd ? kb.xKey : kb.wKey).wasPressedThisFrame) Press(HandPower.Dynamite);
            else if (kb.eKey.wasPressedThisFrame) Press(HandPower.Bugle);
            else if (kb.rKey.wasPressedThisFrame) Press(HandPower.LastRound);
        }

        bool Typing()
        {
            if (ui == null) { var hud = FindAnyObjectByType<HudController>(); if (hud != null) ui = hud.GetComponent<UIDocument>(); }
            var panel = ui != null && ui.rootVisualElement != null ? ui.rootVisualElement.panel : null;
            return panel != null && panel.focusController.focusedElement is TextField;
        }

        // ---------------- The world ----------------

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            if (placement != null) selected = placement.SelectedBuildingId;
            if (!Plays(m))
            {
                if (batch != null && seenMatch != null) { batch.Begin(); batch.End(); }
                seenMatch = null; Marks = 0;
                return;
            }
            if (batch == null) batch = new QuadBatch("Sheriff's Hand", transform, ViewArt.Require().Overlay);
            if (effects == null) effects = runner.GetComponent<CombatEffects>();
            var s = m.State; var h = s.Hand;
            // A match just started or loaded: what was already done makes no light.
            if (!ReferenceEquals(seenMatch, m)) { seenMatch = m; seen = h.Total; Shown = 0; Cancel(); Said = ""; }
            if (seen < h.Dropped) seen = h.Dropped;
            if (seen > h.Total) seen = h.Total;
            for (; seen < h.Total; seen++) { Show(m, h.Events[seen - h.Dropped]); Shown++; }
            Draw(m);
        }

        static Vector3 Ground(Vec2i at, float lift = 0f)
        {
            var p = WorldSpace.FromMilli(at);
            p.y = WorldGround.Height(p.x, p.z) + lift;
            return p;
        }

        void Show(Match m, HandEvent e)
        {
            if (effects == null) return;
            var s = m.State; var d = m.Defs;
            var at = Ground(e.At);
            if (e.Kind == HandEventKind.Blast)
            {
                // The stick's own fireball comes from the throw; the rules' blast throws up the dust and the stones.
                float r = d.hand.dynamite.radius / 1000f;
                effects.Ring(at, r, Fire, 0.55f);
                effects.Dust(at, r * 0.8f, 14);
                effects.Debris(at, r * 0.7f, 12);
                return;
            }
            switch (e.Power)
            {
                case HandPower.PatchUp:
                    float heal = d.hand.patchUp.radius / 1000f;
                    effects.Ring(at, heal, HealLight, 0.8f);
                    effects.Cross(at + Vector3.up * 1.4f, 0.9f, HealLight);
                    long rSq = (long)d.hand.patchUp.radius * d.hand.patchUp.radius;
                    for (int i = 0; i < s.Units.Count; i++)
                    {
                        var u = s.Units[i];
                        if (u.IsHero && u.Owner == e.Player && u.Hp > 0 && Geo.DistSq(u.Pos, e.At) <= rSq) effects.Heal(Ground(u.Pos), 1.8f, HealLight);
                    }
                    break;
                case HandPower.Dynamite:
                    float fuse = d.hand.dynamite.fuseTicks / 10f / (runner.Lan ? 1 : Mathf.Max(1, runner.DebugSpeed));
                    var hall = WorldSpace.TileCenter(s.Map.TownHalls[e.Player]) - at;
                    hall.y = 0f;
                    effects.Dynamite(at + hall.normalized * 5f + Vector3.up * 9f, at + Vector3.up * 0.15f, d.hand.dynamite.radius / 1000f, fuse);
                    break;
                case HandPower.Bugle:
                    effects.Ring(at, d.hand.bugle.hearRange / 1000f, Brass, 1.1f);
                    effects.Ring(at, d.hand.bugle.arriveRange / 1000f, Brass, 0.7f, 0.2f);
                    effects.Rays(at, 2.2f, Brass, 0.8f);
                    break;
                case HandPower.LastRound:
                    effects.Pillar(at, 5f, Brass, 1.5f);
                    effects.Rays(at, 2.4f, Brass, 1f);
                    effects.Ring(at, 2f, Brass, 0.7f);
                    effects.Dust(at, 1.1f, 10);
                    break;
            }
        }

        void Draw(Match m)
        {
            var s = m.State; var d = m.Defs; var h = s.Hand;
            int me = runner.HumanPlayer;
            batch.Begin();
            float now = s.Tick + runner.TickAlpha;
            Marks = h.Fuses.Count;
            float blast = d.hand.dynamite.radius / 1000f;
            for (int i = 0; i < h.Fuses.Count; i++)
            {
                var f = h.Fuses[i];
                bool ours = f.Owner == me;
                float k = Mathf.Clamp01((now - f.LitTick) / Mathf.Max(1, f.BlowTick - f.LitTick));
                var c = WorldSpace.FromMilli(f.At);
                Disc(c, blast, ours ? Ours : Danger, 0.06f);
                Disc(c, blast * k, ours ? Ours : Danger, 0.07f);
                Ring(c, blast, 0.14f, ours ? OursEdge : DangerEdge, 0.08f);
            }
            for (int p = 0; p < h.BugleTicks.Length; p++)
            {
                if (h.BugleTicks[p] <= 0) continue;
                var c = WorldSpace.FromMilli(h.BugleAt[p]);
                float pulse = 0.5f + 0.5f * Mathf.Sin(now * 0.6f);
                Ring(c, d.hand.bugle.arriveRange / 1000f * (0.85f + 0.15f * pulse), 0.12f, p == me ? CallEdge : BadEdge, 0.07f);
                if (p == me) Riders(s, h.BugleAt[p], d.hand.bugle.arriveRange, h.Riders[p]);
            }
            if (Aiming && HasSpot && Power != HandPower.LastRound)
            {
                bool ok = Reason.Length == 0;
                var c = WorldSpace.TileCenter(Tile);
                float r = SheriffsHand.RadiusOf(d, Power) / 1000f;
                if (Power == HandPower.Bugle)
                {
                    // Where they gather, how far it is heard, and who would come.
                    Disc(c, d.hand.bugle.arriveRange / 1000f, ok ? Good : Bad, 0.06f);
                    Ring(c, r, 0.12f, ok ? GoodEdge : BadEdge, 0.07f);
                    if (ok) Riders(s, Geo.TileCenter(Tile), d.hand.bugle.arriveRange, -1);
                }
                else
                {
                    Disc(c, r, ok ? Good : Bad, 0.06f);
                    Ring(c, r, 0.12f, ok ? GoodEdge : BadEdge, 0.07f);
                }
            }
            batch.End();
        }

        // Lines from the viewer's heroes to the mark: those named in the bits, or (-1) all near enough to hear it.
        void Riders(MatchState s, Vec2i at, long near, int bits)
        {
            long hear = runner.Match.Defs.hand.bugle.hearRange;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (!u.IsHero || u.Owner != runner.HumanPlayer || u.Hp <= 0) continue;
                long dist = Geo.DistSq(u.Pos, at);
                if (dist <= near * near || (bits == -1 ? dist > hear * hear : (bits & (1 << u.HeroIndex)) == 0)) continue;
                batch.GroundLine(Ground(u.Pos, 0.08f), Ground(at, 0.08f), 0.1f, Path);
            }
        }

        static Vector3 On(Vector3 c, float r, float turn, float lift)
        {
            float a = -turn * 2f * Mathf.PI; // clockwise from above, the side that shows
            var p = new Vector3(c.x + Mathf.Cos(a) * r, 0f, c.z + Mathf.Sin(a) * r);
            p.y = WorldGround.Height(p.x, p.z) + lift;
            return p;
        }

        void Disc(Vector3 c, float r, Color32 col, float lift)
        {
            if (r <= 0.01f) return;
            c.y = WorldGround.Height(c.x, c.z) + lift;
            const float step = 1f / RingParts;
            for (int i = 0; i < RingParts; i += 2)
                batch.Quad(c, On(c, r, i * step, lift), On(c, r, (i + 1) * step, lift), On(c, r, (i + 2) * step, lift), col);
        }

        void Ring(Vector3 c, float r, float width, Color32 col, float lift)
        {
            const float step = 1f / RingParts;
            for (int i = 0; i < RingParts; i++)
                batch.Quad(On(c, r - width, i * step, lift), On(c, r, i * step, lift), On(c, r, (i + 1) * step, lift), On(c, r - width, (i + 1) * step, lift), col);
        }
    }
}
