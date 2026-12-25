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
    /// The end page (EndPage) on the smallest screen, at normal and at the largest texts: however the match ended, its
    /// headline says so, everything on it fits, and nothing is cut or covered. With AOV_TEXT_SHOTS=folder each page is
    /// written there at 1366 x 768.
    /// </summary>
    public class EndPageTest
    {
        PanelSettings settings;
        MatchRunner runner;
        readonly List<string> problems = new List<string>(); // of every page of the test, so one run shows them all

        [SetUp]
        public void AsInTheApp() { MatchWiring.OldGame = false; problems.Clear(); }

        [TearDown]
        public void PutBack()
        {
            MatchWiring.OldGame = true;
            if (settings != null) { settings.targetTexture = null; settings.clearColor = false; settings.scale = 1f; }
            settings = null;
        }

        // A match of the core game up to this tick; the player's town is played by a bot or by nobody.
        IEnumerator Play(MapLayout map, int tick, bool bot)
        {
            yield return MatchScene.Load(map);
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.DebugBotPlaysHuman = bot;
            yield return null;
            runner.DebugFastForward(tick - runner.Match.State.Tick);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator SomebodyNewWhoGivesUpIsToldWhy()
        {
            yield return Play(MapLayout.Badlands, 3050, false);
            runner.Enqueue(new Resign { Player = 0 });
            yield return Page("You gave up at 5:05.", "1-gave-up");
            StringAssert.StartsWith("You never picked a play style.", Tips()[0]);
            Assert.IsEmpty(problems);
        }

        // One match that ends in every way there is, one after the other (direct test writes set it going again).
        [UnityTest, Timeout(600000)]
        public IEnumerator EveryEndHasItsPage()
        {
            yield return Play(MapLayout.Badlands, 7200, true);
            var s = runner.Match.State; var d = runner.Match.Defs;
            int sundown = d.lane.sundownTicks;
            d.lane.sundownTicks = s.Tick + 1;
            var towers = s.Buildings.FindAll(b => b.Hp > 0 && EconSystem.IsLaneTower(d, b));
            var ours = towers.FindAll(b => b.Owner == 0); var theirs = towers.FindAll(b => b.Owner == 1);
            int each = Mathf.Min(ours.Count, theirs.Count), oneMore = ours[0].Hp;
            Assert.GreaterOrEqual(each, 2);
            for (int i = each; i < ours.Count; i++) ours[i].Hp = 0;
            for (int i = each; i < theirs.Count; i++) theirs[i].Hp = 0;
            runner.DebugFastForward(1);
            yield return Page("Sundown: at 12:00 both towns had " + each + " trail towers standing. Health left with the Town Hall: you ", "2-sundown"); // the longest one
            ours[0].Hp = 0;
            Assert.AreEqual("Sundown: at 12:00 you had " + (each - 1) + (each == 2 ? " trail tower" : " trail towers") + " standing, they had " + each + ".", EndPage.Headline(s, d, 0));
            ours[0].Hp = oneMore;

            d.lane.sundownTicks = sundown; s.Lane.Sundown = false; s.Winner = Winner.None;
            yield return null;
            foreach (var b in s.Buildings) if (b.Owner == 1 && d.buildings[b.Def].id == Placement.TownHallId) b.Hp = 0;
            SideStats we = MatchStats.Of(s, 0), they = MatchStats.Of(s, 1); // far ahead in two things, for the fullest page a winner gets
            we.GoldEarned = 2 * they.GoldEarned; we.SoldiersSent = 2 * they.SoldiersSent;
            runner.DebugFastForward(1);
            yield return Page("Their Town Hall fell at 12:00.", "3-won");
            Assert.AreEqual("Victory", Root.Q<Label>("end-title").text);
            Assert.AreEqual("2 1", Root.Query(className: "end-won").ToList().Count + " " + Tips().Count, "two things that won it, one for next time");
            Assert.That(Root.Query(className: "end-line__point").ToList().Count, Is.InRange(1, MatchRecap.MostPoints));
            Assert.AreEqual(8, Root.Q("end-summary-table").childCount, "a head and seven numbers");
            Assert.AreEqual(10, Root.Q("end-page").Query(className: "portrait").ToList().Count, "ten heroes");

            // The pointer rests on an item: its card tells what it is, over the page.
            var item = Root.Q("end-page").Q(className: "item-slot__icon").parent;
            using (var enter = PointerEnterEvent.GetPooled()) { enter.target = item; item.SendEvent(enter); }
            for (float until = Time.realtimeSinceStartup + 2f; !HoverCard.Open && Time.realtimeSinceStartup < until;) yield return null;
            Assert.IsTrue(HoverCard.Open);
            Assert.AreEqual(item.tooltip, HoverCard.Shown.Title);
            var hud = HoverCard.Card.parent;
            Assert.Greater(hud.IndexOf(HoverCard.Card), hud.IndexOf(Root.Q("end-screen")));
            HoverCard.Hide();

            // On the other side's screen, as two people on a network see it.
            Vec2i there = Defence.HallCentre(s, d, 0); // its army stood before our town, as with the new players who lost
            foreach (var u in s.Units) if (u.Owner == 1 && !u.IsHero) u.Pos = there;
            yield return Again(1);
            yield return Page("Your Town Hall fell at 12:00.", "4-lost");
            Assert.AreEqual("Defeat", Root.Q<Label>("end-title").text);
            StringAssert.StartsWith("Your town fell while ", Tips()[0]);
            Assert.IsNull(Root.Q(className: "end-won"));

            // From a save older than the counts: a dash for what nobody counted, no line of time.
            s.Stats.Watched = 0; s.Stats.Moments.Clear();
            yield return Again(0);
            yield return Page("Their Town Hall fell at 12:00.", "5-older-save");
            Assert.IsNull(Root.Q("end-line"));
            Assert.AreEqual(20, Root.Q("end-page").Query<Label>().Where(l => l.text == "–").ToList().Count, "the damage of ten heroes");
            Assert.AreEqual(5, Root.Q("end-summary-table").childCount, "gold and soldiers are left out");

            s.Winner = Winner.Draw;
            Assert.AreEqual("Both towns fell at the same moment, at 12:00.", EndPage.Headline(s, d, 0));
            s.Winner = Winner.Player0; s.Players[1].Resigned = true;
            Assert.AreEqual("They gave up at 12:00.", EndPage.Headline(s, d, 0));
            Assert.AreEqual("You gave up at 12:00.", EndPage.Headline(s, d, 1));
            s.Mission.Spec = new BattleMission { Goal = MissionGoal.Towers }; s.Mission.End = MissionEnd.GoalMet;
            Assert.AreEqual("You reached the goal. The battle took 12:00.", EndPage.Headline(s, d, 0));
            Assert.IsEmpty(problems);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheFinalBattleShowsFiveTowns()
        {
            yield return Play(MapLayout.BlackSpire, 1800, true);
            runner.Enqueue(new Resign { Player = BlackSpire.City });
            yield return Page("The city has fallen.", "6-final-battle");
            Assert.AreEqual(6, Root.Q("end-summary-table").childCount, "a head and five towns");
            Assert.IsEmpty(problems);
        }

        // The end screen of the match as it is now, made anew for this side.
        IEnumerator Again(int me)
        {
            var winner = runner.Match.State.Winner;
            runner.Match.State.Winner = Winner.None; runner.HumanPlayer = me;
            yield return null;
            runner.Match.State.Winner = winner;
        }

        VisualElement Root { get { return Object.FindAnyObjectByType<HudController>().Root; } }

        List<string> Tips() { return Root.Query<Label>(className: "end-tip").ToList().ConvertAll(l => l.text); }

        // Waits for the end screen, checks it on 1366 x 768 and writes its pictures.
        IEnumerator Page(string headline, string shot)
        {
            float giveUp = Time.realtimeSinceStartup + 20f;
            var end = Root.Q("end-screen"); // by its class as well: the style of the page before it goes a frame later
            while ((end.ClassListContains("hidden") || !HudOverlapTest.Shown(end)) && Time.realtimeSinceStartup < giveUp) yield return null;
            settings = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>().panelSettings;
            var rt = new RenderTexture(1366, 768, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt;
            settings.clearColor = true;
            settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            StringAssert.StartsWith(headline, Root.Q<Label>("end-subtitle").text);
            Assert.That(Tips().Count, Is.InRange(1, MatchRecap.MostTips));
            var to = System.Environment.GetEnvironmentVariable("AOV_TEXT_SHOTS");
            foreach (bool large in new[] { false, true })
            {
                settings.scale = large ? 1.25f : 1f; // the largest texts leave 1280 x 720 units
                Root.EnableInClassList("big-text", large);
                for (float until = Time.realtimeSinceStartup + 1.5f; Time.realtimeSinceStartup < until;) yield return null; // the card fades in, the faces are photographed
                string name = "end-" + shot + (large ? "-large" : "");
                if (!string.IsNullOrEmpty(to))
                {
                    Directory.CreateDirectory(to);
                    File.WriteAllBytes(Path.Combine(to, name + ".png"), HudThemeShotsTest.Compose(Camera.main, rt));
                }
                foreach (var p in Problems(Root.Q("end-screen").Q(className: "end-card"), Root.panel.visualTree.layout)) problems.Add(name + ": " + p);
            }
            Root.RemoveFromClassList("big-text");
            settings.scale = 1f;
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
                || (e is Label l && !string.IsNullOrEmpty(l.text)))).ToList();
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

        static bool Holds(Rect outer, Rect r) { return r.xMin >= outer.xMin - 0.5f && r.yMin >= outer.yMin - 0.5f && r.xMax <= outer.xMax + 0.5f && r.yMax <= outer.yMax + 0.5f; }

        static Rect Shrink(Rect r) { return new Rect(r.x + 1f, r.y + 1f, r.width - 2f, r.height - 2f); }

        static string Name(VisualElement e) { return e is Label l ? "\"" + l.text + "\"" : e is Button b ? "the button " + b.text : e.name + "." + string.Join(".", e.GetClasses()); }
    }
}
