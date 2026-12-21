using System;
using System.Collections;
using System.IO;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// Plays every lesson the way a newcomer does: presses the button that glows, builds where the light stands, and goes
    /// on until the lesson is won. A picture of every step as it opens, of the scene under way and of its result is
    /// written to ~/.cache/age-of-villages/training-shots.
    /// </summary>
    public partial class TrainingViewTest
    {
        static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache", "age-of-villages", "training-shots"); } }

        [UnityTest, Timeout(600000)]
        public IEnumerator ANewcomerFinishesTheLessonByItsButtons([ValueSource(nameof(Missions))] string mission)
        {
            yield return OpenMenu();
            MatchLaunch.StartMission(mission);
            yield return WaitForMatch();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var lesson = Object.FindAnyObjectByType<TrainingOverlay>();
            var s = runner.Match.State;
            var d = runner.Match.Defs;
            yield return Size(hud.GetComponent<UIDocument>(), Sizes[0]);
            int steps = TrainingSystem.MissionOf(s, d).steps.Count, shown = 0;
            while (!s.Training.Done)
            {
                int at = s.Training.Step;
                var step = TrainingSystem.StepOf(s, d);
                string name = mission + "-" + (at + 1) + step.id;
                yield return new WaitForSecondsRealtime(0.9f);
                Picture(name + "-1opens");
                yield return Follow(hud.Root, runner, step);
                bool middle = false, result = false;
                float giveUp = Time.realtimeSinceStartup + 60f;
                int ticks = 0;
                while (!s.Training.Done && s.Training.Step == at && Time.realtimeSinceStartup < giveUp)
                {
                    for (int i = 0; i < 4 && s.Training.LingerTicks == 0 && s.Training.Step == at; i++, ticks++) runner.Session.Step();
                    yield return null;
                    if (!middle && ticks >= 120 && s.Training.LingerTicks == 0) { middle = true; Picture(name + "-2scene"); }
                    if (!result && s.Training.LingerTicks > 0)
                    {
                        result = true;
                        yield return Frames(3);
                        Picture(name + "-3result");
                        while (s.Training.LingerTicks > 1) runner.Session.Step();
                    }
                }
                Assert.IsTrue(s.Training.Done || s.Training.Step > at, name + " never ended; line '" + lesson.Line + "', repeats " + s.Training.Repeats);
                shown++;
            }
            yield return Frames(5);
            if (mission != "harbour")
            {
                Assert.IsTrue(lesson.DoneShown);
                Picture(mission + "-won");
            }
            Assert.AreEqual(steps, shown);
            Assert.AreEqual(0, s.Training.Repeats, "no scene had to be played twice");
            LogAssert.NoUnexpectedReceived();
            yield return OpenMenu();
        }

        // Does what the line asks with what is on screen; a task alone is done the way the steps before it showed.
        IEnumerator Follow(VisualElement root, MatchRunner runner, StepDef step)
        {
            var s = runner.Match.State;
            var d = runner.Match.Defs;
            string mission = TrainingSystem.MissionOf(s, d).id, key = mission + "." + step.id;
            switch (key)
            {
                case "workers.empty": Staff(runner, "lumbercamp", 0, 3); yield break;
                case "workers.near": Staff(runner, "lumbercamp", 1, 0); Staff(runner, "lumbercamp", 0, 3); yield break;
                case "workers.alone": foreach (var id in new[] { "lumbercamp", "homestead", "mine" }) Staff(runner, id, 0, 3); yield break;
                case "soldiers.board":
                    // The board is closed: the light is on the button that opens it, and the button opens it.
                    Assert.IsFalse(Shown(root.Q("board-panel")), "the board starts closed");
                    Assert.IsTrue(Shown(root.Q("board-open")) && Shown(root.Q("training-glow")) && root.Q("training-glow").worldBound.Overlaps(root.Q("board-open").worldBound), "the lesson lights what opens the board");
                    Click(root, "board-open"); yield return Frames(3);
                    Assert.IsTrue(Shown(root.Q("board-panel")), "the board is open");
                    Board(runner, 3); yield break;
                case "soldiers.star": yield return Steps(runner, 30); Click(root, "slot-fuse-0"); yield break;
                case "soldiers.alone":
                    // Closing the hero's sheet must not lose the Push button for good.
                    Object.FindAnyObjectByType<HudController>().State.SetHero(false); yield return Frames(4);
                    Assert.IsTrue(Shown(root.Q("hero-focus-push")), "the orders come back");
                    yield return Steps(runner, 30); for (int i = 3; i < 6; i++) Board(runner, i); yield return Frames(2); break;
                case "defence.alone": foreach (var at in new[] { new TilePos(23, 20), new TilePos(18, 21), new TilePos(21, 18) }) Place(runner, "watchtower", at); yield break;
                case "builds.start": yield return Steps(runner, 60); break;
                case "items.alone": yield return Steps(runner, 120); break;
                case "builds.pick":
                    for (int k = 0; k < BuildPaths.Count(d, s.Heroes[0].Def); k++)
                        if (BuildPaths.Get(d, s.Heroes[0].Def, k).id == "lawmansiron") runner.Session.Enqueue(new SetBuildPath { Player = 0, Hero = 0, Path = k });
                    yield break;
            }
            var ghost = (step.world ?? "").Split(';').Select(TrainingTerm.Parse).FirstOrDefault(t => t.Word == "ghost");
            if (ghost != null)
            {
                var b = root.Q("build-" + ghost.Text(0));
                Assert.IsTrue(b != null && Shown(b), "the button for the " + ghost.Text(0) + " is on screen at " + key);
                Place(runner, ghost.Text(0), new TilePos(ghost.Int(1), ghost.Int(2)));
                yield break;
            }
            string point = step.part == "alone" && TrainingSystem.Unlocked(s, d, "order:focus") ? "hero-focus-push" : step.point ?? "";
            if (point.StartsWith("shop-item-")) point = point.Replace("shop-item-", "shop-craft-");
            var button = root.Q<Button>(point);
            if (button == null) yield break; // the step only asks to watch
            Assert.IsTrue(Shown(button), point + " is on screen at " + key);
            Click(root, point);
            yield return Frames(2);
        }

        static IEnumerator Steps(MatchRunner runner, int n) { for (int i = 0; i < n; i++) { runner.Session.Step(); if (i % 4 == 0) yield return null; } }

        static void Board(MatchRunner runner, int slot) { runner.Session.Enqueue(new SetBoardSlot { Player = 0, Slot = slot, UnitDef = DefIndex.Unit(runner.Match.Defs, "gunslinger") }); }

        static void Place(MatchRunner runner, string id, TilePos at) { runner.Session.Enqueue(new PlaceBuilding { Player = 0, Def = DefIndex.Building(runner.Match.Defs, id), Origin = at }); }

        static void Staff(MatchRunner runner, string id, int k, int n)
        {
            int def = DefIndex.Building(runner.Match.Defs, id);
            runner.Session.Enqueue(new SetWorkers { Player = 0, BuildingId = runner.Match.State.Buildings.Where(b => b.Owner == 0 && b.Def == def).ElementAt(k).Id, Count = n });
        }

        // The world with the interface over it, as the player sees them.
        void Picture(string name)
        {
            if (into == null || Camera.main == null) return;
            int w = into.width, h = into.height;
            var world = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var cam = Camera.main;
            var before = cam.targetTexture;
            cam.targetTexture = world; cam.Render(); cam.targetTexture = before;
            var a = Pixels(world); var b = Pixels(into);
            RenderTexture.ReleaseTemporary(world);
            var pa = a.GetPixels32(); var pb = b.GetPixels32();
            for (int i = 0; i < pa.Length; i++)
            {
                float k = 1f - pb[i].a / 255f;
                pa[i] = new Color32((byte)Mathf.Min(255f, pb[i].r + pa[i].r * k), (byte)Mathf.Min(255f, pb[i].g + pa[i].g * k), (byte)Mathf.Min(255f, pb[i].b + pa[i].b * k), 255);
            }
            a.SetPixels32(pa); a.Apply();
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), a.EncodeToPNG());
            Object.Destroy(a); Object.Destroy(b);
        }

        static Texture2D Pixels(RenderTexture rt)
        {
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            t.Apply();
            RenderTexture.active = was;
            return t;
        }
    }
}
