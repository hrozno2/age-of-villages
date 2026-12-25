using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>The wiki: what it says (<see cref="WikiBook"/>) and how it opens and closes (<see cref="WikiPage"/>).</summary>
    public class WikiTest
    {
        static WikiBook Book { get { return WikiBook.For(null); } }

        static GameDefs Defs { get { return new MatchSession(MapLayout.Badlands, 1, 5, 0, DefsLoader.Load(), houseRules: Stream.Id).Match.Defs; } }

        [Test]
        public void EverythingAMatchCanOfferHasAPage()
        {
            var d = Defs; var r = d.houseRules.stream; var book = Book;
            var missing = new List<string>();
            void Need(string id) { var e = book.Find(id); if (e == null || (e.text.Length == 0 && e.lines.Count == 0)) missing.Add(id); }
            var options = r.board.builds.SelectMany(b => new BoardOption[] { b }.Concat(b.town).Concat(b.boomtown)).ToList();
            var buildings = r.buildings.Concat(options.Where(o => o.buildings != null).SelectMany(o => o.buildings)).Append(r.groves.building).Append("townhall").Append("wall").Append("outertower").Append("innertower")
                .Concat(d.buildings.Where(b => b.upgradeOf == "watchtower").Select(b => b.id)).Distinct().ToList();
            foreach (var id in buildings)
            {
                Need("building:" + id);
                Assert.IsNotEmpty(book.Find("building:" + id)?.use ?? "", id + ": how to use it");
                Assert.IsNotEmpty(book.Find("building:" + id).text, id + ": what it does");
            }
            var soldiers = buildings.Select(id => d.buildings.Find(b => b.id == id)?.unlocksUnit).Concat(options.SelectMany(o => new[] { o.escort, o.stampedeUnit, o.roarUnit, o.faster })).Where(u => !string.IsNullOrEmpty(u)).Distinct();
            foreach (var u in soldiers)
            {
                Need("soldier:" + u);
                Assert.IsTrue(book.Find("soldier:" + u).Facts.Any(f => f.Name == "Strong") && book.Find("soldier:" + u).Facts.Any(f => f.Name == "Weak"), u + ": strong and weak against");
            }
            foreach (var h in d.heroes) { Need("hero:" + h.id); Assert.IsNotEmpty(book.Find("hero:" + h.id).text, h.id); }
            foreach (var it in d.shop.items) Need("item:" + it.id);
            foreach (var p in d.races.races) Need("people:" + p.id);
            foreach (var b in r.board.builds)
            {
                Need("style:" + b.id);
                foreach (var o in b.town.Concat(b.boomtown)) Assert.IsTrue(book.Find("style:" + b.id).lines.Any(l => l.name == o.name && l.text.Length > 0), b.id + ": " + o.name);
            }
            foreach (var o in r.board.perks) Assert.IsTrue(book.Find("bonuses").lines.Any(l => l.name == o.name));
            Assert.IsEmpty(missing);
        }

        [Test]
        public void EveryWordIsFilledInAndNothingThatIsGoneIsNamed()
        {
            var gone = new Regex(@"[{}]|\b(University|Farm|Windmill|Generator|Apothecary|Clock Tower|Jail|Monastery|Magic Workshop|relics?|great monsters?|Red Ghost|Tombstone Flyer|strong drink|audiologs?|lanes?|minions?|jungle)\b", RegexOptions.IgnoreCase);
            foreach (var e in Book.Entries)
            {
                string all = string.Join(" ", e.lines.Select(l => l.name + " " + l.text).Concat(e.Facts.Select(f => f.Name + " " + f.Text)).Prepend(e.name + " " + e.brief + " " + e.text + " " + e.use));
                Assert.IsFalse(gone.IsMatch(all), e.id + " says \"" + gone.Match(all).Value + "\": " + all);
                Assert.IsNotNull(Book.FindCategory(e.category), e.id + " stands in a category");
                Assert.IsNotEmpty(e.brief, e.id + " has a line for its card");
                foreach (var id in e.Rows.SelectMany(x => x.Pages)) Assert.IsNotNull(Book.NameOf(id), e.id + " leads to " + id);
            }
            foreach (var w in Book.Words) Assert.IsNotNull(Book.NameOf(w.Value), w.Key + " leads to " + w.Value);
        }

        [Test]
        public void SearchKnowsEverydayWordsAndQuestions()
        {
            foreach (var w in Book.Words) Assert.AreEqual(w.Value, Book.Search(w.Key).First(), w.Key);
            Assert.AreEqual("building:saloon", Book.Search("sal").First());
            Assert.IsNotEmpty(Book.Search("s"), "from the first letter");
            Assert.IsEmpty(Book.Search("zzzz"));
            // What a new player asks, as it is typed.
            Assert.AreEqual("people", Book.Search("How do I get more people?").First());
            Assert.AreEqual("building:smithy", Book.Search("What is the Smithy good for?").First());
            Assert.AreEqual("townboard", Book.Search("How do I upgrade towers?").First());
            Assert.AreEqual("trails-three", Book.Search("Why did my soldiers stop?").First());
            Assert.AreEqual("win", Book.Search("How do I win?").First());
        }

        [Test]
        public void SearchKnowsTheWordsOfTheScreen()
        {
            // What was typed, the first page, and words that must stand on it.
            foreach (var (typed, page, says) in new[]
            {
                ("fog", "fog", "dim"), ("fog of war", "fog", "dim"),
                ("colour", "smallmap", "Orange is you"), ("color", "smallmap", "Orange is you"), ("orange", "smallmap", "Orange is you"), ("blue", "smallmap", "blue is the enemy"), ("What colour am I?", "smallmap", "Orange is you"),
                ("bread", "food", "Food"), ("starving", "food", "Food"), ("Why is my bread red?", "food", "red"),
                ("perk", "bonuses", "small bonuses"), ("perks", "bonuses", "small bonuses"),
                ("demolish", "town", "Demolish"), ("boomtown", "building:townhall", "Boomtown"),
                ("neighbour", "helps", "Good neighbours are"), ("No neighbour here", "helps", "Good neighbours are"),
            })
            {
                Assert.AreEqual(page, Book.Search(typed).FirstOrDefault(), typed);
                var e = Book.Find(page);
                StringAssert.Contains(says, e.text + " " + e.use + " " + string.Join(" ", e.lines.Select(l => l.name + " " + l.text)), typed);
            }
        }

        /// <summary>The pages say what the rules do: each play style is picked in a match, and the rules are asked what it opens sooner.</summary>
        [Test]
        public void ABuildingPageNamesEveryPlayStyleThatOpensItEarly()
        {
            var m = new MatchSession(MapLayout.Badlands, 1, 5, 0, DefsLoader.Load(), houseRules: Stream.Id).Match;
            var d = m.Defs; var builds = d.houseRules.stream.board.builds;
            string gates = "Minute " + d.houseRules.stream.pace.openingTicks / 600 + " with the play style ";
            int seen = 0;
            for (int i = 0; i < builds.Count; i++)
            {
                m.State.HouseRules.BoardPick[0] = i;
                foreach (var e in Book.Entries.Where(e => e.Kind == "building" && e.Of != "wall"))
                {
                    int def = DefIndex.Building(d, e.Of);
                    string opens = e.Facts.Find(f => f.Name == "Opens")?.Text ?? "";
                    bool early = BuildBoard.MomentOf(d, def) > Moment.Gates && BuildBoard.HallTierFor(m.State, d, 0, def) == 1;
                    Assert.AreEqual(early, opens.StartsWith(gates) && opens.Split(new[] { " Otherwise " }, System.StringSplitOptions.None)[0].Contains(builds[i].name), e.id + " with " + builds[i].name + ": " + opens);
                    if (early) seen++;
                }
                foreach (var id in builds[i].early ?? new List<string>())
                    StringAssert.Contains("inute " + d.houseRules.stream.pace.openingTicks / 600, Book.Find("building:" + id).Facts.Find(f => f.Name == "Opens").Text, id);
            }
            Assert.Greater(seen, 0);
            foreach (var e in Book.Entries.Where(e => e.Kind == "building")) Debug.Log("[wiki] " + e.name + " opens: " + e.Facts.Find(f => f.Name == "Opens")?.Text);
        }

        // ---------------- In the game ----------------

        readonly HelpKeysTest keys = new HelpKeysTest();

        [UnityTest, Timeout(300000)]
        public IEnumerator ItOpensWhereThePointerIsAndGivesBackExactlyWhatWasThere()
        {
            keys.Keep();
            try
            {
                yield return CoreHudTest.StartCoreGame();
                var runner = Object.FindAnyObjectByType<MatchRunner>();
                var hud = Object.FindAnyObjectByType<HudController>();
                var end = Object.FindAnyObjectByType<EndScreen>();
                var place = Object.FindAnyObjectByType<PlacementController>();
                var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
                yield return SimWait.Ticks(runner, 5);

                yield return keys.Press(Key.H);
                Assert.AreEqual("start", end.Wiki.Showing);
                Assert.IsTrue(runner.Paused && runner.MenuUp, "the match stands still");
                var search = end.Wiki.Q<TextField>("wiki-search");
                Assert.IsTrue(search.panel.focusController.focusedElement == search, "you can type at once");
                yield return keys.Press(Key.G);
                Assert.IsFalse(hud.State.ShopOpen, "typing opens nothing");
                search.value = "barracks";
                CoreHudTest.Click(end.Wiki.Q<Button>("wiki-hit-building:sheriff"));
                Assert.AreEqual("building:sheriff", end.Wiki.Showing);
                CoreHudTest.Click(end.Wiki.Q<Button>("wiki-link-soldier:deputy"));
                CoreHudTest.Click(end.Wiki.Q<Button>("wiki-back"));
                Assert.AreEqual("building:sheriff", end.Wiki.Showing);
                CoreHudTest.Click(end.Wiki.Q<Button>("wiki-forward"));
                Assert.AreEqual("soldier:deputy", end.Wiki.Showing);
                yield return keys.Press(Key.Escape);
                Assert.IsNull(end.Wiki);
                Assert.IsFalse(runner.Paused || runner.MenuUp || end.MenuOpen, "the match goes on");

                int smithy = DefIndex.Building(d, "smithy");
                HoverCard.Show(hud.BuildBar.Buttons[0], () => GameCards.ForBuilding(s, d, me, smithy));
                yield return keys.Press(Key.H);
                Assert.AreEqual("building:smithy", end.Wiki.Showing, "the card's page");
                end.CloseWiki();
                HoverCard.Hide();
                int hall = s.Occupancy.BuildingAt(s.Map.TownHalls[me]);
                place.Select(hall);
                yield return null; yield return null;
                yield return keys.Press(Key.H);
                Assert.AreEqual("building:townhall", end.Wiki.Showing, "the selected building's page");
                yield return keys.Press(Key.Escape);
                Assert.AreEqual(hall, place.SelectedBuildingId, "still selected");
                place.Select(0);

                end.OpenMenu();
                CoreHudTest.Click(hud.Root.Q<Button>("pause-help"));
                yield return keys.Press(Key.Escape);
                Assert.IsNull(end.Wiki);
                Assert.IsTrue(end.MenuOpen && runner.Paused, "back in the pause menu");
                end.Resume();

                typeof(MatchRunner).GetProperty("Lan").SetValue(runner, true);
                end.ShowWiki(null);
                Assert.IsFalse(runner.Paused, "a match over the network goes on");
                end.CloseWiki();
                typeof(MatchRunner).GetProperty("Lan").SetValue(runner, false);
            }
            finally { keys.PutBack(); }
        }

        /// <summary>Waits until every picture that was asked for is taken.</summary>
        public static IEnumerator Photos()
        {
            for (int f = 0; f < 200 && PortraitStudio.Left > 0; f++) yield return null;
            yield return null; yield return null;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator PicturesOfTheWiki()
        {
            keys.Keep();
            try
            {
                yield return CoreHudTest.StartCoreGame();
                var doc = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>();
                var end = Object.FindAnyObjectByType<EndScreen>();
                yield return SimWait.Ticks(Object.FindAnyObjectByType<MatchRunner>(), 5);
                string only = System.Environment.GetEnvironmentVariable("AOV_WIKI_PAGES") ?? "start,trails-three,buildings,building:saloon,building:sheriff,soldiers,soldier:rider,heroes,hero:marshal,items,item:pinebox,styles,style:ironhorse,peoples,people:hag,defence,townboard,helps,trails,win,keys,?barracks,?zzzz";
                foreach (var page in only.Split(','))
                {
                    end.ShowWiki(page[0] == '?' ? "buildings" : page);
                    if (page[0] == '?') end.Wiki.Q<TextField>("wiki-search").value = page.Substring(1);
                    yield return Photos();
                    string name = "wiki-" + page.Replace(':', '-').Replace("?", "search-");
                    yield return CoreHudTest.Shot(doc, name, 1366, 768);
                    yield return CoreHudTest.Shot(doc, name, 1920, 1080);
                    if (page == "building:saloon" || page == "buildings")
                    {
                        GameSettings.SetTextSize(2);
                        yield return CoreHudTest.Shot(doc, name + "-largest", 1366, 768);
                        GameSettings.SetTextSize(0);
                    }
                    end.CloseWiki();
                }
            }
            finally { GameSettings.SetTextSize(0); keys.PutBack(); }
        }
    }
}
