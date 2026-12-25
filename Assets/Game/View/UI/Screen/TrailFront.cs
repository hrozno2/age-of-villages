using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game: how many of your soldiers are on each trail and how many of them stand at its front, looked up once a
    /// tick. When an army has stood before the same enemy tower for a while and the tower loses no health, it says what holds
    /// the army and the one thing that helps (<see cref="MatchEventKind.Stopped"/>).
    /// </summary>
    public sealed class TrailFront
    {
        const int Army = 10, StopTicks = 450, QuietTicks = 1800, Trails = 3;
        // The fight for a tower that heroes hold is well before the circle it reaches: in a player's match a hundred men died there
        // for two minutes, as fast as new ones came, and with 3 or 6 tiles too few of them counted for anything to be said.
        const long Before = 12 * Geo.Tile;

        static readonly string[] numbers = { "no", "one", "two", "three", "four", "five" };

        /// <summary>Your soldiers on each trail, and those of them before the foremost enemy tower or in a fight.</summary>
        public readonly int[] All = new int[Trails], AtFront = new int[Trails];
        readonly int[] close = new int[Trails], tower = new int[Trails], hp = new int[Trails], since = new int[Trails], quietUntil = new int[Trails];
        readonly long[] range = new long[Trails];
        readonly Building[] next = new Building[Trails];

        public void Reset(int tick) { for (int l = 0; l < Trails; l++) { tower[l] = 0; quietUntil[l] = tick; } }

        public void Look(Match m, int me)
        {
            var s = m.State; var d = m.Defs;
            int lanes = Mathf.Min(Trails, Lanes.Count(s.Map));
            for (int l = 0; l < Trails; l++)
            {
                All[l] = AtFront[l] = close[l] = 0; range[l] = 0;
                next[l] = l < lanes ? Lanes.NextEnemyStructure(s, d, me, l) : null;
            }
            foreach (var u in s.Units)
            {
                if (u.Owner != me || u.IsHero || u.Hp <= 0 || u.Lane < 0 || u.Lane >= Trails) continue;
                All[u.Lane]++;
                bool near = next[u.Lane] != null && Near(s, d, next[u.Lane], u);
                if (near || u.TargetEntityId != 0) AtFront[u.Lane]++;
                if (!near) continue;
                close[u.Lane]++;
                range[u.Lane] = System.Math.Max(range[u.Lane], d.units[u.Def].range);
            }
            for (int l = 0; l < lanes; l++)
            {
                var t = next[l];
                if (t == null || close[l] < Army || t.Id != tower[l] || t.Hp < hp[l]) since[l] = s.Tick;
                if (t != null) { tower[l] = t.Id; hp[l] = t.Hp; }
                if (s.Tick - since[l] < StopTicks || s.Tick < quietUntil[l]) continue;
                quietUntil[l] = s.Tick + QuietTicks;
                Say(s, d, me, l, t);
            }
        }

        static bool Near(MatchState s, GameDefs d, Building b, Unit u)
        {
            long reach = CombatSystem.TowerReach(s, d, b) + Before;
            return Geo.DistSq(u.Pos, MovementSystem.NearestPoint(d, b, u.Pos)) <= reach * reach;
        }

        void Say(MatchState s, GameDefs d, int me, int lane, Building t)
        {
            int heroes = 0;
            foreach (var h in s.Heroes)
            {
                var u = HeroSystem.HeroUnit(s, h);
                if (u != null && Sides.Hostile(s, h.Owner, me) && !FogOfWar.HidesHero(s, h) && Near(s, d, t, u)) heroes++;
            }
            bool far = range[lane] < CombatSystem.TowerReach(s, d, t), mud = WeatherSystem.MoveSpeedPercent(s) < 0;
            // The first help that is true: more soldiers, a building whose soldiers reach the tower, the end of the mud.
            bool more = StreamOrders.SharedLane(s, StreamOrders.SoldierBuildings(s, me)) != lane;
            int beats = !more && far ? Beats(s, d, me, range[lane]) : -1;
            string why = heroes > 0 ? (heroes < numbers.Length ? numbers[heroes] : heroes.ToString()) + (heroes == 1 ? " hero holds it." : " heroes hold it.")
                : far ? "it shoots farther than they do." : mud ? "the mud slows them." : "their soldiers hold it.";
            if (!more && beats < 0 && mud) why += " The mud dries at " + HudArt.Clock(HudArt.Seconds(s.Tick + WeatherSystem.TicksToChange(s))) + ".";
            string where = d.buildings[t.Def].laneTier < 3 ? LaneColours.Name(s.Map, lane) + " tower" : "Town Hall";
            int from = since[lane], now = s.Tick;
            MatchEvents.Current.Post(new MatchEvent
            {
                Kind = MatchEventKind.Stopped, Side = me, HeroDef = -1, Lane = lane, At = WorldSpace.FootprintCenter(t.Origin, 2, 2),
                Text = "Your soldiers are stopped at their " + where + ": " + why, Sub = beats < 0 ? "" : d.buildings[beats].name, AskBuilding = beats,
                Still = () => since[lane] == from && s.Tick - now < 900, // it may wait up to a minute for its turn
            });
        }

        // The open building whose soldiers shoot the farthest, if that is farther than those who stand there.
        static int Beats(MatchState s, GameDefs d, int me, long than)
        {
            int best = -1;
            for (int i = 0; i < d.buildings.Count; i++)
            {
                if (string.IsNullOrEmpty(d.buildings[i].unlocksUnit) || !Stream.MayBuild(s, d, i, me) || Stream.AtCap(s, d, me, i)) continue;
                var u = d.units[DefIndex.Unit(d, d.buildings[i].unlocksUnit)];
                if (u.range <= than || u.damage <= 0) continue;
                than = u.range; best = i;
            }
            return best;
        }
    }
}
