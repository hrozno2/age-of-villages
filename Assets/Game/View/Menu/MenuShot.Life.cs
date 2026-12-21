using UnityEngine;

namespace AgeOfVillages.View
{
    // What moves in the title's town: a train that drives through and comes again, people on their errands with the
    // match's own walk (UnitView), a rider now and then, horses, hanging signs, lamps, dust in gusts, tumbleweeds,
    // buzzards round the buttes. Everything is made with the shot; a frame only moves transforms, and allocates nothing.
    public sealed partial class MenuShot
    {
        // The shot's own clock: 0 when it opens, so the first look is always the composed one.
        float life;

        // ---------------- The train ----------------

        const float TrainScale = 1.45f, TrainSpeed = 2.5f, TrainPause = 22f;
        const float DriverRadius = 0.36f, SmallRadius = 0.2f, CarGap = 2.75f;

        // Half of what the picture shows of the line, however wide the window, and a little over for the camera's drift.
        float LineReach { get { return 38f * Mathf.Tan(22f * Mathf.Deg2Rad) * (cam != null ? cam.aspect : 1.78f) + 4f; } }

        Transform train;
        readonly System.Collections.Generic.List<Transform> cars = new System.Collections.Generic.List<Transform>();
        readonly System.Collections.Generic.List<Transform> drivers = new System.Collections.Generic.List<Transform>();
        readonly System.Collections.Generic.List<Transform> rollers = new System.Collections.Generic.List<Transform>();
        readonly Transform[] sideRods = new Transform[2], mainRods = new Transform[2];
        ParticleSystem steam;
        float trainAt, trainRests, chuffed;

        void MakeTrain(ViewArt art)
        {
            cars.Clear(); drivers.Clear(); rollers.Clear();
            var rail = new GameObject("Railway line").transform;
            rail.SetParent(stage.transform, false);
            rail.SetPositionAndRotation(new Vector3(0f, 0.6f, 21.5f), Quaternion.Euler(0f, 5.7f, 0f));
            train = new GameObject("Train").transform;
            train.SetParent(rail, false);
            train.localScale = Vector3.one * TrainScale;

            var big = WheelSet(DriverRadius, 10); var small = WheelSet(SmallRadius, 6);
            var k = new MeshKit();
            Engine(k);
            var engine = Vehicle(art, k, "Engine", 0f);
            Axle(art, engine, big, -1.0f, DriverRadius, drivers); Axle(art, engine, big, -0.12f, DriverRadius, drivers);
            Axle(art, engine, small, 0.85f, SmallRadius, rollers); Axle(art, engine, small, 1.35f, SmallRadius, rollers);
            k.Clear();
            k.Beam(new Vector3(-0.44f, 0f, 0f), new Vector3(0.44f, 0f, 0f), 0.06f, Swatch.Brass);
            var side = k.ToMesh("Side rod"); owned.Add(side);
            k.Clear();
            k.Beam(Vector3.zero, new Vector3(1.05f, 0f, 0f), 0.05f, Swatch.Iron);
            var main = k.ToMesh("Main rod"); owned.Add(main);
            for (int i = 0; i < 2; i++) { sideRods[i] = Moving(art, engine, side, "Side rod"); mainRods[i] = Moving(art, engine, main, "Main rod"); }

            k.Clear();
            Tender(k);
            var tender = Vehicle(art, k, "Tender", -2.65f);
            Axle(art, tender, small, -0.5f, SmallRadius, rollers); Axle(art, tender, small, 0.5f, SmallRadius, rollers);
            for (int i = 0; i < 4; i++)
            {
                k.Clear();
                Car(k, Vector3.zero, i);
                var car = Vehicle(art, k, "Goods wagon", -5.0f - i * CarGap);
                for (int w = 0; w < 4; w++) Axle(art, car, small, (w < 2 ? -0.78f : 0.78f) + (w % 2 == 0 ? -0.22f : 0.22f), SmallRadius, rollers);
            }

            trainAt = EngineX; trainRests = 0f; chuffed = 0f;
            steam = null;
            if (!Low)
            {
                steam = Smoke(art);
                // Steam already trailing when the picture opens: puffs as the last seconds would have left them.
                for (int i = 1; i < 25; i++) Puff(i * 0.32f);
            }
            MoveTrain(0f);
        }

