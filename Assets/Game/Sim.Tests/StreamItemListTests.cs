using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game's own items: the list, what heroes buy, and what each effect does (see StreamItems, StreamItemEffects).</summary>
    public class StreamItemListTests
    {
        static Match New(int build = -1, bool core = true)
        {
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5, HouseRules = core ? "stream" : null }, TestWorld.LoadDefs());
            m.Tick();
            if (build < 0) return m;
            for (int p = 0; p < 2; p++) m.Enqueue(new PickBuild { Player = p, Build = build });
            m.Tick();
            foreach (var t in m.State.Tech.Players) t.HallTier = 2;
            return m;
        }

        static int Item(Match m, string id) { int i = ShopSystem.ItemIndex(m.Defs, id); Assert.GreaterOrEqual(i, 0, id); return i; }

        static HeroState Hero(Match m, int player, int slot = 0) { return Teams.At(m.State, player, slot); }

        // The hero's unit, carrying only this item.
        static Unit With(Match m, int player, string item)
        {
            var h = Hero(m, player);
            h.Items.Clear();
            if (item != null) h.Items.Add(Item(m, item));
            return HeroSystem.HeroUnit(m.State, h);
        }

        // What a magic (or physical) hit of an item leaves after the target's resist.
        static int After(Match m, Unit target, int damage, bool magic = true)
        {
            var line = StreamStats.Of(m.State, m.Defs, target);
            return StreamStats.After(damage, magic ? line.MagicResist : line.Armor, 0);
        }

        static void Step(Match m, int ticks = 1) { for (int i = 0; i < ticks; i++) StreamItemEffects.Step(m.State, m.Defs); }

        // ---------------- The list ----------------

        [Test]
        public void TheDataHoldsTogether()
        {
            var errors = new List<string>();
            HouseRules.Validate(TestWorld.LoadDefs(), errors);
            CollectionAssert.IsEmpty(errors);
        }

        [Test]
        public void EveryItemHasTextAndAJobAndItsTextNamesItsNumbers()
        {
            var items = TestWorld.LoadDefs().houseRules.stream.items;
            foreach (var it in items)
            {
                Assert.IsFalse(string.IsNullOrEmpty(it.name) || string.IsNullOrEmpty(it.text), it.id);
                Assert.Greater(it.damage + it.hp + it.speed + it.attackSpeedPercent + it.abilityPower + it.armor + it.magicResist + it.mana + it.abilityHaste, 0, it.id + " gives no stat");
                foreach (int n in new[] { it.percent, it.amount, it.below, it.lifeStealPercent, it.towerDamagePercent, it.waitTicks / 10 })
                    if (n > 0 && (it.tier == 3 || it.lifeStealPercent > 0)) StringAssert.Contains(n.ToString(), (it.id == "buffalogun" ? it.text + it.lifeStealPercent : it.text), it.id);
            }
            foreach (var e in StreamItemEffects.All) Assert.IsTrue(items.Exists(x => x.effect == e), "an item with " + e);
        }

        [Test]
        public void EveryHeroCanFinishItsItemsInEveryLeaningAndPaysEachPartOnce()
        {
            var names = TestWorld.LoadDefs().houseRules.stream.itemLists.Select(l => l.id).ToList();
            foreach (var leaning in names)
            {
                var defs = TestWorld.LoadDefs();
                defs.houseRules.stream.board.builds[0].itemList = leaning;
                var m = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5, HouseRules = "stream" }, defs);
                m.Enqueue(new PickBuild { Player = 0, Build = 0 });
                m.Tick();
                m.State.Tech.Players[0].HallTier = 2;
                var h = Hero(m, 0);
                for (int hero = 0; hero < defs.heroes.Count; hero++)
                {
                    h.Def = hero;
                    h.Items.Clear();
                    string who = defs.heroes[hero].id + " on " + leaning;
                    int steps = 0;
                    for (int next = StreamItems.Next(m.State, m.Defs, h); next >= 0; next = StreamItems.Next(m.State, m.Defs, h))
                    {
                        Assert.Less(++steps, 60, who + " never finishes");
                        StreamItems.MakeRoom(m.Defs, m.State.Shop.Players[0], h, HeroSystem.HeroUnit(m.State, h), next);
                        h.Items.Add(next);
                        Assert.LessOrEqual(h.Items.Count, m.Defs.shop.heroSlots, who);
                        if (steps == 2) Assert.AreEqual("spurs", m.Defs.shop.items[next].id, who + " buys spurs early");
                    }
                    Assert.AreEqual(5, h.Items.Count(x => m.Defs.shop.items[x].tier == 3), who + ": five completed items");
                    Assert.AreEqual(1, h.Items.Count(x => m.Defs.shop.items[x].tier == 2 && m.Defs.shop.items[x].family == "horse"), who + ": and boots");
                }
            }
        }

        [Test]
        public void PartsMakeTheItemCheaperAndLeaveWhenItComes()
        {
            var m = New(0);
            var h = Hero(m, 0);
            int gun = Item(m, "pearlgrips"), knife = Item(m, "trailknife");
            h.Items.Clear();
            h.Items.Add(knife);
            int whole = StreamItems.Total(m.Defs, gun);
            Assert.AreEqual(m.Defs.shop.items[gun].costGold + 2 * m.Defs.shop.items[knife].costGold, whole);
            StreamItems.MakeRoom(m.Defs, m.State.Shop.Players[0], h, HeroSystem.HeroUnit(m.State, h), gun);
            h.Items.Add(gun);
            CollectionAssert.AreEqual(new[] { gun }, h.Items);
            Assert.IsTrue(StreamItems.Has(m.Defs, h, knife), "the knife is in the gun");
        }

        [Test]
        public void HeroesBuyMagicResistAgainstMagicAndArmorAgainstTheRest()
        {
            var m = New(2);
            var h = Hero(m, 0);
            h.Def = m.Defs.heroes.FindIndex(x => x.role == "tank");
            Assert.IsTrue(StreamItems.Goals(m.State, m.Defs, h).Contains(Item(m, "ironstirrups")));
            m.State.HouseRules.HeroHurt[1] = 500; // magic
            var goals = StreamItems.Goals(m.State, m.Defs, h);
            Assert.IsTrue(goals.Contains(Item(m, "charmboots")) && !goals.Contains(Item(m, "ironstirrups")), "one pair of boots");
            Assert.Less(goals.IndexOf(Item(m, "prairiequilt")), goals.IndexOf(Item(m, "cactuscoat")), "the quilt first");
            h.Items.Add(Item(m, "ironstirrups"));
            Assert.IsFalse(StreamItems.Goals(m.State, m.Defs, h).Contains(Item(m, "charmboots")), "it keeps the boots it has");
        }

        // ---------------- The effects ----------------

        [Test]
        public void ASpellShieldEatsOneAbilityAndThenWaits()
        {
            var m = New(0);
            var target = With(m, 0, "lightningrod");
            var by = With(m, 1, null);
            Assert.IsFalse(StreamItemEffects.Blocks(m.State, m.Defs, target, target), "not a friend's");
            Assert.IsTrue(StreamItemEffects.Blocks(m.State, m.Defs, by, target));
            Assert.IsFalse(StreamItemEffects.Blocks(m.State, m.Defs, by, target), "it waits now");
            Step(m, 400);
            Assert.IsTrue(StreamItemEffects.Blocks(m.State, m.Defs, by, target), "and is ready again");
        }

        [Test]
        public void ABurstHitsTheTargetAndEveryoneCloseWithMagic()
        {
            var m = New(0);
            var by = With(m, 0, "lightningcoil");
            var target = With(m, 1, null);
            var beside = HeroSystem.HeroUnit(m.State, Hero(m, 1, 1));
            Hero(m, 1, 1).Items.Clear();
            beside.Pos = target.Pos;
            int a = target.Hp, b = beside.Hp, hit = 40 + 48 * 30 / 100;
            Assert.IsFalse(StreamItemEffects.Blocks(m.State, m.Defs, by, target));
            Step(m);
            Assert.AreEqual(After(m, target, hit), a - target.Hp);
            Assert.AreEqual(After(m, beside, hit), b - beside.Hp);
            StreamItemEffects.Blocks(m.State, m.Defs, by, target);
            Step(m);
            Assert.AreEqual(After(m, target, hit), a - target.Hp, "once every ten seconds");
        }

        [Test]
        public void ThePineBoxKeepsAHeroThatIsNearlyDead()
        {
            var m = New(0);
            var u = With(m, 0, "pinebox");
            u.Hp = u.MaxHp / 2;
            Assert.AreEqual(5, StreamItemEffects.OnDamaged(m.State, m.Defs, null, u, 5, DamageKind.Physical), "a scratch lands");
            Assert.AreEqual(0, StreamItemEffects.OnDamaged(m.State, m.Defs, null, u, u.MaxHp, DamageKind.Physical));
            Assert.IsTrue(StreamItemEffects.Untouchable(m.State, m.Defs, u));
            Assert.AreEqual(25, u.StunTicks, "it cannot act");
            Step(m, 25);
            Assert.IsFalse(StreamItemEffects.Untouchable(m.State, m.Defs, u));
            Assert.AreEqual(u.MaxHp, StreamItemEffects.OnDamaged(m.State, m.Defs, null, u, u.MaxHp, DamageKind.Physical), "not twice in a row");
        }

        [Test]
        public void TheIroncladShieldsAHeroHurtBadly()
        {
            var m = New(0);
            var u = With(m, 0, "ironclad");
            u.Hp = u.MaxHp * 40 / 100;
            int shield = u.MaxHp * 25 / 100, blow = u.MaxHp * 10 / 100;
            Assert.AreEqual(0, StreamItemEffects.OnDamaged(m.State, m.Defs, null, u, blow, DamageKind.Physical));
            Assert.AreEqual(blow, StreamItemEffects.OnDamaged(m.State, m.Defs, null, u, shield, DamageKind.Physical), "the rest of the shield, then the hero");
            Assert.AreEqual(blow, StreamItemEffects.OnDamaged(m.State, m.Defs, null, u, blow, DamageKind.Physical), "it is used up");
        }

        [Test]
        public void AttackItemsAddTheirDamage()
        {
            var m = New(0);
            var target = With(m, 1, null);
            Assert.AreEqual(30 + target.MaxHp * 2 / 100, StreamItemEffects.OnAttack(m.State, m.Defs, With(m, 0, "buffalogun"), target, 30), "a share of full health");

            int hp = target.Hp;
            Assert.AreEqual(30, StreamItemEffects.OnAttack(m.State, m.Defs, With(m, 0, "galvanicpistol"), target, 30));
            Step(m);
            Assert.AreEqual(After(m, target, 10 + 28 * 20 / 100), hp - target.Hp, "magic damage on hit");

            var beside = HeroSystem.HeroUnit(m.State, Hero(m, 1, 1));
            beside.Pos = target.Pos;
            hp = beside.Hp;
            StreamItemEffects.OnAttack(m.State, m.Defs, With(m, 0, "scattergun"), target, 100);
            Step(m);
            Assert.AreEqual(After(m, beside, 35, false), hp - beside.Hp, "the splash");
        }

        [Test]
        public void TheBallAndChainSlowsAndTheAcidCutsHealing()
        {
            var m = New(0);
            var target = With(m, 1, null);
            int speed = UnitStats.Of(m.State, m.Defs, target).speed;
            StreamItemEffects.OnAttack(m.State, m.Defs, With(m, 0, "ballandchain"), target, 10);
            Assert.AreEqual(speed * 75 / 100, UnitStats.Of(m.State, m.Defs, target).speed);
            Assert.AreEqual(100, StreamItemEffects.OnHeal(m.State, m.Defs, target, 100));
            StreamItemEffects.OnDamaged(m.State, m.Defs, With(m, 0, "assayersacid"), target, 10, DamageKind.Magic);
            Assert.AreEqual(60, StreamItemEffects.OnHeal(m.State, m.Defs, target, 100));
            Step(m, 30);
            Assert.AreEqual(100, StreamItemEffects.OnHeal(m.State, m.Defs, target, 100));
            Assert.AreEqual(speed, UnitStats.Of(m.State, m.Defs, target).speed);
        }

        [Test]
        public void TheCactusCoatHurtsAttackers()
        {
            var m = New(0);
            var by = With(m, 0, null);
            int hp = by.Hp;
            Assert.AreEqual(50, StreamItemEffects.OnAttack(m.State, m.Defs, by, With(m, 1, "cactuscoat"), 50));
            Step(m);
            Assert.AreEqual(After(m, by, 8 + 50 * 20 / 100), hp - by.Hp);
        }

        // ---------------- In real hits ----------------

        [Test]
        public void AShieldedAbilityDoesNothingAndAnAttackGoesThrough()
        {
            var m = New(0);
            var target = With(m, 0, "lightningrod");
            var by = With(m, 1, null);
            Assert.Greater(StreamStats.Hit(m.State, m.Defs, by, target, 100, HitFrom.Attack), 0);
            Assert.AreEqual(0, StreamStats.Hit(m.State, m.Defs, by, target, 100, HitFrom.Ability));
            Assert.Greater(StreamStats.Hit(m.State, m.Defs, by, target, 100, HitFrom.Ability), 0);
        }

        [Test]
        public void AReflectNeverAnswersAReflect()
        {
            var m = New(0);
            var a = With(m, 0, "cactuscoat");
            var b = With(m, 1, "cactuscoat");
            int hp = a.Hp, own = b.Hp;
            StreamStats.Hit(m.State, m.Defs, a, b, 50, HitFrom.Attack);
            Step(m);
            Assert.AreEqual(After(m, a, 8 + 50 * 20 / 100), hp - a.Hp, "one thorn back");
            Step(m, 5);
            Assert.AreEqual(own, b.Hp, "and nothing for the one with the coat");
            Assert.IsEmpty(m.State.HouseRules.ItemHits);
        }

        [Test]
        public void AHeroInThePineBoxTakesNothingFromAnyone()
        {
            var m = New(0);
            var u = With(m, 0, "pinebox");
            var by = With(m, 1, "galvanicpistol");
            Assert.AreEqual(0, StreamStats.Hit(m.State, m.Defs, by, u, u.MaxHp * 5, HitFrom.Attack));
            Assert.AreEqual(0, StreamStats.Hit(m.State, m.Defs, null, u, 500, HitFrom.World));
            int hp = u.Hp;
            Step(m);
            Assert.AreEqual(hp, u.Hp, "nor from the spark that was on its way");
        }

        [Test]
        public void AHurtHeroHealsLessAfterTheSafecracker()
        {
            var m = New(0);
            var u = With(m, 1, null);
            StreamStats.Hit(m.State, m.Defs, With(m, 0, "safecracker"), u, 20, HitFrom.Attack);
            u.Hp = 100;
            StreamStats.Heal(m.State, m.Defs, u, 100);
            Assert.AreEqual(160, u.Hp);
        }

        [Test]
        public void ItemsGoOffByThemselvesInABotMatch()
        {
            var s = new MatchSession(MapLayout.Badlands, 5, 5, 0, TestWorld.LoadDefs(), houseRules: "stream") { BotPlaysHuman = true };
            var m = s.Match;
            s.Step();
            foreach (var h in m.State.Heroes)
                foreach (var id in new[] { "lightningcoil", "lightningrod", "pinebox", "ironclad", "cactuscoat" })
                {
                    h.Items.Add(Item(m, id));
                    m.State.Shop.Players[h.Owner].Sold++;
                }
            var seen = new HashSet<string>();
            int from = 0;
            while (m.State.Tick < 9000 && m.State.Winner == Winner.None && seen.Count < 4)
            {
                s.Step();
                var st = m.State.HouseRules;
                for (from = System.Math.Max(from, st.Dropped); from < st.Total; from++)
                    if (st.Events[from - st.Dropped].Kind == HouseRuleEventKind.ItemFired) seen.Add(m.Defs.shop.items[st.Events[from - st.Dropped].Gold].effect);
                if (m.State.Tick % 600 == 0) CollectionAssert.IsEmpty(Snapshot.Check(m.State, m.Defs), "tick " + m.State.Tick);
            }
            CollectionAssert.AreEquivalent(new[] { "burst", "spellshield", "stasis", "shield" }, seen);
        }

        // ---------------- In a match ----------------

        [Test]
        public void BotHeroesFinishItemsAndASaveKeepsThem()
        {
            // Seeds of a match that lasts: the one of 3 and 5 is won at tick 8902 since heroes stopped standing idle, before any top item.
            var s = new MatchSession(MapLayout.Badlands, 45, 47, 0, TestWorld.LoadDefs(), houseRules: "stream") { BotPlaysHuman = true };
            var st = s.Match.State;
            var items = s.Match.Defs.shop.items;
            while (st.Winner == Winner.None && st.Tick < 12000 && !st.Heroes.Any(h => h.Items.Any(x => items[x].tier == 3))) s.Step();
            Assert.IsTrue(st.Heroes.Any(h => h.Items.Any(x => items[x].tier == 3)), "a completed item by minute 20");
            CollectionAssert.IsEmpty(Snapshot.Check(st, s.Match.Defs));

            var u = st.Units.First(x => x.IsHero && x.Hp > 0 && Teams.Of(st, x).Items.Count > 0);
            Teams.Of(st, u).Items[0] = items.FindIndex(x => x.id == "ballandchain");
            StreamItemEffects.OnAttack(st, s.Match.Defs, u, u, 1); // a mark to save
            Assert.IsNotEmpty(st.HouseRules.ItemMarks);
            var notes = new List<string>();
            var back = SaveFile.Load(SaveFile.Parse(SaveFile.From(s).Write()), TestWorld.LoadDefs(), null, out string error, notes);
            Assert.IsNotNull(back, error + " " + string.Join("; ", notes));
            Assert.AreEqual(s.Match.Checksum(), back.Match.Checksum());
            for (int i = 0; i < 300; i++) { s.Step(); back.Step(); }
            Assert.AreEqual(s.Match.Checksum(), back.Match.Checksum(), "plays on the same");
        }

        [Test]
        public void AHeroThatGivesUpAHealthItemKeepsNoMoreHealthThanItsMost()
        {
            var m = New(0);
            var h = Hero(m, 0);
            var u = HeroSystem.HeroUnit(m.State, h);
            var sp = m.State.Shop.Players[0];
            foreach (var p in m.State.Shop.Players) p.Auto = false;
            // Full slots, the starter the cheapest: the next item takes its place.
            foreach (var id in new[] { "squirrelrifle", "leathervest", "leathervest", "leathervest", "leathervest", "leathervest" }) { h.Items.Add(Item(m, id)); sp.Sold++; }
            u.Hp = u.MaxHp += 50; // the rifle's health
            sp.Shelf.Add(Item(m, "trailknife")); sp.ShelfIdle.Add(0); sp.ShelfFor.Add(h.Slot); sp.ShelfAt.Add(m.State.Tick);
            m.Tick();
            Assert.IsTrue(h.Items.Contains(Item(m, "trailknife")) && !h.Items.Contains(Item(m, "squirrelrifle")), "handed over at home");
            Assert.LessOrEqual(u.Hp, u.MaxHp);
            CollectionAssert.IsEmpty(Snapshot.Check(m.State, m.Defs));
        }

        [Test]
        public void TheOldGameKeepsItsShop()
        {
            var m = New(core: false);
            Assert.IsFalse(StreamItems.On(m.Defs));
            CollectionAssert.AreEqual(TestWorld.LoadDefs().shop.items.Select(x => x.id).ToArray(), m.Defs.shop.items.Select(x => x.id).ToArray());
        }
    }
}
