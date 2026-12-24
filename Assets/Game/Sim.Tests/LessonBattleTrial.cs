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
        static Campaign.CampaignLesson Lesson(int seed)
        {
            string mine = System.IO.File.ReadAllText("Assets/Game/Data/Resources/campaign-training.json");
            int at = mine.IndexOf("\"seed 290\"", StringComparison.Ordinal);
            mine = mine.Substring(0, at) + "\"seed " + seed + "\"" + mine.Substring(at + 10);
            return new Campaign.CampaignLesson(Campaign.CampaignLessonDefs.Parse(System.IO.File.ReadAllText("Assets/Game/Data/Resources/campaign.json"), mine), "ground");
        }

        // The chapter's three settled rides succeed at the first try.
        static bool Settles(int seed)
        {
            var l = Lesson(seed);
            foreach (var id in new[] { "flats", "kettle", "orchard", "quay" })
            {
                l.Game.Attack(l.Defs.Map.Territory(id)); l.Check();
                l.Game.Resolve(id == "flats" ? new Campaign.BattleResult { PlayerWon = true } : l.Game.AutoResolve(l.Game.State.Pending)); l.Check();
                if (!l.Shown) return false;
                l.Go();
            }
            return l.Done && l.Repeats == 0;
        }

        static IEnumerable<TestCaseData> Rows()
        {
            var good = Enumerable.Range(1, 60).Where(Settles).Take(9).ToArray();
            foreach (int seed in good)
            {
                foreach (var who in new[] { "computer", "beginner", "late", "slow", "idle" }) yield return new TestCaseData(seed, 50, who);
                foreach (var who in new[] { "beginner", "idle" }) yield return new TestCaseData(seed, 100, who);
            }
        }

        [TestCaseSource(nameof(Rows))]
        public void Trial(int seed, int percent, string who)
        {
            var d = TestWorld.LoadDefs();
            var l = Lesson(seed);
            l.Game.Attack(l.Defs.Map.Territory("flats"));
            l.Game.State.Pending.Mission.TowerPercent[1] = percent;
            var m = l.Game.State.Pending.ToSession(d);
            m.BotPlaysHuman = who == "computer";
            var s = m.Match.State;
            var sb = new StringBuilder("TRIAL seed " + s.Map.Layout + " " + seed + " towers " + percent + " " + who + ":");
            int every = who == "slow" ? 200 : who == "late" ? 80 : 50, from = who == "beginner" ? 0 : who == "late" ? 400 : 200;
            while (s.Winner == Winner.None && s.Tick < 3600)
            {
                if (who != "computer" && who != "idle" && s.Tick >= from && s.Tick % every == 0) StreamNewPlayerTests.Press(m);
                if (s.Tick % 600 == 0) sb.Append(" ").Append(Tower(s, d, 0)).Append(':').Append(Tower(s, d, 1));
                m.Step();
            }
            sb.Append(" || ").Append(s.Winner).Append(' ').Append(s.Tick / 600).Append(':').Append((s.Tick % 600 / 10).ToString("00")).Append(" falls ").Append(s.Mission.HeroesFelled[1]).Append(':').Append(s.Mission.HeroesFelled[0])
                .Append(" towers lost ").Append(BattleMissions.Progress(s, d, 1)).Append(" | ").Append(string.Join(",", s.Heroes.Where(h => h.Owner == 0).Select(h => d.heroes[h.Def].id))).Append(" v ").Append(string.Join(",", s.Heroes.Where(h => h.Owner == 1).Select(h => d.heroes[h.Def].id)));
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
