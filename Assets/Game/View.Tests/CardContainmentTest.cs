using System.Collections;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Hero-first round (owner's playtest: "some ui elements run out of bounds and cover stats, in the build menus"):
    // at 1366 x 768, 1920 x 1080 and 2560 x 1440, every build-menu card on every tab keeps its children inside its own
    // content box, with the name, the cost row and the description apart from each other and from the hotkey badge,
    // even with the longest building name, the longest description and the largest cost in defs.json on every card.
    // The same holds for the hero cards (tile and need row) and the Hero Shop rows in both views.
    public class CardContainmentTest
    {
        PanelSettings settings;
        RenderTexture into;
        readonly List<string> problems = new List<string>();

        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [TearDown]
        public void PutThePanelBack()
        {
            if (settings != null) settings.targetTexture = null;
            if (into != null) { into.Release(); Object.Destroy(into); }
            settings = null; into = null;
        }

        void Check(bool ok, string what) { if (!ok && problems.Count < 40) problems.Add(what); }

        [UnityTest]
        public IEnumerator EveryCardKeepsItsContentInsideAtThreeSizes()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            settings = hud.GetComponent<UIDocument>().panelSettings;
            var root = hud.Root;
            runner.DebugFastForward(600);
            yield return SimWait.Ticks(runner, 2);
            var d = runner.Match.Defs;

            // The worst case from the defs: the longest name and the largest cost.
            string longest = "", longestDesc = "";
            int most = 0;
            foreach (var bd in d.buildings)
            {
                if (bd.name.Length > longest.Length) longest = bd.name;
                most = Mathf.Max(most, Mathf.Max(bd.costWood, bd.costGold));
            }
            foreach (var l in root.Query<Label>(className: "build-button__desc").ToList()) if (l.text.Length > longestDesc.Length) longestDesc = l.text;
            foreach (var l in root.Query<Label>(className: "build-button__name").ToList()) l.text = longest; // direct test write: worst case
            foreach (var l in root.Query<Label>(className: "build-button__desc").ToList()) l.text = longestDesc;
            foreach (var c in root.Query(className: "build-button__cost").ToList())
                foreach (var l in c.Query<Label>().ToList()) l.text = most.ToString();

            foreach (var size in new[] { new Vector2Int(1366, 768), new Vector2Int(1920, 1080), new Vector2Int(2560, 1440) })
            {
                into = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                settings.targetTexture = into;
                string at = " at " + size.x;
                placement.Select(0);
                hud.State.SetCollapsed(false);
                var tabs = root.Query<Button>(className: "build-tab").ToList();
                Assert.IsNotEmpty(tabs);
                foreach (var tab in tabs)
                {
                    InfoCardControlsTest.Submit(tab);
                    for (int f = 0; f < 3; f++) yield return null;
                    int seen = 0;
                    foreach (var card in root.Query<Button>(className: "build-button").ToList())
                    {
                        if (!Shown(card)) continue;
                        seen++;
                        string where = card.name + " on " + tab.name + at;
                        Inside(card, where);
                        var name = card.Q(className: "build-button__name");
                        var cost = card.Q(className: "build-button__cost");
                        var desc = card.Q(className: "build-button__desc");
                        var key = card.Q(className: "build-button__key");
                        Apart(name, cost, where); Apart(name, desc, where); Apart(cost, desc, where);
                        Apart(key, name, where); Apart(key, cost, where); Apart(key, desc, where);
                    }
                    Check(seen > 0, tab.name + at + " shows its cards");
                }

                // Hero cards: the tile and its need row.
                foreach (var tile in root.Query(className: "roster-tile").ToList())
                    if (Shown(tile) && tile.parent != null && tile.parent.ClassListContains("roster-card")) Inside(tile, tile.name + at);
                foreach (var need in root.Query(className: "roster-need").ToList()) if (Shown(need)) Inside(need, need.name + at);

                // Hero Shop rows, by hero then by item.
                var shop = ShopSystem.BuildingOf(runner.Match.State, 0);
                placement.Select(shop.Id);
                for (int f = 0; f < 3; f++) yield return null;
                InfoCardControlsTest.Submit(root.Q<Button>("shop-view-hero"));
                for (int f = 0; f < 3; f++) yield return null;
                var panel = root.Q("shop-panel").worldBound;
                foreach (var row in root.Query(className: "shop-panel__hero").ToList())
                {
                    if (!Shown(row)) continue;
                    Inside(row, row.name + at);
                    Check(row.worldBound.xMax <= panel.xMax + 1f, row.name + at + " fits the shop panel without scrolling sideways");
                    var path = row.Q(className: "shop-path");
                    if (path != null) Inside(path, path.name + at);
                }
                InfoCardControlsTest.Submit(root.Q<Button>("shop-view-item"));
                for (int f = 0; f < 3; f++) yield return null;
                int items = 0;
                foreach (var cell in root.Query(className: "shop-item").ToList())
                {
                    if (!Shown(cell)) continue;
                    items++;
                    Inside(cell, cell.name + at);
                    Check(cell.worldBound.xMax <= panel.xMax + 1f, cell.name + at + " fits the shop panel without scrolling sideways");
                    Apart(cell.Q(className: "shop-item__name"), cell.Q(className: "shop-item__cost"), cell.name + at);
                }
                Check(items == d.shop.items.Count, "the by-item view shows every recipe" + at + " (" + items + ")");
                InfoCardControlsTest.Submit(root.Q<Button>("shop-view-hero"));
                placement.Select(0);

                settings.targetTexture = null;
                yield return null;
                into.Release(); Object.Destroy(into); into = null;
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
            LogAssert.NoUnexpectedReceived();
        }

        static bool Shown(VisualElement e)
        {
            for (var p = e; p != null; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None) return false;
            return e.worldBound.width >= 1f && e.worldBound.height >= 1f;
        }

        // Each shown child lies inside the card's content box (absolutely placed ones, like the hotkey badge, inside
        // its border).
        void Inside(VisualElement card, string where)
        {
            var b = card.worldBound;
            var st = card.resolvedStyle;
            var border = new Rect(b.x + st.borderLeftWidth, b.y + st.borderTopWidth,
                b.width - st.borderLeftWidth - st.borderRightWidth, b.height - st.borderTopWidth - st.borderBottomWidth);
            var content = new Rect(border.x + st.paddingLeft, border.y + st.paddingTop,
                border.width - st.paddingLeft - st.paddingRight, border.height - st.paddingTop - st.paddingBottom);
            foreach (var child in card.Children())
            {
                if (!Shown(child)) continue;
                var box = child.resolvedStyle.position == Position.Absolute ? border : content;
                var r = child.worldBound;
                Check(r.xMin >= box.xMin - 1f && r.yMin >= box.yMin - 1f && r.xMax <= box.xMax + 1f && r.yMax <= box.yMax + 1f,
                    where + ": " + Describe(child) + " " + r + " leaves " + box);
            }
        }

        void Apart(VisualElement a, VisualElement b, string where)
        {
            if (a == null || b == null || !Shown(a) || !Shown(b)) return;
            var ra = Shrink(a.worldBound); var rb = Shrink(b.worldBound);
            Check(!ra.Overlaps(rb), where + ": " + Describe(a) + " " + a.worldBound + " overlaps " + Describe(b) + " " + b.worldBound);
        }

        static Rect Shrink(Rect r) { return new Rect(r.x + 0.5f, r.y + 0.5f, r.width - 1f, r.height - 1f); }

        static string Describe(VisualElement e)
        {
            string text = e is Label l ? " \"" + l.text + "\"" : "";
            return (string.IsNullOrEmpty(e.name) ? e.GetType().Name : e.name) + "." + string.Join(".", e.GetClasses()) + text;
        }
    }
}
