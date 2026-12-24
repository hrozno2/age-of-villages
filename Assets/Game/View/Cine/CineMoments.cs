using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View.Cine
{
    /// <summary>One big moment the player can click to see: who made it (Side; Ours when that is the viewer), what it
    /// was, where, the hero it is about (the one who fell, or who did it) and the trail of the heroes who made it
    /// over the seconds before. Pooled: records are reused, never made per frame.</summary>
    public sealed class CineAlert
    {
        public const int TrailCapacity = 64;
        public bool Live;
        public int Serial;
        public string Kind;
        public bool Ours;
        /// <summary>The side that made the moment (0 or 1; -1 for neither: High noon).</summary>
        public int Side;
        public string Chip, Title, Meaning;
        /// <summary>The hero the card shows (its def, -1 for none, and its name): the one who did it when known,
        /// else the one it happened to.</summary>
        public int HeroDef = -1;
        public string Hero;
        /// <summary>The side of the hero the card shows.</summary>
        public int HeroSide;
        /// <summary>The unit it happened to (the hero that fell, the Thunderbird), 0 for a place.</summary>
        public int SubjectUnit;
        /// <summary>The unit that did it, when the rules say which hero (a hero's killer), else 0.</summary>
        public int ActorUnit;
        /// <summary>The replay clip kept for this moment (<see cref="CineReplay.Keep"/>): its index and serial; 0 none.</summary>
        public int Clip = -1, ClipSerial;
        public Vector3 At;
        public int Tick;
        public float Born;
        public readonly Vector3[] Trail = new Vector3[TrailCapacity];
        public int TrailCount;
    }

    /// <summary>
    /// Watches the match for the big advances of either side (a hero killed: first blood, a streak, or any kill after
    /// a quiet spell; the Thunderbird taken; High noon declared; a lane tower taken, a key building finished, a hero's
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
        readonly bool[] inZone = new bool[Sides.MaxSeats];
        readonly int[] zoneQuietUntil = new int[Sides.MaxSeats];
        // Hero kills: who was alive last tick, the unit and place each hero was last seen at, and each side's run.
        bool[] heroUp = new bool[0];
        int[] heroUnit = new int[0];
        Vector3[] heroAt = new Vector3[0];
        readonly int[] lastKillTick = new int[2], run = new int[2], bossKills = new int[Sides.MaxSeats];
        int killQuietUntil, kills;
        bool noon;
        static readonly string[] RunNames = { "", "", "Double kill", "Triple kill", "Rampage" };

        /// <summary>The unit a hero was last seen as (its living unit, or the one it had when it fell); 0 if never.</summary>
        public int HeroUnitSeen(int hero) { return hero >= 0 && hero < heroUnit.Length ? heroUnit[hero] : 0; }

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
            Record("objective", side, at, name, null, null);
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
            var a = Record("signature", side, at, signatureName, MatchEvents.HeroName(m.Defs, heroDef), null);
            if (a != null) { a.HeroDef = heroDef; a.HeroSide = side; }
        }

        /// <summary>Map events round: the kind of a map event's Watch card.</summary>
        public const string MapEventKind = "mapevent";

        /// <summary>
        /// Map events round: a map event is warning (MapEventView calls this when it does not take the camera itself):
        /// a Watch card with the event's own words. Nobody's news, so it reads as the viewer's own.
        /// </summary>
        public CineAlert MapEvent(Vector3 at, string chip, string kicker, string title, string line)
        {
            if (runner == null || runner.Match == null) return null;
            CineAlert a = null;
            for (int i = 0; i < pool.Length; i++) if (!pool[i].Live) { a = pool[i]; break; }
            if (a == null)
            {
                a = pool[0];
                for (int i = 1; i < pool.Length; i++) if (pool[i].Serial < a.Serial) a = pool[i];
            }
            a.Live = true;
            a.Serial = ++serial;
            a.Kind = MapEventKind;
            a.Ours = true;
            a.Side = -1;
            a.HeroDef = -1; a.Hero = kicker; a.HeroSide = -1;
            a.SubjectUnit = a.ActorUnit = 0;
            a.Clip = -1; a.ClipSerial = 0;
            a.At = at;
            a.Tick = runner.Match.State.Tick;
            a.Born = Time.unscaledTime;
            a.Chip = chip ?? ""; a.Title = title ?? ""; a.Meaning = line ?? "";
            a.TrailCount = 0;
            Raised?.Invoke(a);
            return a;
        }

        public void Tick()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            var s = m.State;
            if (bound != m || s.Heroes.Length != heroes) { Bind(m); return; }
            var set = CineData.File.settings;
            if (s.Tick % Mathf.Max(1, set.trailSampleTicks) == 0) Sample(s);
            var d = m.Defs;
            Heroes(s, d, set);
            if (s.Tick % 5 != 0) return;
            // The Thunderbird taken; High noon declared.
            if (s.Lane != null)
            {
                for (int side = 0; side < bossKills.Length && s.Lane.BossKills != null && side < s.Lane.BossKills.Length; side++)
                {
                    if (s.Lane.BossKills[side] > bossKills[side])
                    {
                        int camp = MatchEvents.BossCamp(s, d);
                        var at = camp >= 0 ? WorldSpace.TileCenter(s.Lane.Camps[camp].Pos) : new Vector3(s.Map.Width * 0.5f, 0f, s.Map.Height * 0.5f);
                        Record("boss", side, at, MatchEvents.LastBoss, null, null);
                    }
                    bossKills[side] = s.Lane.BossKills[side];
                }
                bool now = LaneSystem.HighNoonSteps(s, d) > 0;
                if (now && !noon) Record("noon", -1, new Vector3(s.Map.Width * 0.5f, 0f, s.Map.Height * 0.5f), null, null, null);
                noon = now;
            }
            // Lane towers taken.
            for (int i = 0; i < towers.Count; i++)
            {
                var t = towers[i];
                if (!t.Standing) continue;
                var b = Find(s, t.Id);
                if (b != null && b.Hp > 0) continue;
                t.Standing = false;
                towers[i] = t;
                if (SeatSystem.IsOut(s, t.Owner)) continue; // gone with its town
                Record("tower", 1 - HudArt.Team(t.Owner), t.At, HeroNames.Lane(s.Map, t.Lane, false), null, HeroNames.Lane(s.Map, t.Lane, false));
            }
            // Key buildings finished.
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Def < 0 || b.Def >= keyDef.Length || !keyDef[b.Def] || !b.Complete || b.Hp <= 0) continue;
                var def = d.buildings[b.Def];
                if (finished.Contains(b.Id) || !FogOfWar.SeesBuilding(b, def)) continue; // fog of war: told when it is seen
                finished.Add(b.Id);
                Record("building", b.Owner, WorldSpace.FootprintCenter(b.Origin, def.width, def.height), def.name, null, null);
            }
            // A town broken into: the first enemy in its build zone after a quiet spell.
            if (s.Tick % 10 == 0)
                for (int p = 0; p < inZone.Length && p < s.Map.TownHalls.Length; p++)
                {
                    bool now = Defence.EnemyInZone(s, d, p, out var at);
                    if (now && !inZone[p] && s.Tick >= zoneQuietUntil[p])
                    {
                        Record("breakin", 1 - HudArt.Team(p), WorldSpace.FromMilli(at), null, null, null);
                        zoneQuietUntil[p] = s.Tick + Mathf.RoundToInt(set.breakInCooldownSeconds * 10f);
                    }
                    inZone[p] = now;
                }
        }

        // Every tick: a hero that was up and is not any more has fallen. First blood and a run of kills (two or more
        // by one side inside the streak window) are always offered; any other kill only after a quiet spell, so a
        // long fight does not rain cards.
        void Heroes(MatchState s, GameDefs d, CineSettingsData set)
        {
            for (int i = 0; i < heroes && i < s.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                var u = HeroSystem.HeroUnit(s, h);
                if (u != null) { heroUnit[i] = u.Id; heroAt[i] = WorldSpace.FromMilli(u.Pos); heroUp[i] = true; continue; }
                if (!heroUp[i]) continue;
                heroUp[i] = false;
                if (SeatSystem.IsOut(s, h.Owner)) continue; // its town fell; nobody killed it
                int by = 1 - HudArt.Team(h.Owner);
                if (by < 0 || by > 1) continue;
                var team = TeamSystem.Of(s, h);
                int killer = team != null ? team.LastKiller : -1;
                if (killer < 0 || killer >= s.Heroes.Length || HudArt.Team(s.Heroes[killer].Owner) != by) killer = -1;
                int window = Mathf.RoundToInt(set.streakWindowSeconds * 10f);
                run[by] = kills > 0 && s.Tick - lastKillTick[by] <= window ? run[by] + 1 : 1;
                lastKillTick[by] = s.Tick;
                bool first = kills == 0;
                kills++;
                string kind = run[by] >= 2 ? "streak" : first ? "firstblood" : "herokill";
                if (kind == "herokill" && s.Tick < killQuietUntil) continue;
                killQuietUntil = s.Tick + Mathf.RoundToInt(set.killCooldownSeconds * 10f);
                string victim = MatchEvents.HeroName(d, h.Def);
                string who = killer >= 0 ? MatchEvents.HeroName(d, s.Heroes[killer].Def) : by == runner.HumanPlayer ? "Your side" : "Their side";
                var a = Record(kind, by, heroAt[i], HudArt.ShortName(victim), killer >= 0 ? HudArt.ShortName(who) : who, RunNames[Mathf.Min(run[by], RunNames.Length - 1)]);
                if (a == null) continue;
                a.SubjectUnit = heroUnit[i];
                a.ActorUnit = killer >= 0 ? heroUnit[killer] : 0;
                // The card shows the hero who did it; the one who fell when nobody is credited.
                a.HeroDef = killer >= 0 ? s.Heroes[killer].Def : h.Def;
                a.HeroSide = killer >= 0 ? by : h.Owner;
                a.Hero = killer >= 0 ? who : victim;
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
            for (int p = 0; p < inZone.Length; p++)
            {
                inZone[p] = p < s.Map.TownHalls.Length && Defence.EnemyInZone(s, d, p, out _);
                zoneQuietUntil[p] = 0;
            }
            for (int i = 0; i < pool.Length; i++) pool[i].Live = false;
            heroUp = new bool[heroes]; heroUnit = new int[heroes]; heroAt = new Vector3[heroes];
            kills = 0;
            for (int i = 0; i < heroes; i++)
            {
                var u = HeroSystem.HeroUnit(s, s.Heroes[i]);
                heroUp[i] = u != null;
                if (u != null) { heroUnit[i] = u.Id; heroAt[i] = WorldSpace.FromMilli(u.Pos); }
                // A loaded match: first blood is long gone.
                kills += KillCredit.Deaths(s, s.Heroes[i]);
            }
            for (int p = 0; p < 2; p++)
            {
                lastKillTick[p] = -100000; run[p] = 0;
            }
            for (int p = 0; p < bossKills.Length; p++)
            {
                bossKills[p] = s.Lane != null && s.Lane.BossKills != null && p < s.Lane.BossKills.Length ? s.Lane.BossKills[p] : 0;
            }
            killQuietUntil = 0;
            noon = LaneSystem.HighNoonSteps(s, d) > 0;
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

        CineAlert Record(string kind, int side, Vector3 at, string name, string hero, string extra)
        {
            var text = CineData.File.Alert(kind);
            if (text == null || runner == null || runner.Match == null) return null;
            // The core game offers only these: a tower, a great monster and the high noon stand-off (the hall's fall is on the end screen).
            if (Stream.On(runner.Match.State) && kind != "tower" && kind != "boss" && kind != "noon") return null;
            // High noon is nobody's: it reads as the viewer's own news.
            bool ours = HudArt.Friend(side, runner.HumanPlayer) || side < 0;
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
            a.Side = side;
            a.HeroDef = -1; a.Hero = hero; a.HeroSide = side;
            a.SubjectUnit = a.ActorUnit = 0;
            a.Clip = -1; a.ClipSerial = 0;
            a.At = at;
            a.Tick = runner.Match.State.Tick;
            a.Born = Time.unscaledTime;
            string lane = extra ?? "";
            a.Chip = Fill(ours ? text.ownChip : text.enemyChip, name, hero, lane);
            a.Title = Fill(ours ? text.ownTitle : text.enemyTitle, name, hero, lane);
            a.Meaning = Fill(ours ? text.ownMeaning : text.enemyMeaning, name, hero, lane);
            FillTrail(a, side < 0 ? runner.HumanPlayer : side);
            Raised?.Invoke(a);
            return a;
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
