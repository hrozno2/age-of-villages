using System.Collections;
using System.Collections.Generic;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // Heroes round: every hero reads by its outline. Each hero's figure is a different shape from every other hero's in
    // all four peoples' looks, stays inside the vertex budget, stands well above a soldier, and is drawn with no more
    // renderers (draw calls) or materials than before the round. Each hero's stance and aim follow its weapon.
    // With AOV_TEXT_SHOTS=<folder> it also saves the line-ups a reviewer looks at (AOV_SHOT_TAG prefixes the names):
    //   <tag>-heroes-lineup.png   all eight side by side: front and three-quarter view, red side then blue side
    //   <tag>-heroes-races.png    all eight as human, elf, orc and glacian
    //   <tag>-heroes-field.png    both sides' eight at gameplay zoom, a rank of soldiers in front for scale
    //   <tag>-heroes-aim.png      each hero standing idle (top) and taking aim (bottom), from the side
    public class HeroLookTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartup()
        {
            yield return null;
        }

        [TearDown]
        public void Reset()
        {
            PlaceholderModels.SetRaces(null);
            FigureStyle.LevelOverride = null;
        }

        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_TEXT_SHOTS"); } }

        static string Tag
        {
            get
            {
                var t = System.Environment.GetEnvironmentVariable("AOV_SHOT_TAG");
                return string.IsNullOrEmpty(t) ? "units" : t;
            }
        }

        static readonly string[] Heroes = { "marshal", "preacher", "tinkerer", "prospector", "outlaw", "wrangler", "sapper", "sawbones" };
        static readonly string[] Races = { "", "elf", "orc", "glacian" };

        // The renderers each hero's jointed figure was drawn with before this round: six limbs, and a glow piece on each
        // limb that carries a light (the Tinkerer's ball, fork and goggles; the Prospector's lamp; the Sapper's two).
        static readonly int[] RenderersBefore = { 6, 6, 9, 7, 6, 6, 8, 6 };

        // A race adds one feature to the head (an orc's jaw and tusks are the largest: 120 vertices).
        const int RaceHeadAllowance = 130;

        // Two figures are different shapes when at least this much of their two outlines, laid on each other, is only one's.
        const float DifferentBy = 0.25f;

        static IEnumerator Scene()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Paused = true;
            yield return null;
        }

        static Vec2i Centre(MatchState s)
        {
            for (int r = 0; r < 20; r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        int x = s.Map.Width / 2 + 9 + dx, y = s.Map.Height / 2 + 9 + dy; // on the middle trail, clear of the railway's bank
                        if (s.Map.InBounds(x, y) && s.Occupancy.BuildingAt(new TilePos(x, y)) == 0 && s.Map.At(x, y) != AgeOfVillages.Sim.Terrain.Forest) return Geo.TileCenter(new TilePos(x, y));
                    }
            return Geo.TileCenter(new TilePos(s.Map.Width / 2, s.Map.Height / 2));
        }

        static Vector3 Spot()
        {
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            return WorldGround.On(WorldSpace.FromMilli(Centre(runner.Match.State)));
        }

        static UnitView Spawn(string id, int owner, Vector3 at, int entity, bool rig)
        {
            var go = PlaceholderModels.Unit(id, owner);
            go.name = "Look " + id;
            var view = go.AddComponent<UnitView>();
            view.Init(entity, owner, -1, go.GetComponent<ModelParts>(), at, 0);
            view.Setup(id, rig);
            return view;
        }

        struct Shape
        {
            public Mesh Body;
            public bool[] Outline;
            public Bounds Box;
            public int Verts;
            public float Height;
        }

        // The whole (one-mesh) figure: the outline every graphics level shares.
        static Shape Whole(string id, int owner)
        {
            var go = PlaceholderModels.Unit(id, owner);
            var parts = go.GetComponent<ModelParts>();
            var shape = new Shape { Height = parts.Height };
            shape.Body = parts.Body.GetComponent<MeshFilter>().sharedMesh;
            shape.Outline = Outline(go);
            go.SetActive(false); // not in the next one's picture
            shape.Box = shape.Body.bounds;
            shape.Verts = shape.Body.vertexCount;
            if (parts.Glow != null) shape.Verts += parts.Glow.GetComponent<MeshFilter>().sharedMesh.vertexCount;
            Object.Destroy(go);
            return shape;
        }

        // How far apart two boxes are: the largest gap between matching faces.
        static float Apart(Bounds a, Bounds b)
        {
            var lo = a.min - b.min; var hi = a.max - b.max;
            return Mathf.Max(Mathf.Max(Mathf.Abs(lo.x), Mathf.Abs(lo.y), Mathf.Abs(lo.z)), Mathf.Max(Mathf.Abs(hi.x), Mathf.Abs(hi.y), Mathf.Abs(hi.z)));
        }

        // Which cells of 0.04 units the figure covers, seen from the front high over the map, with nothing behind it.
        static bool[] Outline(GameObject figure)
        {
            const int size = 64;
            figure.transform.position = Vector3.up * 200f;
            var go = new GameObject("Outline camera");
            go.transform.SetPositionAndRotation(new Vector3(0f, 201f, 5f), Quaternion.Euler(0f, 180f, 0f));
            var cam = go.AddComponent<Camera>();
            cam.enabled = false; cam.orthographic = true; cam.orthographicSize = size * 0.02f; cam.farClipPlane = 10f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.magenta;
            var rt = new RenderTexture(size, size, 24);
            var picture = new Texture2D(size, size, TextureFormat.RGB24, false);
            Grab(cam, rt, picture, 0, 0);
            var on = System.Array.ConvertAll(picture.GetPixels32(), c => c.g > 40 || c.r < 200 || c.b < 200);
            rt.Release(); Object.Destroy(picture); Object.Destroy(go);
            return on;
        }

        // How different two outlines are: 0 the same, 1 nothing in common.
        static float Differ(Shape a, Shape b)
        {
            int one = 0, any = 0;
            for (int i = 0; i < a.Outline.Length; i++)
            {
                if (a.Outline[i] || b.Outline[i]) any++;
                if (a.Outline[i] != b.Outline[i]) one++;
            }
            return one / (float)Mathf.Max(1, any);
        }

        [UnityTest]
        public IEnumerator EveryHeroHasItsOwnOutlineInEveryRace()
        {
            yield return Scene();
            var soldier = Whole("deputy", 0);
            var human = new Shape[Heroes.Length];
            foreach (var race in Races)
            {
                PlaceholderModels.SetRaces(race == "" ? null : new[] { race, race });
                string people = race == "" ? "human" : race;
                var shapes = new Shape[Heroes.Length];
                for (int i = 0; i < Heroes.Length; i++)
                {
                    shapes[i] = Whole(Heroes[i], 0);
                    string what = people + " " + Heroes[i];
                    int budget = PlaceholderModels.HeroVertexBudget + (race == "" ? 0 : RaceHeadAllowance);
                    Assert.LessOrEqual(shapes[i].Verts, budget, what + ": inside the vertex budget (" + shapes[i].Verts + ")");
                    Assert.Greater(shapes[i].Verts, 600, what + ": a detailed figure, not a stand-in");
                    if (race == "")
                    {
                        human[i] = shapes[i];
                        Assert.GreaterOrEqual(shapes[i].Height, soldier.Height * 1.1f, what + ": stands a head taller than a soldier");
                        Assert.LessOrEqual(shapes[i].Height, soldier.Height * 1.5f, what + ": hat, staff and all, not a giant");
                        // The same figure for the other side: same shape, its own mesh (the team colour is in the UVs).
                        var other = Whole(Heroes[i], 1);
                        Assert.AreNotSame(shapes[i].Body, other.Body, what + ": each side has its own mesh");
                        Assert.Less(Apart(shapes[i].Box, other.Box), 1e-4f, what + ": the same outline on both sides");
                        Assert.AreEqual(shapes[i].Verts, other.Verts, what + ": the same detail on both sides");
                        Assert.AreSame(shapes[i].Body, Whole(Heroes[i], 0).Body, what + ": built once and cached");
                    }
                    else
                    {
                        Assert.AreNotSame(human[i].Body, shapes[i].Body, what + ": its own mesh");
                        Assert.Greater(shapes[i].Verts, human[i].Verts, what + ": carries its people's head");
                        Assert.Greater(Apart(human[i].Box, shapes[i].Box), 0.01f, what + ": its people's build");
                    }
                }
                for (int i = 0; i < Heroes.Length; i++)
                    for (int k = i + 1; k < Heroes.Length; k++)
                    {
                        Assert.GreaterOrEqual(Differ(shapes[i], shapes[k]), DifferentBy, people + ": " + Heroes[i] + " and " + Heroes[k] + " are different shapes");
                        Assert.AreNotEqual(shapes[i].Verts, shapes[k].Verts, people + ": " + Heroes[i] + " and " + Heroes[k] + " are different models");
                    }
                yield return null;
            }
            // No hero shares a soldier's outline either (the Marshal is not a big gunslinger, the Tinkerer not a big sparker).
            PlaceholderModels.SetRaces(null);
            string[] soldiers = { "deputy", "gunslinger", "sparker", "builder" };
            foreach (var sid in soldiers)
            {
                var sh = Whole(sid, 0);
                for (int i = 0; i < Heroes.Length; i++)
                    Assert.GreaterOrEqual(Differ(human[i], sh), DifferentBy, Heroes[i] + " is a different shape from a " + sid);
            }
            LogAssert.NoUnexpectedReceived();
        }

        // What a jointed figure is drawn with: the renderers that are on (the team marker and the hero bars aside), and
        // how many different materials they use.
        static int Renderers(UnitView v, HashSet<Material> mats)
        {
            int n = 0;
            foreach (var r in v.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled || r.GetComponent<TextMesh>() != null) continue;
                bool figure = true;
                for (var t = r.transform; t != null && t != v.transform; t = t.parent)
                    if (t.name == "Marker" || t.name == "Hero bars") { figure = false; break; }
                if (!figure) continue;
                n++;
                if (r.sharedMaterial != null) mats.Add(r.sharedMaterial);
                // The line of light round a hero is a second material on the same pieces: one for the side, not one a hero.
                var more = r.sharedMaterials;
                Assert.LessOrEqual(more.Length, 2, "a piece is drawn once, and once more for the rim");
                if (more.Length == 2) Assert.AreEqual("AgeOfVillages/HeroRim", more[1].shader.name);
            }
            return n;
        }

        [UnityTest]
        public IEnumerator HeroesCostNoMoreDrawCallsOrMaterialsThanBefore()
        {
            FigureStyle.LevelOverride = GraphicsQuality.Level.Medium;
            yield return Scene();
            var art = ViewArt.Require();
            var spot = Spot();
            var mats = new HashSet<Material>();
            var limbs = new[] { PlaceholderModels.Limb.Upper, PlaceholderModels.Limb.Head, PlaceholderModels.Limb.ArmL, PlaceholderModels.Limb.ArmR, PlaceholderModels.Limb.LegL, PlaceholderModels.Limb.LegR };
            for (int i = 0; i < Heroes.Length; i++)
            {
                // Jointed (Medium and High): one skin that the limbs bend, and a glow piece on each limb with a light.
                var v = Spawn(Heroes[i], i % 2, spot, 95000 + i, true);
                Assert.IsTrue(v.Rigged, Heroes[i] + " has a jointed figure");
                mats.Clear();
                int n = Renderers(v, mats);
                Assert.LessOrEqual(n, RenderersBefore[i], Heroes[i] + ": no renderer (draw call) added to the jointed figure");
                var bones = v.GetComponentInChildren<SkinnedMeshRenderer>().bones;
                foreach (var l in limbs) CollectionAssert.Contains(bones, v.Limbs[(int)l], Heroes[i] + ": its " + l + " moves the skin");
                foreach (var m in mats) Assert.IsTrue(m == art.TravelMaterial || m == art.Glow, Heroes[i] + ": only the shared model and glow materials (" + m.name + ")");
                Object.Destroy(v.gameObject);

                // One mesh (Low): the body, and one glow mesh at most.
                var low = Spawn(Heroes[i], i % 2, spot, 95100 + i, false);
                mats.Clear();
                int whole = Renderers(low, mats);
                Assert.LessOrEqual(whole, 2, Heroes[i] + ": one body and at most one glow on Low");
                foreach (var m in mats) Assert.IsTrue(m == art.FigureMaterial || m == art.Glow, Heroes[i] + " on Low: only the shared materials");
                Object.Destroy(low.gameObject);
                yield return null;
            }
            LogAssert.NoUnexpectedReceived();
        }

        // The data each hero's motion is picked by: the weapon its figure is drawn with, and a stance of its own.
        [Test]
        public void EachHeroesStanceAndAttackFollowItsWeapon()
        {
            Assert.AreEqual(Weapon.Rifle, FigureStyle.Of("marshal").Weapon, "the Marshal shoulders a rifle");
            Assert.AreEqual(Weapon.Pistol, FigureStyle.Of("preacher").Weapon, "the Preacher fires a pistol");
            Assert.AreEqual(Weapon.Zap, FigureStyle.Of("tinkerer").Weapon, "the Tinkerer thrusts the spark fork");
            Assert.AreEqual(Weapon.Melee, FigureStyle.Of("prospector").Weapon, "the Prospector swings the pickaxe");
            Assert.IsTrue(FigureStyle.Of("prospector").ArmUp, "from over the shoulder");
            Assert.AreEqual(Weapon.TwoPistols, FigureStyle.Of("outlaw").Weapon, "the Outlaw fires a pistol from each hand in turn");
            Assert.AreEqual(Weapon.Melee, FigureStyle.Of("wrangler").Weapon, "the Wrangler brings the lariat down");
            Assert.AreEqual(Weapon.Thrown, FigureStyle.Of("sapper").Weapon, "the Sapper throws");
            Assert.AreEqual(Weapon.Thrown, FigureStyle.Of("sawbones").Weapon, "the Sawbones throws");
            // Guns drawn hanging at the hip come up level to fire.
            Assert.Greater(FigureStyle.Of("outlaw").Raise, 40f);
            Assert.Greater(FigureStyle.Of("preacher").Raise, 40f);
            // A load in the left hand stays put.
            foreach (var id in new[] { "preacher", "prospector", "sapper", "sawbones" }) Assert.IsTrue(FigureStyle.Of(id).SteadyL, id + " carries something in the left hand");
            // No two heroes stand idle the same way.
            for (int i = 0; i < Heroes.Length; i++)
                for (int k = i + 1; k < Heroes.Length; k++)
                {
                    var a = FigureStyle.Of(Heroes[i]); var b = FigureStyle.Of(Heroes[k]);
                    bool same = a.Weapon == b.Weapon && a.ArmUp == b.ArmUp && a.IdleLean == b.IdleLean && a.IdleTurn == b.IdleTurn && a.IdleNod == b.IdleNod && a.SteadyL == b.SteadyL;
                    Assert.IsFalse(same, Heroes[i] + " and " + Heroes[k] + " have the same stance and weapon");
                }
            // The soldiers move as they did: no hero stance; a long weapon held across the body may turn them side-on to aim.
            foreach (var id in new[] { "deputy", "gunslinger", "rider", "sparker", "builder" })
            {
                var st = FigureStyle.Of(id);
                Assert.AreEqual(0f, st.Raise + Mathf.Abs(st.IdleLean) + Mathf.Abs(st.IdleTurn) + Mathf.Abs(st.IdleNod), id + ": no hero stance");
                Assert.IsFalse(st.SteadyL || st.StillL, id + ": both arms swing");
            }
        }

        // Real time for a shot's recoil to die away (whatever clock the figures run on, paused or not).
        static IEnumerator Settle()
        {
            float until = Time.realtimeSinceStartup + 0.6f;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        static void Pose(UnitView v, int frames)
        {
            for (int f = 0; f < frames; f++) v.Render(1f, 0.02f);
        }

        // On the jointed figure: the gun arm really comes up when a hero takes aim, by about what its weapon asks.
        [UnityTest]
        public IEnumerator TakingAimRaisesTheWeapon()
        {
            FigureStyle.LevelOverride = GraphicsQuality.Level.High;
            yield return Scene();
            var spot = Spot();
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            rts.LookAt(spot, 12f);
            string[] ids = { "marshal", "preacher", "outlaw" };
            float[] least = { 15f, 55f, 60f };
            var views = new UnitView[ids.Length];
            for (int i = 0; i < ids.Length; i++) views[i] = Spawn(ids[i], 0, spot + new Vector3(i * 1.6f - 1.6f, 0f, 0f), 96000 + i, true);
            // A run without a window draws nothing by itself, and a figure nobody draws is not animated.
            var film = new RenderTexture(64, 64, 24);
            var cam = rts.GetComponent<Camera>();
            cam.targetTexture = film;
            for (int f = 0; f < 5; f++) { foreach (var v in views) v.Render(1f, 0.02f); yield return null; }
            for (int i = 0; i < ids.Length; i++)
            {
                var v = views[i];
                cam.Render();
                Assert.IsTrue(v.IsVisible, ids[i] + " is on screen");
                var arm = v.Limbs[(int)PlaceholderModels.Limb.ArmR];
                var armL = v.Limbs[(int)PlaceholderModels.Limb.ArmL];
                Pose(v, 40);
                var idle = arm.localRotation; var idleL = armL.localRotation;
                v.WindUp(5f);
                v.Attacked(v.transform.position + v.transform.forward * 4f + Vector3.up, false);
                // Past the recoil (which dies away in a fraction of a second of view time), holding the aim.
                yield return Settle();
                cam.Render();
                Pose(v, 40);
                float raised = Quaternion.Angle(idle, arm.localRotation);
                Assert.GreaterOrEqual(raised, least[i], ids[i] + ": the gun arm comes up to aim (" + raised.ToString("0") + " degrees)");
                if (ids[i] == "outlaw") Assert.GreaterOrEqual(Quaternion.Angle(idleL, armL.localRotation), least[i], "the Outlaw's other pistol comes up too");
                if (ids[i] == "preacher") Assert.Less(Quaternion.Angle(idleL, armL.localRotation), 3f, "the Preacher's staff stays planted");
            }
            foreach (var v in views) Object.Destroy(v.gameObject);
            cam.targetTexture = null;
            film.Release();
            LogAssert.NoUnexpectedReceived();
        }

        // ------------------------------------------------------------------ pictures for a reviewer

        static Camera LookCamera()
        {
            var go = new GameObject("Hero look camera");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(Camera.main);
            cam.enabled = false;
            cam.fieldOfView = 26f;
            cam.nearClipPlane = 0.1f;
            return cam;
        }

        // The camera a step round from the figure's front (0: head on, 35: three-quarter, 90: side), fitted to it.
        static void Frame(Camera cam, UnitView v, float around)
        {
            float h = v.Parts.Height;
            var dir = Quaternion.Euler(0f, around, 0f) * v.transform.forward;
            var look = v.transform.position + Vector3.up * (h * 0.52f);
            float dist = h * 2.5f + 0.8f;
            cam.transform.position = look + dir * dist + Vector3.up * (dist * 0.3f);
            cam.transform.LookAt(look);
        }

        static void Grab(Camera cam, RenderTexture rt, Texture2D sheet, int x, int y)
        {
            var old = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = old;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            sheet.ReadPixels(new Rect(0, 0, rt.width, rt.height), x, y);
            RenderTexture.active = prev;
        }

        static void Save(Texture2D tex, string name)
        {
            if (string.IsNullOrEmpty(Folder)) return;
            tex.Apply();
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, Tag + "-" + name + ".png"), tex.EncodeToPNG());
        }

        [UnityTest]
        public IEnumerator HeroLineUpShots()
        {
            FigureStyle.LevelOverride = GraphicsQuality.Level.High;
            yield return Scene();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var spot = Spot();
            var cam = LookCamera();
            const int cell = 300;
            var rt = new RenderTexture(cell, cell, 24);

            // All eight side by side: front and three-quarter view, the red side then the blue side.
            float[] around = { 0f, 35f, 0f, 35f };
            var sheet = new Texture2D(cell * Heroes.Length, cell * around.Length, TextureFormat.RGB24, false);
            for (int row = 0; row < around.Length; row++)
                for (int i = 0; i < Heroes.Length; i++)
                {
                    var v = Spawn(Heroes[i], row / 2, spot, 97000 + row * 10 + i, true);
                    v.Bars = HeroBars.Attach(v);
                    for (int f = 0; f < 3; f++) { v.Render(1f, Time.deltaTime); yield return null; }
                    v.Render(1f, Time.deltaTime);
                    Frame(cam, v, around[row]);
                    Grab(cam, rt, sheet, i * cell, (around.Length - 1 - row) * cell);
                    Object.Destroy(v.gameObject);
                    yield return null;
                }
            Save(sheet, "heroes-lineup");

            // Each people's eight, three-quarter view.
            var races = new Texture2D(cell * Heroes.Length, cell * Races.Length, TextureFormat.RGB24, false);
            for (int r = 0; r < Races.Length; r++)
            {
                PlaceholderModels.SetRaces(Races[r] == "" ? null : new[] { Races[r], Races[r] });
                for (int i = 0; i < Heroes.Length; i++)
                {
                    var v = Spawn(Heroes[i], i % 2, spot, 97200 + r * 10 + i, true);
                    for (int f = 0; f < 3; f++) { v.Render(1f, Time.deltaTime); yield return null; }
                    v.Render(1f, Time.deltaTime);
                    Frame(cam, v, 35f);
                    Grab(cam, rt, races, i * cell, (Races.Length - 1 - r) * cell);
                    Object.Destroy(v.gameObject);
                    yield return null;
                }
            }
            PlaceholderModels.SetRaces(null);
            Save(races, "heroes-races");

            // Idle (top) and taking aim (bottom), from the side.
            var aim = new Texture2D(cell * Heroes.Length, cell * 2, TextureFormat.RGB24, false);
            for (int i = 0; i < Heroes.Length; i++)
            {
                var v = Spawn(Heroes[i], 0, spot, 97400 + i, true);
                for (int f = 0; f < 4; f++) { v.Render(1f, Time.deltaTime); yield return null; }
                Pose(v, 30);
                Frame(cam, v, 75f);
                Grab(cam, rt, aim, i * cell, cell);
                v.WindUp(5f);
                v.Attacked(v.transform.position + v.transform.forward * 4f + Vector3.up, !FigureStyle.IsRanged(v.Weapon));
                yield return Settle();
                Pose(v, 30);
                Frame(cam, v, 75f);
                Grab(cam, rt, aim, i * cell, 0);
                Object.Destroy(v.gameObject);
                yield return null;
            }
            Save(aim, "heroes-aim");

            // Both sides' eight at gameplay zoom, a rank of soldiers in front for scale.
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            rts.LookAt(spot + new Vector3(0f, 0f, 1.2f), 14f);
            var line = new List<UnitView>();
            string[] wave = { "deputy", "gunslinger", "rider", "sparker" };
            for (int k = 0; k < wave.Length; k++)
            {
                line.Add(Spawn(wave[k], 0, spot + new Vector3(-3.4f + k * 1.1f, 0f, -1.4f), 97600 + k, true));
                line.Add(Spawn(wave[k], 1, spot + new Vector3(0.6f + k * 1.1f, 0f, -1.4f), 97620 + k, true));
            }
            for (int i = 0; i < Heroes.Length; i++)
            {
                var a = Spawn(Heroes[i], 0, spot + new Vector3(-4.6f + i * 1.3f, 0f, 0.6f), 97640 + i, true);
                var b = Spawn(Heroes[i], 1, spot + new Vector3(-4.6f + i * 1.3f, 0f, 2.8f), 97660 + i, true);
                a.Bars = HeroBars.Attach(a); b.Bars = HeroBars.Attach(b);
                line.Add(a); line.Add(b);
            }
            for (int f = 0; f < 8; f++) { foreach (var v in line) v.Render(1f, Time.deltaTime); yield return null; }
            var big = new RenderTexture(1366, 768, 24);
            var shot = new Texture2D(1366, 768, TextureFormat.RGB24, false);
            Grab(Camera.main, big, shot, 0, 0);
            Save(shot, "heroes-field");
            foreach (var v in line) Object.Destroy(v.gameObject);
            rt.Release(); big.Release();
            Object.Destroy(cam.gameObject);
            runner.Paused = false;
            LogAssert.NoUnexpectedReceived();
        }
    }
}