        Transform Vehicle(ViewArt art, MeshKit k, string name, float x)
        {
            var mesh = k.ToMesh(name);
            owned.Add(mesh);
            var t = Moving(art, train, mesh, name);
            t.localPosition = new Vector3(x, 0f, 0f);
            cars.Add(t);
            return t;
        }

        Transform Moving(ViewArt art, Transform parent, Mesh mesh, string name)
        {
            var t = MeshObject(name, mesh, art.TravelMaterial, true).transform;
            t.SetParent(parent, false);
            return t;
        }

        void Axle(ViewArt art, Transform on, Mesh wheels, float x, float radius, System.Collections.Generic.List<Transform> list)
        {
            var t = Moving(art, on, wheels, "Wheels");
            t.localPosition = new Vector3(x, radius + 0.04f, 0f);
            list.Add(t);
        }

        // Two spoked wheels on their axle, turning about z.
        Mesh WheelSet(float r, int spokes)
        {
            var k = new MeshKit();
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * 0.45f;
                const int rim = 20;
                for (int i = 0; i < rim; i++)
                {
                    float a = i * Mathf.PI * 2f / rim, b = (i + 1) * Mathf.PI * 2f / rim, m = r * 0.92f;
                    k.Beam(new Vector3(Mathf.Cos(a) * m, Mathf.Sin(a) * m, z), new Vector3(Mathf.Cos(b) * m, Mathf.Sin(b) * m, z), r * 0.17f, Swatch.Iron);
                }
                for (int i = 0; i < spokes; i++)
                {
                    float a = i * Mathf.PI * 2f / spokes;
                    k.Beam(new Vector3(0f, 0f, z), new Vector3(Mathf.Cos(a) * r * 0.9f, Mathf.Sin(a) * r * 0.9f, z), r * 0.11f, Swatch.TeamRed);
                }
                k.Push(Matrix4x4.TRS(new Vector3(0f, 0f, z), Quaternion.Euler(90f, 0f, 0f), Vector3.one));
                k.Cylinder(new Vector3(0f, -0.05f, 0f), r * 0.24f, r * 0.24f, 0.1f, 10, Swatch.Brass, Swatch.Brass);
                k.Pop();
            }
            k.Beam(new Vector3(0f, 0f, -0.45f), new Vector3(0f, 0f, 0.45f), 0.06f, Swatch.Iron);
            var mesh = k.ToMesh("Wheels");
            owned.Add(mesh);
            return mesh;
        }

