using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The town hires the Bucket Brigade (see <see cref="StormAnswers.CheckHire"/>).</summary>
    public sealed class HireBrigade : Command { }

    public enum BrigadeResult : byte { Ok, Off, Hired, CannotAfford }

    /// <summary>The storm answers' mutable state; each part is in the checksum once it is used.</summary>
    public sealed class StormAnswerState
    {
        /// <summary>Per player and lane (player * lanes + lane): percent more damage for the next wave there.</summary>
        public int[] Charge = new int[0];
        /// <summary>The charge was given to at least one fighter of the wave now setting out.</summary>
        public bool[] Spent = new bool[0];
        /// <summary>Per player: the Bucket Brigade is hired.</summary>
        public bool[] Brigade = new bool[0];
        /// <summary>Where the complete Braziers stand (milli-tiles), as of the end of the last tick; kept in the save so a loaded match reads the same.</summary>
        public List<int> FireX = new List<int>(), FireY = new List<int>();
        /// <summary>Rod strikes so far, for the summary and the checksum.</summary>
        public int RodStrikes;
    }

    /// <summary>
    /// Content wave: what a town can do about the weather. A Lightning Rod takes any strike within its radius (nobody is
    /// hurt) and charges its owner's next wave on the nearest lane. A Brazier melts the cold's slowing for everyone round
    /// it. Embers singe wooden buildings in an ashfall and beside lava until the town hires the Bucket Brigade. Fords
    /// conduct while it thunders (the weather's fordDamagePerSecond).
    /// </summary>
    public static class StormAnswers
    {
        static StormAnswerRules Rules(GameDefs d) { return d.frontier != null ? d.frontier.storm : null; }

        internal static void Init(MatchState s, GameDefs d)
        {
            var st = s.Frontier.Storm;
            int n = s.Players.Length, lanes = s.Map.Lanes.Length;
            if (Rules(d) == null || lanes == 0 || Stream.On(s)) return; // the core game has none (they stay for the campaign's final fight)
            st.Charge = new int[n * lanes];
            st.Spent = new bool[n * lanes];
            st.Brigade = new bool[n];
        }

        // ---- Which answer this match has a use for ----

        public static bool RodUseful(MatchState s) { return !Stream.On(s) && s.Weather != null && s.Map.Lanes.Length > 0 && WeatherSystem.HasLightning(s.Weather); }

        public static bool BrazierUseful(MatchState s) { return !Stream.On(s) && s.Weather != null && s.Map.Lanes.Length > 0 && s.Weather.cold; }

        public static bool BrigadeUseful(MatchState s, GameDefs d)
        {
            var r = Rules(d);
            if (r == null || r.brigade == null || s.Frontier.Storm.Brigade.Length == 0) return false;
            return (s.Weather != null && s.Weather.embers) || (s.Map.Features != null && s.Map.Features.AnyLava);
        }

        internal static PlacementResult CheckPlace(MatchState s, GameDefs d, int player, int def, TilePos origin, StormPostRules r)
        {
            if (FrontierSystem.Count(s, player, def, false) >= r.cap) return PlacementResult.PostCap;
            if (Placement.InZone(s, d, player, origin)) return PlacementResult.Ok;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || b.Hp <= 0 || d.buildings[b.Def].laneTier < 1 || d.buildings[b.Def].laneTier > 2) continue;
                if (Math.Abs(b.Origin.X - origin.X) <= r.towerReach && Math.Abs(b.Origin.Y - origin.Y) <= r.towerReach) return PlacementResult.Ok;
            }
            return PlacementResult.NeedsLaneTower;
        }

        // ---- The Lightning Rod ----

        /// <summary>
        /// Lightning is about to fall at a point: when a complete Rod stands within its radius the nearest one takes it
        /// (the lowest id on a tie). True then, with at moved to the rod; nobody is hurt and the owner's next wave on
        /// its lane nearest the rod is charged.
        /// </summary>
        internal static bool Catch(MatchState s, GameDefs d, ref Vec2i at)
        {
            var r = Rules(d);
            int def = r == null || r.rod == null ? -1 : FrontierSystem.RodDef(s, d);
            if (def < 0) return false;
            Building best = null;
            long bestSq = (long)r.rod.radius * r.rod.radius + 1;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Def != def || !b.Complete || b.Hp <= 0) continue;
                long sq = Geo.DistSq(Geo.TileCenter(b.Origin), at);
                if (sq < bestSq) { bestSq = sq; best = b; }
            }
            if (best == null) return false;
            at = Geo.TileCenter(best.Origin);
            var st = s.Frontier.Storm;
            int lane = WheelSystem.NearestLane(s, at, best.Owner), slot = best.Owner * s.Map.Lanes.Length + lane;
            st.RodStrikes++;
            if (slot < st.Charge.Length) st.Charge[slot] = r.rodWavePercent;
            s.Frontier.Add(new FrontierEvent { Tick = s.Tick, Kind = FrontierEventKind.RodStruck, Player = best.Owner, Lane = lane, A = best.Origin.X, B = best.Origin.Y });
            return true;
        }

        /// <summary>The percent the player's next wave on the lane gains (0 when no rod has been struck for it).</summary>
        public static int WaveCharge(MatchState s, int player, int lane)
        {
            var c = s.Frontier.Storm.Charge;
            int i = player * s.Map.Lanes.Length + lane;
            return player >= 0 && lane >= 0 && i < c.Length ? c[i] : 0;
        }

        /// <summary>A wave fighter sets out: on a charged lane it hits harder for as long as it lives.</summary>
        public static void Spawned(MatchState s, Unit u)
        {
            int p = WaveCharge(s, u.Owner, u.Lane);
            if (p <= 0) return;
            u.PlainDamage = (int)((long)u.PlainDamage * (100 + p) / 100);
            u.Damage = (int)((long)u.Damage * (100 + p) / 100);
            s.Frontier.Storm.Spent[u.Owner * s.Map.Lanes.Length + u.Lane] = true;
        }

        /// <summary>The wave is out: charges it carried are used up.</summary>
        public static void AfterWave(MatchState s, int player)
        {
            var st = s.Frontier.Storm;
            if (st.RodStrikes == 0) return;
            int lanes = s.Map.Lanes.Length;
            for (int l = 0; l < lanes; l++)
            {
                int i = player * lanes + l;
                if (!st.Spent[i]) continue;
                st.Spent[i] = false;
                st.Charge[i] = 0;
                s.Frontier.Add(new FrontierEvent { Tick = s.Tick, Kind = FrontierEventKind.ChargedWave, Player = player, Lane = l });
            }
        }

        // ---- The Brazier ----

        /// <summary>Whether the point lies in a burning Brazier's warmth, either town's.</summary>
        public static bool Warm(MatchState s, GameDefs d, Vec2i p)
        {
            var st = s.Frontier.Storm;
            if (st.FireX.Count == 0) return false;
            long reach = Rules(d).brazier.radius;
            for (int i = 0; i < st.FireX.Count; i++)
            {
                long dx = p.X - st.FireX[i], dy = p.Y - st.FireY[i];
                if (dx * dx + dy * dy <= reach * reach) return true;
            }
            return false;
        }

        // ---- Fords, embers, the brigade ----

        /// <summary>A live ford: while the weather conducts, every fighter and hero standing in one is hurt (a hero is left at 1 health at least). Queued with the tick's damage.</summary>
        internal static void Shock(MatchState s, int[] unitDamage)
        {
            var w = s.Weather;
            var f = s.Map.Features;
            if (w == null || w.fordDamagePerSecond <= 0 || f == null || Stream.On(s) || s.Tick % WeatherSystem.TicksPerSecond != 0 || !WeatherSystem.Active(s)) return;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp <= 0 || u.Owner == Camps.Neutral) continue;
                int tx = u.Pos.X / Geo.Tile, ty = u.Pos.Y / Geo.Tile;
                if (!s.Map.InBounds(tx, ty) || s.Map.At(tx, ty) != Terrain.Ford) continue;
                int damage = w.fordDamagePerSecond;
                if (u.IsHero) damage = Math.Max(0, Math.Min(damage, u.Hp - unitDamage[i] - 1));
                unitDamage[i] += damage;
            }
        }

        public static bool Hired(MatchState s, int player) { var b = s.Frontier.Storm.Brigade; return player >= 0 && player < b.Length && b[player]; }

        public static BrigadeResult CheckHire(MatchState s, GameDefs d, int player)
        {
            if (!BrigadeUseful(s, d) || player < 0 || player >= s.Players.Length) return BrigadeResult.Off;
            if (Hired(s, player)) return BrigadeResult.Hired;
            var r = Rules(d).brigade;
            var p = s.Players[player];
            return p.Wood < r.costWood * 1000L || p.Gold < r.costGold * 1000L ? BrigadeResult.CannotAfford : BrigadeResult.Ok;
        }

        internal static void Hire(MatchState s, GameDefs d, int player)
        {
            if (CheckHire(s, d, player) != BrigadeResult.Ok) return;
            var r = Rules(d).brigade;
            s.Players[player].Wood -= r.costWood * 1000;
            s.Players[player].Gold -= r.costGold * 1000;
            s.Frontier.Storm.Brigade[player] = true;
            s.Frontier.Add(new FrontierEvent { Tick = s.Tick, Kind = FrontierEventKind.BrigadeHired, Player = player, Lane = -1 });
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            var r = Rules(d);
            if (r == null) return;
            var st = s.Frontier.Storm;
            if (BrazierUseful(s))
            {
                int def = FrontierSystem.BrazierDef(s, d);
                st.FireX.Clear(); st.FireY.Clear();
                for (int i = 0; i < s.Buildings.Count && def >= 0; i++)
                {
                    var b = s.Buildings[i];
                    if (b.Def != def || !b.Complete || b.Hp <= 0) continue;
                    var at = Geo.TileCenter(b.Origin);
                    st.FireX.Add(at.X); st.FireY.Add(at.Y);
                }
            }
            if (r.emberDamage > 0 && s.Tick % r.emberEveryTicks == 0 && st.Brigade.Length > 0) Embers(s, d, r);
        }

        static void Embers(MatchState s, GameDefs d, StormAnswerRules r)
        {
            bool ash = s.Weather != null && s.Weather.embers && WeatherSystem.Active(s);
            bool lava = r.lavaReach > 0 && s.Map.Features != null && s.Map.Features.AnyLava;
            if (!ash && !lava) return;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Hp <= 0 || !b.Complete || Hired(s, b.Owner) || !Burns(s, d, r, b.Def)) continue;
                if (!ash && !NearLava(s, d.buildings[b.Def], b.Origin, r.lavaReach)) continue;
                int floor = Math.Max(1, (int)((long)TownTech.MaxHp(s, d, b) * r.emberFloorPercent / 100));
                if (b.Hp > floor) b.Hp = Math.Max(floor, b.Hp - r.emberDamage);
            }
        }

        /// <summary>Whether embers harm this kind of building.</summary>
        static bool Burns(MatchState s, GameDefs d, StormAnswerRules r, int def)
        {
            var b = d.buildings[def];
            return b.laneTier == 0 && b.id != Placement.TownHallId && !Walls.IsPieceDef(s, def) && (r.fireproof == null || !r.fireproof.Contains(b.id));
        }

        static bool NearLava(MatchState s, BuildingDef def, TilePos o, int reach)
        {
            for (int y = o.Y - reach; y < o.Y + def.height + reach; y++)
                for (int x = o.X - reach; x < o.X + def.width + reach; x++)
                    if (s.Map.InBounds(x, y) && s.Map.At(x, y) == Terrain.Lava) return true;
            return false;
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = s.Frontier.Storm;
            if (st.RodStrikes > 0) { h.Add(st.RodStrikes); for (int i = 0; i < st.Charge.Length; i++) h.Add(st.Charge[i]); }
            for (int i = 0; i < st.Brigade.Length; i++) if (st.Brigade[i]) h.Add(7001 + i);
            if (st.FireX.Count > 0) h.Add(st.FireX.Count);
        }
    }
}
