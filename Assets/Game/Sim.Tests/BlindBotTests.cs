using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// Blind bots (<see cref="Blind"/>): with fog, a bot and every hero that acts by itself know what their side sees, is
    /// told and remembers, and nothing else.
    /// </summary>
    public class BlindBotTests
    {
        static MatchSession Session(int seed = 3, MapLayout layout = MapLayout.Badlands, string[] races = null, bool fog = true, string level = null)
        {
            return new MatchSession(layout, seed, 5, 0, TestWorld.LoadDefs(), races: races, botLevel: level, fog: fog, hand: true, openCalls: true) { BotPlaysHuman = true };
        }

        static void Run(MatchSession s, int toTick) { while (s.Match.State.Tick < toTick && s.Match.State.Winner == Winner.None) s.Step(); }

        static MatchSession Twin(MatchSession s)
        {
            var copy = SaveFile.Load(SaveFile.Parse(SaveFile.From(s).Write()), TestWorld.LoadDefs(), out var error);
            Assert.IsNull(error, error);
            return copy;
        }

        // ---------------- on and off ----------------

        [Test]
        public void OnlyAMatchWithFogOnAFullMapIsPlayedBlind()
        {
            Assert.IsTrue(Blind.On(Session().Match.State));
            Assert.IsFalse(Blind.On(Session(fog: false).Match.State));
            foreach (var old in new[] { MapLayout.OneLane, MapLayout.ThreeLanes })
            {
                MatchSession with = new MatchSession(old, 5, 1, 0, TestWorld.LoadDefs(), fog: true) { BotPlaysHuman = true }, without = new MatchSession(old, 5, 1, 0, TestWorld.LoadDefs()) { BotPlaysHuman = true };
                Run(with, 1500); Run(without, 1500);
                Assert.IsFalse(Blind.On(with.Match.State));
                Assert.AreEqual(without.Match.Checksum(), with.Match.Checksum(), old + " plays as before");
            }
        }

        // ---------------- sight ----------------

        [Test]
        public void ASideKnowsTheUnitsThePlayersFogWouldShow()
        {
            foreach (var weather in new[] { null, "fog" })
            {
                var session = new MatchSession(MapLayout.Badlands, 4, 5, 0, TestWorld.LoadDefs(), weather: weather, fog: true) { BotPlaysHuman = true };
                var d = session.Match.Defs;
                var sight = new Sight(d.sight, d);
                int seen = 0, hidden = 0;
                for (int stop = 900; stop <= 5400; stop += 900)
                {
                    Run(session, stop);
                    var s = session.Match.State;
                    for (int p = 0; p < 2; p++)
                    {
                        var view = Blind.For(s, d, p);
                        foreach (var u in s.Units)
                        {
                            bool own = u.Owner == p, sees = own || sight.CanSee(s, p, new TilePos(u.Pos.X / Geo.Tile, u.Pos.Y / Geo.Tile));
                            Assert.AreEqual(sees, view.Units.Contains(u), "tick " + s.Tick + " side " + p + " unit " + u.Id);
                            if (!own) { if (sees) seen++; else hidden++; }
                        }
                        foreach (var b in s.Buildings)
                            if (b.Owner == p) Assert.Contains(b, view.Buildings);
                            else Assert.IsFalse(view.Buildings.Contains(b), "an enemy's building is only ever a copy");
                    }
                }
                Assert.Greater(seen, 20);
                Assert.Greater(hidden, 20);
            }
        }

        [Test]
        public void AnEnemysNewBuildingIsUnknownUntilSeenAndRememberedAfter()
        {
            var m = Session().Match;
            var s = m.State;
            var hall = s.Map.TownHalls[1];
            int towers = s.Map.LaneTowers.Count(t => t.Owner == 1);
            Assert.AreEqual(towers + 1, Blind.For(s, m.Defs, 0).Buildings.Count(b => b.Owner == 1), "the map shows the halls and lane towers");
            var house = TestWorld.CompleteBuilding(m, 1, "house", hall.X - 4, hall.Y);
            m.Tick(); m.Tick();
            Assert.IsFalse(Blind.For(s, m.Defs, 0).Buildings.Any(b => b.Id == house.Id), "nobody has seen it");
            int version = Blind.For(s, m.Defs, 0).Occupancy.Version;
            var spy = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(hall.X - 6, hall.Y));
            m.Tick(); m.Tick();
            Assert.IsTrue(Blind.For(s, m.Defs, 0).Buildings.Any(b => b.Id == house.Id), "a soldier has");
            Assert.AreEqual(house.Id, Blind.For(s, m.Defs, 0).Occupancy.BuildingAt(house.Origin));
            Assert.Greater(Blind.For(s, m.Defs, 0).Occupancy.Version, version);
            s.Units.Remove(spy);
            house.Hp = 7;
            m.Tick(); m.Tick();
            var known = Blind.For(s, m.Defs, 0).Buildings.Single(b => b.Id == house.Id);
            Assert.Greater(known.Hp, 7, "its health stays as last seen");
            s.Buildings.Remove(house); s.Occupancy.Clear(house, m.Defs.buildings[house.Def]);
            m.Tick(); m.Tick();
            Assert.IsTrue(Blind.For(s, m.Defs, 0).Buildings.Any(b => b.Id == house.Id), "it is thought to stand until somebody looks");
            TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(hall.X - 6, hall.Y));
            m.Tick(); m.Tick();
            Assert.IsFalse(Blind.For(s, m.Defs, 0).Buildings.Any(b => b.Id == house.Id));
        }

        [Test]
        public void ARefusedBuildingOrderTellsWhatStandsThere()
        {
            var m = Session().Match;
            var s = m.State;
            var at = new TilePos(s.Map.Width / 2, s.Map.Height / 2);
            var post = TestWorld.CompleteBuilding(m, 1, "house", at.X, at.Y);
            Assert.IsFalse(Blind.For(s, m.Defs, 0).Buildings.Any(b => b.Id == post.Id));
            m.Enqueue(new PlaceBuilding { Player = 0, Def = TestWorld.Def(m, "house"), Origin = at });
            m.Tick();
            Assert.IsTrue(Blind.For(s, m.Defs, 0).Buildings.Any(b => b.Id == post.Id), "the ghost was red: something is there");
        }

        // ---------------- memory and guessing ----------------

        // Puts an enemy hero beside one of ours and takes both away again, so that it was seen and then lost.
        static (MatchSession, HeroState, Vec2i) Lost(string level, int hpPercent = 100)
        {
            var session = Session(level: level);
            var s = session.Match.State;
            var mine = s.Heroes.First(h => h.Owner == 1); // the bot of the level sits on seat 1
            var foe = s.Heroes.First(h => h.Owner == 0);
            var at = Geo.TileCenter(new TilePos(s.Map.Width / 2, s.Map.Height / 2));
            Unit a = HeroSystem.HeroUnit(s, mine), b = HeroSystem.HeroUnit(s, foe);
            Vec2i homeA = a.Pos, homeB = b.Pos;
            a.Pos = at; b.Pos = new Vec2i(at.X + 3000, at.Y);
            b.Hp = b.MaxHp * hpPercent / 100;
            var seenAt = b.Pos;
            Blind.Step(s, session.Match.Defs);
            Assert.AreEqual(HeroWhere.Seen, Know(s, 1, foe).Where);
            a.Pos = homeA; b.Pos = homeB;
            s.Tick += 2;
            Blind.Step(s, session.Match.Defs);
            return (session, foe, seenAt);
        }

        static SeenHero Know(MatchState s, int player, HeroState h) { return s.Blind.Sides[Blind.SideIndex(s, player)].Heroes[h.Index]; }

        [Test]
        public void ALostHeroIsBelievedNearForAsLongAsTheLevelRemembersThenMissing()
        {
            int before = -1;
            foreach (var level in new[] { BotLevels.Easy, BotLevels.Normal, BotLevels.Hard })
            {
                var (session, foe, at) = Lost(level);
                var s = session.Match.State;
                var d = session.Match.Defs;
                var rules = d.blind.levels.Single(l => l.id == level);
                var k = Know(s, 1, foe);
                Assert.AreEqual(HeroWhere.Near, k.Where);
                long off = (long)rules.errorTiles * Geo.Tile;
                Assert.LessOrEqual(Math.Abs(k.Pos.X - at.X), off); Assert.LessOrEqual(Math.Abs(k.Pos.Y - at.Y), off);
                var view = Blind.For(s, d, 1);
                var ghost = HeroSystem.HeroUnit(view, view.Heroes[foe.Index]);
                Assert.AreEqual(k.Pos, ghost.Pos, "the bot reckons with it where it thinks it is");
                Assert.IsFalse(s.Units.Contains(ghost));
                int ticks = 0;
                while (k.Where == HeroWhere.Near) { s.Tick += 2; ticks += 2; Blind.Step(s, d); }
                Assert.AreEqual(HeroWhere.Missing, k.Where);
                Assert.IsNull(HeroSystem.HeroUnit(Blind.For(s, d, 1), Blind.For(s, d, 1).Heroes[foe.Index]));
                Assert.Greater(ticks, before, level + " remembers longer than the level below");
                before = ticks;
            }
        }

        [Test]
        public void AGuessIsDroppedWhenSomebodyLooksAndNobodyIsThere()
        {
            var (session, foe, _) = Lost(BotLevels.Hard);
            var s = session.Match.State;
            var k = Know(s, 1, foe);
            TestWorld.SpawnUnit(session.Match, 1, "deputy", new TilePos(k.Pos.X / Geo.Tile, k.Pos.Y / Geo.Tile));
            s.Tick += 2;
            Blind.Step(s, session.Match.Defs);
            Assert.AreEqual(HeroWhere.Missing, k.Where);
        }

        [Test]
        public void ABadlyHurtHeroIsUsuallyThoughtToHaveGoneHomeAndADeadOneIsKnownDead()
        {
            var (session, foe, _) = Lost(BotLevels.Hard, 10);
            var s = session.Match.State;
            Assert.AreEqual(HeroWhere.Home, Know(s, 1, foe).Where, "hard reads it nine times in ten, and does with this seed");
            var u = HeroSystem.HeroUnit(s, foe);
            s.Units.Remove(u); foe.UnitId = 0; foe.Mode = HeroMode.Dead; foe.RespawnTicks = 100;
            s.Tick += 2;
            Blind.Step(s, session.Match.Defs);
            Assert.AreEqual(HeroWhere.Dead, Know(s, 1, foe).Where);
            Assert.AreEqual(HeroMode.Dead, Blind.For(s, session.Match.Defs, 1).Heroes[foe.Index].Mode);
        }

        [Test]
        public void TheChanceOfAnUnseenHeroFallsWithDistanceAndTime()
        {
            var (session, foe, at) = Lost(BotLevels.Hard);
            var s = session.Match.State;
            var d = session.Match.Defs;
            var k = Know(s, 1, foe);
            k.Where = HeroWhere.Missing;
            int here = BlindGuess.Chance(Blind.For(s, d, 1), d, foe.Index, at, k.Lane);
            Assert.Greater(here, 50);
            Assert.AreEqual(0, BlindGuess.Chance(Blind.For(s, d, 1), d, foe.Index, new Vec2i(at.X + 40000, at.Y), k.Lane), "it cannot have walked there yet");
            Assert.Less(BlindGuess.Chance(Blind.For(s, d, 1), d, foe.Index, at, k.Lane + 1), here, "its own lane is likelier");
            s.Tick += 600;
            int later = BlindGuess.Chance(Blind.For(s, d, 1), d, foe.Index, at, k.Lane);
            Assert.Less(later, here);
            Assert.Greater(BlindGuess.Chance(Blind.For(s, d, 1), d, foe.Index, new Vec2i(at.X + 40000, at.Y), k.Lane), 0, "by now it can");
        }

        // ---------------- no cheating ----------------

        /// <summary>
        /// The same match twice, the second with everything the enemy does not show made different: its stock, tech, shop,
        /// board and orders, its unseen people and buildings, the unseen camps. Both bots must order the same, and the
        /// heroes of the side that cannot see it must decide the same.
        /// </summary>
        [Test]
        public void NothingUnseenChangesADecision([Values(0, 1)] int player)
        {
            int orders = 0, hiddenUnits = 0, hiddenBuildings = 0;
            foreach (var races in new[] { null, new[] { "orc", "human" }, new[] { "hag", "glacian" } })
            {
                var live = Session(11 + player, races: races);
                for (int stop = 600; stop <= 9000; stop += 600)
                {
                    Run(live, stop);
                    if (live.Match.State.Winner != Winner.None) break;
                    MatchSession plain = Twin(live), other = Twin(live);
                    Disturb(other, player, stop, ref hiddenUnits, ref hiddenBuildings);
                    var a = Orders(plain, player);
                    var b = Orders(other, player);
                    CollectionAssert.AreEqual(a, b, "tick " + stop + " races " + (races == null ? "-" : string.Join("/", races)));
                    orders += a.Count;
                    CollectionAssert.AreEqual(Decisions(plain, player), Decisions(other, player), "heroes at tick " + stop);
                }
            }
            Assert.Greater(orders, 40, "the bot did something in all this");
            Assert.Greater(hiddenUnits, 200);
            Assert.Greater(hiddenBuildings, 200);
        }

        /// <summary>The same comparison without fog finds the difference: the test above can fail.</summary>
        [Test]
        public void BotsThatSeeEverythingDoDecideByWhatIsHidden()
        {
            var live = Session(11, fog: false);
            int different = 0, units = 0, buildings = 0;
            for (int stop = 1200; stop <= 6000; stop += 1200)
            {
                Run(live, stop);
                MatchSession plain = Twin(live), other = Twin(live);
                Disturb(other, 0, stop, ref units, ref buildings);
                if (!Decisions(plain, 0).SequenceEqual(Decisions(other, 0))) different++;
            }
            Assert.Greater(different, 0);
        }

        /// <summary>The other way round: the same change where the side can see it does change what it does, so the test above measures something.</summary>
        [Test]
        public void WhatIsSeenDoesChangeADecision()
        {
            var live = Session(11);
            Run(live, 6000);
            MatchSession plain = Twin(live), other = Twin(live);
            var s = other.Match.State;
            var hall = Defence.HallCentre(s, other.Match.Defs, 0);
            foreach (var h in s.Heroes) { var u = HeroSystem.HeroUnit(s, h); if (h.Owner == 1 && u != null) u.Pos = new Vec2i(hall.X + 5000, hall.Y); }
            s.Tick += 2; plain.Match.State.Tick += 2;
            Blind.Step(s, other.Match.Defs); Blind.Step(plain.Match.State, plain.Match.Defs);
            CollectionAssert.AreNotEqual(Decisions(plain, 0), Decisions(other, 0));
        }

        static List<string> Orders(MatchSession session, int player)
        {
            var list = new List<Command>();
            var bot = session.BotOn(player);
            for (int n = 0; n < 3; n++) bot.Think(session.Match, list); // three times: a level may sit a think out
            return list.Select(CommandText.Write).ToList();
        }

        static List<string> Decisions(MatchSession session, int player)
        {
            var s = session.Match.State;
            var d = session.Match.Defs;
            var v = Blind.For(s, d, player);
            Blind.MeasureLanes(v, d);
            var list = new List<string>();
            foreach (var h in s.Heroes)
            {
                if (h.Owner != player) continue;
                HeroAi.Decide(v, d, h);
                var t = TeamSystem.Of(s, h);
                list.Add(h.Slot + " " + h.Mode + " goal " + h.Goal + " lane " + h.Lane + " to " + t.WalkTo.X + "," + t.WalkTo.Y + " follows " + t.FollowId);
            }
            return list;
        }

        // Changes what this player cannot know, and nothing else.
        static void Disturb(MatchSession session, int player, int salt, ref int units, ref int buildings)
        {
            var s = session.Match.State;
            var d = session.Match.Defs;
            int foe = 1 - player;
            var sight = new Sight(d.sight, d);
            var seen = Blind.InSight(s, player);
            if (seen == null) // no fog: what it would see
            {
                seen = new HashSet<int>();
                foreach (var u in s.Units) if (sight.CanSee(s, player, new TilePos(u.Pos.X / Geo.Tile, u.Pos.Y / Geo.Tile))) seen.Add(u.Id);
            }
            var rng = new SimRandom((uint)salt * 7919u);
            foreach (var u in s.Units)
            {
                if (u.Owner == player || seen.Contains(u.Id)) continue;
                units++;
                u.Hp = 1 + rng.Next(u.MaxHp);
                u.TargetEntityId = 0;
                var to = new Vec2i(u.Pos.X + rng.Next(8001) - 4000, u.Pos.Y + rng.Next(8001) - 4000);
                if (s.Map.InBounds(to.X / Geo.Tile, to.Y / Geo.Tile) && !sight.CanSee(s, player, new TilePos(to.X / Geo.Tile, to.Y / Geo.Tile))) u.Pos = to;
            }
            foreach (var b in s.Buildings)
            {
                if (b.Owner == player) continue;
                var def = d.buildings[b.Def];
                bool any = false;
                for (int y = 0; y < def.height; y++) for (int x = 0; x < def.width; x++) any |= sight.CanSee(s, player, new TilePos(b.Origin.X + x, b.Origin.Y + y));
                if (any) continue;
                buildings++;
                b.Hp = 1 + rng.Next(b.Hp); b.Cooldown = rng.Next(20); b.Workers = 0;
            }
            // One more building behind its hall that nobody of ours ever saw.
            var hall = s.Map.TownHalls[foe];
            foreach (var spot in new[] { new TilePos(hall.X + 4, hall.Y + 1), new TilePos(hall.X - 3, hall.Y + 1), new TilePos(hall.X + 1, hall.Y + 4), new TilePos(hall.X + 1, hall.Y - 3) })
            {
                bool free = true;
                for (int y = 0; y < 2; y++) for (int x = 0; x < 2; x++)
                    free &= s.Map.InBounds(spot.X + x, spot.Y + y) && s.Occupancy.BuildingAt(new TilePos(spot.X + x, spot.Y + y)) == 0 && !sight.CanSee(s, player, new TilePos(spot.X + x, spot.Y + y));
                if (!free) continue;
                TestWorld.CompleteBuilding(session.Match, foe, "house", spot.X, spot.Y);
                break;
            }
            // Its books: every number of its own entries in every part of the state.
            Scramble(s.Players[foe], rng); Scramble(s.Tech.Players[foe], rng, "HallTier"); Scramble(s.Support.Sides[foe], rng); Scramble(s.Fort.Sides[foe], rng);
            Scramble(s.Econ.Sides[foe], rng); Scramble(s.Plan.Sides[foe], rng); Scramble(s.Pace.Sides.Length > foe ? s.Pace.Sides[foe] : null, rng, "TrainId");
            Scramble(s.Shop.Players[foe], rng); Scramble(s.Builders[foe], rng); Scramble(s.Stats.Sides[foe], rng);
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                if (h.Owner == player) continue;
                bool there = seen.Contains(h.UnitId);
                h.Purse = rng.Next(900000); h.Xp = rng.Next(1000); h.SaloonCooldown = rng.Next(100); h.Goal = 0; h.Stance = (HeroStance)rng.Next(3);
                if (!there) { h.Lane = rng.Next(s.Map.Lanes.Length); h.Items.Clear(); if (h.Mode != HeroMode.Dead) h.Mode = HeroMode.Retreat; }
                Scramble(s.Team.Heroes[i], rng, "Kills", "Deaths", "Assists", "Roams");
                Scramble(s.Support.Heroes.Length > i ? s.Support.Heroes[i] : null, rng); Scramble(s.Morale.Heroes.Length > i ? s.Morale.Heroes[i] : null, rng);
                Scramble(s.Econ.Heroes.Length > i ? s.Econ.Heroes[i] : null, rng); Scramble(s.Plan.Heroes.Length > i ? s.Plan.Heroes[i] : null, rng);
                Scramble(s.Pace.Heroes.Length > i ? s.Pace.Heroes[i] : null, rng); Scramble(s.Frontier.Wells.Heroes.Length > i ? s.Frontier.Wells.Heroes[i] : null, rng);
            }
            foreach (var hauler in s.Gather.Haulers) if (hauler.Owner == foe) { hauler.Carry = rng.Next(1000); hauler.Pos = Defence.HallCentre(s, d, foe); }
            for (int c = 0; c < s.Lane.Camps.Length; c++)
                if (!Camps.IsBoss(s, d, c) && !sight.CanSee(s, player, s.Lane.Camps[c].Pos)) { s.Lane.Camps[c].Up = !s.Lane.Camps[c].Up; s.Lane.Camps[c].RespawnTicks = 50; }
            for (int i = 0; i < s.Land.PointLeft.Length; i++) if (!sight.CanSee(s, player, s.Map.ResourcePoints[i].Pos)) s.Land.PointLeft[i] = rng.Next(1 + s.Land.PointFull[i]);
            s.Rng.State = (uint)rng.Next(int.MaxValue) + 1;
            s.NextEntityId += 50;
        }

        static void Scramble(object o, SimRandom rng, params string[] shown)
        {
            if (o == null) return;
            foreach (var f in o.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                if (f.IsInitOnly || shown.Contains(f.Name)) continue;
                if (f.FieldType == typeof(int)) f.SetValue(o, rng.Next(5));
                else if (f.FieldType == typeof(bool)) f.SetValue(o, rng.Next(2) == 0);
                else if (f.GetValue(o) is int[] list) for (int i = 0; i < list.Length; i++) list[i] = rng.Next(3);
                else if (f.GetValue(o) is bool[] flags) for (int i = 0; i < flags.Length; i++) flags[i] = rng.Next(2) == 0;
            }
        }

        // What a view leaves out on purpose, "Type.Field": blank there, though the match has it.
        static readonly HashSet<string> Withheld = new HashSet<string>
        {
            "MatchState.NextEntityId", "MatchState.Rng", "MatchState.Blind", "MatchState.Occupancy",
            "ShopState.Events", "ShopState.Dropped", "MoraleState.Chat", "FortState.Events", "FortState.Dropped", "ObjectiveState.Events", "ObjectiveState.Dropped", "ObjectiveState.Bag",
            "PaceState.Events", "PaceState.Total", "FrontierState.Events", "FrontierState.Dropped", "HandState.Events", "HandState.Dropped",
            "HouseRuleState.Events", "HouseRuleState.Dropped", "HouseRuleState.Sacks", "HouseRuleState.Errands", "HouseRuleState.NextSackId",
        };

        /// <summary>
        /// Every field of the state is decided on: in a view it is the match's own value, a list the view makes itself from
        /// what the side may know, or named in Withheld. A field added to the state fails here until BlindView has it.
        /// </summary>
        [Test]
        public void EveryFieldOfTheStateIsDecidedOnInTheView()
        {
            var session = Session(5, races: new[] { "orc", "human" });
            Run(session, 3000);
            var s = session.Match.State;
            var v = Blind.For(s, session.Match.Defs, 0);
            var missing = new List<string>();
            Compare(s, v, session.Match, missing, 0);
            CollectionAssert.IsEmpty(missing);
        }

        static void Compare(object real, object view, Match m, List<string> missing, int depth)
        {
            var type = real.GetType();
            foreach (var f in type.GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                if (f.IsDefined(typeof(NotSavedAttribute), false) || f.IsDefined(typeof(SaveDerivedAttribute), false)) continue;
                string name = type.Name + "." + f.Name;
                if (Withheld.Contains(name)) continue;
                object a = f.GetValue(real), b = f.GetValue(view);
                if (a == null || ReferenceEquals(a, b)) continue;
                if (a is int n && !f.IsInitOnly)
                {
                    f.SetValue(real, n + 1);
                    object now = f.GetValue(Find(m, type));
                    if (!Equals(now, n + 1)) missing.Add(name);
                    f.SetValue(real, n);
                    Blind.For(m.State, m.Defs, 0);
                    continue;
                }
                if (a is bool || a is Enum || a is uint) { if (!Equals(a, b)) missing.Add(name); continue; }
                if (a is IList list) { if (b == null || (list.Count > 0 && ((IList)b).Count == 0 && f.FieldType.IsArray)) missing.Add(name); continue; }
                if (a.GetType().Namespace == typeof(MatchState).Namespace && depth < 3 && b != null) { Compare(a, b, m, missing, depth + 1); continue; }
                if (b == null) missing.Add(name);
            }
        }

        // The part of a fresh view that has this type, looked up through its first three levels.
        static object Find(Match m, Type type)
        {
            object Look(object at, int depth)
            {
                if (at == null || at.GetType() == type) return at;
                if (depth == 0) return null;
                foreach (var f in at.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
                {
                    if (f.FieldType.IsValueType || f.FieldType.Namespace != typeof(MatchState).Namespace) continue;
                    var found = Look(f.GetValue(at), depth - 1);
                    if (found != null) return found;
                }
                return null;
            }
            return Look(Blind.For(m.State, m.Defs, 0), 3);
        }

        // ---------------- save, replay, LAN ----------------

        [Test]
        public void ASaveAndAReplayKeepWhatWasSeenAndGuessed()
        {
            var live = Session(6, level: BotLevels.Hard);
            Run(live, 4321);
            var text = SaveFile.From(live).Write();
            StringAssert.Contains("fog=1", text);
            var loaded = SaveFile.Load(SaveFile.Parse(text), TestWorld.LoadDefs(), out var error);
            Assert.IsNull(error, error);
            var replayed = Replay.Run(SaveFile.Parse(text), TestWorld.LoadDefs(), out error);
            Assert.IsNull(error, error);
            Run(live, 6500); Run(loaded, 6500);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum(), "the loaded match plays on as the live one");
            // The replay plays the human side from its record; from there on both bots play.
            replayed.BotPlaysHuman = false;
            var again = SaveFile.Load(SaveFile.Parse(text), TestWorld.LoadDefs(), out error);
            again.BotPlaysHuman = false;
            Run(replayed, 6000); Run(again, 6000);
            Assert.AreEqual(again.Match.Checksum(), replayed.Match.Checksum());
        }

        /// <summary>A match with races, weather and map events saved at many moments plays on the same (the soak found one that did not).</summary>
        [TestCase(MapLayout.CrownMesa, "glacian", "orc", "twister", 2)]
        [TestCase(MapLayout.Wheelhouse, "human", "elf", "thunder", 1)]
        public void ASaveAtAnyMomentPlaysOnTheSame(MapLayout layout, string race0, string race1, string weather, int seed)
        {
            var live = new MatchSession(layout, seed, 5, 0, TestWorld.LoadDefs(), races: new[] { race0, race1 }, weather: weather, fog: true) { BotPlaysHuman = true };
            for (int stop = 551; stop <= 5000; stop += 250)
            {
                Run(live, stop);
                var twin = Twin(live);
                for (int i = 0; i < 12; i++)
                {
                    live.Step(); twin.Step();
                    Assert.AreEqual(live.Match.Checksum(), twin.Match.Checksum(), "saved at " + stop + ", tick " + live.Match.State.Tick);
                }
            }
        }

        /// <summary>A bot that reads its view between ticks changes nothing: over the LAN only one machine may run it.</summary>
        [Test]
        public void ReadingAViewLeavesNoTrace()
        {
            MatchSession a = Session(8), b = Session(8);
            for (int t = 0; t < 3000; t++)
            {
                a.Step();
                for (int p = 0; p < 2; p++) Blind.For(b.Match.State, b.Match.Defs, p);
                b.Step();
                if (t % 100 == 0) Assert.AreEqual(a.Match.Checksum(), b.Match.Checksum(), "tick " + t);
            }
        }

        // ---------------- speed ----------------

        /// <summary>Prints how long the ticks of a match take with fog and without, on the biggest map and the usual one.</summary>
        [Test, Explicit("a measure, run by name")]
        public void HowLongTheTicksTake([Values(MapLayout.Badlands, MapLayout.BlackSpire)] MapLayout layout, [Values(false, true)] bool fog)
        {
            var d = TestWorld.LoadDefs();
            var plan = layout == MapLayout.BlackSpire ? SiegeTowns.Plan(d, null, null, null, null, null, null) : null;
            var s = new MatchSession(layout, 3, plan == null ? 5 : d.siege.teamSize, 0, d, bonuses: plan?.Bonuses, races: plan?.Races, fog: fog) { BotPlaysHuman = true };
            var ms = new List<double>();
            while (s.Match.State.Tick < 9000 && s.Match.State.Winner == Winner.None)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                s.Step();
                if (s.Match.State.Tick > 200) ms.Add(clock.Elapsed.TotalMilliseconds);
            }
            ms.Sort();
            TestContext.Out.WriteLine("TICKS " + layout + " fog " + fog + ": mean " + ms.Average().ToString("0.00") + " ms, 99% " + ms[ms.Count * 99 / 100].ToString("0.0") + ", longest " + ms[ms.Count - 1].ToString("0.0") + ", over 5 ms: " + ms.Count(x => x > 5) + " of " + ms.Count);
        }

        [Test]
        public void LookingRoundIsQuick()
        {
            var session = Session(9);
            Run(session, 9000);
            var s = session.Match.State;
            var d = session.Match.Defs;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            const int Times = 500;
            for (int i = 0; i < Times; i++) { s.Tick += 2; Blind.Step(s, d); for (int p = 0; p < 2; p++) Blind.For(s, d, p); }
            double ms = clock.Elapsed.TotalMilliseconds / Times;
            TestContext.Out.WriteLine("a look round and both views: " + ms.ToString("0.000") + " ms with " + s.Units.Count + " units and " + s.Buildings.Count + " buildings");
            Assert.Less(ms, 1.5);
        }
    }
}
