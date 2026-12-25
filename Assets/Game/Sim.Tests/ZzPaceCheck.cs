using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The checker's own look at lane/slower-match: one match a machine told minute by minute, and saves taken in it. Not to be merged.</summary>
    public class ZzPaceCheck
    {
        static int Env(string n, int f) { var v = Environment.GetEnvironmentVariable(n); return string.IsNullOrEmpty(v) ? f : int.Parse(v); }

        [Test, Explicit] public void Tells()
        {
            int seed = Env("BAL_FROM", 1);
            var defs = SoakHarness.Defs();
            var layout = (MapLayout)Enum.Parse(typeof(MapLayout), defs.maps.offered[seed / 4 % defs.maps.offered.Count]);
            var ids = defs.races.races;
            var races = new[] { ids[seed / 4 % 6].id, ids[(seed / 4 + 2) % 6].id };
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(layout, seed), Weather = MapCatalog.Weather(defs, layout), Seed = seed, TeamSize = 5, Races = races, HouseRules = Stream.Id }, defs);
            var s = m.State; var d = m.Defs;
            var bots = new[] { new BotController(1, seed), new BotController(0, seed + 7919) };
            var buffer = new List<Command>(); var sb = new StringBuilder("TELL " + layout + " " + races[0] + " (seat 0) against " + races[1] + " seed " + seed + "\n");
            var did = new Dictionary<string, int>(); var stood = new Dictionary<int, string>(); var news = new List<string>();
            while (s.Winner == Winner.None && s.Tick < 40000)
            {
                if (s.Tick % MatchSession.BotThinkInterval == 0)
                    foreach (var bot in bots)
                    {
                        buffer.Clear(); bot.Think(m, buffer);
                        foreach (var c in buffer)
                        {
                            m.Enqueue(c);
                            if (bot != bots[1]) { if (c is SendAll) news.Add("enemy sends all " + Clock(s.Tick)); continue; }
                            string k = c.GetType().Name + (c is PlaceBuilding pb ? ":" + d.buildings[pb.Def].id : "");
                            did.TryGetValue(k, out int n); did[k] = n + 1;
                        }
                    }
                m.Tick();
                var now = s.Buildings.Where(b => b.Hp > 0).ToDictionary(b => b.Id, b => (b.Owner == 0 ? "own " : "their ") + d.buildings[b.Def].id + (d.buildings[b.Def].laneTier > 0 ? " trail " + b.Lane + " tier " + d.buildings[b.Def].laneTier : ""));
                foreach (var x in stood) if (!now.ContainsKey(x.Key)) news.Add(x.Value + " lost " + Clock(s.Tick));
                stood = now;
                if (s.Tick % 600 != 0 && s.Winner == Winner.None) continue;
                sb.Append("-- minute ").Append(s.Tick / 600).Append(": orders ").Append(string.Join(", ", did.OrderByDescending(x => x.Value).Select(x => x.Key + " " + x.Value))).Append('\n');
                for (int p = 0; p < 2; p++)
                    sb.Append("   ").Append(p == 0 ? "own  " : "their").Append(" gold ").Append(s.Players[p].Gold / 1000).Append(" wood ").Append(s.Players[p].Wood / 1000).Append(" food ").Append(s.Players[p].Food / 1000).Append(" people ").Append(s.Players[p].Population)
                        .Append(" hall ").Append(TownTech.HallTier(s, p)).Append(" soldiers ").Append(string.Join("/", Enumerable.Range(0, 3).Select(l => s.Units.Count(u => u.Owner == p && !u.IsHero && u.Lane == l)))).Append(" towers ").Append(LaneSystem.Towers(s, d, p))
                        .Append(" heroes ").Append(string.Join(" ", s.Heroes.Where(h => h.Owner == p).Select(h => h.Level + ":" + h.Mode + ":" + h.Items.Count))).Append('\n');
                if (news.Count > 0) sb.Append("   news: ").Append(string.Join("; ", news)).Append('\n');
                did.Clear(); news.Clear();
            }
            sb.Append("END ").Append(Clock(s.Tick)).Append(" winner ").Append(s.Winner).Append(" sundown ").Append(s.Lane.Sundown).Append('\n');
            File.AppendAllText(Environment.GetEnvironmentVariable("BAL_OUT") ?? "Tools/soak-out/tell.md", sb.ToString());
        }

        static string Clock(int t) { return t / 600 + ":" + (t / 10 % 60).ToString("00"); }

        [TestCase(2400)] [TestCase(9000)] [TestCase(19500)]
        public void ASavedOpenMatchGoesOnExactly(int tick)
        {
            var live = new MatchSession(MapLayout.Badlands, 3, 5, 0, TestWorld.LoadDefs(true), houseRules: "stream") { BotPlaysHuman = true };
            while (live.Match.State.Winner == Winner.None && (live.Match.State.Tick < tick || (tick > 3600 && live.Match.State.Tick < tick + 3000 && !live.Match.State.Buildings.Exists(b => b.FallTaken > 0 && b.FallSecond == live.Match.State.Tick / 10)))) live.Step();
            Assert.AreEqual(Winner.None, live.Match.State.Winner);
            var loaded = SaveFile.Load(SaveFile.Parse(SaveFile.From(live).Write()), TestWorld.LoadDefs(true), null, out var error, null);
            Assert.IsNull(error, error);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
            Assert.AreEqual(StreamPace.TicksToOpen(live.Match.State, live.Match.Defs), StreamPace.TicksToOpen(loaded.Match.State, loaded.Match.Defs));
            for (int k = 0; k < 1500; k++) { live.Step(); loaded.Step(); }
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum(), "two and a half minutes on");
        }

        // A save made before the slower pace: it goes on, nobody throws and it still ends.
        [Test] public void AnOlderSaveGoesOn()
        {
            var old = new MatchSession(MapLayout.Splitwater, 5, 5, 0, TestWorld.LoadDefs(), houseRules: "stream") { BotPlaysHuman = true };
            while (old.Match.State.Tick < 2500) old.Step();
            int soldiers = old.Match.State.Units.Count(u => !u.IsHero && u.Owner == 0);
            var notes = new List<string>();
            var loaded = SaveFile.Load(SaveFile.Parse(SaveFile.From(old).Write()), TestWorld.LoadDefs(true), null, out var error, notes);
            Assert.IsNull(error, error);
            loaded.BotPlaysHuman = true;
            for (int k = 0; k < 6000 && loaded.Match.State.Winner == Winner.None; k++) loaded.Step();
            TestContext.Progress.WriteLine("older save: " + soldiers + " soldiers of seat 0 at the save, " + loaded.Match.State.Units.Count(u => !u.IsHero && u.Owner == 0) + " later, notes " + string.Join("|", notes));
        }

        // How far past the middle heroes get in the opening, and what moved them there.
        [TestCase(MapLayout.Badlands)] [TestCase(MapLayout.Splitwater)] [TestCase(MapLayout.BitterFlats)] [TestCase(MapLayout.LongwinterHollow)] [TestCase(MapLayout.AshfallCaldera)]
        public void ACrossingInTheOpening(MapLayout layout)
        {
            var worst = new Dictionary<int, string>(); var most = new Dictionary<int, long>();
            for (int seed = 1; seed <= 3; seed++)
            {
                var d0 = TestWorld.LoadDefs(true);
                var ids = d0.races.races;
                var m = new Match(new MatchSetup { Map = MapGenerator.Create(layout, seed), Seed = seed, TeamSize = 5, HouseRules = Stream.Id, Races = seed == 1 ? null : new[] { ids[seed].id, ids[seed + 2].id } }, d0);
                var s = m.State; var d = m.Defs;
                var bots = new[] { new BotController(0, 1), new BotController(1, 2) }; var buffer = new List<Command>();
                var pos = new Dictionary<int, Vec2i>();
                while (s.Tick < 3600)
                {
                    if (s.Tick % MatchSession.BotThinkInterval == 0) foreach (var bot in bots) { buffer.Clear(); bot.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                    m.Tick();
                    foreach (var u in s.Units)
                    {
                        if (!u.IsHero || u.Hp <= 0) continue;
                        long past = Geo.ISqrt(Geo.DistSq(u.Pos, Geo.TileCenter(s.Map.TownHalls[u.Owner]))) - Geo.ISqrt(Geo.DistSq(u.Pos, Geo.TileCenter(s.Map.TownHalls[1 - u.Owner])));
                        int key = seed * 100000 + u.Id;
                        most.TryGetValue(key, out long had);
                        if (past > had + 200)
                        {
                            most[key] = past; pos.TryGetValue(u.Id, out var from);
                            var h = s.Heroes.First(x => x.UnitId == u.Id);
                            worst[key] = "seed " + seed + " " + d.heroes[h.Def].id + " tick " + s.Tick + " past " + past + " from " + from.X + "," + from.Y + " to " + u.Pos.X + "," + u.Pos.Y + " mode " + h.Mode + " target " + u.TargetEntityId + " near " + s.Units.Count(o => o != u && o.Hp > 0 && Geo.DistSq(o.Pos, u.Pos) < 9000000);
                        }
                        pos[u.Id] = u.Pos;
                    }
                }
            }
            foreach (var x in worst.OrderByDescending(x => most[x.Key]).Take(6)) System.Console.WriteLine("CROSS " + layout + " " + x.Value);
        }
    }
}
