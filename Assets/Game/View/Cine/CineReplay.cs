using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View.Cine
{
    /// <summary>
    /// Replays of what actually happened, kept and played in the view only (the match's state is read, never written,
    /// so its checksum cannot change).
    ///
    /// Recording: once a tick, after the unit views synced, the last <see cref="RingTicks"/> ticks (8 seconds at
    /// <see cref="MatchRunner.TickSeconds"/>) of up to <see cref="MaxActors"/> actors go into a ring: every living
    /// hero, every unit that is fighting (it has a target), and units near a hero. Per actor: its unit id, place,
    /// health, level, whether it struck this tick (and the point it struck at), was hurt, was stunned, or died this
    /// tick. Facing is not stored: a figure turns to where it walks and what it strikes, as the live figures do.
    /// When a moment is recorded, the ring's frames near the place are copied into one of <see cref="Clips"/> clips
    /// (so the card can be clicked seconds later and still show the lead-up), and the next <see cref="TailTicks"/>
    /// ticks are added to it as they happen. Everything is made once, in the constructor: a tick allocates nothing.
    ///
    /// Playing: a pool of placeholder figures (the same models and animation as the live ones, made when a clip
    /// first needs them and kept for the next replay) is stepped through the clip's frames while the live figures
    /// are hidden; strikes fire the same shot effects, hits flinch and flash, deaths fall. The director moves the
    /// camera and sets the pace (the frames advance by its rate, so slow motion is the same frames spaced out).
    /// </summary>
    public sealed class CineReplay
    {
        public const int RingTicks = 80;
        public const int MaxActors = 64;
        public const int Clips = 4;
        /// <summary>The clip kept for the end of the match (the others go to the Watch cards).</summary>
        public const int ShowdownClip = Clips - 1;
        public const int TailTicks = 12;
        public const int ClipTicks = RingTicks + TailTicks;
        /// <summary>Tiles: units this near a hero are recorded (once recorded, kept until further than Far).</summary>
        const long Near = 9, Far = 13;
        /// <summary>Tiles around a moment's place that its clip keeps.</summary>
        public const float ClipRadius = 15f;
        const int MaxGhosts = 128;
        /// <summary>Tiles between the two of the stand-off.</summary>
        public const float StandOff = 7f;

        const byte Hero = 1, Attacked = 2, Hurt = 4, Dead = 8, Stunned = 16, Target = 32;

        struct Sample
        {
            public int Id, Hp, MaxHp, Cooldown;
            public float X, Z;
            public Vector3 At;
            public string Def;
            public byte Owner, Level, Star, Flags;
        }

        sealed class Track
        {
            public readonly Sample[] Samples;
            public readonly int[] Count, Tick;
            public Track(int ticks) { Samples = new Sample[ticks * MaxActors]; Count = new int[ticks]; Tick = new int[ticks]; }
        }

        sealed class Clip
        {
            public readonly Track Track = new Track(ClipTicks);
            public int Serial, Frames, Moment, TailLeft;
            public Vector3 Focus;
        }

        sealed class Ghost
        {
            public GameObject Go;
            public UnitView View;
            public string Def;
            public int Owner, Id, Stamp;
            public bool Taken, Shown, Fell, IsHero;
            public UnitView As; // the live figure it is dressed as (a horse, a bottle on the belt), or null
        }

        // ---------------- recording ----------------

        readonly Track ring = new Track(RingTicks);
        int head, taken;
        Dictionary<int, int> slotNow = new Dictionary<int, int>(MaxActors * 2), slotBefore = new Dictionary<int, int>(MaxActors * 2);
        readonly bool[] seen = new bool[MaxActors];
        readonly int[] later = new int[MaxActors];
        readonly Vec2i[] heroAt = new Vec2i[32];
        readonly Clip[] clips = new Clip[Clips];
        int clipSerial;

        // ---------------- playing ----------------

        readonly Transform root;
        readonly List<Ghost> ghosts = new List<Ghost>(MaxGhosts);
        readonly Dictionary<int, Ghost> byId = new Dictionary<int, Ghost>(MaxActors * 4);
        CombatEffects effects;
        Clip playing;
        float playT;
        int applied, stamp;
        Ghost ghostA, ghostB;
        Vector3 fixedA, fixedB, seenA, seenB;

        /// <summary>True while a clip plays.</summary>
        public bool Playing { get { return playing != null; } }
        /// <summary>Where the one who did it stands now in the replay (its figure, or a fixed point when it has none).</summary>
        public Vector3 PosA { get { return ghostA != null ? seenA : fixedA; } }
        /// <summary>Where the one it happened to stands or fell (its figure, or the place itself).</summary>
        public Vector3 PosB { get { return ghostB != null ? seenB : fixedB; } }
        /// <summary>Frames recorded in the ring now (for tests).</summary>
        public int Recorded { get { return taken; } }
        /// <summary>The frame of the clip shown now (for tests), and how many it has.</summary>
        public int FrameNow { get { return applied; } }
        public int FramesPlaying { get { return playing != null ? playing.Frames : 0; } }
        public int MomentFrame { get { return playing != null ? playing.Moment : -1; } }
        /// <summary>Figures standing in for actors in the replay now (for tests).</summary>
        public int GhostsShown { get { int n = 0; for (int i = 0; i < ghosts.Count; i++) if (ghosts[i].Shown) n++; return n; } }
        /// <summary>Figures made so far, kept for the next replay (for tests).</summary>
        public int PoolSize { get { return ghosts.Count; } }

        // A framed figure's place on the ground while it is in the picture; where it was last seen when it is not.
        static void Follow(Ghost g, ref Vector3 last)
        {
            if (g == null || g.Go == null || !g.Shown) return;
            last = g.Go.transform.position;
            last.y = 0f;
        }

        // Where an actor first is at or after a frame (before it, if it is in none after).
        Vector3 FirstSeen(Ghost g, int from, Vector3 fallback)
        {
            if (g == null) return fallback;
            var t = playing.Track;
            for (int f = from; f < playing.Frames; f++) if (Find(t, f, g.Id, out var x)) return new Vector3(x.X, 0f, x.Z);
            for (int f = from - 1; f >= 0; f--) if (Find(t, f, g.Id, out var x)) return new Vector3(x.X, 0f, x.Z);
            return fallback;
        }

        public CineReplay(Transform parent)
        {
            var go = new GameObject("Cine replay");
            go.transform.SetParent(parent, false);
            root = go.transform;
            for (int i = 0; i < Clips; i++) clips[i] = new Clip();
        }

        /// <summary>A new match (or a load): nothing recorded is of this match any more.</summary>
        public void Reset()
        {
            End();
            head = 0; taken = 0;
            slotNow.Clear(); slotBefore.Clear();
            for (int i = 0; i < Clips; i++) { clips[i].Frames = 0; clips[i].Serial = 0; clips[i].TailLeft = 0; }
        }

        public void Destroy()
        {
            End();
            if (root != null) Object.Destroy(root.gameObject);
        }

        /// <summary>Records this tick. Called once a tick after the unit views synced; allocates nothing.</summary>
        public void Record(MatchState s, UnitViews units, BuildingViews buildings)
        {
            if (s == null || units == null) return;
            int before = (head - 1 + RingTicks) % RingTicks;
            bool havePrev = taken > 0 && ring.Tick[before] == s.Tick - 1;
            // A gap in the ticks (a load, a fast-forward that skipped us): what is in the ring is another time.
            if (taken > 0 && !havePrev)
            {
                taken = 0;
                slotBefore.Clear();
                for (int c = 0; c < Clips; c++) clips[c].TailLeft = 0;
            }
            int prevCount = havePrev ? ring.Count[before] : 0;
            for (int k = 0; k < prevCount; k++) seen[k] = false;

            int heroes = 0;
            var list = s.Units;
            for (int i = 0; i < list.Count && heroes < heroAt.Length; i++)
                if (list[i].IsHero && list[i].Hp > 0) heroAt[heroes++] = list[i].Pos;

            int row = head * MaxActors, n = 0, waiting = 0;
            slotNow.Clear();
            for (int i = 0; i < list.Count; i++)
            {
                var u = list[i];
                if (u.Hp <= 0) continue;
                int slot = -1;
                bool was = havePrev && slotBefore.TryGetValue(u.Id, out slot);
                if (was) seen[slot] = true;
                if (!u.IsHero && u.TargetEntityId == 0 && !NearHero(u.Pos, heroes, was ? Far : Near)) continue;
                // Heroes and those already in the picture first; newcomers after, while there is room.
                if (u.IsHero || was) { if (n < MaxActors && Write(s, u, units, buildings, row + n, was ? before * MaxActors + slot : -1)) n++; }
                else if (waiting < MaxActors) later[waiting++] = i;
            }
            // Those in the last frame that are gone from the match: they died this tick.
            for (int k = 0; k < prevCount && n < MaxActors; k++)
            {
                if (seen[k]) continue;
                var p = ring.Samples[before * MaxActors + k];
                if ((p.Flags & Dead) != 0) continue;
                p.Flags = (byte)((p.Flags & Hero) | Dead);
                p.Hp = 0;
                ring.Samples[row + n++] = p;
            }
            for (int k = 0; k < waiting && n < MaxActors; k++)
                if (Write(s, list[later[k]], units, buildings, row + n, -1)) n++;

            ring.Count[head] = n;
            ring.Tick[head] = s.Tick;
            head = (head + 1) % RingTicks;
            if (taken < RingTicks) taken++;
            var swap = slotBefore; slotBefore = slotNow; slotNow = swap;

            // Clips still taking their tail get this tick too.
            for (int c = 0; c < Clips; c++)
            {
                var clip = clips[c];
                if (clip.TailLeft <= 0 || clip.Frames <= 0) continue;
                clip.TailLeft--;
                if (clip.Frames >= ClipTicks) { clip.TailLeft = 0; continue; }
                CopyFrame((head - 1 + RingTicks) % RingTicks, clip, clip.Frames);
                clip.Frames++;
            }
        }

        bool NearHero(Vec2i at, int heroes, long tiles)
        {
            long r = tiles * Geo.Tile, r2 = r * r;
            for (int h = 0; h < heroes; h++) if (Geo.DistSq(at, heroAt[h]) <= r2) return true;
            return false;
        }

        // One actor into the ring. prev: its sample of the tick before (-1 none), for what changed since.
        bool Write(MatchState s, Unit u, UnitViews units, BuildingViews buildings, int at, int prev)
        {
            if (!units.TryGetAny(u.Id, out var view) || view == null) return false;
            var pos = WorldSpace.FromMilli(u.Pos);
            byte flags = 0;
            int level = 0;
            if (u.IsHero)
            {
                flags |= Hero;
                var h = Teams.Of(s, u);
                if (h != null) level = Mathf.Clamp(h.Level, 0, 255);
            }
            if (u.StunTicks > 0) flags |= Stunned;
            if (u.TargetEntityId != 0) flags |= Target;
            Vector3 point = default;
            if (prev >= 0)
            {
                if (u.Hp < ring.Samples[prev].Hp) flags |= Hurt;
                if (u.Cooldown > ring.Samples[prev].Cooldown && u.TargetEntityId != 0)
                {
                    // Where the blow went: the target's chest, or the near face of a building.
                    if (units.TryGetAny(u.TargetEntityId, out var tv) && tv != null) { point = tv.Current + Vector3.up * (tv.Parts.Height * 0.5f); flags |= Attacked; }
                    else if (buildings != null && buildings.TryGetAny(u.TargetEntityId, out var bv) && bv != null) { point = bv.SurfaceToward(view.Current); flags |= Attacked; }
                }
            }
            ring.Samples[at] = new Sample
            {
                Id = u.Id, Hp = u.Hp, MaxHp = u.MaxHp, Cooldown = u.Cooldown, X = pos.x, Z = pos.z, At = point, Def = view.DefId,
                Owner = (byte)Mathf.Clamp(u.Owner, 0, 255), Level = (byte)level, Star = (byte)Mathf.Clamp(u.Star, 0, 255), Flags = flags,
            };
            slotNow[u.Id] = at % MaxActors;
            return true;
        }

        // A frame of the ring into a clip: the actors within the clip's radius of its place.
        void CopyFrame(int from, Clip clip, int to)
        {
            int n = 0, src = from * MaxActors, dst = to * MaxActors, count = ring.Count[from];
            float r2 = ClipRadius * ClipRadius;
            for (int k = 0; k < count; k++)
            {
                float dx = ring.Samples[src + k].X - clip.Focus.x, dz = ring.Samples[src + k].Z - clip.Focus.z;
                if (dx * dx + dz * dz > r2) continue;
                clip.Track.Samples[dst + n++] = ring.Samples[src + k];
            }
            clip.Track.Count[to] = n;
            clip.Track.Tick[to] = ring.Tick[from];
        }

        /// <summary>Keeps the last seconds around a place as a clip (the newest frame is the moment), and goes on
        /// adding the next ticks to it. Card clips: the free or oldest of them. Returns the clip's serial (0: nothing
        /// was recorded to keep), to ask for it by later.</summary>
        public int Keep(Vector3 focus, bool showdown, out int index)
        {
            index = -1;
            if (taken == 0) return 0;
            index = showdown ? ShowdownClip : OldestCard();
            if (index < 0 || clips[index] == playing) { index = -1; return 0; }
            var clip = clips[index];
            clip.Focus = focus;
            clip.Frames = 0;
            int start = (head - taken + RingTicks) % RingTicks;
            for (int k = 0; k < taken; k++) CopyFrame((start + k) % RingTicks, clip, k);
            clip.Frames = taken;
            clip.Moment = taken - 1;
            clip.TailLeft = TailTicks;
            clip.Serial = ++clipSerial;
            return clip.Serial;
        }

        int OldestCard()
        {
            int index = -1;
            for (int c = 0; c < ShowdownClip; c++)
                if (clips[c] != playing && (index < 0 || clips[c].Serial < clips[index].Serial)) index = c;
            return index;
        }

        /// <summary>
        /// The stand-off: a clip that never happened, for two living heroes as they look now. They step out towards each
        /// other along way, stand, both raise their weapon, winner strikes first and loser falls. Written over the
        /// oldest card's clip; returns its serial, as <see cref="Keep"/> does.
        /// </summary>
        public int Stage(UnitView winner, UnitView loser, Vector3 at, Vector3 way, out int index)
        {
            const int moment = 30, frames = 70, still = moment - 14, draw = moment - 3;
            index = OldestCard();
            var clip = clips[index];
            clip.Focus = at;
            clip.Frames = frames;
            clip.Moment = moment;
            clip.TailLeft = 0;
            var chest = Vector3.up * 0.6f;
            for (int f = 0; f < frames; f++)
            {
                clip.Track.Count[f] = 2;
                clip.Track.Tick[f] = f;
                var off = way.normalized * (StandOff * 0.5f + 0.12f * Mathf.Max(0, still - f));
                for (int k = 0; k < 2; k++)
                {
                    var v = k == 0 ? winner : loser;
                    var pos = k == 0 ? at - off : at + off;
                    byte flags = Hero;
                    if (f >= draw && f <= moment) flags |= Target;
                    if (f == moment && k == 0) flags |= Attacked;
                    if (f > moment && k == 1) flags |= Dead;
                    clip.Track.Samples[f * MaxActors + k] = new Sample
                    {
                        Id = v.EntityId, Hp = 1, MaxHp = 1, Cooldown = moment - f, X = pos.x, Z = pos.z, Def = v.DefId, Owner = (byte)v.Owner, Level = 1, Star = 1, Flags = flags,
                        At = WorldGround.On(k == 0 ? at + off : at - off) + chest,
                    };
                }
            }
            return clip.Serial = ++clipSerial;
        }

        /// <summary>True while the clip of that serial is still kept (a later moment may have taken its place).</summary>
        public bool Has(int index, int serial)
        {
            return serial > 0 && index >= 0 && index < Clips && clips[index].Serial == serial && clips[index].Frames > 1;
        }

        // ---------------- playing ----------------

        /// <summary>
        /// Sets a clip up to play: a figure for every actor in it (made now if the pool has none of its kind, so no
        /// frame of the replay makes one), and the two the camera frames. B is the one it happened to: the unit
        /// subject if the clip has it, else (wantFallen) whoever of the other side fell nearest the place just
        /// before the moment, else the place itself. A is the one who did it: the unit actor if the clip has it, else
        /// the actor of side nearest B at the moment (heroes first), else a point toward that side's hall (home).
        /// </summary>
        public bool Begin(int index, int serial, int subject, int actor, int side, bool wantFallen, Vector3 home, CombatEffects fx)
        {
            if (!Has(index, serial)) return false;
            End();
            var clip = clips[index];
            effects = fx;
            byId.Clear();
            for (int i = 0; i < ghosts.Count; i++) { ghosts[i].Taken = false; ghosts[i].Shown = false; }
            var t = clip.Track;
            for (int f = 0; f < clip.Frames; f++)
                for (int k = 0; k < t.Count[f]; k++)
                {
                    int at = f * MaxActors + k;
                    if (byId.ContainsKey(t.Samples[at].Id)) continue;
                    var g = Take(ref t.Samples[at]);
                    if (g != null) byId.Add(t.Samples[at].Id, g);
                }
            if (byId.Count == 0) return false;
            playing = clip;
            fixedB = clip.Focus;
            ghostA = ghostB = null;
            int m = Mathf.Clamp(clip.Moment, 0, clip.Frames - 1);
            if (subject != 0) byId.TryGetValue(subject, out ghostB);
            if (ghostB == null && wantFallen)
            {
                float best = 36f;
                for (int f = m; f >= 0 && f >= m - 4; f--)
                    for (int k = 0; k < t.Count[f]; k++)
                    {
                        var x = t.Samples[f * MaxActors + k];
                        if ((x.Flags & Dead) == 0 || x.Owner == side) continue;
                        float d = Sq(x.X - clip.Focus.x, x.Z - clip.Focus.z) * ((x.Flags & Hero) != 0 || x.Owner == Camps.Neutral ? 0.25f : 1f);
                        if (d < best && byId.TryGetValue(x.Id, out var g)) { best = d; ghostB = g; }
                    }
            }
            Vector3 b = clip.Focus;
            if (ghostB != null) for (int f = m; f >= 0; f--) if (Find(t, f, ghostB.Id, out var x)) { b = new Vector3(x.X, 0f, x.Z); break; }
            fixedB = b;
            if (actor != 0) byId.TryGetValue(actor, out ghostA);
            if (ghostA == null && side >= 0)
            {
                float best = float.MaxValue;
                for (int k = 0; k < t.Count[m]; k++)
                {
                    var x = t.Samples[m * MaxActors + k];
                    if (x.Owner != side || (x.Flags & Dead) != 0) continue;
                    float d = Sq(x.X - b.x, x.Z - b.z) * ((x.Flags & Hero) != 0 ? 0.3f : 1f);
                    if (d < best && byId.TryGetValue(x.Id, out var g) && g != ghostB) { best = d; ghostA = g; }
                }
            }
            var away = home - b; away.y = 0f;
            if (away.sqrMagnitude < 1f) away = Vector3.back;
            fixedA = b + away.normalized * 3f;
            playT = 0f;
            applied = -1;
            return true;
        }

        static float Sq(float x, float z) { return x * x + z * z; }

        static bool Find(Track t, int frame, int id, out Sample s)
        {
            for (int k = 0; k < t.Count[frame]; k++)
                if (t.Samples[frame * MaxActors + k].Id == id) { s = t.Samples[frame * MaxActors + k]; return true; }
            s = default;
            return false;
        }

        // A pooled figure of that kind and side, else a new one (while the pool has room).
        Ghost Take(ref Sample x)
        {
            for (int i = 0; i < ghosts.Count; i++)
            {
                var g = ghosts[i];
                if (g.Taken || g.Owner != x.Owner || g.Def != x.Def || g.Go == null) continue;
                g.Taken = true; g.Id = x.Id; g.Fell = false; g.As = null;
                Size(g, x.Star);
                if (g.View.Bars != null) g.View.Bars.Refresh(x.Level, x.Hp, x.MaxHp);
                return g;
            }
            if (ghosts.Count >= MaxGhosts || string.IsNullOrEmpty(x.Def)) return null;
            var go = PlaceholderModels.Unit(x.Def, x.Owner);
            go.name = "Replay " + x.Def;
            go.transform.SetParent(root, false);
            var view = go.AddComponent<UnitView>();
            view.Init(-100000 - ghosts.Count, x.Owner, -1, go.GetComponent<ModelParts>(), new Vector3(x.X, 0f, x.Z), 0);
            view.Setup(x.Def, !FigureStyle.Low);
            view.Fx = effects;
            view.Ghost = true;
            bool hero = (x.Flags & Hero) != 0;
            if (hero) { view.Bars = HeroBars.Attach(view); view.Bars.Refresh(x.Level, x.Hp, x.MaxHp); }
            go.SetActive(false);
            var made = new Ghost { Go = go, View = view, Def = x.Def, Owner = x.Owner, Id = x.Id, Taken = true, IsHero = hero };
            Size(made, x.Star);
            ghosts.Add(made);
            return made;
        }

        static void Size(Ghost g, int star)
        {
            g.Go.transform.localScale = !g.IsHero && star > 1 ? Vector3.one * (star >= 3 ? 1.4f : 1.2f) : Vector3.one;
        }

        /// <summary>Dresses the two framed figures as those live ones are now: on a horse, with a bottle on the belt.</summary>
        public void Dress(UnitView a, UnitView b)
        {
            if (ghostA != null) ghostA.As = a;
            if (ghostB != null) ghostB.As = b;
        }

        /// <summary>Starts the clip so that its moment comes this many seconds of clip time in (frames before the
        /// clip's first hold still on the first).</summary>
        public void Start(float secondsToMoment)
        {
            if (playing == null) return;
            playT = playing.Moment - secondsToMoment / MatchRunner.TickSeconds;
            for (int i = 0; i < ghosts.Count; i++)
            {
                ghosts[i].Fell = false;
                if (ghosts[i].Shown) { ghosts[i].Shown = false; ghosts[i].Go.SetActive(false); }
            }
            int first = Mathf.Clamp(Mathf.FloorToInt(playT), 0, playing.Frames - 1);
            applied = first - 1;
            seenA = FirstSeen(ghostA, first, fixedA);
            seenB = FirstSeen(ghostB, first, fixedB);
            Advance(0f, 0f, 0f);
        }

        /// <summary>A frame of the replay: the clip moves on by seconds * rate, the figures take the frames passed
        /// and are drawn between the last two. Allocates nothing.</summary>
        public void Advance(float seconds, float rate, float animSeconds)
        {
            if (playing == null) return;
            playT += seconds * rate / MatchRunner.TickSeconds;
            int want = Mathf.Clamp(Mathf.FloorToInt(playT), 0, playing.Frames - 1);
            while (applied < want) Apply(++applied);
            float alpha = applied >= playing.Frames - 1 ? 1f : Mathf.Clamp01(playT - applied);
            for (int i = 0; i < ghosts.Count; i++)
                if (ghosts[i].Shown && ghosts[i].Go != null) ghosts[i].View.Render(alpha, animSeconds);
            Follow(ghostA, ref seenA);
            Follow(ghostB, ref seenB);
        }

        void Apply(int frame)
        {
            var t = playing.Track;
            stamp++;
            int tick = t.Tick[frame];
            for (int k = 0; k < t.Count[frame]; k++)
            {
                int at = frame * MaxActors + k;
                if (!byId.TryGetValue(t.Samples[at].Id, out var g) || g.Go == null) continue;
                var pos = new Vector3(t.Samples[at].X, 0f, t.Samples[at].Z);
                byte flags = t.Samples[at].Flags;
                g.Stamp = stamp;
                if ((flags & Dead) != 0)
                {
                    if (g.Shown && !g.Fell)
                    {
                        g.Fell = true;
                        g.View.Die();
                        if (effects != null) effects.Dust(g.View.Current, 0.6f, 5);
                    }
                    continue;
                }
                if (g.Fell) continue;
                if (!g.Shown)
                {
                    g.Shown = true;
                    g.Go.SetActive(true);
                    g.View.Revive(pos);
                    if (g.IsHero) g.View.Show(g.As != null && g.As.Riding, g.As != null && g.As.Powder, g.As != null && g.As.Bottle);
                }
                else g.View.Step(pos);
                var v = g.View;
                v.WindUp((flags & Target) != 0 ? t.Samples[at].Cooldown * MatchRunner.TickSeconds : -1f);
                if ((flags & Target) != 0 && t.Samples[at].At != default) v.Aim(t.Samples[at].At);
                v.Stunned = (flags & Stunned) != 0;
                if (v.Bars != null) v.Bars.Refresh(t.Samples[at].Level, t.Samples[at].Hp, t.Samples[at].MaxHp);
                if ((flags & Attacked) != 0)
                {
                    v.Attacked(t.Samples[at].At, !FigureStyle.IsRanged(v.Weapon));
                    if (effects != null) UnitViews.Fire(effects, v, t.Samples[at].At, 0f, g.Owner == Camps.Neutral);
                }
                if ((flags & Hurt) != 0 && v.SinceHit >= CombatEffects.HitEvery)
                {
                    v.Hit();
                    if (effects != null) effects.Flash(v.Chest, v.Parts.Height * (g.IsHero ? 0.42f : 0.36f), CombatEffects.HitFlash);
                }
                if (v.Stunned && effects != null) UnitViews.Dazed(effects, v, tick);
            }
            // Those not in this frame (walked out of the picture, or not yet in it) are not drawn; the fallen lie.
            for (int i = 0; i < ghosts.Count; i++)
            {
                var g = ghosts[i];
                if (!g.Shown || g.Fell || g.Stamp == stamp) continue;
                g.Shown = false;
                g.Go.SetActive(false);
            }
        }

        /// <summary>Ends the replay: its figures go back to the pool, out of sight.</summary>
        public void End()
        {
            playing = null;
            ghostA = ghostB = null;
            for (int i = 0; i < ghosts.Count; i++)
            {
                var g = ghosts[i];
                g.Taken = false; g.Shown = false; g.Fell = false;
                if (g.Go != null) g.Go.SetActive(false);
            }
            byId.Clear();
        }
    }
}
