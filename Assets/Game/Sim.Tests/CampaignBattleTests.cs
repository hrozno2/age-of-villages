using System.Collections.Generic;
using System.IO;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // The campaign's own battles: each has its goal, limit and twist; the difficulty; what a lost battle costs.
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
            var words = JsonNode.Parse(File.ReadAllText("Assets/Game/Data/Resources/campaign-text.json"))["battles"];
            string[] numbers = { "", "", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve" };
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
                if (def.Goal == MissionGoal.Relics) Assert.LessOrEqual(def.Count, m.State.HouseRules.Relics.Count, id + " asks for more relics than the map has");
                Assert.Greater(m.State.Map.Lanes.Length, 0, id + " has no trails: nobody could lead a hero or a squad there");
                if (def.Goal == MissionGoal.Beast) Assert.Greater(m.State.Lane.Camps.Length, 0, id + " has camps");
                Assert.LessOrEqual(def.Limit, 15000, id + " runs past half an hour on easy, which gives a fifth more time");
                Assert.IsNotNull(words[id], id + " has words");
                if (def.Goal == MissionGoal.Stock || def.Count > 1)
                    StringAssert.Contains(def.Goal == MissionGoal.Stock ? def.Count + " " + def.Stock.ToString().ToLowerInvariant() : numbers[def.Count], words[id].StringOr("goal", ""), id + " says what it asks for");
            }
            foreach (var dif in d.Difficulties)
                foreach (var level in dif.Levels) Assert.IsTrue(defs.qa.levels.Exists(l => l.id == level), dif.Id + " level " + level);
        }

        // ---- the goals -----------------------------------------------------------------------------------------

        [Test] public void AMissionIsTheSameAfterWritingAndReading()
        {
            string line = "goal:stock;side:1;count:1200;limit:16000;race:1;stock:gold;towers1:60;troops:1,2400,1200,sparker,1,80,-1";
            Assert.AreEqual(line, BattleMission.Parse(line).ToString());
            Assert.IsNull(BattleMission.Parse(null));
            Assert.Throws<System.FormatException>(() => BattleMission.Parse("goal:dance"));
            Assert.Throws<System.FormatException>(() => BattleMission.Parse("goal:hold;side:0"));
            Assert.AreEqual(MissionGoal.Hall, BattleMission.Parse("goal:rounds;side:0;count:2;limit:16000;race:1").Goal, "a battle saved with the old game's goal still opens");
        }

        [Test] public void EnoughTowersWinAndTooLittleTimeLoses()
        {
            var s = Session("goal:towers;side:0;count:2;limit:300");
            Fell(s.Match, 1, 2);
            Assert.AreEqual(Winner.Player0, Run(s, 5));
            Assert.AreEqual(MissionEnd.GoalMet, s.Match.State.Mission.End);
            s = Session("goal:towers;side:0;count:2;limit:300");
            Fell(s.Match, 1, 1);
            Assert.AreEqual(Winner.Player1, Run(s, 310));
            Assert.AreEqual(MissionEnd.TimeUp, s.Match.State.Mission.End);
            Assert.AreEqual(300, s.Match.State.Tick);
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

        [Test] public void EnoughRelicsAtHomeWin()
        {
            var s = Session("goal:relics;side:0;count:2;limit:9000;race:1");
            Assert.AreEqual(Winner.None, Run(s, 5));
            var st = s.Match.State;
            for (int i = 0; i < 2; i++) { st.HouseRules.Relics[i].Home = st.Buildings.Find(b => b.Owner == 0).Id; st.HouseRules.Relics[i].Owner = 0; }
            Assert.AreEqual(Winner.Player0, Run(s, 5));
            Assert.AreEqual(MissionEnd.GoalMet, st.Mission.End);
        }

        // Both sides want the relics, and only a Monastery takes them: the computer's comes before the rest of its building order.
        [Test] public void InABattleForRelicsTheComputerBuildsItsMonasteryFirst()
        {
            var s = Session("goal:relics;side:0;count:2;limit:9000;race:1");
            var st = s.Match.State;
            st.Tech.Players[1].HallTier = 2; // the level a Monastery needs
            st.Players[1].Wood = st.Players[1].Gold = 2000 * 1000;
            Run(s, 300);
            Assert.IsTrue(st.Buildings.Exists(b => b.Owner == 1 && s.Match.Defs.buildings[b.Def].id == "monastery"));
        }

        // The duel and the landing are fought on open ground: a charge sets off from the hall there, a train stops on the straight way to the enemy's.
        [Test] public void AMapWithoutTrailsTakesACharge([Values(MapLayout.OneLane, MapLayout.ThreeLanes)] MapLayout layout, [Values(0, 1)] int player)
        {
            var m = Session(null, layout).Match;
            var st = m.State.HouseRules;
            var home = Geo.TileCenter(m.State.Map.TownHalls[player]);
            st.BoardPick[player] = 1; // Fast Riders
            st.BoardTown[player] = 0; // Stampede: riders every two minutes
            for (int i = 0; i < 1205; i++) m.Tick();
            var charge = st.Events.FindLast(e => e.Kind == HouseRuleEventKind.Stampede);
            Assert.AreEqual(8, charge.Gold, "the whole pack rides");
            Assert.Less(Geo.DistSq(charge.At, home), 64L * Geo.Tile * Geo.Tile, "from its own hall");
            var stop = StreamPlaces.Stop(m.State, m.Defs, player, 0);
            Assert.Less(Geo.DistSq(stop, Geo.TileCenter(m.State.Map.TownHalls[1 - player])), Geo.DistSq(stop, home), "a train goes most of the way");
        }

        // A battle saved with a goal the old game had: the same ground and supplies, today's goal.
        [Test] public void AnOldCampaignSaveGetsTodaysGoalForItsWaitingBattle()
        {
            var d = Defs();
            var g = CampaignGame.New(d, 3, "compact", "normal");
            g.State.Pending = g.MakeBattle(d.Faction("kin"), d.Territory("t03"), 7, -1, -1); g.State.Phase = CampaignPhase.Battle;
            string now = g.Save(), was = now.Replace("||||", "|payroll_train|gold_rush||") + "battleMission=goal:rounds;side:0;count:2;limit:16000;race:1\n";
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
            int t08 = d.Territory("t08"), t32 = d.Territory("t32");
            BattleSetup Make(string dif, int t) { var g = CampaignGame.New(d, 3, "compact", dif); return g.MakeBattle(g.Player, t, 7, -1, -1); }
            Assert.AreEqual("newplayer", Make("easy", t08).BotLevel);
            Assert.AreEqual("easy", Make("easy", t32).BotLevel);
            Assert.AreEqual("hard", Make("hard", t32).BotLevel);
            Assert.Greater(Make("easy", t08).Mission.Limit, Make("normal", t08).Mission.Limit);
            Assert.Less(Make("hard", t08).Mission.Limit, Make("normal", t08).Mission.Limit);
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

        [Test] public void AFullDreadOpensALastMarchUnlessStrict()
        {
            foreach (string dif in new[] { "normal", "hard" })
            {
                var d = Defs();
                var g = CampaignGame.New(d, 3, "compact", dif);
                g.State.ElderEntered = true;
                g.State.Dread = d.Rules.DreadCap;
                Assert.AreEqual(dif == "normal", g.LastMarch, dif);
                g.EndTurn();
                Assert.AreEqual(dif == "hard", g.Over, dif);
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
                    while (!g.Over && g.State.Phase == CampaignPhase.Battle) g.Resolve(g.AutoResolve(g.State.Pending));
                }
                string line = who + " " + dif + (everyOtherTurnIdle ? " half idle" : "") + " seed " + seed + ": " + g.Ending + " on turn " + g.State.Turn;
                TestContext.Out.WriteLine(line);
                Assert.IsTrue(g.Over, line);
                Assert.LessOrEqual(g.State.Turn, 121, line);
                Assert.AreNotEqual(Ending.None, g.Ending, line);
            }
        }

        // ---- every battle, and the whole campaign as a chain (to their real ends, in the cloud: CampaignBatch) ----

        // By number, not from the file: test cases are listed before the working folder is set.
        static IEnumerable<string> Territories() { for (int i = 1; i <= 32; i++) yield return "t" + i.ToString("00"); }

        // The player's side reaches its goal, whatever it is.
        static void Meet(Match m)
        {
            var st = m.State;
            var goal = st.Mission.Spec;
            switch (goal.Goal)
            {
                case MissionGoal.Hall: st.Buildings.Find(b => b.Owner == 1 && m.Defs.buildings[b.Def].id == Placement.TownHallId).Hp = 0; break;
                case MissionGoal.Towers: Fell(m, 1, goal.Count); break;
                case MissionGoal.Hold: goal.Limit = st.Tick + 1; break;
                case MissionGoal.Stock: st.Gather.Delivered[(int)goal.Stock - 1] = goal.Count * 1000; break;
                case MissionGoal.Heroes: st.Mission.HeroesFelled[0] = goal.Count; break;
                case MissionGoal.Points: st.Mission.PointTicks[0] = goal.Count; break;
                case MissionGoal.Beast: st.Lane.BossKills[0] = goal.Count; break;
                case MissionGoal.Relics:
                    foreach (var r in st.HouseRules.Relics.GetRange(0, goal.Count)) { r.Home = st.Buildings.Find(b => b.Owner == 0).Id; r.Owner = 0; }
                    break;
            }
        }

        [TestCaseSource(nameof(Territories)), Parallelizable(ParallelScope.Children)]
        public void EveryBattleRunsFiveMinutesAndCanBeDecided(string id)
        {
            var s = CampaignBatch.Session(CampaignBatch.Reached(id, "normal", 1));
            s.BotPlaysHuman = true;
            Assert.AreEqual(Winner.None, Run(s, 3000), "nobody has won yet");
            Meet(s.Match);
            Assert.AreEqual(Winner.Player0, Run(s, 2));
        }

        static CampaignGame Reloaded(CampaignGame g)
        {
            var back = CampaignGame.Load(Defs(), g.Save());
            Assert.AreEqual(g.Save(), back.Save());
            return back;
        }

        // Fought as the game starts it: both towns have what the briefing says they bring (else a fault), and the player reaches the goal.
        static BattleResult FoughtAndWon(BattleSetup b, List<string> faults)
        {
            var s = CampaignBatch.Session(b);
            var st = s.Match.State;
            var d = s.Match.Defs;
            for (int p = 0; p < (b.Final ? 1 : 2); p++) // the last city has a town of its own on top
            {
                var brings = p == 0 ? b.PlayerBonus : b.EnemyBonus;
                string who = b.TerritoryId + (p == 0 ? ", the player's " : ", the enemy's ");
                int gold = st.Players[p].Gold / 1000 - d.rules.startGold, stand = st.Buildings.FindAll(x => x.Owner == p && d.buildings[x.Def].laneTier == 0 && d.buildings[x.Def].id != Placement.TownHallId).Count;
                if (gold != brings.StartGold) faults.Add(who + "gold: " + gold + " of " + brings.StartGold);
                if (CampaignMatchHook.WavePercent(st, p) != brings.WavePercent) faults.Add(who + "first soldiers: " + CampaignMatchHook.WavePercent(st, p) + " of " + brings.WavePercent + "%");
                if (stand != brings.FreeBuildings.Count) faults.Add(who + "buildings: " + stand + " of " + string.Join(",", brings.FreeBuildings));
            }
            Run(s, 10);
            Meet(s.Match);
            Assert.AreEqual(Winner.Player0, Run(s, 2), b.TerritoryId);
            return BattleResult.From(st.Winner, 0, b.PlayerAttacks);
        }

        // The most a campaign can give: all the land, every find, every step bought, each leader on the player's side the way that brings more buildings.
        [Test] public void AllThePlayerGathersStandsWhenTheBattleStarts([Values("dominion", "saints", "compact", "kin")] string who, [Values("t06", "t32")] string where)
        {
            var g = CampaignGame.New(Defs(), 1, who, "easy");
            var st = g.State;
            st.ElderEntered = true;
            st.Factions[g.Player].BuyBuilding = g.Rules.BuyMaxSteps;
            for (int t = 0; t < st.Owner.Length; t++)
            {
                st.Owner[t] = st.DiscoveredBy[t] = g.Player;
                if (g.Defs.TreasureAt(t) != null) st.Treasure[t] = g.Player;
            }
            for (int f = 0; f < g.FactionCount; f++)
                if (g.IsRival(f) && g.Defs.Factions[f].Sworn.FreeBuildings.Length > 0) { st.Owner[g.Capital(f)] = f; st.Factions[f].Sworn = true; }
            int at = g.Defs.Territory(where);
            st.Owner[at] = g.Elder;
            var faults = new List<string>();
            FoughtAndWon(g.MakeBattle(g.Player, at, 5, -1, -1), faults);
            CollectionAssert.IsEmpty(faults);
        }

        // From the first battle to the ending on easy, every battle fought from the save and the campaign loaded again each turn.
        [Test] public void TheCampaignGoesFromItsFirstBattleToItsEnding([Values("dominion", "saints", "compact", "kin")] string who)
        {
            var g = CampaignGame.New(Defs(), 1, who, "easy");
            List<string> fought = new List<string>(), faults = new List<string>();
            while (!g.Over && g.State.Turn < 100)
            {
                CampaignAutoPlayer.PlayTurn(g, b => { fought.Add(b.TerritoryId); return FoughtAndWon(Reloaded(g).State.Pending, faults); });
                g = Reloaded(g);
            }
            TestContext.Out.WriteLine(who + ": " + g.Ending + " on turn " + g.State.Turn + " after " + string.Join(" ", fought));
            CollectionAssert.IsEmpty(faults, "a battle that starts otherwise than its briefing");
            Assert.IsTrue(g.PlayerWon);
            Assert.AreEqual("t32", fought[fought.Count - 1]);
            Assert.Greater(g.Treasures(g.Player), 3, "relics found on the way");
        }
    }
}
