using System.Collections;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The shop, the items and the hero's card after the first new-player match of 24 December: who gets an item and what is
    /// on its way, why the shop is shut or waits, what a hero does and why. Pictures "shopwords-*" at 1366x768, beside
    /// CoreHudTest's.
    /// </summary>
    public class ShopWordsTest
    {
        readonly CoreHudTest core = new CoreHudTest();
        [SetUp] public void ForgetSetupPicks() { core.ForgetSetupPicks(); }
        [TearDown] public void PutThingsBack() { core.PutThingsBack(); }

        static MatchSession Session()
        {
            var ses = new MatchSession(MapLayout.Badlands, 1, 5, 0, DefsLoader.Load(), houseRules: "stream") { EnemyBotOff = true };
            for (int i = 0; i < 3; i++) ses.Step();
            return ses;
        }

        static string Short(Match m, int slot) { return HeroNeeds.Name(m.State, m.Defs, 0, slot); }

        [Test]
        public void AHeroSaysWhatHeDoesAndWhy()
        {
            var m = Session().Match;
            var s = m.State; var d = m.Defs;
            var h = Teams.At(s, 0, 0); var u = HeroSystem.HeroUnit(s, h); var t = TeamSystem.Of(s, h); var g = SupportSystem.Of(s, h);
            var home = Defence.HallCentre(s, d, 0);
            Vec2i Half(int lane) { var w = s.Map.Lanes[lane].Waypoints; return Geo.TileCenter(w[w.Length / 2]); }
            void Says(string words, HeroMode mode) { h.Mode = mode; Assert.AreEqual(words, HeroDoing.Line(s, d, h)); }

            h.Lane = 0; u.Pos = home; t.BlockedBy = t.FollowId = 0;
            Says("Heading out to the North trail.", HeroMode.Lane);
            Says("Fighting in your town.", HeroMode.Fight);
            u.Pos = Half(0);
            Says("On the North trail, heading for the enemy.", HeroMode.Lane);
            Says("Fighting on the North trail.", HeroMode.Fight);
            Says("Hunting monsters near the North trail.", HeroMode.Jungle);
            t.WalkTo = Half(2);
            Says("Going to help on the South trail.", HeroMode.Rotate);

            // Home again: for what he lacks.
            u.Hp = u.MaxHp / 4;
            Says("Going home for health.", HeroMode.Retreat);
            Says("Resting at home: health fills up fast there.", HeroMode.Heal);
            g.Grit = 0;
            Says("Going home for health and mana.", HeroMode.Recall);
            Says("Resting at home: health and mana fill up fast there.", HeroMode.Heal);
            u.Hp = u.MaxHp;
            Says("Going home for mana.", HeroMode.Retreat);
            Says("Resting at home: mana fills up fast there.", HeroMode.Heal);
            g.Grit = SupportSystem.GritMax(s, d, h);

            // At a tower he does not go under alone, with and without soldiers; and with nothing to do of his own.
            t.BlockedBy = s.Buildings.First(b => b.Owner == 1).Id; t.WalkTo = u.Pos;
            Says("Waiting for soldiers on the North trail: the tower is too strong alone.", HeroMode.Group);
            var soldier = new Unit { Id = 987654, Owner = 0, Def = DefIndex.Unit(d, "deputy"), Lane = 0, Pos = u.Pos, Hp = 100, MaxHp = 100 };
            s.Units.Add(soldier);
            t.FollowId = soldier.Id;
            Says("With the soldiers on the North trail: the tower is too strong alone.", HeroMode.Group);
            soldier.Pos = Half(2); // far away, on another trail
            Says("On the way to the soldiers on the South trail.", HeroMode.Group);
            t.BlockedBy = 0; t.FollowId = Teams.At(s, 0, 1).UnitId;
            Says("Riding with the " + Short(m, 1) + ": no trail needs help now.", HeroMode.Group);

            // The town under attack: all who come home say so ("All five of my champs stand in the base doing nothing").
            int hall = s.Buildings.First(b => b.Owner == 0 && d.buildings[b.Def].id == Placement.TownHallId).Id;
            s.Units.Add(new Unit { Id = 990000, Owner = 1, Def = DefIndex.Unit(d, "deputy"), Lane = 1, Pos = home, Hp = 100, MaxHp = 100, TargetEntityId = hall });
            t.FollowId = 0; t.WalkTo = home;
            foreach (var mode in new[] { HeroMode.Group, HeroMode.Defend, HeroMode.Recall }) Says("Guarding your town: it is under attack.", mode);

            h.UnitId = 0; h.RespawnTicks = 121;
            Says("Down: back in 13 s.", HeroMode.Dead);
            s.HouseRules.Jailed.Add(new Jailed { Hero = h.Index });
            Says("In the enemy's Jail: out in 13 s, or when friends get there.", HeroMode.Dead);
        }

        [Test]
        public void ARowSaysWhatIsOnItsWayAndAnItemWhoGetsIt()
        {
            var ses = Session();
            var m = ses.Match;
            var s = m.State; var d = m.Defs;
            var h = Teams.At(s, 0, 0);
            var sp = ShopSystem.Of(s, 0);
            sp.Auto = false;
            var open = HeroNeeds.Of(s, d, h);
            Assert.AreEqual(NeedKind.Item, open.Kind);
            Assert.AreEqual("The shop opens when your town has 12 people", HeroNeeds.Blocked(s, d, 0, open));
            s.Players[0].Population = d.shop.botStaffPopulation;
            s.Players[0].Gold = 9000000;
            ses.Enqueue(new PickBuild { Player = 0, Build = 0 });
            ses.Step();

            // His next item is his; the same item is not made for him while another hero is in front.
            int next = ShopSystem.NextWanted(s, d, h, false);
            var others = Enumerable.Range(1, 4).Select(k => Teams.At(s, 0, k)).ToList();
            foreach (var o in others) o.Items.AddRange(StreamItems.Goals(s, d, o));
            Assert.AreEqual("For the " + Short(m, 0), HeroNeeds.WhoGets(s, d, 0, next));
            Assert.AreEqual("", HeroNeeds.Blocked(s, d, 0, HeroNeeds.Of(s, d, h)));
            Assert.AreEqual("The next one is for the " + Short(m, 0), HeroNeeds.Blocked(s, d, 0, new HeroNeed { Kind = NeedKind.Item, Subject = next, Slot = 3 }));
            s.Players[0].Gold = 0;
            StringAssert.IsMatch("^Needs [0-9]+ more gold$", HeroNeeds.Blocked(s, d, 0, HeroNeeds.Of(s, d, h)));
            s.Players[0].Gold = 9000000;

            // Made, ready, on the wagon: his row says so and asks for nothing; nobody else needs a second one.
            string label = d.shop.items[next].Label;
            Assert.AreEqual("", HeroNeeds.Coming(s, d, h, out int coming));
            ses.Enqueue(new QueueCraft { Player = 0, Item = next });
            ses.Step();
            Assert.AreEqual("Being made: " + label, HeroNeeds.Coming(s, d, h, out coming));
            Assert.AreEqual(next, coming);
            Assert.AreEqual(NeedKind.None, HeroNeeds.Of(s, d, h).Kind);
            Assert.AreEqual("Nobody needs this now", HeroNeeds.WhoGets(s, d, 0, next));
            Assert.AreEqual("Nobody needs this now", HeroNeeds.Blocked(s, d, 0, new HeroNeed { Kind = NeedKind.Item, Subject = next })); // as the shop asks for each hero
            sp.Queue.Clear(); sp.QueueFor.Clear();
            sp.Shelf.Add(next); sp.ShelfFor.Add(0); sp.ShelfAt.Add(s.Tick); sp.ShelfIdle.Add(0);
            Assert.AreEqual("On its way: " + label, HeroNeeds.Coming(s, d, h, out _));
            sp.Shelf.Clear(); sp.ShelfFor.Clear(); sp.ShelfAt.Clear(); sp.ShelfIdle.Clear();
            sp.Wagon.Cart = new Wagon();
            sp.Wagon.Cart.Items.Add(next); sp.Wagon.Cart.For.Add(0);
            Assert.AreEqual("On its way: " + label, HeroNeeds.Coming(s, d, h, out _));
            Assert.AreEqual(NeedKind.None, HeroNeeds.Of(s, d, h).Kind);
        }

        // Every visible word of this part at least 13 px and drawn whole, with the screen laid out at 1366x768.
        public static IEnumerator ReadsWhole(UIDocument doc, string part)
        {
            var rt = new RenderTexture(1366, 768, 24);
            doc.panelSettings.targetTexture = rt;
            for (int f = 0; f < 8; f++) yield return null;
            string bad = "";
            try
            {
                var box = doc.rootVisualElement.Q(part);
                var screen = box.panel.visualTree.worldBound;
                if (box.worldBound.yMax > screen.yMax + 0.5f || box.worldBound.yMin < screen.yMin - 0.5f) bad += "\nleaves the screen: " + box.worldBound;
                foreach (var t in box.Query<TextElement>().ToList())
                {
                    if (string.IsNullOrEmpty(t.text) || !HudOverlapTest.Shown(t)) continue;
                    var c = t.contentRect;
                    bool wraps = t.resolvedStyle.whiteSpace == WhiteSpace.Normal;
                    var need = t.MeasureTextSize(t.text, wraps ? c.width : 0f, wraps ? VisualElement.MeasureMode.Exactly : VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
                    if (t.resolvedStyle.fontSize < 12.9f) bad += "\nsmall (" + t.resolvedStyle.fontSize + "): " + t.text;
                    if (need.x > c.width + 1.5f || need.y > c.height + 1.5f) bad += "\ncut (" + need + " in " + c.size + "): " + t.text;
                    if (t.worldBound.yMax > box.worldBound.yMax + 0.5f) bad += "\nunder the panel's foot: " + t.text;
                }
            }
            finally { doc.panelSettings.targetTexture = null; rt.Release(); Object.Destroy(rt); }
            yield return null;
            Assert.IsEmpty(bad, part);
        }

        // The card that opens while the pointer rests on this, as a picture, and its words read like a panel's.
        static IEnumerator Hover(UIDocument doc, string over, string name)
        {
            var rt = new RenderTexture(1366, 768, 24);
            doc.panelSettings.targetTexture = rt; // the card is placed for the size it is pictured at
            for (int f = 0; f < 6; f++) yield return null;
            var target = doc.rootVisualElement.Q(over);
            using (var enter = PointerEnterEvent.GetPooled()) { enter.target = target; target.SendEvent(enter); }
            yield return new WaitForSecondsRealtime(0.5f);
            yield return CoreHudTest.Shot(doc, "shopwords-" + name, 1366, 768);
            rt.Release(); Object.Destroy(rt);
            Assert.IsTrue(HoverCard.Open, over);
            yield return ReadsWhole(doc, "hover-card");
            HoverCard.Hide();
        }

        static string Said(string part) { return Enumerable.Range(0, EventFeed.Current.Count).Select(i => EventFeed.Current.TextOf(i)).FirstOrDefault(t => t.Contains(part)); }

        [UnityTest, Timeout(500000)]
        public IEnumerator TheShopSaysWhenItOpensWhoGetsAnItemAndWhatItWaitsFor()
        {
            yield return CoreHudTest.StartCoreGame();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            yield return SimWait.Ticks(runner, 3); // the shop stands
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var hud = Object.FindAnyObjectByType<HudController>();
            var root = hud.Root;
            var doc = hud.GetComponent<UIDocument>();
            var place = Object.FindAnyObjectByType<PlacementController>();
            var p = s.Players[me];
            var sp = ShopSystem.Of(s, me);
            var prizes = s.HouseRules.Spoils[me];
            string Text(string name) { return root.Q<Label>(name).text; }
            IEnumerator Look(string name, string part) { yield return CoreHudTest.Shot(doc, "shopwords-" + name, 1366, 768); yield return ReadsWhole(doc, part); }
            Object.FindAnyObjectByType<RtsCamera>().LookAt(WorldSpace.FromMilli(Geo.TileCenter(s.Map.TownHalls[me])), 26f);

            // Shut: nothing started and nothing to press, and it says when it opens.
            prizes.Stock[0] = 1;
            place.Select(ShopSystem.BuildingOf(s, me).Id);
            yield return SimWait.Ticks(runner, 12);
            Assert.AreEqual(0, sp.Queue.Count, "nothing ordered by itself");
            StringAssert.StartsWith("Opens when your town has 12 people (now ", Text("shop-status"));
            Assert.IsFalse(root.Q<Button>("shop-make").enabledSelf);
            Assert.AreEqual("The shop opens when your town has 12 people", Text("shop-page-why"));
            Assert.IsFalse(root.Q<Button>("brew-0-0").enabledSelf);
            Assert.IsNotNull(root.Q("shop-spoils").Query<Label>().ToList().Find(l => l.text.EndsWith(" seconds. The shop opens when your town has 12 people.")));
            StringAssert.StartsWith("Pick your play style first", Text("shop-how"));
            yield return Look("shut", "shop-panel");

            // Open: what comes next and what it waits for. The items stay where they are when a prize, a brew or a ready item shows.
            prizes.Stock[0] = 0;
            p.Population = d.shop.botStaffPopulation; p.Gold = 40000;
            yield return SimWait.Ticks(runner, 12);
            StringAssert.IsMatch("^Next: .+ for the .+, as soon as your town has [0-9]+ gold$", Text("shop-auto-next"));
            var first = root.Q("shop-list");
            float top = first.worldBound.yMin;
            runner.Enqueue(new PickBuild { Player = me, Build = 0 });
            p.Gold = 3000000;
            yield return SimWait.Ticks(runner, 22);
            sp.Auto = false;
            CoreHudTest.Click(root.Q<Button>("shop-all-items"));
            Assert.AreEqual(d.shop.autoQueueLimit, sp.Queue.Count);
            Assert.IsNotNull(root.Q("shop-queue").Query<Label>().ToList().Find(l => l.text.StartsWith("Making now: ") && l.text.Contains(" for the ")));
            sp.Queue[0] = Enumerable.Range(0, d.shop.items.Count).OrderByDescending(i => d.shop.items[i].Label.Length).First();
            yield return SimWait.Ticks(runner, 6);
            Assert.AreEqual(top, first.worldBound.yMin, 0.6f, "nor for the longest name");
            int slot = Enumerable.Range(0, s.TeamSize).First(k => ShopSystem.Pending(sp, k) == 0);
            var hero = Teams.At(s, me, slot);
            int next = ShopSystem.NextWanted(s, d, hero, false);
            CoreHudTest.Click(root.Q<Button>("shop-item-" + d.shop.items[next].id));
            yield return SimWait.Ticks(runner, 2);
            Assert.AreEqual("Make", root.Q<Button>("shop-make").text);
            StringAssert.StartsWith("For the ", Text("shop-page-who"));
            prizes.Stock[0] = 1; prizes.Brew = 1; prizes.BrewFor = 0; prizes.BrewTicks = 600;
            sp.Wagon.Cooldown = 9000;
            HeroSystem.HeroUnit(s, hero).Pos = Geo.TileCenter(s.Map.Lanes[1].Waypoints[s.Map.Lanes[1].Waypoints.Length / 2]);
            sp.Shelf.Add(next); sp.ShelfFor.Add(slot); sp.ShelfAt.Add(s.Tick); sp.ShelfIdle.Add(0);
            yield return SimWait.Ticks(runner, 6);
            Assert.IsTrue(HudOverlapTest.Shown(root.Q("shelf-strip")));
            Assert.AreEqual("Ready", Text("shelf-strip-count"));
            Assert.AreEqual("Waiting for a hero to come home, or for the wagon", Text("shelf-strip-line"));
            Assert.AreEqual(top, first.worldBound.yMin, 0.6f, "the items did not move");
            yield return Look("open", "shop-panel");

            // What nobody needs says so; thrown out, the news names it with the gold that came back.
            sp.Queue.Clear(); sp.QueueFor.Clear(); sp.Shelf.Clear(); sp.ShelfFor.Clear(); sp.ShelfAt.Clear(); sp.ShelfIdle.Clear();
            var had = s.Heroes.Where(h => h.Owner == me).ToDictionary(h => h, h => h.Items.ToList());
            foreach (var h in had.Keys) { var goals = StreamItems.Goals(s, d, h); h.Items.Clear(); h.Items.AddRange(goals.Where(i => i == goals[0] || d.shop.items[i].tier == 3)); }
            yield return SimWait.Ticks(runner, 6);
            Assert.AreEqual("Nobody needs this now", Text("shop-page-who"));
            sp.Shelf.Add(next); sp.ShelfFor.Add(-1); sp.ShelfAt.Add(s.Tick); sp.ShelfIdle.Add(d.shop.scrapTicks);
            yield return SimWait.Ticks(runner, 4);
            StringAssert.IsMatch("^Thrown out, no hero needed it: .+\\. [1-9][0-9]* gold came back$", Said("Thrown out"));
            yield return SimWait.Ticks(runner, 6);
            StringAssert.StartsWith("Broken up, no hero needed it: ", Text("shop-how"));
            foreach (var h in had) { h.Key.Items.Clear(); h.Key.Items.AddRange(h.Value); }

            // The Town Hall in line: its card, the board, the next step and the shop all say so, and a second press takes it out.
            p.Wood = 9000000;
            foreach (var id in new[] { "sheriff", "homestead", "lumbercamp", "mine", "house", "house" }) HudOverlapTest.Put(runner.Match, id);
            p.Gold = 100000;
            sp.Auto = true;
            var hall = s.Buildings.First(b => b.Owner == me && d.buildings[b.Def].id == Placement.TownHallId);
            place.Select(hall.Id);
            yield return SimWait.Ticks(runner, 3);
            StringAssert.StartsWith("Press to put it in line: ", BuyPanel.HallHint(s, d, me));
            CoreHudTest.Click(root.Q<Button>("buy-tier"));
            yield return SimWait.Ticks(runner, 6);
            Assert.IsTrue(TownTech.HallWaits(s, me));
            StringAssert.IsMatch("^In line: [0-9]+ more gold$", Text("buy-job"));
            StringAssert.StartsWith("In line, the shop waits. Town Hall level 2 (Town): ", Text("next-step-text"));
            Assert.AreEqual("Take out", root.Q<Button>("next-step-do").text);
            yield return Look("hall-in-line", "info-card");
            yield return Hover(doc, "cell-buy-tier", "hall-hint");
            StringAssert.EndsWith("the Hero Shop starts nothing by itself. Press again to take it out.", HoverCard.Shown.Hint);
            place.Select(ShopSystem.BuildingOf(s, me).Id);
            p.Gold = 200000;
            yield return SimWait.Ticks(runner, 12);
            Assert.AreEqual("Starts nothing by itself: your Town Hall is in line", Text("shop-auto-next"));
            Assert.AreEqual(0, sp.Queue.Count);
            place.Select(0);
            StreamBoard.SetOpen(true);
            for (int f = 0; f < 12; f++) yield return null;
            Assert.IsNotNull(root.Q("board-hall-up").Query<Label>().ToList().Find(l => l.text.StartsWith("In line: ")));
            yield return CoreHudTest.Shot(doc, "shopwords-board-in-line", 1366, 768);
            CoreHudTest.Click(root.Q<Button>("board-hall-up"));
            yield return SimWait.Ticks(runner, 3);
            Assert.IsFalse(TownTech.HallWaits(s, me), "a second press takes it out");
            StreamBoard.SetOpen(false);

            // The end: no time beside "Gold not spent".
            runner.Enqueue(new Resign { Player = me });
            yield return SimWait.Ticks(runner, 2);
            for (int f = 0; f < 10; f++) yield return null;
            var rows = root.Query<Label>().ToList();
            Assert.IsNotNull(rows.Find(l => l.text == "Time with full storage"), "the end screen's rows");
            Assert.IsNull(rows.Find(l => l.text.StartsWith("Gold not spent")));
        }

        [UnityTest, Timeout(500000)]
        public IEnumerator AHerosCardNamesHisStatsAndSaysWhatHeDoesAndWhatIsComing()
        {
            yield return CoreHudTest.StartCoreGame();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            yield return SimWait.Ticks(runner, 3); // the shop stands
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var hud = Object.FindAnyObjectByType<HudController>();
            var root = hud.Root;
            var doc = hud.GetComponent<UIDocument>();
            var panel = Object.FindAnyObjectByType<HeroPanel>();
            var sp = ShopSystem.Of(s, me);
            runner.Enqueue(new PickBuild { Player = me, Build = 0 });
            runner.DebugBotPlaysHuman = true;
            runner.DebugFastForward(2980);
            runner.DebugBotPlaysHuman = false;
            sp.Auto = false;
            sp.Queue.Clear(); sp.QueueFor.Clear(); sp.Shelf.Clear(); sp.ShelfFor.Clear(); sp.ShelfAt.Clear(); sp.ShelfIdle.Clear(); sp.Wagon.Cart = null;
            s.Players[me].Gold = 900000; s.Players[me].Population = Mathf.Max(s.Players[me].Population, d.shop.botStaffPopulation);
            Object.FindAnyObjectByType<RtsCamera>().LookAt(WorldSpace.FromMilli(Geo.TileCenter(s.Map.TownHalls[me])), 26f);
            hud.State.SetHero(true);
            CoreHudTest.Click(root.Q<Button>("hero-more"));
            string longest = d.heroes.Where(h => h.ability != null).Select(h => h.ability.name).OrderByDescending(n => n.Length).First();
            string longestRole = d.heroes.Select((h, i) => HudArt.RoleWords(d, i)).OrderByDescending(r => r.Length).First() + "  ·  Middle trail";
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                panel.Select(slot);
                yield return SimWait.Ticks(runner, 3);
                var def = d.heroes[Teams.At(s, me, slot).Def];
                for (int i = 0; i < CoreStats.Shown; i++)
                    Assert.IsNotNull(root.Q("stat-" + CoreStats.All[i].Id).Query<Label>().ToList().Find(l => l.text == CoreStats.All[i].Name && HudOverlapTest.Shown(l)), CoreStats.All[i].Name);
                Assert.AreEqual(def.ability.name, root.Q<Label>("hero-ability-name").text);
                StringAssert.Contains(StreamHeroes.AreaOf(d, d.heroes.IndexOf(def)).name + ": ", root.Q<Label>("hero-ability-cost").text);
                StringAssert.EndsWith(".", root.Q<Label>("hero-doing").text);
                yield return ReadsWhole(doc, "hero-panel");
                Assert.LessOrEqual(root.Q("hero-ability-name").worldBound.yMax, root.Q("hero-ability-cost").worldBound.yMin + 1f, "the title over its costs");
                var role = root.Q<Label>("hero-role");
                string own = role.text;
                root.Q<Label>("hero-ability-name").text = longest; role.text = longestRole;
                yield return ReadsWhole(doc, "hero-panel");
                if (slot == 0) yield return CoreHudTest.Shot(doc, "shopwords-hero-longest", 1366, 768);
                root.Q<Label>("hero-ability-name").text = def.ability.name; role.text = own;
            }

            // An item ordered from his row: the row says it is being made and has no button any more.
            int at = Enumerable.Range(0, s.TeamSize).First(k => { var n = HeroNeeds.Of(s, d, Teams.At(s, me, k)); return n.Kind == NeedKind.Item && HeroNeeds.Blocked(s, d, me, n).Length == 0; });
            panel.Select(at);
            yield return SimWait.Ticks(runner, 3);
            yield return CoreHudTest.Shot(doc, "shopwords-hero-asks", 1366, 768);
            var order = root.Q<Button>("roster-need-do-" + at);
            Assert.IsTrue(HudOverlapTest.Shown(order));
            Assert.AreEqual("Make", order.Q<Label>().text);
            CoreHudTest.Click(order);
            yield return SimWait.Ticks(runner, 8); // the row looks twice a second
            StringAssert.StartsWith("Being made: ", root.Q<Label>("roster-need-text-" + at).text);
            Assert.IsFalse(HudOverlapTest.Shown(order), "no second order for him");
            Assert.AreEqual(1, sp.Queue.Count);
            yield return CoreHudTest.Shot(doc, "shopwords-hero-being-made", 1366, 768);
            yield return ReadsWhole(doc, "hero-panel");
            yield return Hover(doc, "roster-tile-" + at, "hero-face");
            StringAssert.Contains("Being made: ", HoverCard.Shown.AllText());

            // The town attacked: a hero who stands at home says why.
            var home = Defence.HallCentre(s, d, me);
            var tower = s.Buildings.First(b => b.Owner == me && d.buildings[b.Def].laneTier == 2);
            var foes = Geo.TileCenter(tower.Origin);
            for (int k = 0; k < 14; k++)
                s.Units.Add(new Unit { Id = 990000 + k, Owner = 1 - me, Def = DefIndex.Unit(d, "deputy"), Lane = 1, Pos = new Vec2i(foes.X + 2500 + k % 7 * 700, foes.Y - 1000 - k / 7 * 700), Hp = 90000, MaxHp = 90000, Damage = 1, CooldownTicks = 10 });
            var guard = s.Heroes.First(h => h.Owner == me && HeroSystem.HeroUnit(s, h) != null);
            var u = HeroSystem.HeroUnit(s, guard);
            u.Pos = home; u.Hp = u.MaxHp;
            SupportSystem.Of(s, guard).Grit = SupportSystem.GritMax(s, d, guard);
            panel.Select(guard.Slot);
            var doing = root.Q<Label>("hero-doing");
            for (int k = 0; k < 40 && doing.text != "Guarding your town: it is under attack."; k++) yield return SimWait.Ticks(runner, 2);
            Assert.AreEqual("Guarding your town: it is under attack.", doing.text);
            yield return CoreHudTest.Shot(doc, "shopwords-hero-guards", 1366, 768);
        }
    }
}
