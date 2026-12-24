using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// What a campaign battle asks for. Hall: break the enemy hall (the ordinary match). Towers: bring down Count of the
    /// enemy's lane towers. Hold: still stand at the limit. Rounds: win Count rounds of the map objective. Stock: carry
    /// in Count of a resource. Heroes: fell enemy heroes Count times. Points: hold the capture points for Count ticks,
    /// added up over the points. Beast: bring down the great camp beast Count times. Relics: have Count relics at home in
    /// the Monastery at once. (Rounds is the old game's; no battle asks for it any more.)
    /// </summary>
    public enum MissionGoal : byte { Hall, Towers, Hold, Rounds, Stock, Heroes, Points, Beast, Relics }

    /// <summary>Why a mission ended the match; None when the hall fell (or a side resigned) as in any match.</summary>
    public enum MissionEnd : byte { None, GoalMet, RivalFirst, TimeUp }

    /// <summary>Troops that join a side at its hall at set times, beyond what its town trains.</summary>
    public sealed class MissionTroops
    {
        /// <summary>The player they join, the tick they first come and the ticks between later groups (0: once).</summary>
        public int Player, At, Every;
        /// <summary>A unit id of defs.json, how many per lane, and their strength beside the ordinary unit's.</summary>
        public string Unit = "deputy";
        public int Count = 1, Percent = 100;
        /// <summary>The lane they march down; -1 for every lane (Count in each).</summary>
        public int Lane = -1;

        public bool Due(int tick) { return tick == At || (Every > 0 && tick > At && (tick - At) % Every == 0); }
    }

    /// <summary>
    /// The goal and the twist of one battle, as the match knows them: ids and numbers only, the words live in
    /// campaign-text.json. It travels as one line of text (<see cref="ToString"/>, <see cref="Parse"/>) in the match's
    /// setup and its save, so a saved battle keeps its goal even when the campaign's data changes later.
    /// </summary>
    public sealed class BattleMission
    {
        public MissionGoal Goal = MissionGoal.Hall;
        /// <summary>The player the goal belongs to; the other wins when it fails.</summary>
        public int Side;
        public int Count = 1;
        /// <summary>The tick the battle ends at the latest; 0: the match's own sundown.</summary>
        public int Limit;
        /// <summary>Whether the other side can win by reaching the same goal first.</summary>
        public bool Race;
        public Resource Stock = Resource.Wood;
        /// <summary>Per player: the percent of their hit points the lane towers start with; 0 or 100 untouched.</summary>
        public int[] TowerPercent = new int[2];
        public readonly List<MissionTroops> Troops = new List<MissionTroops>();

        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.Append("goal:").Append(Goal.ToString().ToLowerInvariant()).Append(";side:").Append(Num(Side)).Append(";count:").Append(Num(Count))
                .Append(";limit:").Append(Num(Limit));
            if (Race) sb.Append(";race:1");
            if (Goal == MissionGoal.Stock) sb.Append(";stock:").Append(Stock.ToString().ToLowerInvariant());
            for (int p = 0; p < 2; p++)
                if (TowerPercent[p] > 0 && TowerPercent[p] != 100) sb.Append(";towers").Append(p == 0 ? '0' : '1').Append(':').Append(Num(TowerPercent[p]));
            foreach (var t in Troops)
                sb.Append(";troops:").Append(Num(t.Player)).Append(',').Append(Num(t.At)).Append(',').Append(Num(t.Every)).Append(',').Append(t.Unit)
                    .Append(',').Append(Num(t.Count)).Append(',').Append(Num(t.Percent)).Append(',').Append(Num(t.Lane));
            return sb.ToString();
        }

        /// <summary>Reads <see cref="ToString"/>'s text; null for none. Throws FormatException when it is not a mission.</summary>
        public static BattleMission Parse(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var m = new BattleMission();
            foreach (var part in text.Split(';'))
            {
                int colon = part.IndexOf(':');
                if (colon < 0) throw new FormatException("battle mission: " + part);
                string key = part.Substring(0, colon), v = part.Substring(colon + 1);
                switch (key)
                {
                    case "goal": m.Goal = GoalOf(v); break;
                    case "side": m.Side = Int(v); break;
                    case "count": m.Count = Int(v); break;
                    case "limit": m.Limit = Int(v); break;
                    case "race": m.Race = v == "1"; break;
                    case "stock": m.Stock = StockOf(v); break;
                    case "towers0": m.TowerPercent[0] = Int(v); break;
                    case "towers1": m.TowerPercent[1] = Int(v); break;
                    case "troops":
                    {
                        var f = v.Split(',');
                        if (f.Length < 7) throw new FormatException("battle mission troops: " + v);
                        m.Troops.Add(new MissionTroops { Player = Int(f[0]), At = Int(f[1]), Every = Int(f[2]), Unit = f[3], Count = Int(f[4]), Percent = Int(f[5]), Lane = Int(f[6]) });
                        break;
                    }
                    default: break; // a key from a later version
                }
            }
            if (m.Side < 0 || m.Side > 1 || m.Count < 0 || m.Limit < 0) throw new FormatException("battle mission: " + text);
            foreach (var t in m.Troops) if (t.Player < 0 || t.Player > 1 || t.At < 1 || t.Every < 0) throw new FormatException("battle mission: " + text);
            if (m.Goal == MissionGoal.Hold && m.Limit == 0) throw new FormatException("battle mission: hold without a limit");
            return m;
        }

        public static MissionGoal GoalOf(string id)
        {
            for (int i = 0; i <= (int)MissionGoal.Relics; i++)
                if (((MissionGoal)i).ToString().ToLowerInvariant() == id) return (MissionGoal)i;
            throw new FormatException("battle mission: unknown goal " + id);
        }

        public static Resource StockOf(string id)
        {
            if (id == "food") return Resource.Food;
            if (id == "wood") return Resource.Wood;
            if (id == "gold") return Resource.Gold;
            throw new FormatException("battle mission: unknown stock " + id);
        }

        static int Int(string s) { return int.Parse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture); }
        static string Num(int v) { return v.ToString(CultureInfo.InvariantCulture); }
    }

    /// <summary>A campaign battle's goal as it stands; untouched in every other match.</summary>
    public sealed class BattleMissionState
    {
        /// <summary>The mission, or null for an ordinary match. Rebuilt from the save's mission line.</summary>
        [NotSaved] public BattleMission Spec;
        /// <summary>Per player: ticks of held capture points, and how often the other side has lost a hero.</summary>
        public int[] PointTicks = new int[2], HeroesFelled = new int[2];
        /// <summary>Per player: the lane towers it started with.</summary>
        public int[] StartTowers = new int[2];
        public MissionEnd End;
        /// <summary>The last troops that came (index into the spec's list, -1 none yet) and when, for the view's notice.</summary>
        public int LastTroops = -1, LastTroopsTick = -1;
    }

    /// <summary>
    /// Plays a battle's mission: towers already battered at the start, troops that arrive on time, and the goal, checked
    /// once a tick after the ordinary victory rules. A hall that falls still ends the battle whatever the goal is.
    /// Nothing here runs, and nothing enters the checksum, unless the setup names a mission.
    /// </summary>
    public static class BattleMissions
    {
        internal static void Init(MatchState s, GameDefs d, MatchSetup setup)
        {
            var m = BattleMission.Parse(setup.Mission);
            if (m == null) return;
            var st = s.Mission;
            st.Spec = m;
            foreach (var b in s.Buildings)
            {
                if (b.Owner < 0 || b.Owner > 1 || !Tower(d, b)) continue;
                st.StartTowers[b.Owner]++;
                int percent = m.TowerPercent[b.Owner];
                if (percent > 0 && percent < 100) b.Hp = Math.Max(1, (int)((long)b.Hp * percent / 100));
            }
        }

        // The outer and inner lane towers; the hall counts as a third tier in defs.json and is not one of them.
        static bool Tower(GameDefs d, Building b) { int tier = d.buildings[b.Def].laneTier; return tier == 1 || tier == 2; }

        public static bool On(MatchState s) { return s.Mission != null && s.Mission.Spec != null; }

        /// <summary>How far the player is with the mission's goal (0 for Hall and Hold).</summary>
        public static int Progress(MatchState s, GameDefs d, int player)
        {
            var m = s.Mission.Spec;
            if (m == null) return 0;
            switch (m.Goal)
            {
                case MissionGoal.Towers:
                {
                    int rival = Sides.Rival(s, player), standing = 0;
                    foreach (var b in s.Buildings) if (b.Owner == rival && b.Hp > 0 && Tower(d, b)) standing++;
                    return Math.Max(0, s.Mission.StartTowers[rival] - standing);
                }
                case MissionGoal.Rounds: return s.Objective.Wins != null && player < s.Objective.Wins.Length ? s.Objective.Wins[player] : 0;
                case MissionGoal.Stock:
                {
                    int i = player * 3 + (int)m.Stock - 1;
                    return s.Gather != null && i < s.Gather.Delivered.Length ? s.Gather.Delivered[i] / 1000 : 0;
                }
                case MissionGoal.Heroes: return s.Mission.HeroesFelled[player];
                case MissionGoal.Points: return s.Mission.PointTicks[player];
                case MissionGoal.Beast: return s.Lane != null && s.Lane.BossKills != null ? s.Lane.BossKills[player] : 0;
                case MissionGoal.Relics:
                {
                    int home = 0;
                    foreach (var r in s.HouseRules.Relics) if (r.Home != 0 && r.Owner == player) home++;
                    return home;
                }
                default: return 0;
            }
        }

        /// <summary>Ticks until the mission's limit; -1 without one.</summary>
        public static int TicksLeft(MatchState s)
        {
            var m = s.Mission.Spec;
            return m == null || m.Limit <= 0 ? -1 : Math.Max(0, m.Limit - s.Tick);
        }

        internal static void HeroDied(MatchState s, HeroState h)
        {
            if (!On(s) || h == null || h.Owner < 0 || h.Owner > 1) return;
            int by = Sides.Rival(s, h.Owner);
            if (by < s.Mission.HeroesFelled.Length) s.Mission.HeroesFelled[by]++;
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            if (!On(s)) return;
            var st = s.Mission;
            var m = st.Spec;
            int now = s.Tick + 1;
            if (s.Winner != Winner.None) return;
            if (m.Goal == MissionGoal.Rounds && !s.Objective.On) return; // no objectives loaded: the hall and sundown decide
            for (int i = 0; i < m.Troops.Count; i++)
                if (m.Troops[i].Due(now) && Arrive(s, d, m.Troops[i]) > 0) { st.LastTroops = i; st.LastTroopsTick = now; }
            if (m.Goal == MissionGoal.Points)
                foreach (var p in s.Points) if (p.Owner == 0 || p.Owner == 1) st.PointTicks[p.Owner]++;

            int side = m.Side, other = Sides.Rival(s, side);
            bool counted = m.Goal != MissionGoal.Hall && m.Goal != MissionGoal.Hold;
            int mine = counted ? Progress(s, d, side) : 0, theirs = counted && m.Race ? Progress(s, d, other) : 0;
            if (counted && mine >= m.Count && mine >= theirs) End(s, side, MissionEnd.GoalMet);
            else if (counted && m.Race && theirs >= m.Count) End(s, other, MissionEnd.RivalFirst);
            else if (m.Limit > 0 && now >= m.Limit)
            {
                if (m.Goal == MissionGoal.Hold) End(s, side, MissionEnd.GoalMet);
                else End(s, m.Race && mine > theirs ? side : other, MissionEnd.TimeUp);
            }
        }

        static void End(MatchState s, int winner, MissionEnd how)
        {
            s.Winner = winner == 0 ? Winner.Player0 : Winner.Player1;
            s.Mission.End = how;
        }

        static int Arrive(MatchState s, GameDefs d, MissionTroops t)
        {
            var origin = s.Map.TownHalls[t.Player];
            if (!Match.NearestRingTile(s, origin, d.buildings[DefIndex.Building(d, Placement.TownHallId)], false, out var tile)) return 0;
            int made = 0, lanes = Lanes.Count(s.Map);
            for (int lane = 0; lane < lanes; lane++)
                if (t.Lane < 0 || t.Lane == lane || (t.Lane >= lanes && lane == 0))
                    made += Spawn(s, d, t.Player, lane, Geo.TileCenter(tile), t.Unit, t.Count, t.Percent, t.Percent);
            return made;
        }

        static readonly int[] OffX = { 0, 700, -700, 0, 0, 700, -700, 700, -700 };
        static readonly int[] OffY = { 0, 0, 0, 700, -700, 700, -700, -700, 700 };

        /// <summary>Puts count units of the unit def on the field for the side, in the lane, round the spot; returns how many.</summary>
        internal static int Spawn(MatchState s, GameDefs d, int side, int lane, Vec2i at, string unit, int count, int hpPercent, int damagePercent)
        {
            int def = DefIndex.Unit(d, unit);
            if (def < 0 || d.units == null) return 0;
            var ud = d.units[def];
            int hp = Math.Max(1, (int)((long)ud.hp * (hpPercent > 0 ? hpPercent : 100) / 100));
            int damage = Math.Max(1, (int)((long)ud.damage * (damagePercent > 0 ? damagePercent : 100) / 100));
            for (int k = 0; k < count; k++)
            {
                var pos = new Vec2i(at.X + OffX[k % OffX.Length], at.Y + OffY[k % OffY.Length]);
                if (pos.X < 0 || pos.Y < 0 || !Placement.Walkable(s, pos.X / Geo.Tile, pos.Y / Geo.Tile)) pos = at;
                s.Units.Add(new Unit
                {
                    Id = s.NextEntityId++,
                    Owner = side,
                    Def = def,
                    Slot = -1,
                    Lane = lane,
                    Pos = pos,
                    Hp = hp,
                    MaxHp = hp,
                    Damage = damage,
                    CooldownTicks = Math.Max(1, ud.cooldownTicks),
                    PlainMaxHp = hp,
                    PlainDamage = damage,
                });
            }
            return Math.Max(0, count);
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            if (!On(s)) return;
            var st = s.Mission;
            foreach (char c in st.Spec.ToString()) h.Add(c);
            for (int p = 0; p < 2; p++) { h.Add(st.PointTicks[p]); h.Add(st.HeroesFelled[p]); h.Add(st.StartTowers[p]); }
            h.Add((int)st.End); h.Add(st.LastTroops); h.Add(st.LastTroopsTick);
        }
    }
}
