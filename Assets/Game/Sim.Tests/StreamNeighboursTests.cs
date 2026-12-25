using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static AgeOfVillages.Sim.Tests.StreamPeoplesKit;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game's good neighbours: which buildings link, and what each pair of the data does.</summary>
    public class StreamNeighboursTests
    {
        static Match Town(string race = "human")
        {
            var m = New(race);
            TestWorld.NoHeroes(m);
            m.State.Tech.Players[0].HallTier = 3;
            return m;
        }

        static int Def(Match m, string id) { return DefIndex.Building(m.Defs, id); }

        static NeighbourPair Pair(Match m, string id) { return StreamNeighbours.Pairs(m.Defs).Find(p => p.id == id); }

        static bool Linked(Match m, string pair, Building a)
        {
            return StreamNeighbours.Links(m.State, m.Defs).Any(l => StreamNeighbours.Pairs(m.Defs)[l.Pair].id == pair && l.A == a.Id && l.Works);
        }

        /// <summary>A finished building of player 0 at this corner, put down past the rules of placing: only who touches whom matters here.</summary>
        static Building At(Match m, string id, int x, int y)
        {
            var def = m.Defs.buildings[Def(m, id)];
            var b = new Building { Id = m.State.NextEntityId++, Owner = 0, Def = Def(m, id), Origin = new TilePos(x, y), Hp = def.hp, Complete = true, BuildProgress = def.buildTicks };
            m.State.Buildings.Add(b);
            m.State.Occupancy.Set(b, def);
            Stream.Placed(m.State, m.Defs, b);
            b.Workers = b.Assigned = def.workers;
            StreamNeighbours.Refresh(m.State, m.Defs);
            return b;
        }

        // A free 12 x 8 field in the town, and its lowest corner.
        static TilePos Field(Match m)
        {
            var hall = m.State.Map.TownHalls[0];
            for (int r = 4; r < 40; r++)
                for (int y = hall.Y - r; y <= hall.Y + r; y++)
                    for (int x = hall.X - r; x <= hall.X + r; x++)
                    {
                        bool free = true;
                        for (int j = 0; j < 8 && free; j++) for (int i = 0; i < 12 && free; i++) free = Placement.InZone(m.State, m.Defs, 0, new TilePos(x + i, y + j)) && Placement.Walkable(m.State, x + i, y + j);
                        if (free) return new TilePos(x, y);
                    }
            Assert.Fail("no field");
            return default(TilePos);
        }

        static int Soldiers(Match m) { return m.State.Units.Count(u => u.Owner == 0 && !u.IsHero && u.Hp > 0); }

        [Test]
        public void OnlyFriendsThatTouchWallToWallLinkAndASecondCopyAddsNothing()
        {
            var m = Town(); var o = Field(m);
            var house = At(m, "house", o.X, o.Y);
            At(m, "saloon", o.X + 2, o.Y + 2);
            Assert.IsFalse(Linked(m, "saloonrow", house), "a corner does not count");
            At(m, "saloon", o.X + 3, o.Y);
            Assert.IsFalse(Linked(m, "saloonrow", house), "nor does a gap");
            var saloon = At(m, "saloon", o.X, o.Y + 2);
            Assert.IsTrue(Linked(m, "saloonrow", house));
            Assert.AreEqual(100, StreamNeighbours.Percent(m.State, m.Defs, house, StreamNeighbours.Growth));
            At(m, "saloon", o.X + 2, o.Y - 1);
            Assert.AreEqual(100, StreamNeighbours.Percent(m.State, m.Defs, house, StreamNeighbours.Growth), "a second Saloon adds nothing");
            Assert.AreEqual(1, StreamNeighbours.Links(m.State, m.Defs).Count(l => l.A == house.Id));
            m.State.Buildings.RemoveAll(b => b.Def == saloon.Def);
            saloon.Complete = false;
            m.State.Buildings.Add(saloon);
            StreamNeighbours.Refresh(m.State, m.Defs);
            Assert.IsFalse(Linked(m, "saloonrow", house), "a site helps nobody yet");
            Assert.AreEqual(1, StreamNeighbours.Links(m.State, m.Defs).Count(l => l.A == house.Id), "but the link shows");
        }

        [Test]
        public void ASaloonDoublesAHousesGrowth()
        {
            int Grown(bool with)
            {
                var m = Town(); var o = Field(m);
                At(m, "house", o.X, o.Y);
                At(m, "saloon", o.X + (with ? 2 : 5), o.Y);
                m.State.Players[0].Population = 1; m.State.Players[0].GrowthProgress = 0;
                Run(m, 20);
                return m.State.Players[0].GrowthProgress;
            }
            int hall = TestWorld.LoadDefs().buildings.Find(b => b.id == "townhall").growthPoints, house = TestWorld.LoadDefs().buildings.Find(b => b.id == "house").growthPoints;
            int plain = Grown(false), row = Grown(true);
            Assert.Greater(plain, 0);
            Assert.AreEqual(plain * (hall + 2 * house) / (hall + house), row);
        }

        [Test]
        public void ASmithyArmsOnlyTheBuildingItTouches()
        {
            var m = Town(); var o = Field(m);
            var armed = At(m, "sheriff", o.X, o.Y);
            At(m, "smithy", o.X + 2, o.Y);
            var plain = At(m, "sheriff", o.X + 7, o.Y);
            int unit = Unit(m, "deputy");
            var a = Stream.Field(m.State, m.Defs, armed, 0, unit);
            var b = Stream.Field(m.State, m.Defs, plain, 0, unit);
            Assert.AreEqual(Stream.Better(m.State, m.Defs, plain, unit, "damage") + 40, Stream.Better(m.State, m.Defs, armed, unit, "damage"));
            Assert.Greater(a.PlainDamage, b.PlainDamage);
            Assert.AreEqual(b.MaxHp, a.MaxHp);
            Assert.AreNotEqual(0, a.Gifts, "it carries the glowing steel");
            Assert.AreEqual(0, b.Gifts);
        }

        [Test]
        public void TowersSplashOnlyBesideARunningGeneratorAndHitHalfAgainAsHardBesideARange()
        {
            var m = Town(); var o = Field(m);
            var tower = At(m, "watchtower", o.X, o.Y);
            var foe = Soldier(m, 1, "deputy", Geo.TileCenter(o));
            int plain = TownTech.TowerDamage(m.State, m.Defs, tower, foe);
            Assert.AreEqual(36, plain, "as strong as before: 12 with 100% from power and 100% from the fort");
            Assert.IsFalse(CombatSystem.Splashes(m.State, m.Defs, tower));
            At(m, "range", o.X, o.Y + 1);
            Assert.AreEqual(54, TownTech.TowerDamage(m.State, m.Defs, tower, foe));
            var gen = At(m, "generator", o.X + 1, o.Y);
            Assert.IsTrue(CombatSystem.Splashes(m.State, m.Defs, tower));
            gen.Workers = 0;
            StreamNeighbours.Refresh(m.State, m.Defs);
            Assert.IsFalse(CombatSystem.Splashes(m.State, m.Defs, tower), "a Generator that stopped helps nobody");
            foreach (var b in m.State.Buildings.Where(b => m.Defs.buildings[b.Def].laneTier > 0)) Assert.IsTrue(CombatSystem.Splashes(m.State, m.Defs, b), "the trails' towers always do");
        }

        [Test]
        public void AMillGrindsForOneField()
        {
            var m = Town(); var o = Field(m);
            var first = At(m, "farm", o.X, o.Y);
            long made = EconomySystem.BuildingOutputPerMinute(m.State, m.Defs, first);
            Assert.AreEqual(90000, made, "what a Farm always made here");
            At(m, "windmill", o.X + 2, o.Y);
            var second = At(m, "farm", o.X + 3, o.Y);
            Assert.IsTrue(Linked(m, "millfield", first));
            Assert.IsFalse(Linked(m, "millfield", second));
            Assert.AreEqual(made * 3 / 2, EconomySystem.BuildingOutputPerMinute(m.State, m.Defs, first), "half again as much, counted once");
            Assert.AreEqual(made, EconomySystem.BuildingOutputPerMinute(m.State, m.Defs, second));
        }

        [Test]
        public void EveryThirdDeputyBringsAFriendAndTheTownHasRoomForThem()
        {
            int Sent(bool with)
            {
                var m = Town(); var o = Field(m);
                var office = At(m, "sheriff", o.X, o.Y);
                At(m, "saloon", o.X + (with ? 2 : 5), o.Y);
                int room = StreamNeighbours.Room(m.State, m.Defs, 0);
                Assert.AreEqual(with ? Pair(m, "lastcall").room : 0, room);
                int before = m.State.NextEntityId, seen = 0;
                for (int i = 0; i < 6 * 36 + 5; i++) { office.Workers = 1; office.HandSet = true; office.Assigned = 1; m.Tick(); }
                foreach (var u in m.State.Units) if (u.Owner == 0 && u.Id >= before) seen++;
                return seen;
            }
            int plain = Sent(false);
            Assert.GreaterOrEqual(plain, 6);
            Assert.AreEqual(plain + plain / 3, Sent(true));
        }

        [TestCase("range", "powderhouse", "gunslinger", true)]
        [TestCase("teslaworkshop", "conjurer", "sparker", false)]
        [TestCase("stable", "farm", "rider", false)]
        public void ASoldiersFirstHitGoesOffOnce(string home, string friend, string kind, bool blast)
        {
            var m = Town(); var o = Field(m);
            At(m, "generator", o.X + 6, o.Y); m.State.Players[0].Wood = 5000000;
            var post = At(m, home, o.X, o.Y);
            At(m, friend, o.X, o.Y + 2);
            PowerSystem.Step(m.State, m.Defs);
            var u = Stream.Field(m.State, m.Defs, post, 0, Unit(m, kind));
            Assert.AreNotEqual(0, u.Gifts, "it leaves with a first hit");
            m.State.Units.RemoveAll(x => x != u);
            var hit = Soldier(m, 1, "ironwagon", new Vec2i(u.Pos.X + 1000, u.Pos.Y));
            var near = Soldier(m, 1, "ironwagon", new Vec2i(u.Pos.X + 1000, u.Pos.Y + 1200));
            var damage = new int[3]; var stun = new int[3];
            StreamNeighbours.FirstHit(m.State, m.Defs, u, hit, damage, stun);
            var got = blast ? damage : stun;
            Assert.Greater(got[1], 0, "the one it hits");
            if (kind == "rider") Assert.AreEqual(0, got[2], "a Rider knocks down one"); else Assert.Greater(got[2], 0, "and the one beside it");
            Assert.AreEqual(0, got[0], "never itself");
            Assert.AreEqual(0, u.Gifts, "spent");
            Assert.AreEqual(1, m.State.HouseRules.Events.Count(e => e.Kind == HouseRuleEventKind.Neighbour));
        }

        [Test]
        public void AFirstHitReachesTheFightAndAStunSparesHeroes()
        {
            var m = New("human"); var o = Field(m);
            At(m, "farm", o.X, o.Y + 2);
            var post = At(m, "stable", o.X, o.Y);
            Run(m, 2);
            var u = Stream.Field(m.State, m.Defs, post, 0, Unit(m, "rider"));
            var hero = m.State.Units.First(x => x.IsHero && x.Owner == 1);
            int gifts = u.Gifts;
            StreamNeighbours.FirstHit(m.State, m.Defs, u, hero, new int[m.State.Units.Count], new int[m.State.Units.Count]);
            Assert.AreEqual(gifts, u.Gifts, "a hero is not knocked down: the charge waits");
            var foe = Soldier(m, 1, "ironwagon", new Vec2i(u.Pos.X + 800, u.Pos.Y));
            bool down = false;
            for (int i = 0; i < 60 && !down; i++) { m.Tick(); down = foe.StunTicks > 0; }
            Assert.IsTrue(down, "the fight itself uses the charge");
            Assert.AreEqual(0, u.Gifts);
        }

        [Test]
        public void AJailingATrainAndAChestPay()
        {
            var m = New("human"); var o = Field(m); var s = m.State;
            s.Tech.Players[0].HallTier = 3;
            At(m, "sheriff", o.X, o.Y);
            var jail = At(m, "jail", o.X + 2, o.Y);
            var hero = s.Heroes.First(h => h.Owner == 1);
            hero.RespawnTicks = 100;
            int before = Soldiers(m);
            StreamPlaces.HeroDown(s, m.Defs, hero, Geo.TileCenter(jail.Origin));
            Assert.AreEqual(before + 4, Soldiers(m), "Lock and Key");

            At(m, "railstation", o.X, o.Y + 2);
            s.HouseRules.TrainWait[0] = 1;
            m.Tick();
            Assert.AreEqual(m.Defs.houseRules.stream.places.trainSoldiers + 4, s.HouseRules.Events.Last(e => e.Kind == HouseRuleEventKind.TrainIn).Gold, "Troop Train");

            At(m, "saloon", o.X + 6, o.Y); At(m, "market", o.X + 8, o.Y); At(m, "market", o.X + 6, o.Y + 2);
            var p = Pair(m, "peddlersstop");
            while (s.Tick % p.every != p.every - 5) m.Tick();
            int chests = s.HouseRules.Events.Count(e => e.Kind == HouseRuleEventKind.Neighbour && StreamNeighbours.Pairs(m.Defs)[e.Gold].id == p.id);
            Assert.AreEqual(0, chests);
            Run(m, 10);
            Assert.AreEqual(1, s.HouseRules.Events.Count(e => e.Kind == HouseRuleEventKind.Neighbour && StreamNeighbours.Pairs(m.Defs)[e.Gold].id == p.id), "one peddler for two Marketplaces");
        }

        [Test]
        public void EachPeopleHasItsOwnPairAndNoOther()
        {
            var human = Town(); var o = Field(human);
            var house = At(human, "house", o.X, o.Y);
            At(human, "sheriff", o.X + 2, o.Y);
            Assert.IsTrue(Linked(human, "calledtoarms", house));
            Soldier(human, 1, "deputy", Geo.TileCenter(new TilePos(o.X + 5, o.Y + 5)));
            Run(human, 12);
            int raid = StreamNeighbours.Pairs(human.Defs).FindIndex(p => p.id == "calledtoarms");
            Assert.AreEqual(1, human.State.HouseRules.Events.Count(e => e.Kind == HouseRuleEventKind.Neighbour && e.Gold == raid), "one Deputy, then a rest");
            Assert.Greater(human.State.HouseRules.RaidWait[0], 0);

            var orc = Town("orc"); o = Field(orc);
            var hut = At(orc, "house", o.X, o.Y);
            var office = At(orc, "sheriff", o.X + 2, o.Y);
            At(orc, "range", o.X + 4, o.Y);
            Assert.IsFalse(Linked(orc, "calledtoarms", hut), "not for Orcs");
            Assert.IsTrue(Linked(orc, "shouldertoshoulder", office));
            int before = Soldiers(orc);
            StreamOrcs.RoarBegins(orc.State, orc.Defs, 0);
            Assert.AreEqual(before + 4, Soldiers(orc), "two out of each door");
        }

        [Test]
        public void AGroveMendsTheTrailTowerItTouchesAndMayStandByOneOnEveryMap()
        {
            var m = Town("elf"); var s = m.State;
            var tower = s.Buildings.First(b => b.Owner == 0 && m.Defs.buildings[b.Def].laneTier == 1);
            At(m, "grove", tower.Origin.X, tower.Origin.Y + 2);
            Assert.IsTrue(Linked(m, "rootedtower", tower));
            tower.Hp = 1000;
            Run(m, 41); // ticks 0, 20 and 40
            Assert.AreEqual(1000 + 3 * (TownTech.MaxHp(s, m.Defs, tower) / 100), tower.Hp);

            var without = new List<string>();
            int played = 0;
            foreach (MapLayout layout in System.Enum.GetValues(typeof(MapLayout)))
            {
                Match map;
                try { map = New("elf", layout: layout); } catch (System.ArgumentException) { continue; } // not for two towns of five
                if (map.State.Map.Lanes.Length < 3) continue;
                played++;
                var sites = new StreamNeighbours.Sites();
                sites.Prepare(map.State, map.Defs, 0, Def(map, "grove"));
                bool any = false;
                for (int y = 0; y < map.State.Map.Height && !any; y++) for (int x = 0; x < map.State.Map.Width && !any; x++) any = sites.At(x, y) > 0 && Placement.Validate(map.State, map.Defs, 0, Def(map, "grove"), new TilePos(x, y)) == PlacementResult.Ok;
                if (!any) without.Add(layout.ToString());
            }
            TestContext.WriteLine(played + " maps tried");
            CollectionAssert.IsEmpty(without, "maps where no Grove may touch a tower");
        }

        [Test]
        public void ThePreviewSaysWhatTheSpotGivesBothWays()
        {
            var m = Town(); var o = Field(m); var s = m.State;
            var house = At(m, "house", o.X, o.Y);
            var other = At(m, "house", o.X + 4, o.Y);
            var office = At(m, "sheriff", o.X + 2, o.Y + 2);
            var sites = new StreamNeighbours.Sites();
            sites.Prepare(s, m.Defs, 0, Def(m, "saloon"));
            var links = new List<NeighbourLink>();
            int worth = sites.At(o.X + 2, o.Y, links);
            CollectionAssert.AreEquivalent(new[] { house.Id, other.Id, office.Id }, links.Select(l => l.A).ToArray(), "a Saloon between them helps all three");
            Assert.AreEqual(2 * Pair(m, "saloonrow").worth + Pair(m, "lastcall").worth, worth);
            links.Clear();
            Assert.AreEqual(0, sites.At(o.X + 9, o.Y + 5, links));
            CollectionAssert.IsEmpty(links);

            At(m, "saloon", o.X + 2, o.Y);
            sites.Prepare(s, m.Defs, 0, Def(m, "saloon"));
            Assert.AreEqual(0, sites.At(o.X, o.Y + 2), "the House has its Saloon already");
            sites.Prepare(s, m.Defs, 0, Def(m, "house"));
            Assert.AreEqual(0, sites.At(o.X + 7, o.Y + 6));
            CollectionAssert.Contains(StreamNeighbours.Friends(s, m.Defs, 0, Def(m, "sheriff")).Select(i => m.Defs.buildings[i].id), "smithy");
            CollectionAssert.DoesNotContain(StreamNeighbours.Friends(s, m.Defs, 0, Def(m, "outertower")).Select(i => m.Defs.buildings[i].id), "grove", "no Groves for Humans");
        }

        [Test]
        public void ACampBringsHalfAgainAsMuchAsItTakesFromTheGround()
        {
            var m = New("human"); var s = m.State;
            var mine = Put(m, "mine");
            int point = Gathering.PointOf(s, m.Defs, mine), rich = Gathering.RichnessAt(s, m.Defs, point);
            Assert.AreEqual(18000 * rich / 100, Gathering.Load(s, m.Defs, mine), "a full load, as before the pairs");
            Assert.AreEqual(12000 * rich / 100, EconSystem.BaseLoad(s, m.Defs, mine, point), "and what it costs the vein, as before the pairs");
        }

        [Test]
        public void ALinkEndsInTheTickItsFriendComesDown()
        {
            var m = Town(); var o = Field(m); var s = m.State;
            At(m, "house", o.X, o.Y);
            var saloon = At(m, "saloon", o.X + 2, o.Y);
            Send(m, new DemolishBuilding { Player = 0, BuildingId = saloon.Id });
            for (int i = 0; i < 1000 && s.Buildings.Contains(saloon); i++) m.Tick();
            Assert.IsFalse(s.Buildings.Contains(saloon));
            CollectionAssert.IsEmpty(StreamNeighbours.Links(s, m.Defs), "a bot asks between two ticks and must hear what it hears after a load");
            var sites = new StreamNeighbours.Sites();
            sites.Prepare(s, m.Defs, 0, Def(m, "saloon"));
            Assert.AreEqual(Pair(m, "saloonrow").worth, sites.At(o.X + 2, o.Y));
        }

        [Test]
        public void TwoSoldierBuildingsThatHelpEachOtherAreOneTouch()
        {
            var m = Town("orc"); var o = Field(m); var s = m.State;
            var office = At(m, "sheriff", o.X, o.Y);
            var sites = new StreamNeighbours.Sites();
            sites.Prepare(s, m.Defs, 0, Def(m, "range"));
            var preview = new List<NeighbourLink>();
            Assert.AreEqual(Pair(m, "shouldertoshoulder").worth, sites.At(o.X + 2, o.Y, preview));
            Assert.AreEqual(1, preview.Count, "said once while placing");
            At(m, "range", o.X + 2, o.Y);
            Assert.AreEqual(1, Shown(m), "and one path once it stands");
            sites.Prepare(s, m.Defs, 0, Def(m, "stable"));
            preview.Clear();
            sites.At(o.X + 2, o.Y + 2, preview);
            Assert.AreEqual(1, preview.Count);
            At(m, "stable", o.X + 2, o.Y + 2);
            Assert.AreEqual(2, Shown(m));
            int before = Soldiers(m);
            StreamOrcs.RoarBegins(s, m.Defs, 0);
            Assert.AreEqual(before + 6, Soldiers(m), "two out of each of the three doors, however many it touches");
            foreach (var post in s.HouseRules.Posts) post.Lane = 0;
            var tower = s.Buildings.First(b => b.Owner == 1 && b.Lane == 0 && m.Defs.buildings[b.Def].laneTier == 1);
            s.Buildings.Remove(tower);
            var start = Stream.StartTower(s, m.Defs, 0, 0);
            int newest = s.NextEntityId;
            StreamOrcs.RoarBegins(s, m.Defs, 0);
            Assert.AreEqual(6, s.Units.Count(u => u.Id >= newest && Geo.DistSq(u.Pos, Geo.TileCenter(start.Origin)) < 25L * Geo.Tile * Geo.Tile), "from the own tower the trail starts at, as its other soldiers");
        }

        static int Shown(Match m) { var links = StreamNeighbours.Links(m.State, m.Defs); return Enumerable.Range(0, links.Count).Count(i => !StreamNeighbours.Again(links, i)); }

        [Test]
        public void SoldiersFromTheBuildingBesideTheStationCarryWhatItGivesThem()
        {
            var m = Town(); var o = Field(m); var s = m.State;
            var range = At(m, "range", o.X, o.Y);
            At(m, "powderhouse", o.X, o.Y + 2);
            At(m, "smithy", o.X - 2, o.Y);
            At(m, "railstation", o.X + 2, o.Y);
            Assert.IsTrue(Linked(m, "powderkeg", range));
            s.HouseRules.TrainWait[0] = 1;
            int newest = s.NextEntityId;
            m.Tick();
            var came = s.Units.Where(u => u.Owner == 0 && !u.IsHero && u.Id >= newest).ToList();
            int gunslinger = Unit(m, "gunslinger"), gifts = StreamNeighbours.Gifts(s, m.Defs, range);
            var beside = came.Where(u => u.Def == gunslinger && u.Gifts == gifts && Geo.DistSq(u.Pos, Geo.TileCenter(range.Origin)) > 100L * Geo.Tile * Geo.Tile).ToList();
            Assert.AreEqual(4, beside.Count, "four with their powder and steel, off the train");
            Assert.AreEqual(4, beside.Select(u => u.Pos).Distinct().Count(), "each on its own spot");
        }

        [Test]
        public void AStunSparesTheMonstersOfTheMapToo()
        {
            var m = Town(); var o = Field(m);
            var post = At(m, "stable", o.X, o.Y);
            At(m, "farm", o.X, o.Y + 2);
            var u = Stream.Field(m.State, m.Defs, post, 0, Unit(m, "rider"));
            m.State.Units.RemoveAll(x => x != u);
            var beast = Soldier(m, 1, "ironwagon", u.Pos);
            beast.Owner = Camps.Neutral;
            var stun = new int[2];
            StreamNeighbours.FirstHit(m.State, m.Defs, u, beast, new int[2], stun);
            Assert.AreEqual(0, stun[1], "a stream of Riders would hold the Red Ghost for good");
            Assert.AreNotEqual(0, u.Gifts, "the charge waits for a soldier");
        }

        [Test]
        public void TheIceLetsASoldierFromAHotSpringComeUpAwake()
        {
            var m = Town("glacian"); var o = Field(m); var s = m.State;
            var office = At(m, "sheriff", o.X, o.Y);
            At(m, "bathhouse", o.X + 2, o.Y);
            Send(m, new SetBuildingLane { Player = 0, BuildingId = office.Id, Lane = 0 });
            Send(m, new OpenGallery { Player = 0, Lane = 0 });
            var side = StreamGlacians.Of(s, m.Defs, 0);
            for (int i = 0; i < 1200 && side.Under.Count == 0; i++) m.Tick();
            Assert.Greater(side.Under.Count, 0);
            int id = side.Under[0].Id;
            for (int i = 0; i < 600 && side.Under.Exists(u => u.Id == id); i++) m.Tick();
            var up = s.Units.Find(u => u.Id == id);
            Assert.IsNotNull(up, "it came up");
            Assert.AreEqual(0, up.StunTicks, "wide awake");
        }

        [Test]
        public void ASlowCandlePutsTheHagsPriceOff()
        {
            int Due(bool with)
            {
                var m = Town("hag"); var o = Field(m); var s = m.State;
                At(m, "apothecary", o.X, o.Y);
                At(m, "saloon", o.X + (with ? 2 : 5), o.Y);
                var side = StreamHags.Of(s, m.Defs, 0);
                side.OfferA = 0; side.OfferB = 1; // the Heavy Purse
                Send(m, new StrikeBargain { Player = 0, Place = 0 });
                int from = s.Tick;
                for (int i = 0; i < 4000 && side.Deal >= 0; i++) { m.Tick(); s.Buildings.RemoveAll(b => with && i == 100 && b.Def == Def(m, "saloon")); }
                Assert.AreEqual(-1, side.Deal, "it is paid, though the Saloon fell meanwhile");
                return s.Tick - from;
            }
            Assert.AreEqual(Due(false) + 300, Due(true));
        }

        [Test]
        public void TheSentencesTakeTheirNumbersFromTheData()
        {
            var d = TestWorld.LoadDefs();
            foreach (var p in StreamNeighbours.Pairs(d))
            {
                Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(p.text, @"\d|\b(two|three|four|third|half|twice)\b"), p.id + " has a number typed in: " + p.text);
                Assert.LessOrEqual(StreamNeighbours.Says(p).Length, 90, p.id + " is too long to read beside the pointer");
            }
            var row = StreamNeighbours.Pairs(d).Find(p => p.id == "lastcall");
            row.every = 7; row.count = 9;
            StringAssert.Contains("7", StreamNeighbours.Says(row));
            StringAssert.Contains("9", StreamNeighbours.Says(row));
        }

        [Test]
        public void TheBotPutsFriendsSideBySide()
        {
            var m = New("human", seed: 3);
            var bots = new[] { new BotController(1, 3), new BotController(0, 3 + 7919) };
            var orders = new List<Command>();
            for (int t = 0; t < 7000 && m.State.Winner == Winner.None; t++)
            {
                if (t % MatchSession.BotThinkInterval == 0) foreach (var b in bots) { orders.Clear(); b.Think(m, orders); foreach (var c in orders) m.Enqueue(c); }
                m.Tick();
            }
            int links = StreamNeighbours.Links(m.State, m.Defs).Count(l => l.Works);
            Assert.GreaterOrEqual(links, 6, "links in both towns by minute 12");
        }

        [Test]
        public void ItIsSavedAndTheNormalGameHasNoneOfIt()
        {
            var session = new MatchSession(MapLayout.Badlands, 5, 5, 0, TestWorld.LoadDefs(), houseRules: "stream") { BotPlaysHuman = true };
            for (int i = 0; i < 4000; i++) session.Step();
            Assert.Greater(StreamNeighbours.Links(session.Match.State, session.Match.Defs).Count, 0);
            session.Match.State.HouseRules.RaidWait[0] = 77;
            SavesAndPlaysOn(session);

            var old = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5 }, TestWorld.LoadDefs());
            CollectionAssert.IsEmpty(StreamNeighbours.Links(old.State, old.Defs));
            Assert.AreEqual(12, old.Defs.buildings[Def(old, "watchtower")].towerDamage);
            Assert.AreEqual(12, old.Defs.gather.haulerLoad);
        }

        [Test]
        public void BadPairsAreCaughtWithAWord()
        {
            string Fault(System.Action<NeighbourPair> change)
            {
                var d = TestWorld.LoadDefs();
                CollectionAssert.IsEmpty(DefIndex.Validate(d));
                change(d.houseRules.stream.neighbours[0]);
                return string.Join("\n", DefIndex.Validate(d));
            }
            StringAssert.Contains("'nope' is not a building", Fault(p => p.b[0] = "nope"));
            StringAssert.Contains("unknown effect 'magic'", Fault(p => p.effect = "magic"));
            StringAssert.Contains("does nothing", Fault(p => p.amount = 0));
            StringAssert.Contains("needs a name", Fault(p => p.text = ""));
            StringAssert.Contains("is no people", Fault(p => p.race = "martian"));
            StringAssert.Contains("an id of its own", Fault(p => p.id = "millfield"));
            StringAssert.Contains("unknown {cuont}", Fault(p => p.text = "{cuont} more"));
        }
    }
}
