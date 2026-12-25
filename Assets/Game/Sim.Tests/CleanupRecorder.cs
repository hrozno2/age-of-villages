using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // THROW-AWAY: rows of whole matches before and after a clean-up step. Never merged.
    public class CleanupRecorderTests
    {
        static string Dir { get { return Environment.GetEnvironmentVariable("CLEANUP_OUT"); } }

        static MatchSession Core(MapLayout map, int seed, string race0, string race1, string level, string weather = null, string[] factions = null)
        {
            return new MatchSession(map, seed, 5, 0, TestWorld.LoadDefs(), factions: factions, botLevel: level, races: new[] { race0, race1 }, weather: weather) { BotPlaysHuman = true };
        }

        static MatchSession Battle(string id)
        {
            var d = CampaignDefs.Parse(File.ReadAllText("Assets/Game/Data/Resources/campaign.json"));
            var g = CampaignGame.New(d, 3, "compact", "normal");
            int t = d.Territory(id), p = g.Player;
            if (g.State.Owner[t] == p) g.State.Owner[t] = d.Faction("kin");
            var s = g.MakeBattle(p, t, 1000 + t, -1, -1).ToSession(TestWorld.LoadDefs());
            s.BotPlaysHuman = true;
            return s;
        }

        static MatchSession FiveTowns()
        {
            var d = TestWorld.LoadDefs();
            var plan = SiegeTowns.Plan(d, "dominion", new MatchBonus { StartGold = 700, FirstWavePercent = 15 }, new[] { "saints", "compact", "kin" }, new[] { true, false, false }, "elder",
                new MatchBonus { StartGold = 500, FirstWavePercent = 30 });
            return new MatchSession(MapLayout.BlackSpire, 1, d.siege.teamSize, 0, d, bonuses: plan.Bonuses, factions: plan.Factions, botLevel: d.siege.cityBotLevel, races: plan.Races, weather: d.siege.weather) { BotPlaysHuman = true };
        }

        static MatchSession Case(string name)
        {
            switch (name)
            {
                case "1-badlands": return Core(MapLayout.Badlands, 101, "human", "human", null, null, new[] { "dominion", "saints" });
                case "2-splitwater": return Core(MapLayout.Splitwater, 102, "orc", "elf", "hard");
                case "3-hoarfrost": return Core(MapLayout.HoarfrostPass, 103, "glacian", "hag", "normal", "snow");
                case "4-ashfall": return Core(MapLayout.AshfallCaldera, 104, "ancient_elf", "human", "easy", "ash");
                case "5-ironhorse": return Core(MapLayout.IronhorseCut, 105, "elf", "orc", "hard", "fog", new[] { "kin", "compact" });
                case "6-hangmoss": return Core(MapLayout.HangmossBayou, 106, "hag", "ancient_elf", "normal", "rain");
                case "7-campaign": return Battle("t24");
                default: return FiveTowns();
            }
        }

        public static readonly string[] Names = { "1-badlands", "2-splitwater", "3-hoarfrost", "4-ashfall", "5-ironhorse", "6-hangmoss", "7-campaign", "8-fivetowns" };

        // Everything the match keeps, but for what the step takes away: the snapshot without it, hashed.
        static readonly string[] SupportGone = { "OpenCalls=", "Call=", "CallLane=", "CallTicks=", "CallsIssued=", "Cooldown=", "LastAnswered=", "Shared=" };
        static readonly string[] BotGone = { "MakesCalls=", "Focus=", "focus=", "focusResolved=" };

        static string Digest(MatchSession m)
        {
            ulong h = 14695981039346656037UL;
            string skip = null;
            bool support = false, bot = false, heroes = false;
            foreach (var raw in Snapshot.Write(m).Split('\n'))
            {
                string line = raw, bare = line.TrimStart(' '), indent = line.Substring(0, line.Length - bare.Length);
                if (skip != null) { if (line == skip) skip = null; continue; }
                if (bare.StartsWith("defs=")) continue;
                if (bare == "Comp {") { skip = indent + "}"; continue; }
                if (indent.Length == 0) bot = bare.IndexOf("ot", StringComparison.Ordinal) >= 0 && bare.EndsWith("{");
                if (indent.Length <= 1) support = bare == "Support {";
                if (support && Array.Exists(SupportGone, bare.StartsWith)) continue;
                if (bot && Array.Exists(BotGone, bare.StartsWith)) continue;
                if (support && bare.StartsWith("Heroes [table")) { heroes = true; line = "Heroes " + bare.Replace("Answering ", ""); }
                else if (heroes && bare == "]") heroes = false;
                else if (heroes) line = Columns(m) ? bare.Substring(bare.IndexOf(' ') + 1) : bare;
                foreach (char c in line) { h ^= c; h *= 1099511628211UL; }
            }
            return h.ToString("x16");
        }

        // The hero table still has its first column, "Answering".
        static bool Columns(MatchSession m) { return typeof(SupportHero).GetField("Answering") != null; }

        static string Row(MatchSession m)
        {
            var s = m.Match.State;
            var sb = new StringBuilder("t " + s.Tick + " gold");
            foreach (var p in s.Players) sb.Append(' ').Append(p.Gold);
            sb.Append(" wood");
            foreach (var p in s.Players) sb.Append(' ').Append(p.Wood);
            return sb.Append(" units ").Append(s.Units.Count).Append(" buildings ").Append(s.Buildings.Count).Append(" winner ").Append(s.Winner)
                .Append(" state ").Append(Digest(m)).Append(" checksum ").Append(m.Match.Checksum()).ToString();
        }

        static void Play(MatchSession m, int ticks, StringBuilder rows)
        {
            var s = m.Match.State;
            for (int i = 0; i < ticks && s.Winner == Winner.None; i++)
            {
                m.Step();
                if (s.Tick % 500 == 0) rows.Append(Row(m)).Append('\n');
            }
            rows.Append("end ").Append(Row(m)).Append('\n');
        }

        static void Out(string file, string text)
        {
            TestContext.Out.WriteLine("## " + file + "\n" + text + "##");
            if (Dir != null) File.WriteAllText(Path.Combine(Dir, file), text);
        }

        [TestCaseSource(nameof(Names)), Parallelizable(ParallelScope.Children)] public void Rows(string name)
        {
            var rows = new StringBuilder();
            Play(Case(name), 40000, rows);
            Out(name + ".txt", rows.ToString());
        }

        // The three old saves, and how each goes on after loading.
        [Explicit, TestCase("2-splitwater", 6000), TestCase("7-campaign", 3500), TestCase("8-fivetowns", 3000)] public void Saves(string name, int at)
        {
            var m = Case(name);
            while (m.Match.State.Tick < at && m.Match.State.Winner == Winner.None) m.Step();
            File.WriteAllText(Path.Combine(Dir, name + ".save"), SaveFile.From(m).Write());
            File.WriteAllText(Path.Combine(Dir, name + ".at"), Row(m));
        }

        [Explicit, TestCase("2-splitwater"), TestCase("7-campaign"), TestCase("8-fivetowns")] public void Loads(string name)
        {
            string saves = Environment.GetEnvironmentVariable("CLEANUP_SAVES") ?? Dir;
            var notes = new List<string>();
            var file = SaveFile.Parse(File.ReadAllText(Path.Combine(saves, name + ".save")));
            var m = SaveFile.Load(file, TestWorld.LoadDefs(), null, out string error, notes);
            Assert.IsNotNull(m, error + " " + string.Join("; ", notes));
            Assert.AreEqual(SaveFile.LoadPath.Snapshot, file.LoadedBy, file.LoadReason);
            Assert.IsTrue(Stream.On(m.Match.State), "the core game");
            m.BotPlaysHuman = true;
            var rows = new StringBuilder("loaded " + Row(m) + "\nsaved  " + File.ReadAllText(Path.Combine(saves, name + ".at")) + "\n");
            Play(m, 2000, rows);
            Out("loaded-" + name + ".txt", rows + string.Join("\n", notes) + "\n");
        }
    }
}
