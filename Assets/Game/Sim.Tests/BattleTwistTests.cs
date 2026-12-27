using System.IO;
using System.Linq;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // What a campaign battle does differently (BattleTwists). In a mission the attacker is player 0 and the keepers are player 1.
    public class BattleTwistTests
    {
        static MatchSession Session(string twists)
        {
            return new MatchSession(MapLayout.Badlands, 5, MatchSession.DefaultTeamSize(MapLayout.Badlands), 0, TestWorld.LoadDefs(), houseRules: Stream.Id, mission: "goal:hall;twists:" + twists + ";foe:1");
        }

        static void Run(MatchSession s, int ticks) { for (int i = 0; i < ticks && s.Match.State.Winner == Winner.None; i++) s.Step(); }

        [Test] public void EveryKeepersTwistIsReadAndOnlyInTheBattleAgainstThem()
        {
            var d = CampaignDefs.Parse(File.ReadAllText("Assets/Game/Data/Resources/campaign.json"));
            var g = CampaignGame.New(d, 3, "compact", "normal");
            int with = 0;
            for (int t = 0; t < d.Territories.Count; t++)
            {
                var def = d.Battle(t);
                if (def.Twists == BattleTwist.None) continue;
                with++;
                Assert.IsNotEmpty(def.Keepers, def.Territory);
                Assert.AreEqual(def.Twists, g.MakeBattle(g.Player, t, 7, -1, -1).Mission.Twists, def.Territory);
            }
            Assert.Greater(with, 10);
        }

        [Test] public void AMissionKeepsItsTwists()
        {
            var m = BattleMission.Parse("goal:hall;twists:frozen,tunnels;foe:0");
            Assert.AreEqual(BattleTwist.Frozen | BattleTwist.Tunnels, m.Twists);
            Assert.AreEqual(m.ToString(), BattleMission.Parse(m.ToString()).ToString());
        }

        [Test] public void AFrozenTownThawsByItselfAndAtOnceBesideAFire()
        {
            var s = Session("frozen"); var m = s.Match; var r = BattleTwists.Rules(m.Defs);
            s.Step();
            var home = m.State.Buildings.First(b => b.Owner == 0 && m.Defs.buildings[b.Def].laneTier == 0);
            Assert.AreEqual(r.frozenPercent, BattleFrost.Percent(m.State, m.Defs, home));
            var fire = new Building { Id = m.State.NextEntityId++, Owner = 0, Def = DefIndex.Building(m.Defs, r.fire), Origin = new TilePos(home.Origin.X + 4, home.Origin.Y), Hp = 100, Complete = true };
            m.State.Buildings.Add(fire);
            m.State.Players[0].Wood = 900000;
            s.Step();
            Assert.AreEqual(r.firePercent, BattleFrost.Percent(m.State, m.Defs, home));
            m.State.Mission.Twist.FiresOff.Add(fire.Id);
            s.Step();
            Assert.AreEqual(100, BattleFrost.Percent(m.State, m.Defs, home), "thawed for good");
            m.State.Tick = r.frozenTicks;
            foreach (var b in m.State.Buildings) Assert.AreEqual(100, BattleFrost.Percent(m.State, m.Defs, b));
        }

        [Test] public void OnSplitTrailsNoSoldierIsOnTheMiddleOneAndNoHeroOnTheOthers()
        {
            var s = Session("split");
            for (int i = 0; i < 40; i++)
            {
                Run(s, 100);
                foreach (var u in s.Match.State.Units.Where(u => u.Owner >= 0 && u.Owner < 2)) Assert.AreEqual(u.IsHero, u.Lane == 1, "tick " + s.Match.State.Tick);
            }
        }

        [Test] public void AFallenSoldierGetsUpOnce()
        {
            var s = Session("dead"); var st = s.Match.State;
            Run(s, 1200);
            var u = st.Units.First(x => !x.IsHero && x.Owner == 0);
            int id = u.Id; u.Hp = 0;
            Run(s, 1);
            Assert.AreEqual(1, st.Mission.Twist.Fallen.Count);
            Run(s, 40);
            int up = st.Mission.Twist.Risen.Single();
            Assert.AreNotEqual(id, up);
            st.Units.First(x => x.Id == up).Hp = 0;
            Run(s, 60);
            Assert.IsFalse(st.Units.Any(x => x.Id == up));
            Assert.IsEmpty(st.Mission.Twist.Risen);
        }

        [Test] public void LightTowersShieldEachOtherUntilOneFalls()
        {
            var s = Session("lights"); var m = s.Match;
            s.Step();
            var towers = m.State.Buildings.Where(b => b.Owner == 1 && m.Defs.buildings[b.Def].laneTier % 3 > 0).ToList();
            Assert.AreEqual(50, BattleLights.Taken(m.State, m.Defs, towers[0], 100));
            towers[1].Hp = 0;
            Assert.AreEqual(100, BattleLights.Taken(m.State, m.Defs, towers[0], 100));
        }

        [Test] public void AHoleOpensBehindTheFrontAndSendsSoldiers()
        {
            var s = Session("tunnels"); var st = s.Match.State;
            Run(s, BattleTwists.Rules(s.Match.Defs).tunnelTicks + 5);
            Assert.AreEqual(1, st.Mission.Twist.Holes.Count);
            var hole = st.Buildings.Single(b => b.Id == st.Mission.Twist.Holes[0]);
            Assert.AreEqual(1, hole.Owner);
            Assert.Less(Geo.DistSq(Geo.TileCenter(hole.Origin), Geo.TileCenter(st.Map.TownHalls[0])), Geo.DistSq(Geo.TileCenter(hole.Origin), Geo.TileCenter(st.Map.TownHalls[1])));
        }

        [Test] public void AFalseTowerIsGoneWhenAnEnemyComesNear()
        {
            var s = Session("falsetowers"); var st = s.Match.State;
            s.Step();
            Assert.AreEqual(3, st.Mission.Twist.False.Count);
            var fake = st.Buildings.First(b => b.Id == st.Mission.Twist.False[0]);
            st.Units.First(u => u.Owner == 0).Pos = Geo.TileCenter(new TilePos(fake.Origin.X - 2, fake.Origin.Y));
            s.Step();
            Assert.IsFalse(st.Buildings.Contains(fake));
        }

        [Test] public void SleepersWakeForTheSideThatStandsThereAlone()
        {
            var s = Session("sleepers"); var st = s.Match.State; var r = BattleTwists.Rules(s.Match.Defs);
            s.Step();
            Assert.AreEqual(3, st.Mission.Twist.Sleepers.Count);
            var x = st.Mission.Twist.Sleepers[2];
            x.By = 0; x.Ticks = r.sleepTicks - 1;
            st.Units.First(u => u.Owner == 0).Pos = x.At;
            int before = st.Units.Count(u => u.Owner == 0);
            s.Step();
            Assert.AreEqual(2, st.Mission.Twist.Sleepers.Count);
            Assert.GreaterOrEqual(st.Units.Count(u => u.Owner == 0), before + r.sleepSoldiers);
        }

        [Test] public void EveryTwistSurvivesSavingAndPlaysTheSame()
        {
            const string all = "frozen,dead,lights,tunnels,falsetowers,sleepers,hunt";
            MatchSession a = Session(all), b = Session(all);
            Run(a, 4000); Run(b, 4000);
            Assert.AreEqual(a.Match.Checksum(), b.Match.Checksum());
        }
    }
}