        void MoveTrain(float dt)
        {
            if (train == null) return;
            if (trainRests > 0f)
            {
                trainRests -= dt;
                if (trainRests > 0f) return;
                trainAt = -LineReach - 4f; // the cowcatcher still outside
                train.gameObject.SetActive(true);
            }
            trainAt += TrainSpeed * dt;
            if (trainAt > LineReach + 22f) // the last wagon gone
            {
                trainRests = TrainPause;
                train.gameObject.SetActive(false);
                return;
            }
            train.localPosition = new Vector3(trainAt, 0f, 0f);
            float rolled = trainAt / TrainScale;
            // Each vehicle rocks a little on its own springs and dips over the rail joints.
            for (int i = 0; i < cars.Count; i++)
            {
                float s = i == 0 ? 0.4f : 1f, x = rolled + cars[i].localPosition.x;
                var p = cars[i].localPosition;
                p.y = 0.012f * s * Mathf.Abs(Mathf.Sin(x * 1.25f));
                cars[i].localPosition = p;
                cars[i].localRotation = Quaternion.Euler(s * (0.8f * Mathf.Sin(life * 2.3f + i * 1.7f) + 0.3f * Mathf.Sin(life * 5.1f + i)), 0f, s * 0.22f * Mathf.Sin(life * 3.1f + i * 2.4f));
            }
            var turn = Quaternion.Euler(0f, 0f, -rolled / DriverRadius * Mathf.Rad2Deg);
            for (int i = 0; i < drivers.Count; i++) drivers[i].localRotation = turn;
            turn = Quaternion.Euler(0f, 0f, -rolled / SmallRadius * Mathf.Rad2Deg);
            for (int i = 0; i < rollers.Count; i++) rollers[i].localRotation = turn;
            for (int i = 0; i < 2; i++)
            {
                // The two sides are a quarter turn apart, as on a real engine.
                float a = -rolled / DriverRadius + i * Mathf.PI * 0.5f, z = i == 0 ? -0.53f : 0.53f;
                var pin = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * (DriverRadius * 0.55f);
                sideRods[i].localPosition = new Vector3(-0.56f, DriverRadius + 0.04f, z) + pin;
                mainRods[i].localPosition = new Vector3(-0.12f, DriverRadius + 0.04f, z * 1.08f) + pin;
                mainRods[i].localRotation = Quaternion.Euler(0f, 0f, Mathf.Asin(Mathf.Clamp((0.12f - pin.y) / 1.05f, -1f, 1f)) * Mathf.Rad2Deg);
            }
            // Four beats a turn, each a thick puff.
            if (steam == null) return;
            chuffed += TrainSpeed * dt / TrainScale / (Mathf.PI * DriverRadius * 0.5f);
            while (chuffed >= 1f) { chuffed -= 1f; Puff(0f); }
        }

        // One puff from the stack, or one that left it some seconds ago.
        void Puff(float ago)
        {
            var stack = train.parent.TransformPoint(new Vector3(trainAt - TrainSpeed * ago + 1.48f * TrainScale, 2.16f * TrainScale, 0f));
            for (int i = 0; i < 6; i++)
            {
                var puff = new ParticleSystem.EmitParams
                {
                    position = stack + new Vector3(-0.7f * ago + (Random.value - 0.5f) * (0.9f + ago * 0.35f), ago * 0.95f + Random.value * 0.45f, ago * 0.2f + (Random.value - 0.5f) * (0.2f + ago * 0.3f)),
                    velocity = new Vector3(0f, 0.35f + 0.5f * Random.value, 0f),
                    startSize = (1.0f + 0.8f * Random.value) * (1f + ago * 0.12f),
                    startLifetime = Mathf.Max(1.2f, 7f + Random.value * 2f - ago * 0.7f),
                    rotation = Random.value * 360f,
                    applyShapeToPosition = false,
                };
                steam.Emit(puff, 1);
            }
        }

