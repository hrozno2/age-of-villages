using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// A new player who picks a build and then only presses what the next-step line offers, one press every five seconds:
    /// the line must carry that player through a match. The play audit of 24 December found it stuck at minute 5 on a Generator.
    /// </summary>
    public class StreamNewPlayerTests
    {
        static MatchSession Session(int seed, string level)
        {
            return new MatchSession(MapLayout.Badlands, seed, 5, 0, TestWorld.LoadDefs(), houseRules: "stream", botLevel: level);
        }

        static Building Put(MatchSession m, string id, TilePos near, int from = 3)
        {
            var s = m.Match.State; var d = m.Match.Defs;
            int def = DefIndex.Building(d, id);
            Assert.IsTrue(TownForeman.FirstSite(s, d, 0, def, near, from, 30, out var at), "room for a " + id);
            m.Enqueue(new PlaceBuilding { Player = 0, Def = def, Origin = at });
            m.Step(); m.Step();
            var b = s.Buildings.Last(x => x.Owner == 0 && x.Def == def);
            b.BuildProgress = d.buildings[def].buildTicks;
            return b;
        }

        // Presses the line's button, and the build board's first open choice. The step it pressed.
        internal static NextStep Press(MatchSession m)
        {
            var s = m.Match.State; var d = m.Match.Defs;
            if (BuildBoard.CanPickBuild(s, d, 0)) m.Enqueue(new PickBuild { Player = 0, Build = 0 });
            for (int i = 0; i < 2; i++) if (BuildBoard.CanPickBranch(s, d, 0, i)) m.Enqueue(new PickBranch { Player = 0, Step = i, Option = 0 });
            var step = StreamStep.For(s, d, 0);
            if (step.Kind == StepKind.None || step.Saving) return step;
            switch (step.Kind)
            {
                case StepKind.Build:
                    var cold = s.Buildings.Find(b => b.Owner == 0 && d.buildings[b.Def].requiresPower && !b.Powered);
                    var near = d.buildings[step.Subject].powerRadius > 0 && cold != null ? cold.Origin : s.Map.TownHalls[0];
                    if (TownForeman.FirstSite(s, d, 0, step.Subject, near, 2, 30, out var at)) m.Enqueue(new PlaceBuilding { Player = 0, Def = step.Subject, Origin = at });
                    break;
                case StepKind.Staff: m.Enqueue(new AutoWorkers { Player = 0, BuildingId = step.Subject }); break;
                case StepKind.Level: m.Enqueue(new BuyLevel { Player = 0, BuildingId = step.Subject }); break;
                case StepKind.Hall: m.Enqueue(new BuyHallTier { Player = 0 }); break;
                case StepKind.Buy: for (int i = 0; i < step.Subject; i++) m.Enqueue(new Trade { Player = 0, MarketId = MarketSystem.FirstMarket(s, d, 0).Id, Give = Resource.Gold, Get = Resource.Wood }); break;
                case StepKind.All: m.Enqueue(new SendAll { Player = 0, Lane = step.Subject }); break;
            }
            return step;
        }

        [Test]
        public void FollowingTheNextStepNeverGetsStuckAndGrowsTheTown()
        {
            foreach (int seed in new[] { 1, 2 })
            {
                var m = Session(seed, BotLevels.Easy);
                var s = m.Match.State;
                string last = ""; int same = 0, most = 0, town = 0, boom = 0; string worst = "";
                for (int t = 0; t < 9000 && s.Winner == Winner.None; t++)
                {
                    if (t % 50 == 0)
                    {
                        var step = Press(m);
                        string now = step.Saving || step.Kind == StepKind.None ? "" : step.Kind + ":" + step.Subject;
                        same = now.Length > 0 && now == last ? same + 1 : 0;
                        last = now;
                        if (same > most) { most = same; worst = step.Text; }
                    }
                    m.Step();
                    if (town == 0 && TownTech.HallTier(s, 0) >= 2) town = s.Tick;
                    if (boom == 0 && TownTech.HallTier(s, 0) >= 3) boom = s.Tick;
                }
                System.Console.WriteLine("new player, seed " + seed + ": " + s.Winner + " at minute " + s.Tick / 600 + ", Town at " + town / 600 + ", Boomtown at " + boom / 600
                    + ", people " + s.Players[0].Population + ", wood " + s.Players[0].Wood / 1000 + ", gold " + s.Players[0].Gold / 1000 + ", the same press at most " + most + " times (" + worst + ")");
                Assert.Less(most, 12, "a button that does nothing: " + worst);
                Assert.IsTrue(town > 0 && town < 12 * 600, "the line grows the hall into a Town within 12 minutes");
            }
        }

        [Test]
        public void NobodyCanSendTheArmyHomeForGood()
        {
            var m = Session(1, BotLevels.Easy);
            int before = m.Match.State.Players[0].TargetId;
            m.Enqueue(new SetTarget { Player = 0, TargetId = Targets.Home(m.Match.State) });
            m.Step(); m.Step();
            Assert.AreEqual(before, m.Match.State.Players[0].TargetId, "the core game's soldiers always go forward");
        }

        [Test]
        public void HeroesAskForNothingTheCoreGameDoesNotHave()
        {
            var m = Session(2, BotLevels.Easy);
            m.BotPlaysHuman = true;
            for (int i = 0; i < 4800; i++) m.Step();
            foreach (var c in m.Match.State.Morale.Chat) Assert.AreNotEqual(ChatEvent.AskBond, c.Event, "no asking for soldiers on a board");
        }

        [Test]
        public void ABotThatStartsWithSoldierBuildingsStillGrows()
        {
            foreach (int seed in new[] { 1, 2 })
            {
                var m = Session(seed, null);
                var s = m.Match.State;
                Put(m, "sheriff", s.Map.TownHalls[0]);
                s.Players[0].Wood += 300000; s.Players[0].Gold += 300000;
                foreach (var id in new[] { "sheriff", "range", "stable" }) Put(m, id, s.Map.TownHalls[0]);
                m.BotPlaysHuman = true;
                for (int i = 0; i < 6000 && s.Winner == Winner.None; i++) m.Step();
                System.Console.WriteLine("bot after four soldier buildings, seed " + seed + ": " + s.Players[0].Population + " people at minute 10, theirs " + s.Players[1].Population);
                Assert.Greater(s.Players[0].Population, 15, "seed " + seed + ": the town did not get stuck at its first houses");
            }
        }

        [Test]
        public void ATownFullOfSoldierBuildingsStillEats()
        {
            var m = Session(1, BotLevels.Easy);
            var s = m.Match.State; var d = m.Match.Defs;
            m.EnemyBotOff = true;
            s.Players[0].Wood = s.Players[0].Gold = 9000000;
            foreach (var id in new[] { "sheriff", "range", "stable", "sheriff", "range", "stable", "sheriff", "range", "homestead" }) Put(m, id, s.Map.TownHalls[0]);
            s.Players[0].Food = 0;
            for (int i = 0; i < 1800; i++) m.Step();
            var home = s.Buildings.First(b => b.Owner == 0 && d.buildings[b.Def].id == "homestead");
            Assert.Greater(home.Workers, 0, "somebody grows the food before the soldier buildings are staffed");
            Assert.Greater(s.Players[0].Food, 0);
        }

        [Test]
        public void AGeneratorLeavesTheTownItsLastWood()
        {
            var m = Session(1, BotLevels.Easy);
            var s = m.Match.State; var d = m.Match.Defs;
            m.EnemyBotOff = true;
            s.Players[0].Wood = s.Players[0].Gold = 9000000;
            Put(m, "sheriff", s.Map.TownHalls[0]);
            foreach (var id in new[] { "homestead", "lumbercamp", "mine" }) Put(m, id, s.Map.TownHalls[0]);
            var tesla = Put(m, "teslaworkshop", s.Map.TownHalls[0]);
            s.Players[0].Population = 30; s.Players[0].Food = 9000000;
            var gen = Put(m, "generator", tesla.Origin, 2);
            for (int i = 0; i < 900; i++) m.Step(); // the builder walks to each site
            Assert.IsTrue(tesla.Powered);
            int keep = d.houseRules.stream.generatorKeepsWood * 1000;
            s.Players[0].Wood = keep;
            m.Step();
            Assert.IsFalse(PowerSystem.IsRunning(s, d, gen));
            Assert.GreaterOrEqual(s.Players[0].Wood, keep, "it burns nothing below what it leaves");
            s.Players[0].Wood = keep; s.Players[0].Population = s.Players[0].PopulationCap - 5;
            var step = StreamStep.For(s, d, 0);
            Assert.AreEqual(StepKind.Build, step.Kind, step.Text);
            Assert.AreEqual("lumbercamp", d.buildings[step.Subject].id, "the line says how to get wood: " + step.Text);
        }
    }
}
