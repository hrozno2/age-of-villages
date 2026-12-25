using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Hero paths round on Badlands: the path lists, the pick (ask, self-pick, lock), the capstone's home building and
    // the signatures' effects at both stages.
    public class HeroPathTests
    {
        static Match Quiet()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            var m = TestWorld.NewMatch(defs, MapLayout.Badlands, 5);
            m.Tick();
            return m;
        }

        static int HeroDef(GameDefs d, string id) { return d.heroes.FindIndex(x => x.id == id); }

        static int PathIndex(GameDefs d, int heroDef, string id)
        {
            for (int k = 0; k < BuildPaths.Count(d, heroDef); k++) if (BuildPaths.Get(d, heroDef, k).id == id) return k;
            return -1;
        }

        [Test]
        public void EachHerosPathsShareOnlyTheStarterAndOneMoreAndEndInDifferentTierThreeItemsWithTheirOwnHome()
        {
            var d = TestWorld.LoadDefs();
            var errors = new List<string>();
            Signatures.Validate(d, errors);
            CollectionAssert.IsEmpty(errors);
            for (int h = 0; h < d.heroes.Count; h++)
            {
                int n = BuildPaths.Count(d, h);
                Assert.AreEqual(3, n, d.heroes[h].id);
                var paths = Enumerable.Range(0, n).Select(k => BuildPaths.Get(d, h, k)).ToList();
                Assert.AreEqual(1, paths.Select(p => p.items[0]).Distinct().Count(), "one starter");
                Assert.AreEqual(3, paths.Select(p => p.items[5]).Distinct().Count(), "three capstones");
                Assert.AreEqual(3, paths.Select(p => p.home).Distinct().Count(), "three homes");
                foreach (var p in paths)
                {
                    Assert.AreEqual(3, d.shop.items[ShopSystem.ItemIndex(d, p.items[5])].tier, p.id + " ends in a tier-3 item");
                    Assert.GreaterOrEqual(DefIndex.Building(d, p.home), 0, p.id);
                    Assert.IsNotEmpty(p.signature.text, p.id);
                    Assert.IsNotEmpty(p.signature.effects, p.id);
                }
                for (int a = 0; a < n; a++)
                    for (int b = a + 1; b < n; b++)
                        Assert.LessOrEqual(paths[a].items.Skip(1).Intersect(paths[b].items.Skip(1)).Count(), 1, paths[a].id + "/" + paths[b].id);
            }
        }

        [Test]
        public void AHeroStartsWithNoPathAsksAtTwoMinutesPicksItselfAfterTheWaitAndLocksAtThreeItems()
        {
            var m = Quiet();
            var s = m.State; var d = m.Defs;
            var sp = ShopSystem.Of(s, 0);
            var r = d.shopLoop.pick;
            var h = Teams.At(s, 0, 1);
            Assert.AreEqual(-1, sp.Path[1]);
            Assert.AreEqual(-1, sp.AskedAt[1]);
            // Without its starter a hero asks at 2:00 plus its slot's stagger, so the five do not ask at once.
            TestWorld.Run(m, r.askTicks - s.Tick + 1);
            if (!h.Items.Contains(Signatures.Starter(s, d, h))) Assert.AreEqual(-1, sp.AskedAt[1], "slot 1 waits its stagger");
            TestWorld.Run(m, r.askTicks + r.askStaggerTicks - s.Tick + 1);
            Assert.GreaterOrEqual(sp.AskedAt[1], 0, "asked by 2:10");
            Assert.LessOrEqual(sp.AskedAt[1], r.askTicks + r.askStaggerTicks);
            Assert.Greater(r.askStaggerTicks, 0);
            TestWorld.Run(m, sp.AskedAt[1] + r.timeoutTicks - s.Tick + 1);
            Assert.AreEqual(BuildPaths.DefaultFor(s, d, h), sp.Path[1], "picked its team's default by itself");
            Assert.AreEqual(2, sp.PickedBy[1]);

            // Changeable while it owns fewer than three items of its path; locked from three.
            var path = BuildPaths.ChosenItems(s, d, h);
            h.Items.Clear(); h.Items.Add(path[0]); h.Items.Add(path[1]); // direct test write
            int other = (sp.Path[1] + 1) % 3;
            m.Enqueue(new SetBuildPath { Player = 0, Hero = 1, Path = other });
            m.Tick();
            Assert.AreEqual(other, sp.Path[1], "two items: still free to change");
            path = BuildPaths.ChosenItems(s, d, h);
            h.Items.Clear(); h.Items.AddRange(path.Take(3));
            Assert.IsTrue(Signatures.Locked(s, d, h));
            m.Enqueue(new SetBuildPath { Player = 0, Hero = 1, Path = (other + 1) % 3 });
            m.Tick();
            Assert.AreEqual(other, sp.Path[1], "three items: locked");
            Assert.AreEqual(1, Signatures.Stage(s, d, h), "and the first mark");
            Assert.AreEqual(1, sp.Stage[1]);
            Assert.IsTrue(s.Shop.Events.Any(e => e.Kind == ShopEventKind.SignatureMark && e.Hero == 1));
        }

        [Test]
        public void WithNoPathTheShopCraftsOnlyTheStarter()
        {
            var m = Quiet();
            var s = m.State; var d = m.Defs;
            var sp = ShopSystem.Of(s, 0);
            var h = Teams.At(s, 0, 0);
            h.Purse = 5000 * 1000;
            Assert.AreEqual(-1, sp.Path[0]);
            int starter = Signatures.Starter(s, d, h);
            h.Items.Add(starter); // direct test write
            Assert.AreEqual(-1, ShopSystem.CraftTarget(s, d, sp, h), "nothing more before the pick");
            Assert.AreEqual(-1, ShopSystem.NextWanted(s, d, h, false));
        }

        [Test]
        public void TheCapstoneWaitsForItsHomeBuildingAndTheHeroAsksForIt()
        {
            var m = Quiet();
            var s = m.State; var d = m.Defs;
            var sp = ShopSystem.Of(s, 0);
            TestWorld.Give(m, 0, 5000, 5000, 5000);
            int x = 1;
            foreach (var id in new[] { "smithy", "range", "generator", "teslaworkshop" }) { TestWorld.CompleteBuilding(m, 0, id, x, 1); x += 4; }
            // Hall tier 3 for the capstone, by a direct test write of the hall's research (see TownTech.HallTier).
            var h = Teams.At(s, 0, 0);
            h.Def = HeroDef(d, "marshal"); // direct test write
            int k = PathIndex(d, h.Def, "lawmansiron");
            sp.Path[0] = k;
            var p = BuildPaths.Get(d, h.Def, k);
            Assert.AreEqual("sheriff", p.home);
            var items = BuildPaths.Items(s, d, h.Def, k);
            h.Items.AddRange(items.Take(5));
            h.Purse = 5000 * 1000;
            Assert.IsTrue(Signatures.Blocks(s, d, h, items[5]), "no Sheriff's Office: blocked");
            Assert.AreEqual(DefIndex.Building(d, "sheriff"), Signatures.MissingHome(s, d, h));
            Assert.AreEqual(-1, ShopSystem.CraftTarget(s, d, sp, h), "the shop does not start the capstone");
            // The hero asks for the home building through the asks that exist.
            var mh = MoraleSystem.Of(s, h);
            mh.Ask = AskKind.None; mh.AskCooldown = 0; // direct test write: drop the starter's ask from the first tick
            for (int i = 0; i < 1500 && mh.Ask != AskKind.Building; i++) m.Tick();
            Assert.AreEqual(AskKind.Building, mh.Ask);
            Assert.AreEqual(DefIndex.Building(d, "sheriff"), mh.AskSubject);
            TestWorld.CompleteBuilding(m, 0, "sheriff", x, 1);
            Assert.IsFalse(Signatures.Blocks(s, d, h, items[5]), "the home stands: free");
            Assert.AreEqual(-1, Signatures.MissingHome(s, d, h));
        }

        // ---------------- The signatures in a fight ----------------

        sealed class Rig
        {
            public Match M;
            public HeroState H;
            public Unit U;
            public MatchState S => M.State;
            public GameDefs D => M.Defs;
        }

        // One hero of player 0 (as heroId on pathId at the stage: 0 none, 1 first mark, 2 full) alone in the middle of the
        // map with its ability ready; every other hero is parked at its own hall.
        static Rig Make(string heroId, string pathId, int stage)
        {
            var m = Quiet();
            var s = m.State; var d = m.Defs;
            var h = Teams.At(s, 0, 0);
            h.Def = HeroDef(d, heroId); // direct test writes from here on
            int k = PathIndex(d, h.Def, pathId);
            ShopSystem.Of(s, 0).Path[0] = k;
            var items = BuildPaths.Items(s, d, h.Def, k);
            if (stage >= 1) h.Items.AddRange(items.Take(3));
            if (stage >= 2) h.Items.AddRange(items.Skip(3));
            Assert.AreEqual(stage, Signatures.Stage(s, d, h));
            var hu = HeroSystem.HeroUnit(s, h);
            foreach (var other in s.Heroes)
            {
                var ou = HeroSystem.HeroUnit(s, other);
                if (ou == null || ou == hu) continue;
                var hall = s.Map.TownHalls[other.Owner];
                ou.Pos = Geo.TileCenter(new TilePos(hall.X + 1, hall.Y + 4));
            }
            hu.Pos = Centre(m);
            hu.MaxHp = hu.Hp = 5000;
            Ready(m, h);
            return new Rig { M = m, H = h, U = hu };
        }

        static void Ready(Match m, HeroState h)
        {
            var t = TeamSystem.Of(m.State, h);
            t.AbilityCooldown = 0;
            t.QuietTicks = 10000;
            var g = SupportSystem.Of(m.State, h);
            if (g != null) g.Grit = 1000000;
        }

        static Vec2i Centre(Match m)
        {
            var s = m.State;
            for (int r = 0; r < 20; r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        int x = s.Map.Width / 2 + dx, y = s.Map.Height / 2 + dy;
                        if (s.Map.InBounds(x, y) && s.Occupancy.BuildingAt(new TilePos(x, y)) == 0 && s.Map.At(x, y) != Terrain.Forest) return Geo.TileCenter(new TilePos(x, y));
                    }
            return Geo.TileCenter(new TilePos(s.Map.Width / 2, s.Map.Height / 2));
        }

        static TilePos TileOf(Vec2i p) { return new TilePos(p.X / Geo.Tile, p.Y / Geo.Tile); }

        static List<Unit> Spawn(Rig r, int player, string unit, int count, int dist)
        {
            var at = TileOf(r.U.Pos);
            var list = new List<Unit>();
            for (int i = 0; i < count; i++)
            {
                var u = TestWorld.SpawnUnit(r.M, player, unit, new TilePos(at.X + (i % 3) - 1, at.Y + dist + i / 3));
                u.Pos = new Vec2i(r.U.Pos.X + ((i % 3) - 1) * 600, r.U.Pos.Y + dist * 300 + (i / 3) * 400);
                list.Add(u);
            }
            return list;
        }

        static int Hurt(List<Unit> units) { return units.Count(u => u.Hp < u.MaxHp); }

        static int FanTargets(int stage)
        {
            var r = Make("marshal", "deadeye", stage);
            var foes = Spawn(r, 1, "deputy", 7, 2);
            foreach (var f in foes) f.MaxHp = f.Hp = 2000;
            r.M.Tick();
            return Hurt(foes);
        }

        [Test]
        public void DeadeyeFansTheHammerAtMoreTargets()
        {
            int none = FanTargets(0), mark = FanTargets(1), full = FanTargets(2);
            Assert.AreEqual(none + 1, mark);
            Assert.AreEqual(none + 2, full);
        }

        static int LawmanHp(int stage)
        {
            var r = Make("marshal", "lawmansiron", stage);
            var foes = Spawn(r, 1, "deputy", 3, 2);
            foreach (var f in foes) { f.MaxHp = f.Hp = 2000; f.Damage = 0; }
            r.U.Hp = 2000;
            r.M.Tick();
            return r.U.Hp;
        }

        [Test]
        public void LawmansIronHealsOnEveryFanHit()
        {
            int none = LawmanHp(0), mark = LawmanHp(1), full = LawmanHp(2);
            Assert.Greater(mark, none);
            Assert.Greater(full, mark);
        }

        static int ChainStunned(int stage)
        {
            var r = Make("tinkerer", "insulated", stage);
            var foes = Spawn(r, 1, "deputy", 3, 2);
            foreach (var f in foes) f.MaxHp = f.Hp = 2000;
            r.M.Tick();
            return foes.Count(f => f.StunTicks > 0);
        }

        [Test]
        public void InsulatedChainLightningStuns()
        {
            Assert.AreEqual(0, ChainStunned(0));
            Assert.AreEqual(3, ChainStunned(1));
            Assert.AreEqual(3, ChainStunned(2));
        }

        static int SelfArmor(int stage)
        {
            var r = Make("prospector", "bedrock", stage);
            var foes = Spawn(r, 1, "deputy", 3, 2);
            foreach (var f in foes) f.MaxHp = f.Hp = 2000;
            r.M.Tick();
            return Signatures.BuffPercent(r.S, r.U.Id, BuffStat.Armor);
        }

        [Test]
        public void BedrockTakesLessDamageAfterAThrow()
        {
            Assert.AreEqual(0, SelfArmor(0));
            Assert.AreEqual(12, SelfArmor(1));
            Assert.AreEqual(25, SelfArmor(2));
        }

        static int AllyArmor(int stage)
        {
            var r = Make("preacher", "steadfast", stage);
            var friends = Spawn(r, 0, "deputy", 3, 1);
            foreach (var f in friends) { f.MaxHp = 2000; f.Hp = 200; }
            r.M.Tick();
            return friends.Min(f => Signatures.BuffPercent(r.S, f.Id, BuffStat.Armor));
        }

        [Test]
        public void SteadfastHymnLeavesTheHealedTakingLessDamage()
        {
            Assert.AreEqual(0, AllyArmor(0));
            Assert.AreEqual(10, AllyArmor(1));
            Assert.AreEqual(20, AllyArmor(2));
        }

        static int Lassoed(int stage, out int second)
        {
            var r = Make("wrangler", "lassohand", stage);
            var foes = new List<Unit>();
            for (int i = 1; i <= 2; i++)
            {
                var fu = HeroSystem.HeroUnit(r.S, Teams.At(r.S, 1, i));
                fu.Pos = new Vec2i(r.U.Pos.X + (i == 1 ? 2500 : -2500), r.U.Pos.Y);
                foes.Add(fu);
            }
            r.M.Tick();
            second = r.S.Shop.Casts.Count > 0 ? r.S.Shop.Casts[0].Second : 0;
            return foes.Count(f => f.StunTicks > 0);
        }

        [Test]
        public void LassoHandRopesASecondTarget()
        {
            Assert.AreEqual(1, Lassoed(0, out int s0));
            Assert.AreEqual(2, Lassoed(1, out int s1));
            Assert.AreEqual(2, Lassoed(2, out int s2));
            Assert.AreNotEqual(0, s1, "the view hears of the second rope");
            Assert.AreNotEqual(0, s2);
        }

        static int Ridden(int stage, out int speedGain)
        {
            var r = Make("wrangler", "stampede", stage);
            var riders = Spawn(r, 0, "rider", 2, 1);
            var fu = HeroSystem.HeroUnit(r.S, Teams.At(r.S, 1, 1));
            fu.Pos = new Vec2i(r.U.Pos.X + 2500, r.U.Pos.Y);
            int before = UnitStats.Of(r.S, r.D, riders[0]).speed;
            r.M.Tick();
            speedGain = UnitStats.Of(r.S, r.D, riders[0]).speed - before;
            return riders.Min(x => Signatures.BuffPercent(r.S, x.Id, BuffStat.Damage));
        }

        [Test]
        public void StampedeSpeedsUpAndStrengthensNearbyRiders()
        {
            Assert.AreEqual(0, Ridden(0, out int g0));
            Assert.AreEqual(0, g0);
            Assert.AreEqual(30, Ridden(2, out int g2));
            Assert.Greater(g2, 0);
        }

        static int TowerLoss(int stage)
        {
            var r = Make("prospector", "rockfall", stage);
            var at = TileOf(r.U.Pos);
            var b = TestWorld.CompleteBuilding(r.M, 1, "smithy", at.X + 2, at.Y + 2);
            var foe = TestWorld.SpawnUnit(r.M, 1, "deputy", new TilePos(at.X + 2, at.Y + 1));
            foe.Pos = new Vec2i((at.X + 2) * Geo.Tile + 500, (at.Y + 2) * Geo.Tile - 300);
            foe.MaxHp = foe.Hp = 5000;
            int before = b.Hp;
            r.M.Tick();
            return before - b.Hp;
        }

        [Test]
        public void RockfallDynamiteAlsoBreaksBuildings()
        {
            int none = TowerLoss(0), mark = TowerLoss(1), full = TowerLoss(2);
            Assert.AreEqual(0, none, "plain dynamite never hits a building");
            Assert.Greater(mark, 0);
            Assert.Greater(full, mark);
        }

        static int CooldownAfterKill(int stage)
        {
            var r = Make("outlaw", "ambusher", stage);
            var foes = Spawn(r, 1, "deputy", 1, 1);
            foes[0].Hp = 1;
            r.M.Tick();
            Assert.LessOrEqual(foes[0].Hp, 0, "the ambush killed");
            return TeamSystem.Of(r.S, r.H).AbilityCooldown;
        }

        [Test]
        public void AmbusherGetsItsCooldownBackOnAKill()
        {
            int none = CooldownAfterKill(0), full = CooldownAfterKill(2);
            Assert.Greater(none, 0);
            Assert.AreEqual(0, full);
        }

        [Test]
        public void BotsPickEveryBuildAtTwoMinutesBuildTheHomesAndReachSignatures()
        {
            var defs = TestWorld.LoadDefs();
            var r = defs.shopLoop.pick;
            int full = 0, marks = 0;
            // Which heroes finish a build depends on how one match happens to go, so look at up to four seeds: every one
            // must pick properly; between them most reach a first mark and at least one reaches the full signature.
            for (int seed = 3; seed <= 6 && (full == 0 || marks <= 5); seed++)
            {
            var live = new MatchSession(MapLayout.BitterFlats, seed, 5, 0, defs) { BotPlaysHuman = true }; // the Badlands are laid out for the core game since 25 December
            while (live.Match.State.Winner == Winner.None && live.Match.State.Tick < 30000) live.Step();
            var s = live.Match.State;
            for (int p = 0; p < 2; p++)
            {
                var sp = s.Shop.Players[p];
                for (int slot = 0; slot < 5; slot++)
                {
                    Assert.GreaterOrEqual(sp.Path[slot], 0, "p" + p + " hero " + slot + " has a build");
                    Assert.AreEqual(1, sp.PickedBy[slot], "the bot picked it (no self-pick)");
                    if (sp.Stage[slot] >= 1) marks++;
                    if (sp.Stage[slot] >= 2) full++;
                }
            }
            var picks = s.Shop.Events.Where(e => e.Kind == ShopEventKind.PathPicked).ToList();
            if (picks.Count > 0) Assert.GreaterOrEqual(picks.Min(e => e.Tick), r.botPickTicks, "not before 2:00");
            TestContext.Progress.WriteLine("seed " + seed + " ended at " + s.Tick + ": " + marks + " first marks, " + full + " full; " + SoakHarness.PathsText(s, defs));
            }
            Assert.Greater(marks, 5, "most heroes reach the first mark");
            Assert.Greater(full, 0, "some reach the full signature (home building and capstone)");
        }

        [Test]
        public void ASignatureStaysTheSameAcrossASaveAndLoad()
        {
            var defs = TestWorld.LoadDefs();
            var live = new MatchSession(MapLayout.Badlands, 3, 5, 0, defs) { BotPlaysHuman = true };
            for (int i = 0; i < 1500; i++) live.Step();
            var s = live.Match.State;
            var h = Teams.At(s, 0, 0);
            var sp = ShopSystem.Of(s, 0);
            Assert.GreaterOrEqual(sp.Path[0], 0, "the bot picked by now");
            var items = BuildPaths.ChosenItems(s, live.Match.Defs, h);
            foreach (var it in items.Take(3)) if (!h.Items.Contains(it)) { h.Items.Add(it); sp.Sold++; } // direct test write (the save checks sold = owned)
            Signatures.AddBuff(s, HeroSystem.HeroUnit(s, h).Id, BuffStat.Speed, 30, 200);
            live.Step();
            var text = SaveFile.From(live).Write();
            var loaded = SaveFile.Load(SaveFile.Parse(text), TestWorld.LoadDefs(), null, out var error, null);
            Assert.IsNull(error, error);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
            Assert.AreEqual(1, ShopSystem.Of(loaded.Match.State, 0).Stage[0]);
            Assert.AreEqual(1, loaded.Match.State.Shop.Buffs.Count(b => b.Stat == BuffStat.Speed && b.Percent == 30));
            for (int i = 0; i < 300; i++)
            {
                live.Step(); loaded.Step();
                if (i % 50 == 49) Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
            }
        }
    }
}
