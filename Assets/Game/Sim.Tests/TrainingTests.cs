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
            { "soldiers.star", p => p.Do(new FuseTokens { Player = 0, Slot = 0 }) },
            { "soldiers.alone", p => { Slot(p, 3, "gunslinger"); Slot(p, 4, "gunslinger"); Slot(p, 5, "gunslinger"); Push(p); } },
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

        static readonly string[] Missions = { "hero", "harbour" };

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
    }
}
