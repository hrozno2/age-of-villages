using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>Throw-away: how long the first tower takes on a small battle, by who plays. Removed before the step is handed in.</summary>
    public class LessonBattleTrial
    {
        static IEnumerable<TestCaseData> Rows()
        {
            int n = 0;
            foreach (int seed in new[] { 290, 1, 2 })
                foreach (int percent in new[] { 100, 50 })
                    foreach (var who in new[] { "computer", "beginner", "slow", "idle" }) yield return new TestCaseData(n++, MapLayout.SawtoothGorge, seed, percent, who);
            foreach (var layout in new[] { MapLayout.HoarfrostPass, MapLayout.BitterFlats })
                foreach (var who in new[] { "computer", "beginner", "slow" }) yield return new TestCaseData(n++, layout, 290, 50, who);
        }

        [TestCaseSource(nameof(Rows))]
        public void Trial(int n, MapLayout layout, int seed, int percent, string who)
        {
            string part = Environment.GetEnvironmentVariable("PART"), parts = Environment.GetEnvironmentVariable("PARTS");
            if (int.TryParse(part, out int mine) && int.TryParse(parts, out int all) && all > 1 && n % all != mine - 1) Assert.Ignore("another part's");
            var d = TestWorld.LoadDefs();
            var m = new MatchSession(layout, seed, MatchSession.DefaultTeamSize(layout), 0, d, null, null, null, BotLevels.NewPlayer, null, "clear", Stream.Id,
                mission: "goal:towers;side:0;count:1;limit:0" + (percent < 100 ? ";towers1:" + percent : ""));
            if (who == "computer") m.BotPlaysHuman = true;
            var s = m.Match.State;
            var sb = new StringBuilder();
            sb.Append("TRIAL ").Append(layout).Append(" seed ").Append(seed).Append(" towers ").Append(percent).Append(' ').Append(who).Append(':');
            int style = -1, post = -1, every = who == "slow" ? 200 : 50;
            while (s.Winner == Winner.None && s.Tick < 12000)
            {
                if ((who == "beginner" || who == "slow") && s.Tick > 0 && s.Tick % every == 0) Press(m);
                if (style < 0 && BuildBoard.BuildOf(s, 0) >= 0) style = s.Tick;
                if (post < 0 && s.Buildings.Any(b => b.Owner == 0 && !string.IsNullOrEmpty(d.buildings[b.Def].unlocksUnit))) post = s.Tick;
                if (s.Tick % 600 == 0)
                    sb.Append(" | ").Append(s.Tick / 600).Append("m ").Append(Tower(s, d, 0)).Append(':').Append(Tower(s, d, 1))
                        .Append(" soldiers ").Append(s.Units.Count(u => u.Owner == 0 && !u.IsHero)).Append(':').Append(s.Units.Count(u => u.Owner == 1 && !u.IsHero));
                m.Step();
            }
            sb.Append(" || ").Append(s.Winner).Append(" after ").Append(s.Tick).Append(" ticks (").Append(s.Tick / 600).Append(':').Append((s.Tick % 600 / 10).ToString("00")).Append("), style ")
                .Append(style).Append(", first soldier building ").Append(post).Append(", hero falls ").Append(s.Mission.HeroesFelled[1]).Append(':').Append(s.Mission.HeroesFelled[0])
                .Append(", my towers lost ").Append(BattleMissions.Progress(s, d, 1));
            Console.WriteLine(sb.ToString());
        }

        // The hit points left on a side's weakest outer tower, in percent.
        static int Tower(MatchState s, GameDefs d, int player)
        {
            int least = -1;
            foreach (var b in s.Buildings)
                if (b.Owner == player && d.buildings[b.Def].laneTier == 1) { int p = b.Hp * 100 / d.buildings[b.Def].hp; if (least < 0 || p < least) least = p; }
            return least;
        }

        // As StreamNewPlayerTests.Press.
        static void Press(MatchSession m)
        {
            var s = m.Match.State; var d = m.Match.Defs;
            if (BuildBoard.CanPickBuild(s, d, 0)) m.Enqueue(new PickBuild { Player = 0, Build = 0 });
            for (int i = 0; i < 2; i++) if (BuildBoard.CanPickBranch(s, d, 0, i)) m.Enqueue(new PickBranch { Player = 0, Step = i, Option = 0 });
            var step = StreamStep.For(s, d, 0);
            if (step.Kind == StepKind.None || step.Saving) return;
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
        }
    }
}
