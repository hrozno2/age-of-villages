// Throw-away check of lane/tick-cost: the same matches under the old and the new rules.
using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Text;
using AgeOfVillages.Sim; using Stream = AgeOfVillages.Sim.Stream; using AgeOfVillages.Sim.Campaign;
static class Program
{
    static string root; static GameDefs Defs() { return UnityEngine.JsonUtility.FromJson<GameDefs>(File.ReadAllText(root + "/Assets/Game/Data/Resources/defs.json")); }
    sealed class G { public string Name; public Func<MatchSession> New; public int Max = 36000, SaveAt = 5000, ResignAt = -1, ResignSeat; public bool Stress; }
    static G Two(MapLayout l, int seed, string a, string b, string level = null, bool stress = false, int save = 5000) { return new G { Name = l + " " + a + "/" + b + " " + (level ?? "-") + " " + seed + (stress ? " stress" : ""), Stress = stress, SaveAt = save,
        New = () => { var d = Defs(); return new MatchSession(l, seed, 5, 0, d, races: new[] { a, b }, weather: MapCatalog.Weather(d, l), houseRules: Stream.Id, botLevel: level) { BotPlaysHuman = true }; } }; }
    static G Siege(string kind, int seed, int resignAt, int seat, bool stress = false) { return new G { Name = "siege " + kind + " " + seed + " resign " + seat + "@" + resignAt + (stress ? " stress" : ""), Stress = stress, SaveAt = 4100, ResignAt = resignAt, ResignSeat = seat,
        New = () => { var d = Defs();
            var sworn = kind == "sworn" ? new[] { true, true, true } : kind == "mixed" ? new[] { false, true, false } : new[] { false, false, false };
            var plan = SiegeTowns.Plan(d, "dominion", new MatchBonus { StartGold = 700, FirstWavePercent = 15 }, new[] { "saints", "compact", "kin" }, sworn, "elder", new MatchBonus { StartGold = 500, FirstWavePercent = 30 });
            return new MatchSession(MapLayout.BlackSpire, seed, d.siege.teamSize, 0, d, bonuses: plan.Bonuses, factions: plan.Factions, botLevel: string.IsNullOrEmpty(d.siege.cityBotLevel) ? null : d.siege.cityBotLevel, races: plan.Races, weather: string.IsNullOrEmpty(d.siege.weather) ? null : d.siege.weather, houseRules: Stream.Id) { BotPlaysHuman = true }; } }; }
    static G Battle(string t, int seed) { return new G { Name = "battle " + t + " " + seed, SaveAt = 3000, New = () => { var c = CampaignDefs.Parse(File.ReadAllText(root + "/Assets/Game/Data/Resources/campaign.json")); var g = CampaignGame.New(c, 5, "saints", "normal"); var a = g.MakeBattle(g.Player, c.Territory(t), seed, -1, -1).ToSession(Defs()); a.BotPlaysHuman = true; return a; } }; }
    static G Old(MapLayout l, int seed, bool stress) { return new G { Name = "old " + l + " " + seed + (stress ? " stress" : ""), Stress = stress, Max = 12000, SaveAt = 4000, New = () => new MatchSession(l, seed, MatchSession.DefaultTeamSize(l), 0, Defs()) { BotPlaysHuman = true } }; }
    static List<G> All() { return new List<G> {
        Two(MapLayout.Badlands, 301, "human", "orc"), Two(MapLayout.Splitwater, 302, "elf", "hag"), Two(MapLayout.LongwinterHollow, 303, "glacian", "ancient_elf"), Two(MapLayout.BitterFlats, 304, "hag", "human", null, false, 7200), Two(MapLayout.AshfallCaldera, 305, "orc", "elf"),
        Two(MapLayout.Badlands, 306, "ancient_elf", "hag", "hard", false, 9000), Two(MapLayout.Splitwater, 307, "orc", "glacian"), Two(MapLayout.LongwinterHollow, 308, "elf", "human", "hard"), Two(MapLayout.BitterFlats, 309, "glacian", "elf"), Two(MapLayout.AshfallCaldera, 310, "human", "ancient_elf", "easy", false, 7200),
        Two(MapLayout.Badlands, 311, "glacian", "human", null, true, 4200), Two(MapLayout.Splitwater, 312, "human", "human", null, false, 10800), Two(MapLayout.LongwinterHollow, 313, "hag", "orc", null, true, 3000), Two(MapLayout.BitterFlats, 314, "ancient_elf", "orc", "easy"), Two(MapLayout.AshfallCaldera, 315, "elf", "glacian", "hard", false, 6000),
        Battle("t11", 316), Battle("t21", 317), Battle("t18", 318), Siege("mixed", 319, -1, 0), Siege("sworn", 320, 4000, 2) }; }
    static string Sha(string t) { using var h = System.Security.Cryptography.SHA256.Create(); return Convert.ToHexString(h.ComputeHash(Encoding.UTF8.GetBytes(t))).Substring(0, 16); }
    // What the player or luck might do at any time: towers fall, a hero's manner changes.
    static void Stress(MatchState s) {
        if (s.Tick % 400 == 399) { var r = new Random(s.Tick); var b = s.Buildings.FindAll(x => x.Hp > 0 && x.Def != DefIndex.Building(D, Placement.TownHallId)); if (b.Count > 0) b[r.Next(b.Count)].Hp = 0; }
        if (s.Tick % 150 == 77) { var r = new Random(s.Tick); foreach (var h in s.Heroes) { h.Stance = (HeroStance)r.Next(3); h.Focus = (HeroFocus)r.Next(Enum.GetValues(typeof(HeroFocus)).Length); } } }
    static GameDefs D;
    static void Step(G g, MatchSession a) { var s = a.Match.State; D = a.Match.Defs; if (g.Stress) Stress(s); if (s.Tick == g.ResignAt) a.Match.Enqueue(new Resign { Player = g.ResignSeat }); a.Step(); }
    static void Main(string[] x) {
        root = x[0]; var g = All()[int.Parse(x[1])]; int runs = int.Parse(x[2]); if (x.Length > 4) g.Max = int.Parse(x[4]);
        var log = new StringBuilder(); double[] best = null; long[] bytes = null; int[] units = null; string text = null; int ticks = 0; long town = 0, round = 0, fields = 0; int off = 0;
        for (int run = 0; run < runs; run++) {
            var a = g.New(); var s = a.Match.State; ulong orders = 14695981039346656037UL; int count = 0; a.CommandQueued += (t, c) => { foreach (char k in t + " " + CommandText.Write(c) + "\n") orders = (orders ^ k) * 1099511628211UL; count++; }; var ms = new double[g.Max]; bytes = new long[g.Max]; units = new int[g.Max];
            while (s.Winner == Winner.None && s.Tick < g.Max) {
                int t = s.Tick; units[t] = s.Units.Count;
                if (run == 0 && t == g.SaveAt) text = SaveFile.From(a).Write();
                long b0 = GC.GetAllocatedBytesForCurrentThread(), t0 = Stopwatch.GetTimestamp(); Step(g, a);
                ms[t] = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency; bytes[t] = GC.GetAllocatedBytesForCurrentThread() - b0;
                if (run == 0 && s.Tick % 20 == 0) log.Append("P " + s.Tick + " " + a.Match.Checksum().ToString("x16") + " orders " + count + " " + orders.ToString("x16") + (s.Tick % 600 == 0 ? " save " + Sha(SaveFile.From(a).Write()) : "") + "\n");
                // How often the heroes' ways of lane/hero-life were in use, and whether each such field is the plainest Dijkstra's.
                if (s.Tick % 20 == 0 && s.FlowFields != null) { foreach (var k in s.FlowFields.PointFields.Keys) if (k < 0) town++; foreach (var h in s.Heroes) { var th = TeamSystem.Of(s, h); if (th != null && th.Round) round++; } }
                if (s.Tick % 200 == 0 && s.FlowFields != null) foreach (var f in s.FlowFields.PointFields.Values) { fields++; if (!f.MatchesPlain()) off++; }
            }
            if (run == 0) log.Append("P end " + s.Tick + " " + s.Winner + " " + a.Match.Checksum().ToString("x16") + " orders " + count + " " + orders.ToString("x16") + " " + Sha(SaveFile.From(a).Write()) + "\n");
            ticks = s.Tick; best = best == null ? ms : best.Select((v, i) => Math.Min(v, ms[i])).ToArray();
        }
        if (text != null) { // on from the save: a fresh set of kept values against those of the match that never stopped
            var a = SaveFile.Load(SaveFile.Parse(text), Defs(), out string error); if (a == null) log.Append("L error " + error + "\n"); else { a.BotPlaysHuman = true; var s = a.Match.State;
            while (s.Winner == Winner.None && s.Tick < g.Max) { Step(g, a); if (s.Tick % 20 == 0) log.Append("L " + s.Tick + " " + a.Match.Checksum().ToString("x16") + "\n"); } log.Append("L end " + s.Tick + " " + s.Winner + " " + a.Match.Checksum().ToString("x16") + "\n"); } }
        File.WriteAllText(x[3], log.ToString());
        string Say(string what, IEnumerable<int> pick) { var i = pick.ToArray(); if (i.Length < 50) return ""; var v = i.Select(k => best[k]).OrderBy(k => k).ToArray(); return " | " + what + " n" + i.Length + " avg " + v.Average().ToString("0.000") + " p99 " + v[(int)(v.Length * .99)].ToString("0.000") + " max " + v[^1].ToString("0.000") + " (t" + i.OrderByDescending(k => best[k]).First() + ") bytes " + (long)i.Average(k => bytes[k]) + " median " + i.Select(k => bytes[k]).OrderBy(k => k).ElementAt(i.Length / 2); }
        var alls = Enumerable.Range(0, ticks).Where(k => k > 200);
        Console.WriteLine(g.Name + ": " + ticks + " ticks, town-only fields kept " + town + ", heroes going round " + round + ", point fields looked at " + fields + " of them wrong " + off + Say("all", alls) + Say("min18+", alls.Where(k => k >= 10800)) + Say("250+", alls.Where(k => units[k] >= 250)));
    }
}
