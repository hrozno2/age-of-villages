using System.Collections;
using System.Collections.Generic;
using System.IO;
using AgeOfVillages.Sim.Campaign;
using AgeOfVillages.View.Cine;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>The campaign's spoken scenes: the script is whole for every nation, the prologue opens a campaign, lines type, go on and skip, and the journal plays them again.</summary>
    public class CampaignSceneTest
    {
        static readonly string[] Nations = { "compact", "saints", "kin", "dominion" };
        static readonly HashSet<string> Places = new HashSet<string> { "harbour", "camp", "peaks", "ice", "tree", "wall", "spire", "table", "waste", "beacon" };
        PanelSettings settings;

        [TearDown]
        public void PutBack()
        {
            CineSettings.ForceAuto = null;
            if (settings != null) settings.targetTexture = null;
            settings = null;
            CampaignSaveSystem.Delete();
        }

        [Test]
        public void EverySceneHasWordsForEveryNation()
        {
            var script = CampaignSceneScript.Load();
            Assert.Greater(script.Scenes.Count, 20);
            foreach (var scene in script.Scenes.Values)
            {
                Assert.IsTrue(Places.Contains(scene.Place), scene.Id + " is set nowhere: " + scene.Place);
                Assert.IsNotEmpty(scene.Title, scene.Id);
                foreach (var raw in scene.Raw)
                {
                    string who = raw.Substring(0, raw.IndexOf('|')).Split('@', '!')[0];
                    Assert.IsTrue(who == "me" || script.Cast.ContainsKey(who), scene.Id + " has an unknown speaker: " + who);
                }
                foreach (var n in Nations)
                {
                    if (scene.Id == "sworn." + n || scene.Id == "taken." + n) continue; // a nation never unites with itself
                    var lines = script.Lines(scene.Id, n);
                    Assert.GreaterOrEqual(lines.Count, 2, scene.Id + " for " + n);
                    foreach (var l in lines)
                    {
                        Assert.IsNotNull(l.Who, scene.Id + " for " + n);
                        Assert.IsNotEmpty(l.Words, scene.Id + " for " + n);
                        Assert.LessOrEqual(l.Words.Length, 230, scene.Id + ": a line too long for the box");
                    }
                }
            }
            var defs = CampaignDefs.Parse(Resources.Load<TextAsset>("campaign").text);
            foreach (var n in Nations) { Assert.IsTrue(script.Has("sworn." + n)); Assert.IsTrue(script.Has("taken." + n)); }
            foreach (var t in script.Scenes.Keys)
                if (t.StartsWith("find."))
                    Assert.IsTrue(defs.Territories.Exists(x => x.Id == t.Substring(5)), t + " names no region");
        }

        IEnumerator OpenMap()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            CampaignSaveSystem.Delete();
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null;
            yield return null;
            menu = Object.FindAnyObjectByType<MainMenu>();
            menu.ShowCampaign();
            screen = (CampaignScreen)menu.Campaign;
        }

        void Press(string name)
        {
            var b = menu.GetComponent<UIDocument>().rootVisualElement.Q<Button>(name);
            Assert.IsNotNull(b, name);
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
        }

        MainMenu menu;
        CampaignScreen screen;

        [UnityTest, Timeout(300000)]
        public IEnumerator ThePrologueOpensACampaignAndTheJournalPlaysItAgain()
        {
            yield return OpenMap();
            CineSettings.ForceAuto = true;
            screen.StartNew("compact", 5);
            yield return null;
            Assert.AreEqual("prologue", screen.ScenePlaying);
            var p = screen.ScenePlayer;
            Assert.IsTrue(p.Typing, "the first line types");
            p.Next();
            Assert.IsFalse(p.Typing, "one press finishes the line");
            Assert.AreEqual(0, p.Line);
            p.Next();
            Assert.AreEqual(1, p.Line, "the next press goes on");
            for (int i = 0; i < 200 && screen.ScenePlaying != null; i++) p.Next();
            Assert.IsNull(screen.ScenePlaying, "the scene ends after its last line");
            Assert.IsNull(CampaignScenePlayer.Active, "and gives the keys back");

            CineSettings.ForceAuto = null;
            Press("campaign-journal");
            yield return null;
            var watch = menu.GetComponent<UIDocument>().rootVisualElement.Q<Button>("campaign-watch-prologue");
            Assert.IsNotNull(watch, "the journal offers the prologue again");
            Press("campaign-watch-prologue");
            Assert.AreEqual("prologue", screen.ScenePlaying);
            screen.ScenePlayer.Skip();
            Assert.IsNull(screen.ScenePlaying, "Skip ends it");
            menu.ShowTitle();
        }

        // Plays every scene; the words stay in the box at the smallest and the widest screen. With AOV_TEXT_SHOTS=<folder>
        // one picture per scene is written there, and one of every speaker.
        [UnityTest, Timeout(900000)]
        public IEnumerator EverySceneFitsItsBox()
        {
            yield return OpenMap();
            screen.StartNew("compact", 5);
            yield return null;
            var doc = menu.GetComponent<UIDocument>();
            settings = doc.panelSettings;
            string folder = System.Environment.GetEnvironmentVariable("AOV_TEXT_SHOTS");
            var problems = new List<string>();
            var drawn = new HashSet<string>();
            var sizes = string.IsNullOrEmpty(folder)
                ? new[] { new Vector2Int(1280, 720), new Vector2Int(3440, 1440) }
                : new[] { new Vector2Int(1600, 900), new Vector2Int(1280, 720), new Vector2Int(3440, 1440) };
            for (int z = 0; z < sizes.Length; z++)
            {
                var rt = new RenderTexture(sizes[z].x, sizes[z].y, 24, RenderTextureFormat.ARGB32);
                settings.targetTexture = rt;
                for (int f = 0; f < 4; f++) yield return null;
                foreach (var id in new List<string>(CampaignSceneScript.Load().Scenes.Keys))
                {
                    if (id == "sworn.compact" || id == "taken.compact") continue;
                    Assert.IsTrue(screen.WatchScene(id), id);
                    var p = screen.ScenePlayer;
                    int shots = 0;
                    while (screen.ScenePlayer == p)
                    {
                        if (p.Typing) p.Next();
                        yield return null;
                        yield return null;
                        var words = p.Q<Label>("campaign-scene-words");
                        var box = p.Q("campaign-scene-box").worldBound;
                        float tall = words.MeasureTextSize(words.text, words.contentRect.width, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined).y;
                        if (tall > words.contentRect.height + 1f) problems.Add(sizes[z] + " " + id + " line " + p.Line + " is " + tall + " tall in " + words.contentRect.height);
                        if (box.xMax > p.worldBound.xMax + 1f || box.yMax > p.worldBound.yMax + 1f) problems.Add(sizes[z] + " " + id + " box leaves the screen");
                        string who = p.Q<Label>("campaign-scene-name").text;
                        bool wanted = z == 0 ? (p.Line == 1 && shots == 0) || drawn.Add(who) : p.Line == 1 && (id == "prologue" || id == "story.hags");
                        if (!string.IsNullOrEmpty(folder) && wanted)
                        {
                            shots++;
                            for (float until = Time.realtimeSinceStartup + 0.8f; Time.realtimeSinceStartup < until;) yield return null;
                            Shot(rt, folder, sizes[z].x + "-" + id + "-" + p.Line);
                        }
                        p.Next();
                    }
                }
                settings.targetTexture = null;
                rt.Release();
                Object.DestroyImmediate(rt);
            }
            menu.ShowTitle();
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        static void Shot(RenderTexture rt, string folder, string name)
        {
            Directory.CreateDirectory(folder);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), t.EncodeToPNG());
            Object.DestroyImmediate(t);
        }
    }
}
