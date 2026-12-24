using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AgeOfVillages.Sim;
using AgeOfVillages.View;
using NUnit.Framework;
using UnityEngine;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// What makes a sound and how the sounds live together, by numbers (nobody listens here): the hero wells, the alarms,
    /// the tower's bell and the map events ring on their events; one kind of sound cannot fill a big fight; an alarm is
    /// always granted; nothing in the list is far louder than the rest; nothing is cut off while it still sounds.
    /// </summary>
    public class AudioWorldTest
    {
        static MatchSession New(out AudioEvents events, out AudioTuning t, MapLayout layout = MapLayout.Badlands)
        {
            t = AudioTuning.Load();
            var session = new MatchSession(layout, 3, 5, 0, DefsLoader.Load()) { BotPlaysHuman = true };
            for (int i = 0; i < 20; i++) session.Step();
            events = new AudioEvents(t);
            events.Reset(session.Match, 0);
            return session;
        }

        static List<AudioEvent> Hear(AudioEvents e, Match m) { var l = new List<AudioEvent>(); e.Collect(m, l); return l; }
        static int Count(List<AudioEvent> l, Sound s) { int n = 0; foreach (var e in l) if (e.Sound == s) n++; return n; }

        [Test]
        public void EveryWellAbilityMapEventAndWeatherHasItsSound()
        {
            var t = AudioTuning.Load(); var d = DefsLoader.Load();
            foreach (var w in d.frontier.wells.kinds) Assert.IsTrue(t.Well(w.building.id, out _), "well " + w.building.id);
            foreach (var e in d.mapEvents.events) Assert.IsTrue(t.MapEvent(e.id, out _), "map event " + e.id);
            var cast = new HashSet<Sound>();
            foreach (var h in d.heroes) Assert.IsTrue(cast.Add(t.AbilityOf(h.ability.id, h.ability.kind)), h.id + "'s ability has a sound of its own");
            foreach (var w in t.weather) Assert.IsTrue(Beds.TryParse(w.bed, out _) && d.weather.weather.Exists(k => k.id == w.id), "weather " + w.id);
            foreach (var k in d.weather.weather)
                if (k.id != "clear" && k.id != "heat" && k.id != "fog") Assert.IsTrue(t.WeatherFor(k.id, out _, out float g) && g > 0f, k.id + " is heard");
            var monsters = new HashSet<Sound>();
            foreach (var u in d.lane.campUnits) { t.Weapon(u.id, out var s); Assert.IsTrue(monsters.Add(s), u.id + " has a voice of its own"); }
            foreach (var m in t.maps) Assert.IsTrue(string.IsNullOrEmpty(m.water) || Beds.TryParse(m.water, out _), m.layout + " water");
            foreach (var s in t.sounds) Assert.IsTrue(string.IsNullOrEmpty(s.group) || t.groups.Exists(g => g.id == s.group), s.id + " names a kind that exists");
        }

        [Test]
        public void AWellAndABottleAreHeardWhereTheyHappen()
        {
            var session = New(out var ev, out var t);
            var s = session.Match.State; var d = session.Match.Defs;
            foreach (var w in d.frontier.wells.kinds)
            {
                int def = d.buildings.FindIndex(b => b.id == w.building.id);
                s.Frontier.Add(new FrontierEvent { Tick = s.Tick, Kind = FrontierEventKind.WellUsed, Player = 0, Lane = 0, A = s.Buildings[0].Id, B = def });
                t.Well(w.building.id, out var want);
                var heard = Hear(ev, session.Match);
                Assert.AreEqual(1, Count(heard, want), w.building.id);
                Assert.IsFalse(heard.Find(e => e.Sound == want).Global, "from its place, so a far one is quieter");
                Assert.AreEqual(0, Count(Hear(ev, session.Match), want), "once");
            }
            s.Frontier.Add(new FrontierEvent { Tick = s.Tick, Kind = FrontierEventKind.BottleDrunk, Player = 0, A = 30000, B = 40000 });
            var drink = Hear(ev, session.Match).Find(e => e.Sound == Sound.WellDrink);
            Assert.AreEqual(WorldSpace.FromMilli(new Vec2i(30000, 40000)), drink.Pos);
        }

        // The core game: a hero's area attack, a buried charge and a rival hero's death made no sound at all (24 Dec).
        [Test]
        public void AreaAttacksChargesAndARivalHerosFallAreHeardWhereTheyHappen()
        {
            var session = New(out var ev, out var t);
            var s = session.Match.State; var d = session.Match.Defs;
            var at = new Vec2i(30000, 40000);
            foreach (var a in d.houseRules.stream.heroAreas) Assert.IsTrue(t.Ability(a.look, out _), a.name + " has a sound");
            s.HouseRules.Events.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.HeroArea, Player = 0, Hero = 0, At = at });
            t.Ability(StreamHeroes.AreaOf(d, s.Heroes[0].Def).look, out var want);
            Assert.AreEqual(WorldSpace.FromMilli(at), Hear(ev, session.Match).Find(e => e.Sound == want).Pos);
            s.HouseRules.Events.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.TrapBlast, Player = 0, Hero = 0, At = at });
            Assert.AreEqual(WorldSpace.FromMilli(at), Hear(ev, session.Match).Find(e => e.Sound == Sound.Dynamite).Pos);

            HeroState rival = null;
            foreach (var h in s.Heroes) if (h.Owner == 1 && HeroSystem.HeroUnit(s, h) != null) { rival = h; break; }
            var fell = HeroSystem.HeroUnit(s, rival);
            s.Units.Remove(fell);
            rival.Mode = HeroMode.Dead; rival.UnitId = 0;
            Assert.AreEqual(WorldSpace.FromMilli(fell.Pos), Hear(ev, session.Match).Find(e => e.Sound == Sound.HeroDeath).Pos, "where it fell, not at the map's corner");
        }

        // The core game's great monsters cried like the old Thunderbird, struck with an electric zap and died in thunder (24 Dec).
        [Test]
        public void EachGreatMonsterRisesStrikesAndDiesWithItsOwnCry()
        {
            var t = AudioTuning.Load();
            var m = new MatchSession(MapLayout.Badlands, 3, 5, 0, DefsLoader.Load(), houseRules: "stream").Match;
            var s = m.State; var d = m.Defs;
            var ev = new AudioEvents(t);
            ev.Reset(m, 0);
            var camp = System.Array.Find(s.Lane.Camps, c => d.lane.campKinds[c.Kind].boss);
            int first = camp.Kind;
            foreach (var (id, rise, strike, die) in new[] { ("flyer", Sound.FlyerRise, Sound.FlyerStrike, Sound.FlyerDie), ("redghost", Sound.GhostRise, Sound.GhostStrike, Sound.GhostDie) })
            {
                camp.Kind = d.lane.campKinds.FindIndex(k => k.id == id); camp.Up = true;
                var heard = Hear(ev, m);
                Assert.AreEqual(1, Count(heard, rise), id + " rises");
                Assert.IsTrue(heard.Find(e => e.Sound == rise).Global, "heard everywhere");
                Assert.AreEqual(strike, ev.WeaponOf(d.lane.campUnits.Find(u => u.id == id)));
                s.Lane.BossKills[0]++; camp.Up = false; camp.Kind = first; // as when it is killed: the camp waits for the next one
                heard = Hear(ev, m);
                Assert.AreEqual(1, Count(heard, die), id + " dies");
                Assert.AreEqual(0, Count(heard, Sound.Thunder) + Count(heard, Sound.ThunderbirdCry));
            }
        }

        // The alarm's last time began at int.MinValue, so "ticks since" overflowed and the town's alarm never rang at all.
        [Test]
        public void TheTownsAlarmTheTowersBellAndTheEmptyStoresRing()
        {
            var session = New(out var ev, out var t);
            var s = session.Match.State; var d = session.Match.Defs;
            Building town = null, tower = null;
            foreach (var b in s.Buildings) if (b.Owner == 0) { if (d.buildings[b.Def].laneTier > 0) tower = b; else if (town == null && b.Complete && b.Hp > 100) town = b; }
            town.Hp -= 10;
            var heard = Hear(ev, session.Match);
            Assert.AreEqual(1, Count(heard, Sound.AttackAlert), "the town is hit");
            Assert.IsTrue(heard.Find(e => e.Sound == Sound.AttackAlert).Global);
            town.Hp -= 10;
            Assert.AreEqual(0, Count(Hear(ev, session.Match), Sound.AttackAlert), "not on every blow");

            tower.Hp -= 1;
            Assert.AreEqual(0, Count(Hear(ev, session.Match), Sound.TowerAlert), "a scratch does not ring the bell");
            tower.Hp = tower.Hp * 7 / 10;
            heard = Hear(ev, session.Match);
            Assert.AreEqual(1, Count(heard, Sound.TowerAlert), "a good part of the tower is gone");
            Assert.AreEqual(0, Count(heard, Sound.AttackAlert), "a tower is not the town");
            foreach (var b in s.Buildings) if (b.Owner == 1) b.Hp -= 20;
            heard = Hear(ev, session.Match);
            Assert.AreEqual(0, Count(heard, Sound.AttackAlert) + Count(heard, Sound.TowerAlert), "the rival's losses are no alarm");

            s.Players[0].Food = 0;
            Assert.AreEqual(1, Count(Hear(ev, session.Match), Sound.Shortage), "the stores are empty");
            Assert.AreEqual(0, Count(Hear(ev, session.Match), Sound.Shortage), "said once");
        }

        [Test]
        public void ALevelAnotherTierAndTheWallAreHeard()
        {
            var session = New(out var ev, out var t);
            var s = session.Match.State;
            Building town = null;
            foreach (var b in s.Buildings) if (b.Owner == 0 && town == null) town = b;
            s.Tech.Buildings.Add(new BuildingTech { BuildingId = town.Id, Level = 2 });
            Assert.AreEqual(1, Count(Hear(ev, session.Match), Sound.Raised));
            s.Tech.Players[0].HallTier++;
            Assert.AreEqual(1, Count(Hear(ev, session.Match), Sound.HallTier));
            s.Fort.Add(new FortEvent { Tick = s.Tick, Player = 0, Kind = FortEventKind.WallBreached });
            s.Fort.Add(new FortEvent { Tick = s.Tick, Player = 1, Kind = FortEventKind.WallBreached });
            Assert.AreEqual(1, Count(Hear(ev, session.Match), Sound.Breach), "only ours is our alarm");
        }

        [Test]
        public void MapEventsWarnEverywhereThenSoundWhereTheyAre()
        {
            foreach (var layout in new[] { MapLayout.Splitwater, MapLayout.WindscourPrairie, MapLayout.AshfallCaldera, MapLayout.HoarfrostPass })
            {
                var session = New(out var ev, out var t, layout);
                var s = session.Match.State;
                string id = s.Map.Features.Events[0].Event;
                t.MapEvent(id, out var want);
                int warned = 0, sounded = 0;
                for (int i = 0; i < 4500 && sounded == 0 && s.Winner == Winner.None; i++)
                {
                    session.Step();
                    var l = Hear(ev, session.Match);
                    warned += Count(l, Sound.MapWarning);
                    if (warned > 0) sounded += Count(l, want);
                }
                Assert.Greater(warned, 0, layout + " warns of its " + id);
                Assert.Greater(sounded, 0, layout + " sounds its " + id);
            }
        }

        static void Measure(AudioTuning t, out float[] peaks, out float[] secs)
        {
            int n = Synth.Count;
            peaks = new float[n]; secs = new float[n];
            for (int i = 0; i < n; i++)
                for (int v = 0; v < Synth.Variants((Sound)i); v++)
                {
                    var x = Synth.Make((Sound)i, v, t.sampleRate);
                    float p = 0f; foreach (var y in x) p = Mathf.Max(p, Mathf.Abs(y));
                    peaks[i] = Mathf.Max(peaks[i], p); secs[i] = Mathf.Max(secs[i], x.Length / (float)t.sampleRate);
                }
        }

        [Test]
        public void ABigFightCannotBuryAnAlarmOrFillTheMixWithOneKind()
        {
            var t = AudioTuning.Load();
            Measure(t, out var peaks, out var secs);
            var here = new ListenerPose { Everywhere = true };
            foreach (var alarm in new[] { Sound.AttackAlert, Sound.TowerAlert, Sound.Shortage, Sound.MapWarning, Sound.ObjectiveHorn })
            {
                var dir = new SoundDirector(t, peaks, secs, SoundDirector.BedsPeak(t));
                int salt = 1;
                // Everything below the alarms, at once and under the camera.
                for (int round = 0; round < 3; round++)
                    for (int i = 0; i < Synth.Count; i++)
                        if (t.For((Sound)i).priority < 8) dir.Plan(new AudioEvent { Sound = (Sound)i, Global = true, Seed = i + 99 * round }, 10.0 + round * 0.1, here, salt++, out _);
                for (int g = 0; g < t.groups.Count; g++) Assert.LessOrEqual(dir.Limiter.ActiveOfGroup(g, 10.2), t.groups[g].maxVoices, t.groups[g].id);
                Assert.IsTrue(dir.Plan(new AudioEvent { Sound = alarm, Global = true, Seed = 7 }, 10.25, here, salt, out var v), alarm + " is heard");
                Assert.AreEqual(t.For(alarm).gain, v.Volume, 0.02f, alarm + " at its full level");
            }
        }

        [Test]
        public void WhenAKindIsFullTheNearerSoundTakesTheFarOnesPlace()
        {
            var l = new VoiceLimiter(8, 2, 1f, 0.35f) { GroupOf = new[] { 0, 0 }, GroupMax = new[] { 2 } };
            int cut = -1;
            l.Cut = i => cut = i;
            Assert.GreaterOrEqual(l.Start(0, 0, 0, 5, 0.02f, 2, 4, 0, out _), 0);
            Assert.GreaterOrEqual(l.Start(1, 0, 0, 5, 0.1f, 2, 4, 0, out _), 0);
            Assert.AreEqual(-1, l.Start(1, 0.1, 0.1, 5, 0.025f, 2, 4, 0, out _), "about as quiet: refused");
            Assert.AreEqual(-1, cut);
            Assert.GreaterOrEqual(l.Start(1, 0.2, 0.2, 5, 0.12f, 2, 4, 0, out _), 0, "near: heard");
            Assert.AreEqual(0, cut, "the far one made room");
            Assert.AreEqual(2, l.ActiveOfGroup(0, 0.2));
        }

        /// <summary>The loudest 0.3 s of a clip, K-weighting left out: the level the ear judges "how loud was that" by, in dB.</summary>
        static float ShortLoudness(float[] x, int rate)
        {
            int w = Math.Min(x.Length, (int)(0.3f * rate));
            double sum = 0, best = 0;
            for (int i = 0; i < x.Length; i++)
            {
                sum += x[i] * (double)x[i];
                if (i >= w) sum -= x[i - w] * (double)x[i - w];
                best = Math.Max(best, sum);
            }
            return (float)(10.0 * Math.Log10(best / (0.3 * rate) + 1e-12));
        }

        [Test]
        public void NothingJumpsOutAndNothingIsCutOffWhileItSounds()
        {
            var t = AudioTuning.Load();
            int rate = t.sampleRate;
            var table = new StringBuilder("sound                      dB in the game   end/peak   seconds\n");
            double bytes = 0;
            var bad = new StringBuilder();
            for (int i = 0; i < Synth.Count; i++)
            {
                var s = (Sound)i; var st = t.For(s);
                float loud = -200f, quiet = 200f, end = 0f, sec = 0f;
                for (int v = 0; v < Synth.Variants(s); v++)
                {
                    var x = Synth.Make(s, v, rate);
                    bytes += x.Length * 4.0;
                    float db = ShortLoudness(x, rate) + 20f * Mathf.Log10(st.gain);
                    loud = Mathf.Max(loud, db); quiet = Mathf.Min(quiet, db);
                    // The level just before the last fade: a clip still sounding there is cut, not finished.
                    float tail = 0f, peak = 0f;
                    foreach (var y in x) peak = Mathf.Max(peak, Mathf.Abs(y));
                    for (int k = Math.Max(0, x.Length - rate / 40); k < x.Length - rate / 60; k++) tail = Mathf.Max(tail, Mathf.Abs(x[k]));
                    end = Mathf.Max(end, tail / peak); sec = Mathf.Max(sec, x.Length / (float)rate);
                }
                table.AppendFormat("{0,-26} {1,6:0.0} ({2:0.0})   {3:0.000}   {4:0.00}\n", Synth.Id(s), loud, quiet, end, sec);
                if (loud > (st.priority >= 5 ? -18f : -21f)) bad.AppendFormat("{0} {1:0.0} dB; ", Synth.Id(s), loud);
                if (loud - quiet > 4f) bad.AppendFormat("{0} variants {1:0.0} dB apart; ", Synth.Id(s), loud - quiet);
                if (end > 0.12f) bad.AppendFormat("{0} cut at {1:0.00}; ", Synth.Id(s), end);
            }
            table.AppendFormat("effects in memory {0:0.0} MB\n", bytes / 1048576.0);
            TestContext.WriteLine(table.ToString());
            var dir = Environment.GetEnvironmentVariable("AOV_SOUND_SHOTS");
            if (!string.IsNullOrEmpty(dir)) File.WriteAllText(Path.Combine(dir, "loudness.txt"), table.ToString());
            Assert.AreEqual("", bad.ToString());
        }
    }
}
