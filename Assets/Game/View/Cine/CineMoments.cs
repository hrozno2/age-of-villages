using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View.Cine
{
    /// <summary>One big moment the player can click to see: who made it (Ours), what it was, where, and the trail
    /// of the heroes who made it over the seconds before. Pooled: records are reused, never made per frame.</summary>
    public sealed class CineAlert
    {
        public const int TrailCapacity = 64;
        public bool Live;
        public int Serial;
        public string Kind;
        public bool Ours;
        public string Chip, Title, Meaning;
        public Vector3 At;
        public int Tick;
        public float Born;
        public readonly Vector3[] Trail = new Vector3[TrailCapacity];
        public int TrailCount;
    }

    /// <summary>
    /// Watches the match for the big advances of either side (a lane tower taken, a key building finished, a hero's
    /// full signature, an objective won, a town broken into) and keeps a ring buffer of every hero's recent position,
    /// sampled every few ticks, so each moment carries the route its heroes took to it. Read-only over the match;
    /// all storage is made when a match is bound. Signatures come from the HUD's events (<see cref="CineAlertChips"/>
    /// forwards them); objectives come from whoever runs them, through <see cref="Report"/>.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class CineMoments
    {
        public static CineMoments Current { get; private set; }

        /// <summary>Raised when a moment is recorded (the chips listen).</summary>
        public event System.Action<CineAlert> Raised;

        readonly CineAlert[] pool = new CineAlert[12];
        int serial;
        MatchRunner runner;
        Match bound;
        // Trail ring: samples x heroes of positions; filled[i] says the hero was alive at that sample.
        Vector3[] ring = new Vector3[0];
        bool[] alive = new bool[0];
        int heroes, samples, head, taken;
        struct Tower { public int Id, Owner, Lane; public Vector3 At; public bool Standing; }
        readonly List<Tower> towers = new List<Tower>();
        readonly HashSet<int> finished = new HashSet<int>();
        bool[] keyDef = new bool[0];
        readonly bool[] inZone = new bool[2];
        readonly int[] zoneQuietUntil = new int[2];

        public CineMoments(MatchRunner runner)
        {
            this.runner = runner;
            for (int i = 0; i < pool.Length; i++) pool[i] = new CineAlert();
            Current = this;
        }

        public void Release() { if (Current == this) Current = null; }

        /// <summary>The objectives lane (or anyone running a map objective) calls this when a side wins one.</summary>
        public static void Report(int side, Vector3 at, string objectiveName)
        {
            if (Current != null) Current.Objective(side, at, objectiveName);
        }

        public void Objective(int side, Vector3 at, string name)
        {
            if (runner == null || runner.Match == null) return;
            Record("objective", side, at, name, null);
        }

        /// <summary>A hero's full signature (from the HUD's Signature event).</summary>
        public void Signature(int side, int heroDef, string signatureName)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            var s = m.State;
            var at = HallOf(s, side);
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                if (h.Owner != side || h.Def != heroDef) continue;
                var u = HeroSystem.HeroUnit(s, h);
                if (u != null) at = WorldSpace.FromMilli(u.Pos);
            }
            Record("signature", side, at, signatureName, MatchEvents.HeroName(m.Defs, heroDef));
        }

        public void Tick()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            var s = m.State;
            if (bound != m || s.Heroes.Length != heroes) { Bind(m); return; }
            var set = CineData.File.settings;
            if (s.Tick % Mathf.Max(1, set.trailSampleTicks) == 0) Sample(s);
            if (s.Tick % 5 != 0) return;
            var d = m.Defs;
            // Lane towers taken.
            for (int i = 0; i < towers.Count; i++)
            {
                var t = towers[i];
                if (!t.Standing) continue;
                var b = Find(s, t.Id);
                if (b != null && b.Hp > 0) continue;
                t.Standing = false;
                towers[i] = t;
                Record("tower", 1 - t.Owner, t.At, HeroNames.Lane(s.Map, t.Lane, false), null);
            }
            // Key buildings finished.
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Def < 0 || b.Def >= keyDef.Length || !keyDef[b.Def] || !b.Complete || b.Hp <= 0) continue;
                if (!finished.Add(b.Id)) continue;
                var def = d.buildings[b.Def];
                Record("building", b.Owner, WorldSpace.FootprintCenter(b.Origin, def.width, def.height), def.name, null);
            }
            // A town broken into: the first enemy in its build zone after a quiet spell.
            if (s.Tick % 10 == 0)
                for (int p = 0; p < 2 && p < s.Map.TownHalls.Length; p++)
                {
                    bool now = Defence.EnemyInZone(s, d, p, out var at);
                    if (now && !inZone[p] && s.Tick >= zoneQuietUntil[p])
                    {
                        Record("breakin", 1 - p, WorldSpace.FromMilli(at), null, null);
                        zoneQuietUntil[p] = s.Tick + Mathf.RoundToInt(set.breakInCooldownSeconds * 10f);
                    }
                    inZone[p] = now;
                }
        }

        void Bind(Match m)
        {
            bound = m;
            var s = m.State; var d = m.Defs;
            var set = CineData.File.settings;
            heroes = s.Heroes.Length;
            samples = Mathf.Clamp(set.trailSamples, 2, CineAlert.TrailCapacity);
            ring = new Vector3[samples * Mathf.Max(1, heroes)];
            alive = new bool[samples * Mathf.Max(1, heroes)];
            head = 0; taken = 0;
            towers.Clear();
            finished.Clear();
            keyDef = new bool[d.buildings.Count];
            for (int i = 0; i < d.buildings.Count; i++) keyDef[i] = set.keyBuildings != null && set.keyBuildings.Contains(d.buildings[i].id);
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                var def = d.buildings[b.Def];
                if (def.laneTier > 0)
                    towers.Add(new Tower { Id = b.Id, Owner = b.Owner, Lane = b.Lane, At = WorldSpace.FootprintCenter(b.Origin, def.width, def.height), Standing = b.Hp > 0 });
                if (b.Complete && b.Def < keyDef.Length && keyDef[b.Def]) finished.Add(b.Id);
            }
            for (int p = 0; p < 2; p++)
            {
                inZone[p] = p < s.Map.TownHalls.Length && Defence.EnemyInZone(s, d, p, out _);
                zoneQuietUntil[p] = 0;
            }
            for (int i = 0; i < pool.Length; i++) pool[i].Live = false;
            Sample(s);
        }

        void Sample(MatchState s)
        {
            int row = head * heroes;
            for (int i = 0; i < heroes; i++)
            {
                var u = HeroSystem.HeroUnit(s, s.Heroes[i]);
                alive[row + i] = u != null;
                if (u != null) ring[row + i] = WorldSpace.FromMilli(u.Pos);
            }
            head = (head + 1) % samples;
            if (taken < samples) taken++;
        }

        // The trail: per sample, oldest first, the centre of the side's heroes that were within reach of the place;
        // when none were (a building finished at home), an approach from the side's own hall.
        void FillTrail(CineAlert a, int side)
        {
            var s = runner.Match.State;
            a.TrailCount = 0;
            const float reach = 22f;
            int start = (head - taken + samples) % samples;
            for (int k = 0; k < taken; k++)
            {
                int row = ((start + k) % samples) * heroes;
                Vector3 sum = Vector3.zero;
                int n = 0;
                for (int i = 0; i < heroes; i++)
                {
                    if (!alive[row + i] || s.Heroes[i].Owner != side) continue;
                    var p = ring[row + i];
                    if ((p - a.At).sqrMagnitude > reach * reach * 4f) continue;
                    // Only heroes that end near the place count.
                    int last = ((head - 1 + samples) % samples) * heroes;
                    if (alive[last + i] && (ring[last + i] - a.At).sqrMagnitude > reach * reach) continue;
                    sum += p; n++;
                }
                if (n > 0 && a.TrailCount < CineAlert.TrailCapacity) a.Trail[a.TrailCount++] = sum / n;
            }
            if (a.TrailCount < 2 || (a.Trail[0] - a.At).sqrMagnitude < 9f)
            {
                var hall = HallOf(s, side);
                var dir = hall - a.At; dir.y = 0f;
                if (dir.sqrMagnitude < 1f) dir = Vector3.back;
                a.Trail[0] = a.At + dir.normalized * 16f;
                a.Trail[1] = a.At;
                a.TrailCount = 2;
            }
            else if (a.TrailCount < CineAlert.TrailCapacity) a.Trail[a.TrailCount++] = a.At;
        }

        static Vector3 HallOf(MatchState s, int side)
        {
            if (side < 0 || side >= s.Map.TownHalls.Length) side = 0;
            var h = s.Map.TownHalls[side];
            return new Vector3(h.X + 1.5f, 0f, h.Y + 1.5f);
        }

        void Record(string kind, int side, Vector3 at, string name, string hero)
        {
            var text = CineData.File.Alert(kind);
            if (text == null || runner == null || runner.Match == null) return;
            bool ours = side == runner.HumanPlayer;
            // The oldest record goes when all are in use.
            CineAlert a = null;
            for (int i = 0; i < pool.Length; i++) if (!pool[i].Live) { a = pool[i]; break; }
            if (a == null)
            {
                a = pool[0];
                for (int i = 1; i < pool.Length; i++) if (pool[i].Serial < a.Serial) a = pool[i];
            }
            a.Live = true;
            a.Serial = ++serial;
            a.Kind = kind;
            a.Ours = ours;
            a.At = at;
            a.Tick = runner.Match.State.Tick;
            a.Born = Time.unscaledTime;
            string lane = kind == "tower" ? name ?? "" : "";
            a.Chip = Fill(ours ? text.ownChip : text.enemyChip, name, hero, lane);
            a.Title = Fill(ours ? text.ownTitle : text.enemyTitle, name, hero, lane);
            a.Meaning = Fill(ours ? text.ownMeaning : text.enemyMeaning, name, hero, lane);
            FillTrail(a, side);
            Raised?.Invoke(a);
        }

        static string Fill(string s, string name, string hero, string lane)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("{name}", name ?? "").Replace("{hero}", hero ?? "A hero").Replace("{lane}", lane ?? "").Replace("  ", " ");
        }

        /// <summary>Retires a record (clicked or expired).</summary>
        public void Drop(CineAlert a) { if (a != null) a.Live = false; }

        static Building Find(MatchState s, int id)
        {
            for (int i = 0; i < s.Buildings.Count; i++) if (s.Buildings[i].Id == id) return s.Buildings[i];
            return null;
        }
    }
}
