using System;
using System.Collections;
using System.IO;
using System.Reflection;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AgeOfVillages.View.Tests
{
    // The quiet ground: marks painted on the ground show only while the player needs them (MarkNeeds). With
    // AOV_QUIET_SHOTS=<folder> it saves the same views at the play camera at rest, in use and with the setting "Always".
    public class QuietGroundTest
    {
        static string Folder { get { return Environment.GetEnvironmentVariable("AOV_QUIET_SHOTS"); } }

        bool had, inputChanged;
        int kept;
        InputSettings.BackgroundBehavior keptBackground;
        InputSettings.EditorInputBehaviorInPlayMode keptEditor;
        Mouse mouse, added;
        RenderTexture rt;
        MatchRunner runner;
        MarkNeeds needs;

        [UnitySetUp]
        public IEnumerator Before()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
            had = PlayerPrefs.HasKey(GroundMarks.Key);
            kept = PlayerPrefs.GetInt(GroundMarks.Key, 0);
            GroundMarks.SetAlways(false);
            var s = InputSystem.settings; // a batch-mode run has no focused game view
            keptBackground = s.backgroundBehavior; keptEditor = s.editorInputBehaviorInPlayMode;
            s.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            s.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            inputChanged = true;
            mouse = Mouse.current;
            if (mouse == null) mouse = added = InputSystem.AddDevice<Mouse>();
            if (!mouse.enabled) InputSystem.EnableDevice(mouse);
        }

        [TearDown]
        public void PutBack()
        {
            GroundMarks.SetAlways(kept != 0);
            if (!had) PlayerPrefs.DeleteKey(GroundMarks.Key);
            MatchRunner.StartSeed = null;
            if (rt != null) { rt.Release(); Object.Destroy(rt); rt = null; }
            if (added != null) { InputSystem.RemoveDevice(added); added = null; }
            if (!inputChanged) return;
            InputSystem.settings.backgroundBehavior = keptBackground; InputSystem.settings.editorInputBehaviorInPlayMode = keptEditor;
        }

        static IEnumerator Until(Func<bool> done, string what, float seconds = 20f)
        {
            float giveUp = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < giveUp) yield return null;
            Assert.IsTrue(done(), what);
        }

        IEnumerator PointAt(Vector3 world)
        {
            yield return PointAt((Vector2)Camera.main.WorldToScreenPoint(world));
        }

        IEnumerator PointAt(Vector2 screen)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = screen });
            yield return null; yield return null; yield return null;
        }

        IEnumerator Shot(string name)
        {
            if (string.IsNullOrEmpty(Folder)) yield break;
            var cam = Camera.main;
            if (rt == null) rt = new RenderTexture(1920, 1080, 24) { antiAliasing = 4 };
            for (int i = 0; i < 3; i++) { TownLookViewTest.Render(cam, rt); yield return null; }
            TownLookViewTest.Render(cam, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
        }

        // The bytes one of the runner's views allocates in a frame, once it is warm.
        static long Bytes(MonoBehaviour view, string method)
        {
            var step = (Action)Delegate.CreateDelegate(typeof(Action), view, view.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic));
            for (int i = 0; i < 5; i++) step();
            long least = long.MaxValue;
            for (int i = 0; i < 10; i++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                step();
                least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
            }
            return least;
        }

        IEnumerator Open(MapLayout layout)
        {
            MatchRunner.StartSeed = 7;
            yield return MatchScene.Load(layout);
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            needs = runner.GetComponent<MarkNeeds>();
            Assert.IsNotNull(needs, "the views agree on one answer");
            Object.FindAnyObjectByType<RtsCamera>().EdgePan = false;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ATownAtRestIsCleanAndEachMarkComesWhenItIsNeeded()
        {
            yield return Open(MapLayout.Badlands);
            var m = runner.Match; var s = m.State; var d = m.Defs;
            var overlay = runner.GetComponent<OverlayView>();
            var gather = runner.GetComponent<GatherView>();
            var placement = runner.GetComponent<PlacementController>();
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            TownLookViewTest.FillTown(m, 0);
            s.Players[0].Wood += 5000 * 1000; s.Players[0].Gold += 5000 * 1000;
            var hall = TownLookViewTest.HallCentre(m, 0);
            rts.LookAt(hall, 26f);
            yield return PointAt(new Vector2(-50f, -50f));
            yield return SimWait.Ticks(runner, 4);
            yield return Until(() => needs.Zone == 0f && needs.Way == 0f, "at rest neither the zone nor the way shows");
            var points = s.Map.ResourcePoints;
            for (int i = 0; i < points.Length; i++) Assert.AreEqual(0f, gather.RingShown(i), "no ring at rest");
            foreach (var b in s.Buildings) Assert.AreEqual(0f, overlay.ReachShown(b.Id), "no reach at rest");
            yield return Shot("town-rest");
            rts.LookAt(hall + new Vector3(0f, 0f, 2f), 14f);
            yield return Shot("town-rest-close");
            rts.LookAt(hall, 26f);

            // Placing a Mine: the zone and the gold rings, not the others.
            int mine = DefIndex.Building(d, "mine");
            placement.Begin(mine);
            yield return PointAt(hall + new Vector3(5f, 0f, -5f));
            yield return Until(() => needs.Zone == 1f, "the zone shows while placing");
            for (int i = 0; i < points.Length; i++)
                Assert.AreEqual(points[i].Kind == Resource.Gold ? 1f : 0f, gather.RingShown(i), 0.01f, "a Mine shows the gold points only");
            yield return Shot("town-placing-mine");
            placement.Begin(DefIndex.Building(d, "watchtower"));
            yield return PointAt(hall + new Vector3(-6f, 0f, -6f));
            yield return Shot("town-placing-tower");
            placement.Cancel();
            yield return PointAt(new Vector2(-50f, -50f));
            yield return Until(() => needs.Zone == 0f, "and goes after");

            // A tower selected, a camp selected, the hall under the pointer.
            Building tower = null;
            foreach (var b in s.Buildings) if (b.Owner == 0 && d.buildings[b.Def].id == "watchtower") tower = b;
            Assert.IsNotNull(tower);
            placement.Select(tower.Id);
            yield return Until(() => overlay.ReachShown(tower.Id) == 1f, "a selected tower shows its reach");
            yield return Shot("town-tower-selected");
            placement.Select(0);
            yield return Until(() => overlay.ReachShown(tower.Id) == 0f, "and hides it after");
            yield return PointAt(WorldSpace.FootprintCenter(tower.Origin, 1, 1) + Vector3.up);
            yield return Until(() => needs.HoveredBuilding == tower.Id && overlay.ReachShown(tower.Id) == 1f, "so does one under the pointer");
            yield return PointAt(hall + Vector3.up);
            yield return Until(() => needs.Zone == 1f, "the hall under the pointer shows the zone");
            int near = 0;
            for (int i = 1; i < points.Length; i++)
                if ((WorldSpace.TileCenter(points[i].Pos) - hall).sqrMagnitude < (WorldSpace.TileCenter(points[near].Pos) - hall).sqrMagnitude) near = i;
            rts.LookAt(WorldSpace.TileCenter(points[near].Pos), 26f);
            yield return null; yield return null;
            yield return PointAt(WorldSpace.TileCenter(points[near].Pos));
            yield return Until(() => needs.HoveredPoint == near && gather.RingShown(near) == 1f, "a point under the pointer shows its ring");
            yield return Shot("point-hovered");
            yield return PointAt(new Vector2(-50f, -50f));

            // Another target: the way shows for a moment.
            rts.LookAt(hall, 26f);
            runner.Enqueue(new SetTarget { Player = 0, TargetId = Targets.Home(s) });
            yield return SimWait.Ticks(runner, 2);
            runner.Enqueue(new SetTarget { Player = 0, TargetId = Targets.EnemyTown(s) });
            yield return Until(() => needs.Way == 1f, "a new target shows the way");
            yield return Shot("town-way");
            yield return Until(() => needs.Way == 0f, "for a few seconds");

            foreach (var v in new (MonoBehaviour, string)[] { (needs, "Update"), (overlay, "LateUpdate"), (gather, "LateUpdate"), (runner.GetComponent<UnitMarks>(), "LateUpdate"), (runner.GetComponent<UnitViews>(), "Sync") })
                Debug.Log("quiet ground: " + v.Item1.GetType().Name + " allocates " + Bytes(v.Item1, v.Item2) + " B a frame at rest");
            Assert.AreEqual(0, Bytes(needs, "Update"), "asking allocates nothing");

            // The old way, from the setting.
            GroundMarks.SetAlways(true);
            yield return Until(() => needs.Zone == 1f && needs.Way == 1f && gather.RingShown(0) == 1f, "Always shows them all");
            yield return Shot("town-always");
            Debug.Log("quiet ground: GatherView allocates " + Bytes(gather, "LateUpdate") + " B, OverlayView " + Bytes(overlay, "LateUpdate") + " B a frame with every mark shown");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator MarksUnderFightersGetStrongerInAMixedFight()
        {
            yield return Open(MapLayout.Badlands);
            var s = runner.Match.State;
            var views = runner.GetComponent<UnitViews>();
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            yield return PointAt(new Vector2(-50f, -50f));
            runner.DebugFastForward(1500);
            // On until enough of both sides stand close together.
            Vec2i at = default;
            int most = 0;
            for (int i = 0; i < 300 && most < 5; i++)
            {
                runner.DebugFastForward(20);
                for (int a = 0; a < s.Units.Count; a++)
                {
                    int red = 0, blue = 0;
                    for (int b = 0; b < s.Units.Count; b++)
                    {
                        if (Geo.DistSq(s.Units[a].Pos, s.Units[b].Pos) > 5000L * 5000L) continue;
                        if (s.Units[b].Owner == 0) red++; else if (s.Units[b].Owner == 1) blue++;
                    }
                    if (Mathf.Min(red, blue) > most) { most = Mathf.Min(red, blue); at = s.Units[a].Pos; }
                }
                if (i % 10 == 9) yield return null;
                if (most < 5 && i < 299) most = 0;
            }
            Debug.Log("quiet ground: fight at tick " + s.Tick + ", " + most + " of each side at least");
            var spot = WorldSpace.FromMilli(at);
            // Soldiers of both sides brought together there, in two mixed rows, so there is always a fight to look at.
            int[] put = new int[2];
            foreach (var u in s.Units)
                if (!u.IsHero && u.Owner < 2 && u.Hp > 0 && put[u.Owner] < 8)
                {
                    int n = put[u.Owner]++;
                    u.Pos = new Vec2i(at.X + (n % 4 * 2 + (n / 4 + u.Owner) % 2 - 4) * 900, at.Y + (n / 4 * 2 + u.Owner - 2) * 900);
                }
            // Each side made up to six by Deputies of the test's own, sturdy enough to stand there for the pictures.
            int deputy = DefIndex.Unit(runner.Match.Defs, "deputy");
            for (int side = 0; side < 2; side++)
                while (put[side] < 6)
                {
                    int n = put[side]++;
                    s.Units.Add(new Unit { Id = s.NextEntityId++, Owner = side, Def = deputy, Slot = 0, Hp = 100000, MaxHp = 100000, Damage = 1, CooldownTicks = 10, PlainMaxHp = 100000, PlainDamage = 1, Star = 1,
                        Pos = new Vec2i(at.X + (n % 4 * 2 + (n / 4 + side) % 2 - 4) * 900, at.Y + (n / 4 * 2 + side - 2) * 900) });
                }
            yield return SimWait.Ticks(runner, 3);
            rts.LookAt(spot, 22f);
            float t = Time.realtimeSinceStartup + 1.2f;
            while (Time.realtimeSinceStartup < t) yield return null;
            yield return Shot("fight");
            rts.LookAt(spot, 13f);
            yield return Shot("fight-near");
            int strong = 0, quiet = 0;
            foreach (var u in s.Units)
            {
                if (u.IsHero || !views.TryGet(u.Id, out var v)) continue;
                bool mixed = false;
                foreach (var o in s.Units) if (o.Owner != u.Owner && Geo.DistSq(o.Pos, u.Pos) < 2000L * 2000L) mixed = true;
                if (mixed) { Assert.IsTrue(v.MarkStrong, "a fighter beside an enemy stands out"); strong++; }
                else if (v.Mark == 0f) quiet++;
            }
            Debug.Log("quiet ground: " + strong + " strong marks, " + quiet + " quiet ones");
            Assert.Greater(strong, 0, "soldiers stand mixed");
            foreach (var bars in Object.FindObjectsByType<HeroBars>()) { Assert.IsTrue(int.TryParse(bars.LevelText, out _), "the level is a plain number"); break; }
            GroundMarks.SetAlways(true);
            t = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < t) yield return null;
            rts.LookAt(spot, 22f);
            yield return Shot("fight-always");
            GroundMarks.SetAlways(false);

            // A wave on its way through town: quiet marks, and only worn chalk on the road.
            rts.LookAt(TownLookViewTest.HallCentre(runner.Match, 0) + new Vector3(3f, 0f, 3f), 24f);
            yield return Until(() => needs.Way == 0f, "the way goes again");
            s.Players[0].WaveCountdown = 2;
            yield return SimWait.Ticks(runner, 4);
            yield return Until(() => needs.Chalk == MarkNeeds.ChalkOfWave, "a wave setting out makes the chalk clearer");
            Assert.AreEqual(0f, needs.Way, "but does not show the whole way");
            yield return Shot("wave-marching");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator HitsOnOneSpotLeaveOneScorchNotABlackHole()
        {
            yield return Open(MapLayout.Badlands);
            var effects = runner.GetComponent<CombatEffects>();
            var at = TownLookViewTest.HallCentre(runner.Match, 0) + new Vector3(0f, 0f, -4f);
            int before = effects.Scorches;
            for (int i = 0; i < 20; i++) effects.Scorch(at, 0.45f);
            effects.Scorch(at + Vector3.right * 3f, 0.45f);
            yield return null; yield return null;
            Assert.LessOrEqual(effects.Scorches - before, 2);
            Assert.Greater(effects.Scorches, 0);
        }

        [Test]
        public void SidesKeepTheirShapeAtEveryStrength()
        {
            for (int step = 0; step < PlaceholderModels.MarkSteps; step++)
            {
                Mesh red = PlaceholderModels.TeamMarker(0, 1f, false, step), blue = PlaceholderModels.TeamMarker(1, 1f, false, step);
                Assert.Greater(red.vertexCount, blue.vertexCount * 3, "a circle has many corners, a square four");
                Assert.AreSame(red, PlaceholderModels.TeamMarker(0, 1f, false, step), "shared by every figure");
            }
        }
    }
}
