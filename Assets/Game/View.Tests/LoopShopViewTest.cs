using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Loop-shop round on screen: pick a build path in the shop, the shop crafts its item, the supply wagon takes it to
    // the hero out in the field, the hero is equipped and the banner says so.
    public class LoopShopViewTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [TearDown]
        public void Unpin() { MatchRunner.PinComps = null; }

        static void Submit(Button b)
        {
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
        }

        [UnityTest]
        public IEnumerator PickAPathItCraftsAndTheWagonEquipsTheHeroInTheField()
        {
            MatchRunner.PinComps = new[] { TeamComps.Classic, TeamComps.Classic };
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var root = Object.FindAnyObjectByType<HudController>().Root;
            var m = runner.Match;
            var s = m.State; var d = m.Defs;
            var sp = ShopSystem.Of(s, 0);
            placement.Select(ShopSystem.BuildingOf(s, 0).Id);
            yield return null; yield return null;

            // A hero and another of its paths whose first item the town can craft at once.
            int pos = -1, path = -1;
            for (int at = 0; at < s.TeamSize && pos < 0; at++)
            {
                var hero = Teams.At(s, 0, sp.Serving[at]);
                for (int k = 0; k < BuildPaths.Count(d, hero.Def); k++)
                    if (k != sp.Path[hero.Slot] && ShopSystem.Blocker(s, d, 0, BuildPaths.Items(s, d, hero.Def, k)[0]) < 0) { pos = at; path = k; break; }
            }
            Assert.GreaterOrEqual(pos, 0, "some hero has a path it can start at once");
            int slot = sp.Serving[pos];
            var h = Teams.At(s, 0, slot);
            string button = "shop-path-" + pos + "-" + path;
            var pick = root.Q<Button>(button);
            Assert.IsNotNull(pick, "the shop shows the hero's paths");
            // Each path row says what its signature does and the building its capstone needs, as the pick's cards do.
            var pathDef = BuildPaths.Get(d, h.Def, path);
            Assert.AreEqual(pathDef.signature.text, root.Q<Label>("shop-path-sig-" + pos + "-" + path).text);
            StringAssert.StartsWith("Needs a " + d.buildings[Signatures.HomeDef(d, pathDef)].name, root.Q<Label>("shop-path-home-" + pos + "-" + path).text);
            Submit(pick);
            yield return SimWait.Ticks(runner, 8); // the panel refreshes every few ticks
            Assert.AreEqual(path, sp.Path[slot], "the picked path is the hero's");
            Assert.IsTrue(root.Q(button).ClassListContains("chosen"), "and shows as chosen");
            int want = ShopSystem.NextWanted(s, d, h, false);

            // Direct test writes: stock, an unlocked recipe and a full purse; the other heroes saving nothing.
            s.Players[0].Wood = s.Players[0].Gold = 3000 * 1000;
            for (int i = 0; i < s.TeamSize; i++) Teams.At(s, 0, i).Purse = i == slot ? 2000 * 1000 : 0;
            runner.Enqueue(new SetWorkers { Player = 0, BuildingId = sp.BuildingId, Count = 3 });
            runner.Enqueue(new SetShopAuto { Player = 0, On = true });

            // Keep the hero out in the field while the shop crafts.
            var field = new Vec2i(s.Map.Width * Geo.Tile / 2, s.Map.Height * Geo.Tile / 2);
            bool shelved = false;
            for (int i = 0; i < 200 && !shelved; i++)
            {
                var u = HeroSystem.HeroUnit(s, h);
                if (u != null) u.Pos = field;
                runner.DebugFastForward(10);
                for (int k = 0; k < sp.Shelf.Count; k++) if (sp.ShelfFor[k] == slot) shelved = true;
                yield return null;
            }
            Assert.IsTrue(shelved, "the shop crafted along the path: " + d.shop.items[want].id);

            int batches = SupplyMoment.Batches;
            var send = root.Q<Button>("shop-send-wagon");
            Assert.IsNotNull(send);
            Submit(send);
            yield return SimWait.Ticks(runner, 2);
            Assert.IsNotNull(sp.Wagon.Cart, "the wagon left the hall");
            int before = h.Items.Count;
            for (int i = 0; i < 300 && h.Items.Count == before; i++)
            {
                var u = HeroSystem.HeroUnit(s, h);
                if (u != null) { u.Pos = field; u.Hp = u.MaxHp; }
                runner.DebugFastForward(5);
                yield return null;
            }
            Assert.Greater(h.Items.Count, before, "the wagon equipped the hero in the field");
            for (int f = 0; f < 4; f++) yield return null;
            Assert.Greater(SupplyMoment.Batches, batches, "the hand-out was seen");
            StringAssert.StartsWith("Supplies delivered: ", SupplyMoment.LastBanner);
            // The banner may wait its turn behind another poster.
            var title = root.Q<Label>("poster-title");
            Assert.IsNotNull(title);
            float giveUp = Time.realtimeSinceStartup + 15f;
            while (!title.text.StartsWith("SUPPLIES DELIVERED") && Time.realtimeSinceStartup < giveUp) yield return null;
            StringAssert.StartsWith("SUPPLIES DELIVERED", title.text, "the banner shows");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
