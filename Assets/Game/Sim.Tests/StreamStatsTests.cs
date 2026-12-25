using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// The core game's fighting stats (docs/superpowers/specs/2026-12-24-moba-stats-design.md): armor and magic resist,
    /// penetration, life steal, haste, towers that shoot harder in a row, and mana with its refill at home and at wells.
    /// </summary>
    public class StreamStatsTests
    {
        static Match New(MapLayout layout = MapLayout.Badlands, string rules = "stream", ShopItemDef item = null)
        {
            var d = TestWorld.LoadDefs();
            if (item != null)
            {
                item.id = "testitem"; item.name = "Test"; item.family = "weapon"; item.tier = 1; item.ticks = 1;
                item.parts = new System.Collections.Generic.List<string>();
                d.houseRules.stream.items.Add(item); // the core game's own list
            }
            return new Match(new MatchSetup { Map = MapGenerator.Create(layout, 1), Seed = 1, TeamSize = 5, HouseRules = rules }, d);
        }

        static void GiveItem(Match m, HeroState h) { h.Items.Add(ShopSystem.ItemIndex(m.Defs, "testitem")); }

        static int nextId = 900000;

        static Unit Soldier(Match m, string kind, int owner, Vec2i at, int damage = 0)
        {
            var u = new Unit { Id = nextId++, Owner = owner, Def = DefIndex.Unit(m.Defs, kind), Lane = 1, Pos = at, Hp = 100000, MaxHp = 100000, Damage = damage, CooldownTicks = 10, Cooldown = damage > 0 ? 0 : 1000000 };
            m.State.Units.Add(u);
            return u;
        }

        // Half way between the halls, far from every tower.
        static Vec2i Middle(Match m) { var h = m.State.Map.TownHalls; return Geo.TileCenter(new TilePos((h[0].X + h[1].X) / 2, (h[0].Y + h[1].Y) / 2)); }

        static Vec2i Right(Vec2i at, int x) { return new Vec2i(at.X + x, at.Y); }

        // Player 0's first hero, of this kind, alone on the field at this place; every other hero is gone for good.
        static HeroState Alone(Match m, string id, Vec2i at, out Unit hu, int owner = 0)
        {
            var h = m.State.Heroes.First(x => x.Owner == owner);
            h.Def = m.Defs.heroes.FindIndex(x => x.id == id);
            var mine = hu = HeroSystem.HeroUnit(m.State, h);
            m.State.Units.RemoveAll(u => u != mine);
            foreach (var o in m.State.Heroes) if (o != h) { o.UnitId = 0; o.Mode = HeroMode.Dead; o.RespawnTicks = 1000000; }
            hu.Pos = at;
            hu.MaxHp = hu.Hp = 100000;
            h.Focus = HeroFocus.Hunt; // with no enemy hero left it would march on the town
            return h;
        }

        static StatDef Line(Match m, string soldier) { return m.Defs.houseRules.stream.stats.units.Find(x => x.id == soldier); }

        static StatDef HeroLine(Match m, string hero) { return m.Defs.houseRules.stream.stats.heroes.Find(x => x.id == hero); }

        static SupportHero Mana(Match m, HeroState h) { return SupportSystem.Of(m.State, h); }

        [Test]
        public void AResistCutsDamageAndPenetrationTakesTheResistAway()
        {
            Assert.AreEqual(50, StreamStats.After(100, 100, 0));
            Assert.AreEqual(66, StreamStats.After(100, 50, 0));
            Assert.AreEqual(80, StreamStats.After(100, 50, 25));
            Assert.AreEqual(100, StreamStats.After(100, 20, 90), "more penetration than resist gives nothing extra");
            Assert.AreEqual(1, StreamStats.After(3, 5000, 0), "a hit always does something");
            Assert.AreEqual(50, StreamStats.Hasted(100, 100));
            Assert.AreEqual(100, StreamStats.Hasted(100, 0));
        }

        [Test]
        public void EveryHeroSoldierMonsterAndTowerHasItsStats()
        {
            var d = New().Defs;
            var r = d.houseRules.stream.stats;
            foreach (var h in d.heroes) Assert.IsTrue(r.heroes.Exists(x => x.id == h.id), h.id);
            foreach (var k in d.houseRules.stream.kinds) Assert.IsTrue(r.units.Exists(x => x.id == k.unit), k.unit);
            foreach (var u in d.houseRules.stream.monsterUnits) Assert.IsTrue(r.units.Exists(x => x.id == u.id), u.id);
            foreach (var id in new[] { Placement.TownHallId, "outertower", "innertower", "watchtower" }) Assert.IsTrue(r.buildings.Exists(x => x.id == id), id);
        }

        [Test]
        public void AHeroWithoutManaIsAFaultInTheDefs()
        {
            var d = TestWorld.LoadDefs();
            var errors = new System.Collections.Generic.List<string>();
            HouseRules.Validate(d, errors);
            Assert.IsEmpty(errors);
            d.houseRules.stream.stats.heroes[0].mana = 0;
            d.houseRules.stream.stats.units[0].attack = "fire";
            HouseRules.Validate(d, errors);
            Assert.AreEqual(2, errors.Count);
        }

        [Test]
        public void GunsMeetArmorAndSparksMeetMagicResist()
        {
            var m = New();
            var at = Middle(m);
            int Hurt(string shooter)
            {
                m.State.Units.Clear();
                var wagon = Soldier(m, "ironwagon", 1, at);
                Soldier(m, shooter, 0, Right(at, 1000), 1000);
                CombatSystem.Step(m.State, m.Defs);
                return wagon.MaxHp - wagon.Hp;
            }
            Assert.AreEqual(StreamStats.After(1000, Line(m, "ironwagon").armor, 0), Hurt("gunslinger"));
            Assert.AreEqual(StreamStats.After(1000, Line(m, "ironwagon").magicResist, 0), Hurt("sparker"));
            Assert.Greater(Hurt("sparker"), Hurt("gunslinger"), "an iron wagon fears sparks more than bullets");
        }

        [Test]
        public void AHeroPiercesArmorAndStealsLife()
        {
            var m = New(item: new ShopItemDef { armorPen = 30, lifeStealPercent = 20 });
            var at = Middle(m);
            var h = Alone(m, "marshal", at, out var hu);
            hu.Damage = 1000;
            hu.Hp = 1000;
            var wagon = Soldier(m, "ironwagon", 1, Right(at, 1000));
            CombatSystem.Step(m.State, m.Defs);
            Assert.AreEqual(StreamStats.After(1000, Line(m, "ironwagon").armor, 0), wagon.MaxHp - wagon.Hp);
            Assert.AreEqual(1000, hu.Hp, "nothing stolen without the item");
            GiveItem(m, h);
            wagon.Hp = wagon.MaxHp; hu.Cooldown = 0;
            CombatSystem.Step(m.State, m.Defs);
            int pierced = wagon.MaxHp - wagon.Hp;
            Assert.AreEqual(StreamStats.After(1000, Line(m, "ironwagon").armor, 30), pierced);
            Assert.AreEqual(1000 + pierced * 20 / 100, hu.Hp);
        }

        [Test]
        public void AHeroGetsTougherWithLevelsAndArmor()
        {
            var m = New(item: new ShopItemDef { armor = 40, magicResist = 25 });
            var h = Alone(m, "prospector", Middle(m), out var u);
            var young = StreamStats.Of(m.State, m.Defs, u);
            h.Level = 10;
            var grown = StreamStats.Of(m.State, m.Defs, u);
            GiveItem(m, h);
            var armed = StreamStats.Of(m.State, m.Defs, u);
            Assert.AreEqual(HeroLine(m, "prospector").armor, young.Armor);
            Assert.AreEqual(young.Armor + 9 * HeroLine(m, "prospector").armorPerLevel, grown.Armor);
            Assert.Greater(grown.Mana, young.Mana);
            Assert.AreEqual(grown.Armor + 40, armed.Armor);
            Assert.AreEqual(grown.MagicResist + 25, armed.MagicResist);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AbilityPowerMakesSparksHurtMoreAndHasteMakesThemComeSooner(bool armed)
        {
            var m = New(item: new ShopItemDef { abilityPower = 200, abilityHaste = 100 });
            var at = Middle(m);
            var h = Alone(m, "tinkerer", at, out var hu);
            hu.Damage = 0;
            if (armed) GiveItem(m, h);
            var foe = Soldier(m, "sparker", 1, Right(at, 3000));
            m.Tick();
            var a = m.Defs.heroes[h.Def].ability;
            int damage = a.damage + (armed ? 200 * HeroLine(m, "tinkerer").apPercent / 100 : 0);
            Assert.AreEqual(StreamStats.After(damage, Line(m, "sparker").magicResist, 0), foe.MaxHp - foe.Hp);
            Assert.AreEqual(armed ? a.cooldownTicks / 2 : a.cooldownTicks, TeamSystem.Of(m.State, h).AbilityCooldown);
        }

        [Test]
        public void ATowerHitsTheSameHeroHarderEachTimeAndStartsOverOnAnother()
        {
            var m = New();
            var s = m.State;
            var r = m.Defs.houseRules.stream.stats;
            var tower = s.Buildings.First(b => m.Defs.buildings[b.Def].laneTier == 1);
            var hero = HeroSystem.HeroUnit(s, s.Heroes[0]);
            var other = HeroSystem.HeroUnit(s, s.Heroes[1]);
            int Shot(Unit u) { return StreamStats.TowerShot(s, m.Defs, tower, u, 100); }
            Assert.AreEqual(100, Shot(hero));
            Assert.AreEqual(100 + r.towerRampPercent, Shot(hero));
            for (int i = 0; i < 20; i++) Shot(hero);
            Assert.AreEqual(100 + r.towerRampMost, Shot(hero), "up to a cap");
            Assert.AreEqual(100, Shot(other), "a new target starts over");
            Assert.AreEqual(100, Shot(hero), "and so does the first one again");
            Shot(Soldier(m, "deputy", 1, Middle(m)));
            Assert.AreEqual(100, Shot(hero), "a soldier between");
        }

        [Test]
        public void AHeroThatLeavesTheTowersRangeIsShotAtFromTheStartAgain()
        {
            var m = New();
            var tower = m.State.Buildings.First(b => b.Owner == 0 && m.Defs.buildings[b.Def].laneTier == 1);
            var by = new Vec2i((tower.Origin.X + 4) * Geo.Tile, (tower.Origin.Y + 4) * Geo.Tile);
            Alone(m, "marshal", by, out var hu, 1).Mode = HeroMode.Retreat;
            int Shot() { tower.Cooldown = 0; int was = hu.Hp; CombatSystem.Step(m.State, m.Defs); return was - hu.Hp; }
            int first = Shot();
            Assert.Greater(first, 0);
            Assert.Greater(Shot(), first);
            hu.Pos = Geo.TileCenter(m.State.Map.TownHalls[1]);
            Assert.AreEqual(0, Shot());
            hu.Pos = by;
            Assert.AreEqual(first, Shot());
        }

        [Test]
        public void AnAbilityCostsManaAndWithoutManaThereIsNone()
        {
            var m = New();
            var at = Middle(m);
            var h = Alone(m, "marshal", at, out var hu);
            hu.TargetEntityId = Soldier(m, "deputy", 1, Right(at, 2000)).Id;
            var t = TeamSystem.Of(m.State, h);
            int cost = HeroLine(m, "marshal").abilityMana * 1000;
            Mana(m, h).Grit = cost / 2;
            m.Tick();
            Assert.AreEqual(0, t.AbilityCooldown, "too little mana");
            Mana(m, h).Grit = cost * 2;
            m.Tick();
            Assert.Greater(t.AbilityCooldown, 0);
            Assert.That(Mana(m, h).Grit, Is.InRange(cost, cost + 1000));
        }

        [Test]
        public void TheSecondAbilityCostsManaAndLeavesEnoughForTheFirst()
        {
            var m = New();
            var at = Middle(m);
            var h = Alone(m, "marshal", at, out _);
            var line = HeroLine(m, "marshal");
            for (int i = 0; i < 5; i++) Soldier(m, "deputy", 1, Right(at, 2000 + i * 200));
            Mana(m, h).Grit = (line.abilityMana + line.areaMana) * 1000 - 1;
            StreamHeroes.Step(m.State, m.Defs);
            Assert.AreEqual(0, m.State.HouseRules.AreaWait[h.Index]);
            Mana(m, h).Grit++;
            StreamHeroes.Step(m.State, m.Defs);
            Assert.Greater(m.State.HouseRules.AreaWait[h.Index], 0);
            Assert.AreEqual(line.abilityMana * 1000, Mana(m, h).Grit);
        }

        [TestCase(MapLayout.Badlands)]
        [TestCase(MapLayout.Splitwater)]
        public void AHeroFillsUpAtHomeQuicklyAndInTheFieldSlowly(MapLayout layout)
        {
            var m = New(layout);
            foreach (var any in m.State.Heroes) Assert.AreEqual(SupportSystem.GritMax(m.State, m.Defs, any), Mana(m, any).Grit, "full at the start");
            var h = Alone(m, "marshal", Middle(m), out var hu);
            int max = SupportSystem.GritMax(m.State, m.Defs, h);
            Mana(m, h).Grit = max / 2;
            TestWorld.Run(m, 10);
            int inField = Mana(m, h).Grit - max / 2;
            Assert.Greater(inField, 0);
            var hall = Geo.TileCenter(m.State.Map.TownHalls[0]);
            hu.Pos = new Vec2i(hall.X + 4 * Geo.Tile, hall.Y + 4 * Geo.Tile);
            Mana(m, h).Grit = max / 2;
            hu.Hp = hu.MaxHp / 5; // hurt, so it stays
            int hp = hu.Hp;
            TestWorld.Run(m, 10);
            Assert.Greater(Mana(m, h).Grit - max / 2, inField * 3, "at home");
            TestWorld.Run(m, m.Defs.team.plazaHealPauseTicks); // being hurt holds the healing up a little
            Assert.Greater(hu.Hp - hp, hu.MaxHp / 20);
        }

        [TestCase(MapLayout.Badlands)]
        [TestCase(MapLayout.Splitwater)]
        public void AWellGivesAShareOfThePool(MapLayout layout)
        {
            var m = New(layout);
            var at = TestWorld.Spot(m, 0, Terrain.Dirt);
            var b = TestWorld.CompleteBuilding(m, 0, "bathhouse", at.X, at.Y);
            b.Assigned = 1; b.HandSet = true; b.Opened = true; b.Workers = 1;
            var h = Alone(m, "marshal", new Vec2i((at.X + 1) * Geo.Tile, (at.Y - 1) * Geo.Tile), out _);
            int max = SupportSystem.GritMax(m.State, m.Defs, h);
            Mana(m, h).Grit = max / 10;
            WellSystem.Step(m.State, m.Defs);
            var well = WellSystem.Of(m.State, m.Defs, b.Def);
            Assert.AreEqual(max / 10 + (long)max * well.grit[0] / 100, Mana(m, h).Grit);
            StringAssert.Contains("mana", WellSystem.Describe(well, 1));
        }

        [Test]
        public void AHeroOutOfManaGoesHomeOnceAndComesBackFull()
        {
            var m = New();
            var h = Alone(m, "tinkerer", Middle(m), out _);
            int max = SupportSystem.GritMax(m.State, m.Defs, h);
            bool Back() { m.State.Units.RemoveAll(u => !u.IsHero); m.Tick(); return h.Mode == HeroMode.Retreat || h.Mode == HeroMode.Recall || h.Mode == HeroMode.Heal; }
            Assert.IsFalse(Back(), "with mana it stays out");
            Mana(m, h).Grit = max / 10;
            Assert.IsTrue(Back(), "dry");
            int ticks = 0;
            while (Back() && ticks < 1500) ticks++;
            Assert.Less(ticks, 1500, "it goes out again");
            Assert.GreaterOrEqual(Mana(m, h).Grit * 100L, max * 85L, "full before it left");
            for (int i = 0; i < 300; i++) Assert.IsFalse(Back(), "and does not turn round");
        }

        [Test]
        public void AHeroInAFightDoesNotLeaveForMana()
        {
            var m = New();
            var at = Middle(m);
            var h = Alone(m, "marshal", at, out _);
            Soldier(m, "deputy", 1, Right(at, 2000));
            m.Tick();
            Mana(m, h).Grit = 0;
            for (int i = 0; i < 20; i++) { m.Tick(); Assert.AreEqual(HeroMode.Fight, h.Mode); }
        }

        // ---------------- One path for every hit ----------------

        [Test]
        public void ASalveHelpsAgainstTowersAbilitiesAndTheWorldAndNeverMakesAHeroImmune()
        {
            var m = New();
            var s = m.State;
            var h = s.Heroes[0];
            var u = HeroSystem.HeroUnit(s, h);
            var foe = HeroSystem.HeroUnit(s, s.Heroes.First(x => x.Owner == 1));
            int[] Hits() { return new[] { StreamStats.Hit(s, m.Defs, null, u, 1000, HitFrom.Attack), StreamStats.Hit(s, m.Defs, foe, u, 1000, HitFrom.Ability), StreamStats.Hit(s, m.Defs, foe, u, 1000, HitFrom.Splash), StreamStats.Hit(s, m.Defs, null, u, 1000, HitFrom.World) }; }
            var bare = Hits();
            int storm = m.Defs.houseRules.stream.brews.FindIndex(b => b.damagePercent > 0 && b.armorPercent > 0);
            var brew = m.Defs.houseRules.stream.brews[storm];
            s.HouseRules.BuffOf[h.Index] = storm;
            var salved = Hits();
            for (int i = 0; i < bare.Length; i++) Assert.AreEqual(bare[i] * (100 - brew.armorPercent) / 100, salved[i]);
            s.HouseRules.Spoils[0].LegendHero = h.Slot;
            h.Level = 10;
            Assert.Greater(StreamStats.Hit(s, m.Defs, null, u, 1000, HitFrom.Attack), 200, "brew, legend and level together");
            var weak = Soldier(m, "hawker", 1, foe.Pos);
            Assert.Greater(StreamStats.Hit(s, m.Defs, u, weak, 1000, HitFrom.Ability), 1500, "and its own abilities hit harder too");
        }

        [Test]
        public void ArmorOfTheHeroInFrontDoesNotCoverTheSoldiersBesideIt()
        {
            var m = New();
            var at = Middle(m);
            var h = Alone(m, "prospector", at, out var hu);
            h.Level = 10;
            var beside = Soldier(m, "hawker", 0, Right(at, -500));
            Soldier(m, "fieldcannon", 1, Right(at, 5000), 1000);
            CombatSystem.Step(m.State, m.Defs);
            Assert.AreEqual(1000, beside.MaxHp - beside.Hp);
            Assert.Less(hu.MaxHp - hu.Hp, 700);
        }

        [Test]
        public void TrainsAndFloodsPassUnderAnAirship()
        {
            var m = New();
            Assert.AreEqual(0, StreamStats.Hit(m.State, m.Defs, null, Soldier(m, "airship", 1, Middle(m)), 1000, HitFrom.World));
            Assert.AreEqual(1000, StreamStats.Hit(m.State, m.Defs, null, Soldier(m, "deputy", 1, Middle(m)), 1000, HitFrom.World));
        }

        [Test]
        public void AFistDoesNotSplashAnAirship()
        {
            var m = New();
            var at = Middle(m);
            Alone(m, "prospector", at, out var hu);
            hu.Damage = 1000;
            var foe = Soldier(m, "deputy", 1, Right(at, 1000));
            var airship = Soldier(m, "airship", 1, Right(at, 1500));
            CombatSystem.Step(m.State, m.Defs);
            Assert.Less(foe.Hp, foe.MaxHp);
            Assert.AreEqual(airship.MaxHp, airship.Hp);
        }

        // Gives the player this finished upgrade of the University.
        static void Upgrade(Match m, int player, string stat)
        {
            m.State.HouseRules.Upgraded.Add(player * 1000 + m.Defs.houseRules.stream.upgrades.FindIndex(u => u.stat == stat));
        }

        [Test]
        public void IronBracesHelpAgainstThePowderKegToo()
        {
            int Blast(bool braced)
            {
                var m = New();
                if (braced) Upgrade(m, 1, "towerHp");
                var tower = m.State.Buildings.First(b => b.Owner == 1 && m.Defs.buildings[b.Def].laneTier == 1);
                Alone(m, "sapper", new Vec2i((tower.Origin.X - 2) * Geo.Tile, (tower.Origin.Y - 2) * Geo.Tile), out var hu);
                hu.Cooldown = 1000;
                int was = tower.Hp;
                m.Tick();
                return was - tower.Hp;
            }
            int bare = Blast(false);
            Assert.Greater(bare, 0, "the keg went off");
            Assert.Less(Blast(true), bare);
        }

        [Test]
        public void OnAMapWithOneTrailTheKegNeedsSoldiersBesideItToo()
        {
            int Blast(bool soldier)
            {
                var m = New(MapLayout.SawtoothGorge);
                var tower = m.State.Buildings.First(b => b.Owner == 1 && m.Defs.buildings[b.Def].laneTier == 1);
                Alone(m, "sapper", new Vec2i((tower.Origin.X - 2) * Geo.Tile, (tower.Origin.Y - 2) * Geo.Tile), out var hu);
                hu.Cooldown = 1000;
                if (soldier) Soldier(m, "deputy", 0, hu.Pos);
                int was = tower.Hp;
                m.Tick();
                return was - tower.Hp;
            }
            int alone = Blast(false);
            Assert.Greater(alone, 0, "the keg went off");
            Assert.Less(alone, Blast(true) / 5);
        }

        [Test]
        public void HeroesKnowHowFarAnUpgradedTowerShoots()
        {
            var m = New();
            var tower = m.State.Buildings.First(b => b.Owner == 1 && m.Defs.buildings[b.Def].laneTier == 1);
            long before = CombatSystem.TowerReach(m.State, m.Defs, tower);
            Upgrade(m, 1, "towerRange");
            long after = CombatSystem.TowerReach(m.State, m.Defs, tower);
            Assert.Greater(after, before);
            // Just inside the new reach, a hero that strikes another draws the tower's fire.
            var h = m.State.Heroes[0];
            var hu = HeroSystem.HeroUnit(m.State, h);
            var foe = HeroSystem.HeroUnit(m.State, m.State.Heroes.First(x => x.Owner == 1));
            m.State.Units.RemoveAll(u => u != hu && u != foe);
            hu.Pos = new Vec2i(tower.Origin.X * Geo.Tile - (int)(before + after) / 2, tower.Origin.Y * Geo.Tile + 500);
            foe.Pos = Right(hu.Pos, -1000);
            CombatSystem.Step(m.State, m.Defs);
            Assert.Greater(h.AggroTicks, 0);
        }

        [Test]
        public void AnAbilityBreaksARecall()
        {
            var m = New();
            var s = m.State;
            var at = Middle(m);
            var h = s.Heroes.First(x => x.Owner == 0);
            var u = HeroSystem.HeroUnit(s, h);
            var other = s.Heroes.First(x => x.Owner == 1);
            other.Def = m.Defs.heroes.FindIndex(x => x.id == "tinkerer");
            var ou = HeroSystem.HeroUnit(s, other);
            s.Units.RemoveAll(x => x != u && x != ou);
            foreach (var o in s.Heroes) if (o != h && o != other) { o.UnitId = 0; o.Mode = HeroMode.Dead; o.RespawnTicks = 1000000; }
            u.Pos = at; ou.Pos = Right(at, 4800); // in reach of its sparks only
            ou.Cooldown = 1000;
            m.Tick();
            Assert.Greater(TeamSystem.Of(s, other).AbilityCooldown, 0, "the sparks flew");
            m.Tick();
            Assert.Less(TeamSystem.Of(s, h).QuietTicks, 5, "a hit is a hit");
        }

        [Test]
        public void ASavedCoreGameGoesOnExactlyAsTheOriginal()
        {
            var live = new MatchSession(MapLayout.Badlands, 3, 5, 0, TestWorld.LoadDefs(), houseRules: "stream") { BotPlaysHuman = true };
            while (live.Match.State.Tick < 12000 && (live.Match.State.Tick < 3000 || !live.Match.State.Buildings.Exists(b => b.RampShots > 0))) live.Step();
            Assert.IsTrue(live.Match.State.Buildings.Exists(b => b.RampShots > 0), "a tower shoots at a hero");
            var loaded = SaveFile.Load(SaveFile.Parse(SaveFile.From(live).Write()), TestWorld.LoadDefs(), null, out var error, null);
            Assert.IsNull(error, error);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
            for (int k = 0; k < 600; k++) { live.Step(); loaded.Step(); }
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum(), "a minute on");
        }

        [Test]
        public void TheOldGameHasNoneOfIt()
        {
            var m = New(rules: null);
            var s = m.State;
            var u = HeroSystem.HeroUnit(s, s.Heroes[0]);
            var line = StreamStats.Of(s, m.Defs, u);
            Assert.AreEqual(0, line.Armor + line.MagicResist + line.Mana + line.AbilityPower);
            Assert.AreEqual(100, StreamStats.Hit(s, m.Defs, null, u, 100, HitFrom.Attack));
            Assert.AreEqual(m.Defs.support.gritMax * 1000, SupportSystem.GritMax(s, m.Defs, s.Heroes[0]), "its heroes keep their grit");
            for (int i = 0; i < 4; i++) Assert.AreEqual(100, StreamStats.TowerShot(s, m.Defs, s.Buildings[0], u, 100));
        }
    }
}
