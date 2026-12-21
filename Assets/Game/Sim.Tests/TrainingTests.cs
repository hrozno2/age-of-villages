using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The tutorial missions, played with the real rules: each shown scene must go the way its lines say.</summary>
    public class TrainingTests
    {
        const string Path = "Assets/Game/Data/Resources/training.json";
        /// <summary>No step may take a player who does the right thing longer than this (90 s of game time).</summary>
        const int StepLimit = 900;

        static GameDefs Defs()
        {
            var d = TestWorld.LoadDefs();
            d.training = JsonUtility.FromJson<TrainingRules>(File.ReadAllText(Path));
            return d;
        }

        sealed class Play
        {
            public readonly MatchSession S;
            public readonly GameDefs D;
            public readonly List<string> Seen = new List<string>();
            public readonly List<string> Log = new List<string>();

            public Play(string mission, GameDefs d = null)
            {
                D = d ?? Defs();
                S = new MatchSession(MapLayout.SawtoothGorge, 1, 1, 0, D, training: mission);
            }

            public Play(MatchSession s, GameDefs d) { S = s; D = d; }

            public MatchState State { get { return S.Match.State; } }
            public StepDef Step { get { return TrainingSystem.StepOf(State, D); } }
            public string Id { get { return Step == null ? "done" : Step.id; } }
            public HeroState Hero { get { return State.Heroes[0]; } }
            public Unit HeroUnit { get { return HeroSystem.HeroUnit(State, Hero); } }

            public void Do(Command c) { S.Enqueue(c); }

            public void Run(int ticks) { for (int i = 0; i < ticks; i++) S.Step(); }

            /// <summary>Plays until the step is over (its result shown); fails when it takes too long or goes wrong.</summary>
            public int Finish(string step, int limit = StepLimit, bool mayRepeat = false)
            {
                Assert.AreEqual(step, Id, Story());
                int repeats = State.Training.Repeats;
                for (int i = 0; i < limit; i++)
                {
                    S.Step();
                    if (Id != step) { Log.Add(step + " " + i); return i; }
                    if (!mayRepeat) Assert.AreEqual(repeats, State.Training.Repeats, step + " went wrong at " + i + "; " + Story());
                }
                Assert.Fail(step + " never ended; " + Story());
                return -1;
            }

            public string Story()
            {
                var u = HeroUnit;
                var t = State.Training;
                return "step " + Id + " tick " + t.StepTicks + " repeats " + t.Repeats + " hero " + (u == null ? "down" : u.Hp + "/" + u.MaxHp + " at " + u.Pos.X / 1000 + "," + u.Pos.Y / 1000)
                    + " " + Hero.Mode + " " + Hero.Stance + " " + Hero.Focus + " L" + Hero.Level + " low " + t.LowHp + " back " + t.BackHp
                    + " gang " + string.Join(",", State.Units.Where(x => x.Owner == 1).Select(x => x.Hp + "@" + x.Pos.X / 1000 + "," + x.Pos.Y / 1000))
                    + " soldiers " + State.Units.Count(x => x.Owner == 0 && !x.IsHero) + " food " + State.Players[0].Food / 1000 + " wood " + State.Players[0].Wood / 1000 + " gold " + State.Players[0].Gold / 1000
                    + " people " + State.Players[0].Population + " town " + string.Join(" ", State.Buildings.Where(b => b.Owner == 0).Select(b => D.buildings[b.Def].id + (b.Complete ? ":" : "~") + b.Workers + "/" + b.Assigned)) + " board " + string.Join(",", State.Players[0].BoardSlots) + " items " + string.Join(",", Hero.Items.Select(i => D.shop.items[i].id)) + " | " + string.Join("; ", Log);
            }
        }

        [Test]
        public void TheMissionFileIsSound()
        {
            var d = Defs();
            Assert.IsEmpty(TrainingDefs.Validate(d.training, d));
        }

        [Test]
        public void NothingTheMissionHasNotShownCanBeOrdered()
        {
            var p = new Play("hero");
            p.Do(new SetHeroStance { Player = 0, Hero = 0, Stance = HeroStance.Bold });
            p.Do(new BuyTownWall { Player = 0 });
            p.Run(2);
            Assert.AreEqual(HeroStance.Steady, p.Hero.Stance);
            Assert.AreEqual(0, FortSystem.WallLevel(p.State, 0));
        }

        // ---------------- What a player who follows the lines does, step by step ----------------

        static readonly Dictionary<string, Action<Play>> Right = new Dictionary<string, Action<Play>>
        {
            { "hero.ride", Push },
            { "hero.mood", p => p.Do(new SetHeroStance { Player = 0, Hero = 0, Stance = HeroStance.Careful }) },
            { "hero.tower", p => p.Do(new SetHeroStance { Player = 0, Hero = 0, Stance = HeroStance.Bold }) },
            { "hero.alone", Push },
            { "soldiers.lose", Push },
            { "soldiers.build", Ghost },
            { "soldiers.win", Push },
            { "soldiers.board", p => Slot(p, 3, "gunslinger") },
            { "soldiers.star", p => { for (int i = 0; i < 3; i++) Slot(p, i, "deputy"); p.Run(30); p.Do(new FuseTokens { Player = 0, Slot = 0 }); } },
            { "soldiers.alone", p => { p.Run(30); Slot(p, 3, "gunslinger"); Slot(p, 4, "gunslinger"); Slot(p, 5, "gunslinger"); Push(p); } },
            { "workers.empty", p => Staff(p, "lumbercamp", 0, 3) },
            { "workers.near", p => { Staff(p, "lumbercamp", 1, 0); Staff(p, "lumbercamp", 0, 3); } },
            { "workers.house", Ghost },
            { "workers.food", Ghost },
            { "workers.gold", Ghost },
            { "workers.alone", p => { Staff(p, "lumbercamp", 0, 3); Staff(p, "homestead", 0, 3); Staff(p, "mine", 0, 3); } },
            { "items.lose", Push },
            { "items.craft", p => Craft(p, "trailknife") },
            { "items.win", Push },
            { "items.purse", Push },
            { "items.home", p => p.Do(new SetHeroFocus { Player = 0, Hero = 0, Focus = HeroFocus.Guard }) },
            { "items.parts", p => Craft(p, "buffalocoat") },
            { "items.alone", p => { for (int i = 0; i < 300 && !p.Hero.Items.Contains(ShopSystem.ItemIndex(p.D, "buffalocoat")); i++) p.Run(1); Push(p); } },
            { "defence.wall", p => p.Do(new BuyTownWall { Player = 0 }) },
            { "defence.turret", Ghost },
            { "defence.reach", Ghost },
            { "defence.gates", Push },
            { "defence.alone", p => { Place(p, "watchtower", 23, 20); Place(p, "watchtower", 18, 21); Place(p, "watchtower", 21, 18); } },
            { "harbour.ride", Push },
            { "builds.one", Push },
            { "builds.two", Push },
            { "builds.pick", PickBuild },
            { "builds.start", p => { for (int i = 0; i < 300 && p.Hero.Items.Count == 0; i++) p.Run(1); Push(p); } },
            { "builds.hurt", Push },
            { "builds.coat", Push },
            { "builds.town", Ghost },
            { "builds.alive", Push },
            { "builds.alone", Push },
        };

        static readonly string[] Missions = { "hero", "soldiers", "workers", "items", "defence", "builds", "harbour" };

        static void PickBuild(Play p)
        {
            string build = TrainingSystem.MissionOf(p.State, p.D).build;
            for (int k = 0; k < BuildPaths.Count(p.D, p.Hero.Def); k++)
                if (BuildPaths.Get(p.D, p.Hero.Def, k).id == build) p.Do(new SetBuildPath { Player = 0, Hero = 0, Path = k });
        }

        static void Push(Play p) { p.Do(new SetHeroFocus { Player = 0, Hero = 0, Focus = HeroFocus.Push }); }
        static void Slot(Play p, int slot, string unit) { p.Do(new SetBoardSlot { Player = 0, Slot = slot, UnitDef = DefIndex.Unit(p.D, unit) }); }
        static void Craft(Play p, string item) { p.Do(new QueueCraft { Player = 0, Item = ShopSystem.ItemIndex(p.D, item) }); }
        static void Place(Play p, string id, int x, int y) { p.Do(new PlaceBuilding { Player = 0, Def = DefIndex.Building(p.D, id), Origin = new TilePos(x, y) }); }
        static void Staff(Play p, string id, int k, int n)
        {
            int def = DefIndex.Building(p.D, id);
            p.Do(new SetWorkers { Player = 0, BuildingId = p.State.Buildings.Where(b => b.Owner == 0 && b.Def == def).ElementAt(k).Id, Count = n });
        }

        // Builds what the step's ghost shows, where it shows it; the spot must be a good one.
        static void Ghost(Play p)
        {
            var g = p.Step.world.Split(';').Select(TrainingTerm.Parse).First(t => t.Word == "ghost");
            Assert.AreEqual(PlacementResult.Ok, Placement.Validate(p.State, p.D, 0, DefIndex.Building(p.D, g.Text(0)), new TilePos(g.Int(1), g.Int(2))), p.Id + " ghost; " + p.Story());
            Place(p, g.Text(0), g.Int(1), g.Int(2));
        }

        static void Act(Play p, string mission)
        {
            if (Right.TryGetValue(mission + "." + p.Id, out var act)) act(p);
        }

        /// <summary>A player who does what the lines say finishes every mission, and no scene has to be played twice.</summary>
        [TestCaseSource(nameof(Missions))]
        public void TheRightOrdersFinishIt(string mission)
        {
            var p = new Play(mission);
            while (p.Id != "done") { Act(p, mission); p.Finish(p.Id); }
            TestContext.WriteLine(p.Story());
            Assert.AreEqual(Winner.None, p.State.Winner);
        }

        /// <summary>A player who does nothing is never past a step that asks for something, never loses, and can still
        /// do the right thing after two minutes of it, at every step.</summary>
        [TestCaseSource(nameof(Missions))]
        public void AnIdlePlayerIsNeverStuckAndNeverLoses(string mission)
        {
            int asked = Defs().training.missions.First(m => m.id == mission).steps.Count;
            for (int wait = 0; wait < asked; wait++)
            {
                var p = new Play(mission);
                for (int k = 0; p.Id != "done"; k++)
                {
                    bool asks = Right.ContainsKey(mission + "." + p.Id);
                    if (k == wait && asks)
                    {
                        string id = p.Id;
                        p.Run(1200);
                        Assert.AreEqual(id, p.Id, "nobody did anything; " + p.Story());
                        Assert.AreEqual(Winner.None, p.State.Winner);
                    }
                    Act(p, mission);
                    p.Finish(p.Id, 2 * StepLimit, true);
                }
            }
        }

        /// <summary>A player who presses everything the step offers, and wrongly: the mission still goes on, is never
        /// lost, and the right order still finishes every step.</summary>
        [TestCaseSource(nameof(Missions))]
        public void AClumsyPlayerIsLedBackAndFinishes(string mission)
        {
            var p = new Play(mission);
            int n = 0;
            while (p.Id != "done")
            {
                string id = p.Id;
                for (int k = 0; k < 24 && p.Id == id; k++)
                {
                    n++;
                    p.Do(new SetHeroFocus { Player = 0, Hero = 0, Focus = (HeroFocus)(n % 4) });
                    p.Do(new SetHeroStance { Player = 0, Hero = 0, Stance = (HeroStance)(n % 3) });
                    p.Do(new SetBoardSlot { Player = 0, Slot = n % 6, UnitDef = -1 });
                    p.Do(new FuseTokens { Player = 0, Slot = n % 6 });
                    p.Do(new SetBuildPath { Player = 0, Hero = 0, Path = n % 3 });
                    foreach (var b in p.State.Buildings.Where(b => b.Owner == 0).ToList()) p.Do(new SetWorkers { Player = 0, BuildingId = b.Id, Count = n % 2 });
                    foreach (var b in new[] { "house", "sheriff", "mine", "homestead", "watchtower", "lumbercamp" }) Place(p, b, 8 + n * 7 % 18, 6 + n * 5 % 18);
                    p.Run(25);
                }
                Assert.AreEqual(Winner.None, p.State.Winner, p.Story());
                if (p.Id != id) continue;
                if (TrainingSystem.Allows(p.State, p.D, new SetHeroStance { Player = 0 }) && !id.Equals("mood") && !id.Equals("tower")) p.Do(new SetHeroStance { Player = 0, Hero = 0, Stance = HeroStance.Steady });
                bool done = false;
                for (int tries = 0; tries < 4 && !done; tries++)
                {
                    Act(p, mission);
                    for (int i = 0; i < StepLimit && !done; i++) { p.Run(1); done = p.Id != id; }
                }
                Assert.IsTrue(done, id + " never ended; " + p.Story());
            }
            TestContext.WriteLine(p.Story());
        }

        /// <summary>A mission saved in the middle goes on as it was, from the snapshot and from a replay.</summary>
        [TestCaseSource(nameof(Missions))]
        public void AMissionSavedHalfwayGoesOnAsItWas(string mission)
        {
            var p = new Play(mission);
            int half = Defs().training.missions.First(m => m.id == mission).steps.Count / 2;
            for (int k = 0; k < half; k++) { Act(p, mission); p.Finish(p.Id); }
            Act(p, mission);
            p.Run(20);
            var save = SaveFile.Parse(SaveFile.From(p.S).Write());
            Assert.AreEqual(mission, save.Training);
            var loaded = SaveFile.Load(save, Defs(), out var error);
            Assert.IsNotNull(loaded, error);
            Assert.AreEqual(SaveFile.LoadPath.Snapshot, save.LoadedBy, save.LoadReason);
            var replayed = Replay.Run(save, Defs(), out error);
            Assert.IsNotNull(replayed, error);
            for (int i = 0; i < 200; i++) { p.S.Step(); loaded.Step(); replayed.Step(); }
            Assert.AreEqual(p.S.Match.Checksum(), loaded.Match.Checksum());
            Assert.AreEqual(p.S.Match.Checksum(), replayed.Match.Checksum());
        }

        // ---------------- Mission 1: your hero ----------------

        static Play At(string mission, string step)
        {
            var p = new Play(mission);
            while (p.Id != step) { Act(p, mission); p.Finish(p.Id); }
            return p;
        }

        [Test]
        public void AHurtHeroTurnsForHomeByItselfAndACarefulOneSooner()
        {
            var p = At("hero", "hurt");
            while (p.Id == "hurt" && p.State.Training.BackHp < 0) p.Run(1);
            int steady = p.State.Training.BackHp;
            p.Finish("hurt");
            Act(p, "hero");
            while (p.Id == "mood" && p.State.Training.BackHp < 0) p.Run(1);
            int careful = p.State.Training.BackHp;
            TestContext.WriteLine("steady turned back at " + steady + "%, careful at " + careful + "%");
            Assert.Less(steady, 36);
            Assert.Greater(careful, steady + 8);
        }

        [Test]
        public void ASteadyHeroStaysOutOfTheTowersReachAndABoldOneIsHurtByIt()
        {
            var steady = At("hero", "tower");
            steady.Do(new SetHeroStance { Player = 0, Hero = 0, Stance = HeroStance.Steady });
            steady.Run(400);
            Assert.AreEqual(100, steady.State.Training.LowHp, steady.Story());
            var bold = At("hero", "tower");
            Act(bold, "hero");
            bold.Finish("tower");
        }

        // ---------------- The shown difference is the thing taught: the same scene without it goes the old way ----------------

        /// <summary>Lets a scene end one way or the other: true for its result, false for "went wrong".</summary>
        static bool Won(Play p, int limit = StepLimit)
        {
            string id = p.Id;
            int repeats = p.State.Training.Repeats;
            for (int i = 0; i < limit; i++)
            {
                p.Run(1);
                if (p.State.Training.Repeats > repeats) return false;
                if (p.State.Training.LingerTicks > 0 || p.Id != id) return true;
            }
            return false;
        }

        // The mission with one action of one scene changed.
        static Play Changed(string mission, string step, string from, string to)
        {
            var d = Defs();
            var start = d.training.missions.First(m => m.id == mission).steps.First(s => s.id == step).start;
            int i = start.IndexOf(from);
            Assert.GreaterOrEqual(i, 0, from);
            start.RemoveAt(i);
            start.InsertRange(i, to.Split(';'));
            var p = new Play(mission, d);
            while (p.Id != step) { Act(p, mission); p.Finish(p.Id); }
            return p;
        }

        [Test]
        public void TheGangIsBeatenBecauseOfTheDeputies()
        {
            var with = At("soldiers", "win"); Act(with, "soldiers");
            Assert.IsTrue(Won(with), with.Story());
            var without = At("soldiers", "win");
            without.State.Training.WithSoldiers = false;
            without.State.Players[0].WaveCountdown = 99999;
            Act(without, "soldiers");
            Assert.IsFalse(Won(without), without.Story());
        }

        [Test]
        public void AnEmptyCampMakesNothingAndTheNearOneMakesMore()
        {
            var idle = At("workers", "empty");
            idle.Run(600);
            Assert.AreEqual(0, idle.State.Players[0].Wood, idle.Story());
            int[] wood = new int[2];
            for (int far = 0; far < 2; far++)
            {
                var p = At("workers", "near");
                if (far == 0) Act(p, "workers");
                p.Run(300);
                wood[far] = p.State.Players[0].Wood / 1000;
            }
            TestContext.WriteLine("wood in 30 s: near " + wood[0] + ", far " + wood[1]);
            Assert.Greater(wood[0], wood[1] * 3 / 2);
        }

        [Test]
        public void TheRivalIsBeatenBecauseOfTheKnifeAndTheCoat()
        {
            foreach (var scene in new[] { ("win", "trailknife"), ("alone", "buffalocoat") })
            {
                var with = At("items", scene.Item1); Act(with, "items");
                Assert.IsTrue(Won(with), with.Story());
                var without = scene.Item1 == "win" ? Changed("items", "win", "rest", "hero 0 bare;rest") : At("items", "alone");
                if (scene.Item1 == "alone") without.Hero.Purse = 0;
                Push(without);
                Assert.IsFalse(Won(without), scene.Item1 + "; " + without.Story());
            }
        }

        [Test]
        public void TheRaidIsStoppedByTheWallAndTheTurretTogether()
        {
            var with = At("defence", "hold");
            Assert.IsTrue(Won(with), with.Story());
            var bare = At("defence", "hold");
            foreach (var b in bare.State.Buildings) if (b.Owner == 0 && bare.D.buildings[b.Def].id == "watchtower") b.Complete = false;
            Assert.IsFalse(Won(bare), bare.Story());
        }

        [Test]
        public void EachPieceOfTheBuildDoesWhatItsLineSays()
        {
            foreach (var scene in new[] { ("start", "shelf trailknife", "hero 0 purse 0"), ("coat", "hero 0 build lawmansiron 2", "hero 0 build lawmansiron 1"), ("alive", "hero 0 build lawmansiron 3", "hero 0 build lawmansiron 1"), ("alone", "hero 0 build lawmansiron 6", "hero 0 build lawmansiron 0") })
            {
                var with = At("builds", scene.Item1); Act(with, "builds");
                Assert.IsTrue(Won(with), with.Story());
                var without = Changed("builds", scene.Item1, scene.Item2, scene.Item3);
                Push(without);
                Assert.IsFalse(Won(without), scene.Item1 + "; " + without.Story());
            }
        }

        /// <summary>The raid nobody can stop is over within ten seconds on the clock: a lesson never makes anybody just watch for long.</summary>
        [Test]
        public void TheLostRaidIsShort()
        {
            var p = new Play("defence");
            int fast = Math.Max(1, TrainingSystem.StepOf(p.State, p.D).fast), ticks = 0;
            while (p.State.Training.LingerTicks == 0 && ticks < 900) { p.Run(1); ticks++; }
            Assert.LessOrEqual(ticks / fast, 100, "ticks on the clock");
        }

        /// <summary>Every fight a lesson means to be won is won at the first try, however long the newcomer waits (0 to 100 ticks)
        /// before doing what the step asks, and however long they took before it.</summary>
        [TestCaseSource(nameof(Missions))]
        public void EveryFightMeantToBeWonIsWonAtTheFirstTry(string mission)
        {
            string wrong = "";
            foreach (int before in new[] { 0, 13, 40 })
            {
                var p = new Play(mission);
                while (p.Id != "done")
                {
                    var step = TrainingSystem.StepOf(p.State, p.D);
                    if (step.fail != null && step.fail.Contains("lost"))
                    {
                        string text = SaveFile.From(p.S).Write();
                        // A scene on hold stands still until the first order (TrainingOverlay): hardly any waiting there.
                        for (int wait = 0; wait <= (step.hold ? 20 : 100); wait += 4)
                        {
                            var d = Defs();
                            var q = new Play(SaveFile.Load(SaveFile.Parse(text), d, out _), d);
                            int repeats = q.State.Training.Repeats;
                            q.Run(wait); Act(q, mission);
                            for (int i = 0; i < StepLimit && q.Id == step.id && q.State.Training.Repeats == repeats && q.State.Training.LingerTicks == 0; i++) q.Run(1);
                            if (q.State.Training.Repeats != repeats || q.Id == step.id && q.State.Training.LingerTicks == 0) wrong += " " + step.id + "@" + before + "+" + wait;
                        }
                    }
                    p.Run(before); Act(p, mission); p.Finish(step.id, 2 * StepLimit, true);
                }
            }
            Assert.IsEmpty(wrong);
        }

        /// <summary>The same gang falls to the hero with the coat however long the player takes to press Push (0 to 100 ticks)
        /// and however long they took over the scenes before, and beats them without it in all but one try in a hundred.</summary>
        [Test]
        public void TheSameGangWinsWithoutTheCoatAndLosesToItWheneverPushIsPressed()
        {
            var steps = Defs().training.missions.First(m => m.id == "builds").steps;
            string Gang(string step) { return string.Join("; ", steps.First(s => s.id == step).start.Where(a => a.StartsWith("gang"))); }
            string gang = Gang("hurt");
            Assert.AreEqual(gang, Gang("coat"), "the line says: same gang");
            string lost = "";
            int slips = 0, tries = 0;
            foreach (int before in new[] { 0, 7, 20, 33, 60 })
            {
                var p = new Play("builds");
                while (p.Id != "hurt") { p.Run(before); Act(p, "builds"); p.Finish(p.Id); }
                slips += Wrong(p, before).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
                tries += 101;
                p.Run(before); Act(p, "builds"); p.Finish("hurt");
                lost += Wrong(p, before);
            }
            Assert.IsEmpty(lost, "with the coat they must win the first time; " + gang);
            // Without it they win by a hair in a few ticks out of hundreds; the scene then starts over (its "fail").
            Assert.LessOrEqual(slips * 100, tries, "without the coat they must lose; " + gang);
        }

        // The delays before Push at which this step does not end as its lines say, each played on from the same save.
        static string Wrong(Play p, int before)
        {
            string text = SaveFile.From(p.S).Write(), wrong = "";
            int lowest = 100;
            for (int wait = 0; wait <= 100; wait++)
            {
                var d = Defs();
                var s = SaveFile.Load(SaveFile.Parse(text), d, out var error);
                Assert.IsNotNull(s, error);
                var q = new Play(s, d);
                q.Run(wait);
                Push(q);
                bool ok = Won(q);
                lowest = Math.Min(lowest, q.State.Training.LowHp);
                if (!ok) wrong += " " + wait;
            }
            TestContext.WriteLine(p.Id + ", " + before + " ticks taken before: lowest health " + lowest + "%, wrong at" + (wrong.Length == 0 ? " none" : wrong));
            return wrong;
        }
    }
}
