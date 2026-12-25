using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Team comps and town focuses.
    public class CompTests
    {
        static readonly Vec2i Spot = Geo.TileCenter(new TilePos(64, 30));

        static Match Pinned(string comp0, string comp1, GameDefs defs = null, int seed = 1)
        {
            return TestWorld.NewMatch(defs ?? TestWorld.LoadDefs(), MapLayout.Badlands, 5, seed, comp0, comp1);
        }

        // Calm: no waves, nothing walks, every hero gone but the kept slots of each side, which stand at Spot doing no damage.
        static Match Calm(string comp0, int[] mine, string comp1, int[] theirs)
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            foreach (var u in defs.units) u.speed = 0;
            foreach (var h in defs.heroes) h.unit.speed = 0;
            var m = Pinned(comp0, comp1, defs);
            Strip(m, 0, mine);
            Strip(m, 1, theirs);
            foreach (int slot in mine) { var u = Hero(m, 0, slot); u.Pos = Spot; u.Damage = 0; }
            foreach (int slot in theirs) { var u = Hero(m, 1, slot); u.Pos = Spot; u.Damage = 0; }
            return m;
        }

        static void Strip(Match m, int owner, int[] keep)
        {
            for (int slot = 0; slot < 5; slot++)
            {
                if (System.Array.IndexOf(keep, slot) >= 0) continue;
                var h = Teams.At(m.State, owner, slot);
                var unit = HeroSystem.HeroUnit(m.State, h);
                if (unit != null) m.State.Units.Remove(unit);
                h.UnitId = 0; h.Mode = HeroMode.Dead; h.RespawnTicks = 1000000000;
            }
        }

        static Unit Hero(Match m, int owner, int slot) { return HeroSystem.HeroUnit(m.State, Teams.At(m.State, owner, slot)); }

        static Vec2i Centre(Match m, Building b)
        {
            var def = m.Defs.buildings[b.Def];
            return new Vec2i(b.Origin.X * Geo.Tile + def.width * Geo.Tile / 2, b.Origin.Y * Geo.Tile + def.height * Geo.Tile / 2);
        }

        static string HeroId(Match m, int owner, int slot) { return m.Defs.heroes[Teams.At(m.State, owner, slot).Def].id; }

        static void SetResearch(Match m, int player, string id, bool done)
        {
            m.State.Tech.Players[player].Done[TownTech.ResearchIndex(m.Defs, id)] = done;
        }

        [Test]
        public void TheDrawFollowsTheSeedAndPinsAreRespected()
        {
            var seen = new HashSet<int>();
            for (int seed = 1; seed <= 30; seed++)
            {
                var a = Pinned(null, null, null, seed);
                var b = Pinned(null, null, null, seed);
                for (int p = 0; p < 2; p++)
                {
                    int comp = TeamComps.Side(a.State, p).Comp;
                    Assert.GreaterOrEqual(comp, 0);
                    Assert.AreEqual(comp, TeamComps.Side(b.State, p).Comp, "seed " + seed);
                    seen.Add(comp);
                    var def = a.Defs.comps.comps[comp];
                    for (int slot = 0; slot < 5; slot++)
                    {
                        Assert.AreEqual(def.heroes[slot].hero, HeroId(a, p, slot));
                        Assert.AreEqual(def.heroes[slot].lane, Teams.At(a.State, p, slot).Lane);
                    }
                }
            }
            Assert.AreEqual(3, seen.Count, "every comp is drawn in thirty seeds");

            var pinned = Pinned("revival", "powdergang");
            Assert.AreEqual("revival", TeamComps.CompOf(pinned.State, pinned.Defs, 0).id);
            Assert.AreEqual("powdergang", TeamComps.CompOf(pinned.State, pinned.Defs, 1).id);
            Assert.AreEqual("sapper", HeroId(pinned, 1, 1));

            var classic = Pinned(TeamComps.Classic, TeamComps.Classic);
            Assert.IsNull(TeamComps.CompOf(classic.State, classic.Defs, 0));
            Assert.AreEqual("marshal", HeroId(classic, 0, 0));
            Assert.AreEqual("outlaw", HeroId(classic, 0, 4));

            var three = new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.ThreeLanes, 1), Seed = 1, TeamSize = 5 }, TestWorld.LoadDefs());
            Assert.IsNull(TeamComps.CompOf(three.State, three.Defs, 0), "no comps off Badlands");
        }

        [Test]
        public void EachWantFollowsItsTownFact()
        {
            var m = Pinned("revival", "revival");
            var d = m.Defs;
            int sustain = TeamComps.FocusIndex(d, "sustain");
            TestWorld.Run(m, 1);
            for (int i = 0; i < 4; i++) Assert.IsFalse(TeamComps.PartMet(m.State, d, 0, sustain, i), "part " + i + " at the start");

            // Building: a Saloon.
            var saloon = TestWorld.CompleteBuilding(m, 0, "saloon", 10, 10);
            TestWorld.Run(m, 1);
            Assert.IsTrue(TeamComps.PartMet(m.State, d, 0, sustain, 0));
            m.State.Buildings.Remove(saloon);
            TestWorld.Run(m, 1);
            Assert.IsFalse(TeamComps.PartMet(m.State, d, 0, sustain, 0));

            // Tokens: six Deputies on the board.
            int deputy = DefIndex.Unit(d, "deputy");
            var board = m.State.Players[0].BoardSlots;
            // (Set straight on the board and re-read without a tick: the board would drop tokens the town does not own.)
            for (int i = 0; i < 6; i++) board[i] = deputy;
            TeamComps.Step(m.State, d);
            Assert.IsTrue(TeamComps.PartMet(m.State, d, 0, sustain, 1));
            board[5] = -1;
            TeamComps.Step(m.State, d);
            Assert.IsFalse(TeamComps.PartMet(m.State, d, 0, sustain, 1));

            // Research: Tin stars.
            SetResearch(m, 0, "tinstars", true);
            TestWorld.Run(m, 1);
            Assert.IsTrue(TeamComps.PartMet(m.State, d, 0, sustain, 2));
            SetResearch(m, 0, "tinstars", false);
            TestWorld.Run(m, 1);
            Assert.IsFalse(TeamComps.PartMet(m.State, d, 0, sustain, 2));
            Assert.IsFalse(TeamComps.PartMet(m.State, d, 1, sustain, 2), "the other side's town is its own");
        }

        [Test]
        public void TheFocusBonusComesAndGoesWithTheFocus()
        {
            var m = Pinned("powdergang", "revival");
            var d = m.Defs;
            TestWorld.Run(m, 1);
            Assert.IsNull(TeamComps.FocusOf(m.State, d, 0));
            Assert.AreEqual(0, TeamComps.Percent(m.State, 0, TeamComps.CreepStructure));

            SetResearch(m, 0, "longbarrels", true);
            TestWorld.CompleteBuilding(m, 0, "smithy", 26, 16);
            TestWorld.CompleteBuilding(m, 0, "range", 14, 16);
            TestWorld.CompleteBuilding(m, 0, "range", 20, 16);
            TestWorld.Run(m, 1);
            Assert.AreEqual("siege", TeamComps.FocusOf(m.State, d, 0).id);
            int gunslinger = DefIndex.Unit(d, "gunslinger"), deputy = DefIndex.Unit(d, "deputy");
            // The siege focus's CreepStructure x the Powder Gang's siege fit, plus its signature for Gunslingers.
            var gang = d.comps.comps.Find(c => c.id == "powdergang");
            int focusPercent = d.comps.focuses.Find(f => f.id == "siege").bonuses.Find(b => b.kind == "CreepStructure").percent;
            int signature = gang.signature.Find(b => b.kind == "CreepStructure").percent;
            int siege = focusPercent * TeamComps.Fit(gang, "siege") / 100;
            Assert.Greater(siege, 0);
            Assert.AreEqual(siege, TeamComps.Percent(m.State, 0, TeamComps.CreepStructure, deputy));
            Assert.AreEqual(siege + signature, TeamComps.Percent(m.State, 0, TeamComps.CreepStructure, gunslinger));
            var creep = new Unit { Owner = 0, Def = deputy };
            Assert.AreEqual(100 + siege, TeamComps.AttackDamage(m.State, creep, 100, true));
            Assert.AreEqual(100, TeamComps.AttackDamage(m.State, creep, 100, false), "only against structures");
            Assert.AreEqual(0, TeamComps.Percent(m.State, 1, TeamComps.CreepStructure), "the enemy gets none of it");

            // A second focus as strong takes the lead away: mixed, no bonus.
            m.State.Tech.Players[0].Done[TownTech.ResearchIndex(d, "freshhorses")] = true;
            TestWorld.CompleteBuilding(m, 0, "market", 10, 10);
            int rider = DefIndex.Unit(d, "rider");
            TestWorld.Run(m, 1);
            for (int i = 0; i < 3; i++) m.State.Players[0].BoardSlots[i] = rider;
            TeamComps.Step(m.State, d);
            Assert.IsNull(TeamComps.FocusOf(m.State, d, 0), "3 against 3 is mixed");
            Assert.AreEqual(100, TeamComps.AttackDamage(m.State, creep, 100, true));
        }

        [Test]
        public void HeroHealthFollowsTheHealerFocus()
        {
            var m = Pinned("revival", "revival");
            var d = m.Defs;
            TestWorld.Run(m, 1);
            var u = Hero(m, 0, 0);
            int plain = u.MaxHp;
            Assert.AreEqual(d.heroes[Teams.At(m.State, 0, 0).Def].unit.hp, plain, "base health without a focus");
            TestWorld.CompleteBuilding(m, 0, "saloon", 10, 10);
            SetResearch(m, 0, "tinstars", true);
            TestWorld.CompleteBuilding(m, 0, "sheriff", 14, 16);
            var second = TestWorld.CompleteBuilding(m, 0, "sheriff", 20, 16);
            TestWorld.Run(m, 1);
            Assert.AreEqual("sustain", TeamComps.FocusOf(m.State, d, 0).id);
            Assert.AreEqual(plain * (100 + 15 * TeamComps.Fit(d.comps.comps.Find(c => c.id == "revival"), "sustain") / 100) / 100, u.MaxHp);
            m.State.Buildings.Remove(second);
            TestWorld.Run(m, 1);
            Assert.AreEqual(plain, u.MaxHp, "back to base when the focus is lost");
        }

        [Test]
        public void WithNoFocusEveryNumberIsTheBase()
        {
            var comp = Pinned("hardriders", "powdergang");
            var classic = Pinned(TeamComps.Classic, TeamComps.Classic);
            TestWorld.Run(comp, 300);
            Assert.IsNull(TeamComps.FocusOf(comp.State, comp.Defs, 0));
            var s = comp.State;
            for (int p = 0; p < 2; p++)
                for (int slot = 0; slot < 5; slot++)
                {
                    var h = Teams.At(s, p, slot);
                    var u = HeroSystem.HeroUnit(s, h);
                    if (u == null) continue;
                    var def = comp.Defs.heroes[h.Def].unit;
                    Assert.AreEqual(def.hp * (100 + comp.Defs.rules.heroHpPerLevelPercent * (h.Level - 1)) / 100, u.MaxHp);
                }
            var hero = new Unit { Owner = 0, IsHero = true };
            var creep = new Unit { Owner = 1, Def = 0 };
            Assert.AreEqual(77, TeamComps.AttackDamage(s, hero, 77, true));
            Assert.AreEqual(77, TeamComps.AttackDamage(s, creep, 77, false));
            Assert.AreEqual(77, TeamComps.TowerShot(s, s.Buildings[0], 77));
            Assert.AreEqual(130, TeamComps.Cooldown(s, 0, 130));
            Assert.AreEqual(60, TeamComps.CampAmount(s, 0, 60));
            Assert.AreEqual(0, TeamComps.Percent(classic.State, 0, TeamComps.HeroHp));
        }

        [Test]
        public void TheLassoDragsAndStunsTheWeakestEnemyHero()
        {
            var m = Calm("hardriders", new[] { 0 }, TeamComps.Classic, new[] { 0 });
            var wrangler = Hero(m, 0, 0);
            var enemy = Hero(m, 1, 0);
            enemy.Pos = new Vec2i(Spot.X + 4500, Spot.Y);
            int hp = enemy.Hp;
            TestWorld.Run(m, 1);
            Assert.Less(Geo.DistSq(wrangler.Pos, enemy.Pos), 1000L * 1000, "pulled to the Wrangler");
            Assert.Greater(enemy.StunTicks, 0);
            Assert.AreEqual(50, hp - enemy.Hp);
            Assert.AreEqual(130, TeamSystem.Of(m.State, Teams.At(m.State, 0, 0)).AbilityCooldown);
        }

        // QA 2 M2: a wall between the Wrangler and its mark stops the pull (the rope still hurts and stuns).
        [Test]
        public void TheLassoDoesNotDragAcrossAWall()
        {
            var m = Calm("hardriders", new[] { 0 }, TeamComps.Classic, new[] { 0 });
            var enemy = Hero(m, 1, 0);
            var at = new Vec2i(Spot.X + 4500, Spot.Y);
            enemy.Pos = at;
            var tile = new TilePos(Spot.X / Geo.Tile + 2, Spot.Y / Geo.Tile);
            for (int dy = -3; dy <= 3; dy++) TestWorld.CompleteBuilding(m, 1, "wall", tile.X, tile.Y + dy);
            int hp = enemy.Hp;
            TestWorld.Run(m, 1);
            Assert.Greater(enemy.StunTicks, 0, "the rope still lands");
            Assert.AreEqual(50, hp - enemy.Hp);
            Assert.AreEqual(at.X, enemy.Pos.X, "not dragged through the wall");
        }

        [Test]
        public void ThePowderKegHitsTheNearestEnemyTower()
        {
            var m = Calm("powdergang", new[] { 1 }, TeamComps.Classic, new int[0]);
            Building tower = null;
            foreach (var b in m.State.Buildings)
                if (b.Owner == 1 && m.Defs.buildings[b.Def].laneTier == 1) { tower = b; break; }
            var sapper = Hero(m, 0, 1);
            var near = Centre(m, tower);
            sapper.Pos = new Vec2i(near.X, near.Y + 3000);
            int hp = tower.Hp;
            int expected = LaneSystem.StructureDamage(m.State, m.Defs, tower, 260);
            TestWorld.Run(m, 1);
            Assert.AreEqual(expected, hp - tower.Hp);
        }

        [Test]
        public void FieldSurgeryHealsTheHurt()
        {
            var m = Calm("powdergang", new[] { 4 }, TeamComps.Classic, new int[0]);
            Assert.AreEqual("sawbones", HeroId(m, 0, 4));
            var friend = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(64, 30));
            friend.Pos = new Vec2i(Spot.X + 1000, Spot.Y);
            friend.MaxHp = 1000; friend.Hp = 400;
            TestWorld.Run(m, 1);
            Assert.AreEqual(550, friend.Hp);
        }

        [Test]
        public void RidersSoakTheTowerForDivingHeroes()
        {
            var m = Pinned("hardriders", TeamComps.Classic);
            var d = m.Defs;
            Building tower = null;
            foreach (var b in m.State.Buildings)
                if (b.Owner == 1 && d.buildings[b.Def].laneTier == 1) { tower = b; break; }
            var hero = Hero(m, 0, 0);
            var near = Centre(m, tower);
            hero.Pos = new Vec2i(near.X, near.Y + 2000);
            var deputy = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(near.X / Geo.Tile, near.Y / Geo.Tile + 2));
            Teams.At(m.State, 0, 0).AggroTicks = 30;
            int heroIndex = m.State.Units.IndexOf(hero);
            Assert.AreEqual(heroIndex, CombatSystem.TowerTarget(m.State, d, tower), "a marked hero is shot first");

            // A Jungle town (the Hard Riders' best) brings the riders' soak: with a rider in range the mark is ignored.
            SetResearch(m, 0, "freshhorses", true);
            TestWorld.CompleteBuilding(m, 0, "market", 10, 10);
            int rider = DefIndex.Unit(d, "rider");
            for (int i = 0; i < 3; i++) m.State.Players[0].BoardSlots[i] = rider;
            TeamComps.Step(m.State, d);
            Assert.AreEqual("jungle", TeamComps.FocusOf(m.State, d, 0).id);
            Assert.AreEqual(heroIndex, CombatSystem.TowerTarget(m.State, d, tower), "no rider near: still the hero");
            var r = TestWorld.SpawnUnit(m, 0, "rider", new TilePos(near.X / Geo.Tile, near.Y / Geo.Tile + 2));
            Assert.AreNotEqual(heroIndex, CombatSystem.TowerTarget(m.State, d, tower), "the tower shoots a creep instead");
        }

        [Test]
        public void TheCompsItemsLeadEveryHerosWishList()
        {
            // Loop-shop round: on Badlands the comp's items no longer lead the wish list; each hero starts on the build
            // path that shares the most items with its comp, and wants that path's items in order.
            var m = Pinned("powdergang", TeamComps.Classic);
            var d = m.Defs;
            var comp = TeamComps.CompOf(m.State, d, 0);
            for (int slot = 0; slot < 5; slot++)
            {
                var h = Teams.At(m.State, 0, slot);
                // Hero paths round: a hero starts with no build; the one it takes by itself is its comp's (direct test write of that pick).
                Assert.AreEqual(-1, BuildPaths.ChosenIndex(m.State, d, h), HeroId(m, 0, slot) + " starts with no build");
                int chosen = BuildPaths.DefaultFor(m.State, d, h);
                m.State.Shop.Players[0].Path[slot] = chosen;
                int best = -1;
                for (int k = 0; k < BuildPaths.Count(d, h.Def); k++)
                {
                    int shared = 0;
                    foreach (int it in BuildPaths.Items(m.State, d, h.Def, k)) if (comp.items.Contains(d.shop.items[it].id)) shared++;
                    best = System.Math.Max(best, shared);
                }
                int mine = 0;
                foreach (int it in BuildPaths.Items(m.State, d, h.Def, chosen)) if (comp.items.Contains(d.shop.items[it].id)) mine++;
                Assert.AreEqual(best, mine, HeroId(m, 0, slot) + ": no other path fits the comp better");
                var path = BuildPaths.Items(m.State, d, h.Def, chosen);
                Assert.AreEqual(path[0], ShopSystem.NextWanted(m.State, d, h, false), "it wants its path's first item");
                h.Items.Add(path[0]);
                Assert.AreEqual(path[1], ShopSystem.NextWanted(m.State, d, h, false), "then the next");
            }
        }

        [Test]
        public void TwoRunsAndASaveReplayAgree()
        {
            var defs = TestWorld.LoadDefs();
            ulong Play()
            {
                var s = new MatchSession(MapLayout.Badlands, 3, 5, 0, defs, oldGame: true) { BotPlaysHuman = true };
                for (int i = 0; i < 4000; i++) s.Step();
                return s.Match.Checksum();
            }
            Assert.AreEqual(Play(), Play());

            var live = new MatchSession(MapLayout.Badlands, 5, 5, 0, defs, new[] { "revival", null }, oldGame: true) { BotPlaysHuman = true };
            for (int i = 0; i < 4000; i++) live.Step();
            Assert.AreEqual("revival", TeamComps.CompOf(live.Match.State, defs, 0).id);
            var loaded = Replay.Run(SaveFile.Parse(SaveFile.From(live).Write()), defs, out var error);
            Assert.IsNull(error);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
            Assert.AreEqual("revival", TeamComps.CompOf(loaded.Match.State, defs, 0).id);
        }
    }
}
