using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Playtest: a minimap alert where a tower or building is under attack (AttackAlerts decides which and how often).
    public class AttackAlertsTests
    {
        static Match World(out Building tower, out Building house)
        {
            var m = TestWorld.NewMatch();
            house = TestWorld.CompleteBuilding(m, 0, "house", 16, 20);
            tower = TestWorld.CompleteBuilding(m, 0, "watchtower", 18, 20);
            return m;
        }

        [Test]
        public void ABuildingThatLosesHealthIsFlaggedOnceThenLeftQuietForEightSeconds()
        {
            var m = World(out var tower, out _);
            var s = m.State;
            var alerts = new AttackAlerts();
            Assert.AreEqual(0, alerts.Scan(s, 0), "the first look only learns the town");

            s.Tick++; tower.Hp -= 5;
            Assert.AreEqual(1, alerts.Scan(s, 0));
            Assert.AreEqual(tower.Id, alerts[0].BuildingId);
            Assert.AreEqual(tower.Origin.X, alerts[0].Origin.X);
            Assert.AreEqual(tower.Origin.Y, alerts[0].Origin.Y);
            Assert.AreEqual(tower.Def, alerts[0].Def);
            Assert.IsFalse(alerts[0].Fell);
            Assert.AreEqual(0, alerts.Scan(s, 0), "a second look in the same tick raises nothing");
            Assert.AreEqual(0, alerts.Count);

            // Hit every tick: quiet until 8 s after the flag, then flagged again.
            for (int i = 1; i < AttackAlerts.QuietTicks; i++)
            {
                s.Tick++; tower.Hp -= 1;
                Assert.AreEqual(0, alerts.Scan(s, 0), "quiet " + i + " ticks after the flag");
            }
            s.Tick++; tower.Hp -= 1;
            Assert.AreEqual(1, alerts.Scan(s, 0), "flagged again after 8 s");
            Assert.AreEqual(2, alerts.Total);

            // No hit, no flag; mending is not a hit.
            s.Tick += AttackAlerts.QuietTicks; tower.Hp += 3;
            Assert.AreEqual(0, alerts.Scan(s, 0));
        }

        // The minimap's big marks ask every 2 s, so a mark lasts as long as the attack.
        [Test]
        public void TheQuietTimeCanBeShorter()
        {
            var m = World(out var tower, out _);
            var s = m.State;
            var alerts = new AttackAlerts(20);
            alerts.Scan(s, 0);
            int flags = 0;
            for (int i = 0; i < 41; i++) { s.Tick++; tower.Hp -= 1; flags += alerts.Scan(s, 0); }
            Assert.AreEqual(3, flags, "at once, after 2 s and after 4 s");
        }

        [Test]
        public void EachBuildingKeepsItsOwnQuietTimeAndTheEnemysAreNotOurs()
        {
            var m = World(out var tower, out var house);
            var theirs = TestWorld.CompleteBuilding(m, 1, "house", 40, 40);
            var s = m.State;
            var alerts = new AttackAlerts();
            alerts.Scan(s, 0);

            s.Tick++; tower.Hp -= 5; theirs.Hp -= 5;
            Assert.AreEqual(1, alerts.Scan(s, 0), "only our tower");
            s.Tick++; tower.Hp -= 5; house.Hp -= 5;
            Assert.AreEqual(1, alerts.Scan(s, 0), "the house is flagged though the tower was a tick ago");
            Assert.AreEqual(house.Id, alerts[0].BuildingId);

            // The other seat (a LAN guest plays side 1) sees its own buildings, starting over.
            Assert.AreEqual(0, alerts.Scan(s, 1), "a new seat learns the town first");
            s.Tick++; theirs.Hp -= 5; tower.Hp -= 5;
            Assert.AreEqual(1, alerts.Scan(s, 1));
            Assert.AreEqual(theirs.Id, alerts[0].BuildingId);
        }

        [Test]
        public void ABuildingThatFallsUnderFireIsFlaggedEvenInsideItsQuietTime()
        {
            var m = World(out var tower, out var house);
            var s = m.State;
            var alerts = new AttackAlerts();
            alerts.Scan(s, 0);
            s.Tick++; tower.Hp -= 5;
            Assert.AreEqual(1, alerts.Scan(s, 0));
            var origin = tower.Origin;
            int id = tower.Id;

            s.Tick += 5; s.Buildings.Remove(tower);
            Assert.AreEqual(1, alerts.Scan(s, 0), "the fall is flagged 5 ticks after the first flag");
            Assert.IsTrue(alerts[0].Fell);
            Assert.AreEqual(id, alerts[0].BuildingId);
            Assert.AreEqual(origin.X, alerts[0].Origin.X);
            Assert.AreEqual(origin.Y, alerts[0].Origin.Y);
            s.Tick++;
            Assert.AreEqual(0, alerts.Scan(s, 0), "once");

            // Left at 0 health in the list counts as gone too; one that goes without a hit (never attacked) does not.
            s.Tick++; house.Hp -= 5;
            Assert.AreEqual(1, alerts.Scan(s, 0));
            s.Tick++; house.Hp = 0;
            Assert.AreEqual(1, alerts.Scan(s, 0));
            Assert.IsTrue(alerts[0].Fell);
            var quiet = TestWorld.CompleteBuilding(m, 0, "house", 22, 20);
            s.Tick++;
            Assert.AreEqual(0, alerts.Scan(s, 0));
            s.Tick++; s.Buildings.Remove(quiet);
            Assert.AreEqual(0, alerts.Scan(s, 0), "gone without a hit: not an attack");
        }

        // A nearly dead trail tower left alone for a while and finished by one blow fell without a mark, ours and theirs alike.
        [Test]
        public void ATrailTowerFinishedByOneBlowAfterALullIsFlagged([Values(0, 1)] int side)
        {
            var s = new MatchSession(MapLayout.Badlands, 1, 2, 0, TestWorld.LoadDefs(), houseRules: "stream").Match.State;
            var site = s.Map.LaneTowers.First(x => x.Owner == side);
            var tower = s.Buildings.First(b => b.Origin.X == site.Origin.X && b.Origin.Y == site.Origin.Y);
            var alerts = new AttackAlerts();
            alerts.Scan(s, side);
            s.Tick++; tower.Hp = 138;
            Assert.AreEqual(1, alerts.Scan(s, side));
            for (int i = 0; i < 40; i++) { s.Tick++; Assert.AreEqual(0, alerts.Scan(s, side)); }
            s.Tick++; s.Buildings.Remove(tower);
            Assert.AreEqual(1, alerts.Scan(s, side));
            Assert.IsTrue(alerts[0].Fell);
            s.Tick++;
            Assert.AreEqual(0, alerts.Scan(s, side), "once");
        }

        // A blizzard ending scales every building's health down in one tick (WeatherSystem.AdvanceTick): no flags.
        [Test]
        public void HealthLostWhenTheWeatherTurnsIsNotAnAttack()
        {
            var m = World(out var tower, out _);
            TestWorld.NoHeroes(m);
            var s = m.State;
            s.Weather = new WeatherDef { id = "test-snow", startTick = s.Tick + 3, onTicks = 4, offTicks = 1000, buildingHpPercent = 6 };
            var alerts = new AttackAlerts();
            alerts.Scan(s, 0);
            int full = tower.Hp, lowest = tower.Hp, highest = tower.Hp;
            for (int i = 0; i < 12; i++)
            {
                m.Tick();
                highest = System.Math.Max(highest, tower.Hp);
                lowest = tower.Hp;
                Assert.AreEqual(0, alerts.Scan(s, 0), "tick " + s.Tick + ": the weather is not an attack");
            }
            Assert.Greater(highest, full, "the blizzard packed the tower");
            Assert.Less(lowest, highest, "and its end took that away again");

            s.Tick++; tower.Hp -= 5;
            Assert.AreEqual(1, alerts.Scan(s, 0), "a real hit after it still flags");
        }

        [Test]
        public void AnotherMatchOrAnEarlierTickStartsOver()
        {
            var m = World(out var tower, out _);
            var s = m.State;
            var alerts = new AttackAlerts();
            alerts.Scan(s, 0);
            s.Tick += 10; tower.Hp -= 5;
            Assert.AreEqual(1, alerts.Scan(s, 0));

            // A save loaded from earlier: the health seen later is forgotten, nothing is flagged on the first look.
            s.Tick -= 8; tower.Hp += 5;
            Assert.AreEqual(0, alerts.Scan(s, 0));
            Assert.AreEqual(0, alerts.Total);
            s.Tick++; tower.Hp -= 2;
            Assert.AreEqual(1, alerts.Scan(s, 0));

            var other = World(out var tower2, out _);
            other.State.Tick = s.Tick + 1; tower2.Hp -= 9;
            Assert.AreEqual(0, alerts.Scan(other.State, 0), "a new match is learnt first");
        }
    }
}