        ParticleSystem Smoke(ViewArt art)
        {
            var go = new GameObject("Engine smoke");
            go.transform.SetParent(stage.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.startColor = new Color(0.96f, 0.91f, 0.9f, 0.42f);
            main.maxParticles = 340;
            var em = ps.emission; em.enabled = false;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.9f, -0.5f); vel.y = new ParticleSystem.MinMaxCurve(0.3f, 0.6f); vel.z = new ParticleSystem.MinMaxCurve(0.1f, 0.35f);
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.75f, 1f, 4.6f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.9f, 0.85f, 0.84f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.05f), new GradientAlphaKey(0.72f, 0.45f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = art.Soft;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        // ---------------- People ----------------

        // Somebody on an errand: along a line of corners and back, resting at each end. One corner only: they stand there.
        sealed class Walker
        {
            public UnitView View;
            public Vector2[] Line;
            public float Speed, Rest, Length, At, Wait;
            public int Way = 1;
            public bool Hides;
        }

        readonly System.Collections.Generic.List<Walker> people = new System.Collections.Generic.List<Walker>();
        const float Beat = 0.15f; // figures step several times a second and are drawn between the steps, as in a match
        float beat;

        static readonly Vector2[] UpTheStreet = { new Vector2(2.6f, -5.4f), new Vector2(3.0f, -1.6f), new Vector2(2.9f, 1.2f), new Vector2(3.7f, 4.2f), new Vector2(6.6f, 6.0f), new Vector2(9.6f, 7.2f), new Vector2(15f, 8.2f), new Vector2(20f, 11.4f) };
        static readonly Vector2[] BankToHall = { new Vector2(0.4f, 1.6f), new Vector2(1.7f, 2.4f), new Vector2(3.7f, 4.0f), new Vector2(4.4f, 7.0f) };
        static readonly Vector2[] DoctorToMarket = { new Vector2(7.7f, 8.2f), new Vector2(6.4f, 6.4f), new Vector2(6.4f, 4.6f), new Vector2(7.5f, 3.4f) };
        static readonly Vector2[] SaloonDown = { new Vector2(2.0f, 5.1f), new Vector2(2.4f, 3.0f), new Vector2(1.9f, 0.2f), new Vector2(2.0f, -2.6f) };
        static readonly Vector2[] EastEnd = { new Vector2(17.4f, 9.0f), new Vector2(12.6f, 7.8f), new Vector2(11.4f, 6.0f) };
        static readonly Vector2[] Ride = { new Vector2(3.0f, -11.5f), new Vector2(3.3f, -3f), new Vector2(3.0f, 0.8f), new Vector2(4.0f, 4.0f), new Vector2(6.9f, 6.0f), new Vector2(10f, 7.2f), new Vector2(15f, 8.4f), new Vector2(21.5f, 12f), new Vector2(29f, 26f), new Vector2(40f, 60f), new Vector2(47f, 82f) };

        void MakePeople()
        {
            beat = 0f;
            Walks(PlaceholderModels.BuilderId, BankToHall, 0.62f, 5f, 0.4f);
            Walks("gunslinger", UpTheStreet, 0.7f, 6f, 0.12f);
            Walks(PlaceholderModels.BuilderId, DoctorToMarket, 0.55f, 8f, 0.2f);
            if (Low) return;
            Walks("deputy", SaloonDown, 0.66f, 7f, 0.55f);
            Walks(PlaceholderModels.BuilderId, EastEnd, 0.6f, 9f, 0.7f);
            Stands(PlaceholderModels.BuilderId, 0, new Vector3(11.7f, 0f, 9.1f), 200f).Working = true; // at the woodpile
            Stands("deputy", 0, new Vector3(-0.2f, 0f, 2.9f), 110f);
            var rider = Walks("rider", Ride, 2.3f, 16f, 0f);
            rider.Wait = 9f; rider.Hides = true;
            rider.View.gameObject.SetActive(false);
        }

        Walker Walks(string id, Vector2[] line, float speed, float rest, float start)
        {
            float length = 0f;
            for (int i = 0; i + 1 < line.Length; i++) length += (line[i + 1] - line[i]).magnitude;
            var w = new Walker { Line = line, Speed = speed, Rest = rest, Length = length, At = start * length };
            var at = On(line, w.At);
            var ahead = On(line, Mathf.Min(length, w.At + 0.3f)) - at;
            w.View = Stands(id, 0, at, Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg);
            people[people.Count - 1] = w;
            return w;
        }

        UnitView Stands(string id, int owner, Vector3 at, float yaw)
        {
            GameObject go;
            go = PlaceholderModels.Unit(id, owner);
            go.transform.SetParent(stage.transform, false);
            // No team marker under a figure in a picture: it reads as a selection. Nor a glowing badge over one.
            var marker = go.transform.Find("Marker");
            if (marker != null) marker.gameObject.SetActive(false);
            var parts = go.GetComponent<ModelParts>();
            if (parts.Glow != null) parts.Glow.SetActive(false);
            var view = go.AddComponent<UnitView>();
            var back = Quaternion.Euler(0f, yaw, 0f) * Vector3.back * 0.2f;
            view.Init(-5000 - people.Count * 7, owner, -1, parts, at + back, 0);
            view.Setup(id, !Low);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                if (r.name == "Glow") r.enabled = false;
            // A step into place turns the figure the way it is to look.
            view.Step(at);
            for (int i = 0; i < 12; i++) view.Render(1f, 0.1f);
            view.Step(at);
            for (int i = 0; i < 12; i++) view.Render(1f, 0.1f);
            people.Add(new Walker { View = view });
            return view;
        }

        static Vector3 On(Vector2[] line, float along)
        {
            for (int i = 0; i + 1 < line.Length; i++)
            {
                float d = (line[i + 1] - line[i]).magnitude;
                if (along <= d || i + 2 == line.Length)
                {
                    var p = Vector2.Lerp(line[i], line[i + 1], along / d);
                    return new Vector3(p.x, 0f, p.y);
                }
                along -= d;
            }
            return Vector3.zero;
        }

        void MovePeople(float dt)
        {
            beat += dt;
            int steps = 0;
            while (beat >= Beat && steps++ < 4)
            {
                beat -= Beat;
                for (int i = 0; i < people.Count; i++)
                {
                    var w = people[i];
                    if (w.View == null) continue;
                    if (w.Line == null) { w.View.Step(w.View.Current); continue; }
                    if (w.Wait > 0f)
                    {
                        w.Wait -= Beat;
                        if (w.Wait <= 0f && w.Hides) w.View.gameObject.SetActive(true);
                    }
                    else
                    {
                        w.At += w.Way * w.Speed * Beat;
                        if (w.At >= w.Length || w.At <= 0f)
                        {
                            w.At = Mathf.Clamp(w.At, 0f, w.Length);
                            w.Way = -w.Way;
                            w.Wait = w.Rest;
                            if (w.Hides) w.View.gameObject.SetActive(false);
                        }
                    }
                    w.View.Step(On(w.Line, w.At));
                }
            }
            if (beat > Beat) beat = 0f;
            for (int i = 0; i < people.Count; i++)
                if (people[i].View != null && people[i].View.gameObject.activeSelf) people[i].View.Render(beat / Beat, dt);
        }

        // ---------------- Horses, signs, lamps, weeds, birds, dust ----------------

        readonly System.Collections.Generic.List<BuildingLife> houses = new System.Collections.Generic.List<BuildingLife>();
        readonly System.Collections.Generic.List<UnityEngine.Light> lampLights = new System.Collections.Generic.List<UnityEngine.Light>();
        readonly Transform[] weeds = new Transform[2], birds = new Transform[6], wingsL = new Transform[6], wingsR = new Transform[6];
        ParticleSystem gusts;
        static readonly Vector2[] WeedStreet = { new Vector2(27f, 21f), new Vector2(20f, 11.6f), new Vector2(14f, 7.6f), new Vector2(8.2f, 5.4f), new Vector2(4.2f, 0.6f), new Vector2(2.6f, -9f) };
        static readonly Vector2[] WeedPlain = { new Vector2(48f, 31f), new Vector2(12f, 27f), new Vector2(-30f, 34f) };

        void MakeAir(ViewArt art)
        {
            var k = new MeshKit();
            k.Blob(Vector3.zero, Vector3.one * 0.32f, 9, 6, Swatch.Tuft, 0.3f, 3);
            k.Blob(new Vector3(0.05f, 0.02f, -0.04f), Vector3.one * 0.26f, 7, 5, Swatch.Bark, 0.35f, 5);
            k.Blob(new Vector3(-0.04f, -0.03f, 0.05f), Vector3.one * 0.24f, 7, 5, Swatch.Hay, 0.35f, 7);
            var weed = k.ToMesh("Tumbleweed"); owned.Add(weed);
            for (int i = 0; i < weeds.Length; i++) weeds[i] = Moving(art, stage.transform, weed, "Tumbleweed");
            if (Low) return;
            k.Clear();
            k.Blob(Vector3.zero, new Vector3(0.075f, 0.06f, 0.2f), 6, 3, Swatch.FeltBlack);
            k.Quad(new Vector3(-0.03f, 0f, -0.14f), new Vector3(0.03f, 0f, -0.14f), new Vector3(0.09f, 0.01f, -0.34f), new Vector3(-0.09f, 0.01f, -0.34f), Swatch.FeltBlack, 0f, 1f, true); // a fanned tail
            var body = k.ToMesh("Buzzard"); owned.Add(body);
            k.Clear();
            // Raised to the wrist, then swept back to three finger feathers: the shallow V a buzzard soars on, not a plane's straight wing.
            k.Quad(new Vector3(0f, 0f, -0.12f), new Vector3(0f, 0f, 0.1f), new Vector3(0.4f, 0.13f, 0.17f), new Vector3(0.42f, 0.12f, -0.13f), Swatch.FeltBlack, 0f, 1f, true);
            k.Quad(new Vector3(0.42f, 0.12f, -0.13f), new Vector3(0.4f, 0.13f, 0.17f), new Vector3(0.74f, 0.1f, 0.05f), new Vector3(0.72f, 0.1f, -0.16f), Swatch.FeltBlack, 0f, 1f, true);
            for (int i = 0; i < 3; i++)
            {
                float z = 0.02f - i * 0.075f;
                k.Quad(new Vector3(0.72f, 0.1f, z - 0.03f), new Vector3(0.72f, 0.1f, z + 0.03f), new Vector3(1f - i * 0.06f, 0.15f, z - 0.1f - i * 0.05f), new Vector3(0.99f - i * 0.06f, 0.15f, z - 0.13f - i * 0.05f), Swatch.FeltBlack, 0f, 1f, true);
            }
            var wing = k.ToMesh("Buzzard wing"); owned.Add(wing);
            for (int i = 0; i < birds.Length; i++)
            {
                birds[i] = Moving(art, stage.transform, body, "Buzzard");
                birds[i].localScale = Vector3.one * 1.25f;
                wingsL[i] = Moving(art, birds[i], wing, "Wing"); wingsR[i] = Moving(art, birds[i], wing, "Wing");
                wingsL[i].localPosition = new Vector3(-0.05f, 0.02f, 0f); wingsL[i].localScale = new Vector3(-1f, 1f, 1f);
                wingsR[i].localPosition = new Vector3(0.05f, 0.02f, 0f);
            }
            gusts = Dust(art, new Vector3(16f, 0.35f, 9f), new Vector3(40f, 0.5f, 30f), 12f);
            var vel = gusts.velocityOverLifetime;
            vel.x = new ParticleSystem.MinMaxCurve(-1.9f, -0.9f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.5f, -0.1f);
        }

        void MoveAir(float dt)
        {
            float t = life, gust = 0.5f + 0.5f * Mathf.Sin(t * 0.37f + 1f);
            for (int h = 0; h < houses.Count; h++)
            {
                var L = houses[h];
                if (L == null) continue;
                for (int i = 0; i < L.Swings.Length; i++) L.Swings[i].localRotation = Quaternion.Euler(Mathf.Sin(t * 1.9f + L.Phase + i * 1.3f) * (4f + 9f * gust), 0f, 0f);
                for (int i = 0; i < L.Rockers.Length; i++) L.Rockers[i].localRotation = Quaternion.Euler(Mathf.Sin(t * 2.2f + L.Phase) * 9f, 0f, 0f);
                for (int i = 0; i < L.Heads.Length; i++)
                {
                    float graze = Mathf.Max(0f, Mathf.Sin(t * 0.6f + L.Phase + i * 2.3f));
                    L.Heads[i].localRotation = Quaternion.Euler(graze * graze * 32f + Mathf.Sin(t * 5f + i) * 3f * (1f - graze), Mathf.Sin(t * 0.4f + i) * 8f, 0f);
                }
            }
            // The flames in the lamps tremble, each at its own pace.
            for (int i = 0; i < lampLights.Count; i++)
                if (lampLights[i] != null)
                {
                    float f = 0.82f + 0.36f * Mathf.PerlinNoise(t * 3.1f, i * 7.3f);
                    lampLights[i].intensity = (Time == TimeOfDay.Dusk ? 4f : 2.6f) * f;
                    lampLights[i].transform.localScale = new Vector3(0.95f, 0.95f, 1f) * (0.8f + 0.2f * f);
                }
            for (int i = 0; i < weeds.Length; i++)
            {
                if (weeds[i] == null) continue;
                var line = i == 0 ? WeedStreet : WeedPlain;
                float every = i == 0 ? 41f : 53f, takes = i == 0 ? 17f : 26f, u = Mathf.Repeat(t + (i == 0 ? 0f : 45f), every) / takes;
                bool on = u < 1f && t > 4f;
                if (weeds[i].gameObject.activeSelf != on) weeds[i].gameObject.SetActive(on);
                if (!on) continue;
                float along = (u + 0.02f * Mathf.Sin(u * 21f)) * (i == 0 ? 42f : 78f), size = i == 0 ? 0.75f : 1.1f;
                var p = On(line, along);
                var way = On(line, along + 0.2f) - p;
                p.y = 0.3f * size + Mathf.Abs(Mathf.Sin(t * 3.1f + i)) * 0.35f;
                weeds[i].localPosition = p;
                weeds[i].localRotation = Quaternion.AngleAxis(along / (0.32f * size) * Mathf.Rad2Deg, new Vector3(way.z, 0f, -way.x));
                weeds[i].localScale = Vector3.one * size;
            }
            for (int i = 0; i < birds.Length; i++)
            {
                if (birds[i] == null) continue;
                float dir = i % 3 == 0 ? -1f : 1f, a = t * dir * (0.13f + 0.02f * i) + i * 1.9f, r = 5f + 2.2f * i;
                var c = i < 3 ? new Vector3(17f, 15f, 58f) : new Vector3(-3f, 18f, 72f);
                birds[i].localPosition = c + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(t * 0.4f + i) * 0.7f + i * 0.8f, Mathf.Sin(a) * r);
                birds[i].localRotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * dir) * Quaternion.Euler(0f, 0f, -14f * dir);
                float flap = Mathf.Repeat(t * 0.25f + i * 0.31f, 1f) < 0.3f ? Mathf.Sin(t * 9f + i) * 28f : 6f;
                wingsL[i].localRotation = Quaternion.Euler(0f, 0f, -flap);
                wingsR[i].localRotation = Quaternion.Euler(0f, 0f, flap);
            }
            if (gusts != null)
            {
                var em = gusts.emission;
                em.rateOverTimeMultiplier = 3f + 22f * gust * gust;
            }
        }

        void TownLives(ViewArt art)
        {
            life = 0f;
            MakeTrain(art);
            MakePeople();
            MakeAir(art);
            MoveAir(0f);
        }

        void LiveOn()
        {
            float dt = Mathf.Min(ViewClock.Delta, 0.1f);
            life += dt;
            MoveTrain(dt);
            MovePeople(dt);
            MoveAir(dt);
            TownPlace(life);
        }

        void ClearLife()
        {
            people.Clear(); houses.Clear(); lampLights.Clear(); cars.Clear(); drivers.Clear(); rollers.Clear();
            train = null; steam = null; gusts = null;
            for (int i = 0; i < birds.Length; i++) birds[i] = null;
            for (int i = 0; i < weeds.Length; i++) weeds[i] = null;
        }
    }
}
