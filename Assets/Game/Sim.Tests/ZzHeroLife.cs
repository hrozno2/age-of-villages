using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Throw-away: what the heroes do all match. One row a hero, a raid and a long stand; added up by a script outside.
    public class ZzHeroLife
    {
        static readonly MapLayout[] Maps = { MapLayout.Badlands, MapLayout.Splitwater, MapLayout.LongwinterHollow, MapLayout.BitterFlats, MapLayout.AshfallCaldera };
        static readonly string[] Races = { "human", "elf", "orc", "glacian", "ancient_elf", "hag" };

        static int Env(string name, int fallback) { return int.TryParse(Environment.GetEnvironmentVariable(name), out var n) ? n : fallback; }

        [Test, Explicit("throw-away measure")]
        public void Measure()
        {
            int from = Env("BAL_FROM", 1), seeds = Env("BAL_SEEDS", 1), ticks = Env("BAL_TICKS", 30000);
            var rows = new string[seeds];
            Parallel.For(0, seeds, new ParallelOptions { MaxDegreeOfParallelism = Env("BAL_THREADS", 2) }, i => { rows[i] = new Life(from + i, ticks).Play(); });
            var path = Environment.GetEnvironmentVariable("BAL_OUT");
            foreach (var r in rows) { TestContext.Progress.WriteLine(r.Substring(0, Math.Min(300, r.Length))); if (!string.IsNullOrEmpty(path)) File.AppendAllText(path, r); }
        }

        enum Do { Fight, Walk, Heal, Mana, Recall, Wave, Tower, StandHome, StandAway, StandNear, StandHurt }

        sealed class Hero
        {
            public int[] Ticks = new int[11], Modes = new int[10];
            public int Alive, Dead, Run, Longest, LongestAt, Stands10, Stand10Ticks, Pacing, Turns, Deaths, Alone3, AloneHeroes3, Casts, Empty, Areas, Laid, Expired;
            public int RunAt;
            public string LongestWhy = "", RunWhy = "";
            public Vec2i RunPos;
            public Vec2i Anchor, Old;
            public int MovedAt = -1000, StruckAt = -1000, HurtAt = -1000, OldAt, LastHp, LastCool, LastAbility, LastDealt, LastArea, LastUnit;
            public long Path;
            public Vec2i Last;
            public HeroMode LastMode;
        }

        sealed class Life
        {
            readonly int seed, limit;
            readonly Match m;
            readonly MatchState s;
            readonly GameDefs d;
            readonly BotController[] bots;
            readonly string head;
            readonly Hero[] hero;
            readonly StringBuilder o = new StringBuilder();
            readonly int[] oneTrail = new int[2], fiveUp = new int[2], idleHome = new int[2], idleRun = new int[2], idleLongest = new int[2], idleTimes = new int[2];
            readonly Raid[] raid = new Raid[2];

            sealed class Raid
            {
                public int Start, Last, Foes, FoeHeroes, First = -1, Here, Defend, Hall, HallEnd, Living, Home;
                public bool Hurt;
                public HashSet<int> Fought = new HashSet<int>();
            }

            public Life(int seed, int limit)
            {
                this.seed = seed; this.limit = limit;
                int i = seed - 1;
                var map = Maps[i % 5];
                string r0 = Races[i % 6], r1 = Races[(i / 6 + i) % 6], level = (i + i / 6) % 2 == 0 ? "normal" : "hard";
                d = SoakHarness.Defs();
                m = new Match(new MatchSetup { Map = MapGenerator.Create(map, seed), Seed = seed, TeamSize = 5, Races = new[] { r0, r1 }, HouseRules = "stream", Weather = MapCatalog.Weather(d, map), BotLevel = level }, d);
                s = m.State;
                bots = new[] { new BotController(1, seed) { Level = level }, new BotController(0, seed + 7919) { Level = level } };
                head = seed + " " + map + " " + level;
                hero = s.Heroes.Select(h => new Hero()).ToArray();
                o.Append("MATCH ").Append(head).Append(' ').Append(r0).Append(' ').Append(r1).Append('\n');
            }

            public string Play()
            {
                var buffer = new List<Command>();
                while (s.Winner == Winner.None && s.Tick < limit)
                {
                    if (s.Tick % MatchSession.BotThinkInterval == 0)
                        foreach (var bot in bots) { buffer.Clear(); bot.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                    m.Tick();
                    Look();
                }
                for (int p = 0; p < 2; p++) { EndRaid(p); EndIdle(p); }
                o.Append("END ").Append(head).Append(' ').Append(s.Tick).Append(' ').Append(s.Winner).Append(" checksum ").Append(m.Checksum()).Append('\n');
                for (int p = 0; p < 2; p++) o.Append("SIDE ").Append(head).Append(' ').Append(p).Append(' ').Append(s.Tick).Append(" fiveup ").Append(fiveUp[p]).Append(" onetrail ").Append(oneTrail[p]).Append(" idlehome ").Append(idleHome[p]).Append(" longest ").Append(idleLongest[p]).Append(" times10 ").Append(idleTimes[p]).Append('\n');
                for (int i = 0; i < hero.Length; i++)
                {
                    var h = s.Heroes[i]; var x = hero[i]; var t = TeamSystem.Of(s, h);
                    o.Append("HERO ").Append(head).Append(' ').Append(h.Owner).Append(' ').Append(d.heroes[h.Def].id).Append(' ').Append(t.Roams ? "roams" : "lane").Append(" alive ").Append(x.Alive).Append(" dead ").Append(x.Dead);
                    foreach (Do k in Enum.GetValues(typeof(Do))) o.Append(' ').Append(k).Append(' ').Append(x.Ticks[(int)k]);
                    o.Append(" stands10 ").Append(x.Stands10).Append(" stand10ticks ").Append(x.Stand10Ticks).Append(" longest ").Append(x.Longest).Append(' ').Append(x.LongestAt).Append(' ').Append(x.LongestWhy.Length == 0 ? "-" : x.LongestWhy);
                    o.Append(" pacing ").Append(x.Pacing).Append(" turns ").Append(x.Turns).Append(" deaths ").Append(x.Deaths).Append(" alone3 ").Append(x.Alone3).Append(" aloneheroes3 ").Append(x.AloneHeroes3);
                    o.Append(" casts ").Append(x.Casts).Append(" empty ").Append(x.Empty).Append(" areas ").Append(x.Areas).Append(" laid ").Append(x.Laid).Append(" expired ").Append(x.Expired);
                    o.Append(" kills ").Append(t.Kills).Append(" level ").Append(h.Level).Append(" modes");
                    foreach (int k in x.Modes) o.Append(' ').Append(k);
                    o.Append('\n');
                }
                return o.ToString();
            }

            static long Dist(Vec2i a, Vec2i b) { return (long)Math.Sqrt(Geo.DistSq(a, b)); }

            readonly Dictionary<HeroTrap, int> traps = new Dictionary<HeroTrap, int>();

            void Look()
            {
                var doing = new Do?[hero.Length];
                for (int i = 0; i < hero.Length; i++) doing[i] = LookAt(i);
                Traps();
                for (int p = 0; p < 2; p++) { LookRaid(p); LookFive(p, doing); }
            }

            void Traps()
            {
                foreach (var k in s.HouseRules.Traps) { if (!traps.ContainsKey(k)) hero[k.Hero].Laid++; traps[k] = k.Ticks; }
                foreach (var k in traps.Keys.ToList())
                {
                    if (s.HouseRules.Traps.Contains(k)) continue;
                    if (traps[k] <= 1) hero[k.Hero].Expired++;
                    traps.Remove(k);
                }
            }

            Do? LookAt(int i)
            {
                var h = s.Heroes[i]; var x = hero[i]; var t = TeamSystem.Of(s, h);
                var u = HeroSystem.HeroUnit(s, h);
                if (t.Deaths > x.Deaths)
                {
                    x.Deaths = t.Deaths;
                    int foes = 0, foeHeroes = 0, friends = 0, mates = 0;
                    foreach (var e in s.Units)
                    {
                        if (e.Hp <= 0 || e.Owner < 0 || e.Owner > 1 || Geo.DistSq(e.Pos, x.Last) > 8000L * 8000) continue;
                        if (e.Owner == h.Owner) { if (e.IsHero) mates++; else friends++; }
                        else { foes++; if (e.IsHero) foeHeroes++; }
                    }
                    if (foes >= 3 && friends + mates == 0) x.Alone3++;
                    if (foeHeroes >= 3 && mates == 0) x.AloneHeroes3++;
                }
                if (u == null || u.Hp <= 0) { x.Dead++; End(x, i); x.LastUnit = 0; return null; }
                x.Alive++;
                x.Modes[(int)h.Mode]++;
                if (h.Mode != x.LastMode) { x.Turns++; x.LastMode = h.Mode; }
                if (u.Id != x.LastUnit) { x.LastUnit = u.Id; x.Anchor = x.Old = x.Last = u.Pos; x.MovedAt = s.Tick; x.OldAt = s.Tick; x.Path = 0; x.LastHp = u.Hp; x.LastCool = u.Cooldown; x.LastAbility = t.AbilityCooldown; x.LastDealt = t.Dealt; }
                if (Dist(u.Pos, x.Anchor) > 700) { x.Anchor = u.Pos; x.MovedAt = s.Tick; }
                if (u.Cooldown > x.LastCool) x.StruckAt = s.Tick;
                if (u.Hp < x.LastHp) x.HurtAt = s.Tick;
                if (t.AbilityCooldown > x.LastAbility) { x.Casts++; x.StruckAt = s.Tick; if (t.Dealt == x.LastDealt && d.heroes[h.Def].ability.kind != "Hymn") x.Empty++; }
                if (i < s.HouseRules.AreaWait.Length) { if (s.HouseRules.AreaWait[i] > x.LastArea) { x.Areas++; x.StruckAt = s.Tick; } x.LastArea = s.HouseRules.AreaWait[i]; }
                x.LastHp = u.Hp; x.LastCool = u.Cooldown; x.LastAbility = t.AbilityCooldown; x.LastDealt = t.Dealt;
                x.Path += Dist(u.Pos, x.Last);
                x.Last = u.Pos;
                // Ten seconds of walking that lead nowhere: ten tiles or more walked and within two of where it began.
                if (s.Tick - x.OldAt >= 100)
                {
                    if (x.Path >= 10000 && Dist(u.Pos, x.Old) <= 2000 && s.Tick - x.StruckAt > 100) x.Pacing += 100;
                    x.Old = u.Pos; x.OldAt = s.Tick; x.Path = 0;
                }

                var what = What(h, x, t, u, out string why);
                x.Ticks[(int)what]++;
                if (what == Do.StandHome || what == Do.StandAway || what == Do.Tower)
                {
                    x.Run++;
                    if (x.Run == 1) { x.RunAt = s.Tick; x.RunWhy = why; x.RunPos = u.Pos; }
                    if (x.Run % 20 == 0 && x.Run <= 100) x.RunWhy = why; // what it was when it had lasted ten seconds
                }
                else End(x, i);
                return what;
            }

            void End(Hero x, int i)
            {
                if (x.Run >= 100)
                {
                    x.Stands10++; x.Stand10Ticks += x.Run;
                    var h = s.Heroes[i];
                    o.Append("STAND ").Append(head).Append(' ').Append(h.Owner).Append(' ').Append(d.heroes[h.Def].id).Append(' ').Append(x.RunAt).Append(' ').Append(x.Run).Append(' ').Append(x.RunWhy).Append(" @").Append(x.RunPos.X / 1000).Append(',').Append(x.RunPos.Y / 1000).Append('\n');
                }
                if (x.Run > x.Longest) { x.Longest = x.Run; x.LongestAt = x.RunAt; x.LongestWhy = x.RunWhy; }
                x.Run = 0;
            }

            Do What(HeroState h, Hero x, TeamHero t, Unit u, out string why)
            {
                why = "";
                if (s.Tick - x.StruckAt <= 20 || u.StunTicks > 0) return Do.Fight;
                if (s.Tick - x.MovedAt <= 10) return Do.Walk;
                if (h.Mode == HeroMode.Recall) return Do.Recall;
                bool home = Defence.InZone(s, d, h.Owner, u.Pos), full = u.Hp * 100L >= 90L * u.MaxHp;
                if (h.Mode == HeroMode.Heal) return full ? Do.Mana : Do.Heal;
                bool near = false;
                foreach (var e in s.Units) if (e.Hp > 0 && e.Owner >= 0 && e.Owner != h.Owner && Geo.DistSq(e.Pos, u.Pos) <= 9000L * 9000) { near = true; break; }
                bool here = t.HasWalk && t.WalkTo.X == u.Pos.X && t.WalkTo.Y == u.Pos.Y;
                bool intruder = Defence.EnemyInZone(s, d, h.Owner, out _);
                why = h.Mode + (t.BlockedBy != 0 && h.Mode == HeroMode.Group ? "+tower" : "") + (here ? "+here" : t.HasWalk ? (Dist(t.WalkTo, u.Pos) <= 1600 ? "+arrived" : "+far") : "")
                    + (u.TargetEntityId != 0 ? "+target" : "") + (home ? "+home" : "+out") + (near ? "+near" : "") + (intruder ? "+intruder" : "") + (HeroRoute.OnPlaza(s, d, h.Owner, u.Pos) ? "+plaza" : "") + "+" + HeroNow.Of(s, d, h);
                if (near && !home) return Do.StandNear;
                if (h.Mode == HeroMode.Lane && here) return Do.Wave;
                if (!home && t.BlockedBy != 0 && h.Mode == HeroMode.Group) return Do.Tower;
                if (!full) return Do.StandHurt;
                return home ? Do.StandHome : Do.StandAway;
            }

            // A raid: enemies on the town's land, until none were there for ten seconds.
            void LookRaid(int p)
            {
                int foes = 0, foeHeroes = 0;
                foreach (var e in s.Units) if (e.Hp > 0 && e.Owner == 1 - p && Defence.InZone(s, d, p, e.Pos)) { foes++; if (e.IsHero) foeHeroes++; }
                var r = raid[p];
                if (foes > 0)
                {
                    if (r == null) raid[p] = r = new Raid { Start = s.Tick, Hall = Hall(p), Living = Living(p), Home = AtHome(p) };
                    r.Last = s.Tick;
                    r.Foes = Math.Max(r.Foes, foes); r.FoeHeroes = Math.Max(r.FoeHeroes, foeHeroes);
                }
                if (r == null) return;
                if (s.Tick - r.Last > 100) { EndRaid(p); return; }
                int here = 0, defend = 0;
                for (int i = 0; i < s.Heroes.Length; i++)
                {
                    var h = s.Heroes[i];
                    if (h.Owner != p) continue;
                    var u = HeroSystem.HeroUnit(s, h);
                    if (u == null) continue;
                    if (h.Mode == HeroMode.Defend) defend++;
                    if (!Defence.InZone(s, d, p, u.Pos) || s.Tick - hero[i].StruckAt > 0 || u.TargetEntityId == 0) continue;
                    var foe = s.Units.FirstOrDefault(e => e.Id == u.TargetEntityId);
                    if (foe != null && !Defence.InZone(s, d, p, foe.Pos)) continue;
                    here++; r.Fought.Add(i);
                    if (r.First < 0) r.First = s.Tick - r.Start;
                }
                r.Here = Math.Max(r.Here, here); r.Defend = Math.Max(r.Defend, defend);
                r.HallEnd = Hall(p);
            }

            int Living(int p) { return s.Heroes.Count(h => h.Owner == p && HeroSystem.HeroUnit(s, h) != null); }
            int AtHome(int p) { return s.Heroes.Count(h => h.Owner == p && HeroSystem.HeroUnit(s, h) != null && Defence.InZone(s, d, p, HeroSystem.HeroUnit(s, h).Pos)); }

            // The health of all the town's buildings on its land.
            int Hall(int p) { long hp = 0; foreach (var b in s.Buildings) if (b.Owner == p && b.Complete && b.Hp > 0) hp += b.Hp; return (int)Math.Min(int.MaxValue, hp); }

            void EndRaid(int p)
            {
                var r = raid[p];
                if (r == null) return;
                raid[p] = null;
                o.Append("RAID ").Append(head).Append(' ').Append(p).Append(" at ").Append(r.Start).Append(" long ").Append(r.Last - r.Start + 1).Append(" foes ").Append(r.Foes).Append(" heroes ").Append(r.FoeHeroes)
                    .Append(" first ").Append(r.First).Append(" fought ").Append(r.Fought.Count).Append(" defend ").Append(r.Defend).Append(" living ").Append(r.Living).Append(" home ").Append(r.Home).Append(" lost ").Append(r.Hall - r.HallEnd).Append('\n');
            }

            // All five up and on one trail away from home; and every living hero (four or more) at home doing nothing.
            void LookFive(int p, Do?[] doing)
            {
                int up = 0, idle = 0, trail = -2;
                bool same = true;
                for (int i = 0; i < s.Heroes.Length; i++)
                {
                    var h = s.Heroes[i];
                    if (h.Owner != p || doing[i] == null) continue;
                    var u = HeroSystem.HeroUnit(s, h);
                    up++;
                    bool home = Defence.InZone(s, d, p, u.Pos);
                    if (home && (doing[i] == Do.StandHome || doing[i] == Do.Mana)) idle++;
                    int mine = home ? -1 : Trail(u.Pos);
                    if (mine < 0 || (trail != -2 && trail != mine)) same = false;
                    trail = mine;
                }
                if (up == 5) { fiveUp[p]++; if (same) oneTrail[p]++; }
                if (up >= 4 && idle == up) { idleHome[p]++; if (++idleRun[p] == 50) idleTimes[p]++; idleLongest[p] = Math.Max(idleLongest[p], idleRun[p]); }
                else EndIdle(p);
            }

            void EndIdle(int p)
            {
                if (idleRun[p] >= 50) o.Append("FIVEIDLE ").Append(head).Append(' ').Append(p).Append(' ').Append(s.Tick - idleRun[p]).Append(' ').Append(idleRun[p]).Append('\n');
                idleRun[p] = 0;
            }

            // The trail within six tiles of the point, or -1.
            int Trail(Vec2i at)
            {
                int best = -1;
                double near = 6000;
                for (int l = 0; l < s.Map.Lanes.Length; l++)
                {
                    var w = s.Map.Lanes[l].Waypoints;
                    for (int k = 0; k + 1 < w.Length; k++)
                    {
                        var a = Geo.TileCenter(w[k]); var b = Geo.TileCenter(w[k + 1]);
                        double dx = b.X - a.X, dy = b.Y - a.Y, len = dx * dx + dy * dy;
                        double f = len == 0 ? 0 : Math.Max(0, Math.Min(1, ((at.X - a.X) * dx + (at.Y - a.Y) * dy) / len));
                        double ex = a.X + dx * f - at.X, ey = a.Y + dy * f - at.Y, dist = Math.Sqrt(ex * ex + ey * ey);
                        if (dist < near) { near = dist; best = l; }
                    }
                }
                return best;
            }
        }
    }
}
