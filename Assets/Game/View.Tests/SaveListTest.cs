using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using AgeOfVillages.Sim;
using AgeOfVillages.View.Cine;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;
using Stream = AgeOfVillages.Sim.Stream;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// No save is lost without a word: each is an entry of its own, the list shows the newest ten and deletes one after
    /// asking, the last three matches keep their autosave, and one that could not be written is said on the screen. And what
    /// a loaded match still knows: the tutorial's tips, the land explored and the buildings found. Every save here is made
    /// up, in a folder of its own.
    /// </summary>
    public class SaveListTest
    {
        KeptPrefs kept;
        string rootBefore, folder;
        bool? fogBefore;
        MatchRunner runner;

        [SetUp]
        public void AsInTheApp()
        {
            MatchWiring.OldGame = false;
            fogBefore = FogOfWar.Force;
            FogOfWar.Force = null;
            kept = new KeptPrefs(GameSettings.TutorialOfferedKey);
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            rootBefore = SaveSlots.RootOverride;
            folder = Path.Combine(Path.GetTempPath(), "age-of-villages-saves-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            SaveSlots.RootOverride = folder;
        }

        [TearDown]
        public void PutBack()
        {
            MatchWiring.OldGame = true;
            FogOfWar.Force = fogBefore;
            kept.Dispose();
            SaveSlots.RootOverride = rootBefore;
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
            typeof(MatchLaunch).GetProperty("Guided").SetValue(null, false);
            Directory.Delete(folder, true);
        }

        static void Click(Button b) { using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); } }

        IEnumerator InMatch()
        {
            yield return null; yield return null;
            runner = null;
            for (float end = Time.realtimeSinceStartup + 60f; Time.realtimeSinceStartup < end && (runner == null || runner.Match == null || runner.IsLoading);) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            Assert.IsTrue(runner != null && runner.Match != null && !runner.IsLoading, "the match is there");
            yield return SimWait.Ticks(runner, 2);
        }

        static IEnumerator OpenMenu()
        {
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
        }

        // ---------------- The list ----------------

        [UnityTest, Timeout(300000)]
        public IEnumerator TheListShowsTheNewestTenAndDeletesOneAfterAsking()
        {
            var match = new MatchSession(MapLayout.Badlands, 3, 1, 0, DefsLoader.Load(), races: new[] { "orc", "elf" }, houseRules: Stream.Id);
            var slots = new List<string>();
            var noon = new DateTime(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc);
            for (int i = 0; i < 12; i++)
            {
                var save = SaveFile.From(match);
                save.Tick = i * 600 + 599;
                save.Extras["savedAt"] = noon.AddMinutes(i).ToString("o", CultureInfo.InvariantCulture);
                string slot = SaveSlots.New();
                SaveSlots.Write(slot, save);
                File.SetLastWriteTimeUtc(SaveSlots.PathOf(slot), noon.AddMinutes(i));
                slots.Insert(0, slot);
            }
            CollectionAssert.AreEqual(slots, SaveSlots.Newest(), "twelve saves in one moment are twelve entries, the newest first");

            yield return OpenMenu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var root = menu.GetComponent<UIDocument>().rootVisualElement;
            List<string> Listed() { return root.Query<Button>(className: "save-row__line").ToList().Select(b => b.name.Substring("menu-load-".Length)).ToList(); }
            Button Line(string slot) { return root.Q<Button>("menu-load-" + slot); }
            Button Side(string slot) { return root.Q<Button>("menu-load-delete-" + slot); }
            menu.ShowLoad();
            CollectionAssert.AreEqual(slots.Take(10), Listed());
            Assert.AreEqual("Badlands, Orcs, minute 11  -  " + noon.AddMinutes(11).ToLocalTime().ToString("d MMM HH:mm", CultureInfo.InvariantCulture), Line(slots[0]).text);
            StringAssert.Contains("2", root.Q<Label>("menu-load-older").text, "and says how many more there are");

            // Delete asks, with Keep in its own place: two clicks there change nothing.
            Click(Side(slots[3]));
            Assert.AreEqual("Keep", Side(slots[3]).text);
            Assert.IsFalse(Line(slots[3]).enabledSelf, "nothing loads by mistake while it asks");
            Click(Side(slots[3]));
            Assert.AreEqual("Delete", Side(slots[3]).text);
            CollectionAssert.AreEqual(slots, SaveSlots.Newest(), "kept");

            Click(Side(slots[3]));
            Click(root.Q<Button>("menu-load-gone-" + slots[3]));
            slots.RemoveAt(3);
            CollectionAssert.AreEqual(slots, SaveSlots.Newest(), "that one is gone and no other");
            CollectionAssert.AreEqual(slots.Take(10), Listed(), "the next one comes up");
        }

        // ---------------- Saving in a match ----------------

        [UnityTest, Timeout(300000)]
        public IEnumerator TheLastThreeMatchesKeepTheirAutosaveAndOneUnderAMinuteTakesNone()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return InMatch();
            string[] autos = { "autosave", "autosave-2", "autosave-3" };
            string[] Texts() { return autos.Select(a => File.Exists(SaveSlots.PathOf(a)) ? File.ReadAllText(SaveSlots.PathOf(a)) : "").ToArray(); }
            var first = new string[3];
            for (int i = 0; i < 4; i++)
            {
                if (i > 0) runner.Restart();
                var before = Texts();
                runner.DebugFastForward(MatchRunner.AutosaveFrom - 1 - runner.Match.State.Tick);
                runner.Autosave();
                CollectionAssert.AreEqual(before, Texts(), "a match of under a minute touches no other's autosave");
                runner.DebugFastForward(1);
                runner.Autosave();
                Assert.AreEqual(Mathf.Min(i + 1, 3), SaveSlots.Newest().Count);
                if (i < 3) File.SetLastWriteTimeUtc(SaveSlots.PathOf(autos[i]), DateTime.UtcNow.AddMinutes(i - 9));
                if (i == 2) first = Texts();
            }
            var last = Texts();
            Assert.AreNotEqual(first[0], last[0], "the fourth match takes over the oldest");
            CollectionAssert.AreEqual(first.Skip(1), last.Skip(1), "and leaves the two before it alone");

            // A match loaded from an autosave goes on in it, at once.
            runner.Load(autos[1]);
            yield return InMatch();
            runner.Autosave();
            var after = Texts();
            Assert.AreNotEqual(last[1], after[1]);
            Assert.AreEqual(last[0], after[0]);
            Assert.AreEqual(last[2], after[2]);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator EveryPressOfSaveIsANewEntryAndOneThatFailsIsSaid()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return InMatch();
            var screen = Object.FindAnyObjectByType<EndScreen>();
            var root = screen.GetComponent<UIDocument>().rootVisualElement;
            screen.OpenMenu();
            for (int i = 1; i <= 2; i++)
            {
                Click(root.Q<Button>("pause-save"));
                Assert.AreEqual("Saved", root.Q<Button>("pause-save").text);
                Assert.AreEqual(i, SaveSlots.Newest().Count);
                Click(root.Q<Button>("pause-load"));
                Assert.AreEqual(i, root.Query<Button>(className: "save-row__line").ToList().Count, "and it is in the list");
                Click(root.Q<Button>("load-back"));
            }

            // A folder that cannot be made: a file stands where it should be. The match's own save, then the autosave on its thread.
            string wall = Path.Combine(folder, "wall");
            File.WriteAllText(wall, "");
            SaveSlots.RootOverride = wall;
            Click(root.Q<Button>("pause-save"));
            Assert.AreEqual("Could not save", root.Q<Button>("pause-save").text);
            Assert.AreEqual(SaveSlots.FailedNote, screen.NoticeText);
            SaveSlots.RootOverride = folder;
            Click(root.Q<Button>("pause-save"));
            Assert.AreEqual("Saved", screen.NoticeText, "it can be tried again");
            SaveSlots.RootOverride = wall;
            runner.DebugFastForward(MatchRunner.AutosaveFrom);
            runner.Autosave(true);
            for (float end = Time.realtimeSinceStartup + 10f; Time.realtimeSinceStartup < end && screen.NoticeText != SaveSlots.FailedNote;) yield return null;
            Assert.AreEqual(SaveSlots.FailedNote, screen.NoticeText, "an autosave too");

            // Leaving: the match's screen is gone, so the title says it, until a save works again.
            MatchLaunch.ToMenu();
            for (float end = Time.realtimeSinceStartup + 30f; Time.realtimeSinceStartup < end && Object.FindAnyObjectByType<MainMenu>() == null;) yield return null;
            yield return null; yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            root = menu.GetComponent<UIDocument>().rootVisualElement;
            Assert.AreEqual(SaveSlots.FailedNote, root.Q<Label>("menu-save-failed").text);
            SaveSlots.RootOverride = folder;
            SaveSlots.Write(SaveSlots.New(), SaveFile.From(new MatchSession(MapLayout.Badlands, 3, 1, 0, DefsLoader.Load(), houseRules: Stream.Id)));
            menu.ShowTitle();
            Assert.IsNull(root.Q<Label>("menu-save-failed"));
        }

        // ---------------- What a loaded match still knows ----------------

        // As an older game wrote it: without what this one adds.
        static void Forget(string slot, params string[] extras)
        {
            var save = SaveSlots.Read(slot, out _);
            foreach (var e in extras) Assert.IsTrue(save.Extras.Remove(e), e);
            SaveSlots.Write(slot, save);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ALoadedTutorialGoesOnWithItsTips()
        {
            MatchLaunch.StartGuided(7);
            yield return InMatch();
            var st = runner.Match.State; var d = runner.Match.Defs;
            int sheriff = DefIndex.Building(d, "sheriff");
            Assert.IsTrue(TownForeman.FirstSite(st, d, runner.HumanPlayer, sheriff, st.Map.TownHalls[runner.HumanPlayer], 3, 30, out TilePos site));
            runner.Enqueue(new PlaceBuilding { Player = runner.HumanPlayer, Def = sheriff, Origin = site }); // the first tip comes with it
            for (int i = 0; i < 40 && GuideHud.Now == null; i++) { runner.DebugFastForward(5); yield return null; yield return null; }
            Assert.AreEqual("economy", GuideHud.Now);
            Click(Object.FindAnyObjectByType<HudController>().Root.Q<Button>("guide-next"));
            Assert.IsNull(GuideHud.Now);
            string slot = SaveSlots.New();
            Assert.IsTrue(runner.Save(slot, false));

            // The tip answered does not come again; the next one does, and one that was open when the match was saved.
            string next = null;
            for (int load = 0; load < 2; load++)
            {
                MatchLaunch.StartLoad(slot);
                yield return InMatch();
                Assert.IsTrue(MatchLaunch.Guided, "it is the tutorial again");
                for (int i = 0; i < 600 && GuideHud.Now == null; i++) { runner.DebugFastForward(5); yield return null; yield return null; }
                Assert.IsNotNull(GuideHud.Now, "the deputy goes on");
                CollectionAssert.DoesNotContain(GuideHud.History, "economy");
                if (load == 1) Assert.AreEqual(next, GuideHud.History[0]);
                next = GuideHud.History[0];
                Assert.IsTrue(runner.Save(slot, false));
            }

            // Skipped stays skipped.
            Click(Object.FindAnyObjectByType<HudController>().Root.Q<Button>("guide-skip-all"));
            Assert.IsTrue(runner.Save(slot, false));
            MatchLaunch.StartLoad(slot);
            yield return InMatch();
            Assert.IsTrue(GuideHud.Skipped);

            Forget(slot, "guide");
            MatchLaunch.StartLoad(slot);
            yield return InMatch();
            Assert.IsFalse(MatchLaunch.Guided || GuideHud.Skipped, "an older save is an ordinary match");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ALoadedMatchKeepsTheLandExploredAndTheTownFound()
        {
            MatchLaunch.StartSkirmish(new SkirmishSetup { Layout = MapLayout.Badlands, Seed = 7, PlayerRace = "elf", RivalRace = "orc" });
            yield return InMatch();
            if (CineDirector.Current != null) CineDirector.Current.Skip();
            for (int i = 0; i < 60; i++) { runner.DebugFastForward(20); yield return null; }
            var s = runner.Match.State;
            int me = runner.HumanPlayer;
            var scout = s.Units.First(u => u.Owner == me && u.IsHero);
            var home = scout.Pos;
            var hall = s.Map.TownHalls[1 - me];
            var there = new Vec2i(hall.X * Geo.Tile + 1500, hall.Y * Geo.Tile - 2500);
            foreach (var (at, ticks) in new[] { (there, 15), (home, 15) })
                for (int i = 0; i < ticks; i++) { scout.Pos = at; scout.Hp = scout.MaxHp; yield return SimWait.Ticks(runner, 1); }
            var spot = WorldSpace.FromMilli(there);
            Assert.IsTrue(FogOfWar.On && FogOfWar.Seen(spot) && !FogOfWar.Sees(spot), "their town was seen and is out of sight again");
            List<int> Town(bool found)
            {
                var views = runner.GetComponent<BuildingViews>();
                return runner.Match.State.Buildings.Where(b => b.Owner != me && runner.Match.Defs.buildings[b.Def].laneTier <= 0
                    && (views.TryGet(b.Id, out var v) && v.gameObject.activeSelf) == found).Select(b => b.Id).ToList();
            }
            var town = Town(true);
            Assert.Greater(town.Count, 1, "the scout found their town");
            var hidden = Town(false);
            string slot = SaveSlots.New();
            Assert.IsTrue(runner.Save(slot, false));

            MatchLaunch.StartLoad(slot);
            yield return InMatch();
            Assert.IsTrue(FogOfWar.On && FogOfWar.Seen(spot), "still explored");
            Assert.IsFalse(FogOfWar.Sees(spot), "but not in sight");
            for (float end = Time.realtimeSinceStartup + 10f; Time.realtimeSinceStartup < end && town.Except(Town(true)).Any();) yield return null; // one being built gets its model a moment later
            CollectionAssert.IsSubsetOf(town, Town(true), "the town found stands there");
            CollectionAssert.IsSubsetOf(hidden, Town(false), "and nothing else is given away");

            Forget(slot, "explored", "found", "noted");
            MatchLaunch.StartLoad(slot);
            yield return InMatch();
            Assert.IsFalse(FogOfWar.Seen(spot), "an older save loads as it did");
            CollectionAssert.IsSubsetOf(town, Town(false));
        }
    }
}
