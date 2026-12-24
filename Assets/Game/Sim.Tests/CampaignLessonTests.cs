using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The campaign's training chapters, played with the campaign's own rules: each shown scene goes the way its line says.</summary>
    public class CampaignLessonTests
    {
        static CampaignLessonDefs Defs() { return CampaignLessonDefs.Parse(File.ReadAllText("Assets/Game/Data/Resources/campaign.json"), File.ReadAllText("Assets/Game/Data/Resources/campaign-training.json")); }

        static readonly string[] Chapters = { "ground", "living", "holding", "ready", "dealing", "friends", "own" };

        static int R(CampaignLesson l, string id) { return l.Defs.Map.Territory(id); }
        static int F(CampaignLesson l, string id) { return l.Defs.Map.Faction(id); }

        static void Ride(CampaignLesson l, string region)
        {
            var r = l.Game.Attack(R(l, region));
            Assert.AreEqual(ActionResult.Ok, r, Story(l) + " riding on " + region);
            l.Check();
            l.Game.Resolve(l.Game.AutoResolve(l.Game.State.Pending));
            l.Check();
        }

        static void Buy(CampaignLesson l, BuyKind k) { Assert.AreEqual(ActionResult.Ok, l.Game.Buy(k), Story(l)); l.Check(); }
        static void Fort(CampaignLesson l, string region) { Assert.AreEqual(ActionResult.Ok, l.Game.Fortify(R(l, region)), Story(l)); l.Check(); }
        static void End(CampaignLesson l) { l.EndTurn(); l.Check(); }
        static void BuyFood(CampaignLesson l, string from) { l.Game.OfferTrade(F(l, from), new TradeDeal { GiveGold = 50, AskFood = 50 }); l.Check(); }

        static string Story(CampaignLesson l)
        {
            var g = l.Game;
            return l.Chapter.Id + "." + (l.Done ? "done" : l.Step.Id) + " turn " + g.State.Turn + " gold " + g.Gold(g.Player) + " food " + g.Food(g.Player) + " repeats " + l.Repeats
                + " land " + string.Join(",", Enumerable.Range(0, g.TerritoryCount).Select(i => l.Defs.Map.Territories[i].Id + ":" + (g.Owner(i) < 0 ? "-" : l.Defs.Map.Factions[g.Owner(i)].Id) + g.FortLevel(i)));
        }

        // What a player who follows the lines does at each step.
        static readonly Dictionary<string, Action<CampaignLesson>> Right = new Dictionary<string, Action<CampaignLesson>>
        {
            { "ground.ride", l => { l.Game.Attack(R(l, "flats")); l.Check(); l.Game.Resolve(new BattleResult { PlayerWon = true }); l.Check(); } },
            { "ground.reach", l => Ride(l, "kettle") },
            { "ground.price", l => Ride(l, "orchard") },
            { "ground.alone", l => Ride(l, "quay") },
            { "living.pay", End },
            { "living.yields", l => Ride(l, "kettle") },
            { "living.special", l => Ride(l, "ropewalk") },
            { "living.treasure", l => Ride(l, "gull") },
            { "living.alone", End },
            { "holding.bare", End },
            { "holding.fort", l => { Fort(l, "kettle"); End(l); } },
            { "holding.level", l => { Fort(l, "kettle"); End(l); } },
            { "holding.worth", l => { Fort(l, "kettle"); End(l); } },
            { "holding.alone", l => { Fort(l, "kettle"); Fort(l, "flats"); End(l); } },
            { "ready.thrown", l => Ride(l, "gull") },
            { "ready.men", l => { Buy(l, BuyKind.FirstWave); Ride(l, "gull"); } },
            { "ready.chest", l => { Buy(l, BuyKind.StartGold); Ride(l, "ropewalk"); } },
            { "ready.tower", l => { Buy(l, BuyKind.FreeBuilding); Ride(l, "mill"); } },
            { "ready.odds", l => { Buy(l, BuyKind.FirstWave); Ride(l, "quay"); } },
            { "ready.alone", l => { Buy(l, BuyKind.FirstWave); Buy(l, BuyKind.FirstWave); Ride(l, "steps"); } },
            { "dealing.trade", l => BuyFood(l, "kin") },
            { "dealing.refused", l => BuyFood(l, "dominion") },
            { "dealing.liking", l => BuyFood(l, "kin") },
            { "dealing.word", l => Ride(l, "gull") },
            { "dealing.alone", l => { BuyFood(l, "kin"); Ride(l, "ropewalk"); } },
            { "friends.alone1", l => Ride(l, "steps") },
            { "friends.pact", l => { l.Game.ProposePact(F(l, "kin")); l.Check(); } },
            { "friends.help", l => { l.Game.AskHelp(F(l, "kin")); l.Check(); Ride(l, "steps"); } },
            { "friends.cost", l => { l.Game.AskHelp(F(l, "kin")); l.Check(); } },
            { "friends.alone", l => { l.Game.AskHelp(F(l, "kin")); l.Check(); Ride(l, "ropewalk"); } },
            { "own.alone", OwnWay },
        };

        // A plain way through the last chapter: friends first, then pack and ride whenever it can be paid.
        static void OwnWay(CampaignLesson l)
        {
            var g = l.Game;
            if (g.State.Phase == CampaignPhase.Battle) { g.Resolve(g.AutoResolve(g.State.Pending)); l.Check(); return; }
            int kin = F(l, "kin"), p = g.Player;
            if (g.State.Factions[kin].DealtTurn != g.State.Turn)
            {
                if (g.StanceOf(p, kin) == Stance.Peace) { g.ProposePact(kin); l.Check(); return; }
                if (g.StanceOf(p, kin) == Stance.Pact && g.State.Factions[p].Helper < 0) { g.AskHelp(kin); l.Check(); return; }
            }
            foreach (var id in new[] { "steps", "kettle", "gull", "ropewalk" })
            {
                int t = R(l, id);
                if (!g.Targets(p).Contains(t) || g.State.Factions[p].Attacks > 0 || g.Food(p) < g.AttackFoodCost(p)) continue;
                if (g.Buy(BuyKind.FirstWave) == ActionResult.Ok) { l.Check(); return; }
                if (g.AttackChance(g.MakeBattle(p, t, 0, g.State.Factions[p].Helper, -1)) < 450) continue;
                Ride(l, id);
                return;
            }
            End(l);
        }

        static void PlayStep(CampaignLesson l, int limit = 60)
        {
            string key = l.Chapter.Id + "." + l.Step.Id;
            int index = l.Index;
            for (int i = 0; i < limit && !l.Shown; i++) Right[key](l);
            Assert.IsTrue(l.Shown, key + " never ended; " + Story(l));
            Assert.AreEqual(index, l.Index);
            l.Go();
        }

        [Test]
        public void TheChaptersAreSound()
        {
            var d = Defs();
            Assert.IsEmpty(d.Validate());
            CollectionAssert.AreEqual(Chapters, d.Chapters.Select(c => c.Id).ToArray());
        }

        [TestCaseSource(nameof(Chapters))]
        public void FollowingTheLinesFinishesTheChapterWithNoSceneGivenTwice(string chapter)
        {
            var l = new CampaignLesson(Defs(), chapter);
            while (!l.Done) PlayStep(l);
            TestContext.WriteLine(Story(l));
            if (chapter != "own") Assert.AreEqual(0, l.Repeats, Story(l));
        }

        // The first chapter's battle is a real match. The computer wins it, and so does a beginner who only presses what the
        // next step offers, in the few minutes a chapter should take; the land is theirs then.
        [Test]
        public void TheFirstBattleIsWonByABeginnerAndByTheComputer([Values(true, false)] bool computer)
        {
            var l = new CampaignLesson(Defs(), "ground");
            Assert.AreEqual(ActionResult.Ok, l.Game.Attack(R(l, "flats")));
            l.Check();
            Assert.IsTrue(l.Unlocked("fight") && !l.Unlocked("settle"), "the first one is fought, not settled");
            var m = l.Game.State.Pending.ToSession(TestWorld.LoadDefs());
            Assert.AreEqual(BotLevels.NewPlayer, m.BotLevel, "the gentlest opponent");
            m.BotPlaysHuman = computer;
            var s = m.Match.State;
            for (int t = 0; t < 3600 && s.Winner == Winner.None; t++)
            {
                if (!computer && t % 50 == 0) StreamNewPlayerTests.Press(m);
                m.Step();
            }
            TestContext.WriteLine((computer ? "computer" : "beginner") + ": " + s.Winner + " after " + s.Tick / 600 + ":" + (s.Tick % 600 / 10).ToString("00"));
            Assert.AreEqual(Winner.Player0, s.Winner);
            l.Game.Resolve(BattleResult.From(s.Winner, 0, true));
            Assert.IsTrue(l.Check(), Story(l));
        }

        // Only ending the turn, forever: no chapter is lost, and the right thing still works after it.
        [TestCaseSource(nameof(Chapters))]
        public void APlayerWhoOnlyEndsTurnsIsNeverStuck(string chapter)
        {
            var defs = Defs();
            for (int wait = 0; wait < defs.Find(chapter).Steps.Count; wait++)
            {
                var l = new CampaignLesson(defs, chapter);
                for (int k = 0; !l.Done; k++)
                {
                    if (k == wait && l.Unlocked("end-turn"))
                        for (int i = 0; i < 12 && !l.Shown; i++)
                        {
                            if (l.Game.State.Phase == CampaignPhase.Battle) { l.Game.Resolve(l.Game.AutoResolve(l.Game.State.Pending)); l.Check(); }
                            else End(l);
                        }
                    Assert.AreNotEqual(CampaignPhase.Over, l.Game.State.Phase);
                    if (l.Shown) l.Go(); else PlayStep(l, 120);
                }
            }
        }

        // Every scene that is first lost and then won is the same battle: the same seed, and only the bought, built or
        // asked-for thing between them.
        [Test]
        public void TheSameBattleFlipsOnTheOneThingTaught()
        {
            Flips("ready", "men", l => Ride(l, "gull"));
            Flips("ready", "chest", l => Ride(l, "ropewalk"));
            Flips("ready", "tower", l => Ride(l, "mill"));
            Flips("ready", "odds", l => Ride(l, "quay"));
            Flips("ready", "alone", l => Ride(l, "steps"));
            Flips("holding", "fort", End);
            Flips("holding", "level", End);
            Flips("holding", "worth", l => { Fort(l, "flats"); End(l); });
            Flips("holding", "alone", l => { Fort(l, "kettle"); Fort(l, "kettle"); End(l); });
            Flips("friends", "help", l => Ride(l, "steps"));
            Flips("friends", "alone", l => Ride(l, "ropewalk"));
        }

        static void Flips(string chapter, string step, Action<CampaignLesson> without)
        {
            var l = new CampaignLesson(Defs(), chapter);
            while (l.Step.Id != step) PlayStep(l);
            int seed = l.Game.LessonSeed, turn = l.Game.State.Turn, gold = l.Game.Gold(l.Game.Player);
            without(l);
            Assert.AreEqual(1, l.Repeats, chapter + "." + step + " should go wrong without it; " + Story(l));
            Assert.IsNotEmpty(l.Wrong);
            Assert.AreEqual(seed, l.Game.LessonSeed);
            Assert.AreEqual(turn, l.Game.State.Turn);
            Assert.AreEqual(gold, l.Game.Gold(l.Game.Player));
            PlayStep(l);
            Assert.AreEqual(1, l.Repeats, chapter + "." + step + " should go right with it");
        }

        [Test]
        public void OnlyTheRichHillEndsTheYieldsStep()
        {
            var l = new CampaignLesson(Defs(), "living");
            while (l.Step.Id != "yields") PlayStep(l);
            Ride(l, "mill");
            Assert.AreEqual(1, l.Repeats);
            Assert.AreEqual(3, l.Game.Held(l.Game.Player));
            PlayStep(l);
        }

        [Test]
        public void TheCampaignItselfKnowsNothingOfLessons()
        {
            var d = CampaignDefs.Parse(File.ReadAllText("Assets/Game/Data/Resources/campaign.json"));
            var g = CampaignGame.New(d, 7, "compact");
            Assert.IsFalse(g.Lesson); Assert.IsFalse(g.Asleep); Assert.AreEqual(0, g.LessonSeed);
        }
    }
}
