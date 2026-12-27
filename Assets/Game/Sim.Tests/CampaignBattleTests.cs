using System.Collections.Generic;
using System.IO;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // The campaign's own battles: each has its goal and twist; the difficulty; what a lost battle costs.
    public class CampaignBattleTests
    {
        static CampaignDefs Defs() { return CampaignDefs.Parse(File.ReadAllText("Assets/Game/Data/Resources/campaign.json")); }

        static MatchSession Session(string mission, MapLayout layout = MapLayout.Badlands)
        {
            return new MatchSession(layout, 5, MatchSession.DefaultTeamSize(layout), 0, TestWorld.LoadDefs(), houseRules: Stream.Id, mission: mission);
        }

        static Winner Run(MatchSession s, int ticks)
        {
            for (int i = 0; i < ticks && s.Match.State.Winner == Winner.None; i++) s.Step();
            return s.Match.State.Winner;
        }

        static void Fell(Match m, int owner, int count)
        {
            foreach (var b in m.State.Buildings)
                if (count > 0 && b.Owner == owner && m.Defs.buildings[b.Def].laneTier % 3 > 0 && b.Hp > 0) { b.Hp = 0; count--; }
        }

        // ---- the data ------------------------------------------------------------------------------------------

        [Test] public void EveryTerritoryHasItsOwnBattleAndWords()
        {
            var d = Defs();
            var defs = TestWorld.LoadDefs();
            string words = File.ReadAllText("Assets/Game/Data/Resources/campaign-text.json");
            Assert.AreEqual(d.Territories.Count, d.Battles.Count);
            var g = CampaignGame.New(d, 3, "compact", "normal");
            var seen = new Dictionary<string, string>();
            for (int t = 0; t < d.Territories.Count; t++)
            {
                string id = d.Territories[t].Id;
                var def = d.Battle(t);
                Assert.IsNotNull(def, id);
                var b = g.MakeBattle(g.Player, t, 7, -1, -1);
                Assert.IsTrue(b.TryLayout(out _), id + " layout");
                string same = b.Layout + "|" + b.Weather + "|" + b.Mission;
                Assert.IsFalse(seen.ContainsKey(same), id + " is the same battle as " + (seen.ContainsKey(same) ? seen[same] : ""));
                seen[same] = id;
                foreach (var tr in def.Troops) Assert.IsTrue(defs.units.Exists(u => u.id == tr.Unit), id + " sends " + tr.Unit);
                var m = new Match(b.ToMatchSetup(), TestWorld.LoadDefs());
                Assert.IsTrue(Stream.On(m.State), id + " plays the core game");
                if (def.Goal == MissionGoal.Towers) Assert.LessOrEqual(def.Count, m.State.Mission.StartTowers[1], id + " asks for more towers than the map has");
                if (def.Goal == MissionGoal.Points) Assert.Greater(m.State.Points.Length, 0, id + " has flags");
                Assert.Greater(m.State.Map.Lanes.Length, 0, id + " is on a map with trails, so High Noon and the Death March come");
                Assert.AreEqual(id == "t02" || id == "t26" || id == "t28" || id == "t31", b.Mission.Limit > 0, id + ": only outlasting a night, a storm, the ships or the Glacians has a clock");
                Assert.AreEqual(def.Goal == MissionGoal.Hold, b.Mission.Limit > 0, id);
                StringAssert.Contains("\"" + id + "\": {\n", words, id + " has words");
            }
            foreach (var dif in d.Difficulties)
                foreach (var level in dif.Levels) Assert.IsTrue(defs.qa.levels.Exists(l => l.id == level), dif.Id + " level " + level);
        }

        // ---- the goals -----------------------------------------------------------------------------------------

        [Test] public void AMissionIsTheSameAfterWritingAndReading()
        {
            string line = "goal:stock;side:1;count:1200;limit:0;race:1;stock:gold;towers1:60;troops:1,2400,1200,sparker,1,80,-1";
            Assert.AreEqual(line, BattleMission.Parse(line).ToString());
            Assert.IsNull(BattleMission.Parse(null));
            Assert.Throws<System.FormatException>(() => BattleMission.Parse("goal:dance"));
            Assert.Throws<System.FormatException>(() => BattleMission.Parse("goal:hold;side:0"));
            Assert.AreEqual(MissionGoal.Hall, BattleMission.Parse("goal:rounds;side:0;count:2;limit:16000;race:1").Goal, "a battle saved with the old game's goal still opens");
            Assert.AreEqual(MissionGoal.Hall, BattleMission.Parse("goal:relics;side:0;count:2;limit:16000;race:1").Goal, "and one saved with the relics to bring home");
            Assert.AreEqual(MissionGoal.Hall, BattleMission.Parse("goal:beast;side:0;count:1;limit:16000;race:1").Goal, "and one saved with a great beast");
            Assert.AreEqual(0, BattleMission.Parse("goal:towers;side:0;count:2;limit:16000").Limit, "an attack saved with a clock has none now");
        }

        [Test] public void EnoughTowersWinAndNoClockEndsAnAttack()
        {
            var s = Session("goal:towers;side:0;count:2;limit:300");
            Fell(s.Match, 1, 2);
            Assert.AreEqual(Winner.Player0, Run(s, 5));
            Assert.AreEqual(MissionEnd.GoalMet, s.Match.State.Mission.End);
            s = Session("goal:towers;side:0;count:2;limit:300");
            Fell(s.Match, 1, 1);
            Assert.AreEqual(Winner.None, Run(s, 310));
        }

        [Test] public void ADefenceIsWonByTwoTowersAndReachingTheirTown()
        {
            // Player 1 defends. A soldier of its own set down at a place, after so many of the attackers' towers fell.
            MatchSession Drive(int towers, int at)
            {
                var s = Session("goal:drive;side:1;count:2;limit:0;troops:1,1,0,deputy,1,100,0");
                Run(s, 2);
                Fell(s.Match, 0, towers);
                var u = s.Match.State.Units.Find(x => x.Owner == 1 && !x.IsHero);
                Assert.IsNotNull(u);
                var hall = Defence.HallCentre(s.Match.State, s.Match.Defs, at);
                u.Pos = new Vec2i(hall.X + 4 * Geo.Tile, hall.Y);
                u.Hp = u.MaxHp = 1000000; // it has to live through their heroes, who start right there
                Run(s, 2);
                return s;
            }
            Assert.AreEqual(Winner.None, Drive(1, 0).Match.State.Winner, "one tower is not enough");
            Assert.AreEqual(Winner.None, Drive(2, 1).Match.State.Winner, "nor are two with nobody at their town");
            var won = Drive(2, 0);
            Assert.AreEqual(Winner.Player1, won.Match.State.Winner);
            Assert.AreEqual(MissionEnd.GoalMet, won.Match.State.Mission.End);
        }

        [Test] public void HoldingOutWinsAtTheLimitAndAFallenHallStillLoses()
        {
            Assert.AreEqual(Winner.Player1, Run(Session("goal:hold;side:1;count:1;limit:200"), 210));
            var s = Session("goal:hold;side:1;count:1;limit:200");
            s.Enqueue(new Resign { Player = 1 });
            Assert.AreEqual(Winner.Player0, Run(s, 5));
            Assert.AreEqual(MissionEnd.None, s.Match.State.Mission.End);
        }

        [Test] public void ARaceCanBeLost()
        {
            foreach (string goal in new[] { "heroes", "points", "stock" })
            {
                var s = Session("goal:" + goal + ";side:0;count:3;limit:9000;race:1;stock:wood");
                s.Match.State.Mission.HeroesFelled[1] = 3;
                s.Match.State.Mission.PointTicks[1] = 3;
                s.Match.State.Gather.Delivered[3 + (int)Resource.Wood - 1] = 3000;
                Assert.AreEqual(Winner.Player1, Run(s, 3), goal);
                Assert.AreEqual(MissionEnd.RivalFirst, s.Match.State.Mission.End, goal);
            }
        }

        [Test] public void TwistsArrive()
        {
            var plain = Session(null);
            var s = Session("goal:hall;side:0;count:1;limit:0;towers1:60;troops:1,20,30,sparker,1,80,-1");
            int Towers(MatchSession x, int p) { int hp = 0; foreach (var b in x.Match.State.Buildings) if (b.Owner == p && x.Match.Defs.buildings[b.Def].laneTier % 3 > 0) hp += b.Hp; return hp; }
            Assert.AreEqual(Towers(plain, 0), Towers(s, 0));
            Assert.Less(Towers(s, 1), Towers(plain, 1) * 61 / 100);
            int Sparkers() { int n = 0, def = s.Match.Defs.units.FindIndex(u => u.id == "sparker"); foreach (var u in s.Match.State.Units) if (u.Owner == 1 && u.Def == def) n++; return n; }
            Run(s, 19);
            Assert.AreEqual(0, Sparkers());
            Run(s, 2);
            int lanes = Sparkers();
            Assert.Greater(lanes, 0);
            Assert.AreEqual(20, s.Match.State.Mission.LastTroopsTick);
            Run(s, 30);
            Assert.AreEqual(lanes * 2, Sparkers(), "and again");
        }

        [Test] public void AMissionSurvivesSavingAndReplaying()
        {
            var defs = TestWorld.LoadDefs();
            var s = Session("goal:heroes;side:0;count:50;limit:9000;race:1;troops:1,100,200,rider,1,80,-1");
            s.BotPlaysHuman = true;
            Run(s, 500);
            string text = SaveFile.From(s).Write();
            var back = SaveFile.Load(SaveFile.Parse(text), defs, out string error);
            Assert.IsNull(error);
            Assert.AreEqual(s.Match.Checksum(), back.Match.Checksum());
            Assert.AreEqual(s.Mission, back.Mission);
            back.BotPlaysHuman = true;
            Run(s, 300); Run(back, 300);
            Assert.AreEqual(s.Match.Checksum(), back.Match.Checksum());
            var cut = SaveFile.Parse(text.Substring(0, text.IndexOf("\nsnapshot=") + 40));
            var replayed = SaveFile.Load(cut, defs, out error);
            Assert.IsNull(error, "rebuilt from its orders");
            Assert.AreEqual(500, replayed.Match.State.Tick);
        }

        // A battle saved with a goal the old game had: the same ground and supplies, today's goal.
        [Test] public void AnOldCampaignSaveGetsTodaysGoalForItsWaitingBattle()
        {
            var d = Defs();
            var g = CampaignGame.New(d, 3, "compact", "normal");
            g.State.Pending = g.MakeBattle(d.Faction("kin"), d.Territory("t03"), 7, -1, -1); g.State.Phase = CampaignPhase.Battle;
            string now = g.Save(), was = System.Text.RegularExpressions.Regex.Replace(now, @"(battleTwist=\d+\|[^|\n]*)\|\|\|", "$1|payroll_train|gold_rush|") + "battleMission=goal:rounds;side:0;count:2;limit:16000;race:1\n";
            Assert.AreNotEqual(now, was);
            StringAssert.Contains("payroll_train", was);
            var back = CampaignGame.Load(d, was);
            Assert.AreEqual(g.State.Pending.Mission.ToString(), back.State.Pending.Mission.ToString());
            Assert.AreEqual(now, back.Save(), "nothing else changed");
        }

        [Test] public void TheMapSaysTheDefenceAndTheDreadAsTheyAre()
        {
            var d = Defs();
            foreach (string dif in new[] { "easy", "normal", "hard" })
            {
                var g = CampaignGame.New(d, 3, "compact", dif);
                g.IntentOdds(d.Faction("kin"), g.Capital(g.Player), out _, out int met);
                Assert.AreEqual(met, g.DefenceOf(g.Capital(g.Player)), dif + ": what a rival's attack meets");
                g.State.ElderEntered = true;
                g.State.Dread = 10;
                int rise = g.DreadRise;
                g.EndTurn();
                Assert.AreEqual(10 + rise, g.State.Dread, dif);
            }
        }

        // ---- difficulty and lost battles -------------------------------------------------------------------------

        [Test] public void TheDifficultyChangesTheBattleAndIsSaved()
        {
            var d = Defs();
            int t02 = d.Territory("t02"), t08 = d.Territory("t08"), t32 = d.Territory("t32");
            BattleSetup Make(string dif, int t) { var g = CampaignGame.New(d, 3, "compact", dif); return g.MakeBattle(g.Player, t, 7, -1, -1); }
            Assert.AreEqual("easy", Make("easy", t08).BotLevel);
            Assert.AreEqual("easy", Make("easy", t32).BotLevel);
            Assert.AreEqual("hard", Make("hard", t32).BotLevel);
            Assert.Less(Make("easy", t02).Mission.Limit, Make("normal", t02).Mission.Limit);
            Assert.Greater(Make("hard", t02).Mission.Limit, Make("normal", t02).Mission.Limit);
            Assert.Greater(Make("hard", t32).EnemyBonus.StartGold, Make("normal", t32).EnemyBonus.StartGold);

            var game = CampaignGame.New(d, 3, "compact", "hard");
            game.Attack(d.Territory("t02"));
            var back = CampaignGame.Load(d, game.Save());
            Assert.AreEqual("hard", back.Difficulty.Id);
            Assert.AreEqual(game.State.Pending.Mission.ToString(), back.State.Pending.Mission.ToString());
            Assert.AreEqual(game.State.Pending.BotLevel, back.State.Pending.BotLevel);
            Assert.AreEqual(game.Save(), back.Save());

            var lines = new List<string>(game.Save().Split('\n'));
            lines.RemoveAll(l => l.StartsWith("difficulty=") || l.StartsWith("tries=") || l.StartsWith("battleTwist=") || l.StartsWith("battleMission="));
            var old = CampaignGame.Load(d, string.Join("\n", lines));
            Assert.AreEqual("normal", old.Difficulty.Id, "a campaign from before difficulties goes on as normal");
        }

        [Test] public void SettlingABattleRestsOnFriends()
        {
            var d = Defs();
            var g = CampaignGame.New(d, 3, "compact", "normal");
            int p = g.Player, kin = d.Faction("kin"), t02 = d.Territory("t02"), t03 = d.Territory("t03");
            void Bond(int f, Stance stance, int relation)
            {
                g.State.Stances[g.State.Pair(p, f)] = g.State.Stances[g.State.Pair(f, p)] = stance;
                g.State.Relation[g.State.Pair(p, f)] = g.State.Relation[g.State.Pair(f, p)] = relation;
            }
            for (int f = 0; f < g.FactionCount; f++) if (g.IsRival(f)) Bond(f, Stance.Peace, 0);
            int Chance(int ally = -1) { return g.SettleChance(g.MakeBattle(p, t02, 7, ally, -1)); }
            Assert.AreEqual(100, Chance(), "nobody stands with you");
            Bond(kin, Stance.Peace, d.Rules.FriendlyRelation);
            Assert.AreEqual(250, Chance(), "a friendly nation");
            Bond(kin, Stance.Pact, 0);
            Assert.AreEqual(400, Chance(), "a pact");
            Assert.AreEqual(600, Chance(kin), "a partner riding along");
            var ps = g.State.Factions[p];
            ps.BuyGold = 1;
            Assert.AreEqual(420, Chance(), "a supply helps a little");
            ps.BuyGold = ps.BuyWave = ps.BuyBuilding = 2;
            Assert.AreEqual(500, Chance(), "all of them no more than ten");
            ps.BuyGold = ps.BuyWave = ps.BuyBuilding = 0;
            g.State.Owner[t03] = p;
            g.State.Fort[t03] = 2;
            Assert.AreEqual(500, g.SettleChance(g.MakeBattle(d.Faction("dominion"), t03, 7, -1, -1)), "two fort levels when defending");
            foreach (string id in new[] { "t05", "t21", "t28", "t32" }) Assert.IsFalse(g.CanSettle(d.Territory(id)), id + " must be fought");
        }

        [Test] public void ALostAttackCostsGoldAndHelpsTheNextTry()
        {
            var d = Defs();
            var g = CampaignGame.New(d, 3, "compact", "normal");
            int t = d.Territory("t02"), p = g.Player;
            g.State.Factions[p].Gold = 500; g.State.Factions[p].Food = 500;
            int bonus = g.MakeBattle(p, t, 7, -1, -1).PlayerBonus.StartGold;
            g.State.Pending = g.MakeBattle(p, t, 7, -1, -1); g.State.Phase = CampaignPhase.Battle;
            g.Resolve(new BattleResult { PlayerWon = false });
            Assert.IsTrue(g.State.Events.Exists(e => e.Kind == EventKind.LossPaid && e.Amount == d.Rules.LossGold));
            Assert.AreEqual(1, g.Tries(t));
            Assert.AreEqual(bonus + g.Difficulty.HelpGold, g.MakeBattle(p, t, 7, -1, -1).PlayerBonus.StartGold);
            g.State.Tries[t] = 9;
            Assert.AreEqual(bonus + g.Difficulty.HelpGold * g.Difficulty.HelpTries, g.MakeBattle(p, t, 7, -1, -1).PlayerBonus.StartGold, "help has an end");
        }

        [Test] public void TheCampaignStartsEasyAndClimbsSlowly()
        {
            var d = Defs();
            var g = CampaignGame.New(d, 3, "compact", "normal");
            int p = g.Player, far = d.Territory("t21");
            for (int t = 0; t < g.State.Owner.Length; t++) g.State.Owner[t] = -1;
            int Tier() { return g.MakeBattle(p, far, 7, -1, -1).Tier; }
            int held = 0, last = Tier();
            Assert.AreEqual(1, last);
            Assert.AreEqual(5, g.MakeBattle(p, d.Territory("t32"), 7, -1, -1).Tier, "the last battle is always itself");
            for (int t = 0; t < g.State.Owner.Length; t++)
            {
                if (t == far) continue;
                g.State.Owner[t] = p; held++;
                int now = Tier();
                Assert.That(now - last, Is.InRange(0, 1), "one step at a time");
                if (held < d.Territories.Count / 3) Assert.LessOrEqual(now, 3 - 1, "with " + held + " regions");
                last = now;
            }
            Assert.AreEqual(4, last, "in the end the land's own tier");
        }

        [Test] public void TheLastRegionIsSparedUnlessTheCampaignIsStrict()
        {
            foreach (string dif in new[] { "normal", "hard" })
            {
                var d = Defs();
                var g = CampaignGame.New(d, 3, "compact", dif);
                int p = g.Player, foe = d.Faction("kin"), home = d.Territory("t01");
                for (int t = 0; t < g.State.Owner.Length; t++) if (g.State.Owner[t] == p && t != home) g.State.Owner[t] = -1;
                g.State.Factions[p].Gold = 300;
                g.State.Pending = g.MakeBattle(foe, home, 7, -1, -1); g.State.Phase = CampaignPhase.Battle;
                g.Resolve(new BattleResult { PlayerWon = false });
                if (dif == "normal")
                {
                    Assert.AreEqual(p, g.Owner(home));
                    Assert.IsFalse(g.Over);
                    Assert.IsTrue(g.State.Events.Exists(e => e.Kind == EventKind.Spared));
                }
                else Assert.AreNotEqual(p, g.Owner(home));
            }
        }

        [Test] public void AFullDreadOpensALastMarchOnEveryDifficulty()
        {
            foreach (string dif in new[] { "normal", "hard" })
            {
                var d = Defs();
                var g = CampaignGame.New(d, 3, "compact", dif);
                g.State.ElderEntered = true;
                g.State.Dread = d.Rules.DreadCap;
                Assert.IsTrue(g.LastMarch, dif);
                g.EndTurn();
                Assert.IsFalse(g.Over, dif);
            }
        }

        // The night's playthrough stood still here: one rival held the whole map, the player its last region.
        [Test] public void TheLastMarchSetsOutFromAnywhere()
        {
            var d = Defs();
            var g = CampaignGame.New(d, 3, "compact", "normal");
            int p = g.Player, kin = d.Faction("kin"), spire = g.Spire;
            for (int t = 0; t < g.State.Owner.Length; t++) g.State.Owner[t] = t == spire ? g.Elder : kin;
            g.State.Owner[g.Capital(p)] = p;
            foreach (var id in new[] { "t21", "t24", "t27", "t28", "t29", "t30", "t31" }) g.State.DiscoveredBy[d.Territory(id)] = kin;
            g.State.ElderEntered = true;
            g.State.Factions[g.Elder].Alive = true;
            g.State.Dread = d.Rules.DreadCap - 1;
            Assert.IsFalse(g.Reaches(spire));
            Assert.AreEqual(ActionResult.NotNeighbour, g.Attack(spire));
            g.State.Dread = d.Rules.DreadCap;
            CollectionAssert.Contains(g.Targets(p), spire);
            Assert.IsFalse(g.Targets(kin).Contains(spire), "the road is the player's alone");
            Assert.IsFalse(g.Reaches(d.Territory("t31")), "and leads only to the Spire");
            Assert.AreEqual(ActionResult.Ok, g.Attack(spire));
            Assert.IsTrue(g.State.Pending.Final);
            g.Resolve(new BattleResult { PlayerWon = true });
            Assert.IsTrue(g.PlayerWon);
            Assert.AreEqual(Ending.LastMarch, g.Ending);
        }

        [Test] public void ASwornNationLetsTheBannerThrough()
        {
            var d = Defs();
            var g = CampaignGame.New(d, 3, "compact", "hard");
            int p = g.Player, kin = d.Faction("kin"), t31 = d.Territory("t31");
            g.State.ElderEntered = true;
            for (int f = 0; f < g.FactionCount; f++) if (g.IsRival(f)) g.State.Factions[f].Sworn = true;
            Assert.IsTrue(g.BannerFlying);
            g.State.Owner[t31] = g.Elder;
            Assert.IsFalse(g.Reaches(g.Spire), "the Pact still holds the road");
            g.State.Owner[t31] = kin;
            Assert.IsTrue(g.Reaches(g.Spire));
        }

        [Test] public void TheLastRegionIsNeverHandedOver()
        {
            var d = Defs();
            var g = CampaignGame.New(d, 3, "kin", "normal");
            int p = g.Player, compact = d.Faction("compact");
            for (int t = 0; t < g.State.Owner.Length; t++) if (g.State.Owner[t] == p) g.State.Owner[t] = -1;
            g.State.Owner[d.Territory("t08")] = p; // its capital is gone
            Assert.AreEqual(-1, g.CedeRegion(compact));
            g.State.Owner[d.Territory("t06")] = p;
            Assert.AreNotEqual(-1, g.CedeRegion(compact));
        }

        // As the menu starts them: on a difficulty. (Without one the rules are strict and always ended.)
        [Test] public void EveryNationsCampaignEndsByItself([Values("dominion", "saints", "compact", "kin")] string who,
            [Values("easy", "normal", "hard")] string dif, [Values(false, true)] bool everyOtherTurnIdle)
        {
            for (int seed = 1; seed <= 3; seed++)
            {
                var g = CampaignGame.New(Defs(), seed, who, dif);
                for (int i = 0; i < 120 && !g.Over; i++)
                {
                    // The overnight playthrough acts on every second turn only: a weak player must reach an ending too.
                    if (!everyOtherTurnIdle || g.State.Turn % 2 == 0) { CampaignAutoPlayer.PlayTurn(g); continue; }
                    g.EndTurn();
                    while (!g.Over && g.State.Phase == CampaignPhase.Battle) if (g.State.Pending.Rescue) g.StandAside(); else g.Resolve(g.AutoResolve(g.State.Pending));
                }
                string line = who + " " + dif + (everyOtherTurnIdle ? " half idle" : "") + " seed " + seed + ": " + g.Ending + " on turn " + g.State.Turn;
                TestContext.Out.WriteLine(line);
                Assert.IsTrue(g.Over, line);
                Assert.LessOrEqual(g.State.Turn, 121, line);
                Assert.AreNotEqual(Ending.None, g.Ending, line);
            }
        }

        // ---- every battle to its end: CAMPAIGN_SPLIT=1 and --filter "FullyQualifiedName~ABattle" --parts 8 in the cloud ----

        // By number, not from the file: test cases are listed before the working folder is set.
        static IEnumerable<string> Territories() { for (int i = 1; i <= 32; i++) yield return "t" + i.ToString("00"); }

        // With CAMPAIGN_SPLIT=1 in the cloud (Tools/cloud-rules.sh) each machine plays its own share of the battles.
        static void MyShare(string id)
        {
            if (System.Environment.GetEnvironmentVariable("CAMPAIGN_SPLIT") != "1") return;
            int part = int.Parse(System.Environment.GetEnvironmentVariable("PART")), parts = int.Parse(System.Environment.GetEnvironmentVariable("PARTS"));
            if (int.Parse(id.Substring(1)) % parts != part) Assert.Ignore("another machine's");
        }

        // The player's attack on this territory: with a bot in the player's chair, or with nobody there.
        static BattleResult Fight(string id, string difficulty, int seed, bool played, out string line)
        {
            var d = Defs();
            var g = CampaignGame.New(d, 3, "compact", difficulty);
            int t = d.Territory(id), p = g.Player;
            if (g.State.Owner[t] == p) g.State.Owner[t] = d.Faction("kin");
            var b = g.MakeBattle(p, t, seed, -1, -1);
            var s = b.ToSession(TestWorld.LoadDefs());
            s.BotPlaysHuman = played;
            Run(s, 60000);
            var st = s.Match.State;
            line = id + " " + difficulty + (played ? " played " : " idle ") + seed + " " + b.Layout + " " + b.Mission.Goal + " " + st.Winner + " tick " + st.Tick + " " + st.Mission.End
                + " progress " + BattleMissions.Progress(st, s.Match.Defs, 0) + ":" + BattleMissions.Progress(st, s.Match.Defs, 1) + " of " + b.Mission.Count;
            TestContext.Out.WriteLine(line);
            string report = System.Environment.GetEnvironmentVariable("CAMPAIGN_REPORT");
            if (!string.IsNullOrEmpty(report)) lock (typeof(CampaignBattleTests)) File.AppendAllText(report, line + "\n");
            return BattleResult.From(st.Winner, 0, true);
        }

        [TestCaseSource(nameof(Territories)), Explicit("long: half an hour on eight machines"), Parallelizable(ParallelScope.Children)]
        public void ABattleCanBeWonAndLost(string id)
        {
            MyShare(id);
            if (id == "t32") Assert.Ignore("the final battle has five towns: FinalBattleBatch");
            bool won = false;
            string line = "";
            for (int seed = 1; seed <= 3 && !won; seed++) won = Fight(id, "easy", 1000 * seed, true, out line).PlayerWon;
            Assert.IsTrue(won, "won on Easy: " + line);
            bool lost = false;
            for (int seed = 1; seed <= 3 && !lost; seed++) lost = !Fight(id, "hard", 1000 * seed, false, out line).PlayerWon;
            Assert.IsTrue(lost, "lost by a player who does nothing: " + line);
        }

        [TestCaseSource(nameof(Territories)), Explicit("long, as above"), Parallelizable(ParallelScope.Children)]
        public void ABattlePlaysToItsEnd(string id)
        {
            MyShare(id);
            foreach (bool attack in new[] { true, false })
            {
                var d = Defs();
                var g = CampaignGame.New(d, 3, "compact", "normal");
                int t = d.Territory(id), p = g.Player;
                BattleSetup b;
                if (attack)
                {
                    if (g.State.Owner[t] == p) g.State.Owner[t] = d.Faction("kin");
                    b = g.MakeBattle(p, t, 1000 + t, -1, -1);
                }
                else
                {
                    g.State.Owner[t] = p;
                    b = g.MakeBattle(d.Faction(t >= d.Territory("t28") ? "elder" : "kin"), t, 2000 + t, -1, -1);
                }
                var s = b.ToSession(TestWorld.LoadDefs());
                s.BotPlaysHuman = true;
                Run(s, 60000);
                var st = s.Match.State;
                string line = id + (attack ? " attack " : " defend ") + b.Layout + " " + b.Mission.Goal + " " + st.Winner + " tick " + st.Tick + " " + st.Mission.End
                    + " progress " + BattleMissions.Progress(st, s.Match.Defs, 0) + ":" + BattleMissions.Progress(st, s.Match.Defs, 1) + " of " + b.Mission.Count;
                TestContext.Out.WriteLine(line);
                string report = System.Environment.GetEnvironmentVariable("CAMPAIGN_REPORT");
                if (!string.IsNullOrEmpty(report)) lock (typeof(CampaignBattleTests)) File.AppendAllText(report, line + "\n");
                Assert.AreNotEqual(Winner.None, st.Winner, line);
                Assert.IsNotNull(BattleResult.From(st.Winner, 0, b.PlayerAttacks));
            }
        }
    }
}
