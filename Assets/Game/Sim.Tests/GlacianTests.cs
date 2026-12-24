using System.Linq;
using NUnit.Framework;
using static AgeOfVillages.Sim.Tests.DeepTestWorld;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game's Glacians: the gallery and each of its guards, and what their three builds do.</summary>
    public class GlacianTests
    {
        static Match New(MapLayout map = MapLayout.Badlands) { return DeepTestWorld.New("glacian", 1, map); }

        static DeepSide Side(Match m) { return StreamGlacians.Of(m.State, m.Defs, 0); }

        static Building Mouth(Match m) { return m.State.Buildings.Find(b => b.Id == Side(m).Mouth); }

        static GalleryNumbers Rules(Match m) { return m.Defs.houseRules.stream.deep.gallery; }

        // A sheriff's office on trail 0 and a finished mouth there.
        static Match Open(string town = null)
        {
            var m = New();
            Pick(m, "deeproad", town);
            Put(m, "sheriff");
            Send(m, new OpenGallery { Player = 0, Lane = 0 });
            Assert.IsNotNull(Mouth(m), "the mouth is there at once, for anybody to see");
            for (int i = 0; i < 600 && !Mouth(m).Complete; i++) m.Tick();
            return m;
        }

        [Test]
        public void SoldiersOfTheOneTrailGoUnderAndComeUpAtTheMouthDazedAfterAWarning()
        {
            var m = Open();
            for (int i = 0; i < 200 && Side(m).Under.Count == 0; i++) m.Tick();
            Assert.Greater(Side(m).Under.Count, 0, "a new soldier goes under");
            int warned = 0;
            var ids = Side(m).Under.Select(u => u.Id).ToList();
            Assert.IsFalse(m.State.Units.Any(u => ids.Contains(u.Id)), "it is not on the field");
            for (int i = 0; i < 300 && Side(m).Under.Count > 0; i++) { if (StreamGlacians.WarnLeft(m.State, m.Defs, 0) > 0) warned++; m.Tick(); }
            Assert.GreaterOrEqual(warned, Rules(m).warnTicks - 1, "the warning runs its whole time");
            var up = m.State.Units.Find(u => u.Id == ids[0]);
            Assert.IsNotNull(up, "it came up");
            Assert.Less(Geo.DistSq(up.Pos, Geo.TileCenter(Mouth(m).Origin)), 36L * Geo.Tile * Geo.Tile, "at the mouth");
            Assert.GreaterOrEqual(up.StunTicks, 18, "dazed for two seconds");
            Assert.AreEqual(HouseRuleEventKind.GalleryUp, m.State.HouseRules.Events.Last(e => e.Kind >= HouseRuleEventKind.GalleryOpen).Kind);
        }

        [Test]
        public void OnlyOneGalleryAtATimeAndOtherTrailsWalk()
        {
            var m = Open();
            int mouth = Side(m).Mouth;
            Send(m, new OpenGallery { Player = 0, Lane = 1 });
            Assert.AreEqual(mouth, Side(m).Mouth);
            Assert.AreEqual(1, m.State.Buildings.Count(b => b.Def == Galleries.MouthDef(m.Defs)));
            Send(m, new SetBuildingLane { Player = 0, BuildingId = m.State.HouseRules.Posts[0].Building, Lane = 1 });
            Side(m).Under.Clear();
            int before = m.State.Units.Count(u => u.Owner == 0 && !u.IsHero);
            Run(m, 80);
            Assert.AreEqual(0, Side(m).Under.Count);
            Assert.Greater(m.State.Units.Count(u => u.Owner == 0 && !u.IsHero), before, "they march over the ground");
        }

        [Test]
        public void EnemiesBreakTheMouthAndThatEndsIt()
        {
            var m = Open();
            for (int i = 0; i < 200 && Side(m).Under.Count == 0; i++) m.Tick();
            var under = Side(m).Under.Select(u => u.Id).ToList();
            var foe = Soldier(m, 1, Beside(Geo.TileCenter(Mouth(m).Origin), 1000));
            foe.Damage = 3000;
            for (int i = 0; i < 100 && Side(m).Mouth != 0; i++) m.Tick();
            Assert.AreEqual(0, Side(m).Mouth, "an enemy soldier beside it broke it");
            Assert.AreEqual(1, Side(m).Razed);
            Assert.Greater(Side(m).Wait, Rules(m).waitTicks / 2, "the next one waits");
            Assert.IsTrue(under.All(id => m.State.Units.Any(u => u.Id == id)), "those under the ice walk from home");
            Assert.IsFalse(StreamGlacians.CanOpen(m.State, m.Defs, 0, 0));
        }

        [Test]
        public void TheMouthShutsByItselfAndTheNextWaits()
        {
            var m = Open();
            for (int i = 0; i < Rules(m).openTicks + Rules(m).travelTicks + 5; i++) { if (Mouth(m) != null) Mouth(m).Hp = 5000; m.Tick(); } // nobody breaks it
            Assert.AreEqual(0, Side(m).Mouth);
            Assert.AreEqual(0, Side(m).Razed);
            Assert.Greater(Side(m).Wait, 0);
            Assert.LessOrEqual(Side(m).Wait, Rules(m).waitTicks / 2, "Tunnel Attack halves the wait");
            Assert.IsFalse(m.State.Buildings.Any(b => b.Def == Galleries.MouthDef(m.Defs)));
            Run(m, Rules(m).waitTicks);
            Assert.IsTrue(StreamGlacians.CanOpen(m.State, m.Defs, 0, 0));
        }

        [Test]
        public void ThereIsNoStableAndNoStatTrait()
        {
            var m = New();
            int stable = DefIndex.Building(m.Defs, "stable");
            Assert.IsFalse(Stream.Offered(m.State, m.Defs, stable, 0));
            Assert.IsTrue(Stream.Offered(m.State, m.Defs, stable, 1), "Humans keep theirs");
            var hall = m.State.Buildings.Find(b => b.Owner == 0 && m.Defs.buildings[b.Def].id == Placement.TownHallId);
            Assert.AreEqual(0, RaceSystem.BuildingHpPercent(m.State, m.Defs, hall));
            Send(m, new OpenGallery { Player = 1, Lane = 0 });
            Assert.IsFalse(m.State.Buildings.Any(b => b.Def == Galleries.MouthDef(m.Defs)), "Humans dig none");
        }

        [Test]
        public void BreakTheIceDazesTheEnemiesRoundTheMouthAndShortCutHalvesTheWay()
        {
            var m = Open("breaktheice");
            for (int i = 0; i < 200 && Side(m).Under.Count == 0; i++) m.Tick();
            var foe = Soldier(m, 1, Beside(Geo.TileCenter(Mouth(m).Origin), 2000), "ammomule");
            for (int i = 0; i < 300 && Side(m).Under.Count > 0; i++) m.Tick();
            Assert.Greater(foe.StunTicks, 20);

            var quick = Open("shortcut");
            for (int i = 0; i < 200 && Side(quick).Under.Count == 0; i++) quick.Tick();
            Assert.LessOrEqual(Side(quick).UpAt - quick.State.Tick, Rules(quick).travelTicks / 2);
        }

        [Test]
        public void ColdHandsSlowWhoeverSoldiersHitAndIceShotWhoeverTowersHit()
        {
            var m = New();
            Pick(m, "longwinter");
            var foe = Soldier(m, 1, Mid(m), "gunslinger");
            int speed = UnitStats.Of(m.State, m.Defs, foe).speed;
            Soldier(m, 0, Beside(Mid(m), 900));
            Run(m, 15);
            Assert.AreEqual(speed / 2, UnitStats.Of(m.State, m.Defs, foe).speed, 1);

            m = New();
            Pick(m, "frozenwall", "iceshot");
            var tower = Put(m, "watchtower");
            foe = Soldier(m, 1, Beside(Geo.TileCenter(tower.Origin), 2500));
            Run(m, 60);
            Assert.IsNotNull(StreamItemEffects.Marked(m.State, foe, ItemMarkKind.Slow));
        }

        [Test]
        public void FrozenWallMendsAndDeepFreezeHoldsTheBusiestTrail()
        {
            var m = New();
            Pick(m, "frozenwall");
            var b = Put(m, "sheriff");
            b.Hp /= 2;
            int hurt = b.Hp;
            Run(m, 120);
            Assert.Greater(b.Hp, hurt);

            m = New();
            Pick(m, "longwinter", "deepfreeze");
            var foe = Soldier(m, 1, Mid(m));
            m.State.HouseRules.BoardStampede[0] = 899;
            Run(m, 2);
            Assert.Greater(foe.StunTicks, 30);
            Assert.AreEqual(foe.MaxHp, foe.Hp, "a freeze does not hurt");
        }

        [TestCase(MapLayout.Badlands)]
        [TestCase(MapLayout.Wheelhouse)]
        [TestCase(MapLayout.LongwinterHollow)]
        public void EveryTrailHasASpotForAMouthAndTheBotOpensThem(MapLayout map)
        {
            var m = New(map);
            for (int lane = 0; lane < Lanes.Count(m.State.Map); lane++) Assert.IsTrue(StreamGlacians.CanOpen(m.State, m.Defs, 0, lane), "trail " + lane);
            Play(m, 5000);
            Assert.Greater(Side(m).Uses, 0);
        }

        [Test]
        public void ASaveWithSoldiersUnderTheIceGoesOnTheSame() { SavesAndGoesOn("glacian", x => x.Under.Count > 0); }
    }
}
