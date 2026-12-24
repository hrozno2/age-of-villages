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
            foreach (int towers in new[] { 10, 20 })
                foreach (var help in new[] { "none", "6 rider 100" })
                {
                    foreach (var who in new[] { "computer", "beginner", "beginner1", "beginner2", "slow", "idle" }) yield return new TestCaseData(help, 290, who, towers);
                    foreach (int seed in new[] { 1, 2, 3 }) foreach (var who in new[] { "beginner", "idle" }) yield return new TestCaseData(help, seed, who, towers);
                }
        }

        [TestCaseSource(nameof(Rows))]
        public void Trial(string help, int seed, string who, int percent)
        {
            var d = TestWorld.LoadDefs();
            var l = new Campaign.CampaignLesson(Campaign.CampaignLessonDefs.Parse(System.IO.File.ReadAllText("Assets/Game/Data/Resources/campaign.json"), System.IO.File.ReadAllText("Assets/Game/Data/Resources/campaign-training.json")), "ground");
            l.Game.LessonSeed = seed;
            l.Game.Attack(l.Defs.Map.Territory("flats"));
            var battle = l.Game.State.Pending;
            var h = help.Split(' ');
            if (h.Length == 3) battle.Mission.Troops.Add(new MissionTroops { Player = 0, At = 300, Every = 600, Unit = h[1], Count = int.Parse(h[0]), Percent = int.Parse(h[2]) });
            var layout = help; battle.Mission.TowerPercent[1] = percent; int pick = who.EndsWith("1") ? 1 : who.EndsWith("2") ? 2 : 0;
            var m = battle.ToSession(d);
            if (who == "computer") m.BotPlaysHuman = true;
            var s = m.Match.State;
            var sb = new StringBuilder();
            sb.Append("TRIAL ").Append(layout).Append(" seed ").Append(seed).Append(" towers ").Append(percent).Append(' ').Append(who).Append(':');
            int style = -1, post = -1, every = who == "slow" ? 200 : 50;
            while (s.Winner == Winner.None && s.Tick < 3600)
            {
                if (who != "computer" && who != "idle" && s.Tick > 0 && s.Tick % every == 0) Press(m, pick);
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

        [TestCase(290, 25)] [TestCase(1, 50)]
        public void Where(int seed, int percent)
        {
            var d = TestWorld.LoadDefs();
            var l = new Campaign.CampaignLesson(Campaign.CampaignLessonDefs.Parse(System.IO.File.ReadAllText("Assets/Game/Data/Resources/campaign.json"), System.IO.File.ReadAllText("Assets/Game/Data/Resources/campaign-training.json")), "ground");
            l.Game.LessonSeed = seed;
            l.Game.Attack(l.Defs.Map.Territory("flats"));
            l.Game.State.Pending.Mission.TowerPercent[1] = percent;
            var m = l.Game.State.Pending.ToSession(d);
            var s = m.Match.State;
            foreach (var b in s.Buildings) if (d.buildings[b.Def].laneTier > 0) Console.WriteLine("WHERE " + seed + " tower of " + b.Owner + " " + d.buildings[b.Def].id + " tier " + d.buildings[b.Def].laneTier + " at " + b.Origin.X + "," + b.Origin.Y + " hp " + b.Hp + " of " + d.buildings[b.Def].hp);
            while (s.Winner == Winner.None && s.Tick < 3000)
            {
                if (s.Tick > 0 && s.Tick % 50 == 0) Press(m);
                if (s.Tick >= 900 && s.Tick % 150 == 0)
                {
                    var foe = s.Buildings.Find(b => b.Owner == 1 && d.buildings[b.Def].laneTier == 1);
                    var at = Geo.TileCenter(foe.Origin);
                    var sb = new StringBuilder("WHERE " + seed + " tick " + s.Tick + " tower hp " + foe.Hp + " | mine by tiles from it:");
                    foreach (var g in s.Units.Where(u => u.Owner == 0 && !u.IsHero).GroupBy(u => (int)(Math.Sqrt(Geo.DistSq(u.Pos, at)) / Geo.Tile / 5)).OrderBy(g => g.Key)) sb.Append(' ').Append(g.Key * 5).Append('+').Append(':').Append(g.Count());
                    foreach (var h in s.Heroes) { var u = s.Units.Find(x => x.Id == h.UnitId); sb.Append(" | ").Append(h.Owner).Append(' ').Append(d.heroes[h.Def].id).Append(" L").Append(h.Level).Append(' ').Append(h.Mode).Append(u == null ? " dead" : " " + (int)(Math.Sqrt(Geo.DistSq(u.Pos, at)) / Geo.Tile) + " tiles, hp " + u.Hp * 100 / u.MaxHp + "%"); }
                    Console.WriteLine(sb.ToString());
                }
                m.Step();
            }
            Console.WriteLine("WHERE " + seed + " " + s.Winner + " at " + s.Tick);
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
        static void Press(MatchSession m, int pick = 0)
        {
            var s = m.Match.State; var d = m.Match.Defs;
            if (BuildBoard.CanPickBuild(s, d, 0)) m.Enqueue(new PickBuild { Player = 0, Build = pick });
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
