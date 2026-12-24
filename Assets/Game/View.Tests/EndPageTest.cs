using System.Collections;
using System.Collections.Generic;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The end page (EndPage) on the smallest screen: however the match ended, its headline says so, everything on it fits,
    /// and nothing is cut or covered. With AOV_TEXT_SHOTS=folder each page is written there at 1366 x 768.
    /// </summary>
    public class EndPageTest
    {
        string rootBefore, folder;
        PanelSettings settings;
        MatchRunner runner;

        [SetUp]
        public void AsInTheApp()
        {
            MatchWiring.OldGame = false;
            rootBefore = SaveSlots.RootOverride;
            folder = Path.Combine(Path.GetTempPath(), "age-of-villages-end-page-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            SaveSlots.RootOverride = folder;
        }

        [TearDown]
        public void PutBack()
        {
            MatchWiring.OldGame = true;
            SaveSlots.RootOverride = rootBefore;
            if (settings != null) { settings.targetTexture = null; settings.clearColor = false; }
            settings = null;
            Directory.Delete(folder, true);
        }

        // A match of the core game this many ticks old; the player's town is played by a bot or by nobody.
        IEnumerator Play(MapLayout map, int ticks, bool bot)
        {
            yield return MatchScene.Load(map);
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.DebugBotPlaysHuman = bot;
            yield return null;
            runner.DebugFastForward(ticks);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator SomebodyNewWhoGivesUpIsToldWhy()
        {
            yield return Play(MapLayout.Badlands, 3047, false);
            runner.Enqueue(new Resign { Player = 0 });
            yield return Page("You gave up at 5:0", "1-gave-up");
            StringAssert.Contains("You never picked a play style.", Tips()[0]);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator AWholeMatchReadsWellForBothSides()
        {
            yield return Play(MapLayout.Badlands, 60000, true);
            var s = runner.Match.State;
            var winner = s.Winner;
            Assert.AreNotEqual(Winner.None, winner);
            for (int side = 0; side < 2; side++)
            {
                // The other side's screen, as a second person on the network sees it: the page is made anew.
                s.Winner = Winner.None; runner.Paused = true; runner.HumanPlayer = side; // direct test writes
                yield return null;
                s.Winner = winner;
                bool won = Sides.Won(s, side);
                yield return Page(s.Lane.Sundown ? "Sundown: at 40:00 your Town Hall and towers had " : won ? "Their Town Hall fell at " : "Your Town Hall fell at ", won ? "3-won" : "2-lost");
                Assert.AreEqual(won ? "Victory" : "Defeat", Root.Q<Label>("end-title").text);
                Assert.That(Root.Query(className: "end-line__point").ToList().Count, Is.InRange(1, MatchRecap.MostPoints));
                Assert.AreEqual(9, Root.Q("end-summary-table").childCount, "a head and eight numbers");
                Assert.AreEqual(10, Root.Q("end-page").Query(className: "portrait").ToList().Count, "ten heroes");
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator SundownADrawAndAMissionSaySo()
        {
            yield return Play(MapLayout.Badlands, 7200, true);
            var s = runner.Match.State; var d = runner.Match.Defs;
            d.lane.sundownTicks = s.Tick + 2;
            runner.DebugFastForward(5);
            yield return Page("Sundown: at 12:00 your Town Hall and towers had ", "4-sundown");
            StringAssert.EndsWith(".", EndPage.Headline(s, d, 1));
            s.Lane.Sundown = false;
            s.Winner = Winner.Draw;
            Assert.AreEqual("Both towns fell at the same moment, at 12:00.", EndPage.Headline(s, d, 0));
            s.Winner = Winner.Player0;
            s.Players[1].Resigned = true;
            Assert.AreEqual("They gave up at 12:00.", EndPage.Headline(s, d, 0));
            Assert.AreEqual("You gave up at 12:00.", EndPage.Headline(s, d, 1));
            s.Mission.Spec = new Sim.Campaign.BattleMission { Goal = Sim.Campaign.MissionGoal.Towers };
            s.Mission.End = Sim.Campaign.MissionEnd.GoalMet;
            Assert.AreEqual("You reached the goal. The battle took 12:00.", EndPage.Headline(s, d, 0));
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheFinalBattleShowsFiveTowns()
        {
            yield return Play(MapLayout.BlackSpire, 3000, true);
            runner.Enqueue(new Resign { Player = BlackSpire.City });
            yield return Page("The city has fallen.", "5-final-battle");
            Assert.AreEqual(6, Root.Q("end-summary-table").childCount, "a head and five towns");
        }

        VisualElement Root { get { return Object.FindAnyObjectByType<HudController>().Root; } }

        List<string> Tips() { return Root.Query<Label>(className: "end-tip").ToList().ConvertAll(l => l.text); }

        // Waits for the end screen, checks it on 1366 x 768 and writes its picture.
        IEnumerator Page(string headline, string shot)
        {
            float giveUp = Time.realtimeSinceStartup + 20f;
            while (!HudOverlapTest.Shown(Root.Q("end-screen")) && Time.realtimeSinceStartup < giveUp) yield return null;
            settings = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>().panelSettings;
            var rt = new RenderTexture(1366, 768, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt;
            settings.clearColor = true;
            settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            for (float until = Time.realtimeSinceStartup + 1.5f; Time.realtimeSinceStartup < until;) yield return null; // the card fades in, the faces are photographed
            var to = System.Environment.GetEnvironmentVariable("AOV_TEXT_SHOTS");
            if (!string.IsNullOrEmpty(to))
            {
                Directory.CreateDirectory(to);
                File.WriteAllBytes(Path.Combine(to, "end-" + shot + ".png"), HudThemeShotsTest.Compose(Camera.main, rt));
            }
            StringAssert.StartsWith(headline, Root.Q<Label>("end-subtitle").text);
            Assert.That(Tips().Count, Is.InRange(1, MatchRecap.MostTips));
            var problems = Problems(Root.Q("end-screen").Q(className: "end-card"), Root.panel.visualTree.layout);
            Assert.IsEmpty(problems, shot + "\n" + string.Join("\n", problems));
            settings.targetTexture = null;
            settings.clearColor = false;
            yield return null;
            rt.Release(); Object.Destroy(rt);
        }

        static List<string> Problems(VisualElement card, Rect screen)
        {
            var found = new List<string>();
            if (!Holds(screen, card.worldBound)) found.Add("the card " + card.worldBound + " leaves the screen " + screen);
            var parts = card.Query<VisualElement>().Where(e => HudOverlapTest.Shown(e) && (e is Button || e.ClassListContains("item-slot") || e.ClassListContains("portrait") || e.ClassListContains("end-line__mark")
                || (e is Label l && !string.IsNullOrEmpty(l.text) && !InPortrait(e)))).ToList();
            foreach (var e in parts)
            {
                if (!Holds(card.worldBound, e.worldBound)) found.Add(Name(e) + " " + e.worldBound + " leaves the card " + card.worldBound);
                if (!(e is Label l)) continue;
                bool wraps = l.resolvedStyle.whiteSpace == WhiteSpace.Normal;
                var need = l.MeasureTextSize(l.text, l.contentRect.width, wraps ? VisualElement.MeasureMode.Exactly : VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                if (need.x > l.contentRect.width + 1.5f || need.y > l.contentRect.height + 1.5f) found.Add(Name(e) + " is cut: " + l.contentRect.size + " of " + need);
            }
            for (int i = 0; i < parts.Count; i++)
                for (int k = i + 1; k < parts.Count; k++)
                    if (Shrink(parts[i].worldBound).Overlaps(Shrink(parts[k].worldBound))) found.Add(Name(parts[i]) + " covers " + Name(parts[k]));
            return found;
        }

        static bool InPortrait(VisualElement e)
        {
            for (var p = e; p != null; p = p.parent) if (p.ClassListContains("portrait")) return true;
            return false;
        }

        static bool Holds(Rect outer, Rect r) { return r.xMin >= outer.xMin - 0.5f && r.yMin >= outer.yMin - 0.5f && r.xMax <= outer.xMax + 0.5f && r.yMax <= outer.yMax + 0.5f; }

        static Rect Shrink(Rect r) { return new Rect(r.x + 1f, r.y + 1f, r.width - 2f, r.height - 2f); }

        static string Name(VisualElement e) { return e is Label l ? "\"" + l.text + "\"" : e is Button b ? "the button " + b.text : e.name + "." + string.Join(".", e.GetClasses()); }
    }
}
