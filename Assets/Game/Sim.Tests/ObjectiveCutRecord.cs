using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>Throw-away: what the core game does before and after objectives, big fights and random events are cut.</summary>
    public class ObjectiveCutRecord
    {
        const string Folder = "/private/tmp/claude-501/s/231005361881/scratchpad/objective-saves/";

        static int Env(string name, int fallback) { return int.TryParse(Environment.GetEnvironmentVariable(name), out int v) ? v : fallback; }

        static MatchSession Core(MapLayout map, int seed, string level, string a, string b, string weather)
        {
            return new MatchSession(map, seed, 5, 0, TestWorld.LoadDefs(), botLevel: level, races: new[] { a, b }, weather: weather, houseRules: Stream.Id) { BotPlaysHuman = true };
        }

        static MatchSession Battle(string territory)
        {
            var d = CampaignDefs.Parse(File.ReadAllText("Assets/Game/Data/Resources/campaign.json"));
            var g = CampaignGame.New(d, 3, "compact", "normal");
            var s = g.MakeBattle(g.Player, d.Territory(territory), 7, -1, -1).ToSession(TestWorld.LoadDefs());
            s.BotPlaysHuman = true;
            return s;
        }

        static MatchSession FiveTowns()
        {
            var d = TestWorld.LoadDefs();
            var plan = SiegeTowns.Plan(d, "dominion", new MatchBonus { StartGold = 700, FirstWavePercent = 15 }, new[] { "saints", "compact", "kin" }, new[] { true, false, false }, "elder",
                new MatchBonus { StartGold = 500, FirstWavePercent = 30 });
            return new MatchSession(MapLayout.BlackSpire, 1, d.siege.teamSize, 0, d, bonuses: plan.Bonuses, factions: plan.Factions, botLevel: d.siege.cityBotLevel, races: plan.Races,
                weather: d.siege.weather, houseRules: Stream.Id) { BotPlaysHuman = true };
        }

        static MatchSession Make(int i)
        {
            switch (i)
            {
                case 0: return FiveTowns();
                case 1: return Core(MapLayout.Badlands, 1, null, "human", "human", "dust");
                case 2: return Core(MapLayout.Splitwater, 2, "easy", "elf", "orc", "rain");
                case 3: return Core(MapLayout.LongwinterHollow, 3, "normal", "orc", "glacian", "snowfall");
                case 4: return Core(MapLayout.BitterFlats, 4, "hard", "hag", "human", "heat");
                case 5: return Core(MapLayout.AshfallCaldera, 5, "newplayer", "ancient_elf", "hag", "ash");
                case 6: return Core(MapLayout.IronhorseCut, 6, "hard", "glacian", "ancient_elf", null);
                case 7: return Battle("t24");
                default: return Battle("t02");
            }
        }

        static string Row(MatchSession x)
        {
            var s = x.Match.State;
            var sb = new StringBuilder("tick " + s.Tick);
            for (int p = 0; p < s.Players.Length; p++)
                sb.Append(" | p").Append(p).Append(" gold ").Append(s.Players[p].Gold).Append(" wood ").Append(s.Players[p].Wood).Append(" units ").Append(s.Units.Count(u => u.Owner == p));
            return sb.Append(" | sum ").Append(x.Match.Checksum()).ToString();
        }

        [Test] public void Record([Range(0, 8)] int i)
        {
            if (i % Env("PARTS", 1) != Env("PART", 0)) Assert.Ignore();
            var x = Make(i);
            var s = x.Match.State;
            var sb = new StringBuilder();
            string name = "REC " + i + " " + s.Map.Layout + " ";
            while (s.Winner == Winner.None && s.Tick < 40000) { x.Step(); if (s.Tick % 500 == 0) sb.Append(name).Append(Row(x)).Append('\n'); }
            sb.Append(name).Append("END ").Append(s.Winner).Append(' ').Append(Row(x)).Append(" | trains ").Append(s.Lane.Train.Runs).Append(" freight ").Append(s.Frontier.Freight.Runs)
                .Append(" events ").Append(s.Lane.Events.Sites.Sum(e => e.Runs)).Append(" troops at ").Append(s.Mission.LastTroopsTick).Append(" mission ").Append(s.Mission.End).Append('\n');
            TestContext.Out.WriteLine(sb.ToString());
        }

        [Test, Explicit] public void Write()
        {
            Directory.CreateDirectory(Folder);
            foreach (var (i, tick) in new[] { (1, 6000), (7, 4000), (0, 2500) })
            {
                var x = Make(i);
                while (x.Match.State.Tick < tick) x.Step();
                Assert.AreEqual(Winner.None, x.Match.State.Winner);
                File.WriteAllText(Folder + i + ".txt", SaveFile.From(x).Write());
                TestContext.Out.WriteLine("SAVE " + i + " " + Row(x) + " fighting " + x.Match.State.Units.Count(u => u.TargetEntityId != 0));
            }
        }

        [Test, Explicit] public void Load()
        {
            foreach (int i in new[] { 1, 7, 0 })
            {
                var save = SaveFile.Parse(File.ReadAllText(Folder + i + ".txt"));
                var notes = new List<string>();
                var x = SaveFile.Load(save, TestWorld.LoadDefs(), null, out var error, notes);
                Assert.IsNotNull(x, i + ": " + error);
                TestContext.Out.WriteLine("LOAD " + i + " by " + save.LoadedBy + " skipped orders " + save.SkippedCommands + " seal " + save.Integrity + " | " + Row(x));
                foreach (var n in notes) TestContext.Out.WriteLine("LOAD " + i + " note: " + n);
                x.BotPlaysHuman = true;
                for (int k = 0; k < 1500 && x.Match.State.Winner == Winner.None; k++) { x.Step(); if (x.Match.State.Tick % 500 == 0) TestContext.Out.WriteLine("LOAD " + i + " " + Row(x)); }
            }
        }
    }
}
