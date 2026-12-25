using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static AgeOfVillages.Sim.Tests.StreamPeoplesKit;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>What a people's cards and the ground promise the player is what the rules do.</summary>
    public class PeoplesClearTests
    {
        static readonly string[] Peoples = PeoplesPlayTests.Peoples;

        static void Perk(Match m, string id)
        {
            m.State.HouseRules.BoardEarned[0] = 9;
            int i = BuildBoard.Rules(m.Defs).perks.FindIndex(p => p.id == id);
            Send(m, new PickPerk { Player = 0, Perk = i });
            Assert.IsTrue(BuildBoard.HasPerk(m.State, 0, i), id);
        }

        [Test]
        public void TowersSeeAsFarAsBothPicksSay()
        {
            var m = New("elf");
            Pick(m, "longshot", 0, 1);
            Assert.AreEqual(50, BuildBoard.TowerSightPercent(m.State, m.Defs, 0), "Treetop Watch");
            Perk(m, "lookout");
            Assert.AreEqual(100, BuildBoard.TowerSightPercent(m.State, m.Defs, 0), "and Towers See Further on top");
        }

        [Test]
        public void EachRepairKeepsItsOwnClock()
        {
            var m = New("glacian");
            TestWorld.NoHeroes(m);
            Pick(m, "frozenwall");
            Perk(m, "watertower");
            var hall = m.State.Buildings.Find(b => b.Owner == 0 && m.Defs.buildings[b.Def].id == Placement.TownHallId);
            while (m.State.Tick % 100 != 0) m.Tick();
            hall.Hp = 1;
            Run(m, 100);
            int percent = TownTech.MaxHp(m.State, m.Defs, hall) / 100;
            Assert.AreEqual(1 + 3 * percent, hall.Hp, "1% every 10 seconds and 1% every 5");
        }

        [Test]
        public void NoTwoPicksOfOneTownReadTheSame()
        {
            var r = BuildBoard.Rules(TestWorld.LoadDefs());
            foreach (var b in r.builds)
            {
                var texts = new[] { b.text }.Concat(b.town.Concat(b.boomtown).Concat(r.perks).Select(o => o.text)).ToList();
                CollectionAssert.AllItemsAreUnique(texts, b.id);
            }
        }

        // Every way through its three play styles, with the hall at its highest: what is still not for sale is what the card names.
        [Test]
        public void ACardNamesWhatItsPeopleNeverBuilds([ValueSource(nameof(Peoples))] string people)
        {
            var m = New(people);
            var board = m.State.HouseRules;
            m.State.Tech.Players[0].HallTier = 3;
            var got = new HashSet<string>();
            for (int i = 0; i < BuildBoard.Rules(m.Defs).builds.Count; i++)
                for (int pair = 0; pair < 4; pair++)
                {
                    if (!BuildBoard.Offers(m.State, m.Defs, 0, i)) continue;
                    board.BoardPick[0] = i; board.BoardTown[0] = pair % 2; board.BoardBoom[0] = pair / 2;
                    for (int def = 0; def < m.Defs.buildings.Count; def++) if (Stream.Offered(m.State, m.Defs, def, 0)) got.Add(m.Defs.buildings[def].id);
                }
            var all = m.Defs.buildings.Where((b, def) => b.id != "grove" && Stream.Offered(m.State, m.Defs, def)).Select(b => b.id);
            var never = BuildBoard.Never(m.Defs, people);
            CollectionAssert.AreEquivalent(all.Except(got), never);
            var menu = TestWorld.LoadDefs(); // no match has added the special buildings to these
            CollectionAssert.AreEqual(never.Select(id => m.Defs.buildings[DefIndex.Building(m.Defs, id)].name), BuildBoard.Never(menu, people).Select(id => StreamKinds.BuildingName(menu, id)));
        }

        [Test]
        public void EveryPeopleHasAFirstTip()
        {
            foreach (var r in TestWorld.LoadDefs().races.races) Assert.IsNotEmpty(r.tip ?? "", r.id);
        }

        [Test]
        public void ASpotTellsItsLinksBeforeTheBuildingStands()
        {
            var m = New("ancient_elf");
            Put(m, "sheriff");
            var at = Site(m, "range");
            int links = StreamAncients.LinksAt(m.State, m.Defs, 0, DefIndex.Building(m.Defs, "range"), at).Count;
            Assert.Greater(links, 0);
            Assert.AreEqual(0, StreamAncients.LinksAt(m.State, m.Defs, 0, DefIndex.Building(m.Defs, "house"), at).Count, "a House never links");
            var b = Put(m, "range");
            Assert.AreEqual(at, b.Origin);
            Assert.AreEqual(links, m.State.Buildings.Count(o => StreamAncients.Linked(m.State, m.Defs, b, o)));
            Assert.AreEqual(System.Math.Min(links, 3), StreamAncients.Sparks(m.State, m.Defs, b));
        }

        [Test]
        public void ABargainThatHelpsTheirSoldiersHasWordsForUs()
        {
            foreach (var b in TestWorld.LoadDefs().houseRules.stream.deep.covens.bargains)
                Assert.AreEqual(b.damagePercent > 0 || b.waitPercent > 0, !string.IsNullOrEmpty(b.foe), b.id);
        }
    }
}
