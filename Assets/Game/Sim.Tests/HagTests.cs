using System.Linq;
using NUnit.Framework;
using static AgeOfVillages.Sim.Tests.DeepTestWorld;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game's Hag Covens: the bargains with their price, and what the three builds do.</summary>
    public class HagTests
    {
        static Match New(MapLayout map = MapLayout.Badlands) { return DeepTestWorld.New("hag", 1, map); }

        static CovenNumbers Rules(Match m) { return m.Defs.houseRules.stream.deep.covens; }

        static DeepSide Side(Match m) { return StreamHags.Of(m.State, m.Defs, 0); }

        static int Soldiers(Match m) { return m.State.Units.Count(u => u.Owner == 0 && !u.IsHero); }

        // This bargain struck on this tick.
        static CovenBargain Strike(Match m, string id)
        {
            int i = Rules(m).bargains.FindIndex(b => b.id == id);
            Side(m).OfferA = i;
            Side(m).OfferB = (i + 1) % Rules(m).bargains.Count;
            Send(m, new StrikeBargain { Player = 0, Place = 0 });
            Assert.AreEqual(i, Side(m).Deal, id);
            return Rules(m).bargains[i];
        }

        [Test]
        public void TwoDifferentBargainsComeAtTheirTimeAndWaitForAnAnswer()
        {
            var m = New();
            Run(m, Rules(m).firstTick - 1);
            Assert.IsFalse(StreamHags.Waits(m.State, m.Defs, 0));
            Run(m, 2);
            Assert.IsTrue(StreamHags.Waits(m.State, m.Defs, 0));
            Assert.AreNotEqual(Side(m).OfferA, Side(m).OfferB);
            Assert.IsNull(StreamHags.Of(m.State, m.Defs, 1), "Humans get none");
            Run(m, 500);
            Assert.IsTrue(StreamHags.Waits(m.State, m.Defs, 0), "it waits");
            Send(m, new StrikeBargain { Player = 0, Place = 1 });
            Assert.IsFalse(StreamHags.Waits(m.State, m.Defs, 0));
            Assert.AreEqual(1, Side(m).Uses);
        }

        [Test]
        public void OneBargainRunsAtATime()
        {
            var m = New();
            Strike(m, "purse");
            Side(m).OfferA = 1; Side(m).OfferB = 2;
            Assert.IsFalse(StreamHags.Waits(m.State, m.Defs, 0));
            Send(m, new StrikeBargain { Player = 0, Place = 0 });
            Assert.AreEqual(1, Side(m).Uses, "the first is not paid yet");
        }

        [Test]
        public void ThePurseIsPaidBackAsFarAsTheTownCan()
        {
            var m = New();
            m.State.Players[0].Gold = 0;
            var b = Strike(m, "purse");
            Assert.Greater(m.State.Players[0].Gold, 150000, "300 gold, less what the shop took at once");
            Run(m, b.laterTicks - 2);
            m.State.Players[0].Gold = 100000;
            Run(m, 3);
            Assert.Less(m.State.Players[0].Gold, 100000);
            Assert.GreaterOrEqual(m.State.Players[0].Gold, 0);
            Assert.AreEqual(-1, Side(m).Deal, "paid off");
        }

        [Test]
        public void BorrowedSoldiersComeAtOnceAndTheBuildingsStandIdleLater()
        {
            var m = New();
            m.Defs.houseRules.stream.column.everyTicks = 100000; // no wagons from the full stores
            Put(m, "sheriff");
            int before = Soldiers(m);
            var b = Strike(m, "boots");
            Assert.GreaterOrEqual(Soldiers(m), before + 12);
            Run(m, b.laterTicks);
            Assert.IsTrue(StreamHags.Idle(m.State, m.Defs, 0));
            int newest = m.State.NextEntityId;
            Run(m, b.idleTicks - 5);
            Assert.IsFalse(m.State.Units.Any(u => u.Owner == 0 && !u.IsHero && u.Id >= newest), "nobody came out");
            Run(m, 60);
            Assert.IsTrue(m.State.Units.Any(u => u.Owner == 0 && !u.IsHero && u.Id >= newest), "and then they do again");
        }

        [Test]
        public void TheRedMoonHitsHalfAgainAsHardAndThenHurtsItsOwn()
        {
            int Hit(bool moon)
            {
                var m = New();
                if (moon) Strike(m, "redmoon");
                Soldier(m, 0, Mid(m));
                var foe = Soldier(m, 1, Beside(Mid(m), 900), "ammomule");
                Run(m, 3);
                return foe.MaxHp - foe.Hp;
            }
            Assert.AreEqual(Hit(false) * 3 / 2, Hit(true), 2);

            var w = New();
            var b = Strike(w, "redmoon");
            Run(w, b.laterTicks - 3);
            var own = Soldier(w, 0, Geo.TileCenter(w.State.Map.TownHalls[0]));
            Run(w, 4);
            Assert.AreEqual(own.MaxHp * 60 / 100, own.Hp, 60);
        }

        [Test]
        public void TheCurseTakesAThirdAndTheSummonsTurnsSoldiers()
        {
            var m = New();
            Pick(m, "blackkettle");
            var foe = Soldier(m, 1, Mid(m));
            m.State.HouseRules.BoardStampede[0] = 899;
            m.Tick();
            Assert.AreEqual(foe.MaxHp * 67 / 100, foe.Hp, 100);

            m = New();
            Pick(m, "crookedcourt", "summons");
            foe = Soldier(m, 1, Mid(m));
            m.State.HouseRules.BoardStampede[0] = 1199;
            m.Tick();
            Assert.AreEqual(0, foe.Owner);
        }

        [Test]
        public void TheCourtGetsFallenEnemiesUpAndTheMarketIsPaidForItsOwn()
        {
            var m = New();
            Pick(m, "crookedcourt", "quicksentence");
            Put(m, "sheriff");
            for (int i = 0; i < 4; i++) Soldier(m, 1, Mid(m), "sparker").Hp = 0;
            Run(m, 5);
            Assert.AreEqual(1, m.State.Units.Count(u => u.Owner == 0 && u.Def == DefIndex.Unit(m.Defs, "sparker")), "one in four, on our side");

            m = New();
            Pick(m, "nightmarket");
            Soldier(m, 0, Mid(m)).Hp = 0;
            m.State.Players[0].Gold = 50000; // too little for the shop to spend
            m.Tick();
            Assert.GreaterOrEqual(m.State.Players[0].Gold, 52000);
        }

        [Test]
        public void HiredGunsComeOnlyForTheirGold()
        {
            var m = New();
            Pick(m, "nightmarket", null, "hiredblades");
            int before = Soldiers(m);
            m.State.Players[0].Gold = 10000;
            m.State.HouseRules.BoardStampede[0] = 899;
            m.Tick();
            Assert.AreEqual(before, Soldiers(m));
            m.State.Players[0].Gold = 100000;
            m.State.HouseRules.BoardStampede[0] = 899;
            m.Tick();
            Assert.AreEqual(before + 10, Soldiers(m));
            Assert.Less(m.State.Players[0].Gold, 30000);
        }

        [TestCase(MapLayout.Badlands)]
        [TestCase(MapLayout.Wheelhouse)]
        public void TheBotStrikesBargains(MapLayout map)
        {
            var m = New(map);
            Play(m, 4000);
            Assert.AreEqual(2, Side(m).Uses);
        }

        [Test]
        public void ASaveInTheMiddleOfABargainGoesOnTheSame() { SavesAndGoesOn("hag", x => x.Deal >= 0); }
    }
}
