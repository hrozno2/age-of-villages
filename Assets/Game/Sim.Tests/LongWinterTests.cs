using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // The Long Winter: five battles in a row from the other side, each bringing something into the next.
    public class LongWinterTests
    {
        const string Data = "Assets/Game/Data/Resources/long-winter.json";
        static readonly int[] Five = { 0, 1, 2, 3, 4 };

        static LongWinter Story() { return LongWinter.Parse(File.ReadAllText(Data)); }
        static CampaignDefs Main() { return CampaignDefs.Parse(File.ReadAllText("Assets/Game/Data/Resources/campaign.json")); }
        static DifficultyDef Level(string id) { var d = Main(); return d.Difficulties[d.DifficultyIndex(id)]; }
        static MatchSession Session(int k, string level = "normal") { return Story().Setup(k, Level(level)).ToSession(TestWorld.LoadDefs()); }

        static Winner Run(MatchSession s, int ticks)
        {
            for (int i = 0; i < ticks && s.Match.State.Winner == Winner.None; i++) s.Step();
            return s.Match.State.Winner;
        }

        static int Words(string s) { return s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length; }

        [Test] public void EveryNameInTheFileExistsAndTheTextsAreShort()
        {
            var w = Story();
            var main = Main();
            var d = TestWorld.LoadDefs();
            Assert.AreEqual(5, w.Battles.Count);
            Assert.LessOrEqual(Words(w.Opening), 90);
            Assert.LessOrEqual(Words(w.Ending), 90);
            var goals = new HashSet<MissionGoal>();
            var peoples = new HashSet<string>();
            foreach (var b in w.Battles)
            {
                string id = b.Battle.Territory;
                Assert.IsTrue(goals.Add(b.Battle.Goal), id + " asks for what another battle asks for");
                peoples.Add(b.People);
                Assert.GreaterOrEqual(RaceSystem.Index(d, b.People), 0, id + " people");
                if (b.EnemyPeople.Length > 0) Assert.GreaterOrEqual(RaceSystem.Index(d, b.EnemyPeople), 0, id + " enemy people");
                Assert.GreaterOrEqual(main.Faction(b.Against), 0, id + " against");
                Assert.IsTrue(d.weather.weather.Exists(x => x.id == b.Weather), id + " weather");
                Assert.IsTrue(Enum.TryParse(b.Layout, out MapLayout map), id + " map");
                Assert.Greater(MapGenerator.Create(map, b.Seed).Lanes.Length, 0, id + " has trails");
                foreach (var t in b.Battle.Troops) Assert.GreaterOrEqual(DefIndex.Unit(d, t.Unit), 0, id + " sends " + t.Unit);
                foreach (var g in b.Gift.FreeBuildings) Assert.GreaterOrEqual(DefIndex.Building(d, g), 0, id + " gives " + g);
                Assert.LessOrEqual(Words(b.Briefing), 70, id + " briefing");
                Assert.LessOrEqual(Words(b.After), 50, id + " letter");
            }
            CollectionAssert.AreEquivalent(new[] { "glacian", "hag", "ancient_elf" }, peoples);
            Assert.IsTrue(w.Battles[4].Gift.Empty, "nothing comes after the last one");
        }

        [Test] public void AMissingTextIsNamed()
        {
            var e = Assert.Throws<FormatException>(() => LongWinter.Parse(File.ReadAllText(Data).Replace("\"twist\": \"Fog", "\"twost\": \"Fog")));
            StringAssert.Contains("winter2 has no twist", e.Message);
        }

        [Test] public void EveryBattleStartsWithItsPeopleOnItsGround([Values(0, 1, 2, 3, 4)] int k, [Values("easy", "normal", "hard")] string level)
        {
            var b = Story().Battles[k];
            var s = Session(k, level);
            var st = s.Match.State;
            var d = s.Match.Defs;
            Assert.IsTrue(Stream.On(st), "the core game");
            Assert.AreEqual(b.People, s.Races[0]);
            Assert.AreEqual(b.EnemyPeople.Length > 0 ? b.EnemyPeople : null, s.Races[1]);
            Assert.AreEqual(b.Weather, s.Weather);
            Assert.AreEqual(b.Layout, s.Layout.ToString());
            Assert.AreEqual(b.Battle.Goal, st.Mission.Spec.Goal);
            Assert.AreEqual(0, st.Mission.Spec.Side, "the goal is the player's");
            Assert.AreEqual(Winner.None, Run(s, 600), "a minute goes by");
            Assert.AreEqual(600, st.Tick);
        }

        [Test] public void TheDifficultyMovesTheClockTheRightWay()
        {
            int Limit(int k, string level) { return Story().Setup(k, Level(level)).Mission.Limit; }
            foreach (int k in new[] { 0, 1, 2 }) Assert.Greater(Limit(k, "easy"), Limit(k, "hard"), "more time to reach a goal");
            Assert.AreEqual(0, Limit(3, "normal"), "a battle for the hall lasts as long as any match");
            Assert.Less(Limit(4, "easy"), Limit(4, "hard"), "less time to hold out");
        }

        // Reaches (or fails) each battle's goal by hand, one step from the end.
        [Test] public void EveryGoalCanBeWonAndLost([ValueSource(nameof(Five))] int k, [Values(true, false)] bool win)
        {
            var s = Session(k);
            Run(s, 5);
            var st = s.Match.State;
            int side = win ? 0 : 1, count = st.Mission.Spec.Count;
            switch (st.Mission.Spec.Goal)
            {
                case MissionGoal.Towers:
                    if (!win) { st.Tick = st.Mission.Spec.Limit - 2; break; }
                    foreach (var b in st.Buildings) if (count > 0 && b.Owner == 1 && s.Match.Defs.buildings[b.Def].laneTier % 3 > 0) { b.Hp = 0; count--; }
                    break;
                case MissionGoal.Heroes: st.Mission.HeroesFelled[side] = count; break;
                case MissionGoal.Stock: st.Gather.Delivered[side * 3 + (int)st.Mission.Spec.Stock - 1] = count * 1000; break;
                case MissionGoal.Hall: st.Buildings.Find(b => b.Owner == 1 - side && s.Match.Defs.buildings[b.Def].id == Placement.TownHallId).Hp = 0; break;
                case MissionGoal.Hold:
                    if (win) st.Tick = st.Mission.Spec.Limit - 2; else s.Enqueue(new Resign { Player = 0 });
                    break;
                default: Assert.Fail("no test for " + st.Mission.Spec.Goal); break;
            }
            Assert.AreEqual(win ? Winner.Player0 : Winner.Player1, Run(s, 5));
        }

        [Test] public void EveryGiftIsThereInTheNextBattle()
        {
            int Count(MatchSession s, string id) { return s.Match.State.Buildings.FindAll(b => b.Owner == 0 && b.Complete && s.Match.Defs.buildings[b.Def].id == id).Count; }
            // The same battle without its gift, to compare with.
            MatchSession Bare(int k) { var b = Story().Setup(k, Level("normal")); b.PlayerBonus.StartGold = b.PlayerBonus.WavePercent = 0; b.PlayerBonus.FreeBuildings.Clear(); return b.ToSession(TestWorld.LoadDefs()); }
            Assert.AreEqual(0, Story().Setup(0, Level("normal")).PlayerBonus.StartGold, "the first battle brings nothing");
            Assert.AreEqual(200000, Session(1).Match.State.Players[0].Gold - Bare(1).Match.State.Players[0].Gold);
            Assert.AreEqual(1, Count(Session(2), "smithy") - Count(Bare(2), "smithy"));
            Assert.AreEqual(20, CampaignMatchHook.WavePercent(Session(3).Match.State, 0));
            Assert.AreEqual(2, Count(Session(4), "watchtower") - Count(Bare(4), "watchtower"));
        }

        [Test] public void ABattleGoesOnFromItsSave()
        {
            var s = Session(2);
            s.BotPlaysHuman = true;
            Run(s, 400);
            var back = SaveFile.Load(SaveFile.Parse(SaveFile.From(s).Write()), TestWorld.LoadDefs(), out string error);
            Assert.IsNull(error);
            back.BotPlaysHuman = true;
            Run(s, 300); Run(back, 300);
            Assert.AreEqual(s.Match.Checksum(), back.Match.Checksum());
        }

        [Test] public void TheMainCampaignsPlayersStayHuman()
        {
            var d = Main();
            var g = CampaignGame.New(d, 3, "compact", "normal");
            Assert.IsNull(g.MakeBattle(g.Player, d.Territory("t05"), 7, -1, -1).MatchRaces());
            var b = g.MakeBattle(g.Player, d.Territory("t31"), 7, -1, -1);
            Assert.AreEqual(b.EnemyRace, b.MatchRaces()[1]);
            Assert.IsNull(b.MatchRaces()[0]);
        }

        /// <summary>
        /// Every battle to its end with the computer in the player's chair, a line each: Tools/cloud-rules.sh BRANCH
        /// --filter "FullyQualifiedName~LongWinterBatch" --parts 10 --set "CAMPAIGN_SEEDS=10 CAMPAIGN_REPORT=out/battles.txt".
        /// CAMPAIGN_ONLY=winter2 plays only that one, CAMPAIGN_LEVELS=easy only that difficulty.
        /// </summary>
        [Test, Explicit("long: ten minutes on ten machines")] public void LongWinterBatch()
        {
            string Env(string name, string fallback) { var v = Environment.GetEnvironmentVariable(name); return string.IsNullOrEmpty(v) ? fallback : v; }
            int part = int.Parse(Env("PART", "0")), parts = int.Parse(Env("PARTS", "1")), seeds = int.Parse(Env("CAMPAIGN_SEEDS", "10")), n = 0;
            string only = Env("CAMPAIGN_ONLY", ""), file = Env("CAMPAIGN_REPORT", "");
            var jobs = new List<Action>();
            foreach (var level in Env("CAMPAIGN_LEVELS", "normal").Split(','))
                for (int k = 0; k < 5; k++)
                    for (int seed = 0; seed < seeds; seed++)
                    {
                        if (only.Length > 0 && !only.Contains("winter" + (k + 1)) || n++ % parts != part) continue;
                        int battle = k, more = seed;
                        jobs.Add(() =>
                        {
                            string line = Play(battle, level, more);
                            TestContext.Out.WriteLine(line);
                            if (file.Length > 0) lock (Five) File.AppendAllText(file, line + "\n");
                        });
                    }
            Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = 4 }, job => job());
        }

        // Seed 0 is the battle as the player gets it.
        static string Play(int k, string level, int seed)
        {
            var b = Story().Setup(k, Level(level));
            b.Seed += 100 * seed;
            var s = b.ToSession(TestWorld.LoadDefs());
            s.BotPlaysHuman = true;
            Run(s, 24000);
            var st = s.Match.State;
            var d = s.Match.Defs;
            int Towers(int p) { return st.Buildings.FindAll(x => x.Owner == p && x.Hp > 0 && d.buildings[x.Def].laneTier % 3 > 0).Count; }
            int Hall(int p) { var h = st.Buildings.Find(x => x.Owner == p && d.buildings[x.Def].id == Placement.TownHallId); return h == null ? 0 : (int)(100L * h.Hp / TownTech.MaxHp(st, d, h)); }
            return b.TerritoryId + "\t" + level + "\t" + b.Seed + "\t" + (st.Winner == Winner.Player0 ? "won" : "lost") + "\t" + (st.Tick / 600f).ToString("0.0") + "\t" + (st.Mission.End == MissionEnd.None ? "hall" : st.Mission.End.ToString())
                + "\tprogress " + BattleMissions.Progress(st, d, 0) + ":" + BattleMissions.Progress(st, d, 1) + " of " + b.Mission.Count + "\ttowers " + Towers(0) + ":" + Towers(1) + "\thall " + Hall(0) + ":" + Hall(1);
        }
    }
}
