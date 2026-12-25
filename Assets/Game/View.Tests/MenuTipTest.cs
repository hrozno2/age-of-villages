using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The menus' hover card: the keyboard's ring opens it as the pointer does, it goes when the ring moves on or the
    // screen changes, and for every thing that has one on the skirmish screens it stands inside the window, beside
    // its thing and never over it.
    public class MenuTipTest
    {
        [UnityTest, Timeout(240000)]
        public IEnumerator TheHoverCardFollowsTheRingAndStaysOffItsThing()
        {
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            for (int f = 0; f < 10; f++) yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var root = menu.GetComponent<UIDocument>().rootVisualElement;
            var tip = menu.Tip;
            Assert.IsFalse(tip.Open, "nothing explains itself before it is asked");

            menu.ShowPeople();
            yield return Wait(0.4f);
            Assert.IsFalse(tip.Open, "opening a screen opens no hover card");
            Open(root, "setup-more"); // the people page explains itself; only the fog and the network game have hover cards
            for (int i = 0; i < 40 && !tip.Open; i++) { menu.Nav.Step(1); yield return Wait(0.25f); }
            Assert.IsTrue(tip.Open, "the ring opens the hover card");
            Assert.AreSame(menu.Nav.Current, tip.Anchor, "and it belongs to the thing under the ring");

            var problems = new List<string>();
            int seen = 0;
            foreach (var show in new System.Action[] { menu.ShowPeople, () => Open(root, "setup-more"), menu.ShowSettings })
            {
                show();
                yield return Wait(0.4f);
                Assert.IsFalse(tip.Open, "a new screen puts the old hover card away");
                var things = root.Query<Button>().ToList();
                foreach (var b in things)
                {
                    if (!MenuTip.Has(b) || !Seen(b)) continue;
                    tip.Show(b);
                    yield return Wait(0.06f);
                    seen++;
                    var c = tip.Card.worldBound; var a = b.worldBound; var w = root.worldBound;
                    if (!tip.Open) { problems.Add(b.name + ": no card"); continue; }
                    if (c.xMin < w.xMin - 1 || c.yMin < w.yMin - 1 || c.xMax > w.xMax + 1 || c.yMax > w.yMax + 1) problems.Add(b.name + ": the card leaves the screen " + c);
                    if (c.xMin < a.xMax - 1 && c.xMax > a.xMin + 1 && c.yMin < a.yMax - 1 && c.yMax > a.yMin + 1) problems.Add(b.name + ": the card covers its own thing");
                }
                tip.Hide();
            }
            Assert.Greater(seen, 3, "the fog, the network game and the settings explain themselves");
            Assert.IsEmpty(problems, string.Join("\n", problems));
            menu.ShowTitle();
        }

        static void Open(VisualElement root, string button) { using (var e = NavigationSubmitEvent.GetPooled()) { var b = root.Q<Button>(button); e.target = b; b.SendEvent(e); } }

        // In a scroll list a thing may be scrolled out of sight: the pointer cannot reach it there.
        static bool Seen(VisualElement b)
        {
            for (var p = b; p != null; p = p.parent)
            {
                if (p.resolvedStyle.display == DisplayStyle.None) return false;
                if (p is ScrollView s && !s.contentViewport.worldBound.Contains(b.worldBound.center)) return false;
            }
            return b.worldBound.width > 1f;
        }

        static IEnumerator Wait(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            for (int f = 0; f < 3 || Time.realtimeSinceStartup < until; f++) yield return null;
        }
    }
}
