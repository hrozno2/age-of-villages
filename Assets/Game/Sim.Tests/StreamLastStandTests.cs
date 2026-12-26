using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The powers of Death March, two for each people (owner, 26 Dec 2026), see StreamLastStand.</summary>
    public class StreamLastStandTests
    {
        // Death March has begun, nobody else is about, and everyone is rich.
        static Match New(string race, string theirs = "human")
        {
            var m = StreamPeoplesKit.New(race, theirs);
            m.Tick();
            TestWorld.NoHeroes(m);
            m.State.HouseRules.Posts.Clear();
            m.State.Units.RemoveAll(u => !u.IsHero);
            m.Defs.houseRules.stream.deathMarchTicks = 1;
            return m;
        }

        static void Buy(Match m) { StreamPeoplesKit.Send(m, new BuyLastStand { Player = 0 }); Assert.IsTrue(StreamLastStand.Side(m.State, 0).Buff); }
        static void Cast(Match m, int lane = 1) { StreamPeoplesKit.Send(m, new CastLastStand { Player = 0, Lane = lane }); Assert.AreEqual(1, StreamLastStand.Side(m.State, 0).Casts); }
        static Building Hall(Match m, int player) { return m.State.Buildings.Find(b => b.Owner == player && m.Defs.buildings[b.Def].id == Placement.TownHallId); }
        static Vec2i Middle(Match m) { return Geo.TileCenter(new TilePos(m.State.Map.Width / 2, m.State.Map.Height / 2)); }

        static Unit Soldier(Match m, int player, Vec2i at, string id = "deputy")
        {
            var u = StreamPeoplesKit.Soldier(m, player, id, at);
            u.Lane = 1; u.Hp = u.MaxHp = 10000;
            return u;
        }

        static Vec2i By(Vec2i p, int x) { return new Vec2i(p.X + x, p.Y); }

        // Two of player 1's soldiers side by side; the first falls. What the second lost.
        static int LossBesideTheFallen(string race)
        {
            var m = New(race);
            Buy(m);
            var at = Middle(m);
            var falls = Soldier(m, 1, at); var beside = Soldier(m, 1, By(at, 1000));
            falls.Hp = 0;
            m.Tick(); m.Tick(); m.Tick();
            return 10000 - beside.Hp;
        }

        [Test] public void NothingIsForSaleBeforeDeathMarch()
        {
            var m = New("human");
            m.Defs.houseRules.stream.deathMarchTicks = 27000;
            int gold = m.State.Players[0].Gold;
            StreamPeoplesKit.Send(m, new BuyLastStand { Player = 0 }); StreamPeoplesKit.Send(m, new CastLastStand { Player = 0, Lane = 1 });
            Assert.IsFalse(StreamLastStand.Side(m.State, 0).Buff);
            Assert.AreEqual(0, StreamLastStand.Side(m.State, 0).Casts);
            Assert.GreaterOrEqual(m.State.Players[0].Gold, gold);
        }

        [Test] public void EachCastDoublesThePriceAndTheNextWaits()
        {
            var m = New("orc");
            var r = StreamLastStand.Rules(m.Defs);
            Cast(m);
            Assert.AreEqual(r.spellCost.gold * 2, StreamLastStand.SpellCost(m.State, m.Defs, 0).gold);
            StreamPeoplesKit.Send(m, new CastLastStand { Player = 0, Lane = 1 });
            Assert.AreEqual(1, StreamLastStand.Side(m.State, 0).Casts, "it has to wait");
            StreamPeoplesKit.Run(m, r.waitTicks);
            StreamPeoplesKit.Send(m, new CastLastStand { Player = 0, Lane = 1 });
            Assert.AreEqual(2, StreamLastStand.Side(m.State, 0).Casts);
        }

        [Test] public void HumansBlowUpWhenTheyFall()
        {
            var m = New("human");
            Buy(m);
            var at = Middle(m);
            var falls = Soldier(m, 0, at); var foe = Soldier(m, 1, By(at, 1900)); var friend = Soldier(m, 0, By(at, -1500));
            falls.Hp = 0;
            foe.Damage = friend.Damage = 0;
            m.Tick(); m.Tick(); m.Tick();
            Assert.LessOrEqual(foe.Hp, 7500);
            Assert.AreEqual(10000, friend.Hp, "never their own");
        }

        [Test] public void ThornsAndIceBurstOutOfFallenEnemies()
        {
            Assert.GreaterOrEqual(LossBesideTheFallen("elf"), 2000);
            Assert.GreaterOrEqual(LossBesideTheFallen("glacian"), 3000);
            Assert.AreEqual(0, LossBesideTheFallen("orc"));
        }

        [Test] public void TheTrainRunsThroughToTheEnemysHall()
        {
            var m = New("human");
            var foe = Soldier(m, 1, Middle(m)); foe.StunTicks = 100000;
            int hall = Hall(m, 1).Hp, own = Hall(m, 0).Hp;
            Cast(m);
            StreamPeoplesKit.Run(m, StreamLastStand.Of(m.State, m.Defs, 0).spell.ticks);
            Assert.Less(Hall(m, 1).Hp, hall, "it reached the hall");
            Assert.AreEqual(own, Hall(m, 0).Hp);
            Assert.AreEqual(0, m.State.HouseRules.LastStand.Movers.Count, "and is gone");
        }

        [Test] public void BullsRunDownEveryTrail()
        {
            var m = New("orc");
            int hall = Hall(m, 1).Hp;
            Cast(m);
            Assert.AreEqual(3, m.State.HouseRules.LastStand.Movers.Count);
            StreamPeoplesKit.Run(m, StreamLastStand.Of(m.State, m.Defs, 0).spell.ticks);
            Assert.Less(Hall(m, 1).Hp, hall);
        }

        [Test] public void BurningBootsSetBuildingsOnFire()
        {
            var m = New("orc");
            Buy(m);
            var hall = Hall(m, 1);
            int before = hall.Hp;
            var o = Soldier(m, 0, MovementSystem.NearestPoint(m.Defs, hall, By(Defence.HallCentre(m.State, m.Defs, 1), 9000)));
            o.Damage = 0; o.StunTicks = 15;
            StreamPeoplesKit.Run(m, 12);
            m.State.Units.Remove(o);
            int then = hall.Hp;
            Assert.Less(then, before);
            StreamPeoplesKit.Run(m, 30);
            Assert.Less(hall.Hp, then, "it burns on after the soldier has gone");
            StreamPeoplesKit.Run(m, 100);
            Assert.AreEqual(0, m.State.HouseRules.LastStand.Fires.Count, "and goes out");
        }

        [Test] public void TheForestWalksToTheEnemysHall()
        {
            var m = New("elf");
            int hall = Hall(m, 1).Hp;
            Cast(m);
            Assert.AreEqual(1, m.State.HouseRules.LastStand.Movers.Count, "no Grove: one tree from the town");
            StreamPeoplesKit.Run(m, StreamLastStand.Of(m.State, m.Defs, 0).spell.ticks);
            Assert.Less(Hall(m, 1).Hp, hall);
        }

        [Test] public void TheLongNightStopsNewSoldiers()
        {
            var m = New("glacian");
            m.State.HouseRules.Posts.Clear();
            int def = TestWorld.Def(m, "sheriff");
            for (int r = 4, done = 0; r < 14 && done == 0; r++)
                for (int x = -r; x <= r && done == 0; x++)
                {
                    var hall = m.State.Map.TownHalls[1];
                    var at = new TilePos(hall.X + x, hall.Y - r);
                    if (Placement.Validate(m.State, m.Defs, 1, def, at) != PlacementResult.Ok) continue;
                    StreamPeoplesKit.Send(m, new PlaceBuilding { Player = 1, Def = def, Origin = at });
                    done = 1;
                }
            var b = m.State.Buildings.Find(x => x.Owner == 1 && x.Def == def);
            Assert.IsNotNull(b);
            for (int i = 0; i < 900 && !b.Complete; i++) { b.BuildProgress = m.Defs.buildings[def].buildTicks; m.Tick(); }
            Cast(m);
            int soldiers = m.State.Units.Count(u => u.Owner == 1);
            StreamPeoplesKit.Run(m, 290);
            Assert.LessOrEqual(m.State.Units.Count(u => u.Owner == 1), soldiers, "frozen");
            StreamPeoplesKit.Run(m, 200);
            Assert.Greater(m.State.Units.Count(u => u.Owner == 1), soldiers, "thawed");
        }

        [Test] public void StormRoundsJump()
        {
            var m = New("ancient_elf");
            Buy(m);
            var at = Middle(m);
            var by = Soldier(m, 0, at, "gunslinger"); by.StunTicks = 0;
            var foes = Enumerable.Range(0, 3).Select(i => Soldier(m, 1, By(at, 2000 + i * 300))).ToList();
            foreach (var f in foes) { f.StunTicks = 100000; }
            m.Tick(); m.Tick();
            Assert.IsTrue(foes.All(f => f.Hp < 10000), "one hit and two jumps");
        }

        [Test] public void TheStormCrawlsToTheHall()
        {
            var m = New("ancient_elf");
            int hall = Hall(m, 1).Hp;
            Cast(m);
            StreamPeoplesKit.Run(m, StreamLastStand.Of(m.State, m.Defs, 0).spell.ticks + 1);
            Assert.Less(Hall(m, 1).Hp, hall);
            Assert.AreEqual(0, m.State.HouseRules.LastStand.Movers.Count);
        }

        [Test] public void AHagsSoldierGetsUpOnceAsAGhost()
        {
            var m = New("hag");
            Buy(m);
            var at = Middle(m);
            Soldier(m, 0, at).Hp = 0;
            m.Tick(); m.Tick();
            var ghost = m.State.Units.Single(u => u.Owner == 0 && !u.IsHero);
            Assert.IsTrue(StreamLastStand.Ghost(m.State, ghost));
            Assert.AreEqual(5000, ghost.Hp);
            Assert.IsTrue(StreamLate.Flies(m.State, m.Defs, ghost), "through walls");
            ghost.Hp = 0;
            m.Tick(); m.Tick();
            Assert.AreEqual(0, m.State.Units.Count(u => u.Owner == 0 && !u.IsHero), "only once");
        }

        [Test] public void AFinalBargainTurnsATrailForAWhile()
        {
            var m = New("hag");
            var at = Middle(m);
            var one = Soldier(m, 1, at); var other = Soldier(m, 1, By(at, 3000));
            other.Lane = 0; one.Damage = other.Damage = 0;
            Cast(m);
            Assert.AreEqual(0, one.Owner);
            Assert.AreEqual(1, other.Owner, "another trail");
            StreamPeoplesKit.Run(m, StreamLastStand.Of(m.State, m.Defs, 0).spell.ticks + 1);
            Assert.AreEqual(1, one.Owner, "and back");
        }

        [Test] public void AMatchInTheMiddleOfASpellLoadsTheSame()
        {
            foreach (var race in new[] { "human", "elf", "hag", "orc" })
            {
                var d = TestWorld.LoadDefs();
                d.houseRules.stream.deathMarchTicks = 1;
                var session = new MatchSession(MapLayout.Badlands, 1, 5, 0, d, races: new[] { race, "glacian" }, houseRules: Stream.Id);
                for (int i = 0; i < 600; i++) session.Step();
                foreach (var p in session.Match.State.Players) p.Wood = p.Stone = p.Gold = p.Food = 5000000;
                session.Match.Enqueue(new BuyLastStand { Player = 0 }); session.Match.Enqueue(new CastLastStand { Player = 0, Lane = 1 });
                for (int i = 0; i < 60; i++) session.Step();
                Assert.AreEqual(1, StreamLastStand.Side(session.Match.State, 0).Casts, race);
                var fresh = TestWorld.LoadDefs();
                fresh.houseRules.stream.deathMarchTicks = 1;
                var back = Snapshot.Restore(SaveFile.Parse(SaveFile.From(session).Write()), fresh, new List<string>());
                Assert.AreEqual(session.Match.Checksum(), back.Match.Checksum(), race);
                for (int i = 0; i < 100; i++) { session.Step(); back.Step(); }
                Assert.AreEqual(session.Match.Checksum(), back.Match.Checksum(), race + " plays on the same");
            }
        }
    }
}
