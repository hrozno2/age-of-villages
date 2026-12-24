using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game: why a side's soldiers start from a spot it has won (<see cref="Stream.WonSpot"/>). A wagon and two
    /// workers drive up and pitch a small camp there, and as long as the side holds the spot a thin stream of people walks
    /// the trail between its Town Hall and the tents: recruits out, workers with sacks and handcarts, some home with
    /// nothing. New soldiers come out of the tents (<see cref="Tent"/>). With an enemy near the road everybody runs for the
    /// town or the tents and nobody sets out until it is quiet; when the spot is lost the camp is packed up. Only a picture:
    /// it reads the match and never changes it, and these people are no units. They walk by the match's ticks and are drawn
    /// by <see cref="UnitViews"/> like everybody else, but only on screen and where the viewer has sight.
    /// </summary>
    public sealed class ForwardCampView : MonoBehaviour
    {
        const float Walk = 0.11f, Run = 0.26f, Drive = 0.5f; // tiles a tick
        const float DriveFrom = 18f;   // how far back on the road the wagon starts
        const float Fear = 6f, RunFrom = 14f; // an enemy this near the road stops the stream; this near a walker makes it run
        const int QuietTicks = 40, LostTicks = 50, RiseTicks = 14, NextRise = 9;
        const int Tents = 3, Pieces = 6, Built = RiseTicks + NextRise * (Pieces - 1);

        sealed class Walker
        {
            public string Figure;
            public float Along, Aside;
            public int Way, Tent;     // +1 to the camp, -1 home
            public bool Crew, Cart, Runs;
            public Vector3 Was, At;
            public UnitView View;
        }

        sealed class Camp
        {
            public int Side, Lane;
            public bool Want, Quiet = true;
            public int LostFor, Up, QuietAt, NextOut, NextHome, Turn;
            public Vector3 Spot;
            public Vector3[] Road; public float[] Far, Wide; public float Length;
            public short[] Near;      // by tile: how far along the road that tile is, plus one; 0 away from it
            public float First, Last; // the nearest and the farthest enemy along the road
            public readonly List<Walker> Walkers = new List<Walker>();
            public GameObject Root;
            public readonly Transform[] Piece = new Transform[Pieces];
            public readonly Vector3[] Place = new Vector3[Pieces];
            public Vector3 Park;
            public float Wagon, WagonWas;
            public WagonView.Rig Rig;
            public Transform Flame;
        }

        MatchRunner runner;
        UnitViews units;
        Camp[] camps = new Camp[0];
        Transform people;
        readonly Dictionary<string, Stack<UnitView>> idle = new Dictionary<string, Stack<UnitView>>();
        readonly Stack<Walker> spare = new Stack<Walker>();
        readonly List<Mesh> made = new List<Mesh>();
        readonly Dictionary<UnitView, Transform[]> carts = new Dictionary<UnitView, Transform[]>();
        Mesh cartMesh;
        Camera cam;
        bool fresh = true;

        /// <summary>People of the stream who exist now and who are drawn now, for tests.</summary>
        public int People { get { int n = 0; foreach (var c in camps) n += c.Walkers.Count; return n; } }
        public int Drawn { get; private set; }
        /// <summary>What the last frame cost here, without drawing the figures (see UnitViews.LastRenderMs).</summary>
        public double LastMs { get; private set; }
        public long LastBytes { get; private set; }
        readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        /// <summary>How many of them at most are drawn at once.</summary>
        public static int Most { get { return FigureStyle.Low ? 16 : 40; } }

        void Awake() { runner = GetComponent<MatchRunner>(); units = GetComponent<UnitViews>(); }
        void OnEnable() { runner.MatchStarted += Clear; runner.Ticked += Tick; }
        void OnDisable() { runner.MatchStarted -= Clear; runner.Ticked -= Tick; }
        void OnDestroy() { foreach (var m in made) if (m != null) Destroy(m); }

        void Clear()
        {
            foreach (var c in camps) if (c.Root != null) Destroy(c.Root);
            if (people != null) Destroy(people.gameObject);
            if (units != null) units.Guests.Clear();
            foreach (var m in made) if (m != null) Destroy(m);
            made.Clear(); idle.Clear(); carts.Clear();
            people = null; cartMesh = null; Drawn = 0;
            camps = new Camp[0];
            fresh = true;
        }

        // A match just begun or loaded: what is won already stands, with its people on the road.
        void Begin(MatchState s, GameDefs d)
        {
            fresh = false;
            int lanes = Lanes.Count(s.Map);
            camps = new Camp[s.Players.Length * lanes * 2]; // two towers a trail
            for (int i = 0; i < camps.Length; i++) camps[i] = new Camp { Side = i / 2 / lanes, Lane = i / 2 % lanes };
            for (int p = 0; p < s.Players.Length; p++)
                foreach (var id in new[] { PlaceholderModels.CampRecruit, PlaceholderModels.CampHauler, PlaceholderModels.CampHand }) PlaceholderModels.MakeUnit(id, p);
            for (int i = 0; i < camps.Length; i += 2) Look(s, d, i);
            foreach (var c in camps)
            {
                if (!c.Want) continue;
                c.Up = Built;
                c.Wagon = c.WagonWas = c.Length + Vector3.Distance(c.Road[c.Road.Length - 1], c.Park);
                c.Walkers.Clear(); // the crew is long done
                float gap = Gap * Walk;
                for (float a = c.Length; a > 0f; a -= gap) Out(c, a);
                for (float a = c.Length - gap * 0.5f; a > 0f; a -= gap) Home(c, a);
            }
        }

        static int Gap { get { return FigureStyle.Low ? 110 : 70; } } // ticks between two groups, each way

        void Tick()
        {
            var m = runner.Match;
            if (m == null || !Stream.On(m.State)) return;
            var s = m.State; var d = m.Defs;
            if (fresh) Begin(s, d);
            for (int i = 0; i < camps.Length; i++)
            {
                if (i % 2 == 0 && (s.Tick + i) % 5 == 0) Look(s, d, i);
                var c = camps[i];
                if (c.Road == null) continue;
                Pitch(c);
                if (c.Up == Built && c.Want && s.Tick >= c.QuietAt)
                {
                    if (s.Tick >= c.NextOut) { Out(c, 0f); c.NextOut = s.Tick + Gap; }
                    if (s.Tick >= c.NextHome) { Home(c, End(c, 0)); c.NextHome = s.Tick + Gap; }
                }
                for (int w = c.Walkers.Count - 1; w >= 0; w--) if (!March(c, c.Walkers[w])) Gone(c, w);
                if (!c.Want && c.Up == 0 && c.Wagon <= 0f && c.Walkers.Count == 0) { c.Road = null; c.Root.SetActive(false); }
            }
        }

        // ---------------- The spot ----------------

        // Both camps of one side's trail: which of its two spots it holds, and whether an enemy is near the road there.
        void Look(MatchState s, GameDefs d, int first)
        {
            int side = camps[first].Side, lane = camps[first].Lane;
            bool won = Stream.WonSpot(s, d, side, lane, out var tile);
            int down = Stream.FallenTowers(s, d, side, lane);
            for (int k = 0; k < 2; k++)
            {
                var c = camps[first + k];
                bool was = c.Want;
                c.Want = won && down == k + 1;
                if (c.Want)
                {
                    c.LostFor = 0;
                    if (c.Road == null) Lay(s, d, c, WorldSpace.FromMilli(Geo.TileCenter(tile)), s.Tick);
                    else if (!was && c.Up == 0) c.NextOut = c.NextHome = s.Tick;
                }
                else if (c.Road != null) c.LostFor = down == k + 1 ? c.LostFor + 5 : LostTicks; // a moment's scuffle does not strike the tents
                if (c.Road == null) continue;
                c.First = float.MaxValue; c.Last = -1f;
                foreach (var u in s.Units)
                {
                    if (u.Hp <= 0 || u.Owner == Camps.Neutral || !Sides.Hostile(s, u.Owner, side)) continue;
                    int x = u.Pos.X / Geo.Tile, y = u.Pos.Y / Geo.Tile;
                    if (!s.Map.InBounds(x, y) || c.Near[y * s.Map.Width + x] == 0) continue;
                    if (FogOfWar.Hides(u.Owner, u.Pos)) continue; // the player's people do not give away whom he cannot see
                    float a = c.Near[y * s.Map.Width + x] - 1;
                    c.First = Mathf.Min(c.First, a); c.Last = Mathf.Max(c.Last, a);
                }
                c.Quiet = c.Last < 0f;
                if (!c.Quiet) c.QuietAt = s.Tick + QuietTicks;
            }
        }

        /// <summary>The tent (or, while they are still being pitched, the wagon) a new soldier at this place comes out of.</summary>
        public bool Tent(Unit u, Vector3 at, out Vector3 door, out Vector3 step)
        {
            door = step = default;
            var m = runner.Match;
            if (fresh || u.Lane < 0 || u.Lane >= Lanes.Count(m.State.Map)) return false;
            int first = (u.Owner * Lanes.Count(m.State.Map) + u.Lane) * 2;
            if (!camps[first].Want && !camps[first + 1].Want) Look(m.State, m.Defs, first); // won in this very tick
            for (int k = 0; k < 2; k++)
            {
                var c = camps[first + k];
                if (c.Road == null || (at - c.Spot).sqrMagnitude > 9f) continue;
                int tent = u.Id % Tents;
                door = Grown(c, tent, 0f) >= 1f ? c.Place[tent] : WagonAt(c, c.Wagon);
                step = door + (c.Spot - door).normalized * (PlaceholderModels.CampTentHalf + 0.25f);
                return true;
            }
            return false;
        }

        // ---------------- The road ----------------

        // From the Town Hall's door the way the side's soldiers go, to a few steps before the spot.
        void Lay(MatchState s, GameDefs d, Camp c, Vector3 spot, int tick)
        {
            c.Spot = WorldGround.On(spot);
            var map = s.Map;
            var pts = new List<Vector3>();
            var hall = map.TownHalls[c.Side];
            int hx = hall.X, hy = hall.Y;
            while (hy > 0 && !Placement.Walkable(s, hx, hy)) hy--;
            var field = LaneRoutes.Field(s, d, c.Side, c.Lane, s.Players[c.Side].TargetId);
            var t = new TilePos(hx, hy);
            pts.Add(new Vector3(hx + 0.5f, 0f, hy + 1.6f)); // inside the door
            var ahead = Vector3.zero;
            bool there = false;
            for (int n = 0; field != null && n < 400; n++)
            {
                var p = WorldSpace.TileCenter(t);
                float far = Flat(p - spot);
                if (far < 3f) { there = true; }
                if (there && far > 3f) { ahead = p - spot; break; }
                if (!there) pts.Add(p);
                var next = field.Next(t);
                if (next.X == t.X && next.Y == t.Y) break;
                t = next;
            }
            if (!there)
            {
                // No way known for the soldiers: the trail as the map draws it.
                pts.RemoveRange(1, pts.Count - 1);
                var w = map.Lanes[c.Lane].Waypoints;
                bool back = c.Side == map.Lanes[c.Lane].B && c.Side != map.Lanes[c.Lane].A;
                for (int i = 0; i + 1 < w.Length && !there; i++)
                {
                    var a = WorldSpace.TileCenter(w[back ? w.Length - 1 - i : i]); var b = WorldSpace.TileCenter(w[back ? w.Length - 2 - i : i + 1]);
                    int parts = Mathf.Max(1, Mathf.RoundToInt(Flat(b - a)));
                    for (int k = 0; k < parts && !there; k++)
                    {
                        var p = Vector3.Lerp(a, b, k / (float)parts);
                        there = Flat(p - spot) < 3f;
                        if (!there) pts.Add(p);
                    }
                }
            }
            int count = pts.Count;
            c.Road = new Vector3[count]; c.Far = new float[count]; c.Wide = new float[count];
            for (int i = 0; i < count; i++) c.Wide[i] = Walls.IsGateAt(s, Mathf.FloorToInt(pts[i].x), Mathf.FloorToInt(pts[i].z)) ? 0.15f : 1f;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 1; i + 1 < count; i++)
                {
                    if (c.Wide[i] == 1f) pts[i] = (pts[i - 1] + pts[i] * 2f + pts[i + 1]) * 0.25f; // no corners, but straight through a gate
                    if (c.Wide[i] == 1f && (c.Wide[i - 1] < 0.5f || c.Wide[i + 1] < 0.5f)) c.Wide[i] = 0.5f;
                }
            for (int i = 0; i < count; i++)
            {
                c.Road[i] = WorldGround.On(pts[i]);
                if (i > 0) c.Far[i] = c.Far[i - 1] + Flat(pts[i] - pts[i - 1]);
            }
            c.Length = c.Far[count - 1];
            c.Near = new short[map.Width * map.Height];
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    float best = Fear * Fear;
                    for (int i = 0; i < count; i++)
                    {
                        float dx = pts[i].x - x - 0.5f, dz = pts[i].z - y - 0.5f, sq = dx * dx + dz * dz;
                        if (sq < best) { best = sq; c.Near[y * map.Width + x] = (short)(c.Far[i] + 1f); }
                    }
                }
            if (ahead == Vector3.zero) ahead = c.Spot - c.Road[count - 1];
            SetUp(s, field, c, ahead);
            c.Up = 0;
            c.Wagon = c.WagonWas = Mathf.Max(0f, c.Length - DriveFrom);
            c.QuietAt = c.NextOut = tick; c.NextHome = tick + Gap / 2;
            for (int i = 0; i < 2; i++)
            {
                var w = Add(c, PlaceholderModels.CampHand, c.Wagon - 0.6f, 1, i == 0 ? 0.95f : -0.95f, i);
                w.Crew = true;
            }
        }

        static float Flat(Vector3 v) { return Mathf.Sqrt(v.x * v.x + v.z * v.z); }

        // Where a walker on this road is: on its side of the trail, at the end over to the tent.
        static Vector3 On(Camp c, float along, float aside, Vector3 end)
        {
            var from = c.Road[c.Road.Length - 1];
            if (along >= c.Length)
            {
                float leg = Mathf.Max(0.1f, Flat(end - from)), t = Mathf.Clamp01((along - c.Length) / leg);
                return WorldGround.On(Vector3.Lerp(from + Right(end - from) * (aside * (1f - t) * 0.4f), end, t));
            }
            int hi = System.Array.BinarySearch(c.Far, Mathf.Max(0f, along));
            if (hi < 0) hi = ~hi;
            hi = Mathf.Clamp(hi, 1, c.Road.Length - 1);
            float k = Mathf.InverseLerp(c.Far[hi - 1], c.Far[hi], along);
            float wide = Mathf.Lerp(c.Wide[hi - 1], c.Wide[hi], k) * Mathf.Clamp01(along * 0.4f) * Mathf.Lerp(0.4f, 1f, (c.Length - along) * 0.4f);
            var way = Vector3.Lerp(c.Road[Mathf.Max(0, hi - 2)] - c.Road[hi - 1], c.Road[hi - 1] - c.Road[hi], 0.5f + k * 0.5f);
            return WorldGround.On(Vector3.Lerp(c.Road[hi - 1], c.Road[hi], k) + Right(-way) * (aside * wide));
        }

        static Vector3 Right(Vector3 way) { way.y = 0f; way = way.normalized; return new Vector3(way.z, 0f, -way.x); }

        static float End(Camp c, int tent) { return c.Length + Flat(c.Place[tent] - c.Road[c.Road.Length - 1]); }

        // ---------------- The people ----------------

        Walker Add(Camp c, string figure, float along, int way, float aside, int tent)
        {
            var w = spare.Count > 0 ? spare.Pop() : new Walker();
            w.Figure = figure; w.Along = along; w.Way = way; w.Aside = aside; w.Tent = tent % Tents;
            w.Crew = w.Cart = w.Runs = false;
            w.Was = w.At = On(c, along, aside, c.Place[w.Tent]);
            c.Walkers.Add(w);
            return w;
        }

        // A few recruits, now and then with a worker, or a handcart with crates.
        void Out(Camp c, float along)
        {
            int n = c.Turn++;
            if (n % 3 == 1) { Add(c, PlaceholderModels.CampHand, along, 1, 0.55f, n).Cart = true; Add(c, PlaceholderModels.CampHauler, along - 1.6f, 1, 0.75f, n); return; }
            Add(c, PlaceholderModels.CampRecruit, along, 1, 0.4f, n);
            Add(c, PlaceholderModels.CampRecruit, along - 0.35f, 1, 0.95f, n);
            if (n % 3 == 2) Add(c, PlaceholderModels.CampHauler, along - 1.2f, 1, 0.6f, n);
        }

        void Home(Camp c, float along)
        {
            int n = c.Turn;
            Add(c, PlaceholderModels.CampHand, along, -1, -0.5f, n + 1);
            if (n % 2 == 0) Add(c, PlaceholderModels.CampHand, along + 0.7f, -1, -0.9f, n + 1);
        }

        // One tick on the road; false when it has gone in at a door.
        bool March(Camp c, Walker w)
        {
            float end = End(c, w.Tent);
            bool working = false;
            w.Runs = false;
            if (w.Crew && c.Want)
            {
                float stop = end - PlaceholderModels.CampTentHalf - 0.5f; // before the tent it pitches
                w.Along = Mathf.Min(w.Along + (w.Along < stop ? Drive : Walk), c.Up < Built ? Mathf.Max(stop, w.Along) : end);
                working = w.Along == stop;
            }
            else
            {
                if (!c.Want) w.Way = -1;
                else if (!c.Quiet) w.Way = w.Along > c.Length - 3f || (w.Along > c.Last && c.Last < c.Length - 7f) ? 1 : -1;
                w.Runs = !c.Quiet && Mathf.Min(Mathf.Abs(w.Along - c.First), Mathf.Abs(w.Along - c.Last)) < RunFrom;
                w.Along += w.Way * (w.Runs ? Run : Walk);
            }
            w.Was = w.At;
            w.At = On(c, w.Along, w.Aside, c.Place[w.Tent]);
            if (w.View != null) { w.View.Working = working; w.View.Step(w.At); }
            return w.Way > 0 ? w.Along < end : w.Along > 0f;
        }

        void Gone(Camp c, int i)
        {
            var w = c.Walkers[i];
            Hide(w);
            spare.Push(w);
            c.Walkers[i] = c.Walkers[c.Walkers.Count - 1];
            c.Walkers.RemoveAt(c.Walkers.Count - 1);
        }

        void Hide(Walker w)
        {
            if (w.View == null) return;
            w.View.gameObject.SetActive(false);
            idle[Key(w, w.View.Owner)].Push(w.View);
            w.View = null;
            Drawn--;
        }

        static readonly string[] keys = new string[4 * Sides.MaxSeats];

        static string Key(Walker w, int owner)
        {
            int k = (w.Cart ? 3 : w.Figure == PlaceholderModels.CampRecruit ? 0 : w.Figure == PlaceholderModels.CampHauler ? 1 : 2) + 4 * owner;
            return keys[k] ?? (keys[k] = w.Figure + (w.Cart ? " cart " : " ") + owner);
        }

        void Show(Walker w, int owner)
        {
            string key = Key(w, owner);
            if (!idle.TryGetValue(key, out var free)) idle[key] = free = new Stack<UnitView>();
            var v = free.Count > 0 ? free.Pop() : Make(w, owner);
            v.gameObject.SetActive(true);
            v.Revive(w.Was);
            v.Step(w.At);
            v.Face(w.At != w.Was ? w.At - w.Was : (float)w.Way * Vector3.right);
            v.Working = false;
            w.View = v;
            Drawn++;
        }

        UnitView Make(Walker w, int owner)
        {
            if (people == null) { people = new GameObject("People on the road").transform; people.SetParent(transform, false); }
            var go = PlaceholderModels.Unit(w.Figure, owner);
            go.name = Key(w, owner);
            go.transform.SetParent(people, false);
            Destroy(go.transform.Find("Marker").gameObject); // the ring on the ground is a soldier's
            var v = go.AddComponent<UnitView>();
            v.Init(-100 - units.Guests.Count, owner, -1, go.GetComponent<ModelParts>(), w.At, 0);
            v.Setup(w.Figure, !FigureStyle.Low);
            units.Guests.Add(v);
            if (!w.Cart) return v;
            var mat = ViewArt.Require().TravelMaterial;
            if (cartMesh == null) made.Add(cartMesh = PlaceholderModels.HandCart());
            WagonView.Part("Handcart", go.transform, cartMesh, mat, Vector3.zero);
            carts[v] = new[] { WagonView.Part("Wheel", go.transform, PlaceholderModels.WagonWheel(true), mat, new Vector3(-0.32f, 0.3f, -0.8f)), WagonView.Part("Wheel", go.transform, PlaceholderModels.WagonWheel(true), mat, new Vector3(0.32f, 0.3f, -0.8f)) };
            return v;
        }

        // ---------------- The camp ----------------

        // Where the tents and goods stand: round the spot, off the trail, on ground nobody has built on.
        void SetUp(MatchState s, FlowField field, Camp c, Vector3 ahead)
        {
            if (c.Root != null) Destroy(c.Root);
            c.Root = new GameObject("Forward camp " + c.Side + " " + c.Lane);
            c.Root.transform.SetParent(transform, false);
            var art = ViewArt.Require();
            var tent = PlaceholderModels.CampTent(c.Side);
            made.Add(tent);
            float back = Mathf.Atan2(-ahead.x, -ahead.z);
            float[] want = { 1.15f, -1.15f, 1.95f, -0.62f, 0.62f, -1.95f }; // round from the way home: tents, fire, goods, rail
            for (int i = 0; i < Pieces; i++)
            {
                float radius = i < Tents ? 3.5f : i == 3 ? 3.2f : 3.6f;
                c.Place[i] = Room(s, field, c, i, back + want[i], radius, ahead);
                var mesh = i < Tents ? tent : PlaceholderModels.CampGoods(c.Side, i - Tents);
                if (i >= Tents) made.Add(mesh);
                var p = c.Piece[i] = WagonView.Part("Camp piece", c.Root.transform, mesh, art.ModelMaterial, c.Place[i]);
                p.localRotation = Quaternion.LookRotation(new Vector3(c.Spot.x - c.Place[i].x, 0f, c.Spot.z - c.Place[i].z));
                p.localScale = Vector3.zero;
            }
            c.Flame = WagonView.Part("Camp fire", c.Piece[3], PlaceholderModels.Spark(new Color(1f, 0.5f, 0.15f)), art.SoftGlow, new Vector3(0f, 0.22f, 0f));
            c.Park = WorldGround.On(c.Road[c.Road.Length - 1] + Right(c.Spot - c.Road[c.Road.Length - 1]) * -2.1f);
            c.Rig = WagonView.Make(c.Root.transform, c.Side);
        }

        // The free place nearest the wanted one: turning a little further round, then a step further out.
        Vector3 Room(MatchState s, FlowField field, Camp c, int piece, float angle, float radius, Vector3 ahead)
        {
            for (float r = radius; r < radius + 2.1f; r += 1f)
                for (int k = 0; k < 14; k++)
                {
                    float a = angle + (k % 2 == 0 ? 1f : -1f) * ((k + 1) / 2) * 0.22f;
                    var p = c.Spot + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * r;
                    if (Free(s, field, c, piece, p, ahead)) return WorldGround.On(p);
                }
            return WorldGround.On(c.Spot + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius);
        }

        static bool Free(MatchState s, FlowField field, Camp c, int piece, Vector3 p, Vector3 ahead)
        {
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                {
                    var t = new TilePos(Mathf.FloorToInt(p.x + x * 0.8f), Mathf.FloorToInt(p.z + z * 0.8f));
                    if (!Placement.Walkable(s, t.X, t.Y) || (field != null && field.Cost(t) == FlowField.Unreachable)) return false;
                }
            for (int i = 0; i < c.Road.Length; i++) if (Flat(c.Road[i] - p) < 2f) return false;
            for (int k = 1; k < 5; k++) if (Flat(c.Spot + ahead.normalized * (k * 1.5f) - p) < 2.2f) return false;
            for (int i = 0; i < piece; i++) if (Flat(c.Place[i] - p) < 1.9f) return false;
            return true;
        }

        // The wagon drives up, then one thing after the other goes up; packed the other way round.
        void Pitch(Camp c)
        {
            float there = c.Length + Flat(c.Park - c.Road[c.Road.Length - 1]);
            c.WagonWas = c.Wagon;
            if (c.Want)
            {
                if (c.Wagon < there) c.Wagon = Mathf.Min(there, c.Wagon + Drive);
                else if (c.Up < Built) c.Up++;
            }
            else if (c.LostFor >= LostTicks)
            {
                if (c.Up > 0) c.Up--;
                else if (c.Wagon > 0f) c.Wagon -= Drive;
            }
        }

        static float Grown(Camp c, int piece, float alpha)
        {
            int step = piece < Tents ? piece * 2 : (piece - Tents) * 2 + 1;
            return Mathf.Clamp01((c.Up + alpha - step * NextRise) / RiseTicks);
        }

        static Vector3 WagonAt(Camp c, float along) { return On(c, along, 0f, c.Park); }

        void LateUpdate()
        {
            var m = runner.Match;
            if (m == null || !Stream.On(m.State)) return;
            if (fresh) Begin(m.State, m.Defs);
            if (cam == null) cam = Camera.main;
            if (people != null && people.gameObject.activeSelf == units.Hidden) people.gameObject.SetActive(!units.Hidden);
            clock.Restart();
            long bytes = System.GC.GetAllocatedBytesForCurrentThread();
            float alpha = runner.TickAlpha;
            foreach (var c in camps)
            {
                if (c.Road == null) continue;
                foreach (var w in c.Walkers)
                {
                    bool show = !FogOfWar.Hides(c.Side, w.At) && OnScreen(w.At);
                    if (show && w.View == null && Drawn < Most) Show(w, c.Side);
                    else if (!show && w.View != null) Hide(w);
                    if (w.View != null && w.Cart) foreach (var wheel in carts[w.View]) wheel.localRotation = Quaternion.Euler(Mathf.Lerp(w.Along - w.Way * Walk, w.Along, alpha) * w.Way / 0.3f * Mathf.Rad2Deg, 0f, 0f);
                }
                DrawCamp(c, alpha);
            }
            LastBytes = System.GC.GetAllocatedBytesForCurrentThread() - bytes;
            LastMs = clock.Elapsed.TotalMilliseconds;
        }

        bool OnScreen(Vector3 at)
        {
            if (cam == null) return true;
            var v = cam.WorldToViewportPoint(at);
            return v.z > 0f && v.x > -0.08f && v.x < 1.08f && v.y > -0.12f && v.y < 1.08f;
        }

        void DrawCamp(Camp c, float alpha)
        {
            bool sees = !FogOfWar.Hides(c.Side, c.Spot);
            bool moving = c.Wagon != c.WagonWas;
            var wagon = c.Rig.Body.parent;
            var at = WagonAt(c, Mathf.Lerp(c.WagonWas, c.Wagon, alpha));
            bool wagonSeen = c.Wagon > 0f && !FogOfWar.Hides(c.Side, at);
            if (wagon.gameObject.activeSelf != wagonSeen) wagon.gameObject.SetActive(wagonSeen);
            var way = WagonAt(c, c.Wagon) - WagonAt(c, c.WagonWas);
            way.y = 0f;
            if (moving && way.sqrMagnitude > 1e-4f) wagon.localRotation = Quaternion.Slerp(wagon.localRotation, Quaternion.LookRotation(way), 1f - Mathf.Exp(-ViewClock.Delta * 9f));
            wagon.localPosition = at;
            WagonView.Animate(c.Rig, wagon, c.Up < Built ? 4 : 1);
            float wind = c.Up < Built && c.Want ? alpha : 0f;
            for (int i = 0; i < Pieces; i++)
            {
                float g = Grown(c, i, wind);
                bool on = sees && g > 0f;
                if (c.Piece[i].gameObject.activeSelf != on) c.Piece[i].gameObject.SetActive(on);
                if (on) c.Piece[i].localScale = new Vector3(Mathf.Lerp(0.6f, 1f, g), g, Mathf.Lerp(0.6f, 1f, g));
            }
            float now = ViewClock.Time;
            c.Flame.localScale = Vector3.one * (1.7f + 0.2f * Mathf.Sin(now * 9f) + 0.12f * Mathf.Sin(now * 23f));
        }
    }
}
