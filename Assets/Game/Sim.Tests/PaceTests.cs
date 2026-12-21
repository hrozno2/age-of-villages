using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The pace of a match: acts, openings, masterworks, the siege train and the landmark.</summary>
    public class PaceTests
    {
        static Match New(int seed = 3) { return TestWorld.NewMatch(TestWorld.PacedDefs(), MapLayout.Badlands, 5, seed); }

        static void Tier(Match m, int player, int tier) { m.State.Tech.Players[player].HallTier = tier; }

        static Building Put(Match m, int player, string id)
        {
            int def = TestWorld.Def(m, id);
            var b = m.Defs.buildings[def];
            for (int y = 0; y < m.State.Map.Height - 3; y++)
                for (int x = 0; x < m.State.Map.Width - 3; x++)
                {
                    bool free = true;
                    for (int j = 0; j < b.height && free; j++)
                        for (int i = 0; i < b.width && free; i++)
                            free = Placement.Walkable(m.State, x + i, y + j) && Placement.InZone(m.State, m.Defs, player, new TilePos(x + i, y + j));
                    if (free) return TestWorld.CompleteBuilding(m, player, id, x, y);
                }
            Assert.Fail("no room for " + id);
            return null;
        }

        static void Do(Match m, Command c) { m.Enqueue(c); m.Tick(); }

        // A hero with a full build and this much gold.
        static HeroState Grown(Match m, int slot, int gold)
        {
            var h = Teams.At(m.State, 0, slot);
            m.State.Shop.Players[0].Path[slot] = 0;
            foreach (int i in BuildPaths.Items(m.State, m.Defs, h.Def, 0)) if (!h.Items.Contains(i)) h.Items.Add(i);
            h.Purse = gold * 1000;
            return h;
        }

        [Test] public void TheHallOpensTheBuildingsActByAct()
        {
            var m = New();
            TestWorld.Give(m, 0, 5000, 5000, 5000);
            var at = TestWorld.Spot(m, 0, Terrain.Dirt);
            foreach (var id in new[] { "range", "stable", "saloon", "market", "windmill", "meetinghouse" })
                Assert.AreEqual(PlacementResult.NeedsTier, Placement.Validate(m.State, m.Defs, 0, TestWorld.Def(m, id), at), id);
            Assert.AreNotEqual(PlacementResult.NeedsTier, Placement.Validate(m.State, m.Defs, 0, TestWorld.Def(m, "smithy"), at));
            Tier(m, 0, 2);
            Assert.AreNotEqual(PlacementResult.NeedsTier, Placement.Validate(m.State, m.Defs, 0, TestWorld.Def(m, "range"), at));
            Assert.AreEqual(PlacementResult.NeedsTier, Placement.Validate(m.State, m.Defs, 0, TestWorld.Def(m, "generator"), at));
            Tier(m, 0, 3);
            Assert.AreNotEqual(PlacementResult.NeedsTier, Placement.Validate(m.State, m.Defs, 0, TestWorld.Def(m, "generator"), at));
        }

        [Test] public void OldMapsKeepTheirPaceEvenWithTheSameDefs()
        {
            var defs = TestWorld.PacedDefs();
            int range = DefIndex.Building(defs, "range"), before = defs.buildings[range].hallTier, gold = defs.tech.hallTiers[1].costGold;
            TestWorld.NewMatch(defs, MapLayout.Badlands, 5);
            Assert.AreEqual(2, defs.buildings[range].hallTier);
            var m = TestWorld.NewMatch(defs, MapLayout.ThreeLanes, 1);
            Assert.AreEqual(before, defs.buildings[range].hallTier);
            Assert.AreEqual(gold, defs.tech.hallTiers[1].costGold);
            Assert.IsFalse(PaceSystem.On(m.State));
            Assert.AreEqual(defs.rules.waveIntervalTicks, m.State.Players[0].WaveCountdown);
        }

        [Test] public void TheFirstWaveComesAfterAMinuteAndAQuarterAndTheHelpsWait()
        {
            var m = New();
            Assert.AreEqual(750, m.State.Players[0].WaveCountdown);
            TestWorld.Give(m, 0, 5000, 5000, 5000);
            Do(m, new HireHands { Player = 0 });
            Assert.AreEqual(5000, m.State.Players[0].Food / 1000, 1, "nobody is hired in the first act");
            Assert.AreEqual(2, PaceSystem.TierFor(m.State, m.Defs, new PostBounty()));
        }

        [Test] public void HeroesAskForTheirBuildsOneAtATime()
        {
            var m = New();
            TestWorld.Run(m, 1200 + 4 * 400 + 5);
            var asked = m.State.Shop.Players[0].AskedAt.OrderBy(x => x).ToArray();
            Assert.GreaterOrEqual(asked[0], 1200);
            for (int i = 1; i < asked.Length; i++) Assert.GreaterOrEqual(asked[i] - asked[i - 1], 400);
        }

        [Test] public void TheFirstOfTheFourFoundsTheTownAndKeepsItsGift()
        {
            var m = New();
            var camp = Put(m, 0, "lumbercamp");
            m.Tick();
            Assert.AreEqual("lumbercamp", Openings.Of(m.State, m.Defs, 0).building);
            FactionSystem.BuildingCost(m.State, m.Defs, 0, TestWorld.Def(m, "smithy"), out int wood, out _);
            Assert.AreEqual(85, wood);
            FactionSystem.BuildingCost(m.State, m.Defs, 1, TestWorld.Def(m, "smithy"), out wood, out _);
            Assert.AreEqual(100, wood, "the rival has no gift");
            Put(m, 0, "homestead");
            camp.Hp = 0;
            TestWorld.Run(m, 2);
            Assert.AreEqual("lumbercamp", Openings.Of(m.State, m.Defs, 0).building, "the gift stays");
            Assert.AreEqual(0, Openings.GrowthPercent(m.State, m.Defs, 0), "a second one gives nothing");
        }

        [Test] public void AHomesteadBringsPeopleFaster()
        {
            int People(string first)
            {
                var m = New();
                TestWorld.Give(m, 0, 5000, 0, 0);
                Put(m, 0, first); Put(m, 0, "house"); Put(m, 0, "house"); Put(m, 0, "house");
                for (int i = 0; i < 600; i++) { m.State.Players[0].Food = 5000000; m.Tick(); }
                return m.State.Players[0].Population * 1000 + m.State.Players[0].GrowthProgress;
            }
            Assert.Greater(People("homestead"), People("lumbercamp"));
        }

        [Test] public void AMineStakesTheHeroesAndBuysFood()
        {
            var m = New();
            int before = m.State.Heroes[0].Purse;
            Put(m, 0, "mine");
            m.Tick();
            Assert.GreaterOrEqual(m.State.Heroes[0].Purse - before, 60000);
            TestWorld.Give(m, 0, 0, 0, 100);
            Do(m, new BuyFood { Player = 0 });
            Assert.Greater(m.State.Players[0].Food, 90000);
            int food = m.State.Players[0].Food;
            Do(m, new BuyFood { Player = 0 });
            Assert.LessOrEqual(m.State.Players[0].Food, food, "one lot at a time");
        }

        [Test] public void ThePosseClearsACampAndTheTownIsPaid()
        {
            var m = New();
            TestWorld.NoHeroes(m);
            Put(m, 0, "sheriff");
            int camps = 0;
            for (int i = 0; i < 2400 && camps == 0; i++) { m.State.Players[0].Food = 100000; m.Tick(); camps = m.State.Pace.Sides[0].CampsPaid; }
            Assert.Greater(camps, 0, "the posse cleared a camp");
            Assert.IsTrue(m.State.Pace.Events.Any(e => e.Kind == PaceEventKind.CampPaid && e.Gold == m.Defs.pace.openings.campGold));
            Assert.AreEqual(0, m.State.Pace.Sides[1].Posse.Count);
        }

        [Test] public void AMasterworkNeedsTheLastActAFullBuildAndThePrice()
        {
            var m = New();
            var h = Grown(m, 0, 2500);
            int work = Enumerable.Range(0, m.Defs.pace.masterworks.list.Count).First(w => Masterworks.ItemFor(m.Defs, h, w) >= 0);
            Assert.AreEqual(WorkResult.NeedsTier, Masterworks.Check(m.State, m.Defs, h, work));
            Tier(m, 0, 3);
            Do(m, new MakeMasterwork { Player = 0, Hero = 0, Work = work });
            Assert.IsNotNull(Masterworks.Of(m.State, m.Defs, h));
            Assert.Less(h.Purse, 600 * 1000);
            Assert.AreEqual(WorkResult.HasOne, Masterworks.Check(m.State, m.Defs, h, work));
        }

        [Test] public void TheWidowsCoatStandsAHeroUpOnce()
        {
            var m = New();
            var h = Teams.At(m.State, 0, 0);
            m.State.Pace.Heroes[h.Index].Work = m.Defs.pace.masterworks.list.FindIndex(w => w.windPercent > 0);
            var u = HeroSystem.HeroUnit(m.State, h);
            u.Hp = 0;
            m.Tick();
            Assert.Greater(u.Hp, u.MaxHp / 3);
            u.Hp = 0;
            m.Tick();
            Assert.AreEqual(HeroMode.Dead, h.Mode, "the second fall is a fall");
        }

        [Test] public void TheSiegeTrainIsPaidFromSparePursesAndBreaksALaneTower()
        {
            var m = New();
            Tier(m, 0, 3);
            TestWorld.Give(m, 0, 500, 1000, 1000);
            Assert.AreEqual(TrainResult.PursesShort, SiegeTrain.Check(m.State, m.Defs, 0, 1));
            for (int slot = 0; slot < 5; slot++) { var h = Teams.At(m.State, 0, slot); h.Purse = 1000000; m.State.Pace.Heroes[h.Index].Work = 0; }
            Do(m, new SendSiegeTrain { Player = 0, Lane = 1 });
            Assert.AreEqual(3500, SparePurses.Total(m.State, m.Defs, 0) / 1000, 5);
            TestWorld.NoHeroes(m);
            TestWorld.Run(m, m.Defs.pace.siegeTrain.warnTicks + 1);
            var engine = SiegeTrain.Engine(m.State, 0);
            Assert.IsNotNull(engine);
            var tower = Lanes.NextEnemyStructure(m.State, m.Defs, 0, 1);
            int hp = tower.Hp;
            for (int i = 0; i < 1500 && tower.Hp == hp; i++) m.Tick();
            Assert.Less(tower.Hp, hp, "it reached the tower and fired");
            engine.Hp = 0;
            int gold = m.State.Players[1].Gold;
            TestWorld.Run(m, 2);
            Assert.IsNull(SiegeTrain.Engine(m.State, 0));
            Assert.GreaterOrEqual(m.State.Players[1].Gold - gold, m.Defs.pace.siegeTrain.stopGold * 1000);
        }

        [Test] public void ATownHasOneLandmarkAndLosesItsEffectWithIt()
        {
            var m = New();
            Tier(m, 0, 3);
            var b = Put(m, 0, "trophylodge");
            m.Tick();
            Assert.IsNotNull(TownLandmarks.Of(m.State, m.Defs, 0));
            var hero = HeroSystem.HeroUnit(m.State, Teams.At(m.State, 0, 0));
            Assert.AreEqual(118, PaceSystem.Damage(m.State, m.Defs, hero, 100, false));
            Assert.AreEqual(PlacementResult.PostCap, TownLandmarks.CheckPlace(m.State, m.Defs, 0, TestWorld.Def(m, "citadel")));
            b.Hp = 0;
            TestWorld.Run(m, 2);
            Assert.IsNull(TownLandmarks.Of(m.State, m.Defs, 0));
        }

        [Test] public void ASavedMatchLoadsWithItsPace()
        {
            var session = new MatchSession(MapLayout.Badlands, 5, 5, 0, TestWorld.PacedDefs()) { BotPlaysHuman = true };
            while (session.Match.State.Tick < 2500) session.Step();
            var text = SaveFile.From(session).Write();
            var loaded = SaveFile.Load(SaveFile.Parse(text), TestWorld.PacedDefs(), out var error);
            Assert.IsNotNull(loaded, error);
            for (int i = 0; i < 300; i++) { session.Step(); loaded.Step(); }
            Assert.AreEqual(session.Match.Checksum(), loaded.Match.Checksum());
            Assert.GreaterOrEqual(loaded.Match.State.Pace.Sides[0].Founding, 0);
        }

        [Test] public void ALessonAndACampaignBattlePlayWithoutThePace()
        {
            var d = TestWorld.PacedDefs();
            int range = DefIndex.Building(TestWorld.LoadDefs(), "range");
            Assert.IsTrue(d.pace.on, "the shipped defs have it on");
            Assert.IsTrue(PaceSystem.On(new MatchSession(MapLayout.SawtoothGorge, 1, 5, 0, d).Match.State), "a skirmish on any map of the family has it");
            Assert.AreEqual(2, d.buildings[range].hallTier);
            var bonus = new[] { new MatchBonus { StartGold = 50, FreeBuildings = new string[0] }, null };
            Assert.IsFalse(PaceSystem.On(new MatchSession(MapLayout.SawtoothGorge, 1, 5, 0, d, null, bonus).Match.State), "a campaign battle");
            Assert.LessOrEqual(d.buildings[range].hallTier, 1, "and everything is open from the start again");
            var text = File.ReadAllText("Assets/Game/Data/Resources/training.json");
            d.training = UnityEngine.JsonUtility.FromJson<TrainingRules>(text);
            Assert.IsFalse(PaceSystem.On(new MatchSession(MapLayout.SawtoothGorge, 1, 1, 0, d, training: d.training.missions[0].id).Match.State), "a lesson");
        }

        [Test] public void AMatchSavedBeforeThePaceGoesOnWithoutIt()
        {
            var old = new MatchSession(MapLayout.Badlands, 5, 5, 0, TestWorld.LoadDefs()) { BotPlaysHuman = true };
            while (old.Match.State.Tick < 1500) old.Step();
            var d = TestWorld.PacedDefs();
            var loaded = SaveFile.Load(SaveFile.Parse(SaveFile.From(old).Write()), d, out var error);
            Assert.IsNotNull(loaded, error);
            Assert.IsFalse(PaceSystem.On(loaded.Match.State));
            Assert.LessOrEqual(d.buildings[DefIndex.Building(d, "range")].hallTier, 1, "nothing it could build is closed");
            Assert.AreEqual(old.Match.State.Players[0].WaveCountdown, loaded.Match.State.Players[0].WaveCountdown);
            for (int i = 0; i < 600; i++) loaded.Step();
            Assert.AreEqual(2100, loaded.Match.State.Tick);
        }

        [Test] public void TheBotOpensInDifferentWaysAndReachesTheSecondActByMinuteSeven()
        {
            var seen = new HashSet<int>();
            for (int opening = 0; opening < 4; opening++)
            {
                var m = New(10 + opening);
                var bots = new[] { new BotController(0, 1) { Opening = opening }, new BotController(1, 2) { Opening = (opening + 1) % 4 } };
                var buffer = new List<Command>();
                while (m.State.Tick < 4800 && m.State.Winner == Winner.None)
                {
                    if (m.State.Tick % 10 == 0) foreach (var b in bots) { buffer.Clear(); b.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                    m.Tick();
                    if (m.State.Tick == 4200) Assert.GreaterOrEqual(TownTech.HallTier(m.State, 0), 2, "opening " + opening + ": second act by 7:00");
                }
                Assert.AreEqual(opening, m.State.Pace.Sides[0].Founding);
                seen.Add(m.State.Pace.Sides[0].Founding);
            }
            Assert.AreEqual(4, seen.Count);
            var drawn = new HashSet<int>();
            for (int seed = 1; seed <= 24; seed++) { var m = New(); var b = new BotController(0, seed); b.Think(m, new List<Command>()); drawn.Add(b.Opening); }
            Assert.AreEqual(4, drawn.Count, "the bots draw all four");
        }
    }
}
