using System.Collections;
using System.Collections.Generic;
using AgeOfVillages.View.Updates;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>The update line on the title and the switch in Settings, shown with made-up statuses: nothing is asked of any server.</summary>
    public class UpdateMenuTest
    {
        PanelSettings panel;

        [TearDown]
        public void Clear()
        {
            Updater.Shown = null;
            PlayerPrefs.DeleteKey(Updater.AutoKey);
            if (panel != null) { panel.targetTexture = null; panel.clearColor = false; panel = null; }
        }

        static UpdateStatus S(UpdateStep step, GameFolder.Problem problem = GameFolder.Problem.None, GameSystem system = GameSystem.Mac)
        {
            return new UpdateStatus { Step = step, Version = "0.3.0", Newer = "0.3.1", Percent = 40, Problem = problem, System = system };
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator TheLineFitsTheTitleInEveryState()
        {
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null;
            yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var doc = menu.GetComponent<UIDocument>();
            var root = doc.rootVisualElement;
            panel = doc.panelSettings;
            Assert.AreEqual("Version " + Application.version, root.Q<Label>("menu-update-line").text, "a game in the editor only shows its version");
            Assert.AreEqual(UpdateStep.Quiet, Updater.Status.Step);

            var problems = new List<string>();
            var all = new List<UpdateStatus>();
            foreach (UpdateStep step in System.Enum.GetValues(typeof(UpdateStep))) all.Add(S(step));
            all.Add(S(UpdateStep.Blocked, GameFolder.Problem.Mixed, GameSystem.Windows));
            all.Add(S(UpdateStep.Blocked, GameFolder.Problem.ReadOnly, GameSystem.Linux));
            foreach (var size in new[] { new Vector2Int(1920, 1080), new Vector2Int(1366, 768) })
            {
                var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                panel.targetTexture = rt;
                foreach (var s in all)
                {
                    Updater.Shown = s;
                    menu.ShowTitle();
                    for (int f = 0; f < 4; f++) yield return null;
                    string where = s.Step + " " + s.System + " at " + size.x + ": ";
                    var line = root.Q<Label>("menu-update-line");
                    var go = root.Q<Button>("menu-update-go");
                    var side = root.Q("menu-side");
                    Assert.AreEqual(s.Line, line.text);
                    bool shown = go.resolvedStyle.display != DisplayStyle.None;
                    Assert.AreEqual(s.Action != null, shown, where + "the link is there only with something to press");
                    if (shown) Assert.AreEqual(s.Action, go.text);
                    Assert.AreEqual(0, go.childCount, "nothing inside a button with words");
                    foreach (var e in shown ? new VisualElement[] { line, go } : new VisualElement[] { line })
                    {
                        var r = e.worldBound;
                        if (r.width < 8f || r.height < 8f) problems.Add(where + e.name + " has no size " + r);
                        if (r.xMin < side.worldBound.xMin || r.xMax > side.worldBound.xMax + 0.5f || r.yMax > side.worldBound.yMax + 0.5f) problems.Add(where + e.name + " " + r + " leaves the side " + side.worldBound);
                        var t = (TextElement)e;
                        float need = t.MeasureTextSize(t.text, t.contentRect.width, VisualElement.MeasureMode.AtMost, 0, VisualElement.MeasureMode.Undefined).y;
                        if (need > t.contentRect.height + 1f) problems.Add(where + e.name + " is cut off");
                    }
                    if (shown && line.worldBound.Overlaps(go.worldBound)) problems.Add(where + "the words and the link overlap");
                    var quit = root.Q<Button>("menu-quit").worldBound;
                    if (quit.Overlaps(line.worldBound)) problems.Add(where + "over the menu");
                }
                panel.targetTexture = null;
                yield return null;
                rt.Release();
                Object.Destroy(rt);
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
            Updater.Shown = S(UpdateStep.Downloading);
            menu.ShowTitle();
            yield return null;
            Updater.Shown = S(UpdateStep.Ready);
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.AreEqual("0.3.1 is ready:", root.Q<Label>("menu-update-line").text, "the line follows by itself");
            Updater.Press(); // nothing is behind the made-up status: nothing happens
            Updater.Tick();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheSwitchIsOnByDefaultAndKept()
        {
            PlayerPrefs.DeleteKey(Updater.AutoKey);
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null;
            yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.ShowSettings();
            yield return null;
            var b = menu.GetComponent<UIDocument>().rootVisualElement.Q<Button>("settings-update-toggle");
            Assert.AreEqual("On", b.text);
            Assert.IsTrue(Updater.Auto);
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
            yield return null;
            Assert.IsFalse(Updater.Auto);
            Assert.AreEqual("Off", b.text);
        }
    }
}
