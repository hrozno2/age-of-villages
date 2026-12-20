using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    public enum FrontierEventKind : byte
    {
        /// <summary>The freight's whistle; Lane and Player (who threw the switch for it, -1 nobody).</summary>
        FreightWarning,
        FreightRun,
        /// <summary>The freight hit a unit: Player its owner, A its hero index (-1 none), B 1 when it died.</summary>
        FreightHit,
        /// <summary>Player threw the switch; Lane is where the next freight goes.</summary>
        SwitchThrown,
        /// <summary>The Wheel turned: A the event, Player the side that felled the Thunderbird.</summary>
        WheelDrawn,
        WheelEnded,
        /// <summary>Lightning went into a Rod: Player its owner, Lane the lane it charged, A and B the tile.</summary>
        RodStruck,
        /// <summary>A charged wave set out: Player and Lane.</summary>
        ChargedWave,
        BrigadeHired,
        /// <summary>A fighter went off in a Powder Night: Player its owner, A and B the place in milli-tiles.</summary>
        PowderBlast,
        /// <summary>A hero used a well: Player its owner, Lane the hero's index, A the building's id, B its def.</summary>
        WellUsed,
        /// <summary>A hero drank its bottle: Player its owner, Lane the hero's index, A and B the place in milli-tiles.</summary>
        BottleDrunk,
    }

    /// <summary>Something one of the frontier mechanics did, for the log and the view. In the checksum by count only.</summary>
    public struct FrontierEvent
    {
        public int Tick;
        public FrontierEventKind Kind;
        public int Player, Lane, A, B;
    }

    /// <summary>The frontier mechanics' mutable state. Nothing of it is in the checksum until a mechanic is in play.</summary>
    public sealed class FrontierState
    {
        public NightFreightState Freight = new NightFreightState();
        public WheelState Wheel = new WheelState();
        public StormAnswerState Storm = new StormAnswerState();
        public WellState Wells = new WellState();

        /// <summary>Recent events, bounded like TrainState.Events: event number n (from the match start) is Events[n - Dropped] while n >= Dropped.</summary>
        public List<FrontierEvent> Events = new List<FrontierEvent>();
        public int Dropped;
        public const int Keep = 64;
        public int Total => Dropped + Events.Count;

        public void Add(FrontierEvent e)
        {
            Events.Add(e);
            if (Events.Count < 2 * Keep) return;
            Events.RemoveRange(0, Events.Count - Keep);
            Dropped += Keep;
        }

        // The defs' indexes of the four buildings; -2 until looked up.
        [NotSaved] internal int SwitchDef = -2, CroupierDef = -2, RodDef = -2, BrazierDef = -2;
    }

    /// <summary>
    /// Content wave: the one door the shared code uses for the Night Freight (<see cref="NightFreight"/>, Ironhorse Cut
    /// only), the Wheel (<see cref="WheelSystem"/>, the Wheelhouse only) and the storm answers
    /// (<see cref="StormAnswers"/>, only under the weather each answers). A match with none of them plays exactly as
    /// before and adds nothing to the checksum.
    /// </summary>
    public static class FrontierSystem
    {
        /// <summary>Called at the end of CreateState, after the weather and the peoples.</summary>
        internal static void Init(MatchState s, GameDefs d)
        {
            s.Frontier = new FrontierState();
            var r = d.frontier;
            if (r == null) return;
            if (r.freight != null && r.freight.switchHouse != null) AddDef(d, r.freight.switchHouse.building);
            if (r.wheel != null && r.wheel.croupier != null) AddDef(d, r.wheel.croupier.building);
            if (r.storm != null)
            {
                if (r.storm.rod != null) AddDef(d, r.storm.rod.building);
                if (r.storm.brazier != null) AddDef(d, r.storm.brazier.building);
            }
            if (r.wells != null && SupportSystem.HouseOn(s, d)) foreach (var w in r.wells.kinds) AddDef(d, w.building);
            // As PeoplesSystem.Init: the town plan's tally must have the full length from the start.
            if (s.Plan != null && s.Plan.Owned != null && s.Plan.Owned.Length > 0 && s.Plan.Owned.Length != d.buildings.Count) s.Plan.Owned = new int[d.buildings.Count];
            NightFreight.Init(s, d);
            WheelSystem.Init(s, d);
            StormAnswers.Init(s, d);
            WellSystem.Init(s, d);
        }

        static void AddDef(GameDefs d, BuildingDef b)
        {
            if (b != null && !string.IsNullOrEmpty(b.id) && DefIndex.Building(d, b.id) < 0) d.buildings.Add(b);
        }

        internal static int Def(GameDefs d, BuildingDef b) { return b == null ? -1 : DefIndex.Building(d, b.id); }

        public static int SwitchDef(MatchState s, GameDefs d)
        {
            var st = s.Frontier;
            if (st.SwitchDef == -2) st.SwitchDef = d.frontier != null && d.frontier.freight != null && d.frontier.freight.switchHouse != null ? Def(d, d.frontier.freight.switchHouse.building) : -1;
            return st.SwitchDef;
        }

        public static int CroupierDef(MatchState s, GameDefs d)
        {
            var st = s.Frontier;
            if (st.CroupierDef == -2) st.CroupierDef = d.frontier != null && d.frontier.wheel != null && d.frontier.wheel.croupier != null ? Def(d, d.frontier.wheel.croupier.building) : -1;
            return st.CroupierDef;
        }

        public static int RodDef(MatchState s, GameDefs d)
        {
            var st = s.Frontier;
            if (st.RodDef == -2) st.RodDef = d.frontier != null && d.frontier.storm != null && d.frontier.storm.rod != null ? Def(d, d.frontier.storm.rod.building) : -1;
            return st.RodDef;
        }

        public static int BrazierDef(MatchState s, GameDefs d)
        {
            var st = s.Frontier;
            if (st.BrazierDef == -2) st.BrazierDef = d.frontier != null && d.frontier.storm != null && d.frontier.storm.brazier != null ? Def(d, d.frontier.storm.brazier.building) : -1;
            return st.BrazierDef;
        }

        /// <summary>Whether this match's build bar has the building: each of the four only where it does something; every other building always.</summary>
        public static bool Offered(MatchState s, GameDefs d, int def)
        {
            if (def < 0 || d.frontier == null) return true;
            if (def == SwitchDef(s, d)) return s.Frontier.Freight.On;
            if (def == CroupierDef(s, d)) return s.Frontier.Wheel.On;
            if (def == RodDef(s, d)) return StormAnswers.RodUseful(s);
            if (def == BrazierDef(s, d)) return StormAnswers.BrazierUseful(s);
            if (WellSystem.Of(s, d, def) != null) return WellSystem.On(s, d);
            return true;
        }

        /// <summary>Buildings of this def the player has, complete or not (complete only when asked).</summary>
        public static int Count(MatchState s, int player, int def, bool completeOnly)
        {
            int n = 0;
            if (def < 0) return 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Def == def && b.Owner == player && b.Hp > 0 && (b.Complete || !completeOnly)) n++;
            }
            return n;
        }

        internal static PlacementResult CheckPlace(MatchState s, GameDefs d, int player, int def, TilePos origin)
        {
            if (d.frontier == null) return PlacementResult.Ok;
            if (!Offered(s, d, def)) return PlacementResult.UnknownBuilding;
            if (def == SwitchDef(s, d)) return NightFreight.CheckPlace(s, d, player, def, origin);
            if (def == CroupierDef(s, d)) return Count(s, player, def, false) >= d.frontier.wheel.croupier.cap ? PlacementResult.PostCap : PlacementResult.Ok;
            if (def == RodDef(s, d)) return StormAnswers.CheckPlace(s, d, player, def, origin, d.frontier.storm.rod);
            if (def == BrazierDef(s, d)) return StormAnswers.CheckPlace(s, d, player, def, origin, d.frontier.storm.brazier);
            return WellSystem.CheckPlace(s, d, player, def, origin);
        }

        /// <summary>The rod and the brazier may stand outside the town, by a lane tower (see <see cref="StormAnswers.CheckPlace"/>).</summary>
        internal static bool SkipsZone(MatchState s, GameDefs d, int def) { return def >= 0 && d.frontier != null && (def == RodDef(s, d) || def == BrazierDef(s, d) || WellSystem.SkipsZone(s, d, def)); }

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            switch (c)
            {
                case ThrowSwitch t: NightFreight.Throw(s, d, t.Player, t.Lane); return true;
                case StrikeWheelEvent w: WheelSystem.Strike(s, d, w.Player, w.Slot, w.Event); return true;
                case HireBrigade h: StormAnswers.Hire(s, d, h.Player); return true;
                default: return false;
            }
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            if (d.frontier == null) return;
            NightFreight.Step(s, d);
            WheelSystem.Step(s, d);
            StormAnswers.Step(s, d);
            WellSystem.Step(s, d);
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = s.Frontier;
            if (st.Total > 0) { h.Add(977); h.Add(st.Total); }
            NightFreight.Checksum(s, ref h);
            WheelSystem.Checksum(s, ref h);
            StormAnswers.Checksum(s, ref h);
            WellSystem.Checksum(s, ref h);
        }
    }
}
