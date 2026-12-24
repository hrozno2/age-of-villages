using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The Railroad Station's train, seen. A few seconds before its soldiers stand on the trail, a length of track runs out
    /// of a bank of haze beside it; an engine with two troop cars comes down it and stops, the soldiers step off, and it backs
    /// away into the haze and the track with it. The rules know no train, only the tick the soldiers come: up to then the
    /// show goes by their countdown (HouseRules.TrainWait), after it by the event. Both sides' trains, each only where it is in
    /// sight. Reads only; every picture is a question of the match's clock, so a pause holds it. Adds itself to the scene's
    /// MatchRunner.
    /// </summary>
    public sealed class StationTrainView : MonoBehaviour
    {
        // The show in seconds, 0 the tick the soldiers stand there.
        const float Opens = -5.4f, Laid = -4.2f, Rolls = -3.9f, Stands = -0.4f, Leaves = 2.4f, Gone = 5.2f, Closes = 6.6f;
        // Tiles along the track, 0 beside the stop: where it starts, the middle of the haze, where the engine halts, the buffer stop.
        const float Start0 = -9f, Haze = -7.8f, Halt = 2.2f, End = 4.7f;
        // How far the middle of the engine and of each car runs behind the engine's.
        static readonly float[] Behind = { 0f, 3.05f, 5.45f };
        // How far beside the middle of the trail the track may lie, the best first: on the left, for a railway's crossing signs stand on the right.
        static readonly float[] Beside = { -3.2f, 3.2f, -2.7f, 2.7f, -2.1f, 2.1f };
        const int Never = -1000000;

        sealed class Train
        {
            public GameObject Root;
            public Transform Track;
            public readonly Transform[] Cars = new Transform[3];
            public int Due = Never; // the tick its soldiers stand there
            public Vec2i Stop;
            public bool Fits; // there is open ground for it
        }

        MatchRunner runner;
        UnitViews units;
        Train[] trains = new Train[0];
        Mesh track, engine;
        readonly Mesh[] cars = new Mesh[Sides.MaxSeats];
        QuadBatch haze;
        Camera cam;
        int seen, firstNew;

        /// <summary>A side's engine while it can be seen, else null.</summary>
        public Transform Engine(int player)
        {
            var t = player >= 0 && player < trains.Length ? trains[player] : null;
            return t != null && t.Cars[0].gameObject.activeInHierarchy ? t.Cars[0] : null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Attach();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { Attach(); }

        static void Attach()
        {
            var runner = FindAnyObjectByType<MatchRunner>();
            if (runner != null && runner.GetComponent<StationTrainView>() == null) runner.gameObject.AddComponent<StationTrainView>();
        }

        void Awake() { runner = GetComponent<MatchRunner>(); units = GetComponent<UnitViews>(); }

        void OnEnable() { runner.MatchStarted += Rebuild; runner.Ticked += Tick; }

        void OnDisable() { runner.MatchStarted -= Rebuild; runner.Ticked -= Tick; }

        void Start() { Rebuild(); }

        void OnDestroy() { Clear(); }

        void Clear()
        {
            foreach (var t in trains) if (t != null) Destroy(t.Root);
            trains = new Train[0];
            if (track != null) Destroy(track);
            if (engine != null) Destroy(engine);
            foreach (var c in cars) if (c != null) Destroy(c);
        }

        // Built with the match, while it loads: nothing is made at the moment the first train comes.
        void Rebuild()
        {
            Clear();
            var m = runner.Match;
            if (m == null || !Stream.On(m.State)) return;
            var art = ViewArt.Require();
            if (haze == null) haze = new QuadBatch("Station train haze", transform, art.Soft);
            track = PlaceholderModels.StationTrack(Start0, End);
            engine = PlaceholderModels.NightEngine();
            trains = new Train[m.State.Players.Length];
            for (int p = 0; p < trains.Length; p++)
            {
                cars[p] = PlaceholderModels.TroopCar(p);
                var t = trains[p] = new Train { Root = new GameObject("Station train " + p) };
                t.Root.transform.SetParent(transform, false);
                t.Root.SetActive(false);
                t.Track = Part("Track", track, t.Root.transform, art.TravelMaterial);
                for (int c = 0; c < t.Cars.Length; c++) t.Cars[c] = Part(c == 0 ? "Engine" : "Troop car", c == 0 ? engine : cars[p], t.Root.transform, art.TravelMaterial);
            }
            seen = m.State.HouseRules.Total;
            firstNew = m.State.NextEntityId;
        }

        static Transform Part(string name, Mesh mesh, Transform parent, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }

        // ---------------- when and where ----------------

        void Tick()
        {
            var m = runner.Match;
            if (trains.Length == 0) return;
            var s = m.State; var d = m.Defs; var rules = s.HouseRules;
            for (int p = 0; p < trains.Length; p++)
            {
                var t = trains[p];
                int wait = rules.TrainWait[p];
                if (wait > 0 && wait * MatchRunner.TickSeconds < -Opens && StationStands(s, d, p))
                {
                    int lane = StreamPlaces.TrainLane(s, d, p);
                    t.Due = s.Tick + wait;
                    Place(t, s, p, lane, StreamPlaces.Stop(s, d, p, lane)); // up to the last moment: it may pick another trail, or a tower fall
                }
                else if (t.Due > s.Tick) t.Due = Never; // its Station fell before it came
            }
            for (seen = Mathf.Max(seen, rules.Dropped); seen < rules.Total; seen++)
            {
                var e = rules.Events[seen - rules.Dropped];
                if (e.Kind != HouseRuleEventKind.TrainIn) continue;
                var t = trains[e.Player];
                t.Due = s.Tick;
                Place(t, s, e.Player, e.Hero, e.At);
                StepOff(s, t, e.Player);
            }
            firstNew = s.NextEntityId;
        }

        internal static bool StationStands(MatchState s, GameDefs d, int player)
        {
            string id = d.houseRules.stream.places.station;
            foreach (var b in s.Buildings) if (b.Owner == player && b.Complete && b.Hp > 0 && d.buildings[b.Def].id == id) return true;
            return false;
        }

        // The track lies beside the trail and along it, on whichever side has the most open ground.
        static void Place(Train t, MatchState s, int player, int lane, Vec2i stop)
        {
            if (t.Stop.X == stop.X && t.Stop.Y == stop.Y) return;
            t.Stop = stop;
            var l = s.Map.Lanes[lane];
            var at = WorldSpace.FromMilli(stop);
            // The straight piece of the trail the stop lies on, seen from the player's town.
            var way = Vector3.forward;
            float least = float.MaxValue;
            for (int i = 0; i + 1 < l.Waypoints.Length; i++)
            {
                Vector3 a = WorldSpace.TileCenter(l.Waypoints[i]), b = WorldSpace.TileCenter(l.Waypoints[i + 1]);
                float detour = (at - a).magnitude + (b - at).magnitude - (b - a).magnitude;
                if (detour >= least) continue;
                least = detour;
                way = (player == l.B && player != l.A ? a - b : b - a).normalized;
            }
            var side = new Vector3(way.z, 0f, -way.x);
            float best = -1f, off = 0f;
            foreach (float o in Beside)
            {
                float open = Open(s, at + side * o, way, side);
                if (open <= best) continue;
                best = open; off = o;
            }
            t.Fits = best >= End - Haze;
            t.Root.transform.SetPositionAndRotation(at + side * off, Quaternion.LookRotation(way));
        }

        // How many tiles of a track here lie on open ground, from its buffer stop back.
        static float Open(MatchState s, Vector3 at, Vector3 way, Vector3 side)
        {
            for (float z = End; z > Start0; z -= 0.5f)
                for (int k = -1; k <= 1; k++)
                {
                    var tile = WorldSpace.ToTile(at + way * z + side * (k * 0.65f));
                    if (!Placement.Walkable(s, tile.X, tile.Y)) return End - z;
                    switch (s.Map.At(tile.X, tile.Y))
                    {
                        case Sim.Terrain.Forest: case Sim.Terrain.Mesa: case Sim.Terrain.Water: case Sim.Terrain.Ruins: case Sim.Terrain.Lava: case Sim.Terrain.GoldVein: return End - z;
                    }
                }
            return End - Start0;
        }

        // The soldiers it brought are the side's newest round the stop: each is drawn stepping off a car to where the rules put it.
        void StepOff(MatchState s, Train t, int player)
        {
            var stop = WorldSpace.FromMilli(t.Stop);
            var rail = t.Root.transform;
            foreach (var u in s.Units)
            {
                if (u.Id < firstNew || u.Owner != player || !units.TryGetAny(u.Id, out var v) || (v.Current - stop).sqrMagnitude > 64f) continue;
                float along = Noise.Hash(u.Id, 1, 8702) * 4.4f - 4.2f; // somewhere along the two cars
                v.ComeFrom(rail.TransformPoint(0f, 0.5f, along), Noise.Hash(u.Id, 2, 8702) * 0.9f);
            }
        }

        // ---------------- the show ----------------

        // Where the engine is on the track: fast out of the haze and easing to a stand, then backing away ever faster.
        static float EngineAt(float t)
        {
            float u = t < Stands ? (Stands - t) / (Stands - Rolls) : (t - Leaves) / (Gone - Leaves);
            u = Mathf.Clamp01(u);
            return Halt - (Halt - Haze) * u * u;
        }

        // 0 to 1 and back to 0: rises from a to b, falls from c to d.
        static float Swell(float t, float a, float b, float c, float d) { return Mathf.SmoothStep(0f, 1f, Mathf.Min((t - a) / (b - a), (d - t) / (d - c))); }

        void LateUpdate()
        {
            if (trains.Length == 0) return;
            if (cam == null) cam = Camera.main;
            haze.Begin();
            for (int p = 0; p < trains.Length; p++) Show(trains[p], p, (runner.Match.State.Tick - trains[p].Due + runner.TickAlpha) * MatchRunner.TickSeconds);
            haze.End();
        }

        void Show(Train train, int owner, float t)
        {
            bool on = t > Opens && t < Closes && train.Fits && !units.Hidden;
            if (train.Root.activeSelf != on) train.Root.SetActive(on);
            if (!on) return;
            // The track runs out over the ground from the haze and sinks back after the train: it turns about its start, so its shown end travels.
            float laid = Swell(t, Opens, Laid, Gone, Closes);
            float dip = Mathf.Atan(PlaceholderModels.StationRail * 1.2f * (1f / Mathf.Max(laid, 0.01f) - 1f) / (End - Start0)) * Mathf.Rad2Deg;
            var turn = Quaternion.Euler(dip, 0f, 0f);
            train.Track.localPosition = new Vector3(0f, 0f, Start0) - turn * new Vector3(0f, 0f, Start0);
            train.Track.localRotation = turn;
            Seen(train.Track, owner, train.Root.transform.position);
            float at = EngineAt(t);
            for (int c = 0; c < train.Cars.Length; c++)
            {
                float z = at - Behind[c];
                train.Cars[c].localPosition = new Vector3(0f, PlaceholderModels.StationRail, z);
                if (z > Haze) Seen(train.Cars[c], owner, train.Cars[c].position);
                else train.Cars[c].gameObject.SetActive(false); // not yet out of the haze, or back in it
            }
            if (cam != null) Smoke(train.Root.transform, owner, t, Start0 + (End - Start0) * laid);
        }

        static void Seen(Transform part, int owner, Vector3 at)
        {
            bool on = !FogOfWar.Hides(owner, at);
            if (part.gameObject.activeSelf != on) part.gameObject.SetActive(on);
        }

        static readonly Color Dust = new Color(0.78f, 0.7f, 0.58f), Steam = new Color(0.93f, 0.92f, 0.9f), Coal = new Color(0.2f, 0.19f, 0.19f);

        void Puff(Vector3 at, float size, Color color, float alpha)
        {
            if (alpha <= 0.01f) return;
            color.a = alpha;
            haze.Billboard(at, cam.transform.right * size, cam.transform.up * size, color);
        }

        // The haze the track starts in, the dust at its running end, the engine's smoke along its way and its steam as it halts and as it sets off.
        void Smoke(Transform rail, int owner, float t, float end)
        {
            if (FogOfWar.Hides(owner, rail.TransformPoint(0f, 0f, Haze))) return;
            float thick = Swell(t, Opens, -4.4f, Gone, Closes);
            for (int i = 0; i < 16; i++)
            {
                float a = Noise.Hash(i, 1, 8703) - 0.5f, b = Noise.Hash(i, 2, 8703) - 0.5f, h = Noise.Hash(i, 3, 8703);
                float sway = Mathf.Sin(t * 0.9f + i * 2.4f) * 0.18f;
                Puff(rail.TransformPoint(b * 2.4f + sway, 0.3f + h * 1.3f, Haze - 0.8f + a * 3.8f), 1.1f + 0.7f * h, Dust, thick * 0.55f);
            }
            bool running = end > Start0 + 0.5f && end < End - 0.1f;
            for (int i = 0; i < 4 && running; i++) Puff(rail.TransformPoint((i - 1.5f) * 0.5f, 0.2f, end - Noise.Hash(i, 4, 8703)), 0.55f, Dust, 0.4f);
            // A puff leaves the stack every so often and rises where it left it, wherever the engine has gone since.
            const float every = 0.17f, life = 1.9f;
            for (float born = Mathf.Ceil((t - life) / every) * every; born <= t; born += every)
            {
                float z = EngineAt(born), age = t - born, h = Noise.Hash(Mathf.RoundToInt(born / every), 5, 8703);
                if (z <= Haze || (born > Stands && born < Leaves && h > 0.35f)) continue; // it only breathes while it stands
                Puff(rail.TransformPoint((h - 0.5f) * 0.3f + age * 0.3f, 2.4f + age * 1.1f, z + 1f), 0.26f + age * 0.42f, Coal, 0.55f * (1f - age / life));
            }
            for (int i = 0; i < 12; i++)
            {
                float age = t - (i < 6 ? Stands - 0.5f : Leaves - 0.2f) - (i % 6) * 0.12f;
                if (age < 0f || age > 1.3f) continue;
                float side = (i & 1) == 0 ? -1f : 1f;
                Puff(rail.TransformPoint(side * (0.7f + age * 0.8f), 0.35f + age * 0.45f, EngineAt(t) + 1.1f - (i % 3) * 0.3f), 0.25f + age * 0.5f, Steam, 0.5f * (1f - age / 1.3f));
            }
        }
    }
}
