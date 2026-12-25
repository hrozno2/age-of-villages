using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The end page's counts and picks (MatchStats, MatchRecap): they agree with the match, survive a save and tell only what is so.</summary>
    public class MatchRecapTests
    {
        static MatchSession Bots(int seed, params string[] races) { return new MatchSession(MapLayout.Badlands, seed, 5, 0, TestWorld.LoadDefs(), races: races.Length == 0 ? null : races, houseRules: "stream") { BotPlaysHuman = true }; }

        // A core match in which nobody builds or orders anything.
        static Match Quiet() { return new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5, HouseRules = "stream" }, TestWorld.LoadDefs()); }

        static int Count(MatchState s, MomentKind kind, int side) { return s.Stats.Moments.Count(m => m.Kind == kind && m.Side == side); }

        static List<TipKind> Tips(Match m) { return MatchRecap.Tips(m.State, m.Defs, 0).ConvertAll(t => t.Kind); }

        // Glacian soldiers go under the ice the moment they leave their building.
        [TestCase]
        [TestCase("ancient_elf", "glacian")]
        public void TheCountsAgreeWithTheMatch(params string[] races)
        {
            var m = Bots(3, races);
            var s = m.Match.State; var d = m.Match.Defs;
            var seen = new HashSet<int>();
            var sent = new int[2];
            long[] heroesLost = new long[2], buildingsLost = new long[2];
            var health = new Dictionary<int, int>();
            while (s.Winner == Winner.None && s.Tick < 25000)
            {
                health.Clear();
                foreach (var u in s.Units) if (u.IsHero) health[u.Id] = u.Hp;
                foreach (var b in s.Buildings) health[b.Id] = b.Hp;
                var standing = s.Buildings.ToList();
                var heroes = s.Units.Where(u => u.IsHero).ToList();
                m.Step();
                foreach (var u in s.Units.Concat(s.HouseRules.Deep.Sides.SelectMany(x => x.Under))) if (!u.IsHero && u.Owner >= 0 && u.Owner < 2 && seen.Add(u.Id)) sent[u.Owner]++;
                foreach (var u in heroes) heroesLost[u.Owner] += Math.Max(0, health[u.Id] - Math.Max(0, u.Hp));
                foreach (var b in standing) buildingsLost[b.Owner] += Math.Max(0, health[b.Id] - Math.Max(0, b.Hp));
            }
            Assert.AreNotEqual(Winner.None, s.Winner);
            Assert.IsTrue(MatchRecap.Whole(s));
            for (int p = 0; p < 2; p++)
            {
                var st = MatchStats.Of(s, p);
                var own = s.Heroes.Where(h => h.Owner == p).ToList();
                long toHeroes = own.Sum(h => (long)s.Stats.ToHeroes[h.Index]), toBuildings = own.Sum(h => (long)s.Stats.ToBuildings[h.Index]);
                Console.WriteLine("side " + p + (Sides.Won(s, p) ? " won" : " lost") + " at " + s.Tick / 600 + ":" + s.Tick / 10 % 60 + ", sent " + st.SoldiersSent + ", lost " + MatchRecap.SoldiersLost(s, p) + ", towers taken " + MatchRecap.TowersTaken(s, d, p)
                    + ", heroes fallen " + Count(s, MomentKind.HeroFell, p) + ", gold " + st.GoldEarned / 1000 + ", idle gold " + st.IdleGoldTicks / 10 + " s, full stores " + st.FullStoreTicks / 10
                    + " s, to heroes " + toHeroes + " of " + heroesLost[1 - p] + ", to buildings " + toBuildings + " of " + buildingsLost[1 - p] + ", tips " + Say(MatchRecap.Tips(s, d, p)) + ", what won it " + Say(MatchRecap.WhatWonIt(s, d, p)));
                Assert.AreEqual(sent[p], st.SoldiersSent, "soldiers");
                Assert.That(MatchRecap.SoldiersLost(s, p), Is.InRange(1, sent[p]));
                Assert.AreEqual(MatchRecap.TowersTaken(s, d, 1 - p), Count(s, MomentKind.TowerFell, p), "towers");
                Assert.AreEqual(TownTech.HallTier(s, p) - 1, Count(s, MomentKind.HallGrown, p), "Town Hall levels");
                Assert.AreEqual(own.Sum(h => KillCredit.Deaths(s, h)), Count(s, MomentKind.HeroFell, p), "heroes fallen");
                Assert.Greater(st.GoldEarned, Math.Max(0, s.Players[p].Gold - d.rules.startGold * 1000));
                // Two heroes that finish the same target in one tick both count what it had left.
                Assert.That(toHeroes, Is.InRange(1, heroesLost[1 - p] * 11 / 10), "damage to heroes");
                Assert.That(toBuildings, Is.InRange(1, buildingsLost[1 - p] * 11 / 10), "damage to buildings");
            }
            foreach (var t in MatchRecap.TurningPoints(s, d, 0)) Console.WriteLine(t.At.Tick / 600 + ":" + t.At.Tick / 10 % 60 + " " + (t.Fight ? "fight " + t.Ours + " to " + t.Theirs : t.At.Kind + " side " + t.At.Side + " trail " + t.At.Lane + " what " + t.At.What + (t.At.Alone ? " alone" : "")) + (t.Good ? " good" : ""));
        }

        static string Say(List<Tip> tips) { return string.Join(" ", tips.Select(t => t.Kind + ":" + t.Mine + "/" + t.Theirs)); }

        [Test]
        public void OneHitCountsWhatItTakes()
        {
            var m = Quiet();
            var s = m.State;
            var h = s.Heroes.First(x => x.Owner == 0);
            var foe = s.Heroes.First(x => x.Owner == 1);
            Unit mine = HeroSystem.HeroUnit(s, h), theirs = HeroSystem.HeroUnit(s, foe);
            s.Units.RemoveAll(u => u != mine && u != theirs);
            foreach (var o in s.Heroes) if (o != h && o != foe) { o.UnitId = 0; o.Mode = HeroMode.Dead; o.RespawnTicks = 1000000; }
            var halls = s.Map.TownHalls;
            mine.Pos = theirs.Pos = Geo.TileCenter(new TilePos((halls[0].X + halls[1].X) / 2, (halls[0].Y + halls[1].Y) / 2));
            foreach (var u in new[] { mine, theirs }) { u.MaxHp = u.Hp = 100000; u.StunTicks = u == theirs ? 1000 : 0; }
            for (int i = 0; i < 100 && theirs.Hp == 100000; i++) m.Tick();
            Assert.Less(theirs.Hp, 100000, "it was hit");
            Assert.AreEqual(100000 - theirs.Hp, s.Stats.ToHeroes[h.Index], "off the enemy hero");
            Assert.AreEqual(0, s.Stats.ToHeroes[foe.Index]);

            // The same for a building: a tower the one before it still shields. A hero strikes it where a soldier of its own stands.
            var tower = s.Buildings.First(b => b.Owner == 1 && m.Defs.buildings[b.Def].laneTier == 2);
            int full = tower.Hp;
            mine.Pos = Geo.TileCenter(new TilePos(tower.Origin.X - 1, tower.Origin.Y + m.Defs.buildings[tower.Def].height / 2));
            Put(m, 0, tower.Lane).Pos = mine.Pos;
            Assert.AreEqual(0, s.Stats.ToBuildings[h.Index]);
            for (int k = 0; k < 100 && tower.Hp == full; k++) m.Tick();
            Assert.Less(tower.Hp, full, "it was hit");
            Assert.AreEqual(full - tower.Hp, s.Stats.ToBuildings[h.Index], "off the tower");
        }

        [Test]
        public void ATowerThatFallsAloneIsRemembered()
        {
            var m = Quiet();
            var s = m.State;
            Put(m, 1, 2);
            Put(m, 0, 1);
            foreach (var b in s.Buildings) if (b.Owner == 0 && b.Lane > 0 && m.Defs.buildings[b.Def].laneTier == 1) b.Hp = 0;
            TestWorld.Run(m, 1);
            var fell = s.Stats.Moments.FindAll(x => x.Kind == MomentKind.TowerFell);
            Assert.AreEqual("1 False, 2 True", string.Join(", ", fell.OrderBy(x => x.Lane).Select(x => x.Lane + " " + x.Alone)), "a soldier of ours stood on the Middle trail only");
        }

        [Test]
        public void IdleGoldIsTimed()
        {
            var m = Quiet();
            var s = m.State;
            s.Players[0].Gold = 2000000;
            Put(m, 0, 2);
            TestWorld.Run(m, 200);
            var st = MatchStats.Of(s, 0);
            Assert.AreEqual(200, st.IdleGoldTicks);
            Assert.AreEqual(0, MatchStats.Of(s, 1).IdleGoldTicks);
            Assert.Less(st.GoldEarned, 1000000, "what the town began with is not earned");
            Assert.AreEqual(1, st.SoldiersSent);
        }

        [Test]
        public void ALoserHearsThatTheArmyWasAway()
        {
            var m = Quiet();
            var s = m.State;
            s.HouseRules.BoardPick[0] = 0;
            for (int i = 0; i < 9; i++) Put(m, 0, 1);
            var army = Enumerable.Range(0, 9).Select(_ => Put(m, 0, 1)).ToList();
            void March() { foreach (var u in army) u.Pos = Geo.TileCenter(s.Map.TownHalls[1]); }
            March();
            var hall = s.Buildings.Find(b => b.Owner == 0 && m.Defs.buildings[b.Def].id == Placement.TownHallId);
            hall.Hp = 0;
            s.Winner = Winner.Player1;
            CollectionAssert.DoesNotContain(Tips(m), TipKind.ArmyAway, "nine are no army");
            army.Add(Put(m, 0, 1)); March();
            Assert.AreEqual("ArmyAway:10/19", Say(MatchRecap.Tips(s, m.Defs, 0).Take(1).ToList()));
            CollectionAssert.DoesNotContain(MatchRecap.Tips(s, m.Defs, 1).ConvertAll(t => t.Kind), TipKind.ArmyAway, "the winner's hall stands");
            Put(m, 0, 1);
            CollectionAssert.DoesNotContain(Tips(m), TipKind.ArmyAway, "half of them were at home");
            army.Add(Put(m, 0, 1)); March();
            CollectionAssert.Contains(Tips(m), TipKind.ArmyAway);
            hall.Hp = 1;
            CollectionAssert.DoesNotContain(Tips(m), TipKind.ArmyAway, "the hall did not fall");
        }

        [Test]
        public void ALoserHearsThatTheTowersFell()
        {
            var m = Quiet();
            m.State.HouseRules.BoardPick[0] = 0;
            m.State.Buildings.RemoveAll(b => b.Owner == 0 && m.Defs.buildings[b.Def].laneTier == 1);
            CollectionAssert.AreEqual(new[] { TipKind.TowersFell }, Tips(m));
            m.State.Winner = Winner.Player0;
            CollectionAssert.AreEqual(new[] { TipKind.WellPlayed }, Tips(m), "no lesson for who won all the same");
        }

        // A soldier of this side at home, on this trail, that stands still.
        static Unit Put(Match m, int owner, int lane)
        {
            var u = TestWorld.SpawnUnit(m, owner, m.Defs.units[0].id, m.State.Map.TownHalls[owner]);
            u.Lane = lane; u.StunTicks = 100000; u.Hp = u.MaxHp = 1000000;
            return u;
        }

        [Test]
        public void ASaveKeepsTheCountsAndAnOlderOneIsKnownAsSuch()
        {
            var live = Bots(3);
            for (int i = 0; i < 9000; i++) live.Step();
            string text = SaveFile.From(live).Write();
            var loaded = Load(text);
            for (int i = 0; i < 300; i++) { live.Step(); loaded.Step(); }
            Assert.Greater(live.Match.State.Stats.Moments.Count, 0);
            Assert.AreEqual(Counts(live.Match.State), Counts(loaded.Match.State));
            Assert.IsTrue(MatchRecap.Whole(loaded.Match.State));

            var keys = new[] { "Watched", "ToHeroes", "ToBuildings", "Moments", "NextSoldier", "SoldiersSent", "GoldEarned", "GoldBefore", "IdleGoldTicks" };
            var lines = new List<string>();
            bool list = false;
            foreach (var line in text.Split('\n'))
            {
                string key = line.Trim().Split('=', ' ')[0];
                if (list) { list = line.Trim() != "]"; continue; }
                if (!keys.Contains(key)) { lines.Add(line); continue; }
                list = line.Contains(" [");
            }
            Assert.Less(lines.Count, text.Split('\n').Length - 10);
            var old = Load(SaveFile.Reseal(string.Join("\n", lines)));
            var s = old.Match.State;
            Assert.AreEqual(9000, s.Tick);
            Assert.IsFalse(MatchRecap.Whole(s));
            Assert.IsEmpty(MatchRecap.TurningPoints(s, old.Match.Defs, 0));
            for (int i = 0; i < 300; i++) old.Step();
            Assert.IsFalse(MatchRecap.Whole(s), "still only part of it");
            Assert.AreEqual(live.Match.Checksum(), old.Match.Checksum(), "and it plays on the same");
            Assert.Less(MatchStats.Of(s, 0).GoldEarned, MatchStats.Of(live.Match.State, 0).GoldEarned);
            Assert.That(MatchRecap.Tips(s, old.Match.Defs, 0).Count, Is.InRange(1, MatchRecap.MostTips));
        }

        static MatchSession Load(string text)
        {
            var loaded = SaveFile.Load(SaveFile.Parse(text), TestWorld.LoadDefs(), null, out var error, null);
            Assert.IsNull(error, error);
            return loaded;
        }

        static string Counts(MatchState s)
        {
            var st = s.Stats;
            return st.Watched + " " + st.NextSoldier + " " + string.Join(",", st.ToHeroes) + " " + string.Join(",", st.ToBuildings)
                + " " + string.Join(",", st.Moments.Select(m => m.Tick + ":" + m.Kind + m.Side + "/" + m.Lane + "/" + m.What + m.Alone))
                + " " + string.Join(",", st.Sides.Select(x => x.SoldiersSent + "/" + x.GoldEarned + "/" + x.IdleGoldTicks + "/" + x.FullStoreTicks));
        }

        [Test]
        public void TheLineOfTimeHoldsTheSixThatMatterInOrder()
        {
            var m = Quiet();
            var s = m.State;
            void Add(int minute, MomentKind kind, int side, int what, int lane = 0) { s.Stats.Moments.Add(new Moment { Tick = minute * 600, Kind = kind, Side = side, What = what, Lane = lane }); }
            Assert.IsEmpty(MatchRecap.TurningPoints(s, m.Defs, 0), "nothing happened");
            Add(2, MomentKind.HeroFell, 0, 0);
            Add(5, MomentKind.HallGrown, 1, 2);
            Add(6, MomentKind.TowerFell, 0, 1);
            Add(7, MomentKind.HallGrown, 0, 2);
            Add(8, MomentKind.TowerFell, 0, 1, 2);
            Add(9, MomentKind.TowerFell, 1, 1, 1);
            Add(10, MomentKind.TowerFell, 0, 2, 2);
            for (int i = 0; i < 3; i++) Add(12, MomentKind.HeroFell, 0, 0);
            Add(12, MomentKind.HeroFell, 1, 0);
            Add(14, MomentKind.HallGrown, 1, 3);
            Add(15, MomentKind.TowerFell, 1, 2, 1);
            string Line(int me) { return string.Join(", ", MatchRecap.TurningPoints(s, m.Defs, me).Select(t => t.At.Tick / 600 + " " + (t.Fight ? "fight " + t.Ours + "-" + t.Theirs : t.At.Kind + " " + t.At.Side) + (t.Good ? " good" : ""))); }
            s.Winner = Winner.Player1;
            Assert.AreEqual("5 HallGrown 1, 6 TowerFell 0, 7 HallGrown 0 good, 9 TowerFell 1 good, 10 TowerFell 0, 12 fight 3-1", Line(0), "the loser's last inner tower opened its town");
            Assert.AreEqual("5 HallGrown 1 good, 6 TowerFell 0 good, 7 HallGrown 0, 9 TowerFell 1, 10 TowerFell 0 good, 12 fight 1-3 good", Line(1), "the other side sees it the other way round");
            s.Winner = Winner.Player0;
            Assert.AreEqual("5 HallGrown 1, 6 TowerFell 0, 7 HallGrown 0 good, 9 TowerFell 1 good, 12 fight 3-1, 15 TowerFell 1 good", Line(0));
        }

        [Test]
        public void TheWinnerHearsWhatWonIt()
        {
            var m = Quiet();
            var s = m.State; var d = m.Defs;
            TestWorld.Run(m, 10);
            MatchStats.Of(s, 0).SoldiersSent = 200; MatchStats.Of(s, 1).SoldiersSent = 100;
            MatchStats.Of(s, 0).GoldEarned = 1300000; MatchStats.Of(s, 1).GoldEarned = 1000000;
            Assert.IsEmpty(MatchRecap.WhatWonIt(s, d, 0), "nobody has won yet");
            s.Winner = Winner.Player0;
            Assert.AreEqual("MoreSoldiers:200/100 MoreGold:1300/1000", Say(MatchRecap.WhatWonIt(s, d, 0)), "the furthest ahead first");
            Assert.AreEqual(1, MatchRecap.Tips(s, d, 0).Count, "and one thing for next time");
            Assert.IsEmpty(MatchRecap.WhatWonIt(s, d, 1));
            MatchStats.Of(s, 1).GoldEarned = 1100000;
            Assert.AreEqual("MoreSoldiers:200/100", Say(MatchRecap.WhatWonIt(s, d, 0)), "a little more is not worth telling");

            foreach (int side in new[] { 0, 0, 1, 0, 0, 1 }) s.Stats.Moments.Add(new Moment { Tick = 600 * (s.Stats.Moments.Count + 1), Kind = MomentKind.TowerFell, Side = side, What = 1 });
            Assert.AreEqual("CameBack:3000/3 MoreSoldiers:200/100", Say(MatchRecap.WhatWonIt(s, d, 0)), "three towers behind after the fifth");
            s.Stats.Watched--;
            Assert.IsEmpty(MatchRecap.WhatWonIt(s, d, 0), "counts of half a match prove nothing");
        }

        [Test]
        public void TheTipsAreAtMostTwoAndTrue()
        {
            var m = Quiet();
            var s = m.State; var d = m.Defs;
            CollectionAssert.AreEqual(new[] { TipKind.PlayStyle }, Tips(m), "nothing picked, nothing else to say");
            s.HouseRules.BoardPick[0] = 0;
            CollectionAssert.AreEqual(new[] { TipKind.WellPlayed }, Tips(m));

            TestWorld.Run(m, 10);
            MatchStats.Of(s, 0).SoldiersSent = 80; MatchStats.Of(s, 1).SoldiersSent = 100;
            CollectionAssert.AreEqual(new[] { TipKind.WellPlayed }, Tips(m), "a few more are no lesson");
            MatchStats.Of(s, 0).SoldiersSent = 70;
            CollectionAssert.AreEqual(new[] { TipKind.FewSoldiers }, Tips(m));
            s.Stats.Watched--;
            CollectionAssert.AreEqual(new[] { TipKind.WellPlayed }, Tips(m), "counts of half a match prove nothing");
            s.Stats.Watched++;

            MatchStats.Of(s, 0).IdleGoldTicks = 2;
            CollectionAssert.AreEqual(new[] { TipKind.FewSoldiers }, Tips(m), "a fifth of the match is not long");
            MatchStats.Of(s, 0).IdleGoldTicks = 3;
            CollectionAssert.AreEqual(new[] { TipKind.IdleGold, TipKind.FewSoldiers }, Tips(m));
            MatchStats.Of(s, 0).FullStoreTicks = MatchStats.Of(s, 1).FullStoreTicks = MatchStats.Of(s, 1).IdleGoldTicks = 3;
            CollectionAssert.AreEqual(new[] { TipKind.FewSoldiers }, Tips(m), "the other town did no better with its gold and stores");
            MatchStats.Of(s, 0).FullStoreTicks = MatchStats.Of(s, 1).FullStoreTicks = MatchStats.Of(s, 1).IdleGoldTicks = 0;
            s.Heroes.First(h => h.Owner == 1).Items.Add(0);
            CollectionAssert.AreEqual(new[] { TipKind.NoItems, TipKind.IdleGold }, Tips(m), "at most two, the most basic first");

            void Fell(int tick, int side, int lane, bool alone) { s.Stats.Moments.Add(new Moment { Tick = tick, Kind = MomentKind.TowerFell, Side = side, Lane = lane, What = 1, Alone = alone }); }
            Fell(100, 0, 0, false); Fell(200, 1, 1, true);
            CollectionAssert.DoesNotContain(Tips(m), TipKind.EmptyTrail, "soldiers of ours were there; the other was theirs");
            Fell(300, 0, 2, true); Fell(400, 0, 1, true);
            CollectionAssert.AreEqual(new[] { TipKind.EmptyTrail, TipKind.NoItems }, Tips(m));
            Assert.AreEqual("300 on 2", MatchRecap.Tips(s, d, 0)[0].Mine + " on " + MatchRecap.Tips(s, d, 0)[0].Lane, "the first of them");
            MatchStats.Of(s, 1).FirstSoldiersTick = 900; MatchStats.Of(s, 0).FirstSoldiersTick = 3000;
            CollectionAssert.AreEqual(new[] { TipKind.LateSoldiers, TipKind.EmptyTrail }, Tips(m), "having soldiers comes before where they go");
        }
    }
}
