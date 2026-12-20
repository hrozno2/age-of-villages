using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    public class BuildBarTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        PanelSettings settings;
        RenderTexture into;

        [TearDown]
        public void PutThePanelBack()
        {
            if (settings != null) settings.targetTexture = null;
            if (into != null) { into.Release(); Object.Destroy(into); }
            settings = null; into = null;
        }

        static void Submit(VisualElement target)
        {
            using (var e = NavigationSubmitEvent.GetPooled())
            {
                e.target = target;
                target.SendEvent(e);
            }
        }

        static string[] Visible(VisualElement root)
        {
            var list = new System.Collections.Generic.List<string>();
            foreach (var b in root.Q("build-buttons").Query<Button>().ToList())
                if (b.resolvedStyle.display == DisplayStyle.Flex) list.Add(b.name);
            return list.ToArray();
        }

        [UnityTest]
        public IEnumerator TabsShowTheirBuildingsNumberedFromOne()
        {
            yield return MatchScene.Load(); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var root = hud.Root;
            var d = runner.Match.Defs;
            // UI declutter round: at a real screen size (the buttons now share a dock narrower than five of them,
            // as the test runner's small window is, instead of running past it).
            settings = hud.GetComponent<UIDocument>().panelSettings;
            into = new RenderTexture(1366, 768, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = into;
            yield return null; yield return null;

            var tabs = root.Q("build-tabs").Query<Button>().ToList();
            Assert.AreEqual(4, tabs.Count);
            string[] names = { "Town", "Economy", "Military", "Defence" };
            for (int t = 0; t < 4; t++)
            {
                Assert.AreEqual(names[t], tabs[t].Q<Label>(className: "build-tab__name").text);
                Assert.AreEqual("F" + (t + 1), tabs[t].Q<Label>(className: "build-tab__key").text);
            }

            Assert.AreEqual(0, hud.BuildBar.Tab, "Town is open at the start");
            // The Freight Depot only for a Supply Line town (PeoplesSystem.Offered), at the end of the Town tab.
            var town = new System.Collections.Generic.List<string> { "build-house", "build-saloon", "build-market" };
            if (PeoplesSystem.Offered(runner.Match.State, d, runner.HumanPlayer, DefIndex.Building(d, "freightdepot"))) town.Add("build-freightdepot");
            CollectionAssert.AreEqual(town, Visible(root));

            // Each card's building is photographed once, one a frame, in the match's first seconds.
            for (int f = 0; f < 120 && BuildingPictures.Left > 0; f++) yield return null;
            Assert.AreEqual(0, BuildingPictures.Left, "pictures still to take");
            var house = root.Q<Button>("build-house").Q<Image>(className: BuildingPictures.PictureClass);
            Assert.IsNotNull(house, "the House card shows the house");
            Assert.IsNotNull(house.image);

            Submit(tabs[2]);
            yield return null;
            Assert.AreEqual(2, hud.BuildBar.Tab);
            var military = new[] { "build-sheriff", "build-range", "build-stable", "build-teslaworkshop", "build-smithy" };
            CollectionAssert.AreEqual(military, Visible(root));
            for (int i = 0; i < military.Length; i++)
            {
                var button = root.Q<Button>(military[i]);
                Assert.AreEqual((i + 1).ToString(), button.Q<Label>(className: "build-button__key").text, military[i]);
                var name = button.Q<Label>(className: "build-button__name");
                var def = d.buildings[DefIndex.Building(d, military[i].Substring(6))];
                Assert.AreEqual(def.name, name.text);
                // Match screen redesign: a picture, a price and a key; the name shows while there is room for it.
                Assert.IsNotNull(button.Q<DrawnIcon>(), military[i] + " has its picture");
                if (name.resolvedStyle.display == DisplayStyle.None) continue;
                // Untruncated: the label is as wide as its text needs.
                var needed = name.MeasureTextSize(name.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                Assert.GreaterOrEqual(name.contentRect.width + 0.5f, needed.x, military[i] + " name fits");
                Assert.IsNotEmpty(button.Q<Label>(className: "build-button__desc").text);
            }
            Assert.AreEqual(DisplayStyle.None, root.Q<Button>("build-house").resolvedStyle.display, "Town's buttons are hidden");

            // A click on a Military button starts placing that building.
            runner.Match.State.Players[0].Wood = 1000000; // direct test write: affordable
            runner.Match.State.Players[0].Gold = 1000000;
            yield return null;
            Submit(root.Q<Button>("build-stable"));
            yield return null;
            Assert.IsTrue(placement.Active);
            Assert.AreEqual(DefIndex.Building(d, "stable"), placement.Def);
            placement.Cancel();

            hud.BuildBar.SelectTab(3);
            yield return null;
            CollectionAssert.AreEqual(new[] { "build-watchtower" }, Visible(root));
            Assert.IsNull(root.Q<Button>("build-outertower"), "lane towers are not on the bar");
            Assert.IsNull(root.Q<Button>("build-innertower"), "lane towers are not on the bar");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TheBarFitsAt1280()
        {
            yield return MatchScene.Load(); yield return SimWait.SceneStarted();
            var hud = Object.FindAnyObjectByType<HudController>();
            var root = hud.Root;
            // The panel scales to a 1600-wide reference at 16:9 (1280 x 720 included); the widest tab must fit in it.
            float panelWidth = root.panel.visualTree.layout.width;
            for (int t = 0; t < 4; t++)
            {
                hud.BuildBar.SelectTab(t);
                yield return null;
                var bar = root.Q("build-bar");
                Assert.LessOrEqual(bar.worldBound.xMax, panelWidth, "tab " + t + " fits");
            }
            LogAssert.NoUnexpectedReceived();
        }
    }
}
